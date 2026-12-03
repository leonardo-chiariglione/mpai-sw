r"""The ontology of MPAI-PAF V1.6 (2026-11-29; request: "Yes, do PAF" - after OSD, before CAV).

One list of elements gives the OWL file - paf.owl in RDF/XML, paf.ttl the same in Turtle - and the HTML of the chapter "Ontology", so that they say the same thing.
Built as the ontology of MPAI-OSD V1.5, which it imports: the Portable Avatar is made of OSD Data Types (Space-Time, Spatial Attitude, Selector, Text and Speech
Objects, the 3D Model Object of the Avatar, the Multimodal Scene Descriptors of the scene), and the terms the two Standards both define (Human, Digital Human,
Visual, 3D Model) are OSD's. What is MPAI-PAF's - the Avatar, the Portable Avatar, the Face and the Body and their Descriptors Objects, the Animation, MoCap and
Texture Map, the Head Model, the Accessories - is defined here, from the pages of MPAI-PAF V1.6 read on 2026-11-29 into sources\paf-pages.json.
Where the X3D Ontology 4.0 of the Web3D Consortium (https://www.web3d.org/specifications/X3dOntology4.0, with the H-Anim humanoid, ISO/IEC 19774) has a close
concept, it is referenced by its identifier (skos:relatedMatch); nothing is copied. Personal Status and Entity State are those of the ontology of MPAI-MMC V2.5,
referenced by their identifiers (not imported: the MPAI-MMC ontology imports this one); the ML Model Object (MPAI-AIP) has no ontology yet: it is named here and
points to its Standard.

    python ontologies/PAF/V1.6/make_paf_ontology.py      -> beside it: paf.owl, paf.ttl and paf-ontology.html (the chapter's content)
"""
import html, json, os, re

HERE = os.path.dirname(os.path.abspath(__file__))
HOST = 'https://ontologies.mpai.community'
BASE = HOST + '/PAF/V1.6/paf#'
OSD = HOST + '/OSD/V1.5/osd#'
WEB = 'https://mpai.community/standards/mpai-paf/v1-6/'
DEF, DT = WEB + 'definitions/', WEB + 'data-types/'
SCH = 'https://services.mpai.community/schemas/PAF/V1.6/data/'
OSDWEB = 'https://mpai.community/standards/mpai-osd/v1-5/'
MMC, AIP = 'https://mpai.community/standards/mpai-mmc/v2-5/data-types/', 'https://mpai.community/standards/mpai-aip/'
EXT = {'osd': OSD, 'x3d': 'https://www.web3d.org/specifications/X3dOntology4.0#', 'mmc': HOST + '/MMC/V2.5/mmc#'}
CHOICE = 'MPAI choice'

PAGES = {p['slug']: p for p in json.load(open(os.path.join(HERE, 'sources', 'paf-pages.json'), encoding='utf-8'))['pages']}
def pdef(slug):
    t = PAGES[slug]['definition']; t = t.split('1 Definition')[-1] if '1 Definition' in t else t
    return re.sub(r'\s+', ' ', t).strip().replace('‑', '-')
def page(slug): return DT + slug + '/'
def ref(x): return EXT[x.split(':')[0]] + x.split(':', 1)[1] if ':' in x and x.split(':')[0] in EXT else BASE + x
def ext(x): return ':' in x and x.split(':')[0] in EXT

# ---- classes: (id, name, parents, definition, source, holder, notation, matches)
CLASSES = []
def cls(cid, name, parents, d, s, holder=None, notation=None, matches=()):
    CLASSES.append((cid, name, list(parents), d, s, holder, notation, list(matches)))

