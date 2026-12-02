r"""THE ASM GRAMMAR TEST, step 2 with isolation (N-60, night 2026-12-02).

    python -I run_isolated.py

The same as run_groups.py, with two differences:
- it starts a local Controller of its own (controller-bin\AsmController.exe on 127.0.0.1:5871, a new storage folder under route\) and stops it at the end;
- a sentence that deletes or removes a SCENE ("delete the scene called x" ...) is run alone, each on a Controller started afresh. On 2026-12-02 "delete the scene
  called x" followed by "undo that" left the Module refusing every later write ("a write to 1CAE-ASM-V1.0-I01 failed"), so every later sentence of the run had no
  answer. Alone, each such sentence is judged on its own and cannot spoil the others.
The chunks and their names are those of run_groups.py, except that DeletedObjects is cut into DeletedObjects-01 (the others) and DeletedObjects-S1.. (one scene each).
A chunk whose dump exists is not run again.
"""
import json, os, subprocess, sys, time, urllib.request, urllib.error
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))   # python -I leaves the script's folder out
import run_groups as rg

HERE = rg.HERE
CTRL = os.path.join(HERE, 'controller-bin', 'AsmController.exe')
URL = 'http://127.0.0.1:5871'

def is_scene_deletion(r):
    return r['group'] == 'DeletedObjects' and 'scene' in r['sentence'].split()

def start_controller(tag):
    storage = os.path.join(HERE, 'route', 'storage-' + tag)
    os.makedirs(storage, exist_ok=True)
    p = subprocess.Popen([CTRL, '--listen', URL, '--storage', storage], cwd=os.path.dirname(CTRL),
                         stdout=open(storage + '.out.txt', 'w'), stderr=subprocess.STDOUT)
    p.out = storage + '.out.txt'
    for _ in range(60):
        try:
            urllib.request.urlopen(URL, timeout=2)
            break
        except urllib.error.HTTPError:
            break
        except Exception:
            time.sleep(1)
    time.sleep(3)
    return p

def stop_controller(p):
    p.terminate()
    try: p.wait(20)
    except subprocess.TimeoutExpired: p.kill()
    time.sleep(3)

def run(name, part):
    # run_groups.main runs every chunk; here one chunk at a time through its own code
    orig = rg.chunks
    rg.chunks = lambda rows: iter([(name, part)])
    sys.argv = ['run_groups.py', URL]
    try: rg.main()
    finally: rg.chunks = orig

# A SENTENCE WHOSE UNDO BREAKS THE MODULE (2026-12-02): "undo that" after renaming speech1 left the Module refusing every later write, as after deleting a scene.
# A chunk not yet run is cut after each such sentence (its undo stays with it), and the next piece starts on a Controller started afresh.
def breaks_on_undo(r):
    words = r['sentence'].split()
    return rg.changes_the_names(r) and r['group'] != 'TranslatedObjects' and ('speech1' in r['sentence'] or 'scene' in words)   # also "speech1's name"

def pieces(name, part):
    cut, cur = [], []
    for r in part:
        cur.append(r)
        if breaks_on_undo(r): cut.append(cur); cur = []
    if cur: cut.append(cur)
    if len(cut) == 1: return [(name, part)]
    return [(f'{name}{chr(ord("a") + i)}' if i < 26 else f'{name}z{i}', c) for i, c in enumerate(cut)]

def main():
    rows = json.load(open(os.path.join(HERE, 'sentences.json'), encoding='utf-8'))
    plain = [r for r in rows if not is_scene_deletion(r)]
    alone = [r for r in rows if is_scene_deletion(r)]
    stamp = time.strftime('%Y-%m-%d-%H%M')
    todo = []
    for n, p in rg.chunks(plain):
        if os.path.exists(os.path.join(rg.RUN, n + '.txt.dump.txt')): continue
        todo.extend((m, q) for m, q in pieces(n, p) if not os.path.exists(os.path.join(rg.RUN, m + '.txt.dump.txt')))
    p = None
    try:
        for k, (n, part) in enumerate(todo):
            if p is None: p = start_controller(f'{stamp}-{k:02d}')
            run(n, part)
            stopped = 'StopModule' in open(p.out, encoding='utf-8', errors='replace').read()   # an AIM DEGRADED stopped the Module: start afresh
            if breaks_on_undo(part[-1]) or stopped: stop_controller(p); p = None
            if stopped: print(n, 'the Module was stopped (an AIM DEGRADED): Controller started afresh', flush=True)
    finally:
        if p is not None: stop_controller(p)
    for k, r in enumerate(alone, 1):
        n = f'DeletedObjects-S{k}'
        if os.path.exists(os.path.join(rg.RUN, n + '.txt.dump.txt')): print(n, 'done before'); continue
        p = start_controller(f'{stamp}-S{k}')
        try: run(n, [r])
        finally: stop_controller(p)

if __name__ == '__main__':
    main()
