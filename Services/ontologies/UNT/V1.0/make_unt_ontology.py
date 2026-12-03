r"""The ontology of MPAI-UNT V1.0 (2026-11-30; request: "build the UNT ontology").

One list of elements gives the OWL file - unt.owl in RDF/XML, unt.ttl the same in Turtle - and the HTML of the chapter "Ontology", so that they say the same thing.

MPAI-UNT V1.0 specifies the Units: the elements of the Physical Layer of a User Agent (MPAI-AIF V3.0) that acquire data from the real world, deliver data to it
and, in the Group Actuation, act on it and answer. A Unit is not an AIM. The User Agent, the Device, the Port and the Data Type are those of MPAI-AIF: this ontology
imports the ontology of MPAI-AIF. The SOSA ontology of the W3C (Sensor, Actuator, Platform) is referenced by identifier. The same Units specified by CAE-ASM
(Audio Object Acquisition and Delivery) and MPAI-CVE (Visual Object Acquisition and Delivery) are referenced by identifier.
Definitions are those of the pages read into sources\unt-pages.json on 2026-11-30 and of the schemas.

    python ontologies/UNT/V1.0/make_unt_ontology.py      -> beside it: unt.ttl, unt.owl and unt-ontology.html (the chapter's content)
"""
import html, json, os, re
import rdflib

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, '..', '..', '..', '..'))
HOST = 'https://ontologies.mpai.community'
BASE = HOST + '/UNT/V1.0/unt#'
EXT = {'aif': HOST + '/AIF/V3.0/aif#', 'cae': HOST + '/CAE3/V1.0/cae#', 'cve': HOST + '/CVE/V1.0/cve#', 'sosa': 'http://www.w3.org/ns/sosa/'}
IMPORTED = ('aif',)
EXTWEB = {'aif': ('MPAI-AIF', 'https://mpai.community/standards/mpai-aif/v3-0/ontology/'), 'cae': ('CAE-ASM', 'https://mpai.community/standards/mpai-cae/asm/v1-0/ontology/'),
          'cve': ('MPAI-CVE', 'https://mpai.community/standards/mpai-cve/v1-0/ontology/'), 'sosa': ('SOSA', 'https://www.w3.org/TR/vocab-ssn/')}
WEB = 'https://mpai.community/standards/mpai-unt/'
IDX = WEB + 'v1-0/'
SCH = 'https://services.mpai.community/schemas/UNT/V1.0/'

SRC = json.load(open(os.path.join(HERE, 'sources', 'unt-pages.json'), encoding='utf-8'))
PAGES = {p['id']: p for p in SRC['pages']}
UNITSCH = {f[:-5]: json.load(open(os.path.join(ROOT, 'Services', 'schemas', 'UNT', 'V1.0', 'Units', f), encoding='utf-8')) for f in sorted(os.listdir(os.path.join(ROOT, 'Services', 'schemas', 'UNT', 'V1.0', 'Units')))}
BYACR = {}
for p in SRC['pages']:
    m = re.search(r'\((UNT-[A-Z0-9]{3})\)', p['title'])
    if m and p['status'] == 'publish': BYACR[m.group(1)] = p

def ext(x): return isinstance(x, str) and ':' in x and x.split(':')[0] in EXT
def ref(x): return EXT[x.split(':')[0]] + x.split(':', 1)[1] if ext(x) else BASE + x
def cid(name): return re.sub(r'[^A-Za-z0-9]', '', re.sub(r'(^|[\s\-/(])([a-z0-9])', lambda m: m.group(1) + m.group(2).upper(), name))
def flat(t): return re.sub(r'\s+', ' ', t.replace('\n', ' ')).replace('‑', '-').strip()
def function(p):
    """The first paragraph of section 1 Function of a Unit page."""
    t = p['text'].split('Function\n', 1)[1].strip().split('\n')[0]
    n, d = t.split(': ', 1)
    return flat(n + ' ' + d)
