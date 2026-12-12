using System.Security.Claims;
using System.Globalization;
using FadeFlow.Personal;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.RateLimiting;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSingleton<StaffAuth>();
builder.Services.AddSingleton<StaffClients>();
builder.Services.AddSingleton<StaffScheduling>();
builder.Services.AddSingleton<StaffCash>();
builder.Services.AddSingleton<StaffSales>();
builder.Services.AddSingleton<StaffReports>();
builder.Services.AddSingleton<StaffCombos>();
builder.Services.AddSingleton<StaffComboCatalog>();
builder.Services.AddSingleton<StaffUsers>();
builder.Services.AddSingleton<StaffInventory>();
builder.Services.AddSingleton<StaffSettings>();
builder.Services.AddSingleton<StaffDashboard>();
builder.Services.AddSingleton<PublicReservations>();
builder.Services.AddAntiforgery(o => o.FormFieldName = "__RequestVerificationToken");
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = 429;
    o.AddPolicy("login", context => System.Threading.RateLimiting.RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new System.Threading.RateLimiting.FixedWindowRateLimiterOptions
        { PermitLimit = 10, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    o.AddPolicy("public-booking", context => System.Threading.RateLimiting.RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new System.Threading.RateLimiting.FixedWindowRateLimiterOptions
        { PermitLimit = 5, Window = TimeSpan.FromMinutes(15), QueueLimit = 0 }));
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
if (app.Environment.IsDevelopment() && Environment.GetEnvironmentVariable("FADEFLOW_PATH_BASE") is { Length: > 0 } localBase)
    app.UsePathBase(localBase);
if (!app.Environment.IsDevelopment()) { app.UseHsts(); app.UseHttpsRedirection(); }
app.UseStaticFiles(new StaticFileOptions { OnPrepareResponse = context =>
{
    var name = context.File.Name;
    context.Context.Response.Headers.CacheControl = name.EndsWith(".png", StringComparison.OrdinalIgnoreCase)
        ? "public,max-age=31536000,immutable" : "no-cache";
} });
app.Use(async (context, next) =>
{
    context.Response.OnStarting(() =>
    {
        if (!context.Response.Headers.ContainsKey("Cache-Control"))
            context.Response.Headers.CacheControl = "no-store";
        return Task.CompletedTask;
    });
    await next();
});
app.UseExceptionHandler(handler => handler.Run(async context =>
{
    context.Response.StatusCode = 503;
    context.Response.ContentType = "text/html; charset=utf-8";
    await context.Response.WriteAsync(StaffPages.Unavailable(context.Request.PathBase.Value));
}));
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/reservar", async (HttpContext c, PublicReservations reservations, IAntiforgery anti) =>
{
    var choices = await reservations.ChoicesAsync(c.RequestAborted);
    var token = anti.GetAndStoreTokens(c).RequestToken!;
    return Html(StaffPages.PublicReservationForm(choices,
        new("", "", "", 0, 0, "", Guid.NewGuid().ToString("D")), token,
        c.Request.PathBase.Value));
});
app.MapPost("/reservar", async (HttpContext c, PublicReservations reservations, IAntiforgery anti) =>
{
    if (!await ValidForm(c, anti)) return Results.BadRequest();
    var form = await c.Request.ReadFormAsync();
    if (!string.IsNullOrWhiteSpace(form["sitio_web"]))
        return Results.Redirect(Url(c, "/reservar"));
    var input = new PublicReservationInput(form["nombre"].ToString(), form["telefono"].ToString(),
        form["correo"].ToString(), ParseId(form["barbero"].ToString()), ParseId(form["servicio"].ToString()),
        form["fecha"].ToString(), form["referencia"].ToString());
    try
    {
        var appointmentId = await reservations.CreateAsync(input, c.RequestAborted);
        var receipt = await reservations.ReceiptAsync(appointmentId, c.RequestAborted);
        if (receipt is null)
            return Results.Content("La cita quedó guardada, pero no se pudieron cargar sus detalles. Contacta a recepción.",
                "text/plain; charset=utf-8", statusCode: 500);
        return Html(StaffPages.PublicReservationConfirmed(receipt, c.Request.PathBase.Value));
    }
    catch (ArgumentException error)
    {
        var choices = await reservations.ChoicesAsync(c.RequestAborted);
        return Results.Content(StaffPages.PublicReservationForm(choices, input,
            anti.GetAndStoreTokens(c).RequestToken!, c.Request.PathBase.Value, error: error.Message),
            "text/html; charset=utf-8", statusCode: 400);
    }
}).RequireRateLimiting("public-booking");

app.MapGet("/entrar", (HttpContext c, IAntiforgery anti) =>
    Html(StaffPages.Login(anti.GetAndStoreTokens(c).RequestToken!, basePath: c.Request.PathBase.Value)));
