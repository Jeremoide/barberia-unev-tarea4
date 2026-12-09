package edu.unev.barberia;
import static org.junit.jupiter.api.Assertions.*;
import edu.unev.barberia.dao.Store;
import edu.unev.barberia.db.Database;
import edu.unev.barberia.service.*;
import java.math.BigDecimal;
import java.util.*;
import org.junit.jupiter.api.Test;
import org.junit.jupiter.api.condition.EnabledIfEnvironmentVariable;
@EnabledIfEnvironmentVariable(named="BARBERIA_DB_TEST",matches="true")
@org.junit.jupiter.api.extension.ExtendWith(TestDatabaseGuard.class)
class CombosIntegrationTest {
 @Test void vendeTresTiposYProtegeComisionesYExistencias()throws Exception {
  var admin=TurnosYComisionesIntegrationTest.sesion("admin.prueba");var recep=TurnosYComisionesIntegrationTest.sesion("recepcion.prueba");var barbero=TurnosYComisionesIntegrationTest.sesion("barbero.prueba");var combos=new CombosService();var caja=new EnterpriseService();var comisiones=new ComisionesService();
  try(var c=Database.connection()) {
   long cliente=Store.insert(c,"INSERT INTO clientes(nombre,telefono) VALUES (?,?)","Combo "+UUID.randomUUID(),"8095550199");
   long servicio=Store.insert(c,"INSERT INTO servicios(nombre,precio,duracion_minutos,categoria_id,activo) VALUES (?,?,?,?,1)","Combo "+UUID.randomUUID(),new BigDecimal("420.00"),30,1);
   var producto=Store.one(c,"SELECT p.id,p.precio,l.id lote,l.cantidad FROM productos p JOIN lotes l ON l.producto_id=p.id WHERE p.activo=1 AND l.cantidad>5 AND l.vencimiento>=CURRENT_DATE ORDER BY l.vencimiento,l.id LIMIT 1");long productoId=Store.id(producto,"id"),lote=Store.id(producto,"lote"),cantidad=Store.id(producto,"cantidad");BigDecimal precio=new BigDecimal(producto.get("precio").toString());
   if(Store.one(c,"SELECT id FROM cajas WHERE usuario_id=? AND cierre IS NULL",recep.id())==null)caja.open(recep,BigDecimal.ZERO);
   comisiones.configurar(admin,barbero.empleado(),new BigDecimal("25"));var p=List.of(new CombosService.Item(productoId,1));var v=List.of(new CombosService.Item(servicio,1));
   assertThrows(SecurityException.class,()->combos.crear(recep,"No autorizado",precio,p,List.of()));
   long mixto=combos.crear(admin,"Mixto "+UUID.randomUUID(),precio.add(new BigDecimal("400")),p,v);
   long soloProductos=combos.crear(admin,"Productos "+UUID.randomUUID(),precio,p,List.of());
   long soloServicios=combos.crear(admin,"Servicios "+UUID.randomUUID(),new BigDecimal("400"),List.of(),v);
   long venta=combos.vender(recep,mixto,cliente,barbero.empleado(),"EFECTIVO",new BigDecimal("5000"));
   assertEquals(cantidad-1,Store.id(Store.one(c,"SELECT cantidad FROM lotes WHERE id=?",lote),"cantidad"));assertEquals(2,caja.invoice(recep,venta).size());
   var snapshot=Store.one(c,"SELECT nombre,precio FROM ventas_combos WHERE venta_id=?",venta);
   assertThrows(SecurityException.class,()->combos.editar(recep,mixto,"No autorizado",new BigDecimal("300"),List.of(),v));
   assertThrows(IllegalArgumentException.class,()->combos.editar(admin,mixto,"Precio inválido",new BigDecimal("900000"),List.of(),v));
   assertEquals(2,combos.detalle(admin,mixto).size());
   String nuevoNombre="Editado "+UUID.randomUUID();
   combos.editar(admin,mixto,nuevoNombre,new BigDecimal("400"),List.of(),v);
   assertEquals(1,combos.detalle(admin,mixto).size());
   assertEquals(nuevoNombre,Store.text(Store.one(c,"SELECT nombre FROM combos WHERE id=?",mixto),"nombre"));
   assertEquals(snapshot.get("nombre"),Store.one(c,"SELECT nombre,precio FROM ventas_combos WHERE venta_id=?",venta).get("nombre"));
   assertEquals(snapshot.get("precio"),Store.one(c,"SELECT nombre,precio FROM ventas_combos WHERE venta_id=?",venta).get("precio"));
   assertEquals(2,caja.invoice(recep,venta).size());
   assertNotNull(Store.one(c,"SELECT id FROM auditoria WHERE accion='COMBO_EDITADO' AND referencia=?",Long.toString(mixto)));
   var atencion=Store.one(c,"SELECT id,base_cobrada,comision FROM ventas_combo_servicios WHERE venta_id=?",venta);long atencionId=Store.id(atencion,"id");assertEquals(0,new BigDecimal(atencion.get("base_cobrada").toString()).multiply(new BigDecimal("0.25")).setScale(2,java.math.RoundingMode.HALF_UP).compareTo(new BigDecimal(atencion.get("comision").toString())));
   assertTrue(comisiones.historial(barbero,java.time.LocalDate.now().minusDays(1),java.time.LocalDate.now().plusDays(1)).stream().anyMatch(x->"COMBO PENDIENTE".equals(x.get("origen"))));
   combos.atencion(barbero,atencionId,true);assertThrows(IllegalStateException.class,()->caja.cancelSale(admin,venta,"Prueba"));combos.atencion(barbero,atencionId,false);
   long productoVenta=combos.vender(recep,soloProductos,cliente,0,"TARJETA",BigDecimal.ZERO);caja.cancelSale(admin,productoVenta,"Prueba");
   long servicioVenta=combos.vender(recep,soloServicios,cliente,barbero.empleado(),"TARJETA",BigDecimal.ZERO);assertEquals(1,caja.invoice(recep,servicioVenta).size());caja.cancelSale(admin,servicioVenta,"Prueba");assertEquals("CANCELADO",Store.text(Store.one(c,"SELECT estado FROM ventas_combo_servicios WHERE venta_id=?",servicioVenta),"estado"));
  }
 }
}
