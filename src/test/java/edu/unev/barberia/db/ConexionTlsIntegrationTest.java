package edu.unev.barberia.db;

import static org.junit.jupiter.api.Assertions.*;
import java.sql.*;
import org.junit.jupiter.api.Test;
import org.junit.jupiter.api.condition.EnabledIfEnvironmentVariable;

/** Ejecutar únicamente con servidores y configuraciones TLS de ensayo aislados. */
@EnabledIfEnvironmentVariable(named="BARBERIA_TLS_TEST", matches="true")
class ConexionTlsIntegrationTest {
  @Test void aceptaCaCorrectaYRechazaOtra() throws Exception {
    String config=System.getProperty("barberia.config");
    String incorrecta=System.getenv("BARBERIA_TLS_WRONG_CONFIG");
    assertNotNull(config);assertNotNull(incorrecta);
    try {
      Database.reload();
      try (var conexion=Database.connection();var stmt=conexion.createStatement();
          var rs=stmt.executeQuery("SHOW SESSION STATUS LIKE 'Ssl_cipher'")) {
        assertTrue(rs.next());assertFalse(rs.getString(2).isBlank(),"La sesión debe usar TLS.");
      }
      System.setProperty("barberia.config",incorrecta);Database.reload();
      Throwable error=assertThrows(Exception.class,Database::connection);
      boolean rechazo=false;
      while(error!=null) {
        if(error instanceof javax.net.ssl.SSLHandshakeException) rechazo=true;
        error=error.getCause();
      }
      assertTrue(rechazo,"La CA incorrecta debe fallar al verificar TLS.");
    } finally {System.setProperty("barberia.config",config);Database.reload();}
  }
}
