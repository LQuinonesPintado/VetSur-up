using VetSur.Web.Models;
using VetSur.Web.Services;
using Xunit;

namespace VetSur.Tests;

public sealed class ReportesTests
{
    private static Cita Cita(EstadoCita estado, bool confirmada = false) =>
        new() { Estado = estado, ConfirmadaUtc = confirmada ? DateTime.UtcNow : null };

    [Fact]
    public void CalculaTasasSobreCitasCerradasYTotales()
    {
        var tasas = Tasas.Desde([
            Cita(EstadoCita.Atendida, true), Cita(EstadoCita.Atendida), Cita(EstadoCita.Atendida),
            Cita(EstadoCita.Inasistencia), Cita(EstadoCita.Cancelada), Cita(EstadoCita.Reprogramada),
            Cita(EstadoCita.Programada), Cita(EstadoCita.Confirmada, true)
        ]);
        Assert.Equal(8, tasas.Total);
        Assert.Equal(0.75, tasas.Asistencia, 3);
        Assert.Equal(0.25, tasas.Inasistencia, 3);
        Assert.Equal(0.125, tasas.Cancelacion, 3);
        Assert.Equal(0.125, tasas.Reprogramacion, 3);
        Assert.Equal(0.25, tasas.Confirmacion, 3);
        Assert.Equal(2, tasas.Abiertas);
    }

    [Fact]
    public void SinCitasLasTasasNoSeInventan() => Assert.True(double.IsNaN(Tasas.Desde([]).Asistencia));

    [Fact]
    public void RotacionCalculaRetornoYCrecimiento()
    {
        var r = new Rotacion(Ingresos: 5, Bajas: 2, ActivosHoy: 18, PropietariosNuevos: 3, Atendidos: 10, Nuevos: 4, Recurrentes: 6, Atenciones: 15);
        Assert.Equal(3, r.CrecimientoNeto);
        Assert.Equal(0.6, r.TasaRetorno, 3);
        Assert.Equal(0.1, r.TasaBaja, 3);
        Assert.Equal(1.5, r.VisitasPorPaciente, 3);
    }

    [Fact]
    public void OcupacionUsaLosTurnosDisponibles() =>
        Assert.Equal(0.25, new CargaVeterinario("Vet", true, 7, 5, 1, 6, 24).Ocupacion, 3);

    [Theory]
    [InlineData("Rocky", "Rocky")]
    [InlineData("=1+1", "'=1+1")]
    [InlineData("Control; vacunas", "\"Control; vacunas\"")]
    [InlineData("Dijo \"hola\";", "\"Dijo \"\"hola\"\";\"")]
    [InlineData("línea\nnueva", "línea nueva")]
    public void CsvEscapaSeparadoresYFormulas(string valor, string esperado) => Assert.Equal(esperado, ReporteService.Celda(valor));
}
