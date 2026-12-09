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
class RolesSeguridadIntegrationTest {
 @Test void encargadoYRestriccionesDeAcceso() throws Exception {
  String nombre="rol"+UUID.randomUUID().toString().substring(0,8);
  long id, role;
  try(var c=Database.connection()) {
   role=Store.id(Store.one(c,"SELECT id FROM roles WHERE nombre='ENCARGADO'"),"id");
   id=Store.insert(c,"INSERT INTO usuarios(nombre,usuario,correo,password_hash,rol_id,activo) VALUES (?,?,?,?,?,1)",nombre,nombre,nombre+"@example.com","no-usado",role);
  }
  try {
   Session encargado=new Session(id,nombre,nombre,"ENCARGADO",0,Instant.now().plusSeconds(1000));
   var b=new BarberiaService();var e=new EnterpriseService();
   LocalDate hoy=LocalDate.now();
   try(var c=Database.connection()) {
    long admin=Store.id(Store.one(c,"SELECT u.id FROM usuarios u JOIN roles r ON r.id=u.rol_id WHERE r.nombre='ADMINISTRADOR' LIMIT 1"),"id");
    long adminRole=Store.id(Store.one(c,"SELECT id FROM roles WHERE nombre='ADMINISTRADOR'"),"id");
    long recep=Store.id(Store.one(c,"SELECT u.id FROM usuarios u JOIN roles r ON r.id=u.rol_id WHERE r.nombre='RECEPCIONISTA' LIMIT 1"),"id");
    Session recepcion=new Session(recep,"Prueba","recepcion.prueba","RECEPCIONISTA",0,Instant.now().plusSeconds(1000));
    assertThrows(SecurityException.class,()->b.user(encargado,admin,"X","xuser","x@example.com","",role,false));
    assertThrows(SecurityException.class,()->b.user(encargado,0,"X","xuser","x@example.com","Prueba1234!",adminRole,true));
    assertThrows(SecurityException.class,()->b.reset2fa(encargado,admin));
    assertThrows(SecurityException.class,()->e.page(encargado,"Auditoría","","TODOS",hoy,hoy,0));
    assertThrows(SecurityException.class,()->e.page(encargado,"Ventas","","TODOS",hoy.minusDays(1),hoy,0));
    assertThrows(SecurityException.class,()->e.report(recepcion,"Ventas",hoy,hoy));
    assertThrows(SecurityException.class,()->e.report(recepcion,"Inventario",hoy,hoy));
    assertFalse(b.dashboard(recepcion,hoy,hoy).labels().contains("Cobrado RD$"));
    assertFalse(e.summary(recepcion).containsKey("Ventas de hoy RD$"));
    assertThrows(SecurityException.class,()->e.adjust(recepcion,1,1,"Prueba"));
    assertThrows(SecurityException.class,()->e.sell(recepcion,1,List.of(new EnterpriseService.Line(1,1)),new BigDecimal("1"),BigDecimal.ZERO,"EFECTIVO",new BigDecimal("1000"),false));
    assertNotNull(e.page(encargado,"Equipo","","TODOS",hoy,hoy,0));
    assertNotNull(e.page(encargado,"Ventas","","TODOS",hoy,hoy,0));
    var servicio=Store.one(c,"SELECT id,nombre,precio,duracion_minutos,categoria_id FROM servicios WHERE activo=1 LIMIT 1");
    assertNotNull(servicio);
    assertThrows(SecurityException.class,()->b.service(encargado,Store.id(servicio,"id"),Store.text(servicio,"nombre"),new BigDecimal(servicio.get("precio").toString()).add(BigDecimal.ONE),((Number)servicio.get("duracion_minutos")).intValue(),Store.id(servicio,"categoria_id")));
    assertThrows(SecurityException.class,()->b.delete(recepcion,"Clientes",1));
    long caja=Store.insert(c,"INSERT INTO cajas(usuario_id,fondo,apertura) VALUES (?,?,?)",recep,new BigDecimal("500.00"),LocalDateTime.now());
    try {
      assertThrows(SecurityException.class,()->e.closeBox(recepcion,caja,new BigDecimal("500.00")));
      assertEquals(0,new BigDecimal("0.00").compareTo(e.closeBox(encargado,caja,new BigDecimal("500.00"))));
      assertThrows(IllegalArgumentException.class,()->e.closeBox(encargado,caja,new BigDecimal("500.00")));
    } finally {
      Store.update(c,"DELETE FROM auditoria WHERE usuario_id=? AND accion='CIERRE_CAJA_SUPERVISADO' AND referencia=?",id,Long.toString(caja));
      Store.update(c,"DELETE FROM cajas WHERE id=?",caja);
    }
    assertTrue(b.options(encargado,"roles").stream().noneMatch(r->r.nombre().equals("ADMINISTRADOR")));
   }
  } finally {
   try(var c=Database.connection()) {Store.update(c,"DELETE FROM usuarios WHERE id=?",id);}
  }
 }
}
