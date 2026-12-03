r"""The ontology of MPAI-MMC V2.5 (2026-11-29; request: "build the MMC ontology. look at the many use cases to identify sources").

One list of elements gives the OWL file - mmc.owl in RDF/XML, mmc.ttl the same in Turtle - and the HTML of the chapter "Ontology", so that they say the same thing.

MPAI-MMC is human-machine conversation: what an Entity says, writes and shows, its Personal Status - Emotion, Cognitive State and Social Attitude, in Text, Speech,
Face and Body - and the Theory-of-Mind Data Types of its Entity State, the descriptors of text and speech, the translation, question answering and dialogue of its
Use Cases (Composite AIMs). The Objects, Scenes, Humans and space-time Data Types are of MPAI-OSD V1.5, the Avatar, Portable Avatar, Face and Body of MPAI-PAF V1.6,
the AIMs of MPAI-AIF V3.0: this ontology imports their ontologies.

The use cases point to their own vocabularies; each is referenced by its identifiers, nothing is copied:
  Personal Status (CWE, CPS, PSE, SPE, AMC, MCA, CAS, MEF)   W3C EmotionML (referenced by MPAI-MMC), in OWL as the Onyx ontology and its EmotionML vocabularies
                                                             http://www.gsi.upm.es/ontologies/onyx/ns#, .../onyx/vocabularies/emotionml/ns#  (big6 = Ekman, everyday categories)
  Text and Speech description (NLU, ETD, ASR, SCM)            NIF 2.0 Core  http://persistence.uni-leipzig.org/nlp2rdf/ontologies/nif-core#
  Translation (TST, TTT, STD, MTS)                             Lexvo  http://lexvo.org/ontology#
  Discourse, roles and time (ISO 24617 Data Types)            W3C OWL-Time  http://www.w3.org/2006/time#  and PreMOn  http://premon.fbk.eu/ontology/core#
  Question answering, dialogue, newspaper (MQA, AMQ, EDP, NPR) schema.org  https://schema.org/

    python ontologies/MMC/V2.5/make_mmc_ontology.py      -> beside it: mmc.ttl, mmc.owl and mmc-ontology.html (the chapter's content)
"""
import html, json, os, re
import rdflib

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, '..', '..', '..', '..'))
HOST = 'https://ontologies.mpai.community'
BASE = HOST + '/MMC/V2.5/mmc#'
EML = 'http://www.gsi.upm.es/ontologies/onyx/vocabularies/emotionml/ns#'
EXT = {'aif': HOST + '/AIF/V3.0/aif#', 'osd': HOST + '/OSD/V1.5/osd#', 'paf': HOST + '/PAF/V1.6/paf#', 'onyx': 'http://www.gsi.upm.es/ontologies/onyx/ns#', 'eml': EML,
       'nif': 'http://persistence.uni-leipzig.org/nlp2rdf/ontologies/nif-core#', 'lvont': 'http://lexvo.org/ontology#', 'time': 'http://www.w3.org/2006/time#',
       'pmo': 'http://premon.fbk.eu/ontology/core#', 'schema': 'https://schema.org/'}
EXTNAME = {'onyx': 'Onyx', 'eml': 'EmotionML', 'nif': 'NIF', 'lvont': 'Lexvo', 'time': 'OWL-Time', 'pmo': 'PreMOn', 'schema': 'schema.org'}
IMPORTED = ('aif', 'osd', 'paf')
WEB = 'https://mpai.community/standards/mpai-mmc/v2-5/'
DEF, DT, AIM = WEB + 'definitions/', WEB + 'data-types/', WEB + 'ai-modules/'
SCH = 'https://services.mpai.community/schemas/MMC/V2.5/'
CHOICE = 'MPAI choice'

SRC = json.load(open(os.path.join(HERE, 'sources', 'mmc-pages.json'), encoding='utf-8'))
PAGES = {p['slug']: p for p in SRC['pages']}
SCHEMAS = {f[:-5]: json.load(open(os.path.join(ROOT, 'Services', 'schemas', 'MMC', 'V2.5', 'data', f), encoding='utf-8')) for f in os.listdir(os.path.join(ROOT, 'Services', 'schemas', 'MMC', 'V2.5', 'data'))}
AIMSCH = {f[:-5]: json.load(open(os.path.join(ROOT, 'Services', 'schemas', 'MMC', 'V2.5', 'AIMs', f), encoding='utf-8')) for f in os.listdir(os.path.join(ROOT, 'Services', 'schemas', 'MMC', 'V2.5', 'AIMs'))}

