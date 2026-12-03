r"""The ontology of XRV-LTP V1.0 (2026-11-29; request: "XRV-LTP must have a broad ontology. it is all of Hollywood"; "the P of LTP stands for Performance. That is the
target of the ontology"; "Yes, build it").

One list of elements gives the OWL file - xrv.owl in RDF/XML, xrv.ttl the same in Turtle - and the HTML of the chapter "Ontology", so that they say the same thing.

The target is the live Performance. The models of the performing arts distinguish the work, its production and the performance - one live event, at a time and in a
place, with its performers and its audience - and the plan it follows. XRV-LTP's own Definitions have them: the Show ("the live theatrical performance in both the
Real and Virtual Environment") is the performance as event, close to F31 Performance of LRMoo (IFLA / CIDOC CRM, v1.1.1, CC BY 4.0) and to schema.org's
PerformingArtsEvent / TheaterEvent; the Script ("a machine-readable functional description of the entire show performance") is its plan, close to E29 Design or
Procedure of CIDOC CRM (LRMoo 1.1.1 no longer has F25 Performance Plan); performers, operators and participants are its actors and audience; the XR Venue, its Real and
Virtual Environments, its place. Those identifiers are referenced (skos:closeMatch, skos:relatedMatch); nothing is copied. MovieLabs' Ontology for Media Creation
is kept for CAE-ASM.

The ontology imports those of MPAI-OSD V1.5, MPAI-PAF V1.6, MPAI-PTF V1.0 and MPAI-MMC V2.5 (Personal Status and its Factors), which XRV-LTP references and whose
Data Types its schemas take (dcterms:requires); Data Types that no ontology covers (AIH Biometric Data and Brainwaves, CVE Light Source, TFA Qualifiers) are
referenced by their schemas. The Data Types of the Real and of the Virtual Environment are one pattern - Data In, Data Out, Operator, Participant and Performance Descriptors and Status,
Venue Specification - given as kind x environment. Definitions and Data Type definitions are those of the pages read into sources\xrv-pages.json on 2026-11-29.

    python ontologies/XRV1/V1.0/make_xrv_ontology.py      -> beside it: xrv.ttl, xrv.owl and xrv-ontology.html (the chapter's content)
"""
import html, json, os, re
import rdflib

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, '..', '..', '..', '..'))
HOST = 'https://ontologies.mpai.community'
BASE = HOST + '/XRV1/V1.0/xrv#'
EXT = {'osd': HOST + '/OSD/V1.5/osd#', 'paf': HOST + '/PAF/V1.6/paf#', 'ptf': HOST + '/PTF/V1.0/ptf#', 'mmc': HOST + '/MMC/V2.5/mmc#',
       'lrmoo': 'http://iflastandards.info/ns/lrm/lrmoo/', 'crm': 'http://www.cidoc-crm.org/cidoc-crm/', 'schema': 'https://schema.org/'}
IMPORTED = ('osd', 'paf', 'ptf', 'mmc')
WEB = 'https://mpai.community/standards/mpai-xrv/ltp/v1-0/'
DEF, DT = WEB + 'definitions/', WEB + 'data-types/'
SCH = 'https://services.mpai.community/schemas/XRV1/V1.0/data/'
CHOICE = 'MPAI choice'

SRC = json.load(open(os.path.join(HERE, 'sources', 'xrv-pages.json'), encoding='utf-8'))
PAGES = {p['slug']: p for p in SRC['pages']}
DEFLINES = [l.strip().replace('‑', '-') for l in SRC['definitions'].split('\n')]
SCHEMAS = {f[:-5]: json.load(open(os.path.join(ROOT, 'Services', 'schemas', 'XRV1', 'V1.0', 'data', f), encoding='utf-8'))
           for f in os.listdir(os.path.join(ROOT, 'Services', 'schemas', 'XRV1', 'V1.0', 'data')) if f.endswith('.json')}

def ext(x): return isinstance(x, str) and ':' in x and x.split(':')[0] in EXT
def ref(x): return EXT[x.split(':')[0]] + x.split(':', 1)[1] if ext(x) else BASE + x
def clean(t): return re.sub(r'\s+', ' ', t.split('1. Definition')[-1].split('2. Functional Requirements')[0]).strip().replace('‑', '-').replace('occurence', 'occurrence')
def d(head, sub=None):
    i = DEFLINES.index(head, DEFLINES.index('Definition'))
    if sub is None: return DEFLINES[i + 1]
    for j in range(i + 1, min(i + 40, len(DEFLINES))):
        if re.sub(r'^-\s*', '', DEFLINES[j]) == sub and DEFLINES[j].startswith('-'): return DEFLINES[j + 1]
    raise KeyError((head, sub))

