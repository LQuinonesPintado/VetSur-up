using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VetSur.Web.Models;
using VetSur.Web.Services;

namespace VetSur.Web.Controllers;

[Route("propietarios")]
public sealed class PropietariosController(RegistroService registro) : Controller
{
    [HttpGet("")]
    public async Task<IActionResult> Index(string? q, string? distrito)
    {
        ViewBag.Q = q;
        ViewBag.Distrito = distrito;
        return View(await registro.PropietariosAsync(q, distrito));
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
                await registro.GuardarPropietarioAsync(form);
                TempData["Ok"] = "Propietario guardado.";
                return RedirectToAction(nameof(Index), new { q = form.NumeroDocumento.Trim() });
            }
            catch (ReglaException ex) { ModelState.AddModelError(ex.Campo, ex.Message); }
        }
        return View("Formulario", form);
    }
}

[Route("pacientes")]
public sealed class PacientesController(RegistroService registro, TimeProvider reloj) : Controller
{
    [HttpGet("")]
    public async Task<IActionResult> Index(string? q, int? especie, EstadoPaciente? estado, bool historias = false)
    {
        ViewBag.Q = q;
        ViewBag.Especie = especie;
        ViewBag.Estado = estado;
        ViewBag.Historias = historias;
        ViewBag.Especies = await registro.EspeciesAsync();
        return View(await registro.PacientesAsync(q, especie, estado));
    }

    [Authorize(Roles = Permisos.Recepcion), HttpGet("formulario/{id:int?}")]
    public async Task<IActionResult> Formulario(int id, int? propietario)
    {
        if (id == 0) return await MostrarFormularioAsync(new PacienteForm { PropietarioId = propietario ?? 0 });
        var p = await registro.PacienteAsync(id);
        if (p is null) return NotFound();
        return await MostrarFormularioAsync(new PacienteForm
        {
            Id = id, Nombre = p.Nombre, EspecieId = p.EspecieId, RazaId = p.RazaId, Sexo = p.Sexo,
            FechaNacimiento = p.FechaNacimiento, PesoKg = p.PesoKg, Color = p.Color, Microchip = p.Microchip,
            Alergias = p.Alergias, Esterilizado = p.Esterilizado, PropietarioId = p.PropietarioId
        });
    }

    [Authorize(Roles = Permisos.Recepcion), HttpPost("guardar")]
    public async Task<IActionResult> Guardar(PacienteForm form)
    {
        if (ModelState.IsValid)
        {
            try
            {
                var id = await registro.GuardarPacienteAsync(form);
                TempData["Ok"] = "Paciente guardado.";
                return RedirectToAction("Index", "Historia", new { id });
            }
            catch (ReglaException ex) { ModelState.AddModelError(ex.Campo, ex.Message); }
        }
        return await MostrarFormularioAsync(form);
    }

    [HttpPost("{id:int}/estado")]
    public async Task<IActionResult> Estado(int id, EstadoPaciente destino)
    {
        try
        {
            if (!ModelState.IsValid) throw new ReglaException("", "Selecciona un estado válido.");
            await registro.CambiarEstadoAsync(id, destino);
            TempData["Ok"] = "Estado del paciente actualizado.";
        }
        catch (ReglaException ex) { TempData["Error"] = ex.Message; }
        return RedirectToAction("Index", "Historia", new { id });
    }

    private async Task<IActionResult> MostrarFormularioAsync(PacienteForm form)
    {
        ViewBag.Propietarios = await registro.PropietariosAsync();
        ViewBag.Especies = await registro.EspeciesAsync();
        ViewBag.Razas = await registro.RazasAsync();
        ViewBag.Hoy = Reglas.FechaLima(reloj);
        return View("Formulario", form);
    }
}
