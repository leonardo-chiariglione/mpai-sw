r"""The ontology of CAE-ASM V1.0 (2026-11-29; request: "now do the CAE-ASM ontology with MovieLabs OMC").

One list of elements gives the OWL file - cae.owl in RDF/XML, cae.ttl the same in Turtle - and the HTML of the chapter "Ontology", so that they say the same thing.

CAE-ASM is the management of audio scenes: Audio and Speech Objects acquired, edited, placed in Audio, Speech and Multimodal Scenes, given an acoustics and rendered
to a User. The Objects and Scenes are Data Types of MPAI-OSD V1.5, the AIMs and the User Agent are concepts of MPAI-AIF V3.0, the Data Exchange Metadata of MPAI-PTF
V1.0: this ontology imports their ontologies and defines what CAE-ASM adds - Acoustic Profiles, Audio Sources, User Commands, the Audio Scene and its rendering, the
AIMs of Audio Scene Management.

Audio production has its own ontology: the Ontology for Media Creation (OMC) of MovieLabs, v2.8 (namespace https://movielabs.com/omc/rdf/schema/v2.8#; Apache 2.0
in its RDF, CC BY 4.0 on the MovieLabs site). Where an OMC concept is close to one of CAE-ASM, or of MPAI-OSD as CAE-ASM uses it, the ontology states it by
skos:closeMatch / skos:relatedMatch with the OMC identifier; nothing of OMC is copied. Definitions are those of the pages read into sources\cae-pages.json on
2026-11-29 and of the schemas.

    python ontologies/CAE3/V1.0/make_cae_ontology.py      -> beside it: cae.ttl, cae.owl and cae-ontology.html (the chapter's content)
"""
import html, json, os, re, sys
import rdflib
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', 'tools'))
import measurement as msr   # the measurement annotation, shared by the MPAI ontologies (N-57)

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, '..', '..', '..', '..'))
HOST = 'https://ontologies.mpai.community'
BASE = HOST + '/CAE3/V1.0/cae#'
EXT = {'aif': HOST + '/AIF/V3.0/aif#', 'osd': HOST + '/OSD/V1.5/osd#', 'ptf': HOST + '/PTF/V1.0/ptf#', 'unt': HOST + '/UNT/V1.0/unt#', 'omc': 'https://movielabs.com/omc/rdf/schema/v2.8#'}
IMPORTED = ('aif', 'osd', 'ptf', 'unt')
WEB = 'https://mpai.community/standards/mpai-cae/asm/v1-0/'
DEF, DT, AIM, ARCH = WEB + 'definitions/', WEB + 'data-types/', WEB + 'ai-modules/', WEB + 'architecture/'
SCH = 'https://services.mpai.community/schemas/CAE3/V1.0/'
CHOICE = 'MPAI choice'

SRC = json.load(open(os.path.join(HERE, 'sources', 'cae-pages.json'), encoding='utf-8'))
PAGES = {p['slug']: p for p in SRC['pages']}
DEFLINES = [l.strip().replace('‑', '-') for l in SRC['definitions'].split('\n')]
def d(term): return DEFLINES[DEFLINES.index(term, DEFLINES.index('Definitions')) + 1]
def pdef(slug): return re.split(r'2\s+Functional Requirements', re.split(r'1\s+Definition\s', re.sub(r'\s+', ' ', PAGES[slug]['text']))[-1])[0].strip()
def sent(text, start):
    t = re.sub(r'\s+', ' ', text); i = t.index(start); return t[i:t.index('. ', i) + 1]
SCOPE = SRC['scope']
def func(slug):
    t = re.sub(r'\s+', ' ', PAGES[slug]['text'])
    return re.sub(r'\s*(Receives|It operates|2 Reference).*$', '', t.split('1 Functions', 1)[1]).strip()
def ext(x): return isinstance(x, str) and ':' in x and x.split(':')[0] in EXT
def ref(x): return EXT[x.split(':')[0]] + x.split(':', 1)[1] if ext(x) else BASE + x

CLASSES = []
def cls(cid, name, parents, dfn, src, holder=None, notation=None, matches=(), requires=(), group='term'):
    CLASSES.append(dict(id=cid, name=name, parents=list(parents), dfn=dfn, src=src, holder=holder, notation=notation, matches=list(matches), requires=list(requires), group=group))

