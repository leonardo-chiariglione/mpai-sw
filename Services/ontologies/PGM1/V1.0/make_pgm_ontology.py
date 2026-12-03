r"""The ontology of PGM-AUA V1.0 (2026-11-29; request: "PGM-AUA is the next target. It should reference the MMM Ontology but it should specify one of itself").

One list of elements gives the OWL file - pgm.owl in RDF/XML, pgm.ttl the same in Turtle - and the HTML of the chapter "Ontology", so that they say the same thing.

PGM-AUA specifies the Autonomous User (A-User): a User of an M-Instance that operates with considerable or complete autonomy and converses with another User. The
M-Instance, its Users, Actions, Process Actions, Rights, Items and Personae are those of MMM-TEC: this ontology imports the MMM-TEC V3.0 ontology - and with it those
of MPAI-OSD V1.5, MPAI-PAF V1.6, MPAI-MMC V2.5 and CAE-ASM V1.0 - and the MPAI-AIF V3.0 ontology (the A-User is a Module of AIMs). It specifies what is PGM-AUA's:
the A-User and the H-User, the Terms of its Definitions, its Data Types - the Requests and Responses of A-User Control, the deliberation of Basic Knowledge, the
evidence, salience and context of the perception chain -, its AIMs, and the vocabularies of its schemas: the eight Instructions of A-User Control, outcomes and
reasons, speech acts and discourse roles, communicative functions and behaviours, human commands. Definitions are those of the pages read into
sources\pgm-pages.json on 2026-11-29 and of the schemas.

    python ontologies/PGM1/V1.0/make_pgm_ontology.py      -> beside it: pgm.ttl, pgm.owl and pgm-ontology.html (the chapter's content)
"""
import html, json, os, re
import rdflib

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, '..', '..', '..', '..'))
HOST = 'https://ontologies.mpai.community'
BASE = HOST + '/PGM1/V1.0/pgm#'
EXT = {'aif': HOST + '/AIF/V3.0/aif#', 'mmm': HOST + '/MMM4/V3.0/mmm#', 'osd': HOST + '/OSD/V1.5/osd#', 'paf': HOST + '/PAF/V1.6/paf#', 'mmc': HOST + '/MMC/V2.5/mmc#',
       'cae': HOST + '/CAE3/V1.0/cae#'}
IMPORTED = ('aif', 'mmm')
EXTWEB = {'aif': ('MPAI-AIF', 'https://mpai.community/standards/mpai-aif/v3-0/ontology/'), 'mmm': ('MMM-TEC', 'https://mpai.community/standards/mpai-mmm/tec/v3-0/ontology/'),
          'osd': ('MPAI-OSD', 'https://mpai.community/standards/mpai-osd/v1-5/ontology/'), 'paf': ('MPAI-PAF', 'https://mpai.community/standards/mpai-paf/v1-6/ontology/'),
          'mmc': ('MPAI-MMC', 'https://mpai.community/standards/mpai-mmc/v2-5/ontology/'), 'cae': ('CAE-ASM', 'https://mpai.community/standards/mpai-cae/asm/v1-0/ontology/')}
WEB = 'https://mpai.community/standards/mpai-pgm/aua/v1-0/'
DEF, DT, AIM, ARCH = WEB + 'definitions/', WEB + 'data-types/', WEB + 'ai-modules/', WEB + 'architecture/'
SCH = 'https://services.mpai.community/schemas/PGM1/V1.0/'
CHOICE = 'MPAI choice'

SRC = json.load(open(os.path.join(HERE, 'sources', 'pgm-pages.json'), encoding='utf-8'))
PAGES = {p['slug']: p for p in SRC['pages']}
SCHEMAS = {f[:-5]: json.load(open(os.path.join(ROOT, 'Services', 'schemas', 'PGM1', 'V1.0', 'data', f), encoding='utf-8')) for f in os.listdir(os.path.join(ROOT, 'Services', 'schemas', 'PGM1', 'V1.0', 'data'))}
AIMSCH = {f[:-5]: json.load(open(os.path.join(ROOT, 'Services', 'schemas', 'PGM1', 'V1.0', 'AIMs', f), encoding='utf-8')) for f in os.listdir(os.path.join(ROOT, 'Services', 'schemas', 'PGM1', 'V1.0', 'AIMs'))}
HDR = {}
for k, s in SCHEMAS.items():
    h = (s.get('properties', {}).get('Header') or {}); h = h.get('const') or h.get('pattern')
    if h and h.startswith('PGM-'): HDR[h.rsplit('-V', 1)[0]] = k
