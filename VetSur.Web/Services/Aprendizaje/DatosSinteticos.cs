namespace VetSur.Web.Services.Aprendizaje;

/// <summary>
/// Conjunto de referencia sintético y reproducible. Permite arrancar los modelos sin datos reales y se combina con el
/// historial de la clínica cuando existe. Las tendencias por raza siguen predisposiciones descritas en la literatura
/// veterinaria (otitis en cocker, displasia en labrador y rottweiler, pancreatitis y urolitiasis en schnauzer, etc.),
/// pero las proporciones son ilustrativas y deben reemplazarse por datos de la clínica antes de un uso real.
/// </summary>
public static class DatosSinteticos
{
    private const int Dermatologica = 0, Otitis = 1, Gastro = 2, Articular = 3, Dental = 4, Cardiaca = 5,
        Urinaria = 6, Endocrina = 7, Respiratoria = 8, Ocular = 9;

    private sealed record PerfilRaza(string Especie, string Raza, double Frecuencia, double PesoMedio, (int Grupo, double Efecto)[] Efectos);

    private static readonly Dictionary<string, (double Frecuencia, double EdadMaxima, double[] Base)> Especies = new()
    {
        ["Canino"] = (0.55, 15, [1.0, 0.6, 1.0, 0.4, 0.5, 0.0, 0.0, 0.2, 0.2, 0.2]),
        ["Felino"] = (0.30, 18, [0.4, 0.0, 0.8, -0.5, 0.8, 0.0, 0.9, 0.1, 0.5, 0.3]),
        ["Conejo"] = (0.05, 10, [0.2, 0.0, 1.0, -0.8, 1.6, -1.5, 0.1, -1.0, 0.8, 0.2]),
        ["Cuy"] = (0.04, 7, [0.8, -0.5, 0.8, -0.8, 1.2, -1.5, 0.2, -1.0, 1.0, 0.0]),
        ["Hámster"] = (0.02, 3, [1.0, -0.5, 1.0, -1.0, 0.8, -1.0, -0.5, -0.5, 0.5, 0.0]),
        ["Ave"] = (0.03, 10, [0.8, -1.5, 0.8, -0.5, -1.0, -1.0, -0.5, 0.0, 1.4, 0.2]),
        ["Tortuga"] = (0.01, 30, [0.6, -1.5, 0.4, -1.0, -1.0, -1.5, -0.5, -0.5, 1.2, 1.0])
    };

    private static readonly PerfilRaza[] Razas =
    [
        new("Canino", "Mestizo", 0.40, 14, []),
        new("Canino", "Schnauzer miniatura", 0.13, 7, [(Gastro, 1.2), (Urinaria, 1.0), (Endocrina, 0.8), (Ocular, 0.4)]),
        new("Canino", "Cocker spaniel", 0.12, 13, [(Otitis, 1.6), (Ocular, 0.9), (Dermatologica, 0.6)]),
        new("Canino", "Labrador", 0.14, 30, [(Articular, 1.4), (Endocrina, 1.0), (Dermatologica, 0.5), (Otitis, 0.4)]),
        new("Canino", "Poodle", 0.13, 6, [(Dental, 1.3), (Ocular, 0.8), (Articular, 0.6), (Endocrina, 0.5)]),
        new("Canino", "Rottweiler", 0.08, 45, [(Articular, 1.5), (Cardiaca, 1.0)]),
        new("Felino", "Mestizo", 0.45, 4.5, []),
        new("Felino", "Común europeo", 0.25, 4.5, [(Urinaria, 0.3)]),
        new("Felino", "Siamés", 0.15, 4.0, [(Respiratoria, 1.2), (Dental, 0.6), (Ocular, 0.5)]),
        new("Felino", "Persa", 0.15, 4.2, [(Urinaria, 1.2), (Ocular, 1.0), (Respiratoria, 0.8), (Dermatologica, 0.4)]),
        new("Conejo", "Enano", 0.55, 1.2, [(Dental, 0.6)]),
        new("Conejo", "Belier", 0.45, 2.2, [(Otitis, 1.4), (Dental, 0.4)]),
        new("Cuy", "Peruana", 0.55, 1.0, []),
        new("Cuy", "Andina", 0.45, 1.3, [(Dermatologica, 0.4)]),
        new("Hámster", "Sirio", 0.6, 0.15, []),
        new("Hámster", "Ruso", 0.4, 0.05, [(Endocrina, 0.8)]),
        new("Ave", "Canario", 0.5, 0.05, [(Dermatologica, 0.5)]),
        new("Ave", "Periquito", 0.5, 0.05, [(Respiratoria, 0.3), (Endocrina, 0.5)]),
        new("Tortuga", "Orejas rojas", 1.0, 0.6, [(Ocular, 0.4)])
    ];

