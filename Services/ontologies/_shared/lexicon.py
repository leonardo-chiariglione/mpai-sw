r"""WORDS COME FROM A LEXICON, NOT FROM AN ONTOLOGY (2026-12-26). Shared by the generators of the ontologies. Draft: not published, not part of a standard.

A domain has a links.json beside its generator:
  Senses     term -> {"Sense": a synset of Open English WordNet 2024 (left out when the term is a core concept, which carries it), "Lemma": the member of the synset the domain says, "Lead": the article}
  SameAs     term -> the core concept it is
  KindOf     term -> the core concept it specialises
  Relations  relation of the domain -> the core relation it is
  WorldNames terms that are names in one world: they are here until that world's data holds them
  Keep       term -> words that say more than the lexicon does (a gloss that tells the term apart)

The words of a linked term are its Lead and its Lemma. When the lexicon is on this computer (Access/CAV/Ontology/sources/oewn-2024, not in git) every sense and lemma is checked against it.
Open English WordNet 2024: CC BY 4.0, Princeton WordNet and the Open English WordNet team.
"""
import json, os, sys

HERE = os.path.dirname(os.path.abspath(__file__))
ONTOLOGIES = os.path.dirname(HERE)
CORE = 'https://ontologies.mpai.community/CORE/V0.1/core#'
SENSE = 'https://en-word.net/id/oewn-'
_WN = os.path.join(ONTOLOGIES, '..', '..', 'Access', 'CAV', 'Ontology')
_index = False


def index():
    global _index
    if _index is False:
        source = os.path.join(_WN, 'sources', 'oewn-2024', 'english-wordnet-2024.xml.gz')
        if os.path.exists(source):
            sys.path.append(os.path.join(_WN, 'tools'))
            import wn_lookup
            _index = wn_lookup.load(source)
        else:
            _index = None
            print('the lexicon is not on this computer: senses are not checked')
    return _index


def check_sense(sense, lemma, where):
    wn = index()
    if wn is None:
        return
    key = 'oewn-' + sense
    assert key in wn['defs'], (where, 'no such sense in the lexicon', sense)
    assert lemma in wn['members'][key], (where, 'the sense %s has no word "%s": %s' % (sense, lemma, wn['members'][key]))


class Links:
    def __init__(self, path, core):
        """path: the links.json of a domain. core: {concept: (sense, lemma)} of the core ontology."""
        with open(path, encoding='utf-8') as f:
            d = json.load(f)
        self.senses, self.same, self.kind_of = d.get('Senses', {}), d.get('SameAs', {}), d.get('KindOf', {})
        self.relations, self.world, self.keep = d.get('Relations', {}), set(d.get('WorldNames', [])), d.get('Keep', {})
        self.core = core
        for t, s in self.senses.items():
            sense = s.get('Sense') or core[self.same[t]][0]
            check_sense(sense, s['Lemma'], t)

    def words(self, term, written=None):
        """The words of a term: what the generator writes, else what the lexicon gives."""
        if term in self.keep:
            return self.keep[term]
        if term in self.senses:
            assert written is None, (term, 'has a sense: its words are not to be written in the ontology')
            s = self.senses[term]
            return (s.get('Lead', '') + ' ' + s['Lemma']).strip()
        assert written is not None, (term, 'has neither words nor a sense')
        return written

    def check_terms(self, ids, relations):
        for part in (self.senses, self.same, self.kind_of, self.keep, self.world):
            unknown = [t for t in part if t not in ids]
            assert not unknown, ('links for terms the ontology does not have', unknown)
        assert all(r in relations for r in self.relations), ('links for relations the ontology does not have', self.relations)

    def turtle(self, term, label):
        """What a term says beside its parents: the core concept, its sense, or (only when the lexicon has none) its words."""
        out = ''
        if term in self.same:
            out += ' ; owl:equivalentClass core:%s' % self.same[term]
        elif term in self.senses:
            out += ' ; core:sense <%s%s>' % (SENSE, self.senses[term]['Sense'])
        else:
            out += ' ; rdfs:label %s' % label
        if term in self.world:
            out += ' ; core:worldName true'
        return out

    def parents(self, term):
        return ', core:%s' % self.kind_of[term] if term in self.kind_of else ''

    def relation_turtle(self, prefix):
        return ['%s:%s owl:equivalentProperty core:%s .' % (prefix, r, c) for r, c in self.relations.items()]

    def header(self, base):
        return ['@prefix core: <%s> .' % CORE], '<%s> owl:imports <%s> .' % (base[:-1], CORE[:-1])
