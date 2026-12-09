import contextlib
import io
import runpy
import sys
import tempfile
import unittest
from pathlib import Path
from types import SimpleNamespace
from unittest.mock import patch

SCRIPT = Path(__file__).resolve().parents[3] / 'scripts' / 'sftp-preview.py'

class PreviewTest(unittest.TestCase):
    def run_script(self, args):
        with patch.object(sys, 'argv', [str(SCRIPT), *args]), contextlib.redirect_stdout(io.StringIO()), contextlib.redirect_stderr(io.StringIO()):
            with self.assertRaises(SystemExit) as result:
                runpy.run_path(str(SCRIPT), run_name='__main__')
            return result.exception.code

    def test_remote_only_lists_and_verifies_host(self):
        with tempfile.TemporaryDirectory() as tmp:
            known = Path(tmp) / 'known_hosts'
            known.write_text('test host key')
            with patch('subprocess.run', return_value=SimpleNamespace(returncode=0)) as run:
                status = self.run_script(['--host','example.invalid','--usuario','ensayo','--ruta','/staging/fadeflow','--known-hosts',str(known)])
            self.assertEqual(0, status)
            command = run.call_args.args[0]
            self.assertIn('StrictHostKeyChecking=yes', command)
            self.assertIn('BatchMode=yes', command)
            self.assertEqual('ls -l /staging/fadeflow\n', run.call_args.kwargs['input'])
            self.assertNotIn('put', run.call_args.kwargs['input'])

    def test_unsafe_path_never_connects(self):
        with tempfile.TemporaryDirectory() as tmp:
            known = Path(tmp) / 'known_hosts'
            known.write_text('test host key')
            with patch('subprocess.run') as run:
                status = self.run_script(['--host','example.invalid','--usuario','ensayo','--ruta','/staging/../datos','--known-hosts',str(known)])
            self.assertEqual(2, status)
            run.assert_not_called()

if __name__ == '__main__':
    unittest.main()
