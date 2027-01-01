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
//   "closest <x> <y>"          - the closest thing there that does not move: a door, the taxi rank, a building (MMM Geometry; Building Management for the doors inside);
// and, for a User that takes a position in order to act (N-105, 2026-12-28: "those that it wants to know about and has the right to ask", RULES.md W28):
//   "items"                    - which Items there are that the asker may know: each with its kind and holder, and no position (MMM Item PoV);
//   "destination <M-Location>" - the point an A-User or a CAV goes to when it is to be at that place (MMM Geometry): every destination is taken from here (2026-12-29, RULES.md W45);
//   "free <M-Location> <x> <y>" - the place nearest to that point (metres of the world) where one can stand without standing in somebody else (MMM Geometry, N-108, 2026-12-31);
//   "clear <x> <y> <yaw> [car]" - whether a car can stand there, facing that way, without standing in a Persona, another car or a thing (MMM Geometry, W59, 2026-12-31); the car named is the one the
//                                asker drives: it, and who sits in it, are not in its own way;
//   "way [car] <x> <y> <x> <y> ..." - how far along those points (metres) the first Persona, car or thing stands in the way of a car that goes along them, up to
//                                its nearest side (MMM Geometry, 2026-12-31); who or what it is, is not told;
//   "doors"                    - the doors of the rooms, where each is and what it is between (MMM Geometry for a front door, Building Management inside);
//   "plan"                     - the rooms the asker may know, where each is, its seats and whether another sits on each (Building Management);
//   "done <answer>"            - the answer has been read: it is dropped (for a Process that cannot drop it itself).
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

    // WHICH ITEMS THERE ARE (N-105): those the asker may know where they are, by name, kind and holder. No position: that is asked of each.
    public static JsonObject Listed(MInstance m, string asker) => new()
    {
        ["Items"] = new JsonArray(m.Snapshot()["Things"]!.AsArray().OfType<JsonObject>()
            .Where(t => (string?)t["Kind"] != "Location" && (string?)t["ID"] is { } id && MayKnow(m, asker, id))
            .Select(t => (JsonNode)new JsonObject { ["ID"] = t["ID"]!.DeepClone(), ["Kind"] = t["Kind"]?.DeepClone(), ["Holder"] = t["Holder"]?.DeepClone() }).ToArray())
    };

    // MMM Geometry: the destination that a place is - the point of the world at which one who goes there stands. To one that may know the place, or for a public one.
    public static JsonObject? Destination(MInstance m, JsonObject world, string asker, string location)
    {
        if (m.Get(location) is null) return null;
        var (x, y) = World.CentreOf(world, location);
        return (x, y) == (0, 0) && location != (string?)world["square"]?["id"] ? null : new JsonObject { ["Location"] = location, ["X"] = x, ["Y"] = y };      // (0, 0): a place CentreOf does not know, or the Square
    }

    // NOTHING IS PUT WHERE SOMETHING IS (RULES.md W59, 2026-12-31, the user: "in all contexts, when a persona is moved to an undefined place like theatre, MMM Mall, you must check that a persona or an
    // item is not already occupying that location"; "i say persona, but it should apply for all items"). Before (N-108): two people arrived on one spot in the mall, and a guest stood in the seated chair
    // of a meeting; each looked out from inside the other and did not see them. The place nearest to the point asked for that is free: no Persona nearer than Apart, not in a car, a piece of furniture, a
    // wall, a counter or a chair; in a meeting room, outside the ring of the seats and the table in it; in a room, inside its walls; on the Square, outside the buildings. The point itself, when it is free.
    // Who or what is in the way is not told. "free <place> <x> <y>", asked by the page and the A-Users.
    public const double Apart = 0.9;
    private const double Body = 0.45, Car = 1.3;      // half the room a Persona takes; from the middle of a car, what is in it
    public static JsonObject? Free(MInstance m, JsonObject world, string asker, string what)
    {
        var part = what.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (part.Length != 3 || m.Get(part[0]) is null || !Place(part[1] + " " + part[2], out var x, out var y)) return null;
        var (fx, fy, full) = FreeAt(m, world, id => m.HeldBy(asker, id), Body, part[0], x, y, exact: false);
        var answer = new JsonObject { ["X"] = fx, ["Y"] = fy };
        if (full) answer["Full"] = true;
        return answer;
    }

    // own: the Items that are not in the way (the one that is placed). radius: half the room it takes. exact: the point was given by who places it - next to something, a mark on the stage - and only a
    // Persona standing there is in the way; a point in a car is a seat of the car, and is left as it is.
    public static (double X, double Y, bool Full) FreeAt(MInstance m, JsonObject world, Func<string, bool> own, double radius, string place, double x, double y, bool exact)
    {
        var (building, room) = BuildingsOf(world).SelectMany(b => (b["rooms"] as JsonArray ?? []).OfType<JsonObject>().Select(r => (b, r)))
            .FirstOrDefault(p => (string?)p.r["id"] == place || (p.r["seats"] as JsonArray ?? []).Any(s => (string?)s?["id"] == place));
        var more = radius - Body;      // what is larger than a Persona needs that much more room
        var things = m.Snapshot()["Things"]!.AsArray().OfType<JsonObject>().Where(t => (string?)t["ID"] is { } id && !own(id) && t["At"] is not null).ToList();
        bool IsCar(JsonObject t) => System.Text.RegularExpressions.Regex.IsMatch((string)t["ID"]!, @"^(Taxi-\d+|CAV-.+-Vehicle)$");
        var others = things.Where(t => (string?)t["Kind"] == "Persona").Select(t => (X: Number(t["X"]), Y: Number(t["Y"]))).ToList();
        var bodies = things.Where(t => t["Footprint"] is JsonArray { Count: 2 }).Select(t => (X: Number(t["X"]), Y: Number(t["Y"]), W: Number(t["Footprint"]![0]) / 2 + more, D: Number(t["Footprint"]![1]) / 2 + more)).ToList();
        var cars = things.Where(IsCar).Select(t => (X: Number(t["X"]), Y: Number(t["Y"]))).ToList();
        var objects = things.Where(t => (string?)t["Kind"] == "Object" && !IsCar(t) && t["Footprint"] is null).Select(t => (X: Number(t["X"]), Y: Number(t["Y"]))).ToList();
        var solids = BuildingsOf(world).SelectMany(b => (b["solids"] as JsonArray ?? []).OfType<JsonArray>()).Where(s => s.Count == 4).Select(s => s.Select(Number).ToArray()).ToList();      // walls, furniture, counters
        double cx = room is null ? 0 : Number(building!["x"]) + Number(room["x"]), cy = room is null ? 0 : Number(building!["y"]) + Number(room["y"]);
        var chairs = (room?["seats"] as JsonArray ?? []).OfType<JsonObject>().Select(s => (X: cx + Number(s["x"]), Y: cy + Number(s["y"]))).ToList();
        // the table of a meeting and its seats: the ring they make round their middle
        var (rx, ry, ring) = (0.0, 0.0, 0.0);
        if ((string?)room?["kind"] == "meeting" && chairs.Count > 1) { rx = chairs.Average(c => c.X); ry = chairs.Average(c => c.Y); ring = chairs.Max(c => Far(c.X, c.Y, rx, ry)) + 0.6 + more; }

        bool Nobody(double px, double py) => others.All(o => Far(o.X, o.Y, px, py) >= Apart + more);
        bool Nothing(double px, double py, double margin) => (ring == 0 || Far(px, py, rx, ry) >= ring) && cars.All(c => Far(c.X, c.Y, px, py) >= Car + more + margin) && objects.All(o => Far(o.X, o.Y, px, py) >= Apart + more)
            && chairs.All(c => Far(c.X, c.Y, px, py) >= 0.5 + more) && !bodies.Any(b => Math.Abs(b.X - px) < b.W + margin && Math.Abs(b.Y - py) < b.D + margin)
            && !solids.Any(s => px > s[0] - more - margin && py > s[1] - more - margin && px < s[2] + more + margin && py < s[3] + more + margin);
        bool Within(double px, double py)
        {
            var edge = 0.4 + more;
            if (room is not null) return room["footprint"] is not JsonArray { Count: 4 } f
                || px >= cx + (double)f[0]! + edge && py >= cy + (double)f[1]! + edge && px <= cx + (double)f[2]! - edge && py <= cy + (double)f[3]! - edge;
            var whole = BuildingsOf(world).FirstOrDefault(b => (string?)b["id"] == place);      // a building with no rooms (the mall): inside its walls
            return whole is not null ? whole["footprint"] is not JsonArray { Count: 4 } g
                    || px >= Number(whole["x"]) + (double)g[0]! + edge && py >= Number(whole["y"]) + (double)g[1]! + edge && px <= Number(whole["x"]) + (double)g[2]! - edge && py <= Number(whole["y"]) + (double)g[3]! - edge
                : BuildingsOf(world).All(b => !Has(b["footprint"], Number(b["x"]), Number(b["y"]), px, py));
        }
        // the very middle of a place is, for the M-Instance, no position at all: one who has none is drawn beside the others, and moves aside as they come
        var (mx, my) = World.CentreOf(world, place);
        if (Far(x, y, mx, my) < 0.01) x += 0.02;
        if (exact && cars.Any(c => Far(c.X, c.Y, x, y) < Car)) return (x, y, false);
        if (Nobody(x, y) && (exact || Nothing(x, y, 0))) return (x, y, false);
        // round the point, nearest first: at each distance to the sides, then behind and before
        int[] turns = [0, 180, 30, 150, 330, 210, 270, 90, 300, 240, 60, 120];
        for (var away = 0.3; away <= 12; away += 0.3)
            foreach (var turn in turns)
            {
                var (px, py) = (x + away * Math.Cos(turn * Math.PI / 180), y + away * Math.Sin(turn * Math.PI / 180));
                if (Nobody(px, py) && Nothing(px, py, 0.3) && Within(px, py)) return (Math.Round(px, 3), Math.Round(py, 3), false);
            }
        return (x, y, true);      // nowhere within 12 m
    }
    // CAN A CAR STAND THERE (W59, 2026-12-31): x, y are the middle of the car (metres of the world), yaw the way it faces (zero north, positive to the west). A car stands on its road, so the free point
    // round it that FreeAt gives a Persona is no use to it: it asks about the points of its own road, one after the other. Who or what is in the way is not told.
    public const double CarHalfLength = 2.4, CarHalfWidth = 0.95;
    public static bool ClearForCar(MInstance m, Func<string, bool> own, double x, double y, double yaw)
    {
        var a = yaw * Math.PI / 180; var (fx, fy) = (-Math.Sin(a), Math.Cos(a));
        return !m.Snapshot()["Things"]!.AsArray().OfType<JsonObject>().Any(t =>
        {
            if ((string?)t["ID"] is not { } id || own(id) || t["At"] is null || (string?)t["Kind"] is not ("Persona" or "Object")) return false;
            var (dx, dy) = (Number(t["X"]) - x, Number(t["Y"]) - y);
            var (along, across) = (Math.Abs(dx * fx + dy * fy), Math.Abs(dx * fy - dy * fx));
            // the room the other takes: a car as long as this one (across it, room for one that stands the other way round in the next lane), a thing its footprint, a Persona its body
            var (more, wide) = System.Text.RegularExpressions.Regex.IsMatch(id, @"^(Taxi-\d+|CAV-.+-Vehicle)$") ? (CarHalfLength + 0.8, CarHalfLength - 0.2)
                : t["Footprint"] is JsonArray { Count: 2 } f ? (Math.Max(Number(f[0]), Number(f[1])) / 2, Math.Max(Number(f[0]), Number(f[1])) / 2) : (0.6, 0.4);
            return along < CarHalfLength + more && across < CarHalfWidth + wide;
        });
    }
    public static JsonObject? Clear(MInstance m, string asker, string what)
    {
        var part = what.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (part.Length is not (3 or 4) || !Place(part[0] + " " + part[1], out var x, out var y) || !Place(part[2] + " 0", out var yaw, out _)) return null;
        // a taxi is the Taxi Service's: the CAV Process that hired it has the Right to move it
        var car = part.Length == 4 && (m.HeldBy(asker, part[3]) || m.HoldersOf(part[3]).Contains(asker)) ? part[3] : null;
        var things = m.Snapshot()["Things"]!.AsArray().OfType<JsonObject>().ToList();
        var aboard = car is null ? [] : things.Where(t => (string?)t["Kind"] == "Persona" && CarAround(things, t) == car).Select(t => (string)t["ID"]!).ToHashSet();
        return new JsonObject { ["Clear"] = ClearForCar(m, id => id == car || aboard.Contains(id) || m.HeldBy(asker, id), x, y, yaw) };
    }

    // WHO STANDS IN THE ROAD (2026-12-31: a taxi drove through a person): a CAV of the MMM senses the red lights and is told of the other CAVs, and knew nothing of the Personae. Nor of a car whose
    // program has ended, which tells nothing: another drove into it at the Park. InTheWay: half the width a car sweeps and half a body, with something to spare for one that is stepping in; CarInTheWay: two
    // half cars, less than the way to the next lane.
    public const double InTheWay = 1.6, CarInTheWay = 2.2;
    public static double? FirstInTheWay(MInstance m, Func<string, bool> own, string? car, IReadOnlyList<(double X, double Y)> way)
    {
        var things = m.Snapshot()["Things"]!.AsArray().OfType<JsonObject>().ToList(); double? first = null;
        foreach (var t in things)
        {
            if ((string?)t["ID"] is not { } id || t["At"] is null || (string?)t["Kind"] is not ("Persona" or "Object") || own(id)) continue;
            var other = System.Text.RegularExpressions.Regex.IsMatch(id, @"^(Taxi-\d+|CAV-.+-Vehicle)$");
            if (!other && CarAround(things, t) is not null) continue;      // whoever sits in a car is in the car
            var (x, y) = (Number(t["X"]), Number(t["Y"])); var half = other ? CarHalfLength : t["Footprint"] is JsonArray { Count: 2 } f ? Math.Max(Number(f[0]), Number(f[1])) / 2 : 0;
            var side = other ? CarInTheWay : InTheWay + half;
            for (double i = 0, gone = 0; i + 1 < way.Count; i++)
            {
                var (a, b) = (way[(int)i], way[(int)i + 1]); var (dx, dy) = (b.X - a.X, b.Y - a.Y); var length = Math.Sqrt(dx * dx + dy * dy);
                if (length > 0.01)
                {
                    var along = ((x - a.X) * dx + (y - a.Y) * dy) / length; var across = Math.Abs((x - a.X) * dy - (y - a.Y) * dx) / length;
                    if (along >= -0.3 && along <= length + half + 0.3 && across < side && Math.Max(0, gone + along - half) is var at && (first is null || at < first)) first = at;
                    gone += length;
                }
            }
        }
        return first;
    }
    public static JsonObject? Way(MInstance m, string asker, string what)
    {
        var part = what.Split(' ', StringSplitOptions.RemoveEmptyEntries).ToList(); string? car = null;
        if (part.Count % 2 == 1) { car = part[0]; part.RemoveAt(0); }
        if (part.Count is < 4 or > 24) return null;
        var way = new List<(double, double)>();
        for (var i = 0; i < part.Count; i += 2) { if (!Place(part[i] + " " + part[i + 1], out var x, out var y)) return null; way.Add((x, y)); }
        return new JsonObject { ["At"] = FirstInTheWay(m, id => id == car || m.HeldBy(asker, id), car, way) is { } at ? Math.Round(at, 1) : null };
    }

    private static double Far(double ax, double ay, double bx, double by) => Math.Sqrt((ax - bx) * (ax - bx) + (ay - by) * (ay - by));

    // THE DOORS OF THE ROOMS (N-105): where each is, and what it is between. To one that may know the door, or the room it leads into.
    public static JsonObject Doors(MInstance m, JsonObject world, string asker)
    {
        var square = (string?)world["square"]?["id"];
        return new JsonObject
        {
            ["Doors"] = new JsonArray(BuildingsOf(world).SelectMany(b => (b["rooms"] as JsonArray ?? []).OfType<JsonObject>())
                .Where(r => r["door"] is JsonObject d && (string?)d["id"] is { } id && (MayKnow(m, asker, id) || m.Knows(asker, (string)r["id"]!)))
                .Select(r =>
                {
                    var d = (JsonObject)r["door"]!.DeepClone();
                    d["Public"] = (bool?)r["public"] == true;
                    d["Keeper"] = (string?)d["from"] == square ? Geometry.Service : Buildings;
                    return (JsonNode)d;
                }).ToArray())
        };
    }

    // THE ROOMS AS A USER MAY ACT IN THEM (N-105): each room the asker may know, its middle and walls, its seats in the world's metres, and whether another sits on each.
    public static JsonObject Plan(MInstance m, JsonObject world, string asker)
    {
        var taken = m.Snapshot()["Things"]!.AsArray().OfType<JsonObject>().Where(t => (string?)t["ID"] is { } id && !m.HeldBy(asker, id)).Select(t => (string?)t["At"]).OfType<string>().ToHashSet();
        var rooms = new JsonArray();
        foreach (var b in BuildingsOf(world))
            foreach (var r in (b["rooms"] as JsonArray ?? []).OfType<JsonObject>())
            {
                if ((string?)r["id"] is not { } id || !m.Knows(asker, id)) continue;
                double x = Number(b["x"]) + Number(r["x"]), y = Number(b["y"]) + Number(r["y"]);
                rooms.Add(new JsonObject
                {
                    ["Room"] = id, ["Building"] = (string?)b["id"], ["BuildingName"] = b["name"]?.DeepClone(), ["Name"] = r["name"]?.DeepClone(), ["Kind"] = r["kind"]?.DeepClone(),
                    ["X"] = x, ["Y"] = y, ["Footprint"] = r["footprint"]?.DeepClone(), ["Door"] = r["door"]?.DeepClone(),
                    ["Seats"] = new JsonArray((r["seats"] as JsonArray ?? []).OfType<JsonObject>().Select(s => (JsonNode)new JsonObject
                    {
                        ["id"] = (string)s["id"]!, ["x"] = x + Number(s["x"]), ["y"] = y + Number(s["y"]), ["yaw"] = Number(s["yaw"]), ["own"] = (bool?)s["own"] == true, ["Taken"] = taken.Contains((string)s["id"]!)
                    }).ToArray())
                });
            }
        return new JsonObject { ["Rooms"] = rooms };
    }

    // ONE ANSWER TO ONE QUESTION, by the keeper's rules: what the Services send, and what is used in an M-Instance that has none (the door demo).
    public static JsonNode? Answer(MInstance m, JsonObject world, IReadOnlyList<Geometry.Place> places, string service, string asker, string verb, string what) =>
        m.Reading(() => AnswerFrom(m, world, places, service, asker, verb, what));
    private static JsonNode? AnswerFrom(MInstance m, JsonObject world, IReadOnlyList<Geometry.Place> places, string service, string asker, string verb, string what) =>
        verb == "where" && service == Access ? Where(m, world, places, asker, what)
        : verb == "where" && service == Items ? Item(m, asker, what)
        : verb == "rooms" && service != Items ? Rooms(m, world, asker, what)
        : verb == "pov" && (service == Access || service == Items) ? PoV(m, asker, what)
        : verb == "state" && (service == Access || service == Items) ? State(m, asker, what)
        : verb == "items" && (service == Access || service == Items) ? Listed(m, asker)
        : verb == "destination" && service != Items ? Destination(m, world, asker, what)
        : verb == "free" && service != Items ? Free(m, world, asker, what)
        : verb == "clear" && service != Items ? Clear(m, asker, what)
        : verb == "way" && service != Items ? Way(m, asker, what)
        : verb == "doors" && service != Items ? Doors(m, world, asker)
        : verb == "plan" && service != Items ? Plan(m, world, asker)
        : verb == "inside" && service != Items && Place(what, out var ix, out var iy) ? Inside(m, world, asker, ix, iy)
        : verb == "closest" && service != Items && Place(what, out var cx, out var cy) ? Closest(m, world, asker, cx, cy)
        : null;

    // Domain Access: the answer to "where <what>", from whichever keeper holds it.
    public static JsonObject? Where(MInstance m, JsonObject world, IReadOnlyList<Geometry.Place> places, string asker, string what)
    {
        if (Item(m, asker, what) is { } item) { item["Keeper"] = Items; return item; }
        foreach (var b in (world["buildings"] as JsonArray ?? []).OfType<JsonObject>())
            foreach (var r in (b["rooms"] as JsonArray ?? []).OfType<JsonObject>())
                if ((string?)r["id"] is { } id && (string.Equals(id, what, StringComparison.OrdinalIgnoreCase) || string.Equals((string?)r["name"], what, StringComparison.OrdinalIgnoreCase) || string.Equals($"{(string?)b["name"]} {(string?)r["name"]}", what, StringComparison.OrdinalIgnoreCase)) && m.Knows(asker, id))
                    return new JsonObject { ["Room"] = id, ["Name"] = r["name"]?.DeepClone(), ["In"] = (string?)b["id"], ["X"] = (double)b["x"]! + (double)r["x"]!, ["Y"] = (double)b["y"]! + (double)r["y"]!, ["Keeper"] = Buildings };
        if (Geometry.Named(places, what) is { } p) { var answer = p.ToJson(); answer["Keeper"] = Geometry.Service; return answer; }
        return null;
    }
}

