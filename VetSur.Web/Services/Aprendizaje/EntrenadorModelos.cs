using Microsoft.EntityFrameworkCore;
using VetSur.Web.Data;
using VetSur.Web.Models;

namespace VetSur.Web.Services.Aprendizaje;

/// <summary>
/// Prepara los conjuntos de entrenamiento: combina el conjunto sintético de referencia con el historial real
/// de la clínica (citas cerradas y atenciones con diagnóstico reconocible). Solo usa atributos de agenda y del perfil
/// clínico; no extrae identificadores, datos de contacto ni texto libre.
/// </summary>
public sealed class EntrenadorModelos(IUnidadDeTrabajo datos, ModelosClinicos modelos, ILogger<EntrenadorModelos> log)
{
    public const int SinteticasInasistencia = 4000;
    public const int SinteticasEnfermedad = 5000;
    /// <summary>Cada fila real pesa más que una sintética para que el historial de la clínica domine conforme crece.</summary>
    public const float PesoReal = 3;

    public async Task<ResumenModelos> EntrenarAsync(CancellationToken cancellationToken = default)
    {
        var inasistencias = DatosSinteticos.Inasistencias(SinteticasInasistencia, ModelosClinicos.Semilla);
        var realesIn = await CitasRealesAsync(cancellationToken);
        inasistencias.AddRange(realesIn);

        var enfermedades = DatosSinteticos.Enfermedades(SinteticasEnfermedad, ModelosClinicos.Semilla);
        var realesEnf = await AtencionesRealesAsync(cancellationToken);
        enfermedades.AddRange(realesEnf);

        var resumen = await Task.Run(() => modelos.Entrenar(inasistencias, realesIn.Count, enfermedades, realesEnf.Count),
            cancellationToken);
        log.LogInformation("Modelos de ML entrenados en {Duracion} ms. Inasistencia AUC {Auc:0.000}; enfermedades top-3 {Top3:0.000}.",
            (int)resumen.Duracion.TotalMilliseconds, resumen.Inasistencia.Auc, resumen.Enfermedad.ExactitudTop3);
        return resumen;
    }

    private async Task<List<FilaInasistencia>> CitasRealesAsync(CancellationToken cancellationToken)
    {
        var cerradas = await datos.Repositorio<Cita>().Consulta.AsNoTracking()
            .Where(x => x.Estado == EstadoCita.Atendida || x.Estado == EstadoCita.Inasistencia)
            .Select(x => new { x.PacienteId, x.FechaHora, x.CreadaUtc, x.ConfirmadaUtc, x.CitaAnteriorId, x.Estado })
            .OrderBy(x => x.FechaHora).ToListAsync(cancellationToken);
        var filas = new List<FilaInasistencia>(cerradas.Count);
        var previas = new Dictionary<int, (int Citas, int Inasistencias)>();
        foreach (var c in cerradas)
        {
            var (citas, faltas) = previas.GetValueOrDefault(c.PacienteId);
            // La confirmación solo cuenta si ocurrió antes del turno, igual que en la inferencia.
            var confirmada = c.ConfirmadaUtc is DateTime confirmacion && confirmacion.AddHours(-5) < c.FechaHora;
            var d = new DatosRiesgoInasistencia((int)c.FechaHora.DayOfWeek, c.FechaHora.Hour,
                (c.FechaHora - c.CreadaUtc.AddHours(-5)).TotalHours, confirmada, c.CitaAnteriorId.HasValue, faltas, citas);
            var falto = c.Estado == EstadoCita.Inasistencia;
            filas.Add(FilaInasistencia.Desde(d, falto, PesoReal));
            previas[c.PacienteId] = (citas + 1, faltas + (falto ? 1 : 0));
        }
        return filas;
    }

    private async Task<List<FilaEnfermedad>> AtencionesRealesAsync(CancellationToken cancellationToken)
    {
        var atenciones = await datos.Repositorio<Atencion>().Consulta.AsNoTracking()
            .Select(x => new
            {
                x.PacienteId, x.FechaUtc, x.PesoKg, x.Diagnostico, Especie = x.Paciente.Especie.Nombre,
                Raza = x.Paciente.Raza != null ? x.Paciente.Raza.Nombre : null, x.Paciente.Sexo, x.Paciente.Esterilizado,
                x.Paciente.FechaNacimiento
            })
            .OrderBy(x => x.FechaUtc).ToListAsync(cancellationToken);
        var filas = new List<FilaEnfermedad>();
        var historial = new Dictionary<int, int[]>();
        foreach (var a in atenciones)
        {
            if (!historial.TryGetValue(a.PacienteId, out var antecedentes))
                historial[a.PacienteId] = antecedentes = new int[CategoriasClinicas.Cantidad];
            if (CategoriasClinicas.Clasificar(a.Diagnostico) is not int grupo) continue;
            var fechaLima = DateOnly.FromDateTime(a.FechaUtc.AddHours(-5));
            var perfil = new PerfilClinico(a.Especie, a.Raza, a.Sexo.ToString(), a.Esterilizado,
                EdadAnios(a.FechaNacimiento, fechaLima), (double)a.PesoKg, (int[])antecedentes.Clone(), fechaLima.Month);
            filas.Add(FilaEnfermedad.Desde(perfil, CategoriasClinicas.Nombres[grupo], PesoReal));
            antecedentes[grupo]++;
        }
        return filas;
    }

    public static double? EdadAnios(DateOnly? nacimiento, DateOnly fecha) =>
        nacimiento is DateOnly n && n <= fecha ? Math.Round((fecha.DayNumber - n.DayNumber) / 365.25, 1) : null;
}

/// <summary>
/// Entrena los modelos al iniciar el servidor, sin retrasar el arranque, y los vuelve a entrenar cada día para incorporar
/// las citas y atenciones nuevas de la clínica.
/// </summary>
public sealed class EntrenamientoPeriodico(IServiceScopeFactory fabrica, ILogger<EntrenamientoPeriodico> log) : BackgroundService
{
    public static readonly TimeSpan Intervalo = TimeSpan.FromHours(24);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Yield();
        using var temporizador = new PeriodicTimer(Intervalo);
        do
        {
            try
            {
                using var scope = fabrica.CreateScope();
                await scope.ServiceProvider.GetRequiredService<EntrenadorModelos>().EntrenarAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { return; }
            catch (Exception ex)
            {
                // Sin modelo, la agenda y la historia siguen operativas y simplemente omiten los indicadores.
                log.LogWarning(ex, "No se pudieron entrenar los modelos de aprendizaje automático.");
            }
        }
        while (await NoCanceladoAsync(temporizador, stoppingToken));
    }

    private static async Task<bool> NoCanceladoAsync(PeriodicTimer temporizador, CancellationToken token)
    {
        try { return await temporizador.WaitForNextTickAsync(token); }
        catch (OperationCanceledException) { return false; }
    }
}
