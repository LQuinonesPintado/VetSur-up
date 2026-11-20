using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VetSur.Web.Models;
using VetSur.Web.Services;

namespace VetSur.Web.Controllers;

[Route("acceso")]
public sealed class AccesoController(AccesoService acceso, IConfiguration config) : Controller
{
    [AllowAnonymous, HttpGet("")]
    public IActionResult Index(string? returnUrl)
    {
        if (User.Identity?.IsAuthenticated == true) return RedirectToAction("Index", "Panel");
        return Formulario(null, returnUrl);
    }

    [AllowAnonymous, HttpPost("")]
    public async Task<IActionResult> Index(LoginForm form, string? returnUrl)
    {
        if (ModelState.IsValid && await acceso.IngresarAsync(form) is { } usuario)
        {
            await HttpContext.SignInAsync(usuario);
            return Url.IsLocalUrl(returnUrl) ? LocalRedirect(returnUrl) : RedirectToAction("Index", "Panel");
        }
        ModelState.Clear();
        ModelState.AddModelError("", "No se pudo iniciar sesión. Revisa los datos o vuelve a intentarlo más tarde.");
        return Formulario(form with { Clave = "" }, returnUrl);
    }

    [Authorize, HttpPost("salir")]
    public async Task<IActionResult> Salir()
    {
        await HttpContext.SignOutAsync();
        return RedirectToAction(nameof(Index));
    }

    [AllowAnonymous, HttpGet("restringido")]
    public IActionResult Restringido()
    {
        Response.StatusCode = 403;
        return View("~/Views/Shared/Error.cshtml", 403);
    }

    private IActionResult Formulario(LoginForm? form, string? returnUrl)
    {
        ViewBag.Demo = config.GetValue("VetSur:Demo", true);
        ViewBag.ReturnUrl = Url.IsLocalUrl(returnUrl) ? returnUrl : null;
        return View("Index", form ?? new LoginForm("", ""));
    }
}

[AllowAnonymous]
public sealed class ErrorController : Controller
{
    [Route("error/{codigo:int?}")]
    public IActionResult Index(int? codigo)
    {
        Response.StatusCode = codigo ?? 500;
        return View("~/Views/Shared/Error.cshtml", Response.StatusCode);
    }
}