app.MapPost("/entrar", async (HttpContext c, StaffAuth auth, IAntiforgery anti) =>
{
    if (!await ValidForm(c, anti)) return Results.BadRequest();
    var form = await c.Request.ReadFormAsync();
    var result = await auth.BeginAsync(form["usuario"].ToString(), form["password"].ToString(), c.RequestAborted);
    if (result.Status == BeginStatus.Invalid)
        return Html(StaffPages.Login(anti.GetAndStoreTokens(c).RequestToken!, "Credenciales inválidas o cuenta no disponible.", c.Request.PathBase.Value));
    if (result.Status == BeginStatus.EnrollmentRequired)
        return Html(StaffPages.Login(anti.GetAndStoreTokens(c).RequestToken!, "Configure primero el segundo factor en FadeFlow de escritorio.", c.Request.PathBase.Value));
    c.Response.Cookies.Append("FadeFlow.Pending", result.Token!, new CookieOptions
    { HttpOnly = true, Secure = !app.Environment.IsDevelopment(), SameSite = SameSiteMode.Strict,
      MaxAge = TimeSpan.FromMinutes(5), Path = c.Request.PathBase.HasValue ? c.Request.PathBase.Value : "/" });
    return Results.Redirect(Url(c, "/verificar"));
}).RequireRateLimiting("login");
app.MapGet("/verificar", (HttpContext c, IAntiforgery anti) =>
    Html(StaffPages.Verify(anti.GetAndStoreTokens(c).RequestToken!, basePath: c.Request.PathBase.Value)));
app.MapPost("/verificar", async (HttpContext c, StaffAuth auth, IAntiforgery anti) =>
{
    if (!await ValidForm(c, anti)) return Results.BadRequest();
    var form = await c.Request.ReadFormAsync();
    var user = await auth.VerifyAsync(c.Request.Cookies["FadeFlow.Pending"], form["codigo"].ToString(), c.RequestAborted);
    if (user is null)
        return Html(StaffPages.Verify(anti.GetAndStoreTokens(c).RequestToken!, "Código inválido o verificación vencida.", c.Request.PathBase.Value));
    c.Response.Cookies.Delete("FadeFlow.Pending", new CookieOptions
    { Path = c.Request.PathBase.HasValue ? c.Request.PathBase.Value : "/" });
    var claims = new[] { new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
        new Claim(ClaimTypes.Name, user.Name), new Claim(ClaimTypes.Role, user.Role),
        new Claim("employee", user.EmployeeId.ToString()) };
    await c.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme,
        new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme)),
        new AuthenticationProperties { IsPersistent = false, ExpiresUtc = DateTimeOffset.UtcNow.AddMinutes(30) });
    return Results.Redirect(Url(c, "/"));
}).RequireRateLimiting("login");
app.MapGet("/", async (HttpContext c, StaffAuth auth, StaffDashboard dashboard, IAntiforgery anti) =>
{
    var user = await CurrentStaff(c, auth);
    if (user is null) return Forbidden(c);
    var today = DateOnly.FromDateTime(PublicReservations.BusinessNow());
    var from = DateOnly.TryParse(c.Request.Query["desde"], out var parsedFrom) ? parsedFrom : today.AddDays(-6);
    var to = DateOnly.TryParse(c.Request.Query["hasta"], out var parsedTo) ? parsedTo : today;
    try
    {
        var data = await dashboard.GetAsync(user, from, to, c.RequestAborted);
        return Html(StaffPages.Home(user, data, anti.GetAndStoreTokens(c).RequestToken!, from, to, c.Request.PathBase.Value));
    }
    catch (ArgumentException error)
    {
        return Results.BadRequest(error.Message);
    }
})
    .RequireAuthorization();
