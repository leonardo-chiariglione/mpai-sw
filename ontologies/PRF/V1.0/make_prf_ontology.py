r"""The ontology of MPAI-PRF V1.0 (2026-11-30, night request N-55: "build the ontologies of the remaining standards").

MPAI-PRF V1.0 is published and is only "V final" in M3320: the ontology and its chapter are made for a decision; no page is added to the published standard.
Built with ontologies\tools\final_ontology.py (with simple_ontology.py) from the pages read into sources\prf-pages.json on 2026-11-30.

    python ontologies/PRF/V1.0/make_prf_ontology.py      -> beside it: prf.ttl, prf.owl and prf-ontology.html (the chapter's content)
"""
import importlib.util, os
HERE = os.path.dirname(os.path.abspath(__file__))
spec = importlib.util.spec_from_file_location('fo', os.path.join(HERE, '..', '..', 'tools', 'final_ontology.py')); fo = importlib.util.module_from_spec(spec); spec.loader.exec_module(fo)
WEB = 'https://mpai.community/standards/mpai-prf/v1-0/'
CFG = dict(
    here=HERE, name='prf', prefix='prf', folder='PRF', version='V1.0', web=WEB, label='MPAI-PRF V1.0',
    def_tables=[0], same=['aif', 'osd', 'paf', 'mmc'],
    scope='the Terms of its Definitions.',
    intro='MPAI-PRF V1.0 (AI Module Profiles) specifies how to signal the Profile of an AIM - the set of its Attributes and Sub-Attributes - and the Profiles of the AIMs that need one. The terms of general MPAI use of the Definitions are those of MPAI-AIF.',
)
if __name__ == '__main__': fo.make(CFG)
