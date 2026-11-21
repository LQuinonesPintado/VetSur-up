using System.Diagnostics;
using Microsoft.ML;
using Microsoft.ML.Data;

namespace VetSur.Web.Services.Aprendizaje;

/// <summary>
/// Contiene los dos modelos de ML.NET entrenados en memoria:
/// regresión logística binaria para la inasistencia y regresión logística multinomial (máxima entropía)
/// para la predisposición a grupos de enfermedad. Mientras no exista un entrenamiento válido, ambas consultas devuelven null.
/// </summary>
public sealed class ModelosClinicos
{
    public const int Semilla = 2026;

    private sealed record Estado(ResumenModelos Resumen,
        PredictionEngine<FilaInasistencia, PrediccionInasistencia> Inasistencia,
        PredictionEngine<FilaEnfermedad, PrediccionEnfermedad> Enfermedad, string[] Categorias);

    private readonly object candado = new();
    private Estado? estado;

    public ResumenModelos? Resumen => estado?.Resumen;
    public bool Disponible => estado is not null;

    public double? Inasistencia(DatosRiesgoInasistencia datos)
    {
        var actual = estado;
        if (actual is null) return null;
        float probabilidad;
        lock (actual.Inasistencia) probabilidad = actual.Inasistencia.Predict(FilaInasistencia.Desde(datos)).Probability;
        return float.IsFinite(probabilidad) ? Math.Clamp(probabilidad, 0, 1) : null;
    }

    public IReadOnlyList<Predisposicion>? Enfermedades(PerfilClinico perfil, int cuantas = 3)
    {
        var actual = estado;
        if (actual is null) return null;
        float[] puntajes;
        lock (actual.Enfermedad) puntajes = actual.Enfermedad.Predict(FilaEnfermedad.Desde(perfil)).Score;
        if (puntajes.Length != actual.Categorias.Length || puntajes.Any(x => !float.IsFinite(x))) return null;
        return actual.Categorias.Select((nombre, i) =>
            {
                var indice = CategoriasClinicas.Indice(nombre);
                return new Predisposicion(nombre, CategoriasClinicas.Todas[indice].Descripcion, puntajes[i],
                    indice < perfil.Antecedentes.Length ? perfil.Antecedentes[indice] : 0);
            })
            .OrderByDescending(x => x.Probabilidad).Take(cuantas).ToList();
    }

