using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;

namespace Mpai.Pgm;

// SPATIAL AWARENESS (2026-12-08). The geometry of a domain is a Location Object (OSD-LOC): its buildings are child Location Objects, whose Basic Location Objects are the rooms,
// the doors and the places outside the front doors, each a Right Parallelepiped (OSD-RPP). Domain Access has it; Context Description asks for it and, from the position of the
// A-User, says where the A-User is and what is around it. DescrMetadata says what a Basic Location Object is: "room", "door <side> <side> <open|closed>", "doorstep <door>",
// "desk <room>" (the place of the human's own chair).
public static class Space
{
    public sealed record Box(string Id, string Name, string What, double MinX, double MinY, double MaxX, double MaxY)
    {
        public bool Holds(double x, double y) => x >= MinX && x <= MaxX && y >= MinY && y <= MaxY;
        public double Away(double x, double y) => Math.Sqrt(Math.Pow((MinX + MaxX) / 2 - x, 2) + Math.Pow((MinY + MaxY) / 2 - y, 2));
    }

    public static JsonObject Place(string id, string name, string what, double minX, double minY, double maxX, double maxY, double height)
    {
        static JsonNode P(double x, double y, double z) => new JsonArray(x, y, z);
        var box = new JsonObject
        {
            ["Header"] = "OSD-RPP-V1.5", ["Dimensions"] = "3D",
            ["CartPositions"] = new JsonArray(P(minX, minY, 0), P(maxX, minY, 0), P(minX, maxY, 0), P(minX, minY, height))
        };
        return new JsonObject
        {
            ["Header"] = "OSD-BLC-V1.5", ["BasicLocationObjectID"] = id, ["LocationName"] = name, ["BasicLocationObjectSpaceTime"] = new JsonObject(),
            ["BasicLocationData"] = new JsonArray(new JsonObject { ["Data"] = box.ToJsonString() }), ["DescrMetadata"] = what
        };
    }

    public static JsonObject Location(string id, string name, string what, IEnumerable<JsonObject> basic, IEnumerable<JsonObject> children) => new()
    {
        ["Header"] = "OSD-LOC-V1.5", ["LocationObjectID"] = id, ["LocationName"] = name, ["LocationObjectSpaceTime"] = new JsonObject(), ["DescrMetadata"] = what,
        ["BasicLocations"] = new JsonArray(basic.Select(b => (JsonNode)new JsonObject { ["BasicLocIDOrBasicLoc"] = new JsonArray(b) }).ToArray()),
        ["SubLocations"] = new JsonArray(children.Select(c => (JsonNode)new JsonObject { ["SubLocIDOrSubLoc"] = new JsonArray(c) }).ToArray())
    };

