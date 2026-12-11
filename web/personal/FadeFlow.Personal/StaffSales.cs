using System.Globalization;
using MySqlConnector;

namespace FadeFlow.Personal;
public sealed record SaleProduct(long Id,string Name,decimal Price,int Stock);
public sealed record SaleData(IReadOnlyList<StaffClient> Clients,IReadOnlyList<SaleProduct> Products);
public sealed record SaleLine(long Product,int Quantity);
public sealed class StaffSales(StaffAuth auth)
{
    public async Task<SaleData> ChoicesAsync(StaffIdentity u,CancellationToken ct)
    {
        Require(u); await using var c=new MySqlConnection(auth.ConnectionString); await c.OpenAsync(ct);
        var clients=new List<StaffClient>(); await using(var cmd=new MySqlCommand("SELECT id,nombre,telefono,correo FROM clientes WHERE activo=1 ORDER BY nombre LIMIT 300",c)) await using(var r=await cmd.ExecuteReaderAsync(ct)) while(await r.ReadAsync(ct)) clients.Add(new(r.GetInt64(0),r.GetString(1),r.GetString(2),r.GetString(3)));
        var products=new List<SaleProduct>(); await using(var cmd=new MySqlCommand("SELECT p.id,p.nombre,p.precio,COALESCE(SUM(CASE WHEN l.vencimiento>=CURRENT_DATE THEN l.cantidad ELSE 0 END),0) stock FROM productos p LEFT JOIN lotes l ON l.producto_id=p.id WHERE p.activo=1 GROUP BY p.id,p.nombre,p.precio ORDER BY p.nombre",c)) await using(var r=await cmd.ExecuteReaderAsync(ct)) while(await r.ReadAsync(ct)) products.Add(new(r.GetInt64(0),r.GetString(1),r.GetDecimal(2),r.GetInt32(3)));
        return new(clients,products);
    }
    public async Task SellAsync(StaffIdentity u,long client,IReadOnlyList<SaleLine> lines,string method,decimal received,CancellationToken ct)
    {
        Require(u); if(client<=0||lines.Count==0||lines.Count>100) throw new ArgumentException("Selecciona cliente y productos.");
        if(method is not ("EFECTIVO" or "TARJETA" or "TRANSFERENCIA")) throw new ArgumentException("Método de pago inválido.");
        if(received<0||decimal.Round(received,2)!=received) throw new ArgumentException("Monto recibido inválido.");
        await using var c=new MySqlConnection(auth.ConnectionString);await c.OpenAsync(ct);await using var tx=await c.BeginTransactionAsync(ct);
        var box=await Scalar(c,tx,"SELECT id FROM cajas WHERE usuario_id=@u AND cierre IS NULL FOR UPDATE",ct,("@u",u.Id));if(box is null)throw new ArgumentException("Abre tu caja antes de vender.");
        if(await Scalar(c,tx,"SELECT id FROM clientes WHERE id=@id AND activo=1 FOR UPDATE",ct,("@id",client)) is null)throw new ArgumentException("Cliente inactivo o inexistente.");
        var grouped=lines.Where(x=>x.Product>0&&x.Quantity>0&&x.Quantity<=10000).GroupBy(x=>x.Product).OrderBy(x=>x.Key).Select(g=>(Id:g.Key,Qty:g.Sum(x=>x.Quantity))).ToList();
        if(grouped.Count==0||grouped.Any(x=>x.Qty>10000))throw new ArgumentException("Revisa las cantidades del carrito.");
        var picks=new List<(long Lot,int Qty,decimal Price)>();decimal subtotal=0;
        foreach(var item in grouped){decimal price; await using(var p=new MySqlCommand("SELECT precio FROM productos WHERE id=@id AND activo=1 FOR UPDATE",c,tx)){p.Parameters.AddWithValue("@id",item.Id);var v=await p.ExecuteScalarAsync(ct);if(v is null)throw new ArgumentException("Producto no disponible.");price=Convert.ToDecimal(v,CultureInfo.InvariantCulture);}
            await using var lots=new MySqlCommand("SELECT id,cantidad FROM lotes WHERE producto_id=@id AND cantidad>0 AND vencimiento>=CURRENT_DATE ORDER BY vencimiento,id FOR UPDATE",c,tx);lots.Parameters.AddWithValue("@id",item.Id);await using var rd=await lots.ExecuteReaderAsync(ct);int remaining=item.Qty;while(await rd.ReadAsync(ct)&&remaining>0){var take=Math.Min(remaining,rd.GetInt32(1));picks.Add((rd.GetInt64(0),take,price));remaining-=take;}await rd.DisposeAsync();if(remaining>0)throw new ArgumentException("Existencias insuficientes o vencidas.");subtotal+=price*item.Qty;}
        if(method=="EFECTIVO"&&received<subtotal)throw new ArgumentException("El efectivo recibido no cubre el total.");
        var paid=method=="EFECTIVO"?received:subtotal;
        await using var sale=new MySqlCommand("INSERT INTO ventas(numero,cliente_id,caja_id,usuario_id,subtotal,descuento,impuesto,total,metodo,recibido,cambio) VALUES (@n,@c,@b,@u,@s,0,0,@t,@m,@r,@ch)",c,tx);
        sale.Parameters.AddWithValue("@n","V3-"+Guid.NewGuid().ToString("N"));sale.Parameters.AddWithValue("@c",client);sale.Parameters.AddWithValue("@b",box.Value);sale.Parameters.AddWithValue("@u",u.Id);sale.Parameters.AddWithValue("@s",subtotal);sale.Parameters.AddWithValue("@t",subtotal);sale.Parameters.AddWithValue("@m",method);sale.Parameters.AddWithValue("@r",paid);sale.Parameters.AddWithValue("@ch",paid-subtotal);await sale.ExecuteNonQueryAsync(ct);long saleId=sale.LastInsertedId;
        foreach(var p in picks){await Exec(c,tx,"UPDATE lotes SET cantidad=cantidad-@q WHERE id=@id AND cantidad>=@q",ct,("@q",p.Qty),("@id",p.Lot));await Exec(c,tx,"INSERT INTO venta_detalles(venta_id,lote_id,cantidad,precio) VALUES (@v,@l,@q,@p)",ct,("@v",saleId),("@l",p.Lot),("@q",p.Qty),("@p",p.Price));}
        await Exec(c,tx,"INSERT INTO movimientos_caja(caja_id,usuario_id,venta_id,importe,concepto,metodo) VALUES (@b,@u,@v,@t,'VENTA',@m)",ct,("@b",box.Value),("@u",u.Id),("@v",saleId),("@t",subtotal),("@m",method));
        int points=(int)decimal.Floor(subtotal/100m);await Exec(c,tx,"INSERT INTO puntos(cliente_id,venta_id,valor,concepto) VALUES (@c,@v,@p,'COMPRA')",ct,("@c",client),("@v",saleId),("@p",points));
        await Exec(c,tx,"INSERT INTO auditoria(usuario_id,accion,referencia) VALUES (@u,'VENTA',@r)",ct,("@u",u.Id),("@r",saleId.ToString(CultureInfo.InvariantCulture)));await tx.CommitAsync(ct);
    }
    private static void Require(StaffIdentity u){if(!StaffScheduling.CanCreate(u.Role))throw new UnauthorizedAccessException();}
    private static async Task<long?> Scalar(MySqlConnection c,MySqlTransaction t,string sql,CancellationToken ct,params(string,object)[] ps){await using var q=new MySqlCommand(sql,c,t);foreach(var p in ps)q.Parameters.AddWithValue(p.Item1,p.Item2);var v=await q.ExecuteScalarAsync(ct);return v is null or DBNull?null:Convert.ToInt64(v,CultureInfo.InvariantCulture);}
    private static async Task Exec(MySqlConnection c,MySqlTransaction t,string sql,CancellationToken ct,params(string,object)[] ps){await using var q=new MySqlCommand(sql,c,t);foreach(var p in ps)q.Parameters.AddWithValue(p.Item1,p.Item2);await q.ExecuteNonQueryAsync(ct);}
}
