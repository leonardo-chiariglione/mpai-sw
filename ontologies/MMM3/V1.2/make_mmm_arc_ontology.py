r"""The ontology of MMM-ARC V1.2 (2026-11-30, night request N-55: "build the ontologies of the remaining standards").

MMM-ARC V1.2 is published and is only "V final" in M3320: the ontology and its chapter are made for a decision; no page is added to the published standard.
Built with ontologies\tools\final_ontology.py (with simple_ontology.py) from the pages read into sources\mmm-arc-pages.json on 2026-11-30.

    python ontologies/MMM3/V1.2/make_mmm_arc_ontology.py      -> beside it: mmm-arc.ttl, mmm-arc.owl and mmm-arc-ontology.html (the chapter's content)
"""
import importlib.util, os
HERE = os.path.dirname(os.path.abspath(__file__))
spec = importlib.util.spec_from_file_location('fo', os.path.join(HERE, '..', '..', 'tools', 'final_ontology.py')); fo = importlib.util.module_from_spec(spec); spec.loader.exec_module(fo)
WEB = 'https://mpai.community/standards/mpai-mmm/arc/v1-2/'
CFG = dict(
    here=HERE, name='mmm-arc', prefix='mmmarc', folder='MMM3', version='V1.2', web=WEB, rename={'Profile Technology': 'Technology Profile', 'Autonomous Organisation Decentralised': 'Decentralised Autonomous Organisation'}, label='MMM-ARC V1.2',
    def_tables=[0], same=['mmm'],
    group_parents={'Action': 'Action', 'Item': 'Item', 'Process': 'Process'},
    lead_parents={'An Item': 'Item', 'A Process': 'Process', 'The Action': 'Action'},
    scope='the Terms of its Definitions: its Actions, Items and Processes and the other terms.',
    intro='MMM-ARC V1.2 (MPAI Metaverse Model - Architecture) specifies the Processes, Actions and Items of a metaverse and a scripting language. A term defined under Action, Item or Process in the Definitions, or whose definition begins "The Action", "An Item" or "A Process", is of that kind. The terms of MMM-TEC V3.0, its continuation, are given as close.',
)
if __name__ == '__main__': fo.make(CFG)
