r"""The ontology of CAE-USC V2.5 (2026-11-29; request: "build the CAE-USC ontology").

One list of elements gives the OWL file - cae-usc.owl in RDF/XML, cae-usc.ttl the same in Turtle - and the HTML of the chapter "Ontology", so that they say the same thing.

CAE-USC V2.5 specifies five Use Cases. Audio Recording Preservation (ARP) and Enhanced Audioconference Experience (EAE) are audio: the preservation of open-reel
tapes, the audio scene of a meeting room. Add Emotion to Speech (AES), Speak Model with Emotion (SME) and Speech Restoration System (SRS) are speech: they add Emotion to speech and synthesise
the damaged parts of a speaker's recording - the domain of MPAI-MMC, whose Emotion, Speech Features and Speech Descriptors Object they use (request, 2026-11-29:
"the only use cases that are really CAE are EAE and ARP, while ERS and SRS are really MMC"). Every element says its Use Case; the published Standard is not changed.

It imports the ontologies of MPAI-AIF V3.0 (the AIMs), MPAI-OSD V1.5 (Audio and Speech Objects, Scene Descriptors and Geometry, Space-Time) and MPAI-MMC V2.5
(Emotion, Speech Features, Speech Descriptors Object). Close concepts of other ontologies are given by their identifiers; nothing is copied:
  PREMIS 3 (Library of Congress; preservation: IASA TC-04 is referenced by ARP)   http://www.loc.gov/premis/rdf/v3/
  EBUCore (EBU; audio formats, tracks, objects of ITU-R BS.2088 / ADM)            http://www.ebu.ch/metadata/ontologies/ebucore/ebucore#
  W3C SOSA (the microphones of an array)                                          http://www.w3.org/ns/sosa/
  W3C OWL-Time (Time Code, Time Label)                                            http://www.w3.org/2006/time#

    python ontologies/CAE1/V2.5/make_cae_usc_ontology.py      -> beside it: cae-usc.ttl, cae-usc.owl and cae-usc-ontology.html (the chapter's content)
"""
import html, json, os, re
import rdflib

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, '..', '..', '..', '..'))
HOST = 'https://ontologies.mpai.community'
BASE = HOST + '/CAE1/V2.5/cae-usc#'
EXT = {'aif': HOST + '/AIF/V3.0/aif#', 'osd': HOST + '/OSD/V1.5/osd#', 'mmc': HOST + '/MMC/V2.5/mmc#', 'premis': 'http://www.loc.gov/premis/rdf/v3/',
       'ebucore': 'http://www.ebu.ch/metadata/ontologies/ebucore/ebucore#', 'sosa': 'http://www.w3.org/ns/sosa/', 'time': 'http://www.w3.org/2006/time#'}
EXTNAME = {'premis': 'PREMIS', 'ebucore': 'EBUCore', 'sosa': 'SOSA', 'time': 'OWL-Time'}
IMPORTED = ('aif', 'osd', 'mmc')
WEB = 'https://mpai.community/standards/mpai-cae/usc/v2-5/'
DEF, DT, AIM = WEB + 'definitions/', WEB + 'data-types/', WEB + 'ai-modules/'
SCH = 'https://services.mpai.community/schemas/CAE1/V2.5/'
CHOICE = 'MPAI choice'
UCNAME = {'ARP': 'Audio Recording Preservation', 'EAE': 'Enhanced Audioconference Experience', 'AES': 'Add Emotion to Speech', 'SME': 'Speak Model with Emotion', 'SRS': 'Speech Restoration System', '': 'all'}

SRC = json.load(open(os.path.join(HERE, 'sources', 'cae-usc-pages.json'), encoding='utf-8'))
PAGES = {p['slug']: p for p in SRC['pages']}
AIMSCH = {f[:-5]: json.load(open(os.path.join(ROOT, 'Services', 'schemas', 'CAE1', 'V2.5', 'AIMs', f), encoding='utf-8')) for f in os.listdir(os.path.join(ROOT, 'Services', 'schemas', 'CAE1', 'V2.5', 'AIMs'))}