# ---- 1 the terms of the Definitions that CAE-ASM owns
cls('AudioScene', 'Audio Scene', ['osd:Scene'], d('Audio Scene'), DEF, None, None, [('relatedMatch', 'omc:AudioComposition')])
cls('SoundField', 'sound field', [], d('sound field'), DEF, None, None, [('relatedMatch', 'omc:SoundField')])
cls('DirectionalPatterns', 'Directional Patterns', [], d('Directional Patterns'), DEF)
cls('SpatialRendering', 'Spatial Rendering', [], d('Spatial Rendering'), DEF, None, None, [('relatedMatch', 'omc:AudioMix')])
cls('UserPointOfView', 'User Point of View', ['osd:PointOfView'], d('User Point of View'), DEF)
cls('Transport', 'Transport', [], d('Transport'), DEF)
cls('UAUnit', 'UA Unit', [], d('UA Unit'), DEF, None, None, [('exactMatch', 'unt:Unit')])   # MPAI-UNT owns the Unit classes (2026-11-30)
cls('AcquisitionUnit', 'Acquisition Unit', ['UAUnit'], d('Acquisition Unit'), DEF, None, None, [('exactMatch', 'unt:AcquisitionUnit')])
cls('DeliveryUnit', 'Delivery Unit', ['UAUnit'], d('Delivery Unit'), DEF, None, None, [('exactMatch', 'unt:DeliveryUnit')])
cls('RemoteClient', 'Remote Client', ['aif:UserAgent'], d('Remote Client'), DEF)
cls('OpenScene', 'Open Scene', [], 'The one Audio Scene (in Audio Scene Editing) or Audio Object (in Audio Object Editing) that is open at a time, so that a User Command need not name it: what is open is set by the data arriving at an Input Port.',
    CHOICE + ': named by the Architecture ("one ... is open at a time")', None, None, [('relatedMatch', 'omc:AudioSession')])
cls('Version', 'Version', [], 'What an edit makes: every edit of an Object or a Scene is a new version, which has the name of the Object or Scene edited; a deletion removes the Object or Scene with all its versions.',
    CHOICE + ': named by the Architecture ("Every edit is a new version")', None, None, [('closeMatch', 'omc:VersionInfo')])
cls('Wall', 'Wall', [], 'A face of a Right Parallelepiped of a Closed Space - Floor, Ceiling, Front, Back, Left or Right - with its Material, as the Acoustic Profile of a Scene gives it.',
    CHOICE + ': the Wall of the Acoustic Profile schema', SCH + 'data/AcousticProfile.json')
cls('Loudness', 'Loudness', [], 'The integrated loudness of a Scene (the programme) or of an Object, in LUFS, as specified by ITU-R BS.1770.', DT + 'user-command/')
# N-57 9 (b): the sound pressure level at a position and orientation, a DERIVED Attribute (M3336 7: LUFS is relative to digital full scale, not a pressure in the air)
cls('SoundPressureLevel', 'Sound Pressure Level', [], 'The sound pressure level, in dB SPL, at a listening point - a position and an orientation - computed from the Audio Objects that sound there: the source level of each, the distance and the direction from the source to the listening point, the Directional Patterns of the source and the acoustics of the room; several sources add by energy.',
    CHOICE + ': M3336 7, a derived Attribute; no Data Type carries a sound pressure level at a position')

# ---- 2 the Data Types
cls('AcousticProfile', 'Acoustic Profile', [], pdef('acoustic-profile'), DT + 'acoustic-profile/', SCH + 'data/AcousticProfile.json', 'CAE-ACP', [],
    ['osd:SimpleTime', 'osd:Plot', 'osd:Material', 'osd:RightParallelepiped', 'ptf:DataExchangeMetadata'], 'dt')
cls('ObjectAcousticProfile', 'Acoustic Profile of an Object', ['AcousticProfile'], 'The Acoustic Profile of a Basic Object: its frequency range, spectrogram, loudness and Directional Patterns.', DEF, SCH + 'data/AcousticProfile.json', None, [], [], 'dt')
cls('SceneAcousticProfile', 'Acoustic Profile of a Scene', ['AcousticProfile'], 'The Acoustic Profile of a Basic Scene: its reflectivity, reverberation, diffusion, absorption and Doppler effect.', DEF, SCH + 'data/AcousticProfile.json', None, [], [], 'dt')
cls('AudioSource', 'Audio Source', [], pdef('audio-source'), DT + 'audio-source/', SCH + 'data/AudioSource.json', 'CAE-AUS', [('relatedMatch', 'omc:AudioObjectMetadata')],
    ['osd:SpaceTime', 'osd:Plot', 'osd:ThreeDModelObject', 'ptf:DataExchangeMetadata'], 'dt')
cls('AudioSceneReference', 'Audio Scene Reference', [], 'A polynomial of a variable - the sine or the cosine of an angle - given as an array of terms, each with its coefficient and exponent.',
    CHOICE + ': no page; from the schema ("Polynomial as an array of terms for Model")', SCH + 'data/AudioSceneReference.json', 'CAE-ASR', [], ['osd:Time', 'ptf:DataExchangeMetadata'], 'dt')
TFA = 'https://services.mpai.community/schemas/TFA/V1.5/data/'
cls('UserCommand', 'User Command', [], pdef('user-command'), DT + 'user-command/', SCH + 'data/UserCommand.json', 'CAE-UCM', [],
    ['osd:SimpleTime', 'osd:PointOfView', 'osd:SpatialAttitude', 'osd:SpaceTime', 'osd:ClosedSpace', 'osd:AudioObject', 'osd:SpeechObject', 'osd:ThreeDModelObject', 'osd:VisualObject',
     TFA + 'AudioQualifier.json', TFA + 'SpeechQualifier.json', TFA + 'AnyQualifier.json', 'ptf:DataExchangeMetadata'], 'dt')