CLASSES = []
def cls(cid, name, parents, dfn, src, holder=None, notation=None, matches=(), requires=()):
    CLASSES.append((cid, name, list(parents), dfn, src, holder, notation, list(matches), list(requires)))

# ---- 1 the Performance: Show, Script, Cue List, Cues, Acts and Scenes, Actions
cls('Show', 'Show', [], d('Show'), DEF, None, None, [('closeMatch', 'lrmoo:F31_Performance'), ('closeMatch', 'schema:TheaterEvent'), ('relatedMatch', 'schema:PerformingArtsEvent')])
cls('Performance', 'Performance', [], d('Performance'), DEF)
cls('Performer', 'Performer', [], d('Performer'), DEF, None, None, [('relatedMatch', 'crm:E39_Actor'), ('relatedMatch', 'schema:PerformanceRole')])
cls('Participant', 'Participant', [], d('Participant'), DEF, None, None, [('relatedMatch', 'schema:Audience')])
cls('Operator', 'Operator', [], d('Operator'), DEF, None, None, [('relatedMatch', 'crm:E39_Actor')])
cls('Cue', 'Cue', [], d('Cue'), DEF)
cls('CueAction', 'Cue Action', [], d('Cue', 'Action'), DEF)
cls('CueCondition', 'Cue Condition', [], d('Cue', 'Conditions'), DEF)
cls('CuePoint', 'Cue Point', [], d('Cue', 'Point'), DEF)
cls('Act', 'Act', [], 'A part of the Cue List: the Cues of a Script are organised into Acts, the Acts into Scenes.', CHOICE + ': named by the definition of Cue List')
cls('ScriptScene', 'Scene (of a Script)', [], 'A part of an Act of the Cue List, organised into Scene Elements that are chronological and inseparable.', CHOICE + ': named by the definition of Cue List; not the Scene of MPAI-OSD')
cls('SceneElement', 'Scene Element', [], 'The chronological and inseparable parts of a Scene of the Cue List.', CHOICE + ': named by the definition of Cue List')
cls('Action', 'Action', [], d('Action'), DEF)
# ---- the place: the XR Venue and its Environments
cls('Environment', 'Environment', [], d('Environment'), DEF)
cls('XRVenue', 'XR Venue', [], d('XR Venue'), DEF, None, None, [('closeMatch', 'schema:EventVenue'), ('relatedMatch', 'crm:E53_Place')])
cls('RealEnvironment', 'Real Environment', ['Environment'], d('Real Environment'), DEF, None, None, [('relatedMatch', 'crm:E53_Place')])
cls('VirtualEnvironment', 'Virtual Environment', ['Environment', 'osd:VirtualSpace'], d('Virtual Environment'), DEF)
cls('ExtendedReality', 'Extended Reality', [], d('Extended Reality (XR)'), DEF, None, 'XR')
cls('DomeDisplay', 'Dome Display', [], d('Dome display'), DEF)
cls('Actuator', 'Actuator', [], d('Actuator'), DEF)
cls('Sensor', 'Sensor', [], d('Sensor'), DEF)
cls('Controller', 'Controller', [], d('Controller'), DEF)
# ---- the humans: what the Performance does to them
cls('Gesture', 'Gesture', [], d('Gesture'), DEF)
cls('Feature', 'Feature', [], d('Feature'), DEF)
cls('VolumetricVisualData', 'Volumetric Visual Data', [], d('Volumetric Visual Data'), DEF)