def ext(x): return isinstance(x, str) and ':' in x and x.split(':')[0] in EXT
def ref(x): return EXT[x.split(':')[0]] + x.split(':', 1)[1] if ext(x) else BASE + x
def cid(name): return re.sub(r'[^A-Za-z0-9]', '', re.sub(r'(^|[\s\-–/(])([a-z])', lambda m: m.group(1) + m.group(2).upper(), name))
def flat(t): return re.sub(r'\s+', ' ', t.replace('\n', ' ')).replace('‑', '-').replace('­', '').strip()
def short(d, n=600):
    if not d or len(d) <= n: return d
    cut = d[:n]; k = cut.rfind('. ')
    return cut[:k + 1] if k > 200 else cut.rstrip() + ' ...'
def pagedef(p):
    t = flat(p['text'])
    m = re.search(r'Performance Assessment\s+Definition\s+(.*?)\s+(?:Functional Requirements|Syntax|Semantic Representation)', t)
    if m and len(m.group(1)) > 20: return m.group(1).strip()
    parts = re.split(r'1\.?\s*(?:Definition|Functions?)\s', t)
    if len(parts) < 2: return None
    d = re.split(r'\s2\.?\s*(Functional Requirements|Syntax|Reference Model|Reference Architecture)|\s(Receives|Functional Requirements)\s', parts[-1])[0].strip()
    if d.endswith(':'):
        d = re.split(r'\s2\.?\s*(Functional Requirements|Syntax|Reference Model|Reference Architecture)', parts[-1])[0].strip()
    return short(d) or None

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
ROWS = [(r[0].strip(), flat(r[1]) if len(r) > 1 else '') for r in PAGES['definitions']['tables'][1:]]
OWNERS = {'Spatial Attitude': 'osd:SpatialAttitude', 'Audio': 'osd:Audio', 'Audio Object': 'osd:AudioObject', 'Audio Scene': 'osd:AudioSceneDescriptors', 'Multimodal Object': 'osd:MultimodalObject',
          'Multimodal Scene': 'osd:MultimodalSceneDescriptors', 'Avatar': 'paf:Avatar', 'Avatar Model': 'paf:Avatar', 'Connected Autonomous Vehicle': 'https://ontologies.mpai.community/CAV2/V2.0/cav#CAV',
          'Data': 'osd:Data', 'Data Format': 'osd:DataFormat', 'Data Type': 'aif:DataType', 'Environment': 'osd:Environment', 'Face': 'paf:Face', 'Human': 'osd:Human', 'Digital Human': 'osd:DigitalHuman',
          'Digitised Human': 'osd:DigitisedHuman', 'Virtual Human': 'osd:VirtualHuman', 'Identifier': 'osd:Identifier', 'Orientation': 'osd:Orientation', 'Portable Avatar': 'paf:PortableAvatar',
          'Point of View': 'osd:PointOfView', 'Position': 'osd:Position', 'Scene': 'osd:Scene', 'Speech': 'osd:Speech', 'Text': 'osd:Text', 'Visual Object': 'osd:VisualObject', 'Descriptor': 'osd:Descriptor'}
SUFFIX = {'Attitude', 'Human'}
OWNED, FIND = [], []
top = None
for term, dfn in ROWS:
    if term.startswith('–') or term.startswith('-'):
        sub = term.lstrip('–- ').strip()
        name = f'{sub} {top}' if top in SUFFIX else f'{top} {sub}'
    else:
        top = name = term
    if not dfn: continue
    abbr = None
    m = re.match(r'^\(([^)]*)\)\s*(.*)$', dfn)
    if m: abbr, dfn = m.group(1), m.group(2)
    if name in OWNERS: OWNED.append((name, OWNERS[name], dfn)); continue
    if name == 'Meaning': OWNED.append((name, 'TextDescriptorsObject', dfn + ' [Discontinued as a Data Type: what it carries is in the Text Descriptors Object.]')); continue
    cls(name.replace('Colour (of speech)', 'Colour of Speech'), [], dfn, DEF, notation=abbr)

# ---- 2 the Data Types
TAB = {}
for r in PAGES['data-types']['tables']:
    if len(r) >= 6:
        for a, n in ((r[0], r[1]), (r[3], r[4])):
            if a.startswith('MMC-'): TAB[cid(n)] = (a, n)
DTFOUND = {}
for slug, p in PAGES.items():
    if p['parent'] != 36490: continue
    js = [s for s in p['syntax'] if s.endswith('.json') and '/MMC/' in s]
    name = ' '.join({'id': 'ID', 'hci': 'HCI', 'ps': 'PS'}.get(w, w.capitalize()) for w in slug.split('-') if w != '2')
    name = {'Text Descriptors': 'Text Descriptors Object', 'Goal': 'Goal'}.get(name, name)
    i = cid(name)
    js = sorted(js, key=lambda x: x.split('/')[-1][:-5].lower() != i.lower())
    sname = js[0].split('/')[-1][:-5] if js else None
    if i in DTFOUND: FIND.append(('Pages', f'Two pages for {name}: {DTFOUND[i]} and {slug}.')); continue
    DTFOUND[i] = slug
    hdr = None
    if sname in SCHEMAS:
        h = SCHEMAS[sname].get('properties', {}).get('Header', {}); hdr = h.get('const') or h.get('pattern')
    acr = (hdr.rsplit('-V', 1)[0] if i == 'TextDescriptorsObject' and hdr else None) or TAB.get(i, (None,))[0] or (hdr.rsplit('-V', 1)[0] if hdr else None)
    cls(name, [], pagedef(p) or '', DT + slug + '/', 'dt', notation=acr, holder=js[0] if js else None)
    CLASSES[i]['group'] = 'dt'; CLASSES[i]['page'] = DT + slug + '/'
    CLASSES[i]['schemaExists'] = sname in SCHEMAS