cls('UserCommandRQ', 'User Command request', ['UserCommand'], 'A request (UserCommandRQ): input to the AIM that executes it. Every amount in a request is a number the request carries; Objects and Scenes are identified by the name the User gave them.', DT + 'user-command/', SCH + 'data/UserCommand.json', None, [], [], 'dt')
cls('UserCommandRS', 'User Command response', ['UserCommand'], 'The response (UserCommandRS) to a request, output by the AIM that executed it under the same UserCommandID: how each action of the request was executed.', DT + 'user-command/', SCH + 'data/UserCommand.json', None, [], [], 'dt')

# ---- 3 the AIMs
MMC = 'https://services.mpai.community/schemas/MMC/V2.5/AIMs/'
cls('AudioSceneManagement', 'Audio Scene Management', ['aif:CompositeAIM'], 'The Composite AIM that receives User Commands, optionally via a Text/Speech interface; edits Audio Objects, Audio Scenes, Speech Objects and Speech Scenes, as each User Command requests; composes Audio Scenes and Speech Scenes into a Multimodal Scene; answers each User Command with a response that says how each of its actions was executed; renders Objects and Scenes.', WEB + 'scope/', SCH + 'AIMs/AudioSceneManager.json', 'CAE-ASM', [],
    [MMC + 'VoiceCommandInterface.json', MMC + 'SpeechObjectEditing.json', MMC + 'SpeechSceneEditing.json', MMC + 'TextAndSpeechTranslation.json', 'https://services.mpai.community/schemas/OSD/V1.5/AIMs/MultimodalSceneEditing.json'], 'aim')
cls('AudioObjectEditing', 'Audio Object Editing', ['aif:BasicAIM'], sent(SCOPE, 'Audio Object Editing (CAE-AOE) edits'), WEB + 'scope/', SCH + 'AIMs/AudioObjectEditing.json', 'CAE-AOE', [], [], 'aim')
cls('AudioSceneEditing', 'Audio Scene Editing', ['aif:BasicAIM'], sent(SCOPE, 'Audio Scene Editing (CAE-ASE) composes'), WEB + 'scope/', SCH + 'AIMs/AudioSceneEditing.json', 'CAE-ASE', [], [], 'aim')
cls('AcousticEnvironmentAnalysis', 'Acoustic Environment Analysis', ['aif:BasicAIM'], func('acoustic-environment-analysis'), AIM + 'acoustic-environment-analysis/', SCH + 'AIMs/AcousticEnvironmentAnalysis.json', 'CAE-AEA', [], [], 'aim')
cls('AudioSegmentation', 'Audio Segmentation', ['aif:BasicAIM'], func('audio-segmentation'), AIM + 'audio-segmentation/', SCH + 'AIMs/AudioSegmentation.json', 'CAE-AUS', [], [], 'aim')
cls('AudioObjectAcquisition', 'Audio Object Acquisition', ['AcquisitionUnit'], sent(SCOPE, 'Audio Object Acquisition (CAE-AOA) specifies') + ' ' + sent(PAGES['audio-object-acquisition']['text'], 'Audio Object Acquisition captures') + ' ' + sent(PAGES['audio-object-acquisition']['text'], 'A captured sound'), AIM + 'audio-object-acquisition/', 'https://services.mpai.community/schemas/CAE3/V1.0/Units/AudioObjectAcquisition.json', 'CAE-AOA', [('relatedMatch', 'omc:AudioCapture')], [], 'aim')
cls('AudioObjectDelivery', 'Audio Object Delivery', ['DeliveryUnit'], 'The UA Unit that delivers Audio Objects and Audio Scene Descriptors (Scope). ' + sent(PAGES['audio-object-delivery']['text'], 'Audio Object Delivery plays:'), AIM + 'audio-object-delivery/', 'https://services.mpai.community/schemas/CAE3/V1.0/Units/AudioObjectDelivery.json', 'CAE-AOD', [], [], 'aim')

