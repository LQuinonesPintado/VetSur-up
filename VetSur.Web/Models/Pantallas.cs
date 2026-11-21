using VetSur.Web.Services.Aprendizaje;

namespace VetSur.Web.Models;

public sealed record Historia(Paciente Paciente, List<Atencion> Atenciones, List<Vacunacion> Vacunas, List<Cita> Citas);
public sealed record AgendaDia(DateOnly Fecha, int? Veterinario, EstadoCita? Estado, List<Usuario> Veterinarios,
    List<Cita> Citas, Cita? Seleccion, IReadOnlyList<TimeOnly> Libres, IReadOnlyDictionary<int, double> Riesgos)
{
    public double? Riesgo => Seleccion is not null && Riesgos.TryGetValue(Seleccion.Id, out var riesgo) ? riesgo : null;
}
public sealed record Refuerzo(Vacunacion Vacuna, Vacunacion? Aplicado);
public sealed record PanelDia(DateOnly Fecha, int PacientesActivos, int AtencionesHoy, List<Cita> Citas, List<Refuerzo> Proximas);
public sealed record PropietarioResumen(Propietario Propietario, List<Paciente> Mascotas);
public sealed record FichaPropietario(Propietario Propietario, List<Paciente> Mascotas);
public sealed record Conteo(string Grupo, int Citas, int Atendidas, int Inasistencias);

public sealed record ConteoDia(DateOnly Fecha, bool Semanal, int Citas, int Atendidas, int Inasistencias, int Anuladas);

/// <summary>Tasas de cierre de las citas del período.</summary>
public sealed record Tasas(int Total, int Atendidas, int Inasistencias, int Canceladas, int Reprogramadas, int Abiertas, int Confirmadas)
{
    public int Cerradas => Atendidas + Inasistencias;
    public double Asistencia => Tasa(Atendidas, Cerradas);
    public double Inasistencia => Tasa(Inasistencias, Cerradas);
    public double Cancelacion => Tasa(Canceladas, Total);
    public double Reprogramacion => Tasa(Reprogramadas, Total);
    public double Confirmacion => Tasa(Confirmadas, Total);

    public static double Tasa(int parte, int total) => total == 0 ? double.NaN : parte / (double)total;

    public static Tasas Desde(IReadOnlyCollection<Cita> citas) => new(citas.Count,
        citas.Count(x => x.Estado == EstadoCita.Atendida), citas.Count(x => x.Estado == EstadoCita.Inasistencia),
        citas.Count(x => x.Estado == EstadoCita.Cancelada), citas.Count(x => x.Estado == EstadoCita.Reprogramada),
        citas.Count(x => x.Estado is EstadoCita.Programada or EstadoCita.Confirmada), citas.Count(x => x.ConfirmadaUtc.HasValue));
}

/// <summary>Movimiento de pacientes: ingresos, bajas y retorno a consulta en el período.</summary>
public sealed record Rotacion(int Ingresos, int Bajas, int ActivosHoy, int PropietariosNuevos, int Atendidos, int Nuevos,
    int Recurrentes, int Atenciones)
{
    public int CrecimientoNeto => Ingresos - Bajas;
    public double TasaRetorno => Tasas.Tasa(Recurrentes, Atendidos);
    public double TasaBaja => Tasas.Tasa(Bajas, ActivosHoy + Bajas);
    public double VisitasPorPaciente => Atendidos == 0 ? double.NaN : Atenciones / (double)Atendidos;
}

public sealed record CargaVeterinario(string Veterinario, bool Activo, int Citas, int Atendidas, int Inasistencias, int Ocupadas,
    int TurnosDisponibles)
{
    public double Ocupacion => Tasas.Tasa(Ocupadas, TurnosDisponibles);
    public double Asistencia => Tasas.Tasa(Atendidas, Atendidas + Inasistencias);
}

public sealed record BarraGantt(int CitaId, string Paciente, string Motivo, TimeOnly Inicio, EstadoCita Estado, double? Riesgo);
public sealed record FilaGantt(string Veterinario, List<BarraGantt> Barras);
public sealed record Gantt(DateOnly Dia, TimeOnly Apertura, TimeOnly Cierre, List<FilaGantt> Filas);

public sealed record RiesgoCita(Cita Cita, double Riesgo, string Nivel);
public sealed record PredisposicionEstacional(string Categoria, double[] Promedios, int PacientesPrincipal);
public sealed record PacienteEnRiesgo(Paciente Paciente, string Categoria, double Probabilidad, int Antecedentes);
public sealed record ReportePredictivo(bool Disponible, string Estacion, List<RiesgoCita> Citas,
    List<PredisposicionEstacional> Estacional, List<PacienteEnRiesgo> Destacados, int PacientesEvaluados, ResumenModelos? Modelos);

public sealed record Reporte(DateOnly Desde, DateOnly Hasta, string Agrupar, List<Conteo> Filas, Tasas Tasas,
    List<ConteoDia> PorDia, Rotacion Rotacion, List<CargaVeterinario> Carga, Gantt Gantt, ReportePredictivo Prediccion);