def ext(x): return isinstance(x, str) and ':' in x and x.split(':')[0] in EXT
def ref(x): return EXT[x.split(':')[0]] + x.split(':', 1)[1] if ext(x) else BASE + x
def cid(name): return re.sub(r'[^A-Za-z0-9]', '', re.sub(r'(^|[\s\-–/(])([a-z])', lambda m: m.group(1) + m.group(2).upper(), name))
def flat(t): return re.sub(r'\s+', ' ', t.replace('\n', ' ')).replace('‑', '-').replace('­', '').strip()
def short(d, n=600):
    if not d or len(d) <= n: return d
    cut = d[:n]; k = cut.rfind('. ')
    return cut[:k + 1] if k > 200 else cut.rstrip() + ' ...'

CLASSES = {}
def cls(name, parents=(), dfn='', src=DEF, group='term', uc='', cid_=None, notation=None, holder=None, matches=()):
    i = cid_ or cid(name)
    CLASSES[i] = dict(id=i, name=name, parents=list(parents), dfn=dfn, src=src, group=group, uc=uc, notation=notation, holder=holder, matches=list(matches))
    return i

# ---- 1 the Definitions
ROWS = [(r[0].strip(), flat(r[1])) for r in PAGES['definitions']['tables'][1:] if len(r) > 1]
OWNERS = {'Audio Object': 'osd:AudioObject', 'Audio Scene Geometry': 'osd:AudioSceneGeometry', 'Audio Data': 'osd:Audio', 'Emotion': 'mmc:Emotion', 'Speech Features': 'mmc:SpeechFeatures',
          'JSON': None}
UC = {'ARP': ['Access Copy Files', 'Capstan', 'Editing List', 'Irregularity', 'Irregularity File', 'Irregularity Image', 'Preservation Audio File', 'Preservation Audio-Visual File',
              'Preservation Image', 'Preservation Master Files', 'Restored Audio Files', 'Useful Signal'],
      'AES': ['Degree', 'Emotionless Speech', 'Speech With Emotion File'],
      'SME': ['Model Utterance'],
      'EAE': ['Audio Channel', 'Microphone Array Geometry', 'Multichannel Audio', 'Multichannel Audio Stream', 'Spherical Coordinate System', 'Spherical Grid Resolution', 'Transform Audio',
              'Enhanced Transform Audio', 'Passthrough AIM'],
      'SRS': ['Damaged List', 'Damaged Section', 'Damaged Segment', 'Neural Network Speech Model', 'Restored Speech Segment', 'Speech Segments for Modelling', 'Text List']}
UCOF = {t: u for u, ts in UC.items() for t in ts}
OWNED = []
PARENTS = {'Audio File': ['osd:AudioObject'], 'Audio Segment': ['AudioBlock'], 'Speech File': ['osd:SpeechObject'], 'Speech Segment': ['osd:SpeechObject'], 'Damaged Segment': ['SpeechSegment'],
           'Damaged Section': ['SpeechSegment'], 'Restored Speech Segment': ['SpeechSegment'], 'Speech With Emotion File': ['SpeechFile'], 'Emotionless Speech': ['AudioFile'],
           'Model Utterance': ['AudioSegment'], 'Preservation Audio File': ['AudioFile'], 'Preservation Audio-Visual File': ['AudioVisualFile'], 'Transform Audio': ['osd:AudioObject'],
           'Enhanced Transform Audio': ['TransformAudio'], 'Passthrough AIM': ['aif:AIM']}
MATCH = {'Irregularity': [('closeMatch', 'premis:Event')], 'Preservation Master Files': [('relatedMatch', 'premis:Representation')], 'Access Copy Files': [('relatedMatch', 'premis:Representation')],
         'Restored Audio Files': [('relatedMatch', 'premis:Representation')], 'Preservation Audio File': [('relatedMatch', 'premis:File')], 'Audio File': [('relatedMatch', 'ebucore:MediaResource')],
         'Audio-Visual File': [('relatedMatch', 'ebucore:MediaResource')], 'Audio Channel': [('relatedMatch', 'ebucore:AudioTrack')], 'Multichannel Audio Stream': [('relatedMatch', 'ebucore:AudioStream')],
         'Microphone Array Geometry': [('relatedMatch', 'sosa:Platform')], 'Time Code': [('relatedMatch', 'time:Instant')], 'Time Label': [('relatedMatch', 'time:TemporalPosition')],
         'Editing List': [('relatedMatch', 'premis:Event')], 'Neural Network Speech Model': [], 'Degree': [('relatedMatch', 'mmc:Grade')]}
for term, dfn in ROWS:
    if term in OWNERS:
        if OWNERS[term]: OWNED.append((term, OWNERS[term], dfn))
        continue
    cls(term, PARENTS.get(term, []), dfn, DEF, 'term', UCOF.get(term, ''), matches=MATCH.get(term, []))

