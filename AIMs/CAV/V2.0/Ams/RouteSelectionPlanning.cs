using System.Text.Json.Nodes;

using AIF.Controller;

using Mpai.Cav.Ess;
using Mpai.Cav.Map;

namespace Mpai.Cav.Ams;

// ROUTE SELECTION PLANNING, STAGE 1 (CAV-RSP; M3233 3.4). The Destination is the last
// way point of the Route an AMS-HCI Message requests. From the segment the CAV is on
// - the Full Environment Descriptors place it - the Route of least time: that
// segment, then A* on the map from its end. Given to Path Selection Planning as the
// Route Response of an Interaction, and as a Route. A new Route on a Route Request,
// or when the CAV is found on a segment the Route does not have.
//
// IN DIALOGUE WITH HCI (M3243 3.1). A Destination requested is answered with the
// Routes to it - the one of least time and, where the map has one, the best that
// leaves out a segment of it - in an AMS-HCI Message, each segment with the time the
// CAV is expected at its end; none where the Destination cannot be reached. The CAV
// does not move until HCI selects one with the Route Command Execute (without a
// SelectedRouteID: the first); where there is one Route only, it sets off (W20). Requested and executed in one message: the first,
// at once. Suspend and Stop halt the CAV at the end of the segment it is on (at the
// next one's, where it is too near to stop), Resume drives on; a new Destination is
// proposed again, the Route being driven kept until another is executed. Each
// command HCI gives is answered with the Route's state, and Arrived is told when the
// CAV stands at the end of its Route.
//
// THE PASSENGER'S REQUEST AS DOMAIN KNOWLEDGE (M3328 3.7, 2026-11-28). What the passenger said reaches the AMS also as the items of the CAV's Domain Knowledge it named
// (Relevance 1): an action of CAV-TEC (Reference HCIMessage.RequestedRoutes, HCIMessage.SelectedRouteID, HCIMessage.RouteCommand:<command>) and what it is about - a
// place (a Way Point of the map) or a Route proposed (its Route ID). No schema of a request: only identifiers the AMS itself gave, turned here into what an AMS-HCI
// Message would ask. What the AMS does is Domain Knowledge too: with the places, the Routes it proposed and the state of the Route driven, given again at each change.
//
// PGM-RSP-V1.0 (2026-12-28) is this AIM with another message ("the only change is inside the message"): an AMS-HCI Message of PGM (PGM-AHM) carries Process Actions whose
// text says what the passenger wants - a place, a kind of route, a command; each is acknowledged, and the Routes proposed and the state of the Route driven go back as the
// text of an MM-Send. What the map does not name is asked of the Domain Access of Human-CAV Interaction.
public sealed partial class RouteSelectionPlanning(string instanceId, bool pgm = false) : IAimProcessor, IAimRunner
{
    private const double ArrivedWithin = 15, Standing = 0.2, TooNear = 50;
    private RoadMap? map;
    private string? destination;
    private bool propose, executeFirst, chooseAtProposal;
    private string? preferred, note;                           // the criterion asked for with the place; what the passenger is told that the map cannot judge
    private Dictionary<string, List<string>> criteriaOf = [];   // Route ID -> the criteria it is the best Route for
    private string? selected;
    private List<(string Id, IReadOnlyList<RoadSegment> Segments)> candidates = [];
    private IReadOnlyList<RoadSegment>? route;                 // the Route driven
    private string? routeId, status;
    private long count, messages;

    public string InstanceId { get; } = instanceId;