AIMBY = {s.get('AIMType', '').rsplit('-V', 1)[0]: k for k, s in AIMSCH.items()}

def ext(x): return isinstance(x, str) and ':' in x and x.split(':')[0] in EXT
def ref(x): return EXT[x.split(':')[0]] + x.split(':', 1)[1] if ext(x) else BASE + x
def cid(name): return re.sub(r'[^A-Za-z0-9]', '', re.sub(r'(^|[\s\-–‑/(])([a-z])', lambda m: m.group(1) + m.group(2).upper(), name))
def flat(t): return re.sub(r'\s+', ' ', t.replace('\n', ' ')).replace('‑', '-').replace('­', '').strip()
def short(d, n=600):
    if not d or len(d) <= n: return d
    cut = d[:n]; k = cut.rfind('. ')
    return cut[:k + 1] if k > 200 else cut.rstrip() + ' ...'

CLASSES = {}
def cls(name, parents=(), dfn='', src=DEF, group='term', cid_=None, notation=None, holder=None, matches=()):
    i = cid_ or cid(name)
    if i in CLASSES:
        c = CLASSES[i]
        for p in parents:
            if p not in c['parents']: c['parents'].append(p)
        c['matches'] += [m for m in matches if m not in c['matches']]
        c['notation'] = c['notation'] or notation; c['holder'] = c['holder'] or holder
        if not c['dfn']: c['dfn'], c['src'] = dfn, src
        return i
    CLASSES[i] = dict(id=i, name=name, parents=list(parents), dfn=dfn, src=src, group=group, notation=notation, holder=holder, matches=list(matches))
    return i

# ---- 1 the Definitions
ROWS = [(r[0].strip(), flat(r[1])) for r in PAGES['definitions']['tables'][1:] if len(r) > 1]
OWNED = []
OWNERS = {'Action': 'mmm:Action', 'Process Action': 'mmm:ProcessAction', 'Time Expression': 'osd:TimeExpression', 'Personality': 'mmc:PersonalityProfile', 'Context': 'mmc:Context'}
TERMP = {'A-User': ['mmm:User'], 'H-User': ['mmm:User'], 'User': ['mmm:User'], 'Body Animation Object': ['paf:AnimationObject'], 'Face Animation Object': ['paf:AnimationObject']}
TERMM = {'Affordance': [('relatedMatch', 'osd:ObjectAffordance')]}
for term, dfn in ROWS:
    if term in OWNERS: OWNED.append((term, OWNERS[term], dfn or '(no definition)')); continue
    name = {'User': 'User (of the A-User)'}.get(term, term)
    if term == 'H-User' and dfn.endswith('by'): dfn += ' PGM-AUA.'
    cls(name, TERMP.get(term, []), dfn, DEF, matches=TERMM.get(term, []))
cls('Responsible Human', ['osd:Human'], 'The human under whose responsibility the A-User - as every Process - works; it lives in the universe, issues Human Commands through the User Agent and is asked when the A-User cannot decide by itself.',
    CHOICE + ': named by the Architecture ("Every Process works under the responsibility of a human")')
cls('A-User Module', ['aif:Module'], 'The A-User as a Module of MPAI-AIF: AIMs connected by Channels, run by a Controller; it contains neither the Controller nor the User Agent.', ARCH)
cls('Instruction', [], 'One of the eight Instructions under which A-User Control exercises its activity and issues its Requests.', AIM + 'a-user-control/', 'value')

# ---- 2 the Data Types
TAB, OTHER = {}, []
for r in PAGES['data-types']['tables'][1:]:
    for a, n in ((r[0], r[1]), (r[3], r[4])) if len(r) >= 6 else ():
        if a.startswith('PGM-'): TAB[a] = n
        elif a: OTHER.append((a, n))
OTHERS = {'CAE-ACP': 'cae:AcousticProfile', 'MMM-ACT': 'mmm:Action', 'MMM-MIN': 'mmm:MInstance', 'OSD-BLC': 'osd:BasicLocationObject', 'OSD-OOR': 'osd:Orientation', 'OSD-AUO': 'osd:AudioObject',
          'OSD-ASD': 'osd:AudioSceneDescriptors', 'OSD-EAS': 'osd:EnhancedAudioSceneDescriptors', 'OSD-EVS': 'osd:EnhancedVisualSceneDescriptors', 'MMC-ENS': 'mmc:EntityState',
          'MMC-EPS': 'mmc:PersonalStatus', 'OSD-OPV': 'osd:PointOfView', 'PAF-PAV': 'paf:PortableAvatar', 'OSD-OPS': 'osd:Position', 'MMM-PAC': 'mmm:ProcessAction', 'OSD-SPO': 'osd:SpeechObject',
          'OSD-TXO': 'osd:TextObject', 'OSD-VIO': 'osd:VisualObject', 'OSD-VSD': 'osd:VisualSceneDescriptors'}