# ---- 2 the Data Types and the formats
TAB = {}
for r in PAGES['data-types']['tables']:
    if len(r) >= 6:
        for a, n in ((r[0], r[1]), (r[3], r[4])):
            if a.startswith('CAE-'): TAB[cid(n)] = a
for slug, uc in (('damaged-list', 'SRS'), ('editing-list', 'ARP'), ('irregularity-file', 'ARP'), ('microphone-array-geometry', 'EAE')):
    p = PAGES[slug]; t = flat(p['text'])
    d = re.split(r'\s2\s+Functional Requirements', re.split(r'1\s+Definition\s', t)[-1])[0].strip()
    name = ' '.join(w.capitalize() for w in slug.split('-'))
    i = cid(name)
    if i in CLASSES:
        CLASSES[i].update(group='dt', notation=TAB.get(i), holder=p['syntax'][0] if p['syntax'] else None, page=DT + slug + '/')
        if not CLASSES[i]['dfn']: CLASSES[i]['dfn'] = d
    else:
        cls(name, [], d, DT + slug + '/', 'dt', uc, notation=TAB.get(i), holder=p['syntax'][0] if p['syntax'] else None)
CLASSES['MicrophoneArrayGeometry']['matches'] = [('relatedMatch', 'sosa:Platform')]
for f, d in (('EmotionlessSpeechFeatures', 'The format of the Data of a Speech Descriptors Object (MMC-SDO) giving the features of emotionless speech.'),
             ('NeuralSpeechFeatures', 'The format of the Data of a Speech Descriptors Object (MMC-SDO) giving the features of speech for the Neural Emotion Insertion.'),
             ('ProsodicSpeechFeatures', 'The format of the Data of a Speech Descriptors Object (MMC-SDO) giving the prosodic features of speech for the Prosodic Emotion Insertion.')):
    cls(re.sub(r'(?<=[a-z])(?=[A-Z])', ' ', f), [], d, SCH + 'formats/' + f + '.json', 'dt', 'AES', holder=SCH + 'formats/' + f + '.json')

# ---- 3 the Use Cases and the AIMs
ACR = {}
for r in PAGES['ai-modules']['tables']:
    if len(r) >= 6:
        for a, n in ((r[0], r[1]), (r[3], r[4])):
            if a.startswith('CAE-'): ACR[cid(n.replace('FourierTransform', 'Fourier Transform'))] = a
COMPOSITES = {}
for k, s in AIMSCH.items():
    subs = [x.get('AIMType', '').rsplit('-V', 1)[0] for x in (s.get('SubAIMs') or [])]
    if subs: COMPOSITES[k] = subs
USE = {'AudioRecordingPreservation': 'ARP', 'EnhancedAudioconferenceExperience': 'EAE', 'SpeechRestorationSystem': 'SRS', 'AddEmotionToSpeech': 'AES', 'SpeakModelWithEmotion': 'SME'}
SLUGNAME = {'audio-description-packaging': 'Audio Descriptors Packaging', 'speech-feature-analysis-1': 'Speech Feature Analysis 1', 'speech-feature-analysis-2': 'Speech Feature Analysis 2',
            'short-time-fourier-transform': 'Short-time Fourier Transform'}
AIMUC = {}
for slug, p in PAGES.items():
    if p['parent'] != 44829: continue
    name = SLUGNAME.get(slug) or ' '.join({'and': 'and', 'for': 'for', 'to': 'to', 'with': 'with'}.get(w, w.capitalize()) for w in slug.split('-'))
    i = cid(name)
    js = next((k for k in AIMSCH if k.lower() == i.lower()), None)
    t = flat(p['text'])
    d = re.split(r'\s2\s+(Reference Model|Reference Architecture)\b', re.split(r'1\s+Functions?\s', t)[-1])[0].strip()
    if d.startswith('2 Reference') or len(d) < 20 or d.startswith('<-'):
        m = re.search(r'The [A-Z][^.]*?\((CAE[‑-]\w+)\)\s*AIM[^:]*:?\s*(.*?)(?:\s2\s+Reference|\s3\s+I/O|$)', t)
        d = (m.group(0)[:400] if m else '')
    d = short(re.sub(r'^.*?Go to ToC\s*', '', d))
    srcp = AIM + slug + '/'
    if (not d or d.startswith('2 Reference')) and js and AIMSCH[js].get('Description'):
        d, srcp = AIMSCH[js]['Description'], SCH + 'AIMs/' + js + '.json'
    acr = ACR.get(i) or (re.search(r'\((CAE[‑-]\w+)\)', t).group(1).replace('‑', '-') if re.search(r'\((CAE[‑-]\w+)\)', t) else None)
    composite = js in COMPOSITES
    cls(name, ['aif:CompositeAIM' if composite else 'aif:BasicAIM'], d, srcp, 'usecase' if i in USE else 'aim', USE.get(i, ''), notation=acr,
        holder=SCH + 'AIMs/' + js + '.json' if js else None)
    CLASSES[i]['subs'] = COMPOSITES.get(js, [])
