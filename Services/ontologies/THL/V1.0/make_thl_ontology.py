r"""The ontology of MPAI-THL V1.0 (2026-11-30; request: "the standards without an ontology"; AIT renamed THL in M3320). MPAI-THL is a Working Draft (0.1, 2026/11/20).

MPAI-THL (Thalia) specifies the environment, designed for MPAI-AIF and MPAI-MAS, in which Users find, obtain, run, make and submit MPAI Apps and AIMs, local or
MAS-based: its Functions for the App life cycle and the AIM life cycle (as requirements, Firm or Under discussion), the Workflow Description Language, the Data Types it
uses, the extensions of the Controller-User Agent API of MPAI-AIF it needs and its services to the clients of Apps, and four hierarchical Profiles. The Module, the AIMs, the
Controller and the User Agent are concepts of MPAI-AIF V3.0, the MPAI as a Service instance of MPAI-MAS V1.1: this ontology imports their ontologies.
Built with ontologies\tools\simple_ontology.py from the pages read into sources\thl-pages.json on 2026-11-30.

    python ontologies/THL/V1.0/make_thl_ontology.py      -> beside it: thl.ttl, thl.owl and thl-ontology.html (the chapter's content)
"""
import importlib.util, json, os, re
HERE = os.path.dirname(os.path.abspath(__file__))
spec = importlib.util.spec_from_file_location('so', os.path.join(HERE, '..', '..', 'tools', 'simple_ontology.py')); so = importlib.util.module_from_spec(spec); spec.loader.exec_module(so)
WEB = 'https://mpai.community/standards/mpai-thl/v1-0/'
FN, DTP, API, PRF, WDL = WEB + 'functions/', WEB + 'data-types/', WEB + 'api/', WEB + 'profiles/', WEB + 'workflow-description-language/'
PAGES = {p['slug']: p for p in json.load(open(os.path.join(HERE, 'sources', 'thl-pages.json'), encoding='utf-8'))['pages']}
REQ = re.findall(r'\n((?:GEN|APP|AIM|PRF)-D?\d+)\n([^\n]+)', PAGES['functions']['text'] + '\n' + PAGES['profiles']['text'])
REQ = [(k, re.sub(r'\(to the \w+, to a group', '(to the User who made it, to a group', v)) for k, v in REQ]   # the maker of a User-made Composite AIM
GROUP = {'GEN': 'common to both life cycles', 'APP': 'of the App life cycle', 'AIM': 'of the AIM life cycle', 'PRF': 'of the Profiles'}
api_t = PAGES['api']['text']
def table_rows(t, start, end):
    seg = t[t.index(start):t.index(end) if end in t else len(t)]
    return [l.strip() for l in seg.split('\n') if l.strip()]
EXTS = ['Choosing an MPAI as a Service instance and registering with it', 'The catalogue with the needs of each App and of its Module', 'Obtaining a Module with its Sub-AIMs and AIM Licences',
        'Running several Apps at the same time', 'Asking for the remote placement of the functions of an AIM', 'Passing consents on data and AIMs', 'Attestation of an App and its AIMs',
        'Running an AIM for test, alone or as a Sub-AIM', 'Submitting, updating and withdrawing an AIM']
SERVICES = ['Giving the capture and rendering devices an App needs, with the device the User chose, and whether it is working', 'Giving an App the identity, preferences and consents the User allows it',
            'Starting, pausing, resuming and stopping an App']