    /// <summary>Tendencias estacionales ilustrativas: verano favorece piel, oídos y digestivo; invierno, respiratorio y articular.</summary>
    private static readonly Dictionary<string, (int Grupo, double Efecto)[]> EfectosEstacion = new()
    {
        ["Verano"] = [(Dermatologica, 0.7), (Otitis, 0.5), (Gastro, 0.4), (Respiratoria, -0.4)],
        ["Otoño"] = [(Respiratoria, 0.3), (Articular, 0.1)],
        ["Invierno"] = [(Respiratoria, 0.9), (Articular, 0.4), (Dermatologica, -0.4), (Otitis, -0.2)],
        ["Primavera"] = [(Dermatologica, 0.4), (Ocular, 0.5), (Respiratoria, 0.2)]
    };

    public static List<FilaEnfermedad> Enfermedades(int cantidad, int semilla = 2026)
    {
        var azar = new Random(semilla);
        var filas = new List<FilaEnfermedad>(cantidad);
        var nombres = CategoriasClinicas.Nombres;
        while (filas.Count < cantidad)
        {
            var especie = Elegir(azar, Especies.Keys.ToArray(), Especies.Values.Select(x => x.Frecuencia).ToArray());
            var opciones = Razas.Where(x => x.Especie == especie).ToArray();
            var raza = Elegir(azar, opciones, opciones.Select(x => x.Frecuencia).ToArray());
            var (_, edadMaxima, baseLogits) = Especies[especie];
            var edad = Math.Round(Math.Max(0.1, edadMaxima * Math.Pow(azar.NextDouble(), 1.3)), 1);
            var macho = azar.NextDouble() < 0.5;
            var esterilizado = especie is "Canino" or "Felino" or "Conejo" && edad > 0.8 && azar.NextDouble() < 0.55;
            var sobrepeso = Normal(azar);
            var pesoKg = Math.Max(0.02, raza.PesoMedio * (1 + 0.15 * sobrepeso) * Math.Min(1, 0.35 + edad));

            var logits = (double[])baseLogits.Clone();
            foreach (var (grupo, efecto) in raza.Efectos) logits[grupo] += efecto;
            var etapa = FilaEnfermedad.EtapaDeVida(especie, edad);
            if (etapa == "Senior")
            {
                logits[Dental] += 0.8; logits[Cardiaca] += 1.0; logits[Urinaria] += 0.6;
                logits[Endocrina] += 0.6; logits[Articular] += 0.6; logits[Gastro] -= 0.3;
            }
            else if (etapa == "Joven")
            {
                logits[Gastro] += 0.9; logits[Dermatologica] += 0.3; logits[Articular] -= 0.6;
                logits[Cardiaca] -= 1.0; logits[Dental] -= 1.0; logits[Endocrina] -= 0.8;
            }
            if (esterilizado) { logits[Endocrina] += 0.4; logits[Urinaria] += 0.2; }
            // Estacionalidad de Lima: calor y humedad en verano, frío húmedo en invierno, pólenes en primavera.
            var mes = 1 + azar.Next(12);
            foreach (var (grupo, efecto) in EfectosEstacion[Temporada.Estacion(mes)]) logits[grupo] += efecto;
            if (especie == "Felino" && macho) logits[Urinaria] += 0.4;
            if (sobrepeso > 1) { logits[Endocrina] += 0.7; logits[Articular] += 0.4; }
            // Variación individual: hace que el historial aporte información más allá de la raza.
            for (var i = 0; i < logits.Length; i++) logits[i] += 0.5 * Normal(azar);

            var individual = Softmax(logits);
            var antecedentes = new int[CategoriasClinicas.Cantidad];
            var previas = Poisson(azar, Math.Min(6, 0.6 + edad / edadMaxima * 5));
            for (var i = 0; i < previas; i++) antecedentes[Elegir(azar, individual)]++;

            // La recurrencia de un problema ya diagnosticado aumenta su probabilidad en la siguiente consulta.
            var proxima = (double[])logits.Clone();
            for (var i = 0; i < proxima.Length; i++) proxima[i] += 0.7 * antecedentes[i];
            var categoria = nombres[Elegir(azar, Softmax(proxima))];

            var perfil = new PerfilClinico(especie, raza.Raza, macho ? "Macho" : "Hembra", esterilizado, edad, pesoKg, antecedentes, mes);
            filas.Add(FilaEnfermedad.Desde(perfil, categoria));
        }
        return filas;
    }