app.MapGet("/permisos", async (HttpContext c, StaffAuth auth) =>
{
    var user = await CurrentStaff(c, auth);
    return user is null ? Forbidden(c) : Html(StaffPages.RolePermissions(c.Request.PathBase.Value));
}).RequireAuthorization();
app.MapGet("/agenda", async (HttpContext c, StaffAuth auth, IAntiforgery anti) =>
{
    var id = long.Parse(c.User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    var user = await auth.CurrentAsync(id, c.RequestAborted);
    if (user is null) return Forbidden(c);
    var appointments = await auth.AppointmentsAsync(user, c.RequestAborted);
    string? notice = c.Request.Query.ContainsKey("creada") ? "Cita registrada."
        : c.Request.Query.ContainsKey("actualizada") ? "Cita actualizada."
        : c.Request.Query.ContainsKey("cancelada") ? "Cita cancelada."
        : c.Request.Query.ContainsKey("cobrada") ? "Cobro registrado; factura, caja y comisión actualizadas." : null;
    return Html(StaffPages.Agenda(user, appointments, anti.GetAndStoreTokens(c).RequestToken!,
        c.Request.PathBase.Value, notice));
}).RequireAuthorization();
app.MapGet("/caja", async (HttpContext c, StaffAuth auth, StaffCash cash, IAntiforgery anti) =>
{
    var user = await CurrentStaff(c, auth);
    if (user is null || !StaffScheduling.CanCreate(user.Role)) return Forbidden(c);
    var state = await cash.CurrentAsync(user, c.RequestAborted);
    var message = c.Request.Query.ContainsKey("abierta") ? "Caja abierta." : c.Request.Query.ContainsKey("cerrada") ? "Caja cerrada correctamente." : null;
    return Html(StaffPages.Cash(user, state, anti.GetAndStoreTokens(c).RequestToken!, c.Request.PathBase.Value, message));
}).RequireAuthorization();
app.MapGet("/ventas/nueva",async(HttpContext c,StaffAuth auth,StaffSales sales,IAntiforgery anti)=>{
 var u=await CurrentStaff(c,auth);if(u is null||!StaffScheduling.CanCreate(u.Role))return Forbidden(c);
 return Html(StaffPages.SaleForm(await sales.ChoicesAsync(u,c.RequestAborted),anti.GetAndStoreTokens(c).RequestToken!,c.Request.PathBase.Value));
}).RequireAuthorization();
app.MapGet("/reportes",async(HttpContext c,StaffAuth auth,StaffReports reports,IAntiforgery anti)=>{
 var u=await CurrentStaff(c,auth);if(u is null)return Forbidden(c);var kind=c.Request.Query["tipo"].ToString();if(string.IsNullOrWhiteSpace(kind))kind=u.Role==StaffRoles.Barbero?"Comisiones":"Citas";if(!StaffReports.Allowed(u.Role,kind))return Forbidden(c);
 var today=DateOnly.FromDateTime(PublicReservations.BusinessNow());var from=DateOnly.TryParse(c.Request.Query["desde"],out var f)?f:today;var to=DateOnly.TryParse(c.Request.Query["hasta"],out var t)?t:today;ReportData? data=null;string? error=null;
 try{data=await reports.GetAsync(u,kind,from,to,c.RequestAborted);}catch(ArgumentException e){error=e.Message;}
 return Html(StaffPages.Reports(u,data,anti.GetAndStoreTokens(c).RequestToken!,from.ToString("yyyy-MM-dd"),to.ToString("yyyy-MM-dd"),kind,c.Request.PathBase.Value,error));
}).RequireAuthorization();
app.MapGet("/combos/catalogo",async(HttpContext c,StaffAuth auth,StaffComboCatalog catalog,IAntiforgery anti)=>{
 var u=await CurrentStaff(c,auth);if(u is null||!StaffPermissions.CanManageCombos(u.Role))return Forbidden(c);
 long.TryParse(c.Request.Query["id"],out var id);var message=c.Request.Query.ContainsKey("guardado")?"Catálogo de combos actualizado.":c.Request.Query.ContainsKey("desactivado")?"Combo desactivado; se conserva el historial de ventas.":null;
 return Html(StaffPages.ComboCatalog(await catalog.GetAsync(u,c.RequestAborted),anti.GetAndStoreTokens(c).RequestToken!,c.Request.PathBase.Value,id,message));
}).RequireAuthorization();
app.MapPost("/combos/catalogo/guardar",async(HttpContext c,StaffAuth auth,StaffComboCatalog catalog,IAntiforgery anti)=>{
 if(!await ValidForm(c,anti))return Results.BadRequest();var u=await CurrentStaff(c,auth);if(u is null||!StaffPermissions.CanManageCombos(u.Role))return Forbidden(c);var f=await c.Request.ReadFormAsync();
 if(!long.TryParse(f["id"],out var id)||!decimal.TryParse(f["precio"],NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out var price))return Results.BadRequest("Datos de combo inválidos.");
 static List<ComboPart>? ReadParts(IFormCollection form,string prefix){var rows=new List<ComboPart>();foreach(var key in form.Keys.Where(k=>k.StartsWith(prefix+"_",StringComparison.Ordinal))){if(!long.TryParse(key[(prefix.Length+1)..],out var item)||!int.TryParse(form[key],out var qty)||qty is <0 or >100)return null;if(qty>0)rows.Add(new(item,qty));}return rows;}
 var products=ReadParts(f,"producto");var services=ReadParts(f,"servicio");if(products is null||services is null)return Results.BadRequest("Revisa las cantidades de los componentes.");
 try{await catalog.SaveAsync(u,id,f["nombre"].ToString(),price,products,services,c.RequestAborted);}catch(ArgumentException e){return Results.Content(StaffPages.ComboCatalog(await catalog.GetAsync(u,c.RequestAborted),anti.GetAndStoreTokens(c).RequestToken!,c.Request.PathBase.Value,id,error:e.Message),"text/html; charset=utf-8",statusCode:400);}
 return Results.Redirect(Url(c,"/combos/catalogo?guardado=1"));
}).RequireAuthorization();
app.MapPost("/combos/catalogo/{id:long}/desactivar",async(long id,HttpContext c,StaffAuth auth,StaffComboCatalog catalog,IAntiforgery anti)=>{
 if(!await ValidForm(c,anti))return Results.BadRequest();var u=await CurrentStaff(c,auth);if(u is null||!StaffPermissions.CanManageCombos(u.Role))return Forbidden(c);try{await catalog.DeactivateAsync(u,id,c.RequestAborted);}catch(ArgumentException){return Results.BadRequest("No se pudo desactivar el combo.");}return Results.Redirect(Url(c,"/combos/catalogo?desactivado=1"));
}).RequireAuthorization();
app.MapGet("/combos",async(HttpContext c,StaffAuth auth,StaffCombos combos,IAntiforgery anti)=>{
 var u=await CurrentStaff(c,auth);if(u is null||!StaffScheduling.CanCreate(u.Role))return Forbidden(c);
 return Html(StaffPages.ComboForm(await combos.ChoicesAsync(u,c.RequestAborted),anti.GetAndStoreTokens(c).RequestToken!,c.Request.PathBase.Value,c.Request.Query.ContainsKey("vendido"),catalogLink:StaffPermissions.CanManageCombos(u.Role)));
}).RequireAuthorization();
app.MapGet("/inventario",async(HttpContext c,StaffAuth auth,StaffInventory inventory,IAntiforgery anti)=>{
 var u=await CurrentStaff(c,auth);if(u is null||!StaffPermissions.CanManageInventory(u.Role))return Forbidden(c);
 var message=c.Request.Query.ContainsKey("entrada")?"Entrada de inventario registrada.":c.Request.Query.ContainsKey("ajustado")?"Ajuste aplicado y auditado.":c.Request.Query.ContainsKey("guardado")?"Registro guardado.":null;
 return Html(StaffPages.Inventory(await inventory.GetAsync(u,c.RequestAborted),u,anti.GetAndStoreTokens(c).RequestToken!,c.Request.PathBase.Value,message));
}).RequireAuthorization();
app.MapPost("/inventario/productos",async(HttpContext c,StaffAuth auth,StaffInventory inventory,IAntiforgery anti)=>{
 if(!await ValidForm(c,anti))return Results.BadRequest();var u=await CurrentStaff(c,auth);if(u is null||!StaffPermissions.CanManageCatalog(u.Role))return Forbidden(c);var f=await c.Request.ReadFormAsync();
 if(!decimal.TryParse(f["precio"],NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out var price)||!int.TryParse(f["minimo"],out var minimum))return Results.BadRequest("Datos de producto inválidos.");
 try{await inventory.SaveProductAsync(u,f["codigo"].ToString(),f["nombre"].ToString(),f["categoria"].ToString(),price,minimum,c.RequestAborted);}catch(ArgumentException e){return Results.Content(StaffPages.Inventory(await inventory.GetAsync(u,c.RequestAborted),u,anti.GetAndStoreTokens(c).RequestToken!,c.Request.PathBase.Value,error:e.Message),"text/html; charset=utf-8",statusCode:400);}
 return Results.Redirect(Url(c,"/inventario?guardado=1"));
}).RequireAuthorization();
app.MapPost("/inventario/proveedores",async(HttpContext c,StaffAuth auth,StaffInventory inventory,IAntiforgery anti)=>{
 if(!await ValidForm(c,anti))return Results.BadRequest();var u=await CurrentStaff(c,auth);if(u is null||!StaffPermissions.CanManageInventory(u.Role))return Forbidden(c);var f=await c.Request.ReadFormAsync();
 try{await inventory.SaveSupplierAsync(u,f["nombre"].ToString(),f["telefono"].ToString(),c.RequestAborted);}catch(ArgumentException e){return Results.Content(StaffPages.Inventory(await inventory.GetAsync(u,c.RequestAborted),u,anti.GetAndStoreTokens(c).RequestToken!,c.Request.PathBase.Value,error:e.Message),"text/html; charset=utf-8",statusCode:400);}
 return Results.Redirect(Url(c,"/inventario?guardado=1"));
}).RequireAuthorization();
app.MapPost("/inventario/entradas",async(HttpContext c,StaffAuth auth,StaffInventory inventory,IAntiforgery anti)=>{
 if(!await ValidForm(c,anti))return Results.BadRequest();var u=await CurrentStaff(c,auth);if(u is null||!StaffPermissions.CanManageInventory(u.Role))return Forbidden(c);var f=await c.Request.ReadFormAsync();
 if(!long.TryParse(f["proveedor"],out var supplier)||!long.TryParse(f["producto"],out var product)||!DateOnly.TryParse(f["vencimiento"],out var expires)||!decimal.TryParse(f["costo"],NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out var cost)||!int.TryParse(f["cantidad"],out var quantity))return Results.BadRequest("Datos de entrada inválidos.");
 try{await inventory.ReceiveAsync(u,supplier,product,f["lote"].ToString(),expires,cost,quantity,c.RequestAborted);}catch(ArgumentException e){return Results.Content(StaffPages.Inventory(await inventory.GetAsync(u,c.RequestAborted),u,anti.GetAndStoreTokens(c).RequestToken!,c.Request.PathBase.Value,error:e.Message),"text/html; charset=utf-8",statusCode:400);}
 return Results.Redirect(Url(c,"/inventario?entrada=1"));
}).RequireAuthorization();
app.MapPost("/inventario/ajustes",async(HttpContext c,StaffAuth auth,StaffInventory inventory,IAntiforgery anti)=>{
 if(!await ValidForm(c,anti))return Results.BadRequest();var u=await CurrentStaff(c,auth);if(u is null||!StaffPermissions.CanManageInventory(u.Role))return Forbidden(c);var f=await c.Request.ReadFormAsync();
 if(!long.TryParse(f["lote"],out var lot)||!int.TryParse(f["delta"],out var delta))return Results.BadRequest("Datos de ajuste inválidos.");
 try{await inventory.AdjustAsync(u,lot,delta,f["motivo"].ToString(),c.RequestAborted);}catch(ArgumentException e){return Results.Content(StaffPages.Inventory(await inventory.GetAsync(u,c.RequestAborted),u,anti.GetAndStoreTokens(c).RequestToken!,c.Request.PathBase.Value,error:e.Message),"text/html; charset=utf-8",statusCode:400);}
 return Results.Redirect(Url(c,"/inventario?ajustado=1"));
}).RequireAuthorization();
app.MapGet("/configuracion",async(HttpContext c,StaffAuth auth,StaffSettings settings,IAntiforgery anti)=>{
 var u=await CurrentStaff(c,auth);if(u is null||!StaffPermissions.CanChangeCriticalSettings(u.Role))return Forbidden(c);
 var message=c.Request.Query.ContainsKey("guardado")?"Configuración actualizada.":null;
 return Html(StaffPages.Settings(await settings.CommissionsAsync(u,c.RequestAborted),anti.GetAndStoreTokens(c).RequestToken!,c.Request.PathBase.Value,message,services:await settings.ServicePricesAsync(u,c.RequestAborted)));
}).RequireAuthorization();
app.MapPost("/configuracion/servicios/{id:long}",async(long id,HttpContext c,StaffAuth auth,StaffSettings settings,IAntiforgery anti)=>{
 if(!await ValidForm(c,anti))return Results.BadRequest();var u=await CurrentStaff(c,auth);if(u is null||!StaffPermissions.CanChangeCriticalSettings(u.Role))return Forbidden(c);var f=await c.Request.ReadFormAsync();
 if(!decimal.TryParse(f["precio"],NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out var price))return Results.BadRequest("Precio inválido.");
 try{await settings.SaveServicePriceAsync(u,id,price,c.RequestAborted);}catch(ArgumentException e){return Results.Content(StaffPages.Settings(await settings.CommissionsAsync(u,c.RequestAborted),anti.GetAndStoreTokens(c).RequestToken!,c.Request.PathBase.Value,error:e.Message,services:await settings.ServicePricesAsync(u,c.RequestAborted)),"text/html; charset=utf-8",statusCode:400);}
 return Results.Redirect(Url(c,"/configuracion?guardado=1"));
}).RequireAuthorization();
app.MapPost("/configuracion/comisiones",async(HttpContext c,StaffAuth auth,StaffSettings settings,IAntiforgery anti)=>{
 if(!await ValidForm(c,anti))return Results.BadRequest();var u=await CurrentStaff(c,auth);if(u is null||!StaffPermissions.CanChangeCriticalSettings(u.Role))return Forbidden(c);var f=await c.Request.ReadFormAsync();
 if(!long.TryParse(f["empleado"],out var employee)||!decimal.TryParse(f["porcentaje"],NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out var percentage))return Results.BadRequest("Datos de comisión inválidos.");
 try{await settings.SaveCommissionAsync(u,employee,percentage,c.RequestAborted);}catch(ArgumentException e){return Results.Content(StaffPages.Settings(await settings.CommissionsAsync(u,c.RequestAborted),anti.GetAndStoreTokens(c).RequestToken!,c.Request.PathBase.Value,error:e.Message,services:await settings.ServicePricesAsync(u,c.RequestAborted)),"text/html; charset=utf-8",statusCode:400);}
 return Results.Redirect(Url(c,"/configuracion?guardado=1"));
}).RequireAuthorization();
app.MapGet("/usuarios",async(HttpContext c,StaffAuth auth,StaffUsers users,IAntiforgery anti)=>{var u=await CurrentStaff(c,auth);if(u is null||!StaffUsers.CanManage(u.Role))return Forbidden(c);return Html(StaffPages.Users(await users.ListAsync(u,c.RequestAborted),anti.GetAndStoreTokens(c).RequestToken!,c.Request.PathBase.Value));}).RequireAuthorization();
app.MapPost("/usuarios",async(HttpContext c,StaffAuth auth,StaffUsers users,IAntiforgery anti)=>{if(!await ValidForm(c,anti))return Results.BadRequest();var u=await CurrentStaff(c,auth);if(u is null||!StaffUsers.CanManage(u.Role))return Forbidden(c);var f=await c.Request.ReadFormAsync();long.TryParse(f["id"],out var id);long.TryParse(f["rol"],out var role);var x=new UserInput(f["nombre"].ToString(),f["usuario"].ToString(),f["correo"].ToString(),role,f["activo"]=="on",f["password"].ToString());try{await users.SaveAsync(u,id,x,c.RequestAborted);}catch(ArgumentException e){return Results.Content(StaffPages.Users(await users.ListAsync(u,c.RequestAborted),anti.GetAndStoreTokens(c).RequestToken!,c.Request.PathBase.Value,e.Message),"text/html; charset=utf-8",statusCode:400);}catch(UnauthorizedAccessException){return Forbidden(c);}return Results.Redirect(Url(c,"/usuarios?guardado=1"));}).RequireAuthorization();
app.MapPost("/combos",async(HttpContext c,StaffAuth auth,StaffCombos combos,IAntiforgery anti)=>{
 if(!await ValidForm(c,anti))return Results.BadRequest();var u=await CurrentStaff(c,auth);if(u is null||!StaffScheduling.CanCreate(u.Role))return Forbidden(c);var f=await c.Request.ReadFormAsync();
 if(!long.TryParse(f["combo"],out var combo)||!long.TryParse(f["cliente"],out var client)||!long.TryParse(f["barbero"],out var barber)||!decimal.TryParse(f["recibido"],NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out var received))return Results.BadRequest("Datos inválidos.");
 try{await combos.SellAsync(u,combo,client,barber,f["metodo"].ToString(),received,c.RequestAborted);}catch(ArgumentException e){return Results.Content(StaffPages.ComboForm(await combos.ChoicesAsync(u,c.RequestAborted),anti.GetAndStoreTokens(c).RequestToken!,c.Request.PathBase.Value,error:e.Message),"text/html; charset=utf-8",statusCode:400);}
 return Results.Redirect(Url(c,"/combos?vendido=1"));
}).RequireAuthorization();
app.MapPost("/ventas/nueva",async(HttpContext c,StaffAuth auth,StaffSales sales,IAntiforgery anti)=>{
 if(!await ValidForm(c,anti))return Results.BadRequest();var u=await CurrentStaff(c,auth);if(u is null||!StaffScheduling.CanCreate(u.Role))return Forbidden(c);
 var f=await c.Request.ReadFormAsync();var lines=new List<SaleLine>();foreach(var key in f.Keys.Where(k=>k.StartsWith("producto_"))){if(long.TryParse(key[9..],out var product)&&int.TryParse(f[key].ToString(),out var qty)&&qty>0)lines.Add(new(product,qty));}
 if(!long.TryParse(f["cliente"],out var client)||!decimal.TryParse(f["recibido"],NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out var received))return Results.BadRequest("Datos de venta inválidos.");
 try{await sales.SellAsync(u,client,lines,f["metodo"].ToString(),received,c.RequestAborted);}catch(ArgumentException e){return Results.Content(StaffPages.SaleForm(await sales.ChoicesAsync(u,c.RequestAborted),anti.GetAndStoreTokens(c).RequestToken!,c.Request.PathBase.Value,e.Message),"text/html; charset=utf-8",statusCode:400);}
 return Results.Redirect(Url(c,"/ventas/nueva?vendida=1"));
}).RequireAuthorization();
app.MapPost("/caja/{accion}", async (string accion, HttpContext c, StaffAuth auth, StaffCash cash, IAntiforgery anti) =>
{
    if (!await ValidForm(c, anti)) return Results.BadRequest();
    var user = await CurrentStaff(c, auth);
    if (user is null || !StaffScheduling.CanCreate(user.Role)) return Forbidden(c);
    var form = await c.Request.ReadFormAsync();
    if (!decimal.TryParse(form["monto"].ToString(), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var amount))
        return Results.BadRequest("Monto inválido.");
    try
    {
        if (accion == "abrir") await cash.OpenAsync(user, amount, c.RequestAborted);
        else if (accion == "cerrar") await cash.CloseAsync(user, amount, c.RequestAborted);
        else return Results.NotFound();
    }
    catch (UnauthorizedAccessException) { return Forbidden(c); }
    catch (ArgumentException e) { return Results.Content(StaffPages.Cash(user, await cash.CurrentAsync(user, c.RequestAborted), anti.GetAndStoreTokens(c).RequestToken!, c.Request.PathBase.Value, error:e.Message), "text/html; charset=utf-8", statusCode:400); }
    return Results.Redirect(Url(c, accion == "abrir" ? "/caja?abierta=1" : "/caja?cerrada=1"));
}).RequireAuthorization();
app.MapGet("/citas/nueva", async (HttpContext c, StaffAuth auth, StaffScheduling scheduling, IAntiforgery anti) =>
{
    var user = await CurrentStaff(c, auth);
    if (user is null || !StaffScheduling.CanCreate(user.Role)) return Forbidden(c);
    var choices = await scheduling.ChoicesAsync(user, c.RequestAborted);
    return Html(StaffPages.AppointmentForm(choices, new(0, 0, 0, ""),
        anti.GetAndStoreTokens(c).RequestToken!, basePath: c.Request.PathBase.Value));
}).RequireAuthorization();
app.MapPost("/citas/nueva", async (HttpContext c, StaffAuth auth, StaffScheduling scheduling, IAntiforgery anti) =>
{
    if (!await ValidForm(c, anti)) return Results.BadRequest();
    var user = await CurrentStaff(c, auth);
    if (user is null || !StaffScheduling.CanCreate(user.Role)) return Forbidden(c);
    var form = await c.Request.ReadFormAsync();
    var input = new AppointmentInput(ParseId(form["cliente"].ToString()), ParseId(form["barbero"].ToString()),
        ParseId(form["servicio"].ToString()), form["fecha"].ToString());
    try { await scheduling.CreateAsync(user, input, c.RequestAborted); }
    catch (ArgumentException error)
    {
        var choices = await scheduling.ChoicesAsync(user, c.RequestAborted);
        return Results.Content(StaffPages.AppointmentForm(choices, input,
            anti.GetAndStoreTokens(c).RequestToken!, error.Message, basePath: c.Request.PathBase.Value),
            "text/html; charset=utf-8", statusCode: 400);
    }
    return Results.Redirect(Url(c, "/agenda?creada=1"));
}).RequireAuthorization();
app.MapGet("/citas/{id:long}/editar", async (long id, HttpContext c, StaffAuth auth,
    StaffScheduling scheduling, IAntiforgery anti) =>
{
    var user = await CurrentStaff(c, auth);
    if (user is null || !StaffScheduling.CanCreate(user.Role)) return Forbidden(c);
    var appointment = await scheduling.FindForEditAsync(user, id, c.RequestAborted);
    if (appointment is null) return Results.NotFound();
    var choices = await scheduling.ChoicesAsync(user, c.RequestAborted);
    var input = new AppointmentInput(appointment.ClientId, appointment.EmployeeId,
        appointment.ServiceId, appointment.Date);
    return Html(StaffPages.AppointmentForm(choices, input,
        anti.GetAndStoreTokens(c).RequestToken!, appointmentId: id, basePath: c.Request.PathBase.Value));
}).RequireAuthorization();
app.MapPost("/citas/{id:long}/editar", async (long id, HttpContext c, StaffAuth auth,
    StaffScheduling scheduling, IAntiforgery anti) =>
{
    if (!await ValidForm(c, anti)) return Results.BadRequest();
    var user = await CurrentStaff(c, auth);
    if (user is null || !StaffScheduling.CanCreate(user.Role)) return Forbidden(c);
    var form = await c.Request.ReadFormAsync();
    var input = new AppointmentInput(ParseId(form["cliente"].ToString()), ParseId(form["barbero"].ToString()),
        ParseId(form["servicio"].ToString()), form["fecha"].ToString());
    var choices = await scheduling.ChoicesAsync(user, c.RequestAborted);
    try { await scheduling.EditAsync(user, id, input, c.RequestAborted); }
    catch (ArgumentException error)
    {
        return Results.Content(StaffPages.AppointmentForm(choices, input,
            anti.GetAndStoreTokens(c).RequestToken!, error.Message, id, c.Request.PathBase.Value),
            "text/html; charset=utf-8", statusCode: 400);
    }
    return Results.Redirect(Url(c, "/agenda?actualizada=1"));
}).RequireAuthorization();
app.MapPost("/citas/{id:long}/cancelar", async (long id, HttpContext c, StaffAuth auth,
    StaffScheduling scheduling, IAntiforgery anti) =>
{
    if (!await ValidForm(c, anti)) return Results.BadRequest();
    var user = await CurrentStaff(c, auth);
    if (user is null || !StaffScheduling.CanCreate(user.Role)) return Forbidden(c);
    try { await scheduling.CancelAsync(user, id, c.RequestAborted); }
    catch (ArgumentException error)
    {
        var rows = await auth.AppointmentsAsync(user, c.RequestAborted);
        return Results.Content(StaffPages.Agenda(user, rows, anti.GetAndStoreTokens(c).RequestToken!,
            c.Request.PathBase.Value, error: error.Message), "text/html; charset=utf-8", statusCode: 400);
    }
    return Results.Redirect(Url(c, "/agenda?cancelada=1"));
}).RequireAuthorization();
app.MapPost("/citas/{id:long}/cobrar", async (long id, HttpContext c, StaffAuth auth,
    StaffScheduling scheduling, IAntiforgery anti) =>
{
    if (!await ValidForm(c, anti)) return Results.BadRequest();
    var user = await CurrentStaff(c, auth);
    if (user is null || !StaffScheduling.CanCreate(user.Role)) return Forbidden(c);
    try { await scheduling.PayAsync(user, id, c.RequestAborted); }
    catch (UnauthorizedAccessException) { return Forbidden(c); }
    catch (ArgumentException error)
    {
        var rows = await auth.AppointmentsAsync(user, c.RequestAborted);
        return Results.Content(StaffPages.Agenda(user, rows, anti.GetAndStoreTokens(c).RequestToken!,
            c.Request.PathBase.Value, error: error.Message), "text/html; charset=utf-8", statusCode: 400);
    }
    return Results.Redirect(Url(c, "/agenda?cobrada=1"));
}).RequireAuthorization();
app.MapPost("/agenda/{id:long}/iniciar", async (long id, HttpContext c, StaffAuth auth,
    StaffScheduling scheduling, IAntiforgery anti) =>
    await ChangeService(c, auth, scheduling, anti, id, false)).RequireAuthorization();
app.MapPost("/agenda/{id:long}/finalizar", async (long id, HttpContext c, StaffAuth auth,
    StaffScheduling scheduling, IAntiforgery anti) =>
    await ChangeService(c, auth, scheduling, anti, id, true)).RequireAuthorization();
app.MapGet("/clientes", async (HttpContext c, StaffAuth auth, StaffClients clients) =>
{
    var user = await CurrentStaff(c, auth);
    if (user is null || !StaffClients.CanManage(user.Role)) return Forbidden(c);
    var search = c.Request.Query["buscar"].ToString();
    var rows = await clients.SearchAsync(user, search, c.RequestAborted);
    return Html(StaffPages.Clients(rows, search, c.Request.Query.ContainsKey("guardado"), c.Request.PathBase.Value));
}).RequireAuthorization();
app.MapGet("/clientes/nuevo", async (HttpContext c, StaffAuth auth, IAntiforgery anti) =>
{
    var user = await CurrentStaff(c, auth);
    if (user is null || !StaffClients.CanManage(user.Role)) return Forbidden(c);
    return Html(StaffPages.ClientForm(0, new("", "", ""), anti.GetAndStoreTokens(c).RequestToken!, basePath: c.Request.PathBase.Value));
}).RequireAuthorization();
app.MapPost("/clientes/nuevo", async (HttpContext c, StaffAuth auth, StaffClients clients, IAntiforgery anti) =>
    await SaveClient(c, auth, clients, anti, 0)).RequireAuthorization();
app.MapGet("/clientes/{id:long}/editar", async (long id, HttpContext c, StaffAuth auth, StaffClients clients, IAntiforgery anti) =>
{
    var user = await CurrentStaff(c, auth);
    if (user is null || !StaffClients.CanManage(user.Role)) return Forbidden(c);
    var client = await clients.FindAsync(user, id, c.RequestAborted);
    return client is null ? Results.NotFound() : Html(StaffPages.ClientForm(id,
        new(client.Name, client.Phone, client.Email), anti.GetAndStoreTokens(c).RequestToken!, basePath: c.Request.PathBase.Value));
}).RequireAuthorization();
app.MapPost("/clientes/{id:long}/editar", async (long id, HttpContext c, StaffAuth auth, StaffClients clients, IAntiforgery anti) =>
    await SaveClient(c, auth, clients, anti, id)).RequireAuthorization();
app.MapPost("/salir", async (HttpContext c, IAntiforgery anti) =>
{
    if (!await ValidForm(c, anti)) return Results.BadRequest();
    await c.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
    return Results.Redirect(Url(c, "/entrar"));
}).RequireAuthorization();
app.MapGet("/denegado", (HttpContext c) => Forbidden(c));
app.Run();

static IResult Html(string value) => Results.Content(value, "text/html; charset=utf-8");
static IResult Forbidden(HttpContext c) => Results.Content(StaffPages.Denied(c.Request.PathBase.Value), "text/html; charset=utf-8", statusCode: 403);
static string Url(HttpContext c, string path) => c.Request.PathBase + path;
static long ParseId(string value) => long.TryParse(value, out var id) ? id : 0;
static async Task<StaffIdentity?> CurrentStaff(HttpContext c, StaffAuth auth) =>
    long.TryParse(c.User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
        ? await auth.CurrentAsync(id, c.RequestAborted) : null;
static async Task<IResult> SaveClient(HttpContext c, StaffAuth auth, StaffClients clients, IAntiforgery anti, long id)
{
    if (!await ValidForm(c, anti)) return Results.BadRequest();
    var user = await CurrentStaff(c, auth);
    if (user is null || !StaffClients.CanManage(user.Role)) return Forbidden(c);
    var form = await c.Request.ReadFormAsync();
    var input = new ClientInput(form["nombre"].ToString(), form["telefono"].ToString(), form["correo"].ToString());
    try { await clients.SaveAsync(user, id, input, c.RequestAborted); }
    catch (ArgumentException e)
    {
        return Results.Content(StaffPages.ClientForm(id, input,
            anti.GetAndStoreTokens(c).RequestToken!, e.Message, c.Request.PathBase.Value), "text/html; charset=utf-8", statusCode: 400);
    }
    return Results.Redirect(Url(c, "/clientes?guardado=1"));
}
static async Task<IResult> ChangeService(HttpContext c, StaffAuth auth, StaffScheduling scheduling,
    IAntiforgery anti, long id, bool complete)
{
    if (!await ValidForm(c, anti)) return Results.BadRequest();
    var user = await CurrentStaff(c, auth);
    if (user is null) return Forbidden(c);
    try { await scheduling.ChangeServiceStateAsync(user, id, complete, c.RequestAborted); }
    catch (UnauthorizedAccessException) { return Forbidden(c); }
    catch (ArgumentException error)
    {
        var rows = await auth.AppointmentsAsync(user, c.RequestAborted);
        return Results.Content(StaffPages.Agenda(user, rows, anti.GetAndStoreTokens(c).RequestToken!,
            c.Request.PathBase.Value, error: error.Message), "text/html; charset=utf-8", statusCode: 400);
    }
    return Results.Redirect(Url(c, "/agenda"));
}
static async Task<bool> ValidForm(HttpContext c, IAntiforgery anti)
{
    try { await anti.ValidateRequestAsync(c); return true; }
    catch (AntiforgeryValidationException) { return false; }
}
public partial class Program { }