for a, n in OTHER: OWNED.append((f'{n} ({a})', OTHERS.get(a, a), 'A Data Type PGM-AUA uses.'))
cls('A-User Control Exchange', [], 'A typed Request (RQ) of A-User Control to one of the AIMs it orchestrates, or that AIM\'s Response (RS): one Data Type per AIM, exactly one of the two present.',
    CHOICE + ': the common class of the AUC-XXX Data Types (A-User Control page)', 'dt', cid_='AUCExchange')
cls('Basic Knowledge Exchange', [], 'A Request of Basic Knowledge to another AIM in the course of its deliberation, or that AIM\'s Response: the loops internal to deliberation, not reported to A-User Control.',
    CHOICE + ': the common class of the BKN-XXX Data Types (Architecture, Interaction Paradigms)', 'dt', cid_='BKNExchange')
PAGEOF = {}
for slug, p in PAGES.items():
    if p['parent'] != 35488: continue
    for s in p['syntax']:
        k = s.split('/')[-1][:-5]
        if '/PGM1/' in s and k in SCHEMAS: PAGEOF.setdefault(k, slug)
DTPAGES_USED = set()
MMCDT = {'PGM-PRS': 'mmc:PersonalityProfile', 'PGM-PRP': 'mmc:Proposition'}
for acr, name in sorted(TAB.items()):
    if acr in MMCDT:
        OWNED.append((f'{name} ({acr})', MMCDT[acr], 'The Data Type of MPAI-MMC that PGM-AUA uses.')); continue
    sname = HDR.get(acr)
    slug = PAGEOF.get(sname) if sname else None
    d = ''
    if slug:
        DTPAGES_USED.add(slug)
        t = flat(PAGES[slug]['text'])
        parts = re.split(r'1\.?\s*Definition\s', t)
        if len(parts) > 1: d = short(re.split(r'\s2\.?\s*(Functional Requirements|Syntax)\b', parts[-1])[0].strip())
    if not d and sname: d = SCHEMAS[sname].get('description', '')
    parents = ['AUCExchange'] if name.startswith('AUC-') else ['BKNExchange'] if name.startswith('BKN-') else []
    i = cls(name, parents, d or f'The {name} Data Type of PGM-AUA.', DT + slug + '/' if slug else (SCH + 'data/' + sname + '.json' if sname else DT), 'dt', notation=acr,
            holder=SCH + 'data/' + sname + '.json' if sname else None)
    if not d: CLASSES[i]['src'] = CHOICE + ': no page and no schema description'
UNLISTED = sorted(s for s, p in PAGES.items() if p['parent'] == 35488 and s not in DTPAGES_USED)

# ---- 3 the AIMs
ACR = {}
for r in PAGES['ai-modules']['tables'][1:]:
    for a, n in ((r[0], r[1]), (r[3], r[4])) if len(r) >= 6 else ():
        if a.startswith('PGM-'): ACR[a] = n
AIMPAGE = {}
for slug, p in PAGES.items():
    if p['parent'] != 35446: continue
    m = re.search(r'\((PGM[‑-][A-Z]{3})\)', flat(p['text']))
    if m: AIMPAGE.setdefault(m.group(1).replace('‑', '-'), slug)
for acr, name in sorted(ACR.items()):
    js = AIMBY.get(acr); slug = AIMPAGE.get(acr)
    d = ''
    if slug:
        t = flat(PAGES[slug]['text'])
        d = re.split(r'\s2\.?\s*(Reference Model|Reference Architecture|I/O Data)\b', re.split(r'1\.?\s*Functions?\s', t)[-1])[0].strip()
        d = short(re.sub(r'^.*?Go to ToC\s*', '', d))
    if (not d or len(d) < 20) and js: d = AIMSCH[js].get('Description', '')
    subs = [x.get('AIMType', '').rsplit('-V', 1)[0] for x in (AIMSCH[js].get('SubAIMs') or [])] if js else []
    i = cls(name.replace('‑', '-'), ['aif:CompositeAIM' if subs else 'aif:BasicAIM'], d or f'The {name} AIM of PGM-AUA.', AIM + slug + '/' if slug else (SCH + 'AIMs/' + js + '.json' if js else AIM),
            'aim', notation=acr, holder=SCH + 'AIMs/' + js + '.json' if js else None)
    CLASSES[i]['subs'] = subs
    if not slug: CLASSES[i]['nopage'] = True
