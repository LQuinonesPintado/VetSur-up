using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VetSur.Web.Models;
using VetSur.Web.Services;

namespace VetSur.Web.Controllers;

[Route("historias")]
public sealed class HistoriaController(ClinicaService clinica, AgendaService agenda, RegistroService registro, TimeProvider reloj) : Controller
{
    [HttpGet("")]
    public async Task<IActionResult> Listado(string? q, int? especie, EstadoPaciente? estado)
    {
        ViewBag.Q = q;
        ViewBag.Especie = especie;
        ViewBag.Estado = estado;
        ViewBag.Especies = await registro.EspeciesAsync();
        return View(await registro.PacientesAsync(q, especie, estado));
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
        return RedirectToAction(nameof(Index), new { id });
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Index(int id)
    {
        var historia = await clinica.HistoriaAsync(id);
        if (historia is null) return NotFound();
        ViewBag.Hoy = Reglas.FechaLima(reloj);
        if (User.IsInRole("Veterinario") || User.IsInRole("Administrador"))
        {
            ViewBag.Predisposicion = clinica.Predisposicion(historia);
            ViewBag.Estacion = Services.Aprendizaje.Temporada.Estacion(Reglas.FechaLima(reloj).Month).ToLowerInvariant();
        }
        return View(historia);
    }

    [Authorize(Roles = "Administrador,Veterinario"), HttpGet("{id:int}/ficha")]
    public async Task<IActionResult> Ficha(int id)
    {
        var historia = await clinica.HistoriaAsync(id);
        if (historia is null) return NotFound();
        ViewBag.Hoy = Reglas.FechaLima(reloj);
        return View(historia);
    }

    [Authorize(Roles = Permisos.Clinico), HttpGet("{id:int}/atencion")]
    public async Task<IActionResult> Atencion(int id, int? cita)
    {
        var historia = await clinica.HistoriaAsync(id);
        if (historia is null || historia.Paciente.Estado == EstadoPaciente.Fallecido) return NotFound();
        if (cita is int citaId)
        {
            var actual = await agenda.CitaAsync(citaId);
            if (actual is null || actual.PacienteId != id || actual.VeterinarioId != User.UsuarioId() ||
                !Reglas.CitaAbierta(actual.Estado) || DateOnly.FromDateTime(actual.FechaHora) > Reglas.FechaLima(reloj))
                return NotFound();
        }
        ViewBag.Historia = historia;
        return View(new AtencionForm { PacienteId = id, CitaId = cita, PesoKg = historia.Paciente.PesoKg });
    }

    [Authorize(Roles = Permisos.Clinico), HttpPost("atencion")]
    public async Task<IActionResult> GuardarAtencion(AtencionForm form)
    {
        var historia = await clinica.HistoriaAsync(form.PacienteId);
        if (historia is null) return NotFound();
        if (ModelState.IsValid)
        {
            try
            {
                await clinica.RegistrarAtencionAsync(form, User.UsuarioId());
                TempData["Ok"] = "Atención guardada en la historia clínica.";
                return RedirectToAction(nameof(Index), new { id = form.PacienteId });
            }
            catch (ReglaException ex) { ModelState.AddModelError(ex.Campo, ex.Message); }
        }
        ViewBag.Historia = historia;
        return View("Atencion", form);
    }
}

[Route("vacunas")]
public sealed class VacunasController(ClinicaService clinica, TimeProvider reloj) : Controller
{
    [HttpGet("")]
    public async Task<IActionResult> Index(string? estado, string? q)
    {
        var filtro = estado is "Vencidos" or "Aplicados" or "Pendientes" ? estado : "Próximos";
        ViewBag.Estado = filtro;
        ViewBag.Q = q;
        ViewBag.Hoy = Reglas.FechaLima(reloj);
        return View(await clinica.RefuerzosAsync(filtro, q));
    }

    [Authorize(Roles = Permisos.Clinico), HttpGet("{id:int}/formulario")]
    public async Task<IActionResult> Formulario(int id, int? refuerzo)
    {
        var historia = await clinica.HistoriaAsync(id);
        if (historia is null || historia.Paciente.Estado == EstadoPaciente.Fallecido) return NotFound();
        if (refuerzo.HasValue && (!historia.Vacunas.Any(x => x.Id == refuerzo && x.ProximaDosis.HasValue) ||
            historia.Vacunas.Any(x => x.RefuerzoDeId == refuerzo))) return NotFound();
        ViewBag.Paciente = historia.Paciente;
        ViewBag.Hoy = Reglas.FechaLima(reloj);
        return View(new VacunaForm { PacienteId = id, RefuerzoDeId = refuerzo, FechaAplicacion = Reglas.FechaLima(reloj),
            Nombre = historia.Vacunas.FirstOrDefault(x => x.Id == refuerzo)?.Nombre ?? "" });
    }

    [Authorize(Roles = Permisos.Clinico), HttpPost("guardar")]
    public async Task<IActionResult> Guardar(VacunaForm form)
    {
        var historia = await clinica.HistoriaAsync(form.PacienteId);
        if (historia is null) return NotFound();
        if (ModelState.IsValid)
        {
            try
            {
                await clinica.RegistrarVacunaAsync(form, User.UsuarioId());
                TempData["Ok"] = form.RefuerzoDeId.HasValue ? "Refuerzo registrado y pendiente resuelto." : "Vacuna guardada.";
                return RedirectToAction("Index", "Historia", new { id = form.PacienteId });
            }
            catch (ReglaException ex) { ModelState.AddModelError(ex.Campo, ex.Message); }
        }
        ViewBag.Paciente = historia.Paciente;
        ViewBag.Hoy = Reglas.FechaLima(reloj);
        return View("Formulario", form);
    }
}
