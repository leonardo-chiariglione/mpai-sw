r"""THE ASM GRAMMAR TEST, step 1 (N-59, 2026-12-01): a sentence from every rule of the grammar of Audio Scene Management.

It reads the Rules that compile.py makes of Apps\CAE\ASM\Grammar\asm-grammar.json (Apps\CAE\ASM\Access\AsmApplicationContext.json, "Rules": each a regular expression with
<NUM:k> amounts and a (?<name>...) for a name) and, for every rule, writes sentences from its own pattern:
  - the SHORT form (every optional part left out) and the FULL form (every optional part that holds words put in), the first alternative of each choice;
  - real values: the amount named k gets a number in range for what it is (a position in metres, an angle, a level, seconds, a coefficient);
  - a rule that takes a NAME is tried with a name of each kind of object: a sound (a Basic Audio Object, "violin": Audio Scene Editing) and a speech segment
    (a Basic Speech Object, "speech1": Speech Scene Editing); a rule whose name is a member of the Scene gets both, which the Multimodal Scene holds.
Every sentence is checked against the rule it comes from (the pattern, made a Python expression, must match the whole sentence); one that does not is dropped and counted.

    python -I make_sentences.py            -> sentences.json beside it: [{rule, group, kind, form, sentence, command}]
"""
import json, os, re, sys
import re._parser as sre   # Python 3.11+: the parser of regular expressions

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, '..', '..', '..'))
CONTEXT = os.path.join(ROOT, 'Apps', 'CAE', 'ASM', 'Access', 'AsmApplicationContext.json')
NAMES = {'sound': 'violin', 'speech': 'speech1'}

def value(key, before):
    """A number in range for the amount named key, judged by the words before it in the pattern."""
    b = before.lower()[-60:]
    if re.search(r'lufs|\bdb\b|level|loud', b): return '-20'
    if re.search(r'degree|turn|face|facing|rotat|orient|angle', b): return '90'
    if re.search(r'second|time|start|begin|end|duration|at <', b) and key in ('s', 'e', 'a', 'b', 't'): return {'s': '1', 'e': '4', 'a': '1', 'b': '3'}.get(key, '2')
    if re.search(r'absorption|diffusion|reflectivity|coefficient', b): return '0.3'
    if re.search(r'reverberation|rt60', b): return '0.8'
    if re.search(r'high|height|ceiling', b): return '3'
    return {'x': '1', 'y': '2', 'z': '0', 'g': '90', 'n': '1', 'h': '3', 'a': '4', 'b': '3', 's': '1', 'e': '4', 'l': '-20', 'v': '2'}.get(key, '2')

def to_python(pattern, numbers=True):
    p = re.sub(r'<NUM:(\w+)>', (lambda m: rf'(?P<NUM_{m.group(1)}>-?\d+(?:\.\d+)?)') if numbers else (lambda m: f'(?P<NUM_{m.group(1)}>QQ)'), pattern)
    p = re.sub(r'\(\?<(\w+)>', r'(?P<\1>', p)
    # a name used twice in one pattern: Python wants each group once
    seen = {}
    def once(m):
        n = m.group(1); seen[n] = seen.get(n, 0) + 1
        return f'(?P<{n}>' if seen[n] == 1 else f'(?P<{n}_{seen[n]}>'
    return re.sub(r'\(\?P<(\w+)>', once, p)

