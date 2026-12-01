r"""THE ASM GRAMMAR TEST, step 3 (N-59): the verdict on every answer, and the result.

    python -I judge.py <result.md> [<copy.md>]

For each sentence said (the dumps of run\*.txt.dump.txt, the rows of run\*.rows.json) the verdict:
  DONE     the action was done: the answer says so (Done ..., a listing, a placement) and the scene does not show another object changed instead;
  REFUSED  refused WITH A REASON: the answer says why; the reasons are grouped in the result and each is judged there (holds / does not hold);
  ERROR    no answer; a question back for what the sentence says; "could not do that" with no reason; a reply that joins the refusals of two AIMs; a sentence of the grammar not understood; the wrong
           object changed. Each ERROR is listed with the sentence, the answer, the lines of the window's log about it and the place in the code it comes from.
Report only: nothing is fixed here.
"""
import glob, json, os, re, sys
from collections import Counter, defaultdict

HERE = os.path.dirname(os.path.abspath(__file__))
RUN = os.path.join(HERE, 'run')
SETUP_LINES = 9                      # the blocks of SETUP that are "say" or "load" lines (mode text and waits make no block of their own except mode)

# Where each kind of error comes from (read in the code on 2026-12-01; report only: nothing fixed).
PLACES = {
    'asked back for what the sentence says': 'No rule matched in the JSON Interface, which then answers with the Asks of the guide (AIMs\\MMC\\V2.5\\JSI\\JsiAimProcessor.cs, about line 425: PatternQuestion, then guide.Asks by words; the Asks are in Apps\\CAE\\ASM\\Grammar\\asm-context.base.json, compiled into AsmApplicationContext.json). For "speech1" the rule did not match because a rule about a member takes a name of the set Members, and the JSON Interface fills Members from the listing of the Audio Scene only (the window log: "Members":[{"ObjectID":"violin"...}]): a speech segment is never a member, so moving, placing or timing it falls to the questions. For a sound, the rules about time ("start of violin is 14") are answered by the Ask "When does it end?" although the rule gives a start alone.',
    'the reason does not hold: speech1 is a Basic Speech Object, loaded and': 'Speech Object Editing, TranslatedObjects: AIMs\\MMC\\V2.5\\SOE\\SoeAimProcessor.cs line 287 ("no such Basic Speech Object") - it does not find the speech segment the window loaded and Speech Scene Editing holds; joined with the NotSupported of the other Editing AIMs (SseAimProcessor.cs 258, AseAimProcessor.cs 266, MseAimProcessor.cs 253).',
    'the refusal of the speech AIM reaches the person for a sound': 'Speech Object Editing, ChangedObjects: AIMs\\MMC\\V2.5\\SOE\\SoeAimProcessor.cs line 267 refuses a sound ("no such Basic Speech Object"); Audio Object Editing, whose feature it is (AIMs\\CAE3\\V1.0\\AOE), gives no Done in the merged answer: the merge of the reports of the Editing AIMs (the JSON Interface, the reply of the Responses) says the refusal.',
    'the refusals of two AIMs joined (a sound is not speech': 'TranslatedObjects of a sound: Speech Scene Editing (SseAimProcessor.cs 258 "speech is translated by Speech Object Editing") and Speech Object Editing (SoeAimProcessor.cs 287) - two refusals joined by "; " in the reply.',
    'the refusals of two AIMs joined': 'A NotSupported of Audio Object Editing ("where an Object is in a Scene is Audio Scene Editing\'s", AoeAimProcessor.cs 239/268) or Speech Object Editing (SoeAimProcessor.cs 232) joined with the refusal of another AIM in one reply.',
    'a sentence of the grammar not understood': 'The pattern of the rule accepts the sentence, the JSON Interface does not match it: JsiAimProcessor.cs DidNotUnderstand (line ~301). Seen with a speech segment (its name is not in the set the rule takes, see the first row), with short forms that need an object waiting ("here", "at 1 2") and with words the interface reads differently ("play 5x1", "doppler direct sound factor 2", "absorption to 90").',
    'the reason does not hold: a Basic Speech Object has this feature': 'Speech Object Editing, ChangedObjects: AIMs\\MMC\\V2.5\\SOE\\SoeAimProcessor.cs line 272 ("nothing to change: a Speech Qualifier or a Spatial Attitude is required"): it changes only these two, while a Basic Speech Object (OSD V1.5) has a name, Parent Objects, a User PoV, a Percept Status, a time and DescrMetadata.',
    'the wrong AIM answers: the object is in the Audio or the Speech Scene': 'Multimodal Scene Editing (AIMs\\OSD\\V1.5\\MSE\\MseAimProcessor.cs) answers "the Module keeps no Multimodal Scene of that name" for a sound or a speech segment removed from the scene; the answer of Audio or Speech Scene Editing is not the one said.',
    'the reason does not hold: speech1 is in the scene': 'The Reasons of the guide (asm-context.base.json, Reasons: "the open Scene has no such member" -> "That sound is not in the scene"): "play" looks for the name in the Audio Scene; the speech segment is in the Speech Scene.',
    'no answer': 'No answer within 90 s (see the log lines below).',
}

