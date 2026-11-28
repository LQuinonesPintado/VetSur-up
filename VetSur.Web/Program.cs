using System.Diagnostics;
using System.Globalization;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using VetSur.Web.Data;
using VetSur.Web.Services;
using VetSur.Web.Services.Aprendizaje;

var builder = WebApplication.CreateBuilder(new WebApplicationOptions
{
    Args = args.Where(a => a != "--no-browser" && a != "--schema-sql").ToArray(),
    ContentRootPath = AppContext.BaseDirectory
});
var demo = builder.Configuration.GetValue("VetSur:Demo", true);
builder.Logging.AddFilter("Microsoft.EntityFrameworkCore.Database.Command", LogLevel.Warning);
var url = builder.Configuration["urls"] ?? "http://127.0.0.1:5187";
if (demo && url.Split(';').Any(value => !Uri.TryCreate(value, UriKind.Absolute, out var address) || !address.IsLoopback))
    throw new InvalidOperationException("El modo de demostración solo admite direcciones locales.");
builder.WebHost.UseUrls(url);
var cons = builder.Configuration.GetConnectionString("VetSur") ??
    (demo && OperatingSystem.IsWindows()
        ? @"Server=(localdb)\MSSQLLocalDB;Database=VetSurDemo;Integrated Security=True;TrustServerCertificate=True"
        : throw new InvalidOperationException("Configure ConnectionStrings__VetSur para SQL Server."));
builder.Services.AddDbContext<VetSurDb>(o => o.UseSqlServer(cons));
builder.Services.AddScoped<EsquemaSqlServer>();
builder.Services.AddHealthChecks().AddCheck<EsquemaSqlServer>("sql-server", timeout: TimeSpan.FromSeconds(3));
builder.Services.AddScoped<IUnidadDeTrabajo, UnidadDeTrabajo>();
builder.Services.AddScoped<AccesoService>();
builder.Services.AddScoped<RegistroService>();
builder.Services.AddScoped<AgendaService>();
builder.Services.AddScoped<ClinicaService>();
builder.Services.AddScoped<PanelService>();
builder.Services.AddScoped<ReporteService>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<ModelosClinicos>();
builder.Services.AddSingleton<IRiesgoInasistencia, ModeloDeRiesgoML>();
builder.Services.AddScoped<EntrenadorModelos>();
builder.Services.AddHostedService<EntrenamientoPeriodico>();
var baseData = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "VetSur", demo ? "Demo" : "Clinica", "Claves");
Directory.CreateDirectory(baseData);
var keys = builder.Services.AddDataProtection().PersistKeysToFileSystem(new DirectoryInfo(baseData)).SetApplicationName("VetSur");
if (OperatingSystem.IsWindows()) keys.ProtectKeysWithDpapi();
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(o =>
    {
        o.LoginPath = "/acceso";
        o.AccessDeniedPath = "/acceso/restringido";
        o.ExpireTimeSpan = TimeSpan.FromMinutes(30);
        o.SlidingExpiration = true;
        o.Cookie.Name = demo ? "VetSur.Demo" : "VetSur.Clinica";
        o.Cookie.HttpOnly = true;
        o.Cookie.SameSite = SameSiteMode.Lax;
        o.Cookie.SecurePolicy = demo ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
        o.EventsType = typeof(SesionActiva);
    });
builder.Services.AddScoped<SesionActiva>();
builder.Services.AddAuthorizationBuilder().SetFallbackPolicy(
    new Microsoft.AspNetCore.Authorization.AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
builder.Services.AddControllersWithViews(o =>
{
    o.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
    o.ModelBindingMessageProvider.SetAttemptedValueIsInvalidAccessor((_, field) => $"Revisa el formato de {field}.");
    o.ModelBindingMessageProvider.SetValueMustBeANumberAccessor(field => $"{field} debe ser un número.");
    o.ModelBindingMessageProvider.SetValueMustNotBeNullAccessor(_ => "Completa este campo.");
});

var app = builder.Build();
if (args.Contains("--schema-sql"))
{
    using var scope = app.Services.CreateScope();
    Console.Write(scope.ServiceProvider.GetRequiredService<EsquemaSqlServer>().GenerarScript());
    return;
}
app.UseExceptionHandler("/error");
app.UseStatusCodePagesWithReExecute("/error/{0}");
if (!demo) app.UseHttpsRedirection();
var cultura = (CultureInfo)CultureInfo.GetCultureInfo("es-PE").Clone();
cultura.NumberFormat.NumberDecimalSeparator = ".";
cultura.NumberFormat.NumberGroupSeparator = ",";
app.UseRequestLocalization(new RequestLocalizationOptions
{
    DefaultRequestCulture = new RequestCulture(cultura),
    SupportedCultures = [cultura],
    SupportedUICultures = [cultura],
    RequestCultureProviders = []
});
app.Use(async (context, next) =>
{
    context.Response.Headers["X-Content-Type-Options"] = "nosniff";
    context.Response.Headers["Referrer-Policy"] = "same-origin";
    context.Response.Headers["Content-Security-Policy"] =
        "default-src 'self'; script-src 'self'; style-src 'self'; img-src 'self' data:; object-src 'none'; frame-ancestors 'none'; base-uri 'self'; form-action 'self'";
    if (!context.Request.Path.StartsWithSegments("/assets"))
        context.Response.Headers.CacheControl = "no-store";
    await next();
});
app.UseHealthChecks("/salud", new HealthCheckOptions
{
    ResponseWriter = (context, report) => context.Response.WriteAsJsonAsync(new
    {
        estado = report.Status == HealthStatus.Healthy ? "disponible" : "no disponible"
    })
});
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
foreach (var (file, type) in new[] { ("app.css", "text/css; charset=utf-8"), ("app.js", "text/javascript; charset=utf-8"),
    ("icons.woff2", "font/woff2") })
    app.MapGet("/assets/" + file, () => Results.Stream(
        typeof(Program).Assembly.GetManifestResourceStream("VetSur.Web.Assets." + file)!, type)).AllowAnonymous();
app.MapControllerRoute("default", "{controller=Panel}/{action=Index}/{id?}");

try
{
    using var scope = app.Services.CreateScope();
    await scope.ServiceProvider.GetRequiredService<EsquemaSqlServer>().PrepararAsync();
    await Semilla.InicializarAsync(scope.ServiceProvider.GetRequiredService<IUnidadDeTrabajo>(),
        scope.ServiceProvider.GetRequiredService<TimeProvider>(), demo, builder.Configuration);
}
catch (Exception ex)
{
    Console.Error.WriteLine($"VetSur no pudo iniciar. Verifica SQL Server y la base configurada. {ex.Message}");
    if (demo) Console.Error.WriteLine("Configuración predeterminada: SQL Server Express LocalDB, instancia MSSQLLocalDB.");
    Environment.ExitCode = 1;
    return;
}

if (OperatingSystem.IsWindows() && demo && !args.Contains("--no-browser"))
    app.Lifetime.ApplicationStarted.Register(() =>
    {
        try { Process.Start(new ProcessStartInfo(url.Split(';')[0]) { UseShellExecute = true }); }
        catch (Exception) { Console.WriteLine($"Abre {url} en tu navegador."); }
    });

await app.RunAsync();
