r"""The ontology of MPAI-CVE V1.0 (2026-11-30; request: "build the CVE ontology" - "V1.0").

One list of elements gives the OWL file - cve.owl in RDF/XML, cve.ttl the same in Turtle - and the HTML of the chapter "Ontology", so that they say the same thing.

MPAI-CVE V1.0 specifies three Data Types - the Visual Profile (how an Object or a Scene looks, as the Acoustic Profile of CAE-ASM says how it sounds), the Light
Source and the Colour Object - and seven AIMs that identify Visual Objects: by pointing, by instance, by type, by change. The Objects, Scenes, Points of View and
Instance Identifiers are those of MPAI-OSD V1.5, the Body Descriptors those of MPAI-PAF V1.6, the AIMs those of MPAI-AIF V3.0: this ontology imports the ontologies
of MPAI-AIF and MPAI-PAF (which imports MPAI-OSD). How a surface looks (colour, metalness, roughness, transparency, emission) and the kinds of light are those of
the X3D Ontology 4.0 of the Web3D Consortium (PhysicalMaterial, PointLight, DirectionalLight, SpotLight, Fog), referenced by identifier; nothing is copied.
Definitions are those of the pages read into sources\cve-pages.json on 2026-11-30 and of the schemas.

    python ontologies/CVE/V1.0/make_cve_ontology.py      -> beside it: cve.ttl, cve.owl and cve-ontology.html (the chapter's content)
"""
import html, json, os, re
import rdflib

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, '..', '..', '..', '..'))
HOST = 'https://ontologies.mpai.community'
BASE = HOST + '/CVE/V1.0/cve#'
EXT = {'aif': HOST + '/AIF/V3.0/aif#', 'osd': HOST + '/OSD/V1.5/osd#', 'paf': HOST + '/PAF/V1.6/paf#', 'cae': HOST + '/CAE3/V1.0/cae#', 'unt': HOST + '/UNT/V1.0/unt#',
       'x3d': 'https://www.web3d.org/specifications/X3dOntology4.0#'}
IMPORTED = ('aif', 'paf', 'cae', 'unt')
EXTWEB = {'aif': ('MPAI-AIF', 'https://mpai.community/standards/mpai-aif/v3-0/ontology/'), 'osd': ('MPAI-OSD', 'https://mpai.community/standards/mpai-osd/v1-5/ontology/'),
          'paf': ('MPAI-PAF', 'https://mpai.community/standards/mpai-paf/v1-6/ontology/'), 'cae': ('CAE-ASM', 'https://mpai.community/standards/mpai-cae/asm/v1-0/ontology/'), 'unt': ('MPAI-UNT', 'https://mpai.community/standards/mpai-unt/v1-0/ontology/'),
          'x3d': ('X3D', 'https://www.web3d.org/specifications/X3dOntology4.0')}
WEB = 'https://mpai.community/standards/mpai-cve/v1-0/'
DT, AIM, DEF = WEB + 'data-types/', WEB + 'ai-modules/', WEB + 'definitions/'
SCH = 'https://services.mpai.community/schemas/CVE/V1.0/'
CHOICE = 'MPAI choice'

SRC = json.load(open(os.path.join(HERE, 'sources', 'cve-pages.json'), encoding='utf-8'))
PAGES = {p['slug']: p for p in SRC['pages']}
AIMSCH = {f[:-5]: json.load(open(os.path.join(ROOT, 'Services', 'schemas', 'CVE', 'V1.0', 'AIMs', f), encoding='utf-8')) for f in os.listdir(os.path.join(ROOT, 'Services', 'schemas', 'CVE', 'V1.0', 'AIMs'))}

def ext(x): return isinstance(x, str) and ':' in x and x.split(':')[0] in EXT
def ref(x): return EXT[x.split(':')[0]] + x.split(':', 1)[1] if ext(x) else BASE + x
def cid(name): return re.sub(r'[^A-Za-z0-9]', '', re.sub(r'(^|[\s\-/(])([a-z])', lambda m: m.group(1) + m.group(2).upper(), name))
def flat(t): return re.sub(r'\s+', ' ', t.replace('\n', ' ')).replace('‑', '-').strip()
def pagedef(slug):
    t = flat(PAGES[slug]['text'])
    d = re.split(r'\s2\s+(Functional Requirements|Reference Model)\b|\sFunctional Requirements Header', re.split(r'1\s+(?:Definition|Functions?)\s|Performance Assessment Definition\s', t)[-1])[0].strip()
    return d[:700].rsplit('. ', 1)[0] + '.' if len(d) > 700 else d

