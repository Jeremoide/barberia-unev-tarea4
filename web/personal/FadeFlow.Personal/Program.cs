using System.Security.Claims;
using FadeFlow.Personal;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.RateLimiting;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSingleton<StaffAuth>();
builder.Services.AddAntiforgery(o => o.FormFieldName = "__RequestVerificationToken");
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = 429;
    o.AddPolicy("login", context => System.Threading.RateLimiting.RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new System.Threading.RateLimiting.FixedWindowRateLimiterOptions
        { PermitLimit = 10, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
});
var keyPath = Environment.GetEnvironmentVariable("FADEFLOW_DATA_PROTECTION_PATH");
if (!builder.Environment.IsDevelopment() && string.IsNullOrWhiteSpace(keyPath))
    throw new InvalidOperationException("Falta la ruta privada de protección de sesiones.");
if (!string.IsNullOrWhiteSpace(keyPath))
{
    Directory.CreateDirectory(keyPath);
    var protection = builder.Services.AddDataProtection().SetApplicationName("FadeFlow.Personal")
        .PersistKeysToFileSystem(new DirectoryInfo(keyPath));
    if (!builder.Environment.IsDevelopment())
    {
        if (!OperatingSystem.IsWindows())
            throw new InvalidOperationException("Este despliegue requiere protección explícita de las claves de sesión.");
        protection.ProtectKeysWithDpapi();
    }
}
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(o =>
{
    o.Cookie.Name = "FadeFlow.Personal";
    o.Cookie.HttpOnly = true;
    o.Cookie.SameSite = SameSiteMode.Strict;
    o.Cookie.SecurePolicy = builder.Environment.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
    o.ExpireTimeSpan = TimeSpan.FromMinutes(30);
    o.SlidingExpiration = false;
    o.LoginPath = "/entrar";
    o.AccessDeniedPath = "/denegado";
    o.Events.OnValidatePrincipal = async context =>
    {
        if (!long.TryParse(context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier), out var id))
        { context.RejectPrincipal(); return; }
        try
        {
            var user = await context.HttpContext.RequestServices.GetRequiredService<StaffAuth>()
                .CurrentAsync(id, context.HttpContext.RequestAborted);
            if (user is null || user.Role != context.Principal?.FindFirstValue(ClaimTypes.Role)
                || user.EmployeeId.ToString() != context.Principal?.FindFirstValue("employee"))
                context.RejectPrincipal();
        }
        catch { context.RejectPrincipal(); }
    };
});
builder.Services.AddAuthorization();
var app = builder.Build();
_ = app.Services.GetRequiredService<StaffAuth>(); // La aplicación falla cerrada si faltan secretos o TLS.
if (!app.Environment.IsDevelopment()) { app.UseHsts(); app.UseHttpsRedirection(); }
app.UseExceptionHandler(handler => handler.Run(async context =>
{
    context.Response.StatusCode = 503;
    context.Response.ContentType = "text/html; charset=utf-8";
    await context.Response.WriteAsync(StaffPages.Unavailable());
}));
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/entrar", (HttpContext c, IAntiforgery anti) =>
    Html(StaffPages.Login(anti.GetAndStoreTokens(c).RequestToken!)));
app.MapPost("/entrar", async (HttpContext c, StaffAuth auth, IAntiforgery anti) =>
{
    if (!await ValidForm(c, anti)) return Results.BadRequest();
    var form = await c.Request.ReadFormAsync();
    var result = await auth.BeginAsync(form["usuario"].ToString(), form["password"].ToString(), c.RequestAborted);
    if (result.Status == BeginStatus.Invalid)
        return Html(StaffPages.Login(anti.GetAndStoreTokens(c).RequestToken!, "Credenciales inválidas o cuenta no disponible."));
    if (result.Status == BeginStatus.EnrollmentRequired)
        return Html(StaffPages.Login(anti.GetAndStoreTokens(c).RequestToken!, "Configure primero el segundo factor en FadeFlow de escritorio."));
    c.Response.Cookies.Append("FadeFlow.Pending", result.Token!, new CookieOptions
    { HttpOnly = true, Secure = !app.Environment.IsDevelopment(), SameSite = SameSiteMode.Strict,
      MaxAge = TimeSpan.FromMinutes(5), Path = "/" });
    return Results.Redirect("/verificar");
}).RequireRateLimiting("login");
app.MapGet("/verificar", (HttpContext c, IAntiforgery anti) =>
    Html(StaffPages.Verify(anti.GetAndStoreTokens(c).RequestToken!)));
app.MapPost("/verificar", async (HttpContext c, StaffAuth auth, IAntiforgery anti) =>
{
    if (!await ValidForm(c, anti)) return Results.BadRequest();
    var form = await c.Request.ReadFormAsync();
    var user = await auth.VerifyAsync(c.Request.Cookies["FadeFlow.Pending"], form["codigo"].ToString(), c.RequestAborted);
    if (user is null)
        return Html(StaffPages.Verify(anti.GetAndStoreTokens(c).RequestToken!, "Código inválido o verificación vencida."));
    c.Response.Cookies.Delete("FadeFlow.Pending");
    var claims = new[] { new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
        new Claim(ClaimTypes.Name, user.Name), new Claim(ClaimTypes.Role, user.Role),
        new Claim("employee", user.EmployeeId.ToString()) };
    await c.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme,
        new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme)),
        new AuthenticationProperties { IsPersistent = false, ExpiresUtc = DateTimeOffset.UtcNow.AddMinutes(30) });
    return Results.Redirect("/");
}).RequireRateLimiting("login");
app.MapGet("/", (HttpContext c, IAntiforgery anti) =>
    Html(StaffPages.Home(c.User.FindFirstValue(ClaimTypes.Name) ?? "Personal",
        c.User.FindFirstValue(ClaimTypes.Role) ?? "", anti.GetAndStoreTokens(c).RequestToken!)))
    .RequireAuthorization();
app.MapGet("/agenda", async (HttpContext c, StaffAuth auth, IAntiforgery anti) =>
{
    var id = long.Parse(c.User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    var user = await auth.CurrentAsync(id, c.RequestAborted);
    if (user is null) return Results.Forbid();
    var appointments = await auth.AppointmentsAsync(user, c.RequestAborted);
    return Html(StaffPages.Agenda(user, appointments, anti.GetAndStoreTokens(c).RequestToken!));
}).RequireAuthorization();
app.MapPost("/salir", async (HttpContext c, IAntiforgery anti) =>
{
    if (!await ValidForm(c, anti)) return Results.BadRequest();
    await c.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
    return Results.Redirect("/entrar");
}).RequireAuthorization();
app.MapGet("/denegado", () => Results.StatusCode(403));
app.Run();

static IResult Html(string value) => Results.Content(value, "text/html; charset=utf-8");
static async Task<bool> ValidForm(HttpContext c, IAntiforgery anti)
{
    try { await anti.ValidateRequestAsync(c); return true; }
    catch (AntiforgeryValidationException) { return false; }
}
public partial class Program { }
