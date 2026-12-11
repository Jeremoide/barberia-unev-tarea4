[[31mERROR[0m] - (starship::print): Under a 'dumb' terminal (TERM=dumb).
# Acceso del personal en navegador

Portal web en desarrollo de FadeFlow. Usa la misma base MySQL, cuentas, roles,
contraseñas BCrypt y secretos TOTP del programa Java. Tras iniciar sesión, muestra
la agenda de los próximos siete días: Administrador, Encargado y Recepcionista ven
la agenda general; Barbero solo ve las citas asignadas a su registro de empleado.
Administrador, Encargado y Recepcionista pueden buscar, añadir y editar clientes
activos, registrar citas, y editar o cancelar citas pendientes que aún no hayan
iniciado. Tras completar una cita, Administración, Encargado y Recepción pueden
cobrarla en efectivo si tienen una caja abierta. El portal permite abrir y cerrar
la caja del usuario, registrar fondo inicial y arqueo de efectivo contado.
El cobro genera pago, factura, movimiento de caja, puntos y comisión con el
porcentaje individual del barbero; la cita queda marcada y no se cobra dos veces.
Las citas validan horarios y cruces de cliente o barbero antes de guardar. El Barbero puede iniciar y finalizar solo las atenciones de su agenda;
los demás roles también pueden hacerlo según la aplicación de escritorio. Los
cambios de clientes, citas y atención dejan registro en `auditoria`.

## Requisitos de ejecución

- .NET 10 y MySQL con el esquema actual de FadeFlow.
- Usuarios activos con segundo factor habilitado desde la aplicación de escritorio.
- Variables privadas del proceso, nunca publicadas en el repositorio:
  `FADEFLOW_DB_CONNECTION`, `FADEFLOW_VAULT_KEY` y, en producción,
  `FADEFLOW_DATA_PROTECTION_PATH`.
- La clave `FADEFLOW_VAULT_KEY` debe ser la misma clave Base64 de 32 bytes del
  archivo local `security.key`; no es la contraseña de MySQL ni la del panel.
  Debe configurarse en el servidor fuera de la carpeta pública.
- El archivo de claves de sesión (`FADEFLOW_DATA_PROTECTION_PATH`) debe estar
  fuera de `wwwroot`, ser accesible solo al proceso y conservarse entre reinicios.

La conexión remota exige `SslMode=VerifyFull`. Si el proveedor solo presenta el
certificado compartido sin nombre de host, se permite `SslMode=VerifyCA` únicamente
con `SslCa` apuntando al archivo CA privado y `FADEFLOW_ALLOW_VERIFY_CA=true`.
La CA debe haberse verificado con el proveedor. Los modos sin validación TLS solo
se aceptan en `Development` y contra `localhost` o `127.0.0.1`.

## Estado y despliegue

### Reservas públicas de clientes

El formulario público del portal estará en `/personal/reservar` al alojarlo bajo
`/personal/`. Permite elegir servicio, barbero activo y una fecha dentro de los
próximos siete días. El servidor valida la jornada, el precio/duración vigentes,
los cruces de agenda y del cliente, además de validar los datos antes de guardar.
La cita aparece como pendiente en la agenda de Recepción y del barbero asignado,
marcada como «Solicitud web». El formulario aplica protección antifalsificación,
un campo señuelo y límite de envíos por dirección IP.

Antes de publicar esta función, aplicar `database/10_reservas_publicas.sql` en
una copia aislada y verificarla con datos sintéticos. La tabla registra el origen
de cada cita web y permite que reintentar el envío no duplique la cita. La
confirmación se muestra en pantalla; no se envían correos ni SMS porque FadeFlow
todavía no tiene un servicio de notificaciones configurado. El portal y esta
función aún no se han publicado en MyASP; falta la confirmación de soporte sobre
la configuración segura de la aplicación.

Esta etapa implementa inicio de sesión, verificación TOTP, sesiones protegidas,
control de acceso por rol, consulta de agenda, clientes, creación y edición de
citas pendientes, cancelación antes de iniciar, e inicio/finalización de
atenciones y cobro de citas completadas con caja previamente abierta. Gestionar
caja de otros usuarios, inventario y edición del catálogo de combos aún requieren la aplicación de
escritorio. El portal permite vender combos y la administración de usuarios está
disponible para Administrador y Encargado, con límites de rol. Finalizar una atención en la web no registra
un pago.
La aplicación de escritorio sigue siendo necesaria para esas operaciones y para
inscribir el segundo factor de cuentas nuevas.

## Instalación en Android

El portal es una PWA instalable desde HTTPS, no un APK ni una app de Play Store.
Tras publicar `/personal/`, el enlace de instalación será
`https://<sitio>/personal/instalar.html`; también aparece en la pantalla de inicio
de sesión. Chrome Android puede instalarla desde el botón si ofrece el evento de
instalación, o desde el menú ⋮ → Instalar aplicación / Añadir a pantalla principal.
El acceso inicia en `/personal/entrar` y requiere conexión, contraseña y TOTP.
El service worker solo guarda la pantalla genérica sin conexión, el manifiesto y
los iconos. Las páginas de sesión y operación usan `Cache-Control: no-store` y no
se guardan datos de clientes ni transacciones para uso offline. El icono Android
es propio de FadeFlow.

El plan MyASP actual admite un sitio y ya lo ocupa la vista de invitados. El
panel ofrece una aplicación ASP.NET en una carpeta del mismo sitio; la ruta
prevista es `/personal/`. La web respeta `PathBase` de IIS y usa enlaces relativos
para no enviar al personal a la raíz de invitados. En desarrollo se puede simular
con `FADEFLOW_PATH_BASE=/personal`.

Preparar esa carpeta como aplicación ASP.NET Core, las variables privadas, el
archivo CA, protección de sesiones y un respaldo antes de publicar. El proyecto
genera `web.config` con hosting `OutOfProcess`, compatible con varias aplicaciones
en el mismo sitio. El artefacto se genera con `dotnet publish` para el runtime
que admita el sitio; no se sube `bin/`, `obj/`, archivos de configuración privados
ni claves. Verificar después de publicar HTTPS, inicio de sesión, TOTP, agenda
según cada rol y cierre de sesión.

En la comprobación de solo lectura del 10 de diciembre de 2026, la base remota
tenía usuarios activos pero cero inscripciones 2FA habilitadas. Antes de poner el
portal en uso, cada cuenta debe inscribir el segundo factor desde FadeFlow de
escritorio. No se modificaron las cuentas remotas durante esta comprobación.
