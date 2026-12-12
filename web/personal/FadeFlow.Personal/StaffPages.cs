using System.Globalization;
using System.Text.Encodings.Web;

namespace FadeFlow.Personal;

public static class StaffPages
{
    private static string E(string value) => HtmlEncoder.Default.Encode(value);
    private const string Css = """
        :root{font-family:Inter,'Segoe UI',sans-serif;color:#eef3fa;background:#0f172a}*{box-sizing:border-box}
        body{margin:0;min-height:100vh;background:radial-gradient(ellipse at 50% -25%,#203b62 0,transparent 58%),#0f172a}a{color:#a9c8ff}header{display:flex;justify-content:space-between;align-items:center;gap:1rem;padding:1rem 1.5rem;background:#14223b;border-bottom:1px solid #334b6a}
        header strong{font-size:1.2rem;letter-spacing:.02em}header span,.muted{color:#b9c8da}main{width:min(100% - 2rem,1120px);margin:2rem auto}
        .panel{background:#192b49;border:1px solid #385272;border-radius:16px;padding:2rem;box-shadow:0 15px 40px #0003}.auth{max-width:430px;margin:0 auto}
        h1{font-size:1.8rem;margin:.2rem 0 1.5rem}h2{font-size:1.2rem}label{display:block;margin:1rem 0 .4rem}
        input:not([type=hidden]),select{width:100%;padding:.85rem;border:1px solid #6480a2;border-radius:9px;background:#101e35;color:white;font:inherit}
        input:focus{outline:2px solid #78a9ff}button{border:0;border-radius:9px;padding:.85rem 1.1rem;background:#2970e2;color:white;font:inherit;font-weight:700;cursor:pointer}
        button:hover{background:#3c84f3}.auth button{width:100%;margin-top:1.4rem}.notice{padding:.8rem 1rem;border:1px solid #e9af51;color:#ffd38a;border-radius:9px;margin-bottom:1rem}
        .grid{display:grid;grid-template-columns:repeat(auto-fit,minmax(210px,1fr));gap:1rem}.card{padding:1.2rem;background:#10213b;border:1px solid #385272;border-radius:12px}.card p{color:#b9c8da;margin-bottom:0}
        .dashboard-panel{padding:clamp(1.25rem,3vw,2.25rem)}.dashboard-heading{display:flex;justify-content:space-between;align-items:flex-start;gap:1rem;margin-bottom:1.6rem}.dashboard-heading h1{margin:.2rem 0 .5rem}.eyebrow{margin:0;color:#8fb5f4;text-transform:uppercase;font-size:.75rem;font-weight:700;letter-spacing:.12em}.dashboard-heading .exit{float:none}.dashboard-heading .exit button{margin:0}.dashboard-summary{margin-bottom:2rem}.dashboard-summary .card{min-height:112px}.dashboard-summary h2{margin:.1rem 0 .55rem}.dashboard-section{border-top:1px solid #385272;padding-top:1.5rem}.section-heading{margin-bottom:1rem}.section-heading h2{margin:0 0 .35rem}.section-heading p{margin:0;color:#b9c8da}
        .quick-links{grid-template-columns:repeat(auto-fit,minmax(min(100%,230px),1fr))}.quick-link{display:flex;align-items:center;gap:.85rem;min-height:82px;padding:1rem;background:#10213b;border:1px solid #385272;border-radius:12px;color:#eef3fa;text-decoration:none;transition:background .18s,border-color .18s,transform .18s}.quick-link:hover{background:#182f50;border-color:#6591c9;transform:translateY(-2px)}.quick-link:focus-visible{outline:3px solid #8fb5f4;outline-offset:2px}.quick-link-icon{display:grid;place-items:center;flex:0 0 40px;height:40px;border-radius:10px;background:#203c64;color:#a9c8ff;font-weight:800}.quick-link-copy{min-width:0}.quick-link-copy strong{display:block}.quick-link-copy small{display:block;margin-top:.25rem;color:#b9c8da}.quick-link-arrow{margin-left:auto;color:#a9c8ff;font-size:1.25rem}
        body:has(.workspace)>header{display:none}body:has(.workspace)>main{width:100%;max-width:none;margin:0;padding:0}.workspace{width:100%;max-width:none;margin:0;display:grid;grid-template-columns:210px minmax(0,1fr);min-height:100vh}.workspace-side{padding:1rem;background:#111e33;border-right:1px solid #334b6a}.workspace-side nav{position:sticky;top:1rem;display:grid;gap:.35rem}.workspace-side a{display:flex;gap:.7rem;align-items:center;padding:.75rem .85rem;border-radius:9px;text-decoration:none;color:#dce8f6;font-weight:650}.workspace-side a:hover,.workspace-side a[aria-current=page]{background:#19475e;color:#fff}.side-icon{color:#43c6da;font-size:1.1rem}.workspace-content{width:auto;max-width:none;min-width:0;margin:0;padding:1.4rem clamp(1rem,2vw,2rem);overflow:hidden}.workspace-top{display:flex;align-items:center;gap:.8rem;flex-wrap:wrap;margin-bottom:1.25rem}.workspace-top form{display:flex;align-items:center;gap:.5rem;flex-wrap:wrap}.workspace-top label{margin:0}.workspace-top input{width:auto;padding:.65rem}.workspace-top .spacer{flex:1}.workspace-title{margin:0 auto 1rem 0}.workspace-title h1{margin:0 0 .3rem}.role-summary{padding:1rem 1.15rem;margin:1rem 0;background:#10213b;border:1px solid #385272;border-left:4px solid #43c6da;border-radius:10px}.role-summary h2{margin:.1rem 0 .5rem}.role-summary p{margin:.35rem 0}.kpis{display:grid;grid-template-columns:repeat(4,minmax(140px,1fr));gap:.8rem;margin-bottom:1rem}.kpi{padding:1rem 1.1rem;background:#1d2a3d;border:1px solid #344a66;border-radius:14px;min-width:0}.kpi span{display:block;color:#dce8f6;font-size:.9rem}.kpi strong{display:block;font-size:1.8rem;margin-top:.45rem;color:#66d8e6}.kpi:nth-child(2) strong{color:#9fb7ff}.kpi:nth-child(3) strong{color:#d0a8ff}.kpi:nth-child(4) strong{color:#ff91b0}.dashboard-actions{display:flex;gap:.6rem;align-items:center;flex-wrap:wrap;margin:1rem 0}.alerts{display:flex;flex-wrap:wrap;gap:.55rem 1rem;color:#ffd38a;margin:1rem 0}.dashboard-charts{display:grid;grid-template-columns:1fr;gap:.8rem}.chart{padding:1rem 1.25rem;background:#1d2a3d;border-radius:14px;min-width:0}.chart h2{text-align:center;margin:.1rem 0 1rem}.bars{display:flex;align-items:end;gap:.55rem;height:155px;overflow-x:auto;border-bottom:1px solid #546983;padding:.2rem .4rem 0}.bar-item{height:100%;min-width:44px;flex:1;display:flex;flex-direction:column;justify-content:end;align-items:center;gap:.35rem;color:#b9c8da;font-size:.72rem}.bar{width:min(100%,34px);min-height:3px;background:#2861ce;border-radius:4px 4px 0 0}.chart-note{color:#b9c8da;text-align:center;font-size:.78rem;margin:.55rem 0 0}.workspace .panel{padding:1.15rem;margin-top:1rem}.workspace .table-wrap{max-width:100%}.role-caption{color:#b9c8da;margin:.2rem 0 0}
        .table-wrap{overflow-x:auto}table{width:100%;border-collapse:collapse;min-width:580px}th,td{text-align:left;padding:.8rem;border-bottom:1px solid #385272}th{color:#b9c8da}nav{margin-bottom:1.2rem}
        .actions{display:flex;gap:.8rem;flex-wrap:wrap;align-items:center;margin:1.2rem 0}.actions input{max-width:360px}.button-link{display:inline-block;padding:.8rem 1rem;border-radius:9px;background:#2970e2;color:white;text-decoration:none;font-weight:700}.button-link:hover{background:#3c84f3}.inline-form{display:inline}.inline-form input{width:6rem;padding:.5rem}.inline-form button{padding:.5rem .7rem;white-space:nowrap}.sr-only{position:absolute;width:1px;height:1px;padding:0;margin:-1px;overflow:hidden;clip:rect(0,0,0,0);white-space:nowrap;border:0}
        .exit{float:right}.exit button{background:#344f72;padding:.6rem .9rem}@media(max-width:850px){.workspace{grid-template-columns:1fr}.workspace-side{padding:.45rem .75rem;border-right:0;border-bottom:1px solid #334b6a}.workspace-side nav{position:static;display:flex;overflow-x:auto;gap:.25rem}.workspace-side a{white-space:nowrap}.workspace-content{padding:1rem}.kpis{grid-template-columns:repeat(2,minmax(130px,1fr))}}@media(max-width:600px){header{flex-direction:row;align-items:center}header span{font-size:.9rem}main{margin:1.25rem auto}.panel{padding:1.3rem}.dashboard-heading{align-items:center}.dashboard-heading h1{font-size:1.5rem}.quick-links{grid-template-columns:1fr}.workspace{min-height:calc(100vh - 58px)}.workspace-content{padding:.8rem}.workspace-top{align-items:stretch}.workspace-top form{width:100%}.workspace-top form label{flex:1}.workspace-top input{width:100%}.kpis{grid-template-columns:repeat(2,minmax(0,1fr));gap:.55rem}.kpi{padding:.8rem}.kpi strong{font-size:1.4rem}.bars{height:125px}.chart{padding:.8rem}.workspace .panel{padding:.8rem}}
        """;
    private static string Layout(string title, string body, string? basePath = null) => $"""
        <!doctype html><html lang="es"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1,viewport-fit=cover"><meta name="theme-color" content="#14223b"><meta name="mobile-web-app-capable" content="yes"><meta name="apple-mobile-web-app-capable" content="yes"><meta name="apple-mobile-web-app-title" content="FadeFlow">
        <meta name="robots" content="noindex,nofollow"><base href="{E((basePath ?? "").TrimEnd('/') + "/")}"><link rel="manifest" href="manifest.webmanifest"><link rel="icon" type="image/png" sizes="192x192" href="icons/fadeflow-192.png"><link rel="apple-touch-icon" href="icons/fadeflow-192.png"><title>{E(title)} · FadeFlow</title><style>{Css}</style></head><body><header><strong>FadeFlow</strong><span>Acceso del personal</span></header><main>{body}</main><script>if('serviceWorker' in navigator)navigator.serviceWorker.register(new URL('service-worker.js',document.baseURI),Object.fromEntries([['scope',new URL('.',document.baseURI).pathname]])).catch(Function.prototype);</script></body></html>
        """;
    private static string Error(string? message) => message is null ? "" : $"<p class=\"notice\" role=\"alert\">{E(message)}</p>";