IDXTEXT = flat(PAGES[46054]['text'])
def sent(text, start):
    i = text.index(start); j = text.index('. ', i) + 1
    return text[i:j]

CLASSES = {}
def cls(name, parents=(), dfn='', src=IDX, group='term', cid_=None, notation=None, holder=None, matches=()):
    i = cid_ or cid(name)
    CLASSES[i] = dict(id=i, name=name, parents=list(parents), dfn=dfn, src=src, group=group, notation=notation, holder=holder, matches=list(matches))
    return i

# ---- 1 the Terms
cls('Physical Layer', [], 'The part of a User Agent made of its Units, through which the User Agent acquires data from the real world, delivers data to it and acts on it.', IDX,
    matches=[('relatedMatch', 'sosa:Platform')])
cls('Unit', [], sent(IDXTEXT, 'MPAI-UNT specifies the Units:').replace('MPAI-UNT specifies the Units: the', 'An') .replace('elements', 'element') + ' A Unit is not an AIM: it belongs to the User Agent, not to a Module, and no Controller is involved.', IDX,
    matches=[])
cls('Acquisition Unit', ['Unit'], 'A Unit of the Group Acquisition: it only takes data from a device, a disk or a network, and gives it to the User Agent.', IDX,
    matches=[('relatedMatch', 'sosa:Sensor')])
cls('Delivery Unit', ['Unit'], 'A Unit of the Group Delivery: it only gives data to a device, a disk or a network.', IDX)
cls('Actuation Unit', ['Unit'], 'A Unit of the Group Actuation: it delivers commands to a device and acquires what the device did, on one device, in one loop. It acts on the world in a way that cannot be undone, and has a safe state and rules of its own, independent of the Module.',
    WEB + 'brake-motor-wheel-unit/', matches=[('relatedMatch', 'sosa:Actuator')])
cls('Unit Port', [], 'A Port of a Unit: its Name, Direction, Data Types, Number, whether it is optional, and its Technology - Hardware where it faces a device, Software where it faces the User Agent, a disk or a network.', SCH + 'data/UnitMetadata.json',
    holder=SCH + 'data/UnitMetadata.json#/properties/ExternalPorts', matches=[('closeMatch', 'aif:ExternalPort')])
cls('Unit Metadata', ['aif:Metadata'], 'The description of a Unit: what it acquires from, or delivers to, the real world, and the Data Types of its Ports.', IDX + '#4', notation='UNT Unit Metadata V1.0', holder=SCH + 'data/UnitMetadata.json')
cls('Actuation Safety Declaration', [], 'What the Implementer of an Actuation Unit declares for its vehicle: the safe state it takes the vehicle to, when it does so, and the limits it keeps. The rules are fixed by the Specification, the values are the Implementer\'s.',
    WEB + 'brake-motor-wheel-unit/', notation='UNT-ASD', holder=SCH + 'data/ActuationSafety.json')
cls('Safe State', [], 'The state the Unit takes the vehicle to, without the Module, from any state: a controlled stop, in which the vehicle is brought to a standstill within its limits and held.', WEB + 'brake-motor-wheel-unit/',
    holder=SCH + 'data/ActuationSafety.json#/properties/SafeState')
cls('Limits', [], 'What the vehicle can be asked to do: maximum deceleration, jerk, acceleration, torque, speed, steering angle and steering rate. A command beyond a limit is limited to it, and recorded.', WEB + 'brake-motor-wheel-unit/',
    holder=SCH + 'data/ActuationSafety.json#/properties/Limits')
cls('Re-Arm', [], 'How the Unit takes commands again after it has been in its safe state: only the User Agent re-arms the Unit, on an act of a person; the Module cannot, and the Unit does not re-arm itself.', WEB + 'brake-motor-wheel-unit/',
    holder=SCH + 'data/ActuationSafety.json#/properties/ReArm')
