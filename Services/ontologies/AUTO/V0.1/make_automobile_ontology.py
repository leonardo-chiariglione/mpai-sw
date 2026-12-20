r"""A small ontology of the automobile (2026-12-17). A draft: not published, not part of a standard. It is the vocabulary of the two MMM Apps that have an automobile: MMM taxi (a ride hired
from the Taxi Service) and MMM self-drive (the personal CAV of its H-User, called by "my CAV"). It is the sibling of the ontologies of the apartment (APT V0.1) and of the meeting (MTG V0.1):
an A-User that serves a passenger is given it as its domain knowledge, and the words people say are the words the A-User understands.

One list gives the three files, so that they say the same thing: automobile.ttl (Turtle), automobile.owl (RDF/XML) and automobile.vocabulary.json, which the software reads to know the terms
(each with the words people use for it), the relations and the statements. It describes an automobile and a ride in general; the particular taxi, its fare and its route come from the world.

A statement is (term, relation, term). The terms are classes that are also used as individuals (OWL 2 punning). The words people say are skos:altLabel of the Activity.

    python Services/ontologies/AUTO/V0.1/make_automobile_ontology.py
"""
import json, os, sys
import rdflib

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [HERE, os.path.join(HERE, '..', '..', '_shared'), os.path.join(HERE, '..', '..', 'MMM4', 'V3.0')]
import action_knowledge as AK
import taxi_actions as TA
import mmm_actions as MMA   # the Actions every domain shares, of the MMM ontology: read from where they are written, not copied
BASE = 'https://ontologies.mpai.community/AUTO/V0.1/automobile#'

# ---- the kinds of terms
KINDS = ['Place', 'Road', 'Vehicle', 'Part', 'Sensor', 'Signal', 'Role', 'Thing', 'State', 'Quantity', 'Activity', 'Action']