# the Personal Status family
for i in ('Emotion', 'CognitiveState', 'SocialAttitude'): CLASSES[i]['parents'].append('Factor')
for m in ('Text', 'Speech', 'Face', 'Body'): CLASSES[m + 'PersonalStatus']['parents'].append('PersonalStatus')
for i in ('Belief', 'Goal', 'Intent', 'Knowledge', 'Motivation'): CLASSES[i]['parents'].append('MentalState')
cls('Mental State', [], 'A state of an Entity modelled by the Theory of Mind: a Belief, a Goal, an Intent, Knowledge or a Motivation.', CHOICE + ': the common class of the Theory-of-Mind Data Types (Entity State page)', cid_='MentalState')
cls('Entity Personal Status', ['PersonalStatus'], 'The Personal Status of an Entity, with its four Modalities.', CHOICE + ': the schema EntityPersonalStatus.json has no page', 'dt', holder=SCH + 'data/EntityPersonalStatus.json')

# ---- 3 the AIMs and Use Cases
ACR = {}
for r in PAGES['ai-modules']['tables']:
    if len(r) >= 6:
        for a, n in ((r[0], r[1]), (r[3], r[4])):
            if a.startswith('MMC-'): ACR[cid(n)] = a
USECASES = {'AnswerToMultimodalQuestion', 'ConversationAboutAScene', 'ConversationWithPersonalStatus', 'ConversationWithEmotion', 'MultimodalQuestionAnswering', 'TextAndSpeechTranslation'}
for slug, p in PAGES.items():
    if p['parent'] != 37491: continue
    name = ' '.join({'ps': 'PS', 'json': 'JSON', 'a': 'a', 'and': 'and', 'with': 'with', 'about': 'About', 'to': 'to'}.get(w, w.capitalize()) for w in slug.split('-'))
    name = {'Answer to Multimodal Question': 'Answer to Multimodal Question', 'Text to Speech': 'Text-To-Speech', 'Text to Speech with Descriptors': 'Text-to-Speech with Descriptors',
            'Text to Text Translation': 'Text-to-Text Translation', 'Conversation About a Scene': 'Conversation About a Scene', 'PS Text Interpretation': 'PS-Text Interpretation',
            'PS Speech Interpretation': 'PS-Speech Interpretation'}.get(name, name)
    i = cid(name)
    sch = [s for s in p['syntax'] if '/AIMs/' in s]
    sname = re.sub(r'[^A-Za-z]', '', i)
    js = next((k for k in AIMSCH if k.lower() == i.lower()), None)
    composite = bool(js and AIMSCH[js].get('SubAIMs'))
    subs = [x.get('AIMType', '') for x in (AIMSCH[js].get('SubAIMs') or [])] if js else []
    cls(name, ['aif:CompositeAIM' if composite else 'aif:BasicAIM'], pagedef(p) or '', AIM + slug + '/', 'usecase' if i in USECASES else 'aim',
        notation=ACR.get(i) or re.search(r'\((MMC[‑-]\w+)\)', flat(p['text'])).group(1).replace('‑', '-') if re.search(r'\((MMC[‑-]\w+)\)', flat(p['text'])) else ACR.get(i),
        holder=SCH + 'AIMs/' + js + '.json' if js else None)
    CLASSES[i]['subs'] = subs

