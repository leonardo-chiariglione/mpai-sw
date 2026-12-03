r"""The ontology of MPAI-AIP V1.0 (2026-11-30; request: "the standards without an ontology"). MPAI-AIP is a Working Draft (0.1, 2026/11/23).

MPAI-AIP (AI Passport) specifies the AI Passport - a data type giving information about an AI System: its identifier, function, the data it ingests and produces with
their protocols, origin, operational and ethical performance, and the binding of the Passport to the System - and the Taxonomies of the entities its entries name.
The terms are those of its Definitions, the entries those of the page AI Passport Elements (section by section), the Taxonomies those of the page Taxonomies, the
Data Types those of its schemas (ML Model Object, ML Model Manifest). The AIM Description is of MPAI-MAS V1.1 and the ML Model Qualifier of MPAI-TFA V1.5: this
ontology imports their ontologies. Built with ontologies\tools\simple_ontology.py from the pages read into sources\aip-pages.json on 2026-11-30.

    python ontologies/AIP/V1.0/make_aip_ontology.py      -> beside it: aip.ttl, aip.owl and aip-ontology.html (the chapter's content)
"""
import importlib.util, json, os, re
HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, '..', '..', '..', '..'))
spec = importlib.util.spec_from_file_location('so', os.path.join(HERE, '..', '..', 'tools', 'simple_ontology.py')); so = importlib.util.module_from_spec(spec); spec.loader.exec_module(so)
WEB = 'https://mpai.community/standards/mpai-aip/v1-0/'
EL, TAX = WEB + 'ai-passport-elements/', WEB + 'taxonomies/'
PAGES = {p['slug']: p for p in json.load(open(os.path.join(HERE, 'sources', 'aip-pages.json'), encoding='utf-8'))['pages']}

# the entries of the AI Passport, section by section (page AI Passport Elements)
t = PAGES['ai-passport-elements']['text']
sections = [(m.start(), m.group(1)) for m in re.finditer(r'\n(\d+ [A-Z][^\n]+)\n', t)]
ENTRIES = []
for k, (pos, title) in enumerate(sections):
    end = sections[k + 1][0] if k + 1 < len(sections) else len(t)
    if title.startswith('8 '): break                                    # "Entries in the Call for Technologies but not in the Scope": not entries of the Passport
    for name, d, tax in re.findall(r'\n([A-Z][A-Za-z \-/()]+)\n([A-Z][^\n]{20,})\n([^\n]*)\n', t[pos:end]):
        if name.strip() in ('Entry',): continue
        ENTRIES.append((name.strip(), so.flat(d), title.split(' ', 1)[1], tax.strip()))
TAXONOMIES = [('Identification agencies', 'The Agencies that issue AI Passport IDs.'), ('Protocols', 'The protocols used to input data to an AI System and to extract its output.'),
              ('Traceability – Watermarking', 'The watermarking methods that bind an AI Passport to an AI System.'), ('Traceability – Fingerprinting', 'The Fingerprint methods.'),
              ('Governance – Legislation', 'The legislation under which an AI System was certified, or data were produced or are input.'), ('Governance – Regulations', 'The regulations in the same cases.'),
              ('Governance – Standards', 'The standards, and the standards bodies that issue them, in the same cases.'), ('Formats – Data', 'The formats of the data input and output.'),
              ('Formats – File', 'The file formats of the delivery of the AI System and of its data.'), ('Formats – Stream', 'The stream formats of the data.'),
              ('Identifiers', 'The identification systems for AI models, datasets and other referenced entities (e.g., DOI, URL, hash).'),
              ('KPIs – Application-independent', 'KPIs that do not depend on the application, e.g., Precision, Area Under the Curve.'), ('KPIs – Application-dependent', 'KPIs that depend on the application.'),
              ('Ethical – Environmental', 'The methods that take environmental issues into account.'), ('Ethical – Social', 'The methods that take social issues, including dual use, into account.')]
