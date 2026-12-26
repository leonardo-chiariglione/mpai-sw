r"""A small ontology of a visit to an apartment (night request N-82, 2026-12-08; M3349 "Teaching A-Users through dialogue", Phase 1). A draft for the trial: not published, not part of a standard.

One list gives the three files, so that they say the same thing: apartment.ttl (Turtle), apartment.owl (RDF/XML) and apartment.vocabulary.json, which the software of MMM Life reads to
translate a correction into statements, to check them (known terms, known relations, the right kind of term at each end) and to say them back. It describes an apartment in general; the
particular apartment comes from the world.

A statement is (term, relation, term). The terms are classes that are also used as individuals (OWL 2 punning).

    python Services/ontologies/APT/V0.1/make_apartment_ontology.py
"""
import json, os, sys
import rdflib

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [HERE, os.path.join(HERE, '..', '..', '_shared'), os.path.join(HERE, '..', '..', 'MMM4', 'V3.0')]
import action_knowledge as AK
import apartment_actions as AA
import mmm_actions as MMA   # the Actions every domain shares, of the MMM ontology: read from where they are written, not copied
import importlib.util
# The Actions of other ontologies that Planning may put in a plan beside the door's (_Planned): read from where they are written, not copied
_spec = importlib.util.spec_from_file_location('meeting_actions', os.path.join(HERE, '..', '..', 'MTG', 'V0.1', 'meeting_actions.py'))
MA = importlib.util.module_from_spec(_spec); _spec.loader.exec_module(MA)
PLANNED = [a for a in MA.ACTIONS if a.get('_Planned') and a['Name'] not in {x['Name'] for x in AA.ACTIONS}]
BASE = 'https://ontologies.mpai.community/APT/V0.1/apartment#'

# ---- the kinds of terms and the terms: (id, parent, the words for it)
KINDS = ['Place', 'Thing', 'Role', 'Activity', 'Action']
TERMS = [
    ('Outside', 'Place', 'outside the apartment'), ('Inside', 'Place', 'inside the apartment'),
    ('Doorstep', 'Outside', 'on the doorstep, outside the front door'), ('EntranceHall', 'Inside', None),
    ('LivingRoom', 'Inside', None), ('Kitchen', 'Inside', None), ('Bedroom', 'Inside', None), ('Bathroom', 'Inside', None),
    ('FrontDoor', 'Thing', None), ('InnerDoor', 'Thing', 'an inner door'), ('Doorbell', 'Thing', None), ('Sofa', 'Thing', None),
    ('Chair', 'Thing', None), ('Seat', 'Thing', 'a seat, where one person sits: a chair or the sofa'), ('Table', 'Thing', None),
    ('Resident', 'Role', None), ('Guest', 'Role', None), ('Visitor', 'Role', None),
    ('Visit', 'Activity', 'a visit'), ('Arriving', 'Activity', 'arriving'), ('Ringing', 'Activity', 'ringing the bell'), ('Knocking', 'Activity', 'knocking'),
    ('GoingToTheDoor', 'Activity', 'going to the door'), ('OpeningTheDoor', 'Activity', 'opening the front door'), ('Greeting', 'Activity', 'greeting'),
    ('InvitingIn', 'Activity', 'inviting in'), ('ComingIn', 'Activity', 'coming in'), ('ClosingTheDoor', 'Activity', 'closing the front door'),
    ('OfferingASeat', 'Activity', 'offering a seat'), ('Sitting', 'Activity', 'sitting down'), ('TakingLeave', 'Activity', 'taking leave'),
] + AK.terms(AA.ACTIONS)

# ---- words from the lexicon, shared concepts from the core (links.json)
import lexicon as LX
sys.path.append(os.path.join(HERE, '..', '..', 'CORE', 'V0.1'))
import make_core_ontology as CORE
L = LX.Links(os.path.join(HERE, 'links.json'), CORE.senses())
TERMS = [(i, p, L.words(i, w)) for i, p, w in TERMS]

