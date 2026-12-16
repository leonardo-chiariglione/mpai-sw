r"""The ontology of CAV-TEC V2.0 (2026-11-29; request: "CAV is a different story. it specifies an Ontology, but it should reference ontologies from other standards. maybe it
should be better to find ontologies for OSD and PAF, then do CAV").

One list of elements gives the OWL file - cav.owl in RDF/XML, cav.ttl the same in Turtle - and the HTML of the chapter "Ontology", so that they say the same thing.

CAV-TEC V2.0 references MPAI-AIF V3.0, MPAI-OSD V1.5, MPAI-PAF V1.6 and MPAI-PTF V1.0, whose ontologies exist: this one imports them and uses their elements
- the Objects, Scenes, Space-Time, Spatial Attitude, Point of View, Path and Trajectory of OSD, the Portable Avatar the Human-CAV Interaction answers with (PAF), the
Data Exchange Metadata (PTF), the AIM (AIF) - and defines what is CAV-TEC's, from three sources:
  1 the Definitions of CAV-TEC V2.0 (read into sources\cav-pages.json on 2026-11-29);
  2 its 40 Data Types (their pages and schemas); the Data Types that are lists of identifiers give values;
  3 the domain of automobile driving of M3332 (Access\CAV\Ontology\automobile.ttl, N-54): its 140 elements, each with its source, of which this ontology keeps those
    that CAV-TEC V2.0 holds (a field or value of its schemas, or the Vienna signs and rules of its Traffic Rules) and the classes that group them; those it has no
    place for are listed in the chapter as gaps for the next version, not defined here. Its synonyms (Open English WordNet 2024, CC BY 4.0, attributed) and the
    phrases a passenger uses (skos:hiddenLabel) are kept. The 302 signs, rules and behaviours of automobile.ttl are the content of a Traffic Rules instance, not
    the vocabulary of the Standard: they stay there.

    python ontologies/CAV2/V2.0/make_cav_ontology.py      -> beside it: cav.owl, cav.ttl and cav-ontology.html (the chapter's content)
"""
import html, json, os, re
import rdflib
from rdflib.namespace import RDF, RDFS, OWL, SKOS, DCTERMS

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, '..', '..', '..', '..'))
HOST = 'https://ontologies.mpai.community'
BASE = HOST + '/CAV2/V2.0/cav#'
EXT = {'osd': HOST + '/OSD/V1.5/osd#', 'paf': HOST + '/PAF/V1.6/paf#', 'ptf': HOST + '/PTF/V1.0/ptf#', 'aif': HOST + '/AIF/V3.0/aif#'}
WEB = 'https://mpai.community/standards/mpai-cav/tec/v2-0/'
DEF, DT, AIMS = WEB + 'definitions/', WEB + 'data-types/', WEB + 'ai-modules/'
SCH = 'https://services.mpai.community/schemas/CAV2/V2.0/data/'
M3332 = 'https://raw.githubusercontent.com/leonardo-chiariglione/mpai-sw/main/Access/CAV/Ontology/automobile.ttl'
CHOICE = 'MPAI choice'

PAGES = {p['slug']: p for p in json.load(open(os.path.join(HERE, 'sources', 'cav-pages.json'), encoding='utf-8'))['pages']}
DEFTXT = json.load(open(os.path.join(HERE, 'sources', 'cav-pages.json'), encoding='utf-8'))['definitions'].replace('‑', '-').split('\n')
SCHEMAS = {f[:-5]: json.load(open(os.path.join(ROOT, 'Services', 'schemas', 'CAV2', 'V2.0', 'data', f), encoding='utf-8'))
           for f in os.listdir(os.path.join(ROOT, 'Services', 'schemas', 'CAV2', 'V2.0', 'data')) if f.endswith('.json')}

def ext(x): return isinstance(x, str) and ':' in x and x.split(':')[0] in EXT
def ref(x): return EXT[x.split(':')[0]] + x.split(':', 1)[1] if ext(x) else BASE + x
def clean(t): return re.sub(r'\s+', ' ', t.split('1 Definition')[-1] if '1 Definition' in t else t).strip().replace('‑', '-')

def d(head, sub=None):
    """The definition of a term of the Definitions page: the line after the term (or after '- sub' under it)."""
    lines = [l.strip() for l in DEFTXT]
    i = lines.index(head)
    if sub is None: return lines[i + 1]
    for j in range(i + 2, len(lines)):
        if lines[j] == '- ' + sub: return lines[j + 1]
        if j > i + 2 and not lines[j].startswith('- ') and not lines[j - 1].startswith('- '): break
    raise KeyError((head, sub))