CLASSES[cid('Autonomous User')]['matches'].append(('relatedMatch', 'AUserModule'))

# ---- 4 values
INDIVIDUALS = []
def vals(vid, name, dfn, src, holder, items, matches=None, cid_=None):
    if vid not in CLASSES: cls(name, [], dfn, src, 'value', cid_=vid, holder=holder)
    else: CLASSES[vid].update(group='value', holder=holder or CLASSES[vid]['holder'])
    for v in items:
        d = v[1] if isinstance(v, tuple) else f'The value "{v}" of {name}.'
        v = v[0] if isinstance(v, tuple) else v
        INDIVIDUALS.append(dict(id=vid + cid(str(v).replace('_', ' ')), name=str(v), cls=vid, dfn=d, match=(matches or {}).get(v)))
auc = flat(PAGES['a-user-control']['text'])
ins = []
for code in ('PED', 'GLA', 'PKQ', 'GII', 'PRF', 'PCE', 'CME', 'AFR'):
    m = re.search(r'([A-Z][A-Za-z ,]+?) \(' + code + r'\): (.*?)(?= [A-Z][A-Za-z ,]+? \((?:PED|GLA|PKQ|GII|PRF|PCE|CME|AFR)\):| 3 I/O Data)', auc)
    ins.append((code, f'{m.group(1).strip()}: {m.group(2).strip()}' if m else code))
vals('Instruction', 'Instruction', CLASSES['Instruction']['dfn'], AIM + 'a-user-control/', SCH + 'data/AUCBKN.json', ins)
def enum(schema, key):
    def f(o):
        if isinstance(o, dict):
            for k, v in o.items():
                if k == key and isinstance(v, dict) and 'enum' in v: return v['enum']
                if k == key and isinstance(v, dict) and 'enum' in v.get('items', {}): return v['items']['enum']
                r = f(v)
                if r: return r
        elif isinstance(o, list):
            for x in o:
                r = f(x)
                if r: return r
    return f(SCHEMAS[schema])
reasons = sorted({r for k in SCHEMAS if k.startswith('AUC') for r in (enum(k, 'Code') or [])})
VOC = [('ExchangeMode', 'Exchange Mode', 'Whether an exchange Data Type is a Request or a Response.', 'AUCBKN', 'Mode', None),
       ('ExchangePhase', 'Exchange Phase', 'Whether a Request opens a new exchange or continues one.', 'AUCBKN', 'Phase', None),
       ('Outcome', 'Outcome', 'How an AIM answered a Request of A-User Control.', 'AUCBKN', 'Outcome', None),
       ('ReasonCode', 'Reason Code', 'Why a Request of A-User Control was not achieved.', None, None, reasons),
       ('StorageTime', 'Storage Time', 'How long what an AIM writes to the Private Storage of the Module lasts.', 'AUCBKN', 'Time', None),
       ('DomainAccessKind', 'Domain Access Kind', 'What Basic Knowledge asks of Domain Access.', 'BKNDAC', 'Kind', None),
       ('Feasibility', 'Feasibility', 'Whether a plan of Process Actions is feasible.', 'BKNDAC', 'Overall', None),
       ('PromptCreationKind', 'Prompt Creation Kind', 'What Basic Knowledge asks of Prompt Creation.', 'BKNPRC', 'Kind', None),
       ('CommunicativeFunctionName', 'Communicative Function', 'A function the Final Response may express by the face and body of the A-User.', 'CommunicativeFunctions', 'FunctionName', None),
       ('BehaviourName', 'Behaviour', 'A behaviour of face or body that realises a Communicative Function.', 'CommunicativeFunctions', 'BehaviourName', None),
       ('BodyPart', 'Body Part', 'The part of the body a behaviour engages.', 'CommunicativeFunctions', 'BodyPart', None),
       ('SpeechAct', 'Speech Act', 'The act an utterance of the User performs.', 'LinguisticParalinguisticEvidence', 'SpeechAct', None),
       ('DiscourseRole', 'Discourse Role', 'The role of an utterance in the discourse.', 'LinguisticParalinguisticEvidence', 'DiscourseRole', None),
       ('NonVerbalSound', 'Non-verbal Sound', 'A paralinguistic sound of the User.', 'LinguisticParalinguisticEvidence', 'NonVerbal', None),
       ('HumanCommandType', 'Human Command Type', 'What the responsible human commands the A-User.', 'HumanCommand', 'CommandType', None),
       ('Urgency', 'Urgency', 'The urgency of a Human Command.', 'HumanCommand', 'UrgencyLevel', None),
       ('LifecycleTransition', 'Lifecycle Transition', 'The change of the life of the A-User a Human Command causes.', 'HumanCommand', 'LifecycleTransition', None),
       ('DomainSubject', 'Domain Subject', 'What a Domain or Interaction History request is about.', 'Domain', 'Subject', None),
       ('ModalityStream', 'Stream', 'A stream of the Harmonised Multimodal Context.', 'HarmonisedMultimodalContext', 'Stream', None),
       ('PropositionKind', 'Proposition Kind', 'The kind of a Proposition given to the Final Response.', 'Proposition', 'Kind', None)]
