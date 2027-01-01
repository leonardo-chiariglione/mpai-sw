using System.Text.Json.Nodes;
using Mpai.Mmm.Client;

namespace Mpai.Mmm.Server;

// WHAT AN A-USER ASKS IN ORDER TO ACT (N-105, 2026-12-28, the user: "those that it wants to know about and has the right to ask", RULES.md W1, W27, W28). Where it is, where a person, a car,
// a door or a seat is: asked, in its own name, of the service that holds it, through Domain Access. What it is not told is, for it, not there. Hearing and seeing the scene ask nothing (W27).
public sealed partial class AUserAgent
{
    // An M-Instance with no such Services (the door demo) cannot be asked: the keeper's own rule answers, the same one.
    private async Task<JsonObject?> AskAsync(string question)
    {
        if (m.TokenOf(Spatial.Access) is not null) return await SpatialServices.AskForAsync(inside, m, User, question);
        var cut = question.IndexOf(' ');
        var (verb, what) = cut > 0 ? (question[..cut], question[(cut + 1)..]) : (question, "");
        var world = World.Load(repo);
        return Spatial.Answer(m, world, Geometry.Places(world), Spatial.Access, User, verb, what) as JsonObject;
    }

    private async Task<Pov?> PovOfAsync(string? item) => item is null ? null : Pov.Of(await AskAsync("pov " + item));
    private Task<Pov?> SelfAsync() => PovOfAsync(Persona);
    // The M-Location its Persona is in, as MMM Item PoV has it.
    private async Task<string?> WhereAsync() => (await SelfAsync())?.In;
    private async Task<Pov?> HumanAsync() => m.HumanProcessOf(User) is { } human ? await PovOfAsync((string?)m.InfoOf(human)?["Persona"]) : null;

    // EVERY DESTINATION COMES FROM MMM GEOMETRY (2026-12-29, W45): the point to go to, for a place. Null: Geometry knows no such destination, and the A-User does not go.
    private async Task<(double X, double Y)?> DestinationAsync(string location) =>
        await AskAsync("destination " + location) is { } d ? ((double)d["X"]!, (double)d["Y"]!) : null;
    // THE PLACE NEAREST TO A POINT WHERE IT STANDS IN NOBODY (N-108): of MMM Geometry; the point itself when Geometry says nothing.
    private async Task<(double X, double Y)> FreeAsync(string location, double x, double y) =>
        await AskAsync(string.Create(System.Globalization.CultureInfo.InvariantCulture, $"free {location} {x:0.###} {y:0.###}")) is { } f ? ((double)f["X"]!, (double)f["Y"]!) : (x, y);
    // THE HOME WHOSE DOOR THE ORDER NAMES (2026-12-29: "I said entrance door next to apartment"): the home named in the order's words, wherever the A-User is. Null: none is named.
    // "THE APARTMENT" IS A WORD FOR THE HOME ONE SPEAKS OF, and the name of one building (2027-01-01: "Pete, leave the apartment", said in a villa, sent Pete to the doorstep of that building, 60 m away):
    // it names no home.
    private JsonObject? HomeNamed() => World.Load(repo)["buildings"]!.AsArray().OfType<JsonObject>().FirstOrDefault(b => (bool?)b["home"] == true && (string?)b["name"] is { } n && !n.Equals("Apartment", StringComparison.OrdinalIgnoreCase)
        && System.Text.RegularExpressions.Regex.IsMatch($"{lastOrder} {lastCommand}", $@"\b{System.Text.RegularExpressions.Regex.Escape(n)}\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase));
    // THE ENTRANCE DOOR IS NOT "THE DOOR" (2026-12-29): said, it is the entrance door of a home, never a room's or a meeting room's.
    private bool EntranceDoorSaid() => System.Text.RegularExpressions.Regex.IsMatch($"{lastOrder} {lastCommand}", @"\b(entrance|front) door\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
    // The room behind the front door of the home named in the order, else of the home of the person served, wherever the A-User is.
    private async Task<string?> HomeEntranceAsync()
    {
        var named = HomeNamed();
        // told to leave, it leaves the home it is in, whosesoever it is
        var left = named is null && System.Text.RegularExpressions.Regex.IsMatch($"{lastOrder} {lastCommand}", @"\b(leave|exit|(?:go|get|step|walk|come) out)\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase) && await WhereAsync() is { } at
            ? HomeOf(RoomOf(at).Replace("-Doorstep", "")) : null;
        var home = (string?)named?["id"] ?? left ?? (m.HumanProcessOf(User) is { } h ? m.HomeIdOf(h) : null);
        if (home is null) return await BehindNearestFrontDoorAsync();
        var rooms = World.Load(repo)["buildings"]!.AsArray().OfType<JsonObject>().FirstOrDefault(b => (string?)b["id"] == home)?["rooms"]?.AsArray().Select(r => (string?)r?["id"]).ToHashSet();
        return (await DoorsAsync()).Where(d => (string?)d["from"] == "MVS" && rooms?.Contains((string?)d["to"]) == true).Select(d => (string?)d["to"]).FirstOrDefault()
               ?? await BehindNearestFrontDoorAsync();
    }

    private async Task<List<JsonObject>> DoorsAsync() => (await AskAsync("doors"))?["Doors"]?.AsArray().OfType<JsonObject>().ToList() ?? [];
    private async Task<List<JsonObject>> PlanAsync() => (await AskAsync("plan"))?["Rooms"]?.AsArray().OfType<JsonObject>().ToList() ?? [];

    private sealed record Listed(string ID, string Kind, string? Holder);
    // The Items it may know, with no positions: what a name can stand for.
    private async Task<List<Listed>> ItemsAsync() =>
        (await AskAsync("items"))?["Items"]?.AsArray().OfType<JsonObject>().Select(i => new Listed((string)i["ID"]!, (string?)i["Kind"] ?? "", (string?)i["Holder"])).ToList() ?? [];

    // The Points of View of several Items, asked together; those it is not told of are left out.
    private async Task<List<(Listed It, Pov At)>> PovsAsync(IEnumerable<Listed> items)
    {
        var asked = items.Select(async i => (It: i, At: await PovOfAsync(i.ID))).ToList();
        return (await Task.WhenAll(asked)).Where(x => x.At is not null).Select(x => (x.It, x.At!)).ToList();
    }

    private static bool IsNamed(Listed t, string name) => t.Kind == "Persona" && string.Equals(t.Holder?.Split('-')[0], name, StringComparison.OrdinalIgnoreCase);
}