// A POINT OF VIEW AS IT IS ANSWERED: where (metres of the world), the way it faces, the M-Location it is in, the vehicle it is on, and whether it is moving.
public sealed record Pov(string Item, double X, double Y, double Yaw, string? In, string? On, bool Moving)
{
    public static Pov? Of(JsonObject? a) => a?["PointOfView"] is not JsonObject p ? null
        : new Pov((string)a["Item"]!, (double)p["CartPosition"]![0]!, (double)p["CartPosition"]![1]!, (double)p["Orientation"]![0]!, (string?)a["In"], (string?)a["On"], (bool?)a["Moving"] == true);
    public double From(double x, double y) => Math.Sqrt((X - x) * (X - x) + (Y - y) * (Y - y));
}

public sealed class SpatialServices(HttpClient http, MInstance m, JsonObject world, Func<bool>? showRunning = null)
{
    // the M-Instance asks MMM Geometry for the free place whenever an Item arrives somewhere (W59)
    private readonly bool asksGeometry = (m.FreePlace = (item, radius, place, x, y, exact) => Spatial.FreeAt(m, world, id => id == item, radius, place, x, y, exact) is var f ? (f.X, f.Y) : (x, y)) is not null;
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
                if (verb == "done")      // the asker has read an answer: it is dropped, and this Message with it
                {
                    m.Acted(from, what);
                    m.Acted(service, id);
                    seen.Remove(service + "|" + id);
                    continue;
                }
                var answer = Spatial.Answer(m, world, places, service, from, verb, what);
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
        for (var i = 0; i < seconds * 50; i++)
        {
            await Task.Delay(20);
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

    // THE SAME, BY A PROCESS THAT HAS ONLY THE MMM-API (a CAV's program, the Secretary): the Message is sent, the answer read from its inbox, and Domain Access told that it was read.
    public static async Task<JsonObject?> AskForAsync(MmmClient me, string question, int seconds = 5)
    {
        var name = $"Msg-{me.ProcessID}-ask-{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}-{Interlocked.Increment(ref questions)}";
        if ((await me.PerformAsync("MM-Send", Uc2.C(name, to: Spatial.Access, with: [Taxis.Message(name, question)]))).Http != 200) return null;
        for (var i = 0; i < seconds * 10; i++)
        {
            await Task.Delay(100);
            foreach (var (id, from) in await me.InboxAsync())
                if (from == Spatial.Access && id.EndsWith(Answers + name, StringComparison.Ordinal))
                {
                    var text = Taxis.TextOf((await me.ReadAsync(id)).Item?["ItemValueOrRef"]?[0] as JsonObject);
                    var done = $"Msg-{me.ProcessID}-done-{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}-{Interlocked.Increment(ref questions)}";
                    await me.PerformAsync("MM-Send", Uc2.C(done, to: Spatial.Access, with: [Taxis.Message(done, "done " + id)]));
                    return text is { Length: > 0 } && text[0] == '{' ? JsonNode.Parse(text) as JsonObject : null;
                }
        }
        return null;
    }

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
