r"""The ontology of MPAI-TFA V1.5 (2026-11-30; request: "the standards without an ontology, MPAI-TFA first").

One list of elements gives the OWL file - tfa.owl in RDF/XML, tfa.ttl the same in Turtle - and the HTML of the chapter "Ontology", so that they say the same thing.

MPAI-TFA V1.5 specifies Qualifiers: Data giving the Sub-Types, Formats and Attributes of an instance of a Data Type, so that an AI Module can process it. The
Qualifier is named by the Objects of MPAI-OSD (an Object is Data and its Qualifier): MPAI-TFA owns it, and its ontology imports none - it is at the bottom of the
layers, with MPAI-AIF. The ontology says: the terms of the Definitions; the Qualifier and its three kinds of element; the groups of Qualifiers of the Data Types page
(Automotive, Avatar, Health, Machine Learning, Media, Metaverse, Space-Time, Theatrical) and each Qualifier; the format lists of the schemas (formats folder) as
classes, with their values, by kind (content, file, stream, transport, metadata); the type lists (types folder) as classes with their values. Terms that MPAI-OSD
also defines (Audio, Speech, Text, Visual, the Qualifier) are stated the same (skos:exactMatch) by identifier; the format classes of EBUCore and of DCMI Terms are
referenced by identifier; nothing is copied. Definitions are those of the pages read into sources\tfa-pages.json on 2026-11-30 and of the schemas.

    python ontologies/TFA/V1.5/make_tfa_ontology.py      -> beside it: tfa.ttl, tfa.owl and tfa-ontology.html (the chapter's content)
"""
import html, json, os, re
import rdflib

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, '..', '..', '..', '..'))
HOST = 'https://ontologies.mpai.community'
BASE = HOST + '/TFA/V1.5/tfa#'
EXT = {'osd': HOST + '/OSD/V1.5/osd#', 'ebucore': 'http://www.ebu.ch/metadata/ontologies/ebucore/ebucore#', 'dcterms': 'http://purl.org/dc/terms/'}
EXTWEB = {'osd': ('MPAI-OSD', 'https://mpai.community/standards/mpai-osd/v1-5/ontology/'), 'ebucore': ('EBUCore', 'https://www.ebu.ch/metadata/ontologies/ebucore/'),
          'dcterms': ('DCMI Terms', 'https://www.dublincore.org/specifications/dublin-core/dcmi-terms/')}
WEB = 'https://mpai.community/standards/mpai-tfa/v1-5/'
DT, DEF, SCOPE = WEB + 'data-types/', WEB + 'definitions/', WEB + 'scope/'
SCH = 'https://services.mpai.community/schemas/TFA/V1.5/'
SD = os.path.join(ROOT, 'Services', 'schemas', 'TFA', 'V1.5')
CHOICE = 'MPAI choice'

SRC = json.load(open(os.path.join(HERE, 'sources', 'tfa-pages.json'), encoding='utf-8'))
PAGES = {p['slug']: p for p in SRC['pages']}
def load(sub): return {f[:-5]: json.load(open(os.path.join(SD, sub, f), encoding='utf-8')) for f in sorted(os.listdir(os.path.join(SD, sub)))}
DATA, FORMATS, TYPES = load('data'), load('formats'), load('types')

def ext(x): return isinstance(x, str) and ':' in x and x.split(':')[0] in EXT
def ref(x): return EXT[x.split(':')[0]] + x.split(':', 1)[1] if ext(x) else BASE + x
def cid(name): return re.sub(r'[^A-Za-z0-9]', '', re.sub(r'(^|[\s\-/(])([a-z0-9])', lambda m: m.group(1) + m.group(2).upper(), name.replace('3D', 'ThreeD')))
def flat(t): return re.sub(r'\s+', ' ', t.replace('\n', ' ')).replace('‑', '-').replace('–', '-').strip()

CLASSES = {}
def cls(name, parents=(), dfn='', src=DEF, group='term', cid_=None, notation=None, holder=None, matches=()):
    i = cid_ or cid(name)
    assert i not in CLASSES, i
    CLASSES[i] = dict(id=i, name=name, parents=list(parents), dfn=dfn, src=src, group=group, notation=notation, holder=holder, matches=list(matches))
    return i

