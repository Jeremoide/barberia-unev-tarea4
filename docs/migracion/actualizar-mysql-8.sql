-- Migración aditiva 3.0: importar después del esquema base.
DELIMITER $$
DROP PROCEDURE IF EXISTS migrar_v3$$
CREATE PROCEDURE migrar_v3()
BEGIN
 IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_schema=DATABASE() AND table_name='clientes' AND column_name='activo') THEN
  ALTER TABLE clientes ADD COLUMN activo BOOLEAN NOT NULL DEFAULT TRUE;
 END IF;
 IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_schema=DATABASE() AND table_name='servicios' AND column_name='activo') THEN
  ALTER TABLE servicios ADD COLUMN activo BOOLEAN NOT NULL DEFAULT TRUE;
 END IF;
END$$
CALL migrar_v3()$$
DROP PROCEDURE migrar_v3$$
DELIMITER ;
INSERT IGNORE INTO categorias_servicio(nombre,descripcion) VALUES ('General','Servicios generales');
CREATE TABLE IF NOT EXISTS auditoria(id BIGINT AUTO_INCREMENT PRIMARY KEY,usuario_id BIGINT NOT NULL,accion VARCHAR(60) NOT NULL,referencia VARCHAR(150) NOT NULL,fecha DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,FOREIGN KEY(usuario_id) REFERENCES usuarios(id),INDEX ix_auditoria_fecha(fecha));
CREATE TABLE IF NOT EXISTS proveedores(id BIGINT AUTO_INCREMENT PRIMARY KEY,nombre VARCHAR(150) NOT NULL UNIQUE,telefono VARCHAR(30) NOT NULL,activo BOOLEAN NOT NULL DEFAULT TRUE);
CREATE TABLE IF NOT EXISTS productos(id BIGINT AUTO_INCREMENT PRIMARY KEY,codigo VARCHAR(40) NOT NULL UNIQUE,nombre VARCHAR(150) NOT NULL,categoria VARCHAR(80) NOT NULL,precio DECIMAL(12,2) NOT NULL CHECK(precio>0),minimo INT NOT NULL DEFAULT 3 CHECK(minimo>=0),activo BOOLEAN NOT NULL DEFAULT TRUE);
CREATE TABLE IF NOT EXISTS compras(id BIGINT AUTO_INCREMENT PRIMARY KEY,proveedor_id BIGINT NOT NULL,usuario_id BIGINT NOT NULL,fecha DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,total DECIMAL(12,2) NOT NULL CHECK(total>0),FOREIGN KEY(proveedor_id) REFERENCES proveedores(id),FOREIGN KEY(usuario_id) REFERENCES usuarios(id));
CREATE TABLE IF NOT EXISTS lotes(id BIGINT AUTO_INCREMENT PRIMARY KEY,producto_id BIGINT NOT NULL,compra_id BIGINT NOT NULL,codigo VARCHAR(60) NOT NULL,vencimiento DATE NOT NULL,costo DECIMAL(12,2) NOT NULL CHECK(costo>0),cantidad INT NOT NULL CHECK(cantidad>=0),FOREIGN KEY(producto_id) REFERENCES productos(id),FOREIGN KEY(compra_id) REFERENCES compras(id),INDEX ix_lote_fefo(producto_id,vencimiento));
CREATE TABLE IF NOT EXISTS cajas(id BIGINT AUTO_INCREMENT PRIMARY KEY,usuario_id BIGINT NOT NULL,apertura DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,cierre DATETIME NULL,fondo DECIMAL(12,2) NOT NULL CHECK(fondo>=0),esperado DECIMAL(12,2) NULL,contado DECIMAL(12,2) NULL,diferencia DECIMAL(12,2) NULL,FOREIGN KEY(usuario_id) REFERENCES usuarios(id),INDEX ix_caja_abierta(usuario_id,cierre));
CREATE TABLE IF NOT EXISTS ventas(id BIGINT AUTO_INCREMENT PRIMARY KEY,numero VARCHAR(50) NOT NULL UNIQUE,cliente_id BIGINT NOT NULL,caja_id BIGINT NOT NULL,usuario_id BIGINT NOT NULL,fecha DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,subtotal DECIMAL(12,2) NOT NULL,descuento DECIMAL(12,2) NOT NULL,impuesto DECIMAL(12,2) NOT NULL,total DECIMAL(12,2) NOT NULL,metodo VARCHAR(20) NOT NULL CHECK(metodo IN ('EFECTIVO','TARJETA','TRANSFERENCIA')),recibido DECIMAL(12,2) NOT NULL,cambio DECIMAL(12,2) NOT NULL,estado VARCHAR(20) NOT NULL DEFAULT 'EMITIDA' CHECK(estado IN ('EMITIDA','ANULADA')),motivo VARCHAR(255) NULL,FOREIGN KEY(cliente_id) REFERENCES clientes(id),FOREIGN KEY(caja_id) REFERENCES cajas(id),FOREIGN KEY(usuario_id) REFERENCES usuarios(id),INDEX ix_venta_fecha(fecha));
CREATE TABLE IF NOT EXISTS venta_detalles(id BIGINT AUTO_INCREMENT PRIMARY KEY,venta_id BIGINT NOT NULL,lote_id BIGINT NOT NULL,cantidad INT NOT NULL CHECK(cantidad>0),precio DECIMAL(12,2) NOT NULL CHECK(precio>0),FOREIGN KEY(venta_id) REFERENCES ventas(id),FOREIGN KEY(lote_id) REFERENCES lotes(id));
CREATE TABLE IF NOT EXISTS movimientos_caja(id BIGINT AUTO_INCREMENT PRIMARY KEY,caja_id BIGINT NOT NULL,usuario_id BIGINT NOT NULL,venta_id BIGINT NULL,cita_id BIGINT NULL,importe DECIMAL(12,2) NOT NULL,concepto VARCHAR(150) NOT NULL,metodo VARCHAR(20) NOT NULL,fecha DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,FOREIGN KEY(caja_id) REFERENCES cajas(id),FOREIGN KEY(usuario_id) REFERENCES usuarios(id),FOREIGN KEY(venta_id) REFERENCES ventas(id),FOREIGN KEY(cita_id) REFERENCES citas(id));
CREATE TABLE IF NOT EXISTS puntos(id BIGINT AUTO_INCREMENT PRIMARY KEY,cliente_id BIGINT NOT NULL,venta_id BIGINT NULL,cita_id BIGINT NULL,valor INT NOT NULL,concepto VARCHAR(150) NOT NULL,fecha DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,UNIQUE KEY ux_puntos_venta(venta_id,concepto),UNIQUE KEY ux_puntos_cita(cita_id,concepto),FOREIGN KEY(cliente_id) REFERENCES clientes(id),FOREIGN KEY(venta_id) REFERENCES ventas(id),FOREIGN KEY(cita_id) REFERENCES citas(id));
CREATE TABLE IF NOT EXISTS recordatorios(id BIGINT AUTO_INCREMENT PRIMARY KEY,cliente_id BIGINT NOT NULL,usuario_id BIGINT NOT NULL,titulo VARCHAR(150) NOT NULL,categoria VARCHAR(40) NOT NULL,prioridad VARCHAR(15) NOT NULL CHECK(prioridad IN ('ALTA','MEDIA','BAJA')),fecha DATETIME NOT NULL,repetir_dias INT NOT NULL DEFAULT 0 CHECK(repetir_dias BETWEEN 0 AND 365),estado VARCHAR(20) NOT NULL DEFAULT 'PENDIENTE' CHECK(estado IN ('PENDIENTE','COMPLETADA','POSPUESTA')),FOREIGN KEY(cliente_id) REFERENCES clientes(id),FOREIGN KEY(usuario_id) REFERENCES usuarios(id),INDEX ix_recordatorio_fecha(fecha,estado));
CREATE TABLE IF NOT EXISTS reglas_puntos(id INT PRIMARY KEY,valor_compra DECIMAL(12,2) NOT NULL,umbral INT NOT NULL,bono DECIMAL(12,2) NOT NULL);
INSERT IGNORE INTO reglas_puntos VALUES(1,100,100,100);

