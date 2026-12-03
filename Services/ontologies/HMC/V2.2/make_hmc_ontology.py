r"""The ontology of MPAI-HMC V2.2 (2026-11-30; request: "build the HMC ontology").

One list of elements gives the OWL file - hmc.owl in RDF/XML, hmc.ttl the same in Turtle - and the HTML of the chapter "Ontology", so that they say the same thing.

MPAI-HMC V2.2 is the communication of Entities - humans, Digital Humans, Machines - possibly in different Contexts: the Communicating Entities in Context (HMC-CEC)
Use Case, with its Composite AIM, Entity and Context Understanding (HMC-ECU) and Multimodal Scene Integration and Description (HMC-SID), and the Profiles of
HMC-CEC. Its Data Types are those of other Standards: this ontology imports the ontologies of MPAI-AIF V3.0, MPAI-MMC V2.5 (with MPAI-OSD V1.5 and MPAI-PAF V1.6)
and CAE-USC V2.5 (Audio Instance Identification), and specifies what is MPAI-HMC's: the Machine, the Communication Item, Culture, the AIMs and the vocabulary of
the HMC-CEC Profiles. The language of a Translation is an ISO 639-3 code: Lexvo (http://lexvo.org/ontology#) is referenced by identifier. Definitions are those
of the pages read into sources\hmc-pages.json on 2026-11-30 and of the schemas.

    python ontologies/HMC/V2.2/make_hmc_ontology.py      -> beside it: hmc.ttl, hmc.owl and hmc-ontology.html (the chapter's content)
"""
import html, json, os, re
import rdflib

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, '..', '..', '..', '..'))
HOST = 'https://ontologies.mpai.community'
BASE = HOST + '/HMC/V2.2/hmc#'
EXT = {'aif': HOST + '/AIF/V3.0/aif#', 'mmc': HOST + '/MMC/V2.5/mmc#', 'osd': HOST + '/OSD/V1.5/osd#', 'paf': HOST + '/PAF/V1.6/paf#', 'usc': HOST + '/CAE1/V2.5/cae-usc#',
       'lvont': 'http://lexvo.org/ontology#'}
IMPORTED = ('aif', 'mmc', 'usc')
EXTWEB = {'aif': ('MPAI-AIF', 'https://mpai.community/standards/mpai-aif/v3-0/ontology/'), 'mmc': ('MPAI-MMC', 'https://mpai.community/standards/mpai-mmc/v2-5/ontology/'),
          'osd': ('MPAI-OSD', 'https://mpai.community/standards/mpai-osd/v1-5/ontology/'), 'paf': ('MPAI-PAF', 'https://mpai.community/standards/mpai-paf/v1-6/ontology/'),
          'usc': ('CAE-USC', 'https://mpai.community/standards/mpai-cae/usc/v2-5/ontology/'), 'lvont': ('Lexvo', 'http://lexvo.org/ontology')}
WEB = 'https://mpai.community/standards/mpai-hmc/v2-2/'
DEF, DT, AIM, PRF = WEB + 'definitions/', WEB + 'data-types/', WEB + 'ai-modules/', WEB + 'profiles/'
CEC = AIM + 'communicating-entities-in-context/'
SCH = 'https://services.mpai.community/schemas/HMC/V2.2/'
CHOICE = 'MPAI choice'

SRC = json.load(open(os.path.join(HERE, 'sources', 'hmc-pages.json'), encoding='utf-8'))
PAGES = {p['slug']: p for p in SRC['pages']}
AIMSCH = {f[:-5]: json.load(open(os.path.join(ROOT, 'Services', 'schemas', 'HMC', 'V2.2', 'AIMs', f), encoding='utf-8')) for f in os.listdir(os.path.join(ROOT, 'Services', 'schemas', 'HMC', 'V2.2', 'AIMs'))}