cls('Human Override', [], 'An act of a person on the vehicle - a pedal, a wheel, a button - that always prevails over the commands, and that the Unit reports.', WEB + 'brake-motor-wheel-unit/',
    holder=SCH + 'data/ActuationSafety.json#/properties/Override')

# ---- 2 the Units, from their schemas and pages
GROUP = {'Acquisition': 'AcquisitionUnit', 'Delivery': 'DeliveryUnit', 'Actuation': 'ActuationUnit'}
SAME = {'UNT-AOA': 'cae:AudioObjectAcquisition', 'UNT-AOD': 'cae:AudioObjectDelivery', 'UNT-VOA': 'cve:VisualObjectAcquisition', 'UNT-VOD': 'cve:VisualObjectDelivery'}
DTNAME, MISMATCH = {}, []
for f, s in UNITSCH.items():
    acr = s['Header'].rsplit('-V', 1)[0]
    p = BYACR[acr]
    name = re.sub(r'\s*\(UNT-[A-Z0-9]{3}\)', '', p['title'])
    i = cls(name, [GROUP[s['Group']]], function(p), p['link'], 'unit', cid_=cid(name), notation=acr, holder=SCH + 'Units/' + f + '.json',
            matches=[('exactMatch', SAME[acr])] if acr in SAME else [])
    CLASSES[i].update(category=s['Category'], ports=s['ExternalPorts'])
    for n, c in re.findall(r'([A-Z0-9][A-Za-z0-9 \-]*?) \(([A-Z0-9]{3}-[A-Z0-9]{3})-V[0-9.]+\)', p['html']): DTNAME.setdefault(c, n.strip())
    onpage = set(re.findall(r'\(([A-Z0-9]{3}-[A-Z0-9]{3}-V[0-9.]+)\)', p['html']))
    inschema = {d for q in s['ExternalPorts'] for d in q['DataType']}
    if onpage != inschema: MISMATCH.append((acr, sorted(onpage - inschema), sorted(inschema - onpage)))
assert {s['Header'].rsplit('-V', 1)[0] for s in UNITSCH.values()} <= set(BYACR)
# the Units of the media Standards (decided on 2026-11-30: the Standard of the objects specifies its Units): Units of MPAI-UNT's Groups, specified elsewhere
OTHER = [('Audio Object Acquisition', 'CAE-AOA', 'cae:AudioObjectAcquisition', 'CAE-ASM V1.0'), ('Audio Object Delivery', 'CAE-AOD', 'cae:AudioObjectDelivery', 'CAE-ASM V1.0'),
         ('Visual Object Acquisition', 'CVE-VOA', 'cve:VisualObjectAcquisition', 'MPAI-CVE V1.0'), ('Visual Object Delivery', 'CVE-VOD', 'cve:VisualObjectDelivery', 'MPAI-CVE V1.0')]

# ---- 3 values
INDIVIDUALS = []
def vals(vid, name, dfn, src, holder, items):
    cls(name, [], dfn, src, 'value', cid_=vid, holder=holder)
    for v, d, m in items: INDIVIDUALS.append(dict(id=vid + cid(v), name=v, cls=vid, dfn=d, match=m))
CAT = SCH + 'data/UnitMetadata.json#/properties/Category'
CATS = ['Media', 'Space', 'Pointing', 'Weather', 'Health', 'Motion']
for v, d, m in [('Media', 'Objects and scenes - audio, speech, text, visual, LiDAR, RADAR, ultrasound, 3D model, multimodal - Basic or full.', None),
      ('Space', 'The data of the devices that measure the position and the motion.', None), ('Pointing', 'The data of the pointing devices.', None),
      ('Weather', 'The data of the devices that measure the weather.', None), ('Health', 'The data of the devices that measure the health of a person.', None),
      ('Motion', 'The commands to the devices that move a vehicle, and what the devices did.', None)]:
    cls(v + ' Unit', ['Unit'], 'A Unit of the Category ' + v + ': ' + d[0].lower() + d[1:], IDX, 'category', holder=CAT)
