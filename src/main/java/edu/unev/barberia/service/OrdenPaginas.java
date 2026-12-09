package edu.unev.barberia.service;

import edu.unev.barberia.dao.Store;
import java.sql.Connection;
import java.sql.SQLException;
import java.util.List;
import java.util.Map;
import java.util.Set;

/** Ordena antes de paginar y solo permite nombres de columnas conocidos. */
public final class OrdenPaginas {
  private OrdenPaginas() {}
  private static final Map<String, Set<String>> COLUMNAS = Map.ofEntries(
      Map.entry("Clientes", Set.of("id", "nombre", "telefono", "correo")),
      Map.entry("Servicios", Set.of("id", "nombre", "precio", "duracion", "categoria")),
      Map.entry("Citas", Set.of("id", "cliente", "barbero", "servicio", "fecha", "estado", "precio")),
      Map.entry("Usuarios", Set.of("id", "nombre", "usuario", "correo", "rol", "activo", "doble_factor")),
      Map.entry("Accesos", Set.of("id", "usuario", "fecha", "resultado")),
      Map.entry("Equipo", Set.of("id", "nombre", "especialidad", "usuario", "activo")),
      Map.entry("Horarios", Set.of("id", "nombre", "dia_semana", "hora_inicio", "hora_fin")),
      Map.entry("Inventario", Set.of("id", "codigo", "nombre", "categoria", "precio", "minimo", "disponible", "vencido")),
      Map.entry("Lotes", Set.of("id", "producto", "codigo", "vencimiento", "costo", "cantidad")),
      Map.entry("Proveedores", Set.of("id", "nombre", "telefono", "activo")),
      Map.entry("Compras", Set.of("id", "proveedor", "fecha", "total")),
      Map.entry("Ventas", Set.of("id", "numero", "cliente", "fecha", "subtotal", "descuento", "impuesto", "total", "metodo", "cambio", "estado")),
      Map.entry("Caja", Set.of("id", "apertura", "cierre", "fondo", "esperado", "contado", "diferencia")),
      Map.entry("Fidelización", Set.of("id", "nombre", "puntos", "nivel")),
      Map.entry("Recordatorios", Set.of("id", "cliente", "titulo", "categoria", "prioridad", "fecha", "repetir_dias", "estado")),
      Map.entry("Auditoría", Set.of("id", "usuario", "accion", "referencia", "fecha")));

  public static boolean permite(String modulo, String columna) {
    return COLUMNAS.getOrDefault(modulo, Set.of()).contains(columna);
  }

  public static List<Map<String, Object>> consultar(Connection c, String sql, String modulo,
      String columna, boolean descendente, Object... parametros) throws SQLException {
    if (columna == null || columna.isEmpty()) return Store.query(c, sql, parametros);
    if (!permite(modulo, columna)) throw new IllegalArgumentException("Columna de orden inválida.");
    int orden = sql.lastIndexOf(" ORDER BY ");
    if (orden < 0 || !sql.endsWith(" LIMIT 30 OFFSET ?")) throw new IllegalStateException("Consulta paginada inválida.");
    String base = sql.substring(0, orden);
    String ordenado = "SELECT * FROM (" + base + ") registros ORDER BY `" + columna + "` "
        + (descendente ? "DESC" : "ASC") + (columna.equals("id") ? "" : ", `id` ASC")
        + " LIMIT 30 OFFSET ?";
    return Store.query(c, ordenado, parametros);
  }
}