# ---- 1 the terms of the Definitions (Table 1 of the Definitions page)
deftext = PAGES['definitions']['text']
rows = re.findall(r'\n([A-Z][A-Za-z\- ]+|[–-] +[A-Z][a-z]+)\n([A-Z][^\n]+)', deftext[deftext.index('Definitions\n', deftext.index('Table 1')):])
DEFS, last = {}, None
for term, d in rows:
    term = term.strip()
    if term[0] in '–-': term = term.lstrip('–- ').strip() + ' ' + last          # "- Real" under "Space": Real Space
    else: last = term
    if term in ('Terms',): continue
    DEFS[term] = flat(d)
m_ = re.search(r'\nSpace\n[–-]\s+Real\n([^\n]+)\n[–-]\s+Virtual\n([^\n]+)', deftext)
if m_: DEFS['Real Space'], DEFS['Virtual Space'] = flat(m_.group(1)), flat(m_.group(2))
assert {'Qualifier', 'Sub-Type', 'Format', 'Attribute', 'Audio', 'Speech', 'Text', 'Visual'} <= set(DEFS), sorted(DEFS)
MEDIA = {'Audio': 'osd:Audio', 'Speech': 'osd:Speech', 'Text': 'osd:Text', 'Visual': 'osd:Visual'}
cls('Qualifier', [], DEFS['Qualifier'], DEF, matches=[('exactMatch', 'osd:Qualifier')])
cls('Qualifier Element', [], 'What a Qualifier states of a Data Type instance: a Sub-Type, a Format or an Attribute.', CHOICE + ': the three kinds the Scope and the Definitions name, under one name')
cls('Sub-Type', ['QualifierElement'], DEFS['Sub-Type'], DEF)
cls('Format', ['QualifierElement'], DEFS['Format'], DEF, matches=[('closeMatch', 'ebucore:Format'), ('relatedMatch', 'dcterms:FileFormat')])
cls('Attribute', ['QualifierElement'], DEFS['Attribute'], DEF)
cls('Content Format', ['Format'], 'The Format of the content of a Data Type instance: its coding (for instance AAC for Audio, glTF for a 3D Model).', PAGES['visual']['link'] + '#4.2.1')
cls('Transport Format', ['Format'], 'How a Data Type instance is transported: as a file or as a stream.', PAGES['visual']['link'] + '#4.2.2')
cls('File Format', ['TransportFormat'], 'A container in which a Data Type instance is stored as a file.', PAGES['visual']['link'] + '#4.2.2', matches=[('closeMatch', 'dcterms:FileFormat')])
cls('Stream Format', ['TransportFormat'], 'A protocol or format by which a Data Type instance is delivered as a stream.', PAGES['visual']['link'] + '#4.2.2')
cls('Metadata Format', ['Format'], 'A format of the metadata that accompany a Data Type instance (an Attribute).', PAGES['visual']['link'] + '#4.3.3')
cls('Data Type', [], DEFS['Data Type'], DEF)
for m, o in MEDIA.items(): cls(m, ['DataType'], DEFS[m], DEF, matches=[('exactMatch', o)])
cls('Machine Learning', [], DEFS['Machine Learning'], DEF)
for t in ('Real Space', 'Virtual Space'):
    if t in DEFS: cls(t, [], DEFS[t], DEF, matches=[('exactMatch', 'osd:VirtualSpace')] if t == 'Virtual Space' else [])
cls('Universe', [], DEFS.get('Universe', 'A synonym of the real world.'), DEF)
# Real/Synthetic, Static/Dynamic: values of two properties of an instance (the Definitions define each "Refers to a Data Type ...")
VALUES = []
def vclass(vid, name, dfn, src, holder=None, group='value'):
    cls(name, [], dfn, src, group, cid_=vid, holder=holder)
