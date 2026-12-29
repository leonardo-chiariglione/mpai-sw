using System.Text.Json.Nodes;

namespace Mpai.Mmm.Client;

// THE GEOMETRY SERVICE (2026-12-12, the user: "the CAV should check with the MMM Geometry Service to know where the Proving Ground is"). The places of the M-Environment - the Apartment,
// the Stadium, the Taxi Rank, the Proving Ground - are not a list the CAV keeps: the Geometry Service knows them (it is the one more qualifier entry of the Offline Map; PERSONAL-CAV.md),
// and a Process asks it with a Message (MM-Send) as it asks the Taxi Service for a taxi:
//   "places"        - the answer is a JSON array of every place;
//   "map"           - the geometry of the world: the streets, their lights, the Proving Ground, the buildings with their rooms and doors. A CAV takes it from here and from nowhere else (RULES.md W46);
//   "where <words>" - the answer is the place the words name (the longest name or alias in them), or "unknown".
// A place: Name (what the map calls it), Aliases (other names for it: "Proving Ground" for the Entrance Plaza where the road from the city enters), BasicLocationObject (the name of its
// Basic Location Object), LocationObject (the identifier of the M-Location it is, or null: the Stadium is only a space for now), X and Y (in the world's frame, metres) - the point of
// the roads where it is reached, the way point a Route ends in.
public static class Geometry
{
    public const string Service = "GeometryService";

    public sealed record Place(string Name, string[] Aliases, string BasicLocationObject, string? LocationObject, double X, double Y)
    {
        public JsonObject ToJson() => new()
        {
            ["Name"] = Name, ["Aliases"] = new JsonArray(Aliases.Select(a => (JsonNode)a).ToArray()),
            ["BasicLocationObject"] = BasicLocationObject, ["LocationObject"] = LocationObject, ["X"] = X, ["Y"] = Y
        };
        public static Place? From(JsonNode? n) => n is JsonObject o && (string?)o["Name"] is { } name
            ? new Place(name, (o["Aliases"] as JsonArray)?.Select(a => (string?)a).OfType<string>().ToArray() ?? [], (string?)o["BasicLocationObject"] ?? name,
                        (string?)o["LocationObject"], (double?)o["X"] ?? 0, (double?)o["Y"] ?? 0) : null;
    }

    // The places on the Proving Ground's own frame (metres from its origin): what its Town names.
    private static readonly (string Name, double X, double Y)[] GroundPlaces =
    [
        ("Roundabout", 23, 0), ("Park", -110, 80), ("North-West Corner", -250, 160), ("South-East Corner", -40, -160)
    ];
    private const double EntranceX = -275, EntranceY = 0;

    // Every place of the world, in the world's frame, from what world.json records of it.
    public static IReadOnlyList<Place> Places(JsonObject world)
    {
        var places = new List<Place>();
        if (ProvingGround.Environment(world) is { } env)
        {
            var (ex, ey) = ((double)env["x"]!, (double)env["y"]!);
            var ground = (string?)env["name"] ?? "CAV Proving Ground";
            // the road from the city comes in at the Entrance Plaza: that is where the Proving Ground is reached
            places.Add(new Place("Entrance Plaza", ["Proving Ground", "the Proving Ground", ground], ground, ProvingGround.ID, EntranceX + ex, EntranceY + ey));
            foreach (var (name, x, y) in GroundPlaces) places.Add(new Place(name, [], name, ProvingGround.ID, x + ex, y + ey));
        }
        if (world["city"]?["roads"]?.AsArray().OfType<JsonObject>().FirstOrDefault(r => (string?)r["id"] == "Rank-Street") is { } rank)
            places.Add(new Place("Taxi Rank", ["the taxi rank", "taxi stand"], "Taxi Rank", null, (double)rank["centreline"]![0]![0]!, (double)rank["centreline"]![0]![1]!));
        foreach (var p in (world["city"]?["places"] as JsonArray ?? []).OfType<JsonObject>())
        {
            var name = (string)p["name"]!;
            places.Add(new Place(name, [], name, (string?)p["id"] is { } id && (world["buildings"] as JsonArray)?.OfType<JsonObject>().Any(b => (string?)b["id"] == id) == true ? id : null,
                                 (double)p["x"]!, (double)p["y"]!));
        }
        return places;
    }

    // The geometry of the world, without what stands in the rooms.
    public static JsonObject Map(JsonObject world)
    {
        static JsonObject Only(JsonObject of, params string[] keys) => new(keys.Where(k => of[k] is not null).Select(k => KeyValuePair.Create(k, of[k]?.DeepClone())));
        var buildings = (world["buildings"] as JsonArray ?? []).OfType<JsonObject>().Select(b =>
        {
            var made = Only(b, "id", "name", "home", "public", "x", "y", "footprint", "doors");
            made["rooms"] = new JsonArray((b["rooms"] as JsonArray ?? []).OfType<JsonObject>().Select(r => (JsonNode)Only(r, "id", "name", "public", "kind", "x", "y", "footprint", "door", "seats")).ToArray());
            return (JsonNode)made;
        }).ToArray();
        var map = Only(world, "square", "city", "environments");
        map["buildings"] = new JsonArray(buildings);
        return map;
    }

    // The place the words name: the longest name or alias in them.
    public static Place? Named(IEnumerable<Place> places, string words) =>
        places.SelectMany(p => p.Aliases.Prepend(p.Name).Select(n => (Place: p, Term: n)))
              .Where(t => words.Contains(t.Term, StringComparison.OrdinalIgnoreCase)).OrderByDescending(t => t.Term.Length).Select(t => t.Place).FirstOrDefault();
}

public sealed class GeometryService(HttpClient http, MInstance m, JsonObject world)
{
    private readonly MmmClient svc = new(http, Geometry.Service, m.TokenOf(Geometry.Service));
    private readonly HashSet<string> seen = [];
    private readonly IReadOnlyList<Geometry.Place> places = Geometry.Places(world);
    private long sent;
    private readonly long run = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();      // this run's Messages are named apart from those of an earlier run

    public static void Setup(MInstance m) => m.AddService(Geometry.Service);

    public async Task PumpAsync()
    {
        foreach (var (id, from) in m.InboxWithSenders(Geometry.Service))
        {
            if (!seen.Add(id)) continue;
            var text = Taxis.TextOf(m.Get(id)?.Body).Trim();
            if (text.Equals("places", StringComparison.OrdinalIgnoreCase))
                await Reply(from, new JsonArray(places.Select(p => (JsonNode)p.ToJson()).ToArray()).ToJsonString());
            else if (text.Equals("map", StringComparison.OrdinalIgnoreCase))
                await Reply(from, Geometry.Map(world).ToJsonString());
            else if (text.StartsWith("where ", StringComparison.OrdinalIgnoreCase))
                await Reply(from, Geometry.Named(places, text[6..]) is { } p ? p.ToJson().ToJsonString() : "unknown");
        }
    }

    private Task Reply(string to, string text) =>
        svc.PerformAsync("MM-Send", Uc2.C($"Msg-GeometryService-{run}-{++sent}-{to}", to: to, with: [Taxis.Message($"Msg-GeometryService-{run}-{sent}", text)]));
}
