# The review of the lay words (2026-12-12)

Made by tools\ontology_review.py (the method is in its header); this table is written by build.py. A context is what the passenger says to the CAV when it names the element: O an order, Q a question, S a statement.
A phrase that names more than one element (the last column) names all of them: the CAV acts on the references to the HCI Message that the items carry.

| Element | Context | Phrases added | Phrases shared with another element |
|---|---|---|---|
| Road | Q | what street is this; which street are we on; what is this road called |  |
| Carriageway | QS | the other carriageway; the dual carriageway; the opposite side of the road |  |
| Lane | OQ | get in the left lane; get in the right lane; move to the left lane; move to the right lane; stay in your lane; overtake; pass the car in front |  |
| Intersection | OQS | turn left at the junction; turn right at the junction; at the next intersection; at the crossroads; straight on at the junction; the next turning; the next turn |  |
| Roundabout | OQ | at the roundabout; first exit; third exit; go around the roundabout; traffic circle; the rotary |  |
| LevelCrossing | QS | level crossing; grade crossing; rail crossing; the train is coming; wait for the train |  |
| Motorway | O | get on the motorway; get on the highway; take the freeway; avoid the freeway; no highways; stay off the motorway; the expressway |  |
| BuiltUpArea | OQ | in the city; through the town; the town centre; the centre of town; outside the city; leaving town; the suburbs; a built-up area |  |
| RoadSegment | Q | this section of the road; the next stretch of road; the next section |  |
| PedestrianCrossing | OS | zebra crossing; pedestrians are crossing; stop for the pedestrians; someone is at the crossing |  |
| Pavement | O | on the pavement; pull up to the kerb; pull up to the curb; stop at the kerb; stop at the curb; next to the sidewalk |  |
| StopLine | OS | stop before the line; wait behind the line; behind the line |  |
| Tunnel | OQS | through the tunnel; into the tunnel; a tunnel ahead; go through the tunnel; avoid the tunnel; the underpass |  |
| BusStop | OQ | at the bus stop; by the bus stop; stop at the bus stop; the bus station |  |
| ParkingPlace | OQ | find a place to park; look for a parking space; find parking; find a space; the parking lot; is there parking; where can we park; park over there; park the car here | park over there (Parking) |
| TaxiRank | OQ | the taxi rank; at the taxi rank; the taxi stand; where the cabs wait; the cab rank; take me to the taxi rank |  |
| EmergencyStoppingPlace | O | the emergency lane; pull onto the shoulder; somewhere to pull over; a safe place to stop; stop in the lay-by; stop on the hard shoulder; the breakdown lane |  |
| RoadWorks | QS | road works ahead; there are roadworks; men at work; the road is closed; the lane is closed; construction ahead |  |
| TrafficSignal | Q | traffic control; what does that signal mean; the traffic signals |  |
| RoadSign | Q | road signs; the signs; what does that sign mean; what does that sign say; read that sign; can you read the sign; what is on the sign |  |
| DangerWarningSign | QS | warning sign; danger sign |  |
| ProhibitorySign | QS | prohibition sign; prohibited sign |  |
| InformationSign | QS | information sign |  |
| DirectionSign | QS | direction sign |  |
| StopSign | OS | stop at the stop sign; a stop sign ahead; there is a stop sign |  |
| GiveWaySign | OS | a yield sign ahead; the upside-down triangle |  |
| SpeedLimitSign | QS | speed limit sign; what speed does the sign say |  |
| NoEntrySign | QS | do not enter; you cannot go in there |  |
| NoParkingSign | QS | no parking sign; parking is not allowed; we cannot park here; no waiting |  |
| OneWaySign | QS | one-way street; this is a one way; one way sign |  |
| TrafficLight | OQS | the light is red; the light is green; the light changed; wait for the green; traffic light ahead; stop at the light | the light is red (LightRed); the light is green (LightGreen); wait for the green (LightGreen) |
| TrafficLightState | Q | is the light red; is the light green; what colour is the traffic light; which colour is the light; has the light changed |  |
| LightRed | QS | the light is red; red traffic light; stop at the red light; you ran the red light; it turned red | the light is red (TrafficLight) |
| LightAmber | QS | the light is amber; the light is yellow; it turned amber; it's yellow; it's orange |  |
| LightGreen | QS | the light is green; it turned green; wait for the green | the light is green (TrafficLight); wait for the green (TrafficLight) |
| LightAmberFlashing | QS | the amber is flashing; the yellow light is blinking; flashing amber light |  |
| LightArrow | QS | the arrow is green; green arrow light; the arrow for turning |  |
| RoadMarking | QS | the markings on the road; the painted lines; the line in the middle; the dashed line; the solid line; the centre line |  |
| TrafficRule | Q | is it permitted; are we allowed to; can we do that; is that against the rules; is that illegal; what does the law say |  |
| TrafficBehaviour | Q | what are you required to do; what must you do here; what does the rule require |  |
| GiveWay | OQS | let them go first; let that car go first; do we have priority; who has priority; it is not our turn |  |
| SpeedLimit | Q | what is the speed limit; the maximum speed; how fast are we allowed to go; are we over the limit; what is the limit here |  |
| AuthorizedOfficial | OS | the police officer; a traffic officer; a traffic warden; follow the officer's signal |  |
| Vehicle | QS | the vehicle in front; the vehicle behind; that vehicle |  |
| Car | QS | the car in front; the car behind; that car; a car is coming |  |
| Taxi | OS | a taxi; the taxi; a cab; this cab; hail a taxi |  |
| CAV | QS | driverless taxi; self-driving taxi; autonomous taxi; the robot car |  |
| EgoCAV | QO | this CAV; your vehicle; your car |  |
| RemoteCAV | QS | another CAV; the other CAV; the car ahead; the other taxi |  |
| CAVAware | Q | connected infrastructure; a smart junction; a connected traffic light |  |
| RoadsideUnit | QS | the roadside unit; the beacon at the roadside; the unit on the pole |  |
| VehiclePart | Q | a part of the car; which part of the car |  |
| Door | OQS | open my door; the door is open; the door is closed; lock the doors; unlock the doors; let me in; the door is stuck; the door will not close; open the door for me |  |
| Window | OS | open my window; close my window; lower the window; raise the window; the window is open; the window is stuck |  |
| Seat | OQ | adjust the seat; move the seat back; move the seat forward; where do I sit; take a seat; which seat is mine |  |
| SeatBelt | OQS | put on the seat belt; put on my seat belt; my seatbelt; the seat belt is stuck; unbuckle; belt up; do I need a seat belt |  |
| VehicleLight | O | switch on the lights; turn off the lights; switch the lights off; high beam; low beam; the headlights |  |
| DirectionIndicator | OQ | turn on the indicator; put the indicator on; the indicator; you did not indicate; use your turn signal; left indicator; right indicator |  |
| HazardLights | O | turn on the hazards; switch on the hazard lights; put the hazards on; hazard lights |  |
| Horn | OQ | sound your horn; blow the horn; use the horn; why did you honk; who honked |  |
| Wiper | O | turn on the wipers; switch the wipers off; the windscreen wipers; the windshield wipers; the wiper blades |  |
| ClimateControl | OS | it is too hot; it is too cold; turn the heating on; turn the air conditioning on; make it warmer; make it cooler; the heater; the air conditioning |  |
| Trunk | OQ | open the boot; open the luggage compartment; put my bags in; my suitcase; put my luggage in the back; close the boot; where do I put my luggage |  |
| Battery | QO | how much battery is left; how much charge is left; how much range do we have; what is the range; is the battery low; do we need to charge; where can we charge; the charging station; how far can you go |  |
| Brake | OQ | hit the brakes; brake now; brake hard; brake gently; apply the brakes; press the brake; the emergency brake; why did you brake; why are you braking |  |
| Motor | OQ | more power; give it more power; the engine; the electric motor; what is that noise from the engine |  |
| Wheel | OS | steering wheel; turn the wheel; the wheels; the tyres; the tires; a flat tyre; a puncture |  |
| Sensor | Q | what do your cameras see; what do your sensors see; can you see the pedestrian; do you see that; can your radar see; are your sensors working; is the camera dirty |  |
| VehicleState | Q | vehicle status; how is the vehicle; is everything working; is the car all right; status report |  |
| Speed | OQ | what is our speed; how fast are you going; what speed are we doing; go slower; slow down a little; speed up a little; go a bit faster; drive more slowly; you are going too slowly; faster please; slower please |  |
| Failure | QS | the car has broken down; a warning light is on; there is a fault; there is a problem with the car; did something fail |  |
| Trip | QS | the trip; this trip; how long is the trip; how is the trip going; the whole journey |  |
| Origin | O | pick me up at; collect me at; the starting point; start from here; where I got in |  |
| Destination | OQ | I need to go to; I would like to go to; I would like to get to; can you take me to; could you take me to; please take me to; where are we going; what is our destination; the destination; drop me off at |  |
| Route | OQ | which route are you taking; what route is this; is this the right way; is this the shortest way; which way are we going; the fastest route; the shortest route; the scenic route; the best route |  |
| Waypoint | QS | a point on the route; a stop on the map; a place on the way |  |
| Stop | O | stop off at; stop by; with a stop at; with a stop in; go via; pass by; first drop my friend; before we go there; and then take me to |  |
| Arrival | QS | we have arrived; are we here; did we arrive; is this where we get out; are we at the destination; this is my stop; this is it; we are there |  |
| ArrivalTime | Q | when will we arrive; what time do we arrive; how long until we arrive; how long will it take; how much time is left; how many minutes are left; how soon will we be there; what is the estimated arrival time; will we be on time; will we make it; I am in a hurry |  |
| Distance | Q | how far is the destination; how many kilometres are left; how many miles are left; how much further; how far to go; how far have we gone; the distance |  |
| Fare | Q | what does it cost; what is the price; how much will it cost; how much do I owe; can I pay with my card; I would like a receipt; pay the fare; how much is the ride; where do I pay |  |
| PickUpSetDown | O | let me off here; drop me off here; set me down here; let me get out here; stop at the corner; pull in over there; pick up my friend |  |
| Parking | O | please park; park over there; park and wait | park over there (ParkingPlace) |
| RouteCommandExecute | O | please go; go now; drive now; you can go now; you can start; please drive; start the trip; start the ride; off you go; move off |  |
| RouteCommandSuspend | O | wait a moment; wait a minute; wait a second; hold on a moment; give me a minute; stop for a minute; stop for a second; pull over for a moment; pause the trip; pause the ride; one moment please; just a moment; can we stop for a moment; please wait |  |
| RouteCommandResume | O | please go on; please continue; you can go on; we can go now; let's continue; let's go on; let's carry on; start again; start driving again; resume the trip; off we go again; carry on please |  |
| RouteCommandChange | O | change of destination; I want to go somewhere else; take me somewhere else; take me to another place; take me to a different place; not that way; I have changed my mind; let's go elsewhere; another destination; take a different road; use another route; can we go another way |  |
| RouteCommandStop | O | let me get out; let me out; let me off; let me out of the car; please let me out; I want to get off; I want to leave the car; I need to get out; I need to get off; stop the trip; stop the ride; end the ride; cancel the ride; cancel this trip; I do not want to go | let me out (Door) |
| RouteCommand | Q | give you a command; give you an order; what can I tell you to do; what commands do you understand; what can I ask you |  |
| RouteStatus | Q | what is the status of the trip; what are you doing; are we waiting; are we moving; are you driving; what is happening |  |
| OfflineMap | QO | which places do you know; where can you take me; what places can you go to; show me the map; show the map; the map of the area; the road map; do you have a map; what is on the map; the places on the map |  |
| PointOfView | OQ | show me the road; show me the outside; show me the view; show me what is outside; show me the front; show me behind us; look to the left; look to the right; look behind; what is in front of us; what is behind us; let me see the road; let me see outside; show me what you see |  |
| TrafficJam | QS | is there a traffic jam; there is a traffic jam; we are stuck in traffic; stuck in traffic; how long is the queue; the queue; bumper to bumper; heavy traffic; the road is jammed; why is it so slow; avoid the traffic; is there congestion ahead |  |
| Detour | OQ | is there a detour; take a detour; go around it; use a diversion; avoid that road; avoid the jam; is there a way around; find another way round; a quicker way; is there a shortcut; take the shortcut |  |
| RoadUserRole | QS | other road users; the people around us; who is on the road; road users |  |
| Driver | Q | who is driving the car; who is the driver; is there a driver; there is no driver; where is the driver; nobody is driving; is the car driving itself; who is in control; who is steering |  |
| Passenger | S | the passenger; a second passenger; my friend is with me; there are two of us; there are three of us; I have a child with me |  |
| Pedestrian | QS | a pedestrian; pedestrians; someone is walking; a person on the road; a person is crossing; somebody on the road; watch out for the people; there is a person ahead; a child crossing; a child on the road |  |
| Cyclist | QS | a cyclist; cyclists; a bicycle ahead; someone on a bicycle; a person on a bike; a cyclist is coming; watch the cyclist; give the cyclist room |  |
| Motorcyclist | QS | a motorcyclist; a motorcycle; a motorbike ahead; someone on a motorbike; a person on a scooter; a scooter ahead; a biker |  |
| PriorityVehicle | QS | an ambulance is coming; a fire engine is coming; the ambulance; a police car behind us; I hear a siren; let the ambulance pass; pull over for the ambulance; an emergency vehicle behind; a vehicle with flashing lights |  |
| Human | Q | can you hear me; do you understand me; are you listening; good morning; thank you; excuse me; what is your name; are you a robot; say that again; repeat that; what did you say; speak more slowly; speak up |  |
| RemoteAssistant | OQ | I need help; I need assistance; get me a human; connect me to a person; call the operator; speak to a person; call for help; call customer service; call the control centre; is someone monitoring you |  |
| Weather | Q | how is the weather; what is the weather like; is the weather bad; will it rain; is it going to rain; is it going to snow; what is the forecast; is the weather ok for driving; bad weather; good weather |  |
| Rain | QS | it is raining; it is pouring; heavy rain; light rain; a shower; is it raining hard; the rain; wet weather; will it stop raining |  |
| Snow | QS | it is snowing; heavy snow; snow on the road; is it snowing; the snow; snowfall; snow tyres; a snowstorm; a blizzard |  |
| Fog | QS | there is fog; thick fog; is it foggy; the fog; misty; hazy |  |
| Ice | QS | is there ice on the road; ice on the road; is the road icy; is the road frozen; the road is icy; a frost; it is freezing; below zero; freezing rain; sleet |  |
| Wind | QS | it is windy; strong wind; a strong wind; a gust of wind; the wind is strong; crosswind; a side wind; is it very windy; a gale; a storm is coming |  |
| Hail | QS | it is hailing; hailstones; a hailstorm |  |
| OutsideTemperature | Q | what is the temperature outside; how hot is it outside; how cold is it; is it freezing outside; what is the temperature; it is hot outside; it is cold outside; how many degrees; how warm is it outside |  |
| Illumination | QS | it is getting dark; it is dark outside; is it night; it is night; is it dark; the sun is in my eyes; the sun is low; dazzled by the sun; glare; is it daytime; at dusk; at dawn; at sunset |  |
| Visibility | QS | how good is the visibility; can you see the road; can you see ahead; how far can you see; limited visibility; bad visibility; good visibility; is visibility good |  |
| RoadSurfaceCondition | Q | is the road dry; is the road slippery; is the road in good condition; the road surface; how is the road surface; is the surface wet; wet road; dry road; is it slippery; the road is slippery; is it safe to drive on this road |  |
| Grip | QS | are we sliding; we are sliding; the car is sliding; the car is slipping; the tyres are slipping; do you have grip; how is the grip; do you have traction; is there enough grip; the wheels are spinning; loss of grip; aquaplaning; hydroplaning |  |
| Hazard | QS | watch out; look out; be careful; careful there; what is that ahead; something ahead; there is an obstacle; there is something on the road; an object on the road; a dangerous situation; is there danger ahead; is it dangerous; avoid that; go around that |  |
| Pothole | QS | a pothole ahead; avoid the pothole; there is a pothole; a bumpy road; a speed bump; an uneven road |  |
| Debris | QS | a branch on the road; a fallen tree; a tree on the road; stones on the road; a rock on the road; a box in the road; a bag on the road |  |
| AnimalOnRoad | QS | an animal on the road; an animal in the road; a dog on the road; a cat on the road; a deer on the road; a cow on the road; a horse on the road; sheep on the road; a bird on the road; wildlife on the road; a fox; a rabbit; a goat |  |
| Flooding | QS | the road is flooded; a flooded road; is the road flooded; deep water ahead; a big puddle; can you drive through water; can we drive through the flood |  |
| Traffic | Q | how is the traffic; is there much traffic; is the traffic heavy; is the road busy; a lot of cars; a lot of traffic; light traffic; no traffic; traffic ahead; traffic around us |  |
| ODD | Q | can you drive here; can you drive in this weather; are you allowed to drive here; is this safe for you; is it too dangerous to drive; can you handle this; can you cope with this; where can you drive; what are your limits; do you drive at night; can you drive in the rain; can you drive in snow |  |
| Scenery | Q | the surroundings; what is around us; the landscape; what is that building |  |
| EnvironmentalConditions | Q | the conditions outside; what are the conditions; how are the conditions; are conditions good; how are things outside; the conditions on the road |  |
| DynamicElements | Q | what is moving around us; the cars around us; what is moving; other moving objects; who is around us; what is around the car |  |
| DrivingAutomationLevel | Q | what is your level of automation; how autonomous are you; are you fully autonomous; do you drive by yourself; can you drive yourself; how self-driving are you; do I need to supervise you; do I need to watch the road; do I have to drive; is anybody supervising |  |
| NoDrivingAutomation | Q | level zero; no automation |  |
| DriverAssistance | Q | level one; driver assistance |  |
| PartialDrivingAutomation | Q | level two; partial automation |  |
| ConditionalDrivingAutomation | Q | level three; conditional automation |  |
| HighDrivingAutomation | Q | level four; high automation |  |
| FullDrivingAutomation | Q | level five; full automation; fully autonomous |  |
| ADS | OQ | are you in self-driving mode; is the autopilot on; turn on the autopilot; switch to autopilot; who is driving now; the car is driving itself; is the system driving; the automated system; the autopilot |  |
| DDT | Q | the driving task; who does the driving; who is responsible for driving; who is doing the driving; who watches the road |  |
| DDTFallback | Q | what happens if something fails; what happens if you fail; what if the system fails; what do you do in an emergency; what if the sensors fail; what if the battery runs out; what if you cannot continue; who takes over; do I have to take over; will you ask me to drive |  |
| MinimalRiskCondition | Q | why did you stop; why have we stopped; why are we stopped; why are we waiting; stop safely; stop in a safe place; pull over safely; is it safe to stop here; why did you pull over |  |

## Not named by the passenger

| Element | Why |
|---|---|
| PrioritySign | a category of signs (Vienna Convention): the passenger names the sign - a stop sign, a give way sign - or asks what a sign says (Road sign) |
| MandatorySign | a category of signs: the passenger names the sign or asks what it says (Road sign) |
| SpecialRegulationSign | a category of signs: the passenger names the sign or asks what it says (Road sign) |
| AdditionalPanel | a part of the sign system: the passenger asks what a sign says (Road sign) |
