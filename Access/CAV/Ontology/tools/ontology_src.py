# N-54 (2026-11-29) - A Domain Ontology for Automobiles: THE SOURCE of the ontology, as data.
# build.py makes from it automobile.ttl, the readable table, the mapping and gaps, and the new Domain Knowledge (MMC-DKN-V2.5).
#
# Each element has: a preferred name (the term of the standard where MPAI has one), synonyms (from its source or from an Open English
# WordNet synset: wn), lay words (lay: MPAI choice unless they come from the 36 Domain Type items of the CAV, src DKN36), a definition and
# the SOURCE it comes from (src + loc, with a short quote q). An element without a source is marked choice="..." with the reason.
# map: where MPAI holds it - "CAV2/<File>.json#Path.To.Field" (checked against schemas\CAV2\V2.0\data), "CAV2/<File>.json=Value" (enum
# value checked), "OSD/<File>.json#..." (schemas\OSD\V1.5\data), "SIGN:<SignID>" / "RULE:<RuleID>" (checked in the Traffic Rules data of
# AIMs\CAV\V2.0\TrafficRules\Data). gap: what MPAI has no place for (a proposal for CAV-TEC, not an edit).

SOURCES = {
 "CAVDEF":  {"Title": "MPAI CAV-TEC V2.0 - Definitions (Table 1, Terms and Definitions)", "URL": "https://mpai.community/standards/mpai-cav/tec/v2-0/definitions/",
             "Version": "V2.0", "Licence": "MPAI (the standard of MPAI itself): used and republished by MPAI", "Use": "copied", "Read": "2026-11-29 online"},
 "CAVSCH":  {"Title": "MPAI CAV-TEC V2.0 - Data Type schemas", "URL": "https://services.mpai.community/schemas/CAV2/V2.0/data/ (local copy D:\\AI\\Services\\schemas\\CAV2\\V2.0\\data)",
             "Version": "V2.0", "Licence": "MPAI: used and republished by MPAI", "Use": "copied", "Read": "2026-11-29 repository"},
 "OSD":     {"Title": "MPAI OSD V1.5 - Data Type schemas", "URL": "https://services.mpai.community/schemas/OSD/V1.5/data/ (local copy D:\\AI\\Services\\schemas\\OSD\\V1.5\\data)",
             "Version": "V1.5", "Licence": "MPAI: used and republished by MPAI", "Use": "copied", "Read": "2026-11-29 repository"},
 "DKN36":   {"Title": "CAV Domain Type knowledge (MMC-DKN-V2.5, 36 items)", "URL": "D:\\AI\\Apps\\CAV\\CAO\\Access\\CavTecDomainKnowledge.json",
             "Version": "as deployed 2026-11-28", "Licence": "MPAI", "Use": "copied (its passenger words are MPAI choices made 2026-11-27/28)", "Read": "2026-11-29 repository"},
 "VC68":    {"Title": "Convention on Road Traffic, Vienna, 8 November 1968 (United Nations Treaty Series, Chapter XI.B.19), English text",
             "URL": "https://treaties.un.org/doc/Treaties/1977/05/19770524%2000-13%20AM/Ch_XI_B_19.pdf (Article 1, Definitions, read online); Chapter II as D:\\AI\\AIMs\\CAV\\V2.0\\TrafficRules\\Data\\VC1968-Chapter2.json",
             "Version": "1968 text; Article 34 bis in force 2022-07-14 (ECE/TRANS/WP.1/2020/1/Rev.1)", "Licence": "official text of an intergovernmental treaty: quoted short, with the reference; not republished as a whole",
             "Use": "quoted short", "Read": "2026-11-29 online + repository"},
 "VCRSS68": {"Title": "Convention on Road Signs and Signals, Vienna, 8 November 1968 - the signs by category (from M2430)", "URL": "D:\\AI\\AIMs\\CAV\\V2.0\\TrafficRules\\Data\\Signs-1968.json",
             "Version": "1968 (as listed in M2430, 2024-09-26)", "Licence": "official text of an intergovernmental treaty: names of signs used, quoted short", "Use": "names used", "Read": "2026-11-29 repository"},
 "OEWN":    {"Title": "Open English WordNet 2024", "URL": "https://github.com/globalwordnet/english-wordnet/releases/download/2024-edition/english-wordnet-2024.xml.gz",
             "Version": "2024 edition", "Licence": "CC BY 4.0 (and the Princeton WordNet licence): use and republish with attribution to Princeton WordNet and the Open English WordNet team",
             "Use": "copied (synonyms, definitions), attributed", "Read": "2026-11-29 downloaded", "File": "sources/oewn-2024/english-wordnet-2024.xml.gz",
             "SHA256": "e1f633b0a93758cae34ea27c44c4dad310a8af2467b155f99dd6673af697e875"},
 "VSS":     {"Title": "COVESA Vehicle Signal Specification", "URL": "https://github.com/COVESA/vehicle_signal_specification/releases/download/v6.1/vss.json",
             "Version": "v6.1 (2026-09-17)", "Licence": "Mozilla Public License 2.0: use, modify and republish; a modified VSS file stays MPL-2.0 (here only signal names and their meaning are referenced)",
             "Use": "names referenced", "Read": "2026-11-29 downloaded", "File": "sources/covesa-vss-6.1/vss.json",
             "SHA256": "bef9ad501b38edd60e7b903cb39ba5b8f0864a984595b3e901d6efa3f06bdb70"},
 "EDMC":    {"Title": "EDMC AUTO ontology - AV/VehicleAutomationLevels", "URL": "https://raw.githubusercontent.com/edmcouncil/auto/master/AV/VehicleAutomationLevels.rdf",
             "Version": "master branch (no tags), read 2026-11-29", "Licence": "MIT (Copyright 2020 edmcouncil): use and republish; BUT its definitions are adapted from SAE J3016 and name SAE as rights holder: only its class IRIs are used here, not its definitions",
             "Use": "IRIs referenced", "Read": "2026-11-29 downloaded", "File": "sources/edmc-auto/VehicleAutomationLevels.rdf",
             "SHA256": "61c778f7af5cd3350b0a29646ce63fabc8c21775ebea2f4d973d7c76053b1806"},
 "SCHEMA":  {"Title": "schema.org (Vehicle, Car and their properties)", "URL": "https://raw.githubusercontent.com/schemaorg/schemaorg/main/data/releases/30.1/schemaorg-all-https.ttl",
             "Version": "30.1 (2026-09-16)", "Licence": "CC BY-SA 3.0 (https://schema.org/docs/terms.html): use and republish with attribution; derived schema material share-alike",
             "Use": "IRIs referenced", "Read": "2026-11-29 downloaded", "File": "sources/schemaorg-30.1/schemaorg-all-https.ttl",
             "SHA256": "ae1e84a1095f63063a7cb3dc3448570a9a07ce430de3cdd0a54de9d06d5c4529"},
 "J3016":   {"Title": "SAE J3016 Taxonomy and Definitions for Terms Related to Driving Automation Systems for On-Road Motor Vehicles", "URL": "https://www.sae.org/standards/content/j3016_202104/",
             "Version": "J3016_202104", "Licence": "SAE copyright, all rights reserved: read and cited; definitions written by MPAI in its own words; nothing copied", "Use": "cited", "Read": "2026-11-29 online (terms via EDMC AUTO, which cites it)"},
 "ISO34503":{"Title": "ISO 34503:2023 Road vehicles - Test scenarios for automated driving systems - Taxonomy for operational design domain; BSI PAS 1883:2020 (replaced by PAS 1883:2025, a guide to ISO 34503)",
             "URL": "https://www.iso.org/standard/78952.html", "Version": "ISO 34503:2023", "Licence": "ISO / BSI copyright, all rights reserved: the top-level taxonomy cited, nothing copied", "Use": "cited", "Read": "2026-11-29 online"},
 "OPENDRIVE":{"Title": "ASAM OpenDRIVE", "URL": "https://publications.pages.asam.net/standards/ASAM_OpenDRIVE/ASAM_OpenDRIVE_Specification/v1.9.0/specification/index.html",
             "Version": "1.9.0 (2026-05-08)", "Licence": "ASAM copyright; its notice grants unrestricted distribution and a non-exclusive licence to use the standard; republishing derived text unclear: element names and clauses cited, no text copied",
             "Use": "cited", "Read": "2026-11-29 online"},
 "OPENX":   {"Title": "ASAM OpenXOntology", "URL": "https://www.asam.net/standards/asam-openxontology/", "Version": "concept release (no version found)",
             "Licence": "ASAM licence terms (file behind a download form); unclear for republication: read for the report, NOT used", "Use": "not used", "Read": "2026-11-29 online"},
 "TTICORE": {"Title": "TTICore 0.03 (Toyota Technological Institute: Map, Control, Car ontologies)", "URL": "http://www.toyota-ti.ac.jp/Lab/Denshi/COIN/Ontology/TTICore-0.03/",
             "Version": "0.03 (about 2015)", "Licence": "CC BY-NC-SA 4.0 (non-commercial): read for the report, NOT used (an MPAI standard is used commercially)", "Use": "not used", "Read": "2026-11-29 online"},
 "MPAI":    {"Title": "MPAI choice (this work)", "URL": "M3332", "Version": "2026-11-29", "Licence": "MPAI", "Use": "made here, with its reason", "Read": "-"},
}

E = []   # the elements, in the order of the table
def C(id, parent, label, area, d=None, src=None, loc="", q="", wn=(), alt=(), lay=(), map=(), gap="", choice="", join="", dkn=True, kind="C", extra=None):
    E.append(dict(id=id, parent=parent, label=label, area=area, d=d, src=src, loc=loc, q=q, wn=list(wn), alt=list(alt), lay=list(lay), map=list(map),
                  gap=gap, choice=choice, join=join, dkn=dkn, kind=kind, extra=extra or {}))
def I(id, type_, label, area, **k): C(id, type_, label, area, kind="I", **k)

R = []   # the relations (object properties)
def P(id, label, domain, range_, d, src, loc="", q="", inverse="", choice=""):
    R.append(dict(id=id, label=label, domain=domain, range=range_, d=d, src=src, loc=loc, q=q, inverse=inverse, choice=choice))