-- Agrega el rol sin cambiar cuentas existentes ni reasignar identificadores.
INSERT INTO roles(id,nombre) SELECT COALESCE(MAX(id),0)+1,'ENCARGADO' FROM roles HAVING NOT EXISTS (SELECT 1 FROM roles WHERE nombre='ENCARGADO');

-- Registro aditivo de inicio/fin y cola de atención sin cita previa.
DELIMITER $$
DROP PROCEDURE IF EXISTS migrar_turnos$$
CREATE PROCEDURE migrar_turnos()
BEGIN
 IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_schema=DATABASE() AND table_name='citas' AND column_name='inicio_servicio') THEN
  ALTER TABLE citas ADD COLUMN inicio_servicio DATETIME NULL;
 END IF;
 IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_schema=DATABASE() AND table_name='citas' AND column_name='fin_servicio') THEN
  ALTER TABLE citas ADD COLUMN fin_servicio DATETIME NULL;
 END IF;
END$$
CALL migrar_turnos()$$
DROP PROCEDURE migrar_turnos$$
DELIMITER ;
CREATE TABLE IF NOT EXISTS turnos (
 id BIGINT AUTO_INCREMENT PRIMARY KEY,
 cliente_id BIGINT NOT NULL,
 empleado_id BIGINT NOT NULL,
 servicio_id BIGINT NOT NULL,
 creado DATETIME NOT NULL,
 estado VARCHAR(20) NOT NULL DEFAULT 'EN_ESPERA' CHECK(estado IN ('EN_ESPERA','EN_CURSO','COMPLETADO','CANCELADO')),
 cita_id BIGINT NULL UNIQUE,
 FOREIGN KEY(cliente_id) REFERENCES clientes(id),
 FOREIGN KEY(empleado_id) REFERENCES empleados(id),
 FOREIGN KEY(servicio_id) REFERENCES servicios(id),
 FOREIGN KEY(cita_id) REFERENCES citas(id),
 INDEX ix_turnos_cola(empleado_id,estado,creado,id)
) ENGINE=InnoDB;

