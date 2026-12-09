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
class DescuentosIntegrationTest {
 @Test void solicitudEsDeUnSoloUsoYEstaLigadaALaVenta()throws Exception {
  Session admin=TurnosYComisionesIntegrationTest.sesion("admin.prueba"),recep=TurnosYComisionesIntegrationTest.sesion("recepcion.prueba");
  EnterpriseService venta=new EnterpriseService();DescuentosService descuentos=new DescuentosService();long cliente=0,solicitud=0,emitida=0;
  try(var c=Database.connection()) {
   cliente=Store.insert(c,"INSERT INTO clientes(nombre,telefono) VALUES (?,?)","Solicitud "+UUID.randomUUID(),"8095550144");
   if(Store.one(c,"SELECT id FROM cajas WHERE usuario_id=? AND cierre IS NULL",recep.id())==null)venta.open(recep,BigDecimal.ZERO);
   long producto=Store.id(Store.one(c,"SELECT p.id FROM productos p JOIN lotes l ON l.producto_id=p.id WHERE p.activo=1 AND l.cantidad>1 AND l.vencimiento>=CURRENT_DATE LIMIT 1"),"id");
   var lineas=List.of(new EnterpriseService.Line(producto,1));BigDecimal monto=new BigDecimal("10.00"),tasa=BigDecimal.ZERO,recibido=new BigDecimal("1000.00");final long clienteId=cliente;
   solicitud=descuentos.solicitar(recep,cliente,lineas,monto,tasa,"EFECTIVO",false);final long solicitudId=solicitud;
   assertThrows(SecurityException.class,()->venta.sell(recep,clienteId,lineas,monto,tasa,"EFECTIVO",recibido,false,solicitudId));
   assertThrows(SecurityException.class,()->descuentos.resolver(recep,solicitudId,true));
   descuentos.resolver(admin,solicitud,true);
   assertThrows(SecurityException.class,()->venta.sell(recep,clienteId,lineas,new BigDecimal("11.00"),tasa,"EFECTIVO",recibido,false,solicitudId));
   emitida=venta.sell(recep,cliente,lineas,monto,tasa,"EFECTIVO",recibido,false,solicitud);
   assertEquals("CONSUMIDA",Store.text(Store.one(c,"SELECT estado FROM solicitudes_descuento WHERE id=?",solicitud),"estado"));
   assertThrows(SecurityException.class,()->venta.sell(recep,clienteId,lineas,monto,tasa,"EFECTIVO",recibido,false,solicitudId));
  } finally {
   try(var c=Database.connection()){
    if(emitida>0) {
     venta.cancelSale(admin,emitida,"Limpieza de prueba");
     Store.update(c,"DELETE FROM solicitudes_descuento WHERE id=?",solicitud);
     Store.update(c,"DELETE FROM puntos WHERE venta_id=?",emitida);Store.update(c,"DELETE FROM movimientos_caja WHERE venta_id=?",emitida);
     Store.update(c,"DELETE FROM venta_detalles WHERE venta_id=?",emitida);Store.update(c,"DELETE FROM ventas WHERE id=?",emitida);
    } else if(solicitud>0)Store.update(c,"DELETE FROM solicitudes_descuento WHERE id=?",solicitud);
    if(cliente>0)Store.update(c,"DELETE FROM clientes WHERE id=?",cliente);
   }
  }
 }
}
