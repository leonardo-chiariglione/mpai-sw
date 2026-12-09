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

    // The position the User Agent gives ("At: x y"), or null.
    public static (double X, double Y)? Position(string? described) =>
        described?.StartsWith("At: ", StringComparison.Ordinal) == true && described[4..].Split(' ') is { Length: 2 } p
        && double.TryParse(p[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var x) && double.TryParse(p[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var y)
            ? (x, y) : null;
}
