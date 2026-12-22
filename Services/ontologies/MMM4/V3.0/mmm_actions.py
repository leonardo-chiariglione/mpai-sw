r"""The Actions every domain shares (2026-12-18, the user: "GoToAThing is a generic Action across all of MMM"; before that day's rule they were in _shared/common_actions.py and copied into the
ontologies of the domains). An Action is here when it does not depend on a domain; the ontologies of the apartment, the meeting and the automobile keep only their own Things and Actions.
Going to a place or to a Thing is ONE Action, whatever the Thing is; what is a Thing's place is the State (placeOf), not another Action. A new Thing is a new term of an ontology and, where
it stands, a placeOf fact of the State - never a new Action: the seat of a meeting, the door of an apartment, a coffee machine, the taxi at its rank.
Draft: not part of Technical Specification MMM-TEC V3.0, whose chapter Ontology does not have them.

Read by make_mmm_ontology.py (mmm.ttl, mmm.owl, mmm.vocabulary.json) and by the generators that write what Planning reads: that of the apartment (AIMs/PGM/V1.0/Planning/actions.json) and that of
the automobile (AUTO/V0.1/planning/actions.json), each with the Actions of its domain beside these.
"""
PLAN_KIND = 'shared: an Action of every domain, planned with those of the domain the A-User is in'

# fact relation: (number of words, how it is said)
FACTS = {
    'placeOf': (2, 'the place of {0} is {1}'),
    'arrived': (1, '{0} has gone where it was asked to go'),
}

ACTIONS = [{
    '_Id': 'GoToAThing', '_Words': 'go to a place or to a thing: a seat, my seat, the door, the coffee machine', '_PerformedBy': 'User', '_Planned': True,
    '_Say': 'I will go to {to}. Shall I?',
    '_Ask': {'to': 'the thing or the place to go to, in the words of the sentence without "the", "a" or "my" (seat, door, coffee machine, kitchen)'},
    'Name': 'GoToAThing', 'Action': 'MM-Animate', 'Performer': '?a', 'AskedBy': 'User', 'Parameters': ['?to', '?place'],
    'Needs': [['placeOf', '?to', '?place']], 'Adds': [['arrived', '?a']], 'Removes': [],
    'Fails': ['the State does not say where the thing is', 'the place is closed to the A-User'],
    'Basis': 'The A-User walks to the place where the thing is, as the State says; at a seat it sits, at a door it stands by it on its own side.',
    'Right': 'MM-Animate',
    'WDL': ['perform (MMM-PAT-V3.0) MM-Animate At "?place"'],
}]
