r"""The ontology of a published version of a standard that has no Data Type or AIM schemas of its own (2026-11-30, night request N-55: the standards of M3320
that had no ontology - CUI 1.1, EVC-UFV 1.0, MMM-FNC 1.0, MMM-FPR 1.0, MMM-ARC 1.2, NNW 1.0, NNW-NNT 1.1, NNW-TEC 1.0, PRF 1.0, WMG 1.0).

A standard's own script gives a configuration and calls make(cfg). From the pages read into its sources\<name>-pages.json it gives simple_ontology.build:
  - the Terms of the Terms tables of its Definitions page (cfg 'def_tables': the tables of the standard's own terms; the last table, the terms of general MPAI
    use, is that of MPAI-AIF and is not repeated). A "- X" row under "Y" is the term "Y X" ("X Y" for the groups of cfg 'suffix'); under a group of cfg
    'group_parents' it is the term "X", a kind of that group;
  - a term whose definition begins as a key of cfg 'lead_parents' says ("A Data Type ...", "An Item ...") is a kind of the class that key names;
  - the AIMs of the tables "AIM | Function" of its pages, AIMs of MPAI-AIF (aif:AIM), with the page that lists them;
  - where the current ontology of another MPAI standard (cfg 'same') has a class with the same name, it is close (skos:relatedMatch).
Published versions are not changed: the files and the chapter are made for a decision; no page is added to the published standard.
"""
import importlib.util, os, re
spec = importlib.util.spec_from_file_location('so', os.path.join(os.path.dirname(os.path.abspath(__file__)), 'simple_ontology.py')); so = importlib.util.module_from_spec(spec); spec.loader.exec_module(so)
CHOICE = so.CHOICE

ADJ = {'Audio', 'Audio-Visual', 'Speech', 'Human', 'Composite', 'Crypto', 'Non-Fungible', 'Deep', 'Machine', 'Passive', 'Brain-Computer', 'Smart',
       'Self-Sovereign', 'Up-', 'Down-', 'Text', 'Fine'}
NOT_ADJ = {'Signal', 'Interval', 'Portal', 'Terminal', 'Journal', 'Proposal', 'Approval', 'Arrival', 'Removal', 'Animal', 'Hospital', 'Capital', 'Total', 'Goal', 'Deal',
           'Trial', 'Material', 'Speed', 'Need', 'Seed', 'Feed', 'Logic', 'Topic', 'Music', 'Traffic'}
def adjective(sub):
    """Whether a "- X" row qualifies its group ("Audio" under "Object" is the Audio Object) rather than naming a part of it ("Format" under "Data")."""
    if ' ' in sub.strip() or re.match(r'^[A-Z]{2}-', sub): return False
    w = sub.strip()
    return w in ADJ or w.endswith('-') or w.endswith('-Based') or (w not in NOT_ADJ and re.search(r'(al|ed|ive|ic|ous|ible|able|less)$', w) is not None)

def terms(page, which, cfg):
    """MPAI choice for the "- X" rows of a Terms table: a qualifying X ("Audio", "Digital", "Functional") comes first, another X after the group ("Data Format");
    under a group of cfg 'group_parents' X is a kind of that group, and a qualifying X a kind of the term above it ("Smart" under "Contract" is Smart Contract)."""
    out = []          # (name, parents, definition)
    for i in which:
        top, topdef, prev = None, '', None
        tp = cfg.get('table_parents', {}).get(i)
        n0 = len(out)
        for r in so.tables(page)[i]:
            if len(r) < 2 or not r[0] or r[0].strip().lower() in ('term', 'terms', 'term(s)'): continue
            if len(r) <= cfg.get('def_col', 1): continue
            a, b = r[0].strip(), r[cfg.get('def_col', 1)].strip()
            if re.match(r'^[.\s]*[–-]', a) and top:
                sub = re.sub(r'^[.\s–-]+', '', a).strip()
                if not b: continue          # a row without a definition is not a term
                base = re.sub(r'\s*\([^)]*\)$', '', top).strip()
                if base in cfg.get('group_parents', {}):
                    if adjective(sub) and prev: out.append((sub + ' ' + prev, [prev], b))
                    else: out.append((sub, [cfg['group_parents'][base]], b)); prev = sub
                elif base in cfg.get('suffix', ()) or adjective(sub): out.append(((sub + base) if sub.endswith('-') else (sub + ' ' + base), [], b))
                else: out.append((base + ' ' + sub, [], b))
                continue
            prev = None
            top, topdef = a, b
            if b: out.append((a, [], b))
            elif re.sub(r'\s*\([^)]*\)$', '', a).strip() in cfg.get('group_parents', {}): out.append((a, [], f'The group of the Terms "{a}" of the Definitions.'))
        if tp: out[n0:] = [(n, p + [tp] if tp not in p and n != tp else p, d) for n, p, d in out[n0:]]
    return out

def make(cfg):
    here = cfg['here']
    PAGES = so.load_pages(here, cfg['name'])
    WEB = cfg['web']; DEF = cfg.get('def_url', WEB + cfg.get('def_slug', 'definitions') + '/')
    SAME = so.same_name(cfg.get('same', []))
    classes, seen = [], {}
    for name, parents, d in terms(PAGES[cfg.get('def_slug', 'definitions')], cfg.get('def_tables', [0]), cfg):
        name = cfg.get('rename', {}).get(name, name)
        if name in cfg.get('skip_terms', ()): continue
        key = name.lower()
        if key in seen: continue
        for lead, par in cfg.get('lead_parents', {}).items():
            if d.startswith(lead) and par not in parents: parents = parents + [par]
        seen[key] = name
        classes.append([name, parents, d, DEF, {'group': 'term', 'matches': SAME(name)}])
    ids = {so.cid(c[0]) for c in classes}
    for c in classes: c[1] = [q for q in (p if ':' in p else so.cid(p) for p in c[1]) if q in ids or ':' in q]
    aims = {}
    for slug, p in PAGES.items():
        for r in so.aim_rows(p):
            n = re.sub(r'\s+', ' ', r[0]).strip()
            aims.setdefault(n, []).append((p['title'], r[1], p['link']))
    for n, uses in sorted(aims.items()):
        title = lambda t: re.sub(r'^.*?V\d+\.\d+\s*', '', t).strip()
        nm = n if n.lower() not in seen else n + ' AIM'
        classes.append([nm, ['aif:AIM'], ' '.join(f'In {title(t)}: {f}' for t, f, _ in uses), uses[0][2], {'group': 'aim', 'matches': SAME(n)}])
    C = dict(here=here, name=cfg['name'], prefix=cfg['prefix'], folder=cfg['folder'], version=cfg['version'], web=WEB, label=cfg['label'], short=cfg['label'],
             schemas=None, schema_web='', imports=cfg.get('imports', ['aif'] if aims else []), def_slug='-', def_url=DEF,
             scope=cfg['scope'], intro=cfg['intro'] + (' Where the current ontology of another MPAI standard has a class with the same name, the column Close to gives it.' if cfg.get('same') else ''),
             classes=[tuple(c) for c in classes] + cfg.get('classes', []), relations=cfg.get('relations', []), values=cfg.get('values', []),
             findings=[('Status', f'{cfg["label"]} is published and is only "V final" in M3320: this ontology and this chapter are made for a decision; no page is added to the published standard.')]
                      + cfg.get('findings', []))
    return so.build(C)
