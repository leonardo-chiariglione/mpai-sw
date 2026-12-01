"""The scenarios of the My MMM Life demo (2026-12-01). python Test/Tools/MyMmmLife/scenarios.py <life-url file> [names...]"""
import sys, time, re
import demo_tests as d
from demo_tests import ANNA, LEO, step

d.TOKEN = d.token_from(sys.argv[1])
only = set(sys.argv[2:])

def at(who, room): return lambda w, said: (str(w.get(who, '')).startswith(room), f"{who} at {w.get(who)}, expected {room}")
def door(name, state): return lambda w, said: (w.get(name) == state, f"{name} is {w.get(name)}, expected {state}")
def unchanged(before, *keys): return lambda w, said: (all(w.get(k) == before.get(k) for k in keys), f"changed: {[(k, before.get(k), w.get(k)) for k in keys if w.get(k) != before.get(k)]}")
def both(*cs):
    def c(w, said):
        for x in cs:
            ok, why = x(w, said)
            if not ok: return ok, why
        return True, ''
    return c

S = {}
def scenario(f): S[f.__name__] = f; return f

@scenario
def walks():
    step('Leo to the living room', LEO, 'go to the living room', until=r'walking|could not|cannot', check=at('Leo', 'Apt-Living'), timeout=60)
    time.sleep(6)
    step('Anna to the studio', ANNA, 'go to the studio', until=r'walking|could not|cannot', check=at('Anna', 'Apt-Studio'), timeout=60)
    time.sleep(6)
    step('Leo to the entrance hall', LEO, 'walk to the entrance hall', until=r'walking|could not|cannot', check=at('Leo', 'Apt-Hall'), timeout=60)
    time.sleep(6)
    step('Anna comes to me', ANNA, 'come to the studio', until=r'walking|could not|cannot|already|here', check=at('Anna', 'Apt-Studio'), timeout=60)

@scenario
def doors():
    step('Leo closes the front door', LEO, 'close the front door', until=r'front door: (open|closed)|could not', check=door('FrontDoor', 'Closed'), timeout=90)
    step('Leo opens the front door', LEO, 'open the front door', until=r'front door: (open|closed)|could not', check=door('FrontDoor', 'Open'), timeout=90)
    step('Anna closes the studio door', ANNA, 'close the studio door', until=r'studio door: (open|closed)|could not', check=door('StudioDoor', 'Closed'), timeout=90)
    step('Anna opens the studio door', ANNA, 'open the studio door', until=r'studio door: (open|closed)|could not', check=door('StudioDoor', 'Open'), timeout=90)

@scenario
def bell():
    step('Leo closes the front door (setup)', LEO, 'close the front door', until=r'door: (open|closed)|could not', check=door('FrontDoor', 'Closed'), timeout=90)
    step('Anna to the studio (setup)', ANNA, 'go to the studio', until=r'walking|could not|already', timeout=60); time.sleep(6)
    step('Anna waits for the bell', ANNA, 'when the bell rings, go to the front door and open it', expect=r'when the bell rings', timeout=60)
    n = d.last_n(ANNA)
    step('Leo rings the bell', LEO, 'ring the bell', expect=r'ringing the bell', timeout=60)
    got = d.wait_answers(ANNA, n, until=r'front door: (open|closed)|could not', timeout=90)
    w = d.scene()
    ok = w.get('FrontDoor') == 'Open' and str(w.get('Anna')).startswith('Apt-Hall')
    d.RESULTS.append(dict(name='Anna hears the bell and opens', who='Anna', text='(the bell)', said=[e['text'] for e in got if e['who'] != 'You'], ok=ok, why='' if ok else f'world {w}', secs=0, world=w))
    print(('PASS' if ok else 'FAIL') + f' Anna hears the bell: {[e["text"] for e in got]} {w}', flush=True)

@scenario
def knock():
    step('Leo closes the front door (setup)', LEO, 'close the front door', until=r'door: (open|closed)|could not', check=door('FrontDoor', 'Closed'), timeout=90)
    step('Anna to the living room (setup)', ANNA, 'go to the living room', until=r'walking|could not|already', timeout=60); time.sleep(6)
    step('Anna waits for a knock', ANNA, 'if somebody knocks, open the front door', expect=r'knock', timeout=60)
    n = d.last_n(ANNA)
    step('Leo knocks', LEO, 'knock at the door', expect=r'knocking', timeout=60)
    got = d.wait_answers(ANNA, n, until=r'front door: (open|closed)|could not', timeout=90)
    w = d.scene(); ok = w.get('FrontDoor') == 'Open'
    d.RESULTS.append(dict(name='Anna hears the knock and opens', who='Anna', text='(the knock)', said=[e['text'] for e in got if e['who'] != 'You'], ok=ok, why='' if ok else f'world {w}', secs=0, world=w))
    print(('PASS' if ok else 'FAIL') + f' Anna hears the knock: {[e["text"] for e in got]} {w}', flush=True)

@scenario
def tellme():
    step('Anna to the studio (setup)', ANNA, 'go to the studio', until=r'walking|could not|already', timeout=60); time.sleep(6)
    step('Anna tells me at the bell', ANNA, 'when the bell rings, tell me', expect=r'when the bell rings', timeout=60)
    n = d.last_n(ANNA)
    step('Leo rings the bell', LEO, 'ring the bell', expect=r'ringing the bell', timeout=60)
    got = d.wait_answers(ANNA, n, timeout=60, quiet=15)
    said = [e['text'] for e in got if e['who'] != 'You']
    ok = any(re.search(r'bell|door|somebody|someone', x, re.I) for x in said)
    d.RESULTS.append(dict(name='Anna tells me the bell rang', who='Anna', text='(the bell)', said=said, ok=ok, why='', secs=0, world=d.scene()))
    print(('PASS' if ok else 'FAIL') + f' Anna tells: {said}', flush=True)

@scenario
def odd():
    w0 = d.scene()
    step('Leo: impossible', LEO, 'fly to the moon', check=unchanged(w0, 'Leo', 'FrontDoor', 'StudioDoor', 'LivingDoor'), timeout=60)
    step('Leo: negation', LEO, "don't open the door", check=unchanged(w0, 'FrontDoor', 'StudioDoor', 'LivingDoor'), timeout=60)
    step('Leo: greeting', LEO, 'hello Leo, how are you?', check=unchanged(w0, 'Leo', 'FrontDoor'), timeout=60)
    step('Anna: question', ANNA, 'where are you?', timeout=60)
    step('Leo: two bells', LEO, 'ring the bell twice', expect=r'ringing', timeout=60)

@scenario
def polite():
    step('Leo: please, living room', LEO, 'Leo, could you please go to the living room?', until=r'walking|could not|cannot', check=at('Leo', 'Apt-Living'), timeout=60); time.sleep(6)
    step('Leo: back to the hall', LEO, 'go back to the hall', until=r'walking|could not|cannot', check=at('Leo', 'Apt-Hall'), timeout=60); time.sleep(6)
    step('Anna: let in', ANNA, 'let in whoever is at the front door', until=r'door: (open|closed)|could not', check=door('FrontDoor', 'Open'), timeout=90)

names = [n for n in S if not only or n in only]
print('before:', d.scene(), flush=True)
for n in names:
    print(f'--- {n}', flush=True)
    try: S[n]()
    except Exception as e: print('ERROR', n, e, flush=True); d.RESULTS.append(dict(name=n + ' (exception)', who='-', text='-', said=[str(e)], ok=False, why='', secs=0, world={}))
d.write_report()
print('PASSED', sum(r['ok'] for r in d.RESULTS), 'of', len(d.RESULTS))