cls('Avatar', 'Avatar', ['osd:ThreeDModel'], 'A 3D Model representing a real or fictitious person or Data representing a real person.', DEF, SCH + 'PortableAvatar.json', None, [('relatedMatch', 'x3d:HAnimHumanoid')])
cls('PortableAvatar', 'Portable Avatar', [], pdef('portable-avatar'), page('portable-avatar'), SCH + 'PortableAvatar.json', 'PAF-PAV')
cls('Face', 'Face', [], 'The digital representation of a human face.', DEF)
cls('Body', 'Body', [], 'A digital representation of a human body, head included, face excluded.', DEF, None, None, [('relatedMatch', 'x3d:HAnimHumanoid')])
cls('FaceIdentifier', 'Face Identifier', ['osd:Identifier'], 'The Identifier of a human inferred from analysing the face of that human.', DEF)
cls('FaceDescriptors', 'Face Descriptors', ['osd:Descriptor'], 'A Data Type representing the motion and conveying information on the Personal Status of the face of an Entity.', DEF)
cls('BodyDescriptors', 'Body Descriptors', ['osd:Descriptor'], 'A Data Type representing the motion of the body of an Entity.', DEF, None, None, [('relatedMatch', 'x3d:HAnimJoint')])
cls('FaceDescriptorsObject', 'Face Descriptors Object', ['osd:DataObject'], pdef('face-descriptors-object'), page('face-descriptors-object'), SCH + 'FaceDescriptorsObject.json', 'PAF-FDO')
cls('BodyDescriptorsObject', 'Body Descriptors Object', ['osd:DataObject'], pdef('body-descriptors-object'), page('body-descriptors-object'), SCH + 'BodyDescriptorsObject.json', 'PAF-BDO', [('relatedMatch', 'x3d:HAnimJoint'), ('relatedMatch', 'x3d:HAnimSegment')])
cls('AnimationObject', 'Animation Object', ['osd:DataObject'], pdef('animation-object'), page('animation-object'), SCH + 'AnimationObject.json', 'PAF-AMO', [('relatedMatch', 'x3d:HAnimMotion')])
cls('MoCapObject', 'MoCap Object', ['osd:DataObject'], pdef('mocap-object'), page('mocap-object'), SCH + 'MoCapObject.json', 'PAF-MCO', [('relatedMatch', 'x3d:HAnimMotion')])
cls('TextureMap', 'Texture Map', [], pdef('texture-map'), page('texture-map'), SCH + 'TextureMap.json', 'PAF-TEM', [('relatedMatch', 'x3d:X3DTextureNode')])
cls('HeadModel', 'Head Model', [], pdef('head-model'), page('head-model'), SCH + 'HeadModel.json', 'PAF-HDM')
cls('Accessory', 'Accessory', [], pdef('accessory'), page('accessory'), SCH + 'Accessory.json', 'PAF-ACC', [('relatedMatch', 'x3d:Shape')])
cls('AccessoryType', 'Accessory Type', [], 'The type of an Accessory: a wearable or attachable element such as clothing, ornaments, or wearable devices.', page('accessory'), SCH + 'Accessory.json#/properties/Type')
# terms of other MPAI Standards that have no ontology yet: named here, pointing to their Standards
cls('MLModelObject', 'ML Model Object', [], 'An ML Model, here for Speech Synthesis; specified by MPAI-AIP.', CHOICE + ': used by the Portable Avatar, specified by MPAI-AIP, which has no ontology yet', 'https://services.mpai.community/schemas/AIP/V1.0/data/MLModelObject.json')

ACC = ['belt', 'bracelet', 'braces', 'cloth', 'earrings', 'eyewear', 'footwear', 'gloves', 'hairtie', 'hat', 'necklace', 'piercing', 'pin', 'ring', 'sash', 'scarf', 'shawl', 'socks', 'stockings', 'tie', 'watch']
INDIVIDUALS = [('Accessory' + a.title(), a, ['AccessoryType'], f'The Accessory Type "{a}".', page('accessory'), SCH + 'Accessory.json#/properties/Type', [], []) for a in ACC]

