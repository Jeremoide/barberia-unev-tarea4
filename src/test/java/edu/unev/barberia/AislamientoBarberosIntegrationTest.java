package edu.unev.barberia;

import static org.junit.jupiter.api.Assertions.*;
import edu.unev.barberia.dao.Store;
import edu.unev.barberia.db.Database;
import edu.unev.barberia.security.Session;
import edu.unev.barberia.service.*;
import java.math.BigDecimal;
import java.time.*;
import java.util.UUID;
import org.junit.jupiter.api.Test;
import org.junit.jupiter.api.condition.EnabledIfEnvironmentVariable;

@EnabledIfEnvironmentVariable(named="BARBERIA_DB_TEST", matches="true")
@org.junit.jupiter.api.extension.ExtendWith(TestDatabaseGuard.class)
class AislamientoBarberosIntegrationTest {
 @Test void cadaBarberoSoloConsultaYModificaSusPropiasAtenciones() throws Exception {
  Session uno=TurnosYComisionesIntegrationTest.sesion("barbero.prueba");
  String tag="aisla"+UUID.randomUUID().toString().substring(0,8);long usuario=0,empleado=0,agenda=0,citaPropia=0,citaAjena=0,pendienteAjena=0;
  try(var c=Database.connection()) {
   long rol=Store.id(Store.one(c,"SELECT id FROM roles WHERE nombre='BARBERO'"),"id");
   usuario=Store.insert(c,"INSERT INTO usuarios(nombre,usuario,correo,password_hash,rol_id,activo) VALUES (?,?,?,?,?,1)",tag,tag,tag+"@example.com","no-usado",rol);
   empleado=Store.insert(c,"INSERT INTO empleados(usuario_id,nombre,especialidad) VALUES (?,?,?)",usuario,tag,"Pruebas");
   agenda=Store.insert(c,"INSERT INTO agendas(empleado_id) VALUES (?)",empleado);
   long agendaUno=Store.id(Store.one(c,"SELECT id FROM agendas WHERE empleado_id=?",uno.empleado()),"id");
   LocalDateTime fecha=LocalDateTime.now().minusHours(1).withNano(0);
   citaPropia=Store.insert(c,"INSERT INTO citas(cliente_id,empleado_id,servicio_id,agenda_id,fecha,precio_acordado,duracion_acordada,estado,inicio_servicio,fin_servicio) VALUES (1,?,1,?,?,?,30,'COMPLETADA',?,?)",uno.empleado(),agendaUno,fecha,new BigDecimal("100"),fecha,fecha.plusMinutes(30));
   citaAjena=Store.insert(c,"INSERT INTO citas(cliente_id,empleado_id,servicio_id,agenda_id,fecha,precio_acordado,duracion_acordada,estado,inicio_servicio,fin_servicio) VALUES (1,?,1,?,?,?,30,'COMPLETADA',?,?)",empleado,agenda,fecha,new BigDecimal("100"),fecha,fecha.plusMinutes(30));
   pendienteAjena=Store.insert(c,"INSERT INTO citas(cliente_id,empleado_id,servicio_id,agenda_id,fecha,precio_acordado,duracion_acordada) VALUES (1,?,1,?,?,?,30)",empleado,agenda,fecha,new BigDecimal("100"));
   Session dos=new Session(usuario,tag,tag,"BARBERO",empleado,Instant.now().plusSeconds(3600));
   Session suplantada=new Session(uno.id(),uno.nombre(),uno.usuario(),"BARBERO",empleado,Instant.now().plusSeconds(3600));
   var citas=new BarberiaService();var comisiones=new ComisionesService();long propia=citaPropia,ajena=citaAjena,pendiente=pendienteAjena;
   LocalDate desde=fecha.toLocalDate(),hasta=LocalDate.now();
   var listaUno=citas.page(uno,"Citas","","TODOS",desde,hasta,0);var listaDos=citas.page(dos,"Citas","","TODOS",desde,hasta,0);
   assertTrue(listaUno.stream().anyMatch(r->Store.id(r,"id")==propia));assertFalse(listaUno.stream().anyMatch(r->Store.id(r,"id")==ajena));
   assertTrue(listaDos.stream().anyMatch(r->Store.id(r,"id")==ajena));assertFalse(listaDos.stream().anyMatch(r->Store.id(r,"id")==propia));
   assertFalse(comisiones.historial(uno,desde,hasta).stream().anyMatch(r->"CITA".equals(r.get("origen")) && Store.id(r,"id")==ajena));
   assertThrows(SecurityException.class,()->citas.iniciar(uno,pendiente));
   assertThrows(SecurityException.class,()->citas.page(suplantada,"Citas","","TODOS",desde,hasta,0));
   assertThrows(SecurityException.class,()->new EnterpriseService().page(uno,"Caja","","TODOS",desde,hasta,0));
  } finally {
   try(var c=Database.connection()) {
    if(pendienteAjena>0)Store.update(c,"DELETE FROM citas WHERE id=?",pendienteAjena);
    if(citaAjena>0)Store.update(c,"DELETE FROM citas WHERE id=?",citaAjena);
    if(citaPropia>0)Store.update(c,"DELETE FROM citas WHERE id=?",citaPropia);
    if(agenda>0)Store.update(c,"DELETE FROM agendas WHERE id=?",agenda);
    if(empleado>0)Store.update(c,"DELETE FROM empleados WHERE id=?",empleado);
    if(usuario>0)Store.update(c,"DELETE FROM usuarios WHERE id=?",usuario);
   }
  }
 }
}