# a Sub-AIM takes the Use Case of the Composites that contain it (several: shared)
for c in [c for c in CLASSES.values() if c['group'] == 'usecase']:
    for sub in c['subs']:
        for a in CLASSES.values():
            if a['notation'] == sub and a['group'] == 'aim':
                AIMUC.setdefault(a['id'], set()).add(c['uc'])
for i, ucs in AIMUC.items(): CLASSES[i]['uc'] = '/'.join(sorted(ucs))
M = lambda i, *ms: CLASSES[i]['matches'].extend(ms)
M('PackagingForAudioPreservation', ('relatedMatch', 'premis:Action')); M('AudioRecordingPreservation', ('relatedMatch', 'premis:PreservationPolicy'))
M('TapeAudioRestoration', ('relatedMatch', 'premis:Event'))

# ---- 4 values
INDIVIDUALS = []
def vals(vid, name, dfn, src, holder, uc, items):
    cls(name, [], dfn, src, 'value', uc, cid_=vid, holder=holder)
    for v, d, m in items: INDIVIDUALS.append(dict(id=vid + cid(str(v).replace('.', ' ')), name=str(v), cls=vid, dfn=d, match=m))
irr = flat(PAGES['irregularity-file']['text'])
items = []
for code, nm_ in (('sp', 'Splice'), ('b', 'Brands on tape'), ('sot', 'Start of tape'), ('eot', 'Ends of tape'), ('da', 'Damaged tape'), ('di', 'Dirt'), ('m', 'Marks'), ('s', 'Shadows'),
                  ('wf', 'Wow and flutter'), ('pps', 'Play, pause and stop'), ('ssv', 'Speed standard variation'), ('esv', 'Equalization standard variation'), ('sb', 'Signal backward')):
    m = re.search(r'\s' + re.escape(code) + r'\s' + re.escape(nm_) + r'\s(.*?)(?=\s(?:sp|b|sot|eot|da|di|m|s|wf|pps|ssv|esv|sb)\s[A-Z]|\sTable 2|\s5 Conformance)', irr)
    d = m.group(1).strip() if m else nm_
    items.append((code, f'{nm_}: {d}' if d != nm_ else nm_, []))
vals('IrregularityType', 'Irregularity Type', 'The class of an Irregularity: detected by the Video Analyser (Table 1 of the page) or only on the Preservation Audio File (Table 2).', DT + 'irregularity-file/',
     SCH + 'data/IrregularityFile.json', 'ARP', items)
vals('IrregularitySource', 'Irregularity Source', 'Who detected an Irregularity.', DT + 'irregularity-file/', SCH + 'data/IrregularityFile.json', 'ARP',
     [('a', 'Detected by the Audio Analyser.', []), ('v', 'Detected by the Video Analyser.', []), ('b', 'Detected by both the Audio Analyser and the Video Analyser.', [])])
vals('SpeedStandard', 'Speed Standard', 'The tape speed standard of recording or digitisation, in inches per second (ips).', DT + 'irregularity-file/', SCH + 'data/IrregularityFile.json', 'ARP',
     [(v, f'{v} ips.', []) for v in (0.9375, 1.875, 3.75, 7.5, 15, 30)])
vals('EqualisationStandard', 'Equalisation Standard', 'The equalisation standard of recording or digitisation (IEC 60094-1).', DT + 'irregularity-file/', SCH + 'data/IrregularityFile.json', 'ARP',
     [(v, f'The equalisation standard {v}.', []) for v in ('IEC', 'IEC1', 'IEC2')])
vals('DegreeValue', 'Degree value', 'The strength of an Emotion.', DEF, None, 'AES', [(v, f'The Degree {v}.', []) for v in ('High', 'Medium', 'Low')])

