r"""THE ASM GRAMMAR TEST, step 2 (N-59): the sentences of sentences.json said to the ASM window in script mode, against a LOCAL Controller of its own.

    python -I run_groups.py <controller url> [<only group>]

Each group of sentences (the kind of command they come to; a large group cut into chunks of CHUNK) is one script: the scene in a known state first - a sound (violin, a
Basic Audio Object) and a speech segment (speech1, a Basic Speech Object) loaded and placed, a room - then the sentences, one "say" each. The window is
Apps\CAE\ASM\Ua\...\AsmUa.exe --controller <url> --script <file>; it writes <file>.dump.txt. A chunk whose dump exists is not run again (a checkpoint: a stop in the
night loses one chunk). The lines the window's log (asm-ua.log) gained during a chunk are kept beside its dump, for the reports of the AIMs.
"""
import json, os, subprocess, sys, time

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, '..', '..', '..'))
UA = os.path.join(ROOT, 'Apps', 'CAE', 'ASM', 'Ua', 'bin', 'Debug', 'net10.0-windows10.0.19041.0', 'AsmUa.exe')
LOG = os.path.join(os.path.dirname(UA), 'asm-ua.log')
SOUND = os.path.join(ROOT, 'Test', 'Data', 'Music', 'guitar-el-noi-de-la-mare.wav')
SPEECH = os.path.join(ROOT, 'Night', 'n37', 'spoken', 'c1-alan.wav')
RUN = os.path.join(HERE, 'run')
CHUNK = 120
SETUP = ['mode text', f'load violin {SOUND}', 'wait 3', f'loadspeech speech1 {SPEECH}', 'wait 3', 'say what is in the scene', 'say make a room 6 by 4 metres',
         'say put violin at x 1 y 2', 'say put speech1 at x -1 y 2', 'say what is in the scene']

def chunks(rows):
    order = []
    for r in rows:
        if r['group'] not in order: order.append(r['group'])
    for g in order:
        mine = [r for r in rows if r['group'] == g]
        for k in range(0, len(mine), CHUNK):
            yield f'{g}-{k // CHUNK + 1:02d}', mine[k:k + CHUNK]

def main():
    url = sys.argv[1]
    only = sys.argv[2] if len(sys.argv) > 2 else None
    rows = json.load(open(os.path.join(HERE, 'sentences.json'), encoding='utf-8'))
    os.makedirs(RUN, exist_ok=True)
    for name, part in chunks(rows):
        if only and not name.startswith(only): continue
        script = os.path.join(RUN, name + '.txt')
        if os.path.exists(script + '.dump.txt'): print(name, 'done before'); continue
        with open(script, 'w', encoding='utf-8') as f:
            f.write('\n'.join(SETUP + ['say ' + r['sentence'] for r in part]) + '\n')
        json.dump(part, open(os.path.join(RUN, name + '.rows.json'), 'w', encoding='utf-8'), indent=1)
        start = os.path.getsize(LOG) if os.path.exists(LOG) else 0
        t = time.time()
        try:
            subprocess.run([UA, '--controller', url, '--script', script], cwd=ROOT, timeout=120 + 100 * (len(part) + len(SETUP)))
        except subprocess.TimeoutExpired:
            print(name, 'TIMEOUT')
        with open(LOG, 'rb') as f:
            f.seek(start); open(os.path.join(RUN, name + '.log.txt'), 'wb').write(f.read())
        print(name, len(part), 'sentences', f'{time.time() - t:.0f} s', 'dump' if os.path.exists(script + '.dump.txt') else 'NO DUMP', flush=True)

if __name__ == '__main__':
    main()