for vid, name, dfn, schema, key, items in VOC:
    vals(vid, name, dfn, SCH + 'data/' + (schema or 'AUCBKN') + '.json', SCH + 'data/' + (schema or 'AUCBKN') + '.json', items or enum(schema, key))
vals('PAStatus', 'Process Action Status', 'The status of a step of a plan of Process Actions, as Domain Access assesses its feasibility: Ack or an error of the Process Action Response of MMM-TEC.',
     SCH + 'data/BKNDAC.json', SCH + 'data/BKNDAC.json', enum('BKNDAC', 'PAStatus'), {e: 'mmm:ProcessActionError' + e for e in enum('BKNDAC', 'PAStatus') if e != 'Ack'})

# ---- relations
RELATIONS = []
def rel(rid, name, dom, rng, dfn, src=DEF): RELATIONS.append(dict(id=rid, name=name, dom=dom, rng=rng, dfn=dfn, src=src))
rel('conversesWith', 'converses with', 'AUser', 'UserOfTheAUser', 'An A-User has a conversation with another User - an A-User or an H-User - in the same or in another M-Instance.')
rel('operatedBy', 'is operated by', 'HUser', 'osd:Human', 'An H-User is a User directly operated by a human.')
rel('responsibleHuman', 'works under the responsibility of', 'AUser', 'ResponsibleHuman', 'Every Process works under the responsibility of a human; the A-User asks it when it cannot decide by itself.', ARCH)
rel('commands', 'commands', 'ResponsibleHuman', 'HumanCommand', 'The responsible human issues Human Commands, which the User Agent acquires and the Controller passes to A-User Control.', AIM + 'a-user-control/')
rel('actsIn', 'acts in', 'AUser', 'mmm:MInstance', 'An A-User acts in the M-Instance, its real world.', ARCH)
rel('performs', 'performs', 'AUser', 'mmm:ProcessAction', 'An A-User performs Process Actions in the M-Instance within the Rights it holds and the Rules of the M-Instance.', WEB + 'scope/')
rel('holdsRights', 'holds', 'AUser', 'mmm:Rights', 'The Process Actions of the A-User are limited by the Rights it holds.', WEB + 'scope/')
rel('rendersAs', 'renders its response as', 'AUser', 'paf:PortableAvatar', 'The A-User renders its response as a Portable Avatar that speaks, moves its face and body and expresses a state congruent with the User State.', WEB + 'scope/')
rel('isModule', 'is', 'AUser', 'AUserModule', 'The A-User is a Module composed of AIMs.', WEB + 'scope/')
rel('governs', 'governs', 'AUserControl', 'aif:AIM', 'A-User Control governs the other AIMs and is the only interface between the A-User and the M-Instance.', WEB + 'scope/')
rel('issuesUnder', 'issues under', 'AUCExchange', 'Instruction', 'A Request states the Instruction under which A-User Control issues it.', DT + 'auc-bkn/')
rel('hasOutcome', 'has Outcome', 'AUCExchange', 'Outcome', 'A Response states the goal as it was understood and the Outcome; when not achieved, a Reason.', DT + 'auc-bkn/')
rel('hasReason', 'has Reason', 'AUCExchange', 'ReasonCode', 'When the Outcome is not achieved, the Response carries a Reason.', DT + 'auc-bkn/')
rel('proposes', 'proposes', 'BasicKnowledge', 'mmm:ProcessAction', 'Basic Knowledge proposes Process Actions conforming with the grammar of MMM-TEC; A-User Control validates and executes them.', DT + 'auc-bkn/')
rel('finalResponseOf', 'gives', 'BasicKnowledge', 'FinalResponse', 'The Final Response - text, Action Objects and Process Actions - goes from Basic Knowledge to A-User Formation only.', ARCH)
rel('expresses', 'expresses', 'FinalResponse', 'CommunicativeFunctionName', 'A Final Response may express Communicative Functions at a Level (0, 1 or 2) that Basic Knowledge declares.', DT + 'auc-bkn/')
rel('animates', 'animates', 'BodyAnimationObject', 'paf:PortableAvatar', 'A Body Animation Object animates the body, a Face Animation Object the face, of the Portable Avatar of the A-User, generated from an Action.')
rel('generatedFrom', 'is generated from', 'FaceAnimationObject', 'mmm:Action', 'A Face Animation Object is generated from an Action.')
rel('modulates', 'modulates', 'Modulation', 'mmc:PersonalityProfile', 'Modulation adapts and aligns a response to the User\'s Personal Status and to the A-User\'s Personality.')
rel('adaptsTo', 'adapts to', 'Modulation', 'mmc:PersonalStatus', 'Modulation adapts a response to the User\'s Personal Status.')
rel('contextOf', 'is part of', 'mmc:Context', 'mmm:MInstance', 'The Context is the part of the metaverse of interest to the A-User in a given Time Cue.')
rel('pointsTo', 'is pointed to by', 'Referent', 'UserOfTheAUser', 'A Referent is semantically pointed to or implied by the User\'s input, gesture, gaze or interaction.')
rel('measures', 'quantifies', 'SalienceScore', 'osd:AudioObject', 'A Salience score quantifies the perceptual prominence of an Audio Object within a given time window.')
rel('offeredBy', 'is offered by', 'Affordance', 'osd:Scene', 'Affordances are action possibilities offered by a scene or its objects.')
rel('governsSpace', 'govern', 'Constraints', None, 'Constraints govern spatial relationships and interactions.')
rel('containsScene', 'contains', 'Canvas', 'osd:Scene', 'The Canvas is the geometric container of the AV Scene, giving its coordinate system and dimensions.')
rel('hasSubAIM', 'has Sub-AIM', 'aif:CompositeAIM', 'aif:AIM', 'A Composite AIM is made of AIMs; control is by element or property, never by Sub-AIM.', AIM)