# ---- the terms by kind: (id, the words for it)
BY_KIND = {
    'Place': [
        ('MPAIBuilding', 'the MPAI building'), ('MetaverseSquare', 'the Metaverse Square'), ('EntrancePlaza', 'the Entrance Plaza'), ('TaxiRank', 'the taxi rank'),
        ('TaxiBay', 'a bay of the taxi rank'), ('LayBy', 'the lay-by'), ('Roundabout', 'the Roundabout'), ('Park', 'the Park'), ('ProvingGround', 'the Proving Ground'),
        ('Stadium', 'the Stadium'), ('Apartment', 'the apartment'), ('FrontOfTheApartment', 'in front of the apartment'), ('Library', 'the Library'), ('Cafe', 'the Cafe'),
        ('Home', 'home'), ('Kerb', 'the kerb'), ('Pavement', 'the pavement'), ('CarPark', 'a car park'), ('ChargingPoint', 'a charging point'),
        ('Origin', 'where the ride starts'), ('Destination', 'the destination'), ('PickUpPoint', 'the pick-up point'), ('DropOffPoint', 'the drop-off point'),
        ('WayPoint', 'a way point'), ('IntermediateStop', 'a stop on the way'), ('Outside', 'outside'), ('Inside', 'inside'), ('Cabin', 'the cabin'),
    ],
    'Road': [
        ('Street', 'a street'), ('Avenue', 'an avenue'), ('ApartmentStreet', 'Apartment Street'), ('StadiumStreet', 'Stadium Street'), ('Lane', 'a lane'),
        ('Junction', 'a junction'), ('RoundaboutEntry', 'the entry of the Roundabout'), ('RoundaboutExit', 'an exit of the Roundabout'), ('PedestrianCrossing', 'a pedestrian crossing'),
        ('StopLine', 'the stop line'), ('RoadSurface', 'the road surface'), ('Bend', 'a bend'), ('Straight', 'a straight'), ('Hill', 'a hill'), ('SpeedBump', 'a speed bump'),
        ('SpeedLimit', 'the speed limit'), ('RoadEdge', 'the edge of the road'), ('RoadWorks', 'road works'), ('OneWayStreet', 'a one-way street'),
    ],
    'Vehicle': [
        ('Automobile', 'an automobile'), ('Car', 'a car'), ('Saloon', 'a saloon car'), ('Taxi', 'a taxi'), ('PersonalCAV', 'my CAV, the personal CAV of its H-User'),
        ('ElectricAutomobile', 'an electric automobile'), ('ConnectedAutonomousVehicle', 'a connected autonomous vehicle'),
    ],
    'Part': [
        ('Door', 'the door'), ('PassengerDoor', 'the door for the passenger'), ('Seat', 'the seat'), ('PassengerSeat', 'the passenger seat'), ('SeatBelt', 'the seat belt'),
        ('Window', 'the window'), ('Boot', 'the boot'), ('Bonnet', 'the bonnet'), ('Wheel', 'a wheel'), ('Tyre', 'a tyre'), ('Brake', 'the brake'), ('SteeringWheel', 'the steering wheel'),
        ('Accelerator', 'the accelerator'), ('ElectricMotor', 'the electric motor'), ('Battery', 'the battery'), ('ChargingPort', 'the charging port'), ('Headlamp', 'a headlamp'),
        ('BrakeLight', 'a brake light'), ('IndicatorLight', 'an indicator light'), ('HazardLights', 'the hazard lights'), ('Horn', 'the horn'), ('WindscreenWiper', 'a windscreen wiper'),
        ('Mirror', 'a mirror'), ('Dashboard', 'the dashboard'), ('Display', 'the display of the cabin'), ('Speaker', 'the speaker of the cabin'), ('CabinMicrophone', 'the microphone of the cabin'),
        ('TaxiSign', 'the TAXI sign on the roof'), ('Taximeter', 'the taximeter'), ('Roof', 'the roof'), ('Windscreen', 'the windscreen'), ('Bumper', 'a bumper'),
        ('DoorLock', 'the lock of the door'), ('ChildLock', 'the child lock'), ('AirConditioning', 'the air conditioning'), ('Handle', 'the door handle'), ('Luggage', 'the luggage'),
    ],
    'Sensor': [
        ('Camera', 'a camera'), ('OutsideCamera', 'the camera outside the vehicle'), ('CabinCamera', 'the camera of the cabin'), ('Lidar', 'the lidar'), ('Radar', 'the radar'),
        ('UltrasonicSensor', 'an ultrasonic sensor'), ('PositioningReceiver', 'the positioning receiver'), ('WheelSpeedSensor', 'the wheel speed sensor'),
        ('InertialUnit', 'the inertial unit'), ('Speedometer', 'the speedometer'), ('BatteryGauge', 'the battery gauge'), ('RainSensor', 'the rain sensor'),
    ],
    'Signal': [
        ('TrafficLight', 'a traffic light'), ('RedLight', 'a red light'), ('AmberLight', 'an amber light'), ('GreenLight', 'a green light'), ('StopSign', 'a stop sign'),
        ('GiveWaySign', 'a give-way sign'), ('SpeedLimitSign', 'a speed limit sign'), ('PedestrianSignal', 'a pedestrian signal'), ('Sound', 'a sound'),
        ('HornSound', 'the sound of the horn'), ('DoorSound', 'the sound of the door'),
    ],
    'Role': [
        ('Passenger', 'the passenger'), ('Driver', 'the driver'), ('TaxiDriver', 'the driver of the taxi'), ('CAVProcess', 'the CAV, the Process that drives'),
        ('HCIAUser', 'the A-User of the Human-CAV Interaction'), ('Owner', 'the owner of the CAV'), ('Rider', 'the rider'), ('Pedestrian', 'a pedestrian'),
        ('Cyclist', 'a cyclist'), ('OtherRoadUser', 'another road user'), ('TaxiOperator', 'the operator of the taxi service'), ('ProvingGroundService', 'the Proving Ground Service'),
        ('HUser', 'the H-User'), ('Visitor', 'a visitor'),
    ],
    'Thing': [
        ('Ride', 'the ride'), ('Trip', 'the trip'), ('Booking', 'the booking'), ('Fare', 'the fare'), ('FareCard', 'the fare card'), ('Payment', 'the payment'), ('Receipt', 'the receipt'),
        ('Route', 'the route'), ('LeastTimeRoute', 'the quickest route'), ('SightseeingRoute', 'a route for sightseeing'), ('AlternativeRoute', 'another route'),
        ('RouteChoice', 'the choice of the route'), ('OfflineMap', 'the map'), ('RideRight', 'the Right for the ride'), ('DigitalKey', 'the digital key'),
        ('Belongings', 'the belongings'), ('Message', 'a message'), ('ViewOfTheRoad', 'a view of the road'), ('ViewOfTheOutside', 'a view of the outside'),
        ('Reason', 'the reason'), ('Rule', 'a rule of the road'), ('Weather', 'the weather'), ('Grip', 'the grip of the road'), ('Time', 'the time'),
    ],
    'State': [
        ('Free', 'free'), ('Hired', 'hired'), ('Waiting', 'waiting'), ('OnTheWay', 'on the way'), ('Arrived', 'arrived'), ('Aboard', 'aboard'), ('Moving', 'moving'), ('Stopped', 'stopped'),
        ('Parked', 'parked'), ('Occupied', 'occupied'), ('Empty', 'empty'), ('DoorOpen', 'the door is open'), ('DoorClosed', 'the door is closed'), ('DoorLocked', 'the door is locked'),
        ('Charging', 'charging'), ('Charged', 'charged'), ('BatteryLow', 'the battery is low'), ('Seated', 'seated'), ('BeltFastened', 'the belt is fastened'),
        ('Recognised', 'recognised'), ('NotRecognised', 'not recognised'), ('AtTheBay', 'at its bay'), ('Delayed', 'delayed'), ('Lost', 'lost'),
    ],
    'Quantity': [
        ('Speed', 'the speed'), ('Distance', 'the distance'), ('Duration', 'the duration'), ('EstimatedArrival', 'the estimated time of arrival'), ('FareAmount', 'the amount of the fare'),
        ('BatteryLevel', 'the level of the battery'), ('Range', 'the range'), ('Acceleration', 'the acceleration'), ('Heading', 'the heading'), ('Position', 'the position'),
        ('Temperature', 'the temperature'), ('Visibility', 'the visibility'), ('DistanceToTheCarAhead', 'the distance to the car ahead'),
    ],
    'Activity': [
        # asking for a ride and paying
        ('CallingATaxi', 'calling a taxi'), ('HailingATaxi', 'hailing a taxi'), ('WaitingAtTheRank', 'waiting at the rank'), ('BookingARide', 'booking a ride'),
        ('GivingTheDestination', 'giving the destination'), ('ChangingTheDestination', 'changing the destination'), ('ConfirmingTheFare', 'confirming the fare'),
        ('PayingTheFare', 'paying the fare'), ('AskingTheFare', 'asking the fare'), ('AskingTheTime', 'asking how long it takes'), ('CancellingTheRide', 'cancelling the ride'),
        # getting in
        ('WalkingToTheDoor', 'walking to the door'), ('RecognisingThePassenger', 'recognising the passenger'), ('UnlockingTheDoor', 'unlocking the door'), ('OpeningTheDoor', 'opening the door'),
        ('GettingIn', 'getting in'), ('TakingTheSeat', 'taking the seat'), ('FasteningTheSeatBelt', 'fastening the seat belt'), ('ClosingTheDoor', 'closing the door'),
        ('GoingAboard', 'going aboard'), ('GivingTheRightForTheRide', 'giving the Right for the ride'), ('TakingTheRightBack', 'taking the Right back'),
        # the ride
        ('SettingOff', 'setting off'), ('Driving', 'driving'), ('Accelerating', 'accelerating'), ('Slowing', 'slowing down'), ('Braking', 'braking'), ('Stopping', 'stopping'),
        ('StoppingAtALight', 'stopping at a red light'), ('WaitingAtTheLight', 'waiting at the light'), ('GoingOnAtGreen', 'going on at green'), ('TurningLeft', 'turning left'),
        ('TurningRight', 'turning right'), ('GoingStraightOn', 'going straight on'), ('EnteringTheRoundabout', 'entering the Roundabout'), ('LeavingTheRoundabout', 'leaving the Roundabout'),
        ('GivingWay', 'giving way'), ('FollowingTheRoute', 'following the route'), ('ChoosingARoute', 'choosing a route'), ('SelectingARoute', 'selecting a route'),
        ('AddingAStop', 'adding a stop on the way'), ('StoppingOnTheWay', 'stopping on the way'), ('ChangingLane', 'changing lane'), ('Overtaking', 'overtaking'), ('Reversing', 'reversing'),
        ('AvoidingAnObstacle', 'avoiding an obstacle'), ('HonkingTheHorn', 'sounding the horn'), ('SwitchingTheLights', 'switching the lights'),
        # asking and being told
        ('AskingWhyWeStopped', 'asking why we stopped'), ('AskingTheBattery', 'asking about the battery'), ('AskingWhereWeAre', 'asking where we are'), ('AskingTheSpeed', 'asking the speed'),
        ('ShowingTheRoad', 'showing the road'), ('ShowingTheOutside', 'showing the outside'), ('AnnouncingTheArrival', 'announcing the arrival'), ('AnnouncingTheRoute', 'saying the route'),
        ('SayingWhatChanges', 'saying what changes on the way'),
        # arriving and leaving
        ('Arriving', 'arriving'), ('Parking', 'parking'), ('StoppingTheRide', 'stopping the ride'), ('GettingOut', 'getting out'), ('LeavingTheTaxi', 'leaving the taxi'),
        ('ReturningToTheBay', 'returning to the bay'), ('ComingToThePassenger', 'coming to the passenger'), ('TakingMeHome', 'taking the passenger home'),
        # the personal CAV
        ('CallingMyCAV', 'calling my CAV'), ('TakingMeForARide', 'taking me out for a ride'), ('ChargingTheBattery', 'charging the battery'), ('WaitingForMe', 'waiting for the passenger'),
        ('HandingOverTheKey', 'handing over the digital key'),
    ],
}