A = []   # assertions between individuals or classes (subject, property, object, source) - used by the relations measure
def S(s, p, o, src, loc=""): A.append(dict(s=s, p=p, o=o, src=src, loc=loc))

# ---------------------------------------------------------------------------------------------------------------------- (a) road network
RN = "Road network"
C("Road", "owl:Thing", "Road", RN, d="The entire surface of any way or street open to public traffic; for a CAV, a portion of the Environment typically used by CAVs for their movements.",
  src="VC68", loc="Article 1 (d); CAV-TEC Definitions 'Road'", q="\"Road\" means the entire surface of any way or street open to public traffic",
  wn=["oewn-04103160-n", "oewn-04341737-n"], lay=["the road", "this street", "which road", "what road is this"],
  map=["CAV2/Road.json#RoadID", "CAV2/Road.json#RoadCategory", "CAV2/RoadAttributes.json#Types"])
C("Carriageway", "owl:Thing", "Carriageway", RN, src="VC68", loc="Article 1 (e)", q="the part of a road normally used by vehicular traffic",
  d="The part of a road normally used by vehicular traffic; a road may comprise several carriageways clearly separated from one another.",
  wn=["oewn-04104716-n", "oewn-02972782-n"], lay=["the other side of the road", "the roadway"],
  map=["CAV2/Road.json#Segments"], gap="No Carriageway in Road (CAV-ROA): a Road has Segments and Lanes, not the carriageways that separate the two directions (needed for VC68-10-4).")
C("Lane", "owl:Thing", "Lane", RN, src="VC68", loc="Article 1 (g)", q="any one of the longitudinal strips into which the carriageway is divisible",
  d="Any one of the longitudinal strips into which the carriageway is divisible, whether or not marked, wide enough for one moving line of motor vehicles.",
  wn=["oewn-04473621-n", "oewn-03645974-n"], alt=["traffic lane"], lay=["change lanes", "the left lane", "the right lane", "the fast lane", "the bus lane", "move over"],
  map=["CAV2/Road.json#Segments", "CAV2/RoadAttributes.json#NumberOfLanes", "CAV2/FullEnvironmentDescriptors.json#EgoPlacement.Lane"])
C("Intersection", "owl:Thing", "Intersection", RN, src="VC68", loc="Article 1 (h)", q="any level crossroad, junction or fork",
  d="Any level crossroad, junction or fork, including the open areas formed by them.",
  wn=["oewn-03586294-n", "oewn-03610935-n"], alt=["junction", "crossroads", "fork"], lay=["the crossing", "the corner", "next junction", "turn at the junction"],
  map=["SIGN:A-Intersection-With-General-Priority-Rule", "RULE:VC68-18-4"],
  gap="No Junction element in Road (CAV-ROA) or the Offline Map Data Types: an intersection is known only through its signs; OpenDRIVE 1.9.0 cl. 12 has Junction and connecting roads.")
C("Roundabout", "Intersection", "Roundabout", RN, src="VCRSS68", loc="signs A 'Roundabout ahead', D 'Compulsory roundabout'", q="Roundabout ahead",
  d="An intersection at which traffic moves round a central island in one direction (OEWN: a road junction at which traffic streams circularly around a central island).",
  wn=["oewn-04473168-n"], lay=["the roundabout", "go round", "second exit", "take the exit"],
  map=["SIGN:A-Roundabout-Ahead", "SIGN:D-Compulsory-Roundabout"], gap="No Roundabout in Road (CAV-ROA); only its signs.")
C("LevelCrossing", "Intersection", "Level-crossing", RN, src="VC68", loc="Article 1 (i)", q="any level intersection between a road and a railway or tramway track",
  d="Any level intersection between a road and a railway or tramway track with its own track formation.",
  wn=["oewn-03664448-n"], lay=["railway crossing", "train crossing", "the barrier is down"],
  map=["SIGN:A-Level-Crossing-With-Gates", "RULE:VC68-19"])
C("Motorway", "Road", "Motorway", RN, src="VC68", loc="Article 1 (j)", q="a road specially designed and built for motor traffic",
  d="A road specially designed and built for motor traffic, not serving bordering properties, with separate carriageways and no level crossings, sign-posted as a motorway.",
  wn=["oewn-03311555-n", "oewn-03525144-n"], lay=["the motorway", "take the highway", "avoid the motorway"],
  map=["CAV2/Road.json#RoadCategory", "CAV2/RoadAttributes.json#Types", "SIGN:E-Motorway", "RULE:VC68-25-1"])
C("BuiltUpArea", "owl:Thing", "Built-up area", RN, src="VC68", loc="Article 1 (c)", q="an area with entries and exits specially sign-posted as such",
  d="An area with entries and exits specially sign-posted as such, or otherwise defined in domestic legislation.",
  alt=["urban area"], lay=["in town", "the city centre", "downtown", "out of town"], wn=["oewn-08693705-n"],
  map=["CAV2/Road.json#RoadCategory", "SIGN:E-Beginning-Of-A-Built-Up-Area"])
C("RoadSegment", "owl:Thing", "Road Segment", RN, src="CAVSCH", loc="Road.json $defs SegmentID; Route.json RouteSegments", q="Ordered sequence of route segments, each defined by two Way Points",
  d="A part of a road between two Way Points, identified by its Road, Section and Segment Number, with the lanes in it.",
  lay=["this stretch", "this part of the road"], map=["CAV2/Road.json#Segments", "CAV2/Route.json#RouteSegments"])
C("PedestrianCrossing", "owl:Thing", "Pedestrian crossing", RN, src="VCRSS68", loc="sign E 'Pedestrian crossing'; markings 'Parallel stripes'; VC68 Article 21", q="PEDESTRIAN CROSSING",
  d="A place on the carriageway marked or signed for pedestrians to cross, where drivers let pedestrians pass (VC68 Article 21).",
  wn=["oewn-03910302-n", "oewn-03141879-n"], lay=["zebra", "crosswalk", "people crossing"],
  map=["SIGN:E-Pedestrian-Crossing", "SIGN:Markings-Parallel-Stripes", "RULE:VC68-21-1b"])
C("Pavement", "owl:Thing", "Pavement", RN, src="VC68", loc="Article 20 (2) (VC68-20-2)", q="Pedestrians use pavements or verges",
  d="The part of a road reserved for pedestrians, beside the carriageway (OEWN: walk consisting of a paved area for pedestrians; usually beside a street or roadway).",
  wn=["oewn-04222469-n"], lay=["the sidewalk", "the footpath", "by the kerb", "at the curb"],
  map=["RULE:VC68-20-2"], gap="No Pavement (sidewalk) or kerb in Road (CAV-ROA): where a passenger may alight safely is not represented.")
C("StopLine", "RoadMarking", "Stop line", RN, src="VCRSS68", loc="road markings 'Stop line'", q="Stop line",
  d="A transverse line on the carriageway marking where a vehicle stops when a sign or signal requires it to stop.",
  lay=["the line", "the white line", "stop at the line"], map=["SIGN:Markings-Stop-Line", "CAV2/RoadSignsAndSignals.json#RoadMarkings"],
  gap="Road Signs and Signals (CAV-RSS) says only that Road Markings are present: no kind of marking (stop line) and no position.")
C("Tunnel", "owl:Thing", "Tunnel", RN, src="VCRSS68", loc="sign E 'Tunnel'; VC68 Article 32", q="TUNNEL",
  d="A passage of the road under ground or through a hill, where lights are used (VC68 Article 32).", wn=["oewn-04505257-n"], lay=["the tunnel"],
  map=["SIGN:E-Tunnel", "RULE:VC68-32"])
C("BusStop", "owl:Thing", "Bus stop", RN, src="VCRSS68", loc="sign E 'Bus stop'; VC68 Article 21 (2)", q="BUS STOP",
  d="A place on a bus route where buses stop to set down and take on passengers (OEWN).", wn=["oewn-08534954-n"], lay=["the bus stop"],
  map=["SIGN:E-Bus-Stop", "RULE:VC68-21-2"])
C("ParkingPlace", "owl:Thing", "Parking place", RN, src="VCRSS68", loc="sign E 'Parking'; VC68 Article 1 (k)", q="PARKING",
  d="A place where vehicles may be parked.", wn=["oewn-08633213-n"], lay=["car park", "parking space", "find a parking", "park here"],
  map=["SIGN:E-Parking"], gap="No parking place in the Offline Map Data Types or Road; only the sign.")
C("TaxiRank", "owl:Thing", "Taxi rank", RN, src="OEWN", loc="synset of 'taxistand'", wn=["oewn-08535244-n"],
  d="A place where taxis wait to be hired (OEWN: a place where taxis park while awaiting customers).", lay=["taxi stand", "where taxis wait"],
  map=[], gap="No taxi rank in CAV-TEC; for an MMM taxi it is a Way Point of the Offline Map (Domain Instance layer).")
C("EmergencyStoppingPlace", "owl:Thing", "Emergency stopping place", RN, src="VCRSS68", loc="sign E 'Emergency stopping place'", q="EMERGENCY STOPPING PLACE",
  d="A place beside the carriageway where a vehicle may stop in an emergency.", lay=["lay-by", "hard shoulder", "somewhere safe to stop"], map=["SIGN:E-Emergency-Stopping-Place"])
C("RoadWorks", "owl:Thing", "Road works", RN, src="VCRSS68", loc="sign A 'Road works'; CAV-TEC Definitions 'Road State' (roadwork position)", q="Road works",
  d="Work on the road that narrows, closes or changes it for a time.", wn=["oewn-00914564-n"], alt=["road construction"], lay=["roadworks", "construction", "road closed", "lane closed"],
  map=["SIGN:A-Road-Works", "CAV2/RoadState.json#DynamicRoadGeometry.LaneClosures", "RULE:VC68-34-4"])