    /// <summary>Entrena, evalúa con una partición reservada del 20 % y publica los modelos ajustados con todos los datos.</summary>
    public ResumenModelos Entrenar(IReadOnlyList<FilaInasistencia> inasistencias, int realesInasistencia,
        IReadOnlyList<FilaEnfermedad> enfermedades, int realesEnfermedad)
    {
        var reloj = Stopwatch.StartNew();
        var ml = new MLContext(Semilla);

        var datosIn = ml.Data.LoadFromEnumerable(inasistencias);
        var tuberiaIn = ml.Transforms.Categorical.OneHotEncoding([
                new InputOutputColumnPair("DiaOh", nameof(FilaInasistencia.DiaSemana)),
                new InputOutputColumnPair("HoraOh", nameof(FilaInasistencia.Hora))])
            .Append(ml.Transforms.Concatenate("Numericas", nameof(FilaInasistencia.LogDiasAntelacion),
                nameof(FilaInasistencia.Confirmada), nameof(FilaInasistencia.Reprogramada),
                nameof(FilaInasistencia.InasistenciasPrevias), nameof(FilaInasistencia.CitasPrevias)))
            .Append(ml.Transforms.NormalizeMeanVariance("Numericas"))
            .Append(ml.Transforms.Concatenate("Features", "DiaOh", "HoraOh", "Numericas"))
            .Append(ml.BinaryClassification.Trainers.LbfgsLogisticRegression(nameof(FilaInasistencia.Inasistio), "Features",
                nameof(FilaInasistencia.Peso), l2Regularization: 0.1f));
        var particionIn = ml.Data.TrainTestSplit(datosIn, 0.2, seed: Semilla);
        var evaluacionIn = ml.BinaryClassification.Evaluate(
            tuberiaIn.Fit(particionIn.TrainSet).Transform(particionIn.TestSet), nameof(FilaInasistencia.Inasistio));
        var modeloIn = tuberiaIn.Fit(datosIn);

        var datosEnf = ml.Data.LoadFromEnumerable(enfermedades);
        var tuberiaEnf = ml.Transforms.Conversion.MapValueToKey("Label", nameof(FilaEnfermedad.Categoria))
            .Append(ml.Transforms.Categorical.OneHotEncoding([
                new InputOutputColumnPair("EspecieOh", nameof(FilaEnfermedad.Especie)),
                new InputOutputColumnPair("RazaOh", nameof(FilaEnfermedad.Raza)),
                new InputOutputColumnPair("SexoOh", nameof(FilaEnfermedad.Sexo)),
                new InputOutputColumnPair("EtapaOh", nameof(FilaEnfermedad.Etapa)),
                new InputOutputColumnPair("EstacionOh", nameof(FilaEnfermedad.Estacion))]))
            .Append(ml.Transforms.Concatenate("Numericas", nameof(FilaEnfermedad.Esterilizado), nameof(FilaEnfermedad.Edad),
                nameof(FilaEnfermedad.LogPeso), nameof(FilaEnfermedad.Historial), nameof(FilaEnfermedad.TotalAtenciones),
                nameof(FilaEnfermedad.MesSeno), nameof(FilaEnfermedad.MesCoseno)))
            .Append(ml.Transforms.NormalizeMeanVariance("Numericas"))
            .Append(ml.Transforms.Concatenate("Features", "EspecieOh", "RazaOh", "SexoOh", "EtapaOh", "EstacionOh", "Numericas"))
            .Append(ml.MulticlassClassification.Trainers.LbfgsMaximumEntropy("Label", "Features", nameof(FilaEnfermedad.Peso),
                l2Regularization: 0.1f));
        var particionEnf = ml.Data.TrainTestSplit(datosEnf, 0.2, seed: Semilla);
        var evaluacionEnf = ml.MulticlassClassification.Evaluate(
            tuberiaEnf.Fit(particionEnf.TrainSet).Transform(particionEnf.TestSet), "Label", topKPredictionCount: 3);
        var modeloEnf = tuberiaEnf.Fit(datosEnf);

        VBuffer<ReadOnlyMemory<char>> nombres = default;
        modeloEnf.GetOutputSchema(datosEnf.Schema)["Score"].GetSlotNames(ref nombres);
        var categorias = nombres.DenseValues().Select(x => x.ToString()).ToArray();

        var resumen = new ResumenModelos(DateTime.UtcNow, reloj.Elapsed,
            new MetricasInasistencia(inasistencias.Count, realesInasistencia,
                inasistencias.Count(x => x.Inasistio) / (double)Math.Max(1, inasistencias.Count),
                evaluacionIn.AreaUnderRocCurve, evaluacionIn.AreaUnderPrecisionRecallCurve, evaluacionIn.F1Score,
                evaluacionIn.LogLoss, evaluacionIn.LogLossReduction),
            new MetricasEnfermedad(enfermedades.Count, realesEnfermedad, evaluacionEnf.MicroAccuracy, evaluacionEnf.MacroAccuracy,
                evaluacionEnf.TopKAccuracy, evaluacionEnf.LogLoss, evaluacionEnf.LogLossReduction));

        var nuevo = new Estado(resumen,
            ml.Model.CreatePredictionEngine<FilaInasistencia, PrediccionInasistencia>(modeloIn),
            ml.Model.CreatePredictionEngine<FilaEnfermedad, PrediccionEnfermedad>(modeloEnf), categorias);
        lock (candado) estado = nuevo;
        return resumen;
    }
}
