package edu.unev.barberia.service;

import edu.unev.barberia.dao.Store;
import edu.unev.barberia.db.Database;
import edu.unev.barberia.security.Session;
import java.math.*;
import java.time.LocalDateTime;
import java.util.*;

/** Catálogo y venta atómica de combinaciones de servicios y productos. */
public final class CombosService {
 public record Item(long id,int cantidad) {}
 private final EnterpriseService acceso=new EnterpriseService();
 private static TreeMap<Long,Integer> agrupar(List<Item> elementos) {
  TreeMap<Long,Integer> out=new TreeMap<>();
  if(elementos==null)throw new IllegalArgumentException("Componentes inválidos.");
  for(var x:elementos) {if(x==null||x.id()<=0||x.cantidad()<1||x.cantidad()>100)throw new IllegalArgumentException("Cantidad de componentes inválida.");out.merge(x.id(),x.cantidad(),Math::addExact);if(out.get(x.id())>100)throw new IllegalArgumentException("Máximo 100 por componente.");}
  return out;
 }
 public long crear(Session s,String nombre,BigDecimal precio,List<Item> productos,List<Item> servicios)throws Exception {
  return guardar(s,0,nombre,precio,productos,servicios);
 }
 public void editar(Session s,long id,String nombre,BigDecimal precio,List<Item> productos,List<Item> servicios)throws Exception {
  if(id<=0)throw new IllegalArgumentException("Combo inválido.");
  guardar(s,id,nombre,precio,productos,servicios);
 }
 private long guardar(Session s,long id,String nombre,BigDecimal precio,List<Item> productos,List<Item> servicios)throws Exception {
  acceso.supervisor(s);String n=BarberiaService.required(nombre,"Nombre");if(n.length()>120||EnterpriseService.money(precio).signum()==0)throw new IllegalArgumentException("Nombre o precio inválido.");
  var ps=agrupar(productos);var ss=agrupar(servicios);if(ps.isEmpty()&&ss.isEmpty()||ps.size()+ss.size()>100)throw new IllegalArgumentException("Agregue de 1 a 100 componentes.");
  return Store.tx(c->{
   if(id>0 && Store.one(c,"SELECT id FROM combos WHERE id=? AND activo=1 FOR UPDATE",id)==null)throw new IllegalArgumentException("Combo inexistente o inactivo.");
   BigDecimal lista=BigDecimal.ZERO;
   for(var x:ps.entrySet()){var row=Store.one(c,"SELECT precio FROM productos WHERE id=? AND activo=1 FOR UPDATE",x.getKey());if(row==null)throw new IllegalArgumentException("Producto no disponible.");lista=lista.add(new BigDecimal(row.get("precio").toString()).multiply(BigDecimal.valueOf(x.getValue())));}
   for(var x:ss.entrySet()){var row=Store.one(c,"SELECT precio FROM servicios WHERE id=? AND activo=1 FOR UPDATE",x.getKey());if(row==null)throw new IllegalArgumentException("Servicio no disponible.");lista=lista.add(new BigDecimal(row.get("precio").toString()).multiply(BigDecimal.valueOf(x.getValue())));}
   if(precio.compareTo(lista)>0)throw new IllegalArgumentException("El precio del combo no puede superar la suma de sus componentes.");
   long combo=id;
   if(id==0)combo=Store.insert(c,"INSERT INTO combos(nombre,precio) VALUES (?,?)",n,precio);
   else {Store.update(c,"UPDATE combos SET nombre=?,precio=? WHERE id=?",n,precio,id);Store.update(c,"DELETE FROM combo_productos WHERE combo_id=?",id);Store.update(c,"DELETE FROM combo_servicios WHERE combo_id=?",id);}
   for(var x:ps.entrySet())Store.insert(c,"INSERT INTO combo_productos(combo_id,producto_id,cantidad) VALUES (?,?,?)",combo,x.getKey(),x.getValue());
   for(var x:ss.entrySet())Store.insert(c,"INSERT INTO combo_servicios(combo_id,servicio_id,cantidad) VALUES (?,?,?)",combo,x.getKey(),x.getValue());
   EnterpriseService.audit(c,s,id==0?"COMBO_CREADO":"COMBO_EDITADO",combo);return combo;
  });
 }
 public List<Map<String,Object>> listar(Session s)throws Exception {
  acceso.access(s,false);try(var c=Database.connection()) {return Store.query(c,"SELECT id,nombre,precio FROM combos WHERE activo=1 ORDER BY nombre,id");}
 }
 public List<Map<String,Object>> detalle(Session s,long combo)throws Exception {
  acceso.access(s,false);try(var c=Database.connection()){return Store.query(c,"SELECT 'Producto' tipo,p.id,p.nombre,cp.cantidad FROM combo_productos cp JOIN productos p ON p.id=cp.producto_id WHERE cp.combo_id=? UNION ALL SELECT 'Servicio' tipo,v.id,v.nombre,cs.cantidad FROM combo_servicios cs JOIN servicios v ON v.id=cs.servicio_id WHERE cs.combo_id=?",combo,combo);}
 }
 public void desactivar(Session s,long id)throws Exception {
  acceso.supervisor(s);Store.tx(c->{if(Store.update(c,"UPDATE combos SET activo=0 WHERE id=? AND activo=1",id)!=1)throw new IllegalArgumentException("Combo inexistente o inactivo.");EnterpriseService.audit(c,s,"COMBO_DESACTIVADO",id);return null;});
 }
 public long vender(Session s,long comboId,long cliente,long barbero,String metodo,BigDecimal recibido)throws Exception {
  acceso.access(s,false);EnterpriseService.money(recibido);
  if(!List.of("EFECTIVO","TARJETA","TRANSFERENCIA").contains(metodo))throw new IllegalArgumentException("Método de pago inválido.");
  return Store.tx(c->{
   var caja=Store.one(c,"SELECT id FROM cajas WHERE usuario_id=? AND cierre IS NULL FOR UPDATE",s.id());if(caja==null)throw new IllegalArgumentException("Abra su caja antes de cobrar.");
   var combo=Store.one(c,"SELECT * FROM combos WHERE id=? AND activo=1 FOR UPDATE",comboId);if(combo==null)throw new IllegalArgumentException("El combo ya no está disponible.");
   var servicios=Store.query(c,"SELECT cs.servicio_id,cs.cantidad,v.nombre,v.precio,v.activo FROM combo_servicios cs JOIN servicios v ON v.id=cs.servicio_id WHERE cs.combo_id=? ORDER BY cs.servicio_id",comboId);
   if(!servicios.isEmpty() && Store.one(c,"SELECT e.id FROM empleados e JOIN usuarios u ON u.id=e.usuario_id JOIN roles r ON r.id=u.rol_id WHERE e.id=? AND u.activo=1 AND r.nombre='BARBERO' FOR UPDATE",barbero)==null)throw new IllegalArgumentException("Seleccione un barbero activo.");
   if(Store.one(c,"SELECT id FROM clientes WHERE id=? AND activo=1 FOR UPDATE",cliente)==null)throw new IllegalArgumentException("Cliente no disponible.");
   var productos=Store.query(c,"SELECT producto_id,cantidad FROM combo_productos WHERE combo_id=? ORDER BY producto_id",comboId);
   record Lote(long id,int cantidad,BigDecimal precio){}
   List<Lote> lotes=new ArrayList<>();BigDecimal subtotal=BigDecimal.ZERO;
   for(var x:productos){long id=Store.id(x,"producto_id");int cantidad=(int)Store.id(x,"cantidad");var p=Store.one(c,"SELECT precio,activo FROM productos WHERE id=? FOR UPDATE",id);if(p==null||!Store.yes(p,"activo"))throw new IllegalArgumentException("Un producto del combo no está disponible.");
    BigDecimal valor=new BigDecimal(p.get("precio").toString());subtotal=subtotal.add(valor.multiply(BigDecimal.valueOf(cantidad)));int faltan=cantidad;
    for(var lote:Store.query(c,"SELECT id,cantidad FROM lotes WHERE producto_id=? AND vencimiento>=CURRENT_DATE AND cantidad>0 ORDER BY vencimiento,id FOR UPDATE",id)){int tomar=Math.min(faltan,(int)Store.id(lote,"cantidad"));if(tomar>0)lotes.add(new Lote(Store.id(lote,"id"),tomar,valor));faltan-=tomar;if(faltan==0)break;}
    if(faltan>0)throw new IllegalArgumentException("Existencias insuficientes para el combo.");
   }
   for(var x:servicios){if(!Store.yes(x,"activo"))throw new IllegalArgumentException("Un servicio del combo ya no está disponible.");subtotal=subtotal.add(new BigDecimal(x.get("precio").toString()).multiply(BigDecimal.valueOf(Store.id(x,"cantidad"))));}
   BigDecimal total=new BigDecimal(combo.get("precio").toString());if(subtotal.signum()<=0||total.compareTo(subtotal)>0)throw new IllegalStateException("Revise el precio y los componentes del combo.");
   if(metodo.equals("EFECTIVO") && recibido.compareTo(total)<0)throw new IllegalArgumentException("Efectivo recibido insuficiente.");
   BigDecimal pagado=metodo.equals("EFECTIVO")?recibido:total;
   long venta=Store.insert(c,"INSERT INTO ventas(numero,cliente_id,caja_id,usuario_id,subtotal,descuento,impuesto,total,metodo,recibido,cambio) VALUES (?,?,?,?,?,?,?,?,?,?,?)","CF-"+UUID.randomUUID(),cliente,Store.id(caja,"id"),s.id(),subtotal,subtotal.subtract(total),BigDecimal.ZERO,total,metodo,pagado,pagado.subtract(total));
   Store.insert(c,"INSERT INTO ventas_combos(venta_id,combo_id,nombre,precio) VALUES (?,?,?,?)",venta,comboId,Store.text(combo,"nombre"),total);
   for(var lote:lotes){Store.update(c,"UPDATE lotes SET cantidad=cantidad-? WHERE id=?",lote.cantidad(),lote.id());Store.insert(c,"INSERT INTO venta_detalles(venta_id,lote_id,cantidad,precio) VALUES (?,?,?,?)",venta,lote.id(),lote.cantidad(),lote.precio());}
   var config=servicios.isEmpty()?null:Store.one(c,"SELECT porcentaje FROM comision_por_barbero WHERE empleado_id=?",barbero);
   BigDecimal porcentaje=config==null?BigDecimal.ZERO:new BigDecimal(config.get("porcentaje").toString()),asignado=BigDecimal.ZERO;
   for(int i=0;i<servicios.size();i++) {var x=servicios.get(i);BigDecimal linea=new BigDecimal(x.get("precio").toString()).multiply(BigDecimal.valueOf(Store.id(x,"cantidad")));
    BigDecimal base=linea.multiply(total).divide(subtotal,2,RoundingMode.HALF_UP);
    if(productos.isEmpty()&&i==servicios.size()-1)base=total.subtract(asignado);
    if(base.compareTo(total.subtract(asignado))>0)base=total.subtract(asignado);
    asignado=asignado.add(base);BigDecimal comision=base.multiply(porcentaje).divide(new BigDecimal("100"),2,RoundingMode.HALF_UP);
    Store.insert(c,"INSERT INTO ventas_combo_servicios(venta_id,servicio_id,empleado_id,cantidad,precio_lista,base_cobrada,porcentaje,comision) VALUES (?,?,?,?,?,?,?,?)",venta,Store.id(x,"servicio_id"),barbero,Store.id(x,"cantidad"),x.get("precio"),base,porcentaje,comision);
   }
   Store.insert(c,"INSERT INTO movimientos_caja(caja_id,usuario_id,venta_id,importe,concepto,metodo) VALUES (?,?,?,?,?,?)",Store.id(caja,"id"),s.id(),venta,total,"VENTA_COMBO",metodo);
   var reglas=Store.one(c,"SELECT valor_compra FROM reglas_puntos WHERE id=1");if(reglas==null)throw new IllegalStateException("No hay reglas de puntos.");
   int puntos=total.divide(new BigDecimal(reglas.get("valor_compra").toString()),0,RoundingMode.DOWN).intValue();Store.insert(c,"INSERT INTO puntos(cliente_id,venta_id,valor,concepto) VALUES (?,?,?,?)",cliente,venta,puntos,"COMPRA");
   EnterpriseService.audit(c,s,"COMBO_VENDIDO",venta);return venta;
  });
 }
 private void accesoAtencion(Session s)throws Exception {
  s.require("ADMINISTRADOR","ENCARGADO","BARBERO");try(var c=Database.connection()) {var u=Store.one(c,"SELECT u.activo,r.nombre rol,COALESCE(e.id,0) empleado FROM usuarios u JOIN roles r ON r.id=u.rol_id LEFT JOIN empleados e ON e.usuario_id=u.id WHERE u.id=?",s.id());if(u==null||!Store.yes(u,"activo")||!s.rol().equals(Store.text(u,"rol"))||s.barbero()&&Store.id(u,"empleado")!=s.empleado())throw new SecurityException("La cuenta cambió. Vuelva a iniciar sesión.");}
 }
 public List<Map<String,Object>> atenciones(Session s)throws Exception {
  accesoAtencion(s);try(var c=Database.connection()){return Store.query(c,"SELECT x.id,e.nombre barbero,v.nombre servicio,x.cantidad,x.estado,x.inicio,x.fin FROM ventas_combo_servicios x JOIN empleados e ON e.id=x.empleado_id JOIN servicios v ON v.id=x.servicio_id JOIN ventas z ON z.id=x.venta_id WHERE z.estado='EMITIDA' AND (?=1 OR x.empleado_id=?) AND x.estado IN ('PENDIENTE','EN_CURSO') ORDER BY x.id",s.barbero()?0:1,s.empleado());}
 }
 public void atencion(Session s,long id,boolean iniciar)throws Exception {
  accesoAtencion(s);Store.tx(c->{var pre=Store.one(c,"SELECT empleado_id FROM ventas_combo_servicios WHERE id=?",id);if(pre==null)throw new IllegalArgumentException("Atención inexistente.");long empleado=Store.id(pre,"empleado_id");Store.one(c,"SELECT id FROM empleados WHERE id=? FOR UPDATE",empleado);
   var fila=Store.one(c,"SELECT x.*,v.estado venta_estado FROM ventas_combo_servicios x JOIN ventas v ON v.id=x.venta_id WHERE x.id=? FOR UPDATE",id);
   if(fila==null||!Store.text(fila,"venta_estado").equals("EMITIDA")||Store.id(fila,"empleado_id")!=empleado)throw new IllegalStateException("Atención no disponible.");
   if(s.barbero()&&s.empleado()!=empleado)throw new SecurityException("Solo puede atender sus propios servicios.");
   if(iniciar){if(!Store.text(fila,"estado").equals("PENDIENTE"))throw new IllegalStateException("El servicio no está pendiente.");
    if(Store.one(c,"SELECT id FROM citas WHERE empleado_id=? AND estado='PENDIENTE' AND inicio_servicio IS NOT NULL LIMIT 1",empleado)!=null || Store.one(c,"SELECT id FROM ventas_combo_servicios WHERE empleado_id=? AND estado='EN_CURSO' LIMIT 1",empleado)!=null)throw new IllegalStateException("El barbero ya tiene una atención en curso.");
    Store.update(c,"UPDATE ventas_combo_servicios SET estado='EN_CURSO',inicio=? WHERE id=?",LocalDateTime.now(),id);
   }else{if(!Store.text(fila,"estado").equals("EN_CURSO"))throw new IllegalStateException("Inicie el servicio antes de completarlo.");Store.update(c,"UPDATE ventas_combo_servicios SET estado='COMPLETADO',fin=? WHERE id=?",LocalDateTime.now(),id);}
   EnterpriseService.audit(c,s,iniciar?"COMBO_SERVICIO_INICIADO":"COMBO_SERVICIO_COMPLETADO",id);return null;
  });
 }
}