# ---- classes: (id, name, parents, definition, source, holder, notation, extra)   extra: dict of alt, hidden, seeAlso, quote, locator
CLASSES = []
def cls(cid, name, parents, dfn, src, holder=None, notation=None, **extra):
    CLASSES.append((cid, name, list(parents), dfn, src, holder, notation, extra))

# 1 THE DEFINITIONS OF CAV-TEC V2.0
cls('CAV', 'Connected Autonomous Vehicle', [], re.sub(r'^\(CAV\)\s*', '', d('Connected Autonomous Vehicle')), DEF, None, 'CAV')
cls('EgoCAV', 'Ego CAV', ['osd:Object'], d('Connected Autonomous Vehicle', 'Ego'), DEF)
cls('CAVEnvironment', 'CAV Environment', ['osd:DigitalRepresentation'], d('Connected Autonomous Vehicle', 'Environment'), DEF)
cls('CAVCentre', 'CAV Centre', ['osd:CentrePoint'], d('Connected Autonomous Vehicle', 'Centre'), DEF)
cls('Subsystem', 'Subsystem', ['aif:AIM'], d('Subsystem') + ' Each is an AIM of the CAV Module.', DEF)
cls('MotionActuationSubsystem', 'Motion Actuation Subsystem', ['Subsystem'], d('Motion Actuation Subsystem'), DEF, None, 'MAS')
cls('HumanCAVInteraction', 'Human-CAV Interaction', ['Subsystem'], 'The CAV Subsystem that is the CAV\'s interface with the humans: it hears what they say and sees them, answers them, and speaks for the CAV with a Portable Avatar.', AIMS + 'human-cav-interaction/', None, 'HCI')
cls('EnvironmentSensingSubsystem', 'Environment Sensing Subsystem', ['Subsystem'], 'The CAV Subsystem that senses the environment with the Environment Sensing Technologies and produces the Basic Environment Descriptors.', CHOICE + ': named by the Definitions (Environment Sensing Technology, Subsystem), described on its AIM page', None, 'ESS')
cls('AutonomousMotionSubsystem', 'Autonomous Motion Subsystem', ['Subsystem'], 'The CAV Subsystem that plans the Route, Path and Trajectory of the CAV from the Full Environment Descriptors and instructs the Motion Actuation Subsystem.', CHOICE + ': named by the Definitions (AMS-HCI and AMS-MAS Message, Remote AMS), described on its AIM page', None, 'AMS')
cls('RemoteSubsystem', 'Remote Subsystem', ['Subsystem'], d('Remote') + ' (Remote AMS, Remote HCI).', DEF)
cls('Brake', 'Brake', [], d('Brake'), DEF)
cls('Motor', 'Motor', [], d('Motor'), DEF)
cls('Wheel', 'Wheel', [], 'A wheel of the CAV, steered by a command of the Motion Actuation Subsystem.', page := WEB + 'data-types/wheel-command/')
cls('EnvironmentSensingTechnology', 'Environment Sensing Technology', [], re.sub(r'^\(EST\)\s*', '', d('Environment Sensing Technology')), DEF, None, 'EST')
cls('InertialMeasurementUnit', 'Inertial Measurement Unit', [], d('Inertial Measurement Unit'), DEF, None, 'IMU')
cls('DecisionHorizon', 'Decision Horizon', [], d('Decision Horizon'), DEF)
cls('Goal', 'Goal', ['osd:SpatialAttitude'], d('Goal'), DEF)
cls('Pose', 'Pose', ['osd:PointOfView'], d('Pose'), DEF)
cls('Shape', 'Shape', [], d('Shape'), DEF)
cls('Acceleration', 'Acceleration', [], d('Acceleration'), DEF)
cls('CoordinateAcceleration', 'Coordinate Acceleration', ['Acceleration'], d('Acceleration', 'Coordinate'), DEF)
cls('ProperAcceleration', 'Proper Acceleration', ['Acceleration'], d('Acceleration', 'Proper'), DEF)
cls('Latitude', 'Latitude', [], d('Latitude'), DEF)
cls('Longitude', 'Longitude', [], d('Longitude'), DEF)
cls('Traffic', 'Traffic', [], d('Traffic'), DEF)
cls('CAVAware', 'CAV-Aware Entity', [], d('Connected Autonomous Vehicle', 'Aware'), DEF)
cls('RoadsideUnit', 'Roadside Unit', ['CAV'], d('Roadside Unit'), DEF)
cls('DataAttribute', 'Data Attribute', [], 'An attribute of a Data instance: Accuracy, Authorisation, Legality, Privacy, Reliability, Representativity or Security.', CHOICE + ': the common class of the attributes of Data instances the Definitions define')
for name in ['Accuracy', 'Authorisation', 'Legality', 'Privacy', 'Reliability', 'Representativity', 'Security']:
    cls('Attribute' + name, name, ['DataAttribute'], d(name), DEF)