FINDINGS = [
    ('MMM-TEC version', 'PGM-AUA names MMM-TEC V2.2 (Scope; the grammar of Process Actions in AUC-BKN); this ontology references the ontology of MMM-TEC V3.0, the only one.'),
    ('User', 'PGM-AUA defines User as "the conversational partner of the A-User"; MMM-TEC as "a Process representing a human". Here the User of the A-User is a kind of MMM-TEC User. Action and Process Action are those of MMM-TEC (Table 6), defined by PGM-AUA in other words; Time Expression has no definition and is that of MPAI-OSD.'),
    ('Data Types table', 'The table has an empty row' + ('; the Data Types of the table without a schema of PGM-AUA V1.0: ' + ', '.join(sorted(n for a, n in TAB.items() if a not in HDR)) if any(a not in HDR for a in TAB) else '; every PGM Data Type of the table has its schema and its page') + '.'),
    ('AIMs', 'The AIMs of the AI Modules table without a page: ' + (', '.join(sorted(n for a, n in ACR.items() if a not in AIMPAGE)) or 'none') + '; without a schema: ' + (', '.join(sorted(n for a, n in ACR.items() if a not in AIMBY)) or 'none') + '.'),
    ('Vocabularies', 'The Communicative Functions and Behaviours (Gaze, Deictic, Nod, HeadShake ...) are close to the Behavior Markup Language (BML) and the Speech Acts and Discourse Roles to ISO 24617-2 dialogue acts: neither has an OWL form. The Process Action Status of Domain Access are the errors of the Process Action Response of MMM-TEC (closeMatch).'),
]


def t(x): return f'<{x}>' if x.startswith('http') else (x if ext(x) else f'pgm:{x}')