def val(vcls, v, d, src=None): VALUES.append(dict(id=vcls + cid(str(v)), name=str(v), cls=vcls, dfn=d, src=src))
vclass('InstanceOrigin', 'Instance Origin', 'Where a Data Type instance was produced: Real or Synthetic.', CHOICE + ': the two terms of the Definitions that say it, under one name')
val('InstanceOrigin', 'Real', DEFS['Real']); val('InstanceOrigin', 'Synthetic', DEFS['Synthetic'])
vclass('TimeDependence', 'Time Dependence', 'Whether a Data Type is time dependent: Static or Dynamic.', CHOICE + ': the two terms of the Definitions that say it, under one name')
val('TimeDependence', 'Static', DEFS['Static']); val('TimeDependence', 'Dynamic', DEFS['Dynamic'])

# ---- 2 the groups and the Qualifiers (the Data Types page; the schemas)
dthtml = PAGES['data-types']['html']
dtext = PAGES['data-types']['text']
GROUPS = ['Automotive', 'Avatar', 'Health', 'Machine Learning', 'Media', 'Metaverse', 'Space-Time', 'Theatrical']
TABLE = []                                   # (group, acronym on the page, name, page slug, schema file)
links = re.findall(r'href="https://mpai\.community/standards/mpai-tfa/v1-5/data-types/([^/"]+)/?"[^>]*>([^<]+)</a>(?:(?!href=).)*?href="https://schemas\.mpai\.community/TFA/V1\.5/data/([^"]+)\.json"', dthtml, re.S)
group = None
for g in GROUPS: assert g in dtext, g
order = {}
for g in GROUPS: order[dtext.index('\n' + g + '\n')] = g
acr_on_page = dict(re.findall(r'\n((?:TFA|OSD)-[A-Z0-9]{3})\n([^\n]+?) ?\n', dtext))
name_to_acr = {v.strip(): k for k, v in acr_on_page.items()}
for slug, name, schema in links:
    name = flat(html.unescape(name))
    pos = dtext.index(name)
    grp = order[max(k for k in order if k < pos)]
    TABLE.append((grp, name_to_acr.get(name), name, slug, schema))
QUAL, FIND = {}, []
for g in GROUPS: cls(g + ' Qualifiers (group)', ['Qualifier'], f'A Qualifier of a Data Type of the {g} group of the Data Types page.', DT, 'group', cid_='Group' + cid(g))
def pdef(slug):
    t = flat(PAGES[slug]['text']) if slug in PAGES else ''
    m = re.search(r'1 Definition (.+?)(?: 2 Functional Requirements| The combination)', t)
    return m.group(1).strip() if m else ''
for grp, acr, name, slug, schema in TABLE:
    if schema not in DATA:
        FIND.append(f'{name} ({acr}): the Data Types table links {schema}.json, which is not among the schemas of V1.5')
        QUAL[schema] = cls(name, ['Group' + cid(grp)], pdef(slug) or f'The {name}.', DT + slug + '/', 'qualifier', notation=acr)
        continue
    s = DATA[schema]
    header = (s['properties']['Header'].get('const') or '').rsplit('-V', 1)[0]
    if acr and acr != header: FIND.append(f'{name}: {acr} in the Data Types table, {header} in its schema')
    d = pdef(slug) or s.get('description', '')
    i = cls(name, ['Group' + cid(grp)], d, DT + slug + '/', 'qualifier', notation=header, holder=SCH + 'data/' + schema + '.json')
    QUAL[schema] = i
for schema, s in DATA.items():
    if schema in QUAL: continue
    header = (s['properties']['Header'].get('const') or '').rsplit('-V', 1)[0]
    name = re.sub(r'\s*V1\.5$', '', s.get('title', schema)).strip()
    QUAL[schema] = cls(name, ['Qualifier'], s.get('description') or f'The {name}.', SCH + 'data/' + schema + '.json', 'qualifier', notation=header, holder=SCH + 'data/' + schema + '.json')
    FIND.append(f'{name} ({header}): ' + ('in the Data Types table without a link to a page' if header in acr_on_page else 'a schema with no row and no page in the Data Types table'))

# ---- 3 the format lists and the type lists: classes with their values
def values(n):
    out = []
    if isinstance(n, dict):
        if 'enum' in n: out += [(v, None) for v in n['enum']]
        for k in ('oneOf', 'anyOf'):
            for o in n.get(k) or []:
                if isinstance(o, dict) and 'const' in o: out.append((o['const'], o.get('description')))
                else: out += values(o)
        for k in ('items',):
            if isinstance(n.get(k), dict): out += values(n[k])
        for k in ('$defs', 'properties'):
            if isinstance(n.get(k), dict):
                for v in n[k].values(): out += values(v)
    return out