# ---- 2 the Data Types: the pattern Real/Virtual Environment x kind, and the others
cls('RealEnvironmentData', 'Real Environment Data', [], 'A Data Type of the Real Environment.', CHOICE + ': the first axis of the Data Types prefixed RE')
cls('VirtualEnvironmentData', 'Virtual Environment Data', [], 'A Data Type of the Virtual Environment.', CHOICE + ': the first axis of the Data Types prefixed VE')
KIND = [('DataIn', 'Data In', 'Commands and Data input from the Environment.'), ('DataOut', 'Data Out', 'Commands and Data output to the Environment.'),
        ('OperatorDescriptors', 'Operator Descriptors', 'Data pertaining to all manual control consoles within the Environment.'),
        ('OperatorStatus', 'Operator Status', 'Data interpreting all manual control consoles within the Environment according to the current Cue Point Conditions.'),
        ('ParticipantDescriptors', 'Participant Descriptors', 'Data pertaining to Participants within the Environment.'),
        ('ParticipantStatus', 'Participant Status', 'Data interpreting all Participant activities within the Environment relevant to the current Cue Point Conditions.'),
        ('PerformanceDescriptors', 'Performance Descriptors', 'Data pertaining to the Performance within the Environment.'),
        ('PerformanceStatus', 'Performance Status', 'Data interpreting all Performer and Object activities within the Environment relevant to the current Cue Point Conditions.'),
        ('VenueSpecification', 'Venue Specification', 'The specification of the venue and of all its experiential technologies.')]
for kid, kname, kd in KIND:
    cls(kid, kname, [], kd, DEF)
cls('Console', 'Console', [], 'The commands issued by an Operator from a manual control console: audio, lighting, video or show control.', CHOICE + ': the common class of the four Console Data Types, from the definition of Operator')
cls('Behaviour', 'Behaviour', [], 'The ensemble of Data describing the Audio or Visual behaviour of a human or a group of humans in the context of a Show.', CHOICE + ': the common class of Audio and Visual Behaviour')
PARENTS = {'AudioConsole': ['Console'], 'LightingConsole': ['Console'], 'VideoConsole': ['Console'], 'ShowConsole': ['Console'],
           'AudioBehaviour': ['Behaviour'], 'VisualBehaviour': ['Behaviour'], 'ControlObject': ['osd:DataObject'], 'DanceObject': ['osd:DataObject'], 'MetaverseObject': ['osd:DataObject'],
           'Script': [], 'CueList': [], 'Event': []}
MATCH = {'Script': [('relatedMatch', 'crm:E29_Design_or_Procedure')], 'Event': [('relatedMatch', 'crm:E5_Event')], 'SeatOccupation': [('relatedMatch', 'schema:Seat')],
         'DanceObject': [('relatedMatch', 'schema:DanceEvent')]}
DTYPES = {}
for slug, p in sorted(PAGES.items()):
    schema = p['syntax'][0].split('/')[-1][:-5] if p['syntax'] else None
    if not schema: continue
    parents = list(PARENTS.get(schema, []))
    m = re.match(r'(RE|VE)(.*)', schema)
    if m and m.group(2) in {k[0] for k in KIND}:
        parents = ['RealEnvironmentData' if m.group(1) == 'RE' else 'VirtualEnvironmentData', m.group(2)]
    h = (SCHEMAS[schema].get('properties', {}).get('Header', {}) or {}).get('const')
    txt = json.dumps(SCHEMAS[schema]); req = []
    for std, name in sorted(set(re.findall(r'(?:schemas\.mpai\.community|services\.mpai\.community/schemas)/([A-Z0-9]+)/V[0-9.]+/data/([A-Za-z0-9]+)\.json', txt))):
        if std == 'OSD': req.append('osd:' + name.replace('3DModel', 'ThreeDModel'))
        elif std in ('PAF', 'PTF', 'MMC'): req.append(std.lower() + ':' + name)
        elif std != 'XRV1': req.append(f'https://services.mpai.community/schemas/{std}/' + re.search(rf'{std}/(V[0-9.]+)/data/{name}', txt).group(1) + f'/data/{name}.json')
    title = re.sub(r'^XRV-LTP V1\.0( Data Types?)?\s*[-–]?\s*', '', p['title']).strip() or schema
    cls(schema, title, parents, clean(p['definition']), DT + slug + '/', SCH + schema + '.json', h.rsplit('-V', 1)[0] if h else None, MATCH.get(schema, []), req)
    DTYPES[schema] = schema
# Action Table and Script Venue Associations are terms of the Definitions too
for i, c in enumerate(CLASSES):
    if c[0] == 'ScriptVenueAssociations': CLASSES[i] = c[:3] + (c[3] + ' (Definitions: Association - ' + d('Association') + ')',) + c[4:]

