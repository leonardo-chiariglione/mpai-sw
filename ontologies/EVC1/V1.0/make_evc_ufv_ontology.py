r"""The ontology of EVC-UFV V1.0 (2026-11-30, night request N-55: "build the ontologies of the remaining standards").

EVC-UFV V1.0 is published and is only "V final" in M3320: the ontology and its chapter are made for a decision; no page is added to the published standard.
Built with ontologies\tools\final_ontology.py (with simple_ontology.py) from the pages read into sources\evc-ufv-pages.json on 2026-11-30.

    python ontologies/EVC1/V1.0/make_evc_ufv_ontology.py      -> beside it: evc-ufv.ttl, evc-ufv.owl and evc-ufv-ontology.html (the chapter's content)
"""
import importlib.util, os
HERE = os.path.dirname(os.path.abspath(__file__))
spec = importlib.util.spec_from_file_location('fo', os.path.join(HERE, '..', '..', 'tools', 'final_ontology.py')); fo = importlib.util.module_from_spec(spec); spec.loader.exec_module(fo)
WEB = 'https://mpai.community/standards/mpai-evc/ufv/v1-0/'
CFG = dict(
    here=HERE, name='evc-ufv', prefix='evcufv', folder='EVC1', version='V1.0', web=WEB, rename={'Model Deep Learning': 'Deep Learning Model', 'Model Machine Learning': 'Machine Learning Model', 'Neural Network Residual': 'Residual Neural Network', 'Layer Concatenation': 'Concatenation Layer'}, label='EVC-UFV V1.0',
    def_tables=[0], same=['osd'],
    scope='the Terms of its Definitions.',
    intro='EVC-UFV V1.0 (AI-Enhanced Video Coding - Up-sampling Filter for Video applications) specifies how to design an up-sampling filter based on a neural network, with a design procedure, examples of filters and the reduction of their complexity. Its only element with a definition of its own is the Term.',
)
if __name__ == '__main__': fo.make(CFG)