def tid(n): return 'Taxonomy' + so.cid(n.replace('–', ' '))
classes = [('AI Passport Entry', [], 'An entry of the AI Passport: what it says of the AI System, and the Taxonomy it takes its value from where it is a choice among known entities.', so.CHOICE + ': the entries of the page AI Passport Elements, under one name', {'group': 'own'})]
for sec in dict.fromkeys(e[2] for e in ENTRIES):
    classes.append((sec, ['AIPassportEntry'], f'The entries of the section "{sec}" of the AI Passport.', EL, {'group': 'own', 'cid_': 'Section' + so.cid(sec)}))
for name, d, sec, tax in ENTRIES:
    classes.append((name + ' (entry)', ['Section' + so.cid(sec)], d + (f' Taxonomy: {tax}.' if tax and tax not in ('–', '-') else ''), EL, {'group': 'own', 'cid_': 'Entry' + so.cid(name)}))
for n, d in TAXONOMIES: classes.append((n, ['Taxonomy'], d, TAX, {'group': 'own', 'cid_': tid(n)}))
relations = [('describes', 'describes', 'AIPassport', 'AISystem', 'An AI Passport is a dataset conveying information related to a specific AI System.', WEB + 'definitions/'),
             ('hasEntry', 'has entry', 'AIPassport', 'AIPassportEntry', 'The AI Passport is made of its entries, in the order of the Scope.', EL),
             ('takesValueFrom', 'takes its value from', 'AIPassportEntry', 'Taxonomy', 'An entry given by a choice among known entities refers to a Taxonomy.', EL),
             ('issuedBy', 'is issued by', 'AIPassport', 'Agency', 'An AI Passport ID is provided by an authorised Agency.', EL),
             ('aimDescription', 'is described by', 'AISystem', 'mas:AIMDescription', 'Where the AI System is an AIM, its identifier and Ports are those of the AIM Description of MPAI-MAS V1.1.', EL),
             ('hasQualifier', 'has Qualifier', 'MLModelObject', 'tfa:MLModelQualifier', 'An ML Model Object may have an ML Model Qualifier (MPAI-TFA).', WEB + 'data-types/ml-model-object/')]
C = dict(
    here=HERE, name='aip', prefix='aip', folder='AIP', version='V1.0', web=WEB, label='MPAI-AIP V1.0', short='MPAI-AIP V1.0',
    schemas=os.path.join(ROOT, 'Services', 'schemas', 'AIP', 'V1.0'), schema_web='https://services.mpai.community/schemas/AIP/V1.0/', imports=['mas', 'tfa'],
    scope='the Terms of its Definitions, the entries of the AI Passport section by section, its Taxonomies, its Data Types and their relations.',
    intro='MPAI-AIP V1.0 is a Working Draft (0.1, 2026/11/23): its open points are marked Under discussion and its Taxonomies have no entries yet. The AI Passport describes an AI System; where the AI System is an AIM, '
          'its identifier and Ports are those of the AIM Description of MPAI-MAS V1.1, and the ML Model Qualifier is that of MPAI-TFA V1.5.',
    classes=classes, relations=relations, owned_terms={'AIM Description': 'mas:AIMDescription'},
    term_ids={'AI Passport': 'AIPassport', 'AI System': 'AISystem'},
    dt_matches={'MLModelObject': [('exactMatch', 'paf:MLModelObject')]},
    owned=[('AIM Description', 'mas:AIMDescription', 'The Definitions define it as "the data type of MPAI-MAS V1.1": it is MPAI-MAS\'s.'), ('ML Model Qualifier', 'tfa:MLModelQualifier', 'The Qualifier of an ML Model Object.')],
    findings=[('Working Draft', 'MPAI-AIP V1.0 is a Working Draft: its pages are published and linked from no overview page; the Taxonomies have no entries ("To be defined", one "Draft").'),
              ('ML Model Object', 'The ontology of MPAI-PAF V1.6 named the ML Model Object pointing to MPAI-AIP, which had no ontology: this ontology states they are the same (exactMatch).'),
              ('Type of function', 'The entry "Type of function" refers to a Taxonomy "To be defined" that is not in the page Taxonomies.')],
)
if __name__ == '__main__': so.build(C)