# ---- relations
RELATIONS = []
def rel(rid, name, dom, rng, dfn, src=DEF, uc=''): RELATIONS.append(dict(id=rid, name=name, dom=dom, rng=rng, dfn=dfn, src=src, uc=uc))
rel('digitises', 'is the digitisation of', 'PreservationAudioFile', 'UsefulSignal', 'The Preservation Audio File results from the digitisation of an audio open-reel tape.', DEF, 'ARP')
rel('hasIrregularity', 'has Irregularity', 'IrregularityFile', 'Irregularity', 'An Irregularity File contains information about the Irregularities of the Audio Recording Preservation inputs.', DEF, 'ARP')
rel('irregularityType', 'has type', 'Irregularity', 'IrregularityType', 'The class of an Irregularity.', DT + 'irregularity-file/', 'ARP')
rel('detectedBy', 'is detected by', 'Irregularity', 'IrregularitySource', 'An Irregularity is detected by the Audio Analyser, the Video Analyser or both.', DT + 'irregularity-file/', 'ARP')
rel('hasImage', 'has image', 'Irregularity', 'IrregularityImage', 'An Irregularity Image is an image corresponding to an Irregularity.', DEF, 'ARP')
rel('extractedFrom', 'is extracted from', 'PreservationImage', 'PreservationAudioVisualFile', 'A Preservation Image is a Video frame extracted from the Preservation Audio-Visual File.', DEF, 'ARP')
rel('restoredFrom', 'is restored from', 'RestoredAudioFiles', 'PreservationAudioFile', 'Restored Audio Files are derived from the Preservation Audio File, its speed, equalisation and reading backwards errors corrected.', DEF, 'ARP')
rel('describesRestoration', 'describes', 'EditingList', 'RestoredAudioFiles', 'The Editing List describes the corrections occurred during the restoration process.', DEF, 'ARP')
rel('packagedInto', 'is packaged into', 'PreservationAudioFile', 'PreservationMasterFiles', 'Packaging for Audio Preservation produces the Preservation Master Files and the Access Copy Files.', AIM + 'packaging-for-audio-preservation/', 'ARP')
rel('accessCopyOf', 'is the access copy of', 'AccessCopyFiles', 'PreservationMasterFiles', 'Access Copy Files, including Restored Audio Files, are suitable for access, not for long-term preservation.', DEF, 'ARP')
rel('addsEmotion', 'adds', 'AddEmotionToSpeech', 'mmc:Emotion', 'Add Emotion to Speech gives an emotionally charged version of an utterance, the Emotion named with its Degree.', AIM + 'add-emotion-to-speech/', 'AES')
rel('takesEmotionFrom', 'takes the Emotion from', 'SpeakModelWithEmotion', 'ModelUtterance', 'Speak Model with Emotion gives an emotionally charged version of an utterance, with the Emotion of a Model Utterance.', AIM + 'speak-model-with-emotion/', 'SME')
rel('hasDegree', 'has Degree', 'mmc:Emotion', 'DegreeValue', 'The Degree is the strength of a feature, with respect to Emotion High, Medium or Low.', DEF, 'AES')
rel('modelOf', 'is a model of', 'ModelUtterance', 'mmc:Emotion', 'A Model Utterance demonstrates the Emotion to be added to Emotionless Speech.', DEF, 'SME')
rel('describedBy', 'is described by', 'SpeechWithEmotionFile', 'mmc:SpeechDescriptorsObject', 'The speech features of AES and SME are the Data of a Speech Descriptors Object; its Qualifier states which of the three formats they are in.', SCH + 'formats/NeuralSpeechFeatures.json', 'AES')
rel('listsDamaged', 'lists', 'DamagedList', 'DamagedSegment', 'The Damaged List gives the text of the Damaged Segments requiring replacement with synthetic segments.', DEF, 'SRS')
rel('containsSection', 'contains', 'DamagedSegment', 'DamagedSection', 'A Damaged Segment is damaged in its entirety or contains Damaged Sections.', DEF, 'SRS')
rel('trainedOn', 'is trained on', 'NeuralNetworkSpeechModel', 'SpeechSegmentsForModelling', 'The Neural Network Speech Model is trained on the Speech Segments for Modelling.', DEF, 'SRS')
rel('replaces', 'replaces', 'RestoredSpeechSegment', 'DamagedSegment', 'A Restored Speech Segment has the Damaged Segment, or each Damaged Section, replaced by synthetic speech.', DEF, 'SRS')
rel('arrayOf', 'describes', 'MicrophoneArrayGeometry', 'sosa:Sensor', 'The Microphone Array Geometry gives the position and characteristics of each microphone of the array.', DEF, 'EAE')
rel('packagesGeometry', 'packages', 'MultichannelAudioStream', 'osd:AudioSceneGeometry', 'A Multichannel Audio Stream packages Audio Objects with the Audio Scene Geometry.', DEF, 'EAE')
rel('hasChannel', 'has channel', 'MultichannelAudio', 'AudioChannel', 'Multichannel Audio contains at least 2 time-aligned interleaved Audio Channels.', DEF, 'EAE')
rel('madeOfBlocks', 'is made of', 'AudioChannel', 'AudioBlock', 'An Audio Channel is a sequence of Audio Blocks.', DEF, '')
rel('hasSubAIM', 'has Sub-AIM', 'aif:CompositeAIM', 'aif:AIM', 'A Composite AIM - a Use Case - is made of AIMs.', AIM, '')

