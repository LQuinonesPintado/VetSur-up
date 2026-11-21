namespace VetSur.Web.Models;

public sealed record Historia(Paciente Paciente, List<Atencion> Atenciones, List<Vacunacion> Vacunas, List<Cita> Citas);
public sealed record AgendaDia(DateOnly Fecha, int? Veterinario, EstadoCita? Estado, List<Usuario> Veterinarios,
    List<Cita> Citas, Cita? Seleccion, IReadOnlyList<TimeOnly> Libres, IReadOnlyDictionary<int, double> Riesgos)
{
    public double? Riesgo => Seleccion is not null && Riesgos.TryGetValue(Seleccion.Id, out var riesgo) ? riesgo : null;
}
public sealed record Refuerzo(Vacunacion Vacuna, Vacunacion? Aplicado);
public sealed record PanelDia(DateOnly Fecha, int PacientesActivos, int AtencionesHoy, List<Cita> Citas, List<Refuerzo> Proximas);
public sealed record Conteo(string Grupo, int Citas);
public sealed record Reporte(DateOnly Desde, DateOnly Hasta, string Agrupar, List<Conteo> Filas);
