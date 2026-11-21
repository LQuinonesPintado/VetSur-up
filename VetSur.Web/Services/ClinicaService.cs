using Microsoft.EntityFrameworkCore;
using VetSur.Web.Data;
using VetSur.Web.Models;
using VetSur.Web.Services.Aprendizaje;

namespace VetSur.Web.Services;

public sealed class ClinicaService(IUnidadDeTrabajo datos, TimeProvider reloj, ModelosClinicos modelos, ILogger<ClinicaService> log)
{
    private IRepositorio<Vacunacion> Vacunas => datos.Repositorio<Vacunacion>();

    public async Task<Historia?> HistoriaAsync(int id)
    {
        var p = await datos.Repositorio<Paciente>().Consulta.AsNoTracking().Include(x => x.Propietario)
            .Include(x => x.Especie).Include(x => x.Raza).SingleOrDefaultAsync(x => x.Id == id);
        if (p is null) return null;
        var atenciones = await datos.Repositorio<Atencion>().Consulta.AsNoTracking().Include(x => x.Veterinario)
            .Where(x => x.PacienteId == id).OrderByDescending(x => x.FechaUtc).ToListAsync();
        var vacunas = await Vacunas.Consulta.AsNoTracking().Include(x => x.Veterinario)
            .Where(x => x.PacienteId == id).OrderByDescending(x => x.FechaAplicacion).ThenByDescending(x => x.Id).ToListAsync();
        var citas = await datos.Repositorio<Cita>().Consulta.AsNoTracking().Include(x => x.Veterinario)
            .Where(x => x.PacienteId == id).OrderByDescending(x => x.FechaHora).ToListAsync();
        return new Historia(p, atenciones, vacunas, citas);
    }

    /// <summary>
    /// Grupos de enfermedad con mayor probabilidad estimada según especie, raza, perfil, antecedentes del paciente y
    /// estación del año en curso.
    /// </summary>
    public IReadOnlyList<Predisposicion>? Predisposicion(Historia historia)
    {
        var p = historia.Paciente;
        if (p.Estado == EstadoPaciente.Fallecido) return null;
        var hoy = Reglas.FechaLima(reloj);
        return Predecir(Perfil(p, Antecedentes(historia.Atenciones.Select(x => x.Diagnostico)), hoy, hoy.Month), 3);
    }

    public static int[] Antecedentes(IEnumerable<string> diagnosticos)
    {
        var antecedentes = new int[CategoriasClinicas.Cantidad];
        foreach (var d in diagnosticos)
            if (CategoriasClinicas.Clasificar(d) is int grupo) antecedentes[grupo]++;
        return antecedentes;
    }

    public static PerfilClinico Perfil(Paciente p, int[] antecedentes, DateOnly hoy, int mes) =>
        new(p.Especie.Nombre, p.Raza?.Nombre, p.Sexo.ToString(), p.Esterilizado,
            EntrenadorModelos.EdadAnios(p.FechaNacimiento, hoy), (double)p.PesoKg, antecedentes, mes);

    public IReadOnlyList<Predisposicion>? Predecir(PerfilClinico perfil, int cuantas)
    {
        try { return modelos.Enfermedades(perfil, cuantas); }
        catch (Exception ex)
        {
            log.LogWarning("El modelo de predisposición no respondió correctamente ({TipoError}).", ex.GetType().Name);
            return null;
        }
    }

    public Task RegistrarAtencionAsync(AtencionForm f, int veterinario) => datos.EscribirAsync(async () =>
    {
        var p = await PacienteClinicoAsync(f.PacienteId);
        if (!Reglas.PesoValido(f.PesoKg))
            throw new ReglaException(nameof(f.PesoKg), "Ingresa un peso de 0.05 a 150 kg, con hasta dos decimales.");
        if (!Reglas.TemperaturaValida(f.Temperatura))
            throw new ReglaException(nameof(f.Temperatura), "Ingresa una temperatura de 35 a 43 °C, con hasta dos decimales.");
        var ahora = reloj.GetUtcNow().UtcDateTime;
        if (f.CitaId is int citaId)
        {
            var cita = await datos.Repositorio<Cita>().BuscarAsync(citaId);
            if (cita is null || cita.PacienteId != p.Id || cita.VeterinarioId != veterinario || !Reglas.CitaAbierta(cita.Estado) ||
                DateOnly.FromDateTime(cita.FechaHora) > Reglas.FechaLima(reloj))
                throw new ReglaException("", "Selecciona una cita abierta, asignada a ti y del paciente, del día de hoy o anterior.");
            cita.Estado = EstadoCita.Atendida;
            cita.CerradaUtc = ahora;
        }
        datos.Repositorio<Atencion>().Agregar(new Atencion
        {
            PacienteId = p.Id, CitaId = f.CitaId, VeterinarioId = veterinario, FechaUtc = ahora, PesoKg = f.PesoKg,
            Temperatura = f.Temperatura, Anamnesis = f.Anamnesis.Trim(), Diagnostico = f.Diagnostico.Trim(),
            Tratamiento = f.Tratamiento.Trim(), Observaciones = Reglas.Limpiar(f.Observaciones)
        });
        p.PesoKg = f.PesoKg;
        await datos.GuardarAsync();
        return true;
    });

