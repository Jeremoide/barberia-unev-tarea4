#!/usr/bin/env python3
"""Inicia la creación interactiva de la primera cuenta de una instalación vacía."""
import shutil, subprocess
from pathlib import Path
root = Path(__file__).resolve().parents[1]
if not shutil.which('java'): raise SystemExit('Instale Java 21 o superior.')
config = root / 'config.local.properties'
if not config.is_file(): raise SystemExit('Prepare primero la base local de FadeFlow.')
jar = root / 'fadeflow.jar'
if not jar.is_file(): jar = root / 'target' / 'barberia-v3-3.0.1.jar'
if not jar.is_file(): raise SystemExit('Compile FadeFlow antes de crear el administrador.')
raise SystemExit(subprocess.call(['java', '-Dbarberia.config='+str(config), '-cp', str(jar),
                                 'edu.unev.barberia.tools.CrearAdministrador'], cwd=root))