# ---- relations: (id, name, domain, range, definition, source, holder)
PA = SCH + 'PortableAvatar.json'
RELATIONS = [
    ('hasAvatar', 'has Avatar', 'PortableAvatar', 'Avatar', 'A Portable Avatar includes either a 3D Model Object representing the Avatar or the Avatar\'s ID.', page('portable-avatar'), PA + '#/properties/AvatarOrAvatarID'),
    ('avatarModel', 'is given as', 'Avatar', 'osd:ThreeDModelObject', 'The Avatar of a Portable Avatar is a 3D Model Object (or a Basic 3D Model Object) of MPAI-OSD.', page('portable-avatar'), PA + '#/properties/AvatarOrAvatarID'),
    ('avatarSpatialAttitude', 'has Avatar Spatial Attitude', 'PortableAvatar', 'osd:SpatialAttitude', 'The Spatial Attitude of the Avatar with respect to the scene it is embedded in.', page('portable-avatar'), PA + '#/properties/AvatarSpatialAttitude'),
    ('avatarSpaceTime', 'has Avatar Space-Time', 'PortableAvatar', 'osd:SpaceTime', 'Space and time where and when the Avatar is located in the scene.', page('portable-avatar'), PA + '#/properties/AvatarSpaceTime'),
    ('portableAvatarSpaceTime', 'applies at', 'PortableAvatar', 'osd:SpaceTime', 'Space and time where and when the Portable Avatar applies.', page('portable-avatar'), PA + '#/properties/PortableAvatarSpaceTime'),
    ('inScene', 'is embedded in', 'PortableAvatar', 'osd:MultimodalSceneDescriptors', 'The Multimodal Scene Descriptors of the scene where the Avatar is embedded.', page('portable-avatar'), PA + '#/properties/MultimodalSceneDescriptors'),
    ('sceneSpaceTime', 'has scene Space-Time', 'PortableAvatar', 'osd:SpaceTime', 'Space and time where and when the scene is located in the M-Instance.', page('portable-avatar'), PA + '#/properties/AVSceneSpaceTime'),
    ('hasLanguageSelector', 'has language', 'PortableAvatar', 'osd:Selector', 'The Avatar\'s Language Preference.', page('portable-avatar'), PA + '#/properties/LanguageSelector'),
    ('hasText', 'has Text Object', 'PortableAvatar', 'osd:TextObject', 'A Text Object associated with the Avatar, or to be converted into a Speech Object.', page('portable-avatar'), PA + '#/properties/TextObject'),
    ('utters', 'utters', 'PortableAvatar', 'osd:SpeechObject', 'A Speech Object that the Avatar utters, or its ID.', page('portable-avatar'), PA + '#/properties/SPOOrSPOID'),
    ('hasSpeechModel', 'has speech model', 'PortableAvatar', 'MLModelObject', 'An ML Model for Speech Synthesis, or its ID.', page('portable-avatar'), PA + '#/properties/MLModelOrMLModelID'),
    ('hasFaceDescriptors', 'has Face Descriptors Object', 'PortableAvatar', 'FaceDescriptorsObject', 'The Face Descriptors Object of the Avatar: descriptive (of a human) or generative (of a machine).', page('portable-avatar'), PA + '#/properties/FaceDescriptorsObject'),
    ('hasBodyDescriptors', 'has Body Descriptors Object', 'PortableAvatar', 'BodyDescriptorsObject', 'The Body Descriptors Object of the Avatar: descriptive (of a human) or generative (of a machine).', page('portable-avatar'), PA + '#/properties/BodyDescriptorsObject'),
    ('hasPersonalStatus', 'has Personal Status', 'PortableAvatar', 'mmc:PersonalStatus', 'The Personal Status of the Entity the Avatar represents.', page('portable-avatar'), None),
    ('hasEntityState', 'has Entity State', 'PortableAvatar', 'mmc:EntityState', 'The state of the Entity the Avatar represents.', page('portable-avatar'), PA + '#/properties/EntityState'),
    ('hasAccessory', 'has Accessory', 'PortableAvatar', 'Accessory', 'The Accessories attached to the Avatar, each with its Space-Time.', page('portable-avatar'), PA + '#/properties/Accessories'),
    ('ofAccessoryType', 'is of type', 'Accessory', 'AccessoryType', 'An Accessory identifies its type.', page('accessory'), SCH + 'Accessory.json#/properties/Type'),
    ('describesFace', 'describes', 'FaceDescriptorsObject', 'Face', 'Face Descriptors Data represent the features of the Face of an Entity.', page('face-descriptors-object'), SCH + 'FaceDescriptorsObject.json'),
    ('describesBody', 'describes', 'BodyDescriptorsObject', 'Body', 'Body Descriptors Data represent the joints and posture of a human or humanoid body.', page('body-descriptors-object'), SCH + 'BodyDescriptorsObject.json'),
    ('carriesFace', 'carries', 'FaceDescriptorsObject', 'FaceDescriptors', 'A Face Descriptors Object comprises Face Descriptors Data and their Qualifier.', page('face-descriptors-object'), SCH + 'FaceDescriptorsObject.json'),
    ('carriesBody', 'carries', 'BodyDescriptorsObject', 'BodyDescriptors', 'A Body Descriptors Object comprises Body Descriptors Data and their Qualifier.', page('body-descriptors-object'), SCH + 'BodyDescriptorsObject.json'),
    ('hasQualifier', 'has Qualifier', None, 'osd:Qualifier', 'The Face and Body Descriptors, Animation and MoCap Objects carry the Qualifier of their Data, specified by MPAI-TFA.', page('face-descriptors-object'), None),
    ('animates', 'animates', 'AnimationObject', 'osd:ThreeDModelObject', 'An Animation Object carries the instructions that a receiver uses to animate a 3D Model.', page('animation-object'), SCH + 'AnimationObject.json'),
    ('capturesMovementOf', 'captures the movement of', 'MoCapObject', 'osd:Human', 'A MoCap Object carries data representing the movement of a human.', page('mocap-object'), SCH + 'MoCapObject.json'),
    ('modifiesSurfaceOf', 'modifies the surface of', 'TextureMap', 'osd:ThreeDModelObject', 'A Texture Map is a 2D array of Data used to modify the parameters of an object\'s surface points.', page('texture-map'), SCH + 'TextureMap.json'),
    ('headOf', 'is the head of', 'HeadModel', 'Avatar', 'A Head Model is the head of an Avatar as the propagation of its speech needs it.', page('head-model'), SCH + 'HeadModel.json'),
    ('relativeTo', 'is relative to', 'HeadModel', 'osd:SpatialAttitude', 'A Head Model is relative to the Spatial Attitude of the characteristic point of the face.', page('head-model'), SCH + 'HeadModel.json#/properties/CharacteristicPoint'),
    ('identifiedByFace', 'is identified by', 'osd:Human', 'FaceIdentifier', 'A human may be identified by analysing its face.', DEF, None),
]

