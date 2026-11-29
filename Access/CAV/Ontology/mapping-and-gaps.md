# The mapping to MPAI and the gaps (N-54, M3332, 2026-11-29)

Each element of the ontology and where MPAI (CAV-TEC V2.0, OSD V1.5) holds it; every holder was checked: schema property path, enum value, SignID or RuleID of the Traffic Rules data.

| Element | MPAI holder(s) |
|---|---|
| Road | CAV2/Road.json#RoadID; CAV2/Road.json#RoadCategory; CAV2/RoadAttributes.json#Types |
| Carriageway | CAV2/Road.json#Segments |
| Lane | CAV2/Road.json#Segments; CAV2/RoadAttributes.json#NumberOfLanes; CAV2/FullEnvironmentDescriptors.json#EgoPlacement.Lane |
| Intersection | SIGN:A-Intersection-With-General-Priority-Rule; RULE:VC68-18-4 |
| Roundabout | SIGN:A-Roundabout-Ahead; SIGN:D-Compulsory-Roundabout |
| Level-crossing | SIGN:A-Level-Crossing-With-Gates; RULE:VC68-19 |
| Motorway | CAV2/Road.json#RoadCategory; CAV2/RoadAttributes.json#Types; SIGN:E-Motorway; RULE:VC68-25-1 |
| Built-up area | CAV2/Road.json#RoadCategory; SIGN:E-Beginning-Of-A-Built-Up-Area |
| Road Segment | CAV2/Road.json#Segments; CAV2/Route.json#RouteSegments |
| Pedestrian crossing | SIGN:E-Pedestrian-Crossing; SIGN:Markings-Parallel-Stripes; RULE:VC68-21-1b |
| Pavement | RULE:VC68-20-2 |
| Stop line | SIGN:Markings-Stop-Line; CAV2/RoadSignsAndSignals.json#RoadMarkings |
| Tunnel | SIGN:E-Tunnel; RULE:VC68-32 |
| Bus stop | SIGN:E-Bus-Stop; RULE:VC68-21-2 |
| Parking place | SIGN:E-Parking |
| Emergency stopping place | SIGN:E-Emergency-Stopping-Place |
| Road works | SIGN:A-Road-Works; CAV2/RoadState.json#DynamicRoadGeometry.LaneClosures; RULE:VC68-34-4 |
| Traffic Signals | CAV2/RoadSignsAndSignals.json#Header; CAV2/TrafficSignObjects.json#TrafficSignObject |
| Road sign | CAV2/TrafficSignObjects.json#TrafficSignObject.TrafficObjects.RecognisedRoadSign; CAV2/TrafficRules.json#Signs |
| Danger warning sign | CAV2/RoadSignsAndSignals.json#DangerWarningSigns; CAV2/TrafficRules.json#Signs |
| Priority sign | CAV2/RoadSignsAndSignals.json#PrioritySigns; CAV2/TrafficRules.json#Signs |
| Prohibitory or restrictive sign | CAV2/RoadSignsAndSignals.json#ProhibitorySigns; CAV2/TrafficRules.json#Signs |
| Mandatory sign | CAV2/RoadSignsAndSignals.json#MandatorySigns; CAV2/TrafficRules.json#Signs |
| Special regulation sign | CAV2/RoadSignsAndSignals.json#SpecialRegulationSigns; CAV2/TrafficRules.json#Signs |
| Information, facilities or service sign | CAV2/RoadSignsAndSignals.json#InformatorySigns; CAV2/TrafficRules.json#Signs |
| Direction, position or indication sign | CAV2/TrafficRules.json#Signs |
| Additional panel | CAV2/TrafficRules.json#Signs |
| STOP sign | SIGN:B-Stop; RULE:VC68-5-1 |
| GIVE WAY sign | SIGN:B-Give-Way |
| Maximum speed sign | SIGN:C-Maximum-Speed-Limited-To-The-Figure-Indicated |
| NO ENTRY sign | SIGN:C-No-Entry |
| PARKING PROHIBITED sign | SIGN:C-Parking-Prohibited; RULE:VC68-23-3 |
| ONE-WAY sign | SIGN:E-One-Way |
| Traffic light signal | CAV2/RoadSignsAndSignals.json#TrafficLightSignals; SIGN:Lights-Red; RULE:VC68-5-2 |
| Traffic light state | SIGN:Lights-Green |
| Red | SIGN:Lights-Red |
| Amber | SIGN:Lights-Amber |
| Green | SIGN:Lights-Green |
| Amber flashing | SIGN:Lights-Amber-Flashing-Light-Or-Two-Amber-Lights-Flashing-Alternately |
| Arrow | SIGN:Lights-Arrows |
| Road marking | CAV2/RoadSignsAndSignals.json#RoadMarkings; SIGN:Markings-Broken-Line |
| Traffic Rules | CAV2/TrafficRules.json#Rules; CAV2/TrafficRules.json#Jurisdiction |
| Required behaviour | CAV2/TrafficRules.json#Signs |
| Give way | SIGN:B-Give-Way; RULE:VC68-18-4 |
| Speed limit | CAV2/RoadAttributes.json#MaxSpeed; CAV2/RoadAttributes.json#MinSpeed; SIGN:C-Maximum-Speed-Limited-To-The-Figure-Indicated; RULE:VC68-13-5 |
| Authorized official | RULE:VC68-6-2; RULE:VC68-6-4 |
| Power-driven vehicle | CAV2/VehicleTypes.json=Car; CAV2/CAVIdentifier.json#CAVIdentifier |
| Car | CAV2/VehicleTypes.json=Car |
| Taxi | CAV2/VehicleTypes.json=Car |
| Connected Autonomous Vehicle | CAV2/CAVIdentifier.json#CAVIdentifier |
| Ego CAV | CAV2/FullEnvironmentDescriptors.json#EgoSpatialAttitude |
| Remote CAV | CAV2/EgoRemoteAMSMessage.json#CAVIdentifier |
| Door | RULE:VC68-24 |
| Seat | CAV2/PersonalPreferences.json#PersonalPreferenceData.SeatPosition |
| Vehicle lights | RULE:VC68-32; RULE:VC68-33 |
| Direction indicator | RULE:VC68-14-3; CAV2/BasicEnvironmentDescriptors.json#BasicEnvironmentObjects |
| Hazard warning lights | RULE:VC68-23-5 |
| Horn | RULE:VC68-28 |
| Traction battery | CAV2/CAVState.json#CAVState.BatteryState.Percentage; CAV2/FailureIDs.json=BatteryLow |
| Brake | CAV2/BrakeCommand.json#BrakeCommand; CAV2/CAVState.json#CAVState.BrakeResponsiveness |
| Motor | CAV2/MotorCommand.json#MotorCommand |
| Wheel | CAV2/WheelCommand.json#WheelCommand |
| Environment Sensing Technology | CAV2/ESSSceneDescriptors.json#ESSSceneDescriptors |
| CAV State | CAV2/CAVState.json#CAVState |
| Speed | CAV2/SpatialData.json#SpatialData; CAV2/MotorResponse.json#AchievedVelocity |
| Failure | CAV2/FailureIDs.json=Mechanics; CAV2/AMSHCIMessage.json#AMSMessage.FailureID |
| Trip | CAV2/AMSHCIMessage.json#HCIMessage.RequestedRoutes; CAV2/AMSHCIMessage.json#AMSMessage.RouteStatus |
| Origin | CAV2/Route.json#RouteSegments.WayPoint1ID; OSD/PointOfView.json#PointOfViewID |
| Destination | CAV2/AMSHCIMessage.json#HCIMessage.RequestedRoutes; CAV2/Route.json#RouteSegments.WayPoint2ID |
| Route | CAV2/Route.json#RouteSegments |
| Waypoint | CAV2/Route.json#RouteSegments.WayPoint1ID |
| Stop | CAV2/AMSHCIMessage.json#HCIMessage.RequestedRoutes |
| Arrival | CAV2/AMSHCIMessage.json=Arrived |
| Estimated arrival time | CAV2/Route.json#RouteSegments.EstimatedArrDepSpaceTime |
| Distance | CAV2/RoadAttributes.json#Length |
| Standing (pick up or set down) | CAV2/RouteCommandIDs.json=Suspend; RULE:VC68-23-3 |
| Parking | SIGN:C-Parking-Prohibited |
| Route Command Execute | CAV2/RouteCommandIDs.json=Execute |
| Route Command Suspend | CAV2/RouteCommandIDs.json=Suspend |
| Route Command Resume | CAV2/RouteCommandIDs.json=Resume |
| Route Command Change | CAV2/RouteCommandIDs.json=Change |
| Route Command Stop | CAV2/RouteCommandIDs.json=Stop |
| Route Command | CAV2/AMSHCIMessage.json#HCIMessage.RouteCommand |
| Route Status | CAV2/AMSHCIMessage.json#AMSMessage.RouteStatus.Status |
| Offline Map | OSD/OfflineMapObject.json#OfflineMapObjectID |
| Point of View | OSD/PointOfView.json#CartPosition; OSD/PointOfView.json#Orientation |
| Traffic jam | CAV2/RoadState.json#TrafficJam.EstimatedDelay; SIGN:A-Traffic-Congestion |
| Detour | CAV2/RouteCommandIDs.json=Change; CAV2/RoadState.json#Hazard.RecommendedAction |
| Road user | CAV2/TrafficRules.json#Rules |
| Driver | RULE:VC68-8-1; RULE:VC68-34bis |
| Passenger | CAV2/PersonalProfile.json#PersonalProfileData; CAV2/PersonalPreferences.json#PersonalPreferenceData |
| Pedestrian | RULE:VC68-20-6; CAV2/BasicEnvironmentDescriptors.json#BasicEnvironmentObjects; OSD/InstanceIdentifier.json#InstanceIdentifierData.Taxonomy.TaxonomyDataURI |
| Cyclist | RULE:VC68-27; CAV2/VehicleTypes.json=Bicycle; OSD/InstanceIdentifier.json#InstanceIdentifierData.InstanceLabel |
| Motor cyclist | CAV2/VehicleTypes.json=Motorcycle |
| Priority vehicle | RULE:VC68-34-1; CAV2/AMSAlertMessageIDs.json=Ambulance; CAV2/TrafficSignObjects.json#TrafficSignObject.TrafficObjects.PriorityInformation |
| Weather | CAV2/WeatherData.json#WeatherData |
| Rain | CAV2/WeatherData.json#WeatherData.Rain |
| Snow | CAV2/WeatherData.json#WeatherData.Snow |
| Fog | CAV2/WeatherData.json#WeatherData.Fog |
| Ice | CAV2/WeatherData.json#WeatherData.Ice |
| Wind | CAV2/WeatherData.json#WeatherData.WindConditions |
| Hail | CAV2/WeatherData.json#WeatherData.Hail |
| Air temperature | CAV2/WeatherData.json#WeatherData.Temperature |
| Illumination | RULE:VC68-32 |
| Visibility | CAV2/WeatherData.json#WeatherData.Fog |
| Road surface condition | CAV2/RoadState.json#SurfaceCondition |
| Grip | CAV2/RoadState.json#SurfaceCondition.FrictionCoefficientEstimate |
| Hazard | CAV2/RoadState.json#Hazard.HazardType |
| Pothole | CAV2/RoadState.json#Hazard.HazardType |
| Debris | CAV2/RoadState.json#Hazard.HazardType |
| Animal on the road | CAV2/RoadState.json#Hazard.HazardType |
| Flooding | CAV2/RoadState.json#Hazard.HazardType |
| Traffic | CAV2/RoadState.json#TrafficFlow |
| Automated driving system | RULE:VC68-34bis |
| Dynamic driving task | CAV2/AMSMASMessage.json#AMSMessage |
| Fallback | CAV2/AMSHCIMessage.json#AMSMessage.FailureID |
| Minimal risk condition | CAV2/AMSHCIMessage.json=Stopped |

