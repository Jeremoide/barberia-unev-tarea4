# FadeFlow

Aplicación de escritorio JavaFX para gestión de barbería. Permite administrar citas, clientes, servicios, inventario, ventas, caja y reportes según los permisos de cada cuenta.

## Inicio en este equipo

Requiere Java 21 o posterior y Python 3. La instalación configurada usa por defecto la base remota de MyASP.NET:

```bash
python3 scripts/abrir.py --check
python3 scripts/abrir.py
```

El archivo privado `config.remoto.properties` y su almacén de confianza deben existir en este equipo. Si falla Internet o MyASP, el inicio muestra el error de conexión; no cambia de base automáticamente. Para recuperación local explícita use `python3 scripts/abrir.py --local`. El contenedor local se prepara con `python3 scripts/preparar-sistema.py --engine podman`.

El inicio con `scripts/ejecutar.sh` también usa el perfil remoto por defecto; admite una ruta de configuración como primer argumento. Los cambios de datos se guardan en la base seleccionada. Una mejora del código requiere distribuir el nuevo JAR a cada equipo; los cambios del esquema se migran en MyASP con respaldo previo.

En una instalación completamente nueva, sin usuarios, cree el primer administrador desde una terminal interactiva con `python3 scripts/crear-administrador.py`. Esta operación se rechaza cuando ya existe alguna cuenta. El administrador puede crear las demás cuentas desde el sistema.

## Respaldo local

```bash
python3 scripts/respaldo.py crear backups/fadeflow.sql --engine podman
```

El respaldo contiene información privada. Manténgalo fuera de Git y conserve también, de forma protegida, la clave de cifrado configurada para poder recuperar los segundos factores. Una restauración reemplaza datos: ensáyela primero en una instalación separada.

## Conexión remota

`config.example.properties` describe las opciones de conexión. MySQL remoto usa verificación de identidad TLS. La alternativa `VERIFY_CA` requiere una CA confirmada por el proveedor, un almacén privado dedicado y activación explícita; valida la cadena, pero no el nombre del servidor. La CA de MyASP.NET fue confirmada y la base remota migrada. Este equipo usa un perfil privado con `VERIFY_CA`; la conexión valida la CA, aunque el proveedor no presenta un certificado apto para verificar el nombre del servidor.

## Pruebas

```bash
mvn -B test -Dtest=BusinessRulesTest,SecurityTest,EnterpriseRulesTest,ConfiguracionTlsTest
```

Las pruebas de integración y de interfaz requieren una base aislada con los datos de `src/test/resources/fixtures/`; nunca las ejecute contra la base de uso. Los datos de prueba no se empaquetan ni se importan al preparar FadeFlow.

## Agentes y controles de regresión

Las reglas comunes están en `AGENTS.md` y los perfiles seleccionables por herramientas compatibles están en `.github/agents/`. Los perfiles no ejecutan tareas por sí solos. Las pruebas que escriben datos exigen una base local de ensayo cuyo nombre incluya `test`, `prueba`, `pruebas` o `ci`; una base de uso o remota queda bloqueada.

Después de crear un paquete con `python3 scripts/empaquetar-devops.py --platform linux`, `python3 scripts/sftp-preview.py --solo-local` muestra sus huellas sin conexión. Para consultar un directorio SFTP de prácticas se indican `--host`, `--usuario`, `--ruta` y `--known-hosts` verificado previamente; opcionalmente, `--puerto` y `--identidad`. Esta herramienta solo lista el destino: no transfiere ni elimina archivos. La identidad SSH se confirma por un canal independiente; no se guardan claves privadas en el repositorio.
