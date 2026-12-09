package edu.unev.barberia;

import static org.junit.jupiter.api.Assertions.*;
import edu.unev.barberia.dao.Store;
import edu.unev.barberia.db.Database;
import edu.unev.barberia.security.Session;
import edu.unev.barberia.service.*;
import java.math.BigDecimal;
import java.time.*;
import java.util.*;
import org.junit.jupiter.api.Test;
import org.junit.jupiter.api.condition.EnabledIfEnvironmentVariable;

@EnabledIfEnvironmentVariable(named="BARBERIA_DB_TEST",matches="true")
@org.junit.jupiter.api.extension.ExtendWith(TestDatabaseGuard.class)
class TurnosYComisionesIntegrationTest {
 static Session sesion(String nombre)throws Exception {
  try(var c=Database.connection()) {var u=Store.one(c,"SELECT u.id,u.nombre,u.usuario,r.nombre rol,COALESCE(e.id,0) empleado FROM usuarios u JOIN roles r ON r.id=u.rol_id LEFT JOIN empleados e ON e.usuario_id=u.id WHERE u.usuario=?",nombre);
   return new Session(Store.id(u,"id"),Store.text(u,"nombre"),nombre,Store.text(u,"rol"),Store.id(u,"empleado"),Instant.now().plusSeconds(3600));}
 }
 @Test void colaEnOrdenPermisosYComisionAlCobrar()throws Exception {
  Session admin=sesion("admin.prueba"),recep=sesion("recepcion.prueba"),barbero=sesion("barbero.prueba");
  var citas=new BarberiaService();var turnos=new TurnosService();var comisiones=new ComisionesService();
  String marca="T"+UUID.randomUUID().toString().substring(0,8);long c1=0,c2=0,servicio=0,t1=0,t2=0,cita=0;
  BigDecimal previo=null;
  try(var c=Database.connection()) {
   var cfg=Store.one(c,"SELECT porcentaje FROM comision_por_barbero WHERE empleado_id=?",barbero.empleado());if(cfg!=null)previo=new BigDecimal(cfg.get("porcentaje").toString());
   c1=Store.insert(c,"INSERT INTO clientes(nombre,telefono) VALUES (?,?)",marca+"A","8095550100");c2=Store.insert(c,"INSERT INTO clientes(nombre,telefono) VALUES (?,?)",marca+"B","8095550101");
   servicio=Store.insert(c,"INSERT INTO servicios(nombre,precio,duracion_minutos,categoria_id,activo) VALUES (?,?,?,?,1)",marca,new BigDecimal("420.00"),30,1);
   if(Store.one(c,"SELECT id FROM cajas WHERE usuario_id=? AND cierre IS NULL",recep.id())==null)new EnterpriseService().open(recep,BigDecimal.ZERO);
   comisiones.configurar(admin,barbero.empleado(),new BigDecimal("25.00"));
   assertThrows(SecurityException.class,()->comisiones.configurar(recep,barbero.empleado(),BigDecimal.TEN));
   t1=turnos.registrar(recep,c1,barbero.empleado(),servicio);t2=turnos.registrar(recep,c2,barbero.empleado(),servicio);
   final long segundo=t2;assertThrows(IllegalStateException.class,()->turnos.iniciar(barbero,segundo));
   final long primero=t1;assertThrows(SecurityException.class,()->turnos.registrar(barbero,1,barbero.empleado(),1));
   cita=turnos.iniciar(barbero,primero);final long citaIniciada=cita;
   assertThrows(IllegalStateException.class,()->turnos.iniciar(barbero,segundo));
   assertThrows(IllegalArgumentException.class,()->citas.iniciar(barbero,citaIniciada));
   citas.status(barbero,cita,true);citas.pay(recep,cita);
   var row=Store.one(c,"SELECT co.base,co.porcentaje,co.importe FROM comisiones co JOIN pagos p ON p.id=co.pago_id WHERE p.cita_id=?",cita);
   assertEquals(0,new BigDecimal("105.00").compareTo(new BigDecimal(row.get("importe").toString())));
   comisiones.configurar(admin,barbero.empleado(),new BigDecimal("40.00"));
   assertEquals(0,new BigDecimal("25.00").compareTo(new BigDecimal(Store.one(c,"SELECT porcentaje FROM comisiones co JOIN pagos p ON p.id=co.pago_id WHERE p.cita_id=?",cita).get("porcentaje").toString())));
   assertThrows(SecurityException.class,()->comisiones.historial(recep,LocalDate.now().minusDays(1),LocalDate.now()));
   assertTrue(comisiones.historial(barbero,LocalDate.now().minusDays(1),LocalDate.now().plusDays(1)).stream().anyMatch(r->Store.id(r,"id")==citaIniciada));
   turnos.cancelar(recep,segundo);
  } finally {
   try(var c=Database.connection()) {
    if(t1>0)Store.update(c,"DELETE FROM turnos WHERE id=?",t1);if(t2>0)Store.update(c,"DELETE FROM turnos WHERE id=?",t2);
    if(cita>0){var d=Store.one(c,"SELECT factura_id FROM detalles_factura WHERE cita_id=?",cita);Store.update(c,"DELETE FROM detalles_factura WHERE cita_id=?",cita);if(d!=null)Store.update(c,"DELETE FROM facturas WHERE id=?",d.get("factura_id"));Store.update(c,"DELETE FROM puntos WHERE cita_id=?",cita);Store.update(c,"DELETE FROM movimientos_caja WHERE cita_id=?",cita);Store.update(c,"DELETE FROM comisiones WHERE pago_id IN (SELECT id FROM pagos WHERE cita_id=?)",cita);Store.update(c,"DELETE FROM pagos WHERE cita_id=?",cita);Store.update(c,"DELETE FROM citas WHERE id=?",cita);}
    if(previo==null)Store.update(c,"DELETE FROM comision_por_barbero WHERE empleado_id=?",barbero.empleado());else Store.update(c,"UPDATE comision_por_barbero SET porcentaje=? WHERE empleado_id=?",previo,barbero.empleado());
    if(c1>0)Store.update(c,"DELETE FROM clientes WHERE id=?",c1);if(c2>0)Store.update(c,"DELETE FROM clientes WHERE id=?",c2);if(servicio>0)Store.update(c,"DELETE FROM servicios WHERE id=?",servicio);
   }
  }
 }
}
