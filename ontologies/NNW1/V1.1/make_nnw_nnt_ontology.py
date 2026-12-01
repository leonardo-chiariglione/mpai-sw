r"""The ontology of NNW-NNT V1.1 (2026-11-30, night request N-55: "build the ontologies of the remaining standards").

NNW-NNT V1.1 is published and is only "V final" in M3320: the ontology and its chapter are made for a decision; no page is added to the published standard.
Built with ontologies\tools\final_ontology.py (with simple_ontology.py) from the pages read into sources\nnw-nnt-pages.json on 2026-11-30.

    python ontologies/NNW1/V1.1/make_nnw_nnt_ontology.py      -> beside it: nnw-nnt.ttl, nnw-nnt.owl and nnw-nnt-ontology.html (the chapter's content)
"""
import importlib.util, os
HERE = os.path.dirname(os.path.abspath(__file__))
spec = importlib.util.spec_from_file_location('fo', os.path.join(HERE, '..', '..', 'tools', 'final_ontology.py')); fo = importlib.util.module_from_spec(spec); spec.loader.exec_module(fo)
WEB = 'https://mpai.community/standards/mpai-nnw/nnt/v1-1/'
CFG = dict(
    here=HERE, name='nnw-nnt', prefix='nnwnnt', folder='NNW1', version='V1.1', web=WEB, label='NNW-NNT V1.1',
    def_tables=[0],
    scope='the Terms of its Definitions, its AI Workflows and their AIMs.',
    intro='NNW-NNT V1.1 (Neural Network Watermarking - Traceability) specifies how to evaluate a neural network watermarking technology - imperceptibility with and without training, robustness with and without inference - with four AI Workflows (Composite AIMs in MPAI-AIF V3.0) and their AIMs.',
    classes=[(n, ['aif:CompositeAIM'], f'The AI Workflow {n} of NNW-NNT V1.1, a Composite AIM in MPAI-AIF V3.0.', WEB + 'ai-workflows/' + s + '/', {'group': 'aim'}) for n, s in
             [('No Training Imperceptibility', 'no-training-imperceptibility'), ('With Training Imperceptibility', 'with-training-imperceptibility'), ('No Inference Robustness', 'no-inference-robustness'), ('With Inference Robustness', 'with-inference-robustness')]],
)
if __name__ == '__main__': fo.make(CFG)
