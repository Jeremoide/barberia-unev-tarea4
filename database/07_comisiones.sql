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