# ---- findings (in the chapter; nothing is changed)
FINDINGS = [
    ('Space-Time of the Portable Avatar', 'PortableAvatarSpaceTime, AVSceneSpaceTime, AvatarSpaceTime and the AccessorySpaceTime of each Accessory reference SimpleTime.json of MPAI-OSD, not SpaceTime.json; the Accessory\'s AccessoryTime too is a Simple Time.'),
    ('Portable Avatar page and schema', 'The page names the scene "AVSceneDescriptors" and the schema "MultimodalSceneDescriptors"; the page lists a Personal Status of the Entity and an Entity State "Personal Status of the Avatar", the schema has the Entity State only.'),
    ('Definitions page', 'The Portable Avatar is defined with an "Avatar Model", "Body Descriptors", "Face Descriptors", "Speech Data" and an "Audio-Visual Scene", where the Data Type has the Avatar as a 3D Model Object, Face and Body Descriptors Objects, a Speech Object and Multimodal Scene Descriptors. Face Descriptors are defined as motion and Personal Status of the face, and on the Face Descriptors Object page as its features; Body Descriptors as the motion of the body, and on the page as joints and posture.'),
    ('Pages', 'The Accessory page has no Semantics; the Texture Map schema has EnvironmentID where the others have UEnvironmentID.'),
    ('Terms of two Standards', 'Human, Digital, Digitised and Virtual Human, Visual and 3D Model are defined by both MPAI-OSD V1.5 and MPAI-PAF V1.6, in different words (Digitised Human: an Object for OSD, Data for PAF; Visual: by the human-visible range for PAF). Avatar is defined by both: for OSD "a Data Type including the 3D Model of an Avatar and the Face and Body Descriptors", for PAF "a 3D Model representing a real or fictitious person". One owner: this ontology uses those of OSD and defines the Avatar as PAF does.'),
]


