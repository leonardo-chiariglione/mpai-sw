import os, subprocess, sys, time
HERE = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, HERE)
import run_groups as rg, run_isolated as ri
script = os.path.join(HERE, 'repro-2026-12-02', 'scene-delete-undo.txt')
lines = rg.SETUP + ['say save scene x', 'say what is in the scene', 'say delete the scene called x', 'say what is in the scene', 'say undo that', 'say what is in the scene']
open(script, 'w', encoding='utf-8').write('\n'.join(lines) + '\n')
p = ri.start_controller('repro-scene-delete')
try:
    start = os.path.getsize(rg.LOG)
    subprocess.run([rg.UA, '--controller', ri.URL, '--script', script], cwd=rg.ROOT, timeout=1200)
    with open(rg.LOG, 'rb') as f:
        f.seek(start); open(script + '.log.txt', 'wb').write(f.read())
finally:
    ri.stop_controller(p)
print(open(p.out, encoding='utf-8', errors='replace').read()[-600:])
