r"""The ontology of MPAI-NNW V1.0 (2026-11-30, night request N-55: "build the ontologies of the remaining standards").

MPAI-NNW V1.0 is published and is only "V final" in M3320: the ontology and its chapter are made for a decision; no page is added to the published standard.
Built with ontologies\tools\final_ontology.py (with simple_ontology.py) from the pages read into sources\nnw-pages.json on 2026-11-30.

    python ontologies/NNW/V1.0/make_nnw_ontology.py      -> beside it: nnw.ttl, nnw.owl and nnw-ontology.html (the chapter's content)
"""
import importlib.util, os
HERE = os.path.dirname(os.path.abspath(__file__))
spec = importlib.util.spec_from_file_location('fo', os.path.join(HERE, '..', '..', 'tools', 'final_ontology.py')); fo = importlib.util.module_from_spec(spec); spec.loader.exec_module(fo)
WEB = 'https://mpai.community/standards/mpai-nnw/'
CFG = dict(
    here=HERE, name='nnw', prefix='nnw', folder='NNW', version='V1.0', web=WEB, label='MPAI-NNW V1.0',
    def_slug='mpai-nnw-definitions', def_url=WEB + 'mpai-nnw-definitions/', def_tables=[0],
    scope='the Terms of its Definitions.',
    intro='MPAI-NNW V1.0 (Neural Network Watermarking) specifies how to evaluate the imperceptibility, the robustness and the computational cost of a technology that injects a watermark in a neural network. The terms of general MPAI use of the Definitions are those of MPAI-AIF.',
)
if __name__ == '__main__': fo.make(CFG)
