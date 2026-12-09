package edu.unev.barberia;

import static org.junit.jupiter.api.Assertions.*;
import edu.unev.barberia.dao.Store;
import edu.unev.barberia.db.Database;
import edu.unev.barberia.security.Session;
import edu.unev.barberia.service.*;
import java.time.*;
import java.util.*;
import org.junit.jupiter.api.Test;
import org.junit.jupiter.api.condition.EnabledIfEnvironmentVariable;

@EnabledIfEnvironmentVariable(named="BARBERIA_DB_TEST", matches="true")
@org.junit.jupiter.api.extension.ExtendWith(TestDatabaseGuard.class)
class OrdenPaginasIntegrationTest {
  @Test void ordenaTodosLosResultadosAntesDePaginar() throws Exception {
    String marker="Orden"+UUID.randomUUID().toString().substring(0,8);
    try(var c=Database.connection()) {
      long id=Store.id(Store.one(c,"SELECT id FROM usuarios WHERE usuario='admin.prueba'"),"id");
      Session admin=new Session(id,"Prueba","admin.prueba","ADMINISTRADOR",0,Instant.now().plusSeconds(3600));
      try {
        for(int i=0;i<35;i++) Store.update(c,"INSERT INTO clientes(nombre,telefono) VALUES (?,?)",marker+String.format("%02d",i),"8095550100");
        BarberiaService service=new BarberiaService();
        LocalDate desde=LocalDate.now().minusMonths(5),hasta=LocalDate.now().plusMonths(5);
        var primera=service.page(admin,"Clientes",marker,"TODOS",desde,hasta,0,"nombre",true);
        var segunda=service.page(admin,"Clientes",marker,"TODOS",desde,hasta,30,"nombre",true);
        assertEquals(30,primera.size());assertEquals(5,segunda.size());
        assertEquals(marker+"34",primera.getFirst().get("nombre"));
        assertEquals(marker+"05",primera.getLast().get("nombre"));
        assertEquals(marker+"04",segunda.getFirst().get("nombre"));
        assertEquals(marker+"00",segunda.getLast().get("nombre"));
        assertThrows(IllegalArgumentException.class,()->service.page(admin,"Clientes",marker,"TODOS",desde,hasta,0,"nombre DESC; DROP TABLE clientes",false));
        EnterpriseService empresa=new EnterpriseService();
        for(String modulo:List.of("Equipo","Horarios","Inventario","Lotes","Proveedores","Compras","Ventas","Caja","Fidelización","Recordatorios","Auditoría"))
          assertNotNull(empresa.page(admin,modulo,"","TODOS",desde,hasta,0,"id",false),modulo);
        for(String modulo:List.of("Clientes","Servicios","Citas","Usuarios","Accesos"))
          assertNotNull(service.page(admin,modulo,"","TODOS",desde,hasta,0,"id",false),modulo);
      } finally {Store.update(c,"DELETE FROM clientes WHERE nombre LIKE ?",marker+"%");}
    }
  }
}
