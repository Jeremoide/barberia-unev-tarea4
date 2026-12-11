[[31mERROR[0m] - (starship::print): Under a 'dumb' terminal (TERM=dumb).
-- Registro de origen para las citas solicitadas desde el formulario público.
-- Aplicar después del esquema FadeFlow 3.0 en una copia aislada y respaldada.
CREATE TABLE IF NOT EXISTS reservas_publicas (
 id BIGINT AUTO_INCREMENT PRIMARY KEY,
 referencia CHAR(36) NOT NULL UNIQUE,
 cita_id BIGINT NOT NULL UNIQUE,
 creada DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
 FOREIGN KEY (cita_id) REFERENCES citas(id),
 INDEX ix_reservas_publicas_creada (creada)
) ENGINE=InnoDB;
