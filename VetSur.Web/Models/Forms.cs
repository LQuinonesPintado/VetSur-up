using System.ComponentModel.DataAnnotations;

namespace VetSur.Web.Models;

public sealed record LoginForm(
    [Required(ErrorMessage = "Completa este campo."), MaxLength(32, ErrorMessage = "Usa hasta {1} caracteres.")] string Usuario,
    [Required(ErrorMessage = "Completa este campo."), MaxLength(128, ErrorMessage = "Usa hasta {1} caracteres.")] string Clave);

public sealed class PropietarioForm
{
    public int Id { get; set; }
    public Documento TipoDocumento { get; set; } = Documento.DNI;
    [Required(ErrorMessage = "Completa este campo."), StringLength(12, ErrorMessage = "Usa hasta {1} caracteres.")] public string NumeroDocumento { get; set; } = "";
    [Required(ErrorMessage = "Completa este campo."), StringLength(100, ErrorMessage = "Usa hasta {1} caracteres.")] public string Nombre { get; set; } = "";
    [Required(ErrorMessage = "Completa este campo."), StringLength(9, ErrorMessage = "Usa hasta {1} caracteres.")] public string Celular { get; set; } = "";
    [EmailAddress(ErrorMessage = "Ingresa un correo válido."), StringLength(120, ErrorMessage = "Usa hasta {1} caracteres.")] public string? Correo { get; set; }
    [Required(ErrorMessage = "Completa este campo."), StringLength(160, ErrorMessage = "Usa hasta {1} caracteres.")] public string Direccion { get; set; } = "";
    [Required(ErrorMessage = "Completa este campo."), StringLength(40, ErrorMessage = "Usa hasta {1} caracteres.")] public string Distrito { get; set; } = "";
    public bool Consentimiento { get; set; }
}

public sealed class PacienteForm
{
    public int Id { get; set; }
    [Required(ErrorMessage = "Completa este campo."), StringLength(40, ErrorMessage = "Usa hasta {1} caracteres.")] public string Nombre { get; set; } = "";
    public int EspecieId { get; set; }
    public int? RazaId { get; set; }
    public Sexo Sexo { get; set; } = Sexo.Macho;
    [DataType(DataType.Date)] public DateOnly? FechaNacimiento { get; set; }
    public decimal PesoKg { get; set; }
    [StringLength(50, ErrorMessage = "Usa hasta {1} caracteres.")] public string? Color { get; set; }
    [StringLength(15, ErrorMessage = "Usa hasta {1} caracteres.")] public string? Microchip { get; set; }
    [StringLength(200, ErrorMessage = "Usa hasta {1} caracteres.")] public string? Alergias { get; set; }
    public bool Esterilizado { get; set; }
    public int PropietarioId { get; set; }
}

public sealed class CitaForm
{
    public int? CitaAnteriorId { get; set; }
    public int PacienteId { get; set; }
    public int VeterinarioId { get; set; }
    [DataType(DataType.Date)] public DateOnly Fecha { get; set; }
    public TimeOnly Hora { get; set; }
    [Required(ErrorMessage = "Completa este campo."), StringLength(180, ErrorMessage = "Usa hasta {1} caracteres.")] public string Motivo { get; set; } = "";
}

public sealed class AtencionForm
{
    public int PacienteId { get; set; }
    public int? CitaId { get; set; }
    public decimal PesoKg { get; set; }
    public decimal Temperatura { get; set; }
    [Required(ErrorMessage = "Completa este campo."), StringLength(1500, ErrorMessage = "Usa hasta {1} caracteres.")] public string Anamnesis { get; set; } = "";
    [Required(ErrorMessage = "Completa este campo."), StringLength(1000, ErrorMessage = "Usa hasta {1} caracteres.")] public string Diagnostico { get; set; } = "";
    [Required(ErrorMessage = "Completa este campo."), StringLength(1500, ErrorMessage = "Usa hasta {1} caracteres.")] public string Tratamiento { get; set; } = "";
    [StringLength(1500, ErrorMessage = "Usa hasta {1} caracteres.")] public string? Observaciones { get; set; }
}

public sealed class VacunaForm
{
    public int PacienteId { get; set; }
    public int? RefuerzoDeId { get; set; }
    [Required(ErrorMessage = "Completa este campo."), StringLength(80, ErrorMessage = "Usa hasta {1} caracteres.")] public string Nombre { get; set; } = "";
    [Required(ErrorMessage = "Completa este campo."), StringLength(40, ErrorMessage = "Usa hasta {1} caracteres.")] public string Lote { get; set; } = "";
    [DataType(DataType.Date)] public DateOnly FechaAplicacion { get; set; }
    [DataType(DataType.Date)] public DateOnly? ProximaDosis { get; set; }
}

public sealed class UsuarioForm
{
    public int Id { get; set; }
    [Required(ErrorMessage = "Completa este campo."), StringLength(32, MinimumLength = 3, ErrorMessage = "Usa entre {2} y {1} caracteres.")] public string NombreUsuario { get; set; } = "";
    [Required(ErrorMessage = "Completa este campo."), StringLength(80, ErrorMessage = "Usa hasta {1} caracteres.")] public string Nombre { get; set; } = "";
    [StringLength(128, MinimumLength = 12, ErrorMessage = "Usa entre {2} y {1} caracteres.")] public string? Clave { get; set; }
    public Rol Rol { get; set; } = Rol.Recepcionista;
    public bool Activo { get; set; } = true;
}
