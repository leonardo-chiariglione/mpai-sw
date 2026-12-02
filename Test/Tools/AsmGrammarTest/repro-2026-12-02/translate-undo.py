import os, subprocess, sys
HERE = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, HERE)
import run_groups as rg, run_isolated as ri
script = os.path.join(HERE, 'repro-2026-12-02', 'translate-undo.txt')
lines = rg.SETUP + ['say translate speech1 english', 'say what is in the scene', 'say undo that', 'say what is in the scene', 'say translate speech1 english', 'say what is in the scene']
open(script, 'w', encoding='utf-8').write('\n'.join(lines) + '\n')
p = ri.start_controller('repro-translate-undo')
try: subprocess.run([rg.UA, '--controller', ri.URL, '--script', script], cwd=rg.ROOT, timeout=900)
finally: ri.stop_controller(p)
