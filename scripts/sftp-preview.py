#!/usr/bin/env python3
"""Inspecciona artefactos locales y lista un directorio SFTP sin modificarlo."""
import argparse
import hashlib
import re
import subprocess
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument('--solo-local', action='store_true', help='Inspecciona dist sin conectar a un servidor')
parser.add_argument('--host', help='Nombre DNS o IPv4 del servidor de prácticas')
parser.add_argument('--usuario', help='Cuenta SFTP de permisos limitados')
parser.add_argument('--puerto', type=int, default=22)
parser.add_argument('--ruta', help='Directorio remoto de prácticas, absoluto y sin espacios')
parser.add_argument('--known-hosts', type=Path, help='Archivo known_hosts verificado por un canal independiente')
parser.add_argument('--identidad', type=Path, help='Clave privada local; nunca se copia ni se muestra')
args = parser.parse_args()

files = sorted((ROOT / 'dist').glob('FadeFlow-*.zip'))
if not files:
    parser.error('No hay paquetes en dist; ejecute primero scripts/empaquetar-devops.py.')
for file in files:
    if file.is_symlink() or not file.is_file():
        parser.error('Los artefactos deben ser archivos normales, no enlaces.')
    print(f'{file.name}  SHA-256 {hashlib.sha256(file.read_bytes()).hexdigest()}')
if args.solo_local:
    print('Vista local terminada; no se realizó ninguna conexión ni transferencia.')
    raise SystemExit(0)
if not args.host or not re.fullmatch(r'[A-Za-z0-9][A-Za-z0-9.-]*', args.host):
    parser.error('Indique un host válido sin opciones ni espacios.')
if not args.usuario or not re.fullmatch(r'[A-Za-z_][A-Za-z0-9_.-]*', args.usuario):
    parser.error('Indique un usuario SFTP válido.')
if not 1 <= args.puerto <= 65535:
    parser.error('Puerto inválido.')
if not args.ruta or not re.fullmatch(r'/[A-Za-z0-9_./-]*', args.ruta) or '..' in args.ruta.split('/'):
    parser.error('Indique una ruta remota absoluta de prácticas, sin espacios ni segmentos ..')
if not args.known_hosts or not args.known_hosts.is_file() or args.known_hosts.is_symlink():
    parser.error('Indique un archivo known_hosts verificado previamente.')
if args.identidad and (not args.identidad.is_file() or args.identidad.is_symlink()):
    parser.error('La clave de identidad indicada no es un archivo normal.')
command = ['sftp', '-b', '-', '-P', str(args.puerto), '-o', 'BatchMode=yes',
           '-o', 'StrictHostKeyChecking=yes', '-o', 'UserKnownHostsFile=' + str(args.known_hosts.resolve())]
if args.identidad:
    command += ['-i', str(args.identidad.resolve())]
command.append(args.usuario + '@' + args.host)
print('Solo se listará el directorio remoto; no se subirán ni eliminarán archivos.', flush=True)
try:
    result = subprocess.run(command, input='ls -l ' + args.ruta + '\n', text=True, timeout=30)
except (OSError, subprocess.TimeoutExpired) as exc:
    raise SystemExit('No se pudo completar la consulta SFTP: ' + str(exc)) from exc
raise SystemExit(result.returncode)
