"""MY MMM LIFE - the demo's scenarios against the running world (2026-12-01).

  python Test/Tools/MyMmmLife/demo_tests.py <file with the life URL of Thalia's enter (go=life)> [scenario names...]

Each scenario: commands to the A-Users (Anna, Leo) as the Manager's page sends them (POST /viewer/auser/command?a=), the A-Users' answers read from their logs
(GET /viewer/auser/log?a=), and what the world then is (MM-Capture of the apartment with the Manager's token: where each Persona is, the doors' OpenState).
Writes Test/Results/<date>/mylife-demo-tests.md.
"""
import json, os, re, sys, time, uuid, urllib.request, urllib.parse, datetime

BASE = 'http://127.0.0.1:7099'
MANAGER = 'LeonardoChiariglione'
ANNA, LEO = 'Anna-' + MANAGER, 'Leo-' + MANAGER


def token_from(path):
    url = open(path, encoding='utf-8').read().strip()
    return urllib.parse.unquote(re.search(r'mmm-token=([^&]+)', url).group(1))


TOKEN = None


def call(method, path, body=None, token=None, raw=False):
    data = body if isinstance(body, (bytes, type(None))) else (body if isinstance(body, bytes) else (json.dumps(body) if not isinstance(body, str) else body).encode('utf-8'))
    rq = urllib.request.Request(BASE + path, data=data, method=method)
    rq.add_header('Authorization', 'Bearer ' + (token or TOKEN))
    if isinstance(body, (dict, list)): rq.add_header('Content-Type', 'application/json')
    rq.add_header('Idempotency-Key', str(uuid.uuid4()))
    try:
        with urllib.request.urlopen(rq, timeout=60) as rs:
            t = rs.read()
            return rs.status, (t if raw else (json.loads(t) if t[:1] in (b'{', b'[') else t.decode('utf-8', 'replace')))
    except urllib.error.HTTPError as e:
        return e.code, e.read().decode('utf-8', 'replace')


def log(a, since=0):
    s, j = call('GET', f'/viewer/auser/log?a={urllib.parse.quote(a)}&since={since}')
    return j if isinstance(j, dict) else {'ready': False, 'entries': []}


def last_n(a):
    e = log(a)['entries']
    return max((x['n'] for x in e), default=0)


def command(a, text):
    return call('POST', f'/viewer/auser/command?a={urllib.parse.quote(a)}', text)


def wait_answers(a, since, until=None, timeout=90, quiet=12):
    """The A-User's entries after `since`, until one matches `until` (a regex) or nothing new comes for `quiet` seconds after an A-User line (or the timeout)."""
    t0, got, last_new = time.time(), [], time.time()
    while time.time() - t0 < timeout:
        new = [e for e in log(a, since)['entries'] if e['n'] > (got[-1]['n'] if got else since)]
        if new: got += new; last_new = time.time()
        if until and any(re.search(until, e['text'], re.I) for e in got if e['who'] != 'You'): time.sleep(2); got += [e for e in log(a, got[-1]['n'])['entries']]; break
        if not until and any(e['who'] != 'You' for e in got) and time.time() - last_new > quiet: break
        time.sleep(1)
    return got


def scene():
    """Where each Persona is (its M-Location) and the doors' OpenState, as the Manager captures the apartment and the Square (the front door is on the Square)."""
    pov = {'Header': 'OSD-OPV-V1.5', 'PointOfViewID': 'POV-test', 'CartPosition': [0, 0, 1.6], 'Orientation': [0, 0, 0]}
    out = {'sounds': 0}
    for at in ('Apartment', 'MVS'):
        s, j = call('POST', '/api/v3.0/locate/mm-capture', {'SourceProcessID': MANAGER, 'Action': '', 'Complements': {'At': at, 'With': [pov]}})
        things = j['complements']['With'][0]['ItemValueOrRef'][0]['Things'] if s == 200 else []
        for t in things:
            if t.get('Kind') == 'Persona' and t['ID'].endswith(MANAGER + '-Persona') and at == 'Apartment': out[t['ID'].split('-')[0]] = t.get('At')
            if t.get('Kind') == 'Door' and t['ID'].startswith('Apt-'): out[t['ID'][4:]] = (t.get('Properties') or {}).get('OpenState')
            if t.get('Kind') == 'Audio' and at == 'Apartment': out['sounds'] += 1
    return out


RESULTS = []


def step(name, a, text, expect=None, until=None, timeout=90, check=None):
    n = last_n(a)
    t0 = time.time()
    s, _ = command(a, text)
    got = wait_answers(a, n, until or expect, timeout)
    said = [e['text'] for e in got if e['who'] != 'You']
    ok = s == 200 and (expect is None or any(re.search(expect, x, re.I) for x in said))
    world = scene()
    if ok and check: ok, why = check(world, said)
    else: why = '' if ok else f'expected /{expect}/'
    RESULTS.append(dict(name=name, who=a.split('-')[0], text=text, said=said, ok=ok, why=why, secs=round(time.time() - t0), world=world))
    print(('PASS ' if ok else 'FAIL ') + f'{name}: {a.split("-")[0]} <- "{text}" -> {said} ({round(time.time() - t0)} s) {why}', flush=True)
    return ok, said, world


def write_report():
    d = datetime.date.today().isoformat()
    out = os.path.join(os.path.dirname(__file__), '..', '..', 'Results', d)
    os.makedirs(out, exist_ok=True)
    p = os.path.join(out, 'mylife-demo-tests.md')
    with open(p, 'a', encoding='utf-8') as f:
        f.write(f'\n## Run {datetime.datetime.now():%H:%M}\n\n| | Scenario | To | Said | Answers | s |\n|---|---|---|---|---|---|\n')
        for r in RESULTS:
            f.write(f"| {'PASS' if r['ok'] else 'FAIL'} | {r['name']} | {r['who']} | {r['text']} | {' / '.join(r['said'])[:300].replace('|', '/')} {r['why']} | {r['secs']} |\n")
    print('report:', os.path.abspath(p))
