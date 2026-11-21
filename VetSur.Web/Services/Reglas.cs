using System.Text.RegularExpressions;
using VetSur.Web.Models;

namespace VetSur.Web.Services;

public static class Reglas
{
    public static IReadOnlyList<string> Distritos { get; } =
    [
        "Chorrillos", "Lurín", "Pachacámac", "Pucusana", "Punta Hermosa", "Punta Negra",
        "San Bartolo", "San Juan de Miraflores", "Santa María del Mar", "Villa El Salvador", "Villa María del Triunfo"
    ];

    public static DateTime HoraLima(TimeProvider reloj) => reloj.GetUtcNow().ToOffset(TimeSpan.FromHours(-5)).DateTime;
    public static DateOnly FechaLima(TimeProvider reloj) => DateOnly.FromDateTime(HoraLima(reloj));

    public static bool DocumentoValido(Documento tipo, string numero) => tipo switch
    {
        Documento.DNI => Regex.IsMatch(numero, @"^[0-9]{8}$"),
        Documento.CE => Regex.IsMatch(numero, @"^[0-9]{9,12}$"),
        Documento.Pasaporte => Regex.IsMatch(numero, @"^[A-Z0-9]{6,12}$"),
        _ => false
    };

    public static bool CelularValido(string numero) => Regex.IsMatch(numero, @"^9[0-9]{8}$");
    public static bool ChipValido(string? chip) => chip is null || Regex.IsMatch(chip, @"^[0-9]{15}$");
    public static bool PesoValido(decimal peso) => peso is >= 0.05m and <= 150m && decimal.Round(peso, 2) == peso;
    public static bool TemperaturaValida(decimal temp) => temp is >= 35m and <= 43m && decimal.Round(temp, 2) == temp;
    public static string? Limpiar(string? valor) => string.IsNullOrWhiteSpace(valor) ? null : valor.Trim();
    public static bool CitaAbierta(EstadoCita estado) => estado is EstadoCita.Programada or EstadoCita.Confirmada;
    public static bool PuedeCambiarPaciente(EstadoPaciente actual, EstadoPaciente destino) =>
        Enum.IsDefined(destino) && actual != EstadoPaciente.Fallecido && destino != actual;
    public static bool PuedeCambiarCita(EstadoCita actual, EstadoCita destino, DateTime hora, DateTime ahora) => destino switch
    {
        EstadoCita.Confirmada => actual == EstadoCita.Programada && ahora < hora,
        EstadoCita.Cancelada => CitaAbierta(actual),
        EstadoCita.Inasistencia => CitaAbierta(actual) && ahora >= hora.AddMinutes(30),
        _ => false
    };

    public static TimeOnly HoraCierre(DateOnly dia) => new(dia.DayOfWeek == DayOfWeek.Sunday ? 13 : 20, 0);
    public static bool DentroDeHorario(DateOnly dia, TimeOnly hora) => hora >= new TimeOnly(8, 0) &&
        hora <= HoraCierre(dia).AddMinutes(-30) && (hora.Minute is 0 or 30) &&
        hora.Second == 0 && hora.Ticks % TimeSpan.TicksPerSecond == 0;
    public static bool SeCruzan(DateTime a, DateTime b) => (a - b).Duration() < TimeSpan.FromMinutes(30);

    public static string Contiene(string term) => "%" + term.Replace("[", "[[]").Replace("%", "[%]").Replace("_", "[_]") + "%";
}

/// <summary>Identificador de compilación para invalidar la caché del navegador cuando cambian los recursos estáticos.</summary>
public static class VersionRecursos
{
    public static string Valor { get; } = typeof(VersionRecursos).Assembly.ManifestModule.ModuleVersionId.ToString("N")[..8];
}
