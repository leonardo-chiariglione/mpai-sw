r"""The ontology of CAV-ARC V1.0 (2026-11-30, night request N-55: "build the ontologies of the remaining standards").

CAV-ARC V1.0 (Connected Autonomous Vehicle - Architecture) is published and is only "V final" in M3320: this ontology and its chapter are made for a decision;
no page is added to the published standard. Its terms are those of the Definitions (Table 1, the terms of CAV-ARC; the terms of general MPAI use of Table 2 are
those of MPAI-AIF), the four Subsystems of the Reference Model and the AIMs of each Subsystem page (their "AIM | Function" tables). A term defined as "A Data Type ..."
is a Data Type of CAV-ARC. Where the current ontology of CAV-TEC V2.0, MPAI-OSD V1.5, MPAI-PAF V1.6 or MPAI-MMC V2.5 has a class with the same name, it is given
as close (skos:relatedMatch): CAV-TEC is the continuation of CAV-ARC. Built with ontologies\tools\simple_ontology.py from the pages read into
sources\cav-arc-pages.json on 2026-11-30.

    python ontologies/CAV1/V1.0/make_cav_arc_ontology.py      -> beside it: cav-arc.ttl, cav-arc.owl and cav-arc-ontology.html (the chapter's content)
"""
import importlib.util, os, re
HERE = os.path.dirname(os.path.abspath(__file__))
spec = importlib.util.spec_from_file_location('so', os.path.join(HERE, '..', '..', 'tools', 'simple_ontology.py')); so = importlib.util.module_from_spec(spec); spec.loader.exec_module(so)
WEB = 'https://mpai.community/standards/mpai-cav/arc/v1-0/'
RM = WEB + 'reference-model/'
PAGES = so.load_pages(HERE, 'cav-arc')
SAME = so.same_name(['cav', 'osd', 'paf', 'mmc'])
DTERMS = so.definitions_html(PAGES['definitions'])

SUBS = [('Human-CAV Interaction', 'HCI', 'human-cav-interaction'), ('Environment Sensing Subsystem', 'ESS', 'environment-sensing-subsystem'),
        ('Autonomous Motion Subsystem', 'AMS', 'autonomous-motion-subsystem'), ('Motion Actuation Subsystem', 'MAS', 'motion-actuation-subsystem')]
classes = []
for n, a, slug in SUBS:
    t = so.flat(PAGES[slug]['text']); k = t.rfind('1 Functions of'); body = t[k:].split(' 2 Reference Architecture')[0].split(':', 1)[-1].strip()
    classes.append((n, ['Subsystem'], f'One of the four Subsystems of the CAV Reference Model ({a}). It: ' + body[:700], WEB + slug + '/', {'group': 'own', 'notation': a}))
AIMS = {}
for n, a, slug in SUBS:
    for r in so.aim_rows(PAGES[slug]):
        AIMS.setdefault(r[0], []).append((a, r[1], WEB + slug + '/'))
for name, uses in sorted(AIMS.items()):
    dfn = ' '.join(f'In the {a}: {f}' for a, f, _ in uses)
    classes.append((name + ('' if name not in DTERMS else ' AIM'), ['aif:AIM'], dfn, uses[0][2], {'group': 'aim'}))

def rule(term, d):
    parents = ['DataType'] if d.startswith('A Data Type') else []
    if term in ('Connected Autonomous Vehicle',): parents = []
    return parents, SAME(term)

C = dict(
    here=HERE, name='cav-arc', prefix='cavarc', folder='CAV1', version='V1.0', web=WEB, label='CAV-ARC V1.0', short='CAV-ARC V1.0', schemas=None, schema_web='', imports=['aif'],
    def_parser='html', def_table=0, term_rule=rule, skip_terms=('CAV',),
    scope='the Terms of its Definitions, the Subsystems of its Reference Model and the AIMs of its Subsystems, with their Functions.',
    intro='A Connected Autonomous Vehicle (CAV) is composed of four Subsystems - Human-CAV Interaction, Environment Sensing, Autonomous Motion and Motion Actuation - each made of AIMs '
          '(Reference Model). A term the Definitions define as "A Data Type ..." is a Data Type of CAV-ARC. Where the current ontology of CAV-TEC V2.0, MPAI-OSD V1.5, MPAI-PAF V1.6 or MPAI-MMC V2.5 '
          'has a class with the same name, the column Close to gives it.',
    classes=classes,
    relations=[
        ('subsystemOf', 'is a Subsystem of', 'Subsystem', 'ConnectedAutonomousVehicle', '"The MPAI-CAV Reference Model is composed of four Subsystems" (Reference Model).', RM),
        ('aimOf', 'is an AIM of', 'aif:AIM', 'Subsystem', 'Each Subsystem is made of the AIMs its page lists in the table of the Functions of its AI Modules.', so.CHOICE + ': the tables "AIM | Function" of the Subsystem pages'),
    ],
    findings=[('Status', 'CAV-ARC V1.0 is published and only "V final" in M3320: this ontology is not added to the published standard; CAV-TEC V2.0 has its own ontology.'),
              ('General terms', 'Table 2 of the Definitions repeats terms of general MPAI use (AIF, AIM, AIW, Controller ...), with the words of an earlier MPAI-AIF: they are the elements of the MPAI-AIF ontology and are not repeated here.')],
)
if __name__ == '__main__': so.build(C)