FINDINGS = [
    ('Use Cases', 'ARP (preservation of open-reel tapes) and EAE (the audio scene of a meeting room) are audio. AES, SME and SRS work on speech: they add an Emotion to speech and synthesise the damaged parts of a speaker\'s recording, using the Emotion, Speech Features and Speech Descriptors Object of MPAI-MMC - its domain. Each element of this ontology says its Use Case.'),
    ('Definitions', 'The Definitions define Audio Object, Audio Scene Geometry and Audio Data (MPAI-OSD), Emotion and Speech Features (MPAI-MMC) in other words; Degree (High, Medium, Low) is the Grade of MPAI-MMC; Irregularity refers to "Table 26 and Table 27", which are Table 1 and Table 2 of the Irregularity File page; JSON refers to a numbered reference.'),
    ('Irregularity File', 'The page gives CAE-IRF in its Conformance Testing, CAE-IRR in its Header and table; the class Damaged tape says "This class includes:" and lists nothing.'),
    ('AIM pages', 'The pages of Neural Emotion Insertion, Prosodic Emotion Insertion, Emotion Feature Production and Speech Feature Analysis 1 and 2 have no Functions text (their definitions here are the Descriptions of their schemas); the slug audio-description-packaging carries Audio Descriptors Packaging.'),
    ('Composites outside the Use Cases', 'Audio Scene Description (CAE-ASD) and Basic Audio Scene Description (CAE-BAS) are Composite AIMs of no Use Case; Audio Scene Object Identification, Audio Instance Identification, Audio Source Localisation, Audio Separation and Enhancement and Audio Descriptors Packaging are AIMs of none of the five Use Cases.'),
    ('Speech Restoration System', 'Its Composite has the Text-To-Speech of MPAI-MMC (MMC-TTS) as Sub-AIM; the Definitions name a "Speech Synthesis for Restoration AIM" (Text List), which does not exist.'),
    ('Other ontologies', 'Irregularities are preservation events (PREMIS Event); Preservation Master Files and Access Copy Files are PREMIS Representations; Audio Files, Channels and Streams are close to EBUCore (which also holds the Audio Definition Model of ITU-R BS.2088, referenced by CAE-USC); the microphones of an array are SOSA Sensors.'),
]


def t(x): return f'<{x}>' if x.startswith('http') else (x if ext(x) else f'usc:{x}')

