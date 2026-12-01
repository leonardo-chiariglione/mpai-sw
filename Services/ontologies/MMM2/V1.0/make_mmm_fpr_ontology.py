r"""The ontology of MMM-FPR V1.0 (2026-11-30, night request N-55: "build the ontologies of the remaining standards").

MMM-FPR V1.0 is published and is only "V final" in M3320: the ontology and its chapter are made for a decision; no page is added to the published standard.
Built with ontologies\tools\final_ontology.py (with simple_ontology.py) from the pages read into sources\mmm-fpr-pages.json on 2026-11-30.

    python ontologies/MMM2/V1.0/make_mmm_fpr_ontology.py      -> beside it: mmm-fpr.ttl, mmm-fpr.owl and mmm-fpr-ontology.html (the chapter's content)
"""
import importlib.util, os
HERE = os.path.dirname(os.path.abspath(__file__))
spec = importlib.util.spec_from_file_location('fo', os.path.join(HERE, '..', '..', 'tools', 'final_ontology.py')); fo = importlib.util.module_from_spec(spec); spec.loader.exec_module(fo)
WEB = 'https://mpai.community/standards/mpai-mmm/fpr/v1-0/'
CFG = dict(
    here=HERE, name='mmm-fpr', prefix='mmmfpr', folder='MMM2', version='V1.0', web=WEB, rename={'Profile Technology': 'Technology Profile', 'Autonomous Organisation Decentralised': 'Decentralised Autonomous Organisation'}, label='MMM-FPR V1.0',
    def_tables=[0, 1, 2], table_parents={2: 'Action'}, same=['mmm'],
    scope='the Terms of its Definitions: the general terms, the terms of the data and the Actions.',
    intro='MMM-FPR V1.0 (MPAI Metaverse Model - Functionality Profiles) is a Technical Report on the Functionality Profiles of a metaverse: its Processes, Actions, Items and Data Types. Its Definitions have three tables: the general terms, the terms of the data and the Actions; a term of the third table is an Action. The terms of MMM-TEC V3.0, its continuation, are given as close.',
)
if __name__ == '__main__': fo.make(CFG)