cls('EnvironmentDescriptors', 'Environment Descriptors', [], d('Environment Descriptors'), DEF)

# 2 THE DATA TYPES: one class each (named as the Data Type; "Data Type" added to the identifier where a concept of the domain has the same name)
M3332_IDS = set()
g = rdflib.Graph().parse(os.path.join(ROOT, 'Access', 'CAV', 'Ontology', 'automobile.ttl'), format='turtle')
AUTO = rdflib.Namespace(M3332 + '#')
for s in set(g.subjects(RDF.type, OWL.Class)) | set(g.subjects(RDF.type, OWL.NamedIndividual)):
    if str(s).startswith(str(AUTO)) and (s, SKOS.prefLabel, None) in g: M3332_IDS.add(str(s)[len(str(AUTO)):])
CORE = {c[0] for c in CLASSES}
DTYPES = {}                                    # schema name -> class id
PARENT = {'BasicEnvironmentDescriptors': ['EnvironmentDescriptors'], 'FullEnvironmentDescriptors': ['EnvironmentDescriptors'], 'Trajectory': ['osd:Trajectory'],
          'GNSSObject': ['osd:DataObject'], 'ESSSceneDescriptors': [], 'TrafficSignObjects': [], 'Alert': []}
for slug, p in sorted(PAGES.items()):
    schema = p['syntax'][0].split('/')[-1][:-5] if p['syntax'] else None
    if not schema: continue
    cid = schema + 'DataType' if schema in M3332_IDS or schema in CORE else schema
    DTYPES[schema] = cid
    h = (SCHEMAS[schema].get('properties', {}).get('Header', {}) or {}).get('const')
    cls(cid, p['title'].split(' – ')[-1].split(' - ')[-1].strip() if p['title'] else schema, PARENT.get(schema, []), clean(p['definition']), DT + slug + '/', SCH + schema + '.json', h.rsplit('-V', 1)[0] if h else None)
cls('VehicleResponseVocabulary', 'Vehicle Response Vocabulary', [], 'What a vehicle does when it is commanded - dead time, rise time, the value it settles at, for each surface and speed - as its schema describes it.', CHOICE + ': a schema with no page', SCH + 'VehicleResponseVocabulary.json', 'CAV-VRV')
DTYPES['VehicleResponseVocabulary'] = 'VehicleResponseVocabulary'

# the Data Types that are lists of identifiers give values
INDIVIDUALS = []
def values_of(schema):
    s = SCHEMAS[schema]
    def walk(n):
        if isinstance(n, dict):
            if 'enum' in n and all(isinstance(x, str) for x in n['enum']) and len(n['enum']) > 2: return n['enum']
            for v in n.values():
                r = walk(v)
                if r: return r
        elif isinstance(n, list):
            for v in n:
                r = walk(v)
                if r: return r
    return walk(s) or []
IDLISTS = ['AMSAlertMessageIDs', 'BrakeStates', 'FailureIDs', 'MotorStates', 'RouteCommandIDs', 'RouteEnvironmentIDs', 'VehicleTypes', 'WheelStates']
HOLDER_TO_M3332 = {}                           # "CAV2/X.json=Value" -> M3332 element id
for s, p, o in g.triples((None, AUTO.mpaiHolder, None)):
    HOLDER_TO_M3332.setdefault(str(o), str(s)[len(str(AUTO)):])
REUSED = {}                                    # M3332 id -> extra Data Type classes it is a value of
for schema in IDLISTS:
    for v in values_of(schema):
        key = f'CAV2/{schema}.json={v}'
        if key in HOLDER_TO_M3332:
            REUSED.setdefault(HOLDER_TO_M3332[key], []).append(DTYPES[schema]); continue
        vid = schema[:-1] if schema.endswith('s') else schema
        vid = re.sub(r'[^A-Za-z0-9]', '', vid + '_' + v.title().replace(' ', ''))
        INDIVIDUALS.append(dict(id=vid, name=v, classes=[DTYPES[schema]], d=f'The value "{v}" of {schema}.', src=DT + [sl for sl, p in PAGES.items() if p['syntax'] and p['syntax'][0].endswith('/' + schema + '.json')][0] + '/',
                                holder=SCH + schema + '.json', extra={}))

