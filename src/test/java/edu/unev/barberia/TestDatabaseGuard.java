package edu.unev.barberia;

import edu.unev.barberia.db.Database;
import java.net.URI;
import java.util.Locale;
import org.junit.jupiter.api.extension.BeforeAllCallback;
import org.junit.jupiter.api.extension.ExtensionContext;

/** Impide ejecutar pruebas con escritura en bases reales o servidores remotos. */
public final class TestDatabaseGuard implements BeforeAllCallback {
  static boolean permitido(String url) {
    try {
      if (url == null || !(url.startsWith("jdbc:mysql://") || url.startsWith("jdbc:mariadb://"))) return false;
      URI uri=URI.create(url.substring(5));
      String host=uri.getHost(), path=uri.getPath();
      if (host==null || !(host.equalsIgnoreCase("localhost") || host.equals("127.0.0.1") || host.equals("::1"))) return false;
      if (path==null || !path.matches("/[A-Za-z0-9_-]+")) return false;
      String name=path.substring(1).toLowerCase(Locale.ROOT);
      return name.matches("(?:test|prueba|pruebas|ci)(?:[_-].*)?")
          || name.matches(".*[_-](?:test|prueba|pruebas|ci)(?:[_-].*)?");
    } catch (IllegalArgumentException ex) {return false;}
  }
  @Override public void beforeAll(ExtensionContext context) throws Exception {
    String url=Database.option("db.url", "");
    if (!permitido(url)) throw new IllegalStateException("Pruebas bloqueadas: use una base local y aislada cuyo nombre incluya test, prueba o ci.");
    try(var c=Database.connection();var stmt=c.createStatement();var rs=stmt.executeQuery("SELECT DATABASE()")) {
      if(!rs.next() || rs.getString(1)==null || !permitido(url.substring(0,url.indexOf('/',url.indexOf("//")+2)+1)+rs.getString(1)))
        throw new IllegalStateException("Pruebas bloqueadas: la base conectada no es una base de ensayo.");
    }
  }
}
