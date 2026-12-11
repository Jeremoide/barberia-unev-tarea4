using System.Globalization;
using System.Text.RegularExpressions;
using MySqlConnector;

namespace FadeFlow.Personal;

public sealed record PublicReservationInput(string Name, string Phone, string Email,
    long EmployeeId, long ServiceId, string Date, string Reference);
public sealed record PublicReservationChoices(IReadOnlyList<ScheduleOption> Barbers,
    IReadOnlyList<ScheduleOption> Services);
public sealed record PublicReservationReceipt(DateTime Date, string Barber, string Service);

public sealed class PublicReservations(StaffAuth auth)
{
    private static readonly TimeZoneInfo BusinessZone = TimeZoneInfo.FindSystemTimeZoneById("America/Santo_Domingo");

    public async Task<PublicReservationChoices> ChoicesAsync(CancellationToken ct)
    {
        await using var connection = new MySqlConnection(auth.ConnectionString);
        await connection.OpenAsync(ct);
        return new(await Options(connection,
            "SELECT e.id,e.nombre FROM empleados e JOIN usuarios u ON u.id=e.usuario_id "
            + "JOIN roles r ON r.id=u.rol_id WHERE u.activo=1 AND r.nombre='BARBERO' ORDER BY e.nombre,e.id", ct),
            await Options(connection, "SELECT id,nombre FROM servicios WHERE activo=1 ORDER BY nombre,id", ct));
    }