# the Entitlements CAV-TEC defines (page AMS Alert Message IDs; PTF Instance Credential Entitlements)
for vid, nm_, what in (('EntitlementCAVAlertAmbulance', 'CAV-ALERT-AMBULANCE', 'Ambulance'), ('EntitlementCAVAlertPolice', 'CAV-ALERT-POLICE', 'Police'),
                        ('EntitlementCAVAlertAuthority', 'CAV-ALERT-AUTHORITY', 'Authority'), ('EntitlementCAVAlertHealth', 'CAV-ALERT-HEALTH', 'Health'), ('EntitlementCAVAlertEvacuation', 'CAV-ALERT-EVACUATION', 'Evacuation')):
    INDIVIDUALS.append(dict(id=vid, name=nm_, classes=['ptf:Entitlement'], d=f'The Entitlement to send an AMS Alert with the value {what}' + (', with a Priority Request.' if what in ('Ambulance', 'Police') else '.'), src=DT + 'ams-alert-message-ids/', holder=None, extra={}))

# 3 THE DOMAIN OF M3332: the elements CAV-TEC V2.0 holds, and the classes that group them
def holders(s): return [str(o) for o in g.objects(s, AUTO.mpaiHolder)]
def held(s): return any(h.startswith(('CAV2/', 'SIGN:', 'RULE:')) for h in holders(s))
TO_OSD = {'OfflineMap': 'osd:OfflineMapObject', 'PointOfView': 'osd:PointOfView'}
ALIAS = {'Human': 'HumanCAVInteraction'}         # M3332's "Human-CAV Interaction" is the Subsystem of the Definitions
DEFINED_HERE = {'CAVAwareEntity': None}
elements = {}
for s in g.subjects(SKOS.prefLabel, None):
    if not str(s).startswith(str(AUTO)): continue
    eid = str(s)[len(str(AUTO)):]
    eid = ALIAS.get(eid, eid)
    kind = 'I' if (s, RDF.type, OWL.NamedIndividual) in g else 'C'
    parents = [ALIAS.get(str(o)[len(str(AUTO)):], str(o)[len(str(AUTO)):]) if str(o).startswith(str(AUTO)) else str(o) for o in g.objects(s, RDFS.subClassOf)] if kind == 'C' else \
              [str(o)[len(str(AUTO)):] for o in g.objects(s, RDF.type) if str(o).startswith(str(AUTO))]
    src = next(iter(g.objects(s, AUTO.source)), None)
    elements[eid] = dict(id=eid, kind=kind, label=str(next(g.objects(s, SKOS.prefLabel))), d=str(next(iter(g.objects(s, SKOS.definition)), '')),
                         parents=parents, held=held(s), holders=holders(s), gap=str(next(iter(g.objects(s, AUTO.mpaiGap)), '')),
                         choice=str(next(iter(g.objects(s, AUTO.mpaiChoice)), '')), src=str(src)[len(str(AUTO)) + 4:] if src is not None else '',
                         loc=str(next(iter(g.objects(s, AUTO.sourceLocator)), '')), quote=str(next(iter(g.objects(s, AUTO.sourceQuote)), '')),
                         alt=sorted(str(o) for o in g.objects(s, SKOS.altLabel)), lay=sorted(str(o) for o in g.objects(s, AUTO.layPhrase)),
                         seeAlso=sorted(str(o) for o in g.objects(s, RDFS.seeAlso)), area=str(next(iter(g.objects(s, DCTERMS.subject)), '')))
# keep: held elements, and the classes above them; AUTOMATION and the unheld are gaps
keep = {e for e, x in elements.items() if (x['held'] or e in CORE) and e not in TO_OSD}
changed = True
while changed:
    changed = False
    for e in list(keep):
        for p in elements[e]['parents']:
            if p in elements and p not in keep and p not in TO_OSD and not elements[p]['held']:
                keep.add(p); changed = True
GAPS = [x for e, x in elements.items() if e not in keep and e not in TO_OSD]
SRCURL = {}
for s in g.subjects(RDF.type, AUTO.Source):
    SRCURL[str(s)[len(str(AUTO)) + 4:]] = (str(next(g.objects(s, DCTERMS.title))), str(next(g.objects(s, DCTERMS.identifier))).split(' ')[0])
def m3332_src(x):
    t, u = SRCURL.get(x['src'], ('', ''))
    if x['src'] == 'CAVDEF': return DEF
    if x['src'] == 'MPAI' or not x['src']: return CHOICE + (': ' + x['choice'] if x['choice'] else '')
    return u if u.startswith('http') else t