    // THE GEOMETRY OF THE WORLD as a Location Object (2026-12-18: moved here from the User Agent of the A-Users of the MMM, so that the A-User of a CAV is given the same geometry): each building,
    // its rooms, their doors and, outside each front door of a home, the place to stand in front of it. In world.json a room is placed from its building and its footprint from the room; a door
    // is placed in the world. closedBetween: the doors that are closed between two places (the M-Instance has them); doorstepExists: whether the place outside a front door is an Item of it.
    public static JsonObject OfWorld(JsonObject world, string id, Func<string, string, IEnumerable<string>> closedBetween, Func<string, bool> doorstepExists)
    {
        var buildings = new List<JsonObject>();
        foreach (var b in world["buildings"]!.AsArray().OfType<JsonObject>())
        {
            var rooms = (b["rooms"] as JsonArray ?? []).OfType<JsonObject>().ToList();
            // A BUILDING WITH NO ROOMS IS ONE ROOM (2026-12-26, "Pete, walk to the library": "I do not know how to" - the Library and the Cafe were left out of the geometry)
            if (rooms.Count == 0 && (b["doors"] as JsonArray)?.FirstOrDefault() is JsonObject only)
                rooms.Add(new JsonObject { ["id"] = (string)b["id"]!, ["name"] = (string?)b["name"] ?? (string)b["id"]!, ["x"] = 0.0, ["y"] = 0.0, ["footprint"] = b["footprint"]!.DeepClone(), ["height"] = b["height"]?.DeepClone(), ["public"] = b["public"]?.DeepClone(), ["door"] = only.DeepClone() });
            if (rooms.Count == 0) continue;
            var home = (bool?)b["public"] != true && rooms.All(r => (bool?)r["public"] != true);
            var places = new List<JsonObject>();
            foreach (var r in rooms)
            {
                double x = (double)b["x"]! + (double)r["x"]!, y = (double)b["y"]! + (double)r["y"]!;
                var f = r["footprint"]!.AsArray();
                var height = (double?)r["height"] ?? 3.0;
                places.Add(Place((string)r["id"]!, (string?)r["name"] ?? (string)r["id"]!, "room", x + (double)f[0]!, y + (double)f[1]!, x + (double)f[2]!, y + (double)f[3]!, height));
                // a desk, where a room has the human's own chair: the Location of that chair
                foreach (var own in (r["seats"] as JsonArray ?? []).OfType<JsonObject>().Where(q => (bool?)q["own"] == true))
                {
                    double ox = x + (double)own["x"]!, oy = y + (double)own["y"]!;
                    places.Add(Place((string)r["id"]! + "-Desk", "desk", "desk " + (string)r["id"]!, ox - 0.4, oy - 0.4, ox + 0.4, oy + 0.4, 1.0));
                }
                if (r["door"] is not JsonObject d || (string?)d["id"] is not { } door) continue;
                double dx = (double)d["x"]!, dy = (double)d["y"]!, half = ((double?)d["width"] ?? 1.2) / 2;
                var alongY = (string?)d["axis"] == "y";      // "y": one goes through it along y
                var state = closedBetween((string)d["from"]!, (string)d["to"]!).Contains(door) ? "closed" : "open";
                places.Add(Place(door, (string?)d["name"] ?? door, $"door {(string)d["from"]!} {(string)d["to"]!} {state}",
                    dx - (alongY ? half : 0.1), dy - (alongY ? 0.1 : half), dx + (alongY ? half : 0.1), dy + (alongY ? 0.1 : half), 2.2));
                var step = (string)r["id"]! + "-Doorstep";
                if (!home || !doorstepExists(step)) continue;
                var out_ = (double?)d["outside"] ?? -1;
                double sx = alongY ? dx : dx + out_, sy = alongY ? dy + out_ : dy;
                places.Add(Place(step, "outside the front door", "doorstep " + door, sx - 1.5, sy - 1.5, sx + 1.5, sy + 1.5, height));
            }
            buildings.Add(Location((string)b["id"]!, (string?)b["name"] ?? (string)b["id"]!, home ? "home" : "building", places, []));
        }
        return Location(id, "the world", "world", [], buildings);
    }

    // WHERE THE PUBLIC BUILDINGS ARE ENTERED (2026-12-18): for each building that is no home, the point of its entrance door (the door that joins a room of the building to the outside), by the
    // name of the building. This is what a CAV is asked to be taken to: the Location Object says where, the roads say how.
    public static IReadOnlyList<(string Name, double X, double Y)> Entrances(JsonObject world)
    {
        var found = new List<(string, double, double)>();
        foreach (var b in (world["SubLocations"] as JsonArray ?? []).Select(e => e?["SubLocIDOrSubLoc"]?[0] as JsonObject).OfType<JsonObject>().Where(b => (string?)b["DescrMetadata"] == "building"))
        {
            var boxes = BoxesOf(b); var rooms = boxes.Where(q => q.What == "room").Select(q => q.Id).ToHashSet();
            var entrance = boxes.Where(q => q.What.StartsWith("door ", StringComparison.Ordinal)).Select(q => (Box: q, Part: q.What.Split(' ')))
                .FirstOrDefault(d => d.Part.Length == 4 && !rooms.Contains(d.Part[1]) && rooms.Contains(d.Part[2]));
            if (entrance.Box is { } door) found.Add(((string?)b["LocationName"] ?? "", (door.MinX + door.MaxX) / 2, (door.MinY + door.MaxY) / 2));
        }
        return found;
    }