CLASSES = {}
def cls(name, parents=(), dfn='', src=DT, group='dt', cid_=None, notation=None, holder=None, matches=()):
    i = cid_ or cid(name)
    CLASSES[i] = dict(id=i, name=name, parents=list(parents), dfn=dfn, src=src, group=group, notation=notation, holder=holder, matches=list(matches))
    return i

# ---- 1 the Data Types
cls('Visual Profile', [], pagedef('visual-profile'), DT + 'visual-profile/', notation='CVE-VSP', holder=SCH + 'data/VisualProfile.json',
    matches=[('exactMatch', 'osd:VisualProfile'), ('relatedMatch', 'cae:AcousticProfile')])
cls('Visual Profile of an Object', ['VisualProfile'], 'How an Object looks wherever it is: its colour under white light, its metalness, its roughness, its transparency and the light it emits.', DT + 'visual-profile/',
    cid_='ObjectVisualProfile', holder=SCH + 'data/VisualProfile.json#/$defs/Object', matches=[('closeMatch', 'x3d:PhysicalMaterial')])
cls('Visual Profile of a Scene', ['VisualProfile'], 'What the space does to what is seen in it: its Light Sources, its ambient light and its atmosphere.', DT + 'visual-profile/',
    cid_='SceneVisualProfile', holder=SCH + 'data/VisualProfile.json#/$defs/Scene')
cls('Light Source', [], pagedef('light-source'), DT + 'light-source/', notation='CVE-LTS', holder=SCH + 'data/LightSource.json', matches=[('closeMatch', 'x3d:X3DLightNode')])
cls('Colour Object', ['osd:DataObject'], pagedef('colour-object'), DT + 'colour-object/', notation='CVE-CLO', holder=SCH + 'data/ColourObject.json', matches=[('relatedMatch', 'x3d:Color')])
cls('Ambient Light', [], 'The light reaching every point of a Scene from no particular direction, with its colour and its illuminance (in lux).', DEF, 'term',
    holder=SCH + 'data/VisualProfile.json#/$defs/Scene', matches=[('relatedMatch', 'x3d:ambientIntensity')])
cls('Atmosphere', [], 'What the air of a Scene does to the light: the distance (in metres) at which an object can still be seen and the colour of the fog.', DEF, 'term',
    holder=SCH + 'data/VisualProfile.json#/$defs/Scene', matches=[('closeMatch', 'x3d:Fog')])
cls('Emission', [], 'The light an Object itself gives, with its colour and its luminance (in candela per square metre).', DEF, 'term',
    holder=SCH + 'data/VisualProfile.json#/$defs/Object', matches=[('relatedMatch', 'x3d:emissiveColor')])

cls('Scene Change', [], 'The time at which a video frame is sufficiently different from the preceding ones to signal a change of scene.', DEF, 'term')
cls('Taxonomy', [], 'A hierarchical classification of objects, against which a Visual Instance Identifier identifies a Visual Object.', DEF, 'term')
cls('Visual Instance Identifier', ['osd:InstanceIdentifier'], 'The Identifier of a specific Visual Object belonging to a level of a Taxonomy.', DEF, 'term')
# the Units MPAI-CVE specifies (the User Agent uses them in its Physical Layer); the Unit classes are MPAI-UNT's (2026-11-30)
cls('Visual Object Acquisition', ['unt:AcquisitionUnit'], 'The Unit that acquires Visual Objects from the real world and provides them, and the Scene Descriptors of what it acquires: a camera gives a Basic Visual Object, a source on a disk or a network a Basic or a full Visual Object, and Basic or full Scene Descriptors. It is not an AIM.',
    AIM + 'visual-object-acquisition/', 'unit', notation='CVE-VOA', holder=SCH + 'Units/VisualObjectAcquisition.json')
cls('Visual Object Delivery', ['unt:DeliveryUnit'], 'The Unit that delivers Visual Objects, and the Scene Descriptors, to the real world through a display, and may write or send them to a disk or a network, Basic or full. It is not an AIM.',
    AIM + 'visual-object-delivery/', 'unit', notation='CVE-VOD', holder=SCH + 'Units/VisualObjectDelivery.json')

