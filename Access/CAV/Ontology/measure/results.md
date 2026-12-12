# The measure (N-54, M3332, 2026-11-29)

72 questions of a passenger in a taxi, 91 expected items; DKR (MMC-DKR-V2.5 as built, BM25, at most 6 items).

| Knowledge | Items | Recall | Questions fully answered | Questions with one expected item at least | Expected items found as named (Relevance 1) | Mean items returned | Expected among returned | Recall of expected items the question does not name | Recall on the expected items the old knowledge has |
|---|---|---|---|---|---|---|---|---|---|
| old | 36 | 0.18 (16/91) | 9/72 | 16/72 | 14 | 3.1 | 0.07 | 0.13 (of 23) | 0.80 (of 20) |
| new | 132 | 0.89 (81/91) | 62/72 | 69/72 | 69 | 5.6 | 0.20 | 0.57 (of 23) | 0.75 (of 20) |
| new+signs+rules | 377 | 0.88 (80/91) | 61/72 | 69/72 | 69 | 5.7 | 0.20 | 0.52 (of 23) | 0.75 (of 20) |

With the relations of the ontology (simulated, not built): the items DKR returns with the new knowledge plus their 1-hop neighbours (assertions and subclass links): recall 0.92 (84/91), 6.7 items added per question on average.

Expected items gained by the relations:

- Q17 "Can you let me out on the sidewalk side?": auto-PickUpSetDown
- Q18 "Is the road slippery?": auto-Grip
- Q39 "Is that a dog on the road?": auto-Hazard

## Per question

