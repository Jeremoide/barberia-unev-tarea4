using System.Text.RegularExpressions;
using MySqlConnector;

namespace FadeFlow.Personal;

public sealed record StaffUser(long Id, string Name, string Username, string Email,
    string Role, bool Active, bool TwoFactor, bool EmployeeLinked);
public sealed record UserInput(string Name, string Username, string Email,
    long RoleId, bool Active, string Password);
public sealed record UserOptions(IReadOnlyList<ScheduleOption> Roles,
    IReadOnlyList<StaffUser> Users);

public sealed class StaffUsers(StaffAuth auth)
{
    public static bool CanManage(string role) =>
        role is StaffRoles.Administrador or StaffRoles.Encargado;

    public static bool CanManageRole(string actorRole, string targetRole) =>
        actorRole == StaffRoles.Administrador && StaffRoles.IsKnown(targetRole)
        || actorRole == StaffRoles.Encargado
            && (targetRole == StaffRoles.Recepcionista || targetRole == StaffRoles.Barbero);

    public async Task<UserOptions> ListAsync(StaffIdentity actor, CancellationToken ct)
    {
        Require(actor);
        await using var connection = new MySqlConnection(auth.ConnectionString);
        await connection.OpenAsync(ct);

        var roles = new List<ScheduleOption>();
        await using (var command = new MySqlCommand("SELECT id,nombre FROM roles ORDER BY CASE nombre "
            + "WHEN 'ADMINISTRADOR' THEN 1 WHEN 'ENCARGADO' THEN 2 WHEN 'RECEPCIONISTA' THEN 3 "
            + "WHEN 'BARBERO' THEN 4 ELSE 5 END,nombre", connection))
        await using (var reader = await command.ExecuteReaderAsync(ct))
        {
            while (await reader.ReadAsync(ct))
            {
                var role = reader.GetString("nombre");
                if (CanManageRole(actor.Role, role))
                    roles.Add(new(reader.GetInt64("id"), role));
            }
        }

        var users = new List<StaffUser>();
        const string sql = "SELECT u.id,u.nombre,u.usuario,u.correo,r.nombre rol,u.activo,"
            + "COALESCE(t.habilitado,0) doble_factor,COALESCE(e.id,0) empleado_id "
            + "FROM usuarios u JOIN roles r ON r.id=u.rol_id "
            + "LEFT JOIN usuario_2fa t ON t.usuario_id=u.id "
            + "LEFT JOIN empleados e ON e.usuario_id=u.id "
            + "WHERE (@admin=1 OR r.nombre<>@administrator) ORDER BY u.nombre LIMIT 250";
        await using (var command = new MySqlCommand(sql, connection))
        {
            command.Parameters.AddWithValue("@admin", actor.Role == StaffRoles.Administrador ? 1 : 0);
            command.Parameters.AddWithValue("@administrator", StaffRoles.Administrador);
            await using var reader = await command.ExecuteReaderAsync(ct);
            while (await reader.ReadAsync(ct))
            {
                var role = reader.GetString("rol");
                users.Add(new(reader.GetInt64("id"), reader.GetString("nombre"),
                    reader.GetString("usuario"), reader.GetString("correo"), role,
                    reader.GetBoolean("activo"), reader.GetBoolean("doble_factor"),
                    role == StaffRoles.Barbero && reader.GetInt64("empleado_id") > 0));
            }
        }
        return new(roles, users);
    }

    public async Task SaveAsync(StaffIdentity actor, long id, UserInput input, CancellationToken ct)
    {
        Require(actor);
        if (id < 0) throw new ArgumentException("Usuario inválido.");
        var name = input.Name.Trim();
        var username = input.Username.Trim().ToLowerInvariant();
        var email = input.Email.Trim();
        if (name.Length is < 1 or > 150
            || !Regex.IsMatch(username, "^[a-z0-9_.-]{3,30}$")
            || email.Length > 254
            || !Regex.IsMatch(email, "^[^\\s@]+@[^\\s@]+\\.[^\\s@]+$"))
            throw new ArgumentException("Revisa nombre, usuario y correo.");
        if ((id == 0 || input.Password.Length > 0)
            && input.Password.Length is < 10 or > 60)
            throw new ArgumentException("La contraseña debe tener entre 10 y 60 caracteres.");

        await using var connection = new MySqlConnection(auth.ConnectionString);
        await connection.OpenAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);

        string role;
        await using (var command = new MySqlCommand(
            "SELECT nombre FROM roles WHERE id=@id", connection, transaction))
        {
            command.Parameters.AddWithValue("@id", input.RoleId);
            role = (string?)await command.ExecuteScalarAsync(ct)
                ?? throw new ArgumentException("Rol inválido.");
        }

        if (actor.Role == StaffRoles.Encargado)
        {
            if (!CanManageRole(actor.Role, role))
                throw new UnauthorizedAccessException("El Encargado solo puede asignar los roles Recepcionista y Barbero.");
            if (id > 0)
            {
                await using var command = new MySqlCommand(
                    "SELECT r.nombre FROM usuarios u JOIN roles r ON r.id=u.rol_id WHERE u.id=@id FOR UPDATE",
                    connection, transaction);
                command.Parameters.AddWithValue("@id", id);
                var targetRole = (string?)await command.ExecuteScalarAsync(ct);
                if (targetRole is null || !CanManageRole(actor.Role, targetRole))
                    throw new UnauthorizedAccessException("El Encargado solo puede modificar cuentas Recepcionista y Barbero.");
            }
        }

