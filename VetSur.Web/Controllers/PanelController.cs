using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VetSur.Web.Models;
using VetSur.Web.Services;

namespace VetSur.Web.Controllers;

public sealed class PanelController(PanelService panel, TimeProvider reloj) : Controller
{
    [HttpGet("/")]
    public async Task<IActionResult> Index() => View(await panel.PanelAsync());

    [Authorize(Roles = Permisos.Administracion), HttpGet("/reportes")]
    public async Task<IActionResult> Reportes([FromServices] ReporteService reportes, DateOnly? desde, DateOnly? hasta,
        DateOnly? dia, string agrupar = "Estado")
    {
        var hoy = Reglas.FechaLima(reloj);
        var inicio = desde ?? new DateOnly(hoy.Year, hoy.Month, 1);
        var fin = hasta ?? new DateOnly(hoy.Year, hoy.Month, DateTime.DaysInMonth(hoy.Year, hoy.Month));
        try
        {
            if (!ModelState.IsValid) throw new ReglaException("", "Revisa el formato de las fechas.");
            return View(await reportes.ReporteAsync(inicio, fin, agrupar, dia));
        }
        catch (ReglaException ex)
        {
            ModelState.AddModelError(ex.Campo, ex.Message);
            ViewBag.Desde = inicio;
            ViewBag.Hasta = fin;
            return View("ReporteInvalido");
        }
    }

    [Authorize(Roles = Permisos.Administracion), HttpGet("/reportes/exportar")]
    public async Task<IActionResult> Exportar([FromServices] ReporteService reportes, DateOnly desde, DateOnly hasta)
    {
        try
        {
            if (!ModelState.IsValid) throw new ReglaException("", "Revisa el formato de las fechas.");
            return File(await reportes.ExportarCsvAsync(desde, hasta), "text/csv; charset=utf-8",
                $"vetsur-citas-{desde:yyyyMMdd}-{hasta:yyyyMMdd}.csv");
        }
        catch (ReglaException ex)
        {
            TempData["Error"] = ex.Message;
            return RedirectToAction(nameof(Reportes));
        }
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