TERMS = [(i, k, w) for k, items in BY_KIND.items() for i, w in items] + AK.terms(TA.ACTIONS)

# ---- the relations: (id, kinds of the subject, kinds of the object, how a statement is said)
RELATIONS = [
    ('locatedAt', ['Vehicle', 'Part', 'Thing', 'Role', 'Place', 'Road'], ['Place'], '{s} is at {o}'),
    ('startsAt', ['Activity'], ['Place'], '{s} starts at {o}'),
    ('endsAt', ['Activity'], ['Place'], '{s} ends at {o}'),
    ('doneAt', ['Activity'], ['Place', 'Road'], '{s} is done at {o}'),
    ('doneBy', ['Activity'], ['Role'], '{s} is done by {o}'),
    ('doneWith', ['Activity'], ['Part', 'Sensor'], '{s} is done with {o}'),
    ('concerns', ['Activity'], ['Thing', 'Part', 'Vehicle', 'Place', 'Road', 'Quantity', 'Signal', 'Role'], '{s} concerns {o}'),
    ('needs', ['Activity'], ['Thing', 'State', 'Role'], '{s} needs {o}'),
    ('results', ['Activity'], ['State'], '{s} results in {o}'),
    ('followedBy', ['Activity'], ['Activity'], 'after {s} comes {o}'),
    ('triggeredBy', ['Activity'], ['Signal', 'Activity'], '{s} is triggered by {o}'),
    ('allowedBy', ['Activity'], ['Role', 'Thing'], '{s} is allowed by {o}'),
    ('usedFor', ['Part', 'Sensor', 'Thing', 'Signal'], ['Activity'], '{s} is used for {o}'),
    ('measures', ['Sensor'], ['Quantity'], '{s} measures {o}'),
    ('detects', ['Sensor'], ['Signal', 'Role', 'Road'], '{s} detects {o}'),
    ('indicates', ['Signal'], ['State', 'Activity'], '{s} tells {o}'),
    ('canBe', ['Vehicle', 'Part'], ['State'], '{s} can be {o}'),
    ('hasQuantity', ['Vehicle', 'Part', 'Thing'], ['Quantity'], '{s} has {o}'),
    ('carries', ['Vehicle'], ['Role', 'Thing'], '{s} carries {o}'),
    ('drivenBy', ['Vehicle'], ['Role'], '{s} is driven by {o}'),
    ('ownedBy', ['Vehicle', 'Thing'], ['Role'], '{s} belongs to {o}'),
    ('runsOn', ['Vehicle'], ['Road'], '{s} runs on {o}'),
    ('leadsTo', ['Road', 'Place'], ['Place'], '{s} leads to {o}'),
    ('realises', ['Action'], ['Activity'], '{s} carries out {o}'),
    ('performedBy', ['Action'], ['Role'], '{s} is done by {o}'),
    ('mayDo', ['Role'], ['Activity'], '{s} may see to {o}'),
    ('mayNotDo', ['Role'], ['Activity'], '{s} may not see to {o}'),
    ('shouldDo', ['Role'], ['Activity'], '{s} should see to {o}'),
    ('shouldNotDo', ['Role'], ['Activity'], '{s} should refrain from {o}'),
]
PARTOF = [('Part', 'Vehicle'), ('Part', 'Part'), ('Sensor', 'Vehicle'), ('Sensor', 'Part'), ('Place', 'Place'), ('Road', 'Road'), ('Road', 'Place'), ('Signal', 'Road'), ('Place', 'Road'), ('Place', 'Vehicle'), ('Part', 'Place'), ('Sensor', 'Place'), ('Signal', 'Signal')]

# ---- what is known of the automobile and of a ride in general (from the taxi and the personal CAV of the MMM, as they are today)
S = []
def add(subject, relation, *objects):
    S.extend((subject, relation, o) for o in objects)

# the places and the roads

