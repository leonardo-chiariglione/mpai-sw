r"""The ontology of a standard whose pages are mostly Definitions, Data Types and AI Modules (2026-11-30, for the standards that had none: GME, AIP, THL, CAE-6DF).

A standard's own script (ontologies\<STD>\V<x.y>\make_<name>_ontology.py) gives a CONFIG and calls build(CONFIG). From the pages read into its sources\<name>-pages.json
and the schemas of its folder it writes <name>.ttl, <name>.owl (the same graph) and <name>-ontology.html (the chapter "Ontology"): the Terms of the Definitions table,
the Data Types (their pages, their schemas), the AIMs (Composite or Basic by the SubAIMs of their schemas, of the imported MPAI-AIF ontology), the classes the
standard's own script adds (with their source), the relations it adds, the values of its schemas, and what was found. Nothing of another ontology is copied.
"""
import html, json, os, re
import rdflib

HOST = 'https://ontologies.mpai.community'
MPAI = {'aif': ('AIF/V3.0/aif', 'MPAI-AIF', 'https://mpai.community/standards/mpai-aif/v3-0/ontology/'),
        'osd': ('OSD/V1.5/osd', 'MPAI-OSD', 'https://mpai.community/standards/mpai-osd/v1-5/ontology/'),
        'tfa': ('TFA/V1.5/tfa', 'MPAI-TFA', 'https://mpai.community/standards/mpai-tfa/v1-5/ontology/'),
        'mas': ('MAS/V1.1/mas', 'MPAI-MAS', 'https://mpai.community/standards/mpai-mas/v1-1/ontology/'),
        'ptf': ('PTF/V1.0/ptf', 'MPAI-PTF', 'https://mpai.community/standards/mpai-ptf/v1-0/ontology/'),
        'cae': ('CAE3/V1.0/cae', 'CAE-ASM', 'https://mpai.community/standards/mpai-cae/asm/v1-0/ontology/'),
        'unt': ('UNT/V1.0/unt', 'MPAI-UNT', 'https://mpai.community/standards/mpai-unt/v1-0/ontology/'),
        'mmm': ('MMM4/V3.0/mmm', 'MMM-TEC', 'https://mpai.community/standards/mpai-mmm/tec/v3-0/ontology/'),
        'paf': ('PAF/V1.6/paf', 'MPAI-PAF', 'https://mpai.community/standards/mpai-paf/v1-6/ontology/'),
        'mmc': ('MMC/V2.5/mmc', 'MPAI-MMC', 'https://mpai.community/standards/mpai-mmc/v2-5/ontology/'),
        'cav': ('CAV2/V2.0/cav', 'CAV-TEC', 'https://mpai.community/standards/mpai-cav/tec/v2-0/ontology/'),
        'cui': ('CUI1/V2.1/cui', 'CUI-CPP', 'https://mpai.community/standards/mpai-cui/cpp/v2-1/ontology/')}
CHOICE = 'MPAI choice'

def flat(t): return re.sub(r'\s+', ' ', (t or '').replace('\n', ' ')).replace('‑', '-').replace('­', '').strip()
def cid(name): return re.sub(r'[^A-Za-z0-9]', '', re.sub(r'(^|[\s\-/(])([a-z0-9])', lambda m: m.group(1) + m.group(2).upper(), name.replace('3D', 'ThreeD').replace('6DoF', 'SixDoF')))

def definitions(page):
    """The rows of the Terms table of a Definitions page: {term: definition}; a "- X" row under "Y" is "X Y" (or "Y X" as the page says it: kept as "Y - X")."""
    t = page['text']
    k = max(t.find('Definition\n'), t.find('Definitions\n', t.find('Table 1')))
    lines = [l.strip() for l in t[k:].split('\n') if l.strip()][1:]
    out, last = {}, None
    i = 0
    while i + 1 < len(lines):
        a, b = lines[i], lines[i + 1]
        if re.match(r'^(<-|Go to|Go To)', a) or a.startswith('<-'): break
        if re.match(r'^[–-]\s*', a) and last:
            term = last + ' ' + re.sub(r'^[–-]\s*', '', a)
            out[term] = flat(b); i += 2; continue
        if len(a) < 70 and not a.endswith('.') and (b.endswith('.') or len(b) > 30):
            out[a] = flat(b); last = a; i += 2; continue
        if len(a) < 70 and re.match(r'^[–-]', b or ''):
            last = a; i += 1; continue
        i += 1
    return out

