[[31mERROR[0m] - (starship::print): Under a 'dumb' terminal (TERM=dumb).
using System.Globalization;
using MySqlConnector;

namespace FadeFlow.Personal;

public sealed record ScheduleOption(long Id, string Name);
public sealed record AppointmentInput(long ClientId, long EmployeeId, long ServiceId, string Date);
public sealed record AppointmentChoices(IReadOnlyList<ScheduleOption> Clients,
    IReadOnlyList<ScheduleOption> Employees, IReadOnlyList<ScheduleOption> Services);
public sealed record StaffAppointmentEdit(long Id, long ClientId, long EmployeeId, long ServiceId, string Date);

public sealed class StaffScheduling(StaffAuth auth)
{
    public static bool CanCreate(string role) => role is StaffRoles.Administrador
        or StaffRoles.Encargado or StaffRoles.Recepcionista;

    public async Task<AppointmentChoices> ChoicesAsync(StaffIdentity user, CancellationToken ct)
    {
        RequireCreate(user);
        await using var connection = new MySqlConnection(auth.ConnectionString);
        await connection.OpenAsync(ct);
        return new(await Options(connection, "SELECT id,nombre FROM clientes WHERE activo=1 ORDER BY nombre,id", ct),
            await Options(connection, "SELECT id,nombre FROM empleados ORDER BY nombre,id", ct),
            await Options(connection, "SELECT id,nombre FROM servicios WHERE activo=1 ORDER BY nombre,id", ct));
    }

    public async Task<long> CreateAsync(StaffIdentity user, AppointmentInput input, CancellationToken ct)
        => await SaveAsync(user, 0, input, ct);

    public async Task<long> EditAsync(StaffIdentity user, long id, AppointmentInput input, CancellationToken ct)
    {
        if (id <= 0) throw new ArgumentException("Cita inexistente.");
        return await SaveAsync(user, id, input, ct);
    }

    public async Task<StaffAppointmentEdit?> FindForEditAsync(StaffIdentity user, long id, CancellationToken ct)
    {
        RequireCreate(user);
        if (id <= 0) return null;
        await using var connection = new MySqlConnection(auth.ConnectionString);
        await connection.OpenAsync(ct);
        await using var command = new MySqlCommand(
            "SELECT id,cliente_id,empleado_id,servicio_id,fecha FROM citas "
            + "WHERE id=@id AND estado='PENDIENTE' AND inicio_servicio IS NULL", connection);
        command.Parameters.AddWithValue("@id", id);
        await using var reader = await command.ExecuteReaderAsync(ct);
        if (!await reader.ReadAsync(ct)) return null;
        return new(reader.GetInt64("id"), reader.GetInt64("cliente_id"), reader.GetInt64("empleado_id"),
            reader.GetInt64("servicio_id"), reader.GetDateTime("fecha").ToString("yyyy-MM-ddTHH:mm",
                CultureInfo.InvariantCulture));
    }

    private async Task<long> SaveAsync(StaffIdentity user, long id, AppointmentInput input, CancellationToken ct)
    {
        RequireCreate(user);
        bool creating = id == 0;
        if (input.ClientId <= 0 || input.EmployeeId <= 0 || input.ServiceId <= 0)
            throw new ArgumentException("Seleccione cliente, barbero y servicio.");
        if (!DateTime.TryParseExact(input.Date, "yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var date) || date <= BusinessNow())
            throw new ArgumentException("Use una fecha y hora futuras.");

        await using var connection = new MySqlConnection(auth.ConnectionString);
        await connection.OpenAsync(ct);
        await using var tx = await connection.BeginTransactionAsync(ct);
        if (id > 0)
        {
            await using var current = new MySqlCommand(
                "SELECT id FROM citas WHERE id=@id AND estado='PENDIENTE' AND inicio_servicio IS NULL FOR UPDATE",
                connection, tx);
            current.Parameters.AddWithValue("@id", id);
            if (await current.ExecuteScalarAsync(ct) is null)
                throw new ArgumentException("Solo se editan citas pendientes que aún no iniciaron.");
        }
        if (await Scalar(connection, tx, "SELECT id FROM empleados WHERE id=@employee FOR UPDATE", ct,
                ("@employee", input.EmployeeId)) is null)
            throw new ArgumentException("Barbero inexistente.");
        if (await Scalar(connection, tx, "SELECT id FROM clientes WHERE id=@client AND activo=1 FOR UPDATE", ct,
                ("@client", input.ClientId)) is null)
            throw new ArgumentException("Cliente inactivo o inexistente.");

        decimal price;
        int minutes;
        await using (var service = new MySqlCommand(
            "SELECT precio,duracion_minutos FROM servicios WHERE id=@service AND activo=1", connection, tx))
        {
            service.Parameters.AddWithValue("@service", input.ServiceId);
            await using var reader = await service.ExecuteReaderAsync(ct);
            if (!await reader.ReadAsync(ct)) throw new ArgumentException("Servicio inexistente.");
            price = reader.GetDecimal("precio");
            minutes = reader.GetInt32("duracion_minutos");
        }
        var end = date.AddMinutes(minutes);
        if (end.Date != date.Date) throw new ArgumentException("La cita debe terminar el mismo día.");
        int weekday = date.DayOfWeek == DayOfWeek.Sunday ? 7 : (int)date.DayOfWeek;
        if (await Scalar(connection, tx,
                "SELECT id FROM horarios_trabajo WHERE empleado_id=@employee AND dia_semana=@weekday "
                + "AND hora_inicio<=@start AND hora_fin>=@end LIMIT 1", ct,
                ("@employee", input.EmployeeId), ("@weekday", weekday),
                ("@start", date.TimeOfDay), ("@end", end.TimeOfDay)) is null)
            throw new ArgumentException("La hora está fuera del horario del barbero.");
        if (await Scalar(connection, tx,
                "SELECT id FROM citas WHERE id<>@id AND estado<>'CANCELADA' "
                + "AND (empleado_id=@employee OR cliente_id=@client) "
                + "AND fecha<@end AND TIMESTAMPADD(MINUTE,duracion_acordada,fecha)>@start LIMIT 1", ct,
                ("@id", id),
                ("@employee", input.EmployeeId), ("@client", input.ClientId),
                ("@end", end), ("@start", date)) is not null)
            throw new ArgumentException("Cliente o barbero ocupado en ese intervalo.");
        var agenda = await Scalar(connection, tx, "SELECT id FROM agendas WHERE empleado_id=@employee", ct,
            ("@employee", input.EmployeeId));
        if (agenda is null) throw new ArgumentException("El barbero no tiene agenda configurada.");

        if (id == 0)
        {
            await using var insert = new MySqlCommand(
                "INSERT INTO citas(cliente_id,empleado_id,servicio_id,agenda_id,fecha,precio_acordado,duracion_acordada) "
                + "VALUES (@client,@employee,@service,@agenda,@date,@price,@minutes)", connection, tx);
            Add(insert, ("@client", input.ClientId), ("@employee", input.EmployeeId),
                ("@service", input.ServiceId), ("@agenda", agenda), ("@date", date),
                ("@price", price), ("@minutes", minutes));
            await insert.ExecuteNonQueryAsync(ct);
            id = insert.LastInsertedId;
        }
        else
        {
            await using var update = new MySqlCommand(
                "UPDATE citas SET cliente_id=@client,empleado_id=@employee,servicio_id=@service,"
                + "agenda_id=@agenda,fecha=@date,precio_acordado=@price,duracion_acordada=@minutes "
                + "WHERE id=@id AND estado='PENDIENTE' AND inicio_servicio IS NULL", connection, tx);
            Add(update, ("@client", input.ClientId), ("@employee", input.EmployeeId),
                ("@service", input.ServiceId), ("@agenda", agenda), ("@date", date),
                ("@price", price), ("@minutes", minutes), ("@id", id));
            if (await update.ExecuteNonQueryAsync(ct) != 1)
                throw new ArgumentException("La cita cambió y ya no se puede editar.");
        }
        await Audit(connection, tx, user.Id, creating ? "CITA_CREADA" : "CITA_EDITADA", id, ct);
        await tx.CommitAsync(ct);
        return id;
    }

    public async Task CancelAsync(StaffIdentity user, long id, CancellationToken ct)
    {
        RequireCreate(user);
        if (id <= 0) throw new ArgumentException("Cita inexistente.");
        await using var connection = new MySqlConnection(auth.ConnectionString);
        await connection.OpenAsync(ct);
        await using var tx = await connection.BeginTransactionAsync(ct);
        await using var command = new MySqlCommand(
            "SELECT id FROM citas WHERE id=@id AND estado='PENDIENTE' AND inicio_servicio IS NULL FOR UPDATE",
            connection, tx);
        command.Parameters.AddWithValue("@id", id);
        if (await command.ExecuteScalarAsync(ct) is null)
            throw new ArgumentException("Solo se cancelan citas pendientes que aún no iniciaron.");
        await Execute(connection, tx,
            "UPDATE citas SET estado='CANCELADA' WHERE id=@id AND estado='PENDIENTE' AND inicio_servicio IS NULL",
            ct, ("@id", id));
        await Execute(connection, tx,
            "UPDATE turnos SET estado='CANCELADO' WHERE cita_id=@id AND estado IN ('EN_ESPERA','EN_CURSO')",
            ct, ("@id", id));
        await Audit(connection, tx, user.Id, "CITA_CANCELADA", id, ct);
        await tx.CommitAsync(ct);
    }

    public async Task PayAsync(StaffIdentity user, long id, CancellationToken ct)
    {
        RequireCreate(user);
        if (id <= 0) throw new ArgumentException("Cita inexistente.");
        await using var connection = new MySqlConnection(auth.ConnectionString);
        await connection.OpenAsync(ct);
        await using var tx = await connection.BeginTransactionAsync(ct);
        var box = await Scalar(connection, tx,
            "SELECT id FROM cajas WHERE usuario_id=@user AND cierre IS NULL FOR UPDATE", ct, ("@user", user.Id));
        if (box is null) throw new ArgumentException("Abra su caja desde FadeFlow de escritorio antes de cobrar.");
        long client, employee, serviceId;
        decimal amount;
        await using (var command = new MySqlCommand(
            "SELECT cliente_id,empleado_id,servicio_id,precio_acordado FROM citas WHERE id=@id AND estado='COMPLETADA' FOR UPDATE",
            connection, tx))
        {
            command.Parameters.AddWithValue("@id", id);
            await using var reader = await command.ExecuteReaderAsync(ct);
            if (!await reader.ReadAsync(ct)) throw new ArgumentException("Complete la cita antes de cobrar.");
            client = reader.GetInt64("cliente_id"); employee = reader.GetInt64("empleado_id");
            serviceId = reader.GetInt64("servicio_id"); amount = reader.GetDecimal("precio_acordado");
        }
        if (await Scalar(connection, tx, "SELECT id FROM pagos WHERE cita_id=@id", ct, ("@id", id)) is not null)
            throw new ArgumentException("La cita ya fue pagada.");
        await Scalar(connection, tx, "SELECT id FROM empleados WHERE id=@employee FOR UPDATE", ct,
            ("@employee", employee));
        decimal percent = 0;
        await using (var command = new MySqlCommand(
            "SELECT porcentaje FROM comision_por_barbero WHERE empleado_id=@employee", connection, tx))
        {
            command.Parameters.AddWithValue("@employee", employee);
            var result = await command.ExecuteScalarAsync(ct);
            if (result is not null and not DBNull) percent = Convert.ToDecimal(result, CultureInfo.InvariantCulture);
        }
        var now = BusinessNow();
        var commission = amount * percent / 100m;
        await using var payment = new MySqlCommand("INSERT INTO pagos(cita_id,monto,fecha) VALUES (@id,@amount,@now)", connection, tx);
        Add(payment, ("@id", id), ("@amount", amount), ("@now", now)); await payment.ExecuteNonQueryAsync(ct);
        var paymentId = payment.LastInsertedId;
        await Execute(connection, tx, "INSERT INTO comisiones(pago_id,empleado_id,base,porcentaje,importe,fecha) VALUES (@pago,@employee,@amount,@percent,@commission,@now)", ct,
            ("@pago", paymentId), ("@employee", employee), ("@amount", amount), ("@percent", percent), ("@commission", commission), ("@now", now));
        await using var invoice = new MySqlCommand("INSERT INTO facturas(numero,cliente_id,fecha_emision,estado) VALUES (@number,@client,@now,'EMITIDA')", connection, tx);
        Add(invoice, ("@number", "F-" + Guid.NewGuid().ToString("N")[..12]), ("@client", client), ("@now", now));
        await invoice.ExecuteNonQueryAsync(ct);
        await Execute(connection, tx, "INSERT INTO detalles_factura(factura_id,cita_id,descripcion_servicio,importe) VALUES (@invoice,@id,(SELECT nombre FROM servicios WHERE id=@service),@amount)", ct,
            ("@invoice", invoice.LastInsertedId), ("@id", id), ("@service", serviceId), ("@amount", amount));
        await Execute(connection, tx, "INSERT INTO movimientos_caja(caja_id,usuario_id,cita_id,importe,concepto,metodo) VALUES (@box,@user,@id,@amount,'COBRO_CITA','EFECTIVO')", ct,
            ("@box", box.Value), ("@user", user.Id), ("@id", id), ("@amount", amount));
        int points = (int)decimal.Floor(amount / 100m);
        await Execute(connection, tx, "INSERT INTO puntos(cliente_id,cita_id,valor,concepto) VALUES (@client,@id,@points,'SERVICIO')", ct,
            ("@client", client), ("@id", id), ("@points", points));
        await Audit(connection, tx, user.Id, "COBRO_CITA", id, ct);
        await tx.CommitAsync(ct);
    }

    public async Task ChangeServiceStateAsync(StaffIdentity user, long id, bool complete, CancellationToken ct)
    {
        if (!StaffPermissions.CanRecordService(user.Role)) throw new UnauthorizedAccessException();
        if (id <= 0) throw new ArgumentException("Cita inexistente.");
        await using var connection = new MySqlConnection(auth.ConnectionString);
        await connection.OpenAsync(ct);
        await using var tx = await connection.BeginTransactionAsync(ct);
        var employee = await Scalar(connection, tx, "SELECT empleado_id FROM citas WHERE id=@id", ct, ("@id", id));
        if (employee is null) throw new ArgumentException("Cita inexistente.");
        await Scalar(connection, tx, "SELECT id FROM empleados WHERE id=@employee FOR UPDATE", ct,
            ("@employee", employee));
        long assigned;
        string status;
        DateTime? started;
        await using (var command = new MySqlCommand(
            "SELECT empleado_id,estado,inicio_servicio FROM citas WHERE id=@id FOR UPDATE", connection, tx))
        {
            command.Parameters.AddWithValue("@id", id);
            await using var reader = await command.ExecuteReaderAsync(ct);
            if (!await reader.ReadAsync(ct)) throw new ArgumentException("Cita inexistente.");
            assigned = reader.GetInt64("empleado_id");
            status = reader.GetString("estado");
            int ordinal = reader.GetOrdinal("inicio_servicio");
            started = reader.IsDBNull(ordinal) ? null : reader.GetDateTime(ordinal);
        }
        if (assigned != employee) throw new InvalidOperationException("La cita cambió durante la operación.");
        if (user.Role == StaffRoles.Barbero && assigned != user.EmployeeId)
            throw new UnauthorizedAccessException("Solo puede atender sus propias citas.");
        if (status != "PENDIENTE") throw new ArgumentException("La cita ya no está pendiente.");
        if (complete && started is null) throw new ArgumentException("Inicie la atención antes de finalizarla.");
        if (!complete && started is not null) throw new ArgumentException("La atención ya comenzó.");

        if (!complete)
        {
            if (await Scalar(connection, tx,
                    "SELECT id FROM citas WHERE empleado_id=@employee AND id<>@id AND estado='PENDIENTE' "
                    + "AND inicio_servicio IS NOT NULL LIMIT 1", ct,
                    ("@employee", employee), ("@id", id)) is not null)
                throw new ArgumentException("El barbero ya tiene una atención en curso.");
            if (await Scalar(connection, tx,
                    "SELECT id FROM ventas_combo_servicios WHERE empleado_id=@employee AND estado='EN_CURSO' LIMIT 1", ct,
                    ("@employee", employee)) is not null)
                throw new ArgumentException("El barbero ya tiene una atención de combo en curso.");
            await Execute(connection, tx, "UPDATE citas SET inicio_servicio=@now WHERE id=@id", ct,
                ("@now", BusinessNow()), ("@id", id));
            await Execute(connection, tx,
                "UPDATE turnos SET estado='EN_CURSO' WHERE cita_id=@id AND estado='EN_ESPERA'", ct, ("@id", id));
            await Audit(connection, tx, user.Id, "CITA_INICIADA", id, ct);
        }
        else
        {
            await Execute(connection, tx,
                "UPDATE citas SET estado='COMPLETADA',fin_servicio=@now WHERE id=@id", ct,
                ("@now", BusinessNow()), ("@id", id));
            await Execute(connection, tx,
                "UPDATE turnos SET estado='COMPLETADO' WHERE cita_id=@id AND estado IN ('EN_ESPERA','EN_CURSO')", ct,
                ("@id", id));
            await Audit(connection, tx, user.Id, "CITA_COMPLETADA", id, ct);
        }
        await tx.CommitAsync(ct);
    }

    private static DateTime BusinessNow() => TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow,
        TimeZoneInfo.FindSystemTimeZoneById("America/Santo_Domingo"));
    private static void RequireCreate(StaffIdentity user)
    {
        if (!CanCreate(user.Role)) throw new UnauthorizedAccessException("Operación no permitida.");
    }
    private static async Task<IReadOnlyList<ScheduleOption>> Options(MySqlConnection connection, string sql, CancellationToken ct)
    {
        await using var command = new MySqlCommand(sql, connection);
        await using var reader = await command.ExecuteReaderAsync(ct);
        var rows = new List<ScheduleOption>();
        while (await reader.ReadAsync(ct)) rows.Add(new(reader.GetInt64("id"), reader.GetString("nombre")));
        return rows;
    }
    private static void Add(MySqlCommand command, params (string Name, object Value)[] values)
    {
        foreach (var (name, value) in values) command.Parameters.AddWithValue(name, value);
    }
    private static async Task<long?> Scalar(MySqlConnection connection, MySqlTransaction tx, string sql,
        CancellationToken ct, params (string Name, object Value)[] values)
    {
        await using var command = new MySqlCommand(sql, connection, tx);
        Add(command, values);
        var value = await command.ExecuteScalarAsync(ct);
        return value is null or DBNull ? null : Convert.ToInt64(value, CultureInfo.InvariantCulture);
    }
    private static async Task Execute(MySqlConnection connection, MySqlTransaction tx, string sql,
        CancellationToken ct, params (string Name, object Value)[] values)
    {
        await using var command = new MySqlCommand(sql, connection, tx);
        Add(command, values);
        await command.ExecuteNonQueryAsync(ct);
    }
    private static Task Audit(MySqlConnection connection, MySqlTransaction tx, long user,
        string action, long reference, CancellationToken ct) => Execute(connection, tx,
        "INSERT INTO auditoria(usuario_id,accion,referencia) VALUES (@user,@action,@reference)", ct,
        ("@user", user), ("@action", action), ("@reference", reference.ToString(CultureInfo.InvariantCulture)));
}
