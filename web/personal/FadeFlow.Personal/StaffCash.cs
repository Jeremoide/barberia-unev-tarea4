using System.Globalization;
using MySqlConnector;

namespace FadeFlow.Personal;

public sealed record CashStatus(long? Id, DateTime? Opened, decimal? Fund, decimal? Expected, decimal? MovementTotal);

public sealed class StaffCash(StaffAuth auth)
{
    public async Task<CashStatus> CurrentAsync(StaffIdentity user, CancellationToken ct)
    {
        Require(user);
        await using var connection = new MySqlConnection(auth.ConnectionString);
        await connection.OpenAsync(ct);
        await using var command = new MySqlCommand("SELECT c.id,c.apertura,c.fondo,COALESCE(SUM(CASE WHEN m.metodo='EFECTIVO' THEN m.importe ELSE 0 END),0) movimientos FROM cajas c LEFT JOIN movimientos_caja m ON m.caja_id=c.id WHERE c.usuario_id=@user AND c.cierre IS NULL GROUP BY c.id,c.apertura,c.fondo", connection);
        command.Parameters.AddWithValue("@user", user.Id);
        await using var reader = await command.ExecuteReaderAsync(ct);
        if (!await reader.ReadAsync(ct)) return new(null, null, null, null, null);
        var fund = reader.GetDecimal("fondo"); var movement = reader.GetDecimal("movimientos");
        return new(reader.GetInt64("id"), reader.GetDateTime("apertura"), fund, fund + movement, movement);
    }

    public async Task OpenAsync(StaffIdentity user, decimal fund, CancellationToken ct)
    {
        Require(user); Money(fund);
        await using var connection = new MySqlConnection(auth.ConnectionString);
        await connection.OpenAsync(ct);
        await using var tx = await connection.BeginTransactionAsync(ct);
        await using (var lockUser = new MySqlCommand("SELECT id FROM usuarios WHERE id=@user FOR UPDATE", connection, tx))
        { lockUser.Parameters.AddWithValue("@user", user.Id); if (await lockUser.ExecuteScalarAsync(ct) is null) throw new ArgumentException("Usuario inexistente."); }
        await using (var existing = new MySqlCommand("SELECT id FROM cajas WHERE usuario_id=@user AND cierre IS NULL", connection, tx))
        { existing.Parameters.AddWithValue("@user", user.Id); if (await existing.ExecuteScalarAsync(ct) is not null) throw new ArgumentException("Ya tienes una caja abierta."); }
        await using var insert = new MySqlCommand("INSERT INTO cajas(usuario_id,fondo,apertura) VALUES (@user,@fund,@now)", connection, tx);
        insert.Parameters.AddWithValue("@user", user.Id); insert.Parameters.AddWithValue("@fund", fund); insert.Parameters.AddWithValue("@now", Now());
        await insert.ExecuteNonQueryAsync(ct);
        await Audit(connection, tx, user.Id, "APERTURA_CAJA", insert.LastInsertedId, ct);
        await tx.CommitAsync(ct);
    }

    public async Task<decimal> CloseAsync(StaffIdentity user, decimal counted, CancellationToken ct)
    {
        Require(user); Money(counted);
        await using var connection = new MySqlConnection(auth.ConnectionString);
        await connection.OpenAsync(ct);
        await using var tx = await connection.BeginTransactionAsync(ct);
        long id; decimal expected;
        decimal fund;
        await using (var query = new MySqlCommand("SELECT id,fondo FROM cajas WHERE usuario_id=@user AND cierre IS NULL FOR UPDATE", connection, tx))
        {
            query.Parameters.AddWithValue("@user", user.Id); await using var reader = await query.ExecuteReaderAsync(ct);
            if (!await reader.ReadAsync(ct)) throw new ArgumentException("No tienes una caja abierta.");
            id = reader.GetInt64("id"); fund = reader.GetDecimal("fondo");
        }
        await using (var query = new MySqlCommand("SELECT COALESCE(SUM(importe),0) FROM movimientos_caja WHERE caja_id=@id AND metodo='EFECTIVO'", connection, tx))
        { query.Parameters.AddWithValue("@id", id); expected = fund + Convert.ToDecimal(await query.ExecuteScalarAsync(ct), CultureInfo.InvariantCulture); }
        await using (var update = new MySqlCommand("UPDATE cajas SET cierre=@now,esperado=@expected,contado=@counted,diferencia=@difference WHERE id=@id AND cierre IS NULL", connection, tx))
        { update.Parameters.AddWithValue("@now", Now()); update.Parameters.AddWithValue("@expected", expected); update.Parameters.AddWithValue("@counted", counted); update.Parameters.AddWithValue("@difference", counted-expected); update.Parameters.AddWithValue("@id", id); if (await update.ExecuteNonQueryAsync(ct)!=1) throw new ArgumentException("La caja cambió; actualiza e intenta de nuevo."); }
        await Audit(connection, tx, user.Id, "CIERRE_CAJA", id, ct);
        await tx.CommitAsync(ct); return counted-expected;
    }

    private static void Require(StaffIdentity u) { if (!StaffScheduling.CanCreate(u.Role)) throw new UnauthorizedAccessException(); }
    private static void Money(decimal value) { if (value < 0 || value > 9999999999.99m || decimal.Round(value,2)!=value) throw new ArgumentException("Indica un monto válido con hasta dos decimales."); }
    private static DateTime Now()=>TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow,TimeZoneInfo.FindSystemTimeZoneById("America/Santo_Domingo"));
    private static async Task Audit(MySqlConnection c,MySqlTransaction t,long user,string action,long reference,CancellationToken ct)
    { await using var cmd=new MySqlCommand("INSERT INTO auditoria(usuario_id,accion,referencia) VALUES (@user,@action,@reference)",c,t); cmd.Parameters.AddWithValue("@user",user);cmd.Parameters.AddWithValue("@action",action);cmd.Parameters.AddWithValue("@reference",reference.ToString(CultureInfo.InvariantCulture));await cmd.ExecuteNonQueryAsync(ct); }
}
