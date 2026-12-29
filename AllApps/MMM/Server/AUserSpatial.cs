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