for c in CLASSES.values():
    if c.get('category'): c['parents'].append(c['category'] + 'Unit')
vals('PortTechnology', 'Port Technology', 'What a Port of a Unit faces.', SCH + 'data/UnitMetadata.json', SCH + 'data/UnitMetadata.json#/properties/ExternalPorts',
     [('Hardware', 'A device: a sensor, a display, a loudspeaker, an actuator.', None), ('Software', 'The User Agent, a disk or a network.', None)])
BMA = PAGES[46031]['text']
rules = re.findall(r'\n(BMA-[0-9])\n(.+)', BMA)
rules = [r for k, r in enumerate(rules) if r[0] not in [x[0] for x in rules[:k]]]  # the rules table; the later rows with the same numbers are the Conformance tests
assert len(rules) == 9, rules
vals('ActuationSafetyRule', 'Actuation Safety Rule', 'A rule of the Unit, independent of the Module, that the Brake-Motor-Wheel Actuation Unit shall meet; the values are the Implementer\'s.', WEB + 'brake-motor-wheel-unit/', None,
     [(r, flat(t), None) for r, t in rules])

# ---- relations
RELATIONS = []
def rel(rid, name, dom, rng, dfn, src): RELATIONS.append(dict(id=rid, name=name, dom=dom, rng=rng, dfn=dfn, src=src))
rel('partOf', 'is part of', 'Unit', 'PhysicalLayer', 'A Unit is an element of the Physical Layer of a User Agent.', IDX)
rel('physicalLayerOf', 'is the Physical Layer of', 'PhysicalLayer', 'aif:UserAgent', 'The Physical Layer belongs to the User Agent, not to a Module.', IDX)
rel('usedBy', 'is used by', 'Unit', 'aif:UserAgent', 'What a Unit acquires, the User Agent gives to the Ports of the Module through the Controller; what a Unit delivers, the User Agent takes from the Ports of the Module through the Controller. Only the User Agent acts through a Unit.', IDX)
rel('facesDevice', 'faces', 'Unit', 'aif:Device', 'A Unit acquires data from, delivers data to, or acts on a device; a Media Unit also reads from or writes to a disk or a network.', IDX)
rel('describedBy', 'is described by', 'Unit', 'UnitMetadata', 'A Unit has its Unit Metadata.', IDX + '#4')
rel('hasUnitPort', 'has Port', 'Unit', 'UnitPort', 'A Unit has one or more Ports.', SCH + 'data/UnitMetadata.json')
rel('portTechnology', 'has Technology', 'UnitPort', 'PortTechnology', 'A Port is Hardware or Software.', SCH + 'data/UnitMetadata.json')
rel('portDataType', 'carries', 'UnitPort', 'aif:DataType', 'A Port carries one or more Data Types: where a Port carries an object, the Basic Data Type or the full one; the Header of the Data says which.', IDX)
rel('hasSafetyDeclaration', 'has declaration', 'ActuationUnit', 'ActuationSafetyDeclaration', 'An Actuation Unit has an Actuation Safety Declaration.', WEB + 'brake-motor-wheel-unit/')
rel('hasSafeState', 'has safe state', 'ActuationSafetyDeclaration', 'SafeState', 'The declaration states the safe state and the time to reach it.', WEB + 'brake-motor-wheel-unit/')
rel('hasLimits', 'has limits', 'ActuationSafetyDeclaration', 'Limits', 'The declaration states the limits of the vehicle.', WEB + 'brake-motor-wheel-unit/')
rel('hasReArm', 'is re-armed by', 'ActuationSafetyDeclaration', 'ReArm', 'The declaration states how the Unit is re-armed.', WEB + 'brake-motor-wheel-unit/')
rel('hasOverride', 'is overridden by', 'ActuationSafetyDeclaration', 'HumanOverride', 'The declaration states the sources of a human override.', WEB + 'brake-motor-wheel-unit/')
rel('meetsRule', 'meets', 'ActuationUnit', 'ActuationSafetyRule', 'An Actuation Unit meets the safety rules of its page.', WEB + 'brake-motor-wheel-unit/')

