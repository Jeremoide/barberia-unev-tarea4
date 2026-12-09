package edu.unev.barberia.service;

import edu.unev.barberia.dao.Store;
import edu.unev.barberia.db.Database;
import edu.unev.barberia.security.Session;
import java.math.BigDecimal;
import java.nio.charset.StandardCharsets;
import java.security.MessageDigest;
import java.sql.Connection;
import java.time.LocalDateTime;
import java.util.*;

/** Autorizaciones de uso único ligadas a un carrito, precios y responsable concretos. */
public final class DescuentosService {
  private void verificar(Session s,String... roles)throws Exception {
    s.require(roles);
    try(var c=Database.connection()){
      var u=Store.one(c,"SELECT u.activo,r.nombre rol FROM usuarios u JOIN roles r ON r.id=u.rol_id WHERE u.id=?",s.id());
      if(u==null || !Store.yes(u,"activo") || !s.rol().equals(Store.text(u,"rol")))throw new SecurityException("La cuenta cambió. Vuelva a iniciar sesión.");
    }
  }
  static TreeMap<Long,Integer> agrupar(List<EnterpriseService.Line> lineas) {
    if(lineas==null||lineas.isEmpty()||lineas.size()>100)throw new IllegalArgumentException("El carrito debe tener entre 1 y 100 líneas.");
    TreeMap<Long,Integer> out=new TreeMap<>();
    for(var l:lineas){if(l==null || l.product()<=0)throw new IllegalArgumentException("Producto inválido.");EnterpriseService.quantity(l.quantity());out.merge(l.product(),l.quantity(),Math::addExact);}
    out.values().forEach(EnterpriseService::quantity);return out;
  }
  static String firma(long usuario,long cliente,BigDecimal descuento,BigDecimal impuesto,String metodo,boolean canje,Map<Long,Integer> lineas,Map<Long,BigDecimal> precios)throws Exception {
    StringBuilder v=new StringBuilder().append(usuario).append('|').append(cliente).append('|').append(EnterpriseService.money(descuento).toPlainString()).append('|').append(impuesto.stripTrailingZeros().toPlainString()).append('|').append(metodo).append('|').append(canje);
    for(var l:lineas.entrySet())v.append('|').append(l.getKey()).append(':').append(l.getValue()).append(':').append(EnterpriseService.money(precios.get(l.getKey())).toPlainString());
    return java.util.HexFormat.of().formatHex(MessageDigest.getInstance("SHA-256").digest(v.toString().getBytes(StandardCharsets.UTF_8)));
  }
  public long solicitar(Session s,long cliente,List<EnterpriseService.Line> lineas,BigDecimal descuento,BigDecimal impuesto,String metodo,boolean canje)throws Exception {
    verificar(s,"RECEPCIONISTA");EnterpriseService.money(descuento);
    if(descuento.signum()==0 || impuesto==null || impuesto.signum()!=0 || !List.of("EFECTIVO","TARJETA","TRANSFERENCIA").contains(metodo))throw new IllegalArgumentException("Solicitud inválida.");
    TreeMap<Long,Integer> lista=agrupar(lineas);
    return Store.tx(c->{
      if(Store.one(c,"SELECT id FROM clientes WHERE id=? AND activo=1",cliente)==null)throw new IllegalArgumentException("Cliente no disponible.");
      Map<Long,BigDecimal> precios=new TreeMap<>();BigDecimal subtotal=BigDecimal.ZERO;StringBuilder detalle=new StringBuilder();
      for(var l:lista.entrySet()) {var p=Store.one(c,"SELECT nombre,precio FROM productos WHERE id=? AND activo=1",l.getKey());if(p==null)throw new IllegalArgumentException("Producto no disponible.");
        BigDecimal precio=new BigDecimal(p.get("precio").toString());precios.put(l.getKey(),precio);subtotal=subtotal.add(precio.multiply(BigDecimal.valueOf(l.getValue())));detalle.append(Store.text(p,"nombre")).append(" × ").append(l.getValue()).append("; ");}
      EnterpriseService.totals(subtotal,descuento.add(canje?new BigDecimal("100"):BigDecimal.ZERO),impuesto);
      String huella=firma(s.id(),cliente,descuento,impuesto,metodo,canje,lista,precios);
      LocalDateTime ahora=LocalDateTime.now();long id=Store.insert(c,"INSERT INTO solicitudes_descuento(solicitante_id,cliente_id,monto,subtotal,huella,detalle,creado,expira) VALUES (?,?,?,?,?,?,?,?)",s.id(),cliente,descuento,subtotal,huella,detalle.toString(),ahora,ahora.plusMinutes(30));
      EnterpriseService.audit(c,s,"DESCUENTO_SOLICITADO",id);return id;
    });
  }
  public List<Map<String,Object>> listar(Session s)throws Exception {
    verificar(s,"ADMINISTRADOR","ENCARGADO","RECEPCIONISTA");
    try(var c=Database.connection()){return Store.query(c,"SELECT d.id,u.nombre solicitante,l.nombre cliente,d.detalle,d.subtotal,d.monto,d.estado,d.expira FROM solicitudes_descuento d JOIN usuarios u ON u.id=d.solicitante_id JOIN clientes l ON l.id=d.cliente_id WHERE (?=1 OR d.solicitante_id=?) ORDER BY d.id DESC LIMIT 100",s.supervisor()?1:0,s.id());}
  }
  public void resolver(Session s,long id,boolean aprobar)throws Exception {
    verificar(s,"ADMINISTRADOR","ENCARGADO");
    Store.tx(c->{var r=Store.one(c,"SELECT * FROM solicitudes_descuento WHERE id=? FOR UPDATE",id);
      if(r==null || !Store.text(r,"estado").equals("PENDIENTE"))throw new IllegalStateException("La solicitud ya fue resuelta o no existe.");
      if(Store.id(r,"solicitante_id")==s.id())throw new SecurityException("No puede aprobar su propia solicitud.");
      LocalDateTime fin=r.get("expira") instanceof LocalDateTime t?t:((java.sql.Timestamp)r.get("expira")).toLocalDateTime();
      if(!fin.isAfter(LocalDateTime.now()))throw new IllegalStateException("La solicitud expiró.");
      Store.update(c,"UPDATE solicitudes_descuento SET estado=?,aprobador_id=?,resuelto=? WHERE id=?",aprobar?"APROBADA":"RECHAZADA",s.id(),LocalDateTime.now(),id);EnterpriseService.audit(c,s,aprobar?"DESCUENTO_APROBADO":"DESCUENTO_RECHAZADO",id);return null;});
  }
  static void verificarAutorizacion(Connection c,Session s,long id,long cliente,String huella)throws Exception {
    var r=Store.one(c,"SELECT * FROM solicitudes_descuento WHERE id=? FOR UPDATE",id);
    if(r==null||!Store.text(r,"estado").equals("APROBADA")||Store.id(r,"solicitante_id")!=s.id()||Store.id(r,"cliente_id")!=cliente||Store.id(r,"aprobador_id")==s.id()||!Store.text(r,"huella").equals(huella))throw new SecurityException("La aprobación no corresponde a esta venta o ya fue utilizada.");
    LocalDateTime fin=r.get("expira") instanceof LocalDateTime t?t:((java.sql.Timestamp)r.get("expira")).toLocalDateTime();
    if(!fin.isAfter(LocalDateTime.now()))throw new SecurityException("La aprobación del descuento expiró.");
  }
}