def ext(x): return isinstance(x, str) and ':' in x and x.split(':')[0] in EXT
def ref(x): return EXT[x.split(':')[0]] + x.split(':', 1)[1] if ext(x) else BASE + x
def cid(name): return re.sub(r'[^A-Za-z0-9]', '', re.sub(r'(^|[\s\-/(])([a-z])', lambda m: m.group(1) + m.group(2).upper(), name))
def flat(t): return re.sub(r'\s+', ' ', t.replace('\n', ' ')).replace('‑', '-').strip()

CLASSES = {}
def cls(name, parents=(), dfn='', src=DEF, group='term', cid_=None, notation=None, holder=None, matches=()):
    i = cid_ or cid(name)
    CLASSES[i] = dict(id=i, name=name, parents=list(parents), dfn=dfn, src=src, group=group, notation=notation, holder=holder, matches=list(matches))
    return i

# ---- 1 the Definitions and the Use Case's own terms
DEFS = {r[0].strip(): flat(r[1]) for r in PAGES['definitions']['tables'][1:] if len(r) > 1}
OWNED = [('Context', 'mmc:Context', DEFS['Context']),
         ('Entity', 'mmc:Entity', 'One of: a human, in a multimodal scene or represented as a Digitised Human in a Multimodal Scene; a Digital Human representing a human as a Digitised Human or a Machine as a Virtual Human in a Multimodal Scene; a Machine not represented (HMC-CEC page).'),
         ('Digitised Human', 'osd:DigitisedHuman', 'A human represented in a Multimodal Scene.'), ('Virtual Human', 'osd:VirtualHuman', 'A Machine represented in a Multimodal Scene.'),
         ('Multimodal Scene', 'osd:MultimodalSceneDescriptors', 'The digital representation of the real space, including the communicating human, other humans and generic objects.'),
         ('Portable Avatar', 'paf:PortableAvatar', 'A Data Type including Data related to an Avatar and its Context, that enables a receiver to render an Avatar as intended by the sender.')]
cls('Communication Item', ['paf:PortableAvatar'], DEFS['Communication Item'] + ' It is an implementation of Portable Avatar, which enables a receiver to render an Avatar as intended by the sender.', DEF)
cls('Culture', [], DEFS['Culture'], DEF)
cls('Machine', ['mmc:Entity'], 'An Entity that communicates with other Entities: represented as a Virtual Human in a Multimodal Scene, or not represented; it can understand the semantics of a Communication Item, produce a multimodal response congruent with the received information, express it as a Portable Avatar and convert the Data of an Entity to Data whose semantics is compatible with the Context of another Entity.',
    CEC)

# ---- 2 the Data Type: the HMC-CEC Profiles
prof = json.load(open(os.path.join(ROOT, 'Services', 'schemas', 'HMC', 'V2.2', 'data', 'CECProfiles.json'), encoding='utf-8'))
cls('CEC Profile', [], 'A Profile of HMC-CEC: the processing capabilities of an implementation, expressed as Attributes and Sub-Attributes added to (NUL+) or removed from (ALL-) the full set, as the Regular Expression of the Profiles page specifies.',
    PRF, 'dt', cid_='CECProfile', notation='HMC-PRF', holder=SCH + 'data/CECProfiles.json')

# ---- 3 the AIMs
for k, s in AIMSCH.items():
    slug = re.sub(r'(?<=[a-z])(?=[A-Z])', '-', k).lower()
    t = flat(PAGES[slug]['text'])
    d = re.split(r'\s2\s+Reference Model\b', re.split(r'1\s+Functions\s', t)[-1])[0].strip()
    d = d[:700].rsplit('. ', 1)[0] + '.' if len(d) > 700 else d
    subs = [x.get('AIMType', '').rsplit('-V', 1)[0] for x in (s.get('SubAIMs') or [])]
    name = re.sub(r'(?<=[a-z])(?=[A-Z])', ' ', k).replace(' In ', ' in ').replace(' And ', ' and ')
    i = cls(name, ['aif:CompositeAIM' if subs else 'aif:BasicAIM'], d, AIM + slug + '/', 'usecase' if k == 'CommunicatingEntitiesInContext' else 'aim',
            notation=s['AIMType'].rsplit('-V', 1)[0], holder=SCH + 'AIMs/' + k + '.json')
    CLASSES[i]['subs'] = subs