    // THE PLACES OF THE GEOMETRY THAT WORDS NAME (2026-12-18, Domain Access answers for its Location Service): the buildings and the rooms whose names are in the words, each with what the geometry
    // says of it (what it is and, for a public building, where its entrance door is).
    public static IReadOnlyList<(string Id, string Name, string Meaning)> Named(JsonObject world, string words)
    {
        var said = " " + string.Join(' ', System.Text.RegularExpressions.Regex.Split(words.ToLowerInvariant(), @"[^\p{L}\p{N}']+").Where(w => w.Length > 0)) + " ";
        bool In(string name) => name.Length > 0 && said.Contains(" " + string.Join(' ', System.Text.RegularExpressions.Regex.Split(name.ToLowerInvariant(), @"[^\p{L}\p{N}']+").Where(w => w.Length > 0)) + " ");
        var entrances = Entrances(world).ToDictionary(e => e.Name, e => e);
        var found = new List<(string, string, string)>();
        foreach (var b in (world["SubLocations"] as JsonArray ?? []).Select(e => e?["SubLocIDOrSubLoc"]?[0] as JsonObject).OfType<JsonObject>())
        {
            var name = (string?)b["LocationName"] ?? ""; var kind = (string?)b["DescrMetadata"] ?? "building";
            if (In(name))
                found.Add(((string)b["LocationObjectID"]!, name, $"{name}: a {kind} of the geometry of the domain" + (entrances.TryGetValue(name, out var e)
                    ? string.Create(CultureInfo.InvariantCulture, $", entered by its door at {e.X:0.#} {e.Y:0.#}") : "")));
            foreach (var q in BoxesOf(b).Where(q => q.What == "room" && Names(name, q.Name).Any(In)))
                found.Add((q.Id, q.Name, $"{q.Name}: a room of the {name}, in the geometry of the domain"));
        }
        return found;
    }

    // THE PLACES ONE CAN BE ASKED TO GO TO, added to a State from the geometry (2026-12-22: "return to the studio" was answered "I do not know how to", the State naming only the door and the
    // doorstep). The home is the one whose front door leads where the State says: its rooms first - another home has a studio too - then the public buildings and their rooms; the rooms of
    // other homes are not given. Each is a placeOf relation under its name; a name the State has already keeps its place. A State that says of no front door is left as it is.
    public static void AddPlaces(JsonObject state, JsonObject geometry)
    {
        if (state["Relations"] is not JsonArray relations) return;
        var said = relations.OfType<JsonObject>().Select(r => r["Relation"]).OfType<JsonObject>().ToList();
        var hall = (string?)said.FirstOrDefault(r => (string?)r["Relation"] == PlnAim.LeadsInto)?["Object"];
        // ONE'S OWN HOME, WHEREVER ONE IS (2026-12-24, "return to the studio in my apartment" from a meeting room was answered "I do not know how to"): the State may say where "home" is
        var home = (string?)said.FirstOrDefault(r => (string?)r["Relation"] == PlnAim.PlaceOf && (string?)r["Subject"] == "home")?["Object"];
        if (hall is null && home is null) return;
        var buildings = (geometry["SubLocations"] as JsonArray ?? []).Select(e => e?["SubLocIDOrSubLoc"]?[0] as JsonObject).OfType<JsonObject>()
            .Select(b => (Id: (string?)b["LocationObjectID"] ?? "", Name: (string?)b["LocationName"] ?? "", Home: (string?)b["DescrMetadata"] == "home",
                          Rooms: BoxesOf(b).Where(q => q.What == "room").ToList())).ToList();
        var own = buildings.Where(b => b.Rooms.Any(q => q.Id == hall)).Concat(buildings.Where(b => b.Rooms.Any(q => q.Id == home))).Distinct().SelectMany(b => b.Rooms.SelectMany(q => Names(b.Name, q.Name).Select(n => (Name: n, q.Id))));
        var open = buildings.Where(b => !b.Home).SelectMany(b => b.Rooms.SelectMany(q => Names(b.Name, q.Name).Select(n => (Name: n, q.Id))).Prepend((Name: b.Name, b.Id)));
        var named = new HashSet<string>(said.Where(r => (string?)r["Relation"] == PlnAim.PlaceOf).Select(r => (string?)r["Subject"] ?? ""), StringComparer.OrdinalIgnoreCase);
        foreach (var (name, id) in own.Concat(open))
            if (name.Length > 0 && named.Add(name))
                relations.Add(new JsonObject { ["Relation"] = new JsonObject { ["Subject"] = name.ToLowerInvariant(), ["Relation"] = PlnAim.PlaceOf, ["Object"] = id }, ["Source"] = "captured" });
    }