# ---- matches to the vocabularies of the use cases
def M(i, *ms): CLASSES[i]['matches'] += [m for m in ms if m not in CLASSES[i]['matches']]
M('Emotion', ('closeMatch', 'onyx:Emotion')); M('PersonalStatus', ('relatedMatch', 'onyx:EmotionSet')); M('Grade', ('relatedMatch', 'eml:intensity-dimension'))
M('Factor', ('relatedMatch', 'onyx:EmotionCategory')); M('Manifestation', ('relatedMatch', 'onyx:EmotionAnalysis'))
M('TextWord', ('closeMatch', 'nif:Word')); M('TextSegment', ('relatedMatch', 'nif:Sentence'), ('relatedMatch', 'nif:Phrase')); M('TextDescriptorsObject', ('relatedMatch', 'nif:Annotation'))
M('TimeEventExpression', ('relatedMatch', 'time:TemporalEntity')); M('PredicateRoleMapping', ('relatedMatch', 'pmo:SemanticRole'))
M('Intention', ('relatedMatch', 'schema:Question')); M('HCIMemoryData', ('relatedMatch', 'schema:Message'), ('relatedMatch', 'schema:Conversation'))
M('NewspaperReading', ('relatedMatch', 'schema:Newspaper')); M('Summary', ('relatedMatch', 'schema:CreativeWork'))
M('AnswerToQuestionModule', ('relatedMatch', 'schema:Answer')); M('TextToTextTranslation', ('relatedMatch', 'nif:Translation'))
M('Entity', ('relatedMatch', 'onyx:Media') if False else ('relatedMatch', 'osd:DigitalHuman'))

# ---- 4 values: the vocabularies of Emotion, Cognitive State and Social Attitude, and of the Theory-of-Mind Data Types
INDIVIDUALS = []
EMLTERMS = set()
try:
    _g = rdflib.Graph().parse(os.path.join(os.environ.get('EMLDIR', ''), 'onyx-eml.rdf'), format='xml') if os.environ.get('EMLDIR') else None
except Exception: _g = None
BIG6 = {'ANGER': 'big6_anger', 'DISGUST': 'big6_disgust', 'FEAR': 'big6_fear', 'HAPPINESS': 'big6_happiness', 'SADNESS': 'big6_sadness', 'SURPRISE': 'big6_surprise'}
EVERYDAY = {'affectionate', 'afraid', 'amused', 'angry', 'bored', 'confident', 'content', 'disappointed', 'excited', 'happy', 'interested', 'loving', 'pleased', 'relaxed', 'sad', 'satisfied', 'worried'}
def vocab(factor, prop):
    s = SCHEMAS[{'Emotion': 'Emotion', 'CognitiveState': 'CognitiveState', 'SocialAttitude': 'SocialAttitude'}[factor]]['properties'][prop]['properties']
    ccls = factor + 'Category'; tcls = factor + 'Term'
    nm = re.sub(r'(?<=[a-z])(?=[A-Z])', ' ', factor)
    cls(nm + ' Category', [], f'A category of {nm}, with its general and specific adjectival labels.', SCH + 'data/' + factor + '.json', 'value', cid_=ccls, holder=SCH + 'data/' + factor + '.json')
    cls(nm + ' Label', [], f'A general or specific adjectival label of a {nm} Category.', SCH + 'data/' + factor + '.json', 'value', cid_=tcls, holder=SCH + 'data/' + factor + '.json')
    for cat, body in s.items():
        ci = ccls + cid(cat.title())
        mt = [('closeMatch', 'eml:' + BIG6[cat])] if cat in BIG6 else []
        INDIVIDUALS.append(dict(id=ci, name=cat, cls=ccls, broader=None, match=mt))
        for gen, spec in body.get('properties', {}).get('GeneralAdjectival', {}).get('properties', {}).items():
            gi = tcls + cid(gen.replace('/', ' '))
            g1 = gen.split('/')[0]
            if gi not in {x['id'] for x in INDIVIDUALS}:
                INDIVIDUALS.append(dict(id=gi, name=gen, cls=tcls, broader=ci, match=[('closeMatch', 'eml:everyday-categories_' + g1)] if g1 in EVERYDAY else []))
            for sp in spec.get('enum', []):
                si = tcls + cid(sp.replace('/', ' '))
                if si == gi or si in {x['id'] for x in INDIVIDUALS}: continue
                s1 = sp.split('/')[0]
                INDIVIDUALS.append(dict(id=si, name=sp, cls=tcls, broader=gi, match=[('closeMatch', 'eml:everyday-categories_' + s1)] if s1 in EVERYDAY else []))
vocab('Emotion', 'EmotionCategory'); vocab('CognitiveState', 'CognitiveStateCategory'); vocab('SocialAttitude', 'SocialAttitudeCategory')
def find_enum(o, key):
    if isinstance(o, dict):
        for k, v in o.items():
            if k == key and isinstance(v, dict) and 'enum' in v: return v['enum']
            r = find_enum(v, key)
            if r: return r
    elif isinstance(o, list):
        for x in o:
            r = find_enum(x, key)
            if r: return r
