using System.Globalization;

namespace FadeFlow.Personal;

public static partial class StaffPages
{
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
        links.Add(("Roles y permisos", "permisos", "♙"));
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

    public static string RolePermissions(string? basePath = null)
    {
        var cards = string.Join("", StaffPermissions.RoleHierarchy.Select(policy => $"""
            <article class="role-policy-card">
              <p class="role-policy-level">Nivel {policy.Level}</p>
              <h2>{E(StaffPermissions.DisplayRole(policy.Role))}</h2>
              <p>{E(policy.Summary)}</p>
              <h3>Puede</h3><p>{E(policy.Permissions)}</p>
              <h3>Límites del rol</h3><p>{E(policy.Restrictions)}</p>
            </article>
            """));
        return Layout("Roles y permisos", $"""
            <nav aria-label="Navegación"><a href="">← Dashboard</a></nav>
            <section class="panel role-policies" aria-labelledby="role-policies-title">
              <p class="eyebrow">FadeFlow · Control de acceso</p>
              <h1 id="role-policies-title">Jerarquía de roles y permisos</h1>
              <p class="muted">Los permisos se comprueban en el servidor en cada operación. Esta tabla describe el alcance del rol en FadeFlow; el menú muestra las funciones disponibles en esta interfaz. Algunas funciones avanzadas siguen en la aplicación de escritorio.</p>
              <div class="role-policy-grid">{cards}</div>
            </section>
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
}
