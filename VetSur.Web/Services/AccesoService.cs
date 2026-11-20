using System.Security.Claims;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using VetSur.Web.Data;
using VetSur.Web.Models;

namespace VetSur.Web.Services;

public static class Permisos
{
    public const string Recepcion = "Administrador,Recepcionista";
    public const string Clinico = "Veterinario";
    public const string Administracion = "Administrador";
    public static int UsuarioId(this ClaimsPrincipal principal) =>
        int.Parse(principal.FindFirstValue(ClaimTypes.NameIdentifier)!);
}

public sealed class ReglaException(string campo, string mensaje) : Exception(mensaje)
{
    public string Campo { get; } = campo;
}

public sealed class AccesoService(IUnidadDeTrabajo datos, TimeProvider reloj)
{
    internal static readonly PasswordHasher<Usuario> Hasher = new();
    private static readonly Usuario CuentaInexistente = new();
    private static readonly string HashInexistente = Hasher.HashPassword(CuentaInexistente, Guid.NewGuid().ToString());
    private IRepositorio<Usuario> Usuarios => datos.Repositorio<Usuario>();

    public Task<ClaimsPrincipal?> IngresarAsync(LoginForm form) => datos.EscribirAsync<ClaimsPrincipal?>(async () =>
    {
        var usuario = await Usuarios.Consulta.SingleOrDefaultAsync(x => x.NombreUsuario == form.Usuario.Trim());
        var resultado = Hasher.VerifyHashedPassword(usuario ?? CuentaInexistente, usuario?.Hash ?? HashInexistente, form.Clave);
        var ahora = reloj.GetUtcNow().UtcDateTime;
        if (usuario is null || !usuario.Activo || usuario.BloqueadoHastaUtc > ahora)
            return null;

        if (resultado == PasswordVerificationResult.Failed)
        {
            usuario.IntentosFallidos++;
            if (usuario.IntentosFallidos >= 5)
            {
                usuario.BloqueadoHastaUtc = ahora.AddMinutes(15);
                usuario.IntentosFallidos = 0;
            }
            await datos.GuardarAsync();
            return null;
        }

        usuario.IntentosFallidos = 0;
        usuario.BloqueadoHastaUtc = null;
        if (resultado == PasswordVerificationResult.SuccessRehashNeeded)
            usuario.Hash = Hasher.HashPassword(usuario, form.Clave);
        await datos.GuardarAsync();
        Claim[] claims =
        [
            new(ClaimTypes.NameIdentifier, usuario.Id.ToString()),
            new(ClaimTypes.Name, usuario.Nombre),
            new(ClaimTypes.Role, usuario.Rol.ToString()),
            new("sello", usuario.SelloSesion.ToString()),
            new("actividad", ahora.Ticks.ToString())
        ];
        return new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme));
    });

    public Task<Usuario?> UsuarioAsync(int id) => Usuarios.Consulta.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id);
    public Task<List<Usuario>> ListarAsync() => Usuarios.Consulta.AsNoTracking().OrderBy(x => x.Nombre).ToListAsync();

    public Task<int> GuardarAsync(UsuarioForm form, int administrador) => datos.EscribirAsync(async () =>
    {
        var nombreUsuario = form.NombreUsuario.Trim().ToLowerInvariant();
        if (!Regex.IsMatch(nombreUsuario, @"^[a-z0-9._-]{3,32}$"))
            throw new ReglaException(nameof(form.NombreUsuario), "Usa de 3 a 32 letras, dígitos, puntos, guiones o subrayados.");
        if (!Enum.IsDefined(form.Rol))
            throw new ReglaException(nameof(form.Rol), "Selecciona un rol.");
        if (await Usuarios.Consulta.AnyAsync(x => x.NombreUsuario == nombreUsuario && x.Id != form.Id))
            throw new ReglaException(nameof(form.NombreUsuario), "El usuario ya existe.");
        var nuevo = form.Id == 0;
        var usuario = nuevo ? new Usuario() : await Usuarios.BuscarAsync(form.Id)
            ?? throw new ReglaException("", "La cuenta no existe.");
        if (nuevo && string.IsNullOrWhiteSpace(form.Clave))
            throw new ReglaException(nameof(form.Clave), "Ingresa una contraseña de al menos 12 caracteres.");
        if (usuario.Id == administrador && (!form.Activo || form.Rol != Rol.Administrador))
            throw new ReglaException("", "Tu propia cuenta debe permanecer activa como administradora.");
        if (usuario.Rol == Rol.Veterinario && (!form.Activo || form.Rol != Rol.Veterinario) &&
            await datos.Repositorio<Cita>().Consulta.AnyAsync(x => x.VeterinarioId == usuario.Id &&
                (x.Estado == EstadoCita.Programada || x.Estado == EstadoCita.Confirmada)))
            throw new ReglaException("", "Resuelve las citas abiertas de este veterinario antes de cambiar su rol o desactivarlo.");

        if (usuario.Activo != form.Activo || usuario.Rol != form.Rol || usuario.NombreUsuario != nombreUsuario ||
            usuario.Nombre != form.Nombre.Trim() || !string.IsNullOrWhiteSpace(form.Clave))
            usuario.SelloSesion = Guid.NewGuid();

        usuario.NombreUsuario = nombreUsuario;
        usuario.Nombre = form.Nombre.Trim();
        usuario.Rol = form.Rol;
        usuario.Activo = form.Activo;
        if (!string.IsNullOrWhiteSpace(form.Clave))
        {
            usuario.Hash = Hasher.HashPassword(usuario, form.Clave);
            usuario.IntentosFallidos = 0;
            usuario.BloqueadoHastaUtc = null;
        }
        if (nuevo) Usuarios.Agregar(usuario);
        await datos.GuardarAsync();
        return usuario.Id;
    });
}

public sealed class SesionActiva(AccesoService acceso, TimeProvider reloj) : CookieAuthenticationEvents
{
    public override async Task ValidatePrincipal(CookieValidatePrincipalContext context)
    {
        var principal = context.Principal!;
        var now = reloj.GetUtcNow().UtcDateTime;
        var usuario = await acceso.UsuarioAsync(principal.UsuarioId());
        if (usuario is null || !usuario.Activo ||
            principal.FindFirstValue("sello") != usuario.SelloSesion.ToString() ||
            !long.TryParse(principal.FindFirstValue("actividad"), out var ticks) ||
            now.Ticks - ticks >= TimeSpan.FromMinutes(30).Ticks)
        {
            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync();
            return;
        }
        // Renueva la sesión en cada navegación para medir 30 minutos reales de inactividad.
        if (!context.HttpContext.Request.Path.StartsWithSegments("/assets"))
        {
            var identity = (ClaimsIdentity)principal.Identity!;
            identity.RemoveClaim(identity.FindFirst("actividad")!);
            identity.AddClaim(new Claim("actividad", now.Ticks.ToString()));
            context.ReplacePrincipal(principal);
            context.ShouldRenew = true;
        }
    }
}