def expand(pattern, full, name):
    """One sentence of the pattern: the first alternative of a choice; optional parts out (short) or in when they hold letters (full)."""
    tree = sre.parse(to_python(pattern, numbers=False), re.IGNORECASE)
    groups = {v: k for k, v in tree.state.groupdict.items()}
    out = []
    def text(items):
        s = []
        def walk(items):
            for op, av in items:
                if op is sre.LITERAL: s.append(chr(av))
                elif op is sre.SUBPATTERN: walk(av[-1])
                elif op is sre.BRANCH: walk(av[1][0])
                elif op is sre.IN: s.append('x')
                elif op is sre.MAX_REPEAT or op is sre.MIN_REPEAT: walk(av[2])
                elif op is sre.ANY: s.append('x')
        walk(items); return ''.join(s)
    def walk(items):
        for op, av in items:
            if op is sre.LITERAL: out.append(chr(av))
            elif op is sre.NOT_LITERAL: out.append('x')
            elif op is sre.ANY: out.append('.' if out and out[-1][-1:].isdigit() else 'x')     # "5.1": the dot of a number, not a letter (2026-12-01: "5x1")
            elif op is sre.IN:
                lits = [a for o, a in av if o is sre.LITERAL]
                out.append(chr(lits[0]) if lits else 'a')
            elif op is sre.BRANCH: walk(av[1][0])
            elif op is sre.SUBPATTERN:
                gid = av[0]; gname = groups.get(gid)
                if gname and gname.startswith('NUM_'):
                    out.append('\x00' + gname[4:].split('_')[0] + '\x00')
                elif gname and gname.split('_')[0] == 'name':
                    out.append(name or 'violin')
                else: walk(av[-1])
            elif op in (sre.MAX_REPEAT, sre.MIN_REPEAT):
                lo, hi, sub = av
                if lo == 0:
                    t = text(sub)
                    if t.strip() == '' and t: out.append(' ')                     # an optional space: put in (the spaces are made single at the end)
                    elif full and re.search(r'[a-z]{2}', t, re.I): walk(sub)
                else:
                    for _ in range(max(1, lo)): walk(sub)
            elif op is sre.AT: pass
            elif op is sre.GROUPREF: pass
    walk(tree)
    s = ''.join(out)
    # the numbers, judged by the words before each
    while '\x00' in s:
        i = s.index('\x00'); j = s.index('\x00', i + 1)
        v = value(s[i + 1:j], s[:i])
        # NEVER TWO NUMBERS SIDE BY SIDE, NOR A NUMBER GLUED TO A WORD (2026-12-01: "start of violin is14" was read as one number 14, not 1 and 4): "1 to 4", "is 1"
        if s[:i] and s[i - 1].isdigit(): v = ' to ' + v
        elif s[:i] and s[i - 1].isalpha(): v = ' ' + v
        s = s[:i] + v + s[j + 1:]
    return re.sub(r'\s+', ' ', s).strip()

def group_of(rule):
    rq = rule['Command'].get('UserCommandRQ', rule['Command'])
    keys = [k for k in rq if k not in ('UserCommandTime',)]
    return keys[0] if keys else 'Other'

def main():
    rules = json.load(open(CONTEXT, encoding='utf-8'))['Rules']
    rows, dropped = [], []
    for i, r in enumerate(rules):
        named = bool(r.get('Names')) or '(?<name>' in r['Pattern']
        kinds = ['sound', 'speech'] if named else [None]
        made = set()
        py = re.compile(to_python(r['Pattern']), re.IGNORECASE)
        for kind in kinds:
            for form in ('full', 'short'):
                try: sentence = expand(r['Pattern'], form == 'full', NAMES.get(kind))
                except Exception as e: dropped.append((i, form, kind, 'expand: ' + str(e))); continue
                if (sentence, kind) in made or not sentence: continue
                if not py.fullmatch(sentence): dropped.append((i, form, kind, 'no match: ' + sentence)); continue
                made.add((sentence, kind))
                rows.append(dict(rule=i, group=group_of(r), kind=kind or 'none', names=(r.get('Names') or r.get('Implicit') or {}).get('name'), form=form, sentence=sentence,
                                 command=json.dumps(r['Command'])[:300]))
    # ALL THE PROPERTIES OF A SOUND (N-67, 2026-12-03): not a rule - Context.PropertiesOf of the Application Context. Each phrase with the sound and with the speech segment, the
    # variants with "the sound"/"the speech", and a name that is not in the scene. Rule numbers from 1000 (they are no rule of the grammar).
    spec = json.load(open(CONTEXT, encoding='utf-8')).get('Context', {}).get('PropertiesOf')
    if spec:
        k = 1000
        for phrase in spec['Phrases']:
            for kind, said in (('sound', NAMES['sound']), ('speech', NAMES['speech'])):
                rows.append(dict(rule=k, group='PropertiesOf', kind=kind, names=None, form='full', sentence=f'{phrase} {said}', command='(all the properties of the sound: Context.PropertiesOf)'))
            k += 1
        for before, kind in (('the sound', 'sound'), ('the speech', 'speech')):
            rows.append(dict(rule=k, group='PropertiesOf', kind=kind, names=None, form='full', sentence=f'give the properties of {before} {NAMES[kind]}', command='(all the properties of the sound: Context.PropertiesOf)'))
            k += 1
        rows.append(dict(rule=k, group='PropertiesOf', kind='none', names=None, form='full', sentence='give the properties of pluto', command='(not in the scene: Context.PropertiesOf.NotASound)'))
    json.dump(rows, open(os.path.join(HERE, 'sentences.json'), 'w', encoding='utf-8'), indent=1)
    json.dump(dropped, open(os.path.join(HERE, 'dropped.json'), 'w', encoding='utf-8'), indent=1)
    covered = {r['rule'] for r in rows}
    print(len(rules), 'rules;', len(rows), 'sentences;', len(covered), 'rules with a sentence;', len(dropped), 'dropped forms; rules with none:', sorted(set(range(len(rules))) - covered)[:40])
    from collections import Counter
    print(Counter(r['group'] for r in rows))

if __name__ == '__main__':
    main()
