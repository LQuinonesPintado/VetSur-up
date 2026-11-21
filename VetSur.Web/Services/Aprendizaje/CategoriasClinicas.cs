using System.Globalization;
using System.Text;

namespace VetSur.Web.Services.Aprendizaje;

/// <summary>
/// Catálogo cerrado de grupos de enfermedad que usa el modelo de predisposición. El diagnóstico se guarda como
/// texto libre, por lo que cada atención se asigna a un grupo mediante palabras clave normalizadas.
/// </summary>
public static class CategoriasClinicas
{
    public sealed record Categoria(string Nombre, string Descripcion, string[] Claves);

    public static IReadOnlyList<Categoria> Todas { get; } =
    [
        new("Dermatológica", "Dermatitis, alergias cutáneas, sarna o pioderma",
            ["dermat", "atopi", "alergia cutanea", "prurito", "sarna", "pioderm", "alopecia", "hongo", "tina", "pulga", "piel", "pluma", "caparazon"]),
        new("Otitis", "Infecciones e inflamación del oído",
            ["otitis", "oido", "auricular", "conducto auditivo"]),
        new("Gastrointestinal", "Gastroenteritis, pancreatitis o parasitosis intestinal",
            ["gastro", "diarrea", "vomito", "pancreat", "colitis", "enteritis", "parasit", "estasis", "estrenimiento", "intestin"]),
        new("Articular", "Displasia, artrosis, luxaciones o lesiones de ligamentos",
            ["displasia", "artros", "artritis", "luxacion", "ligamento", "cojera", "articul", "cadera", "rodilla", "columna"]),
        new("Dental", "Enfermedad periodontal, sarro o maloclusión",
            ["dental", "periodont", "sarro", "gingiv", "diente", "maloclusion", "incisivo", "tartaro"]),
        new("Cardíaca", "Soplos, cardiomiopatías e insuficiencia cardíaca",
            ["card", "soplo", "corazon", "valvul", "arritmia"]),
        new("Urinaria y renal", "Cistitis, urolitiasis o enfermedad renal",
            ["cistitis", "urolit", "calculo", "renal", "rinon", "urinari", "vejiga", "nefr", "poliquist"]),
        new("Endocrina y metabólica", "Obesidad, diabetes, hipotiroidismo o Cushing",
            ["obesidad", "sobrepeso", "diabet", "tiroid", "cushing", "endocrin", "metabol", "hiperlipid"]),
        new("Respiratoria", "Rinitis, traqueobronquitis, asma o neumonía",
            ["respirat", "tos", "traque", "bronq", "rinitis", "neumon", "asma", "braquicefal", "estornud"]),
        new("Ocular", "Conjuntivitis, cataratas o úlceras corneales",
            ["ocular", "conjuntiv", "catarata", "cornea", "ojo", "glaucoma", "queratit", "epifora"])
    ];

    public static int Cantidad => Todas.Count;

    public static IReadOnlyList<string> Nombres { get; } = Todas.Select(x => x.Nombre).ToArray();

    /// <summary>Devuelve el índice del grupo de enfermedad o null cuando el texto no corresponde a una enfermedad del catálogo.</summary>
    public static int? Clasificar(string? diagnostico)
    {
        if (string.IsNullOrWhiteSpace(diagnostico)) return null;
        var texto = " " + Normalizar(diagnostico) + " ";
        for (var i = 0; i < Todas.Count; i++)
            if (Todas[i].Claves.Any(clave => Contiene(texto, clave))) return i;
        return null;
    }

    public static int Indice(string nombre)
    {
        for (var i = 0; i < Todas.Count; i++) if (Todas[i].Nombre == nombre) return i;
        throw new ArgumentOutOfRangeException(nameof(nombre), nombre, "Categoría desconocida.");
    }

    private static bool Contiene(string texto, string clave) =>
        // Las claves cortas exigen la palabra completa; las demás, el inicio de una palabra ("rutina" no activa "tina").
        texto.Contains(clave.Length <= 3 ? " " + clave + " " : " " + clave, StringComparison.Ordinal);

    public static string Normalizar(string valor)
    {
        var descompuesto = valor.ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(descompuesto.Length);
        foreach (var c in descompuesto)
        {
            var tipo = CharUnicodeInfo.GetUnicodeCategory(c);
            if (tipo == UnicodeCategory.NonSpacingMark) continue;
            sb.Append(char.IsLetterOrDigit(c) ? c : ' ');
        }
        return sb.ToString();
    }
}
