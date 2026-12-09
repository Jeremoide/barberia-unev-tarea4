package edu.unev.barberia.service;

import edu.unev.barberia.dao.Store;
import edu.unev.barberia.db.Database;
import edu.unev.barberia.security.Session;
import java.time.LocalDateTime;
import java.util.List;
import java.util.Map;

/** Cola por orden de llegada. Toda transición se realiza bajo bloqueos y transacción. */
public final class TurnosService {
  private void autorizar(Session s, String... roles) throws Exception {
    s.require(roles);
    try(var c=Database.connection()) {
      var u=Store.one(c,"SELECT u.activo,r.nombre rol,COALESCE(e.id,0) empleado FROM usuarios u JOIN roles r ON r.id=u.rol_id LEFT JOIN empleados e ON e.usuario_id=u.id WHERE u.id=?",s.id());
      if(u==null || !Store.yes(u,"activo") || !s.rol().equals(Store.text(u,"rol")) || s.barbero() && s.empleado()!=Store.id(u,"empleado"))
        throw new SecurityException("La cuenta cambió. Inicie sesión nuevamente.");
    }
  }
  public long registrar(Session s,long cliente,long empleado,long servicio) throws Exception {
    autorizar(s,"ADMINISTRADOR","ENCARGADO","RECEPCIONISTA");
    return Store.tx(c -> {
      if(Store.one(c,"SELECT e.id FROM empleados e JOIN usuarios u ON u.id=e.usuario_id JOIN roles r ON r.id=u.rol_id WHERE e.id=? AND u.activo=1 AND r.nombre='BARBERO' FOR UPDATE",empleado)==null)throw new IllegalArgumentException("Barbero no disponible.");
      if(Store.one(c,"SELECT id FROM clientes WHERE id=? AND activo=1 FOR UPDATE",cliente)==null)throw new IllegalArgumentException("Cliente no disponible.");
      if(Store.one(c,"SELECT id FROM servicios WHERE id=? AND activo=1",servicio)==null)throw new IllegalArgumentException("Servicio no disponible.");
      if(Store.one(c,"SELECT id FROM turnos WHERE cliente_id=? AND estado IN ('EN_ESPERA','EN_CURSO')",cliente)!=null)throw new IllegalArgumentException("El cliente ya tiene un turno activo.");
      long id=Store.insert(c,"INSERT INTO turnos(cliente_id,empleado_id,servicio_id,creado) VALUES (?,?,?,?)",cliente,empleado,servicio,LocalDateTime.now());
      EnterpriseService.audit(c,s,"TURNO_REGISTRADO",id);return id;
    });
  }
  public List<Map<String,Object>> listar(Session s) throws Exception {
    autorizar(s,"ADMINISTRADOR","ENCARGADO","RECEPCIONISTA","BARBERO");
    try(var c=Database.connection()){
      return Store.query(c,"SELECT t.id,c.nombre cliente,e.nombre barbero,v.nombre servicio,t.creado,t.estado,t.cita_id FROM turnos t JOIN clientes c ON c.id=t.cliente_id JOIN empleados e ON e.id=t.empleado_id JOIN servicios v ON v.id=t.servicio_id WHERE (?=1 OR t.empleado_id=?) AND t.estado IN ('EN_ESPERA','EN_CURSO') ORDER BY t.id",s.barbero()?0:1,s.empleado());
    }
  }
  public long iniciar(Session s,long turno) throws Exception {
    autorizar(s,"ADMINISTRADOR","ENCARGADO","RECEPCIONISTA","BARBERO");
    return Store.tx(c -> {
      var pre=Store.one(c,"SELECT empleado_id FROM turnos WHERE id=?",turno);
      if(pre==null)throw new IllegalArgumentException("Turno inexistente.");
      long empleado=Store.id(pre,"empleado_id");
      Store.one(c,"SELECT id FROM empleados WHERE id=? FOR UPDATE",empleado);
      var t=Store.one(c,"SELECT * FROM turnos WHERE id=? FOR UPDATE",turno);
      if(t==null || Store.id(t,"empleado_id")!=empleado || !Store.text(t,"estado").equals("EN_ESPERA"))throw new IllegalStateException("El turno ya no está en espera.");
      if(s.barbero() && s.empleado()!=empleado)throw new SecurityException("Solo puede atender sus propios turnos.");
      if(Store.one(c,"SELECT id FROM turnos WHERE empleado_id=? AND estado='EN_ESPERA' AND id<? LIMIT 1",empleado,turno)!=null)throw new IllegalStateException("Hay un turno anterior en espera para este barbero.");
      if(Store.one(c,"SELECT id FROM citas WHERE empleado_id=? AND estado='PENDIENTE' AND inicio_servicio IS NOT NULL LIMIT 1",empleado)!=null)throw new IllegalStateException("El barbero ya tiene una atención en curso.");
      if(Store.one(c,"SELECT id FROM ventas_combo_servicios WHERE empleado_id=? AND estado='EN_CURSO' LIMIT 1",empleado)!=null)throw new IllegalStateException("El barbero ya tiene una atención de combo en curso.");
      long cliente=Store.id(t,"cliente_id");
      if(Store.one(c,"SELECT id FROM clientes WHERE id=? AND activo=1 FOR UPDATE",cliente)==null)throw new IllegalArgumentException("Cliente no disponible.");
      var servicio=Store.one(c,"SELECT precio,duracion_minutos FROM servicios WHERE id=? AND activo=1",Store.id(t,"servicio_id"));
      if(servicio==null)throw new IllegalArgumentException("Servicio no disponible.");
      LocalDateTime ahora=LocalDateTime.now(),fin=ahora.plusMinutes(Store.id(servicio,"duracion_minutos"));
      if(Store.one(c,"SELECT id FROM citas WHERE estado='PENDIENTE' AND (empleado_id=? OR cliente_id=?) AND fecha<? AND TIMESTAMPADD(MINUTE,duracion_acordada,fecha)>? LIMIT 1",empleado,cliente,fin,ahora)!=null)throw new IllegalStateException("El turno se solapa con una cita programada.");
      var agenda=Store.one(c,"SELECT id FROM agendas WHERE empleado_id=?",empleado);
      if(agenda==null)throw new IllegalStateException("El barbero no tiene agenda.");
      long cita=Store.insert(c,"INSERT INTO citas(cliente_id,empleado_id,servicio_id,agenda_id,fecha,precio_acordado,duracion_acordada,inicio_servicio) VALUES (?,?,?,?,?,?,?,?)",cliente,empleado,Store.id(t,"servicio_id"),Store.id(agenda,"id"),ahora,servicio.get("precio"),servicio.get("duracion_minutos"),ahora);
      Store.update(c,"UPDATE turnos SET cita_id=?,estado='EN_CURSO' WHERE id=?",cita,turno);
      EnterpriseService.audit(c,s,"TURNO_INICIADO",turno);return cita;
    });
  }
  public void cancelar(Session s,long id)throws Exception {
    autorizar(s,"ADMINISTRADOR","ENCARGADO","RECEPCIONISTA");
    Store.tx(c->{var turno=Store.one(c,"SELECT estado FROM turnos WHERE id=? FOR UPDATE",id);
      if(turno==null || !Store.text(turno,"estado").equals("EN_ESPERA"))throw new IllegalStateException("Solo se cancela un turno en espera.");
      Store.update(c,"UPDATE turnos SET estado='CANCELADO' WHERE id=?",id);EnterpriseService.audit(c,s,"TURNO_CANCELADO",id);return null;});
  }
}