for e in sorted(keep, key=lambda e: list(elements).index(e)):
    x = elements[e]
    parents = [TO_OSD.get(p, p) for p in x['parents'] if (p in keep or p in TO_OSD)] if x['kind'] == 'C' else []
    if x['kind'] == 'C' and e in CORE:         # a term of the Definitions M3332 also has: one element - the Definition of CAV-TEC, with M3332's words and holders
        k = [c[0] for c in CLASSES].index(e); c = CLASSES[k]
        CLASSES[k] = (c[0], c[1], c[2] + [p for p in parents if p not in c[2] and p != e], c[3], c[4], c[5], c[6],
                      dict(c[7], alt=x['alt'], hidden=x['lay'], seeAlso=x['seeAlso'], holders=x['holders'], gap=x['gap']))
    elif x['kind'] == 'C':
        cls(e, x['label'], parents, x['d'], m3332_src(x), None, None, alt=x['alt'], hidden=x['lay'], seeAlso=x['seeAlso'], quote=x['quote'], locator=x['loc'], holders=x['holders'], gap=x['gap'])
    else:
        INDIVIDUALS.append(dict(id=e, name=x['label'], classes=[p for p in x['parents'] if p in keep] + REUSED.get(e, []), d=x['d'], src=m3332_src(x), holder=None,
                                extra=dict(alt=x['alt'], hidden=x['lay'], seeAlso=x['seeAlso'], quote=x['quote'], locator=x['loc'], holders=x['holders'], gap=x['gap'])))

# ---- relations
RELATIONS = []
def rel(rid, name, dom, rng, dfn, src, holder=None): RELATIONS.append((rid, name, dom, rng, dfn, src, holder))
rel('hasSubsystem', 'has Subsystem', 'CAV', 'Subsystem', 'A CAV is made of its Subsystems: HCI, ESS, AMS and MAS.', DEF)
rel('answersWith', 'answers with', 'HumanCAVInteraction', 'paf:PortableAvatar', 'The Human-CAV Interaction renders what the CAV says as speech, text and a face: a Portable Avatar, to the passengers.', AIMS + 'human-cav-interaction/')
rel('senses', 'senses with', 'EnvironmentSensingSubsystem', 'EnvironmentSensingTechnology', 'The Environment Sensing Subsystem senses the environment with Environment Sensing Technologies: Audio, LiDAR, RADAR, Ultrasound, Visual, Offline Map.', DEF)
rel('recognisesItselfAs', 'recognises itself as', 'CAV', 'EgoCAV', 'The Ego CAV is the Object in the Environment that the CAV recognises as being itself.', DEF)
rel('extendsDescriptors', 'extends', DTYPES['FullEnvironmentDescriptors'], DTYPES['BasicEnvironmentDescriptors'], 'The Full Environment Descriptors extend the Basic Environment Descriptors of the Ego CAV with elements provided by other CAVs in range and CAV-Aware entities, the CAV State, and the Road State.', DEF)
rel('includesState', 'includes', DTYPES['FullEnvironmentDescriptors'], None, 'The Full Environment Descriptors include the CAV State and the Road State.', DEF)
rel('goalOf', 'is planned for the end of', 'Goal', 'DecisionHorizon', 'A Goal is the Spatial Attitude planned to be reached at the end of a Decision Horizon.', DEF)
rel('hasAttribute', 'has attribute', None, 'DataAttribute', 'A Data instance has the attributes the Definitions define.', DEF)
rel('representsConcept', 'represents', None, None, 'A Data Type of CAV-TEC holds a concept of the domain (a field or a value of its schema).', CHOICE + ': from the holders of the domain elements of M3332', None)
for r in g.subjects(RDF.type, OWL.ObjectProperty):
    if not str(r).startswith(str(AUTO)): continue
    rid = str(r)[len(str(AUTO)):]
    dom = [str(o)[len(str(AUTO)):] for o in g.objects(r, RDFS.domain) if str(o).startswith(str(AUTO))]
    rng = [str(o)[len(str(AUTO)):] for o in g.objects(r, RDFS.range) if str(o).startswith(str(AUTO))]
    ok = lambda xs: [TO_OSD.get(x, x) for x in xs if x in keep or x in TO_OSD]
    if (dom and not ok(dom)) or (rng and not ok(rng)): continue
    src = next(iter(g.objects(r, AUTO.source)), None)
    s = str(src)[len(str(AUTO)) + 4:] if src is not None else ''
    rel(rid, str(next(iter(g.objects(r, RDFS.label)), rid)), (ok(dom) or [None])[0], (ok(rng) or [None])[0], str(next(iter(g.objects(r, SKOS.definition)), '')),
        DEF if s == 'CAVDEF' else (SRCURL.get(s, ('', ''))[1] if SRCURL.get(s, ('', ''))[1].startswith('http') else (SRCURL.get(s, ('', ''))[0] or CHOICE)))