OWNED = [('User Agent', 'aif:UserAgent', 'Its Physical Layer is made of Units.'), ('Device', 'aif:Device', 'What a Unit acquires from, delivers to, or acts on.'),
         ('External Port', 'aif:ExternalPort', 'The Ports of a Unit are named ExternalPorts in the Unit Metadata.'), ('Data Type', 'aif:DataType', 'What a Port carries.'),
         ('Metadata', 'aif:Metadata', 'Unit Metadata is a kind of it.')]

FINDINGS = [
    ('Unit Metadata', 'The Header pattern of UnitMetadata.json admitted only UNT- Headers, so the Units that MPAI-CVE V1.0 specifies (CVE-VOA-V1.0, CVE-VOD-V1.0), whose Metadata are of this schema, did not validate. The pattern now admits the Header of any Standard.'),
    ('Units of the media Standards', 'Audio Object Acquisition and Delivery are specified by CAE-ASM (CAE-AOA, CAE-AOD) and Visual Object Acquisition and Delivery by MPAI-CVE (CVE-VOA, CVE-VOD): the Standard of the objects specifies its Units (decided on 2026-11-30); their UNT pages point to them and MPAI-UNT no longer has their schemas. Their classes are kinds of the Acquisition and Delivery Units of this ontology, which owns the Unit classes.'),
    ('Chapters', 'MPAI-UNT V1.0 is one page (Introduction, Basic and full Data Types, The Units, Syntax, Conformance Testing) and the 20 Unit pages; it has no Scope, Definitions or References. A draft page "MPAI-UNT V1.0" (46075) sits under MPAI-UNT.'),
] + [('Ports of ' + a, 'The Data Types of the page and of the schema differ: only on the page ' + (', '.join(x) or 'none') + '; only in the schema ' + (', '.join(y) or 'none') + '.') for a, x, y in MISMATCH]


def t(x): return f'<{x}>' if x.startswith('http') else (x if ext(x) else f'unt:{x}')

def ttl():
    q = lambda s: '"' + s.replace('\\', '\\\\').replace('"', '\\"') + '"@en'
    lit = lambda s: '"' + s.replace('\\', '\\\\').replace('"', '\\"') + '"'
    src = lambda s: f'<{s}>' if s.startswith('http') else q(s)
    out = [f'@prefix unt: <{BASE}> .'] + [f'@prefix {k}: <{v}> .' for k, v in EXT.items()] + ['@prefix owl: <http://www.w3.org/2002/07/owl#> .', '@prefix rdfs: <http://www.w3.org/2000/01/rdf-schema#> .',
           '@prefix skos: <http://www.w3.org/2004/02/skos/core#> .', '@prefix dcterms: <http://purl.org/dc/terms/> .', '',
           f'<{BASE[:-1]}> a owl:Ontology ; rdfs:label "Ontology of MPAI-UNT V1.0"@en ; owl:versionIRI <{BASE[:-1]}> ; owl:versionInfo "1.0" ;',
           '    ' + ' ; '.join(f'owl:imports <{EXT[k][:-1]}>' for k in IMPORTED) + ' ;',
           f'    dcterms:source <{IDX}> ; rdfs:comment "Specified by MPAI-UNT V1.0, chapter Ontology. It imports the ontology of MPAI-AIF V3.0; SOSA terms and the Units of CAE-ASM and MPAI-CVE are referenced by their identifiers. Every element has its source."@en .', '']
    for c in CLASSES.values():
        L = [f'unt:{c["id"]} a owl:Class ; rdfs:label {q(c["name"])} ; skos:definition {q(c["dfn"])} ; dcterms:source {src(c["src"])}'] + [f'rdfs:subClassOf {t(p)}' for p in c['parents']]
        if c['notation']: L.append(f'skos:notation {lit(c["notation"])}')
        if c['holder']: L.append(f'rdfs:seeAlso <{c["holder"]}>')
        L += [f'skos:{p} {t(o)}' for p, o in c['matches']]
        out.append(' ;\n    '.join(L) + ' .')
    out.append('')
    for r in RELATIONS:
        L = [f'unt:{r["id"]} a owl:ObjectProperty ; rdfs:label {q(r["name"])} ; skos:definition {q(r["dfn"])} ; dcterms:source {src(r["src"])}']
        if r['dom']: L.append(f'rdfs:domain {t(r["dom"])}')
        if r['rng']: L.append(f'rdfs:range {t(r["rng"])}')
        out.append(' ;\n    '.join(L) + ' .')
    out.append('')
    for i in INDIVIDUALS:
        L = [f'unt:{i["id"]} a owl:NamedIndividual, unt:{i["cls"]} ; rdfs:label {q(i["name"])} ; skos:notation {lit(i["name"])} ; skos:definition {q(i["dfn"])}']
        if i['match']: L.append(f'skos:closeMatch {t(i["match"])}')
        out.append(' ;\n    '.join(L) + ' .')
    return '\n'.join(out) + '\n'


