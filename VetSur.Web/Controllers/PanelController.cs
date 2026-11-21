using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VetSur.Web.Models;
using VetSur.Web.Services;
using VetSur.Web.Services.Aprendizaje;

namespace VetSur.Web.Controllers;

public sealed class PanelController(PanelService panel, TimeProvider reloj) : Controller
{
    [HttpGet("/")]
    public async Task<IActionResult> Index() => View(await panel.PanelAsync());

    [Authorize(Roles = Permisos.Administracion), HttpGet("/reportes")]
    public async Task<IActionResult> Reportes(DateOnly? desde, DateOnly? hasta, string agrupar = "Estado")
    {
        var hoy = Reglas.FechaLima(reloj);
        var inicio = desde ?? new DateOnly(hoy.Year, hoy.Month, 1);
        var fin = hasta ?? hoy;
        try
        {
            if (!ModelState.IsValid) throw new ReglaException("", "Revisa el formato de las fechas.");
            return View(await panel.ReporteAsync(inicio, fin, agrupar));
        }
        catch (ReglaException ex)
        {
            ModelState.AddModelError(ex.Campo, ex.Message);
            return View(new Reporte(inicio, fin, agrupar, []));
        }
    }

    [Authorize(Roles = Permisos.Administracion), HttpGet("/modelos")]
    public IActionResult Modelos([FromServices] ModelosClinicos modelos) => View(modelos.Resumen);

    [Authorize(Roles = Permisos.Administracion), HttpPost("/modelos/reentrenar")]
    public async Task<IActionResult> Reentrenar([FromServices] EntrenadorModelos entrenador)
    {
        var resumen = await entrenador.EntrenarAsync(HttpContext.RequestAborted);
        TempData["Ok"] = $"Modelos reentrenados con {resumen.Inasistencia.Reales} citas y {resumen.Enfermedad.Reales} atenciones de la clínica.";
        return RedirectToAction(nameof(Modelos));
    }
}

[Authorize(Roles = Permisos.Administracion), Route("usuarios")]
public sealed class UsuariosController(AccesoService acceso) : Controller
{
    [HttpGet("")]
    public async Task<IActionResult> Index() => View(await acceso.ListarAsync());

    [HttpGet("formulario/{id:int?}")]
    public async Task<IActionResult> Formulario(int id)
    {
        if (id == 0) return View(new UsuarioForm());
        var u = await acceso.UsuarioAsync(id);
        if (u is null) return NotFound();
        return View(new UsuarioForm { Id = id, NombreUsuario = u.NombreUsuario, Nombre = u.Nombre, Rol = u.Rol, Activo = u.Activo });
    }

    [HttpPost("guardar")]
    public async Task<IActionResult> Guardar(UsuarioForm form)
    {
        if (ModelState.IsValid)
        {
            try
            {
                await acceso.GuardarAsync(form, User.UsuarioId());
                TempData["Ok"] = "Cuenta actualizada.";
                return RedirectToAction(nameof(Index));
            }
            catch (ReglaException ex) { ModelState.AddModelError(ex.Campo, ex.Message); }
        }
        return View("Formulario", form);
    }
}