add('TaxiRank', 'locatedAt', 'MetaverseSquare'); add('TaxiBay', 'partOf', 'TaxiRank'); add('LayBy', 'locatedAt', 'MetaverseSquare')
add('EntrancePlaza', 'leadsTo', 'MPAIBuilding'); add('ApartmentStreet', 'leadsTo', 'Apartment'); add('StadiumStreet', 'leadsTo', 'Stadium')
add('FrontOfTheApartment', 'partOf', 'ApartmentStreet'); add('RoundaboutEntry', 'partOf', 'Roundabout'); add('RoundaboutExit', 'partOf', 'Roundabout'); add('StopLine', 'partOf', 'Junction')
add('Roundabout', 'locatedAt', 'ProvingGround'); add('Park', 'locatedAt', 'ProvingGround'); add('Stadium', 'locatedAt', 'ProvingGround')
add('Kerb', 'partOf', 'Street'); add('Pavement', 'partOf', 'Street'); add('Lane', 'partOf', 'Street'); add('PedestrianCrossing', 'partOf', 'Street'); add('SpeedBump', 'partOf', 'Street')
add('TrafficLight', 'partOf', 'Junction'); add('StopSign', 'partOf', 'Junction'); add('GiveWaySign', 'partOf', 'Junction'); add('SpeedLimitSign', 'partOf', 'Street')

add('Cabin', 'partOf', 'Automobile'); add('Origin', 'leadsTo', 'Destination')
# the kinds of automobile
add('Taxi', 'carries', 'Passenger'); add('Taxi', 'drivenBy', 'CAVProcess'); add('Taxi', 'ownedBy', 'TaxiOperator'); add('Taxi', 'canBe', 'Free', 'Hired', 'AtTheBay', 'OnTheWay', 'Occupied', 'Empty')
add('PersonalCAV', 'carries', 'Owner'); add('PersonalCAV', 'drivenBy', 'CAVProcess'); add('PersonalCAV', 'ownedBy', 'Owner'); add('PersonalCAV', 'canBe', 'Waiting', 'Parked', 'Moving', 'Charging', 'BatteryLow')
add('Automobile', 'canBe', 'Moving', 'Stopped', 'Parked', 'Occupied', 'Empty'); add('Automobile', 'runsOn', 'Street', 'Avenue', 'Lane')
add('Automobile', 'hasQuantity', 'Speed', 'Position', 'Heading', 'Acceleration', 'BatteryLevel', 'Range')
add('Taxi', 'hasQuantity', 'FareAmount'); add('Ride', 'hasQuantity', 'Distance', 'Duration', 'EstimatedArrival', 'FareAmount'); add('Route', 'hasQuantity', 'Distance', 'Duration')
# its parts
for p in ['Door', 'Seat', 'SeatBelt', 'Window', 'Boot', 'Bonnet', 'Wheel', 'Brake', 'SteeringWheel', 'Accelerator', 'ElectricMotor', 'Battery', 'ChargingPort', 'Headlamp', 'BrakeLight', 'IndicatorLight',
          'HazardLights', 'Horn', 'WindscreenWiper', 'Mirror', 'Dashboard', 'Display', 'Speaker', 'CabinMicrophone', 'Roof', 'Windscreen', 'Bumper', 'AirConditioning']:
    add(p, 'partOf', 'Automobile')
add('PassengerDoor', 'partOf', 'Automobile'); add('PassengerSeat', 'partOf', 'Cabin'); add('Tyre', 'partOf', 'Wheel'); add('DoorLock', 'partOf', 'Door'); add('ChildLock', 'partOf', 'Door'); add('Handle', 'partOf', 'Door')
add('TaxiSign', 'partOf', 'Taxi'); add('Taximeter', 'partOf', 'Taxi')
add('Door', 'canBe', 'DoorOpen', 'DoorClosed', 'DoorLocked'); add('Battery', 'canBe', 'Charging', 'Charged', 'BatteryLow'); add('Seat', 'canBe', 'Occupied', 'Empty'); add('SeatBelt', 'canBe', 'BeltFastened')
add('Battery', 'hasQuantity', 'BatteryLevel', 'Range', 'Temperature'); add('Wheel', 'hasQuantity', 'Speed')
# its senses
for s in ['Camera', 'Lidar', 'Radar', 'UltrasonicSensor', 'PositioningReceiver', 'WheelSpeedSensor', 'InertialUnit', 'Speedometer', 'BatteryGauge', 'RainSensor']:
    add(s, 'partOf', 'Automobile')