for vid, schema, key, dfn in [('IntentCategory', 'Intent', 'Category', 'The category of an Intent.'), ('MotivationType', 'Motivation', 'Type', 'The type of a Motivation.'),
                               ('EpistemicStatus', 'Knowledge', 'EpistemicStatus', 'The epistemic status of a piece of Knowledge.'), ('Justification', 'Knowledge', 'type', 'How a piece of Knowledge is justified.'),
                               ('PredicateCategory', 'Proposition', 'PredicateCategory', 'The category of the predicate of a Proposition.'), ('PropositionModality', 'Proposition', 'Modality', 'The modality of a Proposition.'),
                               ('GoalActionType', 'Goal', 'ActionType', 'The type of action of the Objective of a Goal.')]:
    vals = find_enum(SCHEMAS[schema], key)
    cls(re.sub(r'(?<=[a-z])(?=[A-Z])', ' ', vid), [], dfn, SCH + 'data/' + schema + '.json', 'value', cid_=vid, holder=SCH + 'data/' + schema + '.json')
    for v in vals: INDIVIDUALS.append(dict(id=vid + cid(v.replace('_', ' ').replace('-', ' ')), name=v, cls=vid, broader=None, match=[]))
cls('Modality', [], CLASSES['Modality']['dfn'], DEF)
for v in ('Text', 'Speech', 'Face', 'Body'): INDIVIDUALS.append(dict(id='Modality' + v, name=v, cls='Modality', broader=None, match=[]))
CLASSES['Modality']['group'] = 'value'

# ---- relations
RELATIONS = []
def rel(rid, name, dom, rng, dfn, src=DEF): RELATIONS.append(dict(id=rid, name=name, dom=dom, rng=rng, dfn=dfn, src=src))
rel('hasFactor', 'has Factor', 'PersonalStatus', 'Factor', 'Personal Status is the ensemble of information internal to a person, including Emotion, Cognitive State and Attitude.')
rel('hasGrade', 'has Grade', 'Factor', None, 'The Grade is the intensity of a Factor.')
rel('inModality', 'is shown in', 'Manifestation', 'Modality', 'The manner of showing the Personal Status, or a subset of it, in any one of Speech, Face and Body.')
rel('ofModality', 'has Modality', 'PersonalStatus', 'Modality', 'A Personal Status is carried by Text, Speech, Face and Body: the Text, Speech, Face and Body Personal Status.', DT + 'personal-status/')
rel('hasCategory', 'has category', None, None, 'A Factor has a Category and adjectival labels (Emotion, Cognitive State, Social Attitude).', DT + 'emotion/')
rel('ofEntity', 'is of', 'PersonalStatus', 'Entity', 'The Personal Status is internal to an Entity: a real or Digital Human.')
rel('statusOf', 'is the state of', 'EntityState', 'Entity', 'The Entity State is a digital representation of the mental state of an Entity based on the Theory of Mind.', DT + 'entity-state/')
rel('hasMentalState', 'models', 'EntityState', 'MentalState', 'The Entity State models Beliefs, Intentions, Goals and Knowledge.', DT + 'entity-state/')
rel('hasContent', 'has content', 'Belief', 'Proposition', 'A Proposition is the content of a belief or knowledge statement.', DT + 'proposition/')
rel('knowledgeContent', 'has content', 'Knowledge', 'Proposition', 'A Proposition is the content of a belief or knowledge statement.', DT + 'proposition/')
rel('drives', 'drives', 'Motivation', 'Goal', 'Motivation energises and directs an Entity\'s behaviour toward achieving goals.', DT + 'motivation/')
rel('madeOfWords', 'is made of', 'TextSegment', 'TextWord', 'A Text Segment is made of Text Words.', DT + 'text-segment/')
rel('describesText', 'describes', 'TextDescriptorsObject', 'osd:Text', 'The Text Descriptors Object carries what is extracted from a Text: syntactic and semantic information, Personal Status and other information.', DT + 'text-descriptors/')
rel('describesSpeech', 'describes', 'SpeechDescriptorsObject', 'osd:Speech', 'The Speech Descriptors Object describes an utterance, enabling its reproduction with its Colour.', DT + 'speech-descriptors-object/')
rel('hasColour', 'has colour', 'SpeechDescriptorsObject', 'ColourOfSpeech', 'The Speech Descriptors give the Colour of the voice, independent of the Personal Status and language.', DEF)
rel('overlapsIn', 'overlaps in', 'SpeechOverlap', 'osd:SpeechObject', 'Speech Overlap represents the overlapping utterances of a Speech Object and their duration.', DT + 'speech-overlap/')
rel('analysesQuestion', 'is the goal of', 'Intention', 'osd:Text', 'The Intention is the result of analysis of the goal of an input question.')
rel('summarises', 'summarises', 'Summary', 'osd:Text', 'A Summary is an abridged outline of the utterance(s) of one or more Users possibly including their Personal Statuses.')
rel('turnOf', 'is a turn of', 'HCIMemoryData', 'EntityDialogueProcessing', 'HCI Memory Data is a turn of a dialogue between a user and a machine, as Entity Dialogue Processing gives it.', DT + 'hci-memory-data/')
rel('extends', 'extends', 'DomainKnowledge', None, 'Domain Knowledge extends the general knowledge of the language model of a machine to the domain in which it operates.', DT + 'domain-knowledge/')
rel('translatesInto', 'translates into', None, 'lvont:Language', 'A translation AIM gives a Text or a Speech in the language a Language Selector names.', AIM + 'text-and-speech-translation/')
rel('rendersAs', 'answers with', None, 'paf:PortableAvatar', 'The machine of a conversation answers with a Portable Avatar that speaks, with its Personal Status in speech, face and body.', AIM + 'multimodal-conversation-avatar/')
rel('representsEntity', 'represents', 'Entity', 'osd:Human', 'An Entity is a real or Digital Human.')
rel('timeRelation', 'relates in time', 'TimeEventRelation', 'TimeEventExpression', 'A Time Event Relation is a semantic link between two or more events or times that specifies how they are connected.', DT + 'time-event-relation/')
rel('hasSubAIM', 'has Sub-AIM', 'aif:CompositeAIM', 'aif:AIM', 'A Composite AIM - a Use Case - is made of AIMs.', AIM)

