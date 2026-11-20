using Microsoft.EntityFrameworkCore;
using VetSur.Web.Data;
using VetSur.Web.Models;

namespace VetSur.Web.Services;

public sealed class PanelService(IUnidadDeTrabajo datos, AgendaService agenda, ClinicaService clinica, TimeProvider reloj)
{
    public static readonly string[] Agrupaciones = ["Especie", "Distrito", "Estado", "Veterinario"];

    public async Task<PanelDia> PanelAsync()
    {
        var hoy = Reglas.FechaLima(reloj);
        var minimo = hoy.ToDateTime(new TimeOnly(5, 0));
        var maximo = minimo.AddDays(1);
        var activos = await datos.Repositorio<Paciente>().Consulta.CountAsync(x => x.Estado == EstadoPaciente.Activo);
        var atenciones = await datos.Repositorio<Atencion>().Consulta.CountAsync(x => x.FechaUtc >= minimo && x.FechaUtc < maximo);
        return new PanelDia(hoy, activos, atenciones, await agenda.ListarAsync(hoy, hoy), await clinica.RefuerzosAsync("Próximos"));
    }

    public async Task<Reporte> ReporteAsync(DateOnly desde, DateOnly hasta, string agrupar)
    {
        if (desde > hasta)
            throw new ReglaException("", "La fecha inicial debe ser anterior o igual a la fecha final.");
        if (!Agrupaciones.Contains(agrupar))
            throw new ReglaException("", "Selecciona un criterio de agrupación.");
        var inicio = desde.ToDateTime(TimeOnly.MinValue);
        var fin = hasta.ToDateTime(TimeOnly.MaxValue);
        var citas = datos.Repositorio<Cita>().Consulta.AsNoTracking().Where(x => x.FechaHora >= inicio && x.FechaHora <= fin);
        var filas = agrupar switch
        {
            "Especie" => await citas.GroupBy(x => x.Paciente.Especie.Nombre).Select(g => new Conteo(g.Key, g.Count())).ToListAsync(),
            "Distrito" => await citas.GroupBy(x => x.Paciente.Propietario.Distrito).Select(g => new Conteo(g.Key, g.Count())).ToListAsync(),
            "Veterinario" => await citas.GroupBy(x => new { x.VeterinarioId, x.Veterinario.Nombre }).Select(g => new Conteo(g.Key.Nombre, g.Count())).ToListAsync(),
            _ => (await citas.GroupBy(x => x.Estado).Select(g => new { Estado = g.Key, Total = g.Count() }).ToListAsync())
                .Select(g => new Conteo(g.Estado.ToString(), g.Total)).ToList()
        };
        return new Reporte(desde, hasta, agrupar, filas.OrderByDescending(x => x.Citas).ThenBy(x => x.Grupo).ToList());
    }
}
