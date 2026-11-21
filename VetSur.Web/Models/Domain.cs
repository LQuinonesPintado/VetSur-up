using System.ComponentModel.DataAnnotations;

namespace VetSur.Web.Models;

public enum Rol { Administrador = 1, Recepcionista, Veterinario }
public enum Documento { DNI = 1, CE, Pasaporte }
public enum Sexo { Macho = 1, Hembra }
public enum EstadoPaciente { Activo = 1, Inactivo, Fallecido }
public enum EstadoCita { Programada = 1, Confirmada, Atendida, Cancelada, Inasistencia, Reprogramada }

public sealed class Usuario
{
    public int Id { get; set; }
    [MaxLength(32)] public string NombreUsuario { get; set; } = "";
    [MaxLength(80)] public string Nombre { get; set; } = "";
    [MaxLength(400)] public string Hash { get; set; } = "";
    public Rol Rol { get; set; }
    public bool Activo { get; set; } = true;
    public int IntentosFallidos { get; set; }
    public DateTime? BloqueadoHastaUtc { get; set; }
    public Guid SelloSesion { get; set; } = Guid.NewGuid();
}

public sealed class Propietario
{
    public int Id { get; set; }
    public Documento TipoDocumento { get; set; }
    [MaxLength(12)] public string NumeroDocumento { get; set; } = "";
    [MaxLength(100)] public string Nombre { get; set; } = "";
    [MaxLength(9)] public string Celular { get; set; } = "";
    [MaxLength(120)] public string? Correo { get; set; }
    [MaxLength(160)] public string Direccion { get; set; } = "";
    [MaxLength(40)] public string Distrito { get; set; } = "";
    public DateTime ConsentimientoUtc { get; set; }
}

public sealed class Especie
{
    public int Id { get; set; }
    [MaxLength(40)] public string Nombre { get; set; } = "";
}

public sealed class Raza
{
    public int Id { get; set; }
    [MaxLength(60)] public string Nombre { get; set; } = "";
    public int EspecieId { get; set; }
    public Especie Especie { get; set; } = null!;
}

public sealed class Paciente
{
    public int Id { get; set; }
    public int NumeroHistoria { get; set; }
    [MaxLength(12)] public string CodigoHistoria { get; set; } = "";
    [MaxLength(40)] public string Nombre { get; set; } = "";
    public int EspecieId { get; set; }
    public Especie Especie { get; set; } = null!;
    public int? RazaId { get; set; }
    public Raza? Raza { get; set; }
    public Sexo Sexo { get; set; }
    public DateOnly? FechaNacimiento { get; set; }
    public decimal PesoKg { get; set; }
    [MaxLength(50)] public string? Color { get; set; }
    [MaxLength(15)] public string? Microchip { get; set; }
    [MaxLength(200)] public string? Alergias { get; set; }
    public bool Esterilizado { get; set; }
    public EstadoPaciente Estado { get; set; } = EstadoPaciente.Activo;
    public int PropietarioId { get; set; }
    public Propietario Propietario { get; set; } = null!;
    /// <summary>Fecha de ingreso de la mascota a la clínica.</summary>
    public DateTime FechaRegistroUtc { get; set; }
    /// <summary>Fecha en que la mascota pasó a Inactivo o Fallecido. Se limpia si vuelve a Activo.</summary>
    public DateTime? FechaBajaUtc { get; set; }
}

public sealed class Cita
{
    public int Id { get; set; }
    public int PacienteId { get; set; }
    public Paciente Paciente { get; set; } = null!;
    public int VeterinarioId { get; set; }
    public Usuario Veterinario { get; set; } = null!;
    public DateTime FechaHora { get; set; }
    public DateTime CreadaUtc { get; set; }
    public DateTime? ConfirmadaUtc { get; set; }
    public DateTime? CerradaUtc { get; set; }
    [MaxLength(180)] public string Motivo { get; set; } = "";
    public EstadoCita Estado { get; set; } = EstadoCita.Programada;
    public int? CitaAnteriorId { get; set; }
    public Cita? CitaAnterior { get; set; }
}

public sealed class Atencion
{
    public int Id { get; set; }
    public int PacienteId { get; set; }
    public Paciente Paciente { get; set; } = null!;
    public int VeterinarioId { get; set; }
    public Usuario Veterinario { get; set; } = null!;
    public int? CitaId { get; set; }
    public Cita? Cita { get; set; }
    public DateTime FechaUtc { get; set; }
    public decimal PesoKg { get; set; }
    public decimal Temperatura { get; set; }
    [MaxLength(1500)] public string Anamnesis { get; set; } = "";
    [MaxLength(1000)] public string Diagnostico { get; set; } = "";
    [MaxLength(1500)] public string Tratamiento { get; set; } = "";
    [MaxLength(1500)] public string? Observaciones { get; set; }
}

public sealed class Vacunacion
{
    public int Id { get; set; }
    public int PacienteId { get; set; }
    public Paciente Paciente { get; set; } = null!;
    public int VeterinarioId { get; set; }
    public Usuario Veterinario { get; set; } = null!;
    [MaxLength(80)] public string Nombre { get; set; } = "";
    [MaxLength(40)] public string Lote { get; set; } = "";
    public DateOnly FechaAplicacion { get; set; }
    public DateOnly? ProximaDosis { get; set; }
    public int? RefuerzoDeId { get; set; }
    public Vacunacion? RefuerzoDe { get; set; }
}