    // THE DOMAIN KNOWLEDGE OF THE CAV (MMC-DKN, 2026-11-27): what the dialogue of the passenger is told of the CAV's domain - the places of its Offline Map, each with the
    // Way Point it is (its Reference), and what the passenger may ask. Given when the Offline Map comes; Domain Knowledge Retrieval in HCI finds in it what fits what was said.
    public const string KnowledgeType = "MMC-DKN-V2.5";
    public const string AgreeItem = "Agree", CriterionReference = "HCIMessage.RouteCriterion:";
    public static JsonObject Knowledge(RoadMap map)
    {
        var items = new JsonArray();
        foreach (var w in map.WayPoints.Where(w => w.Name is { Length: > 0 }))
            items.Add(new JsonObject
            {
                ["ItemID"] = w.Id, ["Name"] = w.Name, ["Synonyms"] = new JsonArray((w.Aliases ?? []).Select(a => (JsonNode)a).ToArray()), ["Reference"] = w.Id, ["Source"] = "OSD-BOO-V1.5",
                ["Text"] = $"{w.Name} is a place on the map of the car: the car can take the passenger there."
            });
        items.Add(new JsonObject { ["ItemID"] = "Places", ["Text"] = $"The places the car can take the passenger to: {string.Join(", ", map.WayPoints.Where(w => w.Name is { Length: > 0 }).Select(w => w.Name))}." });
        // WHAT A ROUTE MAY BE CHOSEN BY (2026-12-18): the criteria the map has the data to judge, and those it has not; the words that name a criterion are the ontology's (HCIMessage.RouteCriterion:<Name>)
        var judged = RouteCriteria.All.Where(c => RouteCriteria.Knows(map, c)).ToList(); var notJudged = RouteCriteria.All.Where(c => !RouteCriteria.Knows(map, c)).ToList();
        items.Add(new JsonObject
        {
            ["ItemID"] = "Routes",
            ["Text"] = "Asked for a place, the car proposes the Routes to it with the time each takes and the passenger chooses; the car drives the chosen Route at once, with no further question. A kind of Route named with the place (the quickest, the shortest, ...) is the choice. Only the Routes that differ are proposed: where one Route is the best by every criterion, it is the only one. A Route can be asked for as: " + string.Join(", ", judged.Select(RouteCriteria.Said))
                + (notJudged.Count > 0 ? ". The map has no data to tell which Route is: " + string.Join(", ", notJudged.Select(RouteCriteria.Said)) : "") + "."
        });
        items.Add(new JsonObject { ["ItemID"] = "Commands", ["Text"] = "On the way the passenger may ask the car to stop, to wait (suspend) and to go on (resume), or to go to another place." });
        // A PLAIN YES (N-70, night 2026-12-05): after the Routes were proposed the passenger agrees with "Yes." or "Yes, go." - words no item of the Domain Type knowledge named, so
        // the CAV never set off (CaoTests.Step5TheOtherCases, "changed while driving"). Always in the knowledge (so never news); acted on only while Routes proposed are not driven.
        items.Add(new JsonObject
        {
            ["ItemID"] = AgreeItem, ["Name"] = "yes", ["Synonyms"] = new JsonArray("yeah", "yes please", "ok", "okay", "sure", "agreed", "all right"),
            ["Reference"] = "HCIMessage.RouteCommand:Execute", ["Source"] = AmsTypes.Hci,
            ["Text"] = "When the car has proposed Routes, the passenger agrees by saying yes: the car then drives the first Route, or the one the passenger chose."
        });
        return new JsonObject
        {
            ["Header"] = KnowledgeType, ["DomainKnowledgeID"] = $"DKN-{map.Id}",
            ["Domain"] = "A connected autonomous vehicle (a car with no driver) that drives its passenger to the places of its map.",
            ["Items"] = items
        };
    }
    // TO TAKE A ROUTE IS TO CHOOSE IT (2026-12-28: "take the first route" was answered "I will drive the first route" and the car stood still): the words that choose, said with a
    // Route's number, are a selection - with the Route named (its own item) the car drives it at once. The number alone is not here: "how long is the first route" is a question.
    private static JsonObject ChoiceItem(int routes)
    {
        string[] ordinals = ["first", "second", "third", "fourth", "fifth", "sixth", "seventh", "eighth"];
        var said = ordinals.Take(routes).Concat(routes > 1 ? ["other"] : []).SelectMany(o => new[] { "take", "choose", "drive", "use", "go with", "go by", "I want" }.Select(verb => $"{verb} the {o}").Append($"the {o} route please"));
        return new JsonObject
        {
            ["ItemID"] = "ChooseRoute", ["Name"] = "choose this route", ["Synonyms"] = new JsonArray(said.Select(x => (JsonNode)x).ToArray()),
            ["Reference"] = "HCIMessage.SelectedRouteID", ["Source"] = AmsTypes.Hci,
            ["Text"] = routes > 1 ? "The passenger chooses one of the Routes proposed, and the car drives it at once." : "There is one Route only: the car drives it, with nothing to choose."
        };
    }

