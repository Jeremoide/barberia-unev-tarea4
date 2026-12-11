# Acceso del personal en navegador

Primera etapa del portal web de FadeFlow. Usa la misma base MySQL, cuentas, roles,
contraseñas BCrypt y secretos TOTP del programa Java. Tras iniciar sesión, muestra
la agenda de los próximos siete días: Administrador, Encargado y Recepcionista ven
la agenda general; Barbero solo ve las citas asignadas a su registro de empleado.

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

Esta etapa implementa inicio de sesión, verificación TOTP, sesiones protegidas,
control de acceso por rol y consulta de agenda. Los formularios de gestión de
citas, clientes, caja, inventario, reportes y usuarios aún no están en la web.
La aplicación de escritorio sigue siendo necesaria para esas operaciones y para
inscribir el segundo factor.

Para MyASP se debe usar un sitio ASP.NET Core separado del sitio estático de
invitados. Preparar el sitio, las variables privadas, el archivo CA y un respaldo
antes de publicar. El artefacto se genera con `dotnet publish` para el runtime
que admita el sitio; no se sube `bin/`, `obj/`, archivos de configuración privados
ni claves. Verificar después de publicar HTTPS, inicio de sesión, TOTP, agenda
según cada rol y cierre de sesión.