# ---- values of the schemas' enumerations
INDIVIDUALS = []
VALUES = [('GestureType', 'Gesture Type', 'GestureAttributes', 'gesture-attributes', 'A gesture the Gesture Attributes list.', ['Raising arms', 'Waving', 'Jumping', 'Pointing to a direction', 'Dancing']),
          ('ShowControl', 'Show Control', 'REOperatorStatus', 're-operator-status', 'The command of the show control console to the Cue List.', ['Go', 'Hold', 'Skip', 'Back']),
          ('PlaybackControl', 'Playback Control', 'VideoConsole', 'video-console', 'The playback command of the video console.', ['Play', 'Pause', 'Stop', 'Loop']),
          ('SpecialEffect', 'Special Effect', 'ShowConsole', 'show-console', 'An effect the show console fires.', ['Snow', 'Bubbles', 'Confetti', 'Cannons']),
          ('LightingProtocol', 'Lighting Protocol', 'REVenueSpecification', 're-venue-specification', 'The protocol by which the lighting fixtures of the Real Environment are controlled.', ['DMX', 'RDM']),
          ('ScriptObjectType', 'Script Object Type', 'Script', 'script', 'Whether an Object of the Script moves by itself or not.', ['Autonomous', 'Static'])]
for vcls, vname, schema, slug, dfn, vals in VALUES:
    cls(vcls, vname, [], dfn, DT + slug + '/', SCH + schema + '.json')
    for v in vals:
        INDIVIDUALS.append((vcls + re.sub(r'[^A-Za-z0-9]', '', v.title()), v, [vcls], f'The value "{v}" of {vname}.', DT + slug + '/', SCH + schema + '.json', []))
ORDERLESS = True

# ---- relations
RELATIONS = []
def rel(rid, name, dom, rng, dfn, src): RELATIONS.append((rid, name, dom, rng, dfn, src))
rel('follows', 'follows', 'Show', 'Script', 'A Show follows its Script, the machine-readable functional description of the entire show performance and expected participant reactions.', DEF)
rel('takesPlaceIn', 'takes place in', 'Show', 'XRVenue', 'A Show is the live theatrical performance in both the Real and the Virtual Environment of an XR Venue.', DEF)
rel('combines', 'combines', 'XRVenue', 'Environment', 'An XR Venue is a combination of Real or Virtual Environments.', DEF)
rel('hasPerformance', 'has Performance', 'Show', 'Performance', 'The Performance - Performers and Objects - functional to the Show per the Script.', DEF)
rel('hasPerformer', 'has Performer', 'Performance', 'Performer', 'The Performance is the set of Performers and Objects functional to theatrical production per the Script.', DEF)
rel('representedBy', 'is represented by', 'Performer', 'paf:Avatar', 'A Performer acts on the Real Environment stage or is represented by an avatar in the Virtual Environment.', DEF)
rel('attendedBy', 'is attended by', 'Show', 'Participant', 'Participants attend the live theatrical performance within the Real and Virtual Environment.', DEF)
rel('operatedBy', 'is operated by', 'Console', 'Operator', 'An Operator operates the manual control consoles: audio, lighting, video and show control.', DEF)
rel('hasCueList', 'has Cue List', 'Script', 'CueList', 'The Cue List is the part of the Script that lists its Cues.', page := DT + 'cue-list/')
rel('hasAct', 'has Act', 'CueList', 'Act', 'The Cues of a Script are typically organised into multiple Acts.', DEF)
rel('hasScene', 'has Scene', 'Act', 'ScriptScene', 'The Acts are organised into multiple Scenes.', DEF)
rel('hasSceneElement', 'has Scene Element', 'ScriptScene', 'SceneElement', 'The Scenes are organised into multiple Scene Elements that are chronological and inseparable.', DEF)
rel('hasCue', 'has Cue', 'CueList', 'Cue', 'A Cue List lists all Cues in a Script.', DEF)
rel('hasCondition', 'has Condition', 'Cue', 'CueCondition', 'A Cue consists of specific Cue Conditions and resulting Cue Actions.', DEF)
rel('triggers', 'triggers', 'Cue', 'CueAction', 'The Cue Actions are triggered when the Cue Conditions are met, including the next Cue Point.', DEF)
rel('pointsTo', 'points to', 'CuePoint', 'Cue', 'A Cue Point is a pointer to the current Cue ID in the Script.', DEF)
rel('callsOut', 'calls out', 'Script', 'Action', 'The Script calls out the Real and Virtual Actions.', DEF)
rel('lists', 'lists the commands of', 'ActionTable', 'Action', 'The Action Table is the list of commands and data needed to execute all Real and Virtual Actions called out in the Script.', DEF)
rel('conditionedBy', 'is conditioned by', 'CueCondition', None, 'Cue Conditions are defined by the Performance, Participant and Operator Descriptors and Statuses.', DEF)
rel('associates', 'associates', 'ScriptVenueAssociations', 'Script', 'Associations relate measurable elements of the Script (characters, objects, participants, operator consoles) with data sources of the Real and Virtual Venue.', DEF)
rel('occursDuring', 'occurs during', 'Event', 'Show', 'An Event is an occurrence during a Show that is relevant to the Script.', DT + 'event/')
rel('ensembleOf', 'is the ensemble of', 'ShowDescriptors', None, 'Show Descriptors are the ensemble of all Performance, Participant and Operator Descriptors and Status from both the Real and Virtual Environment.', DEF)
rel('specifies', 'specifies', 'VenueSpecification', 'Environment', 'A Venue Specification specifies the venue and all its experiential technologies.', DEF)