add('OutsideCamera', 'partOf', 'Automobile'); add('CabinCamera', 'partOf', 'Cabin'); add('OutsideCamera', 'usedFor', 'RecognisingThePassenger'); add('CabinCamera', 'usedFor', 'RecognisingThePassenger')
add('CabinMicrophone', 'usedFor', 'GivingTheDestination'); add('Speaker', 'usedFor', 'AnnouncingTheArrival'); add('Display', 'usedFor', 'ShowingTheRoad')
add('Camera', 'detects', 'TrafficLight', 'RedLight', 'GreenLight', 'AmberLight', 'StopSign', 'StopLine', 'Pedestrian', 'Cyclist', 'PedestrianCrossing')
add('Lidar', 'detects', 'OtherRoadUser', 'Pedestrian', 'Cyclist', 'RoadEdge'); add('Radar', 'detects', 'OtherRoadUser'); add('UltrasonicSensor', 'detects', 'OtherRoadUser')
add('Lidar', 'measures', 'DistanceToTheCarAhead'); add('Radar', 'measures', 'DistanceToTheCarAhead', 'Speed'); add('Speedometer', 'measures', 'Speed'); add('WheelSpeedSensor', 'measures', 'Speed')
add('PositioningReceiver', 'measures', 'Position'); add('InertialUnit', 'measures', 'Acceleration', 'Heading'); add('BatteryGauge', 'measures', 'BatteryLevel')
add('Camera', 'measures', 'Visibility')
# the lights and the signs
add('RedLight', 'indicates', 'StoppingAtALight'); add('AmberLight', 'indicates', 'Slowing'); add('GreenLight', 'indicates', 'GoingOnAtGreen'); add('StopSign', 'indicates', 'Stopping')
add('GiveWaySign', 'indicates', 'GivingWay')
for l in ['RedLight', 'AmberLight', 'GreenLight']: add(l, 'partOf', 'TrafficLight')
# ordering of a taxi ride
for a, b in [('CallingATaxi', 'WaitingAtTheRank'), ('HailingATaxi', 'WalkingToTheDoor'), ('BookingARide', 'ComingToThePassenger'), ('ComingToThePassenger', 'WalkingToTheDoor'),
             ('WalkingToTheDoor', 'RecognisingThePassenger'), ('RecognisingThePassenger', 'UnlockingTheDoor'), ('UnlockingTheDoor', 'OpeningTheDoor'), ('OpeningTheDoor', 'GettingIn'),
             ('GettingIn', 'TakingTheSeat'), ('TakingTheSeat', 'FasteningTheSeatBelt'), ('FasteningTheSeatBelt', 'ClosingTheDoor'), ('ClosingTheDoor', 'GivingTheDestination'),
             ('GivingTheDestination', 'ConfirmingTheFare'), ('ConfirmingTheFare', 'GivingTheRightForTheRide'), ('GivingTheRightForTheRide', 'GoingAboard'), ('GoingAboard', 'SettingOff'),
             ('SettingOff', 'Driving'), ('Driving', 'FollowingTheRoute'), ('FollowingTheRoute', 'Arriving'), ('Arriving', 'AnnouncingTheArrival'), ('AnnouncingTheArrival', 'StoppingTheRide'),
             ('StoppingTheRide', 'OpeningTheDoor'), ('GettingOut', 'TakingTheRightBack'), ('TakingTheRightBack', 'ClosingTheDoor'), ('LeavingTheTaxi', 'ReturningToTheBay'),
             ('ChoosingARoute', 'SelectingARoute'), ('SelectingARoute', 'FollowingTheRoute'), ('AddingAStop', 'FollowingTheRoute'), ('StoppingAtALight', 'WaitingAtTheLight'),
             ('WaitingAtTheLight', 'GoingOnAtGreen'), ('EnteringTheRoundabout', 'LeavingTheRoundabout'), ('Slowing', 'Stopping'), ('Braking', 'Stopping'), ('Stopping', 'Parking'),
             ('CallingMyCAV', 'ComingToThePassenger'), ('TakingMeForARide', 'ChoosingARoute'), ('PayingTheFare', 'GettingOut')]:
    add(a, 'followedBy', b)
add('GettingOut', 'followedBy', 'LeavingTheTaxi')
add('StoppingAtALight', 'triggeredBy', 'RedLight'); add('GoingOnAtGreen', 'triggeredBy', 'GreenLight'); add('Slowing', 'triggeredBy', 'AmberLight'); add('Stopping', 'triggeredBy', 'StopSign')
add('GivingWay', 'triggeredBy', 'GiveWaySign'); add('Braking', 'triggeredBy', 'AvoidingAnObstacle'); add('RecognisingThePassenger', 'triggeredBy', 'WalkingToTheDoor')
add('OpeningTheDoor', 'triggeredBy', 'RecognisingThePassenger'); add('AnnouncingTheArrival', 'triggeredBy', 'Arriving')
# who does what
for a in ['CallingATaxi', 'HailingATaxi', 'WaitingAtTheRank', 'BookingARide', 'GivingTheDestination', 'ChangingTheDestination', 'ConfirmingTheFare', 'PayingTheFare', 'AskingTheFare', 'AskingTheTime',
          'CancellingTheRide', 'WalkingToTheDoor', 'GettingIn', 'TakingTheSeat', 'FasteningTheSeatBelt', 'GoingAboard', 'ChoosingARoute', 'SelectingARoute', 'AddingAStop', 'AskingWhyWeStopped',
          'AskingTheBattery', 'AskingWhereWeAre', 'AskingTheSpeed', 'GettingOut', 'LeavingTheTaxi', 'GivingTheRightForTheRide', 'CallingMyCAV', 'TakingMeForARide', 'StoppingTheRide']:
    add(a, 'doneBy', 'Passenger')
for a in ['RecognisingThePassenger', 'UnlockingTheDoor', 'OpeningTheDoor', 'ClosingTheDoor', 'SettingOff', 'Driving', 'Accelerating', 'Slowing', 'Braking', 'Stopping', 'StoppingAtALight',
          'WaitingAtTheLight', 'GoingOnAtGreen', 'TurningLeft', 'TurningRight', 'GoingStraightOn', 'EnteringTheRoundabout', 'LeavingTheRoundabout', 'GivingWay', 'FollowingTheRoute',
          'StoppingOnTheWay', 'ChangingLane', 'Overtaking', 'Reversing', 'AvoidingAnObstacle', 'HonkingTheHorn', 'SwitchingTheLights', 'Arriving', 'Parking', 'ReturningToTheBay',
          'ComingToThePassenger', 'TakingTheRightBack', 'TakingMeHome', 'ChargingTheBattery', 'WaitingForMe']:
    add(a, 'doneBy', 'CAVProcess')
