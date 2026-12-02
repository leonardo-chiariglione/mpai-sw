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

# A SENTENCE THAT CHANGES WHAT THE NAMES NAME - a rename, a deletion, a translation (the translation takes the original's place), a scene made, opened, saved or taken out - is followed by
# "undo that", which the judge does not judge: the sentences after it find the scene as SETUP made it.
UNDO = 'undo that'
CHANGING = {'DeletedObjects', 'TranslatedObjects', 'NamedScene', 'NewScene', 'OpenedScene', 'RemovedObjects'}
def changes_the_names(row):
    return row['group'] in CHANGING or (row['group'] in ('ChangedObjects', 'ModifiedObjects') and ('name' in row['sentence'] or 'rename' in row['sentence']))

# A DELETION OF THE SOUND OR THE SPEECH SEGMENT is not undone (a deleted object is gone): it is loaded again and put where SETUP put it.
def restore(row):
    words = row['sentence'].split()
    if row['group'] == 'DeletedObjects' and 'violin' in words: return [f'load violin {SOUND}', 'wait 3', 'say put violin at x 1 y 2']
    if row['group'] == 'DeletedObjects' and 'speech1' in words: return [f'loadspeech speech1 {SPEECH}', 'wait 3', 'say put speech1 at x -1 y 2']
    # a translation takes the original's place (the window takes it out and puts the translation where it was): the original is put back; a sound is not translated
    # (2026-12-02: the original is no longer kept after a translation, and "undo that" does not bring it back: it is loaded again)
    if row['group'] == 'TranslatedObjects': return [f'loadspeech speech1 {SPEECH}', 'wait 3', 'say put speech1 at x -1 y 2'] if 'speech1' in row['sentence'] else []
    return ['say ' + UNDO] if changes_the_names(row) else []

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
            lines = []
            for r in part:
                lines.append('say ' + r['sentence'])
                lines.extend(restore(r))      # the scene as it was, for the sentences after (2026-12-01: "rename violin as x" made every later "violin" fail)
            f.write('\n'.join(SETUP + lines) + '\n')
        json.dump(part, open(os.path.join(RUN, name + '.rows.json'), 'w', encoding='utf-8'), indent=1)
        start = os.path.getsize(LOG) if os.path.exists(LOG) else 0
        t = time.time()
        try:
            subprocess.run([UA, '--controller', url, '--script', script], cwd=ROOT, timeout=120 + 100 * (len(lines) + len(SETUP)))
        except subprocess.TimeoutExpired:
            print(name, 'TIMEOUT')
        with open(LOG, 'rb') as f:
            f.seek(start); open(os.path.join(RUN, name + '.log.txt'), 'wb').write(f.read())
        print(name, len(part), 'sentences', f'{time.time() - t:.0f} s', 'dump' if os.path.exists(script + '.dump.txt') else 'NO DUMP', flush=True)

if __name__ == '__main__':
    main()
