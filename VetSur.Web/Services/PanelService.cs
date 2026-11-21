using Microsoft.EntityFrameworkCore;
using VetSur.Web.Data;
using VetSur.Web.Models;

namespace VetSur.Web.Services;

public sealed class PanelService(IUnidadDeTrabajo datos, AgendaService agenda, ClinicaService clinica, TimeProvider reloj)
{
    public async Task<PanelDia> PanelAsync()
    {
        var hoy = Reglas.FechaLima(reloj);
        var minimo = hoy.ToDateTime(new TimeOnly(5, 0));
        var maximo = minimo.AddDays(1);
        var activos = await datos.Repositorio<Paciente>().Consulta.CountAsync(x => x.Estado == EstadoPaciente.Activo);
        var atenciones = await datos.Repositorio<Atencion>().Consulta.CountAsync(x => x.FechaUtc >= minimo && x.FechaUtc < maximo);
        return new PanelDia(hoy, activos, atenciones, await agenda.ListarAsync(hoy, hoy), await clinica.RefuerzosAsync("Próximos"));
    }
}
