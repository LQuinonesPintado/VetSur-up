using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VetSur.Web.Models;
using VetSur.Web.Services;

namespace VetSur.Web.Controllers;

[Route("agenda")]
public sealed class AgendaController(AgendaService agenda, RegistroService registro, TimeProvider reloj) : Controller
{
    [HttpGet("")]
    public async Task<IActionResult> Index(DateOnly? fecha, int? veterinario, EstadoCita? estado, int? seleccion)
    {
        var dia = fecha ?? Reglas.FechaLima(reloj);
        var citas = await agenda.ListarAsync(dia, dia, veterinario, estado);
        var actual = citas.FirstOrDefault(x => x.Id == seleccion) ?? citas.FirstOrDefault();
        var vet = veterinario ?? actual?.VeterinarioId;
        var libres = vet is int id ? await agenda.HorariosAsync(id, dia) : [];
        var riesgo = actual is null ? null : await agenda.RiesgoAsync(actual, HttpContext.RequestAborted);
        ViewBag.Ahora = Reglas.HoraLima(reloj);
        return View(new AgendaDia(dia, veterinario, estado, await agenda.VeterinariosAsync(false), citas, actual, libres, riesgo));
    }

    [Authorize(Roles = Permisos.Recepcion), HttpGet("formulario")]
    public Task<IActionResult> Formulario(int? paciente, int? veterinario, DateOnly? fecha) =>
        MostrarFormularioAsync(new CitaForm { PacienteId = paciente ?? 0, VeterinarioId = veterinario ?? 0,
            Fecha = fecha ?? Reglas.FechaLima(reloj) });

    [Authorize(Roles = Permisos.Recepcion), HttpGet("{id:int}/reprogramar")]
    public async Task<IActionResult> Reprogramar(int id)
    {
        var cita = await agenda.CitaAsync(id);
        if (cita is null) return NotFound();
        if (!Reglas.CitaAbierta(cita.Estado) || cita.FechaHora <= Reglas.HoraLima(reloj))
        {
            TempData["Error"] = "Solo se pueden reprogramar citas futuras abiertas.";
            return RedirectToAction(nameof(Index), new { fecha = DateOnly.FromDateTime(cita.FechaHora), seleccion = id });
        }
        return await MostrarFormularioAsync(new CitaForm { CitaAnteriorId = id, PacienteId = cita.PacienteId,
            VeterinarioId = cita.VeterinarioId, Fecha = DateOnly.FromDateTime(cita.FechaHora), Motivo = cita.Motivo });
    }

    [Authorize(Roles = Permisos.Recepcion), HttpGet("horarios")]
    public async Task<IActionResult> Horarios(int veterinario, DateOnly fecha, int? anterior)
    {
        if (!ModelState.IsValid) return BadRequest();
        return Json((await agenda.HorariosAsync(veterinario, fecha, anterior)).Select(x => x.ToString("HH:mm")));
    }

    [Authorize(Roles = Permisos.Recepcion), HttpPost("guardar")]
    public async Task<IActionResult> Guardar(CitaForm form)
    {
        if (ModelState.IsValid)
        {
            try
            {
                var id = await agenda.ProgramarAsync(form);
                TempData["Ok"] = form.CitaAnteriorId.HasValue ? "Cita reprogramada. Se conservó el turno anterior en la historia." : "Cita programada.";
                return RedirectToAction(nameof(Index), new { fecha = form.Fecha, veterinario = form.VeterinarioId, seleccion = id });
            }
            catch (ReglaException ex) { ModelState.AddModelError(ex.Campo, ex.Message); }
        }
        return await MostrarFormularioAsync(form);
    }

    [Authorize(Roles = Permisos.Recepcion), HttpPost("{id:int}/estado")]
    public async Task<IActionResult> Estado(int id, EstadoCita destino)
    {
        var cita = await agenda.CitaAsync(id);
        if (cita is null) return NotFound();
        try
        {
            if (!ModelState.IsValid) throw new ReglaException("", "Selecciona un estado válido.");
            await agenda.CambiarAsync(id, destino);
            TempData["Ok"] = "Estado de la cita actualizado.";
        }
        catch (ReglaException ex) { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Index), new { fecha = DateOnly.FromDateTime(cita.FechaHora), seleccion = id });
    }

    private async Task<IActionResult> MostrarFormularioAsync(CitaForm form)
    {
        var pacientes = await registro.PacientesAsync(estado: EstadoPaciente.Activo);
        ViewBag.Pacientes = pacientes;
        ViewBag.Veterinarios = await agenda.VeterinariosAsync();
        ViewBag.Hoy = Reglas.FechaLima(reloj);
        ViewBag.Horarios = form.VeterinarioId > 0
            ? await agenda.HorariosAsync(form.VeterinarioId, form.Fecha, form.CitaAnteriorId)
            : Array.Empty<TimeOnly>();
        return View("Formulario", form);
    }
}