def tables(page):
    """The tables of a page, from its HTML: for each table its rows, for each row the text of its cells (2026-11-30, N-55: multi-line cells stay one definition)."""
    out = []
    for tb in re.findall(r'<table.*?</table>', page.get('html', ''), re.S | re.I):
        rows = []
        for tr in re.findall(r'<tr.*?</tr>', tb, re.S | re.I):
            cells = [flat(html.unescape(re.sub(r'<[^>]+>', ' ', re.sub(r'<br\s*/?>|</p>|</li>', ' ', c)))) for c in re.findall(r'<t[dh][^>]*>(.*?)</t[dh]>', tr, re.S | re.I)]
            if any(cells): rows.append(cells)
        out.append(rows)
    return out

def definitions_html(page, which=0):
    """The Terms table of a Definitions page read from its HTML: {term: definition}; a "- X" row under "Y" is "Y X"."""
    out, last = {}, None
    for r in tables(page)[which]:
        if len(r) < 2 or not r[0] or r[0].lower() in ('term', 'terms', 'term(s)'): continue
        a, b = r[0], r[1]
        if re.match(r'^[–-]\s*', a) and last:
            out[last + ' ' + re.sub(r'^[–-]\s*', '', a)] = b; continue
        last = a
        if b: out[a] = b
    return out

def load_pages(here, name):
    """The published pages read into sources/<name>-pages.json, by slug."""
    return {p['slug']: p for p in json.load(open(os.path.join(here, 'sources', name + '-pages.json'), encoding='utf-8'))['pages'] if p.get('status', 'publish') == 'publish'}

def aim_rows(page):
    """The rows of the tables "AIM | Function" of a page: [name, function, ...]."""
    out = []
    for t in tables(page):
        if t and len(t[0]) >= 2 and t[0][0].strip().lower() in ('aim', 'aims', 'ai module', 'ai modules', 'name of aim') and t[0][1].strip().lower().startswith('function'):
            out += [r for r in t[1:] if len(r) >= 2 and r[0] and r[0].lower() not in ('aim', 'aims')]
    return out