FINDINGS = [
    ('Definitions', 'The Definitions define terms of MPAI-OSD (Audio, Objects, Scenes, Data, Humans, Orientation, Position, Point of View, Spatial Attitude, Text, Speech, Identifier, Environment), MPAI-PAF (Avatar, Portable Avatar, Face), MPAI-AIF (Data Type) and MPAI-CAV (Connected Autonomous Vehicle) in other words; Meaning is still defined though discontinued as a Data Type (its content is in the Text Descriptors Object); "Avatar - Model" is an "inanimate avatar"; Factor names "Attitude" where the Data Type is Social Attitude.'),
    ('Data Types table', 'Text Descriptors Object is MMC-TXD in the table, MMC-TDO in its schema; Proposition is MMC-PRP in the table, MMC-BLF in its schema; EntityPersonalStatus.json and PersonalStatus.json share MMC-EPS; Personality Profile, ID Recognition Context and Predicate Role Mapping have pages and are not in the table.'),
    ('AIM acronyms', 'Personal Status Multiplexing is MMC-PMX in the AI Modules table, MMC-PSM on its page; the page of Newspaper Reading calls it Newspaper Reader.'),
    ('Pages and schemas', 'Personal Status has two pages (personal-status and personal-status-2); the Personality Profile page links Intent.json and names PersonalityProfile.json, which is not among the schemas; the schemas of Semantic Relations in Discourse, Discourse Structure Representation, Predicate Role Mapping, Time Event Expression, Time Event Relation, Personality Profile and ID Recognition Context are not among the MMC V2.5 schemas; Intent.json and Proposition.json reference "ontology/..." files (IntentCategories, Domains, Modality, PredicateCategories, PredicateClasses) that do not exist.'),
    ('Entity State', 'EntityState.json carries Spatial Attitude, Intentions, Motivation, Beliefs, Goals, Knowledge, Engagement, Focus and Temporal Cue; its page models Beliefs, Intentions, Goals and Knowledge. The ontology follows the page.'),
    ('EmotionML', 'MPAI-MMC references W3C EmotionML and Ekman. Of Ekman\'s six (the EmotionML "big6"), Anger, Disgust, Fear, Happiness and Sadness are Emotion Categories of MPAI-MMC; Surprise is a Cognitive State Category. The general labels that are EmotionML "everyday categories" are matched by identifier (through the Onyx ontology, which gives EmotionML in OWL).'),
    ('ISO 24617', 'Semantic Relations in Discourse, Discourse Structure Representation, Predicate Role Mapping and the Time Event Data Types follow parts of ISO 24617 (SemAF), which has no OWL form: time relations are related to OWL-Time, semantic roles to PreMOn (PropBank, VerbNet, FrameNet in OWL).'),
    ('No published ontology', 'Cognitive State and Social Attitude (Hobbs and Gordon), the Theory-of-Mind Data Types (Belief, Goal, Intent, Knowledge, Motivation, Proposition) and the Personality Profile (Big Five, HEXACO) have no ontology in common use: they are defined here only.'),
    ('Other MPAI ontologies', 'MPAI-PAF V1.6 references the Personal Status and Entity State of this ontology by their identifiers (it does not import it, as this ontology imports MPAI-PAF); MMM-TEC V3.0 and XRV-LTP V1.0 import it, for Personal Status, its Factors and, in MMM-TEC, the Summary.'),
]


def t(x): return f'<{x}>' if x.startswith('http') else (x if ext(x) else f'mmc:{x}')

