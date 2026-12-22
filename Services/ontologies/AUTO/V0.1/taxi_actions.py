r"""A taxi ride, as Actions of the automobile ontology (2026-12-17), from what the MMM taxi App does (night N-52): the taxi comes to the rank or to the caller, the fare is
quoted and confirmed, the Right for the ride is given, the CAV opens the door, the passenger gets in, the ride goes on under the lights, the passenger gets out and the Right is
taken back. Draft: not published, not part of a standard.

A ride is not found by search but kept by the world: each Action needs what the one before it added. The CAV is the Process that moves the Vehicle Item; what it does to the
door or the Vehicle is a Process Action it holds the Right for.
"""
PLAN_KIND = 'protocol: the steps of a ride follow one another as the world allows; each needs what the one before it added, and the Right for the ride is given and taken back'

FACTS = {
    'at': (2, '{0} is at {1}'), 'called': (2, '{0} has called {1}'), 'free': (1, '{0} is free'), 'destinationIs': (2, 'the destination of {0} is {1}'),
    'fareQuoted': (2, 'the fare quoted to {0} is {1}'), 'fareConfirmed': (1, '{0} has confirmed the fare'), 'rightForRide': (2, '{0} holds the Right for the ride of {1}'),
    'doorOpen': (1, 'the door of {0} is open'), 'aboard': (2, '{0} is aboard {1}'), 'route': (2, '{0} follows a route to {1}'), 'moving': (1, '{0} is moving'),
    'stopped': (1, '{0} is stopped'), 'redLight': (1, 'the light {0} is red'), 'greenLight': (1, 'the light {0} is green'), 'nearDestination': (2, '{0} is near {1}'),
    'paid': (1, '{0} has paid the fare'),
}

CAV, PAX, HCI, OP = 'CAVProcess', 'Passenger', 'HCIAUser', 'TaxiOperator'


def act(i, words, realises, performer, action, needs, adds, removes, fails, right, basis, params=('?p', '?cav'), **extra):
    return {**extra, '_Id': i, '_Words': words, '_Realises': realises, 'Name': i, 'Action': action, 'Performer': performer, 'Parameters': list(params),
            'Needs': needs, 'Adds': adds, 'Removes': removes, 'Fails': fails, 'Basis': basis, 'Right': right}