    public ValueTask<Vacunacion?> VacunaAsync(int id) => Vacunas.BuscarAsync(id);

    public Task RegistrarVacunaAsync(VacunaForm f, int veterinario) => datos.EscribirAsync(async () =>
    {
        var p = await PacienteClinicoAsync(f.PacienteId);
        var hoy = Reglas.FechaLima(reloj);
        if (f.FechaAplicacion == default || f.FechaAplicacion > hoy || f.FechaAplicacion < p.FechaNacimiento)
            throw new ReglaException(nameof(f.FechaAplicacion), "Usa una fecha desde el nacimiento del paciente hasta hoy.");
        if (f.ProximaDosis <= f.FechaAplicacion)
            throw new ReglaException(nameof(f.ProximaDosis), "La próxima dosis debe ser posterior a la aplicación.");
        var nombre = f.Nombre.Trim();
        if (f.RefuerzoDeId is int anteriorId)
        {
            var anterior = await Vacunas.BuscarAsync(anteriorId);
            if (anterior is null || anterior.PacienteId != p.Id || anterior.ProximaDosis is null ||
                await Vacunas.Consulta.AnyAsync(x => x.RefuerzoDeId == anterior.Id))
                throw new ReglaException("", "El refuerzo indicado ya fue registrado o no pertenece al paciente.");
            if (anterior.FechaAplicacion >= f.FechaAplicacion)
                throw new ReglaException(nameof(f.FechaAplicacion), "La fecha del refuerzo debe ser posterior a la dosis anterior.");
            nombre = anterior.Nombre;
        }
        Vacunas.Agregar(new Vacunacion { PacienteId = p.Id, VeterinarioId = veterinario, Nombre = nombre,
            Lote = f.Lote.Trim(), FechaAplicacion = f.FechaAplicacion, ProximaDosis = f.ProximaDosis, RefuerzoDeId = f.RefuerzoDeId });
        await datos.GuardarAsync();
        return true;
    });

    public async Task<List<Refuerzo>> RefuerzosAsync(string estado, string? q = null)
    {
        var hoy = Reglas.FechaLima(reloj);
        var query = Vacunas.Consulta.AsNoTracking().Include(x => x.Paciente).ThenInclude(x => x.Propietario)
            .Where(x => x.ProximaDosis != null);
        if (Reglas.Limpiar(q) is { } texto)
        {
            var term = Reglas.Contiene(texto);
            query = query.Where(x => EF.Functions.Like(x.Paciente.Nombre, term) || EF.Functions.Like(x.Paciente.CodigoHistoria, term)
                || EF.Functions.Like(x.Nombre, term));
        }
        var refuerzos = await (
            from dosis in query
            join aplicada in Vacunas.Consulta.AsNoTracking() on (int?)dosis.Id equals aplicada.RefuerzoDeId into vinculadas
            from aplicada in vinculadas.DefaultIfEmpty()
            where estado == "Aplicados" ? aplicada != null :
                aplicada == null && dosis.Paciente.Estado != EstadoPaciente.Fallecido &&
                    (estado == "Vencidos" ? dosis.ProximaDosis < hoy :
                     estado == "Pendientes" || (dosis.ProximaDosis >= hoy && dosis.ProximaDosis <= hoy.AddDays(7)))
            orderby dosis.ProximaDosis, dosis.Id
            select new Refuerzo(dosis, aplicada)).ToListAsync();
        return refuerzos;
    }

    private async Task<Paciente> PacienteClinicoAsync(int id)
    {
        var paciente = await datos.Repositorio<Paciente>().BuscarAsync(id);
        if (paciente is null || paciente.Estado == EstadoPaciente.Fallecido)
            throw new ReglaException("", "La operación requiere un paciente registrado que no esté fallecido.");
        return paciente;
    }
}