def blocks(dump):
    out, cur = [], None
    for line in open(dump, encoding='utf-8'):
        line = line.rstrip('\n')
        if line.startswith('> '):
            cur = {'line': line[2:], 'heard': '', 'answer': '', 'status': '', 'scene': '', 'result': ''}; out.append(cur)
        elif cur is not None:
            m = re.match(r'\s+(HEARD|ANSWER|STATUS|SCENE):\s?(.*)', line)
            if m: cur[m.group(1).lower()] = m.group(2)
            elif line.strip().startswith(('PASS', 'FAIL')): cur['result'] = line.strip()
    return out

def scene_of(text):
    d = {}
    for part in re.split(r';\s*', text.split(', room')[0]):
        m = re.match(r'\s*(\S+) at (-?[\d.]+), (-?[\d.]+), (-?[\d.]+)(?:, facing (-?[\d.]+))?', part)
        if m: d[m.group(1)] = m.groups()[1:]
    return d

REFUSAL = re.compile(r"\b(cannot|can't|could not|couldn't|not |no |only |needs?|has no|is not|isn't|unknown|nothing|did not|didn't|refus|not supported|which one|say which|there is no)\b", re.I)

def verdict(row, b, before_scene):
    a = b['answer']; low = a.lower()
    if 'no answer in 90 s' in b['result'] or not a.strip(): return 'ERROR', 'no answer'
    if re.search(r'i did not understand|did you mean|i do not know what|not understood', low): return 'ERROR', 'a sentence of the grammar not understood'
    if re.search(r'could not do that\.?\s*$', low) or low.strip() in ('could not do that.', 'i could not do that.'): return 'ERROR', '"could not do that" with no reason'
    if ';' in a and len(re.findall(r"(?:Editing|Management)'s|is [A-Z][a-z]+ (?:Scene|Object) Editing's", a)) >= 1 and REFUSAL.search(a): return 'ERROR', 'the refusals of two AIMs joined'
    if a.rstrip().endswith('?') or re.match(r'^(where|when|which|what|how)\b', low): return 'ERROR', 'asked back for what the sentence says (the rule gives the command)'
    after = scene_of(b['scene']); prev = scene_of(before_scene)
    changed = {k for k in set(after) | set(prev) if after.get(k) != prev.get(k)}
    named = row.get('kind')
    other = {'sound': 'speech1', 'speech': 'violin'}.get(named)
    mine = {'sound': 'violin', 'speech': 'speech1'}.get(named)
    if mine and other and other in changed and mine not in changed and row['group'] in ('MovedObjects', 'ChangedObjects'): return 'ERROR', f'the wrong object changed ({other}, not {mine})'
    if low.startswith('done') or 'done:' in low[:40] or low.startswith(('in the scene', 'i put', 'played', 'playing', 'the room', 'the listener')) or re.match(r'^\w[\w ]*: ', a) and not REFUSAL.search(a[:60]):
        return 'DONE', ''
    if REFUSAL.search(a): return adjudicate(row, a)
    return 'DONE', ''

