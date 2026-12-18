r"""The Actions every domain shares (2026-12-18, the user: "if I want to tell her go to the coffee machine, that action should also be defined: this is not sustainable").
Going to a place or to a Thing is ONE Action, whatever the Thing is; what is a Thing's place is the State (placeOf), not another Action. A new Thing is a new term of the ontology and, where
it stands, a placeOf fact of the State - never a new Action. Draft: not published, not part of a standard.
"""
FACTS = {
    'placeOf': (2, 'the place of {0} is {1}'),
    'arrived': (1, '{0} has gone where it was asked to go'),
}

ACTIONS = [{
    '_Id': 'GoToAThing', '_Words': 'go to a place or to a thing: a seat, my seat, the door, the coffee machine', '_PerformedBy': 'AUser', '_Planned': True,
    '_Say': 'I will go to {to}. Shall I?',
    '_Ask': {'to': 'the thing or the place to go to, in the words of the sentence without "the", "a" or "my" (seat, door, coffee machine, kitchen)'},
    'Name': 'GoToAThing', 'Action': 'MM-Animate', 'Performer': '?a', 'AskedBy': 'Participant', 'Parameters': ['?to', '?place'],
    'Needs': [['placeOf', '?to', '?place']], 'Adds': [['arrived', '?a']], 'Removes': [],
    'Fails': ['the State does not say where the thing is', 'the place is closed to the A-User'],
    'Basis': 'The A-User walks to the place where the thing is, as the State says; at a seat it sits, at a door it stands by it on its own side.',
    'Right': 'MM-Animate',
    'WDL': ['perform (MMM-PAT-V2.2) MM-Animate At "?place"'],
}]