def chapter():
    e = html.escape
    name = {c['id']: c['name'] for c in CLASSES.values()}
    def words(n): return re.sub(r'(?<=[a-z])(?=[A-Z])', ' ', n)
    def nm(x):
        if x is None: return 'any'
        if ext(x):
            p, n = x.split(':', 1)
            if p == 'sosa': return f'<a href="{e(ref(x))}">SOSA: {e(n)}</a>'
            return f'<a href="{EXTWEB[p][1]}">{EXTWEB[p][0]}: {e(words(n))}</a>'
        return e(name.get(x, x))
    def src(s):
        if not s.startswith('http'): return e(s)
        if s.startswith(IDX): return f'<a href="{e(s)}">MPAI-UNT V1.0</a>'
        if s.startswith(WEB): return f'<a href="{e(s)}">{e(name.get(next((c["id"] for c in CLASSES.values() if c["src"] == s and c["group"] == "unit"), ""), s.rstrip("/").split("/")[-1].replace("-", " ").title()))}</a>'
        return f'<a href="{e(s)}">{e(s.rstrip("/").split("/")[-1].replace(".json", ""))}</a>'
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
    def ports(c):
        out = []
        for d in ('Input', 'Output'):
            ds = []
            for q in c['ports']:
                if q['Direction'] == d:
                    for x in q['DataType']:
                        k = x.rsplit('-V', 1)[0]
                        if k not in ds: ds.append(k)
            out.append(f'<em>{d}</em>: ' + ', '.join(e(f'{DTNAME.get(k, k)} ({k})') for k in ds))
        return '<br/>'.join(out)
    units = sorted((c for c in CLASSES.values() if c['group'] == 'unit'), key=lambda c: (CATS.index(c['category']), ['Acquisition', 'Delivery', 'Actuation'].index(c['parents'][0].replace('Unit', '')), c['name']))
    parts = ['<p>MPAI-UNT V1.0 specifies the ontology of Table 1 to Table 6: its Terms, its Units with their Group (Acquisition, Delivery, Actuation), their Category and the Data Types of their Ports, the relations, the values of its schemas and the safety rules of an Actuation Unit. '
             'Every element has a definition and the source of that definition in this Technical Specification.</p>',
             '<p>A Unit is an element of the Physical Layer of a User Agent: it acquires data from the real world (Acquisition), delivers data to it (Delivery) or acts on it and answers (Actuation). '
             f'A Unit is not an AIM. The User Agent, the Device, the Port, the Data Type and the Metadata are those of MPAI-AIF V3.0: this ontology imports the <a href="{EXTWEB["aif"][1]}">ontology of MPAI-AIF</a> (Table 5). '
             'An Acquisition Unit is close to a Sensor, an Actuation Unit to an Actuator, the Physical Layer to a Platform of the <a href="https://www.w3.org/TR/vocab-ssn/">SOSA ontology</a> of the W3C, given by their identifiers. '
             f'The Units that CAE-ASM and MPAI-CVE also specify are given by the identifiers of their ontologies.</p>',
             f'<p>The ontology in OWL is at <a href="{BASE[:-1]}.owl">{BASE[:-1]}.owl</a> (RDF/XML) and, the same in Turtle, at <a href="{BASE[:-1]}.ttl">{BASE[:-1]}.ttl</a>; '
             'this page and those files say the same thing. Other Standards reference its elements by their identifiers, which begin with ' + e(BASE) + '.</p>']
    parts.append(table('Table 1 – The Terms and the Categories', ['Class', 'Is a', 'Definition', 'Source', 'Close to'], [row(c) for c in order('term')] + [row(c) for c in sorted((c for c in CLASSES.values() if c['group'] == 'category'), key=lambda c: CATS.index(c['name'][:-5]))]))
    parts.append(table('Table 2 – The Units', ['Unit', 'Is a', 'Category', 'Function', 'Data Types at its Ports', 'Same as'],
                       [[f'{src(c["src"])} ({e(c["notation"])})', nm(c['parents'][0]) + ', ' + nm(c['parents'][1]), e(c['category']), e(c['dfn']), ports(c), '; '.join(nm(o) for _, o in c['matches'])] for c in units]))
    parts.append(table('Table 3 – The relations', ['Relation', 'From', 'To', 'Definition', 'Source'], [[e(r['name']), nm(r['dom']), nm(r['rng']), e(r['dfn']), src(r['src'])] for r in RELATIONS]))
    parts.append(table('Table 4 – The values and the safety rules', ['Value', 'Is a', 'Definition'], [[e(i['name']), nm(i['cls']), e(i['dfn'])] for i in INDIVIDUALS]))
    parts.append(table('Table 5 – The terms MPAI-UNT uses that other Standards own', ['Term', 'Owner', 'In MPAI-UNT'], [[e(a), nm(b), e(d)] for a, b, d in OWNED]))
    parts.append(table('Table 6 – What the ontology found', ['Element', 'Finding'], [[e(a), e(b)] for a, b in FINDINGS]))
    return '\n'.join(parts)


if __name__ == '__main__':
    ids = list(CLASSES) + [r['id'] for r in RELATIONS] + [i['id'] for i in INDIVIDUALS]
    assert len(ids) == len(set(ids)), sorted({i for i in ids if ids.count(i) > 1})
    ok = lambda x: x is None or x in CLASSES or ext(x)
    assert all(ok(p) for c in CLASSES.values() for p in c['parents'] + [o for _, o in c['matches']]) and all(ok(r['dom']) and ok(r['rng']) for r in RELATIONS)
    text = ttl()
    g = rdflib.Graph().parse(data=text, format='turtle')
    open(os.path.join(HERE, 'unt.ttl'), 'w', encoding='utf-8', newline='\n').write(text)
    open(os.path.join(HERE, 'unt.owl'), 'w', encoding='utf-8', newline='\n').write(g.serialize(format='pretty-xml'))
    open(os.path.join(HERE, 'unt-ontology.html'), 'w', encoding='utf-8', newline='\n').write(chapter())
    print(len(CLASSES), 'classes,', len(RELATIONS), 'relations,', len(INDIVIDUALS), 'values;', len(g), 'triples')
    print('port mismatches:', MISMATCH)
