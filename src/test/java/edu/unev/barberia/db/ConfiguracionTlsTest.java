package edu.unev.barberia.db;

import static org.junit.jupiter.api.Assertions.*;
import com.zaxxer.hikari.HikariConfig;
import java.nio.file.*;
import java.sql.SQLException;
import org.junit.jupiter.api.Test;
import org.junit.jupiter.api.io.TempDir;

class ConfiguracionTlsTest {
  @TempDir Path dir;
  @Test void requiereAceptacionYAlmacenYRechazaModosInseguros() throws Exception {
    Path config=dir.resolve("prueba.properties"), almacen=dir.resolve("ca.p12");
    Files.writeString(almacen,"prueba");
    // Properties.load interpreta la barra invertida como escape en rutas de Windows.
    String ruta=almacen.toString().replace("\\", "\\\\");
    String previo=System.getProperty("barberia.config");
    try {
      System.setProperty("barberia.config",config.toString());
      Files.writeString(config,"db.tls.trustStore="+ruta+"\ndb.tls.trustStorePassword=prueba123\n");
      Database.reload();
      assertThrows(SQLException.class,()->Database.configurarTls(new HikariConfig(),"jdbc:mysql://ejemplo.test/db?sslMode=VERIFY_CA"));
      Files.writeString(config,"db.tls.allowVerifyCa=true\ndb.tls.trustStore="+ruta+"\ndb.tls.trustStorePassword=prueba123\n");Database.reload();
      assertDoesNotThrow(()->Database.configurarTls(new HikariConfig(),"jdbc:mysql://ejemplo.test/db?sslMode=VERIFY_CA"));
      assertDoesNotThrow(()->Database.configurarTls(new HikariConfig(),"jdbc:mysql://ejemplo.test/db?sslMode=VERIFY_IDENTITY"));
      assertThrows(SQLException.class,()->Database.configurarTls(new HikariConfig(),"jdbc:mysql://ejemplo.test/db?sslMode=REQUIRED"));
      assertThrows(SQLException.class,()->Database.configurarTls(new HikariConfig(),"jdbc:mysql://ejemplo.test/db?sslMode=VERIFY_CA&sslMode=DISABLED"));
      assertThrows(SQLException.class,()->Database.configurarTls(new HikariConfig(),"jdbc:mysql://ejemplo.test/db?sslMode=VERIFY_CA&fallbackToSystemTrustStore=true"));
    } finally {
      if(previo==null)System.clearProperty("barberia.config");else System.setProperty("barberia.config",previo);
      Database.reload();
    }
  }
}