FINDINGS = [
    ('Performance', 'XRV-LTP calls Performance "the set of Performers and Objects ... functional to theatrical production per the Script" and Show "the live theatrical performance": the performance as event of LRMoo (F31 Performance) and schema.org (PerformingArtsEvent) is the Show of XRV-LTP, not its Performance.'),
    ('Scene', 'The Scene of the Cue List (Acts, Scenes, Scene Elements) is a part of a dramatic structure; the Scene of MPAI-OSD is a composition of Objects located according to a Scene Geometry. Two concepts under one name: here "Scene (of a Script)".'),
    ('Terms of other Standards', 'Avatar (MPAI-PAF), Personal Status, Cognitive State, Emotion and Social Attitude (MPAI-MMC), Audio Object, LiDAR Data and Data (MPAI-OSD), MoCap (MPAI-PAF) are defined by XRV-LTP too, in other words: they are those of the imported ontologies.'),
    ('Data Types no ontology covers', 'The schemas take Biometric Data and Brainwaves of AIH-HSP V1.1 (not in its ontology, which covers its taxonomies), Light Source of MPAI-CVE and Qualifiers of MPAI-TFA: they are referenced by their schemas.'),
    ('Performance Plan', 'LRMoo 1.1.1 (November 2025) no longer has F25 Performance Plan: the Script is related to E29 Design or Procedure of CIDOC CRM.'),
    ('Gesture Attributes', 'The page gives Gesture Attributes the acronym XRV-GSA; the schema GestureAttributes.json has no Header.'),
]


def t(x): return x if ext(x) else f'xrv:{x}'

