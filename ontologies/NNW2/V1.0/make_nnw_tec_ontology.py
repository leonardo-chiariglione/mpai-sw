r"""The ontology of NNW-TEC V1.0 (2026-11-30, night request N-55: "build the ontologies of the remaining standards").

NNW-TEC V1.0 is published and is only "V final" in M3320: the ontology and its chapter are made for a decision; no page is added to the published standard.
Built with ontologies\tools\final_ontology.py (with simple_ontology.py) from the pages read into sources\nnw-tec-pages.json on 2026-11-30.

    python ontologies/NNW2/V1.0/make_nnw_tec_ontology.py      -> beside it: nnw-tec.ttl, nnw-tec.owl and nnw-tec-ontology.html (the chapter's content)
"""
import importlib.util, os
HERE = os.path.dirname(os.path.abspath(__file__))
spec = importlib.util.spec_from_file_location('fo', os.path.join(HERE, '..', '..', 'tools', 'final_ontology.py')); fo = importlib.util.module_from_spec(spec); spec.loader.exec_module(fo)
WEB = 'https://mpai.community/standards/mpai-nnw/tec/v1-0/'
CFG = dict(
    here=HERE, name='nnw-tec', prefix='nnwtec', folder='NNW2', version='V1.0', web=WEB, label='NNW-TEC V1.0',
    def_tables=[0],
    scope='the Terms of its Definitions.',
    intro='NNW-TEC V1.0 (Neural Network Watermarking - Technologies) specifies watermarking technologies for neural networks and their evaluations.',
)
if __name__ == '__main__': fo.make(CFG)
