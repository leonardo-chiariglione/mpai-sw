using System.Text.Json.Nodes;
using AIF.Controller;
using AIF.Store;
using Mpai.Aif.Api;
using Mpai.Pgm;

namespace Mpai.Mmm.Server;

// EVERY ORDER IS READ BY ONE MODULE (M3369, 2026-12-27), the H-User's and the A-Users' alike: Interpretation in Context (PGM-IIC), started by a Controller and reached through the Controller API.
// The User Agent gives it the sentence, who speaks and who can be spoken to, and is given the Dialogue Act, the Propositions - each with its Subject - and the relations between them. There is
// one for each human, because a sentence points to what was said before ("there", "it", "no, the studio"), to whichever User.
public sealed class OrderReader : IDisposable
{
    // One Proposition: an action (Action, on the Target) or a state of the world (Action is what is said of the User or thing). Words: the order by itself.
    public sealed record Said(string User, bool IsAction, string Action, string Target, bool Negative, string Words);
    public sealed record Relation(string Type, int First, int Second);      // the Propositions, from 0
    public sealed record Reading(string Function, IReadOnlyList<string> To, IReadOnlyList<Said> Propositions, IReadOnlyList<Relation> Relations)
    {
        public bool IsOrder => Function is Understanding.Instruct or Understanding.Request;
        // An order that waits for something to happen, or depends on something that is so.
        public bool Waits(string user) => Relations.Any(r => r.Type == Understanding.Condition && r.Second < Propositions.Count && Propositions[r.Second].User == user)
            || Relations.Any(r => r.Type == Understanding.Overlap && Propositions[r.First].User == user && !Propositions[r.Second].IsAction);
    }

    private const string Name = "1PGM-IIC-V1.0-I01";
    private readonly ControllerApi api;
    private readonly int module;
    private readonly SemaphoreSlim one = new(1, 1);
    private readonly string folder;
    private int sentences;

    public OrderReader(string repo, ILanguageModel model)
    {
        folder = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "mmm-interpretation", Guid.NewGuid().ToString("N"))).FullName;
        File.Copy(Path.Combine(repo, "AIMs", "AMDs", Name + ".json"), Path.Combine(folder, Name + ".json"));
        File.WriteAllText(Path.Combine(folder, "settings.json"), "{}");
        api = new ControllerApi(folder, Path.Combine(folder, "settings.json"), store => new PgmProvider(store, model));
        var error = api.StartFlow(Name, out module);
        if (error != AifError.OK) throw new InvalidOperationException($"Interpretation in Context did not start: {error} {api.StartRefusal}");
    }

    // Null when the Module gives nothing in time.
    public async Task<Reading?> ReadAsync(string sentence, string speaker, IEnumerable<string> users, string to = "")
    {
        await one.WaitAsync();
        try
        {
            var id = $"t-{++sentences}";
            var context = new JsonObject { ["Header"] = "PGM-CXD-V1.0", ["DescrMetadata"] = InterpretationAim.UsersMark + string.Join(", ", users) + InterpretationAim.ToMark + to };
            var tdo = new JsonObject { ["Header"] = "MMC-TDO-V2.5", ["TextDescriptorsObjectID"] = id, ["TextDescriptorsData"] = new JsonArray(new JsonObject { ["Data"] = sentence }) };
            return await Task.Run(() =>
            {
                Given("PGM-CXD-V1.0", context.ToJsonString()); Given("string", JsonValue.Create(speaker).ToJsonString()); Given("MMC-TDO-V2.5", tdo.ToJsonString());
                if (Data(Understanding.ActType) is not JsonObject act) return null;
                return Of(act, Data(Understanding.PropositionType) as JsonArray, Data(Understanding.RelationType) as JsonObject);
            });
        }
        finally { one.Release(); }

        void Given(string type, string json) { if (api.InputWrite(module, type, 1, json, 5000) is var e && e != AifError.OK) throw new InvalidOperationException($"Interpretation in Context did not take {type}: {e}"); }
        JsonNode? Data(string type) => api.OutputRead(module, type, 1, 60000) is { Error: AifError.OK, Json: { } json } ? JsonNode.Parse(json) : null;
    }

    private static Reading Of(JsonObject act, JsonArray? propositions, JsonObject? relations)
    {
        var ids = new List<string>(); var said = new List<Said>();
        foreach (var p in (propositions ?? []).OfType<JsonObject>())
        {
            var body = (JsonObject)p["Proposition"]!;
            ids.Add((string)p["PropositionID"]!);
            said.Add(new((string?)body["Subject"] ?? "", (string?)body["PredicateCategory"] == "Action", (string?)body["Object"] ?? "", (string?)body["Target"] ?? "", (string?)body["Polarity"] == "negative", (string?)p["DescrMetadata"] ?? ""));
        }
        var links = (relations?["Relations"] as JsonArray ?? []).OfType<JsonObject>().Select(r => new Relation((string)r["type"]!, ids.IndexOf((string)r["arguments"]![0]!["contentRef"]!), ids.IndexOf((string)r["arguments"]![1]!["contentRef"]!))).ToList();
        var to = (act["DialogueActs"]![0]!["addresseeRefs"] as JsonArray ?? []).Select(x => (string)x!).Where(x => x != Understanding.Nobody).ToList();
        return new(Understanding.FunctionOf(act) ?? "inform", to, said, links);
    }

    public void Dispose()
    {
        api.StopFlow(module); api.Dispose();
        try { Directory.Delete(folder, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }
}
