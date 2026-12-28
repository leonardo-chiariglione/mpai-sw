using System.Text.Json.Nodes;

namespace Mpai.Mmm.Client;

// ACCESS TO SPATIAL INFORMATION (2026-12-25). Three keepers, each applying its access rule, and one that is asked:
//   MMM Geometry Service (Geometry.cs)  - the outside: the places of the M-Environment and where they are reached;
//   Building Management Service         - the inside of a building: its rooms, their seats and doors;
//   MMM Item PoV                        - the Point of View (OSD-OPV: Position and Orientation) of Items, in world coordinates; a carried Item is "on" what carries it; the last and the new place;
//   Domain Access                       - what an App asks: it finds which of the three holds the answer.
// A Process asks with a Message (MM-Send), as it asks the Geometry Service:
//   "where <ItemID or words>"  - where an Item, a room or a place is;
//   "rooms <building>"         - the rooms of a building the asker may know;
//   "pov <ItemID>"             - the Point of View of an Item (MMM Item PoV), to one that has the Right to know it (2026-12-27, RULES.md W1);
//   "state <ItemID>"           - its Item Properties (a door: OpenState), by the same rule;
//   "inside <x> <y>"           - the building and the room that place is in (Building Management), if the asker may know that room; "outside" when it is in none;
//   "closest <x> <y>"          - the closest thing there that does not move: a door, the taxi rank, a building (MMM Geometry; Building Management for the doors inside).
// A question is answered once: the answer names the question it answers, and both are dropped when they have been acted on.
// An Item is told to a Process whose person holds it (where it is and no more) or that may know it where it is; to any other it is "no such thing".
public static class Spatial
{
    public const string Items = "ItemPoVService", Buildings = "BuildingManagementService", Access = "DomainAccess", Theatre = "TheatreManagementService";

    // WHICH EVENT (2026-12-25, the user: "there are events on demand, the point is which event? Domain access should redirect this request to The Theatre Management Service that
    // knows the answer"). "events <building>" is asked of Domain Access, which passes it to whoever manages the events of that building; the answer comes back the same way.
    // The building a question about events is about, or null when the words are no such question: a question about a show or an event, not about the way there.
    public static string? EventsQuestion(string words)
    {
        var w = System.Text.RegularExpressions.Regex.Replace(words.Trim().ToLowerInvariant(), @"^(cav|taxi)\s*[,:]\s*", "");
        bool Is(string pattern) => System.Text.RegularExpressions.Regex.IsMatch(w, pattern);
        if (!Is(@"^(what|which|is there|are there|any|tell me)\b") || Is(@"\b(take|drive|bring|go|start|stop|route|way|far|long|where|seats?)\b")) return null;
        return Is(@"\b(shows?|events?|performances?|programme|program|playing|happening|theatre|theater)\b|\bwhat(['’]s| is) on\b") ? "Theatre" : null;
    }

    // Theatre Management Service: the events the Theatre offers, and whether one is running. There is no timetable: an event starts when it is asked for.
    public static string Events(bool running) => running
        ? "\"The Lamplighter\" is running at the Theatre now: Anna on the stage, with Bot and three guests in the Metaverse Square."
        : "The Theatre offers \"The Lamplighter\": Anna on the stage, with Bot and three guests in the Metaverse Square. It is not running: go in and say \"start the show\".";

