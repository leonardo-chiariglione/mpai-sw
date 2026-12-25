using System.Text.Json.Nodes;

namespace Mpai.Mmm.Client;

// ACCESS TO SPATIAL INFORMATION (2026-12-25). Three keepers, each applying its access rule, and one that is asked:
//   MMM Geometry Service (Geometry.cs)  - the outside: the places of the M-Environment and where they are reached;
//   Building Management Service         - the inside of a building: its rooms, their seats and doors;
//   MMM Item Service                    - where Items are, in world coordinates; a carried Item is "on" what carries it; the last and the new place;
//   Domain Access                       - what an App asks: it finds which of the three holds the answer.
// A Process asks with a Message (MM-Send), as it asks the Geometry Service:
//   "where <ItemID or words>"  - where an Item, a room or a place is;
//   "rooms <building>"         - the rooms of a building the asker may know;
// An Item is told to a Process whose person holds it (where it is and no more) or that may know it where it is; to any other it is "no such thing".
public static class Spatial
{
    public const string Items = "ItemService", Buildings = "BuildingManagementService", Access = "DomainAccess", Theatre = "TheatreManagementService";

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

    // MMM Item Service: where an Item is.
    public static JsonObject? Item(MInstance m, string asker, string id)
    {
        if (m.Get(id) is not { } item || item.DataType is "MMM-LOC" or "MMM-ULC") return null;
        if (!m.HeldByPersonOf(asker, id) && !m.Knows(asker, id)) return null;
        string? on = null, at = item.Location;
        for (var d = 0; at is not null && d < 8 && m.Get(at) is { } l && l.DataType != "MMM-LOC"; d++, at = l.Location) on ??= l.ID;
        var things = m.Snapshot()["Things"]!.AsArray().OfType<JsonObject>().ToList();
        var drawn = things.FirstOrDefault(t => (string?)t["ID"] == (on ?? id));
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
    private readonly Dictionary<string, string> waiting = [];      // a question Domain Access has passed on -> who asked it
    private readonly long run = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

    public static void Setup(MInstance m) { m.AddService(Spatial.Items); m.AddService(Spatial.Buildings); m.AddService(Spatial.Access); m.AddService(Spatial.Theatre); }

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
                    if (what.IndexOf(' ') is var cut && cut > 0 && waiting.Remove(what[..cut], out var who)) await SendAsync(service, who, what[(cut + 1)..]);
                    continue;
                }
                if (service == Spatial.Access && verb == "events")
                {
                    if (!string.Equals(what, "Theatre", StringComparison.OrdinalIgnoreCase)) { await SendAsync(service, from, $"I know of no events at {what}."); continue; }
                    var number = (++asked).ToString();
                    waiting[number] = from;
                    await SendAsync(service, Spatial.Theatre, $"events {number}");
                    continue;
                }
                JsonNode? answer =
                    verb == "where" && service == Spatial.Access ? Spatial.Where(m, world, places, from, what)
                    : verb == "where" && service == Spatial.Items ? Spatial.Item(m, from, what)
                    : verb == "rooms" && service != Spatial.Items ? Spatial.Rooms(m, world, from, what)
                    : null;
                await SendAsync(service, from, answer?.ToJsonString() ?? "no such thing");
            }
    }

    private Task SendAsync(string service, string to, string text)
    {
        var name = $"Msg-{service}-{run}-{++sent}-{to}";
        return new MmmClient(http, service, m.TokenOf(service)).PerformAsync("MM-Send", Uc2.C(name, to: to, with: [Taxis.Message(name, text)]));
    }

    // A Process of this world asks Domain Access and waits for the answer (10 s): null when none comes.
    public static async Task<string?> AskAsync(HttpClient http, MInstance m, string asker, string question)
    {
        var before = m.InboxWithSenders(asker).Select(x => x.Item1).ToHashSet();
        var name = $"Msg-{asker}-ask-{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}";
        if ((await new MmmClient(http, asker, m.TokenOf(asker)).PerformAsync("MM-Send", Uc2.C(name, to: Spatial.Access, with: [Taxis.Message(name, question)]))).Http != 200) return null;
        for (var i = 0; i < 50; i++)
        {
            await Task.Delay(200);
            foreach (var (id, from) in m.InboxWithSenders(asker))
                if (from == Spatial.Access && !before.Contains(id)) return Taxis.TextOf(m.Get(id)?.Body);
        }
        return null;
    }
}
