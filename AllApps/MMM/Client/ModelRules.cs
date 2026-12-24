using System.Text.Json.Nodes;

namespace Mpai.Mmm.Client;

// THE MODEL RULES (Services/schemas/MMM4/V3.0/models/ModelRules, 2026-12-24): each file is a Process with the Rights (InRights) a User holds by standing. The M-Instance
// gives a User those that fit it: every User those of the public places; an account of a Level those of the Level (an Officer's account is also a Participant's); the
// Manager those of MPAI; the owner of a home those of a home, with its own home where the file says the example one.
public sealed class ModelRules(string folder)
{
    public static string FolderIn(string repo) => Path.Combine(repo, "Services", "schemas", "MMM4", "V3.0", "models", "ModelRules");

    private const string ExampleHome = "Villa01";

    public static IEnumerable<string> FilesFor(string level, bool ownsHome)
    {
        yield return "PublicPlaces";
        if (level is "Participant" or "Officer" or MInstance.Manager) yield return "ParticipantAccount";
        if (level is "Officer" or MInstance.Manager) yield return "OfficerAccount";
        if (level == MInstance.Manager) yield return "MPAIManager";
        if (ownsHome) yield return "HomeOwner";
    }

    // The Rights of one file as a User holds them: their own RightsIDs, and the User's home for the example one.
    public IEnumerable<JsonObject> RightsFor(string file, string user, string? home)
    {
        var process = JsonNode.Parse(File.ReadAllText(Path.Combine(folder, file + ".json")))!.AsObject();
        foreach (var model in process["InRights"]!.AsArray().OfType<JsonObject>())
        {
            var rights = model.DeepClone().AsObject();
            if (home is not null && file == "HomeOwner") Replace(rights, ExampleHome, home);
            rights["RightsID"] = $"Rule-{(string)rights["RightsID"]!}-{user}";
            yield return rights;
        }
    }

    private static void Replace(JsonNode node, string from, string to)
    {
        if (node is JsonArray a) { foreach (var x in a) if (x is not null) Replace(x, from, to); return; }
        if (node is not JsonObject o) return;
        foreach (var key in o.Select(p => p.Key).ToList())
            if (o[key] is JsonValue v && v.TryGetValue<string>(out var s)) { if (s == from) o[key] = to; }
            else if (o[key] is { } child) Replace(child, from, to);
    }
}