    public const string Refused = "no such thing", Outside = "outside";
    private static double Number(JsonNode? n) => n is null ? 0 : (double)n;
    private static IEnumerable<JsonObject> BuildingsOf(JsonObject world) => (world["buildings"] as JsonArray ?? []).OfType<JsonObject>();
    private static bool Has(JsonNode? footprint, double cx, double cy, double x, double y) =>
        footprint is JsonArray { Count: 4 } f && x >= cx + (double)f[0]! && y >= cy + (double)f[1]! && x <= cx + (double)f[2]! && y <= cy + (double)f[3]!;
    public static bool Place(string words, out double x, out double y)
    {
        (x, y) = (0, 0);
        var two = words.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return two.Length == 2 && double.TryParse(two[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out x)
                               && double.TryParse(two[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out y);
    }

    // Who may be told where an Item is and how it stands: whoever holds it (each User of the same human), and whoever may know it where it is.
    private static bool MayKnow(MInstance m, string asker, string id) => m.HeldByPersonOf(asker, id) || m.Knows(asker, id);

    // MMM Item PoV: the Point of View of an Item - its Position and Orientation in the world; of one that is carried, what it is on. Null without the Right, or when it is nowhere.
    public static JsonObject? PoV(MInstance m, string asker, string id)
    {
        if (m.Get(id) is not { } item || item.DataType is "MMM-LOC" or "MMM-ULC" || item.Location is null || !MayKnow(m, asker, id)) return null;
        var things = m.Snapshot()["Things"]!.AsArray().OfType<JsonObject>().ToList();
        string? on = null, at = item.Location;
        for (var d = 0; at is not null && d < 8 && m.Get(at) is { } l && l.DataType != "MMM-LOC"; d++, at = l.Location) on ??= l.ID;
        if ((things.FirstOrDefault(t => (string?)t["ID"] == id) ?? things.FirstOrDefault(t => (string?)t["ID"] == on)) is not { } drawn) return null;
        // a passenger: the Vehicle Item names who it carries (Taxis.Passengers); one that has left without its CAV writing it is no longer where the Vehicle is
        on ??= (string?)things.FirstOrDefault(t => t["Properties"]?["Passengers"]?.ToString().Contains($"\"{id}\"", StringComparison.Ordinal) == true
                                                   && Math.Sqrt(Math.Pow(Number(t["X"]) - Number(drawn["X"]), 2) + Math.Pow(Number(t["Y"]) - Number(drawn["Y"]), 2)) <= 1.4)?["ID"];
        on ??= CarAround(things, drawn);
        return new JsonObject
        {
            ["Item"] = id, ["In"] = at, ["On"] = on, ["Moving"] = (bool?)drawn["Walking"] == true,
            ["PointOfView"] = new JsonObject
            {
                ["Header"] = "OSD-OPV-V1.5", ["MInstanceID"] = m.ID, ["PointOfViewID"] = $"PoV-{id}",
                ["CartPosition"] = new JsonArray(Number(drawn["X"]), Number(drawn["Y"]), Number(drawn["Z"])), ["Orientation"] = new JsonArray(Number(drawn["Yaw"]), 0.0, 0.0)
            }
        };
    }

    // MMM Item PoV: the Item Properties of an Item (a door: OpenState), by the same rule.
    public static JsonObject? State(MInstance m, string asker, string id) =>
        m.Get(id) is { } item && MayKnow(m, asker, id)
            ? new JsonObject { ["Item"] = id, ["Properties"] = new JsonObject(item.Properties.Select(p => KeyValuePair.Create(p.Key, p.Value?.DeepClone()))) } : null;

    // Building Management Service: the building and the room a place is in. Null: a room the asker may not know. An answer with no Building: it is in none.
    public static JsonObject? Inside(MInstance m, JsonObject world, string asker, double x, double y)
    {
        foreach (var b in BuildingsOf(world))
        {
            double bx = Number(b["x"]), by = Number(b["y"]);
            if (!Has(b["footprint"], bx, by, x, y)) continue;
            var room = (b["rooms"] as JsonArray ?? []).OfType<JsonObject>().FirstOrDefault(r => Has(r["footprint"], bx + Number(r["x"]), by + Number(r["y"]), x, y));
            if (!m.Knows(asker, (string)(room ?? b)["id"]!)) return null;
            return new JsonObject { ["Building"] = (string?)b["id"], ["Home"] = (bool?)b["home"] == true, ["Room"] = (string?)(room ?? b)["id"], ["Name"] = (string?)((room ?? b)["name"] ?? (room ?? b)["id"]) };
        }
        return new JsonObject { ["Building"] = null, ["Home"] = false, ["Room"] = null, ["Name"] = null };
    }

    // The closest thing that does not move. Outside: the doors onto the Square, the taxi rank and the buildings (to their walls), of MMM Geometry; a door within 3 m rather than the building it
    // belongs to. In a building: the doors of the room (Building Management). Null when there is none.
    public static JsonObject? Closest(MInstance m, JsonObject world, string asker, double x, double y)
    {
        if (Inside(m, world, asker, x, y) is not { } inside) return null;
        var room = (string?)inside["Room"];
        double Far(JsonNode d) => Math.Sqrt(Math.Pow(Number(d["x"]) - x, 2) + Math.Pow(Number(d["y"]) - y, 2));
        var square = (string?)world["square"]?["id"];
        var doors = BuildingsOf(world).SelectMany(b => (b["doors"] as JsonArray ?? []).Concat((b["rooms"] as JsonArray ?? []).Select(r => r?["door"]))).OfType<JsonObject>()
            .Where(d => room is null ? (string?)d["from"] == square : (string?)d["from"] == room || (string?)d["to"] == room)
            .Select(d => (Name: $"the door \"{(string?)d["name"] ?? (string?)d["id"]}\"", Far: Far(d))).OrderBy(d => d.Far).ToList();
        var all = doors.ToList();
        if (room is null && !(doors.Count > 0 && doors[0].Far <= 3))
        {
            if (world["city"]?["taxiRank"] is JsonObject rank) all.Add(("the taxi rank", Far(rank)));
            foreach (var b in BuildingsOf(world))
                if (b["footprint"] is JsonArray { Count: 4 } f)
                    all.Add(((string?)b["name"] ?? (string)b["id"]!, Math.Sqrt(Math.Pow(Math.Max(Math.Max(Number(b["x"]) + (double)f[0]! - x, x - Number(b["x"]) - (double)f[2]!), 0), 2)
                                                                           + Math.Pow(Math.Max(Math.Max(Number(b["y"]) + (double)f[1]! - y, y - Number(b["y"]) - (double)f[3]!), 0), 2))));
        }
        var near = all.OrderBy(a => a.Far).FirstOrDefault();
        return new JsonObject { ["Room"] = room, ["RoomName"] = inside["Name"]?.DeepClone(), ["Closest"] = near.Name, ["Distance"] = near.Name is null ? null : near.Far };
    }

    // WHERE, IN WORDS (2026-12-27, the user: "it should say the closest object", "mobile objects should be excluded"; no coordinates): the room, if in one, and the closest thing that does not move.
    // subject: "I am" or "You are"; car: the words for a car that is the person's own ("my CAV").
    public static string Words(JsonObject pov, JsonObject closest, string subject, string car)
    {
        var on = (string?)pov["On"];
        var where = on is null ? (string?)closest["RoomName"] is { } room ? $"in {room}" : ""
            : on.StartsWith("CAV-My", StringComparison.Ordinal) ? $"in {car}" : on.StartsWith("Taxi-", StringComparison.Ordinal) ? $"in {on.Replace('-', ' ')}" : $"on {on}";
        var near = (string?)closest["Closest"] is not { } name ? "" : Number(closest["Distance"]) < 1.5 ? $"next to {name}" : $"{Math.Round(Number(closest["Distance"]))} m from {name}";
        var both = string.Join(", ", new[] { where, near }.Where(w => w.Length > 0));
        return $"{subject} {(both.Length > 0 ? both : "in the open")}.";
    }

    // A PERSONA WITHIN A CAR'S BODY IS ON THAT CAR (2026-12-28: "MMM Item PoV must say that i am in the taxi"): the seats are within 0.9 m of the middle of the car, its doors are 1.5 m from it
    private static string? CarAround(List<JsonObject> things, JsonObject drawn) => (string?)drawn["Kind"] != "Persona" ? null : (string?)things.FirstOrDefault(t =>
        (string?)t["ID"] is { } car && System.Text.RegularExpressions.Regex.IsMatch(car, @"^(Taxi-\d+|CAV-.+-Vehicle)$")
        && Math.Sqrt(Math.Pow(Number(t["X"]) - Number(drawn["X"]), 2) + Math.Pow(Number(t["Y"]) - Number(drawn["Y"]), 2)) <= 1.0)?["ID"];

    // MMM Item PoV: where an Item is.
    public static JsonObject? Item(MInstance m, string asker, string id)
    {
        if (m.Get(id) is not { } item || item.DataType is "MMM-LOC" or "MMM-ULC") return null;
        if (!m.HeldByPersonOf(asker, id) && !m.Knows(asker, id)) return null;
        string? on = null, at = item.Location;
        for (var d = 0; at is not null && d < 8 && m.Get(at) is { } l && l.DataType != "MMM-LOC"; d++, at = l.Location) on ??= l.ID;
        var things = m.Snapshot()["Things"]!.AsArray().OfType<JsonObject>().ToList();
        var drawn = things.FirstOrDefault(t => (string?)t["ID"] == (on ?? id));
        if (on is null && drawn is not null && (on = CarAround(things, drawn)) is not null) drawn = things.FirstOrDefault(t => (string?)t["ID"] == on);
        var answer = new JsonObject { ["Item"] = id, ["In"] = at, ["On"] = on, ["Was"] = item.LastLocation };
        if (on is null && drawn is not null) { answer["X"] = drawn["X"]?.DeepClone(); answer["Y"] = drawn["Y"]?.DeepClone(); }   // carried: no position that goes stale
        return answer;
    }

    // Building Management Service: the rooms of a building, those the asker may know; their seats and doors with them.
    public static JsonArray Rooms(MInstance m, JsonObject world, string asker, string building)
    {
        var rooms = new JsonArray();
        var b = (world["buildings"] as JsonArray ?? []).OfType<JsonObject>().FirstOrDefault(x =>
            string.Equals((string?)x["id"], building, StringComparison.OrdinalIgnoreCase) || string.Equals((string?)x["name"], building, StringComparison.OrdinalIgnoreCase));
        foreach (var r in (b?["rooms"] as JsonArray ?? []).OfType<JsonObject>())
            if ((string?)r["id"] is { } id && m.Knows(asker, id))
                rooms.Add(new JsonObject
                {
                    ["Room"] = id, ["Name"] = r["name"]?.DeepClone(), ["Door"] = r["door"]?["id"]?.DeepClone(),
                    ["Seats"] = new JsonArray((r["seats"] as JsonArray ?? []).OfType<JsonObject>().Select(s => (JsonNode)(string)s["id"]!).ToArray())
                });
        return rooms;
    }

    // Domain Access: the answer to "where <what>", from whichever keeper holds it.
    public static JsonObject? Where(MInstance m, JsonObject world, IReadOnlyList<Geometry.Place> places, string asker, string what)
    {
        if (Item(m, asker, what) is { } item) { item["Keeper"] = Items; return item; }
        foreach (var b in (world["buildings"] as JsonArray ?? []).OfType<JsonObject>())
            foreach (var r in (b["rooms"] as JsonArray ?? []).OfType<JsonObject>())
                if ((string?)r["id"] is { } id && (string.Equals(id, what, StringComparison.OrdinalIgnoreCase) || string.Equals((string?)r["name"], what, StringComparison.OrdinalIgnoreCase)) && m.Knows(asker, id))
                    return new JsonObject { ["Room"] = id, ["Name"] = r["name"]?.DeepClone(), ["In"] = (string?)b["id"], ["X"] = (double)b["x"]! + (double)r["x"]!, ["Y"] = (double)b["y"]! + (double)r["y"]!, ["Keeper"] = Buildings };
        if (Geometry.Named(places, what) is { } p) { var answer = p.ToJson(); answer["Keeper"] = Geometry.Service; return answer; }
        return null;
    }
}

public sealed class SpatialServices(HttpClient http, MInstance m, JsonObject world, Func<bool>? showRunning = null)
{
    private readonly IReadOnlyList<Geometry.Place> places = Geometry.Places(world);
    private readonly HashSet<string> seen = [];
    private long sent, asked;
    private readonly Dictionary<string, (string Who, string Question)> waiting = [];      // a question Domain Access has passed on -> who asked it, and in which Message
    private readonly long run = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

    public static void Setup(MInstance m)
    {
        foreach (var service in new[] { Spatial.Items, Spatial.Buildings, Spatial.Access, Spatial.Theatre }) { m.AddService(service); m.Asked.Add(service); }      // asked all the time: that is not the record of what happened
    }

    public async Task PumpAsync()
    {
        foreach (var service in new[] { Spatial.Items, Spatial.Buildings, Spatial.Access, Spatial.Theatre })
            foreach (var (id, from) in m.InboxWithSenders(service))
            {
                if (!seen.Add(service + "|" + id)) continue;
                var text = Taxis.TextOf(m.Get(id)?.Body).Trim();
                var (verb, what) = text.IndexOf(' ') is var i && i > 0 ? (text[..i].ToLowerInvariant(), text[(i + 1)..].Trim()) : (text.ToLowerInvariant(), "");
                if (service == Spatial.Theatre)      // asked by Domain Access only: "events <n>"
                {
                    if (from == Spatial.Access && verb == "events") await SendAsync(service, from, $"answer {what} {Spatial.Events(showRunning?.Invoke() == true)}");
                    continue;
                }
                if (service == Spatial.Access && from == Spatial.Theatre && verb == "answer")
                {
                    if (what.IndexOf(' ') is var cut && cut > 0 && waiting.Remove(what[..cut], out var who)) await SendAsync(service, who.Who, what[(cut + 1)..], who.Question);
                    m.Acted(service, id);
                    continue;
                }
                if (service == Spatial.Access && verb == "events")
                {
                    if (!string.Equals(what, "Theatre", StringComparison.OrdinalIgnoreCase)) { await SendAsync(service, from, $"I know of no events at {what}.", id); continue; }
                    var number = (++asked).ToString();
                    waiting[number] = (from, id);
                    await SendAsync(service, Spatial.Theatre, $"events {number}");
                    continue;
                }
                JsonNode? answer =
                    verb == "where" && service == Spatial.Access ? Spatial.Where(m, world, places, from, what)
                    : verb == "where" && service == Spatial.Items ? Spatial.Item(m, from, what)
                    : verb == "rooms" && service != Spatial.Items ? Spatial.Rooms(m, world, from, what)
                    : verb == "pov" && service is Spatial.Access or Spatial.Items ? Spatial.PoV(m, from, what)
                    : verb == "state" && service is Spatial.Access or Spatial.Items ? Spatial.State(m, from, what)
                    : verb == "inside" && service != Spatial.Items && Spatial.Place(what, out var ix, out var iy) ? Spatial.Inside(m, world, from, ix, iy)
                    : verb == "closest" && service != Spatial.Items && Spatial.Place(what, out var cx, out var cy) ? Spatial.Closest(m, world, from, cx, cy)
                    : null;
                await SendAsync(service, from, answer?.ToJsonString() ?? Spatial.Refused, id);
                m.Acted(service, id);
                seen.Remove(service + "|" + id);
            }
    }

    private const string Answers = "-answers-";
    private Task SendAsync(string service, string to, string text, string? question = null)
    {
        var name = $"Msg-{service}-{run}-{++sent}-{to}{(question is null ? "" : Answers + question)}";
        return new MmmClient(http, service, m.TokenOf(service)).PerformAsync("MM-Send", Uc2.C(name, to: to, with: [Taxis.Message(name, text)]));
    }

    // A Process of this world asks Domain Access and waits for the answer (10 s): null when none comes.
    public static async Task<string?> AskAsync(HttpClient http, MInstance m, string asker, string question, int seconds = 10)
    {
        var name = $"Msg-{asker}-ask-{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}-{Interlocked.Increment(ref questions)}";
        if ((await new MmmClient(http, asker, m.TokenOf(asker)).PerformAsync("MM-Send", Uc2.C(name, to: Spatial.Access, with: [Taxis.Message(name, question)]))).Http != 200) return null;
        for (var i = 0; i < seconds * 10; i++)
        {
            await Task.Delay(100);
            foreach (var (id, from) in m.InboxWithSenders(asker))
                if (from == Spatial.Access && id.EndsWith(Answers + name, StringComparison.Ordinal))
                {
                    var answer = Taxis.TextOf(m.Get(id)?.Body);
                    m.Acted(asker, id);
                    return answer;
                }
        }
        return null;
    }
    private static long questions;

    // The same, for an answer that is data: null when it is refused, or when nobody answers.
    public static async Task<JsonObject?> AskForAsync(HttpClient http, MInstance m, string asker, string question) =>
        await AskAsync(http, m, asker, question) is { Length: > 0 } answer && answer[0] == '{' ? JsonNode.Parse(answer) as JsonObject : null;

    private static string Of(JsonObject pov) => string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{(double)pov["PointOfView"]!["CartPosition"]![0]!:0.###} {(double)pov["PointOfView"]!["CartPosition"]![1]!:0.###}");
    public static Task<JsonObject?> PoVAsync(HttpClient http, MInstance m, string asker, string item) => AskForAsync(http, m, asker, "pov " + item);
    public static Task<JsonObject?> InsideAsync(HttpClient http, MInstance m, string asker, JsonObject pov) => AskForAsync(http, m, asker, "inside " + Of(pov));

    // The answer to "where are you" (subject "I am") and "where am I" (subject "You are"), for any User: its Persona's Point of View, then the closest thing to it, both asked in the asker's own name.
    public static async Task<string> WhereAsync(HttpClient http, MInstance m, string asker, string persona, string subject, string car)
    {
        var said = await AskAsync(http, m, asker, "pov " + persona);
        if (said is null) return "Nobody answers about places now.";
        if (said.Length == 0 || said[0] != '{' || JsonNode.Parse(said) is not JsonObject pov) return $"I may not know where {(subject == "I am" ? "I am" : "you are")}, or {(subject == "I am" ? "I am" : "you are")} nowhere in the world.";
        return await AskForAsync(http, m, asker, "closest " + Of(pov)) is { } closest ? Spatial.Words(pov, closest, subject, car) : "Nobody tells me what is close by.";
    }
}
