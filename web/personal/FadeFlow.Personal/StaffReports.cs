using MySqlConnector;
namespace FadeFlow.Personal;
public sealed record ReportData(string Name,IReadOnlyList<string> Columns,IReadOnlyList<IReadOnlyList<string>> Rows);
public sealed class StaffReports(StaffAuth auth)
{
 public static bool Allowed(string role,string kind)=>kind switch{"Citas"=>StaffRoles.IsKnown(role),"Comisiones"=>StaffRoles.IsKnown(role),"Ventas"=>StaffScheduling.CanCreate(role),"Caja"=>StaffScheduling.CanCreate(role),"Inventario"=>role is StaffRoles.Administrador or StaffRoles.Encargado,_=>false};
 public async Task<ReportData> GetAsync(StaffIdentity u,string kind,DateOnly from,DateOnly to,CancellationToken ct)
 {
  if(!Allowed(u.Role,kind))throw new UnauthorizedAccessException(); if(to<from||to.DayNumber-from.DayNumber>366)throw new ArgumentException("Rango inválido; máximo un año.");
  if(u.Role==StaffRoles.Encargado&&(kind is "Ventas" or "Caja")&&(from!=DateOnly.FromDateTime(DateTime.Today)||to!=from))throw new ArgumentException("El encargado solo consulta ventas y caja del día actual.");
  var sql=kind switch{
   "Citas"=>"SELECT DATE(c.fecha) dia,c.estado,COUNT(*) cantidad FROM citas c WHERE c.fecha>=@from AND c.fecha<@until "+(u.Role==StaffRoles.Barbero?"AND c.empleado_id=@employee ":"")+"GROUP BY DATE(c.fecha),c.estado ORDER BY dia,c.estado",
   "Ventas"=>"SELECT DATE(fecha) dia,metodo,COUNT(*) ventas,SUM(total) total FROM ventas WHERE estado='EMITIDA' AND fecha>=@from AND fecha<@until GROUP BY DATE(fecha),metodo ORDER BY dia,metodo",
   "Caja"=>"SELECT c.id,u.usuario,c.apertura,c.cierre,c.fondo,c.esperado,c.contado,c.diferencia FROM cajas c JOIN usuarios u ON u.id=c.usuario_id WHERE c.apertura>=@from AND c.apertura<@until AND (@all=1 OR c.usuario_id=@user) ORDER BY c.id",
   "Inventario"=>"SELECT p.codigo,p.nombre,l.codigo lote,l.vencimiento,l.cantidad,l.costo,l.cantidad*l.costo valor FROM productos p JOIN lotes l ON l.producto_id=p.id WHERE l.vencimiento>=@fromDate AND l.vencimiento<@untilDate ORDER BY p.nombre,l.vencimiento",
   "Comisiones"=>"SELECT e.nombre barbero,c.fecha,s.nombre servicio,co.base,co.porcentaje,co.importe FROM comisiones co JOIN empleados e ON e.id=co.empleado_id JOIN pagos p ON p.id=co.pago_id JOIN citas c ON c.id=p.cita_id JOIN servicios s ON s.id=c.servicio_id WHERE co.fecha>=@from AND co.fecha<@until "+(u.Role==StaffRoles.Barbero?"AND co.empleado_id=@employee ":"")+"ORDER BY co.fecha DESC",
   _=>throw new ArgumentException("Reporte desconocido.")};
  await using var c=new MySqlConnection(auth.ConnectionString);await c.OpenAsync(ct);await using var cmd=new MySqlCommand(sql,c);cmd.Parameters.AddWithValue("@from",from.ToDateTime(TimeOnly.MinValue));cmd.Parameters.AddWithValue("@until",to.AddDays(1).ToDateTime(TimeOnly.MinValue));if(kind=="Caja"){cmd.Parameters.AddWithValue("@all",u.Role is StaffRoles.Administrador or StaffRoles.Encargado?1:0);cmd.Parameters.AddWithValue("@user",u.Id);}if(kind=="Inventario"){cmd.Parameters.AddWithValue("@fromDate",from.ToDateTime(TimeOnly.MinValue));cmd.Parameters.AddWithValue("@untilDate",to.AddDays(1).ToDateTime(TimeOnly.MinValue));}if(u.Role==StaffRoles.Barbero)cmd.Parameters.AddWithValue("@employee",u.EmployeeId);
  await using var rd=await cmd.ExecuteReaderAsync(ct);var cols=Enumerable.Range(0,rd.FieldCount).Select(rd.GetName).ToArray();var rows=new List<IReadOnlyList<string>>();while(await rd.ReadAsync(ct))rows.Add(Enumerable.Range(0,rd.FieldCount).Select(i=>rd.IsDBNull(i)?"—":Convert.ToString(rd.GetValue(i),System.Globalization.CultureInfo.InvariantCulture)??"—").ToArray());return new(kind,cols,rows);
 }
}