# ---------------------------------------------------------------------------------------------------------------------- (b) traffic control
TC = "Traffic control"
C("TrafficSignal", "owl:Thing", "Traffic Signals", TC, src="CAVDEF", loc="'Traffic - Signals'", q="the traffic signals on a road and around it, their Spatial Attributes, and the semantics",
  d="The signs, light signals and markings on a road and around it, with their positions and what they mean to road users.",
  lay=["signals", "road signs and lights"], join="traffic-signals", map=["CAV2/RoadSignsAndSignals.json#Header", "CAV2/TrafficSignObjects.json#TrafficSignObject"])
C("RoadSign", "TrafficSignal", "Road sign", TC, src="VCRSS68", loc="categories A to H", q="Danger warning signs ... Additional panels",
  d="A sign beside or above a road conveying a warning, priority, prohibition, obligation, regulation or information to road users.",
  wn=["oewn-06806088-n"], alt=["traffic sign"], lay=["that sign", "what does the sign say", "what's that sign"],
  map=["CAV2/TrafficSignObjects.json#TrafficSignObject.TrafficObjects.RecognisedRoadSign", "CAV2/TrafficRules.json#Signs"])
for sid, lab, fld, cat, q in [("DangerWarningSign", "Danger warning sign", "DangerWarningSigns", "A", "Danger warning signs"),
                              ("PrioritySign", "Priority sign", "PrioritySigns", "B", "Priority signs"),
                              ("ProhibitorySign", "Prohibitory or restrictive sign", "ProhibitorySigns", "C", "Prohibitory or restrictive signs"),
                              ("MandatorySign", "Mandatory sign", "MandatorySigns", "D", "Mandatory signs"),
                              ("SpecialRegulationSign", "Special regulation sign", "SpecialRegulationSigns", "E", "Special regulation signs"),
                              ("InformationSign", "Information, facilities or service sign", "InformatorySigns", "F", "Information, facilities or service signs"),
                              ("DirectionSign", "Direction, position or indication sign", None, "G", "Direction, position or indication signs"),
                              ("AdditionalPanel", "Additional panel", None, "H", "Additional panels")]:
    C(sid, "RoadSign", lab, TC, src="VCRSS68", loc=f"category {cat}", q=q, d=f"A road sign of category {cat} of the Convention on Road Signs and Signals ({q.lower()}).",
      map=([f"CAV2/RoadSignsAndSignals.json#{fld}"] if fld else []) + [f"CAV2/TrafficRules.json#Signs"], dkn=False,
      gap="" if fld else f"Road Signs and Signals (CAV-RSS) has no field for category {cat} ({q.lower()}); Traffic Rules (CAV-TRR) Signs has it.")
C("StopSign", "PrioritySign", "STOP sign", TC, src="VCRSS68", loc="sign B 'STOP'", q="STOP", d="A priority sign requiring the driver to stop at the line and give way.",
  wn=["oewn-92470663-n"], lay=["stop sign"], map=["SIGN:B-Stop", "RULE:VC68-5-1"])
C("GiveWaySign", "PrioritySign", "GIVE WAY sign", TC, src="VCRSS68", loc="sign B 'GIVE WAY'", q="GIVE WAY", d="A priority sign requiring the driver to give way to the vehicles on the road approached.",
  alt=["yield sign"], lay=["yield", "give way"], map=["SIGN:B-Give-Way"])
C("SpeedLimitSign", "ProhibitorySign", "Maximum speed sign", TC, src="VCRSS68", loc="sign C 'Maximum speed limited to the figure indicated'", q="MAXIMUM SPEED LIMITED TO THE FIGURE INDICATED",
  d="A prohibitory sign limiting the speed to the figure it shows.", lay=["speed sign", "the limit sign"], map=["SIGN:C-Maximum-Speed-Limited-To-The-Figure-Indicated"])
C("NoEntrySign", "ProhibitorySign", "NO ENTRY sign", TC, src="VCRSS68", loc="sign C 'No entry'", q="NO ENTRY", d="A prohibitory sign forbidding entry to all vehicles.",
  lay=["no entry", "wrong way", "can't go in there"], map=["SIGN:C-No-Entry"])
C("NoParkingSign", "ProhibitorySign", "PARKING PROHIBITED sign", TC, src="VCRSS68", loc="sign C 'Parking prohibited'", q="PARKING PROHIBITED", d="A prohibitory sign forbidding parking.",
  lay=["no parking", "can't park here", "can you stop here"], map=["SIGN:C-Parking-Prohibited", "RULE:VC68-23-3"])
C("OneWaySign", "SpecialRegulationSign", "ONE-WAY sign", TC, src="VCRSS68", loc="sign E 'One-way'", q="ONE-WAY", d="A special regulation sign showing that traffic moves in one direction only.",
  wn=["oewn-03852854-n"], lay=["one way street"], map=["SIGN:E-One-Way"])
C("TrafficLight", "TrafficSignal", "Traffic light signal", TC, src="VCRSS68", loc="'Lights' (traffic light signals); CAV-TEC Definitions 'CAV - Aware' (Traffic Lights)", q="Traffic light signals",
  d="A light signal regulating traffic by colour (red, amber, green), position or flashing; a traffic light that communicates is CAV-Aware.",
  wn=["oewn-06887235-n"], alt=["traffic signal", "stoplight"], lay=["the lights", "the traffic lights", "the light", "the signal", "red light", "green light"],
  map=["CAV2/RoadSignsAndSignals.json#TrafficLightSignals", "SIGN:Lights-Red", "RULE:VC68-5-2"],
  gap="Road Signs and Signals (CAV-RSS) says only that a Traffic Light Signal is present: it has no state (red/amber/green/arrow/flashing), no position and no phase timing; the state is what a passenger asks about and what the CAV obeys.")
C("TrafficLightState", "owl:Thing", "Traffic light state", TC, src="VCRSS68", loc="'Lights': Green, Amber, Red, Arrows, flashing lights", q="Green ... Amber ... Red",
  d="The aspect a traffic light shows at a time, each with its meaning to the driver.", lay=["is it red", "is it green", "what colour is the light"],
  map=["SIGN:Lights-Green"], gap="No Traffic Light State Data Type in CAV-TEC (see Traffic light signal).")
for sid, sign, lab, beh, wn_, lay_ in [("LightRed", "Lights-Red", "Red", "Stop", ["oewn-06887547-n"], ["red light", "it's red", "stop at the red"]),
                                       ("LightAmber", "Lights-Amber", "Amber", "StopUnlessUnsafe", [], ["yellow light", "orange light", "amber light"]),
                                       ("LightGreen", "Lights-Green", "Green", "Proceed", ["oewn-06887441-n"], ["green light", "it's green", "go on green"]),
                                       ("LightAmberFlashing", "Lights-Amber-Flashing-Light-Or-Two-Amber-Lights-Flashing-Alternately", "Amber flashing", "ProceedWithCaution", [], ["flashing yellow", "blinking amber"]),
                                       ("LightArrow", "Lights-Arrows", "Arrow", "ProceedInDirection", [], ["green arrow", "filter arrow"])]:
    I(sid, "TrafficLightState", lab, TC, src="VCRSS68", loc=f"'Lights' sign {sign}; effect {beh} (VC68-5-2)", q=lab, wn=wn_, lay=lay_,
      d=f"The {lab.lower()} aspect of a traffic light signal; its effect on the driver: {beh}.", map=[f"SIGN:{sign}"])
    S(sid, "requiresBehaviour", "beh_" + beh, "VCRSS68", f"Signs-1968.json {sign} Effect.Behaviour")
    S("TrafficLight", "hasState", sid, "VCRSS68", "'Lights'")
C("RoadMarking", "TrafficSignal", "Road marking", TC, src="VCRSS68", loc="'Markings'", q="Road markings",
  d="A line, arrow or inscription on the road surface conveying a regulation, warning or guidance.", lay=["the lines on the road", "white lines", "double line"],
  map=["CAV2/RoadSignsAndSignals.json#RoadMarkings", "SIGN:Markings-Broken-Line"])
C("TrafficRule", "owl:Thing", "Traffic Rules", TC, src="CAVDEF", loc="'Traffic - Rules'", q="The Digital Representation of the traffic rules applying to an Environment",
  d="The rules of the road applying where the CAV drives: Chapter II of the Vienna Convention on Road Traffic (1968) with the parameters of the Contracting Party.",
  wn=["oewn-06682129-n"], alt=["rules of the road", "Highway Code"], lay=["is that allowed", "is it legal", "the rules", "the law"], join="traffic-rules",
  map=["CAV2/TrafficRules.json#Rules", "CAV2/TrafficRules.json#Jurisdiction"])
C("TrafficBehaviour", "owl:Thing", "Required behaviour", TC, src="VCRSS68", loc="Signs-1968.json Effect.Behaviour (as made for CAV-TRR, 2026)", q="Behaviour",
  d="What a sign, a light or a rule requires a road user to do (stop, give way, proceed, no entry ...).", dkn=False, map=["CAV2/TrafficRules.json#Signs"])
C("GiveWay", "TrafficBehaviour", "Give way", TC, src="VC68", loc="Article 1 (aa)", q="must not continue or resume his advance or manoeuvre",
  d="To give way to other vehicles is not to continue or resume an advance or manoeuvre that might compel their drivers to change direction or speed abruptly.",
  alt=["yield"], lay=["let them pass", "who goes first", "right of way", "priority"], map=["SIGN:B-Give-Way", "RULE:VC68-18-4"])
C("SpeedLimit", "owl:Thing", "Speed limit", TC, src="VC68", loc="Article 13 (5) (VC68-13-5); Road Attributes MaxSpeed", q="general or local speed limits",
  d="The maximum speed allowed on a road, set by the Contracting Party generally or locally and shown by signs.", wn=["oewn-06677218-n"],
  lay=["how fast can we go", "what's the limit", "are we speeding", "too fast", "speed limit here"],
  map=["CAV2/RoadAttributes.json#MaxSpeed", "CAV2/RoadAttributes.json#MinSpeed", "SIGN:C-Maximum-Speed-Limited-To-The-Figure-Indicated", "RULE:VC68-13-5"])