for a in ['AnnouncingTheArrival', 'AnnouncingTheRoute', 'SayingWhatChanges', 'ShowingTheRoad', 'ShowingTheOutside']: add(a, 'doneBy', 'HCIAUser')
add('HandingOverTheKey', 'doneBy', 'Owner')
add('PayingTheFare', 'allowedBy', 'TaxiOperator'); add('GivingTheRightForTheRide', 'allowedBy', 'TaxiOperator'); add('CallingMyCAV', 'allowedBy', 'Owner'); add('TakingMeForARide', 'allowedBy', 'Owner')
add('UnlockingTheDoor', 'allowedBy', 'RideRight'); add('GoingAboard', 'allowedBy', 'RideRight'); add('OpeningTheDoor', 'allowedBy', 'RideRight')
# where and with what
add('WaitingAtTheRank', 'doneAt', 'TaxiRank'); add('ComingToThePassenger', 'endsAt', 'PickUpPoint'); add('Arriving', 'endsAt', 'Destination')
add('SettingOff', 'startsAt', 'Origin'); add('ReturningToTheBay', 'endsAt', 'TaxiBay'); add('TakingMeHome', 'endsAt', 'Home'); add('Parking', 'doneAt', 'CarPark'); add('ChargingTheBattery', 'doneAt', 'ChargingPoint')
add('StoppingAtALight', 'doneAt', 'Junction'); add('WaitingAtTheLight', 'doneAt', 'StopLine'); add('EnteringTheRoundabout', 'doneAt', 'RoundaboutEntry'); add('LeavingTheRoundabout', 'doneAt', 'RoundaboutExit')
add('GettingOut', 'doneAt', 'Kerb'); add('WalkingToTheDoor', 'doneAt', 'Kerb')
add('GettingIn', 'doneAt', 'PickUpPoint'); add('GettingOut', 'endsAt', 'DropOffPoint')
add('OpeningTheDoor', 'doneWith', 'Door'); add('ClosingTheDoor', 'doneWith', 'Door'); add('UnlockingTheDoor', 'doneWith', 'DoorLock'); add('FasteningTheSeatBelt', 'doneWith', 'SeatBelt')
add('TakingTheSeat', 'doneWith', 'PassengerSeat'); add('HonkingTheHorn', 'doneWith', 'Horn'); add('SwitchingTheLights', 'doneWith', 'Headlamp'); add('Braking', 'doneWith', 'Brake')
add('Accelerating', 'doneWith', 'Accelerator'); add('TurningLeft', 'doneWith', 'SteeringWheel'); add('TurningRight', 'doneWith', 'SteeringWheel'); add('ChargingTheBattery', 'doneWith', 'ChargingPort')
add('RecognisingThePassenger', 'doneWith', 'OutsideCamera', 'CabinCamera', 'CabinMicrophone'); add('GivingTheDestination', 'doneWith', 'CabinMicrophone'); add('AnnouncingTheArrival', 'doneWith', 'Speaker')
add('ShowingTheRoad', 'doneWith', 'Display'); add('ShowingTheOutside', 'doneWith', 'Display')
add('GivingTheDestination', 'concerns', 'Destination'); add('ChangingTheDestination', 'concerns', 'Destination'); add('ConfirmingTheFare', 'concerns', 'Fare'); add('PayingTheFare', 'concerns', 'Fare')
add('AskingTheFare', 'concerns', 'Fare'); add('AskingTheTime', 'concerns', 'EstimatedArrival'); add('CancellingTheRide', 'concerns', 'Booking'); add('BookingARide', 'concerns', 'Booking')
add('GivingTheRightForTheRide', 'concerns', 'RideRight'); add('TakingTheRightBack', 'concerns', 'RideRight'); add('ChoosingARoute', 'concerns', 'Route'); add('SelectingARoute', 'concerns', 'RouteChoice')
add('AddingAStop', 'concerns', 'IntermediateStop'); add('FollowingTheRoute', 'concerns', 'Route'); add('AskingWhyWeStopped', 'concerns', 'Reason'); add('AskingTheBattery', 'concerns', 'Battery')
add('AskingTheSpeed', 'concerns', 'Speed'); add('ShowingTheRoad', 'concerns', 'ViewOfTheRoad'); add('ShowingTheOutside', 'concerns', 'ViewOfTheOutside'); add('HandingOverTheKey', 'concerns', 'DigitalKey')
add('AnnouncingTheRoute', 'concerns', 'Route'); add('Arriving', 'concerns', 'Destination'); add('Parking', 'concerns', 'Automobile')
add('EnteringTheRoundabout', 'concerns', 'Roundabout'); add('LeavingTheRoundabout', 'concerns', 'Roundabout'); add('StoppingAtALight', 'concerns', 'TrafficLight'); add('Overtaking', 'concerns', 'OtherRoadUser')
add('GivingWay', 'concerns', 'OtherRoadUser'); add('AvoidingAnObstacle', 'concerns', 'OtherRoadUser'); add('TakingMeForARide', 'concerns', 'Ride'); add('CallingMyCAV', 'concerns', 'PersonalCAV'); add('CallingATaxi', 'concerns', 'Taxi')
add('HailingATaxi', 'concerns', 'Taxi'); add('WaitingAtTheRank', 'concerns', 'Taxi')
# what an activity needs and what it gives
add('OpeningTheDoor', 'needs', 'RideRight'); add('GoingAboard', 'needs', 'RideRight'); add('SettingOff', 'needs', 'DoorClosed'); add('SettingOff', 'needs', 'Aboard'); add('SettingOff', 'needs', 'BeltFastened')
add('Driving', 'needs', 'Route'); add('FollowingTheRoute', 'needs', 'Route'); add('RecognisingThePassenger', 'needs', 'Passenger')
add('PayingTheFare', 'needs', 'Fare'); add('ConfirmingTheFare', 'needs', 'Fare'); add('TakingTheSeat', 'needs', 'DoorOpen'); add('GettingOut', 'needs', 'DoorOpen'); add('ChargingTheBattery', 'needs', 'Parked')
add('ComingToThePassenger', 'needs', 'Booking')
add('OpeningTheDoor', 'results', 'DoorOpen'); add('ClosingTheDoor', 'results', 'DoorClosed'); add('GettingIn', 'results', 'Aboard')
add('TakingTheSeat', 'results', 'Seated'); add('FasteningTheSeatBelt', 'results', 'BeltFastened'); add('SettingOff', 'results', 'Moving'); add('Stopping', 'results', 'Stopped'); add('Parking', 'results', 'Parked')
add('Arriving', 'results', 'Arrived'); add('GettingOut', 'results', 'Empty'); add('ReturningToTheBay', 'results', 'AtTheBay'); add('ReturningToTheBay', 'results', 'Free'); add('BookingARide', 'results', 'Hired')
add('ComingToThePassenger', 'results', 'OnTheWay'); add('WaitingAtTheRank', 'results', 'Waiting'); add('WaitingForMe', 'results', 'Waiting'); add('ChargingTheBattery', 'results', 'Charged')
add('RecognisingThePassenger', 'results', 'Recognised'); add('GoingAboard', 'results', 'Aboard'); add('CancellingTheRide', 'results', 'Free')
# the rules of the road and of a ride