RELS = {r[0] for r in RELATIONS}
IND = {i['id'] for i in INDIVIDUALS}
KNOWN = {c[0] for c in CLASSES}
ASSERT = []
for s, p, o in g:
    if str(p).startswith(str(AUTO)) and str(s).startswith(str(AUTO)) and str(o).startswith(str(AUTO)):
        si, pi, oi = (str(x)[len(str(AUTO)):] for x in (s, p, o))
        si, oi = ALIAS.get(si, si), ALIAS.get(oi, oi)
        if pi in RELS and si in IND | KNOWN and oi in IND | KNOWN: ASSERT.append((si, pi, oi))
# the Data Types that hold a concept of the domain (from M3332's holders)
REPRESENTS = []
for c in CLASSES:
    for h in c[7].get('holders', []):
        m = re.match(r'CAV2/([A-Za-z0-9]+)\.json', h)
        if m and m.group(1) in DTYPES and (DTYPES[m.group(1)], c[0]) not in REPRESENTS: REPRESENTS.append((DTYPES[m.group(1)], c[0]))
# what the Data Types take from the Standards CAV-TEC references (their schemas' $ref)
REQUIRES = []
for schema, cid in DTYPES.items():
    txt = json.dumps(SCHEMAS[schema])
    for std, name in sorted(set(re.findall(r'(?:schemas\.mpai\.community|services\.mpai\.community/schemas)/([A-Z0-9]+)/V[0-9.]+/data/([A-Za-z0-9]+)\.json', txt))):
        target = {'OSD': 'osd:' + name.replace('3DModel', 'ThreeDModel'), 'PTF': 'ptf:' + name}.get(std)
        if target: REQUIRES.append((cid, target))

FINDINGS = [
    ('Concepts of the domain CAV-TEC V2.0 has no place for', 'From M3332, not defined here, proposals for the next version: ' + '; '.join(f'{x["label"]}' for x in GAPS) + '. M3332 gives each with its source and the reason.'),
    ('Terms of two Standards', 'LiDAR, RADAR, Ultrasound, Offline Map, Scene Descriptors and Data are defined by CAV-TEC V2.0 and by MPAI-OSD V1.5 (CAV-TEC adds the physical ranges of the sensors). One owner: this ontology uses those of MPAI-OSD.'),
    ('Vehicle Response Vocabulary', 'The schema VehicleResponseVocabulary.json has no page.'),
    ('Attributes', 'CAV-Aware and Remote are defined as attributes; CAV-Aware Entity is here a class of equipment that has some of the capabilities of a CAV without being one. A Roadside Unit, like an intelligent traffic signal, is a CAV (definition of CAV, 2026-12-09): here a Roadside Unit is a subclass of CAV.'),
]


def t(x, p='cav'): return x if ext(x) else f'{p}:{x}'

def ttl():
    out = [f'@prefix cav: <{BASE}> .'] + [f'@prefix {k}: <{v}> .' for k, v in EXT.items()] + ['@prefix owl: <http://www.w3.org/2002/07/owl#> .', '@prefix rdfs: <http://www.w3.org/2000/01/rdf-schema#> .',
           '@prefix skos: <http://www.w3.org/2004/02/skos/core#> .', '@prefix dcterms: <http://purl.org/dc/terms/> .', '',
           f'<{BASE[:-1]}> a owl:Ontology ; rdfs:label "Ontology of CAV-TEC V2.0"@en ; owl:versionIRI <{BASE[:-1]}> ; owl:versionInfo "2.0" ;',
           '    ' + ' ; '.join(f'owl:imports <{v[:-1]}>' for v in EXT.values()) + ' ;',
           f'    dcterms:source <{WEB}> ; rdfs:comment "Specified by CAV-TEC V2.0, chapter Ontology. It imports the ontologies of MPAI-AIF V3.0, MPAI-OSD V1.5, MPAI-PAF V1.6 and MPAI-PTF V1.0. Every element has its source; elements marked MPAI choice say why. Contains synonyms from Open English WordNet 2024 (CC BY 4.0, Princeton WordNet and the Open English WordNet team)."@en .', '']
    def q(s): return '"' + s.replace('\\', '\\\\').replace('"', '\\"') + '"@en'
    def lit(s): return '"' + s.replace('\\', '\\\\').replace('"', '\\"') + '"'
    def src(s): return f'<{s}>' if s.startswith('http') else q(s)
    def extra(x):
        r = [f'skos:altLabel {q(a)}' for a in x.get('alt', [])] + [f'skos:hiddenLabel {q(a)}' for a in x.get('hidden', [])] + [f'rdfs:seeAlso <{a}>' for a in x.get('seeAlso', [])]
        if x.get('quote'): r.append(f'skos:scopeNote {q(x["locator"] + ": " + x["quote"] if x.get("locator") else x["quote"])}')
        return r
    reps = {}
    for a, b in REPRESENTS: reps.setdefault(a, []).append(b)
    reqs = {}
    for a, b in REQUIRES: reqs.setdefault(a, []).append(b)
    for c, name, parents, dfn, s, h, n, x in CLASSES:
        lines = [f'cav:{c} a owl:Class ; rdfs:label {q(name)} ; skos:definition {q(dfn)} ; dcterms:source {src(s)}'] + [f'rdfs:subClassOf {t(p)}' for p in parents]
        if n: lines.append(f'skos:notation {lit(n)}')
        if h: lines.append(f'rdfs:seeAlso <{h}>')
        lines += extra(x) + [f'skos:related cav:{o}' for o in reps.get(c, [])] + [f'dcterms:requires {t(o)}' for o in reqs.get(c, [])]
        lines += [f'cav:{p} cav:{o}' for s_, p, o in ASSERT if s_ == c]
        out.append(' ;\n    '.join(lines) + ' .')
    out.append('')
    for rid, name, dom, rng, dfn, s, h in RELATIONS:
        lines = [f'cav:{rid} a owl:ObjectProperty ; rdfs:label {q(name)} ; skos:definition {q(dfn)} ; dcterms:source {src(s)}']
        if dom: lines.append(f'rdfs:domain {t(dom)}')
        if rng: lines.append(f'rdfs:range {t(rng)}')
        out.append(' ;\n    '.join(lines) + ' .')
    out.append('')
    for i in INDIVIDUALS:
        lines = [f'cav:{i["id"]} a owl:NamedIndividual, {", ".join(t(c) for c in i["classes"])} ; rdfs:label {q(i["name"])} ; skos:notation {lit(i["name"])} ; skos:definition {q(i["d"])} ; dcterms:source {src(i["src"])}']
        if i['holder']: lines.append(f'rdfs:seeAlso <{i["holder"]}>')
        lines += extra(i['extra']) + [f'cav:{p} cav:{o}' for s_, p, o in ASSERT if s_ == i['id']]
        out.append(' ;\n    '.join(lines) + ' .')
    return '\n'.join(out) + '\n'