# ---- 4 values
INDIVIDUALS = []
UCM = DT + 'user-command/'
VALUES = [('UserCommandAction', 'User Command Action', 'An action of a User Command request, which the response reports.', UCM, 'data/UserCommand.json',
           ['UserPoV', 'LUFS', 'RevokedUserCommandID', 'AcquiredObject', 'DeliveredObject', 'AddedObjects', 'RemovedObjects', 'DeletedObjects', 'MovedObjects', 'ChangedObjects', 'ModifiedObjects',
            'ClosedSpace', 'ModifiedScene', 'TranslatedObjects', 'ListedObjects', 'NewScene', 'OpenedScene', 'NamedScene', 'ClosedScene']),
          ('CommandOutcome', 'Command Outcome', 'How a User Command request as a whole was executed.', UCM, 'data/UserCommand.json', ['Done', 'Partly', 'Failed', 'Ignored']),
          ('ActionOutcome', 'Action Outcome', 'How one action of a User Command request was executed.', UCM, 'data/UserCommand.json', ['Done', 'Failed', 'NotSupported']),
          ('ListedKind', 'Listed Kind', 'A kind of what a User Command lists.', UCM, 'data/UserCommand.json',
           ['Audio Object', 'Basic Audio Object', 'Speech Object', 'Basic Speech Object', 'Audio Scene', 'Speech Scene', 'Multimodal Scene', 'Acoustic Profile', 'Listener', 'Closed Space', 'All']),
          ('ChannelCount', 'Channel Count', 'The number of loudspeaker channels of a Multichannel rendering of a Scene.', UCM, 'data/UserCommand.json', ['4', '6', '8']),
          ('WallFace', 'Wall Face', 'Which face of a Right Parallelepiped of a Closed Space a Wall is.', DT + 'acoustic-profile/', 'data/AcousticProfile.json', ['Floor', 'Ceiling', 'Front', 'Back', 'Left', 'Right']),
          ('ObjectAcousticFeature', 'Acoustic feature of an Object', 'What the Acoustic Profile of an Object gives.', DEF, 'data/AcousticProfile.json', ['Frequency range', 'Spectrogram', 'Loudness', 'Directional Patterns']),
          ('SceneAcousticFeature', 'Acoustic feature of a Scene', 'What the Acoustic Profile of a Scene gives.', DEF, 'data/AcousticProfile.json', ['Reflectivity', 'Reverberation', 'Diffusion', 'Absorption', 'Doppler']),
          ('ReverberationTime', 'Reverberation Time', 'The time for the sound energy of a Scene to decay by 60 dB, measured over a decay of 60, 30 or 20 dB.', DT + 'acoustic-profile/', 'data/AcousticProfile.json', ['RT60', 'RT30', 'RT20']),
          ('PolynomialVariable', 'Polynomial Variable', 'The variable of the polynomial of an Audio Scene Reference.', CHOICE + ': no page; from the schema', 'data/AudioSceneReference.json', ['AngleSine', 'AngleCosine'])]
for vcls, vname, dfn, src, holder, vals in VALUES:
    cls(vcls, vname, [], dfn, src, SCH + holder, None, [], [], 'value')
    for v in vals:
        INDIVIDUALS.append(dict(id=vcls + re.sub(r'[^A-Za-z0-9]', '', v.title() if ' ' in v else v[0].upper() + v[1:]), name=v, cls=vcls, dfn=f'The value "{v}" of {vname}.', src=src, holder=SCH + holder))
VMATCH = {'ChannelCount': [('relatedMatch', 'omc:AudioChannel')], 'ListedKindListener': [('relatedMatch', 'UserPointOfView')]}
for c in CLASSES:
    c['matches'] += VMATCH.get(c['id'], [])

# ---- relations
RELATIONS = []
def rel(rid, name, dom, rng, dfn, src): RELATIONS.append(dict(id=rid, name=name, dom=dom, rng=rng, dfn=dfn, src=src))
rel('represents', 'represents', 'AudioScene', 'SoundField', 'An Audio Scene is the digital representation of a sound field for a defined region of Space and interval of Time.', DEF)
rel('hasAcousticProfile', 'has Acoustic Profile', None, 'AcousticProfile', 'The acoustics of a Basic Object or of a Basic Scene; as the Qualifier, it belongs to Basic Objects and Basic Scenes only.', DEF)
rel('hasDirectionalPatterns', 'has Directional Patterns', None, 'DirectionalPatterns', 'The Acoustic Profile of an Object and an Audio Source give how the source radiates by direction.', DT + 'acoustic-profile/')
rel('hasWall', 'has Wall', 'SceneAcousticProfile', 'Wall', 'The Acoustic Profile of a Scene gives the Walls of its Closed Space.', DT + 'acoustic-profile/')
rel('wallMaterial', 'is made of', 'Wall', 'osd:Material', 'A Wall has a Material: what it absorbs, scatters and transmits, by frequency band.', DT + 'acoustic-profile/')
rel('wallRegion', 'is the region', 'Wall', 'osd:RightParallelepiped', 'A Wall is a face of a Right Parallelepiped of the Closed Space.', DT + 'acoustic-profile/')
rel('heardFrom', 'is heard from', None, 'UserPointOfView', 'A Scene, or an Object heard alone, is heard from a User Point of View; a member\'s own User Point of View overrides the Scene\'s.', DEF)
rel('renders', 'renders', 'SpatialRendering', 'osd:Scene', 'Spatial Rendering produces what a User hears from a Scene, binaurally or on a loudspeaker layout.', DEF)
rel('renderingMode', 'is rendered as', 'osd:Scene', 'osd:AudioRenderingMode', 'A User Command sets how the open Scene is rendered: Mono, Stereo, Multichannel or Binaural.', UCM)
rel('hasLoudness', 'has Loudness', None, 'Loudness', 'The loudness of the open Scene, the programme, and of an Object, in LUFS.', UCM)
rel('executes', 'executes', 'aif:AIM', 'UserCommandRQ', 'An editing AIM executes the User Command requests that reach its User Command Port.', ARCH)
rel('answers', 'answers', 'UserCommandRS', 'UserCommandRQ', 'A response carries the UserCommandID of the request it answers.', UCM)
rel('revokes', 'revokes', 'UserCommandRQ', 'UserCommandRQ', 'A request may revoke an earlier User Command, by its UserCommandID.', UCM)
rel('edits', 'edits', 'aif:AIM', 'OpenScene', 'An editing AIM acts on what is open in it: one Audio Object in Audio Object Editing, one Audio Scene in Audio Scene Editing.', ARCH)
rel('opens', 'is the open', 'OpenScene', 'osd:Object', 'What is open is an Audio Object or the Audio Scene Descriptors of an Audio Scene.', ARCH)
rel('hasVersion', 'has Version', None, 'Version', 'Every edit of an Object or a Scene is a new version, which has the name of the Object or Scene edited.', ARCH)
rel('derives', 'derives', 'AcousticEnvironmentAnalysis', 'SceneAcousticProfile', 'Acoustic Environment Analysis derives the Acoustic Profile of a Scene from its Audio Scene Descriptors.', AIM + 'acoustic-environment-analysis/')
rel('composes', 'composes', 'AudioSceneEditing', 'osd:AudioSceneDescriptors', 'Audio Scene Editing composes and edits the open Audio Scene.', ARCH)
rel('acquires', 'acquires', 'AcquisitionUnit', 'osd:BasicAudioObject', 'An Acquisition Unit takes data from a device, a disk or a network and gives it as an Object of a Data Type, with its Qualifier.', DEF)
rel('delivers', 'delivers', 'DeliveryUnit', 'osd:BasicAudioObject', 'A Delivery Unit takes an Object and delivers it to a device, e.g. headphones or loudspeakers.', DEF)
rel('unitOf', 'is a Unit of', 'UAUnit', 'aif:UserAgent', 'A UA Unit is an Acquisition or a Delivery Unit of the Physical Layer of a User Agent; it is not an AIM.', DEF)
rel('hasPosition', 'is placed by', 'AudioSource', 'osd:SpaceTime', 'An Audio Source has its Space-Time.', DT + 'audio-source/')
SUB = [('AudioSceneManagement', s) for s in ('AudioObjectEditing', 'AudioSceneEditing')]

