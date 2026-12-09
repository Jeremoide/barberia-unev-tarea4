package edu.unev.barberia.service;

import edu.unev.barberia.dao.Store;
import edu.unev.barberia.db.Database;
import edu.unev.barberia.security.Session;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.time.LocalDateTime;
import java.util.List;
import java.util.Map;

/** Comisiones individuales sobre cobros de servicios; los valores históricos no se recalculan. */
public final class ComisionesService {
  private void verificar(Session s,String... roles)throws Exception {
    s.require(roles);
    try(var c=Database.connection()){
      var u=Store.one(c,"SELECT u.activo,r.nombre rol,COALESCE(e.id,0) empleado FROM usuarios u JOIN roles r ON r.id=u.rol_id LEFT JOIN empleados e ON e.usuario_id=u.id WHERE u.id=?",s.id());
      if(u==null || !Store.yes(u,"activo") || !s.rol().equals(Store.text(u,"rol")) || s.barbero() && s.empleado()!=Store.id(u,"empleado"))throw new SecurityException("La cuenta cambió. Vuelva a iniciar sesión.");
    }
  }
  public void configurar(Session s,long empleado,BigDecimal porcentaje)throws Exception {
    verificar(s,"ADMINISTRADOR");
    if(porcentaje==null || porcentaje.signum()<0 || porcentaje.compareTo(new BigDecimal("100"))>0 || porcentaje.scale()>2)throw new IllegalArgumentException("Use un porcentaje de 0 a 100 con hasta dos decimales.");
    Store.tx(c -> {
      if(Store.one(c,"SELECT e.id FROM empleados e JOIN usuarios u ON u.id=e.usuario_id JOIN roles r ON r.id=u.rol_id WHERE e.id=? AND u.activo=1 AND r.nombre='BARBERO' FOR UPDATE",empleado)==null)throw new IllegalArgumentException("Barbero no disponible.");
      Store.update(c,"INSERT INTO comision_por_barbero(empleado_id,porcentaje,actualizado,usuario_id) VALUES (?,?,?,?) ON DUPLICATE KEY UPDATE porcentaje=VALUES(porcentaje),actualizado=VALUES(actualizado),usuario_id=VALUES(usuario_id)",empleado,porcentaje,LocalDateTime.now(),s.id());
      EnterpriseService.audit(c,s,"COMISION_CONFIGURADA",empleado+" · "+porcentaje+"%");return null;
    });
  }
  public List<Map<String,Object>> configuracion(Session s)throws Exception {
    verificar(s,"ADMINISTRADOR");
    try(var c=Database.connection()) {return Store.query(c,"SELECT e.id,e.nombre,cc.porcentaje FROM empleados e JOIN usuarios u ON u.id=e.usuario_id JOIN roles r ON r.id=u.rol_id LEFT JOIN comision_por_barbero cc ON cc.empleado_id=e.id WHERE u.activo=1 AND r.nombre='BARBERO' ORDER BY e.nombre,e.id");}
  }
  public List<Map<String,Object>> historial(Session s,LocalDate desde,LocalDate hasta)throws Exception {
    verificar(s,"ADMINISTRADOR","BARBERO");BarberiaService.range(desde,hasta);
    try(var c=Database.connection()) {
      return Store.query(c,"SELECT c.id,e.nombre barbero,v.nombre servicio,c.fecha,c.fin_servicio,p.monto cobrado,co.porcentaje,co.importe comision,'CITA' origen FROM citas c JOIN empleados e ON e.id=c.empleado_id JOIN servicios v ON v.id=c.servicio_id LEFT JOIN pagos p ON p.cita_id=c.id LEFT JOIN comisiones co ON co.pago_id=p.id WHERE c.estado='COMPLETADA' AND c.fecha>=? AND c.fecha<? AND (?=1 OR c.empleado_id=?) UNION ALL SELECT x.id,e.nombre,v.nombre,z.fecha,x.fin,x.base_cobrada,x.porcentaje,x.comision,CONCAT('COMBO ',x.estado) FROM ventas_combo_servicios x JOIN ventas z ON z.id=x.venta_id JOIN empleados e ON e.id=x.empleado_id JOIN servicios v ON v.id=x.servicio_id WHERE z.estado='EMITIDA' AND z.fecha>=? AND z.fecha<? AND (?=1 OR x.empleado_id=?) ORDER BY fecha DESC",desde.atStartOfDay(),hasta.plusDays(1).atStartOfDay(),s.admin()?1:0,s.empleado(),desde.atStartOfDay(),hasta.plusDays(1).atStartOfDay(),s.admin()?1:0,s.empleado());
    }
  }
}