def kind(f):
    if re.search(r'Content|ColourFormats|ColourSpaces|Descriptors|Directivity|Static|Dynamic|Language|Time|Currencies|Program|Contract|Certificate|Discovery|Interpretation|PCM|MetaverseAPI|MicrophoneArray', f): k = 'ContentFormat'
    if re.search(r'File', f): k = 'FileFormat'
    if re.search(r'Stream', f): k = 'StreamFormat'
    if re.search(r'Transport', f): k = 'TransportFormat'
    if re.search(r'Metadata', f): k = 'MetadataFormat'
    return k
LISTS = {}
for f, s in FORMATS.items():
    title = s.get('title') or f
    name = re.sub(r'(?<=[a-z0-9])(?=[A-Z])', ' ', f).replace('3 D', '3D').replace('Bl C', 'BlC').replace('Non Ex', 'Non-Ex').replace('2 D', '2D').replace('M L', 'ML')
    i = cls(name + (' (format list)' if f == 'MicrophoneArrayTypes' else ''), [kind(f)], (s.get('description') or f'The values of {name}.'), SCH + 'formats/' + f + '.json', 'formatlist',
            cid_=f.replace('3D', 'ThreeD') + 'List', holder=SCH + 'formats/' + f + '.json')
    vs = values(s)
    LISTS[i] = len(vs)
    for v, d in vs: VALUES.append(dict(id=i + cid(str(v)), name=str(v), cls=i, dfn=flat(d) if d else f'The value "{v}" of {name}.', src=None))
    if not re.search(r'V1\.5$', title): FIND.append(f'formats/{f}.json: its title is "{title}"')
    if not vs: FIND.append(f'formats/{f}.json: no values')
for f, s in TYPES.items():
    title = s.get('title') or f
    name = re.sub(r'(?<=[a-z0-9])(?=[A-Z])', ' ', f).replace('M L', 'ML').replace('N N', 'NN')
    i = cls(name + (' (type list)' if f in FORMATS else ''), [], s.get('description') or f'The values of {name}.', SCH + 'types/' + f + '.json', 'typelist', cid_=f + ('TypeList' if f in FORMATS else 'List'), holder=SCH + 'types/' + f + '.json')
    vs = values(s)
    LISTS[i] = len(vs)
    for v, d in vs: VALUES.append(dict(id=i + cid(str(v)), name=str(v), cls=i, dfn=flat(d) if d else f'The value "{v}" of {name}.', src=None))
    if not re.search(r'V1\.5$', title): FIND.append(f'types/{f}.json: its title is "{title}"')
seen = set(); dup = []
for v in VALUES:
    if v['id'] in seen: dup.append(v['id'])
    seen.add(v['id'])
VALUES = [v for k, v in enumerate(VALUES) if v['id'] not in [w['id'] for w in VALUES[:k]]]

# which format lists each Qualifier uses (the references of its schema)
USES = {}
for schema, s in DATA.items():
    if schema not in QUAL: continue
    refs = sorted(set(re.findall(r'formats/([A-Za-z0-9]+)\.json', json.dumps(s))) | set(re.findall(r'types/([A-Za-z0-9]+)\.json', json.dumps(s))))
    USES[QUAL[schema]] = refs