# ---- what this ontology states of MPAI-OSD terms as CAE-ASM uses them (mappings to OMC; the OSD terms stay OSD's)
MAPPINGS = [('osd:BasicAudioObject', 'relatedMatch', 'omc:Audio', 'A Basic Audio Object - a single sound with its Audio Qualifier - is a representation of sound.'),
            ('osd:AudioObject', 'relatedMatch', 'omc:AudioObject', 'OMC\'s Audio Object is a segment of audio with metadata of its position, which may vary with time; OSD\'s is a collection of Basic Audio Objects and Audio Objects, each placed by its Space-Time.'),
            ('osd:AudioSceneDescriptors', 'relatedMatch', 'omc:AudioComposition', 'Both combine audio into a whole; OSD\'s places each member by its Space-Time.'),
            ('osd:MultimodalSceneDescriptors', 'relatedMatch', 'omc:Composition', 'A combination of Objects, or of Assets, of different media.'),
            ('osd:BasicSpeechObject', 'relatedMatch', 'omc:DialogAudio', 'Speech is what OMC classifies as Dialog audio.'),
            ('osd:AudioRenderingModeMultichannel', 'relatedMatch', 'omc:AudioChannel', 'A Multichannel rendering drives each loudspeaker by an Audio Channel.')]

# ---- terms of the Definitions that other Standards own
OWNED = [('Audio Object', 'osd:AudioObject'), ('Audio Qualifier', TFA + 'AudioQualifier.json'), ('Audio Scene Descriptors', 'osd:AudioSceneDescriptors'), ('Basic Audio Object', 'osd:BasicAudioObject'),
         ('Basic Audio Scene Descriptors', 'osd:BasicAudioSceneDescriptors'), ('Basic Speech Object', 'osd:BasicSpeechObject'), ('Basic Speech Scene Descriptors', 'osd:BasicSpeechSceneDescriptors'),
         ('Closed Space', 'osd:ClosedSpace'), ('Material', 'osd:Material'), ('Multimodal Object', 'osd:MultimodalObject'), ('Multimodal Scene Descriptors', 'osd:MultimodalSceneDescriptors'),
         ('Port', 'aif:Port'), ('Speech Object', 'osd:SpeechObject'), ('Speech Scene Descriptors', 'osd:SpeechSceneDescriptors'), ('User Agent', 'aif:UserAgent')]

# ---- the measurable Attributes (N-57 item 8 and 9 b)
MEASURES = [
    msr.annotate('cae:Loudness', 'Loudness of an Object (Acoustic Profile)', 'loudness (perceptual, integrated)', 'LUFS', msr.ORDERED, 'CAE-ACP Acoustic Profile, $defs/Object/Loudness',
                 'PGM-CXT Context Description, on a Request of A-User Control (AUC-CXT Audio Properties Loudness); CAE-ASM: Audio Scene Editing'),
    msr.annotate('cae:SoundPressureLevel', 'Sound Pressure Level (derived)', 'sound pressure level at a listening point', 'dB SPL', msr.ORDERED, 'none: computed',
                 None, ['osd:SourceLevel', 'osd:SpaceTime', 'cae:DirectionalPatterns', 'cae:SceneAcousticProfile'],
                 'for each Audio Object sounding at the listening point: its source level (dB SPL at 1 m) less 20 log10 of its distance in metres, plus the gain of its Directional '
                 'Patterns towards the listening point (the Space-Time of the source and of the point give distance and direction); beyond the critical distance of the room '
                 '(from its volume and reverberation time, Acoustic Profile of the Scene) the reverberant level takes over; the levels of the sources add by energy: 10 log10 of the sum of 10^(L/10).'),
]