_LAB = {}
def same_name(keys, rel='relatedMatch'):
    """A term_rule helper: the class with the same name in the current ontologies of other MPAI standards (keys of MPAI)."""
    for k in keys:
        if k in _LAB: continue
        g = rdflib.Graph().parse(os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', *MPAI[k][0].split('/')) + '.ttl')
        _LAB[k] = {}
        for s_, o in g.subject_objects(rdflib.RDFS.label):
            if (s_, rdflib.RDF.type, rdflib.OWL.Class) in g and '#' in str(s_): _LAB[k].setdefault(str(o).lower(), str(s_).split('#')[1])
    def f(term):
        t = re.sub(r'\s*\([^)]*\)$', '', term).strip().lower()
        return [(rel, f'{k}:{_LAB[k][t]}') for k in keys if t in _LAB[k]]
    return f

def pagedef(page):
    t = flat(page['text'])
    m = re.search(r'1\s+(?:Definition|Functions?)\s+(?!2 )(.+?)(?:\s2\s+(?:Functional Requirements|Reference Model)|$)', t)
    if not m: return ''
    d = m.group(1).strip()
    return d[:700].rsplit('. ', 1)[0] + '.' if len(d) > 700 else d


def build(C):
    here = C['here']; name = C['name']; BASE = f"{HOST}/{C['folder']}/{C['version']}/{name}#"
    IMPORTS = C.get('imports', [])
    EXT = {k: f'{HOST}/{MPAI[k][0]}#' for k in MPAI}
    EXT.update(C.get('ext', {}))
    def ext(x): return isinstance(x, str) and ':' in x and x.split(':')[0] in EXT
    def ref(x): return EXT[x.split(':')[0]] + x.split(':', 1)[1] if ext(x) else BASE + x
    SRC = json.load(open(os.path.join(here, 'sources', name + '-pages.json'), encoding='utf-8'))
    PAGES = {p['slug']: p for p in SRC['pages'] if p.get('status', 'publish') == 'publish'}
    WEB = C['web']; DEF = C.get('def_url', WEB + 'definitions/')
    CLASSES, RELATIONS, VALUES, FIND = {}, [], [], list(C.get('findings', []))
    def cls(nm, parents=(), dfn='', src=DEF, group='term', cid_=None, notation=None, holder=None, matches=()):
        i = cid_ or cid(nm)
        if i in CLASSES: i = i + 'Class'
        CLASSES[i] = dict(id=i, name=nm, parents=list(parents), dfn=dfn, src=src, group=group, notation=notation, holder=holder, matches=list(matches))
        return i
    for a in C.get('classes', []): cls(*a[:4], **(a[4] if len(a) > 4 else {}))
    # 1 the Terms of the Definitions
    DS = C.get('def_slug', 'definitions')
    if DS in PAGES:
        for term, d in (definitions_html(PAGES[DS], C.get('def_table', 0)) if C.get('def_parser') == 'html' else definitions(PAGES[DS])).items():
            if term in C.get('skip_terms', ()): continue
            owned = C.get('owned_terms', {}).get(term)
            if owned: continue
            rule = C.get('term_rule', lambda t, d: ([], []))(term, d)
            cls(C.get('rename_terms', {}).get(term, term), C.get('term_parents', {}).get(term, rule[0]), d, DEF, matches=C.get('term_matches', {}).get(term, rule[1]), cid_=C.get('term_ids', {}).get(term))
    # 2 the Data Types: pages under data-types, schemas of the folder
    sch = C.get('schemas')
    dts = {}
    if sch and os.path.isdir(os.path.join(sch, 'data')):
        for f in sorted(os.listdir(os.path.join(sch, 'data'))):
            s = json.load(open(os.path.join(sch, 'data', f), encoding='utf-8'))
            h = (s.get('properties', {}).get('Header', {}) or {})
            dts[f[:-5]] = (s, (h.get('const') or h.get('pattern') or '').rsplit('-V', 1)[0].lstrip('^'))
    dtpages = {p['slug']: p for p in PAGES.values() if '/data-types/' in p['link'] and p['link'].rstrip('/').split('/')[-1] != 'data-types'}
    used = set()
    for f, (s, hdr) in dts.items():
        slug = re.sub(r'(?<=[a-z0-9])(?=[A-Z])|(?<=[A-Z])(?=[A-Z][a-z])', '-', f).lower()
        slug = C.get('dt_slugs', {}).get(f, slug)
        p = dtpages.get(slug)
        if p: used.add(slug)
        nm = re.sub(r'\s*V[0-9.]+$', '', s.get('title') or f).strip()
        d = (pagedef(p) if p else '') or flat(s.get('description')) or f'The {nm}.'
        cls(nm, C.get('dt_parent', {}).get(f, []), d, p['link'] if p else C['schema_web'] + 'data/' + f + '.json', 'dt', notation=hdr or None, holder=C['schema_web'] + 'data/' + f + '.json',
            matches=C.get('dt_matches', {}).get(f, []))
        if not p: FIND.append(('Data Type without page', f'{nm} ({hdr}): data/{f}.json has no page among the Data Types.'))
    for slug, p in dtpages.items():
        if slug not in used:
            nm = re.sub(r'^.*(?:Data Types?\s*[-–]\s*)', '', p['title']).strip()
            cls(nm, [], pagedef(p) or flat(p['text'])[:300], p['link'], 'dt')
            FIND.append(('Data Type without schema', f'{nm}: its page has no schema in the folder {os.path.basename(os.path.dirname(sch)) if sch else ""}.'))
    # 3 the AIMs
    if sch and os.path.isdir(os.path.join(sch, 'AIMs')):
        for f in sorted(os.listdir(os.path.join(sch, 'AIMs'))):
            s = json.load(open(os.path.join(sch, 'AIMs', f), encoding='utf-8'))
            subs = [x.get('AIMType', '').rsplit('-V', 1)[0] for x in (s.get('SubAIMs') or [])]
            slug = re.sub(r'(?<=[a-z0-9])(?=[A-Z])|(?<=[A-Z])(?=[A-Z][a-z])', '-', f[:-5]).lower()
            p = PAGES.get(slug)
            nm = re.sub(r'(?<=[a-z])(?=[A-Z])', ' ', f[:-5])
            d = (pagedef(p) if p else '') or flat(s.get('Description')).split(': see http')[0] or f'The {nm} AIM.'
            i = cls(nm, ['aif:CompositeAIM' if subs else 'aif:BasicAIM'], d, p['link'] if p else C['schema_web'] + 'AIMs/' + f, 'aim', notation=s.get('AIMType', '').rsplit('-V', 1)[0], holder=C['schema_web'] + 'AIMs/' + f)
            CLASSES[i]['subs'] = subs
            if not p: FIND.append(('AIM without page', f'{nm}: AIMs/{f} has no page.'))
    # 4 what the standard's script adds
    for r in C.get('relations', []): RELATIONS.append(dict(zip(('id', 'name', 'dom', 'rng', 'dfn', 'src'), r)))
    for vid, vname, vdef, vsrc, holder, items in C.get('values', []):
        cls(vname, [], vdef, vsrc, 'value', cid_=vid, holder=holder)
        for v, d in items: VALUES.append(dict(id=vid + cid(str(v)), name=str(v), cls=vid, dfn=d or f'The value "{v}" of {vname}.'))
    if any(c['group'] == 'aim' for c in CLASSES.values()) and 'aif' not in IMPORTS: IMPORTS = ['aif'] + IMPORTS
    # checks
    ids = list(CLASSES) + [r['id'] for r in RELATIONS] + [v['id'] for v in VALUES]
    assert len(ids) == len(set(ids)), sorted({i for i in ids if ids.count(i) > 1})
    ok = lambda x: x is None or x in CLASSES or ext(x)
    for c in CLASSES.values(): assert all(ok(p) for p in c['parents'] + [o for _, o in c['matches']]), c['id']
    for r in RELATIONS: assert ok(r['dom']) and ok(r['rng']), r['id']
    PFX = C['prefix']
    def t(x): return f'<{x}>' if x.startswith('http') else (x if ext(x) else f'{PFX}:{x}')
    q = lambda s: '"' + s.replace('\\', '\\\\').replace('"', '\\"') + '"@en'
    lit = lambda s: '"' + s.replace('\\', '\\\\').replace('"', '\\"') + '"'
    src = lambda s: f'<{s}>' if s.startswith('http') else q(s)
    used_pfx = sorted({x.split(':')[0] for c in CLASSES.values() for x in c['parents'] + [o for _, o in c['matches']] if ext(x)} |
                      {x.split(':')[0] for r in RELATIONS for x in (r['dom'], r['rng']) if ext(x)} | set(IMPORTS))
    out = [f'@prefix {PFX}: <{BASE}> .'] + [f'@prefix {k}: <{EXT[k]}> .' for k in used_pfx] + ['@prefix owl: <http://www.w3.org/2002/07/owl#> .', '@prefix rdfs: <http://www.w3.org/2000/01/rdf-schema#> .',
           '@prefix skos: <http://www.w3.org/2004/02/skos/core#> .', '@prefix dcterms: <http://purl.org/dc/terms/> .', '',
           f'<{BASE[:-1]}> a owl:Ontology ; rdfs:label "Ontology of {C["label"]}"@en ; owl:versionIRI <{BASE[:-1]}> ; owl:versionInfo "{C["version"][1:]}" ;']
    if IMPORTS: out.append('    ' + ' ; '.join(f'owl:imports <{EXT[k][:-1]}>' for k in IMPORTS) + ' ;')
    out += [f'    dcterms:source <{WEB}> ; rdfs:comment {q("Specified by " + C["label"] + ", chapter Ontology. Every element has its source; elements marked MPAI choice say why.")} .', '']
    for c in CLASSES.values():
        L = [f'{PFX}:{c["id"]} a owl:Class ; rdfs:label {q(c["name"])} ; skos:definition {q(c["dfn"] or c["name"])} ; dcterms:source {src(c["src"])}'] + [f'rdfs:subClassOf {t(p)}' for p in c['parents']]
        if c['notation']: L.append(f'skos:notation {lit(c["notation"])}')
        if c['holder']: L.append(f'rdfs:seeAlso <{c["holder"]}>')
        L += [f'skos:{p} {t(o)}' for p, o in c['matches']]
        out.append(' ;\n    '.join(L) + ' .')
    out.append('')
    for r in RELATIONS:
        L = [f'{PFX}:{r["id"]} a owl:ObjectProperty ; rdfs:label {q(r["name"])} ; skos:definition {q(r["dfn"])} ; dcterms:source {src(r["src"])}']
        if r['dom']: L.append(f'rdfs:domain {t(r["dom"])}')
        if r['rng']: L.append(f'rdfs:range {t(r["rng"])}')
        out.append(' ;\n    '.join(L) + ' .')
    out.append('')
    for v in VALUES: out.append(f'{PFX}:{v["id"]} a owl:NamedIndividual, {PFX}:{v["cls"]} ; rdfs:label {q(v["name"])} ; skos:notation {lit(v["name"])} ; skos:definition {q(v["dfn"])} .')
    text = '\n'.join(out) + '\n'
    g = rdflib.Graph().parse(data=text, format='turtle')
    # chapter
    e = html.escape
    names = {c['id']: c['name'] for c in CLASSES.values()}
    def words(n): return re.sub(r'(?<=[a-z])(?=[A-Z])', ' ', n)
    def nm(x):
        if x is None: return 'any'
        if ext(x):
            p, n = x.split(':', 1)
            if p in MPAI: return f'<a href="{MPAI[p][2]}">{MPAI[p][1]}: {e(words(n))}</a>'
            return f'<a href="{e(ref(x))}">{e(C.get("ext_names", {}).get(p, p))}: {e(n)}</a>'
        return e(names.get(x, x))
    def srcl(s):
        if not s.startswith('http'): return e(s)
        if s == DEF: return f'<a href="{DEF}">Definitions</a>'
        return f'<a href="{e(s)}">{e(s.rstrip("/").split("/")[-1].replace(".json", "").replace("-", " ").title())}</a>'
    def table(caption, head, rows):
        r = ''.join('<tr>' + ''.join(f'<td>{c}</td>' for c in row) + '</tr>' for row in rows)
        return f'<p><strong>{e(caption)}</strong></p><table style="width: 100%;"><thead><tr>' + ''.join(f'<th>{e(h)}</th>' for h in head) + f'</tr></thead><tbody>{r}</tbody></table>'
    def row(c): return [e(c['name']) + (f' ({e(c["notation"])})' if c['notation'] else ''), ', '.join(nm(p) for p in c['parents']), e(c['dfn']), srcl(c['src']), '; '.join(nm(o) for _, o in c['matches'])]
    order = lambda *gs: sorted((c for c in CLASSES.values() if c['group'] in gs), key=lambda c: c['name'].lower())
    tabs = []
    H = ['Class', 'Is a', 'Definition', 'Source', 'Close to']
    if order('term', 'own'): tabs.append((('The Terms of the Definitions and the classes of ' + C['short']), H, [row(c) for c in order('term', 'own')]))
    if order('dt'): tabs.append(('The Data Types', H, [row(c) for c in order('dt')]))
    if order('aim'): tabs.append(('The AIMs', ['AIM', 'Is a', 'Function', 'Source', 'Sub-AIMs'], [[e(c['name']) + (f' ({e(c["notation"])})' if c['notation'] else ''), nm(c['parents'][0]), e(c['dfn']), srcl(c['src']), e(', '.join(c.get('subs', [])))] for c in order('aim')]))
    if RELATIONS: tabs.append(('The relations', ['Relation', 'From', 'To', 'Definition', 'Source'], [[e(r['name']), nm(r['dom']), nm(r['rng']), e(r['dfn']), srcl(r['src'])] for r in RELATIONS]))
    if VALUES: tabs.append(('The values', ['Value', 'Is a', 'Definition'], [[e(v['name']), nm(v['cls']), e(v['dfn'])] for v in VALUES]))
    if C.get('owned'): tabs.append((f'The terms {C["short"]} uses that other Standards own', ['Term', 'Owner', f'In {C["short"]}'], [[e(a), nm(b), e(d)] for a, b, d in C['owned']]))
    tabs.append(('What the ontology found', ['Element', 'Finding'], [[e(a), e(b)] for a, b in FIND] or [['-', 'Nothing.']]))
    n = len(tabs)
    parts = [f'<p>{C["short"]} specifies the ontology of Table 1 to Table {n}: ' + C['scope'] + ' Every element has a definition and the source of that definition in this Technical Specification; an element marked <em>MPAI choice</em> has no definition of its own here, and the reason is given.</p>',
             '<p>' + C['intro'] + (' This ontology imports the ontologies of ' + ', '.join(f'<a href="{MPAI[k][2]}">{MPAI[k][1]}</a>' for k in IMPORTS) + '.' if IMPORTS else ' This ontology imports no other ontology.') + '</p>',
             f'<p>The ontology in OWL is at <a href="{BASE[:-1]}.owl">{BASE[:-1]}.owl</a> (RDF/XML) and, the same in Turtle, at <a href="{BASE[:-1]}.ttl">{BASE[:-1]}.ttl</a>; '
             'this page and those files say the same thing. Other Standards reference its elements by their identifiers, which begin with ' + e(BASE) + '.</p>']
    for k, (cap, head, rows) in enumerate(tabs, 1): parts.append(table(f'Table {k} – {cap}', head, rows))
    open(os.path.join(here, name + '.ttl'), 'w', encoding='utf-8', newline='\n').write(text)
    open(os.path.join(here, name + '.owl'), 'w', encoding='utf-8', newline='\n').write(g.serialize(format='pretty-xml'))
    open(os.path.join(here, name + '-ontology.html'), 'w', encoding='utf-8', newline='\n').write('\n'.join(parts))
    print(len(CLASSES), 'classes,', len(RELATIONS), 'relations,', len(VALUES), 'values;', len(g), 'triples; imports', IMPORTS)
    for f in FIND: print(' -', f[0], ':', f[1][:200])
    return g