    private string SaidOf(int index, IReadOnlyList<RoadSegment> route) => $"Route {index + 1}: {map!.TravelTime(route):0} seconds.";

    // The knowledge of now: that of the map, the Routes proposed, the state of the Route driven.
    private JsonObject Now()
    {
        var k = Knowledge(map!);
        var items = k["Items"]!.AsArray();
        string Named(string id) => map!.WayPoints.FirstOrDefault(w => w.Id == id)?.Name ?? id;
        for (var i = 0; i < candidates.Count; i++)
        {
            var (id, segments) = candidates[i];
            items.Add(RouteItem(id, i, Named(destination!), segments.Sum(s => map!.Length(s)), map!.TravelTime(segments), criteriaOf.GetValueOrDefault(id)));
        }
        // WHAT IS SAID OF THE ROUTES PROPOSED (2026-12-30: "It would be sufficient to say route 1 (not RTE0001) xx s and route 2 yy s"): an item the conversation says as it is; the distance and the
        // kind of each Route stay in its own item, for when the passenger asks
        for (var i = 0; i < candidates.Count; i++) items.Add(new JsonObject { ["ItemID"] = candidates[i].Item1 + "/said", ["Source"] = AmsTypes.Hci, ["Text"] = SaidOf(i, candidates[i].Item2) });
        if (candidates.Count > 0 && note is not null) items.Add(new JsonObject { ["ItemID"] = "RouteNote/said", ["Source"] = AmsTypes.Hci, ["Text"] = note });
        if (candidates.Count > 0) items.Add(ChoiceItem(candidates.Count));
        if (note is not null) items.Add(new JsonObject { ["ItemID"] = "RouteNote", ["Source"] = AmsTypes.Hci, ["Text"] = note });
        if (status is not null && destination is not null) items.Add(StateItem(status, Named(destination), routeId));
        items.Add(ActedOnItem());
        return k;
    }

    // WHAT THE CAR ACTS ON AND REPORTS ITSELF, NOW (2026-12-29: told "take the quicker route", the conversation talked of detours before the car's own words): the References of
    // the orders the AMS carries out as things stand - a place to be taken to and, while Routes proposed are not driven, the choice of one. The conversation says nothing of its
    // own to such an order. An order the AMS cannot carry out is not here (no Route proposed yet, a criterion the map cannot judge), so the passenger is still told.
    private JsonObject ActedOnItem()
    {
        var acted = new List<string>();
        if (status != "Executing")
        {
            acted.AddRange(map!.WayPoints.Where(w => w.Name is { Length: > 0 } && !(w.Id == destination && candidates.Count > 0)).Select(w => "HCIMessage.RequestedRoutes+" + w.Id));
            if (candidates.Count > 0)
            {
                acted.AddRange(["HCIMessage.SelectedRouteID", "HCIMessage.RouteCommand:Execute"]);
                acted.AddRange(RouteCriteria.All.Where(c => RouteCriteria.Knows(map!, c)).Select(c => CriterionReference + c));
            }
        }
        return new JsonObject { ["ItemID"] = "ActedOn", ["Reference"] = string.Join(' ', acted), ["Text"] = "" };
    }

    // A Route proposed, as an item of the Domain Knowledge: its Name and Synonyms are what the passenger says to choose it - and, 2026-11-28, to ask about it ("how long",
    // "how far"): without them a question about the Route found nothing in it.
    public static JsonObject RouteItem(string id, int index, string place, double metres, double seconds, IReadOnlyList<string>? criteria = null)
    {
        // its Name and Synonyms are the ordinal ("the first one"); what the passenger may ask a Route to be - the quickest, the shortest, ... - is named by the ontology, not here
        string[] ordinals = ["first", "second", "third", "fourth", "fifth", "sixth", "seventh", "eighth"];
        var ordinal = ordinals[Math.Min(index, ordinals.Length - 1)];
        var synonyms = new List<string> { $"the {ordinal} one" };
        if (index == 0) synonyms.AddRange(["how long", "how far", "how much time"]);
        if (index == 1) synonyms.AddRange(["the other one", "the other route", "the alternative", "the longer"]);
        var kind = criteria is { Count: > 0 } ? ", " + string.Join(" and ", criteria.Select(RouteCriteria.Said)) : "";
        return new JsonObject
        {
            ["ItemID"] = id, ["Name"] = $"the {ordinal} route", ["Synonyms"] = new JsonArray(synonyms.Select(x => (JsonNode)x).ToArray()),
            ["Reference"] = id, ["Source"] = AmsTypes.Hci,
            ["Text"] = $"Route {id}, proposed to the {place}{kind}: {metres:0} m, about {seconds:0} s."
        };
    }