# ---- relations
RELATIONS = []
def rel(rid, name, dom, rng, dfn, src): RELATIONS.append(dict(id=rid, name=name, dom=dom, rng=rng, dfn=dfn, src=src))
rel('qualifies', 'qualifies', 'Qualifier', 'DataType', 'A Qualifier gives information on a Data Type instance; Data and its Qualifier are an Object (MPAI-OSD).', DEF)
rel('hasSubType', 'has Sub-Type', 'Qualifier', 'SubType', 'A Qualifier may state the Sub-Type of the instance.', SCOPE)
rel('hasFormat', 'has Format', 'Qualifier', 'Format', 'A Qualifier may state the Formats of the instance: of its content and of its transport.', SCOPE)
rel('hasAttribute', 'has Attribute', 'Qualifier', 'Attribute', 'A Qualifier may state Attributes of the instance: its source, the device, metadata.', SCOPE)
rel('formatOf', 'is a Format of', 'Format', 'SubType', 'A Format is the digital representation of a Sub-Type.', DEF)
rel('hasOrigin', 'has origin', 'DataType', 'InstanceOrigin', 'A Data Type instance is Real or Synthetic.', DEF)
rel('hasTimeDependence', 'has time dependence', 'DataType', 'TimeDependence', 'A Data Type is Static or Dynamic.', DEF)
rel('usesList', 'takes its values from', 'Qualifier', None, 'A Qualifier takes the values of its Formats and Sub-Types from the format and type lists its schema references (Table 3).', DT)

FINDINGS = [
    ('Data Types table', 'The acronyms of the table differ from the Headers of the schemas: ' + '; '.join(f for f in FIND if 'in the Data Types table, ' in f) + '.'),
    ('Schemas without a page', '; '.join(f for f in FIND if 'no row' in f or 'without a link' in f) + '.'),
    ('Missing schemas', '; '.join(f for f in FIND if 'not among the schemas' in f) + '.'),
    ('Titles of the lists', '; '.join(f for f in FIND if 'title' in f) + '.'),
    ('Lists without values', '; '.join(f for f in FIND if 'no values' in f) + '; ProgramFormats.json has the single value "ProgramFormat1"; MLModelTypes.json has the value "Format" among the model types.'),
    ('Two lists of microphone arrays', 'MicrophoneArrayTypes.json is both in the formats and in the types folders.'),
    ('Element names', 'BodyDescriptorsQualifier.json and CurrencyQualifier.json name their elements SubType and Format, the others SubTypes and Formats.'),
    ('Terms of other Standards', 'Audio, Speech, Text and Visual are also defined by MPAI-OSD (as media), and the Virtual Space; this ontology states they are the same (exactMatch). The Qualifier was named by the OSD ontology pointing to MPAI-TFA: it is MPAI-TFA\'s.'),
]
if dup: FINDINGS.append(('Values listed twice in the same list', ', '.join(sorted(set(dup))) + '.'))
# a finding with nothing to say any more (corrected on 2026-11-30) is not listed
FINDINGS = [(a, b) for a, b in FINDINGS if not re.search(r':\s*\.$|^\.$|^;?\s*\.$', b.strip()) and b.strip() not in ('.',)]


def t(x): return f'<{x}>' if x.startswith('http') else (x if ext(x) else f'tfa:{x}')

def ttl():
    q = lambda s: '"' + s.replace('\\', '\\\\').replace('"', '\\"') + '"@en'
    lit = lambda s: '"' + s.replace('\\', '\\\\').replace('"', '\\"') + '"'
    src = lambda s: f'<{s}>' if s.startswith('http') else q(s)
    out = [f'@prefix tfa: <{BASE}> .'] + [f'@prefix {k}: <{v}> .' for k, v in EXT.items() if k != 'dcterms'] + ['@prefix owl: <http://www.w3.org/2002/07/owl#> .', '@prefix rdfs: <http://www.w3.org/2000/01/rdf-schema#> .',
           '@prefix skos: <http://www.w3.org/2004/02/skos/core#> .', '@prefix dcterms: <http://purl.org/dc/terms/> .', '',
           f'<{BASE[:-1]}> a owl:Ontology ; rdfs:label "Ontology of MPAI-TFA V1.5"@en ; owl:versionIRI <{BASE[:-1]}> ; owl:versionInfo "1.5" ;',
           f'    dcterms:source <{WEB}> ; rdfs:comment "Specified by MPAI-TFA V1.5, chapter Ontology. It imports no other ontology; terms of MPAI-OSD, EBUCore and DCMI Terms are referenced by their identifiers. Every element has its source."@en .', '']
    for c in CLASSES.values():
        L = [f'tfa:{c["id"]} a owl:Class ; rdfs:label {q(c["name"])} ; skos:definition {q(c["dfn"])} ; dcterms:source {src(c["src"])}'] + [f'rdfs:subClassOf {t(p)}' for p in c['parents']]
        if c['notation']: L.append(f'skos:notation {lit(c["notation"])}')
        if c['holder']: L.append(f'rdfs:seeAlso <{c["holder"]}>')
        L += [f'skos:{p} {t(o)}' for p, o in c['matches']]
        out.append(' ;\n    '.join(L) + ' .')
    out.append('')
    for r in RELATIONS:
        L = [f'tfa:{r["id"]} a owl:ObjectProperty ; rdfs:label {q(r["name"])} ; skos:definition {q(r["dfn"])} ; dcterms:source {src(r["src"])}']
        if r['dom']: L.append(f'rdfs:domain {t(r["dom"])}')
        if r['rng']: L.append(f'rdfs:range {t(r["rng"])}')
        out.append(' ;\n    '.join(L) + ' .')
    out.append('')
    for v in VALUES:
        out.append(f'tfa:{v["id"]} a owl:NamedIndividual, tfa:{v["cls"]} ; rdfs:label {q(v["name"])} ; skos:notation {lit(v["name"])} ; skos:definition {q(v["dfn"])} .')
    return '\n'.join(out) + '\n'