    public static string Login(string token, string? message = null, string? basePath = null) => Layout("Iniciar sesión", $"""
        <section class="panel auth"><h1>Iniciar sesión</h1><p class="muted">Utiliza tu cuenta de FadeFlow.</p>{Error(message)}
        <form method="post" action="entrar"><input type="hidden" name="__RequestVerificationToken" value="{E(token)}">
        <label for="usuario">Usuario</label><input id="usuario" name="usuario" autocomplete="username" maxlength="30" required>
        <label for="password">Contraseña</label><input id="password" type="password" name="password" autocomplete="current-password" required>
        <button type="submit">Continuar</button></form><p><a href="instalar.html">Instalar FadeFlow en Android</a></p></section>
        """, basePath);
    public static string Verify(string token, string? message = null, string? basePath = null) => Layout("Verificar acceso", $"""
        <section class="panel auth"><h1>Verificar acceso</h1><p class="muted">Escribe el código de seis dígitos de tu aplicación de autenticación.</p>{Error(message)}
        <form method="post" action="verificar"><input type="hidden" name="__RequestVerificationToken" value="{E(token)}">
        <label for="codigo">Código</label><input id="codigo" name="codigo" inputmode="numeric" pattern="[0-9][0-9][0-9][0-9][0-9][0-9]" maxlength="6" autocomplete="one-time-code" required>
        <button type="submit">Entrar</button></form><p><a href="entrar">Volver al inicio</a></p></section>
        """, basePath);
    public static string Home(StaffIdentity user, StaffDashboardData data, string token,
        DateOnly from, DateOnly to, string? basePath = null)
    {
        string scope = user.Role switch
        {
            StaffRoles.Administrador => "Administración, operaciones y reportes",
            StaffRoles.Encargado => "Operación diaria y supervisión",
            StaffRoles.Recepcionista => "Agenda, clientes y caja",
            StaffRoles.Barbero => "Agenda y comisiones propias",
            _ => "Acceso restringido"
        };
        var links = new List<(string Title, string Href, string Icon)> { ("Dashboard", "", "▦"), (user.Role == StaffRoles.Barbero ? "Mi agenda" : "Citas", "agenda", "▣") };
        if (StaffClients.CanManage(user.Role)) links.Add(("Clientes", "clientes", "♙"));
        links.Add(("Reportes", "reportes", "▤"));
        if (StaffReports.Allowed(user.Role, "Comisiones")) links.Add((user.Role == StaffRoles.Barbero ? "Mis comisiones" : "Comisiones", "reportes?tipo=Comisiones", "▤"));
        if (StaffUsers.CanManage(user.Role)) links.Add(("Usuarios", "usuarios", "♙"));
        if (StaffScheduling.CanCreate(user.Role))
        {
            links.Add(("Caja", "caja", "▤")); links.Add(("Ventas", "ventas/nueva", "▤")); links.Add(("Combos", "combos", "▤"));
        }
        if (StaffPermissions.CanManageInventory(user.Role)) links.Add(("Inventario", "inventario", "▤"));
        if (StaffPermissions.CanChangeCriticalSettings(user.Role)) links.Add(("Configuración", "configuracion", "⚙"));
        var sidebar = string.Join("", links.Select((x, i) => $"<a href=\"{E(x.Href)}\"{(i == 0 ? " aria-current=\"page\"" : "")}><span class=\"side-icon\" aria-hidden=\"true\">{E(x.Icon)}</span>{E(x.Title)}</a>"));
        var kpis = string.Join("", data.Kpis.Select(k => $"<article class=\"kpi\"><span>{E(k.Label)}</span><strong>{k.Value.ToString(k.Currency ? "N2" : "N0", k.Currency ? CultureInfo.GetCultureInfo("es-DO") : CultureInfo.InvariantCulture)}</strong></article>"));
        string Chart(string title, IReadOnlyList<DashboardPoint> points, string footer)
        {
            var max = Math.Max(1, points.Count == 0 ? 1 : points.Max(x => x.Value));
            var bars = points.Count == 0 ? "<p class=\"muted\">Sin datos para este período.</p>" : string.Join("", points.Select(p => $"<div class=\"bar-item\" title=\"{E(p.Label)}: {p.Value}\"><span>{p.Value}</span><div class=\"bar\" style=\"height:{Math.Max(2, p.Value * 100 / max)}%\"></div><span>{E(p.Label)}</span></div>"));
            return $"<section class=\"chart\"><h2>{E(title)}</h2><div class=\"bars\" role=\"img\" aria-label=\"{E(title)}\">{bars}</div><p class=\"chart-note\">{E(footer)}</p></section>";
        }
        var alerts = string.Join(" <span aria-hidden=\"true\">•</span> ", data.Alerts.Select(a =>
            $"<span>{E(a.Key)}: {E(a.Value.ToString(a.Key.EndsWith("RD$", StringComparison.Ordinal) ? "N2" : "N0", CultureInfo.GetCultureInfo("es-DO")))}{(a.Key.EndsWith("RD$", StringComparison.Ordinal) ? " RD$" : "")}</span>"));
        var activityRows = string.Join("", data.Recent.Select(x => $"<tr><td>{E(x.Date.ToString("dd/MM/yyyy HH:mm"))}</td><td>{E(x.Customer)}</td><td>{E(x.Service)}</td><td>{E(x.Status)}</td></tr>"));
        if (activityRows.Length == 0) activityRows = "<tr><td colspan=\"4\">No hay citas en el período seleccionado.</td></tr>";
        var actions = new List<string> { $"<a class=\"button-link\" href=\"agenda\">{(user.Role == StaffRoles.Barbero ? "Mi agenda" : "Citas")}</a>" };
        if (StaffScheduling.CanCreate(user.Role)) actions.AddRange(["<a class=\"button-link\" href=\"citas/nueva\">+ Agendar cita</a>", "<a class=\"button-link\" href=\"ventas/nueva\">Punto de venta</a>", "<a class=\"button-link\" href=\"caja\">Caja</a>"]);
        var homeScope = StaffPermissions.HomeScope(user.Role);
        return Layout("Dashboard", $"""
            <div class="workspace"><aside class="workspace-side"><nav aria-label="Navegación del personal">{sidebar}</nav></aside>
            <main class="workspace-content"><div class="workspace-top"><strong>FadeFlow</strong><span class="muted">{E(user.Name)} · {E(StaffPermissions.DisplayRole(user.Role))}</span><span class="spacer"></span>
            <form method="post" action="salir"><input type="hidden" name="__RequestVerificationToken" value="{E(token)}"><button type="submit">Cerrar sesión</button></form>
            </div><div class="workspace-top"><form method="get" action=""><label>Desde <input type="date" name="desde" value="{from:yyyy-MM-dd}" required></label><label>Hasta <input type="date" name="hasta" value="{to:yyyy-MM-dd}" required></label><button>Actualizar</button></form></div>
            <div class="workspace-title"><h1>Dashboard</h1><p class="role-caption">{E(scope)} · período {from:dd/MM/yyyy} – {to:dd/MM/yyyy}</p></div>
            <section class="role-summary" aria-labelledby="role-summary-title"><h2 id="role-summary-title">Permisos de tu rol · {E(StaffPermissions.DisplayRole(user.Role))}</h2><p>{E(homeScope.Summary)}</p><p class="muted">{E(homeScope.Restriction)}</p></section>
            <section class="kpis" aria-label="Indicadores del período">{kpis}</section><div class="dashboard-actions">{string.Join("", actions)}</div>
            {(alerts.Length == 0 ? "" : $"<div class=\"alerts\" role=\"status\">{alerts}</div>")}
            <div class="dashboard-charts">{Chart("Servicios reservados", data.Services, "Reservas por servicio")}{Chart("Citas por día", data.Days, "Conteo diario")}</div>
            <section class="panel"><h2>Actividad reciente</h2><div class="table-wrap"><table><thead><tr><th>Fecha</th><th>Cliente</th><th>Servicio</th><th>Estado</th></tr></thead><tbody>{activityRows}</tbody></table></div></section>
            </main></div>
            """, basePath);
    }
    public static string SaleForm(SaleData data,string token,string? basePath=null,string? error=null,bool sold=false)
    {
        var clients=string.Join("",data.Clients.Select(x=>$"<option value=\"{x.Id}\">{E(x.Name)}</option>"));
        var products=string.Join("",data.Products.Select(x=>$"<label>{E(x.Name)} · {x.Price:C} · disponibles {x.Stock}<input type=\"number\" name=\"producto_{x.Id}\" min=\"0\" max=\"10000\" value=\"0\" {(x.Stock==0?"disabled":"")}></label>"));
        var msg=sold?"Venta registrada; inventario, caja y puntos actualizados.":"";
        return Layout("Nueva venta",$"<nav><a href=\"\">← Panel</a></nav><section class=\"panel auth\"><h1>Venta de productos</h1>{Error(error)}{(msg==""?"":$"<p class=\"notice\">{msg}</p>")}<form method=\"post\" action=\"ventas/nueva\"><input type=\"hidden\" name=\"__RequestVerificationToken\" value=\"{E(token)}\"><label>Cliente<select name=\"cliente\" required><option value=\"\">Seleccione</option>{clients}</select></label><h2>Productos y cantidades</h2>{products}<label>Método de pago<select name=\"metodo\"><option>EFECTIVO</option><option>TARJETA</option><option>TRANSFERENCIA</option></select></label><label>Efectivo recibido (para pagos en efectivo)<input type=\"number\" min=\"0\" step=\"0.01\" name=\"recibido\" value=\"0\" required></label><button>Registrar venta</button></form></section>",basePath);
    }
    public static string Reports(StaffIdentity user,ReportData? report,string token,string from,string to,string kind,string? basePath=null,string? error=null)
    {
        var kinds=new[]{"Citas","Comisiones","Ventas","Caja","Inventario"}.Where(k=>StaffReports.Allowed(user.Role,k));
        var opts=string.Join("",kinds.Select(k=>$"<option {(k==kind?"selected":"")}>{k}</option>"));
        var today=DateOnly.FromDateTime(PublicReservations.BusinessNow()).ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
        var dailyReport=user.Role==StaffRoles.Encargado&&(kind is "Ventas" or "Caja");
        var reportScope= user.Role==StaffRoles.Barbero ? "Este reporte solo contiene tus citas y comisiones." :
            user.Role==StaffRoles.Encargado&&dailyReport ? "Como Encargado, los reportes de ventas y caja se limitan al día actual." :
            user.Role==StaffRoles.Recepcionista ? "Tu acceso a reportes se limita a información operativa de citas." : "";
        string table="";if(report is not null){var head=string.Join("",report.Columns.Select(x=>$"<th>{E(x)}</th>"));var rows=string.Join("",report.Rows.Select(row=>$"<tr>{string.Join("",row.Select(value=>$"<td>{E(value)}</td>"))}</tr>"));if(rows=="")rows=$"<tr><td colspan=\"{report.Columns.Count}\">Sin resultados para el período.</td></tr>";table=$"<div class=\"table-wrap\"><table><thead><tr>{head}</tr></thead><tbody>{rows}</tbody></table></div>";}
        return Layout("Reportes",$"<nav><a href=\"\">← Panel</a></nav><section class=\"panel\"><h1>Reportes</h1>{Error(error)}{(reportScope==""?"":$"<p class=\"muted\">{E(reportScope)}</p>")}<form method=\"get\" action=\"reportes\"><label>Tipo<select name=\"tipo\">{opts}</select></label><label>Desde<input type=\"date\" name=\"desde\" value=\"{(dailyReport?today:E(from))}\" {(dailyReport?$"max=\"{today}\" readonly":"")} required></label><label>Hasta<input type=\"date\" name=\"hasta\" value=\"{(dailyReport?today:E(to))}\" {(dailyReport?$"max=\"{today}\" readonly":"")} required></label><button>Consultar</button></form>{table}</section>",basePath);
    }
    public static string ComboForm(ComboData data,string token,string? basePath=null,bool sold=false,string? error=null)
    {
        var clients=string.Join("",data.Clients.Select(x=>$"<option value=\"{x.Id}\">{E(x.Name)}</option>"));
        var combos=string.Join("",data.Combos.Select(x=>$"<option value=\"{x.Id}\">{E(x.Name)} · {x.Price:C}{(x.HasServices?" · incluye servicios":"")}</option>"));
        var barbers=string.Join("",data.Barbers.Select(x=>$"<option value=\"{x.Id}\">{E(x.Name)}</option>"));
        return Layout("Venta de combo",$"<nav><a href=\"\">← Panel</a></nav><section class=\"panel auth\"><h1>Venta de combo</h1>{Error(error)}{(sold?"<p class=\"notice\">Combo vendido; caja, existencias, comisiones y puntos actualizados.</p>":"")}<form method=\"post\" action=\"combos\"><input type=\"hidden\" name=\"__RequestVerificationToken\" value=\"{E(token)}\"><label>Combo<select name=\"combo\" required><option value=\"\">Seleccione</option>{combos}</select></label><label>Cliente<select name=\"cliente\" required><option value=\"\">Seleccione</option>{clients}</select></label><label>Barbero (si el combo incluye servicios)<select name=\"barbero\"><option value=\"0\">No aplica</option>{barbers}</select></label><label>Método de pago<select name=\"metodo\"><option>EFECTIVO</option><option>TARJETA</option><option>TRANSFERENCIA</option></select></label><label>Efectivo recibido<input type=\"number\" name=\"recibido\" min=\"0\" step=\"0.01\" value=\"0\" required></label><button>Vender combo</button></form></section>",basePath);
    }
    public static string Users(UserOptions data,string token,string? basePath=null,string? error=null)
    {
        var roles=data.Roles.ToArray();
        string Form(long id,string name,string username,string email,long role,bool active)=>$"<form method=\"post\" action=\"usuarios\"><input type=\"hidden\" name=\"__RequestVerificationToken\" value=\"{E(token)}\"><input type=\"hidden\" name=\"id\" value=\"{id}\"><label>Nombre<input name=\"nombre\" value=\"{E(name)}\" required maxlength=\"150\"></label><label>Usuario<input name=\"usuario\" value=\"{E(username)}\" required maxlength=\"30\"></label><label>Correo<input type=\"email\" name=\"correo\" value=\"{E(email)}\" required></label><label>Rol<select name=\"rol\">{string.Join("",roles.Select(r=>$"<option value=\"{r.Id}\"{(r.Id==role?" selected":"")}>{E(r.Name)}</option>"))}</select></label><label>Contraseña {(id==0?"(obligatoria)":"(déjala vacía para conservarla)")}<input type=\"password\" name=\"password\" minlength=\"10\" maxlength=\"60\" {(id==0?"required":"")}></label><label><input type=\"checkbox\" name=\"activo\" {(active?"checked":"")}> Cuenta activa</label><button>Guardar</button></form>";
        var rows=string.Join("",data.Users.Select(u=>$"<article class=\"card\"><h2>{E(u.Name)} · {E(u.Role)}</h2><p>{E(u.Username)} · {E(u.Email)} · {(u.Active?"Activa":"Inactiva")} · {(u.TwoFactor?"2FA lista":"2FA pendiente")}</p>{Form(u.Id,u.Name,u.Username,u.Email,data.Roles.First(r=>r.Name==u.Role).Id,u.Active)}</article>"));
        return Layout("Usuarios",$"<nav><a href=\"\">← Panel</a></nav><section class=\"panel\"><h1>Usuarios</h1>{Error(error)}<h2>Crear cuenta</h2>{Form(0,"","","",0,true)}<h2>Cuentas existentes</h2><div class=\"grid\">{rows}</div></section>",basePath);
    }

    public static string Inventory(InventoryData data, StaffIdentity user, string token, string? basePath = null, string? message = null, string? error = null)
    {
        var products = string.Join("", data.Products.Select(p => $"<tr><td>{E(p.Code)}</td><td>{E(p.Name)}</td><td>{E(p.Category)}</td><td>{p.Price.ToString("N2", CultureInfo.GetCultureInfo("es-DO"))}</td><td>{p.Stock}</td><td>{p.Minimum}</td></tr>"));
        if (products.Length == 0) products = "<tr><td colspan=\"6\">Aún no hay productos registrados.</td></tr>";
        var lots = string.Join("", data.Lots.Select(l => $"<option value=\"{l.Id}\">{E(l.Product)} · {E(l.Code)} · vence {l.Expires:dd/MM/yyyy} · {l.Quantity} unidades</option>"));
        var suppliers = string.Join("", data.Suppliers.Select(s => $"<option value=\"{s.Id}\">{E(s.Name)}</option>"));
        var productOptions = string.Join("", data.Products.Where(p => p.Stock >= 0).Select(p => $"<option value=\"{p.Id}\">{E(p.Name)} · {p.Code}</option>"));
        var sidebar = "<a href=\"\">Dashboard</a><a href=\"agenda\">Agenda</a><a href=\"clientes\">Clientes</a><a href=\"reportes?tipo=Inventario\" aria-current=\"page\">Inventario</a>";
        if (StaffUsers.CanManage(user.Role)) sidebar += "<a href=\"usuarios\">Usuarios</a>";
        if (StaffScheduling.CanCreate(user.Role)) sidebar += "<a href=\"caja\">Caja</a><a href=\"ventas/nueva\">Ventas</a><a href=\"combos\">Combos</a>";
        var catalogForm = StaffPermissions.CanManageCatalog(user.Role) ? $"""
            <section class="panel"><h2>Registrar producto</h2><form method="post" action="inventario/productos"><input type="hidden" name="__RequestVerificationToken" value="{E(token)}"><div class="grid"><label>Código<input name="codigo" maxlength="40" required></label><label>Nombre<input name="nombre" maxlength="150" required></label><label>Categoría<input name="categoria" maxlength="80" required></label><label>Precio de venta (RD$)<input name="precio" type="number" min="0.01" max="10000000" step="0.01" required></label><label>Stock mínimo<input name="minimo" type="number" min="0" max="100000" value="3" required></label></div><div class="actions"><button>Guardar producto</button></div></form></section>
            """ : "";
        return Layout("Inventario", $"""
            <div class="workspace"><aside class="workspace-side"><nav aria-label="Navegación del personal">{sidebar}</nav></aside><main class="workspace-content">
            <div class="workspace-top"><strong>FadeFlow</strong><span class="muted">{E(user.Name)} · {E(StaffPermissions.DisplayRole(user.Role))}</span><span class="spacer"></span><a href="">Dashboard</a></div>
            <div class="workspace-title"><h1>Inventario</h1><p class="role-caption">Existencias vigentes por lote; los cambios quedan registrados.</p></div>
            {(message is null ? "" : $"<p class=\"notice\" role=\"status\">{E(message)}</p>")}{Error(error)}
            <section class="panel"><h2>Productos y existencias</h2><div class="table-wrap"><table><thead><tr><th>Código</th><th>Producto</th><th>Categoría</th><th>Precio RD$</th><th>Disponible</th><th>Mínimo</th></tr></thead><tbody>{products}</tbody></table></div></section>
            {catalogForm}
            <section class="panel"><h2>Registrar proveedor</h2><form method="post" action="inventario/proveedores"><input type="hidden" name="__RequestVerificationToken" value="{E(token)}"><div class="grid"><label>Nombre<input name="nombre" maxlength="150" required></label><label>Teléfono<input name="telefono" maxlength="30" required></label></div><div class="actions"><button>Guardar proveedor</button></div></form></section>
            <section class="panel"><h2>Registrar entrada de compra</h2><form method="post" action="inventario/entradas"><input type="hidden" name="__RequestVerificationToken" value="{E(token)}"><div class="grid"><label>Proveedor<select name="proveedor" required><option value="">Selecciona proveedor</option>{suppliers}</select></label><label>Producto<select name="producto" required><option value="">Selecciona producto</option>{productOptions}</select></label><label>Código del lote<input name="lote" maxlength="60" required></label><label>Vencimiento<input name="vencimiento" type="date" value="{DateOnly.FromDateTime(PublicReservations.BusinessNow()):yyyy-MM-dd}" required></label><label>Costo unitario RD$<input name="costo" type="number" min="0.01" step="0.01" required></label><label>Cantidad<input name="cantidad" type="number" min="1" max="100000" required></label></div><div class="actions"><button>Registrar entrada</button></div></form></section>
            <section class="panel"><h2>Ajustar existencias</h2><form method="post" action="inventario/ajustes"><input type="hidden" name="__RequestVerificationToken" value="{E(token)}"><label>Lote<select name="lote" required><option value="">Selecciona lote</option>{lots}</select></label><div class="grid"><label>Ajuste (+ entrada / − salida)<input name="delta" type="number" min="-100000" max="100000" required></label><label>Motivo<input name="motivo" maxlength="240" required></label></div><div class="actions"><button>Aplicar ajuste</button></div></form></section>
            </main></div>
            """, basePath);
    }

    public static string Settings(IReadOnlyList<BarberCommissionSetting> barbers, string token, string? basePath = null, string? message = null, string? error = null)
    {
        var rows = string.Join("", barbers.Select(b => $"<tr><td>{E(b.Name)}</td><td>{E(b.Username)}</td><td><form method=\"post\" action=\"configuracion/comisiones\" class=\"inline-form\"><input type=\"hidden\" name=\"__RequestVerificationToken\" value=\"{E(token)}\"><input type=\"hidden\" name=\"empleado\" value=\"{b.EmployeeId}\"><label class=\"sr-only\" for=\"commission-{b.EmployeeId}\">Porcentaje de {E(b.Name)}</label><input id=\"commission-{b.EmployeeId}\" name=\"porcentaje\" type=\"number\" min=\"0\" max=\"100\" step=\"0.01\" value=\"{b.Percentage.ToString("0.##", CultureInfo.InvariantCulture)}\" required><button>Guardar</button></form></td></tr>"));
        if (rows.Length == 0) rows = "<tr><td colspan=\"3\">No hay barberos activos vinculados al módulo de empleados.</td></tr>";
        return Layout("Configuración", $"""
            <div class="workspace"><aside class="workspace-side"><nav aria-label="Navegación del personal"><a href="">Dashboard</a><a href="agenda">Agenda</a><a href="clientes">Clientes</a><a href="usuarios">Usuarios</a><a href="inventario">Inventario</a><a href="configuracion" aria-current="page">Configuración</a></nav></aside><main class="workspace-content">
            <div class="workspace-title"><h1>Configuración financiera</h1><p class="role-caption">Solo el Administrador puede cambiar porcentajes de comisión.</p></div>
            {(message is null ? "" : $"<p class=\"notice\" role=\"status\">{E(message)}</p>")}{Error(error)}
            <section class="panel"><h2>Comisión individual por barbero</h2><p class="muted">El porcentaje se aplicará a los próximos cobros; las comisiones históricas conservan el porcentaje con el que se calcularon.</p><div class="table-wrap"><table><thead><tr><th>Barbero</th><th>Usuario</th><th>Porcentaje</th></tr></thead><tbody>{rows}</tbody></table></div></section>
            </main></div>
            """, basePath);
    }
    public static string Cash(StaffIdentity user, CashStatus state, string token, string? basePath=null, string? message=null, string? error=null)
    {
        string body = state.Id is null ? $"<p>Abre tu caja para registrar cobros.</p><form method=\"post\" action=\"caja/abrir\"><input type=\"hidden\" name=\"__RequestVerificationToken\" value=\"{E(token)}\"><label for=\"fondo\">Fondo inicial</label><input id=\"fondo\" name=\"monto\" type=\"number\" min=\"0\" step=\"0.01\" required><button>Abrir caja</button></form>" : $"<p>Abierta: {E(state.Opened!.Value.ToString("dd/MM/yyyy HH:mm"))}</p><p>Fondo: {state.Fund:C} · Movimientos en efectivo: {state.MovementTotal:C}</p><p><strong>Efectivo esperado: {state.Expected:C}</strong></p><form method=\"post\" action=\"caja/cerrar\"><input type=\"hidden\" name=\"__RequestVerificationToken\" value=\"{E(token)}\"><label for=\"contado\">Efectivo contado</label><input id=\"contado\" name=\"monto\" type=\"number\" min=\"0\" step=\"0.01\" required><button>Realizar cierre</button></form>";
        return Layout("Caja", $"<nav><a href=\"\">← Panel</a></nav><section class=\"panel auth\"><h1>Mi caja</h1>{Error(error)}{(message is null?"":$"<p class=\"notice\">{E(message)}</p>")}{body}</section>",basePath);
    }
    public static string Agenda(StaffIdentity user, IReadOnlyList<StaffAppointment> appointments, string token,
        string? basePath = null, string? notice = null, string? error = null)
    {
        var rows = string.Join("", appointments.Select(a => $"<tr><td>{E(a.Date.ToString("dd/MM/yyyy HH:mm"))}</td>"
            + $"<td>{E(a.Customer)}</td><td>{E(a.Barber)}</td><td>{E(a.Service)}{(a.PublicBooking ? " · Reserva web" : "")}</td><td>{E(a.PublicBooking && a.Status == "PENDIENTE" ? "CONFIRMADA" : a.Status)}{(a.Paid ? " · PAGADA" : "")}</td>"
            + $"<td>{(a.Status == "PENDIENTE" ? ServiceActions(user, a, token) : "")}</td></tr>"));
        if (rows.Length == 0) rows = "<tr><td colspan=\"6\">No hay citas en los próximos siete días.</td></tr>";
        var title = user.Role == StaffRoles.Barbero ? "Mi agenda" : "Agenda del personal";
        return Layout(title, $"""
            <nav><a href="">← Panel</a></nav><section class="panel"><form class="exit" method="post" action="salir"><input type="hidden" name="__RequestVerificationToken" value="{E(token)}"><button type="submit">Salir</button></form>
            <h1>{E(title)}</h1>{Error(error)}{(notice is null ? "" : $"<p class=\"notice\" role=\"status\">{E(notice)}</p>")}
            <p class="muted">Citas de los próximos siete días. Se muestran hasta 100 por fecha.</p>
            {(StaffScheduling.CanCreate(user.Role) ? "<p><a class=\"button-link\" href=\"citas/nueva\">Nueva cita</a></p>" : "")}
            <div class="table-wrap"><table><thead><tr><th>Fecha</th><th>Cliente</th><th>Barbero</th><th>Servicio</th><th>Estado</th><th>Atención</th></tr></thead><tbody>{rows}</tbody></table></div></section>
            """, basePath);
    }
    private static string ServiceActions(StaffIdentity user, StaffAppointment appointment, string token)
    {
        if (appointment.Status != "PENDIENTE")
        {
            if (appointment.Status == "COMPLETADA" && !appointment.Paid && StaffScheduling.CanCreate(user.Role))
                return $"<form class=\"inline-form\" method=\"post\" action=\"citas/{appointment.Id}/cobrar\">"
                    + $"<input type=\"hidden\" name=\"__RequestVerificationToken\" value=\"{E(token)}\"><button type=\"submit\" onclick=\"return confirm('¿Registrar el cobro en efectivo?')\">Cobrar</button></form>";
            return appointment.Paid ? "Pagada" : "—";
        }
        var action = appointment.Started is null ? "iniciar" : "finalizar";
        var label = appointment.Started is null ? "Iniciar" : "Finalizar";
        var service = StaffPermissions.CanRecordService(user.Role)
            ? $"<form class=\"inline-form\" method=\"post\" action=\"agenda/{appointment.Id}/{action}\">"
                + $"<input type=\"hidden\" name=\"__RequestVerificationToken\" value=\"{E(token)}\"><button type=\"submit\">{label}</button></form>"
            : appointment.Started is not null ? "En curso" : "";
        if (appointment.Started is not null || !StaffScheduling.CanCreate(user.Role)) return service.Length == 0 ? "—" : service;
        return service
            + $" <a href=\"citas/{appointment.Id}/editar\">Editar</a> "
            + $"<form class=\"inline-form\" method=\"post\" action=\"citas/{appointment.Id}/cancelar\">"
            + $"<input type=\"hidden\" name=\"__RequestVerificationToken\" value=\"{E(token)}\"><button type=\"submit\" onclick=\"return confirm('¿Cancelar esta cita?')\">Cancelar</button></form>";
    }
    public static string AppointmentForm(AppointmentChoices choices, AppointmentInput input, string token,
        string? error = null, long appointmentId = 0, string? basePath = null)
    {
        bool editing = appointmentId > 0;
        var title = editing ? "Editar cita" : "Nueva cita";
        var submit = editing ? $"citas/{appointmentId}/editar" : "citas/nueva";
        return Layout(title, $"""
            <nav><a href="agenda">← Agenda</a></nav><section class="panel auth"><h1>{E(title)}</h1>{Error(error)}
            <form method="post" action="{submit}"><input type="hidden" name="__RequestVerificationToken" value="{E(token)}">
            <label for="cliente">Cliente</label><select id="cliente" name="cliente" required><option value="">Seleccione</option>{OptionHtml(choices.Clients, input.ClientId)}</select>
            <p class="muted"><a href="clientes/nuevo">¿Falta el cliente? Añádelo primero.</a></p>
            <label for="barbero">Barbero</label><select id="barbero" name="barbero" required><option value="">Seleccione</option>{OptionHtml(choices.Employees, input.EmployeeId)}</select>
            <label for="servicio">Servicio</label><select id="servicio" name="servicio" required><option value="">Seleccione</option>{OptionHtml(choices.Services, input.ServiceId)}</select>
            <label for="fecha">Fecha y hora</label><input id="fecha" name="fecha" type="datetime-local" value="{E(input.Date)}" required>
            <button type="submit">{(editing ? "Guardar cambios" : "Registrar cita")}</button></form></section>
            """, basePath);
    }
    private static string OptionHtml(IReadOnlyList<ScheduleOption> choices, long selected) =>
        string.Join("", choices.Select(o => $"<option value=\"{o.Id}\"{(o.Id == selected ? " selected" : "")}>{E(o.Name)}</option>"));
    public static string Clients(IReadOnlyList<StaffClient> clients, string search, bool saved, string? basePath = null)
    {
        var rows = string.Join("", clients.Select(c => $"<tr><td>{E(c.Name)}</td><td>{E(c.Phone)}</td>"
            + $"<td>{E(c.Email)}</td><td><a href=\"clientes/{c.Id}/editar\">Editar</a></td></tr>"));
        if (rows.Length == 0) rows = "<tr><td colspan=\"4\">No se encontraron clientes activos.</td></tr>";
        return Layout("Clientes", $"""
            <nav><a href="">← Panel</a></nav><section class="panel"><h1>Clientes</h1>
            {(saved ? "<p class=\"notice\" role=\"status\">Cliente guardado.</p>" : "")}
            <form class="actions" method="get" action="clientes"><label for="buscar">Buscar</label><input id="buscar" name="buscar" value="{E(search)}" maxlength="80"><button type="submit">Buscar</button><a class="button-link" href="clientes/nuevo">Añadir cliente</a></form>
            <div class="table-wrap"><table><thead><tr><th>Nombre</th><th>Teléfono</th><th>Correo</th><th>Acción</th></tr></thead><tbody>{rows}</tbody></table></div>
            <p class="muted">Se muestran hasta 100 clientes activos. Usa la búsqueda para encontrar otros.</p></section>
            """, basePath);
    }
    public static string ClientForm(long id, ClientInput input, string token, string? error = null, string? basePath = null)
    {
        var title = id == 0 ? "Añadir cliente" : "Editar cliente";
        var action = id == 0 ? "clientes/nuevo" : $"clientes/{id}/editar";
        return Layout(title, $"""
            <nav><a href="clientes">← Clientes</a></nav><section class="panel auth"><h1>{E(title)}</h1>{Error(error)}
            <form method="post" action="{action}"><input type="hidden" name="__RequestVerificationToken" value="{E(token)}">
            <label for="nombre">Nombre</label><input id="nombre" name="nombre" value="{E(input.Name)}" maxlength="150" required>
            <label for="telefono">Teléfono</label><input id="telefono" name="telefono" type="tel" value="{E(input.Phone)}" maxlength="30" required>
            <label for="correo">Correo (opcional)</label><input id="correo" name="correo" type="email" value="{E(input.Email)}" maxlength="254">
            <button type="submit">Guardar cliente</button></form></section>
            """, basePath);
    }
    public static string PublicReservationForm(PublicReservationChoices choices, PublicReservationInput input,
        string token, string? basePath = null, bool registered = false, string? error = null)
    {
        var barbers = string.Join("", choices.Barbers.Select(x =>
            $"<option value=\"{x.Id}\"{(x.Id == input.EmployeeId ? " selected" : "")}>{E(x.Name)}</option>"));
        var services = string.Join("", choices.Services.Select(x =>
            $"<option value=\"{x.Id}\"{(x.Id == input.ServiceId ? " selected" : "")}>{E(x.Name)}</option>"));
        var now = PublicReservations.BusinessNow();
        var min = now.ToString("yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture);
        var max = now.Date.AddDays(7).AddMinutes(-1).ToString("yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture);
        var message = registered
            ? "Tu cita está confirmada y aparecerá en las agendas de recepción y del barbero que elegiste."
            : "Elige un servicio, barbero y horario dentro de los próximos siete días. Confirmaremos la cita automáticamente si el horario está disponible.";
        var optionsWarning = choices.Barbers.Count == 0 || choices.Services.Count == 0
            ? "Por ahora no hay barberos o servicios disponibles para reservar. Contacta directamente a la barbería."
            : "";
        return Layout("Reservar una cita", $"""
            <section class="panel auth"><h1>Reserva tu cita</h1>
            <p class="notice" role="status">{E(message)}</p>{Error(error)}{(optionsWarning == "" ? "" : Error(optionsWarning))}
            <form method="post" action="reservar">
            <input type="hidden" name="__RequestVerificationToken" value="{E(token)}">
            <input type="hidden" name="referencia" value="{E(input.Reference)}">
            <div aria-hidden="true" style="position:absolute;left:-10000px;width:1px;height:1px;overflow:hidden">
            <label for="sitio_web">Deja este campo vacío</label><input id="sitio_web" name="sitio_web" tabindex="-1" autocomplete="off"></div>
            <label for="nombre">Nombre</label><input id="nombre" name="nombre" maxlength="150" autocomplete="name" value="{E(input.Name)}" required>
            <label for="telefono">Teléfono</label><input id="telefono" name="telefono" type="tel" maxlength="30" autocomplete="tel" value="{E(input.Phone)}" required>
            <label for="correo">Correo (opcional)</label><input id="correo" name="correo" type="email" maxlength="254" autocomplete="email" value="{E(input.Email)}">
            <label for="servicio">Servicio</label><select id="servicio" name="servicio" required><option value="">Selecciona un servicio</option>{services}</select>
            <label for="barbero">Barbero</label><select id="barbero" name="barbero" required><option value="">Selecciona un barbero</option>{barbers}</select>
            <label for="fecha">Fecha y hora</label><input id="fecha" name="fecha" type="datetime-local" min="{min}" max="{max}" value="{E(input.Date)}" required>
            <button type="submit">Confirmar cita</button></form>
            <p class="muted">Al confirmar, la cita queda registrada inmediatamente en la agenda de recepción y del barbero seleccionado. Si el horario se ocupa antes de guardar, podrás elegir otro.</p>
            </section>
            """, basePath);
    }
    public static string PublicReservationConfirmed(PublicReservationReceipt receipt, string? basePath = null)
    {
        var date = receipt.Date.ToString("dddd, d 'de' MMMM 'de' yyyy", CultureInfo.GetCultureInfo("es-DO"));
        var time = receipt.Date.ToString("HH:mm", CultureInfo.InvariantCulture);
        return Layout("Cita confirmada", $"""
            <section class="panel auth"><h1>¡Tu cita está confirmada!</h1>
            <p class="notice" role="status">La cita quedó guardada. Recepción y el barbero ya pueden verla en sus agendas.</p>
            <div class="card"><h2>Detalles de la cita</h2><p><strong>Servicio:</strong> {E(receipt.Service)}</p>
            <p><strong>Barbero:</strong> {E(receipt.Barber)}</p><p><strong>Fecha:</strong> {E(date)}</p>
            <p><strong>Hora:</strong> {E(time)}</p></div>
            <p><a class="button-link" href="reservar">Reservar otra cita</a></p></section>
            """, basePath);
    }
    public static string Unavailable(string? basePath = null) => Layout("Servicio no disponible",
        "<section class=\"panel auth\"><h1>Servicio no disponible</h1><p>Intenta de nuevo más tarde.</p></section>", basePath);
    public static string Denied(string? basePath = null) => Layout("Acceso denegado",
        "<section class=\"panel auth\"><h1>Acceso denegado</h1><p>Tu rol no permite abrir esta sección.</p><p><a href=\"\">Volver al panel</a></p></section>", basePath);
}