def t(x): return x if ext(x) else f'paf:{x}'

def ttl():
    out = [f'@prefix paf: <{BASE}> .'] + [f'@prefix {k}: <{v}> .' for k, v in EXT.items()] + ['@prefix owl: <http://www.w3.org/2002/07/owl#> .', '@prefix rdfs: <http://www.w3.org/2000/01/rdf-schema#> .',
           '@prefix skos: <http://www.w3.org/2004/02/skos/core#> .', '@prefix dcterms: <http://purl.org/dc/terms/> .', '',
           f'<{BASE[:-1]}> a owl:Ontology ; rdfs:label "Ontology of MPAI-PAF V1.6"@en ; owl:versionIRI <{BASE[:-1]}> ; owl:versionInfo "1.6" ; owl:imports <{OSD[:-1]}> ;',
           f'    dcterms:source <{WEB}> ; rdfs:comment "Specified by MPAI-PAF V1.6, chapter Ontology. It imports the ontology of MPAI-OSD V1.5. Every element has its source; elements marked MPAI choice say why. Terms of the X3D Ontology 4.0 (Web3D, with H-Anim) are referenced by their identifiers."@en .', '']
    def q(s): return '"' + s.replace('\\', '\\\\').replace('"', '\\"') + '"@en'
    def lit(s): return '"' + s.replace('\\', '\\\\').replace('"', '\\"') + '"'
    def src(s): return f'<{s}>' if s.startswith('http') else q(s)
    for c, name, parents, d, s, h, n, m in CLASSES:
        lines = [f'paf:{c} a owl:Class ; rdfs:label {q(name)} ; skos:definition {q(d)} ; dcterms:source {src(s)}'] + [f'rdfs:subClassOf {t(p)}' for p in parents]
        if n: lines.append(f'skos:notation {lit(n)}')
        if h: lines.append(f'rdfs:seeAlso <{h}>')
        lines += [f'skos:{p} {t(o)}' for p, o in m]
        out.append(' ;\n    '.join(lines) + ' .')
    out.append('')
    for rid, name, dom, rng, d, s, h in RELATIONS:
        lines = [f'paf:{rid} a owl:ObjectProperty ; rdfs:label {q(name)} ; skos:definition {q(d)} ; dcterms:source {src(s)}']
        if dom: lines.append(f'rdfs:domain {t(dom)}')
        if rng: lines.append(f'rdfs:range {t(rng)}')
        if h: lines.append(f'rdfs:seeAlso <{h}>')
        out.append(' ;\n    '.join(lines) + ' .')
    out.append('')
    for iid, name, classes, d, s, h, extra, m in INDIVIDUALS:
        lines = [f'paf:{iid} a owl:NamedIndividual, {", ".join(t(c) for c in classes)} ; rdfs:label {q(name)} ; skos:notation {lit(name)} ; skos:definition {q(d)} ; dcterms:source {src(s)}']
        if h: lines.append(f'rdfs:seeAlso <{h}>')
        out.append(' ;\n    '.join(lines) + ' .')
    return '\n'.join(out) + '\n'