C("AuthorizedOfficial", "RoadUserRole", "Authorized official", TC, src="VC68", loc="Article 6 (2), (4) (VC68-6-2, VC68-6-4)", q="authorized officials directing traffic",
  d="A person authorized to direct traffic, whose instructions take precedence over signs, lights and rules.", wn=["oewn-10740970-n"], alt=["traffic police"],
  lay=["the policeman", "the officer waving", "police directing traffic"], map=["RULE:VC68-6-2", "RULE:VC68-6-4"],
  gap="No way in CAV-TEC to describe an official's instruction (perceived gestures) to the AMS; Traffic Sign Objects has only PriorityInformation Police.")

# ---------------------------------------------------------------------------------------------------------------------- (c) the vehicle
VH = "Vehicle"
C("Vehicle", "owl:Thing", "Power-driven vehicle", VH, src="VC68", loc="Article 1 (o), (p)", q="any self-propelled road vehicle",
  d="Any self-propelled road vehicle other than a rail-borne one; a motor vehicle is one normally used for carrying persons or goods.",
  wn=["oewn-03796768-n"], alt=["motor vehicle"], lay=["vehicle"], map=["CAV2/VehicleTypes.json=Car", "CAV2/CAVIdentifier.json#CAVIdentifier"],
  extra={"seeAlso": ["https://schema.org/Vehicle", "https://spec.edmcouncil.org/auto/ontology/AV/VehicleAutomationLevels/MotorVehicle"]})
C("Car", "Vehicle", "Car", VH, src="OEWN", loc="synset car", wn=["oewn-02961779-n"], lay=["this car", "the car"], map=["CAV2/VehicleTypes.json=Car"],
  extra={"seeAlso": ["https://schema.org/Car"]})
C("Taxi", "Car", "Taxi", VH, src="OEWN", loc="synset taxi", wn=["oewn-02934150-n"], lay=["robotaxi", "the cab", "this taxi", "ride"],
  d="A car that takes passengers where they want to go for a fare; a robotaxi is a taxi driven by a CAV.", choice="'robotaxi' (a taxi driven by a CAV) is MPAI's word for the N-52 taxi, not in a source",
  map=["CAV2/VehicleTypes.json=Car"], gap="No vehicle use (taxi, private, bus) in CAV-TEC; Vehicle Types has 'Car' only.",
  extra={"seeAlso": ["https://spec.edmcouncil.org/auto/ontology/AV/VehicleAutomationLevels/AutomatedDrivingSystemDedicatedVehicle"]})
C("CAV", "owl:Thing", "Connected Autonomous Vehicle", VH, src="CAVDEF", loc="'Connected Autonomous Vehicle'", q="The information technology components of a land-based vehicle enabling it to autonomously reach",
  d="The information technology components of a land-based vehicle enabling it to autonomously reach a specified Point of View, interacting with humans, sensing the environment, communicating with other CAVs and issuing instructions to its Brakes, Motors and Wheels in compliance with traffic laws.",
  alt=["CAV"], join="cav", map=["CAV2/CAVIdentifier.json#CAVIdentifier"])
C("EgoCAV", "CAV", "Ego CAV", VH, src="CAVDEF", loc="'CAV - Ego'", q="The Object in the Environment that the CAV recognises as being itself",
  d="The object in the Environment that the CAV recognises as being itself.", lay=["you", "this vehicle", "yourself"], map=["CAV2/FullEnvironmentDescriptors.json#EgoSpatialAttitude"])
C("RemoteCAV", "CAV", "Remote CAV", VH, src="CAVDEF", loc="'Remote'", q="located outside the Ego CAV and reachable through a wireless communication link", join="remote-cav",
  d="A CAV in range, outside the Ego CAV, reachable through a wireless link.", map=["CAV2/EgoRemoteAMSMessage.json#CAVIdentifier"])
C("CAVAware", "owl:Thing", "CAV-Aware entity", VH, src="CAVDEF", loc="'CAV - Aware'", q="some of the sensing and communication capabilities of a CAV without being a CAV", join="cav-aware",
  d="Equipment with some of the sensing and communication capabilities of a CAV without being one, e.g. Roadside Units and Traffic Lights.", map=[])
C("RoadsideUnit", "CAVAware", "Roadside Unit", VH, src="CAVDEF", loc="'Roadside Unit'", q="A wireless communicating device located on the roadside",
  d="A wireless communicating device on the roadside giving information to CAVs in range.", alt=["RSU"], map=[], gap="No Roadside Unit message Data Type distinct from the Remote AMS/HCI messages.")
C("VehiclePart", "owl:Thing", "Vehicle part", VH, src="VSS", loc="Vehicle.Body, Vehicle.Cabin branches", q="Exterior lights; Light that is part of the Cabin",
  d="A part of the vehicle that a passenger or the CAV names: doors, windows, seats, lights, wipers, climate, horn.", dkn=False, map=[],
  extra={"seeAlso": ["https://spec.edmcouncil.org/auto/ontology/AV/VehicleAutomationLevels/VehiclePart"]})
VSSG = "No HCI-to-vehicle command in CAV-TEC for {0}: the AMS-HCI Message carries Route requests and Route Commands only; VSS names the signal ({1})."
C("Door", "VehiclePart", "Door", VH, src="VSS", loc="Vehicle.Cabin.Door.Row1.PassengerSide.IsOpen / IsLocked / IsChildLockActive", q="Is item open or closed?",
  d="A door of the cabin, open or closed, locked or unlocked, with a child lock; VC68 Article 24 forbids opening a door without danger being excluded.",
  wn=["oewn-02967273-n"], lay=["open the door", "unlock the door", "let me out", "the door won't open", "close the door"], map=["RULE:VC68-24"],
  gap=VSSG.format("doors", "Vehicle.Cabin.Door.*.IsOpen, IsLocked"))
C("Window", "VehiclePart", "Window", VH, src="VSS", loc="Vehicle.Cabin.Door.*.Window", q="Window",
  d="A window of a door, with its position (open, closed, partly open).", wn=["oewn-02977678-n"], lay=["open the window", "close the window", "window down", "window up"],
  map=[], gap=VSSG.format("windows", "Vehicle.Cabin.Door.*.Window"))
C("Seat", "VehiclePart", "Seat", VH, src="VSS", loc="Vehicle.Cabin.Seat.Row1.PassengerSide.Position", q="Seat position on vehicle x-axis",
  d="A seat of the cabin with its position; CAV-TEC Personal Preferences has the preferred seat position.", wn=["oewn-02974144-n"], lay=["move the seat", "my seat"],
  map=["CAV2/PersonalPreferences.json#PersonalPreferenceData.SeatPosition"])
C("SeatBelt", "VehiclePart", "Seat belt", VH, src="VSS", loc="Vehicle.Cabin.Seat.*.IsBelted", q="Is the belt engaged.",
  d="The belt of a seat, engaged or not.", wn=["oewn-04169767-n"], lay=["buckle up", "fasten your seatbelt", "my belt"], map=[], gap=VSSG.format("seat belts", "Vehicle.Cabin.Seat.*.IsBelted"))
C("VehicleLight", "VehiclePart", "Vehicle lights", VH, src="VC68", loc="Articles 32, 33 (VC68-32, VC68-33); VSS Vehicle.Body.Lights", q="Between nightfall and dawn",
  d="The exterior lights of the vehicle: driving (high) and passing (low) beams, fog lights, direction indicators, brake lights and hazard lights.",
  wn=["oewn-03509141-n"], alt=["headlight", "headlamp"], lay=["lights on", "turn on the lights", "full beam", "dipped lights"],
  map=["RULE:VC68-32", "RULE:VC68-33"], gap=VSSG.format("lights", "Vehicle.Body.Lights.Beam.Low.IsOn, Fog.Front.IsOn"))
C("DirectionIndicator", "VehicleLight", "Direction indicator", VH, src="VC68", loc="Article 14 (3) (VC68-14-3); VSS Vehicle.Body.Lights.DirectionIndicator.Left.IsSignaling", q="give clear and sufficient warning",
  d="The flashing light by which a driver warns before turning or moving laterally.", wn=["oewn-07277372-n"], alt=["turn signal", "blinker"], lay=["indicate", "signal left", "signal right"],
  map=["RULE:VC68-14-3", "CAV2/BasicEnvironmentDescriptors.json#BasicEnvironmentObjects"])
C("HazardLights", "VehicleLight", "Hazard warning lights", VH, src="VSS", loc="Vehicle.Body.Lights.Hazard.IsSignaling", q="Indicates if light is signaling or off",
  d="All direction indicators flashing together, warning that the vehicle is a hazard; VC68 Article 23 (5) requires a warning when stationary.", lay=["hazards", "flashers", "emergency lights"],
  map=["RULE:VC68-23-5"], gap=VSSG.format("hazard lights", "Vehicle.Body.Lights.Hazard.IsSignaling"))
C("Horn", "VehiclePart", "Horn", VH, src="VC68", loc="Article 28 (VC68-28); VSS Vehicle.Body.Horn.IsActive", q="Audible warnings only to avoid an accident",
  d="The audible warning device of the vehicle, used only to avoid an accident or, outside built-up areas, to warn a driver of overtaking.", wn=["oewn-07280214-n"],
  lay=["honk", "beep", "sound the horn"], map=["RULE:VC68-28"])
C("Wiper", "VehiclePart", "Windscreen wiper", VH, src="VSS", loc="Vehicle.Body.Windshield.Front.Wiping.Mode", q="Wiper mode requested by user/driver",
  d="The wiper of the windscreen, with its mode (off, slow, medium, fast, interval, rain sensor).", wn=["oewn-04598049-n"], lay=["wipers on", "the wipers"],
  map=[], gap=VSSG.format("wipers", "Vehicle.Body.Windshield.Front.Wiping.Mode"))
C("ClimateControl", "VehiclePart", "Climate control", VH, src="VSS", loc="Vehicle.Cabin.HVAC.IsAirConditioningActive, AmbientAirTemperature", q="Is Air conditioning active.",
  d="Heating, ventilation and air conditioning of the cabin, with the cabin air temperature.", wn=["oewn-02689238-n"], alt=["HVAC", "air conditioning"],
  lay=["it's hot", "it's cold", "turn up the heat", "AC on", "too warm in here", "temperature"], map=[], gap=VSSG.format("climate", "Vehicle.Cabin.HVAC.*"))