| N | Question | Expected | Old: returned | New: returned |
|---|---|---|---|---|
| 1 | Stop at the lights, please. | auto-TrafficLight, cmd-suspend | cmd-stop=1, traffic-signals, **cmd-suspend**, status-suspended, dialogue-amsroutes | **auto-TrafficLight**=1, auto-Stop=1, cmd-stop=1, auto-VehicleLight, auto-HazardLights, traffic-signals |
| 2 | Is it far? | auto-Distance | route-list | **auto-Distance**=1, auto-Visibility, route-list, auto-Battery |
| 3 | Pull over here. | cmd-suspend, auto-PickUpSetDown | **cmd-suspend**=1, status-arrived | **auto-PickUpSetDown**=1, **cmd-suspend**=1, auto-MinimalRiskCondition, auto-EmergencyStoppingPlace, auto-Parking, auto-SpeedLimit |
| 4 | What's that sign? | auto-RoadSign | traffic-signals, cmd-resume, cmd-execute, ask-view, cmd-stop, dialogue-amsroutes | **auto-RoadSign**=1, auto-SpeedLimitSign, auto-StopSign, auto-GiveWaySign, auto-AuthorizedOfficial, auto-OneWaySign |
| 5 | Open the door. | auto-Door |  | **auto-Door**=1, auto-Window, auto-Trunk, auto-Hail, auto-Car, auto-Fog |
| 6 | How long until we get there? | auto-ArrivalTime | cmd-stop, ask-routes, route-list, status-arrived | **auto-ArrivalTime**=1, cmd-stop, auto-TrafficJam, status-arrived, ask-routes, auto-Trip |
| 7 | How much will this cost? | auto-Fare |  | **auto-Fare**=1, auto-Battery, auto-ArrivalTime, traffic, auto-Distance, auto-DrivingAutomationLevel |
| 8 | Can I pay by card? | auto-Fare |  | **auto-Fare**=1 |
| 9 | Why are we stopping? The light is red. | auto-LightRed | traffic-signals, status-suspended, cav-aware | **auto-LightRed**=1, auto-TrafficLight=1, auto-TrafficLightState, traffic-signals, auto-EmergencyStoppingPlace, auto-MinimalRiskCondition |
| 10 | Is the light green yet? | auto-LightGreen | traffic-signals, status-arrived, cav-aware | **auto-LightGreen**=1, auto-TrafficLight=1, auto-TrafficLightState=1, auto-LightArrow, traffic-signals, status-arrived |
| 11 | Why did you slow down at the zebra? | auto-PedestrianCrossing | mas=1, status-suspended, route | auto-Brake=1, mas=1, **auto-PedestrianCrossing**=1, auto-Speed=1, auto-MinimalRiskCondition, status-suspended |
| 12 | Is there a lot of traffic on the way? | auto-TrafficJam, traffic | **traffic**=1, route=1, status-executing=1, traffic-signals, waypoint, status-arrived | **traffic**=1, **auto-TrafficJam**=1, auto-Stop=1, route=1, status-executing=1, auto-ParkingPlace |
| 13 | Can we avoid the motorway? | auto-Motorway, cmd-change |  | **auto-Motorway**=1, auto-Detour=1, auto-Tunnel, auto-Horn, env-pothole, auto-TrafficJam |
| 14 | Take the next exit at the roundabout. | auto-Roundabout |  | **auto-Roundabout**=1, auto-Intersection, auto-RoadSegment, auto-Detour, auto-Pavement |
| 15 | Turn left at the junction. | auto-Intersection |  | **auto-Intersection**=1, auto-Wheel=1, auto-DirectionIndicator, auto-Lane, auto-ClimateControl, auto-Distance |
| 16 | Drop me off at the corner. | auto-PickUpSetDown, auto-Intersection | cmd-execute | ask-routes=1, **auto-Intersection**=1, **auto-PickUpSetDown**, auto-Stop, cmd-execute, cmd-stop |
| 17 | Can you let me out on the sidewalk side? | auto-Pavement, auto-PickUpSetDown | mas, cmd-suspend, cmd-stop | **auto-Pavement**=1, cmd-stop=1, auto-Door=1, auto-Carriageway, env-wind, auto-Hazard |
| 18 | Is the road slippery? | auto-RoadSurfaceCondition, auto-Grip | env-ice=1, road-state, env-pothole, env-water, traffic, traffic-signals | **auto-RoadSurfaceCondition**=1, env-ice=1, auto-Road=1, auto-AnimalOnRoad, road-state, auto-Debris |
| 19 | Is it raining outside? | auto-Rain, weather | **weather**=1, ask-view | **weather**=1, **auto-Rain**=1, auto-OutsideTemperature, ask-view, point-of-view, auto-Horn |
| 20 | Can you drive in this fog? | auto-Fog, auto-Visibility | weather=1, cmd-execute=1, status-executing, cmd-resume, ams, ask-routes | **auto-Fog**=1, auto-ODD=1, cmd-execute=1, weather=1, **auto-Visibility**, auto-DrivingAutomationLevel |
| 21 | Will there be ice on the road tonight? | env-ice | **env-ice**=1, status-arrived, weather, road-state, cmd-stop, env-pothole | **env-ice**=1, auto-Road=1, auto-Hazard, auto-Hail, auto-RoadSurfaceCondition, auto-Snow |
| 22 | Turn on the air conditioning, it's hot. | auto-ClimateControl | weather, cmd-resume, cmd-execute, ask-view, cmd-stop, dialogue-amsroutes | **auto-ClimateControl**=1, auto-Wheel=1, auto-OutsideTemperature, env-wind, auto-DirectionIndicator, weather |
| 23 | Open the window a bit. | auto-Window |  | **auto-Window**=1, auto-Door, auto-Trunk, auto-Speed, auto-Hail, auto-Car |
| 24 | Put my bags in the boot. | auto-Trunk |  | **auto-Trunk**=1, auto-SeatBelt, auto-DirectionIndicator, auto-HazardLights |
| 25 | How much battery is left? | auto-Battery | cav-state=1, failure | **auto-Battery**=1, auto-Fare=1, cav-state=1, auto-ArrivalTime, auto-Distance, failure |
| 26 | How fast are we going? | auto-Speed | status-executing, cmd-resume | **auto-Speed**=1, auto-SpeedLimit, status-executing, weather, auto-Wiper, ask-routes |
| 27 | What's the speed limit here? | auto-SpeedLimit | traffic-rules=1, cav-state=1, cmd-suspend, status-arrived, cmd-resume, cmd-execute | **auto-SpeedLimit**=1, traffic-rules=1, auto-Speed=1, cav-state=1, auto-SpeedLimitSign, auto-PickUpSetDown |
| 28 | Please drive slower. | auto-Speed | cmd-execute=1, status-executing, cmd-resume, ams, ask-routes | **auto-Speed**=1, cmd-execute=1, auto-ODD, auto-DrivingAutomationLevel, status-executing, env-water |
| 29 | Is anyone driving this car? | auto-Driver, auto-ADS | cav=1, status-executing=1, cmd-stop, cav-state, cmd-execute, failure | **auto-Driver**=1, cav=1, auto-Car=1, status-executing=1, **auto-ADS**, auto-RoadUserRole |
| 30 | Are you a self-driving car? | auto-ADS, cav | **cav**=1, status-executing=1, cmd-stop, cav-state, cmd-execute, failure | **auto-ADS**=1, **cav**=1, auto-Car=1, status-executing=1, auto-DrivingAutomationLevel, auto-Driver |
| 31 | What level of autonomy do you have? | auto-DrivingAutomationLevel | status-arrived | **auto-DrivingAutomationLevel**, auto-FullDrivingAutomation, auto-Battery, auto-LevelCrossing, auto-ConditionalDrivingAutomation, auto-HighDrivingAutomation |
| 32 | What happens if you break down? | auto-DDTFallback, failure | **failure**=1, mas, route, ask-routes | **failure**=1, **auto-DDTFallback**, auto-PickUpSetDown, mas, ask-routes, auto-BusStop |
| 33 | Why did we stop in the middle of the road? | auto-MinimalRiskCondition, status-stopped | status-suspended=1, cmd-stop=1, cmd-suspend, dialogue-amsroutes, road-state, env-pothole | **auto-MinimalRiskCondition**=1, status-suspended=1, auto-Stop=1, cmd-stop=1, auto-Road=1, auto-Brake |
| 34 | Can I talk to a human operator? | auto-RemoteAssistant | hci | **auto-RemoteAssistant**=1, hci |
| 35 | There's an ambulance behind us. | auto-PriorityVehicle | cmd-stop, status-arrived, cmd-resume, cmd-execute, ask-view, dialogue-amsroutes | **auto-PriorityVehicle**=1, point-of-view, auto-StopLine, auto-Hazard, auto-Car, auto-Stop |
| 36 | Watch out for that cyclist! | auto-Cyclist | mas, cmd-suspend, cmd-stop | **auto-Cyclist**=1, auto-Hazard=1, auto-Pedestrian, auto-Motorcyclist, cmd-stop, mas |
| 37 | Did you see the person crossing? | auto-Pedestrian, auto-PedestrianCrossing | ask-view, status-suspended, ess | **auto-PedestrianCrossing**=1, **auto-Pedestrian**, auto-LevelCrossing, auto-Sensor, auto-Visibility, ask-view |
| 38 | There's a pothole ahead. | env-pothole | **env-pothole**=1, cmd-execute, cmd-stop, status-arrived, cmd-resume, ask-view | **env-pothole**=1, auto-Hazard, auto-StopSign, auto-LightGreen, auto-RoadWorks, auto-TrafficJam |
| 39 | Is that a dog on the road? | auto-AnimalOnRoad, auto-Hazard | road-state, env-pothole, env-water, traffic, traffic-signals, env-ice | **auto-AnimalOnRoad**=1, auto-Road=1, auto-RoadSurfaceCondition, road-state, auto-Debris, auto-RoadSegment |
| 40 | The road is flooded over there. | env-water | **env-water**=1, status-arrived, cmd-suspend, road-state, cmd-stop, env-pothole | **env-water**=1, auto-Road=1, auto-ParkingPlace, auto-PickUpSetDown, auto-Parking, auto-Hazard |
| 41 | Are there road works on this street? | auto-RoadWorks | status-arrived, road-state, cmd-stop, env-pothole, env-water, traffic | **auto-RoadWorks**=1, auto-Road=1, auto-OneWaySign, auto-Pavement, auto-Hazard, auto-TrafficJam |
| 42 | Can we take a different way? | cmd-change, auto-Detour | route=1, **cmd-change**, waypoint, status-executing, route-list | route=1, **cmd-change**, **auto-Detour**, auto-OneWaySign, auto-GiveWaySign, waypoint |
| 43 | Stop at the bus stop. | auto-BusStop | cmd-stop=1, cmd-suspend, status-suspended, dialogue-amsroutes | **auto-BusStop**=1, auto-Stop=1, cmd-stop=1, auto-StopSign, auto-Taxi, auto-EmergencyStoppingPlace |
| 44 | Can you wait for me while I get some cash? | cmd-suspend | **cmd-suspend**=1, cmd-stop, ask-routes, dialogue-amsroutes, cav-aware | **cmd-suspend**=1, auto-TaxiRank, cmd-stop, cav-aware, dialogue-amsroutes, ask-routes |
| 45 | Go on, we can continue now. | cmd-resume | **cmd-resume**=1 | **cmd-resume**=1, cmd-execute, auto-GiveWay, auto-Brake, auto-ADS, auto-DDTFallback |
| 46 | Let's go! | cmd-execute | **cmd-execute**=1, cmd-resume, ask-view, cmd-stop, dialogue-amsroutes | **cmd-execute**=1, cmd-resume, auto-LightAmber, auto-Trip, auto-Sensor, auto-ClimateControl |
| 47 | Take me to the station. | ask-routes | **ask-routes**=1 | **ask-routes**=1, auto-BusStop, auto-Battery |
| 48 | I'd like to make a stop on the way. | auto-Stop | cmd-stop=1, route=1, status-executing=1, ask-routes, waypoint, cmd-suspend | **auto-Stop**=1, route=1, cmd-stop=1, status-executing=1, ask-routes, auto-StopSign |
| 49 | Where are we now? | point-of-view | cmd-resume | cmd-execute, cmd-resume, auto-Brake, auto-ADS |
| 50 | Which road is this? | auto-Road | road-state, env-pothole, env-water, traffic, traffic-signals, env-ice | **auto-Road**=1, auto-RoadSurfaceCondition, auto-AnimalOnRoad, road-state, auto-Debris, auto-RoadSegment |
| 51 | Why aren't you overtaking? | traffic-rules | status-suspended | auto-Horn, auto-ODD, auto-MinimalRiskCondition, status-suspended, auto-Brake, auto-NoEntrySign |
| 52 | Are we allowed to park here? | auto-NoParkingSign, auto-Parking | traffic-rules, cmd-suspend, status-arrived | **auto-Parking**=1, auto-ParkingPlace=1, traffic-rules=1, **auto-NoParkingSign**, auto-SpeedLimit, auto-ODD |
| 53 | Is this a one-way street? | auto-OneWaySign | route=1, select-route, waypoint, cmd-change, status-executing, cav-aware | **auto-OneWaySign**=1, auto-Road=1, route=1, auto-Detour, select-route, auto-Pavement |
| 54 | Why are you indicating? | auto-DirectionIndicator | status-suspended | auto-MinimalRiskCondition, status-suspended, auto-Brake, auto-TrafficJam, auto-Horn, auto-ODD |
| 55 | Turn on the headlights. | auto-VehicleLight |  | **auto-VehicleLight**=1, auto-Wheel=1, auto-DirectionIndicator, auto-Intersection, auto-ClimateControl, auto-GiveWay |
| 56 | Put the hazards on. | auto-HazardLights |  | **auto-HazardLights**=1, auto-Trunk, auto-SeatBelt, auto-DirectionIndicator |
| 57 | Don't honk at them. | auto-Horn | waypoint, traffic-rules, weather, select-route, ask-routes | **auto-Horn**=1, auto-ODD, auto-NoEntrySign, auto-NoParkingSign, auto-GiveWay, auto-Fog |
| 58 | Do I need to wear my seat belt? | auto-SeatBelt | ask-routes | **auto-SeatBelt**=1, auto-Seat=1, env-pothole, auto-DrivingAutomationLevel, auto-RemoteAssistant, ask-routes |
| 59 | Can you move my seat back? | auto-Seat | cmd-resume, ams | **auto-Seat**=1, auto-SeatBelt, auto-Lane, auto-Trunk, ams, cmd-execute |
| 60 | Switch on the wipers. | auto-Wiper |  | **auto-Wiper**=1, auto-VehicleLight, auto-HazardLights, auto-ADS |
| 61 | What time will we arrive? | auto-ArrivalTime | route-list, route, ask-routes | **auto-ArrivalTime**=1, route-list, status-arrived, route, ask-routes, auto-Parking |
| 62 | Are we there yet? | status-arrived | **status-arrived**=1, cmd-stop | **status-arrived**=1, auto-NoEntrySign, auto-TrafficJam, auto-Hazard, auto-Detour, auto-ArrivalTime |
| 63 | Is there a taxi rank near the hotel? | auto-TaxiRank | traffic, status-arrived, cmd-stop | **auto-TaxiRank**=1, auto-Taxi=1, traffic, auto-Fog, cav, auto-Fare |
| 64 | Is there a railway crossing ahead? | auto-LevelCrossing | cmd-execute, status-arrived, cmd-stop | **auto-LevelCrossing**=1, auto-PedestrianCrossing=1, auto-Pedestrian, auto-Hazard, auto-StopSign, auto-RoadWorks |
| 65 | Why are you waiting at the white line? | auto-StopLine | status-suspended=1 | **auto-StopLine**=1, status-suspended=1, auto-RoadMarking, auto-MinimalRiskCondition, auto-StopSign, auto-NoParkingSign |
| 66 | The policeman is waving us through. | auto-AuthorizedOfficial | remote-cav, ask-routes | **auto-AuthorizedOfficial**=1, auto-Tunnel, remote-cav, env-water, auto-BuiltUpArea, ask-routes |
| 67 | How windy is it? | env-wind | **env-wind**=1 | **env-wind**=1 |
| 68 | It's getting dark, can you still see? | auto-Illumination, auto-Sensor | ask-view, ess, cmd-resume, cmd-execute, cmd-stop, dialogue-amsroutes | **auto-Illumination**, **auto-Sensor**, ask-view, auto-Visibility, point-of-view, auto-Distance |
| 69 | Who has the right of way here? | auto-GiveWay | route=1, status-arrived, cmd-suspend, ams, waypoint, hci | **auto-GiveWay**=1, route=1, status-arrived, auto-Driver, auto-PickUpSetDown, auto-NoParkingSign |
| 70 | Can you go through the tunnel? | auto-Tunnel | remote-cav, ask-routes | **auto-Tunnel**=1, remote-cav, env-water, auto-BuiltUpArea, ask-routes |
| 71 | Is it a long ride? | auto-Distance, auto-ArrivalTime | route-list, ask-routes | auto-Taxi=1, auto-Trip, **auto-ArrivalTime**, route-list, cmd-stop, auto-TrafficJam |
| 72 | Which lane are we in? | auto-Lane |  | **auto-Lane**=1, auto-EmergencyStoppingPlace, auto-RoadWorks |
