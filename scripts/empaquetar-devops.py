[[31mERROR[0m] - (starship::print): Under a 'dumb' terminal (TERM=dumb).
#!/usr/bin/env python3
"""Empaqueta únicamente archivos permitidos; excluye configuración privada."""
from pathlib import Path
import argparse, hashlib, zipfile
root=Path(__file__).resolve().parents[1]
p=argparse.ArgumentParser();p.add_argument('--platform',required=True,choices=['linux','windows']);a=p.parse_args()
out=root/'dist';out.mkdir(exist_ok=True)
jar=root/'target/barberia-v3-3.0.1.jar'
items=[(jar,'fadeflow.jar')]+[(root/name,name) for name in ['README.md','config.example.properties','database/01_schema.sql','database/03_v3.sql','database/05_roles.sql','database/06_turnos.sql','database/07_comisiones.sql','database/08_descuentos.sql','database/09_combos.sql','database/10_reservas_publicas.sql','scripts/respaldo.py','scripts/preparar-sistema.py','scripts/abrir.py','scripts/crear-administrador.py']]
if any(not f.is_file() for f,_ in items):raise SystemExit('Faltan archivos de distribución.')
zip_path=out/f'FadeFlow-{a.platform}-x64.zip'
with zipfile.ZipFile(zip_path,'w',zipfile.ZIP_DEFLATED) as z:
 for src,name in items:z.write(src,'FadeFlow/'+name)
sha=hashlib.sha256(zip_path.read_bytes()).hexdigest()
zip_path.with_suffix('.zip.sha256').write_text(sha+'  '+zip_path.name+'\n')
print(zip_path)