# ---- 2 the AIMs
for k, s in AIMSCH.items():
    slug = re.sub(r'(?<=[a-z])(?=[A-Z])', '-', k).lower()
    subs = [x.get('AIMType', '').rsplit('-V', 1)[0] for x in (s.get('SubAIMs') or [])]
    d = pagedef(slug) if slug in PAGES else s.get('Description', '')
    name = re.sub(r'(?<=[a-z])(?=[A-Z])', ' ', k).replace(' By ', ' by ')
    i = cls(name, ['aif:CompositeAIM' if subs else 'aif:BasicAIM'], d, AIM + slug + '/', 'aim', notation=s['AIMType'].rsplit('-V', 1)[0], holder=SCH + 'AIMs/' + k + '.json')
    CLASSES[i]['subs'] = subs

# ---- 3 values
INDIVIDUALS = []
def vals(vid, name, dfn, src, holder, items):
    cls(name, [], dfn, src, 'value', cid_=vid, holder=holder)
    for v, d, m in items: INDIVIDUALS.append(dict(id=vid + cid(v), name=v, cls=vid, dfn=d, match=m))
vals('LightSourceType', 'Light Source Type', 'The kind of a Light Source.', DT + 'light-source/', SCH + 'data/LightSource.json',
     [('Point', 'A point-like source.', 'x3d:PointLight'), ('Directional', 'A source in a direction, given by azimuth and elevation.', 'x3d:DirectionalLight'),
      ('SkyLight', 'The light of the sky, from a direction given by azimuth and elevation.', None),
      ('Spotlight', 'A cone of light, given by azimuth, elevation, angle and blend - the fall-off rate of the light at the border of the base of the cone.', 'x3d:SpotLight'),
      ('Area', 'A source characterised by its shape.', None)])
vals('SurfaceProperty', 'Surface Property', 'What the Visual Profile of an Object states of its surface.', DT + 'visual-profile/', SCH + 'data/VisualProfile.json#/$defs/Object',
     [('Colour', 'The colour of the surface under white light.', 'x3d:baseColor'), ('Metalness', '0 a dielectric surface, 1 a metal.', 'x3d:metallic'),
      ('Roughness', '0 a mirror-like surface, 1 a fully matte one.', 'x3d:roughness'), ('Transparency', 'The fraction of the light reaching the surface that passes through it.', 'x3d:transparency')])
vals('VisualObjectType', 'Visual Object Type', 'The type Visual Scene Object Identification tags in the Visual Qualifier of a Visual Object.', AIM + 'visual-scene-object-identification/', None,
     [('Face', 'A face is detected in the Visual Object.', None), ('Object', 'No face is detected in the Visual Object.', None)])

