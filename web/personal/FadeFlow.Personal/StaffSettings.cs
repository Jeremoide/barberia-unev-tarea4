using System.Globalization;
using MySqlConnector;

namespace FadeFlow.Personal;

public sealed record BarberCommissionSetting(long EmployeeId, string Name, string Username, decimal Percentage);

public sealed class StaffSettings(StaffAuth auth)
{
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