# ---- the relations: (id, kind of the subject, kind of the object, how a statement is said)
RELATIONS = [
    ('isAt', 'Thing', 'Place', '{s} is {o}'),
    ('isNotAt', 'Thing', 'Place', '{s} is not to be found {o}'),
    ('heardAt', 'Thing', 'Place', '{s} is heard {o}'),
    ('usedFor', 'Thing', 'Activity', '{s} is used for {o}'),
    ('doneFrom', 'Activity', 'Place', '{s} is done {o}'),
    ('doneBy', 'Activity', 'Role', '{s} is done by {o}'),
    ('followedBy', 'Activity', 'Activity', 'after {s} comes {o}'),
    ('waitsAt', 'Role', 'Place', '{s} waits {o}'),
    ('doesNotEnter', 'Role', 'Place', '{s} does not go {o} uninvited'),
    ('shouldDo', 'Role', 'Activity', '{s} should see to {o}'),
    ('shouldNotDo', 'Role', 'Activity', '{s} should refrain from {o}'),
    ('realises', 'Action', 'Activity', '{s} carries out {o}'),
]

# ---- what is known of an apartment in general
STATEMENTS = [
    ('Doorstep', 'partOf', 'Outside'), ('EntranceHall', 'partOf', 'Inside'), ('LivingRoom', 'partOf', 'Inside'), ('Kitchen', 'partOf', 'Inside'),
    ('Bedroom', 'partOf', 'Inside'), ('Bathroom', 'partOf', 'Inside'),
    ('FrontDoor', 'isAt', 'EntranceHall'), ('FrontDoor', 'isAt', 'Doorstep'), ('InnerDoor', 'isAt', 'Inside'),
    ('Doorbell', 'isAt', 'Doorstep'), ('Doorbell', 'isNotAt', 'Inside'), ('Doorbell', 'heardAt', 'Inside'), ('Doorbell', 'usedFor', 'Ringing'),
    ('Sofa', 'isAt', 'LivingRoom'), ('Sofa', 'usedFor', 'Sitting'), ('Seat', 'usedFor', 'Sitting'), ('Chair', 'usedFor', 'Sitting'), ('Table', 'isAt', 'LivingRoom'),
    ('Ringing', 'doneFrom', 'Doorstep'), ('Knocking', 'doneFrom', 'Doorstep'), ('Ringing', 'doneBy', 'Visitor'), ('Knocking', 'doneBy', 'Visitor'),
    ('GoingToTheDoor', 'doneBy', 'Resident'), ('OpeningTheDoor', 'doneBy', 'Resident'), ('OpeningTheDoor', 'doneFrom', 'EntranceHall'),
    ('InvitingIn', 'doneBy', 'Resident'), ('ClosingTheDoor', 'doneBy', 'Resident'), ('OfferingASeat', 'doneBy', 'Resident'), ('ComingIn', 'doneBy', 'Guest'),
    ('Arriving', 'followedBy', 'Ringing'), ('Ringing', 'followedBy', 'GoingToTheDoor'), ('GoingToTheDoor', 'followedBy', 'OpeningTheDoor'),
    ('OpeningTheDoor', 'followedBy', 'Greeting'), ('Greeting', 'followedBy', 'InvitingIn'), ('InvitingIn', 'followedBy', 'ComingIn'),
    ('ComingIn', 'followedBy', 'ClosingTheDoor'), ('ClosingTheDoor', 'followedBy', 'OfferingASeat'),
    ('Visitor', 'waitsAt', 'Doorstep'), ('Visitor', 'doesNotEnter', 'Inside'), ('Visitor', 'shouldDo', 'Ringing'),
    ('Resident', 'shouldDo', 'Greeting'), ('Resident', 'shouldDo', 'ClosingTheDoor'), ('Guest', 'shouldDo', 'TakingLeave'),
]

STATEMENTS += [(a['_Id'], 'realises', a['_Realises']) for a in AA.ACTIONS if '_Realises' in a]