add('CAVProcess', 'shouldDo', 'StoppingAtALight'); add('CAVProcess', 'shouldDo', 'GivingWay'); add('CAVProcess', 'shouldNotDo', 'SettingOff')
add('CAVProcess', 'mayDo', 'OpeningTheDoor'); add('CAVProcess', 'mayDo', 'ClosingTheDoor'); add('CAVProcess', 'mayDo', 'StoppingOnTheWay'); add('CAVProcess', 'mayDo', 'HonkingTheHorn')
add('Passenger', 'mayDo', 'AskingWhyWeStopped'); add('Passenger', 'mayDo', 'ChangingTheDestination'); add('Passenger', 'mayDo', 'StoppingTheRide'); add('Passenger', 'mayDo', 'AddingAStop')
add('Passenger', 'mayNotDo', 'Driving')
add('Passenger', 'shouldDo', 'FasteningTheSeatBelt'); add('Passenger', 'shouldDo', 'PayingTheFare')
add('Owner', 'mayDo', 'CallingMyCAV'); add('Owner', 'mayDo', 'TakingMeForARide'); add('Owner', 'mayDo', 'HandingOverTheKey'); add('Visitor', 'mayNotDo', 'CallingMyCAV')

add('HCIAUser', 'shouldDo', 'SayingWhatChanges'); add('HCIAUser', 'shouldNotDo', 'Driving')
STATEMENTS = [s for s in S] + [(a['_Id'], 'realises', a['_Realises']) for a in TA.ACTIONS] + [(a['_Id'], 'performedBy', a['Performer']) for a in TA.ACTIONS]

# ---- what people say for an Activity (the sentences of the taxi and of the personal CAV, and the ways they are said)
SAYINGS = {
    'CallingATaxi': ['call a taxi', 'get me a taxi', 'I need a taxi', 'I want a taxi', 'order a taxi'],
    'HailingATaxi': ['taxi', 'taxi please', 'over here'],
    'BookingARide': ['book a ride', 'book a taxi', 'I would like a ride'],
    'GivingTheDestination': ['take me to the Roundabout', 'take me to the Park', 'take me to the Library', 'take me to the Cafe', 'take me to the Stadium', 'take me to the MPAI building', 'to the Roundabout', 'to the Park', 'I want to go to', 'drive me to', 'go to'],
    'ChangingTheDestination': ['change the destination', 'go somewhere else', 'take me somewhere else', 'no, to the'],
    'ConfirmingTheFare': ['that is fine', 'that is ok', 'I accept the fare', 'yes'],
    'PayingTheFare': ['pay the fare', 'I will pay', 'here is the card', 'pay with the card'],
    'AskingTheFare': ['how much is the fare', 'how much will it cost', 'what is the fare', 'what will it cost'],
    'AskingTheTime': ['how long will it take', 'when do we arrive', 'how long is it', 'what time do we arrive', 'are we there yet'],
    'CancellingTheRide': ['cancel the ride', 'cancel the taxi', 'I do not need it any more', 'never mind'],
    'OpeningTheDoor': ['open the door', 'open the door please', 'let me in'],
    'ClosingTheDoor': ['close the door', 'shut the door'],
    'UnlockingTheDoor': ['unlock the door'],
    'GettingIn': ['get in', 'I get in', 'I am getting in'],
    'TakingTheSeat': ['sit down', 'take a seat', 'sit on the seat'],
    'FasteningTheSeatBelt': ['fasten the seat belt', 'put on the seat belt', 'belt up'],
    'SettingOff': ['go', 'let us go', 'set off', 'start', 'drive off', 'off we go'],
    'Driving': ['drive', 'drive on'],
    'Accelerating': ['faster', 'go faster', 'speed up', 'accelerate'],
    'Slowing': ['slower', 'go slower', 'slow down', 'take it easy'],
    'Stopping': ['stop', 'stop here', 'stop the car', 'pull over', 'halt'],
    'StoppingTheRide': ['stop the ride', 'let me out', 'I want to get out', 'drop me here', 'this is fine, stop'],
    'TurningLeft': ['turn left', 'left at the next junction'],
    'TurningRight': ['turn right', 'right at the next junction'],
    'GoingStraightOn': ['go straight on', 'keep going straight', 'straight ahead'],
    'ChoosingARoute': ['show me the routes', 'which routes are there', 'what routes are there', 'suggest a route'],
    'SelectingARoute': ['take the first route', 'take the second route', 'take the quickest route', 'take the scenic route', 'the second one', 'the first one'],
    'AddingAStop': ['stop at the Library on the way', 'stop at the Cafe on the way', 'stop at the Park on the way', 'with a stop at', 'stop on the way at', 'make a stop at'],
    'AskingWhyWeStopped': ['why did we stop', 'why are we stopping', 'why have we stopped', 'what is the matter'],
    'AskingTheBattery': ['how is the battery', 'how much battery is left', 'what is the battery level', 'is there enough battery', 'how far can we go'],
    'AskingWhereWeAre': ['where are we', 'where is the taxi', 'what is this place'],
    'AskingTheSpeed': ['how fast are we going', 'what is our speed'],
    'ShowingTheRoad': ['show me the road', 'show me the road ahead', 'let me see the road'],
    'ShowingTheOutside': ['show me the outside', 'show me the outside of the MPAI building', 'what is outside', 'let me see outside'],
    'GettingOut': ['get out', 'I get out', 'I am getting out', 'step out'],
    'TakingMeHome': ['take me home', 'go home', 'back home'],
    'CallingMyCAV': ['call my CAV', 'bring my CAV', 'where is my CAV', 'bring the car round', 'come and get me'],
    'TakingMeForARide': ['take me out for a ride', 'take me for a ride', 'let us go for a drive', 'a ride please', 'take me for a spin'],
    'ReturningToTheBay': ['go back to the rank', 'go back to the bay'],
    'ChargingTheBattery': ['charge the battery', 'go and charge', 'plug it in'],
    'Parking': ['park here', 'park the car', 'find a place to park'],
    'WaitingForMe': ['wait for me', 'wait here', 'stay here'],
    'HonkingTheHorn': ['sound the horn', 'honk'],
    'HandingOverTheKey': ['give the key to', 'let him use my CAV'],
    'Reversing': ['reverse', 'go back a little'],
    'Overtaking': ['overtake', 'pass the car ahead'],
}

