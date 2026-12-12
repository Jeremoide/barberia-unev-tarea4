# Acceso del personal en navegador

Portal web de FadeFlow. Usa la misma base MySQL, cuentas, roles,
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
  MyASP confirmó que el pool `chamo07-001` tiene acceso a una carpeta bajo `www`
  que esté fuera de la raíz del sitio y no se sirva directamente por HTTP. Ya se
  creó `/fadeflow-private/data-protection-keys` y se cargó la CA del servidor en
  `/fadeflow-private/ca.pem`; la ruta local del administrador de archivos `/`
  corresponde a la carpeta superior de `site1`.
- MyASP configura variables de entorno a nivel del pool. Todos los sitios del
  mismo pool pueden leerlas. Ya se configuraron `FADEFLOW_DATA_PROTECTION_PATH`
  y `FADEFLOW_ALLOW_VERIFY_CA=true` en `chamo07-001`. También se guardaron
  `FADEFLOW_DB_CONNECTION` y `FADEFLOW_VAULT_KEY`; MyASP muestra sus valores
  ocultos. Las variables del pool son compartidas por los sitios asignados a él.

La conexión remota exige `SslMode=VerifyFull`. Si el proveedor solo presenta el
certificado compartido sin nombre de host, se permite `SslMode=VerifyCA` únicamente
con `SslCa` apuntando al archivo CA privado y `FADEFLOW_ALLOW_VERIFY_CA=true`.
La CA debe haberse verificado con el proveedor. Los modos sin validación TLS solo
se aceptan en `Development` y contra `localhost` o `127.0.0.1`.
El portal elimina de `FADEFLOW_DB_CONNECTION` las opciones JDBC `socketTimeout` y
`connectionTimeZone`, que MySqlConnector no admite; los demás parámetros, incluida
la validación TLS y el timeout de conexión, se conservan.

## Estado y despliegue

El portal está publicado bajo `/personal/` en el URL temporal de MyASP:
`https://chamo07-001-site1.jtempurl.com/personal/`. El 11 de diciembre de 2026
se confirmó el acceso de Administrador con contraseña y segundo factor. La
interfaz de inicio se actualizó para presentar accesos directos por tarjetas y
se volvió a publicar en MyASP el 11 de diciembre de 2026. Se verificaron las
rutas de inicio, reservas, manifiesto e icono con respuesta HTTP 200. La
validación en vivo de los otros tres roles y de sus operaciones todavía está
pendiente.

El sitio raíz del URL temporal continúa mostrando la página predeterminada de
MyASP. El recorrido ficticio está publicado separadamente en
`https://chamo07-001-site1.jtempurl.com/invitado/`; su archivo remoto se comparó
con el archivo fuente y coincide. La carpeta `/personal/` y la carpeta `/invitado/`
son aplicaciones/rutas distintas dentro de `site1`.

### Reservas públicas de clientes

El formulario público está disponible en
`https://chamo07-001-site1.jtempurl.com/personal/reservar`. Permite elegir
servicio, barbero activo y una fecha dentro de los
próximos siete días. El servidor valida la jornada, el precio/duración vigentes,
los cruces de agenda y del cliente, además de validar los datos antes de guardar.
Al completar el envío, la cita queda confirmada automáticamente y el cliente ve
el barbero, servicio, fecha y hora elegidos. Aparece como «CONFIRMADA» en las
agendas de Recepción y del barbero asignado, sin paso de aprobación. Internamente
se mantiene el estado operativo de cita pendiente de atención para que el barbero
pueda iniciarla y completarla. El formulario aplica protección antifalsificación,
un campo señuelo y límite de envíos por dirección IP.

El 11 de diciembre de 2026 se aplicó `database/10_reservas_publicas.sql` en MyASP
después de probarlo en bases aisladas. El POST de punta a punta se ensayó con
datos ficticios: repetir la misma referencia creó una sola cita. En MyASP se
verificó por lectura que existe la tabla y que el formulario público sirve; no se
insertó ninguna cita de prueba en la base real. La nueva confirmación registra
los detalles en pantalla y en las agendas al guardar. No se envían correos ni
SMS porque FadeFlow todavía no tiene un servicio de notificaciones configurado.
La validación de escritura y de reintentos se ejecutó en el portal local
conectado a una base aislada.