def chapter():
    e = html.escape
    name = {c['id']: c['name'] for c in CLASSES.values()}
    def words(n): return re.sub(r'(?<=[a-z])(?=[A-Z])', ' ', n)
    def nm(x):
        if x is None: return 'any'
        if ext(x):
            p, n = x.split(':', 1)
            return f'<a href="{EXTWEB[p][1]}">{EXTWEB[p][0]}: {e(words(n))}</a>'
        return e(name.get(x, x))
    def src(s):
        if not s.startswith('http'): return e(s)
        if s == DEF: return f'<a href="{DEF}">Definitions</a>'
        if s == SCOPE: return f'<a href="{SCOPE}">Scope</a>'
        return f'<a href="{e(s)}">{e(s.rstrip("/").split("/")[-1].replace(".json", "").replace("-", " ").title())}</a>'
    def table(caption, head, rows):
        r = ''.join('<tr>' + ''.join(f'<td>{c}</td>' for c in row) + '</tr>' for row in rows)
        # the width of each column is proportional to the number of characters in it (its heading and the text of its cells, without the markup), never under MINW percent
        plain = lambda t: html.unescape(re.sub(r'<[^>]+>', '', t))
        n = [len(h) + sum(len(plain(row[i])) for row in rows) for i, h in enumerate(head)]
        MINW = 7.0; low = set()
        while True:
            rest = 100 - MINW * len(low); big = sum(x for i, x in enumerate(n) if i not in low)
            new = {i for i, x in enumerate(n) if i not in low and x * rest / big < MINW}
            if not new: break
            low |= new
        rest = 100 - MINW * len(low); big = sum(x for i, x in enumerate(n) if i not in low)
        w = [MINW if i in low else round(x * rest / big, 1) for i, x in enumerate(n)]
        return (f'<p><strong>{e(caption)}</strong></p><table style="width: 100%; table-layout: fixed;"><thead><tr>'
                + ''.join(f'<th style="width: {w[i]}%;">{e(h)}</th>' for i, h in enumerate(head)) + f'</tr></thead><tbody>{r}</tbody></table>')
    def row(c): return [e(c['name']) + (f' ({e(c["notation"])})' if c['notation'] else ''), ', '.join(nm(p) for p in c['parents']), e(c['dfn']), src(c['src']), '; '.join(nm(o) for _, o in c['matches'])]
    order = lambda *g: sorted((c for c in CLASSES.values() if c['group'] in g), key=lambda c: c['name'].lower())
    byval = {}
    for v in VALUES: byval.setdefault(v['cls'], []).append(v['name'])
    parts = ['<p>MPAI-TFA V1.5 specifies the ontology of Table 1 to Table 6: the terms of its Definitions, the Qualifier and its elements; the groups of Qualifiers and each Qualifier; '
             'the format and type lists of its schemas with their values; the relations. Every element has a definition and the source of that definition in this Technical Specification.</p>',
             '<p>A Qualifier is the information that accompanies the Data of a Data Type instance - its Sub-Type, its Formats, its Attributes - so that an AI Module can process it; Data and Qualifier are an Object '
             f'of MPAI-OSD. MPAI-TFA owns the Qualifier: its ontology imports none and is imported by those that need it. Audio, Speech, Text, Visual and the Virtual Space are also defined by MPAI-OSD: '
             f'the ontology states they are the same, by the identifiers of the <a href="{EXTWEB["osd"][1]}">ontology of MPAI-OSD</a>. The Format is close to the Format of '
             '<a href="https://www.ebu.ch/metadata/ontologies/ebucore/">EBUCore</a> and the File Format of <a href="https://www.dublincore.org/specifications/dublin-core/dcmi-terms/">DCMI Terms</a>, given by their identifiers.</p>',
             f'<p>The ontology in OWL is at <a href="{BASE[:-1]}.owl">{BASE[:-1]}.owl</a> (RDF/XML) and, the same in Turtle, at <a href="{BASE[:-1]}.ttl">{BASE[:-1]}.ttl</a>; '
             'this page and those files say the same thing. Other Standards reference its elements by their identifiers, which begin with ' + e(BASE) + '.</p>']
    H = ['Class', 'Is a', 'Definition', 'Source', 'Close to']
    parts.append(table('Table 1 – The terms and the elements of a Qualifier', H, [row(c) for c in order('term')] + [row(c) for c in order('value')]))
    parts.append(table('Table 2 – The Qualifiers', ['Qualifier', 'Group', 'Definition', 'Source', 'Lists it takes values from'],
                       [[e(c['name']) + f' ({e(c["notation"])})', nm(c['parents'][0]), e(c['dfn']), src(c['src']), e(', '.join(USES.get(c['id'], [])))] for c in sorted(order('qualifier'), key=lambda c: (c['parents'][0], c['name']))]))
    parts.append(table('Table 3 – The format lists and the type lists', ['List', 'Is a', 'Values'],
                       [[f'<a href="{e(c["holder"])}">{e(c["name"])}</a>', nm(c['parents'][0]) if c['parents'] else 'Type list', e(', '.join(byval.get(c['id'], [])))] for c in order('formatlist', 'typelist')]))
    parts.append(table('Table 4 – The relations', ['Relation', 'From', 'To', 'Definition', 'Source'], [[e(r['name']), nm(r['dom']), nm(r['rng']), e(r['dfn']), src(r['src'])] for r in RELATIONS]))
    parts.append(table('Table 5 – The terms MPAI-TFA uses that other Standards own', ['Term', 'Owner', 'In MPAI-TFA'],
                       [['Object (Data and its Qualifier)', nm('osd:DataObject'), 'What a Qualifier is part of.']]))
    parts.append(table('Table 6 – What the ontology found', ['Element', 'Finding'], [[e(a), e(b)] for a, b in FINDINGS]))
    return '\n'.join(parts)


if __name__ == '__main__':
    ids = list(CLASSES) + [r['id'] for r in RELATIONS] + [v['id'] for v in VALUES]
    assert len(ids) == len(set(ids)), sorted({i for i in ids if ids.count(i) > 1})[:20]
    ok = lambda x: x is None or x in CLASSES or ext(x)
    assert all(ok(p) for c in CLASSES.values() for p in c['parents'] + [o for _, o in c['matches']]) and all(ok(r['dom']) and ok(r['rng']) for r in RELATIONS)
    text = ttl()
    g = rdflib.Graph().parse(data=text, format='turtle')
    open(os.path.join(HERE, 'tfa.ttl'), 'w', encoding='utf-8', newline='\n').write(text)
    open(os.path.join(HERE, 'tfa.owl'), 'w', encoding='utf-8', newline='\n').write(g.serialize(format='pretty-xml'))
    open(os.path.join(HERE, 'tfa-ontology.html'), 'w', encoding='utf-8', newline='\n').write(chapter())
    print(len(CLASSES), 'classes,', len(RELATIONS), 'relations,', len(VALUES), 'values;', len(g), 'triples;', len(TABLE), 'Qualifiers in the table')
    for f in FINDINGS: print(' -', f[0], ':', f[1][:250])
