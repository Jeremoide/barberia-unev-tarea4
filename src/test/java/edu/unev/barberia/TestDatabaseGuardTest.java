package edu.unev.barberia;
import static org.junit.jupiter.api.Assertions.*;
import org.junit.jupiter.api.Test;
class TestDatabaseGuardTest {
 @Test void soloPermiteBasesLocalesIdentificadasComoPrueba() {
  assertTrue(TestDatabaseGuard.permitido("jdbc:mysql://127.0.0.1:33306/barberia_ci?sslMode=DISABLED"));
  assertTrue(TestDatabaseGuard.permitido("jdbc:mariadb://localhost:33321/fadeflow_pruebas"));
  assertFalse(TestDatabaseGuard.permitido("jdbc:mariadb://127.0.0.1:3319/fadeflow"));
  assertFalse(TestDatabaseGuard.permitido("jdbc:mysql://servidor-remoto:3306/barberia_ci"));
  assertFalse(TestDatabaseGuard.permitido("jdbc:mysql://127.0.0.1:3306/produccion?database=prueba"));
 }
}