ACTIONS = [
    act('CallTheTaxi', 'call the taxi to a place', 'CallingATaxi', PAX, 'MM-Send', [['at', '?p', '?place'], ['free', '?cav']], [['called', '?p', '?cav']], [],
        ['no taxi is free'], 'MM-Send "?cav"', 'The passenger calls from where it is, or waits at the rank (HailingATaxi, WaitingAtTheRank).', ('?p', '?cav', '?place')),
    act('GiveTheDestination', 'give the destination of the ride', 'GivingTheDestination', PAX, 'MM-Send', [['called', '?p', '?cav']], [['destinationIs', '?p', '?d']], [],
        ['the destination is not known to the A-User of the CAV'], 'MM-Send "?cav"', 'Said once; it may be changed before the ride starts (ChangingTheDestination).', ('?p', '?cav', '?d')),
    act('QuoteTheFare', 'quote the fare of the ride', 'AskingTheFare', HCI, 'MM-Send', [['destinationIs', '?p', '?d']], [['fareQuoted', '?p', '?fare']], [],
        [], 'MM-Send "?p"', 'The fare is on a card of the taxi service.', ('?p', '?cav', '?fare')),
    act('ConfirmTheFare', 'confirm the fare', 'ConfirmingTheFare', PAX, 'MM-Send', [['fareQuoted', '?p', '?fare']], [['fareConfirmed', '?p']], [],
        ['the passenger does not agree: the ride is cancelled (CancellingTheRide)'], 'MM-Send "?cav"', 'No ride starts before the fare is confirmed.'),
    act('ComeToThePassenger', 'bring the taxi to the passenger', 'ComingToThePassenger', CAV, 'MM-Move', [['called', '?p', '?cav'], ['fareConfirmed', '?p'], ['at', '?p', '?place']],
        [['at', '?cav', '?place'], ['stopped', '?cav']], [['free', '?cav']], ['an obstacle on the way', 'no Right to be at the place'], 'MM-Move "?cav"',
        'The CAV is the Process that moves the Vehicle Item.', ('?p', '?cav', '?place')),
    act('GiveTheRightForTheRide', 'give the passenger the Right for the ride', 'GivingTheRightForTheRide', OP, 'MM-Send', [['fareConfirmed', '?p'], ['at', '?cav', '?place'], ['at', '?p', '?place']],
        [['rightForRide', '?p', '?cav']], [], [], 'MM-Send "?p"', 'Rule 2: a Process asked by another that holds the Right is granted it; here the Right is for the ride.', ('?p', '?cav', '?place')),
    act('OpenTheTaxiDoor', 'open the door of the taxi', 'OpeningTheDoor', CAV, 'Property Change', [['rightForRide', '?p', '?cav'], ['stopped', '?cav']], [['doorOpen', '?cav']], [],
        ['no Right for the ride'], 'Property Change "?cav"', 'The CAV opens the door with a Property Change; the passenger does not.'),
    act('GetIn', 'get in the taxi', 'GettingIn', PAX, 'MM-Animate', [['doorOpen', '?cav'], ['at', '?p', '?place'], ['at', '?cav', '?place']], [['aboard', '?p', '?cav']], [['at', '?p', '?place']],
        ['no Right to be in the taxi'], 'MM-Animate "?cav"', 'The passenger takes the seat and fastens the seat belt (TakingTheSeat, FasteningTheSeatBelt).', ('?p', '?cav', '?place')),
    act('CloseTheTaxiDoor', 'close the door of the taxi', 'ClosingTheDoor', CAV, 'Property Change', [['doorOpen', '?cav'], ['aboard', '?p', '?cav']], [], [['doorOpen', '?cav']],
        [], 'Property Change "?cav"', 'The ride does not start with a door open.'),
    act('ChooseTheRoute', 'choose the route to the destination', 'ChoosingARoute', HCI, 'MM-Send', [['destinationIs', '?p', '?d'], ['aboard', '?p', '?cav']], [['route', '?cav', '?d']], [],
        ['no route to the destination'], 'MM-Send "?p"', 'Chosen by the A-User of the CAV, or selected by the passenger (SelectingARoute).', ('?p', '?cav', '?d')),
    act('SetOff', 'set off', 'SettingOff', CAV, 'MM-Move', [['aboard', '?p', '?cav'], ['route', '?cav', '?d'], ['stopped', '?cav'], ['not', ['doorOpen', '?cav']]], [['moving', '?cav']], [['stopped', '?cav']],
        ['a door is open', 'the road is blocked'], 'MM-Move "?cav"', 'The CAV moves the Vehicle Item along the route.', ('?p', '?cav', '?d')),
    act('StopAtTheLight', 'stop at a red light, at the stop line', 'StoppingAtALight', CAV, 'MM-Move', [['moving', '?cav'], ['redLight', '?l']], [['stopped', '?cav']], [['moving', '?cav']],
        [], 'MM-Move "?cav"', 'The stop line is where the car stops; the traffic light is a Signal of the road.', ('?p', '?cav', '?l')),
    act('GoOnAtGreen', 'go on when the light is green', 'GoingOnAtGreen', CAV, 'MM-Move', [['stopped', '?cav'], ['greenLight', '?l'], ['aboard', '?p', '?cav']], [['moving', '?cav']], [['stopped', '?cav']],
        ['something in the way'], 'MM-Move "?cav"', 'It does not go before the light is green.', ('?p', '?cav', '?l')),
    act('ArriveAtTheDestination', 'arrive at the destination and stop', 'Arriving', CAV, 'MM-Move', [['moving', '?cav'], ['nearDestination', '?cav', '?d']], [['at', '?cav', '?d'], ['stopped', '?cav']], [['moving', '?cav']],
        ['the kerb side is not free'], 'MM-Move "?cav"', 'It stops on the kerb side; the A-User says that the ride has arrived (AnnouncingTheArrival).', ('?p', '?cav', '?d')),
    act('OpenTheDoorAtTheDestination', 'open the door at the destination', 'OpeningTheDoor', CAV, 'Property Change', [['at', '?cav', '?d'], ['stopped', '?cav'], ['rightForRide', '?p', '?cav']], [['doorOpen', '?cav']], [],
        [], 'Property Change "?cav"', 'The Right for the ride is still held: it is taken back after the passenger is out.', ('?p', '?cav', '?d')),
    # WHAT THE HCI A-USER DOES FOR "I want to get out" (2026-12-18): the passenger gets out by themself (GetOut); what the A-User of the CAV is asked for is the stop and the door. It is asked
    # for by the passenger (the sayings are those of StoppingTheRide), read back, and on the yes the CAV stops - if it is moving - and opens the door. How the CAV is told to stop is settled with the CAV program.
    act('StopTheCav', 'stop the taxi where it is', 'StoppingTheRide', CAV, 'MM-Move', [['moving', '?cav']], [['stopped', '?cav']], [['moving', '?cav']],
        ['the CAV cannot stop safely here'], 'MM-Move "?cav"', 'The CAV is the Process that moves the Vehicle Item; it stops it at a safe place on the kerb side.', ('?p', '?cav'),
        WDL=['perform (MMM-PAT-V3.0) MM-Move Nil "?cav" With "Speed=0"']),
    act('LetThePassengerOut', 'let the passenger out of the taxi: stop, if it is moving, and open the door', 'StoppingTheRide', HCI, 'Property Change', [['aboard', '?p', '?cav'], ['stopped', '?cav']], [['doorOpen', '?cav']], [],
        ['the CAV cannot stop safely here'], 'Property Change "?cav"', 'The passenger asks to get out; the A-User of the CAV says it back and, on the yes, has the CAV stop and open the door. The passenger gets out by themself (GetOut).',
        ('?p', '?cav'), _Ask={}, _Say='I will stop here and open the door. Shall I?', WDL=['perform (MMM-PAT-V3.0) Property Change Nil "?cav" With "OpenState=Open"']),
    act('GetOut', 'get out of the taxi', 'GettingOut', PAX, 'MM-Animate', [['aboard', '?p', '?cav'], ['doorOpen', '?cav'], ['at', '?cav', '?d']], [['at', '?p', '?d']], [['aboard', '?p', '?cav']],
        [], 'MM-Animate "?cav"', 'The passenger leaves the taxi.', ('?p', '?cav', '?d')),
    act('TakeTheRightBack', 'take the Right for the ride back', 'TakingTheRightBack', OP, 'MM-Send', [['rightForRide', '?p', '?cav'], ['not', ['aboard', '?p', '?cav']]], [], [['rightForRide', '?p', '?cav']],
        [], 'MM-Send "?p"', 'After the passenger is out.'),
    act('ReturnToTheBay', 'return to a bay of the rank and be free', 'ReturningToTheBay', CAV, 'MM-Move', [['not', ['aboard', '?p', '?cav']], ['not', ['rightForRide', '?p', '?cav']]], [['free', '?cav']], [],
        [], 'MM-Move "?cav"', 'The taxi is free again at a bay.'),
]