    // The state of the Route driven, as an item of the Domain Knowledge: named by what the passenger says to ask about the trip (2026-11-28; before, it had no Name).
    public static JsonObject StateItem(string status, string place, string? routeId) => new()
    {
        ["ItemID"] = "RouteNow", ["Name"] = "the trip",
        ["Synonyms"] = new JsonArray("where are we", "where am I", "are we there", "have we arrived", "how far is it", "how long now", "are we moving"),
        ["Source"] = AmsTypes.Hci,
        ["Text"] = status switch
        {
            "Executing" => $"Where we are: we are on our way to the {place} (Route {routeId}).",
            "Suspended" => $"The car has halted on the way to the {place}; it goes on when the passenger says so.",
            "Stopped"   => $"The car has stopped; the trip to the {place} is abandoned.",
            "Arrived"   => $"The car has arrived at the {place}.",
            _ => $"Route {routeId}: {status}."
        }
    };

    private async Task Give(IAimPorts ports, JsonObject knowledge)
    {
        if (pgm) return;                                                              // PGM-RSP gives no Domain Knowledge
        try { await ports.WriteAsync(KnowledgeType, 1, knowledge.ToJsonString()); } catch (Exception) { }      // an L3 without the Port: nothing to give
    }

    public Task<Message> ProcessAsync(Message message) => throw new NotSupportedException("CAV-RSP runs continuously.");