    public static List<FilaInasistencia> Inasistencias(int cantidad, int semilla = 2026)
    {
        var azar = new Random(semilla);
        var filas = new List<FilaInasistencia>(cantidad);
        var dias = new[] { DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday,
            DayOfWeek.Saturday, DayOfWeek.Sunday };
        var pesosDia = new[] { 1.0, 1.0, 1.0, 1.0, 1.0, 1.2, 0.4 };
        while (filas.Count < cantidad)
        {
            var dia = Elegir(azar, dias, pesosDia);
            var hora = 8 + azar.Next(dia == DayOfWeek.Sunday ? 5 : 12);
            var diasAntelacion = Math.Clamp(-Math.Log(1 - azar.NextDouble()) * 5, 0.05, 60);
            var confirmada = azar.NextDouble() < 0.45;
            var reprogramada = azar.NextDouble() < 0.12;
            var propension = 0.7 * Normal(azar);
            var previas = Poisson(azar, 2.5);
            var inasistencias = 0;
            for (var i = 0; i < previas; i++) if (azar.NextDouble() < Sigmoide(-1.6 + propension)) inasistencias++;

            var logit = -2.1 + 0.55 * Math.Log(1 + diasAntelacion) - 1.2 * (confirmada ? 1 : 0) + 0.5 * (reprogramada ? 1 : 0)
                + (hora <= 8 ? 0.45 : 0) + (hora >= 18 ? 0.35 : 0) + (dia == DayOfWeek.Saturday ? 0.4 : 0)
                + (dia == DayOfWeek.Monday ? 0.2 : 0) + propension;
            var datos = new DatosRiesgoInasistencia((int)dia, hora, diasAntelacion * 24, confirmada, reprogramada, inasistencias, previas);
            filas.Add(FilaInasistencia.Desde(datos, azar.NextDouble() < Sigmoide(logit)));
        }
        return filas;
    }

    private static double Sigmoide(double x) => 1 / (1 + Math.Exp(-x));

    private static double[] Softmax(double[] logits)
    {
        var maximo = logits.Max();
        var exp = logits.Select(x => Math.Exp(x - maximo)).ToArray();
        var suma = exp.Sum();
        return exp.Select(x => x / suma).ToArray();
    }

    private static double Normal(Random azar) =>
        Math.Sqrt(-2 * Math.Log(1 - azar.NextDouble())) * Math.Cos(2 * Math.PI * azar.NextDouble());

    private static int Poisson(Random azar, double lambda)
    {
        var limite = Math.Exp(-lambda);
        var k = 0;
        for (var p = azar.NextDouble(); p > limite; p *= azar.NextDouble()) k++;
        return k;
    }

    private static int Elegir(Random azar, double[] pesos)
    {
        var objetivo = azar.NextDouble() * pesos.Sum();
        for (var i = 0; i < pesos.Length; i++)
        {
            objetivo -= pesos[i];
            if (objetivo <= 0) return i;
        }
        return pesos.Length - 1;
    }

    private static T Elegir<T>(Random azar, T[] opciones, double[] pesos) => opciones[Elegir(azar, pesos)];
}