def ttl():
    out = [f'@prefix xrv: <{BASE}> .'] + [f'@prefix {k}: <{v}> .' for k, v in EXT.items()] + ['@prefix owl: <http://www.w3.org/2002/07/owl#> .', '@prefix rdfs: <http://www.w3.org/2000/01/rdf-schema#> .',
           '@prefix skos: <http://www.w3.org/2004/02/skos/core#> .', '@prefix dcterms: <http://purl.org/dc/terms/> .', '',
           f'<{BASE[:-1]}> a owl:Ontology ; rdfs:label "Ontology of XRV-LTP V1.0"@en ; owl:versionIRI <{BASE[:-1]}> ; owl:versionInfo "1.0" ;',
           '    ' + ' ; '.join(f'owl:imports <{EXT[k][:-1]}>' for k in IMPORTED) + ' ;',
           f'    dcterms:source <{WEB}> ; rdfs:comment "Specified by XRV-LTP V1.0, chapter Ontology: the live Performance. It imports the ontologies of MPAI-OSD V1.5, MPAI-PAF V1.6, MPAI-PTF V1.0 and MPAI-MMC V2.5; LRMoo, CIDOC CRM and schema.org terms are referenced by their identifiers. Every element has its source; elements marked MPAI choice say why."@en .', '']
    def q(s): return '"' + s.replace('\\', '\\\\').replace('"', '\\"') + '"@en'
    def lit(s): return '"' + s.replace('\\', '\\\\').replace('"', '\\"') + '"'
    def src(s): return f'<{s}>' if s.startswith('http') else q(s)
    for c, name, parents, dfn, s, h, n, m, req in CLASSES:
        lines = [f'xrv:{c} a owl:Class ; rdfs:label {q(name)} ; skos:definition {q(dfn)} ; dcterms:source {src(s)}'] + [f'rdfs:subClassOf {t(p)}' for p in parents]
        if n: lines.append(f'skos:notation {lit(n)}')
        if h: lines.append(f'rdfs:seeAlso <{h}>')
        lines += [f'skos:{p} {t(o)}' for p, o in m] + [f'dcterms:requires {t(o) if not o.startswith("http") else "<" + o + ">"}' for o in req]
        out.append(' ;\n    '.join(lines) + ' .')
    out.append('')
    for rid, name, dom, rng, dfn, s in RELATIONS:
        lines = [f'xrv:{rid} a owl:ObjectProperty ; rdfs:label {q(name)} ; skos:definition {q(dfn)} ; dcterms:source {src(s)}']
        if dom: lines.append(f'rdfs:domain {t(dom)}')
        if rng: lines.append(f'rdfs:range {t(rng)}')
        out.append(' ;\n    '.join(lines) + ' .')
    out.append('')
    for iid, name, classes, dfn, s, h, extra in INDIVIDUALS:
        out.append(f'xrv:{iid} a owl:NamedIndividual, {", ".join(t(c) for c in classes)} ; rdfs:label {q(name)} ; skos:notation {lit(name)} ; skos:definition {q(dfn)} ; dcterms:source {src(s)} ;\n    rdfs:seeAlso <{h}> .')
    return '\n'.join(out) + '\n'