    public async Task RunAsync(IAimPorts ports, AimContext context)
    {
        var replan = false;
        string? command = null;
        (string, int)[] reads = pgm
            ? [(AmsTypes.Map, 1), (PgmMessageType, 1), (DomainType, 1), (AmsTypes.Interaction, 1), (AmsTypes.Fed, 1), (AmsTypes.Data, 1)]
            : [(AmsTypes.Map, 1), (AmsTypes.Hci, 1), (KnowledgeType, 1), (AmsTypes.Interaction, 1), (AmsTypes.Fed, 1), (AmsTypes.Data, 1)];
        while (await ports.SelectAsync(-1, reads) is { } port)
        {
            if (await ports.ReadAsync(port.DataType, 1, 0) is not { } m) continue;
            var json = JsonNode.Parse(m.Json)!;
            // PGM-RSP: what the text of the Process Actions asks is put in the form the passenger's request has below, and handled by the same rules
            var type = port.DataType;
            if (type == PgmMessageType || type == DomainType)
            {
                var asked = type == PgmMessageType ? await FromMessage(ports, json.AsObject()) : await FromDomain(ports, json.AsObject());
                if (asked is null) continue;
                (json, type) = (asked, KnowledgeType);
            }
            switch (type)
            {
                case AmsTypes.Data:
                    // the black box, as AMS Memory keeps it: the AMS-MAS Message last sent, which this AIM's own records carry
                    if (json["AMSMASMessage"] is { } mas) lastMas = mas.DeepClone();
                    continue;
                case AmsTypes.Map:
                    map = RoadMap.FromOfflineMapObject(json);
                    await Give(ports, Now());
                    continue;
                case KnowledgeType:
                    // The items the passenger named, and the identifiers this AMS gave them.
                    var namedItems = (json["Items"] as JsonArray ?? []).OfType<JsonObject>().Where(i => (double?)i["Relevance"] >= 1).ToList();
                    // A plain yes (the item Agree alone) is agreement only while Routes proposed are not driven; otherwise it says nothing to the AMS (N-70, 2026-12-05).
                    var pending = candidates.Count > 0 && !candidates.Any(x => x.Id == routeId);
                    if (!pending) namedItems.RemoveAll(i => (string?)i["ItemID"] == AgreeItem);
                    var named = namedItems.Select(i => (string?)i["Reference"]).OfType<string>().ToList();
                    var place = map is null ? null : named.FirstOrDefault(r => map.WayPoints.Any(w => w.Id == r));
                    var chosenRoute = named.FirstOrDefault(r => candidates.Any(x => x.Id == r));
                    // A PLACE NAMED ALONE while the CAV is not driving (N-70, 2026-12-05): "The North Station." said to answer which station - before, no Route was proposed because no
                    // words of a request were said with it. A place already proposed is not proposed again.
                    var alone = place is not null && status != "Executing" && !named.Any(r => r.StartsWith("HCIMessage.", StringComparison.Ordinal))
                                && (place != destination || candidates.Count == 0);
                    // WHAT THE ROUTE IS TO BE CHOSEN BY, named by the ontology (HCIMessage.RouteCriterion:<Name>): with the place of the Routes already proposed it chooses the Route that is best by it, and
                    // that Route is driven, nothing is proposed again; with a new place the Routes are proposed and that one is driven at once; alone, it selects the Route. A criterion the map cannot
                    // judge is not guessed: the passenger is told so (note), and the Routes proposed stand.
                    var criterion = named.FirstOrDefault(r => r.StartsWith(CriterionReference, StringComparison.Ordinal))?[CriterionReference.Length..];
                    var judges = criterion is not null && RouteCriteria.Knows(map!, criterion);
                    var repeats = place is not null && place == destination && candidates.Count > 0 && status != "Executing" && (criterion is not null || chosenRoute is not null);
                    if (repeats)
                    {
                        var pick = judges ? ForCriterion(criterion!) : null;
                        selected = chosenRoute ?? pick ?? (criterion is null ? candidates[0].Id : null);
                        if (selected is not null) command = "Execute";
                        else { note = Unjudged(criterion!); await Give(ports, Now()); }
                    }
                    else if ((named.Contains("HCIMessage.RequestedRoutes") || alone || criterion is not null && place is not null) && place is not null)
                    {
                        destination = place; propose = true; candidates = [];
                        executeFirst = false; (preferred, chooseAtProposal) = (criterion, criterion is not null);
                        selected = null;                         // a Route chosen among the earlier proposals is not one of the new ones
                    }
                    else if (criterion is not null && place is null && candidates.Count > 0 && status != "Executing")
                    {
                        if (judges && ForCriterion(criterion) is { } by) { selected = by; note = null; command = "Execute"; }      // the choice is made: nothing more is asked (2026-12-27)
                        else { note = Unjudged(criterion); await Give(ports, Now()); }
                    }
                    if (named.Contains("HCIMessage.SelectedRouteID") && chosenRoute is not null) { selected = chosenRoute; if (!propose && candidates.Count > 0) command = "Execute"; }
                    if (named.FirstOrDefault(r => r.StartsWith("HCIMessage.RouteCommand:", StringComparison.Ordinal)) is { } said)
                    {
                        command = said["HCIMessage.RouteCommand:".Length..];
                        if (command == "Execute")
                        {
                            selected = chosenRoute ?? selected;
                            if (selected is null && propose) { executeFirst = true; command = null; }
                        }
                    }
                    continue;
                case AmsTypes.Hci:
                    var hci = json["HCIMessage"];
                    if (hci?["RequestedRoutes"]?[0]?["Route"]?["RouteSegments"]?.AsArray().LastOrDefault()?["WayPoint2ID"]?.GetValue<string>() is { } to)
                    {
                        destination = to; propose = true; candidates = [];
                        executeFirst = false;
                        selected = null;
                    }
                    if (hci?["RouteCommand"]?.GetValue<string>() is { } c)
                    {
                        command = c;
                        if (c == "Execute")
                        {
                            selected = hci["SelectedRouteID"]?.GetValue<string>();
                            if (selected is null && propose) { executeFirst = true; command = null; }
                        }
                    }
                    continue;
                case AmsTypes.Interaction:
                    if (json["RouteRequest"] is not null) replan = true;
                    continue;
            }
            // Full Environment Descriptors: where the CAV is, and how fast.
            lastFed = json;                                                  // what a decision recorded in the black box was taken on
            if (map is null) continue;
            var segmentId = json["EgoPlacement"]?["SegmentID"]?.GetValue<string>();
            if (segmentId is null) continue;
            var here = map.Segments.First(s => s.Id == segmentId);
            var along = (double?)json["EgoPlacement"]?["Along"] ?? 0;
            var speed = json["EgoSpatialAttitude"] is { } ego ? AmsTypes.Ego(ego).Speed : 0;
            var ms = AmsTypes.Ms(json["FullEnvironmentDescriptorsTime"]);

            if (propose && destination is not null)
            {
                propose = false;
                // AT THE PLACE ASKED FOR ALREADY (2027-01-01: at the Stadium, asked for the Stadium, it proposed Routes that led out and back): there is nothing to drive
                if (speed < Standing && (here.To == destination && along >= map.Length(here) - ArrivedWithin || here.From == destination && along <= ArrivedWithin))
                {
                    (candidates, route, status, command, executeFirst, chooseAtProposal) = ([], null, null, null, false, false);
                    await State(ports, ms, "Arrived");
                    continue;
                }
                candidates = Candidates(here, destination);
                note = preferred is not null && !RouteCriteria.Knows(map!, preferred) ? Unjudged(preferred) : null;
                if (candidates.Count == 0) context.Report($"no Route from {here.To} to {destination}");
                await Tell(ports, ms, new JsonObject { ["RouteList"] = new JsonArray(candidates.Select(c => (JsonNode)RouteObject(c.Id, c.Segments, ms, true)).ToArray()) });
                await Give(ports, Now());
                // ONE ROUTE IS NO CHOICE (2026-12-27): where there is nothing to choose between, the car sets off
                if (candidates.Count == 1) { chooseAtProposal = false; executeFirst = true; }
                if (chooseAtProposal && candidates.Count > 0)
                {
                    chooseAtProposal = false;
                    if (preferred is not null && ForCriterion(preferred) is { } pick) { command = "Execute"; selected = pick; }
                }
                else if (executeFirst && candidates.Count > 0) { executeFirst = false; command = "Execute"; selected = candidates[0].Id; }
            }

            if (command is not null)
            {
                var c = command; command = null;
                switch (c)
                {
                    case "Execute":
                        var chosen = candidates.FirstOrDefault(x => x.Id == (selected ?? candidates.FirstOrDefault().Id));
                        if (chosen.Segments is null) { context.Report($"Execute: no Route {selected} proposed"); break; }
                        // the Route being driven is not ordered again (2026-12-28: "Yes, let's go" after it had set off): its state is told, no more
                        if (status != "Executing" || routeId != chosen.Id)
                        {
                            (route, routeId) = (From(chosen.Segments, here), chosen.Id);
                            await Drive(ports, ms);
                        }
                        await State(ports, ms, "Executing");
                        break;
                    case "Resume" when route is not null && status == "Suspended":
                        route = From(route, here);
                        await Drive(ports, ms);
                        await State(ports, ms, "Executing");
                        break;
                    case "Suspend" or "Stop" when route is not null && status == "Executing":
                        await Halt(ports, here, along, ms);
                        await State(ports, ms, c == "Stop" ? "Stopped" : "Suspended");
                        break;
                }
                continue;
            }
            if (route is null || status != "Executing") continue;

            // Arrived: standing at the end of the Route - at the end of its last segment or, where the CAV is placed at the Destination's way point itself, at the start of
            // a segment that leaves it (N-62, 2026-12-03: placed so at the very end, the CAV was taken to be off its Route, a new Route was made at every step, and
            // Arrived was never told).
            var atEnd = here == route[^1] && here.To == destination && along >= map.Length(here) - ArrivedWithin;
            var atWayPoint = here.From == destination && along <= ArrivedWithin;
            if ((atEnd || atWayPoint) && speed < Standing)
            {
                await State(ports, ms, "Arrived");
                continue;
            }
            // Just past the Destination, still stopping: not off the Route - a new Route from there would take the CAV on and away (N-62).
            if (atWayPoint) { replan = false; continue; }
            if (!replan && route.Any(s => s.Id == segmentId)) continue;
            var again = map.RouteFrom(here, destination!);      // never straight back along the segment it is on, which no car can drive (2027-01-01)
            if (again is null) { context.Report($"no Route from {here.To} to {destination}"); continue; }
            (route, routeId) = (again, $"RTE{++count:D4}");
            replan = false;
            await Drive(ports, ms);
            await State(ports, ms, "Executing");
        }
    }