# ---- relations
RELATIONS = []
def rel(rid, name, dom, rng, dfn, src): RELATIONS.append(dict(id=rid, name=name, dom=dom, rng=rng, dfn=dfn, src=src))
VP = DT + 'visual-profile/'
rel('profileOf', 'is the Visual Profile of', 'VisualProfile', None, 'Like the Acoustic Profile, the Visual Profile belongs to Basic Objects and Basic Scenes: a Data Type refers to the one it has.', VP)
rel('hasLightSource', 'has Light Source', 'SceneVisualProfile', 'LightSource', 'A Visual Profile of a Scene may state its Light Sources.', VP)
rel('hasAmbientLight', 'has ambient light', 'SceneVisualProfile', 'AmbientLight', 'A Visual Profile of a Scene may state its ambient light.', VP)
rel('hasAtmosphere', 'has atmosphere', 'SceneVisualProfile', 'Atmosphere', 'A Visual Profile of a Scene may state its atmosphere.', VP)
rel('emits', 'emits', 'ObjectVisualProfile', 'Emission', 'A Visual Profile of an Object may state the light it emits.', VP)
rel('surface', 'states', 'ObjectVisualProfile', 'SurfaceProperty', 'A Visual Profile of an Object may state its colour, metalness, roughness and transparency.', VP)
rel('lightType', 'is of type', 'LightSource', 'LightSourceType', 'A Light Source is Point, Directional, SkyLight, Spotlight or Area.', DT + 'light-source/')
rel('hasColour', 'has colour', 'LightSource', 'ColourObject', 'A Light Source has its colour information, selected from a Colour Space.', DT + 'light-source/')
rel('placedBy', 'is placed by', 'LightSource', 'osd:SpaceTime', 'A Light Source has its Space-Time.', DT + 'light-source/')
rel('identifies', 'identifies', 'aif:AIM', 'VisualInstanceIdentifier', 'The identification AIMs give the Identifier, based on a Taxonomy, of a Visual Object.', AIM + 'visual-instance-identification/')
rel('pointsWith', 'finds the Point of View of', 'VisualDirectionIdentification', 'paf:BodyDescriptorsObject', 'Visual Direction Identification finds the Point of View signalled by the index finger from the Body Descriptors.', AIM + 'visual-direction-identification/')
rel('gives', 'gives', 'VisualDirectionIdentification', 'osd:PointOfView', 'The Point of View is the direction of a line traversing a point of the forefinger.', AIM + 'visual-direction-identification/')
rel('tags', 'tags', 'VisualSceneObjectIdentification', 'VisualObjectType', 'Visual Scene Object Identification tags each Visual Object Face or Object.', AIM + 'visual-scene-object-identification/')
rel('detectsChange', 'detects change in', 'VisualChangeDetection', 'osd:BasicVisualObject', 'Visual Change Detection detects scene cuts and transitions in a video and gives the first changed image of each scene.', AIM + 'visual-change-detection/')
rel('basedOn', 'is based on', 'VisualInstanceIdentifier', 'Taxonomy', 'A Visual Instance Identifier identifies a Visual Object against a level of a Taxonomy.', DEF)
rel('acquires', 'acquires', 'VisualObjectAcquisition', 'osd:BasicVisualObject', 'Visual Object Acquisition gives the Visual Objects that the AIMs of MPAI-CVE identify.', AIM + 'visual-object-acquisition/')
rel('delivers', 'delivers', 'VisualObjectDelivery', 'osd:VisualObject', 'Visual Object Delivery delivers Visual Objects to a display, a disk or a network.', AIM + 'visual-object-delivery/')
rel('detects', 'detects', 'VisualChangeDetection', 'SceneChange', 'Visual Change Detection gives, for each Scene Change, the first changed image and the time of the change.', AIM + 'visual-change-detection/')
rel('hasSubAIM', 'has Sub-AIM', 'aif:CompositeAIM', 'aif:AIM', 'Direct Visual Identification, Visual Object Identification and Visual Object Identification by Body are Composite AIMs.', AIM)

OWNED = [('Visual Object, Basic Visual Object', 'osd:VisualObject', 'What the AIMs identify.'), ('Basic Visual Scene Descriptors', 'osd:BasicVisualSceneDescriptors', 'The Scene in which a Visual Object is identified.'),
         ('Point of View', 'osd:PointOfView', 'The direction indicated by a finger.'), ('Instance Identifier', 'osd:InstanceIdentifier', 'The Identifier, based on a Taxonomy, of a Visual Object.'),
         ('Space-Time', 'osd:SpaceTime', 'Where and when a Light Source is.'), ('Body Descriptors Object', 'paf:BodyDescriptorsObject', 'The Descriptors of the Body that points.')]
SUBAIMS_OTHER = {'OSD-BMS': 'osd', 'OSD-MDX': 'osd', 'OSD-VOE': 'osd', 'PAF-EBD': 'paf'}

FINDINGS = [
    ('Light Source schema', 'LightSource.json references the Rights of MMM-TEC V2.2; MMM-TEC V3.0 is the current version.'),
    ('Visual Profile', 'MPAI-OSD V1.5 lists a Visual Profile among its Data Types (without a schema); the Visual Profile is specified here (CVE-VSP, VisualProfile.json): this ontology states that the two are the same (exactMatch).'),
    ('Light Source', 'The Data Types table of MMM-TEC V3.0 calls it OSD-LTS.'),
    ('AIM pages', 'The schemas of Visual Change Detection and Visual Direction Identification describe themselves by the OSD pages (their pages, corrected on 2026-11-30, now say CVE-VCD and CVE-VDI); the figures of Direct Visual Identification, Visual Object Identification and Visual Object Identification by Body are "to be drawn" or "to be inserted"; the Conformance Testing of Visual Instance Identification gives an example of MMC-AQM; the AI Modules table has no JSON link for Visual Object Identification and Visual Object Identification by Body.'),
    ('Implementation in a schema', 'The Description of VisualSceneObjectIdentification.json names a technology (SCRFD); a schema specifies an AIM by its Functions and interfaces.'),
]