def write():
    q = lambda s: '"' + s.replace('\\', '\\\\').replace('"', '\\"') + '"@en'
    ident = lambda i: i.rstrip('_') if i.endswith('_') else i
    out = ['@prefix auto: <%s> .' % BASE, '@prefix owl: <http://www.w3.org/2002/07/owl#> .', '@prefix rdfs: <http://www.w3.org/2000/01/rdf-schema#> .',
           '@prefix skos: <http://www.w3.org/2004/02/skos/core#> .', '',
           '<%s> a owl:Ontology ; rdfs:label "The automobile"@en ; owl:versionInfo "0.1" ;' % BASE[:-1],
           '    rdfs:comment "A draft: not published, not part of a standard. The vocabulary of an automobile and of a ride for the MMM taxi and the MMM self-drive Apps, given to the A-User that serves the passenger."@en .', '']
    out += ['auto:%s a owl:Class ; rdfs:label "%s"@en .' % (k, k) for k in KINDS]
    for i, k, w in TERMS:
        say = ''.join(' ; skos:altLabel %s' % q(s) for s in SAYINGS.get(i, []))
        out.append('auto:%s a owl:Class, owl:NamedIndividual ; rdfs:subClassOf auto:%s ; rdfs:label %s%s .' % (ident(i), k, q(w), say))
    out += ['', 'auto:partOf a owl:ObjectProperty ; rdfs:label "part of"@en .']
    for r, d, g, t in RELATIONS:
        dom = ' ; rdfs:domain auto:%s' % d[0] if len(d) == 1 else ''
        rng = ' ; rdfs:range auto:%s' % g[0] if len(g) == 1 else ''
        out.append('auto:%s a owl:ObjectProperty%s%s ; rdfs:label %s .' % (r, dom, rng, q(t.format(s='X', o='Y'))))
    out += [''] + ['auto:%s auto:%s auto:%s .' % (ident(s), r, ident(o)) for s, r, o in STATEMENTS]
    out += AK.turtle('auto', BASE, TA.ACTIONS, TA.FACTS, TA.PLAN_KIND, q)
    text = '\n'.join(out) + '\n'

    parents = {i: k for i, k, _ in TERMS}
    assert len(parents) == len(TERMS), 'a term is listed twice: ' + ', '.join(sorted(i for i in parents if sum(1 for t in TERMS if t[0] == i) > 1))
    assert not {ident(i) for i in parents if i.endswith('_')} & set(parents), 'a trailing underscore collides with a term'
    known = {r: (d, g) for r, d, g, _ in RELATIONS}
    bad = []
    for s, r, o in STATEMENTS:
        assert s in parents and o in parents, (s, r, o)
        if r == 'partOf':
            if (parents[s], parents[o]) not in PARTOF: bad.append((s, r, o, parents[s], parents[o]))
        elif not (r in known and parents[s] in known[r][0] and parents[o] in known[r][1]): bad.append((s, r, o, parents[s], parents[o]))
    assert not bad, 'statements that do not fit the kinds of the relation:\n' + '\n'.join(map(str, bad))
    for i in SAYINGS: assert parents[i] == 'Activity', i
    assert len(set(STATEMENTS)) == len(STATEMENTS), 'a statement is listed twice'

    assert not {a['Name'] for a in TA.ACTIONS} & {a['Name'] for a in MMA.ACTIONS}, 'an Action of every domain is in the MMM ontology, not here'
    AK.check(TA.ACTIONS, TA.FACTS, [i for i, k in parents.items() if k == 'Activity'])
    graph = rdflib.Graph().parse(data=text, format='turtle')
    put = lambda name, what: open(os.path.join(HERE, name), 'w', encoding='utf-8', newline='\n').write(what)
    put('automobile.ttl', text)
    put('automobile.owl', graph.serialize(format='pretty-xml'))
    put('automobile.vocabulary.json', json.dumps({
        'Ontology': BASE,
        'Terms': [{'Id': ident(i), 'Kind': k, 'Words': w, 'Sayings': SAYINGS.get(i, [])} for i, k, w in TERMS],
        'Relations': [{'Id': r, 'Subject': d, 'Object': g, 'Said': t} for r, d, g, t in RELATIONS],
        'Statements': [[ident(s), r, ident(o)] for s, r, o in STATEMENTS],
        **AK.vocabulary(TA.ACTIONS, TA.FACTS, TA.PLAN_KIND)}, indent=1) + '\n')
    # WHAT PLANNING READS FOR A CAV (2026-12-18): the Actions of this ontology and those every domain shares (the MMM ontology: going to the taxi is going to a Thing), and no space, no events, no expectations, no rules of an apartment. A Module of the HCI A-User of a CAV is given this folder
    # (Planning.Knowledge); the State it plans from (aboard, stopped, moving...) comes from the CAV.
    plan = os.path.join(HERE, 'planning'); os.makedirs(plan, exist_ok=True)
    putp = lambda name, what: open(os.path.join(plan, name), 'w', encoding='utf-8', newline='\n').write(json.dumps(what, indent=2, ensure_ascii=False) + '\n')
    open(os.path.join(plan, 'actions.json'), 'w', encoding='utf-8', newline='\n').write(AK.planner_file(TA.ACTIONS + MMA.ACTIONS))
    putp('events.json', {'Draft': True, 'Note': 'No Basic Event of a Goal is met here yet.', 'Events': []})
    putp('others.json', {'Draft': True, 'Note': 'No expectation yet.', 'Expectations': []})
    putp('rules.json', {'Draft': True, 'Rules': [{'Deontic': 'May Not', 'Text': 'An A-User performs no Action that its Workflow does not need.'}],
                        'Rights': 'The Rights the CAV holds for the Process Actions its Actions need (Property Change of the door, MM-Move of the Vehicle).'})
    putp('space.json', {'Draft': True, 'Facts': [], 'Derived': [], 'Relations': {}, 'Note': 'The facts of the ride come with the State.'})
    print(len(TERMS), 'terms,', len(KINDS), 'kinds,', len(RELATIONS) + 1, 'relations,', len(STATEMENTS), 'statements,', sum(len(v) for v in SAYINGS.values()), 'sayings,', len(graph), 'triples')

if __name__ == '__main__':
    write()