    // The Route proposed that is the best by the criterion, if there is one.
    private string? ForCriterion(string criterion) => candidates.Select(c => c.Id).FirstOrDefault(id => criteriaOf.TryGetValue(id, out var by) && by.Contains(criterion));

    private static string Unjudged(string criterion) => $"The map has no data on {RouteCriteria.Noun(criterion)}, so the car cannot tell which Route is {RouteCriteria.Said(criterion)}; the Routes proposed stand.";

    // The Routes to the Destination: the one of least time, and the best of those that
    // leave out one of its segments beyond the one the CAV is on.
    private List<(string, IReadOnlyList<RoadSegment>)> Candidates(RoadSegment here, string to)
    {
        criteriaOf = [];
        if (map!.WayPoints.All(w => w.Id != to)) return [];                  // a place the map does not have
        if (here.To != to && map.FastestRoute(here.To, to) is null) return [];
        // THE ROUTES BY CRITERION (2026-12-18): the best Route by each criterion the map can judge - the quickest (with its traffic lights), the shortest, the one with fewest lights, fewest turns, past
        // most buildings - the same Route counted once: where one Route is the best by every criterion it is the only one proposed, none is made up to give a choice
        var pool = new List<IReadOnlyList<RoadSegment>>();
        foreach (var criterion in RouteCriteria.All)
            if (RouteCriteria.Best(map, here.To, to, criterion, here) is { } best && !pool.Any(p => p.SequenceEqual(best))) pool.Add(best);
        var list = new List<(string, IReadOnlyList<RoadSegment>)>();
        // A Route that comes back to a junction it has passed is not proposed where there is one that does not (2027-01-01: 691 m round two blocks, the second Route to the Stadium)
        bool Returns(IReadOnlyList<RoadSegment> r) { var at = r.Select(s => s.To).Prepend(here.To).ToList(); return at.Distinct().Count() < at.Count; }
        if (pool.Any(p => !Returns(p))) pool.RemoveAll(Returns);
        foreach (var rest in pool) { var id = $"RTE{++count:D4}"; list.Add((id, [here, .. rest])); criteriaOf[id] = []; }
        // each Route is the best for the criteria whose best value it has
        foreach (var criterion in RouteCriteria.All.Where(c => RouteCriteria.Knows(map, c)))
        {
            var values = list.Select(l => (l.Item1, V: RouteCriteria.Measure(map, l.Item2.Skip(1).ToList(), criterion))).ToList();
            var target = RouteCriteria.MoreIsBetter(criterion) ? values.Max(v => v.V) : values.Min(v => v.V);
            foreach (var v in values.Where(v => Math.Abs(v.V - target) < 1e-6)) criteriaOf[v.Item1].Add(criterion);
        }
        return list;
    }

