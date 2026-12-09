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
