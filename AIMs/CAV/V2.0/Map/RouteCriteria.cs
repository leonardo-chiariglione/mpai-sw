namespace Mpai.Cav.Map;

// WHAT A ROUTE MAY BE CHOSEN BY (2026-12-18, the user: "take me to the Theatre by the quickest route" - and by the shortest, by the one with fewer traffic lights, with more green, with more
// buildings). A criterion is what a Route is measured by; the words that name it are in the ontology of the CAV (the Domain Type layer of its Domain Knowledge: Reference
// HCIMessage.RouteCriterion:<Name>), not here. Some need data of the map beyond lengths and limits: where the map does not have it, the CAV cannot judge, and says so.
public static class RouteCriteria
{
    public static readonly string[] All = ["Time", "Distance", "Lights", "Turns", "Buildings", "Green"];

    // The data of the map a criterion needs (null: the lengths and the limits are enough).
    public static string? Needs(string criterion) => criterion switch { "Lights" => "Lights", "Buildings" => "Buildings", "Green" => "Green", _ => null };

    public static bool Knows(RoadMap map, string criterion) => Needs(criterion) is not { } feature || map.Knows(feature);

    // What the data is of: for the car to say what it has none of.
    public static string Noun(string criterion) => criterion switch { "Lights" => "traffic lights", "Buildings" => "buildings", "Green" => "greenery", _ => criterion };

    // What the Route is, said of it: "the quickest", "the shortest", ...
    public static string Said(string criterion) => criterion switch
    {
        "Time" => "the quickest", "Distance" => "the shortest", "Lights" => "with the fewest traffic lights", "Turns" => "with the fewest turns",
        "Buildings" => "past the most buildings", "Green" => "through the most green", _ => criterion
    };

    // The other words that choose a proposed Route by a criterion (2026-12-29): "the quicker one" is as much a choice as "the quickest".
    public static string[] AlsoSaid(string criterion) => criterion switch
    {
        "Time" => ["quicker", "quickest", "faster", "fastest"], "Distance" => ["shorter", "shortest"],
        "Lights" => ["fewer lights", "fewest lights", "fewer traffic lights", "fewest traffic lights"], "Turns" => ["fewer turns", "fewest turns"],
        "Buildings" => ["more buildings", "most buildings"], "Green" => ["more green", "most green"], _ => []
    };

    // What the criterion measures about a Route, and whether more of it is better (Buildings, Green) or less (the rest).
    public static double Measure(RoadMap map, IReadOnlyList<RoadSegment> route, string criterion) => criterion switch
    {
        "Time" => map.TravelTime(route),
        "Distance" => route.Sum(map.Length),
        "Lights" => route.Sum(s => RoadMap.Feature(s, "Lights")),
        "Turns" => Turns(map, route),
        "Buildings" => Density(map, route, "Buildings"),
        "Green" => Density(map, route, "Green"),
        _ => throw new ArgumentException($"no criterion {criterion}")
    };
    public static bool MoreIsBetter(string criterion) => criterion is "Buildings" or "Green";

    // How much of the thing the Route passes for each 100 m travelled (so that a longer Route is not better for being longer).
    private static double Density(RoadMap map, IReadOnlyList<RoadSegment> route, string feature)
    {
        var metres = route.Sum(map.Length);
        return metres <= 0 ? 0 : route.Sum(s => RoadMap.Feature(s, feature)) / metres * 100;
    }

    // The turns of a Route: where it changes direction by more than 30 degrees from one segment to the next.
    private static int Turns(RoadMap map, IReadOnlyList<RoadSegment> route)
    {
        var n = 0;
        for (var i = 1; i < route.Count; i++) if (TurnOf(map, route[i - 1], route[i]) > Math.PI / 6) n++;
        return n;
    }

    private static double TurnOf(RoadMap map, RoadSegment a, RoadSegment b)
    {
        double Heading(RoadSegment s) { var (p, q) = (map.Point(s.From), map.Point(s.To)); return Math.Atan2(q.North - p.North, q.East - p.East); }
        var d = Math.Abs(Heading(b) - Heading(a)) % (2 * Math.PI);
        return d > Math.PI ? 2 * Math.PI - d : d;
    }

    // THE ROUTE BEST BY A CRITERION from a way point to another: the least of a cost over the segments, found over the segments themselves (a turn is between two). Null where there is no Route
    // or the map lacks the data the criterion needs. After is the segment the CAV is on, which a turn may be made from.
    public static IReadOnlyList<RoadSegment>? Best(RoadMap map, string from, string to, string criterion, RoadSegment? after = null)
    {
        if (!Knows(map, criterion)) return null;
        double Cost(RoadSegment s, RoadSegment? before)
        {
            var length = map.Length(s);
            switch (criterion)
            {
                case "Time": return length / s.SpeedLimit + RoadMap.LightWait * RoadMap.Feature(s, "Lights");
                case "Distance": return length;
                case "Lights": return 1000 * RoadMap.Feature(s, "Lights") + length;
                case "Turns": return (before is not null && TurnOf(map, before, s) > Math.PI / 6 ? 1000 : 0) + length;
                default:
                    // the more of it a segment has for each 100 m, the less it costs: a Route past more of it is preferred to a shorter one without
                    var density = length <= 0 ? 0 : RoadMap.Feature(s, criterion) / length * 100;
                    return length / (1 + density);
            }
        }
        var cost = new Dictionary<RoadSegment, double>(); var via = new Dictionary<RoadSegment, RoadSegment?>();
        var open = new PriorityQueue<RoadSegment, double>(); var done = new HashSet<RoadSegment>();
        // nor straight back along the segment the CAV is on, unless its street ends there (2027-01-01)
        var outOf = map.Segments.Where(s => s.From == from).ToList();
        if (after is not null && outOf.Any(s => s.To != after.From)) outOf.RemoveAll(s => s.To == after.From);
        foreach (var s in outOf) { cost[s] = Cost(s, after); via[s] = null; open.Enqueue(s, cost[s]); }
        RoadSegment? last = null;
        while (open.TryDequeue(out var cur, out _))
        {
            if (!done.Add(cur)) continue;
            if (cur.To == to) { last = cur; break; }
            foreach (var next in map.Segments.Where(s => s.From == cur.To && s.To != cur.From))     // never straight back
            {
                var c = cost[cur] + Cost(next, cur);
                if (cost.TryGetValue(next, out var known) && known <= c) continue;
                cost[next] = c; via[next] = cur; open.Enqueue(next, c);
            }
        }
        if (last is null) return from == to ? [] : null;
        var route = new List<RoadSegment>();
        for (var s = last; s is not null; s = via[s]) route.Insert(0, s);
        return route;
    }
}