def ttl():
    q = lambda s: '"' + s.replace('\\', '\\\\').replace('"', '\\"') + '"@en'
    lit = lambda s: '"' + s.replace('\\', '\\\\').replace('"', '\\"') + '"'
    src = lambda s: f'<{s}>' if s.startswith('http') else q(s)
    out = [f'@prefix pgm: <{BASE}> .'] + [f'@prefix {k}: <{v}> .' for k, v in EXT.items()] + ['@prefix owl: <http://www.w3.org/2002/07/owl#> .', '@prefix rdfs: <http://www.w3.org/2000/01/rdf-schema#> .',
           '@prefix skos: <http://www.w3.org/2004/02/skos/core#> .', '@prefix dcterms: <http://purl.org/dc/terms/> .', '',
           f'<{BASE[:-1]}> a owl:Ontology ; rdfs:label "Ontology of PGM-AUA V1.0"@en ; owl:versionIRI <{BASE[:-1]}> ; owl:versionInfo "1.0" ;',
           '    ' + ' ; '.join(f'owl:imports <{EXT[k][:-1]}>' for k in IMPORTED) + ' ;',
           f'    dcterms:source <{WEB}> ; rdfs:comment "Specified by PGM-AUA V1.0, chapter Ontology. It imports the ontologies of MMM-TEC V3.0 (with MPAI-OSD V1.5, MPAI-PAF V1.6, MPAI-MMC V2.5 and CAE-ASM V1.0) and MPAI-AIF V3.0, and specifies the A-User. Every element has its source; elements marked MPAI choice say why."@en .', '']
    for c in CLASSES.values():
        L = [f'pgm:{c["id"]} a owl:Class ; rdfs:label {q(c["name"])} ; skos:definition {q(c["dfn"])} ; dcterms:source {src(c["src"])}'] + [f'rdfs:subClassOf {t(p)}' for p in c['parents']]
        if c['notation']: L.append(f'skos:notation {lit(c["notation"])}')
        if c['holder']: L.append(f'rdfs:seeAlso <{c["holder"]}>')
        L += [f'skos:{p} {t(o)}' for p, o in c['matches']]
        out.append(' ;\n    '.join(L) + ' .')
    out.append('')
    for r in RELATIONS:
        L = [f'pgm:{r["id"]} a owl:ObjectProperty ; rdfs:label {q(r["name"])} ; skos:definition {q(r["dfn"])} ; dcterms:source {src(r["src"])}']
        if r['dom']: L.append(f'rdfs:domain {t(r["dom"])}')
        if r['rng']: L.append(f'rdfs:range {t(r["rng"])}')
        out.append(' ;\n    '.join(L) + ' .')
    out.append('')
    for i in INDIVIDUALS:
        L = [f'pgm:{i["id"]} a owl:NamedIndividual, pgm:{i["cls"]} ; rdfs:label {q(i["name"])} ; skos:notation {lit(i["name"])} ; skos:definition {q(i["dfn"])}']
        if i['match']: L.append(f'skos:closeMatch {t(i["match"])}')
        out.append(' ;\n    '.join(L) + ' .')
    return '\n'.join(out) + '\n'