FINDINGS = [
    ('Measurable Attributes', 'No Data Type gives a sound pressure level (dB SPL) at a position: it is a derived Attribute (Table 8). The Level of the Basic Audio Object of MPAI-OSD V1.5 is the amplitude of the digital signal in dBFS (its schema says so in a description; it has no unit field); the perceived loudness is the Loudness of the Acoustic Profile. The visual side of Context Description is not checked.'),
    ('Data Types', 'The Data Types page says CAE-ASM specifies three Data Types (Acoustic Profile, Audio Scene Reference, User Command); its Table lists a fourth, Audio Source (CAE-AUS), without a JSON link, although AudioSource.json exists. Audio Scene Reference has no page.'),
    ('CAE-AUS', 'The acronym CAE-AUS names both the Data Type Audio Source and the AIM Audio Segmentation.'),
    ('Audio Scene Delivery', 'The page with slug audio-scene-delivery is titled Audio Scene Delivery but holds the text of Audio Scene Editing and links AudioSceneEditing.json; the AI Modules table does not list it.'),
    ('Audio Object Acquisition, Audio Object Delivery', 'The AI Modules page says they are UA Units, not AIMs; they have AIM pages and AIM acronyms. Their Unit Metadata are CAE3/V1.0/Units/AudioObjectAcquisition.json and AudioObjectDelivery.json (2026-11-30: CAE-ASM specifies its Audio Units; MPAI-UNT no longer does). In the ontology they are UA Units, the Unit classes being those of MPAI-UNT (exactMatch).'),
    ('Acoustic Environment Analysis', 'The AI Modules table gives no JSON for it ("X"); AcousticEnvironmentAnalysis.json exists, without a title.'),
    ('AIM schemas without page', 'CAE3/V1.0/AIMs holds 20 AIM schemas that no CAE-ASM page specifies (the 6DF, Sound Field, Plane Wave, Short-Time Fourier Transform AIMs, Audio Rendering Module, Audio Qualifier Conversion ...); AudioSegmentation.json is titled V1.5.'),
    ('Terms of other Standards', 'The Definitions define again, in other words, terms of MPAI-OSD (Audio, Speech and Multimodal Objects and Scene Descriptors, Closed Space, Material), MPAI-TFA (Audio Qualifier) and MPAI-AIF (Port, User Agent); Multimodal Object is defined as "A collection of Multimodal Objects". Acquisition Unit, Delivery Unit and UA Unit are attributed to MPAI-AIF, whose ontology does not have them: they are defined here.'),
    ('Scene', 'OMC\'s Scene is a Narrative or Production Scene - a part of the story or of its shooting; the Scene of MPAI-OSD and CAE-ASM is a composition of Objects located according to a Scene Geometry. They are not matched; the Audio Scene is related to OMC\'s Audio Composition.'),
    ('Material', 'OMC\'s Material describes the look of a CG Asset; the Material of MPAI-OSD that CAE-ASM uses is acoustic too (what a surface absorbs, scatters and transmits). They are not matched.'),
    ('OMC concepts CAE-ASM has not', 'STEM and Bed (the final sound combined by Audio Classification), the Audio Classifications (Dialog, Music, Sound effect), Audio Track and Audio Channel names, Sound Editorial Unit: candidates for a next version.'),
    ('OMC licence', 'The MovieLabs site gives OMC under CC BY 4.0, its RDF (github.com/MovieLabs/OMC) under Apache 2.0, Copyright Motion Picture Laboratories, Inc. Only OMC identifiers are referenced.'),
]


def t(x):
    if x.startswith('http'): return f'<{x}>'
    return x if ext(x) else f'cae:{x}'