C("Trunk", "VehiclePart", "Trunk", VH, src="VSS", loc="Vehicle.Body.Trunk.Rear.IsOpen", q="Trunk status.", d="The luggage compartment of the vehicle, open or closed.",
  wn=["oewn-03701391-n"], lay=["the boot", "my luggage", "my bags", "open the trunk"], map=[], gap=VSSG.format("the trunk", "Vehicle.Body.Trunk.Rear.IsOpen"))
C("Battery", "VehiclePart", "Traction battery", VH, src="CAVSCH", loc="CAVState.json CAVState.BatteryState; FailureIDs BatteryLow; VSS TractionBattery.StateOfCharge.Displayed", q="Battery condition",
  d="The battery that powers the vehicle, with its remaining capacity (percentage) and the range it allows.", wn=["oewn-02813606-n"], lay=["charge", "battery level", "will the battery last", "do we have enough charge"],
  map=["CAV2/CAVState.json#CAVState.BatteryState.Percentage", "CAV2/FailureIDs.json=BatteryLow"], gap="No remaining range (VSS Vehicle.Powertrain.TractionBattery.Range) in CAV State.")
C("Brake", "VehiclePart", "Brake", VH, src="CAVDEF", loc="'Brake'", q="having the function to decelerate a CAV", d="A system activated by the Motion Actuation Subsystem to decelerate a CAV.",
  wn=["oewn-02892666-n"], lay=["brake", "slow down"], map=["CAV2/BrakeCommand.json#BrakeCommand", "CAV2/CAVState.json#CAVState.BrakeResponsiveness"])
C("Motor", "VehiclePart", "Motor", VH, src="CAVDEF", loc="'Motor'", q="having the function to accelerate a CAV", d="A system activated by the Motion Actuation Subsystem to accelerate a CAV.",
  wn=["oewn-03795479-n"], alt=["engine"], lay=["accelerate", "faster"], map=["CAV2/MotorCommand.json#MotorCommand"])
C("Wheel", "VehiclePart", "Wheel", VH, src="CAVDEF", loc="'Wheel'", q="having the function to steer a CAV", d="A system activated by the Motion Actuation Subsystem to steer a CAV.",
  wn=["oewn-04320641-n"], alt=["steering"], lay=["steer", "turn"], map=["CAV2/WheelCommand.json#WheelCommand"])
C("Sensor", "VehiclePart", "Environment Sensing Technology", VH, src="CAVDEF", loc="'Environment Sensing Technology'", q="Audio, LiDAR, RADAR, Ultrasound, Visual, and Offline Map",
  d="One of the technologies by which the Environment Sensing Subsystem senses the environment: audio, LiDAR, RADAR, ultrasound, visual, Offline Map.", wn=["oewn-03185635-n"],
  alt=["LiDAR", "RADAR", "camera", "ultrasound", "GNSS"], lay=["how do you see", "your sensors", "can you see it"], map=["CAV2/ESSSceneDescriptors.json#ESSSceneDescriptors"])
C("VehicleState", "owl:Thing", "CAV State", VH, src="CAVDEF", loc="'CAV - State'", q="A description of the state of the CAV generated by the CAV's AMS", join="cav-state",
  d="The state of the CAV as its AMS assesses it: battery, brake, motor and wheel responsiveness.", map=["CAV2/CAVState.json#CAVState"])
C("Speed", "owl:Thing", "Speed", VH, src="CAVDEF", loc="'Data - Speedometer'; VSS Vehicle.Speed", q="the speed of a CAV as measured by the sensor",
  d="How fast the vehicle moves, as measured by the speedometer.", wn=["oewn-15307914-n"], alt=["velocity"],
  lay=["how fast are we going", "what speed", "slow down", "speed up", "go faster", "drive slower"],
  map=["CAV2/SpatialData.json#SpatialData", "CAV2/MotorResponse.json#AchievedVelocity"], gap="The AMS-HCI Message carries no speed for the passenger and no request to drive slower or faster (Personal Preferences has only PreferredDrivingStyle).")
C("Failure", "owl:Thing", "Failure", VH, src="CAVSCH", loc="FailureIDs.json; AMSHCIMessage AMSMessage.FailureID", q="Identifier of a CAV equipment failure condition", join="failure",
  d="An equipment failure of the CAV the AMS tells the HCI: battery low or mechanics.", map=["CAV2/FailureIDs.json=Mechanics", "CAV2/AMSHCIMessage.json#AMSMessage.FailureID"])

# ---------------------------------------------------------------------------------------------------------------------- (d) the trip
TR = "Trip"
C("Trip", "owl:Thing", "Trip", TR, src="OEWN", loc="synset trip / journey", wn=["oewn-00309196-n", "oewn-00307252-n"], lay=["the ride", "our trip", "the journey", "how long is the ride"],
  d="A passenger's journey in the CAV from an origin to a destination along a Route, with its stops, arrival and fare.", choice="the relation of trip to Route, stops and fare is MPAI's; OEWN defines a trip as a journey",
  map=["CAV2/AMSHCIMessage.json#HCIMessage.RequestedRoutes", "CAV2/AMSHCIMessage.json#AMSMessage.RouteStatus"],
  gap="No Trip in CAV-TEC: what a passenger books (origin, destination, stops, passengers, fare, booking) has no Data Type; the Route is the CAV's path.",
  extra={"seeAlso": ["https://spec.edmcouncil.org/auto/ontology/AV/VehicleAutomationLevels/Trip"]})
C("Origin", "owl:Thing", "Origin", TR, src="OEWN", loc="synset point of departure", wn=["oewn-08524579-n"], lay=["where we started", "pick me up", "pick-up point", "from here"],
  d="The place where a trip begins.", map=["CAV2/Route.json#RouteSegments.WayPoint1ID", "OSD/PointOfView.json#PointOfViewID"])
C("Destination", "owl:Thing", "Destination", TR, src="OEWN", loc="synset destination", wn=["oewn-08585406-n"], lay=["where to", "drop me at", "drop-off", "I'm going to", "take me to"],
  d="The place designated as the end of a trip.", join="ask-routes", map=["CAV2/AMSHCIMessage.json#HCIMessage.RequestedRoutes", "CAV2/Route.json#RouteSegments.WayPoint2ID"])
C("Route", "owl:Thing", "Route", TR, src="CAVDEF", loc="'Route'", q="A Data Type representing a sequence of Waypoints", join="route",
  d="A sequence of Way Points on an Offline Map, each with the expected time of arrival.", wn=["oewn-08633886-n"], lay=["which way", "the way", "another way"], map=["CAV2/Route.json#RouteSegments"])
C("Waypoint", "owl:Thing", "Waypoint", TR, src="CAVDEF", loc="'Waypoint'", q="The coordinates of a point on an Offline Map", join="waypoint",
  d="The coordinates of a point on an Offline Map.", map=["CAV2/Route.json#RouteSegments.WayPoint1ID"])
C("Stop", "owl:Thing", "Stop", TR, src="CAVSCH", loc="AMSHCIMessage HCIMessage.RequestedRoutes 'List of requested Routes with Stops'", q="List of requested Routes with Stops",
  d="An intermediate place where the CAV halts on a trip before its destination (OEWN: a brief stay in the course of a journey).", wn=["oewn-01058335-n"],
  lay=["stop on the way", "make a stop", "via", "on the way", "drop my friend first"], map=["CAV2/AMSHCIMessage.json#HCIMessage.RequestedRoutes"])
C("Arrival", "owl:Thing", "Arrival", TR, src="CAVSCH", loc="AMSHCIMessage RouteStatus 'Arrived'; Route EstimatedArrDepSpaceTime", q="Arrived: stopped at the Route's destination", join="status-arrived",
  d="The CAV reaching the destination of the Route; the estimated arrival time is known for each Way Point.", wn=["oewn-00049115-n"], map=["CAV2/AMSHCIMessage.json=Arrived"])
C("ArrivalTime", "owl:Thing", "Estimated arrival time", TR, src="CAVSCH", loc="Route.json RouteSegments.EstimatedArrDepSpaceTime", q="Estimated arrival and departure Space/Time at WayPoint2ID",
  d="The time the CAV is expected to arrive at a Way Point, and so at the destination.", alt=["ETA"], lay=["when do we get there", "how long", "are we nearly there", "how much longer", "what time will we arrive", "will I be late"],
  map=["CAV2/Route.json#RouteSegments.EstimatedArrDepSpaceTime"])
C("Distance", "owl:Thing", "Distance", TR, src="OEWN", loc="synset distance", wn=["oewn-05136830-n"], lay=["is it far", "how far", "how many kilometres", "how far is it"],
  d="The length of the way between two places; for a passenger, how far the destination still is.", choice="the remaining distance of a trip is not in a source; VSS Vehicle.TraveledDistanceSinceStart is the distance already travelled",
  map=["CAV2/RoadAttributes.json#Length"], gap="No length or remaining distance in Route (CAV-RTE): only the Road Attributes Length of a road segment.")
C("Fare", "owl:Thing", "Fare", TR, src="OEWN", loc="synset fare", wn=["oewn-13329169-n"], lay=["how much", "what's the fare", "the price", "pay", "can I pay by card", "receipt", "how much does it cost"],
  d="The sum charged for riding in a public conveyance (OEWN).", map=[], gap="No fare, payment or receipt in CAV-TEC; a taxi CAV needs them (the MMM taxi of N-52 has its own).")
C("PickUpSetDown", "owl:Thing", "Standing (pick up or set down)", TR, src="VC68", loc="Article 1 (k) (i)", q="stationary for the time needed to pick up or set down persons",
  d="A vehicle is standing when it is stationary for the time needed to pick up or set down persons or to load or unload goods.",
  lay=["pull over", "let me out here", "drop me here", "stop here", "pick up", "stop over there"], wn=["oewn-01845533-v"],
  map=["CAV2/RouteCommandIDs.json=Suspend", "RULE:VC68-23-3"], gap="No 'stop here to set down' command: Route Command Suspend halts the Route but does not say where it is lawful to stand (VC68-23-3).")