    // A PLACE'S FULL NAME IS ITS BUILDING'S AND ITS OWN (2026-12-29, W49): "Theatre foyer", "MPAI Atrium", "Apartment studio". It is known by both.
    private static IEnumerable<string> Names(string building, string room) =>
        room.Length == 0 || building.Length == 0 || room.StartsWith(building + " ", StringComparison.OrdinalIgnoreCase) ? [room] : [room, $"{building} {room}"];

    private static List<Box> BoxesOf(JsonObject location) =>
        (location["BasicLocations"] as JsonArray ?? []).Select(e => e?["BasicLocIDOrBasicLoc"]?[0] as JsonObject).OfType<JsonObject>().Select(b =>
        {
            var points = JsonNode.Parse((string)b["BasicLocationData"]![0]!["Data"]!)!["CartPositions"]!.AsArray();
            var xs = points.Select(p => (double)p![0]!).ToArray(); var ys = points.Select(p => (double)p![1]!).ToArray();
            return new Box((string)b["BasicLocationObjectID"]!, (string?)b["LocationName"] ?? "", (string?)b["DescrMetadata"] ?? "", xs.Min(), ys.Min(), xs.Max(), ys.Max());
        }).ToList();

    // N-83 (2026-12-09): "or to ring its bell" is a word for the front door case; false leaves it out, to find out whether what the human taught is enough (the test of M3349 6).
    public static bool RingFromDoorstep { get; set; } = true;

