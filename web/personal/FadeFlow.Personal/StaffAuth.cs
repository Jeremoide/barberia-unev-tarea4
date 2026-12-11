[[31mERROR[0m] - (starship::print): Under a 'dumb' terminal (TERM=dumb).
using System.Collections.Concurrent;
using System.Data.Common;
using System.Security.Cryptography;
using MySqlConnector;

namespace FadeFlow.Personal;

public static class StaffConnectionString
{
    // La configuración JDBC local puede incluir opciones que Connector/NET no reconoce.
    // Se quitan solo las opciones propias de Connector/J; TLS, host, credenciales y timeout
    // de conexión permanecen intactos. MySqlConnector cancela consultas de forma asíncrona.
    public static string NormalizeForMySqlConnector(string value)
    {
        var options = new DbConnectionStringBuilder { ConnectionString = value };
        options.Remove("socketTimeout");
        options.Remove("socket timeout");
        options.Remove("connectionTimeZone");
        options.Remove("connection time zone");
        return options.ConnectionString;
    }
}

public sealed record StaffIdentity(long Id, string Name, string Username, string Role, long EmployeeId);
public sealed record StaffAppointment(long Id, DateTime Date, string Customer, string Barber,
    string Service, string Status, DateTime? Started, bool Paid, bool PublicBooking = false);
public enum BeginStatus { Invalid, EnrollmentRequired, Challenge }
public sealed record BeginResult(BeginStatus Status, string? Token = null);
internal sealed record PendingChallenge(long UserId, DateTimeOffset Expires);

public sealed class StaffAuth
{
    private readonly string connectionString;
    internal string ConnectionString => connectionString;
    private readonly StaffVault vault;
    private readonly ConcurrentDictionary<string, PendingChallenge> pending = new();
    private readonly string dummyHash = BCrypt.Net.BCrypt.HashPassword("unused-staff-password", 10);
    private static readonly TimeZoneInfo BusinessZone = TimeZoneInfo.FindSystemTimeZoneById("America/Santo_Domingo");

    public StaffAuth(IHostEnvironment environment)
    {
        connectionString = StaffConnectionString.NormalizeForMySqlConnector(
            Environment.GetEnvironmentVariable("FADEFLOW_DB_CONNECTION")
                ?? throw new InvalidOperationException("Falta FADEFLOW_DB_CONNECTION."));
        var builder = new MySqlConnectionStringBuilder(connectionString);
        if (builder.SslMode == MySqlSslMode.VerifyCA)
        {
            if (Environment.GetEnvironmentVariable("FADEFLOW_ALLOW_VERIFY_CA") != "true"
                || string.IsNullOrWhiteSpace(builder.SslCa) || !File.Exists(builder.SslCa))
                throw new InvalidOperationException("VerifyCA requiere autorización explícita y la CA privada.");
        }
        else if (builder.SslMode != MySqlSslMode.VerifyFull
            && !(environment.IsDevelopment() && builder.Server is "localhost" or "127.0.0.1" or "::1"))
            throw new InvalidOperationException("La base remota requiere TLS con validación de CA.");

        vault = new StaffVault(Environment.GetEnvironmentVariable("FADEFLOW_VAULT_KEY")
            ?? throw new InvalidOperationException("Falta FADEFLOW_VAULT_KEY.") );
    }

    public async Task<BeginResult> BeginAsync(string username, string password, CancellationToken ct)
    {
        foreach (var item in pending)
            if (item.Value.Expires < DateTimeOffset.UtcNow) pending.TryRemove(item.Key, out _);
        if (username.Length is < 1 or > 30 || password.Length is < 1 or > 200)
            return new(BeginStatus.Invalid);
        username = username.Trim().ToLowerInvariant();

        await using var connection = new MySqlConnection(connectionString);
        await connection.OpenAsync(ct);
        await using var tx = await connection.BeginTransactionAsync(ct);
        var row = await ReadAccountAsync(connection, tx, "u.usuario=@key", username, true, ct);
        if (row is null)
        {
            BCrypt.Net.BCrypt.Verify(password, dummyHash);
            await AuditAsync(connection, tx, null, username, "FALLO_CLAVE", ct);
            await tx.CommitAsync(ct);
            return new(BeginStatus.Invalid);
        }
        if (!row.Active || IsLocked(row.LockedUntil) || !StaffRoles.IsKnown(row.Role)
            || row.Role == StaffRoles.Barbero && row.EmployeeId == 0)
        {
            await AuditAsync(connection, tx, row.Id, row.Username, "BLOQUEADO", ct);
            await tx.CommitAsync(ct);
            return new(BeginStatus.Invalid);
        }
        bool validPassword;
        try { validPassword = BCrypt.Net.BCrypt.Verify(password, row.PasswordHash); }
        catch (BCrypt.Net.SaltParseException) { validPassword = false; }
        if (!validPassword)
        {
            int failures = row.Failures + 1;
            await ExecuteAsync(connection, tx,
                "UPDATE usuarios SET fallos=@failures,bloqueado_hasta=@until WHERE id=@id", ct,
                ("@failures", failures), ("@until", failures >= 5 ? BusinessNow().AddMinutes(5) : DBNull.Value), ("@id", row.Id));
            await AuditAsync(connection, tx, row.Id, row.Username, "FALLO_CLAVE", ct);
            await tx.CommitAsync(ct);
            return new(BeginStatus.Invalid);
        }
        await ExecuteAsync(connection, tx, "UPDATE usuarios SET fallos=0,bloqueado_hasta=NULL WHERE id=@id", ct, ("@id", row.Id));
        if (!row.TwoFactorEnabled || string.IsNullOrEmpty(row.EncryptedSecret))
        {
            await tx.CommitAsync(ct);
            return new(BeginStatus.EnrollmentRequired);
        }
        await tx.CommitAsync(ct);
        var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        pending[token] = new PendingChallenge(row.Id, DateTimeOffset.UtcNow.AddMinutes(5));
        return new(BeginStatus.Challenge, token);
    }

    public async Task<StaffIdentity?> VerifyAsync(string? token, string? code, CancellationToken ct)
    {
        if (token is null || !pending.TryGetValue(token, out var challenge)) return null;
        if (challenge.Expires <= DateTimeOffset.UtcNow)
        {
            pending.TryRemove(token, out _);
            return null;
        }
        await using var connection = new MySqlConnection(connectionString);
        await connection.OpenAsync(ct);
        await using var tx = await connection.BeginTransactionAsync(ct);
        var row = await ReadAccountAsync(connection, tx, "u.id=@key", challenge.UserId, true, ct);
        if (row is null || !row.Active || IsLocked(row.LockedUntil) || !row.TwoFactorEnabled
            || string.IsNullOrEmpty(row.EncryptedSecret) || !StaffRoles.IsKnown(row.Role)
            || row.Role == StaffRoles.Barbero && row.EmployeeId == 0)
        {
            pending.TryRemove(token, out _);
            return null;
        }
        long step = StaffTotp.Verify(vault.Decrypt(row.EncryptedSecret), code,
            DateTimeOffset.UtcNow.ToUnixTimeSeconds(), row.LastStep);
        if (step < 0)
        {
            int attempts = row.TwoFactorAttempts + 1;
            await ExecuteAsync(connection, tx,
                "UPDATE usuario_2fa SET intentos=@attempts WHERE usuario_id=@id", ct,
                ("@attempts", attempts), ("@id", row.Id));
            if (attempts >= 3)
            {
                await ExecuteAsync(connection, tx,
                    "UPDATE usuarios SET bloqueado_hasta=@until WHERE id=@id", ct,
                    ("@until", BusinessNow().AddMinutes(5)), ("@id", row.Id));
                pending.TryRemove(token, out _);
            }
            await AuditAsync(connection, tx, row.Id, row.Username, "FALLO_2FA", ct);
            await tx.CommitAsync(ct);
            return null;
        }
        await ExecuteAsync(connection, tx,
            "UPDATE usuario_2fa SET intentos=0,ultimo_paso=@step WHERE usuario_id=@id", ct,
            ("@step", step), ("@id", row.Id));
        await ExecuteAsync(connection, tx,
            "UPDATE usuarios SET fallos=0,bloqueado_hasta=NULL WHERE id=@id", ct, ("@id", row.Id));
        await AuditAsync(connection, tx, row.Id, row.Username, "EXITO", ct);
        await tx.CommitAsync(ct);
        pending.TryRemove(token, out _);
        return new StaffIdentity(row.Id, row.Name, row.Username, row.Role, row.EmployeeId);
    }

    public async Task<StaffIdentity?> CurrentAsync(long userId, CancellationToken ct)
    {
        await using var connection = new MySqlConnection(connectionString);
        await connection.OpenAsync(ct);
        var row = await ReadAccountAsync(connection, null, "u.id=@key", userId, false, ct);
        if (row is null || !row.Active || IsLocked(row.LockedUntil) || !row.TwoFactorEnabled
            || string.IsNullOrEmpty(row.EncryptedSecret) || !StaffRoles.IsKnown(row.Role)
            || row.Role == StaffRoles.Barbero && row.EmployeeId == 0) return null;
        return new(row.Id, row.Name, row.Username, row.Role, row.EmployeeId);
    }

    public async Task<IReadOnlyList<StaffAppointment>> AppointmentsAsync(StaffIdentity user, CancellationToken ct)
    {
        if (!StaffRoles.IsKnown(user.Role) || user.Role == StaffRoles.Barbero && user.EmployeeId == 0)
            return Array.Empty<StaffAppointment>();
        await using var connection = new MySqlConnection(connectionString);
        await connection.OpenAsync(ct);
        var sql = "SELECT c.id,c.fecha,cl.nombre cliente,e.nombre barbero,s.nombre servicio,c.estado,c.inicio_servicio,"
            + "EXISTS(SELECT 1 FROM pagos p WHERE p.cita_id=c.id) pagada, "
            + "EXISTS(SELECT 1 FROM reservas_publicas rp WHERE rp.cita_id=c.id) solicitud_web "
            + "FROM citas c JOIN clientes cl ON cl.id=c.cliente_id "
            + "JOIN empleados e ON e.id=c.empleado_id JOIN servicios s ON s.id=c.servicio_id "
            + "WHERE c.fecha >= @from AND c.fecha < @until"
            + (user.Role == StaffRoles.Barbero ? " AND c.empleado_id=@employee" : "")
            + " ORDER BY c.fecha,c.id LIMIT 100";
        await using var command = new MySqlCommand(sql, connection);
        command.Parameters.AddWithValue("@from", BusinessNow().Date);
        command.Parameters.AddWithValue("@until", BusinessNow().Date.AddDays(7));
        if (user.Role == StaffRoles.Barbero) command.Parameters.AddWithValue("@employee", user.EmployeeId);
        await using var reader = await command.ExecuteReaderAsync(ct);
        var appointments = new List<StaffAppointment>();
        while (await reader.ReadAsync(ct))
        {
            int start = reader.GetOrdinal("inicio_servicio");
            appointments.Add(new(reader.GetInt64("id"), reader.GetDateTime("fecha"),
                reader.GetString("cliente"), reader.GetString("barbero"),
                reader.GetString("servicio"), reader.GetString("estado"),
                reader.IsDBNull(start) ? null : reader.GetDateTime(start), reader.GetBoolean("pagada"),
                reader.GetBoolean("solicitud_web")));
        }
        return appointments;
    }

    private static DateTime BusinessNow() => TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, BusinessZone);
    private static bool IsLocked(DateTime? until) => until.HasValue && until.Value > BusinessNow();

    private sealed record Account(long Id, string Name, string Username, string Role, long EmployeeId,
        string PasswordHash, bool Active, int Failures, DateTime? LockedUntil,
        string? EncryptedSecret, bool TwoFactorEnabled, int TwoFactorAttempts, long LastStep);

    private static async Task<Account?> ReadAccountAsync(MySqlConnection connection, MySqlTransaction? tx,
        string predicate, object key, bool lockRow, CancellationToken ct)
    {
        var sql = "SELECT u.id,u.nombre,u.usuario,r.nombre rol,COALESCE(e.id,0) empleado,"
            + "u.password_hash,u.activo,u.fallos,u.bloqueado_hasta,"
            + "t.secreto_cifrado,t.habilitado,t.intentos,t.ultimo_paso "
            + "FROM usuarios u JOIN roles r ON r.id=u.rol_id "
            + "LEFT JOIN empleados e ON e.usuario_id=u.id "
            + "LEFT JOIN usuario_2fa t ON t.usuario_id=u.id WHERE " + predicate
            + (lockRow ? " FOR UPDATE" : "");
        await using var command = new MySqlCommand(sql, connection, tx);
        command.Parameters.AddWithValue("@key", key);
        await using var reader = await command.ExecuteReaderAsync(ct);
        if (!await reader.ReadAsync(ct)) return null;
        int locked = reader.GetOrdinal("bloqueado_hasta"), secret = reader.GetOrdinal("secreto_cifrado");
        int enabled = reader.GetOrdinal("habilitado"), attempts = reader.GetOrdinal("intentos"), last = reader.GetOrdinal("ultimo_paso");
        return new(reader.GetInt64("id"), reader.GetString("nombre"), reader.GetString("usuario"),
            reader.GetString("rol"), reader.GetInt64("empleado"), reader.GetString("password_hash"),
            reader.GetBoolean("activo"), reader.GetInt32("fallos"), reader.IsDBNull(locked) ? null : reader.GetDateTime(locked),
            reader.IsDBNull(secret) ? null : reader.GetString(secret), !reader.IsDBNull(enabled) && reader.GetBoolean(enabled),
            reader.IsDBNull(attempts) ? 0 : reader.GetInt32(attempts), reader.IsDBNull(last) ? -1 : reader.GetInt64(last));
    }

    private static async Task ExecuteAsync(MySqlConnection connection, MySqlTransaction tx, string sql,
        CancellationToken ct, params (string Name, object Value)[] values)
    {
        await using var command = new MySqlCommand(sql, connection, tx);
        foreach (var (name, value) in values) command.Parameters.AddWithValue(name, value);
        await command.ExecuteNonQueryAsync(ct);
    }

    private static Task AuditAsync(MySqlConnection connection, MySqlTransaction tx, long? id,
        string username, string result, CancellationToken ct) => ExecuteAsync(connection, tx,
        "INSERT INTO acceso_log(usuario_id,usuario,resultado) VALUES (@id,@user,@result)", ct,
        ("@id", id.HasValue ? id.Value : DBNull.Value), ("@user", username[..Math.Min(username.Length, 30)]), ("@result", result));
}