def chapter():
    e = html.escape
    name = {c[0]: c[1] for c in CLASSES}
    def nm(x):
        if x is None: return 'any'
        if ext(x):
            std = {'osd': ('MPAI-OSD', 'https://mpai.community/standards/mpai-osd/v1-5/ontology/'), 'paf': ('MPAI-PAF', 'https://mpai.community/standards/mpai-paf/v1-6/ontology/'),
                   'ptf': ('MPAI-PTF', 'https://mpai.community/standards/mpai-ptf/v1-0/ontology/'), 'aif': ('MPAI-AIF', 'https://mpai.community/standards/mpai-aif/v3-0/ontology/')}[x.split(':')[0]]
            return f'<a href="{std[1]}">{std[0]}: {e(re.sub(r"(?<=[a-z])(?=[A-Z])", " ", x.split(":")[1]).replace("Three D", "3D"))}</a>'
        return e(name.get(x, x))
    def src(s):
        if not s.startswith('http'): return e(s)
        label = {DEF: 'Definitions'}.get(s) or ('M3332 source' if 'treaties' in s or 'wordnet' in s else s.replace(DT, '').replace(AIMS, 'AIM: ').strip('/').replace('-', ' ').title())
        return f'<a href="{e(s)}">{e(label)}</a>'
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
    dts = set(DTYPES.values())
    core = [c for c in CLASSES if c[4] == DEF or c[0] in {'Subsystem', 'HumanCAVInteraction', 'EnvironmentSensingSubsystem', 'AutonomousMotionSubsystem', 'Wheel', 'DataAttribute'}]
    core_ids = {c[0] for c in core}
    domain = [c for c in CLASSES if c[0] not in core_ids and c[0] not in dts]
    reqs = {}
    for a, b in REQUIRES: reqs.setdefault(a, []).append(b)
    reps = {}
    for a, b in REPRESENTS: reps.setdefault(a, []).append(b)
    parts = ['<p>CAV-TEC V2.0 specifies the ontology of Table 1 to Table 5: the terms of its Definitions, its Data Types, the concepts of automobile driving its Data Types hold, '
             'their relations, and the values of its Data Types that are lists of identifiers. Every element has a definition and the source of that definition; '
             'an element marked <em>MPAI choice</em> has no definition of its own in this Technical Specification, and the reason is given.</p>',
             '<p>CAV-TEC V2.0 references MPAI-AIF V3.0, MPAI-OSD V1.5, MPAI-PAF V1.6 and MPAI-PTF V1.0. This ontology imports their ontologies and uses their elements: '
             'the Objects, Scene Descriptors, Space-Time, Spatial Attitude, Point of View, Path and Trajectory of MPAI-OSD; the Portable Avatar with which the Human-CAV Interaction '
             'answers its passengers (MPAI-PAF); the Data Exchange Metadata of MPAI-PTF; the AIM of MPAI-AIF. A Subsystem of the CAV is an AIM; the Ego CAV an Object; a Goal a Spatial '
             'Attitude; the Trajectory of CAV-TEC the Trajectory of MPAI-OSD with the mass of the vehicle.</p>',
             '<p>The concepts of automobile driving - road network, traffic control, the vehicle, the trip, the roles, the conditions - are those of the domain ontology of '
             'MPAI document M3332 that a Data Type of CAV-TEC V2.0 holds, as a field or a value of its schema, or that the Traffic Rules hold (the rules of the road and the signs '
             'of the Vienna Conventions of 1968), each with its source. Their synonyms come from Open English WordNet 2024 (CC BY 4.0, Princeton WordNet and the Open English WordNet '
             'team); the words a passenger uses for them are given as hidden labels. The concepts CAV-TEC V2.0 has no place for are not defined here: Table 6 names them.</p>',
             f'<p>The ontology in OWL is at <a href="{BASE[:-1]}.owl">{BASE[:-1]}.owl</a> (RDF/XML) and, the same in Turtle, at <a href="{BASE[:-1]}.ttl">{BASE[:-1]}.ttl</a>; '
             'this page and those files say the same thing. Other Standards reference its elements by their identifiers, which begin with ' + e(BASE) + '.</p>']
    parts.append(table('Table 1 – The terms of the Definitions', ['Class', 'Is a', 'Definition', 'Source'], [[e(n), ', '.join(nm(p) for p in ps), e(dfn), src(s)] for c, n, ps, dfn, s, h, no, x in core]))
    parts.append(table('Table 2 – The Data Types', ['Data Type', 'Is a', 'Definition', 'Holds', 'Takes from'],
                       [[e(n) + (f' ({e(no)})' if no else ''), ', '.join(nm(p) for p in ps), e(dfn), ', '.join(nm(o) for o in reps.get(c, [])), ', '.join(sorted(set(nm(o) for o in reqs.get(c, []))))]
                        for c, n, ps, dfn, s, h, no, x in CLASSES if c in dts]))
    parts.append(table('Table 3 – The concepts of automobile driving', ['Class', 'Is a', 'Definition', 'Synonyms', 'A passenger says', 'Source'],
                       [[e(n), ', '.join(nm(p) for p in ps), e(dfn), e(', '.join(x.get('alt', [])[:6])), e(', '.join(x.get('hidden', [])[:5])), src(s)] for c, n, ps, dfn, s, h, no, x in domain]))
    parts.append(table('Table 4 – The relations', ['Relation', 'From', 'To', 'Definition', 'Source'], [[e(n), nm(dm), nm(rg), e(dfn), src(s)] for rid, n, dm, rg, dfn, s, h in RELATIONS]))
    parts.append(table('Table 5 – The values', ['Value', 'Is a', 'Definition'], [[e(i['name']), ', '.join(nm(c) for c in i['classes']), e(i['d'])] for i in INDIVIDUALS]))
    parts.append(table('Table 6 – What the ontology found', ['Element', 'Finding'], [[e(a), e(b)] for a, b in FINDINGS]))
    return '\n'.join(parts)