def ttl():
    q = lambda s: '"' + s.replace('\\', '\\\\').replace('"', '\\"') + '"@en'
    lit = lambda s: '"' + s.replace('\\', '\\\\').replace('"', '\\"') + '"'
    src = lambda s: f'<{s}>' if s.startswith('http') else q(s)
    out = [f'@prefix usc: <{BASE}> .'] + [f'@prefix {k}: <{v}> .' for k, v in EXT.items()] + ['@prefix owl: <http://www.w3.org/2002/07/owl#> .', '@prefix rdfs: <http://www.w3.org/2000/01/rdf-schema#> .',
           '@prefix skos: <http://www.w3.org/2004/02/skos/core#> .', '@prefix dcterms: <http://purl.org/dc/terms/> .', '',
           f'<{BASE[:-1]}> a owl:Ontology ; rdfs:label "Ontology of CAE-USC V2.5"@en ; owl:versionIRI <{BASE[:-1]}> ; owl:versionInfo "2.5" ;',
           '    ' + ' ; '.join(f'owl:imports <{EXT[k][:-1]}>' for k in IMPORTED) + ' ;',
           f'    dcterms:source <{WEB}> ; rdfs:comment "Specified by CAE-USC V2.5, chapter Ontology. It imports the ontologies of MPAI-AIF V3.0, MPAI-OSD V1.5 and MPAI-MMC V2.5; terms of PREMIS 3, EBUCore, W3C SOSA and W3C OWL-Time are referenced by their identifiers. Every element has its source and its Use Case; elements marked MPAI choice say why."@en .', '']
    for c in CLASSES.values():
        L = [f'usc:{c["id"]} a owl:Class ; rdfs:label {q(c["name"])} ; skos:definition {q(c["dfn"])} ; dcterms:source {src(c["src"])}'] + [f'rdfs:subClassOf {t(p)}' for p in c['parents']]
        if c['notation']: L.append(f'skos:notation {lit(c["notation"])}')
        if c['holder']: L.append(f'rdfs:seeAlso <{c["holder"]}>')
        if c['uc']: L.append(f'dcterms:subject {q(c["uc"])}')
        L += [f'skos:{p} {t(o)}' for p, o in c['matches']]
        out.append(' ;\n    '.join(L) + ' .')
    out.append('')
    for r in RELATIONS:
        L = [f'usc:{r["id"]} a owl:ObjectProperty ; rdfs:label {q(r["name"])} ; skos:definition {q(r["dfn"])} ; dcterms:source {src(r["src"])}']
        if r['dom']: L.append(f'rdfs:domain {t(r["dom"])}')
        if r['rng']: L.append(f'rdfs:range {t(r["rng"])}')
        out.append(' ;\n    '.join(L) + ' .')
    out.append('')
    for i in INDIVIDUALS:
        out.append(f'usc:{i["id"]} a owl:NamedIndividual, usc:{i["cls"]} ; rdfs:label {q(i["name"])} ; skos:notation {lit(i["name"])} ; skos:definition {q(i["dfn"])} .')
    return '\n'.join(out) + '\n'


