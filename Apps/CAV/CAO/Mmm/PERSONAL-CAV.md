# The personal CAV (2026-12-12) - what exists, what the ride needs

Status: a note from the discussion of 2026-12-12 and the reading of the code. Nothing of the personal CAV is built. The taxi CAV is not to be touched.

## The ride, as told

Pete is asked to call "my CAV". The H-User goes out of the apartment and finds its CAV in front of it. It says "take me out for a ride". The CAV recognises its face and voice with an outside camera, before it is on board; the door opens and the H-User gets in. It says "Take me to X, with a stop at Y" (X the Proving Ground, Y perhaps a stadium), and "Stop", "pause the ride", "carry on". It asks "How is the battery?", "Are we there yet?", "Why did we stop?". It sees the inside of the CAV and can ask to be shown the road, or the outside of the MPAI building.

## Decisions taken in the discussion

- The A-User belongs to the HCI, not to the whole CAV. The outside camera is one of the eyes of the HCI A-User. What another User says is information, never an order.
- The CAV Process does the driving and answers the HCI A-User. The HCI A-User takes the H-User's orders (M3360: Translation, Goal, Planning, read-back, Execution, extended for this use; the dialogue tools of M3360, not a copy of the door chain).
- The routes are proposed by the AMS (Route Selection Planning, from the Offline Map). The H-User selects one through the HCI (SelectedRouteID, RouteCommand). After the selection the AMS drives with the commands it makes from what the Environment Sensing Subsystem sees.
- The Geometry Service is one more qualifier entry of the Offline Map. Its roads are part of it. Places have the names of a Basic Location Object and of a Location Object.
- The Proving Ground is either a public space (recorded in the Geometry Service) or a private space run by the Proving Ground Service. If the city's roads and the Proving Ground's roads are not joined, they are joined.
- A stadium is to be added for tests, where there is space to exercise the CAV (not necessarily near the MPAI building).
- Stops caused by the world come from the world: the traffic lights, which the Proving Ground Service already changes. As a start a light may turn red at random.

## What the existing CAV program (Apps\CAV\CAO\Mmm\Program.cs, with CAV.orch over 1CAV-CAO-V2.0-I01) already does

- The route dialogue of the spec, inside the CAO Module: a Destination named by the passenger reaches the AMS as the Domain Knowledge items it names (a place of the Offline Map, with its Way Point as Reference); Route Selection Planning answers with the Routes (the one of least time, A*, and the best alternative that leaves out a segment); the CAV does not move until HCI gives the Route Command Execute ("yes, let's go", without a SelectedRouteID: the first); Suspend and Stop halt it at the end of the segment it is on, Resume goes on; each command is answered with the state of the Route (Executing, Suspended, Stopped, Arrived); Arrived is told within 15 m of the end (AIMs\CAV\V2.0\Ams\RouteSelectionPlanning.cs).
- The CAV says what changes by itself: Route Selection Planning gives its Domain Knowledge again at each change, and Entity Dialogue Processing says what is new.
- Driving: ESS, AMS and MAS in one Module; the cameras see the stop line of a red light and the CAV stops; the road's grip and the weather are read from the M-Instance every half second.
- A human passenger (--taxi --listen): hired from the Taxi Service, waits at its bay, the passenger's User MM-Sends speech, the door is a Property (OpenState), the passenger is moved onto the seat.
- The Proving Ground has its own Service (ProvingGroundService): the traffic lights are Items (one per direction, Signal Red/Amber/Green) which it changes.

## What the personal CAV does not have yet