    public async Task<long> CreateAsync(PublicReservationInput input, CancellationToken ct)
    {
        var name = input.Name.Trim();
        var phone = input.Phone.Trim();
        var email = input.Email.Trim();
        if (name.Length is < 1 or > 150) throw new ArgumentException("Escribe tu nombre (máximo 150 caracteres).");
        if (phone.Length is < 7 or > 30 || !Regex.IsMatch(phone, @"\A[+0-9 ()-]{7,30}\z"))
            throw new ArgumentException("Revisa el número de teléfono.");
        if (email.Length > 254 || email.Length > 0 && !Regex.IsMatch(email, @"\A[^\s@]+@[^\s@]+\.[^\s@]+\z"))
            throw new ArgumentException("Revisa el correo electrónico.");
        if (input.EmployeeId <= 0 || input.ServiceId <= 0)
            throw new ArgumentException("Selecciona un barbero y un servicio.");
        if (!Guid.TryParseExact(input.Reference, "D", out var reference))
            throw new ArgumentException("Actualiza el formulario e inténtalo de nuevo.");
        var businessNow = BusinessNow();
        var bookingLimit = businessNow.Date.AddDays(7);
        if (!DateTime.TryParseExact(input.Date, "yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var date) || date <= businessNow || date >= bookingLimit)
            throw new ArgumentException("Selecciona una fecha dentro de los próximos siete días.");

        await using var connection = new MySqlConnection(auth.ConnectionString);
        await connection.OpenAsync(ct);
        await using var tx = await connection.BeginTransactionAsync(ct);

        await using (var existing = new MySqlCommand(
            "SELECT cita_id FROM reservas_publicas WHERE referencia=@reference", connection, tx))
        {
            existing.Parameters.AddWithValue("@reference", reference.ToString("D"));
            var found = await existing.ExecuteScalarAsync(ct);
            if (found is not null and not DBNull)
            {
                await tx.CommitAsync(ct);
                return Convert.ToInt64(found, CultureInfo.InvariantCulture);
            }
        }

        if (await Scalar(connection, tx,
                "SELECT e.id FROM empleados e JOIN usuarios u ON u.id=e.usuario_id "
                + "JOIN roles r ON r.id=u.rol_id WHERE e.id=@employee AND u.activo=1 AND r.nombre='BARBERO' FOR UPDATE",
                ct, ("@employee", input.EmployeeId)) is null)
            throw new ArgumentException("El barbero seleccionado ya no está disponible.");

        decimal price;
        int minutes;
        await using (var service = new MySqlCommand(
            "SELECT precio,duracion_minutos FROM servicios WHERE id=@service AND activo=1", connection, tx))
        {
            service.Parameters.AddWithValue("@service", input.ServiceId);
            await using var reader = await service.ExecuteReaderAsync(ct);
            if (!await reader.ReadAsync(ct)) throw new ArgumentException("El servicio seleccionado ya no está disponible.");
            price = reader.GetDecimal("precio");
            minutes = reader.GetInt32("duracion_minutos");
        }
        var end = date.AddMinutes(minutes);
        if (end.Date != date.Date) throw new ArgumentException("La cita debe terminar el mismo día.");
        var weekday = date.DayOfWeek == DayOfWeek.Sunday ? 7 : (int)date.DayOfWeek;
        if (await Scalar(connection, tx,
                "SELECT id FROM horarios_trabajo WHERE empleado_id=@employee AND dia_semana=@weekday "
                + "AND hora_inicio<=@start AND hora_fin>=@end LIMIT 1", ct,
                ("@employee", input.EmployeeId), ("@weekday", weekday),
                ("@start", date.TimeOfDay), ("@end", end.TimeOfDay)) is null)
            throw new ArgumentException("Ese horario está fuera de la jornada del barbero.");
        if (await Scalar(connection, tx,
                "SELECT id FROM citas WHERE estado<>'CANCELADA' AND empleado_id=@employee "
                + "AND fecha<@end AND TIMESTAMPADD(MINUTE,duracion_acordada,fecha)>@start LIMIT 1", ct,
                ("@employee", input.EmployeeId), ("@end", end), ("@start", date)) is not null)
            throw new ArgumentException("Ese horario acaba de ocuparse. Elige otra hora.");

        long clientId;
        await using (var client = new MySqlCommand(
            "SELECT id FROM clientes WHERE activo=1 AND nombre=@name AND telefono=@phone LIMIT 1 FOR UPDATE",
            connection, tx))
        {
            client.Parameters.AddWithValue("@name", name);
            client.Parameters.AddWithValue("@phone", phone);
            var found = await client.ExecuteScalarAsync(ct);
            if (found is not null and not DBNull) clientId = Convert.ToInt64(found, CultureInfo.InvariantCulture);
            else
            {
                await using var insertClient = new MySqlCommand(
                    "INSERT INTO clientes(nombre,telefono,correo) VALUES (@name,@phone,@email)", connection, tx);
                insertClient.Parameters.AddWithValue("@name", name);
                insertClient.Parameters.AddWithValue("@phone", phone);
                insertClient.Parameters.AddWithValue("@email", email);
                await insertClient.ExecuteNonQueryAsync(ct);
                clientId = insertClient.LastInsertedId;
            }
        }
        if (await Scalar(connection, tx,
                "SELECT id FROM citas WHERE cliente_id=@client AND estado<>'CANCELADA' "
                + "AND fecha<@end AND TIMESTAMPADD(MINUTE,duracion_acordada,fecha)>@start LIMIT 1", ct,
                ("@client", clientId), ("@end", end), ("@start", date)) is not null)
            throw new ArgumentException("Ya tienes otra cita en ese intervalo.");
        var agenda = await Scalar(connection, tx, "SELECT id FROM agendas WHERE empleado_id=@employee", ct,
            ("@employee", input.EmployeeId));
        if (agenda is null) throw new ArgumentException("El barbero aún no tiene una agenda configurada.");
        await using var insertAppointment = new MySqlCommand(
            "INSERT INTO citas(cliente_id,empleado_id,servicio_id,agenda_id,fecha,precio_acordado,duracion_acordada) "
            + "VALUES (@client,@employee,@service,@agenda,@date,@price,@minutes)", connection, tx);
        Add(insertAppointment, ("@client", clientId), ("@employee", input.EmployeeId),
            ("@service", input.ServiceId), ("@agenda", agenda.Value), ("@date", date),
            ("@price", price), ("@minutes", minutes));
        await insertAppointment.ExecuteNonQueryAsync(ct);
        var appointmentId = insertAppointment.LastInsertedId;
        await using var receipt = new MySqlCommand(
            "INSERT INTO reservas_publicas(referencia,cita_id) VALUES (@reference,@appointment)", connection, tx);
        receipt.Parameters.AddWithValue("@reference", reference.ToString("D"));
        receipt.Parameters.AddWithValue("@appointment", appointmentId);
        await receipt.ExecuteNonQueryAsync(ct);
        await tx.CommitAsync(ct);
        return appointmentId;
    }

    public async Task<PublicReservationReceipt?> ReceiptAsync(long appointmentId, CancellationToken ct)
    {
        await using var connection = new MySqlConnection(auth.ConnectionString);
        await connection.OpenAsync(ct);
        await using var command = new MySqlCommand(
            "SELECT c.fecha,e.nombre barbero,s.nombre servicio FROM citas c "
            + "JOIN reservas_publicas rp ON rp.cita_id=c.id "
            + "JOIN empleados e ON e.id=c.empleado_id JOIN servicios s ON s.id=c.servicio_id "
            + "WHERE c.id=@id", connection);
        command.Parameters.AddWithValue("@id", appointmentId);
        await using var reader = await command.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct)
            ? new(reader.GetDateTime("fecha"), reader.GetString("barbero"), reader.GetString("servicio"))
            : null;
    }

    public static DateTime BusinessNow() => TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, BusinessZone);

    private static async Task<IReadOnlyList<ScheduleOption>> Options(MySqlConnection connection, string sql,
        CancellationToken ct)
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
        var result = await command.ExecuteScalarAsync(ct);
        return result is null or DBNull ? null : Convert.ToInt64(result, CultureInfo.InvariantCulture);
    }
}
