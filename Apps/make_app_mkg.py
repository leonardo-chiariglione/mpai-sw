"""Builds the file that tells each Thalia App page where its Reference Model is in the MKG: the MKG page of the AIM the App runs
(the Module's AIM) and the figure that page shows. Output: AIF/UserAgent/Clients/Browser/Client/wwwroot/mkg-apps.json
Usage: python Apps/make_app_mkg.py   (after MKG/build_viewer.py --public: it reads Services/mkg/index.html)"""
import re, json, glob, os
ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SITE = 'https://services.mpai.community/mkg/'
s = open(os.path.join(ROOT, 'Services/mkg/index.html'), encoding='utf-8').read()
i = re.search(r'DATA\s*=\s*(\{)', s).start(1)
nodes = {n['id']: n for n in json.JSONDecoder().raw_decode(s[i:])[0]['nodes']}
def fig(n):
    f = n.get('fig') or ''
    return SITE + f if f and not f.startswith('http') else f
# A figure the MKG page does not have yet: the Reference Model of the specification's own page
FIGS = {'CAV-HCI-V2.0': 'https://mpai.community/wp-content/uploads/2026/11/human-cav-interaction-figure-1-v3.png'}
out, missing = {}, []
for f in sorted(glob.glob(os.path.join(ROOT, 'Apps/*/*/app.json'))):
    d = json.load(open(f, encoding='utf-8-sig')); app = os.path.basename(os.path.dirname(f))
    mod = d.get('Module') or ''
    m = re.match(r'\d*([A-Z0-9]+-[A-Z0-9]+-V[\d.]+)-I\d+$', mod)
    n = nodes.get('AIM:' + m.group(1)) if m else None
    if not n and d.get('Standard'):   # no AIM of its own: the page of its Part (Standard + use case), e.g. MMM-TEC, AIH-HSP, NNW-NNT
        std = d['Standard'].replace('MPAI-', '').split(' ')[0]
        n = next((x for x in nodes.values() if x['kind'] == 'Part' and x['label'] == std + '-' + (d.get('UseCase') or '')), None)
    if not n: missing.append((app, mod, d.get('Standard'))); continue
    out[app] = {'aim': n['label'], 'kind': n['kind'], 'link': SITE + '#' + n['id'].replace(':', '%3A'), 'fig': fig(n) or FIGS.get(n['label'], '')}
json.dump(out, open(os.path.join(ROOT, 'AIF/UserAgent/Clients/Browser/Client/wwwroot/mkg-apps.json'), 'w', encoding='utf-8'), indent=1)
print(len(out), 'apps;', len([v for v in out.values() if v['fig']]), 'with a figure; no node:', missing)
for k, v in out.items(): print(k, v['aim'], v['kind'], bool(v['fig']))