USEDAIMS = {'CAE-AII': 'usc:AudioInstanceIdentification', 'MMC-ASR': 'mmc:AutomaticSpeechRecognition', 'MMC-NLU': 'mmc:NaturalLanguageUnderstanding', 'MMC-PSE': 'mmc:PersonalStatusExtraction',
            'MMC-TST': 'mmc:TextAndSpeechTranslation', 'MMC-EDP': 'mmc:EntityDialogueProcessing', 'MMC-TTT': 'mmc:TextToTextTranslation'}

# ---- 4 values: the vocabulary of the Profiles
INDIVIDUALS = []
def vals(vid, name, dfn, items):
    cls(name, [], dfn, PRF, 'value', cid_=vid, holder=SCH + 'data/CECProfiles.json')
    for code, d in items: INDIVIDUALS.append(dict(id=vid + cid(code), name=code, cls=vid, dfn=d))
vals('ProcessingCapability', 'Processing Capability', 'One of the six groups of processing capabilities on which the HMC-CEC Profiles are based.',
     [('Receive', 'Receive Communication Items from a Machine or Multimodal Scenes from a real space.'), ('Extract', 'Extract Personal Status from Modalities (Text, Speech, Face, or Body).'),
      ('Understand', 'Understand Personal Status using or not spatial information.'), ('Translate', 'Translate Text using the Text Descriptors of the Entity\'s Text.'),
      ('Generate', 'Generate a Response including Text and Personal Status.'), ('Render', 'Render the Response.')])
vals('ProfileAttribute', 'Profile Attribute', 'An Attribute of the HMC-CEC Profiles.',
     [('MMS', 'Multimodal Scene.'), ('EPS', 'Personal Status.'), ('UND', 'Understanding.'), ('TRN', 'Translation.'), ('DIS', 'Display (of the Response).')])
vals('ProfileSubAttribute', 'Profile Sub-Attribute', 'A Sub-Attribute (S-Attribute) of an Attribute: two characters for the medium followed by O for Object, or a Portable Avatar or Space.',
     [('TXO', 'Text Object.'), ('SPO', 'Speech Object.'), ('AUO', 'Audio Object.'), ('VIO', 'Visual Object.'), ('3MO', '3D Model Object (in the schema; not in the table of the page).'),
      ('PAF', 'Portable Avatar.'), ('FCO', 'Face (Object).'), ('BDO', 'Body (Object).'), ('SPC', 'Spatial Information: the capability of an implementation to use it (Understanding).')])
vals('ProfileSSAttribute', 'Profile SS-Attribute', 'A second-level Sub-Attribute of the PAF Sub-Attribute of Multimodal Scene.',
     [('AVA', 'The Avatar.'), ('LNG', 'The Avatar Language Preferences: an ISO 639 Set 3 three-letter code.'), ('NNM', 'The Speech Model used to synthesise Speech.'),
      ('EPS', 'The Personal Status of the Avatar.'), ('SPC', 'The Space where the Avatar is embedded.'), ('TXO', 'The Text Object associated with the Entity.'), ('SPO', 'The Speech Object associated with the Avatar.')])
vals('ProfileBase', 'Profile Base', 'Where a Profile starts from: all capabilities, from which Attributes are removed, or none, to which Attributes are added.',
     [('ALL', 'All capabilities; always followed by "-".'), ('NUL', 'No capability; always followed by "+".')])
for d in INDIVIDUALS:
    if d['cls'] == 'ProfileSSAttribute': d['id'] = 'SS' + d['id']

