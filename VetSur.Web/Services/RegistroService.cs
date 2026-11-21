using Microsoft.EntityFrameworkCore;
using VetSur.Web.Data;
using VetSur.Web.Models;

namespace VetSur.Web.Services;

public sealed class RegistroService(IUnidadDeTrabajo datos, TimeProvider reloj)
{
    private IRepositorio<Propietario> Propietarios => datos.Repositorio<Propietario>();
    private IRepositorio<Paciente> Pacientes => datos.Repositorio<Paciente>();

    public Task<List<Propietario>> PropietariosAsync(string? q = null, string? distrito = null)
    {
        var query = Propietarios.Consulta.AsNoTracking();
        if (Reglas.Limpiar(q) is { } texto)
        {
            var term = Reglas.Contiene(texto);
            query = query.Where(x => EF.Functions.Like(x.Nombre, term) || EF.Functions.Like(x.NumeroDocumento, term)
                || EF.Functions.Like(x.Celular, term));
        }
        if (!string.IsNullOrWhiteSpace(distrito)) query = query.Where(x => x.Distrito == distrito);
        return query.OrderBy(x => x.Nombre).ThenBy(x => x.Id).ToListAsync();
    }

    public ValueTask<Propietario?> PropietarioAsync(int id) => Propietarios.BuscarAsync(id);

    /// <summary>Propietarios con sus mascotas, para el listado del módulo.</summary>
    public async Task<List<PropietarioResumen>> PropietariosConMascotasAsync(string? q, string? distrito)
    {
        var propietarios = await PropietariosAsync(q, distrito);
        var ids = propietarios.Select(x => x.Id).ToList();
        var mascotas = await Pacientes.Consulta.AsNoTracking().Include(x => x.Especie)
            .Where(x => ids.Contains(x.PropietarioId)).OrderBy(x => x.Nombre).ToListAsync();
        return propietarios.Select(p => new PropietarioResumen(p, mascotas.Where(m => m.PropietarioId == p.Id).ToList())).ToList();
    }

