using Microsoft.ML.Data;

namespace VetSur.Web.Services.Aprendizaje;

/// <summary>Fila de entrenamiento e inferencia del modelo de inasistencia.</summary>
public sealed class FilaInasistencia
{
    public string DiaSemana { get; set; } = "";
    public string Hora { get; set; } = "";
    public float LogDiasAntelacion { get; set; }
    public float Confirmada { get; set; }
    public float Reprogramada { get; set; }
    public float InasistenciasPrevias { get; set; }
    public float CitasPrevias { get; set; }
    public bool Inasistio { get; set; }
    public float Peso { get; set; } = 1;

    public static FilaInasistencia Desde(DatosRiesgoInasistencia d, bool inasistio = false, float peso = 1) => new()
    {
        DiaSemana = ((DayOfWeek)d.DiaSemana).ToString(),
        Hora = d.HoraLocal.ToString("00"),
        LogDiasAntelacion = (float)Math.Log(1 + Math.Max(0, d.HorasDeAntelacion) / 24.0),
        Confirmada = d.Confirmada ? 1 : 0,
        Reprogramada = d.ProcedeDeReprogramacion ? 1 : 0,
        InasistenciasPrevias = d.InasistenciasPrevias,
        CitasPrevias = d.CitasPrevias,
        Inasistio = inasistio,
        Peso = peso
    };
}

public sealed class PrediccionInasistencia
{
    public float Probability { get; set; }
}

/// <summary>Perfil clínico de un paciente en el momento de la predicción. <paramref name="Mes"/> es el mes de la consulta (1–12).</summary>
public sealed record PerfilClinico(string Especie, string? Raza, string Sexo, bool Esterilizado, double? EdadAnios,
    double PesoKg, int[] Antecedentes, int Mes);

/// <summary>Estaciones de Lima (hemisferio sur) agrupadas por mes calendario.</summary>
public static class Temporada
{
    public static readonly string[] Estaciones = ["Verano", "Otoño", "Invierno", "Primavera"];

    /// <summary>Enero–marzo verano, abril–junio otoño, julio–setiembre invierno y octubre–diciembre primavera.</summary>
    public static string Estacion(int mes) => mes is >= 1 and <= 12 ? Estaciones[(mes - 1) / 3] : "Sin dato";

    /// <summary>Mes representativo de cada estación, usado para comparar estaciones con el mismo perfil.</summary>
    public static int MesCentral(string estacion) => Array.IndexOf(Estaciones, estacion) * 3 + 2;
}

/// <summary>Fila de entrenamiento e inferencia del modelo de predisposición a enfermedades.</summary>
public sealed class FilaEnfermedad
{
    public const int Grupos = 10;

    public string Especie { get; set; } = "";
    public string Raza { get; set; } = "";
    public string Sexo { get; set; } = "";
    public string Etapa { get; set; } = "";
    public string Estacion { get; set; } = "";
    /// <summary>Codificación cíclica del mes: diciembre y enero quedan cerca.</summary>
    public float MesSeno { get; set; }
    public float MesCoseno { get; set; }
    public float Esterilizado { get; set; }
    public float Edad { get; set; }
    public float LogPeso { get; set; }
    [VectorType(Grupos)] public float[] Historial { get; set; } = new float[Grupos];
    public float TotalAtenciones { get; set; }
    public string Categoria { get; set; } = "";
    public float Peso { get; set; } = 1;

    public static FilaEnfermedad Desde(PerfilClinico p, string categoria = "", float peso = 1)
    {
        var historial = new float[Grupos];
        for (var i = 0; i < Grupos && i < p.Antecedentes.Length; i++) historial[i] = (float)Math.Log(1 + p.Antecedentes[i]);
        return new FilaEnfermedad
        {
            Especie = p.Especie,
            Raza = p.Especie + "|" + (string.IsNullOrWhiteSpace(p.Raza) ? "Sin raza" : p.Raza),
            Sexo = p.Sexo,
            Etapa = EtapaDeVida(p.Especie, p.EdadAnios),
            Estacion = Temporada.Estacion(p.Mes),
            MesSeno = (float)Math.Sin(2 * Math.PI * (p.Mes - 1) / 12),
            MesCoseno = (float)Math.Cos(2 * Math.PI * (p.Mes - 1) / 12),
            Esterilizado = p.Esterilizado ? 1 : 0,
            Edad = (float)(p.EdadAnios ?? 4),
            LogPeso = (float)Math.Log(Math.Max(0.01, p.PesoKg)),
            Historial = historial,
            TotalAtenciones = (float)Math.Log(1 + p.Antecedentes.Sum()),
            Categoria = categoria,
            Peso = peso
        };
    }

    public static string EtapaDeVida(string especie, double? edad)
    {
        if (edad is not double anios) return "Sin dato";
        var (joven, senior) = especie switch
        {
            "Canino" => (1.0, 7.0),
            "Felino" => (1.0, 10.0),
            "Conejo" => (0.5, 5.0),
            "Cuy" => (0.4, 4.0),
            "Hámster" => (0.25, 1.5),
            "Ave" => (0.5, 6.0),
            "Tortuga" => (2.0, 25.0),
            _ => (1.0, 7.0)
        };
        return anios < joven ? "Joven" : anios >= senior ? "Senior" : "Adulto";
    }
}

public sealed class PrediccionEnfermedad
{
    public float[] Score { get; set; } = [];
}

/// <summary>Probabilidad estimada de que el próximo problema clínico del paciente pertenezca a un grupo.</summary>
public sealed record Predisposicion(string Categoria, string Descripcion, double Probabilidad, int Antecedentes);

public sealed record MetricasInasistencia(int Filas, int Reales, double TasaBase, double Auc, double PrAuc, double F1,
    double LogLoss, double ReduccionLogLoss);

public sealed record MetricasEnfermedad(int Filas, int Reales, double ExactitudMicro, double ExactitudMacro, double ExactitudTop3,
    double LogLoss, double ReduccionLogLoss);

public sealed record ResumenModelos(DateTime EntrenadoUtc, TimeSpan Duracion, MetricasInasistencia Inasistencia,
    MetricasEnfermedad Enfermedad);