C("Parking", "owl:Thing", "Parking", TR, src="VC68", loc="Article 1 (k) (ii)", q="stationary for any reason other than", d="A vehicle is parked when it is stationary beyond the time needed to pick up or set down persons or goods.",
  wn=["oewn-00169326-n"], lay=["park", "wait here", "park the car"], map=["SIGN:C-Parking-Prohibited"])
for rc, lay_, join_ in [("Execute", ["start", "let's go"], "cmd-execute"), ("Suspend", ["wait here", "pause"], "cmd-suspend"), ("Resume", ["go on", "continue"], "cmd-resume"),
                        ("Change", ["change the route", "go another way"], "cmd-change"), ("Stop", ["stop", "end the trip"], "cmd-stop")]:
    I("RouteCommand" + rc, "RouteCommand", "Route Command " + rc, TR, src="CAVSCH", loc=f"RouteCommandIDs.json {rc}", q=rc, d=f"The Route Command {rc} the HCI gives the AMS.",
      lay=lay_, join=join_, map=[f"CAV2/RouteCommandIDs.json={rc}"])
C("RouteCommand", "owl:Thing", "Route Command", TR, src="CAVSCH", loc="RouteCommandIDs.json", q="Command to apply to the current Route", d="A command of the HCI to the AMS on the current Route: Execute, Suspend, Resume, Change, Stop.",
  dkn=False, map=["CAV2/AMSHCIMessage.json#HCIMessage.RouteCommand"])
C("RouteStatus", "owl:Thing", "Route Status", TR, src="CAVSCH", loc="AMSHCIMessage AMSMessage.RouteStatus", q="State of the Route the CAV was commanded to drive",
  d="The state of the Route the CAV drives: Executing, Suspended, Stopped, Arrived.", dkn=False, map=["CAV2/AMSHCIMessage.json#AMSMessage.RouteStatus.Status"])
C("OfflineMap", "owl:Thing", "Offline Map", TR, src="CAVDEF", loc="'Offline Map'", q="A previously created digital map of an Environment and associated metadata", join="offline-map",
  d="A previously created digital map of an Environment and its metadata.", wn=["oewn-04104350-n"], map=["OSD/OfflineMapObject.json#OfflineMapObjectID"])
C("PointOfView", "owl:Thing", "Point of View", TR, src="OSD", loc="PointOfView.json", q="Point of View", join="point-of-view",
  d="A Position and an Orientation.", lay=["where are we", "our location", "where am I"], map=["OSD/PointOfView.json#CartPosition", "OSD/PointOfView.json#Orientation"])
C("TrafficJam", "owl:Thing", "Traffic jam", TR, src="CAVSCH", loc="RoadState.json TrafficJam (Length, Severity, EstimatedDelay)", q="EstimatedDelay",
  d="A queue of slow or stopped traffic, with its length, severity and the delay it causes.", wn=["oewn-08200459-n"], alt=["congestion"], lay=["traffic", "why are we stuck", "is there traffic", "delay", "jam"],
  map=["CAV2/RoadState.json#TrafficJam.EstimatedDelay", "SIGN:A-Traffic-Congestion"])
C("Detour", "owl:Thing", "Detour", TR, src="CAVSCH", loc="RoadState.json Hazard.RecommendedAction 'reroute'; RouteCommandIDs Change", q="reroute",
  d="A different way taken because the planned one is blocked or slow.", wn=["oewn-03187172-n"], lay=["another way", "avoid", "go round it", "a shortcut", "diversion"],
  map=["CAV2/RouteCommandIDs.json=Change", "CAV2/RoadState.json#Hazard.RecommendedAction"])

# ---------------------------------------------------------------------------------------------------------------------- (e) roles
RO = "Roles"
C("RoadUserRole", "owl:Thing", "Road user", RO, src="VC68", loc="Chapter II, Article 7 (VC68-7-1)", q="Road-users shall avoid any behaviour likely to endanger",
  d="Anyone using a road: drivers, passengers, pedestrians, cyclists and the persons who guide animals.", lay=["other cars", "people on the road"], map=["CAV2/TrafficRules.json#Rules"])
C("Driver", "RoadUserRole", "Driver", RO, src="VC68", loc="Article 1 (v); Article 34 bis", q="any person who drives a motor vehicle or other vehicle",
  d="Any person who drives a vehicle (including a cycle) or guides animals on a road; the requirement of a driver is deemed satisfied by a compliant automated driving system (Article 34 bis).",
  wn=["oewn-10054631-n"], lay=["who is driving", "is anyone driving", "no driver"], map=["RULE:VC68-8-1", "RULE:VC68-34bis"],
  extra={"seeAlso": ["https://spec.edmcouncil.org/auto/ontology/AV/VehicleAutomationLevels/HumanDriver"]})
C("Passenger", "RoadUserRole", "Passenger", RO, src="OEWN", loc="synset passenger; VC68 TrafficRules AppliesTo 'Passenger'; J3016 passenger (no driving role)",
  d="A traveller riding in a vehicle who is not operating it (OEWN).", wn=["oewn-10423621-n"], lay=["me", "I", "we", "my friend"],
  map=["CAV2/PersonalProfile.json#PersonalProfileData", "CAV2/PersonalPreferences.json#PersonalPreferenceData"],
  extra={"seeAlso": ["https://spec.edmcouncil.org/auto/ontology/AV/VehicleAutomationLevels/Passenger"]})
C("Pedestrian", "RoadUserRole", "Pedestrian", RO, src="VC68", loc="Article 20 (VC68-20-2, VC68-20-6)", q="Pedestrians use pavements or verges",
  d="A person going on foot (OEWN), using pavements or verges and crossing at crossings.", wn=["oewn-10431800-n"], lay=["people", "someone crossing", "a man walking", "that person"],
  map=["RULE:VC68-20-6", "CAV2/BasicEnvironmentDescriptors.json#BasicEnvironmentObjects", "OSD/InstanceIdentifier.json#InstanceIdentifierData.Taxonomy.TaxonomyDataURI"],
  gap="CAV-TEC fixes no Taxonomy for the Instance Identifier (OSD-IID) of an Environment Object, so 'pedestrian', 'cyclist', 'car' are free labels; this ontology could be it (TaxonomyDataURI = automobile.ttl, TaxonomyLevelIDs = RoadUserRole, Pedestrian).")
C("Cyclist", "RoadUserRole", "Cyclist", RO, src="VC68", loc="Article 1 (l); Article 27 (VC68-27)", q="propelled solely by the muscular energy of the persons on that vehicle",
  d="A person riding a cycle, a vehicle of at least two wheels propelled solely by muscular energy.", wn=["oewn-10005719-n"], alt=["bicyclist"], lay=["a bike", "the cyclist", "bicycle"],
  map=["RULE:VC68-27", "CAV2/VehicleTypes.json=Bicycle", "OSD/InstanceIdentifier.json#InstanceIdentifierData.InstanceLabel"])
C("Motorcyclist", "RoadUserRole", "Motor cyclist", RO, src="VC68", loc="Article 1 (n); Article 27", q="any two-wheeled vehicle, with or without a side-car, which is equipped with a propelling engine",
  d="A person riding a motor cycle.", wn=["oewn-10353722-n"], lay=["motorbike", "scooter"], map=["CAV2/VehicleTypes.json=Motorcycle"])
C("PriorityVehicle", "RoadUserRole", "Priority vehicle", RO, src="VC68", loc="Article 34 (1) (VC68-34-1); AMSAlertMessageIDs Ambulance, Authority", q="special luminous and audible warnings",
  d="A vehicle with special luminous and audible warnings (ambulance, police, fire service) to which other road users make room.", wn=["oewn-02703861-n"],
  lay=["ambulance", "police car", "fire engine", "siren", "emergency vehicle"], map=["RULE:VC68-34-1", "CAV2/AMSAlertMessageIDs.json=Ambulance", "CAV2/TrafficSignObjects.json#TrafficSignObject.TrafficObjects.PriorityInformation"])
C("Human", "owl:Thing", "Human-CAV Interaction", RO, src="CAVDEF", loc="'Remote - HCI'; HCI Subsystem", q="The Human-CAV Interaction Subsystem", join="hci",
  d="The CAV Subsystem that converses with the humans in and around the CAV.", map=[])
C("RemoteAssistant", "RoadUserRole", "Remote assistant", RO, src="J3016", loc="J3016_202104 (remote assistance); EDMC AUTO RemoteAssistant", q="",
  d="A person outside the vehicle who gives an automated driving system advice or information, without driving it in real time.", lay=["can I talk to a person", "call someone", "help", "operator"],
  map=[], gap="No remote assistance or human operator in CAV-TEC: the passenger who asks for a person has nowhere to go.",
  extra={"seeAlso": ["https://spec.edmcouncil.org/auto/ontology/AV/VehicleAutomationLevels/RemoteAssistant"]})

# ---------------------------------------------------------------------------------------------------------------------- (f) conditions
CO = "Conditions"
C("Weather", "owl:Thing", "Weather", CO, src="CAVDEF", loc="'Data - Weather'", q="Temperature, Humidity, Air Pressure, Ice conditions, Wind conditions", join="weather",
  d="Temperature, humidity, air pressure, ice, wind and water in its various states, as the CAV measures them.", wn=["oewn-11545095-n"], lay=["what's the weather", "is it raining", "how cold is it outside", "outside temperature"],
  map=["CAV2/WeatherData.json#WeatherData"])