def chapter():
    e = html.escape
    name = {c['id']: c['name'] for c in CLASSES.values()}
    EXTWEB = {'osd': ('MPAI-OSD', 'https://mpai.community/standards/mpai-osd/v1-5/ontology/'), 'mmc': ('MPAI-MMC', 'https://mpai.community/standards/mpai-mmc/v2-5/ontology/'),
              'aif': ('MPAI-AIF', 'https://mpai.community/standards/mpai-aif/v3-0/ontology/')}
    def words(n): return re.sub(r'(?<=[a-z])(?=[A-Z])', ' ', n)
    def nm(x):
        if x is None: return 'any'
        if ext(x):
            p, n = x.split(':', 1)
            if p in EXTWEB: return f'<a href="{EXTWEB[p][1]}">{EXTWEB[p][0]}: {e(words(n))}</a>'
            return f'<a href="{e(ref(x))}">{EXTNAME[p]}: {e(n)}</a>'
        return e(name.get(x, x))
    def src(s):
        if not s.startswith('http'): return e(s)
        if s == DEF: return f'<a href="{DEF}">Definitions</a>'
        return f'<a href="{e(s)}">{e(s.rstrip("/").split("/")[-1].replace(".json", "").replace("-", " ").title())}</a>'
    def table(caption, head, rows):
        r = ''.join('<tr>' + ''.join(f'<td>{c}</td>' for c in row) + '</tr>' for row in rows)
        # the width of each column is proportional to the number of characters in it (its heading and the text of its cells, without the markup)
        plain = lambda t: html.unescape(re.sub(r'<[^>]+>', '', t))
        n = [len(h) + sum(len(plain(row[i])) for row in rows) for i, h in enumerate(head)]
        # a column is never narrower than MINW percent (its heading must fit); the others share the rest, still in proportion to their characters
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
    uc = lambda c: e(c['uc'] or '-')
    def row(c): return [e(c['name']) + (f' ({e(c["notation"])})' if c['notation'] else ''), uc(c), ', '.join(nm(p) for p in c['parents']), e(c['dfn']), src(c['src']), '; '.join(nm(o) for _, o in c['matches'])]
    order = lambda *grp: sorted((c for c in CLASSES.values() if c['group'] in grp), key=lambda c: (c['uc'] or 'zz', c['name'].lower()))
    H = ['Class', 'Use Case', 'Is a', 'Definition', 'Source', 'Close to']
    parts = ['<p>CAE-USC V2.5 specifies the ontology of Table 1 to Table 7: the Terms of its Definitions, its Data Types and formats, its Use Cases and AIMs, their relations and the values of its schemas. '
             'Every element has a definition, the source of that definition in this Technical Specification and its Use Case. An element marked <em>MPAI choice</em> has no definition of its own; the reason is given.</p>',
             '<p>Of the five Use Cases, Audio Recording Preservation (ARP) and Enhanced Audioconference Experience (EAE) are audio: the preservation of open-reel tapes, the audio scene of a meeting room. '
             'Add Emotion to Speech (AES), Speak Model with Emotion (SME) and Speech Restoration System (SRS) work on speech: they add an Emotion to speech and synthesise the damaged parts of a speaker\'s recording, with the Emotion, '
             'the Speech Features and the Speech Descriptors Object of MPAI-MMC. The tables give each element\'s Use Case.</p>',
             '<p>This ontology imports the ontologies of MPAI-AIF V3.0 (the AIMs), MPAI-OSD V1.5 (Audio and Speech Objects, Scene Descriptors and Geometry) and MPAI-MMC V2.5 (Emotion, Speech Features, '
             'Speech Descriptors Object); Table 6 gives the terms the Definitions define that they own. Close concepts of other ontologies are given by their identifiers, nothing copied: preservation in '
             '<a href="https://id.loc.gov/ontologies/premis-3-0-0.html">PREMIS 3</a>, audio formats, tracks and streams in <a href="https://www.ebu.ch/metadata/ontologies/ebucore/">EBUCore</a>, microphones in '
             '<a href="https://www.w3.org/TR/vocab-ssn/">SOSA</a>, time in <a href="https://www.w3.org/TR/owl-time/">OWL-Time</a>.</p>',
             f'<p>The ontology in OWL is at <a href="{BASE[:-1]}.owl">{BASE[:-1]}.owl</a> (RDF/XML) and, the same in Turtle, at <a href="{BASE[:-1]}.ttl">{BASE[:-1]}.ttl</a>; '
             'this page and those files say the same thing. Other Standards reference its elements by their identifiers, which begin with ' + e(BASE) + '.</p>']
    parts.append(table('Table 1 – The Terms', H, [row(c) for c in order('term')]))
    parts.append(table('Table 2 – The Data Types and formats', H, [row(c) for c in order('dt')]))
    parts.append(table('Table 3 – The Use Cases and the AIMs', ['Use Case or AIM', 'Use Case', 'Is a', 'Function', 'Source', 'Sub-AIMs'],
                       [[('<strong>' if c['group'] == 'usecase' else '') + e(c['name']) + (f' ({e(c["notation"])})' if c['notation'] else '') + ('</strong>' if c['group'] == 'usecase' else ''),
                         uc(c), ', '.join(nm(p) for p in c['parents']), e(c['dfn']), src(c['src']), e(', '.join(c.get('subs', [])))] for c in order('usecase', 'aim')]))
    parts.append(table('Table 4 – The relations', ['Relation', 'Use Case', 'From', 'To', 'Definition', 'Source'],
                       [[e(r['name']), e(r['uc'] or '-'), nm(r['dom']), nm(r['rng']), e(r['dfn']), src(r['src'])] for r in RELATIONS]))
    parts.append(table('Table 5 – The values', ['Value', 'Is a', 'Definition'], [[f'<code>{e(i["name"])}</code>', nm(i['cls']), e(i['dfn'])] for i in INDIVIDUALS]))
    parts.append(table('Table 6 – The terms CAE-USC defines that other Standards own', ['Term', 'Owner', 'Definition in CAE-USC'], [[e(a), nm(b), e(d)] for a, b, d in OWNED]))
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
    open(os.path.join(HERE, 'cae-usc.ttl'), 'w', encoding='utf-8', newline='\n').write(text)
    open(os.path.join(HERE, 'cae-usc.owl'), 'w', encoding='utf-8', newline='\n').write(g.serialize(format='pretty-xml'))
    open(os.path.join(HERE, 'cae-usc-ontology.html'), 'w', encoding='utf-8', newline='\n').write(chapter())
    from collections import Counter
    print(len(CLASSES), 'classes', dict(Counter(c['group'] for c in CLASSES.values())), len(RELATIONS), 'relations,', len(INDIVIDUALS), 'values;', len(g), 'triples')