-- Las comisiones se generan al cobrar; el porcentaje aplicado queda congelado.
CREATE TABLE IF NOT EXISTS comision_por_barbero (
 empleado_id BIGINT PRIMARY KEY,
 porcentaje DECIMAL(5,2) NOT NULL CHECK(porcentaje>=0 AND porcentaje<=100),
 actualizado DATETIME NOT NULL,
 usuario_id BIGINT NOT NULL,
 FOREIGN KEY(empleado_id) REFERENCES empleados(id),
 FOREIGN KEY(usuario_id) REFERENCES usuarios(id)
) ENGINE=InnoDB;
CREATE TABLE IF NOT EXISTS comisiones (
 id BIGINT AUTO_INCREMENT PRIMARY KEY,
 pago_id BIGINT NOT NULL UNIQUE,
 empleado_id BIGINT NOT NULL,
 base DECIMAL(12,2) NOT NULL CHECK(base>=0),
 porcentaje DECIMAL(5,2) NOT NULL CHECK(porcentaje>=0 AND porcentaje<=100),
 importe DECIMAL(12,2) NOT NULL CHECK(importe>=0),
 fecha DATETIME NOT NULL,
 FOREIGN KEY(pago_id) REFERENCES pagos(id),
 FOREIGN KEY(empleado_id) REFERENCES empleados(id),
 INDEX ix_comision_empleado_fecha(empleado_id,fecha)
) ENGINE=InnoDB;