for x in EXTS + SERVICES: assert x in api_t, x
C = dict(
    here=HERE, name='thl', prefix='thl', folder='THL', version='V1.0', web=WEB, label='MPAI-THL V1.0', short='MPAI-THL V1.0', schemas=None, schema_web='', imports=['aif', 'mas'],
    scope='the Terms of its Definitions, its Data Types, its Profiles, the requirements of its Functions, the extensions of the Controller–User Agent API and the services to the clients of Apps it specifies, and their relations.',
    intro='MPAI-THL V1.0 is a Working Draft (0.1, 2026/11/20): its Data Types have no JSON Schemas yet and its requirements are Firm or Under discussion. Thalia is an environment, as an operating system is: the Apps and the clients of Apps run in it. '
          'The Module, the AIMs, the Controller and the User Agent are those of MPAI-AIF V3.0, the MPAI as a Service instance that of MPAI-MAS V1.1.',
    owned_terms={'Basic AIM, Composite AIM, Sub-AIM': 'aif:AIM', 'Module': 'aif:Module', 'Controller': 'aif:Controller'},
    term_ids={'MPAI-THL': 'MPAITHL', 'Workflow Description Language (WDL)': 'WorkflowDescriptionLanguage'},
    term_matches={'MPAI as a Service instance': [('exactMatch', 'mas:ServiceControllerInstance')], 'User-made Composite AIM': []},
    term_parents={'User-made Composite AIM': ['aif:CompositeAIM']},
    classes=[('Requirement', [], 'A requirement of the Functions of Thalia, Firm (what Thalia shall do) or Under discussion (an open point, with the options known today).', FN, {'group': 'own'}),
             ('Firm Requirement', ['Requirement'], 'What Thalia shall do.', FN, {'group': 'own'}),
             ('Requirement Under Discussion', ['Requirement'], 'An open point, with the options known today, expected to become Firm, be dropped or be left for a later version.', FN, {'group': 'own'}),
             ('Profile', [], 'A set of the Functions of Thalia that an implementation performs.', PRF, {'group': 'own'}),
             ('Data Type', [], 'A Data Type that the Functions of Thalia need in addition to those of MPAI-AIF; its JSON Schema is to be specified in a later Working Draft.', DTP, {'group': 'own', 'cid_': 'THLDataType'}),
             ('App Description', ['THLDataType'], 'What is obtained when an App is obtained: its Workflow (written in the WDL), the descriptor and the devices it asks for. An App contains no program of its own.', DTP, {'group': 'dt'}),
             ('Catalogue Entry', ['THLDataType'], 'An App as the catalogue lists it: what the App itself needs (devices) and what its Module needs (AIMs, AIM Licences, computing resources).', DTP, {'group': 'dt'}),
             ('User Consents', ['THLDataType'], 'The User\'s identity, preferences and consents, and what of them each App is allowed.', DTP, {'group': 'dt'}),
             ('API Extension', [], 'An extension of the Controller–User Agent API of MPAI-AIF that a requirement of Thalia needs.', API, {'group': 'own'}),
             ('Thalia Service', [], 'A service Thalia gives to the clients of the Apps that run in it; an App uses only those it needs.', API, {'group': 'own'})],
    values=[('ThaliaProfile', 'Thalia Profile', 'The four hierarchical Profiles of MPAI-THL V1.0: each includes all the functions of those that precede it.', PRF, None,
             [('THL Web', 'The client device runs in its browser a web application that includes the Remote Client Application. The User can run MAS-based Apps, with nothing installed.'),
              ('THL App', 'The client device runs an installed Remote Client Application. The User can run MAS-based Apps, with the services that the platform gives an installed program.'),
              ('THL Local', 'The client device has a User Agent and a Controller, and a Remote Client Application. The User can run MAS-based Apps, obtain Apps from the MPAI Store and run them on the device, and define, make and test AIMs.'),
              ('THL Full', 'The client device has a User Agent and a Controller, and a Remote Client Application. The User can run MAS-based and local Apps, define, make and test AIMs and submit Basic and Composite AIMs to the MPAI Store, as a registered Implementer.')]),
            ('ThaliaRequirement', 'Thalia Requirement', 'The requirements of the Functions and Profiles of MPAI-THL V1.0, by their numbers.', FN, None,
             [(k, ('Firm, ' if '-D' not in k else 'Under discussion, ') + GROUP[k.split('-')[0]] + ': ' + so.flat(v)) for k, v in dict(REQ).items()]),
            ('APIExtensionValue', 'Expected API Extension', 'The extensions of the Controller–User Agent API expected (Table 1 of the API chapter).', API, None, [(x, x + '.') for x in EXTS]),
            ('ThaliaServiceValue', 'Service to the clients of Apps', 'The services of Thalia to the clients of Apps (Table 2 of the API chapter).', API, None, [(x, x + '.') for x in SERVICES])],
    relations=[('runsIn', 'runs in', 'App', 'Thalia', 'An App, and the client of an App, run in Thalia.', WEB + 'definitions/'),
               ('reaches', 'reaches', 'Thalia', 'aif:Controller', 'Thalia reaches a Controller only through the Controller–User Agent API, extended by MPAI-THL (GEN-1).', FN),
               ('hasModule', 'has Module', 'App', 'aif:Module', 'The Workflow of an App is written against one Module; an AIM has no Workflow.', WDL),
               ('writtenIn', 'is written in', 'AppDescription', 'WorkflowDescriptionLanguage', 'The Workflow of an App is written in the WDL.', DTP),
               ('performs', 'performs', 'Profile', 'FirmRequirement', 'A Profile includes the Firm requirements of the Functions of Table 1 of the Profiles chapter.', PRF),
               ('needs', 'needs', 'APIExtension', 'Requirement', 'Each extension is needed by the requirements its row names.', API),
               ('usesMAS', 'uses', 'Thalia', 'mas:ServiceControllerInstance', 'Thalia chooses MPAI as a Service instances and registers with them (APP-1).', FN)],
    owned=[('Basic AIM, Composite AIM, Sub-AIM', 'aif:AIM', 'Defined by MPAI-AIF V3.0.'), ('Module', 'aif:Module', 'Defined by MPAI-AIF V3.0.'), ('Controller', 'aif:Controller', 'Defined by MPAI-AIF V3.0.'),
           ('MPAI as a Service instance', 'mas:ServiceControllerInstance', 'The Controller instance of MPAI-MAS V1.1 (exactMatch).')],
    findings=[('Working Draft', 'MPAI-THL V1.0 is a Working Draft: its Data Types have no JSON Schemas, its extensions of the API and its services are to be specified after the points Under discussion are settled.'),
              ('Terms of MPAI-AIF', 'The Definitions define Basic AIM, Composite AIM, Sub-AIM, Module and Controller, which MPAI-AIF V3.0 specifies: this ontology uses those of the AIF ontology.')],
)
if __name__ == '__main__': so.build(C)
