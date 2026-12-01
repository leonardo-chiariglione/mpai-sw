r"""The ontology of MPAI-WMG V1.0 (2026-11-30, night request N-55: "build the ontologies of the remaining standards").

MPAI-WMG V1.0 is published and is only "V final" in M3320: the ontology and its chapter are made for a decision; no page is added to the published standard.
Built with ontologies\tools\final_ontology.py (with simple_ontology.py) from the pages read into sources\wmg-pages.json on 2026-11-30.

    python ontologies/WMG/V1.0/make_wmg_ontology.py      -> beside it: wmg.ttl, wmg.owl and wmg-ontology.html (the chapter's content)
"""
import importlib.util, os
HERE = os.path.dirname(os.path.abspath(__file__))
spec = importlib.util.spec_from_file_location('fo', os.path.join(HERE, '..', '..', 'tools', 'final_ontology.py')); fo = importlib.util.module_from_spec(spec); spec.loader.exec_module(fo)
WEB = 'https://mpai.community/standards/mpai-wmg/v1-0/'
CFG = dict(
    here=HERE, name='wmg', prefix='wmg', folder='WMG', version='V1.0', web=WEB, label='MPAI-WMG V1.0',
    def_tables=[0], same=['aif', 'osd', 'paf', 'mmc'],
    scope='the Terms of its Definitions.',
    intro='MPAI-WMG V1.0 (MPAI White Paper on Perceptible and Agentive AI) describes how the MPAI standards (PAF, OSD, MMC, HMC, CAE-USC, CAV-TEC, AIH-HSP) contribute to perceptible and agentive AI.',
)
if __name__ == '__main__': fo.make(CFG)
