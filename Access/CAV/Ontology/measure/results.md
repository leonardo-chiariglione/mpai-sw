# The measure (N-54, M3332, 2026-11-29)

72 questions of a passenger in a taxi, 91 expected items; DKR (MMC-DKR-V2.5 as built, BM25, at most 6 items).

| Knowledge | Items | Recall | Questions fully answered | Questions with one expected item at least | Expected items found as named (Relevance 1) | Mean items returned | Expected among returned | Recall of expected items the question does not name | Recall on the expected items the old knowledge has |
|---|---|---|---|---|---|---|---|---|---|
| old | 36 | 0.18 (16/91) | 10/72 | 16/72 | 14 | 3.1 | 0.07 | 0.08 (of 24) | 0.80 (of 20) |
| new | 132 | 0.89 (81/91) | 62/72 | 70/72 | 67 | 5.0 | 0.22 | 0.58 (of 24) | 0.75 (of 20) |
| new+signs+rules | 377 | 0.87 (79/91) | 60/72 | 69/72 | 67 | 5.3 | 0.21 | 0.50 (of 24) | 0.75 (of 20) |

With the relations of the ontology (simulated, not built): the items DKR returns with the new knowledge plus their 1-hop neighbours (assertions and subclass links): recall 0.95 (86/91), 5.6 items added per question on average.

Expected items gained by the relations:

- Q17 "Can you let me out on the sidewalk side?": auto-PickUpSetDown
- Q18 "Is the road slippery?": auto-Grip
- Q32 "What happens if you break down?": failure
- Q39 "Is that a dog on the road?": auto-Hazard
- Q71 "Is it a long ride?": auto-Distance

## Per question