La carpeta privada, la CA y las variables del proceso están configuradas. Las
variables de MyASP se definen a nivel del pool y pueden ser leídas por todos los
sitios asignados al mismo pool; el proveedor no confirmó aislamiento exclusivo
para `/personal`.

El portal implementa inicio de sesión, verificación TOTP, sesiones protegidas,
control de acceso por rol, agenda, clientes, citas, atención, caja propia,
ventas, venta de combos, inventario y usuarios con límites por rol. Inventario
permite registrar productos (solo Administrador), proveedores, compras por lote
y ajustes de existencias para Administrador y Encargado. Los movimientos de stock
registran usuario, motivo, cantidades antes/después y fecha.

La opción «Roles y permisos» del menú muestra los cuatro niveles y sus límites.
Usuarios indica si cada cuenta Barbero está vinculada al módulo de personal y si
su segundo factor está listo. Cuando se cambia el nombre de un usuario Barbero,
el perfil de empleado asociado también se actualiza. El Encargado solo puede
crear o modificar cuentas Recepcionista y Barbero; la asignación de Encargado
queda reservada al Administrador.

Configuración permite al Administrador definir el porcentaje de comisión de
cada barbero activo. El porcentaje nuevo se aplica a cobros futuros; las
comisiones de pagos anteriores conservan el valor calculado originalmente.

La migración `database/11_inventario_auditoria.sql` agrega la tabla de movimientos
y debe aplicarse antes de habilitar inventario en una base que aún no la tenga.
La caja web opera con la caja del usuario activo; la gestión de cajas de otros
usuarios, los turnos por orden de llegada, las aprobaciones de descuentos y la
consulta completa de auditoría siguen disponibles en la aplicación de escritorio.
Finalizar una atención en la web no registra su pago. Las cuentas nuevas deben
inscribir su segundo factor desde la aplicación de escritorio.

### Respuesta de despliegue de MyASP

En el ticket 3759283, Soporte confirmó que el plan no ofrece SFTP y recomendó
Web Deploy para publicar ASP.NET Core. Como alternativas mencionó FTP o FTPS
explícito si está disponible. También recomendó crear un respaldo antes de
publicar o contratar su servicio de copias. La respuesta no confirmó el destino
exacto de Web Deploy para la subaplicación `/personal` ni describió un proceso
de reversión; antes de publicar se debe verificar que el perfil apunte a esa
carpeta y guardar una copia recuperable del contenido actual.

## Instalación en Android

El portal es una PWA instalable desde HTTPS, no un APK ni una app de Play Store.
El enlace publicado de instalación es
`https://chamo07-001-site1.jtempurl.com/personal/instalar.html`; también aparece en la pantalla de inicio
de sesión. Chrome Android puede instalarla desde el botón si ofrece el evento de
instalación, o desde el menú ⋮ → Instalar aplicación / Añadir a pantalla principal.
El acceso inicia en `/personal/entrar` y requiere conexión, contraseña y TOTP.
El service worker solo guarda la pantalla genérica sin conexión, el manifiesto y
los iconos. Las páginas de sesión y operación usan `Cache-Control: no-store` y no
se guardan datos de clientes ni transacciones para uso offline. El icono Android
es propio de FadeFlow.

La ruta PWA, el manifiesto y el icono responden correctamente desde MyASP. Falta
confirmar la instalación y el acceso en un dispositivo Android real; no se pudo
simular esa instalación en este equipo porque no hay dispositivo ni emulador
Android conectado.

El sitio usa hosting ASP.NET Core `OutOfProcess`, que MyASP confirmó compatible
con aplicaciones de la carpeta del sitio. Los usuarios que aún no tengan segundo
factor deben inscribirlo desde FadeFlow de escritorio; la sesión web comprobada
corresponde solo al Administrador.