def owl():
    from xml.sax.saxutils import escape as x, quoteattr as qa
    ns = {'rdf': 'http://www.w3.org/1999/02/22-rdf-syntax-ns#', 'rdfs': 'http://www.w3.org/2000/01/rdf-schema#', 'owl': 'http://www.w3.org/2002/07/owl#',
          'skos': 'http://www.w3.org/2004/02/skos/core#', 'dcterms': 'http://purl.org/dc/terms/', 'paf': BASE}
    out = ['<?xml version="1.0" encoding="UTF-8"?>', '<rdf:RDF ' + ' '.join(f'xmlns:{k}="{v}"' for k, v in ns.items()) + '>',
           f'  <owl:Ontology rdf:about="{BASE[:-1]}">', '    <rdfs:label xml:lang="en">Ontology of MPAI-PAF V1.6</rdfs:label>',
           f'    <owl:versionIRI rdf:resource="{BASE[:-1]}"/>', '    <owl:versionInfo>1.6</owl:versionInfo>', f'    <owl:imports rdf:resource="{OSD[:-1]}"/>', f'    <dcterms:source rdf:resource="{WEB}"/>',
           '    <rdfs:comment xml:lang="en">Specified by MPAI-PAF V1.6, chapter Ontology. It imports the ontology of MPAI-OSD V1.5. Every element has its source; elements marked MPAI choice say why. Terms of the X3D Ontology 4.0 (Web3D, with H-Anim) are referenced by their identifiers.</rdfs:comment>',
           '  </owl:Ontology>']
    def common(name, d, s, h, m):
        lines = [f'    <rdfs:label xml:lang="en">{x(name)}</rdfs:label>', f'    <skos:definition xml:lang="en">{x(d)}</skos:definition>',
                 f'    <dcterms:source rdf:resource={qa(s)}/>' if s.startswith('http') else f'    <dcterms:source xml:lang="en">{x(s)}</dcterms:source>']
        if h: lines.append(f'    <rdfs:seeAlso rdf:resource={qa(h)}/>')
        lines += [f'    <skos:{p} rdf:resource={qa(ref(o))}/>' for p, o in m]
        return lines
    for c, name, parents, d, s, h, n, m in CLASSES:
        out += [f'  <owl:Class rdf:about={qa(BASE + c)}>'] + common(name, d, s, h, m) + [f'    <rdfs:subClassOf rdf:resource={qa(ref(p))}/>' for p in parents]
        out += [f'    <skos:notation>{x(n)}</skos:notation>'] if n else []
        out += ['  </owl:Class>']
    for rid, name, dom, rng, d, s, h in RELATIONS:
        out += [f'  <owl:ObjectProperty rdf:about={qa(BASE + rid)}>'] + common(name, d, s, h, [])
        out += [f'    <rdfs:domain rdf:resource={qa(ref(dom))}/>'] if dom else []
        out += [f'    <rdfs:range rdf:resource={qa(ref(rng))}/>'] if rng else []
        out += ['  </owl:ObjectProperty>']
    for iid, name, classes, d, s, h, extra, m in INDIVIDUALS:
        out += [f'  <owl:NamedIndividual rdf:about={qa(BASE + iid)}>'] + [f'    <rdf:type rdf:resource={qa(ref(c))}/>' for c in classes] + [f'    <skos:notation>{x(name)}</skos:notation>']
        out += common(name, d, s, h, m) + ['  </owl:NamedIndividual>']
    return '\n'.join(out + ['</rdf:RDF>']) + '\n'