| N | Question | Expected | Old: returned | New: returned |
|---|---|---|---|---|
| 1 | Stop at the lights, please. | auto-TrafficLight, cmd-suspend | cmd-stop=1, traffic-signals, **cmd-suspend**, status-suspended, dialogue-amsroutes | cmd-stop=1, auto-Stop=1, **auto-TrafficLight**=1, auto-VehicleLight, auto-HazardLights, auto-BusStop |
| 2 | Is it far? | auto-Distance | route-list | **auto-Distance**=1, auto-Visibility, route-list |
| 3 | Pull over here. | cmd-suspend, auto-PickUpSetDown | **cmd-suspend**=1, status-arrived | **auto-PickUpSetDown**=1, **cmd-suspend**=1, auto-NoParkingSign, auto-ConditionalDrivingAutomation, auto-Parking, auto-Origin |
| 4 | What's that sign? | auto-RoadSign | traffic-signals, cmd-resume, cmd-execute, ask-view, cmd-stop, dialogue-amsroutes | **auto-RoadSign**=1, auto-SpeedLimitSign, auto-StopSign, auto-GiveWaySign, auto-NoParkingSign, auto-NoEntrySign |
| 5 | Open the door. | auto-Door |  | **auto-Door**=1, auto-Window, auto-Trunk, auto-Snow, env-ice, auto-Rain |
| 6 | How long until we get there? | auto-ArrivalTime | cmd-stop, ask-routes, route-list, status-arrived | **auto-ArrivalTime**=1, cmd-stop, ask-routes, route-list, auto-NoEntrySign, auto-Hail |
| 7 | How much will this cost? | auto-Fare |  | **auto-Fare**=1, auto-ArrivalTime, auto-DrivingAutomationLevel |
| 8 | Can I pay by card? | auto-Fare |  | **auto-Fare**=1 |
| 9 | Why are we stopping? The light is red. | auto-LightRed | traffic-signals, status-suspended, cav-aware | **auto-LightRed**=1, auto-TrafficLight=1, auto-TrafficLightState, traffic-signals, auto-EmergencyStoppingPlace, status-suspended |
| 10 | Is the light green yet? | auto-LightGreen | traffic-signals, status-arrived, cav-aware | **auto-LightGreen**=1, auto-TrafficLight=1, auto-TrafficLightState, auto-LightArrow, traffic-signals, status-arrived |
| 11 | Why did you slow down at the zebra? | auto-PedestrianCrossing | mas=1, status-suspended, route | mas=1, **auto-PedestrianCrossing**=1, auto-Brake=1, auto-Speed=1, status-suspended, auto-MinimalRiskCondition |
| 12 | Is there a lot of traffic on the way? | auto-TrafficJam, traffic | **traffic**=1, route=1, status-executing=1, traffic-signals, waypoint, status-arrived | **auto-TrafficJam**=1, route=1, **traffic**=1, auto-Stop=1, status-executing=1, auto-NoEntrySign |
| 13 | Can we avoid the motorway? | auto-Motorway, cmd-change |  | **auto-Motorway**=1, auto-Detour=1, auto-Horn |
| 14 | Take the next exit at the roundabout. | auto-Roundabout |  | **auto-Roundabout**=1, auto-Intersection, auto-Detour |
| 15 | Turn left at the junction. | auto-Intersection |  | **auto-Intersection**=1, auto-Wheel=1, auto-DirectionIndicator, auto-Roundabout, auto-Lane, auto-VehicleLight |
| 16 | Drop me off at the corner. | auto-PickUpSetDown, auto-Intersection | cmd-execute | **auto-Intersection**=1, ask-routes, cmd-execute, auto-Wiper, auto-Stop, **auto-PickUpSetDown** |
| 17 | Can you let me out on the sidewalk side? | auto-Pavement, auto-PickUpSetDown | mas, cmd-suspend, cmd-stop | **auto-Pavement**=1, auto-Door=1, auto-Carriageway, mas, auto-BuiltUpArea, cmd-suspend |
| 18 | Is the road slippery? | auto-RoadSurfaceCondition, auto-Grip | env-ice=1, road-state, env-pothole, env-water, traffic, traffic-signals | **auto-RoadSurfaceCondition**=1, env-ice=1, auto-Road=1, road-state, auto-RoadWorks, auto-RoadSegment |
| 19 | Is it raining outside? | auto-Rain, weather | **weather**=1, ask-view | **weather**=1, **auto-Rain**=1, ask-view, auto-OutsideTemperature, auto-Horn, auto-RemoteAssistant |
| 20 | Can you drive in this fog? | auto-Fog, auto-Visibility | weather=1, cmd-execute=1, status-executing, cmd-resume, ams, ask-routes | **auto-Fog**=1, auto-ODD=1, weather=1, cmd-execute=1, **auto-Visibility**, status-executing |
| 21 | Will there be ice on the road tonight? | env-ice | **env-ice**=1, status-arrived, weather, road-state, cmd-stop, env-pothole | **env-ice**=1, auto-Road=1, auto-Hail, auto-RoadSurfaceCondition, auto-Hazard, auto-TrafficJam |
| 22 | Turn on the air conditioning, it's hot. | auto-ClimateControl | weather, cmd-resume, cmd-execute, ask-view, cmd-stop, dialogue-amsroutes | **auto-ClimateControl**=1, auto-Wheel=1, auto-OutsideTemperature, env-wind, weather, auto-DirectionIndicator |
| 23 | Open the window a bit. | auto-Window |  | **auto-Window**=1, auto-Door, auto-Trunk, auto-Snow, env-ice, auto-Rain |
| 24 | Put my bags in the boot. | auto-Trunk |  | **auto-Trunk**=1 |
| 25 | How much battery is left? | auto-Battery | cav-state=1, failure | cav-state=1, auto-Fare=1, **auto-Battery**, failure, auto-DirectionIndicator, auto-ArrivalTime |
| 26 | How fast are we going? | auto-Speed | status-executing, cmd-resume | **auto-Speed**=1, auto-SpeedLimit, status-executing, cmd-resume, auto-Wiper, auto-Lane |
| 27 | What's the speed limit here? | auto-SpeedLimit | traffic-rules=1, cav-state=1, cmd-suspend, status-arrived, cmd-resume, cmd-execute | **auto-SpeedLimit**=1, traffic-rules=1, auto-Speed=1, cav-state=1, auto-SpeedLimitSign, auto-ClimateControl |
| 28 | Please drive slower. | auto-Speed | cmd-execute=1, status-executing, cmd-resume, ams, ask-routes | **auto-Speed**=1, cmd-execute=1, auto-ODD, status-executing, cmd-resume, ams |
| 29 | Is anyone driving this car? | auto-Driver, auto-ADS | cav=1, status-executing=1, cmd-stop, cav-state, cmd-execute, failure | **auto-Driver**=1, cav=1, auto-Car=1, status-executing=1, auto-RoadUserRole, **auto-ADS** |
| 30 | Are you a self-driving car? | auto-ADS, cav | **cav**=1, status-executing=1, cmd-stop, cav-state, cmd-execute, failure | **auto-ADS**=1, **cav**=1, auto-Car=1, status-executing=1, auto-DrivingAutomationLevel, cmd-stop |
| 31 | What level of autonomy do you have? | auto-DrivingAutomationLevel | status-arrived | auto-Battery, auto-FullDrivingAutomation, **auto-DrivingAutomationLevel**, auto-LevelCrossing, auto-ConditionalDrivingAutomation, auto-HighDrivingAutomation |
| 32 | What happens if you break down? | auto-DDTFallback, failure | mas, route, ask-routes | **auto-DDTFallback**, auto-PickUpSetDown, mas, auto-BusStop, ask-routes, auto-Parking |
| 33 | Why did we stop in the middle of the road? | auto-MinimalRiskCondition, status-stopped | status-suspended=1, cmd-stop=1, cmd-suspend, dialogue-amsroutes, road-state, env-pothole | status-suspended=1, **auto-MinimalRiskCondition**=1, cmd-stop=1, auto-Stop=1, auto-Road=1, auto-StopLine |
| 34 | Can I talk to a human operator? | auto-RemoteAssistant | hci | **auto-RemoteAssistant**=1, hci |
| 35 | There's an ambulance behind us. | auto-PriorityVehicle | cmd-stop, status-arrived, cmd-resume, cmd-execute, ask-view, dialogue-amsroutes | **auto-PriorityVehicle**=1, cmd-stop, auto-ArrivalTime, auto-NoEntrySign, auto-Hail, status-arrived |
| 36 | Watch out for that cyclist! | auto-Cyclist | mas, cmd-suspend, cmd-stop | **auto-Cyclist**=1, auto-Motorcyclist, mas, auto-BuiltUpArea, cmd-suspend, cmd-stop |
| 37 | Did you see the person crossing? | auto-Pedestrian, auto-PedestrianCrossing | ask-view, status-suspended, ess | **auto-PedestrianCrossing**=1, **auto-Pedestrian**, auto-LevelCrossing, status-suspended, ask-view, auto-Visibility |
| 38 | There's a pothole ahead. | env-pothole | **env-pothole**=1, cmd-execute, cmd-stop, status-arrived, cmd-resume, ask-view | **env-pothole**=1, auto-LightGreen, cmd-execute, auto-Hazard, cmd-stop, auto-ArrivalTime |
| 39 | Is that a dog on the road? | auto-AnimalOnRoad, auto-Hazard | road-state, env-pothole, env-water, traffic, traffic-signals, env-ice | **auto-AnimalOnRoad**=1, auto-Road=1, road-state, auto-RoadWorks, auto-RoadSegment, auto-RoadMarking |
| 40 | The road is flooded over there. | env-water | **env-water**=1, status-arrived, cmd-suspend, road-state, cmd-stop, env-pothole | **env-water**=1, auto-Road=1, auto-PickUpSetDown, auto-TrafficJam, auto-Lane, auto-ArrivalTime |
| 41 | Are there road works on this street? | auto-RoadWorks | status-arrived, road-state, cmd-stop, env-pothole, env-water, traffic | **auto-RoadWorks**=1, auto-Road=1, auto-OneWaySign, auto-Pavement, auto-TrafficJam, auto-ArrivalTime |
| 42 | Can we take a different way? | cmd-change, auto-Detour | route=1, **cmd-change**, waypoint, status-executing, route-list | route=1, **auto-Detour**, **cmd-change**, auto-GiveWaySign, auto-OneWaySign, auto-GiveWay |
| 43 | Stop at the bus stop. | auto-BusStop | cmd-stop=1, cmd-suspend, status-suspended, dialogue-amsroutes | **auto-BusStop**=1, cmd-stop=1, auto-Stop=1, auto-StopSign, auto-StopLine, auto-LightRed |
| 44 | Can you wait for me while I get some cash? | cmd-suspend | **cmd-suspend**=1, cmd-stop, ask-routes, dialogue-amsroutes, cav-aware | **cmd-suspend**=1, auto-TaxiRank, cmd-stop, cav-aware, ask-routes, dialogue-amsroutes |
| 45 | Go on, we can continue now. | cmd-resume | **cmd-resume**=1 | **cmd-resume**=1, auto-GiveWay |
| 46 | Let's go! | cmd-execute | **cmd-execute**=1, cmd-resume, ask-view, cmd-stop, dialogue-amsroutes | **cmd-execute**=1, auto-Trip, auto-ClimateControl, auto-Sensor, auto-LightRed, auto-LightGreen |
| 47 | Take me to the station. | ask-routes | **ask-routes**=1 | **ask-routes**=1 |
| 48 | I'd like to make a stop on the way. | auto-Stop | cmd-stop=1, route=1, status-executing=1, ask-routes, waypoint, cmd-suspend | **auto-Stop**=1, cmd-stop=1, route=1, status-executing=1, ask-routes, auto-StopSign |
| 49 | Where are we now? | point-of-view | **point-of-view**=1, cmd-resume | **point-of-view**=1, cmd-resume |
| 50 | Which road is this? | auto-Road | road-state, env-pothole, env-water, traffic, traffic-signals, env-ice | **auto-Road**=1, road-state, auto-RoadWorks, auto-RoadSegment, auto-RoadMarking, auto-RoadSurfaceCondition |
| 51 | Why aren't you overtaking? | traffic-rules | status-suspended | auto-ODD, status-suspended, auto-Horn, auto-NoParkingSign, auto-NoEntrySign, auto-Fog |
| 52 | Are we allowed to park here? | auto-NoParkingSign, auto-Parking | traffic-rules, cmd-suspend, status-arrived | **auto-Parking**=1, auto-ParkingPlace=1, **auto-NoParkingSign**, auto-SpeedLimit, traffic-rules, auto-PickUpSetDown |
| 53 | Is this a one-way street? | auto-OneWaySign | route=1, select-route, waypoint, cmd-change, status-executing, cav-aware | **auto-OneWaySign**=1, auto-Road=1, route=1, auto-Detour, select-route, auto-Pavement |
| 54 | Why are you indicating? | auto-DirectionIndicator | status-suspended | status-suspended, auto-TrafficJam, auto-MinimalRiskCondition, auto-ODD |
| 55 | Turn on the headlights. | auto-VehicleLight |  | auto-Wheel=1, auto-DirectionIndicator, auto-Intersection, **auto-VehicleLight**, auto-ClimateControl |
| 56 | Put the hazards on. | auto-HazardLights |  | **auto-HazardLights**=1 |
| 57 | Don't honk at them. | auto-Horn | waypoint, traffic-rules, weather, select-route, ask-routes | **auto-Horn**=1, auto-ODD, auto-NoParkingSign, auto-NoEntrySign, auto-Fog, waypoint |
| 58 | Do I need to wear my seat belt? | auto-SeatBelt | ask-routes | **auto-SeatBelt**=1, auto-Seat=1, env-pothole, auto-DrivingAutomationLevel, ask-routes |
| 59 | Can you move my seat back? | auto-Seat | cmd-resume, ams | **auto-Seat**=1, auto-SeatBelt, cmd-resume, ams, auto-Lane |
| 60 | Switch on the wipers. | auto-Wiper |  | **auto-Wiper**=1 |
| 61 | What time will we arrive? | auto-ArrivalTime | route-list, route, ask-routes | **auto-ArrivalTime**=1, route-list, route, ask-routes, auto-Parking, auto-RoadWorks |
| 62 | Are we there yet? | status-arrived | **status-arrived**=1, cmd-stop | **status-arrived**=1, auto-ArrivalTime, auto-NoEntrySign, auto-Hail, auto-HighDrivingAutomation, auto-TrafficJam |
| 63 | Is there a taxi rank near the hotel? | auto-TaxiRank | traffic, status-arrived, cmd-stop | **auto-TaxiRank**=1, auto-Taxi=1, traffic, auto-Fare, auto-Fog, auto-ArrivalTime |
| 64 | Is there a railway crossing ahead? | auto-LevelCrossing | cmd-execute, status-arrived, cmd-stop | **auto-LevelCrossing**=1, auto-PedestrianCrossing=1, auto-LightGreen, cmd-execute, auto-Pedestrian, auto-ArrivalTime |
| 65 | Why are you waiting at the white line? | auto-StopLine | status-suspended=1 | status-suspended=1, **auto-StopLine**=1, auto-RoadMarking, auto-StopSign, auto-TrafficJam, auto-MinimalRiskCondition |
| 66 | The policeman is waving us through. | auto-AuthorizedOfficial | remote-cav, ask-routes | **auto-AuthorizedOfficial**=1, remote-cav, auto-Tunnel, ask-routes |
| 67 | How windy is it? | env-wind | **env-wind**=1 | **env-wind**=1 |
| 68 | It's getting dark, can you still see? | auto-Illumination, auto-Sensor | ask-view, ess, cmd-resume, cmd-execute, cmd-stop, dialogue-amsroutes | ask-view, **auto-Sensor**, **auto-Illumination**, auto-Visibility, auto-Distance, auto-Fog |
| 69 | Who has the right of way here? | auto-GiveWay | route=1, status-arrived, cmd-suspend, ams, waypoint, hci | **auto-GiveWay**=1, route=1, status-arrived, auto-NoParkingSign, auto-PickUpSetDown, auto-Driver |
| 70 | Can you go through the tunnel? | auto-Tunnel | remote-cav, ask-routes | **auto-Tunnel**=1, remote-cav, ask-routes |
| 71 | Is it a long ride? | auto-Distance, auto-ArrivalTime | route-list, ask-routes | auto-Taxi=1, auto-Trip, route-list, **auto-ArrivalTime**, ask-routes |
| 72 | Which lane are we in? | auto-Lane |  | **auto-Lane**=1, auto-RoadWorks |
