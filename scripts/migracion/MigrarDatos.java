import java.nio.file.*;
import java.sql.*;
import java.util.*;
/** Traslada las tablas locales con datos preservando los identificadores remotos. */
public class MigrarDatos {
 static Properties read(String p)throws Exception {Properties x=new Properties();try(var in=Files.newInputStream(Path.of(p))){x.load(in);}return x;}
 static Connection open(Properties p)throws Exception {
  Properties a=new Properties();a.setProperty("user",p.getProperty("db.user"));a.setProperty("password",p.getProperty("db.password"));
  if(p.getProperty("db.tls.trustStore")!=null){a.setProperty("trustCertificateKeyStoreUrl",Path.of(p.getProperty("db.tls.trustStore")).toUri().toString());a.setProperty("trustCertificateKeyStoreType","PKCS12");a.setProperty("trustCertificateKeyStorePassword",p.getProperty("db.tls.trustStorePassword"));a.setProperty("fallbackToSystemTrustStore","false");}
  return DriverManager.getConnection(p.getProperty("db.url"),a);
 }
 static long count(Connection c,String table)throws Exception {try(var s=c.createStatement();var r=s.executeQuery("SELECT COUNT(*) FROM "+table)){r.next();return r.getLong(1);}}
 static void sql(Connection c,String q)throws Exception {try(var s=c.createStatement()){s.execute(q);}}
 static void stage(Connection source,Connection dest,String table)throws Exception {
  sql(dest,"CREATE TEMPORARY TABLE stage_"+table+" LIKE "+table);
  try(var s=source.createStatement();var rs=s.executeQuery("SELECT * FROM "+table)){
   var m=rs.getMetaData();int n=m.getColumnCount();StringJoiner cols=new StringJoiner(","),marks=new StringJoiner(",");for(int i=1;i<=n;i++){cols.add("`"+m.getColumnName(i)+"`");marks.add("?");}
   try(var ins=dest.prepareStatement("INSERT INTO stage_"+table+" ("+cols+") VALUES ("+marks+")")){
    while(rs.next()){for(int i=1;i<=n;i++)ins.setObject(i,rs.getObject(i));ins.executeUpdate();}
   }
  }
 }
 public static void main(String[] args)throws Exception {
  if(args.length!=3)throw new IllegalArgumentException("local.properties destino.properties expectedTables");
  var lp=read(args[0]);var rp=read(args[1]);if(!lp.getProperty("db.url").contains("127.0.0.1"))throw new IllegalStateException("Origen no local");
  try(var source=open(lp);var dest=open(rp)){
   if(count(dest,"information_schema.tables")<1)throw new IllegalStateException("Destino vacío");
   for(String t:List.of("usuarios","roles","clientes","empleados","agendas","horarios_trabajo","auditoria","cajas"))stage(source,dest,t);
   for(String t:List.of("citas","pagos","facturas","detalles_factura","ventas","venta_detalles","compras","lotes","comisiones","turnos","combos","combo_productos","combo_servicios","movimientos_caja","puntos","recordatorios","solicitudes_descuento","acceso_log"))if(count(source,t)!=0)throw new IllegalStateException("Hay datos nuevos en "+t+"; revisar mapeo");
   var q=Files.readString(Path.of(args[2]));q=q.replace("fadeflow_local_clean_test.","stage_").replace("fadeflow_clean_test.","");
   // Las tablas temporales son visibles solo en esta conexión.
   dest.setAutoCommit(false);
   try(var s=dest.createStatement()){
    for(String part:q.split(";")){part=part.trim();if(part.isEmpty()||part.equalsIgnoreCase("START TRANSACTION")||part.equalsIgnoreCase("COMMIT"))continue;s.executeUpdate(part);}
    dest.commit();
   }catch(Exception ex){dest.rollback();throw ex;}
   System.out.println("MIGRACION_OK usuarios="+count(dest,"usuarios")+" clientes="+count(dest,"clientes")+" citas="+count(dest,"citas")+" pagos="+count(dest,"pagos")+" auditoria="+count(dest,"auditoria")+" cajas="+count(dest,"cajas"));
  }
 }
}
