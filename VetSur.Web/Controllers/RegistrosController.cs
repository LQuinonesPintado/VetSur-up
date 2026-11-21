using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VetSur.Web.Models;
using VetSur.Web.Services;

namespace VetSur.Web.Controllers;

[Route("propietarios")]
public sealed class PropietariosController(RegistroService registro, TimeProvider reloj) : Controller
{
    [HttpGet("")]
    public async Task<IActionResult> Index(string? q, string? distrito)
    {
        ViewBag.Q = q;
        ViewBag.Distrito = distrito;
        return View(await registro.PropietariosConMascotasAsync(q, distrito));
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Detalle(int id)
    {
        var ficha = await registro.FichaAsync(id);
        return ficha is null ? NotFound() : View(ficha);
    }

    [Authorize(Roles = Permisos.Recepcion), HttpGet("formulario/{id:int?}")]
    public async Task<IActionResult> Formulario(int id)
    {
        if (id == 0) return View(new PropietarioForm());
        var p = await registro.PropietarioAsync(id);
        if (p is null) return NotFound();
        return View(new PropietarioForm { Id = id, TipoDocumento = p.TipoDocumento, NumeroDocumento = p.NumeroDocumento,
            Nombre = p.Nombre, Celular = p.Celular, Correo = p.Correo, Direccion = p.Direccion, Distrito = p.Distrito });
    }

    [Authorize(Roles = Permisos.Recepcion), HttpPost("guardar")]
    public async Task<IActionResult> Guardar(PropietarioForm form)
    {
        if (ModelState.IsValid)
        {
            try
            {
                var id = await registro.GuardarPropietarioAsync(form);
                TempData["Ok"] = form.Id == 0 ? "Propietario registrado. Ahora registra sus mascotas." : "Propietario guardado.";
                return RedirectToAction(nameof(Detalle), new { id });
            }
            catch (ReglaException ex) { ModelState.AddModelError(ex.Campo, ex.Message); }
        }
        return View("Formulario", form);
    }

    /// <summary>Las mascotas se registran siempre desde la ficha de su propietario.</summary>
    [Authorize(Roles = Permisos.Recepcion), HttpGet("{propietario:int}/mascotas/formulario/{id:int?}")]
    public async Task<IActionResult> Mascota(int propietario, int id)
    {
        if (id == 0) return await MostrarMascotaAsync(new PacienteForm { PropietarioId = propietario });
        var p = await registro.PacienteAsync(id);
        if (p is null || p.PropietarioId != propietario) return NotFound();
        return await MostrarMascotaAsync(new PacienteForm
        {
            Id = id, Nombre = p.Nombre, EspecieId = p.EspecieId, RazaId = p.RazaId, Sexo = p.Sexo,
            FechaNacimiento = p.FechaNacimiento, PesoKg = p.PesoKg, Color = p.Color, Microchip = p.Microchip,
            Alergias = p.Alergias, Esterilizado = p.Esterilizado, PropietarioId = p.PropietarioId
        });
    }

    [Authorize(Roles = Permisos.Recepcion), HttpPost("mascotas/guardar")]
    public async Task<IActionResult> GuardarMascota(PacienteForm form)
    {
        if (ModelState.IsValid)
        {
            try
            {
                await registro.GuardarPacienteAsync(form);
                TempData["Ok"] = form.Id == 0 ? "Mascota registrada." : "Datos de la mascota actualizados.";
                return RedirectToAction(nameof(Detalle), new { id = form.PropietarioId });
            }
            catch (ReglaException ex) { ModelState.AddModelError(ex.Campo, ex.Message); }
        }
        return await MostrarMascotaAsync(form);
    }

    private async Task<IActionResult> MostrarMascotaAsync(PacienteForm form)
    {
        var propietario = await registro.PropietarioAsync(form.PropietarioId);
        if (propietario is null) return NotFound();
        ViewBag.Propietario = propietario;
        ViewBag.Especies = await registro.EspeciesAsync();
        ViewBag.Razas = await registro.RazasAsync();
        ViewBag.Hoy = Reglas.FechaLima(reloj);
        return View("Mascota", form);
    }
}
