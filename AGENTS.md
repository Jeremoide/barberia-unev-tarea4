# FadeFlow: instrucciones del proyecto

- Continúa desde la versión y los cambios más recientes; inspecciona `git status` y conserva los archivos existentes del usuario.
- FadeFlow es Java 25/JavaFX con Maven y MySQL o MariaDB. La interfaz es de escritorio; las pruebas de navegador no sustituyen las pruebas de JavaFX.
- Antes de modificar una función, revisa sus permisos, persistencia y funciones relacionadas. Mantén el comportamiento anterior y añade pruebas de regresión para riesgos reales.
- Prueba operaciones que escriben datos únicamente en bases aisladas con datos sintéticos. No utilices `fadeflow-local` ni una base remota para pruebas de integración o interfaz.
- No incluyas contraseñas, tokens, claves, datos personales, respaldos, configuración privada ni secretos 2FA en commits, evidencias o mensajes. No reinicies el segundo factor de cuentas reales durante pruebas.
- Verifica migraciones en una copia aislada; preserva los datos existentes y prepara un respaldo comprobable antes de cambios persistentes. No reduzcas la validación TLS sin una decisión explícita y documentada.
- Ejecuta las pruebas pertinentes e informa qué pasó, falló o no se ejecutó. Para un cambio en ventas o combos considera caja, inventario, comisiones, autorizaciones, anulaciones y datos históricos.
- El despliegue requiere verificar destino, identidad, permisos, artefacto, respaldo y recuperación. La vista previa no publica. No sobreescribas configuraciones ni datos persistentes ni elimines archivos remotos por defecto.
- Los perfiles de `.github/agents/` son instrucciones para herramientas compatibles; no ejecutan tareas por sí solos y no sustituyen la revisión humana.