for wid, fld, lab, wn_, lay_, join_ in [("Rain", "Rain", "Rain", ["oewn-11521799-n"], ["raining", "wet", "downpour"], ""),
                                        ("Snow", "Snow", "Snow", ["oewn-11528800-n"], ["snowing", "snowy"], ""),
                                        ("Fog", "Fog", "Fog", ["oewn-11478731-n"], ["foggy", "mist", "can't see"], ""),
                                        ("Ice", "Ice", "Ice", ["oewn-14939335-n"], ["icy", "frozen road", "black ice"], "env-ice"),
                                        ("Wind", "WindConditions", "Wind", ["oewn-11546388-n"], ["windy", "gust", "storm"], "env-wind"),
                                        ("Hail", "Hail", "Hail", ["oewn-11485929-n"], ["hailing"], ""),
                                        ("OutsideTemperature", "Temperature", "Air temperature", ["oewn-05018974-n"], ["hot outside", "cold outside", "degrees"], "")]:
    C(wid, "Weather", lab, CO, src="CAVSCH", loc=f"WeatherData.json WeatherData.{fld}", q=fld, d=None, wn=wn_, lay=lay_, join=join_, map=[f"CAV2/WeatherData.json#WeatherData.{fld}"],
      extra={"defFromWn": True})
C("Illumination", "owl:Thing", "Illumination", CO, src="VC68", loc="Article 32 (VC68-32); ISO 34503 / PAS 1883 environmental conditions: illumination", q="Between nightfall and dawn, and when visibility is inadequate",
  d="The light in which the CAV drives: day, night (between nightfall and dawn), dusk, low sun, artificial lighting; lights are used at night and when visibility is inadequate.",
  wn=["oewn-14006632-n"], alt=["daylight", "night", "darkness"], lay=["it's dark", "at night", "sun in the eyes", "is it light"], map=["RULE:VC68-32"],
  gap="No illumination (day/night, low sun) in Weather Data (CAV-WDT) or Road State (CAV-RDS), though VC68-32 depends on it.",
  extra={"seeAlso": ["https://spec.edmcouncil.org/auto/ontology/AV/VehicleAutomationLevels/Daylight", "https://spec.edmcouncil.org/auto/ontology/AV/VehicleAutomationLevels/Nighttime"]})
C("Visibility", "owl:Thing", "Visibility", CO, src="VC68", loc="Article 32 (VC68-32); WeatherData Fog 'Fog density / visibility'", q="when visibility is inadequate",
  d="How far one can see; inadequate in fog, snowfall or heavy rain.", wn=["oewn-05024624-n"], lay=["can you see", "poor visibility"], map=["CAV2/WeatherData.json#WeatherData.Fog"])
C("RoadSurfaceCondition", "owl:Thing", "Road surface condition", CO, src="CAVSCH", loc="RoadState.json SurfaceCondition", q="WetnessLevel, SnowDepth, IcePresence, FrictionCoefficientEstimate",
  d="The state of the road surface: wetness, snow depth, ice, oil, and the friction it gives.", lay=["slippery", "is the road wet", "is it safe"],
  map=["CAV2/RoadState.json#SurfaceCondition"])
C("Grip", "RoadSurfaceCondition", "Grip", CO, src="CAVSCH", loc="RoadState.json SurfaceCondition.FrictionCoefficientEstimate; VehicleResponseVocabulary Surface.Friction", q="FrictionCoefficientEstimate",
  d="The friction between tyres and road, estimated as a coefficient.", wn=["oewn-11480680-n"], alt=["friction", "traction"], lay=["slipping", "skid", "skidding"],
  map=["CAV2/RoadState.json#SurfaceCondition.FrictionCoefficientEstimate"])
C("Hazard", "owl:Thing", "Hazard", CO, src="CAVSCH", loc="RoadState.json Hazard.HazardType", q="pothole/debris/animal/fallen_tree/flooding/obstruction/ice_patch",
  d="Something on the road that endangers driving: pothole, debris, animal, fallen tree, flooding, obstruction, ice patch.", wn=["oewn-14565454-n"], lay=["what's that on the road", "danger", "obstacle", "something in the road"],
  map=["CAV2/RoadState.json#Hazard.HazardType"])
for hid, ht, lab, wn_, lay_, join_ in [("Pothole", "pothole", "Pothole", ["oewn-09420951-n"], ["hole in the road", "bumpy"], "env-pothole"),
                                       ("Debris", "debris", "Debris", ["oewn-14882048-n"], ["rubbish on the road"], ""),
                                       ("AnimalOnRoad", "animal", "Animal on the road", ["oewn-00015568-n"], ["a dog", "a cat", "deer"], ""),
                                       ("Flooding", "flooding", "Flooding", ["oewn-11475008-n"], ["flood", "flooded", "water on the road"], "env-water")]:
    I(hid, "Hazard", lab, CO, src="CAVSCH", loc=f"RoadState.json Hazard.HazardType '{ht}'", q=ht, d=None, wn=wn_, lay=lay_, join=join_, map=["CAV2/RoadState.json#Hazard.HazardType"],
      extra={"defFromWn": True})
C("Traffic", "owl:Thing", "Traffic", CO, src="CAVDEF", loc="'Traffic'", q="The set of CAVs, CAV-Aware entities, humans, and objects moving in or near a Road", join="traffic",
  d="The set of CAVs, CAV-Aware entities, humans and objects moving in or near a Road.", wn=["oewn-08442260-n"], map=["CAV2/RoadState.json#TrafficFlow"])
C("ODD", "owl:Thing", "Operational design domain", CO, src="J3016", loc="J3016_202104 (ODD); ISO 34503:2023 taxonomy: scenery, environmental conditions, dynamic elements", q="",
  d="The conditions (scenery, environment, traffic) under which an automated driving system is designed to operate; outside them it performs a fallback.",
  alt=["ODD"], lay=["can you drive in this", "is it safe to drive", "why can't you go there"], map=[],
  gap="No Operational Design Domain in CAV-TEC: the CAV cannot tell a passenger that a place or a condition is outside what it is designed for.",
  extra={"seeAlso": ["https://spec.edmcouncil.org/auto/ontology/AV/VehicleAutomationLevels/OperationalDesignDomain"]})
for oid, lab, d_, lay_ in [("Scenery", "Scenery", "The fixed elements of the operating environment: zones, drivable area, junctions, special and temporary structures.", ["the area"]),
                           ("EnvironmentalConditions", "Environmental conditions", "Weather, particulates, illumination and connectivity in which the system operates.", ["conditions"]),
                           ("DynamicElements", "Dynamic elements", "The traffic (agents, density, flow) and the subject vehicle's own motion.", ["the traffic around"])]:
    C(oid, "ODD", lab, CO, src="ISO34503", loc="ISO 34503:2023 top-level ODD taxonomy (PAS 1883:2020 clause 5)", q="", d=d_, lay=lay_, map=[], dkn=False)

# ---------------------------------------------------------------------------------------------------------------------- (g) automation
AU = "Automation"
C("DrivingAutomationLevel", "owl:Thing", "Level of driving automation", AU, src="J3016", loc="J3016_202104 levels 0 to 5; EDMC AUTO DrivingAutomation", q="",
  d="One of six levels (0 to 5) by which J3016 classifies how much of the driving a system performs.", alt=["SAE level", "automation level"],
  lay=["are you self-driving", "is this autonomous", "what level are you", "do you need a driver"], map=[],
  gap="No level of driving automation in CAV-TEC (CAV Identifier has no field for it).")
for n, lid, lab, d_ in [(0, "NoDrivingAutomation", "Level 0 - No driving automation", "The human driver performs all the driving."),
                        (1, "DriverAssistance", "Level 1 - Driver assistance", "A system controls either steering or speed; the driver does the rest."),
                        (2, "PartialDrivingAutomation", "Level 2 - Partial driving automation", "A system controls steering and speed; the driver supervises all the time."),
                        (3, "ConditionalDrivingAutomation", "Level 3 - Conditional driving automation", "The system drives within its ODD; a fallback-ready user takes over when asked."),
                        (4, "HighDrivingAutomation", "Level 4 - High driving automation", "The system drives and performs its own fallback within its ODD; no driver needed there."),
                        (5, "FullDrivingAutomation", "Level 5 - Full driving automation", "As level 4, with no ODD limits.")]:
    I(lid, "DrivingAutomationLevel", lab, AU, src="J3016", loc=f"J3016_202104 level {n}; EDMC AUTO {lid}", q="", d=d_ + " (MPAI wording of SAE J3016.)", lay=[f"level {n}"], map=[],
      dkn=n >= 3, extra={"seeAlso": [f"https://spec.edmcouncil.org/auto/ontology/AV/VehicleAutomationLevels/{lid}"]})
C("ADS", "owl:Thing", "Automated driving system", AU, src="VC68", loc="Article 34 bis (ECE/TRANS/WP.1/2020/1/Rev.1); J3016 ADS (levels 3-5)", q="while the vehicle is using an automated driving system",
  d="The hardware and software that perform the whole dynamic driving task on a sustained basis; when it complies with the regulations, the requirement of a driver is deemed satisfied (VC68 Article 34 bis).",
  alt=["ADS", "self-driving system", "autopilot"], lay=["self-driving", "autonomous", "who's driving", "the computer drives"], map=["RULE:VC68-34bis"],
  extra={"seeAlso": ["https://spec.edmcouncil.org/auto/ontology/AV/VehicleAutomationLevels/AutomatedDrivingSystem"]})
C("DDT", "owl:Thing", "Dynamic driving task", AU, src="J3016", loc="J3016_202104 (DDT); EDMC AUTO DynamicDrivingTask", q="",
  d="All the real-time operational and tactical functions of driving (steering, speed, monitoring and responding to objects and events), excluding trip planning.", alt=["DDT"],
  map=["CAV2/AMSMASMessage.json#AMSMessage"], dkn=False)
C("DDTFallback", "owl:Thing", "Fallback", AU, src="J3016", loc="J3016_202104 (DDT fallback); EDMC AUTO DynamicDrivingTaskFallback", q="",
  d="The response, by the system or a user, to a system failure or to leaving the ODD, that ends in a minimal risk condition.", lay=["what if something goes wrong", "what if you break down", "emergency"],
  map=["CAV2/AMSHCIMessage.json#AMSMessage.FailureID"], gap="No fallback or minimal risk manoeuvre in the AMS-HCI Message: the passenger is told a FailureID but not what the CAV does about it.",
  extra={"seeAlso": ["https://spec.edmcouncil.org/auto/ontology/AV/VehicleAutomationLevels/DynamicDrivingTaskFallback"]})
