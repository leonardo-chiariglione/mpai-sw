r"""The ontology of SPG-MDL V1.0 (2026-11-30, night request N-55: "build the ontologies of the remaining standards").

SPG-MDL V1.0 is published and is only "V final" in M3320: the ontology and its chapter are made for a decision; no page is added to the published standard.
Built with ontologies\tools\final_ontology.py (with simple_ontology.py) from the pages read into sources\spg-mdl-pages.json on 2026-11-30.

    python ontologies/SPG1/V1.0/make_spg_mdl_ontology.py      -> beside it: spg-mdl.ttl, spg-mdl.owl and spg-mdl-ontology.html (the chapter's content)
"""
import importlib.util, os
HERE = os.path.dirname(os.path.abspath(__file__))
spec = importlib.util.spec_from_file_location('fo', os.path.join(HERE, '..', '..', 'tools', 'final_ontology.py')); fo = importlib.util.module_from_spec(spec); spec.loader.exec_module(fo)
WEB = 'https://mpai.community/standards/mpai-spg/mdl/v1-0/'
CFG = dict(
    here=HERE, name='spg-mdl', prefix='spgmdl', folder='SPG1', version='V1.0', web=WEB, rename={'Engine Behaviour': 'Behaviour Engine', 'Engine Game State': 'Game State Engine', 'Engine Physics': 'Physics Engine', 'Engine Rules': 'Rules Engine', 'Gaming Authoritative multiplayer': 'Authoritative multiplayer Gaming', 'Gaming Multiplayer': 'Multiplayer Gaming', 'Gaming Predictive Multiplayer': 'Predictive Multiplayer Gaming'}, label='SPG-MDL V1.0', def_tables=[0], def_col=2, same=['osd', 'mmc'],
    scope='the Terms of its Definitions, its AI Workflow and its AIMs.',
    intro='SPG-MDL V1.0 (Server-based Predictive Multiplayer Gaming - Mitigation of Data Loss Effects) specifies how a game server predicts the game state of the clients whose data are lost or late, with an AI Workflow (a Composite AIM in MPAI-AIF V3.0) and its AIMs.',
    classes=[('Mitigation of Data Loss Effects', ['aif:CompositeAIM'], 'The AI Workflow of SPG-MDL V1.0 that mitigates the effects of the loss of the data sent by the game clients; an AI Workflow is a Composite AIM in MPAI-AIF V3.0.', WEB + 'ai-workflows/', {'group': 'aim', 'notation': 'SPG-MDL'})],
)
if __name__ == '__main__': fo.make(CFG)
