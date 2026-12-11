[[31mERROR[0m] - (starship::print): Under a 'dumb' terminal (TERM=dumb).
#!/usr/bin/env python3
"""Prepara una base local de FadeFlow con Docker o Podman."""
import argparse, base64, json, os, secrets, shutil, subprocess, time
from pathlib import Path
ROOT=Path(__file__).resolve().parents[1]
a=argparse.ArgumentParser();a.add_argument('--engine',choices=['docker','podman']);a.add_argument('--port',type=int,default=3319);a.add_argument('--name',default='fadeflow-local');o=a.parse_args()
engine=o.engine or next((e for e in ['docker','podman'] if shutil.which(e)),None)
if not engine: raise SystemExit('Instale e inicie Docker Desktop/Engine o Podman. Después repita este comando.')
def run(args):
 r=subprocess.run([engine,*args],capture_output=True,text=True)
 if r.returncode: raise SystemExit('El motor de contenedores no completó la operación. Revise que esté iniciado y que haya conexión a Internet. '+r.stderr[-500:])
 return r.stdout
if not 1024<=o.port<=65535: raise SystemExit('Puerto inválido.')
if not o.name.replace('-','').replace('_','').isalnum(): raise SystemExit('Nombre de contenedor inválido.')
state=ROOT/'.fadeflow';state.mkdir(exist_ok=True);os.chmod(state,0o700)
env=state/'database.env';config=ROOT/'config.local.properties'
if not env.exists():
 if config.exists(): raise SystemExit('Existe configuración sin su estado asociado. Use otra carpeta; no se sobrescribió.')
 password=secrets.token_hex(24)
 with env.open('x') as f:f.write('MARIADB_DATABASE=fadeflow\nMARIADB_USER=fadeflow\nMARIADB_PASSWORD='+password+'\nMARIADB_ROOT_PASSWORD='+secrets.token_hex(24)+'\n')
 os.chmod(env,0o600)
 with config.open('x') as f:f.write('db.url=jdbc:mariadb://127.0.0.1:'+str(o.port)+'/fadeflow?sslMode=disable\ndb.user=fadeflow\ndb.password='+password+'\nsecurity.key='+base64.b64encode(secrets.token_bytes(32)).decode()+'\n')
 os.chmod(config,0o600)
else:
 if not config.exists(): raise SystemExit('Falta config.local.properties. No se modificaron las credenciales existentes.')
 if f'127.0.0.1:{o.port}/' not in config.read_text(): raise SystemExit('El puerto no coincide con la configuración existente. Repita usando el puerto original.')
init=state/'init';init.mkdir(exist_ok=True)
for name in ['01_schema.sql','03_v3.sql','06_turnos.sql','07_comisiones.sql','08_descuentos.sql','09_combos.sql','10_reservas_publicas.sql']:shutil.copyfile(ROOT/'database'/name,init/name)
r=subprocess.run([engine,'inspect',o.name],capture_output=True,text=True)
if r.returncode==0:
 info=json.loads(r.stdout)[0]
 if info.get('Config',{}).get('Labels',{}).get('fadeflow.instalacion')!='local':raise SystemExit('El nombre ya lo usa otro contenedor. Elija --name diferente.')
 run(['start',o.name])
else:
 run(['run','-d','--name',o.name,'--label','fadeflow.instalacion=local','--env-file',str(env),'-p',f'127.0.0.1:{o.port}:3306','-v',o.name+'-datos:/var/lib/mysql','-v',str(init)+':/docker-entrypoint-initdb.d:ro,Z','docker.io/library/mariadb:11.4'])
for _ in range(90):
 r=subprocess.run([engine,'exec',o.name,'healthcheck.sh','--connect','--innodb_initialized'],capture_output=True,text=True)
 if r.returncode==0:break
 time.sleep(2)
else:raise SystemExit('La base no terminó de iniciar. Revise el contenedor; no se borraron sus datos.')
print('Base local de FadeFlow lista. Configuración privada: '+config.name+'.')
print('Para abrir el sistema, ejecute python3 scripts/abrir.py.')