def t(x): return f'<{x}>' if x.startswith('http') else (x if ext(x) else f'cve:{x}')

def ttl():
    q = lambda s: '"' + s.replace('\\', '\\\\').replace('"', '\\"') + '"@en'
    lit = lambda s: '"' + s.replace('\\', '\\\\').replace('"', '\\"') + '"'
    src = lambda s: f'<{s}>' if s.startswith('http') else q(s)
    out = [f'@prefix cve: <{BASE}> .'] + [f'@prefix {k}: <{v}> .' for k, v in EXT.items()] + ['@prefix owl: <http://www.w3.org/2002/07/owl#> .', '@prefix rdfs: <http://www.w3.org/2000/01/rdf-schema#> .',
           '@prefix skos: <http://www.w3.org/2004/02/skos/core#> .', '@prefix dcterms: <http://purl.org/dc/terms/> .', '',
           f'<{BASE[:-1]}> a owl:Ontology ; rdfs:label "Ontology of MPAI-CVE V1.0"@en ; owl:versionIRI <{BASE[:-1]}> ; owl:versionInfo "1.0" ;',
           '    ' + ' ; '.join(f'owl:imports <{EXT[k][:-1]}>' for k in IMPORTED) + ' ;',
           f'    dcterms:source <{WEB}> ; rdfs:comment "Specified by MPAI-CVE V1.0, chapter Ontology. It imports the ontologies of MPAI-AIF V3.0, MPAI-PAF V1.6 (with MPAI-OSD V1.5), CAE-ASM V1.0 and MPAI-UNT V1.0 (the Unit classes); X3D Ontology 4.0 terms are referenced by their identifiers. Every element has its source."@en .', '']
    for c in CLASSES.values():
        L = [f'cve:{c["id"]} a owl:Class ; rdfs:label {q(c["name"])} ; skos:definition {q(c["dfn"])} ; dcterms:source {src(c["src"])}'] + [f'rdfs:subClassOf {t(p)}' for p in c['parents']]
        if c['notation']: L.append(f'skos:notation {lit(c["notation"])}')
        if c['holder']: L.append(f'rdfs:seeAlso <{c["holder"]}>')
        L += [f'skos:{p} {t(o)}' for p, o in c['matches']]
        out.append(' ;\n    '.join(L) + ' .')
    out.append('')
    for r in RELATIONS:
        L = [f'cve:{r["id"]} a owl:ObjectProperty ; rdfs:label {q(r["name"])} ; skos:definition {q(r["dfn"])} ; dcterms:source {src(r["src"])}']
        if r['dom']: L.append(f'rdfs:domain {t(r["dom"])}')
        if r['rng']: L.append(f'rdfs:range {t(r["rng"])}')
        out.append(' ;\n    '.join(L) + ' .')
    out.append('')
    for i in INDIVIDUALS:
        L = [f'cve:{i["id"]} a owl:NamedIndividual, cve:{i["cls"]} ; rdfs:label {q(i["name"])} ; skos:notation {lit(i["name"])} ; skos:definition {q(i["dfn"])}']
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
            if p == 'x3d': return f'<a href="{e(ref(x))}">X3D: {e(n)}</a>'
            return f'<a href="{EXTWEB[p][1]}">{EXTWEB[p][0]}: {e(words(n))}</a>'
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
    order = lambda *g: sorted((c for c in CLASSES.values() if c['group'] in g), key=lambda c: c['name'].lower())
    sub = lambda s: f'{EXTWEB[SUBAIMS_OTHER[s]][0]}: {s}' if s in SUBAIMS_OTHER else s
    parts = ['<p>MPAI-CVE V1.0 specifies the ontology of Table 1 to Table 7: its Terms, its Data Types and what they are made of, its Units, its AIMs, their relations and the values of its schemas. '
             'Every element has a definition and the source of that definition in this Technical Specification.</p>',
             '<p>The Visual Profile says how an Object or a Scene looks, as the Acoustic Profile of CAE-ASM says how it sounds; the Light Source and the Colour Object are what a Scene\'s '
             'Visual Profile is made of; the AIMs identify Visual Objects - by pointing, by instance, by type - and the changes of a scene. The Objects, Scenes, Points of View and Instance '
             f'Identifiers are those of MPAI-OSD V1.5, the Body Descriptors those of MPAI-PAF V1.6, the AIMs those of MPAI-AIF V3.0: this ontology imports the <a href="{EXTWEB["paf"][1]}">ontology of MPAI-PAF</a> '
             f'(with that of MPAI-OSD) and the <a href="{EXTWEB["aif"][1]}">ontology of MPAI-AIF</a> (Table 6). How a surface looks and the kinds of light are those of the '
             '<a href="https://www.web3d.org/specifications/X3dOntology4.0">X3D Ontology 4.0</a> (PhysicalMaterial, PointLight, DirectionalLight, SpotLight, Fog), given by their identifiers.</p>',
             f'<p>The ontology in OWL is at <a href="{BASE[:-1]}.owl">{BASE[:-1]}.owl</a> (RDF/XML) and, the same in Turtle, at <a href="{BASE[:-1]}.ttl">{BASE[:-1]}.ttl</a>; '
             'this page and those files say the same thing. Other Standards reference its elements by their identifiers, which begin with ' + e(BASE) + '.</p>']
    H = ['Class', 'Is a', 'Definition', 'Source', 'Close to']
    parts.append(table('Table 1 – The Terms and the Data Types', H, [row(c) for c in order('dt', 'term')]))
    parts.append(table('Table 2 – The Units', ['Unit', 'Is a', 'Function', 'Source'], [[e(c['name']) + f' ({e(c["notation"])})', ', '.join(nm(p) for p in c['parents']), e(c['dfn']), src(c['src'])] for c in order('unit')]))
    parts.append(table('Table 3 – The AIMs', ['AIM', 'Is a', 'Function', 'Source', 'Sub-AIMs'],
                       [[e(c['name']) + f' ({e(c["notation"])})', ', '.join(nm(p) for p in c['parents']), e(c['dfn']), src(c['src']), e(', '.join(sub(s) for s in c.get('subs', [])))] for c in order('aim')]))
    parts.append(table('Table 4 – The relations', ['Relation', 'From', 'To', 'Definition', 'Source'], [[e(r['name']), nm(r['dom']), nm(r['rng']), e(r['dfn']), src(r['src'])] for r in RELATIONS]))
    parts.append(table('Table 5 – The values', ['Value', 'Is a', 'Definition', 'Close to'], [[e(i['name']), nm(i['cls']), e(i['dfn']), nm(i['match']) if i['match'] else ''] for i in INDIVIDUALS]))
    parts.append(table('Table 6 – The terms MPAI-CVE uses that other Standards own', ['Term', 'Owner', 'In MPAI-CVE'], [[e(a), nm(b), e(d)] for a, b, d in OWNED]))
    parts.append(table('Table 7 – What the ontology found', ['Element', 'Finding'], [[e(a), e(b)] for a, b in FINDINGS]))
    return '\n'.join(parts)


if __name__ == '__main__':
    ids = list(CLASSES) + [r['id'] for r in RELATIONS] + [i['id'] for i in INDIVIDUALS]
    assert len(ids) == len(set(ids)), sorted({i for i in ids if ids.count(i) > 1})
    ok = lambda x: x is None or x in CLASSES or ext(x)
    assert all(ok(p) for c in CLASSES.values() for p in c['parents'] + [o for _, o in c['matches']]) and all(ok(r['dom']) and ok(r['rng']) for r in RELATIONS)
    text = ttl()
    g = rdflib.Graph().parse(data=text, format='turtle')
    open(os.path.join(HERE, 'cve.ttl'), 'w', encoding='utf-8', newline='\n').write(text)
    open(os.path.join(HERE, 'cve.owl'), 'w', encoding='utf-8', newline='\n').write(g.serialize(format='pretty-xml'))
    open(os.path.join(HERE, 'cve-ontology.html'), 'w', encoding='utf-8', newline='\n').write(chapter())
    print(len(CLASSES), 'classes,', len(RELATIONS), 'relations,', len(INDIVIDUALS), 'values;', len(g), 'triples')
