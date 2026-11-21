using Microsoft.EntityFrameworkCore;
using VetSur.Web.Data;
using VetSur.Web.Models;

namespace VetSur.Web.Services;

public sealed class AgendaService(IUnidadDeTrabajo datos, TimeProvider reloj, IRiesgoInasistencia modelo, ILogger<AgendaService> log)
{
    private IRepositorio<Cita> Citas => datos.Repositorio<Cita>();

    public Task<List<Usuario>> VeterinariosAsync(bool soloActivos = true) => datos.Repositorio<Usuario>().Consulta.AsNoTracking()
        .Where(x => x.Rol == Rol.Veterinario && (!soloActivos || x.Activo)).OrderBy(x => x.Nombre).ToListAsync();

    public Task<Cita?> CitaAsync(int id) => Citas.Consulta.AsNoTracking().Include(x => x.Paciente)
        .Include(x => x.Veterinario).SingleOrDefaultAsync(x => x.Id == id);

    public Task<List<Cita>> ListarAsync(DateOnly inicio, DateOnly fin, int? veterinario = null, EstadoCita? estado = null)
    {
        var minimo = inicio.ToDateTime(TimeOnly.MinValue);
        var maximo = fin.ToDateTime(TimeOnly.MaxValue);
        return Citas.Consulta.AsNoTracking().Include(x => x.Paciente).ThenInclude(x => x.Especie)
            .Include(x => x.Paciente).ThenInclude(x => x.Propietario).Include(x => x.Veterinario)
            .Where(x => x.FechaHora >= minimo && x.FechaHora <= maximo && (!veterinario.HasValue || x.VeterinarioId == veterinario)
                && (!estado.HasValue || x.Estado == estado))
            .OrderBy(x => x.FechaHora).ThenBy(x => x.Id).ToListAsync();
    }

    private IQueryable<Cita> DelDia(DateOnly dia, int? omitida = null)
    {
        var inicio = dia.ToDateTime(TimeOnly.MinValue);
        var fin = dia.ToDateTime(TimeOnly.MaxValue);
        return Citas.Consulta.Where(x => x.Id != omitida && x.FechaHora >= inicio && x.FechaHora <= fin &&
            x.Estado != EstadoCita.Cancelada && x.Estado != EstadoCita.Reprogramada);
    }

    public async Task<IReadOnlyList<TimeOnly>> HorariosAsync(int veterinario, DateOnly fecha, int? omitida = null)
    {
        var ahora = Reglas.HoraLima(reloj);
        if (fecha < DateOnly.FromDateTime(ahora) ||
            !await datos.Repositorio<Usuario>().Consulta.AnyAsync(x => x.Activo && x.Rol == Rol.Veterinario && x.Id == veterinario))
            return [];
        var ocupadas = await DelDia(fecha, omitida).Where(x => x.VeterinarioId == veterinario).Select(x => x.FechaHora).ToListAsync();
        var horas = new List<TimeOnly>();
        for (var hora = new TimeOnly(8, 0); hora < Reglas.HoraCierre(fecha); hora = hora.AddMinutes(30))
        {
            var slot = fecha.ToDateTime(hora);
            if (slot > ahora && ocupadas.All(x => !Reglas.SeCruzan(x, slot))) horas.Add(hora);
        }
        return horas;
    }