        if (id == actor.Id && (!input.Active || role != actor.Role))
            throw new ArgumentException("No puedes desactivar tu cuenta ni cambiar tu propio rol.");

        if (id == 0)
        {
            await using var command = new MySqlCommand(
                "INSERT INTO usuarios(nombre,usuario,correo,password_hash,rol_id,activo) "
                + "VALUES (@name,@username,@email,@password,@role,@active)", connection, transaction);
            command.Parameters.AddWithValue("@name", name);
            command.Parameters.AddWithValue("@username", username);
            command.Parameters.AddWithValue("@email", email);
            command.Parameters.AddWithValue("@password", BCrypt.Net.BCrypt.HashPassword(input.Password, 12));
            command.Parameters.AddWithValue("@role", input.RoleId);
            command.Parameters.AddWithValue("@active", input.Active);
            await command.ExecuteNonQueryAsync(ct);
            id = command.LastInsertedId;
        }
        else
        {
            await using var command = new MySqlCommand(
                "UPDATE usuarios SET nombre=@name,usuario=@username,correo=@email,rol_id=@role,activo=@active "
                + "WHERE id=@id", connection, transaction);
            command.Parameters.AddWithValue("@name", name);
            command.Parameters.AddWithValue("@username", username);
            command.Parameters.AddWithValue("@email", email);
            command.Parameters.AddWithValue("@role", input.RoleId);
            command.Parameters.AddWithValue("@active", input.Active);
            command.Parameters.AddWithValue("@id", id);
            if (await command.ExecuteNonQueryAsync(ct) == 0)
                throw new ArgumentException("Usuario inexistente.");

            if (input.Password.Length > 0)
            {
                await using var password = new MySqlCommand(
                    "UPDATE usuarios SET password_hash=@password,fallos=0,bloqueado_hasta=NULL WHERE id=@id",
                    connection, transaction);
                password.Parameters.AddWithValue("@password", BCrypt.Net.BCrypt.HashPassword(input.Password, 12));
                password.Parameters.AddWithValue("@id", id);
                await password.ExecuteNonQueryAsync(ct);
            }
        }

        if (role == StaffRoles.Barbero)
        {
            long? employeeId = null;
            await using (var find = new MySqlCommand(
                "SELECT id FROM empleados WHERE usuario_id=@id FOR UPDATE", connection, transaction))
            {
                find.Parameters.AddWithValue("@id", id);
                var value = await find.ExecuteScalarAsync(ct);
                if (value is not null and not DBNull) employeeId = Convert.ToInt64(value);
            }

            if (employeeId is null)
            {
                await using var employee = new MySqlCommand(
                    "INSERT INTO empleados(usuario_id,nombre,especialidad) VALUES (@id,@name,'Corte y barba')",
                    connection, transaction);
                employee.Parameters.AddWithValue("@id", id);
                employee.Parameters.AddWithValue("@name", name);
                await employee.ExecuteNonQueryAsync(ct);
                employeeId = employee.LastInsertedId;

                await using var agenda = new MySqlCommand(
                    "INSERT INTO agendas(empleado_id) VALUES (@employee)", connection, transaction);
                agenda.Parameters.AddWithValue("@employee", employeeId.Value);
                await agenda.ExecuteNonQueryAsync(ct);

                await using var schedule = new MySqlCommand(
                    "INSERT INTO horarios_trabajo(empleado_id,dia_semana,hora_inicio,hora_fin) "
                    + "VALUES (@employee,@day,'08:00:00','20:00:00')", connection, transaction);
                schedule.Parameters.AddWithValue("@employee", employeeId.Value);
                var day = schedule.Parameters.Add("@day", MySqlDbType.Int32);
                for (int weekday = 1; weekday <= 7; weekday++)
                {
                    day.Value = weekday;
                    await schedule.ExecuteNonQueryAsync(ct);
                }
            }
            else
            {
                await using var rename = new MySqlCommand(
                    "UPDATE empleados SET nombre=@name WHERE id=@employee", connection, transaction);
                rename.Parameters.AddWithValue("@name", name);
                rename.Parameters.AddWithValue("@employee", employeeId.Value);
                await rename.ExecuteNonQueryAsync(ct);
            }
        }

        await using (var audit = new MySqlCommand(
            "INSERT INTO auditoria(usuario_id,accion,referencia) VALUES (@user,'USUARIO_GUARDADO',@reference)",
            connection, transaction))
        {
            audit.Parameters.AddWithValue("@user", actor.Id);
            audit.Parameters.AddWithValue("@reference", id.ToString());
            await audit.ExecuteNonQueryAsync(ct);
        }
        await transaction.CommitAsync(ct);
    }

    private static void Require(StaffIdentity user)
    {
        if (!CanManage(user.Role)) throw new UnauthorizedAccessException();
    }
}