# THE REASONS, JUDGED (night of 2026-12-01, from the answers of the run): does the reason hold for the object the sentence names?
# A Basic Speech Object (OSD V1.5) has no Level and no DeviceID; it has a name, Parent Objects, a User PoV, a Percept Status, a time and DescrMetadata.
def adjudicate(row, a):
    kind, s = row.get('kind'), row['sentence'].lower()
    # the answers made on 2026-12-01 (the fixes of the errors of the first run)
    if 'that value cannot be used' in a: return 'REFUSED', 'holds: the value the sentence gives is outside what the schema allows, and the answer says which and why'
    if 'not a feature of a Basic Speech Object' in a and kind == 'speech': return 'REFUSED', 'holds: a Basic Speech Object has no Level, DeviceID, Audio Qualifier or Acoustic Profile'
    if 'That is not a speech segment' in a:
        return ('REFUSED', 'holds: a sound is not speech, and only speech is translated') if kind != 'speech' else ('ERROR', 'the reason does not hold: speech1 is a speech segment')
    if 'There is nothing of that name' in a:
        return ('ERROR', 'the reason does not hold: violin and speech1 are kept') if re.search(r'(violin|speech1)', s) and row['group'] not in ('NamedScene', 'OpenedScene', 'NewScene') else ('REFUSED', 'holds: nothing is called that')
    if 'speech is translated by Speech Object Editing; no such Basic Speech Object' in a:
        return ('ERROR', 'the refusals of two AIMs joined (a sound is not speech: Speech Scene Editing says so; Speech Object Editing adds that it has no such object)') if kind == 'sound' else \
               ('ERROR', 'the reason does not hold: speech1 is a Basic Speech Object, loaded and in the scene, yet Speech Object Editing says "no such Basic Speech Object"')
    if a.rstrip('.').endswith('no such Basic Speech Object') and kind == 'sound':
        return 'ERROR', 'the refusal of the speech AIM reaches the person for a sound: the feature of a sound is Audio Object Editing\'s, which did not answer'
    if 'nothing to change: a Speech Qualifier or a Spatial Attitude is required' in a and kind == 'speech':
        if re.search(r'level|lufs|device', s): return 'REFUSED', 'holds: a Basic Speech Object has no Level and no DeviceID (the words "nothing to change" do not say so)'
        return 'ERROR', 'the reason does not hold: a Basic Speech Object has this feature (name, parent, point of view, percept status, time or description), and "nothing to change" is said'
    if 'keeps no Multimodal Scene of that name' in a:
        if kind in ('sound', 'speech'): return 'ERROR', 'the wrong AIM answers: the object is in the Audio or the Speech Scene, Multimodal Scene Editing refuses for a Multimodal Scene'
        return 'REFUSED', 'holds: there is no scene named x (only Multimodal Scene Editing says so, for its own kind of scene)'
    if 'That sound is not in the scene' in a and kind == 'speech':
        return 'ERROR', 'the reason does not hold: speech1 is in the scene (the Speech Scene); "play" looks for it among the sounds only'
    return 'REFUSED', a