    public Task<int> ProgramarAsync(CitaForm f) => datos.EscribirAsync(async () =>
    {
        var ahora = Reglas.HoraLima(reloj);
        var fechaHora = f.Fecha.ToDateTime(f.Hora);
        Cita? anterior = null;
        if (f.CitaAnteriorId is int anteriorId)
        {
            anterior = await Citas.BuscarAsync(anteriorId);
            if (anterior is null || !Reglas.CitaAbierta(anterior.Estado) || anterior.FechaHora <= ahora)
                throw new ReglaException("", "Solo se pueden reprogramar citas futuras abiertas.");
            if (anterior.PacienteId != f.PacienteId)
                throw new ReglaException(nameof(f.PacienteId), "La nueva cita debe corresponder al mismo paciente.");
            if (anterior.FechaHora == fechaHora && anterior.VeterinarioId == f.VeterinarioId)
                throw new ReglaException(nameof(f.Hora), "Selecciona otro horario o veterinario.");
        }
        if (!await datos.Repositorio<Paciente>().Consulta.AnyAsync(x => x.Id == f.PacienteId && x.Estado == EstadoPaciente.Activo))
            throw new ReglaException(nameof(f.PacienteId), "Selecciona un paciente activo.");
        if (!await datos.Repositorio<Usuario>().Consulta.AnyAsync(x => x.Id == f.VeterinarioId && x.Rol == Rol.Veterinario && x.Activo))
            throw new ReglaException(nameof(f.VeterinarioId), "Selecciona un veterinario activo.");
        if (fechaHora <= ahora)
            throw new ReglaException(nameof(f.Fecha), "La cita debe estar en el futuro.");
        if (!Reglas.DentroDeHorario(f.Fecha, f.Hora))
            throw new ReglaException(nameof(f.Hora), "Elige un turno de 30 min. L–S 08:00–20:00 y D 08:00–13:00.");
        var dia = DelDia(f.Fecha, f.CitaAnteriorId);
        var limiteInferior = fechaHora.AddMinutes(-30);
        var limiteSuperior = fechaHora.AddMinutes(30);
        if (await dia.AnyAsync(x => x.VeterinarioId == f.VeterinarioId && x.FechaHora > limiteInferior && x.FechaHora < limiteSuperior))
            throw new ReglaException(nameof(f.Hora), "Ese horario ya está ocupado por una cita del veterinario.");
        if (await dia.AnyAsync(x => x.PacienteId == f.PacienteId))
            throw new ReglaException(nameof(f.Fecha), "El paciente ya tiene una cita ese día.");

        var utc = reloj.GetUtcNow().UtcDateTime;
        var cita = new Cita { PacienteId = f.PacienteId, VeterinarioId = f.VeterinarioId, FechaHora = fechaHora,
            CreadaUtc = utc, Motivo = f.Motivo.Trim(), CitaAnteriorId = anterior?.Id };
        if (anterior is not null)
        {
            anterior.Estado = EstadoCita.Reprogramada;
            anterior.CerradaUtc = utc;
        }
        Citas.Agregar(cita);
        await datos.GuardarAsync();
        return cita.Id;
    });

    public Task CambiarAsync(int id, EstadoCita destino) => datos.EscribirAsync(async () =>
    {
        var cita = await Citas.BuscarAsync(id) ?? throw new ReglaException("", "La cita no existe.");
        if (!Reglas.PuedeCambiarCita(cita.Estado, destino, cita.FechaHora, Reglas.HoraLima(reloj)))
            throw new ReglaException("", "El estado o la hora de la cita impiden ese cambio.");
        cita.Estado = destino;
        if (destino == EstadoCita.Confirmada) cita.ConfirmadaUtc = reloj.GetUtcNow().UtcDateTime;
        else cita.CerradaUtc = reloj.GetUtcNow().UtcDateTime;
        await datos.GuardarAsync();
        return true;
    });

    public async ValueTask<double?> RiesgoAsync(Cita cita, CancellationToken cancellationToken) =>
        (await RiesgosAsync([cita], cancellationToken)).TryGetValue(cita.Id, out var riesgo) ? riesgo : null;

    /// <summary>Estima la probabilidad de inasistencia de las citas futuras abiertas. Omite las que el modelo no puede puntuar.</summary>
    public async Task<IReadOnlyDictionary<int, double>> RiesgosAsync(IReadOnlyCollection<Cita> citas, CancellationToken cancellationToken)
    {
        var ahora = Reglas.HoraLima(reloj);
        var abiertas = citas.Where(x => Reglas.CitaAbierta(x.Estado) && x.FechaHora > ahora).ToList();
        var riesgos = new Dictionary<int, double>();
        if (abiertas.Count == 0) return riesgos;
        var pacientes = abiertas.Select(x => x.PacienteId).Distinct().ToList();
        var historial = await Citas.Consulta.AsNoTracking()
            .Where(x => pacientes.Contains(x.PacienteId) && (x.Estado == EstadoCita.Atendida || x.Estado == EstadoCita.Inasistencia))
            .GroupBy(x => x.PacienteId)
            .Select(g => new { g.Key, Citas = g.Count(), Inasistencias = g.Count(x => x.Estado == EstadoCita.Inasistencia) })
            .ToDictionaryAsync(x => x.Key, cancellationToken);
        try
        {
            foreach (var cita in abiertas)
            {
                var previas = historial.GetValueOrDefault(cita.PacienteId);
                var datosModelo = new DatosRiesgoInasistencia((int)cita.FechaHora.DayOfWeek, cita.FechaHora.Hour,
                    (cita.FechaHora - cita.CreadaUtc.AddHours(-5)).TotalHours, cita.ConfirmadaUtc.HasValue, cita.CitaAnteriorId.HasValue,
                    previas?.Inasistencias ?? 0, previas?.Citas ?? 0);
                if (await modelo.EstimarAsync(datosModelo, cancellationToken) is double riesgo and >= 0 and <= 1)
                    riesgos[cita.Id] = riesgo;
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            log.LogWarning("El adaptador de inasistencia no respondió correctamente ({TipoError}).", ex.GetType().Name);
            riesgos.Clear();
        }
        return riesgos;
    }

    public static string NivelRiesgo(double riesgo) => riesgo >= 0.4 ? "Alto" : riesgo >= 0.2 ? "Medio" : "Bajo";
}