def write():
    q = lambda s: '"' + s.replace('\\', '\\\\').replace('"', '\\"') + '"@en'
    words = {i: w for i, _, w in TERMS}
    out = ['@prefix apt: <%s> .' % BASE, '@prefix owl: <http://www.w3.org/2002/07/owl#> .', '@prefix rdfs: <http://www.w3.org/2000/01/rdf-schema#> .',
           '@prefix dcterms: <http://purl.org/dc/terms/> .', *L.header(BASE)[0], '',
           '<%s> a owl:Ontology ; rdfs:label "A visit to an apartment"@en ; owl:versionInfo "0.1" ;' % BASE[:-1],
           '    rdfs:comment "A draft for the trial of M3349, Phase 1: not published, not part of a standard."@en .', L.header(BASE)[1], '']
    out += ['apt:%s a owl:Class ; owl:equivalentClass core:%s .' % (k, k) for k in KINDS]
    out += ['apt:%s a owl:Class, owl:NamedIndividual ; rdfs:subClassOf apt:%s%s%s .' % (i, p, L.parents(i), L.turtle(i, q(w))) for i, p, w in TERMS]
    out += ['', 'apt:partOf a owl:ObjectProperty ; owl:equivalentProperty core:partOf .']
    out += ['apt:%s a owl:ObjectProperty ; rdfs:domain apt:%s ; rdfs:range apt:%s ; rdfs:label %s .' % (r, d, g, q(t.format(s='X', o='Y'))) for r, d, g, t in RELATIONS]
    out += L.relation_turtle('apt')
    out += [''] + ['apt:%s apt:%s apt:%s .' % s for s in STATEMENTS]
    out += AK.turtle('apt', BASE, AA.ACTIONS, AA.FACTS, AA.PLAN_KIND, q, form='core', shared=CORE.FACTS)
    text = '\n'.join(out) + '\n'

    L.check_terms({i for i, _, _ in TERMS}, {r for r, _, _, _ in RELATIONS})
    parents = {i: p for i, p, _ in TERMS}
    def kind(i):
        while i not in KINDS: i = parents[i]
        return i
    known = {r: (d, g) for r, d, g, _ in RELATIONS}
    for s, r, o in STATEMENTS:
        assert s in parents and o in parents, (s, r, o)
        if r != 'partOf': assert (kind(s), kind(o)) == known[r], (s, r, o)

    assert not {a['Name'] for a in AA.ACTIONS} & {a['Name'] for a in MMA.ACTIONS}, 'an Action of every domain is in the MMM ontology, not here'
    AK.check(AA.ACTIONS, AA.FACTS, [i for i in parents if kind(i) == 'Activity'])
    graph = rdflib.Graph().parse(data=text, format='turtle')
    put = lambda name, what: open(os.path.join(HERE, name), 'w', encoding='utf-8', newline='\n').write(what)
    put('apartment.ttl', text)
    put('apartment.owl', graph.serialize(format='pretty-xml'))
    put('apartment.vocabulary.json', json.dumps({
        'Ontology': BASE,
        'Terms': [{'Id': i, 'Kind': kind(i), 'Words': w} for i, _, w in TERMS],
        'Relations': [{'Id': r, 'Subject': d, 'Object': g, 'Said': t} for r, d, g, t in RELATIONS],
        'Statements': [list(s) for s in STATEMENTS],
        **AK.vocabulary(AA.ACTIONS, AA.FACTS, AA.PLAN_KIND)}, indent=1) + '\n')
    planner = os.path.join(HERE, '..', '..', '..', '..', 'AIMs', 'PGM', 'V1.0', 'Planning', 'actions.json')
    put2 = open(planner, 'w', encoding='utf-8', newline='\n'); put2.write(AK.planner_file(AA.ACTIONS + MMA.ACTIONS + PLANNED)); put2.close()
    print(len(TERMS), 'terms,', len(RELATIONS), 'relations,', len(STATEMENTS), 'statements,', len(graph), 'triples')


write()