    // Where the A-User is at (x, y) and what is around it, in words, each place with the identifier by which it is chosen. Empty when the geometry has no building.
    public static string Describe(JsonObject world, double x, double y)
    {
        var buildings = (world["SubLocations"] as JsonArray ?? []).Select(e => e?["SubLocIDOrSubLoc"]?[0] as JsonObject).OfType<JsonObject>()
            .Select(b => (Name: (string?)b["LocationName"] ?? "", Home: (string?)b["DescrMetadata"] == "home", Boxes: BoxesOf(b))).Where(b => b.Boxes.Count > 0).ToList();
        if (buildings.Count == 0) return "";
        // the building the A-User is in; outside every one, the home whose front door is nearest
        var inside = buildings.FirstOrDefault(b => b.Boxes.Any(q => q.What == "room" && q.Holds(x, y)));
        var here = inside.Boxes is not null ? inside
            : buildings.OrderByDescending(b => b.Home).ThenBy(b => b.Boxes.Min(q => q.Away(x, y))).First();
        var rooms = here.Boxes.Where(q => q.What == "room").ToList();
        var steps = here.Boxes.Where(q => q.What.StartsWith("doorstep ", StringComparison.Ordinal)).ToList();
        var doors = here.Boxes.Where(q => q.What.StartsWith("door ", StringComparison.Ordinal))
            .Select(q => (Box: q, Part: q.What.Split(' '))).Where(d => d.Part.Length == 4).Select(d => (d.Box.Id, d.Box.Name, A: d.Part[1], B: d.Part[2], State: d.Part[3])).ToList();
        var room = rooms.FirstOrDefault(q => q.Holds(x, y));
        var step = room is null ? steps.FirstOrDefault(q => q.Holds(x, y)) : null;
        string Named(string id) => rooms.FirstOrDefault(r => r.Id == id) is { } r ? $"{r.Id} ({r.Name})" : "outside";

        var words = new List<string>
        {
            room is not null ? $"You are in {Named(room.Id)}, inside the {here.Name}."
            : step is not null ? $"You are at {step.Id}, outside the front door of the {here.Name}."
            : $"You are outside the {here.Name}.",
            $"The rooms of the {here.Name}: {string.Join(", ", rooms.Select(r => Named(r.Id)))}."
        };
        words.AddRange(doors.Select(d => $"The {d.Name} ({d.Id}) is {d.State} and joins {Named(d.A)} and {Named(d.B)}."));
        words.AddRange(here.Boxes.Where(q => q.What.StartsWith("desk ", StringComparison.Ordinal))
            .Select(q => $"In {Named(q.What[5..])} there is a desk. The chair behind it is the human's own chair: never sit on it unless the human asks you to."));
        words.AddRange(steps.Select(s => $"{s.Id} is the place outside the {here.Name}, in front of its entrance door: to leave the {here.Name}{(RingFromDoorstep ? ", to stand in front of that door or to ring its bell" : " or to stand in front of that door")}, go there."));

        // the doors between where the A-User is and outside, or outside and the room behind the front door
        var from = room?.Id ?? "outside";
        var to = room is not null ? "outside" : doors.Where(d => !rooms.Any(r => r.Id == d.A)).Select(d => d.B).FirstOrDefault();
        if (to is not null)
        {
            var reached = new Dictionary<string, List<string>> { [from] = [] };
            var next = new Queue<string>([from]);
            while (next.Count > 0)
            {
                var at = next.Dequeue();
                foreach (var d in doors)
                {
                    var a = rooms.Any(r => r.Id == d.A) ? d.A : "outside"; var b = rooms.Any(r => r.Id == d.B) ? d.B : "outside";
                    var other = a == at ? b : b == at ? a : null;
                    if (other is null || reached.ContainsKey(other)) continue;
                    reached[other] = [.. reached[at], d.Name]; next.Enqueue(other);
                }
            }
            if (reached.TryGetValue(to, out var through) && through.Count > 0)
                words.Add($"From where you are to {(to == "outside" ? "outside" : Named(to))} you pass: the {string.Join(", then the ", through)}.");
        }
        var text = string.Join(" ", words);
        return text.Length <= 2048 ? text : text[..2048];
    }

    // Whether (x, y) is in the place of that identifier; null when the geometry has no such place.
    public static bool? Holds(JsonObject geometry, string place, double x, double y)
    {
        var boxes = (geometry["SubLocations"] as JsonArray ?? []).Select(e => e?["SubLocIDOrSubLoc"]?[0] as JsonObject).OfType<JsonObject>().SelectMany(BoxesOf).Where(b => b.Id == place).ToList();
        return boxes.Count == 0 ? null : boxes.Any(b => b.Holds(x, y));
    }

    // The position the User Agent gives ("At: x y"), or null.
    public static (double X, double Y)? Position(string? described) =>
        described?.StartsWith("At: ", StringComparison.Ordinal) == true && described[4..].Split(' ') is { Length: 2 } p
        && double.TryParse(p[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var x) && double.TryParse(p[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var y)
            ? (x, y) : null;
}