    /// <summary>Datos del propietario y todas sus mascotas, activas o dadas de baja.</summary>
    public async Task<FichaPropietario?> FichaAsync(int id)
    {
        var propietario = await Propietarios.Consulta.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id);
        if (propietario is null) return null;
        var mascotas = await Pacientes.Consulta.AsNoTracking().Include(x => x.Especie).Include(x => x.Raza)
            .Where(x => x.PropietarioId == id).OrderBy(x => x.Estado).ThenBy(x => x.FechaRegistroUtc).ToListAsync();
        return new FichaPropietario(propietario, mascotas);
    }
    public ValueTask<Paciente?> PacienteAsync(int id) => Pacientes.BuscarAsync(id);
    public Task<List<Especie>> EspeciesAsync() => datos.Repositorio<Especie>().Consulta.AsNoTracking().OrderBy(x => x.Nombre).ToListAsync();
    public Task<List<Raza>> RazasAsync() => datos.Repositorio<Raza>().Consulta.AsNoTracking().OrderBy(x => x.Nombre).ToListAsync();

    public Task<List<Paciente>> PacientesAsync(string? q = null, int? especie = null, EstadoPaciente? estado = null)
    {
        var query = Pacientes.Consulta.AsNoTracking().Include(x => x.Propietario).Include(x => x.Especie).Include(x => x.Raza)
            .AsQueryable();
        if (Reglas.Limpiar(q) is { } texto)
        {
            var term = Reglas.Contiene(texto);
            query = query.Where(x => EF.Functions.Like(x.Nombre, term) || EF.Functions.Like(x.CodigoHistoria, term) ||
                (x.Microchip != null && EF.Functions.Like(x.Microchip, term)) ||
                EF.Functions.Like(x.Propietario.NumeroDocumento, term) || EF.Functions.Like(x.Propietario.Nombre, term));
        }
        if (especie.HasValue) query = query.Where(x => x.EspecieId == especie);
        if (estado.HasValue) query = query.Where(x => x.Estado == estado);
        return query.OrderBy(x => x.Nombre).ThenBy(x => x.Id).ToListAsync();
    }

    public Task<int> GuardarPropietarioAsync(PropietarioForm f) => datos.EscribirAsync(async () =>
    {
        var numero = f.NumeroDocumento.Trim().ToUpperInvariant();
        var celular = f.Celular.Trim();
        if (!Reglas.DocumentoValido(f.TipoDocumento, numero))
            throw new ReglaException(nameof(f.NumeroDocumento), "Usa 8 dígitos para DNI, 9 a 12 para CE o 6 a 12 letras o dígitos para pasaporte.");
        if (!Reglas.CelularValido(celular))
            throw new ReglaException(nameof(f.Celular), "Ingresa 9 dígitos comenzando con 9.");
        if (!Reglas.Distritos.Contains(f.Distrito))
            throw new ReglaException(nameof(f.Distrito), "Selecciona un distrito de la lista.");
        if (await Propietarios.Consulta.AnyAsync(x => x.TipoDocumento == f.TipoDocumento && x.NumeroDocumento == numero && x.Id != f.Id))
            throw new ReglaException(nameof(f.NumeroDocumento), "Ya existe un propietario con este documento.");
        var nuevo = f.Id == 0;
        var p = nuevo ? new Propietario() : await Propietarios.BuscarAsync(f.Id)
            ?? throw new ReglaException("", "El propietario no existe.");
        if (nuevo && !f.Consentimiento)
            throw new ReglaException(nameof(f.Consentimiento), "Registra el consentimiento antes de guardar.");
        p.TipoDocumento = f.TipoDocumento;
        p.NumeroDocumento = numero;
        p.Nombre = f.Nombre.Trim();
        p.Celular = celular;
        p.Correo = Reglas.Limpiar(f.Correo);
        p.Direccion = f.Direccion.Trim();
        p.Distrito = f.Distrito;
        if (nuevo)
        {
            p.ConsentimientoUtc = reloj.GetUtcNow().UtcDateTime;
            Propietarios.Agregar(p);
        }
        await datos.GuardarAsync();
        return p.Id;
    });

    public Task<int> GuardarPacienteAsync(PacienteForm f) => datos.EscribirAsync(async () =>
    {
        var nombre = f.Nombre.Trim();
        var chip = Reglas.Limpiar(f.Microchip);
        if (!await Propietarios.Consulta.AnyAsync(x => x.Id == f.PropietarioId))
            throw new ReglaException(nameof(f.PropietarioId), "Selecciona un propietario registrado.");
        if (!await datos.Repositorio<Especie>().Consulta.AnyAsync(x => x.Id == f.EspecieId))
            throw new ReglaException(nameof(f.EspecieId), "Selecciona una especie.");
        if (f.RazaId.HasValue && !await datos.Repositorio<Raza>().Consulta.AnyAsync(x => x.Id == f.RazaId && x.EspecieId == f.EspecieId))
            throw new ReglaException(nameof(f.RazaId), "Selecciona una raza de la especie indicada.");
        if (!Enum.IsDefined(f.Sexo))
            throw new ReglaException(nameof(f.Sexo), "Selecciona el sexo.");
        if (f.FechaNacimiento > Reglas.FechaLima(reloj))
            throw new ReglaException(nameof(f.FechaNacimiento), "La fecha de nacimiento no puede estar en el futuro.");
        if (!Reglas.PesoValido(f.PesoKg))
            throw new ReglaException(nameof(f.PesoKg), "Ingresa un peso de 0.05 a 150 kg, con hasta dos decimales.");
        if (!Reglas.ChipValido(chip))
            throw new ReglaException(nameof(f.Microchip), "El microchip debe tener 15 dígitos.");
        if (chip is not null && await Pacientes.Consulta.AnyAsync(x => x.Microchip == chip && x.Id != f.Id))
            throw new ReglaException(nameof(f.Microchip), "Ese microchip ya está registrado.");
        if (await Pacientes.Consulta.AnyAsync(x => x.Nombre == nombre && x.PropietarioId == f.PropietarioId &&
            x.EspecieId == f.EspecieId && x.Id != f.Id))
            throw new ReglaException(nameof(f.Nombre), "Ya existe una mascota con ese nombre y especie para el propietario.");

        var nuevo = f.Id == 0;
        var p = nuevo ? new Paciente() : await Pacientes.BuscarAsync(f.Id)
            ?? throw new ReglaException("", "El paciente no existe.");
        if (!nuevo && p.PropietarioId != f.PropietarioId)
            throw new ReglaException("", "La mascota pertenece a otro propietario.");
        p.Nombre = nombre;
        p.EspecieId = f.EspecieId;
        p.RazaId = f.RazaId;
        p.Sexo = f.Sexo;
        p.FechaNacimiento = f.FechaNacimiento;
        p.PesoKg = f.PesoKg;
        p.Color = Reglas.Limpiar(f.Color);
        p.Microchip = chip;
        p.Alergias = Reglas.Limpiar(f.Alergias);
        p.Esterilizado = f.Esterilizado;
        p.PropietarioId = f.PropietarioId;
        if (nuevo)
        {
            p.NumeroHistoria = (await Pacientes.Consulta.MaxAsync(x => (int?)x.NumeroHistoria) ?? 0) + 1;
            p.CodigoHistoria = $"HC-{p.NumeroHistoria:D6}";
            p.FechaRegistroUtc = reloj.GetUtcNow().UtcDateTime;
            Pacientes.Agregar(p);
        }
        await datos.GuardarAsync();
        return p.Id;
    });

    public Task CambiarEstadoAsync(int id, EstadoPaciente destino) => datos.EscribirAsync(async () =>
    {
        var p = await Pacientes.BuscarAsync(id) ?? throw new ReglaException("", "El paciente no existe.");
        if (!Reglas.PuedeCambiarPaciente(p.Estado, destino))
            throw new ReglaException("", "El cambio de estado no está permitido.");
        p.Estado = destino;
        p.FechaBajaUtc = destino == EstadoPaciente.Activo ? null : p.FechaBajaUtc ?? reloj.GetUtcNow().UtcDateTime;
        if (destino == EstadoPaciente.Fallecido)
        {
            var ahora = Reglas.HoraLima(reloj);
            var citas = await datos.Repositorio<Cita>().Consulta.Where(x => x.PacienteId == id && x.FechaHora > ahora &&
                (x.Estado == EstadoCita.Programada || x.Estado == EstadoCita.Confirmada)).ToListAsync();
            foreach (var cita in citas)
            {
                cita.Estado = EstadoCita.Cancelada;
                cita.CerradaUtc = reloj.GetUtcNow().UtcDateTime;
            }
        }
        await datos.GuardarAsync();
        return true;
    });
}
