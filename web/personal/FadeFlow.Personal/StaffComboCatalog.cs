using System.Globalization;
using MySqlConnector;

namespace FadeFlow.Personal;

public sealed record CatalogItem(long Id, string Name, decimal Price);
public sealed record CatalogCombo(long Id, string Name, decimal Price, bool Active,
    IReadOnlyDictionary<long, int> Products, IReadOnlyDictionary<long, int> Services);
public sealed record ComboCatalogData(IReadOnlyList<CatalogItem> Products, IReadOnlyList<CatalogItem> Services,
    IReadOnlyList<CatalogCombo> Combos);
public sealed record ComboPart(long Id, int Quantity);

public sealed class StaffComboCatalog(StaffAuth auth)
{
    public async Task<ComboCatalogData> GetAsync(StaffIdentity user, CancellationToken ct)
    {
        Require(user);
        await using var c = new MySqlConnection(auth.ConnectionString); await c.OpenAsync(ct);
        var products = await Items(c, "SELECT id,nombre,precio FROM productos WHERE activo=1 ORDER BY nombre,id", ct);
        var services = await Items(c, "SELECT id,nombre,precio FROM servicios WHERE activo=1 ORDER BY nombre,id", ct);
        var combos = new List<CatalogCombo>();
        await using (var q = new MySqlCommand("SELECT id,nombre,precio,activo FROM combos ORDER BY activo DESC,nombre,id", c))
        await using (var r = await q.ExecuteReaderAsync(ct))
            while (await r.ReadAsync(ct)) combos.Add(new(r.GetInt64(0), r.GetString(1), r.GetDecimal(2), r.GetBoolean(3),
                new Dictionary<long, int>(), new Dictionary<long, int>()));
        var completed = new List<CatalogCombo>();
        foreach (var combo in combos)
            completed.Add(combo with { Products = await Parts(c, "SELECT producto_id,cantidad FROM combo_productos WHERE combo_id=@id", combo.Id, ct),
                Services = await Parts(c, "SELECT servicio_id,cantidad FROM combo_servicios WHERE combo_id=@id", combo.Id, ct) });
        return new(products, services, completed);
    }

    public async Task SaveAsync(StaffIdentity user, long id, string name, decimal price,
        IReadOnlyList<ComboPart> products, IReadOnlyList<ComboPart> services, CancellationToken ct)
    {
        Require(user); name = name.Trim();
        if (name.Length is < 2 or > 120 || name.Any(char.IsControl)) throw new ArgumentException("El nombre debe tener entre 2 y 120 caracteres.");
        if (id < 0) throw new ArgumentException("Combo inválido.");
        if (price <= 0 || price > 10000000 || decimal.Round(price, 2) != price) throw new ArgumentException("El precio debe ser positivo y tener hasta dos decimales.");
        var ps = Normalize(products); var ss = Normalize(services);
        if (ps.Count + ss.Count == 0 || ps.Count + ss.Count > 100) throw new ArgumentException("Agrega de 1 a 100 componentes entre productos y servicios.");
        await using var c = new MySqlConnection(auth.ConnectionString); await c.OpenAsync(ct); await using var tx = await c.BeginTransactionAsync(ct);
        if (id > 0) await Ensure(c, tx, "SELECT id FROM combos WHERE id=@id AND activo=1 FOR UPDATE", id, "El combo ya no está disponible.", ct);
        await using (var duplicate = new MySqlCommand("SELECT id FROM combos WHERE nombre=@name AND id<>@id LIMIT 1 FOR UPDATE", c, tx))
        {
            duplicate.Parameters.AddWithValue("@name", name); duplicate.Parameters.AddWithValue("@id", id);
            if (await duplicate.ExecuteScalarAsync(ct) is not null) throw new ArgumentException("Ya existe un combo con ese nombre.");
        }
        decimal list = await Sum(c, tx, "productos", ps, ct) + await Sum(c, tx, "servicios", ss, ct);
        if (price > list) throw new ArgumentException("El precio del combo no puede superar el precio de sus componentes.");
        long comboId = id;
        if (id == 0)
        {
            await using var q = new MySqlCommand("INSERT INTO combos(nombre,precio,activo) VALUES (@name,@price,1)", c, tx);
            q.Parameters.AddWithValue("@name", name); q.Parameters.AddWithValue("@price", price); await q.ExecuteNonQueryAsync(ct); comboId = q.LastInsertedId;
        }
        else
        {
            await using var q = new MySqlCommand("UPDATE combos SET nombre=@name,precio=@price WHERE id=@id", c, tx);
            q.Parameters.AddWithValue("@name", name); q.Parameters.AddWithValue("@price", price); q.Parameters.AddWithValue("@id", id); await q.ExecuteNonQueryAsync(ct);
            await Exec(c, tx, "DELETE FROM combo_productos WHERE combo_id=@id", id, ct);
            await Exec(c, tx, "DELETE FROM combo_servicios WHERE combo_id=@id", id, ct);
        }
        foreach (var p in ps) await InsertPart(c, tx, "combo_productos", "producto_id", comboId, p, ct);
        foreach (var s in ss) await InsertPart(c, tx, "combo_servicios", "servicio_id", comboId, s, ct);
        await Audit(c, tx, user.Id, id == 0 ? "COMBO_CREADO" : "COMBO_EDITADO", comboId.ToString(CultureInfo.InvariantCulture), ct);
        await tx.CommitAsync(ct);
    }