def chapter():
    e = html.escape
    name = {c[0]: c[1] for c in CLASSES}
    OSDNAME = {'osd:ThreeDModel': '3D Model', 'osd:ThreeDModelObject': '3D Model Object', 'osd:SpatialAttitude': 'Spatial Attitude', 'osd:SpaceTime': 'Space-Time',
               'osd:MultimodalSceneDescriptors': 'Multimodal Scene Descriptors', 'osd:Selector': 'Selector', 'osd:TextObject': 'Text Object', 'osd:SpeechObject': 'Speech Object',
               'osd:Qualifier': 'Qualifier', 'osd:Human': 'Human', 'osd:Identifier': 'Identifier', 'osd:Descriptor': 'Descriptor', 'osd:DataObject': 'Data Object'}
    def nm(x):
        if x is None: return 'any'
        if x.startswith('osd:'): return f'<a href="{e(OSDWEB)}ontology/">MPAI-OSD: {e(OSDNAME.get(x, x[4:]))}</a>'
        if x.startswith('x3d:'): return f'<a href="{e(ref(x))}">X3D: {e(x[4:])}</a>'
        if x.startswith('mmc:'): return f'<a href="https://mpai.community/standards/mpai-mmc/v2-5/ontology/">MPAI-MMC: {e({"mmc:PersonalStatus": "Personal Status", "mmc:EntityState": "Entity State"}.get(x, x[4:]))}</a>'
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
    parts = ['<p>MPAI-PAF V1.6 specifies the ontology of Table 1 to Table 3: the Avatar, the Portable Avatar and what it is made of, their relations, and the Accessory Types. '
             'Every element has a definition, the source of that definition in this Technical Specification and, where it has one, the Data Type of MPAI-PAF V1.6 that carries it. '
             'An element marked <em>MPAI choice</em> has no definition of its own in this Technical Specification; the reason is given.</p>',
             f'<p>A Portable Avatar is made of Data Types of MPAI-OSD V1.5 - Space-Time, Spatial Attitude, Selector, Text and Speech Objects, the 3D Model Object of the Avatar, '
             f'the Multimodal Scene Descriptors of the scene. This ontology imports the <a href="{OSDWEB}ontology/">ontology of MPAI-OSD V1.5</a> and uses its elements; the terms '
             'that both Standards define (Human, Digital Human, Visual, 3D Model) are those of MPAI-OSD. Personal Status and Entity State are those of the '
             '<a href="https://mpai.community/standards/mpai-mmc/v2-5/ontology/">ontology of MPAI-MMC V2.5</a>, referenced by their identifiers; the ML Model Object (MPAI-AIP) '
             'has no ontology yet: it is named here and points to its Standard. Where the X3D Ontology 4.0 of the Web3D Consortium - with the H-Anim humanoid, ISO/IEC 19774 - '
             'has a close concept, it is referenced by its identifier.</p>',
             f'<p>The ontology in OWL is at <a href="{BASE[:-1]}.owl">{BASE[:-1]}.owl</a> (RDF/XML) and, the same in Turtle, at <a href="{BASE[:-1]}.ttl">{BASE[:-1]}.ttl</a>; '
             'this page and those files say the same thing. Other Standards reference its elements by their identifiers, which begin with ' + e(BASE) + '.</p>']
    parts.append(table('Table 1 – The classes', ['Class', 'Is a', 'Definition', 'Source', 'Close to'],
                       [[e(n), ', '.join(nm(p) for p in ps), e(d), src(s), '; '.join(nm(o) for _, o in m)] for c, n, ps, d, s, h, no, m in CLASSES]))
    parts.append(table('Table 2 – The relations', ['Relation', 'From', 'To', 'Definition', 'Source'],
                       [[e(n), nm(dm), nm(rg), e(d), src(s)] for rid, n, dm, rg, d, s, h in RELATIONS]))
    parts.append(table('Table 3 – The Accessory Types', ['Value', 'Definition'], [[e(n), e(d)] for iid, n, c, d, s, h, x, m in INDIVIDUALS]))
    parts.append(table('Table 4 – What the ontology found in the pages and schemas of MPAI-PAF V1.6', ['Element', 'Finding'], [[e(a), e(b)] for a, b in FINDINGS]))
    return '\n'.join(parts)


if __name__ == '__main__':
    ids = [c[0] for c in CLASSES] + [r[0] for r in RELATIONS] + [i[0] for i in INDIVIDUALS]
    assert len(ids) == len(set(ids)), sorted({i for i in ids if ids.count(i) > 1})
    known = {c[0] for c in CLASSES}
    ok = lambda x: x is None or x in known or ext(x)
    for c in CLASSES: assert all(ok(p) for p in c[2]) and all(ok(o) for _, o in c[7]), c[0]
    for r in RELATIONS: assert ok(r[2]) and ok(r[3]), r[0]
    for i in INDIVIDUALS: assert all(ok(c) for c in i[2]), i[0]
    open(os.path.join(HERE, 'paf.owl'), 'w', encoding='utf-8', newline='\n').write(owl())
    open(os.path.join(HERE, 'paf.ttl'), 'w', encoding='utf-8', newline='\n').write(ttl())
    open(os.path.join(HERE, 'paf-ontology.html'), 'w', encoding='utf-8', newline='\n').write(chapter())
    print(len(CLASSES), 'classes,', len(RELATIONS), 'relations,', len(INDIVIDUALS), 'values')