# ---- relations
RELATIONS = []
def rel(rid, name, dom, rng, dfn, src=CEC): RELATIONS.append(dict(id=rid, name=name, dom=dom, rng=rng, dfn=dfn, src=src))
rel('communicatesWith', 'communicates with', 'mmc:Entity', 'mmc:Entity', 'HMC-CEC enables Entities to communicate with other Entities, possibly in different Contexts.')
rel('inContext', 'is in', 'mmc:Entity', 'mmc:Context', 'An Entity has its Context: information describing its attributes, such as language and culture.')
rel('hasCulture', 'includes', 'mmc:Context', 'Culture', 'The Context of an Entity includes its language and its culture.', DEF)
rel('emits', 'emits', 'Machine', 'CommunicationItem', 'A Machine communicates by emitting Communication Items.')
rel('representedAs', 'is represented as', 'Machine', 'osd:VirtualHuman', 'A Machine is represented as a Virtual Human in a Multimodal Scene, or not represented.')
rel('understands', 'understands', 'Machine', 'CommunicationItem', 'A Machine understands the semantics of a Communication Item at layers of depth that depend on the technologies of an implementation.')
rel('respondsWith', 'responds with', 'Machine', 'paf:PortableAvatar', 'A Machine expresses its response as a Portable Avatar that a receiver can render as a speaking Virtual Human in a Multimodal Scene.')
rel('rendersAvatar', 'enables rendering of', 'CommunicationItem', 'paf:Avatar', 'A Communication Item enables a receiver to render an Avatar as intended by the sender.')
rel('convertsFor', 'converts for', 'Machine', 'mmc:Context', 'A Machine converts the Data produced by an Entity to Data whose semantics is compatible with the Context of another Entity.')
rel('translatesInto', 'translates into', 'Machine', 'lvont:Language', 'The Translation is between languages given as ISO 639 Set 3 three-letter codes.', PRF)
rel('hasCapability', 'has capability', 'CECProfile', 'ProcessingCapability', 'HMC-CEC Profiles are defined based on the availability of six groups of processing capabilities.', PRF)
rel('hasAttribute', 'has Attribute', 'CECProfile', 'ProfileAttribute', 'A Profile adds or removes Attributes and Sub-Attributes.', PRF)
rel('hasSubAIM', 'has Sub-AIM', 'aif:CompositeAIM', 'aif:AIM', 'HMC-CEC and HMC-ECU are Composite AIMs.', AIM)

FINDINGS = [
    ('Data Types', 'The Data Types page says MPAI-HMC V2.2 only uses Data Types of other Standards; the CEC Profiles (Header HMC-PRF-V2.2) are specified by the Profiles page and CECProfiles.json, and have no Data Type page.'),
    ('Profiles', 'The table gives the SS-Attribute SPG where the text says SPC; the Regular Expression has PSO (for SPO) in the Personal Status and Display rules; the schema has the Sub-Attribute 3MO of Multimodal Scene, which the table does not list (the text names a 3D Model Object).'),
    ('Context', 'The Definitions define Context as "the attributes and the environment of an Entity", the HMC-CEC page as "the attributes of an Entity"; the Context is that of MPAI-MMC (information about a communication emitted by an Entity, such as language, culture).'),
    ('AI Modules', 'The AI Modules page lists, among the AIMs of other Standards, Face Personal Status Extraction and Portable Avatar Multiplexing of MPAI-PAF, Visual Instance Identification of CVE and Multimodal Frontend Description of OSD; the schemas of HMC-CEC and HMC-ECU have PAF-EBD (Entity Body Description), PAF-PMX, CVE-VOI, OSD-MFD and OSD-MSM. Visual Instance Identification (CVE) has no ontology yet.'),
]


def t(x): return f'<{x}>' if x.startswith('http') else (x if ext(x) else f'hmc:{x}')

