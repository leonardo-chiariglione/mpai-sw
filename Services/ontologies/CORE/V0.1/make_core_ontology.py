r"""THE CORE ONTOLOGY (2026-12-26): what two or more domain ontologies need, defined once. A draft: not published, not part of a standard.

It has no words of its own: a concept names a sense of Open English WordNet 2024. A concept or a relation is admitted only when at least two domains use it, and this generator refuses one that
fewer use. It also holds the form in which an ontology describes an Action (performer, needs, adds, removes, fails, right).

    python Services/ontologies/CORE/V0.1/make_core_ontology.py
"""
import json, os, sys
import rdflib

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [os.path.join(HERE, '..', '..', '_shared')]
import lexicon as LX

KINDS = ['Place', 'Thing', 'Role', 'Activity', 'Action']

# concept: (kind, sense, the word of the sense that names it here)
CONCEPTS = {
    'Door': ('Thing', '03226423-n', 'door'),
    'Seat': ('Thing', '04168419-n', 'seat'),
    'Visitor': ('Role', '10776861-n', 'visitor'),
    'Inside': ('Place', '08605849-n', 'inside'),
    'Outside': ('Place', '08631168-n', 'outside'),
    'Arriving': ('Activity', '02009962-v', 'arrive'),
    'OpeningADoor': ('Activity', '01348685-v', 'open'),
    'ClosingADoor': ('Activity', '01347791-v', 'close'),
    'Sitting': ('Activity', '01988916-v', 'sit down'),
}

RELATIONS = ['partOf', 'locatedAt', 'doneAt', 'doneBy', 'followedBy', 'usedFor', 'shouldDo', 'shouldNotDo', 'realises']

# the form in which an ontology describes what an Action needs and changes
FORM = ['processAction', 'performer', 'askedBy', 'parameters', 'needs', 'adds', 'removes', 'fails', 'basis', 'right', 'wdl', 'answer', 'also', 'planKind', 'arity']

# the facts two domains declare alike: {name: (number of words, how it is said)}
FACTS = {'at': (2, '{0} is at {1}')}

DOMAINS = [('APT', 'V0.1'), ('AUTO', 'V0.1')]


def senses():
    return {c: (s, w) for c, (_, s, w) in CONCEPTS.items()}


def used():
    """Which domains use each concept and relation of the core, as their links say."""
    by = {c: set() for c in CONCEPTS}
    by.update({r: set() for r in RELATIONS})
    for domain, version in DOMAINS:
        with open(os.path.join(LX.ONTOLOGIES, domain, version, 'links.json'), encoding='utf-8') as f:
            d = json.load(f)
        for c in list(d.get('SameAs', {}).values()) + list(d.get('KindOf', {}).values()) + list(d.get('Relations', {}).values()):
            assert c in by, (domain, 'links to what the core does not have', c)
            by[c].add(domain)
    by['partOf'].update(d for d, _ in DOMAINS)      # every domain says what is part of what
    return by


def write():
    for c, (_, s, w) in CONCEPTS.items():
        LX.check_sense(s, w, c)
    lonely = {k: sorted(v) for k, v in used().items() if len(v) < 2}
    assert not lonely, ('admitted only when two domains need it', lonely)
    out = ['@prefix core: <%s> .' % LX.CORE, '@prefix owl: <http://www.w3.org/2002/07/owl#> .', '@prefix rdfs: <http://www.w3.org/2000/01/rdf-schema#> .', '',
           '<%s> a owl:Ontology ; rdfs:label "Core"@en ; owl:versionInfo "0.1" ;' % LX.CORE[:-1],
           '    rdfs:comment "A draft: not published, not part of a standard. Senses are those of Open English WordNet 2024 (CC BY 4.0, Princeton WordNet and the Open English WordNet team)."@en .', '']
    out += ['core:sense a owl:AnnotationProperty ; rdfs:comment "The sense of a lexicon that names the concept."@en .',
            'core:worldName a owl:AnnotationProperty ; rdfs:comment "A name in one world, to be held by that world\'s data."@en .', '']
    out += ['core:%s a owl:Class .' % k for k in KINDS]
    out += ['core:%s a owl:Class, owl:NamedIndividual ; rdfs:subClassOf core:%s ; core:sense <%s%s> .' % (c, k, LX.SENSE, s) for c, (k, s, _) in CONCEPTS.items()]
    out += [''] + ['core:%s a owl:ObjectProperty .' % r for r in RELATIONS]
    out += [''] + ['core:Fact a owl:Class ; rdfs:comment "A relation of the facts an Action needs, adds and removes."@en .']
    out += ['core:%s a owl:AnnotationProperty .' % p for p in FORM]
    out += ['core:fact_%s a owl:NamedIndividual, core:Fact ; rdfs:label "%s"@en ; core:arity %d .' % (n, said, arity) for n, (arity, said) in FACTS.items()]
    text = '\n'.join(out) + '\n'
    graph = rdflib.Graph().parse(data=text, format='turtle')
    put = lambda name, what: open(os.path.join(HERE, name), 'w', encoding='utf-8', newline='\n').write(what)
    put('core.ttl', text)
    put('core.owl', graph.serialize(format='pretty-xml'))
    print(len(CONCEPTS), 'concepts,', len(RELATIONS), 'relations,', len(graph), 'triples')


if __name__ == '__main__':
    write()