def chapter():
    e = html.escape
    name = {c['id']: c['name'] for c in CLASSES.values()}
    def words(n): return re.sub(r'(?<=[a-z])(?=[A-Z])', ' ', n).replace('M Instance', 'M-Instance')
    def nm(x):
        if x is None: return 'any'
        if ext(x):
            p, n = x.split(':', 1)
            return f'<a href="{EXTWEB[p][1]}">{EXTWEB[p][0]}: {e(words(n))}</a>'
        if x.startswith('http'): return f'<a href="{e(x)}">{e(x)}</a>'
        return e(name.get(x, x))
    def src(s):
        if not s.startswith('http'): return e(s)
        if s == DEF: return f'<a href="{DEF}">Definitions</a>'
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
    order = lambda *grp: sorted((c for c in CLASSES.values() if c['group'] in grp), key=lambda c: c['name'].lower())
    H = ['Class', 'Is a', 'Definition', 'Source', 'Related']
    parts = ['<p>PGM-AUA V1.0 specifies the ontology of Table 1 to Table 7: the A-User and the Terms of its Definitions, its Data Types, its AIMs, their relations and the vocabularies of its schemas. '
             'Every element has a definition and the source of that definition in this Technical Specification. An element marked <em>MPAI choice</em> has no definition of its own in this '
             'Technical Specification; the reason is given.</p>',
             '<p>The A-User is a User of an M-Instance: the M-Instance, its Users, Actions, Process Actions, Rights and Personae are those of MMM-TEC. This ontology imports the '
             f'<a href="{EXTWEB["mmm"][1]}">ontology of MMM-TEC V3.0</a> - and with it those of MPAI-OSD V1.5, MPAI-PAF V1.6, MPAI-MMC V2.5 and CAE-ASM V1.0 - and the '
             f'<a href="{EXTWEB["aif"][1]}">ontology of MPAI-AIF V3.0</a>: the A-User is a Module of AIMs. It specifies what is PGM-AUA\'s: the A-User, the H-User and the User it converses with, '
             'the Requests and Responses of A-User Control and the eight Instructions under which it issues them, the deliberation of Basic Knowledge, the evidence, salience and context of the '
             'perception chain, the Final Response and its Communicative Functions, the Human Commands of the responsible human.</p>',
             f'<p>The ontology in OWL is at <a href="{BASE[:-1]}.owl">{BASE[:-1]}.owl</a> (RDF/XML) and, the same in Turtle, at <a href="{BASE[:-1]}.ttl">{BASE[:-1]}.ttl</a>; '
             'this page and those files say the same thing. Other Standards reference its elements by their identifiers, which begin with ' + e(BASE) + '.</p>']
    parts.append(table('Table 1 – The A-User and the Terms', H, [row(c) for c in order('term')]))
    parts.append(table('Table 2 – The Data Types', H, [row(c) for c in order('dt')]))
    parts.append(table('Table 3 – The AIMs', ['AIM', 'Is a', 'Function', 'Source', 'Sub-AIMs'],
                       [[e(c['name']) + (f' ({e(c["notation"])})' if c['notation'] else ''), ', '.join(nm(p) for p in c['parents']), e(c['dfn']), src(c['src']), e(', '.join(c.get('subs', [])))] for c in order('aim')]))
    parts.append(table('Table 4 – The relations', ['Relation', 'From', 'To', 'Definition', 'Source'], [[e(r['name']), nm(r['dom']), nm(r['rng']), e(r['dfn']), src(r['src'])] for r in RELATIONS]))
    def vrow(c):
        ind = [i for i in INDIVIDUALS if i['cls'] == c['id']]
        if c['id'] == 'Instruction': v = '<br/>'.join(f'<strong>{e(i["name"])}</strong> - {e(i["dfn"])}' for i in ind)
        else: v = ', '.join(e(i['name']) + (f' ({nm(i["match"])})' if i['match'] else '') for i in ind)
        return [e(c['name']), e(c['dfn']), v, src(c['src'])]
    parts.append(table('Table 5 – The values', ['Class', 'Definition', 'Values', 'Source'], [vrow(c) for c in order('value')]))
    parts.append(table('Table 6 – The terms and Data Types PGM-AUA uses that other Standards own', ['Term', 'Owner', 'In PGM-AUA'], [[e(a), nm(b), e(d)] for a, b, d in OWNED]))
    parts.append(table('Table 7 – What the ontology found', ['Element', 'Finding'], [[e(a), e(b)] for a, b in FINDINGS]))
    return '\n'.join(parts)


if __name__ == '__main__':
    ids = list(CLASSES) + [r['id'] for r in RELATIONS] + [i['id'] for i in INDIVIDUALS]
    assert len(ids) == len(set(ids)), sorted({i for i in ids if ids.count(i) > 1})
    ok = lambda x: x is None or x in CLASSES or ext(x) or x.startswith('http')
    bad = [(c['id'], p) for c in CLASSES.values() for p in c['parents'] + [o for _, o in c['matches']] if not ok(p)] + [(r['id'], r['dom'], r['rng']) for r in RELATIONS if not (ok(r['dom']) and ok(r['rng']))]
    assert not bad, bad
    empty = [c['id'] for c in CLASSES.values() if not c['dfn']]
    assert not empty, empty
    text = ttl()
    g = rdflib.Graph().parse(data=text, format='turtle')
    open(os.path.join(HERE, 'pgm.ttl'), 'w', encoding='utf-8', newline='\n').write(text)
    open(os.path.join(HERE, 'pgm.owl'), 'w', encoding='utf-8', newline='\n').write(g.serialize(format='pretty-xml'))
    open(os.path.join(HERE, 'pgm-ontology.html'), 'w', encoding='utf-8', newline='\n').write(chapter())
    from collections import Counter
    print(len(CLASSES), 'classes', dict(Counter(c['group'] for c in CLASSES.values())), len(RELATIONS), 'relations,', len(INDIVIDUALS), 'values;', len(g), 'triples')