    // A Route from the segment the CAV is on: what is behind it left out.
    private static IReadOnlyList<RoadSegment> From(IReadOnlyList<RoadSegment> segments, RoadSegment here)
    {
        var i = segments.ToList().IndexOf(here);
        return i >= 0 ? segments.Skip(i).ToList() : segments;
    }

    // Halting: the Route cut at the end of the segment the CAV is on, or of the next
    // one where that end is too near to stop gently.
    private async Task Halt(IAimPorts ports, RoadSegment here, double along, long ms)
    {
        var rest = From(route!, here);
        var keep = along > map!.Length(here) - TooNear && rest.Count > 1 ? 2 : 1;
        route = rest.Take(keep).ToList();
        await Drive(ports, ms);
        route = rest;                                          // what Resume drives on
    }

    private async Task Drive(IAimPorts ports, long ms)
    {
        var r = RouteObject(routeId!, route!, ms, false);
        await ports.WriteAsync(AmsTypes.Interaction, 1, new JsonObject
        {
            ["Header"] = AmsTypes.Interaction, ["InteractionID"] = $"INT-R{++messages:D4}", ["InteractionTime"] = EssJson.SimpleTime($"INT-R{messages:D4}-T", ms),
            ["RouteResponse"] = r.DeepClone()
        }.ToJsonString());
        await ports.WriteAsync(AmsTypes.Route, 1, r.ToJsonString());
    }

