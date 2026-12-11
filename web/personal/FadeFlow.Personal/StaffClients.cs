using System.Text.RegularExpressions;
using MySqlConnector;

namespace FadeFlow.Personal;

public sealed record StaffClient(long Id, string Name, string Phone, string Email);
public sealed record ClientInput(string Name, string Phone, string Email);

public sealed class StaffClients(StaffAuth auth)
{
    public static bool CanManage(string role) => role is StaffRoles.Administrador
        or StaffRoles.Encargado or StaffRoles.Recepcionista;

    public async Task<IReadOnlyList<StaffClient>> SearchAsync(StaffIdentity user, string? search, CancellationToken ct)
    {
        RequireRole(user);
        await using var connection = new MySqlConnection(auth.ConnectionString);
        await connection.OpenAsync(ct);
        await using var command = new MySqlCommand("SELECT id,nombre,telefono,correo FROM clientes "
            + "WHERE activo=1 AND (nombre LIKE @search OR telefono LIKE @search OR correo LIKE @search) "
            + "ORDER BY nombre,id LIMIT 100", connection);
        var term = (search ?? "").Trim();
        command.Parameters.AddWithValue("@search", "%" + term[..Math.Min(term.Length, 80)] + "%");
        await using var reader = await command.ExecuteReaderAsync(ct);
        var clients = new List<StaffClient>();
        while (await reader.ReadAsync(ct))
            clients.Add(new(reader.GetInt64("id"), reader.GetString("nombre"),
                reader.GetString("telefono"), reader.GetString("correo")));
        return clients;
    }

    public async Task<StaffClient?> FindAsync(StaffIdentity user, long id, CancellationToken ct)
    {
        RequireRole(user);
        if (id <= 0) return null;
        await using var connection = new MySqlConnection(auth.ConnectionString);
        await connection.OpenAsync(ct);
        await using var command = new MySqlCommand(
            "SELECT id,nombre,telefono,correo FROM clientes WHERE id=@id AND activo=1", connection);
        command.Parameters.AddWithValue("@id", id);
        await using var reader = await command.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct)
            ? new(reader.GetInt64("id"), reader.GetString("nombre"),
                reader.GetString("telefono"), reader.GetString("correo")) : null;
    }

    public async Task SaveAsync(StaffIdentity user, long id, ClientInput input, CancellationToken ct)
    {
        RequireRole(user);
        var name = input.Name.Trim();
        var phone = input.Phone.Trim();
        var email = input.Email.Trim();
        if (name.Length is < 1 or > 150) throw new ArgumentException("El nombre debe tener entre 1 y 150 caracteres.");
        if (phone.Length is < 7 or > 30 || !Regex.IsMatch(phone, @"\A[+0-9 ()-]{7,30}\z"))
            throw new ArgumentException("Teléfono inválido.");
        if (email.Length > 254 || email.Length > 0 &&
            !Regex.IsMatch(email, @"\A[^\s@]+@[^\s@]+\.[^\s@]+\z"))
            throw new ArgumentException("Correo inválido.");
        if (id < 0) throw new ArgumentException("Cliente inválido.");

        await using var connection = new MySqlConnection(auth.ConnectionString);
        await connection.OpenAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        if (id > 0)
        {
            await using var check = new MySqlCommand("SELECT id FROM clientes WHERE id=@id AND activo=1 FOR UPDATE", connection, transaction);
            check.Parameters.AddWithValue("@id", id);
            if (await check.ExecuteScalarAsync(ct) is null) throw new ArgumentException("Cliente inexistente o inactivo.");
        }
        await using (var command = new MySqlCommand(id == 0
            ? "INSERT INTO clientes(nombre,telefono,correo) VALUES (@name,@phone,@email)"
            : "UPDATE clientes SET nombre=@name,telefono=@phone,correo=@email WHERE id=@id", connection, transaction))
        {
            command.Parameters.AddWithValue("@name", name);
            command.Parameters.AddWithValue("@phone", phone);
            command.Parameters.AddWithValue("@email", email);
            if (id > 0) command.Parameters.AddWithValue("@id", id);
            await command.ExecuteNonQueryAsync(ct);
        }
        await using (var audit = new MySqlCommand(
            "INSERT INTO auditoria(usuario_id,accion,referencia) VALUES (@user,'CLIENTE_GUARDADO',@reference)",
            connection, transaction))
        {
            audit.Parameters.AddWithValue("@user", user.Id);
            audit.Parameters.AddWithValue("@reference", id == 0 ? name : id.ToString());
            await audit.ExecuteNonQueryAsync(ct);
        }
        await transaction.CommitAsync(ct);
    }

    private static void RequireRole(StaffIdentity user)
    {
        if (!CanManage(user.Role)) throw new UnauthorizedAccessException("Operación no permitida.");
    }
}
