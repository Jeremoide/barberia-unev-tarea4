#!/usr/bin/env python3
"""Abre la distribución desde su propia carpeta sin rutas del autor."""
import argparse, shutil, subprocess, tempfile, zipfile
from pathlib import Path
root=Path(__file__).resolve().parents[1]
p=argparse.ArgumentParser();p.add_argument('--check',action='store_true');p.add_argument('--local',action='store_true',help='usar la base local de recuperación');a=p.parse_args()
if not shutil.which('java'):raise SystemExit('Instale Java 21 o superior y compruebe java -version.')
config=root/('config.local.properties' if a.local else 'config.remoto.properties')
if not config.exists():raise SystemExit('Falta '+config.name+'. Configure el perfil remoto privado o use --local para recuperación.')
jar=root/'fadeflow.jar'
if not jar.exists():jar=root/'target/barberia-v3-3.0.1.jar'
if not jar.exists():raise SystemExit('Falta el JAR: descargue el ZIP de Releases o ejecute mvn package.')
cmd=['java','-Duser.timezone=America/Santo_Domingo','-Dbarberia.config='+str(config)]
# Cada proceso ejecuta una copia propia: una compilación posterior no altera su JAR abierto.
with tempfile.TemporaryDirectory(prefix='fadeflow-ejecucion-') as tmp:
    jar_ejecucion=Path(tmp)/'fadeflow.jar'
    antes=jar.stat()
    shutil.copy2(jar,jar_ejecucion)
    despues=jar.stat()
    if (antes.st_size,antes.st_mtime_ns)!=(despues.st_size,despues.st_mtime_ns):
        raise SystemExit('La aplicación se está actualizando. Espere a que termine e inténtelo de nuevo.')
    try:
        with zipfile.ZipFile(jar_ejecucion) as archivo:
            if archivo.testzip() is not None: raise zipfile.BadZipFile('Archivo incompleto')
    except zipfile.BadZipFile:
        raise SystemExit('No se pudo abrir la aplicación: el archivo está incompleto. Compile de nuevo y vuelva a intentarlo.')
    cmd+=['-cp',str(jar_ejecucion),'edu.unev.barberia.tools.CheckConnection'] if a.check else ['-jar',str(jar_ejecucion)]
    raise SystemExit(subprocess.call(cmd,cwd=root))