    public async Task DeactivateAsync(StaffIdentity user, long id, CancellationToken ct)
    {
        Require(user); if (id <= 0) throw new ArgumentException("Combo inválido.");
        await using var c = new MySqlConnection(auth.ConnectionString); await c.OpenAsync(ct); await using var tx = await c.BeginTransactionAsync(ct);
        await using (var q = new MySqlCommand("UPDATE combos SET activo=0 WHERE id=@id AND activo=1", c, tx))
        { q.Parameters.AddWithValue("@id", id); if (await q.ExecuteNonQueryAsync(ct) != 1) throw new ArgumentException("El combo ya no está disponible."); }
        await Audit(c, tx, user.Id, "COMBO_DESACTIVADO", id.ToString(CultureInfo.InvariantCulture), ct); await tx.CommitAsync(ct);
    }

    private static List<ComboPart> Normalize(IReadOnlyList<ComboPart> values)
    {
        if (values.Any(x => x.Id <= 0 || x.Quantity is < 1 or > 100))
            throw new ArgumentException("Cada componente debe tener un elemento válido y una cantidad entre 1 y 100.");
        var grouped = values.GroupBy(x => x.Id).Select(g => new ComboPart(g.Key, g.Sum(x => x.Quantity))).OrderBy(x => x.Id).ToList();
        if (grouped.Any(x => x.Quantity > 100)) throw new ArgumentException("La cantidad total por componente no puede superar 100.");
        return grouped;
    }
    private static void Require(StaffIdentity u) { if (!StaffPermissions.CanManageCombos(u.Role)) throw new UnauthorizedAccessException(); }
    private static async Task<List<CatalogItem>> Items(MySqlConnection c, string sql, CancellationToken ct)
    { var rows = new List<CatalogItem>(); await using var q = new MySqlCommand(sql, c); await using var r = await q.ExecuteReaderAsync(ct); while (await r.ReadAsync(ct)) rows.Add(new(r.GetInt64(0), r.GetString(1), r.GetDecimal(2))); return rows; }
    private static async Task<IReadOnlyDictionary<long, int>> Parts(MySqlConnection c, string sql, long id, CancellationToken ct)
    { var result = new Dictionary<long, int>(); await using var q = new MySqlCommand(sql, c); q.Parameters.AddWithValue("@id", id); await using var r = await q.ExecuteReaderAsync(ct); while (await r.ReadAsync(ct)) result[r.GetInt64(0)] = r.GetInt32(1); return result; }
    private static async Task<decimal> Sum(MySqlConnection c, MySqlTransaction tx, string table, IReadOnlyList<ComboPart> parts, CancellationToken ct)
    { decimal sum = 0; foreach (var p in parts) { await using var q = new MySqlCommand($"SELECT precio FROM {table} WHERE id=@id AND activo=1 FOR UPDATE", c, tx); q.Parameters.AddWithValue("@id", p.Id); var value = await q.ExecuteScalarAsync(ct); if (value is null) throw new ArgumentException("Uno de los componentes está inactivo o no existe."); sum += Convert.ToDecimal(value, CultureInfo.InvariantCulture) * p.Quantity; } return sum; }
    private static async Task Ensure(MySqlConnection c, MySqlTransaction tx, string sql, long id, string message, CancellationToken ct)
    { await using var q = new MySqlCommand(sql, c, tx); q.Parameters.AddWithValue("@id", id); if (await q.ExecuteScalarAsync(ct) is null) throw new ArgumentException(message); }
    private static async Task InsertPart(MySqlConnection c, MySqlTransaction tx, string table, string column, long combo, ComboPart part, CancellationToken ct)
    { await using var q = new MySqlCommand($"INSERT INTO {table}(combo_id,{column},cantidad) VALUES (@combo,@item,@qty)", c, tx); q.Parameters.AddWithValue("@combo", combo); q.Parameters.AddWithValue("@item", part.Id); q.Parameters.AddWithValue("@qty", part.Quantity); await q.ExecuteNonQueryAsync(ct); }
    private static async Task Exec(MySqlConnection c, MySqlTransaction tx, string sql, long id, CancellationToken ct)
    { await using var q = new MySqlCommand(sql, c, tx); q.Parameters.AddWithValue("@id", id); await q.ExecuteNonQueryAsync(ct); }
    private static async Task Audit(MySqlConnection c, MySqlTransaction tx, long user, string action, string reference, CancellationToken ct)
    { await using var q = new MySqlCommand("INSERT INTO auditoria(usuario_id,accion,referencia) VALUES (@user,@action,@reference)", c, tx); q.Parameters.AddWithValue("@user", user); q.Parameters.AddWithValue("@action", action); q.Parameters.AddWithValue("@reference", reference); await q.ExecuteNonQueryAsync(ct); }
}
