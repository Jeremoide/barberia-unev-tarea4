using System.Globalization;
using MySqlConnector;

namespace FadeFlow.Personal;

public sealed record DashboardKpi(string Label, decimal Value, bool Currency = false);
public sealed record DashboardPoint(string Label, int Value);
public sealed record DashboardActivity(DateTime Date, string Customer, string Service, string Status);
public sealed record StaffDashboardData(IReadOnlyList<DashboardKpi> Kpis,
    IReadOnlyList<DashboardPoint> Services, IReadOnlyList<DashboardPoint> Days,
    IReadOnlyList<DashboardActivity> Recent, IReadOnlyDictionary<string, decimal> Alerts);

public sealed class StaffDashboard(StaffAuth auth)
{
    public async Task<StaffDashboardData> GetAsync(StaffIdentity user, DateOnly from, DateOnly to,
        CancellationToken ct)
    {
        if (!StaffRoles.IsKnown(user.Role) || to < from || to.DayNumber - from.DayNumber > 366)
            throw new ArgumentException("El período del dashboard no es válido.");

        var scope = user.Role == StaffRoles.Barbero ? " AND c.empleado_id=@employee" : "";
        await using var db = new MySqlConnection(auth.ConnectionString);
        await db.OpenAsync(ct);

        long total, pending, completed, clients;
        await using (var cmd = new MySqlCommand(
            "SELECT COUNT(*) total,COALESCE(SUM(c.estado='PENDIENTE'),0) pendientes," +
            "COALESCE(SUM(c.estado='COMPLETADA'),0) completadas,COUNT(DISTINCT c.cliente_id) clientes " +
            "FROM citas c WHERE c.fecha>=@from AND c.fecha<@until" + scope, db))
        {
            AddRange(cmd, from, to);
            AddEmployee(cmd, user);
            await using var rd = await cmd.ExecuteReaderAsync(ct);
            await rd.ReadAsync(ct);
            total = rd.GetInt64("total"); pending = rd.GetInt64("pendientes");
            completed = rd.GetInt64("completadas"); clients = rd.GetInt64("clientes");
        }

        var kpis = new List<DashboardKpi>();
        if (user.Role == StaffRoles.Administrador)
        {
            decimal paid;
            await using var cmd = new MySqlCommand(
                "SELECT COALESCE(SUM(p.monto),0) FROM pagos p JOIN citas c ON c.id=p.cita_id " +
                "WHERE p.fecha>=@from AND p.fecha<@until" + scope, db);
            AddRange(cmd, from, to); AddEmployee(cmd, user);
            paid = Convert.ToDecimal(await cmd.ExecuteScalarAsync(ct), CultureInfo.InvariantCulture);
            kpis.AddRange([new("Citas del período", total), new("Pendientes", pending),
                new("Clientes atendidos", clients), new("Cobrado RD$", paid, true)]);
        }
        else if (user.Role == StaffRoles.Barbero)
            kpis.AddRange([new("Mis citas", total), new("Pendientes", pending),
                new("Completadas", completed), new("Mis clientes", clients)]);
        else
            kpis.AddRange([new("Citas del período", total), new("Pendientes", pending),
                new("Completadas", completed), new("Clientes atendidos", clients)]);

        var services = new List<DashboardPoint>();
        await using (var cmd = new MySqlCommand(
            "SELECT s.nombre etiqueta,COUNT(*) cantidad FROM citas c JOIN servicios s ON s.id=c.servicio_id " +
            "WHERE c.fecha>=@from AND c.fecha<@until" + scope +
            " GROUP BY s.nombre ORDER BY cantidad DESC LIMIT 8", db))
        {
            AddRange(cmd, from, to); AddEmployee(cmd, user);
            await using var rd = await cmd.ExecuteReaderAsync(ct);
            while (await rd.ReadAsync(ct)) services.Add(new(rd.GetString("etiqueta"), rd.GetInt32("cantidad")));
        }

        var days = new List<DashboardPoint>();
        await using (var cmd = new MySqlCommand(
            "SELECT DATE(c.fecha) etiqueta,COUNT(*) cantidad FROM citas c " +
            "WHERE c.fecha>=@from AND c.fecha<@until" + scope +
            " GROUP BY DATE(c.fecha) ORDER BY etiqueta", db))
        {
            AddRange(cmd, from, to); AddEmployee(cmd, user);
            await using var rd = await cmd.ExecuteReaderAsync(ct);
            while (await rd.ReadAsync(ct)) days.Add(new(rd.GetDateTime("etiqueta").ToString("dd/MM", CultureInfo.InvariantCulture), rd.GetInt32("cantidad")));
        }

        var recent = new List<DashboardActivity>();
        var recentCustomer = user.Role == StaffRoles.Barbero ? "'Cliente'" : "cl.nombre";
        await using (var cmd = new MySqlCommand(
            $"SELECT c.fecha,{recentCustomer} cliente,s.nombre servicio,c.estado FROM citas c " +
            "JOIN clientes cl ON cl.id=c.cliente_id JOIN servicios s ON s.id=c.servicio_id " +
            "WHERE c.fecha>=@from AND c.fecha<@until" + scope +
            " ORDER BY c.fecha DESC,c.id DESC LIMIT 8", db))
        {
            AddRange(cmd, from, to); AddEmployee(cmd, user);
            await using var rd = await cmd.ExecuteReaderAsync(ct);
            while (await rd.ReadAsync(ct)) recent.Add(new(rd.GetDateTime("fecha"),
                rd.GetString("cliente"), rd.GetString("servicio"), rd.GetString("estado")));
        }

        var alerts = new Dictionary<string, decimal>();
        if (user.Role != StaffRoles.Barbero)
        {
            alerts["Productos con stock bajo"] = await ScalarAsync(db,
                "SELECT COUNT(*) FROM productos p WHERE p.activo=1 AND (SELECT COALESCE(SUM(l.cantidad),0) " +
                "FROM lotes l WHERE l.producto_id=p.id AND l.vencimiento>=CURRENT_DATE)<=p.minimo", ct);
            alerts["Unidades vencidas"] = await ScalarAsync(db,
                "SELECT COALESCE(SUM(cantidad),0) FROM lotes WHERE vencimiento<CURRENT_DATE", ct);
            alerts["Seguimientos vencidos"] = await ScalarAsync(db,
                "SELECT COUNT(*) FROM recordatorios WHERE estado='PENDIENTE' AND fecha<CURRENT_TIMESTAMP", ct);
            if (user.Role is StaffRoles.Administrador or StaffRoles.Encargado)
                alerts["Ventas de hoy RD$"] = await ScalarAsync(db,
                    "SELECT COALESCE(SUM(total),0) FROM ventas WHERE estado='EMITIDA' AND fecha>=CURRENT_DATE", ct);
        }
        return new(kpis, services, days, recent, alerts);
    }

    private static void AddRange(MySqlCommand cmd, DateOnly from, DateOnly to)
    {
        cmd.Parameters.AddWithValue("@from", from.ToDateTime(TimeOnly.MinValue));
        cmd.Parameters.AddWithValue("@until", to.AddDays(1).ToDateTime(TimeOnly.MinValue));
    }
    private static void AddEmployee(MySqlCommand cmd, StaffIdentity user)
    {
        if (user.Role == StaffRoles.Barbero) cmd.Parameters.AddWithValue("@employee", user.EmployeeId);
    }
    private static async Task<decimal> ScalarAsync(MySqlConnection db, string sql, CancellationToken ct)
    {
        await using var cmd = new MySqlCommand(sql, db);
        return Convert.ToDecimal(await cmd.ExecuteScalarAsync(ct), CultureInfo.InvariantCulture);
    }
}
