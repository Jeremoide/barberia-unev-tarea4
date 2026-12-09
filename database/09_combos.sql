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