def main():
    out = sys.argv[1]
    rows_all, judged = [], []
    for dump in sorted(glob.glob(os.path.join(RUN, '*.txt.dump.txt'))):
        name = os.path.basename(dump)[:-len('.txt.dump.txt')]
        rows = json.load(open(os.path.join(RUN, name + '.rows.json'), encoding='utf-8'))
        bs = blocks(dump)
        says = [b for b in bs if b['line'].startswith('say ')]
        # the says of the rows, in order: the SETUP before them and the "undo that" after a sentence that changes the names are not judged (2026-12-01)
        first = next((i for i, b in enumerate(says) if rows and b['line'] == 'say ' + rows[0]['sentence']), len(says))
        mine, j = [], first
        for row in rows:
            while j < len(says) and says[j]['line'] != 'say ' + row['sentence']: j += 1
            mine.append(j); j += 1
        setup_says = first
        log = open(os.path.join(RUN, name + '.log.txt'), encoding='utf-8', errors='replace').read().splitlines() if os.path.exists(os.path.join(RUN, name + '.log.txt')) else []
        prev_scene = says[setup_says - 1]['scene'] if setup_says > 0 else ''
        for k, row in enumerate(rows):
            if mine[k] >= len(says): judged.append((row, 'ERROR', 'not said (the chunk stopped)', {}, [])); continue
            b = says[mine[k]]
            v, why = verdict(row, b, prev_scene)
            prev_scene = b['scene'] or prev_scene
            lines = []
            if v == 'ERROR':
                idx = [i for i, l in enumerate(log) if row['sentence'] in l]
                if idx:
                    nxt = rows[k + 1]['sentence'] if k + 1 < len(rows) else None
                    end = next((i for i in range(idx[0] + 1, len(log)) if nxt and nxt in log[i]), min(len(log), idx[0] + 80))
                    lines = [l for l in log[idx[0]:end] if 'read of' not in l and 'microphone' not in l][:25]
            judged.append((row, v, why, b, lines))
    # the table: rule x kind of object -> verdict
    by_rule = defaultdict(dict)
    for row, v, why, b, lines in judged:
        prev = by_rule[row['rule']].get(row['kind'])
        rank = {'ERROR': 3, 'REFUSED': 2, 'DONE': 1}
        if prev is None or rank[v] > rank[prev]: by_rule[row['rule']][row['kind']] = v
    count = Counter(v for _, v, _, _, _ in judged)
    reasons = Counter(why + ' (answer: ' + (b or {}).get('answer', '')[:120] + ')' for _, v, why, b, _ in judged if v == 'REFUSED')
    errors = [(row, why, b, lines) for row, v, why, b, lines in judged if v == 'ERROR']
    md = ['# ASM: the test made from the grammar (N-59)', '',
          f'Run of the night of 2026-12-01: {len(judged)} sentences from {len(by_rule)} rules of the grammar (Apps\\CAE\\ASM\\Access\\AsmApplicationContext.json, 748 Rules made by compile.py from asm-grammar.json), '
          f'said to the ASM window in script mode against a local Controller of its own (never MPAI as a Service, never the user\'s storage). Verdicts: '
          + ', '.join(f'{k} {n}' for k, n in count.most_common()) + '.', '',
          'Objects: "violin" a sound (Basic Audio Object, Audio Scene Editing), "speech1" a speech segment (Basic Speech Object, Speech Scene Editing); "none": a rule that takes no name. '
          'Each chunk starts from a known scene: both loaded, placed (violin at 1, 2, 0; speech1 at -1, 2, 0), a room of 6 by 4 m.', '',
          '## Before the run: the route', '', 'A script run of the window against a Controller of its own did not answer (every read "failed: Failed", 90 s a sentence). The cause: since 2026-11-26 the server starts a Module Instance and then addresses it by the instance key; a Controller made without a Controller for each user (AsmController, and AsmControllerProcessTests that starts it) recorded the Module under its name only, so every call by the instance key found no Module and answered NotStarted. Fixed in Apps\\MAS\\Service\\src\\ControllerApiRunner.cs (StartInstance records the instance key; Stop releases the Controller\'s own Module). The Controller was built into Test\\Tools\\AsmGrammarTest\\controller-bin (the running MPAI as a Service holds the Service\'s own bin). After the fix a sentence is answered in about 2.5 s.', '',
          'Not tried: rules 171 and 173 (no sentence that their own pattern accepts could be made from it); a member of a Multimodal Scene by a name of its own (the grammar has no words for one: its Members are the members of the open Scene). The sentences are generated from the patterns: some read oddly ("is41", "bring in it is at position 1 metre") but each is accepted by the pattern of its rule. A command that brings two answers can shift an answer to the next line; the scene set-up waits after the loads for that reason.', '',
          '## The table: rule x kind of object -> verdict', '', '| Rule | Kind of command | Sentence (first) | none | sound | speech |', '|---|---|---|---|---|---|']
    first = {}
    for row, v, why, b, lines in judged: first.setdefault(row['rule'], row)
    for rule in sorted(by_rule):
        r = first[rule]; d = by_rule[rule]
        md.append(f"| {rule} | {r['group']} | {r['sentence'].replace('|', '/')} | {d.get('none', '')} | {d.get('sound', '')} | {d.get('speech', '')} |")
    md += ['', '## The refusals and their reasons', '', '| Times | Answer (the reason) |', '|---|---|']
    md += [f'| {n} | {w.replace("|", "/")} |' for w, n in reasons.most_common()]
    errs = Counter(why for _, why, _, _ in errors)
    md += ['', '## Where each kind of error comes from', '', '| Kind of error | Times | Where it comes from |', '|---|---|---|']
    for why, n in errs.most_common():
        md.append(f'| {why} | {n} | {PLACES.get(next((k for k in PLACES if why.startswith(k)), ""), "see the log lines of each error below")} |')
    md += ['', f'## The errors ({len(errors)})', '']
    shown = {}
    for row, why, b, lines in errors:
        md += [f"### Rule {row['rule']} ({row['group']}, {row['kind']}): {why}", f"- Sentence: `{row['sentence']}`", f"- Answer: {b.get('answer', '') if b else ''}",
               f"- Scene after: {b.get('scene', '') if b else ''}", f"- Command of the rule: `{row['command']}`"]
        shown[why] = shown.get(why, 0) + 1
        if lines and shown[why] <= 3: md += ['- The window\'s log (the first three errors of each kind carry it):', '```'] + lines[:15] + ['```']
        md.append('')
    text = '\n'.join(md) + '\n'
    os.makedirs(os.path.dirname(out), exist_ok=True)
    open(out, 'w', encoding='utf-8').write(text)
    for copy in sys.argv[2:]: open(copy, 'w', encoding='utf-8').write(text)
    json.dump([dict(rule=r['rule'], kind=r['kind'], group=r['group'], sentence=r['sentence'], verdict=v, why=why, answer=(b or {}).get('answer')) for r, v, why, b, l in judged],
              open(os.path.join(HERE, 'verdicts.json'), 'w', encoding='utf-8'), indent=1)
    print(count, len(errors), 'errors')

if __name__ == '__main__':
    main()