## What MPAI has no place for (proposals for CAV-TEC, not edited)

| Element | Gap |
|---|---|
| Carriageway | No Carriageway in Road (CAV-ROA): a Road has Segments and Lanes, not the carriageways that separate the two directions (needed for VC68-10-4). |
| Intersection | No Junction element in Road (CAV-ROA) or the Offline Map Data Types: an intersection is known only through its signs; OpenDRIVE 1.9.0 cl. 12 has Junction and connecting roads. |
| Roundabout | No Roundabout in Road (CAV-ROA); only its signs. |
| Pavement | No Pavement (sidewalk) or kerb in Road (CAV-ROA): where a passenger may alight safely is not represented. |
| Stop line | Road Signs and Signals (CAV-RSS) says only that Road Markings are present: no kind of marking (stop line) and no position. |
| Parking place | No parking place in the Offline Map Data Types or Road; only the sign. |
| Taxi rank | No taxi rank in CAV-TEC; for an MMM taxi it is a Way Point of the Offline Map (Domain Instance layer). |
| Direction, position or indication sign | Road Signs and Signals (CAV-RSS) has no field for category G (direction, position or indication signs); Traffic Rules (CAV-TRR) Signs has it. |
| Additional panel | Road Signs and Signals (CAV-RSS) has no field for category H (additional panels); Traffic Rules (CAV-TRR) Signs has it. |
| Traffic light signal | Road Signs and Signals (CAV-RSS) says only that a Traffic Light Signal is present: it has no state (red/amber/green/arrow/flashing), no position and no phase timing; the state is what a passenger asks about and what the CAV obeys. |
| Traffic light state | No Traffic Light State Data Type in CAV-TEC (see Traffic light signal). |
| Authorized official | No way in CAV-TEC to describe an official's instruction (perceived gestures) to the AMS; Traffic Sign Objects has only PriorityInformation Police. |
| Taxi | No vehicle use (taxi, private, bus) in CAV-TEC; Vehicle Types has 'Car' only. |
| Roadside Unit | No Roadside Unit message Data Type distinct from the Remote AMS/HCI messages. |
| Door | No HCI-to-vehicle command in CAV-TEC for doors: the AMS-HCI Message carries Route requests and Route Commands only; VSS names the signal (Vehicle.Cabin.Door.*.IsOpen, IsLocked). |
| Window | No HCI-to-vehicle command in CAV-TEC for windows: the AMS-HCI Message carries Route requests and Route Commands only; VSS names the signal (Vehicle.Cabin.Door.*.Window). |
| Seat belt | No HCI-to-vehicle command in CAV-TEC for seat belts: the AMS-HCI Message carries Route requests and Route Commands only; VSS names the signal (Vehicle.Cabin.Seat.*.IsBelted). |
| Vehicle lights | No HCI-to-vehicle command in CAV-TEC for lights: the AMS-HCI Message carries Route requests and Route Commands only; VSS names the signal (Vehicle.Body.Lights.Beam.Low.IsOn, Fog.Front.IsOn). |
| Hazard warning lights | No HCI-to-vehicle command in CAV-TEC for hazard lights: the AMS-HCI Message carries Route requests and Route Commands only; VSS names the signal (Vehicle.Body.Lights.Hazard.IsSignaling). |
| Windscreen wiper | No HCI-to-vehicle command in CAV-TEC for wipers: the AMS-HCI Message carries Route requests and Route Commands only; VSS names the signal (Vehicle.Body.Windshield.Front.Wiping.Mode). |
| Climate control | No HCI-to-vehicle command in CAV-TEC for climate: the AMS-HCI Message carries Route requests and Route Commands only; VSS names the signal (Vehicle.Cabin.HVAC.*). |
| Trunk | No HCI-to-vehicle command in CAV-TEC for the trunk: the AMS-HCI Message carries Route requests and Route Commands only; VSS names the signal (Vehicle.Body.Trunk.Rear.IsOpen). |
| Traction battery | No remaining range (VSS Vehicle.Powertrain.TractionBattery.Range) in CAV State. |
| Speed | The AMS-HCI Message carries no speed for the passenger and no request to drive slower or faster (Personal Preferences has only PreferredDrivingStyle). |
| Trip | No Trip in CAV-TEC: what a passenger books (origin, destination, stops, passengers, fare, booking) has no Data Type; the Route is the CAV's path. |
| Distance | No length or remaining distance in Route (CAV-RTE): only the Road Attributes Length of a road segment. |
| Fare | No fare, payment or receipt in CAV-TEC; a taxi CAV needs them (the MMM taxi of N-52 has its own). |
| Standing (pick up or set down) | No 'stop here to set down' command: Route Command Suspend halts the Route but does not say where it is lawful to stand (VC68-23-3). |
| Pedestrian | CAV-TEC fixes no Taxonomy for the Instance Identifier (OSD-IID) of an Environment Object, so 'pedestrian', 'cyclist', 'car' are free labels; this ontology could be it (TaxonomyDataURI = automobile.ttl, TaxonomyLevelIDs = RoadUserRole, Pedestrian). |
| Remote assistant | No remote assistance or human operator in CAV-TEC: the passenger who asks for a person has nowhere to go. |
| Illumination | No illumination (day/night, low sun) in Weather Data (CAV-WDT) or Road State (CAV-RDS), though VC68-32 depends on it. |
| Operational design domain | No Operational Design Domain in CAV-TEC: the CAV cannot tell a passenger that a place or a condition is outside what it is designed for. |
| Level of driving automation | No level of driving automation in CAV-TEC (CAV Identifier has no field for it). |
| Fallback | No fallback or minimal risk manoeuvre in the AMS-HCI Message: the passenger is told a FailureID but not what the CAV does about it. |