def ttl():
    q = lambda s: '"' + s.replace('\\', '\\\\').replace('"', '\\"') + '"@en'
    lit = lambda s: '"' + s.replace('\\', '\\\\').replace('"', '\\"') + '"'
    src = lambda s: f'<{s}>' if s.startswith('http') else q(s)
    out = [f'@prefix hmc: <{BASE}> .'] + [f'@prefix {k}: <{v}> .' for k, v in EXT.items()] + ['@prefix owl: <http://www.w3.org/2002/07/owl#> .', '@prefix rdfs: <http://www.w3.org/2000/01/rdf-schema#> .',
           '@prefix skos: <http://www.w3.org/2004/02/skos/core#> .', '@prefix dcterms: <http://purl.org/dc/terms/> .', '',
           f'<{BASE[:-1]}> a owl:Ontology ; rdfs:label "Ontology of MPAI-HMC V2.2"@en ; owl:versionIRI <{BASE[:-1]}> ; owl:versionInfo "2.2" ;',
           '    ' + ' ; '.join(f'owl:imports <{EXT[k][:-1]}>' for k in IMPORTED) + ' ;',
           f'    dcterms:source <{WEB}> ; rdfs:comment "Specified by MPAI-HMC V2.2, chapter Ontology. It imports the ontologies of MPAI-AIF V3.0, MPAI-MMC V2.5 (with MPAI-OSD V1.5 and MPAI-PAF V1.6) and CAE-USC V2.5; Lexvo is referenced by identifier. Every element has its source; elements marked MPAI choice say why."@en .', '']
    for c in CLASSES.values():
        L = [f'hmc:{c["id"]} a owl:Class ; rdfs:label {q(c["name"])} ; skos:definition {q(c["dfn"])} ; dcterms:source {src(c["src"])}'] + [f'rdfs:subClassOf {t(p)}' for p in c['parents']]
        if c['notation']: L.append(f'skos:notation {lit(c["notation"])}')
        if c['holder']: L.append(f'rdfs:seeAlso <{c["holder"]}>')
        L += [f'skos:{p} {t(o)}' for p, o in c['matches']]
        L += [f'dcterms:hasPart {USEDAIMS[s]}' for s in c.get('subs', []) if s in USEDAIMS]
        out.append(' ;\n    '.join(L) + ' .')
    out.append('')
    for r in RELATIONS:
        L = [f'hmc:{r["id"]} a owl:ObjectProperty ; rdfs:label {q(r["name"])} ; skos:definition {q(r["dfn"])} ; dcterms:source {src(r["src"])}']
        if r['dom']: L.append(f'rdfs:domain {t(r["dom"])}')
        if r['rng']: L.append(f'rdfs:range {t(r["rng"])}')
        out.append(' ;\n    '.join(L) + ' .')
    out.append('')
    for i in INDIVIDUALS:
        out.append(f'hmc:{i["id"]} a owl:NamedIndividual, hmc:{i["cls"]} ; rdfs:label {q(i["name"])} ; skos:notation {lit(i["name"])} ; skos:definition {q(i["dfn"])} .')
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
        return f'<a href="{e(s)}">{e({DEF: "Definitions", PRF: "Profiles"}.get(s) or s.rstrip("/").split("/")[-1].replace("-", " ").title())}</a>'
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
    def row(c): return [e(c['name']) + (f' ({e(c["notation"])})' if c['notation'] else ''), ', '.join(nm(p) for p in c['parents']), e(c['dfn']), src(c['src'])]
    order = lambda *g: sorted((c for c in CLASSES.values() if c['group'] in g), key=lambda c: c['name'].lower())
    parts = ['<p>MPAI-HMC V2.2 specifies the ontology of Table 1 to Table 7: the Terms of its Definitions and of its Use Case, the HMC-CEC Profiles, its AIMs, their relations and the vocabulary '
             'of the Profiles. Every element has a definition and the source of that definition in this Technical Specification.</p>',
             '<p>Entities - humans, Digital Humans, Machines - communicate, possibly in different Contexts. MPAI-HMC uses Data Types and AIMs of other Standards: this ontology imports the '
             f'ontologies of <a href="{EXTWEB["mmc"][1]}">MPAI-MMC V2.5</a> (Entity, Context, Personal Status; with MPAI-OSD V1.5 and MPAI-PAF V1.6), of '
             f'<a href="{EXTWEB["aif"][1]}">MPAI-AIF V3.0</a> and of <a href="{EXTWEB["usc"][1]}">CAE-USC V2.5</a> (Audio Instance Identification), and specifies what is MPAI-HMC\'s: '
             'the Machine, the Communication Item, Culture, the AIMs and the vocabulary of the HMC-CEC Profiles. Languages are those of <a href="http://lexvo.org/">Lexvo</a> (ISO 639-3), by identifier.</p>',
             f'<p>The ontology in OWL is at <a href="{BASE[:-1]}.owl">{BASE[:-1]}.owl</a> (RDF/XML) and, the same in Turtle, at <a href="{BASE[:-1]}.ttl">{BASE[:-1]}.ttl</a>; '
             'this page and those files say the same thing. Other Standards reference its elements by their identifiers, which begin with ' + e(BASE) + '.</p>']
    H = ['Class', 'Is a', 'Definition', 'Source']
    parts.append(table('Table 1 – The Terms', H, [row(c) for c in order('term')]))
    parts.append(table('Table 2 – The Data Type', H, [row(c) for c in order('dt')]))
    parts.append(table('Table 3 – The Use Case and the AIMs', ['Use Case or AIM', 'Is a', 'Function', 'Source', 'Sub-AIMs'],
                       [[('<strong>' if c['group'] == 'usecase' else '') + e(c['name']) + f' ({e(c["notation"])})' + ('</strong>' if c['group'] == 'usecase' else ''), ', '.join(nm(p) for p in c['parents']), e(c['dfn']), src(c['src']),
                         ', '.join(nm(USEDAIMS[s]) if s in USEDAIMS else e(s) for s in c.get('subs', []))] for c in order('usecase', 'aim')]))
    parts.append(table('Table 4 – The relations', ['Relation', 'From', 'To', 'Definition', 'Source'], [[e(r['name']), nm(r['dom']), nm(r['rng']), e(r['dfn']), src(r['src'])] for r in RELATIONS]))
    parts.append(table('Table 5 – The values of the Profiles', ['Code', 'Is a', 'Definition'], [[f'<code>{e(i["name"])}</code>', nm(i['cls']), e(i['dfn'])] for i in INDIVIDUALS]))
    parts.append(table('Table 6 – The terms MPAI-HMC uses that other Standards own', ['Term', 'Owner', 'In MPAI-HMC'], [[e(a), nm(b), e(d)] for a, b, d in OWNED]))
    parts.append(table('Table 7 – What the ontology found', ['Element', 'Finding'], [[e(a), e(b)] for a, b in FINDINGS]))
    return '\n'.join(parts)


if __name__ == '__main__':
    ids = list(CLASSES) + [r['id'] for r in RELATIONS] + [i['id'] for i in INDIVIDUALS]
    assert len(ids) == len(set(ids)), sorted({i for i in ids if ids.count(i) > 1})
    ok = lambda x: x is None or x in CLASSES or ext(x)
    assert all(ok(p) for c in CLASSES.values() for p in c['parents']) and all(ok(r['dom']) and ok(r['rng']) for r in RELATIONS)
    text = ttl()
    g = rdflib.Graph().parse(data=text, format='turtle')
    open(os.path.join(HERE, 'hmc.ttl'), 'w', encoding='utf-8', newline='\n').write(text)
    open(os.path.join(HERE, 'hmc.owl'), 'w', encoding='utf-8', newline='\n').write(g.serialize(format='pretty-xml'))
    open(os.path.join(HERE, 'hmc-ontology.html'), 'w', encoding='utf-8', newline='\n').write(chapter())
    print(len(CLASSES), 'classes,', len(RELATIONS), 'relations,', len(INDIVIDUALS), 'values;', len(g), 'triples')
