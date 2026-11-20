using VetSur.Web.Models;
using VetSur.Web.Services;
using Xunit;

namespace VetSur.Tests;

public sealed class ReglasTests
{
    [Theory]
    [InlineData(Documento.DNI, "00012345", true)]
    [InlineData(Documento.DNI, "1234567", false)]
    [InlineData(Documento.CE, "001234567890", true)]
    [InlineData(Documento.CE, "00A234567", false)]
    [InlineData(Documento.Pasaporte, "P01345", true)]
    public void ValidaDocumentoPorTipo(Documento tipo, string numero, bool esperado) =>
        Assert.Equal(esperado, Reglas.DocumentoValido(tipo, numero));

    [Theory]
    [InlineData("912345678", true)]
    [InlineData("812345678", false)]
    [InlineData("9123456780", false)]
    public void ValidaCelular(string numero, bool esperado) => Assert.Equal(esperado, Reglas.CelularValido(numero));

    [Theory]
    [InlineData(null, true)]
    [InlineData("000000000000001", true)]
    [InlineData("10000000000000A", false)]
    public void ValidaMicrochipOpcional(string? chip, bool esperado) => Assert.Equal(esperado, Reglas.ChipValido(chip));

    [Fact]
    public void ValidaPrecisionesYRangosClinicos()
    {
        Assert.True(Reglas.PesoValido(0.05m));
        Assert.True(Reglas.PesoValido(150m));
        Assert.False(Reglas.PesoValido(0.04m));
        Assert.False(Reglas.PesoValido(150.01m));
        Assert.False(Reglas.PesoValido(9.001m));
        Assert.True(Reglas.TemperaturaValida(35m));
        Assert.True(Reglas.TemperaturaValida(43m));
        Assert.False(Reglas.TemperaturaValida(43.01m));
        Assert.False(Reglas.TemperaturaValida(34.99m));
    }

    [Theory]
    [InlineData(22, 7, 30, false)]
    [InlineData(22, 8, 0, true)]
    [InlineData(22, 12, 30, true)]
    [InlineData(22, 13, 0, false)]
    [InlineData(23, 8, 15, false)]
    [InlineData(23, 19, 30, true)]
    [InlineData(23, 20, 0, false)]
    public void RespetaBloquesYHorarioDeDomingo(int dia, int h, int m, bool esperado) =>
        Assert.Equal(esperado, Reglas.DentroDeHorario(new DateOnly(2026, 11, dia), new TimeOnly(h, m)));

    [Theory]
    [InlineData(-30, false)]
    [InlineData(-1, true)]
    [InlineData(0, true)]
    [InlineData(29, true)]
    [InlineData(30, false)]
    public void DistingueCruceDeTurnoAdyacente(int minutos, bool esperado)
    {
        var turno = new DateTime(2026, 11, 23, 8, 30, 0);
        Assert.Equal(esperado, Reglas.SeCruzan(turno, turno.AddMinutes(minutos)));
    }

    [Theory]
    [InlineData(EstadoCita.Programada, EstadoCita.Confirmada, -1, true)]
    [InlineData(EstadoCita.Programada, EstadoCita.Confirmada, 1, false)]
    [InlineData(EstadoCita.Confirmada, EstadoCita.Inasistencia, 29, false)]
    [InlineData(EstadoCita.Confirmada, EstadoCita.Inasistencia, 30, true)]
    [InlineData(EstadoCita.Atendida, EstadoCita.Cancelada, 30, false)]
    [InlineData(EstadoCita.Reprogramada, EstadoCita.Confirmada, -60, false)]
    [InlineData(EstadoCita.Confirmada, EstadoCita.Atendida, 0, false)]
    public void ControlaTransicionesDeAgenda(EstadoCita inicial, EstadoCita destino, int minutos, bool esperado)
    {
        var turno = new DateTime(2026, 11, 23, 8, 30, 0);
        Assert.Equal(esperado, Reglas.PuedeCambiarCita(inicial, destino, turno, turno.AddMinutes(minutos)));
    }

    [Fact]
    public void FallecidoEsEstadoFinal()
    {
        Assert.True(Reglas.PuedeCambiarPaciente(EstadoPaciente.Inactivo, EstadoPaciente.Activo));
        Assert.True(Reglas.PuedeCambiarPaciente(EstadoPaciente.Activo, EstadoPaciente.Fallecido));
        Assert.False(Reglas.PuedeCambiarPaciente(EstadoPaciente.Fallecido, EstadoPaciente.Activo));
    }

    [Fact]
    public async Task AdaptadorDePrimeraEntregaOmitePrediccion() =>
        Assert.Null(await new SinModeloDeRiesgo().EstimarAsync(new(1, 8, 25, true, false), CancellationToken.None));
}