def ttl():
    q = lambda s: '"' + s.replace('\\', '\\\\').replace('"', '\\"') + '"@en'
    lit = lambda s: '"' + s.replace('\\', '\\\\').replace('"', '\\"') + '"'
    src = lambda s: f'<{s}>' if s.startswith('http') else q(s)
    out = [f'@prefix mmc: <{BASE}> .'] + [f'@prefix {k}: <{v}> .' for k, v in EXT.items()] + ['@prefix owl: <http://www.w3.org/2002/07/owl#> .', '@prefix rdfs: <http://www.w3.org/2000/01/rdf-schema#> .',
           '@prefix skos: <http://www.w3.org/2004/02/skos/core#> .', '@prefix dcterms: <http://purl.org/dc/terms/> .', '',
           f'<{BASE[:-1]}> a owl:Ontology ; rdfs:label "Ontology of MPAI-MMC V2.5"@en ; owl:versionIRI <{BASE[:-1]}> ; owl:versionInfo "2.5" ;',
           '    ' + ' ; '.join(f'owl:imports <{EXT[k][:-1]}>' for k in IMPORTED) + ' ;',
           f'    dcterms:source <{WEB}> ; rdfs:comment "Specified by MPAI-MMC V2.5, chapter Ontology. It imports the ontologies of MPAI-AIF V3.0, MPAI-OSD V1.5 and MPAI-PAF V1.6; terms of W3C EmotionML (as the Onyx ontology), NIF, Lexvo, W3C OWL-Time, PreMOn and schema.org are referenced by their identifiers. Every element has its source; elements marked MPAI choice say why."@en .', '']
    for c in CLASSES.values():
        L = [f'mmc:{c["id"]} a owl:Class ; rdfs:label {q(c["name"])} ; skos:definition {q(c["dfn"])} ; dcterms:source {src(c["src"])}'] + [f'rdfs:subClassOf {t(p)}' for p in c['parents']]
        if c['notation']: L.append(f'skos:notation {lit(c["notation"])}')
        if c['holder']: L.append(f'rdfs:seeAlso <{c["holder"]}>')
        L += [f'skos:{p} {t(o)}' for p, o in c['matches']]
        out.append(' ;\n    '.join(L) + ' .')
    out.append('')
    for r in RELATIONS:
        L = [f'mmc:{r["id"]} a owl:ObjectProperty ; rdfs:label {q(r["name"])} ; skos:definition {q(r["dfn"])} ; dcterms:source {src(r["src"])}']
        if r['dom']: L.append(f'rdfs:domain {t(r["dom"])}')
        if r['rng']: L.append(f'rdfs:range {t(r["rng"])}')
        out.append(' ;\n    '.join(L) + ' .')
    out.append('')
    for i in INDIVIDUALS:
        L = [f'mmc:{i["id"]} a owl:NamedIndividual, mmc:{i["cls"]} ; rdfs:label {q(i["name"])} ; skos:notation {lit(i["name"])}']
        if i['broader']: L.append(f'skos:broader mmc:{i["broader"]}')
        L += [f'skos:{p} {t(o)}' for p, o in i['match']]
        out.append(' ;\n    '.join(L) + ' .')
    return '\n'.join(out) + '\n'


