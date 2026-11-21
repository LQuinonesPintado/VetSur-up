using System.Globalization;
using System.Text;
using Microsoft.EntityFrameworkCore;
using VetSur.Web.Data;
using VetSur.Web.Models;
using VetSur.Web.Services.Aprendizaje;

namespace VetSur.Web.Services;

/// <summary>Indicadores de gestión: tasas de cierre de citas, rotación de pacientes, carga por veterinario,
/// diagrama de Gantt de la atención y reporte predictivo.</summary>
public sealed class ReporteService(IUnidadDeTrabajo datos, AgendaService agenda, ClinicaService clinica, ModelosClinicos modelos,
    TimeProvider reloj, ILogger<ReporteService> log)
{
    public static readonly string[] Agrupaciones = ["Estado", "Veterinario", "Especie", "Distrito", "Día de la semana", "Franja horaria"];
    private const int DiasPrediccion = 7;
    private const int MaximoPacientesEvaluados = 2000;

    public async Task<Reporte> ReporteAsync(DateOnly desde, DateOnly hasta, string agrupar, DateOnly? dia)
    {
        if (desde > hasta)
            throw new ReglaException("", "La fecha inicial debe ser anterior o igual a la fecha final.");
        if (hasta.DayNumber - desde.DayNumber > 366)
            throw new ReglaException("", "Consulta un período de hasta un año.");
        if (!Agrupaciones.Contains(agrupar))
            throw new ReglaException("", "Selecciona un criterio de agrupación.");

        var citas = await CitasAsync(desde, hasta);
        var veterinarios = await agenda.VeterinariosAsync(false);
        var hoy = Reglas.FechaLima(reloj);
        var diaGantt = dia ?? (hoy >= desde && hoy <= hasta ? hoy : desde);

        return new Reporte(desde, hasta, agrupar,
            Agrupar(citas, agrupar),
            Tasas.Desde(citas),
            PorDia(citas, desde, hasta),
            await RotacionAsync(desde, hasta),
            Carga(citas, veterinarios, desde, hasta),
            await GanttAsync(diaGantt, veterinarios),
            await PrediccionAsync(hoy));
    }

    private Task<List<Cita>> CitasAsync(DateOnly desde, DateOnly hasta)
    {
        var inicio = desde.ToDateTime(TimeOnly.MinValue);
        var fin = hasta.ToDateTime(TimeOnly.MaxValue);
        return datos.Repositorio<Cita>().Consulta.AsNoTracking()
            .Include(x => x.Paciente).ThenInclude(x => x.Especie)
            .Include(x => x.Paciente).ThenInclude(x => x.Propietario)
            .Include(x => x.Veterinario)
            .Where(x => x.FechaHora >= inicio && x.FechaHora <= fin)
            .OrderBy(x => x.FechaHora).ThenBy(x => x.Id).ToListAsync();
    }

    private static List<Conteo> Agrupar(List<Cita> citas, string agrupar)
    {
        var cultura = CultureInfo.GetCultureInfo("es-PE");
        string[] franjas = ["Mañana (08:00–12:00)", "Mediodía (12:00–16:00)", "Tarde (16:00–20:00)"];
        // El orden solo se usa en criterios con secuencia natural (días y franjas); el resto se ordena por volumen.
        Func<Cita, (int Orden, string Nombre)> clave = agrupar switch
        {
            "Veterinario" => x => (0, x.Veterinario.Nombre),
            "Especie" => x => (0, x.Paciente.Especie.Nombre),
            "Distrito" => x => (0, x.Paciente.Propietario.Distrito),
            "Día de la semana" => x => (((int)x.FechaHora.DayOfWeek + 6) % 7,
                cultura.TextInfo.ToTitleCase(cultura.DateTimeFormat.GetDayName(x.FechaHora.DayOfWeek))),
            "Franja horaria" => x => x.FechaHora.Hour < 12 ? (0, franjas[0]) : x.FechaHora.Hour < 16 ? (1, franjas[1]) : (2, franjas[2]),
            _ => x => (0, x.Estado.ToString())
        };
        return citas.GroupBy(clave)
            .OrderBy(g => g.Key.Orden).ThenByDescending(g => g.Count()).ThenBy(g => g.Key.Nombre)
            .Select(g => new Conteo(g.Key.Nombre, g.Count(), g.Count(x => x.Estado == EstadoCita.Atendida),
                g.Count(x => x.Estado == EstadoCita.Inasistencia)))
            .ToList();
    }

    private static List<ConteoDia> PorDia(List<Cita> citas, DateOnly desde, DateOnly hasta)
    {
        // Períodos largos se resumen por semana para que el gráfico siga siendo legible.
        var semanal = hasta.DayNumber - desde.DayNumber > 45;
        DateOnly Inicio(DateOnly d) => semanal ? d.AddDays(-(((int)d.DayOfWeek + 6) % 7)) : d;
        var grupos = citas.GroupBy(x => Inicio(DateOnly.FromDateTime(x.FechaHora))).ToDictionary(g => g.Key);
        var filas = new List<ConteoDia>();
        for (var d = Inicio(desde); d <= hasta; d = d.AddDays(semanal ? 7 : 1))
        {
            grupos.TryGetValue(d, out var g);
            filas.Add(new ConteoDia(d, semanal, g?.Count() ?? 0, g?.Count(x => x.Estado == EstadoCita.Atendida) ?? 0,
                g?.Count(x => x.Estado == EstadoCita.Inasistencia) ?? 0,
                g?.Count(x => x.Estado is EstadoCita.Cancelada or EstadoCita.Reprogramada) ?? 0));
        }
        return filas;
    }

    private async Task<Rotacion> RotacionAsync(DateOnly desde, DateOnly hasta)
    {
        // Las fechas de registro, baja y atención se guardan en UTC; el período se interpreta en hora de Lima (UTC−5).
        var inicioUtc = desde.ToDateTime(TimeOnly.MinValue).AddHours(5);
        var finUtc = hasta.AddDays(1).ToDateTime(TimeOnly.MinValue).AddHours(5);
        var pacientes = datos.Repositorio<Paciente>().Consulta.AsNoTracking();
        var ingresos = await pacientes.CountAsync(x => x.FechaRegistroUtc >= inicioUtc && x.FechaRegistroUtc < finUtc);
        var bajas = await pacientes.CountAsync(x => x.FechaBajaUtc >= inicioUtc && x.FechaBajaUtc < finUtc);
        var activos = await pacientes.CountAsync(x => x.Estado == EstadoPaciente.Activo);
        var atenciones = datos.Repositorio<Atencion>().Consulta.AsNoTracking();
        var enPeriodo = await atenciones.Where(x => x.FechaUtc >= inicioUtc && x.FechaUtc < finUtc)
            .GroupBy(x => x.PacienteId).Select(g => new { g.Key, Total = g.Count() }).ToListAsync();
        var ids = enPeriodo.Select(x => x.Key).ToList();
        var recurrentes = await atenciones.Where(x => ids.Contains(x.PacienteId) && x.FechaUtc < inicioUtc)
            .Select(x => x.PacienteId).Distinct().CountAsync();
        var propietariosNuevos = await datos.Repositorio<Propietario>().Consulta
            .CountAsync(x => x.ConsentimientoUtc >= inicioUtc && x.ConsentimientoUtc < finUtc);
        return new Rotacion(ingresos, bajas, activos, propietariosNuevos, ids.Count, ids.Count - recurrentes, recurrentes,
            enPeriodo.Sum(x => x.Total));
    }

    private static List<CargaVeterinario> Carga(List<Cita> citas, List<Usuario> veterinarios, DateOnly desde, DateOnly hasta)
    {
        // Turnos de 30 minutos disponibles: L–S 08:00–20:00 (24) y domingo 08:00–13:00 (10).
        var turnos = 0;
        for (var d = desde; d <= hasta; d = d.AddDays(1))
            turnos += (Reglas.HoraCierre(d).Hour - 8) * 2;
        return veterinarios
            .Select(v =>
            {
                var propias = citas.Where(x => x.VeterinarioId == v.Id).ToList();
                var ocupadas = propias.Count(x => x.Estado is not (EstadoCita.Cancelada or EstadoCita.Reprogramada));
                return new CargaVeterinario(v.Nombre, v.Activo, propias.Count, propias.Count(x => x.Estado == EstadoCita.Atendida),
                    propias.Count(x => x.Estado == EstadoCita.Inasistencia), ocupadas, turnos);
            })
            .Where(x => x.Activo || x.Citas > 0)
            .OrderByDescending(x => x.Ocupadas).ThenBy(x => x.Veterinario).ToList();
    }

    private async Task<Gantt> GanttAsync(DateOnly dia, List<Usuario> veterinarios)
    {
        var citas = await agenda.ListarAsync(dia, dia);
        var riesgos = await agenda.RiesgosAsync(citas, CancellationToken.None);
        var filas = veterinarios.Where(v => v.Activo || citas.Any(c => c.VeterinarioId == v.Id))
            .Select(v => new FilaGantt(v.Nombre, citas.Where(c => c.VeterinarioId == v.Id && c.Estado != EstadoCita.Reprogramada)
                .Select(c => new BarraGantt(c.Id, c.Paciente.Nombre, c.Motivo, TimeOnly.FromDateTime(c.FechaHora), c.Estado,
                    riesgos.TryGetValue(c.Id, out var r) ? r : null)).ToList()))
            .ToList();
        return new Gantt(dia, new TimeOnly(8, 0), Reglas.HoraCierre(dia), filas);
    }

    private async Task<ReportePredictivo> PrediccionAsync(DateOnly hoy)
    {
        var estacion = Temporada.Estacion(hoy.Month);
        if (!modelos.Disponible) return new ReportePredictivo(false, estacion, [], [], [], 0, null);

        var proximas = await agenda.ListarAsync(hoy, hoy.AddDays(DiasPrediccion));
        var riesgos = await agenda.RiesgosAsync(proximas, CancellationToken.None);
        var citas = proximas.Where(x => riesgos.ContainsKey(x.Id))
            .Select(x => new RiesgoCita(x, riesgos[x.Id], AgendaService.NivelRiesgo(riesgos[x.Id])))
            .OrderByDescending(x => x.Riesgo).ToList();

        var pacientes = await datos.Repositorio<Paciente>().Consulta.AsNoTracking().Include(x => x.Especie).Include(x => x.Raza)
            .Include(x => x.Propietario)
            .Where(x => x.Estado == EstadoPaciente.Activo).OrderBy(x => x.Id).Take(MaximoPacientesEvaluados).ToListAsync();
        var ids = pacientes.Select(x => x.Id).ToList();
        var diagnosticos = (await datos.Repositorio<Atencion>().Consulta.AsNoTracking().Where(x => ids.Contains(x.PacienteId))
                .Select(x => new { x.PacienteId, x.Diagnostico }).ToListAsync())
            .ToLookup(x => x.PacienteId, x => x.Diagnostico);

        var nombres = CategoriasClinicas.Nombres;
        var suma = new double[nombres.Count, Temporada.Estaciones.Length];
        var principales = new int[nombres.Count];
        var destacados = new List<PacienteEnRiesgo>();
        var evaluados = 0;
        foreach (var p in pacientes)
        {
            var antecedentes = ClinicaService.Antecedentes(diagnosticos[p.Id]);
            var completo = true;
            for (var e = 0; e < Temporada.Estaciones.Length && completo; e++)
            {
                var mes = Temporada.Estaciones[e] == estacion ? hoy.Month : Temporada.MesCentral(Temporada.Estaciones[e]);
                var prediccion = clinica.Predecir(ClinicaService.Perfil(p, antecedentes, hoy, mes), nombres.Count);
                if (prediccion is null) { completo = false; break; }
                foreach (var x in prediccion) suma[CategoriasClinicas.Indice(x.Categoria), e] += x.Probabilidad;
                if (Temporada.Estaciones[e] == estacion)
                {
                    principales[CategoriasClinicas.Indice(prediccion[0].Categoria)]++;
                    destacados.Add(new PacienteEnRiesgo(p, prediccion[0].Categoria, prediccion[0].Probabilidad, prediccion[0].Antecedentes));
                }
            }
            if (completo) evaluados++;
        }
        if (evaluados == 0)
        {
            log.LogInformation("El reporte predictivo no evaluó pacientes activos.");
            return new ReportePredictivo(true, estacion, citas, [], [], 0, modelos.Resumen);
        }
        var estacional = nombres.Select((n, i) => new PredisposicionEstacional(n,
                Enumerable.Range(0, Temporada.Estaciones.Length).Select(e => suma[i, e] / evaluados).ToArray(), principales[i]))
            .OrderByDescending(x => x.Promedios[Array.IndexOf(Temporada.Estaciones, estacion)]).ToList();
        return new ReportePredictivo(true, estacion, citas, estacional,
            destacados.OrderByDescending(x => x.Probabilidad).Take(10).ToList(), evaluados, modelos.Resumen);
    }

    /// <summary>Exporta las citas del período en CSV (separador punto y coma, UTF-8 con BOM para Excel).</summary>
    public async Task<byte[]> ExportarCsvAsync(DateOnly desde, DateOnly hasta)
    {
        if (desde > hasta || hasta.DayNumber - desde.DayNumber > 366)
            throw new ReglaException("", "Revisa el período a exportar.");
        var citas = await CitasAsync(desde, hasta);
        var sb = new StringBuilder();
        sb.AppendLine("Fecha;Hora;Historia;Mascota;Especie;Propietario;Distrito;Veterinario;Motivo;Estado;Confirmada;Reprogramada");
        foreach (var c in citas)
            sb.AppendLine(string.Join(';', c.FechaHora.ToString("yyyy-MM-dd"), c.FechaHora.ToString("HH:mm"), c.Paciente.CodigoHistoria,
                Celda(c.Paciente.Nombre), c.Paciente.Especie.Nombre, Celda(c.Paciente.Propietario.Nombre), c.Paciente.Propietario.Distrito,
                Celda(c.Veterinario.Nombre), Celda(c.Motivo), c.Estado, c.ConfirmadaUtc.HasValue ? "Sí" : "No",
                c.CitaAnteriorId.HasValue ? "Sí" : "No"));
        return [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(sb.ToString())];
    }

    /// <summary>Escapa comillas y separadores, y neutraliza fórmulas al abrir el archivo en una hoja de cálculo.</summary>
    public static string Celda(string valor)
    {
        var texto = valor.Replace("\r", " ").Replace("\n", " ");
        if (texto.Length > 0 && "=+-@\t".Contains(texto[0])) texto = "'" + texto;
        return texto.IndexOfAny([';', '"']) >= 0 ? "\"" + texto.Replace("\"", "\"\"") + "\"" : texto;
    }
}