C("MinimalRiskCondition", "owl:Thing", "Minimal risk condition", AU, src="J3016", loc="J3016_202104 (minimal risk condition); EDMC AUTO MinimalRiskCondition", q="",
  d="A stable, stopped condition the vehicle is brought to, to reduce the risk of a crash when a trip cannot go on.", lay=["safe stop", "stopped safely", "why did we stop"],
  map=["CAV2/AMSHCIMessage.json=Stopped"], extra={"seeAlso": ["https://spec.edmcouncil.org/auto/ontology/AV/VehicleAutomationLevels/MinimalRiskCondition"]})

# ---------------------------------------------------------------------------------------------------------------------- relations
P("hasPart", "has part", "owl:Thing", "owl:Thing", "A whole has a part (a road its carriageways, a carriageway its lanes, a vehicle its parts).", "VC68", "Article 1 (e), (g)", "a road may comprise several carriageways", inverse="isPartOf")
P("connects", "connects", "Intersection", "Road", "An intersection joins two or more roads.", "VC68", "Article 1 (h)", "crossroad, junction or fork")
P("locatedOn", "is located on", "TrafficSignal", "RoadSegment", "A sign, light or marking is placed on or beside a segment of road.", "CAVDEF", "'Road - Geometry'", "the positioning of the physical elements of the roadway")
P("hasState", "has state", "TrafficLight", "TrafficLightState", "A traffic light shows one aspect at a time.", "VCRSS68", "'Lights'")
P("requiresBehaviour", "requires", "owl:Thing", "TrafficBehaviour", "A sign, light aspect or rule requires a behaviour of road users.", "VCRSS68", "Signs-1968.json Effect.Behaviour")
P("governedBy", "is governed by", "TrafficSignal", "TrafficRule", "A sign's meaning is given by a rule of the road.", "VCRSS68", "Signs-1968.json Effect.Rule")
P("appliesTo", "applies to", "TrafficRule", "RoadUserRole", "A rule binds a kind of road user.", "CAVSCH", "TrafficRules.json Rule.AppliesTo")
P("hasOrigin", "has origin", "Trip", "Origin", "A trip starts at an origin.", "CAVSCH", "Route.json first RouteSegments.WayPoint1ID")
P("hasDestination", "has destination", "Trip", "Destination", "A trip ends at a destination.", "CAVSCH", "AMSHCIMessage HCIMessage.RequestedRoutes")
P("hasStop", "has stop", "Trip", "Stop", "A trip may have intermediate stops.", "CAVSCH", "AMSHCIMessage 'Routes with Stops'")
P("follows", "follows", "Trip", "Route", "A trip is driven along a Route selected by the passenger.", "CAVSCH", "AMSHCIMessage SelectedRouteID")
P("hasWaypoint", "has Waypoint", "Route", "Waypoint", "A Route is a sequence of Way Points.", "CAVDEF", "'Route'")
P("carries", "carries", "Vehicle", "Passenger", "A vehicle carries passengers who do not operate it.", "OEWN", "synset passenger")
P("operates", "operates", "CAV", "Vehicle", "A CAV issues the control instructions to the Brakes, Motors and Wheels of its vehicle.", "CAVDEF", "'Connected Autonomous Vehicle'", "issuing control instructions to its Brakes, Motors, and Wheels")
P("hasCondition", "has condition", "RoadSegment", "owl:Thing", "A road segment has a surface condition, weather and hazards at a time.", "CAVSCH", "RoadState.json SurfaceCondition, WeatherData, Hazard")
P("hasAutomationLevel", "has level of automation", "Vehicle", "DrivingAutomationLevel", "A vehicle's automation feature has a J3016 level.", "J3016", "levels 0-5")
P("withinODD", "is within", "owl:Thing", "ODD", "A condition is inside or outside the ODD of an automated driving system.", "ISO34503", "taxonomy")
P("respondsWith", "responds with", "Failure", "DDTFallback", "A failure is responded to with a fallback.", "J3016", "DDT fallback")
P("achieves", "achieves", "DDTFallback", "MinimalRiskCondition", "A fallback ends in a minimal risk condition.", "J3016", "DDT fallback")
P("commands", "is commanded by", "Trip", "RouteCommand", "The passenger commands the Route of the trip.", "CAVSCH", "AMSHCIMessage HCIMessage.RouteCommand")
P("delays", "delays", "owl:Thing", "ArrivalTime", "A traffic jam or hazard delays the arrival.", "CAVSCH", "RoadState.json TrafficJam.EstimatedDelay")

# assertions between classes (class-level relations, used by the measure of what relations would add)
for s, p, o, src, loc in [
    ("Road", "hasPart", "Carriageway", "VC68", "1 (e)"), ("Carriageway", "hasPart", "Lane", "VC68", "1 (g)"), ("Road", "hasPart", "Pavement", "VC68", "20 (2)"),
    ("Intersection", "connects", "Road", "VC68", "1 (h)"), ("TrafficLight", "locatedOn", "Intersection", "VCRSS68", "A 'Intersection with light signal'"),
    ("StopLine", "locatedOn", "Intersection", "VCRSS68", "Markings 'Stop line'"), ("TrafficLight", "governedBy", "TrafficRule", "VCRSS68", "Lights rule VC68-5-2"),
    ("StopSign", "requiresBehaviour", "GiveWay", "VCRSS68", "B-Stop StopAndGiveWay"), ("GiveWaySign", "requiresBehaviour", "GiveWay", "VCRSS68", "B-Give-Way"),
    ("SpeedLimitSign", "requiresBehaviour", "SpeedLimit", "VCRSS68", "C-Maximum-Speed"), ("LightRed", "requiresBehaviour", "StopLine", "VCRSS68", "VC68 Art. 23 stop at the stop line"),
    ("PedestrianCrossing", "requiresBehaviour", "GiveWay", "VC68", "21 (1)"), ("Pedestrian", "locatedOn", "PedestrianCrossing", "VC68", "20 (6)"),
    ("Pedestrian", "locatedOn", "Pavement", "VC68", "20 (2)"), ("TrafficRule", "appliesTo", "Driver", "CAVSCH", "Rule.AppliesTo"),
    ("Trip", "hasOrigin", "Origin", "CAVSCH", ""), ("Trip", "hasDestination", "Destination", "CAVSCH", ""), ("Trip", "hasStop", "Stop", "CAVSCH", ""),
    ("Trip", "follows", "Route", "CAVSCH", ""), ("Route", "hasWaypoint", "Waypoint", "CAVDEF", ""), ("Trip", "hasPart", "Fare", "MPAI", "a taxi trip has a fare"),
    ("Destination", "hasPart", "ArrivalTime", "CAVSCH", "EstimatedArrDepSpaceTime"), ("Destination", "hasPart", "Distance", "MPAI", "remaining distance"),
    ("TrafficJam", "delays", "ArrivalTime", "CAVSCH", "EstimatedDelay"), ("Hazard", "delays", "ArrivalTime", "CAVSCH", "RecommendedAction"),
    ("Detour", "hasPart", "Route", "CAVSCH", "RouteCommand Change"), ("PickUpSetDown", "hasPart", "Pavement", "VC68", "23 (1)"),
    ("PickUpSetDown", "governedBy", "TrafficRule", "VC68", "23 (3)"), ("Door", "governedBy", "TrafficRule", "VC68", "24"),
    ("CAV", "operates", "Vehicle", "CAVDEF", ""), ("Taxi", "carries", "Passenger", "OEWN", ""), ("Vehicle", "hasPart", "Door", "VSS", "Cabin.Door"),
    ("Vehicle", "hasPart", "Battery", "VSS", "TractionBattery"), ("Battery", "hasPart", "Failure", "CAVSCH", "FailureIDs BatteryLow"),
    ("Failure", "respondsWith", "DDTFallback", "J3016", ""), ("DDTFallback", "achieves", "MinimalRiskCondition", "J3016", ""),
    ("ADS", "hasAutomationLevel", "DrivingAutomationLevel", "J3016", ""), ("ADS", "withinODD", "ODD", "J3016", ""),
    ("Weather", "withinODD", "ODD", "ISO34503", ""), ("Illumination", "withinODD", "ODD", "ISO34503", ""),
    ("RoadSegment", "hasCondition", "RoadSurfaceCondition", "CAVSCH", ""), ("Ice", "hasCondition", "Grip", "CAVSCH", "IcePresence"),
    ("Rain", "hasCondition", "Grip", "CAVSCH", "WetnessLevel"), ("Fog", "hasCondition", "Visibility", "CAVSCH", "Fog density / visibility"),
    ("Visibility", "requiresBehaviour", "VehicleLight", "VC68", "32"), ("Illumination", "requiresBehaviour", "VehicleLight", "VC68", "32"),
    ("PriorityVehicle", "requiresBehaviour", "GiveWay", "VC68", "34 (1)"), ("Speed", "governedBy", "SpeedLimit", "VC68", "13 (5)"),
    ("AuthorizedOfficial", "governedBy", "TrafficRule", "VC68", "6"), ("Driver", "hasPart", "ADS", "VC68", "34 bis")]:
    S(s, p, o, src, loc)

# WordNet members NOT taken as synonyms (MPAI choice): in a taxi they mean something else or name too much (each would make DKR take the item
# as named by a request that does not mean it - "park" is also a place of a map, "route" is the CAV-TEC Route, "source" and "goal" are not places).
WN_EXCLUDE = {"Road": ["route"], "Intersection": ["fork", "crossing", "carrefour"], "Motorway": ["pike"], "ParkingPlace": ["park"], "Car": ["machine"],
              "Taxi": ["hack"], "Origin": ["root", "rootage", "source", "beginning"], "Destination": ["finish", "goal"], "Fare": ["transportation"],
              "Pedestrian": ["footer"], "Cyclist": ["wheeler"], "Weather": ["conditions"], "Debris": ["dust", "junk"],
              "AnimalOnRoad": ["brute", "beast", "animate being", "fauna"], "Flooding": ["alluvion"], "Battery": ["battery"]}
