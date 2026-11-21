using VetSur.Web.Services;
using VetSur.Web.Services.Aprendizaje;
using Xunit;

namespace VetSur.Tests;

public sealed class ModelosEntrenados
{
    public ModelosClinicos Modelos { get; } = new();
    public ResumenModelos Resumen { get; }

    public ModelosEntrenados() => Resumen = Modelos.Entrenar(DatosSinteticos.Inasistencias(4000), 0, DatosSinteticos.Enfermedades(5000), 0);
}

public sealed class AprendizajeTests(ModelosEntrenados entrenados) : IClassFixture<ModelosEntrenados>
{
    private static PerfilClinico Perfil(string especie, string? raza, double edad, double peso, int[]? antecedentes = null, int mes = 5) =>
        new(especie, raza, "Macho", false, edad, peso, antecedentes ?? new int[CategoriasClinicas.Cantidad], mes);

    [Theory]
    [InlineData("Otitis externa bilateral", "Otitis")]
    [InlineData("Displasia de cadera", "Articular")]
    [InlineData("Enfermedad periodontal grado II", "Dental")]
    [InlineData("Gastroenteritis aguda con vómitos", "Gastrointestinal")]
    [InlineData("Cistitis idiopática felina", "Urinaria y renal")]
    [InlineData("Conjuntivitis", "Ocular")]
    [InlineData("Tos de las perreras", "Respiratoria")]
    public void ClasificaDiagnosticosEnGrupos(string diagnostico, string esperado) =>
        Assert.Equal(esperado, CategoriasClinicas.Nombres[CategoriasClinicas.Clasificar(diagnostico)!.Value]);

    [Theory]
    [InlineData("Control preventivo")]
    [InlineData("Control de rutina")]
    [InlineData("Revisión anual")]
    [InlineData("")]
    public void IgnoraConsultasSinEnfermedad(string diagnostico) => Assert.Null(CategoriasClinicas.Clasificar(diagnostico));

    [Fact]
    public void DatosSinteticosSonReproducibles()
    {
        var a = DatosSinteticos.Enfermedades(50, 7).Select(x => x.Categoria + x.Raza);
        var b = DatosSinteticos.Enfermedades(50, 7).Select(x => x.Categoria + x.Raza);
        Assert.Equal(a, b);
    }

    [Fact]
    public void SinEntrenamientoNoEntregaPredicciones()
    {
        var vacio = new ModelosClinicos();
        Assert.Null(vacio.Inasistencia(new(1, 10, 48, true, false)));
        Assert.Null(vacio.Enfermedades(Perfil("Canino", "Labrador", 5, 30)));
    }

    [Fact]
    public void ModeloDeInasistenciaSuperaElAzar()
    {
        Assert.True(entrenados.Resumen.Inasistencia.Auc > 0.65, $"AUC {entrenados.Resumen.Inasistencia.Auc}");
        Assert.True(entrenados.Resumen.Inasistencia.ReduccionLogLoss > 0);
    }

    [Fact]
    public void ConfirmacionYAntelacionCortaReducenElRiesgo()
    {
        var bajo = entrenados.Modelos.Inasistencia(new(2, 11, 24, true, false, 0, 4))!.Value;
        var alto = entrenados.Modelos.Inasistencia(new(6, 8, 24 * 30, false, true, 3, 4))!.Value;
        Assert.InRange(bajo, 0, 1);
        Assert.True(alto > bajo + 0.2, $"alto {alto:P0}, bajo {bajo:P0}");
    }

    [Fact]
    public async Task AdaptadorDeAgendaUsaElModelo()
    {
        var riesgo = await new ModeloDeRiesgoML(entrenados.Modelos).EstimarAsync(new(3, 9, 72, false, false), CancellationToken.None);
        Assert.NotNull(riesgo);
    }

    [Fact]
    public void ModeloDeEnfermedadesSuperaLaDistribucionBase()
    {
        var m = entrenados.Resumen.Enfermedad;
        Assert.True(m.ExactitudTop3 > 0.5, $"top-3 {m.ExactitudTop3}");
        Assert.True(m.ReduccionLogLoss > 0);
    }

    [Theory]
    [InlineData("Cocker spaniel", 13, "Otitis")]
    [InlineData("Rottweiler", 45, "Articular")]
    public void RazaOrientaLaPredisposicion(string raza, double peso, string esperado)
    {
        var top = entrenados.Modelos.Enfermedades(Perfil("Canino", raza, 5, peso))!;
        Assert.Equal(3, top.Count);
        Assert.Contains(top, x => x.Categoria == esperado);
        Assert.True(top[0].Probabilidad >= top[1].Probabilidad);
    }

    [Fact]
    public void AntecedentesAumentanLaRecurrencia()
    {
        var sin = Probabilidad(Perfil("Felino", "Mestizo", 6, 4.5), "Ocular");
        var antecedentes = new int[CategoriasClinicas.Cantidad];
        antecedentes[CategoriasClinicas.Indice("Ocular")] = 3;
        var con = Probabilidad(Perfil("Felino", "Mestizo", 6, 4.5, antecedentes), "Ocular");
        Assert.True(con > sin, $"con {con:P0}, sin {sin:P0}");
    }

    [Theory]
    [InlineData(1, "Verano")]
    [InlineData(3, "Verano")]
    [InlineData(4, "Otoño")]
    [InlineData(7, "Invierno")]
    [InlineData(9, "Invierno")]
    [InlineData(12, "Primavera")]
    public void AsignaLaEstacionDeLima(int mes, string esperada) => Assert.Equal(esperada, Temporada.Estacion(mes));

    [Fact]
    public void LaEstacionOrientaLaPredisposicion()
    {
        var invierno = Perfil("Canino", "Mestizo", 5, 14, mes: 8);
        var verano = Perfil("Canino", "Mestizo", 5, 14, mes: 2);
        Assert.True(Probabilidad(invierno, "Respiratoria") > Probabilidad(verano, "Respiratoria") + 0.03);
        Assert.True(Probabilidad(verano, "Dermatológica") > Probabilidad(invierno, "Dermatológica") + 0.03);
    }

    private double Probabilidad(PerfilClinico perfil, string categoria) =>
        entrenados.Modelos.Enfermedades(perfil, CategoriasClinicas.Cantidad)!.Single(x => x.Categoria == categoria).Probabilidad;
}