CREATE TABLE IF NOT EXISTS solicitudes_descuento (
 id BIGINT AUTO_INCREMENT PRIMARY KEY,
 solicitante_id BIGINT NOT NULL,
 cliente_id BIGINT NOT NULL,
 monto DECIMAL(12,2) NOT NULL CHECK(monto>0),
 subtotal DECIMAL(12,2) NOT NULL CHECK(subtotal>0),
 huella CHAR(64) NOT NULL,
 detalle TEXT NOT NULL,
 estado VARCHAR(16) NOT NULL DEFAULT 'PENDIENTE' CHECK(estado IN ('PENDIENTE','APROBADA','RECHAZADA','CONSUMIDA')),
 creado DATETIME NOT NULL,
 expira DATETIME NOT NULL,
 aprobador_id BIGINT NULL,
 resuelto DATETIME NULL,
 venta_id BIGINT NULL UNIQUE,
 FOREIGN KEY(solicitante_id) REFERENCES usuarios(id),
 FOREIGN KEY(cliente_id) REFERENCES clientes(id),
 FOREIGN KEY(aprobador_id) REFERENCES usuarios(id),
 FOREIGN KEY(venta_id) REFERENCES ventas(id),
 INDEX ix_descuentos_estado(estado,creado)
) ENGINE=InnoDB;

CREATE TABLE IF NOT EXISTS combos (
 id BIGINT AUTO_INCREMENT PRIMARY KEY,
 nombre VARCHAR(120) NOT NULL UNIQUE,
 precio DECIMAL(12,2) NOT NULL CHECK(precio>0),
 activo BOOLEAN NOT NULL DEFAULT TRUE
) ENGINE=InnoDB;
CREATE TABLE IF NOT EXISTS combo_productos (
 combo_id BIGINT NOT NULL, producto_id BIGINT NOT NULL,
 cantidad INT NOT NULL CHECK(cantidad BETWEEN 1 AND 100),
 PRIMARY KEY(combo_id,producto_id),
 FOREIGN KEY(combo_id) REFERENCES combos(id), FOREIGN KEY(producto_id) REFERENCES productos(id)
) ENGINE=InnoDB;
CREATE TABLE IF NOT EXISTS combo_servicios (
 combo_id BIGINT NOT NULL, servicio_id BIGINT NOT NULL,
 cantidad INT NOT NULL CHECK(cantidad BETWEEN 1 AND 100),
 PRIMARY KEY(combo_id,servicio_id),
 FOREIGN KEY(combo_id) REFERENCES combos(id), FOREIGN KEY(servicio_id) REFERENCES servicios(id)
) ENGINE=InnoDB;
CREATE TABLE IF NOT EXISTS ventas_combos (
 venta_id BIGINT PRIMARY KEY, combo_id BIGINT NOT NULL,
 nombre VARCHAR(120) NOT NULL, precio DECIMAL(12,2) NOT NULL,
 FOREIGN KEY(venta_id) REFERENCES ventas(id), FOREIGN KEY(combo_id) REFERENCES combos(id)
) ENGINE=InnoDB;
CREATE TABLE IF NOT EXISTS ventas_combo_servicios (
 id BIGINT AUTO_INCREMENT PRIMARY KEY, venta_id BIGINT NOT NULL, servicio_id BIGINT NOT NULL,
 empleado_id BIGINT NOT NULL, cantidad INT NOT NULL CHECK(cantidad>0),
 precio_lista DECIMAL(12,2) NOT NULL, base_cobrada DECIMAL(12,2) NOT NULL,
 porcentaje DECIMAL(5,2) NOT NULL, comision DECIMAL(12,2) NOT NULL,
 estado VARCHAR(16) NOT NULL DEFAULT 'PENDIENTE' CHECK(estado IN ('PENDIENTE','EN_CURSO','COMPLETADO','CANCELADO')),
 inicio DATETIME NULL, fin DATETIME NULL,
 FOREIGN KEY(venta_id) REFERENCES ventas(id), FOREIGN KEY(servicio_id) REFERENCES servicios(id),
 FOREIGN KEY(empleado_id) REFERENCES empleados(id),
 UNIQUE KEY ux_venta_servicio(venta_id,servicio_id), INDEX ix_combo_servicio_empleado(empleado_id,estado)
) ENGINE=InnoDB;