1. A way to start: no hire, no fare. A Process of the CAV that belongs to its H-User and is called by Pete ("call my CAV"), comes to the place in front of the apartment and waits there.
2. Recognition before boarding. The HCI identifies from the cabin's camera and microphone today. The outside camera and the H-User's voice outside would feed the same HCI step, and the result opens the door (a Property Change of the CAV's door by the CAV Process).
3. A stop on the way. Route Selection Planning takes the last way point of the requested Route as the Destination; the intermediate ones are not used. "With a stop at Y" needs them: the schema (AMS-HCI Message, RequestedRoutes: "Routes with Stops") already carries them.
4. The HCI A-User. In the CAO the passenger's words go to Entity Dialogue Processing and the Domain Knowledge. The M3360 chain (a sentence into a Goal, the Workflow read back, accepted, run) would sit in front, with: a Destination with stops as the Goal; "stop", "pause", "carry on" as Route Commands performed without a read-back; questions answered as conversation.
5. The CAV State to the HCI. "How is the battery?" needs the CAV State (AMS Message, CAVState, BatteryState). I found no battery or CAV State in the HCI, AMS or MAS code of AIMs\CAV\V2.0, so the CAV Process would have to make a battery that runs down. Not checked beyond that search.
6. What the H-User sees. The cabin has a Point of View device; "show me the road" and "show me the outside of the MPAI building" are Point of View requests (AMS-HCI Message, StreamPointOfView) to be answered with a view of the road or of the outside.
7. Stops from the world. The lights are changed by the Proving Ground Service on a schedule; a way to turn one red at random is not there. The answer to "Why did we stop?" is then the Route's state plus the light.

## The world

- No stadium in world.json (buildings: MPAI, Library, Cafe, Apartment). Add one, with its names, where there is space; join its roads to the city's and to the Proving Ground's.
- The Apartment is at (-30, 30). The Entrance Plaza and the Taxi Rank are the places the taxi uses. Whether a road reaches the front of the Apartment is to be checked.
- Roads: the city has a `roads` list (world.json city), the Proving Ground environment has its own `roads` and `signals`.

## Points still open

- The code of the HCI A-User for rides: which of the M3360 pieces exist in code (OrderGoal, Planning, the vocabulary files) and which are for the door only.
- Where the battery comes from (7 above is the Process's to make up unless the CAV spec's State is wired).
- The name of the new Process kind, and whether Pete's call is an order of the door chain's kind.

## Decisions of 2026-12-12 (after the first reading) and what is done

- The alternative route offers sightseeing (not only a second least-time route).
- Pete calls the CAV; it comes to the front of the Apartment (end of Apartment Street, (-35, 20)).
- Intermediate stops: the Route expresses intermediate points; Route Selection Planning must use them (today it takes only the last way point).
- The HCI carries the dialogue; the human dialogue gives the request; the battery state reaches the HCI in the AMS-HCI message (CAVState). The battery is a CAV subsystem: the CAV hardware gives the AMS the means to know it, so the CAV Process stands in for the hardware.
- "Show me the road / the outside of the MPAI building": the answer is the Full Environment Descriptors, with audio and visual descriptors.
- The Stadium is only the space for now.

Done (world, uncommitted): `World/make_city.py` adds Apartment Street (Avenue x=-66 to the front of the Apartment), the Stadium (a block of the grid with no buildings, a pitch and a sidewalk; Stadium Street from Street y=-66 to its middle) and `city.places` (name and location of the Apartment and the Stadium); the buildings of the other blocks are unchanged. The city joins the Proving Ground at (231, -66): checked, no change needed. `ProvingGroundService.RandomRed` (server option `--random-red`): every light is held red 10-25 s, 30-90 s apart. `CityMap` in the CAV program names the places of `city.places`. Tests: MmmWorldTests (random red; Apartment and Stadium on roads).
Not done: the Stadium as an M-Location with a Basic Location Object name; the personal CAV Process itself (Pete's call, recognition before boarding, door, HCI A-User on the M3360 chain, stops, CAVState, views).

## First slice built (2026-12-12, uncommitted, NOT yet run in a live world)

- Pete: step `call_cav` ("call my CAV", "bring my car round"); the page POSTs `/viewer/cav/call`; `PersonalCavs` (AllApps/MMM/Server) starts the owner's own CAV Process (`--personal --owner <name> --listen`, who `My<name>`, vehicle `CAV-My<name>-Vehicle`).
- CAV program: `--personal` places its own vehicle (vehicle.glb) in front of the Apartment (route start = place "Apartment"), no hire, no fare, waits for its owner; when the owner speaks to it ("CAV, take me out for a ride"), its outside camera (MM-Capture from the vehicle) must see the owner's Persona within 15 m, then the door opens and it says to get in. Only its owner (name match) is let in. The taxi path is unchanged.
- Page: a personal CAV is a "ride" (`isRide`): the same door animation, touch-the-door boarding, seat and dialogue as the taxi; "CAV, ..." addresses it like "Taxi, ...".
- Recognition today = the Persona seen near the vehicle + the owner's authenticated User. NOT the face and voice chain of the HCI: that needs the owner's face and voice reaching the CAV (decision open).
- Not done: intermediate stops in RSP, CAVState/battery, views (Full Environment Descriptors), HCI A-User on the M3360 chain, stops from the world in the dialogue ("Why did we stop?"), Stadium as an M-Location.
