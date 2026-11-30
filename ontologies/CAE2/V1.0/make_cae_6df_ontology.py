r"""The ontology of CAE-6DF V1.0 (2026-11-30, the author: "the standards without an ontology"). CAE-6DF is a draft (Call for Technologies issued).

CAE-6DF (Context-based Audio Enhancement - Six Degrees of Freedom) specifies the coding of a sound field so that a Listener can move in it with six degrees of
freedom: an encoder and a decoder (the two AI Workflows of its pages), their AIMs and the Data Types they exchange. The terms are those of its Definitions; the AIMs
and the Data Types those of the tables of its AI Modules and Data Types pages, with the definitions of the AIM pages that exist; the Audio Object, the Audio
Scene Descriptors and the Device Scene Geometry are Data Types of MPAI-OSD V1.5: this ontology imports the ontologies of MPAI-AIF V3.0 and MPAI-OSD V1.5.
CAE-6DF has no schemas in the repository (schemas\CAE2 does not exist). Built with ontologies\tools\simple_ontology.py from the pages read into
sources\cae-6df-pages.json on 2026-11-30.

    python ontologies/CAE2/V1.0/make_cae_6df_ontology.py      -> beside it: cae-6df.ttl, cae-6df.owl and cae-6df-ontology.html (the chapter's content)
"""
import importlib.util, json, os, re
HERE = os.path.dirname(os.path.abspath(__file__))
spec = importlib.util.spec_from_file_location('so', os.path.join(HERE, '..', '..', 'tools', 'simple_ontology.py')); so = importlib.util.module_from_spec(spec); spec.loader.exec_module(so)
WEB = 'https://mpai.community/standards/mpai-cae/6df/v1-0/'
AIMW, DTW, AIW = WEB + 'ai-modules/', WEB + 'data-types/', WEB + 'ai-workflows/'
PAGES = {p['slug']: p for p in json.load(open(os.path.join(HERE, 'sources', 'cae-6df-pages.json'), encoding='utf-8'))['pages']}
def pairs(slug):
    t = PAGES[slug]['text']; seg = t[t.index('Table 1'):]
    return re.findall(r'\n(CAE-[A-Z0-9]{3})\n([^\n]+)\nFile', seg)
AIMS, DTS = pairs('ai-modules'), pairs('data-types')
aimpages = {p['link'].rstrip('/').split('/')[-1]: p for p in PAGES.values() if '/ai-modules/' in p['link'] and p['slug'] not in ('ai-modules', 'template')}
classes, found = [], []
for acr, name in AIMS:
    slug = re.sub(r'[^a-z0-9]+', '-', name.lower()).strip('-')
    p = aimpages.get(slug)
    d = so.pagedef(p) if p else ''
    if not p: found.append(name)
    classes.append((name, ['aif:AIM'], d or f'The {name} AIM of CAE-6DF.', p['link'] if p else AIMW, {'group': 'aim', 'notation': acr, 'cid_': 'AIM' + so.cid(name.replace('6DF', 'SixDF'))}))
for acr, name in DTS:
    classes.append((name, [], f'The {name} Data Type of CAE-6DF.', DTW, {'group': 'dt', 'notation': acr, 'cid_': so.cid(name.replace('(', ' ').replace(')', ' '))}))
for slug, nm in (('6df-encoder', '6DF Encoder'), ('6df-decoder', '6DF Decoder')):
    p = PAGES.get(slug)
    classes.append((nm, ['aif:CompositeAIM'], (so.pagedef(p) if p else '') or f'The {nm} of CAE-6DF.', p['link'] if p else AIW, {'group': 'aim', 'cid_': 'Six' + so.cid(nm[1:])}))
deft = PAGES['definitions']['text']
DEFS = {'Audio Object': 'A Data Type including Data perceptible by an audio device or a human when rendered, and a Qualifier specifying Format and Attributes of the Data.'}
C = dict(
    here=HERE, name='cae-6df', prefix='c6df', folder='CAE2', version='V1.0', web=WEB, label='CAE-6DF V1.0', short='CAE-6DF V1.0', schemas=None, schema_web='', imports=['aif', 'osd'],
    scope='the Terms of its Definitions, its Data Types and its AIMs (with the two AI Workflows of its pages, the 6DF Encoder and the 6DF Decoder, as Composite AIMs), as its tables list them.',
    intro='CAE-6DF is a draft for which a Call for Technologies was issued: its tables list the AIMs and the Data Types it expects, and only five AIMs have a page. The Audio Object, the Audio Scene Descriptors and the Device Scene Geometry are those of MPAI-OSD V1.5.',
    owned_terms={'Audio Object': 'osd:AudioObject', 'Audio Scene Descriptors': 'osd:AudioSceneDescriptors', 'Device Scene Geometry': 'osd:DeviceSceneGeometry', 'A Data Type including:': None},
    skip_terms=('A Data Type including:', 'Audio Object', 'Audio Scene Descriptors', 'Device Scene Geometry'),
    classes=classes,
    relations=[('listensIn', 'listens in', 'Listener', 'SoundField', 'The Listener experiences the audio of a sound field at the decoder side, moving in it with six degrees of freedom.', WEB + 'definitions/'),
               ('transports', 'transports', 'Transport', 'osd:AudioObject', 'Transport makes Audio Objects available from encoder to decoder.', WEB + 'definitions/'),
               ('encodes', 'encodes', 'SixDFEncoder', 'SoundField', 'The 6DF Encoder represents a sound field captured by microphone arrays.', AIW),
               ('decodes', 'decodes', 'SixDFDecoder', 'SoundField', 'The 6DF Decoder renders the sound field at the position of the Listener.', AIW)],
    owned=[('Audio Object', 'osd:AudioObject', DEFS['Audio Object']), ('Audio Scene Descriptors', 'osd:AudioSceneDescriptors', 'The digital representation of a sound field for a defined region of Space and interval of Time.'),
           ('Device Scene Geometry', 'osd:DeviceSceneGeometry', 'The Point of View of the Devices capturing media information.')],
    findings=[('Schemas', 'The Data Types and AIMs tables link "File" for every row, but the repository has no schemas of CAE-6DF (no folder schemas/CAE2/V1.0).'),
              ('AIM pages', f'{len(found)} of the {len(AIMS)} AIMs of the table have no page: ' + ', '.join(found) + '; an empty page "Template" is published among the AI Modules.'),
              ('Data Type pages', f'None of the {len(DTS)} Data Types of the table has a page.'),
              ('AI Workflows', 'The 6DF Encoder and the 6DF Decoder are AI Workflows; MPAI-AIF V3.0 has no AI Workflows: in this ontology they are Composite AIMs.'),
              ('Title', 'The ToC page is titled "Six Degrees of Freedom (CAE-TEC)"; the standard is CAE-6DF.'),
              ('Terms of MPAI-OSD', 'The Definitions define Audio Object, Audio Scene Descriptors and Device Scene Geometry, Data Types of MPAI-OSD V1.5: this ontology uses those of the OSD ontology.'),
              ('Acronyms', 'The Data Type "Audio Object (6DF)" has the acronym CAE-6DF, the acronym of the standard.')],
)
if __name__ == '__main__': so.build(C)