    private async Task State(IAimPorts ports, long ms, string state)
    {
        var changed = status != state;
        status = state;
        await Tell(ports, ms, new JsonObject { ["RouteStatus"] = new JsonObject { ["RouteID"] = routeId, ["Status"] = state } });
        if (changed) await Give(ports, Now());
    }

    private async Task Tell(IAimPorts ports, long ms, JsonObject amsMessage)
    {
        if (pgm) { await TellPgm(ports, ms, amsMessage); await Record(ports, ms, amsMessage); return; }
        var id = $"AHM-A{++messages:D4}";
        await ports.WriteAsync(AmsTypes.Hci, 1, new JsonObject
        {
            ["Header"] = AmsTypes.Hci, ["AMSHCIMessageID"] = id, ["AMSHCIMessageTime"] = EssJson.SimpleTime(id + "-T", ms),
            ["AMSMessage"] = amsMessage
        }.ToJsonString());
        await Record(ports, ms, amsMessage);
    }

    // THE BLACK BOX (2026-11-28, the author: "AMS Data is the CAV's black box. It should store everything"): each decision this AIM tells - the Routes proposed, the state of the
    // Route driven - is recorded as AMS Data for AMS Memory, with the Full Environment Descriptors it was taken on and the AMS-MAS Message last sent, which every AMS Data carries.
    // Before the first AMS-MAS Message there is none to carry: nothing is recorded then (the author: "RSP records only from the first AMS-MAS Message onward"); the Route
    // decided is in AMS Memory all the same, from the Route Port.
    private JsonNode? lastMas, lastFed;
    private long records;
    private async Task Record(IAimPorts ports, long ms, JsonObject amsMessage)
    {
        if (lastMas is null) return;
        var id = $"AMD-RSP{++records:D6}";
        string what = amsMessage["RouteList"] is JsonArray list
            ? "Routes proposed: " + string.Join("; ", list.OfType<JsonObject>().Select(r => $"{r["RouteID"]} to {r["RouteSegments"]?.AsArray().LastOrDefault()?["WayPoint2ID"]}"))
            : amsMessage["RouteStatus"] is JsonObject st ? $"Route {st["RouteID"]}: {st["Status"]}" : amsMessage.ToJsonString();
        var data = new JsonObject
        {
            ["Header"] = AmsTypes.Data, ["AMSDataID"] = id, ["AMSDataTime"] = EssJson.SimpleTime(id + "-T", ms),
            ["AMSMASMessage"] = lastMas.DeepClone(), ["DescrMetadata"] = ("Route Selection Planning. " + what) is { Length: > 2048 } w ? w[..2048] : "Route Selection Planning. " + what
        };
        if (routeId is not null) data["RouteID"] = routeId;
        if (lastFed is not null) data["FED"] = lastFed.DeepClone();
        try { await ports.WriteAsync(AmsTypes.Data, 1, data.ToJsonString()); } catch (Exception) { }      // an L3 without the Port: nothing to record
    }

    // A Route; proposed, each segment with the time the CAV is expected at its end.
    private JsonObject RouteObject(string id, IReadOnlyList<RoadSegment> segments, long ms, bool expected)
    {
        var at = (double)ms;
        return new()
        {
            ["Header"] = AmsTypes.Route, ["RouteID"] = id, ["RouteTime"] = EssJson.SimpleTime($"{id}-T", ms),
            ["OfflineMapID"] = map!.Id,
            ["RouteSegments"] = new JsonArray(segments.Select(s =>
            {
                var o = new JsonObject { ["WayPoint1ID"] = s.From, ["WayPoint2ID"] = s.To };
                if (expected)
                {
                    at += map.Length(s) / s.SpeedLimit * 1000;
                    o["EstimatedArrDepSpaceTime"] = EssJson.SimpleTime($"{id}-{s.To}-T", (long)Math.Round(at));
                }
                return (JsonNode)o;
            }).ToArray())
        };
    }
}