def chapter():
    e = html.escape
    name = {c['id']: c['name'] for c in CLASSES.values()}
    iname = {i['id']: i['name'] for i in INDIVIDUALS}
    EXTWEB = {'osd': ('MPAI-OSD', 'https://mpai.community/standards/mpai-osd/v1-5/ontology/'), 'paf': ('MPAI-PAF', 'https://mpai.community/standards/mpai-paf/v1-6/ontology/'),
              'aif': ('MPAI-AIF', 'https://mpai.community/standards/mpai-aif/v3-0/ontology/')}
    def words(n): return re.sub(r'(?<=[a-z])(?=[A-Z])', ' ', n)
    def nm(x):
        if x is None: return 'any'
        if x.startswith('http'): return f'<a href="{e(x)}">{e(x.split("#")[-1] if "#" in x else x.split("community/")[1])}</a>'
        if ext(x):
            p, n = x.split(':', 1)
            if p in EXTWEB: return f'<a href="{EXTWEB[p][1]}">{EXTWEB[p][0]}: {e(words(n))}</a>'
            return f'<a href="{e(ref(x))}">{EXTNAME[p]}: {e(n)}</a>'
        return e(name.get(x, x))
    def src(s):
        if not s.startswith('http'): return e(s)
        if s == DEF: return f'<a href="{DEF}">Definitions</a>'
        return f'<a href="{e(s)}">{e(s.replace(WEB, "").strip("/").split("/")[-1].replace("-", " ").title() or "MMC")}</a>'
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
    H = ['Class', 'Is a', 'Definition', 'Source', 'Close to']
    order = lambda *grp: sorted((c for c in CLASSES.values() if c['group'] in grp), key=lambda c: c['name'].lower())
    parts = ['<p>MPAI-MMC V2.5 specifies the ontology of Table 1 to Table 7: the Terms of its Definitions, its Data Types, its Use Cases and AIMs, their relations and the values of its schemas - '
             'among them the categories and labels of Emotion, Cognitive State and Social Attitude. Every element has a definition and the source of that definition in this Technical Specification. '
             'An element marked <em>MPAI choice</em> has no definition of its own in this Technical Specification; the reason is given.</p>',
             '<p>The Objects, Scenes, Humans and the space-time Data Types are of MPAI-OSD V1.5; the Avatar, the Portable Avatar, the Face and the Body of MPAI-PAF V1.6; the AIMs of MPAI-AIF V3.0. '
             'This ontology imports their ontologies (Table 6) and defines what MPAI-MMC adds: the Personal Status with its Factors and Modalities, the Theory-of-Mind Data Types of the Entity State, '
             'the descriptors of text and speech, and the AIMs of its Use Cases.</p>',
             '<p>The Use Cases point to vocabularies of their own, given by their identifiers, nothing copied: for the Personal Status, W3C <a href="https://www.w3.org/TR/emotionml/">EmotionML</a>, '
             'which MPAI-MMC references, in OWL as the <a href="http://www.gsi.upm.es/ontologies/onyx/">Onyx</a> ontology and its EmotionML vocabularies; for the descriptors of text, '
             '<a href="https://persistence.uni-leipzig.org/nlp2rdf/">NIF</a>; for translation, <a href="http://lexvo.org/">Lexvo</a> languages; for the Data Types that follow ISO 24617, W3C '
             '<a href="https://www.w3.org/TR/owl-time/">OWL-Time</a> and <a href="https://premon.fbk.eu/">PreMOn</a>; for questions, dialogue and newspapers, <a href="https://schema.org/">schema.org</a>.</p>',
             f'<p>The ontology in OWL is at <a href="{BASE[:-1]}.owl">{BASE[:-1]}.owl</a> (RDF/XML) and, the same in Turtle, at <a href="{BASE[:-1]}.ttl">{BASE[:-1]}.ttl</a>; '
             'this page and those files say the same thing. Other Standards reference its elements by their identifiers, which begin with ' + e(BASE) + '.</p>']
    parts.append(table('Table 1 – The Terms', H, [row(c) for c in order('term')]))
    parts.append(table('Table 2 – The Data Types', H, [row(c) for c in order('dt')]))
    parts.append(table('Table 3 – The Use Cases and the AIMs', ['Use Case or AIM', 'Is a', 'Function', 'Source', 'Sub-AIMs'],
                       [[('<strong>' if c['group'] == 'usecase' else '') + e(c['name']) + (f' ({e(c["notation"])})' if c['notation'] else '') + ('</strong>' if c['group'] == 'usecase' else ''),
                         ', '.join(nm(p) for p in c['parents']), e(c['dfn']), src(c['src']), e(', '.join(x.rsplit('-V', 1)[0] for x in c.get('subs', [])))] for c in order('usecase', 'aim')]))
    parts.append(table('Table 4 – The relations', ['Relation', 'From', 'To', 'Definition', 'Source'], [[e(r['name']), nm(r['dom']), nm(r['rng']), e(r['dfn']), src(r['src'])] for r in RELATIONS]))
    def vrow(c):
        ind = [i for i in INDIVIDUALS if i['cls'] == c['id']]
        if c['id'].endswith('Term'):
            groups = {}
            for i in ind: groups.setdefault(i['broader'], []).append(i)
            txt = '; '.join(f'{e(iname.get(b, ""))}: ' + ', '.join(e(i['name']) + (f' ({nm(i["match"][0][1])})' if i['match'] else '') for i in v) for b, v in groups.items())
        else:
            txt = ', '.join(e(i['name']) + (f' ({nm(i["match"][0][1])})' if i['match'] else '') for i in ind)
        return [e(c['name']), e(c['dfn']), txt, src(c['src'])]
    parts.append(table('Table 5 – The values', ['Class', 'Definition', 'Values', 'Source'], [vrow(c) for c in order('value')]))
    parts.append(table('Table 6 – The terms MPAI-MMC defines that other Standards own', ['Term', 'Owner', 'Definition in MPAI-MMC'], [[e(a), nm(b), e(d)] for a, b, d in OWNED]))
    parts.append(table('Table 7 – What the ontology found', ['Element', 'Finding'], [[e(a), e(b)] for a, b in FINDINGS + FIND]))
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
    open(os.path.join(HERE, 'mmc.ttl'), 'w', encoding='utf-8', newline='\n').write(text)
    open(os.path.join(HERE, 'mmc.owl'), 'w', encoding='utf-8', newline='\n').write(g.serialize(format='pretty-xml'))
    open(os.path.join(HERE, 'mmc-ontology.html'), 'w', encoding='utf-8', newline='\n').write(chapter())
    from collections import Counter
    print(len(CLASSES), 'classes', dict(Counter(c['group'] for c in CLASSES.values())), len(RELATIONS), 'relations,', len(INDIVIDUALS), 'values;', len(g), 'triples')
