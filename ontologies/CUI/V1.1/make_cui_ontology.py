r"""The ontology of MPAI-CUI V1.1 (2026-11-30, night request N-55: "build the ontologies of the remaining standards").

MPAI-CUI V1.1 is published and is only "V final" in M3320: the ontology and its chapter are made for a decision; no page is added to the published standard.
Built with ontologies\tools\final_ontology.py (with simple_ontology.py) from the pages read into sources\cui-pages.json on 2026-11-30.

    python ontologies/CUI/V1.1/make_cui_ontology.py      -> beside it: cui.ttl, cui.owl and cui-ontology.html (the chapter's content)
"""
import importlib.util, os
HERE = os.path.dirname(os.path.abspath(__file__))
spec = importlib.util.spec_from_file_location('fo', os.path.join(HERE, '..', '..', 'tools', 'final_ontology.py')); fo = importlib.util.module_from_spec(spec); spec.loader.exec_module(fo)
WEB = 'https://mpai.community/standards/mpai-cui/v1-1/'
CFG = dict(
    here=HERE, name='cui', prefix='cui', folder='CUI', version='V1.1', web=WEB, label='MPAI-CUI V1.1',
    def_tables=[0], same=['cui', 'mmc'],
    scope='the Terms of its Definitions, the AI Workflow Company Performance Prediction and its AIMs.',
    intro='MPAI-CUI V1.1 (Compression and Understanding of Industrial Data) predicts the performance of a company - its Default Probability, its Business Discontinuity Probability and its Organisational Model Index - from its Financial Statements, its Governance and its Risk Assessment, with the AI Workflow Company Performance Prediction (CUI-CPP). The terms of general MPAI use of the Definitions are those of MPAI-AIF.',
    classes=[('Company Performance Prediction', ['aif:CompositeAIM'], 'The AI Workflow of MPAI-CUI V1.1 that predicts the performance of a company from its financial and governance data and its risk assessment; an AI Workflow is a Composite AIM in MPAI-AIF V3.0.', WEB + 'ai-workflows/company-performance-prediction/', {'group': 'aim', 'notation': 'CUI-CPP'})],
)
if __name__ == '__main__': fo.make(CFG)