def ttl():
    q = lambda s: '"' + s.replace('\\', '\\\\').replace('"', '\\"') + '"@en'
    lit = lambda s: '"' + s.replace('\\', '\\\\').replace('"', '\\"') + '"'
    src = lambda s: f'<{s}>' if s.startswith('http') else q(s)
    out = [f'@prefix cae: <{BASE}> .'] + [f'@prefix {k}: <{v}> .' for k, v in EXT.items()] + ['@prefix owl: <http://www.w3.org/2002/07/owl#> .', '@prefix rdfs: <http://www.w3.org/2000/01/rdf-schema#> .',
           '@prefix skos: <http://www.w3.org/2004/02/skos/core#> .', '@prefix dcterms: <http://purl.org/dc/terms/> .', msr.PREFIX, '',
           f'<{BASE[:-1]}> a owl:Ontology ; rdfs:label "Ontology of CAE-ASM V1.0"@en ; owl:versionIRI <{BASE[:-1]}> ; owl:versionInfo "1.0" ;',
           '    ' + ' ; '.join(f'owl:imports <{EXT[k][:-1]}>' for k in IMPORTED) + ' ;',
           f'    dcterms:source <{WEB}> ; rdfs:comment "Specified by CAE-ASM V1.0, chapter Ontology. It imports the ontologies of MPAI-AIF V3.0, MPAI-OSD V1.5, MPAI-PTF V1.0 and MPAI-UNT V1.0; concepts of the Ontology for Media Creation (OMC) v2.8 of MovieLabs are referenced by their identifiers. Every element has its source; elements marked MPAI choice say why."@en .', '']
    for c in CLASSES:
        L = [f'cae:{c["id"]} a owl:Class ; rdfs:label {q(c["name"])} ; skos:definition {q(c["dfn"])} ; dcterms:source {src(c["src"])}'] + [f'rdfs:subClassOf {t(p)}' for p in c['parents']]
        if c['notation']: L.append(f'skos:notation {lit(c["notation"])}')
        if c['holder']: L.append(f'rdfs:seeAlso <{c["holder"]}>')
        L += [f'skos:{p} {t(o)}' for p, o in c['matches']] + [f'dcterms:requires {t(o)}' for o in c['requires']]
        out.append(' ;\n    '.join(L) + ' .')
    out.append('')
    for r in RELATIONS:
        L = [f'cae:{r["id"]} a owl:ObjectProperty ; rdfs:label {q(r["name"])} ; skos:definition {q(r["dfn"])} ; dcterms:source {src(r["src"])}']
        if r['dom']: L.append(f'rdfs:domain {t(r["dom"])}')
        if r['rng']: L.append(f'rdfs:range {t(r["rng"])}')
        out.append(' ;\n    '.join(L) + ' .')
    for a, b in SUB:
        out.append(f'cae:{a} dcterms:hasPart cae:{b} .')
    out.append('')
    for i in INDIVIDUALS:
        m = ''.join(f' ;\n    skos:{p} {t(o)}' for p, o in VMATCH.get(i['id'], []))
        out.append(f'cae:{i["id"]} a owl:NamedIndividual, cae:{i["cls"]} ; rdfs:label {q(i["name"])} ; skos:notation {lit(i["name"])} ; skos:definition {q(i["dfn"])} ; dcterms:source {src(i["src"])} ;\n    rdfs:seeAlso <{i["holder"]}>{m} .')
    out.append('')
    for s, p, o, why in MAPPINGS:
        out.append(f'{s} skos:{p} {o} .')
    out += ['', msr.declarations(), *MEASURES]
    return '\n'.join(out) + '\n'


