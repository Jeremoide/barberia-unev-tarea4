-- Seguimiento aditivo de entradas y ajustes manuales de existencias.
CREATE TABLE IF NOT EXISTS movimientos_inventario (
 id BIGINT AUTO_INCREMENT PRIMARY KEY,
 lote_id BIGINT NOT NULL,
 usuario_id BIGINT NOT NULL,
 tipo VARCHAR(24) NOT NULL CHECK (tipo IN ('ENTRADA_COMPRA','AJUSTE_ENTRADA','AJUSTE_SALIDA')),
 cantidad_anterior INT NOT NULL CHECK (cantidad_anterior >= 0),
 cantidad_nueva INT NOT NULL CHECK (cantidad_nueva >= 0),
 cantidad INT NOT NULL CHECK (cantidad > 0),
 motivo VARCHAR(240) NOT NULL,
 fecha DATETIME NOT NULL,
 FOREIGN KEY (lote_id) REFERENCES lotes(id),
 FOREIGN KEY (usuario_id) REFERENCES usuarios(id),
 INDEX ix_movimiento_inventario_fecha(fecha),
 INDEX ix_movimiento_inventario_lote(lote_id,fecha)
) ENGINE=InnoDB;
