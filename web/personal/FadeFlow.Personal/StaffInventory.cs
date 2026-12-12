using System.Globalization;
using MySqlConnector;

namespace FadeFlow.Personal;

public sealed record InventoryProduct(long Id, string Code, string Name, string Category, decimal Price, int Minimum, int Stock);
public sealed record InventoryLot(long Id, long ProductId, string Product, string Code, DateOnly Expires, int Quantity);
public sealed record InventorySupplier(long Id, string Name);
public sealed record InventoryData(IReadOnlyList<InventoryProduct> Products, IReadOnlyList<InventoryLot> Lots, IReadOnlyList<InventorySupplier> Suppliers);

public sealed class StaffInventory(StaffAuth auth)
{
    public async Task<InventoryData> GetAsync(StaffIdentity user, CancellationToken ct)
    {
        Require(user);
        await using var c = new MySqlConnection(auth.ConnectionString);
        await c.OpenAsync(ct);
        var products = new List<InventoryProduct>();
        const string productSql = "SELECT p.id,p.codigo,p.nombre,p.categoria,p.precio,p.minimo,COALESCE(SUM(CASE WHEN l.vencimiento>=CURRENT_DATE THEN l.cantidad ELSE 0 END),0) stock FROM productos p LEFT JOIN lotes l ON l.producto_id=p.id GROUP BY p.id,p.codigo,p.nombre,p.categoria,p.precio,p.minimo ORDER BY p.nombre";
        await using (var q = new MySqlCommand(productSql, c))
        await using (var r = await q.ExecuteReaderAsync(ct))
            while (await r.ReadAsync(ct)) products.Add(new(r.GetInt64(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetDecimal(4), r.GetInt32(5), r.GetInt32(6)));

        var lots = new List<InventoryLot>();
        const string lotSql = "SELECT l.id,p.id,p.nombre,l.codigo,l.vencimiento,l.cantidad FROM lotes l JOIN productos p ON p.id=l.producto_id WHERE l.cantidad>0 ORDER BY l.vencimiento,p.nombre,l.id LIMIT 500";
        await using (var q = new MySqlCommand(lotSql, c))
        await using (var r = await q.ExecuteReaderAsync(ct))
            while (await r.ReadAsync(ct)) lots.Add(new(r.GetInt64(0), r.GetInt64(1), r.GetString(2), r.GetString(3), DateOnly.FromDateTime(r.GetDateTime(4)), r.GetInt32(5)));

        var suppliers = new List<InventorySupplier>();
        await using (var q = new MySqlCommand("SELECT id,nombre FROM proveedores WHERE activo=1 ORDER BY nombre", c))
        await using (var r = await q.ExecuteReaderAsync(ct))
            while (await r.ReadAsync(ct)) suppliers.Add(new(r.GetInt64(0), r.GetString(1)));
        return new(products, lots, suppliers);
    }

    public async Task SaveProductAsync(StaffIdentity user, string code, string name, string category, decimal price, int minimum, CancellationToken ct)
    {
        RequireCatalog(user);
        code = Clean(code, 40, "Código"); name = Clean(name, 150, "Nombre"); category = Clean(category, 80, "Categoría");
        if (price <= 0 || price > 10000000 || decimal.Round(price, 2) != price) throw new ArgumentException("El precio debe ser positivo y tener hasta dos decimales.");
        if (minimum is < 0 or > 100000) throw new ArgumentException("El mínimo debe estar entre 0 y 100000.");
        await using var c = new MySqlConnection(auth.ConnectionString); await c.OpenAsync(ct); await using var tx = await c.BeginTransactionAsync(ct);
        await using var q = new MySqlCommand("INSERT INTO productos(codigo,nombre,categoria,precio,minimo,activo) VALUES (@code,@name,@category,@price,@minimum,1)", c, tx);
        q.Parameters.AddWithValue("@code", code); q.Parameters.AddWithValue("@name", name); q.Parameters.AddWithValue("@category", category); q.Parameters.AddWithValue("@price", price); q.Parameters.AddWithValue("@minimum", minimum);
        await q.ExecuteNonQueryAsync(ct);
        await Audit(c, tx, user.Id, "PRODUCTO_CREADO", q.LastInsertedId.ToString(CultureInfo.InvariantCulture), ct);
        await tx.CommitAsync(ct);
    }

    public async Task<long> SaveSupplierAsync(StaffIdentity user, string name, string phone, CancellationToken ct)
    {
        Require(user);
        name = Clean(name, 150, "Nombre del proveedor"); phone = Clean(phone, 30, "Teléfono");
        await using var c = new MySqlConnection(auth.ConnectionString); await c.OpenAsync(ct); await using var tx = await c.BeginTransactionAsync(ct);
        await using var q = new MySqlCommand("INSERT INTO proveedores(nombre,telefono,activo) VALUES (@name,@phone,1) ON DUPLICATE KEY UPDATE telefono=VALUES(telefono),activo=1", c, tx);
        q.Parameters.AddWithValue("@name", name); q.Parameters.AddWithValue("@phone", phone); await q.ExecuteNonQueryAsync(ct);
        await using var find = new MySqlCommand("SELECT id FROM proveedores WHERE nombre=@name", c, tx); find.Parameters.AddWithValue("@name", name);
        long id = Convert.ToInt64(await find.ExecuteScalarAsync(ct), CultureInfo.InvariantCulture);
        await Audit(c, tx, user.Id, "PROVEEDOR_GUARDADO", id.ToString(CultureInfo.InvariantCulture), ct);
        await tx.CommitAsync(ct); return id;
    }

    public async Task ReceiveAsync(StaffIdentity user, long supplier, long product, string lotCode, DateOnly expires, decimal cost, int quantity, CancellationToken ct)
    {
        Require(user); lotCode = Clean(lotCode, 60, "Código del lote");
        if (supplier <= 0 || product <= 0) throw new ArgumentException("Selecciona un proveedor y un producto.");
        if (expires < DateOnly.FromDateTime(PublicReservations.BusinessNow())) throw new ArgumentException("La fecha de vencimiento debe ser hoy o posterior.");
        if (cost <= 0 || cost > 10000000 || decimal.Round(cost, 2) != cost) throw new ArgumentException("El costo debe ser positivo y tener hasta dos decimales.");
        if (quantity is < 1 or > 100000) throw new ArgumentException("La cantidad debe estar entre 1 y 100000.");
        await using var c = new MySqlConnection(auth.ConnectionString); await c.OpenAsync(ct); await using var tx = await c.BeginTransactionAsync(ct);
        await EnsureExists(c, tx, "SELECT id FROM proveedores WHERE id=@id AND activo=1 FOR UPDATE", supplier, "Proveedor no disponible.", ct);
        await EnsureExists(c, tx, "SELECT id FROM productos WHERE id=@id AND activo=1 FOR UPDATE", product, "Producto no disponible.", ct);
        decimal total = decimal.Round(cost * quantity, 2, MidpointRounding.AwayFromZero);
        await using var purchase = new MySqlCommand("INSERT INTO compras(proveedor_id,usuario_id,total) VALUES (@supplier,@user,@total)", c, tx);
        purchase.Parameters.AddWithValue("@supplier", supplier); purchase.Parameters.AddWithValue("@user", user.Id); purchase.Parameters.AddWithValue("@total", total); await purchase.ExecuteNonQueryAsync(ct);
        long purchaseId = purchase.LastInsertedId;
        await using var lot = new MySqlCommand("INSERT INTO lotes(producto_id,compra_id,codigo,vencimiento,costo,cantidad) VALUES (@product,@purchase,@code,@expires,@cost,@quantity)", c, tx);
        lot.Parameters.AddWithValue("@product", product); lot.Parameters.AddWithValue("@purchase", purchaseId); lot.Parameters.AddWithValue("@code", lotCode); lot.Parameters.AddWithValue("@expires", expires.ToDateTime(TimeOnly.MinValue)); lot.Parameters.AddWithValue("@cost", cost); lot.Parameters.AddWithValue("@quantity", quantity); await lot.ExecuteNonQueryAsync(ct);
        await using var movement = new MySqlCommand("INSERT INTO movimientos_inventario(lote_id,usuario_id,tipo,cantidad_anterior,cantidad_nueva,cantidad,motivo,fecha) VALUES (@lot,@user,'ENTRADA_COMPRA',0,@quantity,@quantity,@reason,@now)", c, tx);
        movement.Parameters.AddWithValue("@lot", lot.LastInsertedId); movement.Parameters.AddWithValue("@user", user.Id); movement.Parameters.AddWithValue("@quantity", quantity); movement.Parameters.AddWithValue("@reason", "Compra " + purchaseId.ToString(CultureInfo.InvariantCulture)); movement.Parameters.AddWithValue("@now", PublicReservations.BusinessNow()); await movement.ExecuteNonQueryAsync(ct);
        await Audit(c, tx, user.Id, "INVENTARIO_ENTRADA", purchaseId.ToString(CultureInfo.InvariantCulture), ct);
        await tx.CommitAsync(ct);
    }

    public async Task AdjustAsync(StaffIdentity user, long lotId, int delta, string reason, CancellationToken ct)
    {
        Require(user); reason = Clean(reason, 240, "Motivo");
        if (lotId <= 0 || delta == 0 || delta is < -100000 or > 100000) throw new ArgumentException("Indica un lote y un ajuste distinto de cero (máximo 100000 unidades).");
        await using var c = new MySqlConnection(auth.ConnectionString); await c.OpenAsync(ct); await using var tx = await c.BeginTransactionAsync(ct);
        int before;
        await using (var q = new MySqlCommand("SELECT cantidad FROM lotes WHERE id=@id FOR UPDATE", c, tx)) { q.Parameters.AddWithValue("@id", lotId); var v = await q.ExecuteScalarAsync(ct); if (v is null) throw new ArgumentException("El lote no existe."); before = Convert.ToInt32(v, CultureInfo.InvariantCulture); }
        int after; try { after = checked(before + delta); } catch (OverflowException) { throw new ArgumentException("El ajuste excede el límite permitido."); }
        if (after < 0 || after > 100000) throw new ArgumentException("El ajuste dejaría existencias fuera del rango permitido.");
        await using (var q = new MySqlCommand("UPDATE lotes SET cantidad=@quantity WHERE id=@id", c, tx)) { q.Parameters.AddWithValue("@quantity", after); q.Parameters.AddWithValue("@id", lotId); await q.ExecuteNonQueryAsync(ct); }
        await using (var q = new MySqlCommand("INSERT INTO movimientos_inventario(lote_id,usuario_id,tipo,cantidad_anterior,cantidad_nueva,cantidad,motivo,fecha) VALUES (@lot,@user,@type,@before,@after,@delta,@reason,@now)", c, tx))
        {
            q.Parameters.AddWithValue("@lot", lotId); q.Parameters.AddWithValue("@user", user.Id); q.Parameters.AddWithValue("@type", delta > 0 ? "AJUSTE_ENTRADA" : "AJUSTE_SALIDA"); q.Parameters.AddWithValue("@before", before); q.Parameters.AddWithValue("@after", after); q.Parameters.AddWithValue("@delta", Math.Abs(delta)); q.Parameters.AddWithValue("@reason", reason); q.Parameters.AddWithValue("@now", PublicReservations.BusinessNow()); await q.ExecuteNonQueryAsync(ct);
        }
        await Audit(c, tx, user.Id, "INVENTARIO_AJUSTE", $"Lote {lotId}: {before}->{after}", ct); await tx.CommitAsync(ct);
    }

    private static void Require(StaffIdentity user) { if (!StaffPermissions.CanManageInventory(user.Role)) throw new UnauthorizedAccessException(); }
    private static void RequireCatalog(StaffIdentity user) { if (!StaffPermissions.CanManageCatalog(user.Role)) throw new UnauthorizedAccessException(); }
    private static string Clean(string value, int max, string label) { var x = value.Trim(); if (x.Length == 0 || x.Length > max || x.Any(char.IsControl)) throw new ArgumentException($"{label}: dato obligatorio (máximo {max} caracteres)."); return x; }
    private static async Task EnsureExists(MySqlConnection c, MySqlTransaction tx, string sql, long id, string message, CancellationToken ct) { await using var q = new MySqlCommand(sql, c, tx); q.Parameters.AddWithValue("@id", id); if (await q.ExecuteScalarAsync(ct) is null) throw new ArgumentException(message); }
    private static async Task Audit(MySqlConnection c, MySqlTransaction tx, long user, string action, string reference, CancellationToken ct) { await using var q = new MySqlCommand("INSERT INTO auditoria(usuario_id,accion,referencia) VALUES (@user,@action,@reference)", c, tx); q.Parameters.AddWithValue("@user", user); q.Parameters.AddWithValue("@action", action); q.Parameters.AddWithValue("@reference", reference); await q.ExecuteNonQueryAsync(ct); }
}