def chapter():
    e = html.escape
    name = {c['id']: c['name'] for c in CLASSES}
    EXTWEB = {'osd': ('MPAI-OSD', 'https://mpai.community/standards/mpai-osd/v1-5/ontology/'), 'aif': ('MPAI-AIF', 'https://mpai.community/standards/mpai-aif/v3-0/ontology/'),
              'ptf': ('MPAI-PTF', 'https://mpai.community/standards/mpai-ptf/v1-0/ontology/'), 'unt': ('MPAI-UNT', 'https://mpai.community/standards/mpai-unt/v1-0/ontology/')}
    def words(n): return re.sub(r'(?<=[a-z])(?=[A-Z])', ' ', n).replace('Three D', '3D')
    def nm(x):
        if x is None: return 'any'
        if x.startswith('http'): return f'<a href="{e(x)}">{e(x.split("community/")[1].split("/")[0] + ": " + x.split("/")[-1][:-5])}</a>'
        if ext(x):
            p, n = x.split(':', 1)
            if p in EXTWEB: return f'<a href="{EXTWEB[p][1]}">{EXTWEB[p][0]}: {e(words(n))}</a>'
            return f'<a href="{e(ref(x))}">OMC: {e(words(n))}</a>'
        return e(name.get(x, x))
    def src(s):
        if not s.startswith('http'): return e(s)
        label = {DEF: 'Definitions', ARCH: 'Architecture'}.get(s) or s.replace(WEB, '').strip('/').split('/')[-1].replace('-', ' ').title()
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
    def row(c, with_req=False):
        r = [e(c['name']) + (f' ({e(c["notation"])})' if c['notation'] else ''), ', '.join(nm(p) for p in c['parents']), e(c['dfn']), src(c['src']), '; '.join(f'{nm(o)}' for _, o in c['matches'])]
        if with_req: r.append(', '.join(nm(o) for o in c['requires']))
        return r
    parts = ['<p>CAE-ASM V1.0 specifies the ontology of Table 1 to Table 8: the terms of its Definitions, its Data Types, its AIMs, their relations and the values of its schemas. '
             'Every element has a definition, the source of that definition in this Technical Specification and, where it has one, the schema that carries it. '
             'An element marked <em>MPAI choice</em> has no definition of its own in this Technical Specification; the reason is given.</p>',
             '<p>The Objects and Scenes that CAE-ASM manages are Data Types of MPAI-OSD V1.5, the AIMs and the User Agent are concepts of MPAI-AIF V3.0, the Data Exchange Metadata '
             'is of MPAI-PTF V1.0: this ontology imports their ontologies and uses their elements. It defines what CAE-ASM adds: the Audio Scene and the sound field it represents, '
             'Acoustic Profiles with the Walls of a Closed Space, Audio Sources, the User Command with its request and response, Spatial Rendering, the User Point of View, '
             'the Open Scene and its Versions, the AIMs of Audio Scene Management and the UA Units.</p>',
             '<p>Audio production has its own ontology: the <a href="https://movielabs.com/ontology-for-media-creation/">Ontology for Media Creation</a> (OMC) v2.8 of MovieLabs. '
             'Where an OMC concept is close to one of CAE-ASM, or to one of MPAI-OSD as CAE-ASM uses it, Table 1 to Table 3 and Table 6 give it by its identifier '
             '(https://movielabs.com/omc/rdf/schema/v2.8#...); nothing of OMC is copied.</p>',
             f'<p>The ontology in OWL is at <a href="{BASE[:-1]}.owl">{BASE[:-1]}.owl</a> (RDF/XML) and, the same in Turtle, at <a href="{BASE[:-1]}.ttl">{BASE[:-1]}.ttl</a>; '
             'this page and those files say the same thing. Other Standards reference its elements by their identifiers, which begin with ' + e(BASE) + '.</p>']
    H = ['Class', 'Is a', 'Definition', 'Source', 'Related in OMC']
    parts.append(table('Table 1 – The terms of the Definitions', H, [row(c) for c in CLASSES if c['group'] == 'term']))
    parts.append(table('Table 2 – The Data Types', H + ['Takes from'], [row(c, True) for c in CLASSES if c['group'] == 'dt']))
    parts.append(table('Table 3 – The AIMs and UA Units', H[:4] + ['Related in OMC', 'Uses'], [row(c, True) for c in CLASSES if c['group'] == 'aim']))
    parts.append(table('Table 4 – The relations', ['Relation', 'From', 'To', 'Definition', 'Source'],
                       [[e(r['name']), nm(r['dom']), nm(r['rng']), e(r['dfn']), src(r['src'])] for r in RELATIONS] +
                       [[e('has Sub-AIM'), nm(a), nm(b), e(f'{name[b]} is an AIM of the Composite AIM {name[a]}.'), src(ARCH)] for a, b in SUB]))
    vals = {}
    for i in INDIVIDUALS: vals.setdefault(i['cls'], []).append(i['name'])
    parts.append(table('Table 5 – The values', ['Class', 'Definition', 'Values', 'Source'],
                       [[e(c['name']), e(c['dfn']), e(', '.join(vals[c['id']])), src(c['src'])] for c in CLASSES if c['group'] == 'value']))
    parts.append(table('Table 6 – The terms of the Definitions that other Standards own, and OMC', ['Term', 'Owner', 'Related in OMC', 'Why'],
                       [[e(term), nm(owner), '; '.join(nm(o) for s, p, o, w in MAPPINGS if s == owner), e(next((w for s, p, o, w in MAPPINGS if s == owner), ''))] for term, owner in OWNED] +
                       [[e(words(s.split(':')[1])), nm(s), nm(o), e(w)] for s, p, o, w in MAPPINGS if s not in {o2 for _, o2 in OWNED}]))
    parts.append(table('Table 7 – What the ontology found', ['Element', 'Finding'], [[e(a), e(b)] for a, b in FINDINGS]))
    parts.append(msr.table_html('Table 8 – The measurable Attributes', lambda x: nm(x)))
    return '\n'.join(parts)


if __name__ == '__main__':
    ids = [c['id'] for c in CLASSES] + [r['id'] for r in RELATIONS] + [i['id'] for i in INDIVIDUALS]
    assert len(ids) == len(set(ids)), sorted({i for i in ids if ids.count(i) > 1})
    known = {c['id'] for c in CLASSES}
    ok = lambda x: x is None or x in known or ext(x) or x.startswith('http')
    for c in CLASSES: assert all(ok(p) for p in c['parents']) and all(ok(o) for _, o in c['matches']) and all(ok(o) for o in c['requires']), c['id']
    for r in RELATIONS: assert ok(r['dom']) and ok(r['rng']), r
    text = ttl()
    g = rdflib.Graph().parse(data=text, format='turtle')
    open(os.path.join(HERE, 'cae.ttl'), 'w', encoding='utf-8', newline='\n').write(text)
    open(os.path.join(HERE, 'cae.owl'), 'w', encoding='utf-8', newline='\n').write(g.serialize(format='pretty-xml'))
    open(os.path.join(HERE, 'cae-ontology.html'), 'w', encoding='utf-8', newline='\n').write(chapter())
    print(len(CLASSES), 'classes,', len(RELATIONS) + len(SUB), 'relations,', len(INDIVIDUALS), 'values,', len(MAPPINGS), 'OSD-OMC mappings;', len(g), 'triples')