def chapter():
    e = html.escape
    name = {c[0]: c[1] for c in CLASSES}
    EXTWEB = {'osd': ('MPAI-OSD', 'https://mpai.community/standards/mpai-osd/v1-5/ontology/'), 'paf': ('MPAI-PAF', 'https://mpai.community/standards/mpai-paf/v1-6/ontology/'),
              'ptf': ('MPAI-PTF', 'https://mpai.community/standards/mpai-ptf/v1-0/ontology/'), 'mmc': ('MPAI-MMC', 'https://mpai.community/standards/mpai-mmc/v2-5/ontology/')}
    def nm(x):
        if x is None: return 'any'
        if isinstance(x, str) and x.startswith('http'): return f'<a href="{e(x)}">{e(x.split("/data/")[0].split("/")[-2] + ": " + x.split("/")[-1][:-5])}</a>'
        if ext(x):
            p, n = x.split(':', 1)
            if p in EXTWEB: return f'<a href="{EXTWEB[p][1]}">{EXTWEB[p][0]}: {e(re.sub(r"(?<=[a-z])(?=[A-Z])", " ", n).replace("Three D", "3D"))}</a>'
            label = {'lrmoo': 'LRMoo', 'crm': 'CIDOC CRM', 'schema': 'schema.org'}[p]
            return f'<a href="{e(ref(x))}">{label}: {e(n.replace("_", " "))}</a>'
        return e(name.get(x, x))
    def src(s):
        if not s.startswith('http'): return e(s)
        label = {DEF: 'Definitions'}.get(s) or s.replace(DT, '').strip('/').replace('-', ' ').title()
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
    dts = set(DTYPES); values = {v[0] for v in VALUES}
    kinds = {k[0] for k in KIND} | {'RealEnvironmentData', 'VirtualEnvironmentData', 'Console', 'Behaviour'}
    parts = ['<p>XRV-LTP V1.0 specifies the ontology of Table 1 to Table 5: the live Performance - the Show, its Script, its Cues and Actions, its performers, operators and '
             'participants, its XR Venue and the Real and Virtual Environments in it - the Data Types that carry it, their relations, and the values of its schemas. '
             'Every element has a definition, the source of that definition in this Technical Specification and, where it has one, the Data Type that carries it. '
             'An element marked <em>MPAI choice</em> has no definition of its own in this Technical Specification; the reason is given.</p>',
             '<p>The models of the performing arts distinguish the work, its production and the performance - one live event, at a time and in a place, with its performers and its '
             'audience - and the plan it follows. In XRV-LTP the Show is the performance as event, close to F31 Performance of <a href="https://cidoc-crm.org/extensions/lrmoo/">LRMoo</a> '
             '(IFLA and CIDOC CRM) and to TheaterEvent and PerformingArtsEvent of <a href="https://schema.org/PerformingArtsEvent">schema.org</a>; the Script is its plan, related to '
             'E29 Design or Procedure of <a href="https://cidoc-crm.org/">CIDOC CRM</a>; the XR Venue its place. Their identifiers are referenced; nothing is copied.</p>',
             '<p>XRV-LTP references MPAI-OSD V1.5, MPAI-PAF V1.6, MPAI-PTF V1.0 and MPAI-MMC V2.5: this ontology imports their ontologies and uses their elements - the Objects, Scene Descriptors, '
             'Spatial Attitude, Point of View and Virtual Space of MPAI-OSD, the Avatar, Portable Avatar, Face and Body Descriptors and MoCap Objects of MPAI-PAF, the Data Exchange Metadata '
             'of MPAI-PTF, the Personal Status, Cognitive State, Emotion and Social Attitude of MPAI-MMC. The Data Types of the Real and of the Virtual Environment are one pattern - Data In, Data Out, Operator, Participant and Performance Descriptors and Status, '
             'Venue Specification - given as kind and environment.</p>',
             f'<p>The ontology in OWL is at <a href="{BASE[:-1]}.owl">{BASE[:-1]}.owl</a> (RDF/XML) and, the same in Turtle, at <a href="{BASE[:-1]}.ttl">{BASE[:-1]}.ttl</a>; '
             'this page and those files say the same thing. Other Standards reference its elements by their identifiers, which begin with ' + e(BASE) + '.</p>']
    parts.append(table('Table 1 – The live Performance', ['Class', 'Is a', 'Definition', 'Source', 'Close to'],
                       [[e(n), ', '.join(nm(p) for p in ps), e(dfn), src(s), '; '.join(nm(o) for _, o in m)] for c, n, ps, dfn, s, h, no, m, req in CLASSES if c not in dts | values | kinds]))
    parts.append(table('Table 2 – The Data Types', ['Data Type', 'Is a', 'Definition', 'Takes from'],
                       [[e(n) + (f' ({e(no)})' if no else ''), ', '.join(nm(p) for p in ps), e(dfn), ', '.join(sorted(set(nm(o) for o in req)))] for c, n, ps, dfn, s, h, no, m, req in CLASSES if c in dts | kinds]))
    parts.append(table('Table 3 – The relations', ['Relation', 'From', 'To', 'Definition', 'Source'], [[e(n), nm(dm), nm(rg), e(dfn), src(s)] for rid, n, dm, rg, dfn, s in RELATIONS]))
    parts.append(table('Table 4 – The values', ['Value', 'Is a', 'Definition'], [[e(n), nm(c[0]), e(dfn)] for iid, n, c, dfn, s, h, x in INDIVIDUALS]))
    parts.append(table('Table 5 – What the ontology found', ['Element', 'Finding'], [[e(a), e(b)] for a, b in FINDINGS]))
    return '\n'.join(parts)


if __name__ == '__main__':
    ids = [c[0] for c in CLASSES] + [r[0] for r in RELATIONS] + [i[0] for i in INDIVIDUALS]
    assert len(ids) == len(set(ids)), sorted({i for i in ids if ids.count(i) > 1})
    known = {c[0] for c in CLASSES}
    ok = lambda x: x is None or x in known or ext(x)
    for c in CLASSES: assert all(ok(p) for p in c[2]) and all(ok(o) for _, o in c[7]), (c[0], c[2])
    for r in RELATIONS: assert ok(r[2]) and ok(r[3]), r
    text = ttl()
    g = rdflib.Graph().parse(data=text, format='turtle')
    open(os.path.join(HERE, 'xrv.ttl'), 'w', encoding='utf-8', newline='\n').write(text)
    open(os.path.join(HERE, 'xrv.owl'), 'w', encoding='utf-8', newline='\n').write(g.serialize(format='pretty-xml'))
    open(os.path.join(HERE, 'xrv-ontology.html'), 'w', encoding='utf-8', newline='\n').write(chapter())
    print(len(CLASSES), 'classes (', len(DTYPES), 'Data Types ),', len(RELATIONS), 'relations,', len(INDIVIDUALS), 'values;', len(g), 'triples')