def check_and_write():
    ids = [c[0] for c in CLASSES] + [r[0] for r in RELATIONS] + [i['id'] for i in INDIVIDUALS]
    assert len(ids) == len(set(ids)), sorted({i for i in ids if ids.count(i) > 1})
    known = {c[0] for c in CLASSES}
    ok = lambda x: x is None or x in known or ext(x)
    for c in CLASSES: assert all(ok(p) for p in c[2]), (c[0], c[2])
    for r in RELATIONS: assert ok(r[2]) and ok(r[3]), r
    for i in INDIVIDUALS: assert i['classes'] and all(ok(c) for c in i['classes']), (i['id'], i['classes'])
    text = ttl()
    gg = rdflib.Graph().parse(data=text, format='turtle')
    open(os.path.join(HERE, 'cav.ttl'), 'w', encoding='utf-8', newline='\n').write(text)
    open(os.path.join(HERE, 'cav.owl'), 'w', encoding='utf-8', newline='\n').write(gg.serialize(format='pretty-xml'))
    open(os.path.join(HERE, 'cav-ontology.html'), 'w', encoding='utf-8', newline='\n').write(chapter())
    print(len(CLASSES), 'classes (', len(DTYPES), 'Data Types ),', len(RELATIONS), 'relations,', len(INDIVIDUALS), 'values,', len(ASSERT), 'assertions,', len(GAPS), 'gaps;', len(gg), 'triples')


if __name__ == '__main__':
    check_and_write()
