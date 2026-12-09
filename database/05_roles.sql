-- Agrega el rol sin cambiar cuentas existentes ni reasignar identificadores.
INSERT INTO roles(id,nombre) SELECT COALESCE(MAX(id),0)+1,'ENCARGADO' FROM roles HAVING NOT EXISTS (SELECT 1 FROM roles WHERE nombre='ENCARGADO');
