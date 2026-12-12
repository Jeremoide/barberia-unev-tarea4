using System.Globalization;
using MySqlConnector;

namespace FadeFlow.Personal;

public sealed record BarberCommissionSetting(long EmployeeId, string Name, string Username, decimal Percentage);
public sealed record ServicePriceSetting(long ServiceId, string Name, decimal Price);

public sealed class StaffSettings(StaffAuth auth)
{
    public async Task<IReadOnlyList<ServicePriceSetting>> ServicePricesAsync(StaffIdentity user, CancellationToken ct)
    {
        Require(user); await using var c = new MySqlConnection(auth.ConnectionString); await c.OpenAsync(ct);
        await using var q = new MySqlCommand("SELECT id,nombre,precio FROM servicios WHERE activo=1 ORDER BY nombre,id", c);
        await using var r = await q.ExecuteReaderAsync(ct); var rows = new List<ServicePriceSetting>();
        while (await r.ReadAsync(ct)) rows.Add(new(r.GetInt64(0), r.GetString(1), r.GetDecimal(2))); return rows;
    }

    public async Task SaveServicePriceAsync(StaffIdentity user, long serviceId, decimal price, CancellationToken ct)
    {
        Require(user);
        if (serviceId <= 0 || price <= 0 || price > 10000000 || decimal.Round(price, 2) != price)
            throw new ArgumentException("Selecciona un servicio y un precio positivo con hasta dos decimales.");
        await using var c = new MySqlConnection(auth.ConnectionString); await c.OpenAsync(ct); await using var tx = await c.BeginTransactionAsync(ct);
        string name; decimal previous;
        await using (var check = new MySqlCommand("SELECT nombre,precio FROM servicios WHERE id=@id AND activo=1 FOR UPDATE", c, tx))
        { check.Parameters.AddWithValue("@id", serviceId); await using var r = await check.ExecuteReaderAsync(ct); if (!await r.ReadAsync(ct)) throw new ArgumentException("El servicio no está disponible."); name = r.GetString(0); previous = r.GetDecimal(1); }
        await using (var update = new MySqlCommand("UPDATE servicios SET precio=@price WHERE id=@id", c, tx))
        { update.Parameters.AddWithValue("@price", price); update.Parameters.AddWithValue("@id", serviceId); await update.ExecuteNonQueryAsync(ct); }
        await using (var audit = new MySqlCommand("INSERT INTO auditoria(usuario_id,accion,referencia) VALUES (@user,'PRECIO_SERVICIO_ACTUALIZADO',@reference)", c, tx))
        { audit.Parameters.AddWithValue("@user", user.Id); audit.Parameters.AddWithValue("@reference", string.Create(CultureInfo.InvariantCulture, $"{name}: {previous:0.00} -> {price:0.00} RD$")); await audit.ExecuteNonQueryAsync(ct); }
        await tx.CommitAsync(ct);
    }

    public async Task<IReadOnlyList<BarberCommissionSetting>> CommissionsAsync(StaffIdentity user, CancellationToken ct)
    {
        Require(user);
        await using var c = new MySqlConnection(auth.ConnectionString); await c.OpenAsync(ct);
        const string sql = "SELECT e.id,e.nombre,u.usuario,COALESCE(cp.porcentaje,0) porcentaje FROM empleados e JOIN usuarios u ON u.id=e.usuario_id JOIN roles r ON r.id=u.rol_id LEFT JOIN comision_por_barbero cp ON cp.empleado_id=e.id WHERE u.activo=1 AND r.nombre='BARBERO' ORDER BY e.nombre";
        await using var q = new MySqlCommand(sql, c); await using var r = await q.ExecuteReaderAsync(ct);
        var rows = new List<BarberCommissionSetting>();
        while (await r.ReadAsync(ct)) rows.Add(new(r.GetInt64(0), r.GetString(1), r.GetString(2), r.GetDecimal(3)));
        return rows;
    }

    public async Task SaveCommissionAsync(StaffIdentity user, long employeeId, decimal percentage, CancellationToken ct)
    {
        Require(user);
        if (employeeId <= 0 || percentage is < 0 or > 100 || decimal.Round(percentage, 2) != percentage)
            throw new ArgumentException("Selecciona un barbero y un porcentaje entre 0 y 100, con hasta dos decimales.");
        await using var c = new MySqlConnection(auth.ConnectionString); await c.OpenAsync(ct); await using var tx = await c.BeginTransactionAsync(ct);
        await using (var check = new MySqlCommand("SELECT e.id FROM empleados e JOIN usuarios u ON u.id=e.usuario_id JOIN roles r ON r.id=u.rol_id WHERE e.id=@id AND u.activo=1 AND r.nombre='BARBERO' FOR UPDATE", c, tx))
        {
            check.Parameters.AddWithValue("@id", employeeId);
            if (await check.ExecuteScalarAsync(ct) is null) throw new ArgumentException("El empleado seleccionado no es un barbero activo.");
        }
        await using (var q = new MySqlCommand("INSERT INTO comision_por_barbero(empleado_id,porcentaje,actualizado,usuario_id) VALUES (@employee,@percentage,@now,@user) ON DUPLICATE KEY UPDATE porcentaje=VALUES(porcentaje),actualizado=VALUES(actualizado),usuario_id=VALUES(usuario_id)", c, tx))
        {
            q.Parameters.AddWithValue("@employee", employeeId); q.Parameters.AddWithValue("@percentage", percentage); q.Parameters.AddWithValue("@now", PublicReservations.BusinessNow()); q.Parameters.AddWithValue("@user", user.Id); await q.ExecuteNonQueryAsync(ct);
        }
        await using (var audit = new MySqlCommand("INSERT INTO auditoria(usuario_id,accion,referencia) VALUES (@user,'COMISION_CONFIGURADA',@reference)", c, tx))
        {
            audit.Parameters.AddWithValue("@user", user.Id); audit.Parameters.AddWithValue("@reference", string.Create(CultureInfo.InvariantCulture, $"Empleado {employeeId}: {percentage:N2}%")); await audit.ExecuteNonQueryAsync(ct);
        }
        await tx.CommitAsync(ct);
    }

    private static void Require(StaffIdentity user)
    {
        if (!StaffPermissions.CanChangeCriticalSettings(user.Role)) throw new UnauthorizedAccessException();
    }
}
