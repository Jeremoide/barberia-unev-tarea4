package edu.unev.barberia.tools;

import edu.unev.barberia.dao.Store;
import edu.unev.barberia.db.Database;
import java.io.Console;
import java.util.Arrays;
import java.util.Locale;
import org.mindrot.jbcrypt.BCrypt;

/** Inicialización interactiva exclusiva de instalaciones que no tienen usuarios. */
public final class CrearAdministrador {
  private CrearAdministrador() {}
  public static void main(String[] args) throws Exception {
    Console consola=System.console();
    if(consola==null) throw new IllegalStateException("Se necesita una terminal interactiva para proteger la contraseña.");
    String nombre=consola.readLine("Nombre completo: ").trim();
    String usuario=consola.readLine("Usuario: ").trim().toLowerCase(Locale.ROOT);
    String correo=consola.readLine("Correo: ").trim();
    char[] clave=consola.readPassword("Contraseña: ");
    char[] confirmacion=consola.readPassword("Confirme la contraseña: ");
    try {
      if(nombre.isBlank() || !usuario.matches("[a-z0-9_.-]{3,30}") || !correo.matches("[^\\s@]+@[^\\s@]+\\.[^\\s@]+"))
        throw new IllegalArgumentException("Nombre, usuario o correo inválido.");
      if(clave==null || confirmacion==null || clave.length<10 || clave.length>60 || !Arrays.equals(clave,confirmacion))
        throw new IllegalArgumentException("Las contraseñas deben coincidir y tener entre 10 y 60 caracteres.");
      String hash=BCrypt.hashpw(new String(clave),BCrypt.gensalt(12));
      Store.tx(c -> {
        var rol=Store.one(c,"SELECT id FROM roles WHERE nombre='ADMINISTRADOR' FOR UPDATE");
        if(rol==null)throw new IllegalStateException("Falta el esquema de roles.");
        if(Store.id(Store.one(c,"SELECT COUNT(*) total FROM usuarios"),"total")!=0)
          throw new IllegalStateException("La instalación ya tiene usuarios; use la gestión de usuarios.");
        Store.insert(c,"INSERT INTO usuarios(nombre,usuario,correo,password_hash,rol_id,activo) VALUES (?,?,?,?,?,1)",nombre,usuario,correo,hash,Store.id(rol,"id"));
        return null;
      });
      consola.printf("Administrador creado. Inicie sesión y configure el segundo factor.%n");
    } finally {
      if(clave!=null)Arrays.fill(clave,'\0');
      if(confirmacion!=null)Arrays.fill(confirmacion,'\0');
      Database.close();
    }
  }
}
