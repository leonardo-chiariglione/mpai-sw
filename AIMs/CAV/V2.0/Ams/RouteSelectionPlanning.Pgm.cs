using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

using AIF.Controller;

using Mpai.Cav.Ess;
using Mpai.Cav.Map;

namespace Mpai.Cav.Ams;

// The messages of PGM-RSP-V1.0: see RouteSelectionPlanning.
public sealed partial class RouteSelectionPlanning
{
    public const string PgmMessageType = "PGM-AHM-V1.0", DomainType = "PGM-DOM-V1.0";

    private string mInstance = "", uEnvironment = "";
    private readonly Dictionary<string, JsonObject> waiting = [];       // Domain Request ID -> the Process Action whose words it asks about

    // The Process Actions of an AMS-HCI Message: what their words ask, or null where nothing is asked yet.
    private async Task<JsonObject?> FromMessage(IAimPorts ports, JsonObject message)
    {
        var items = new JsonArray();
        foreach (var pa in (message["ProcessActions"] as JsonArray ?? []).OfType<JsonObject>())
        {
            if ((pa["PAStatus"] as JsonArray)?.Count > 0) continue;                // a response: nothing is asked
            (mInstance, uEnvironment) = ((string?)pa["MInstanceID"] ?? mInstance, (string?)pa["UEnvironmentID"] ?? uEnvironment);
            var words = Words(pa);
            var found = map is null ? [] : Understand(words);
            if (found.Count > 0) { await Answer(ports, pa, null); foreach (var i in found) items.Add(i.DeepClone()); continue; }
            if (map is null || words.Length == 0) { await Answer(ports, pa, "FaultyReq"); continue; }
            // not a word of the map: Domain Access of HCI is asked what is meant
            var query = $"DOM-RSP{++messages:D4}";
            waiting[query] = pa;
            try
            {
                await ports.WriteAsync(DomainType, 1, new JsonObject
                {
                    ["Header"] = DomainType, ["Mode"] = "RQ", ["MInstance"] = mInstance, ["UEnvironment"] = uEnvironment, ["SessionID"] = "AMS",
                    ["SourceAIM"] = "PGM-RSP-V1.0", ["Subject"] = "planning", ["QueryID"] = query, ["QueryTime"] = EssJson.SimpleTime(query + "-T", DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()),
                    ["Targets"] = new JsonArray(words), ["RequestedOperations"] = new JsonObject { ["ResolveAmbiguities"] = true }
                }.ToJsonString());
            }
            catch (Exception) { waiting.Remove(query); await Answer(ports, pa, "FaultyReq"); }        // no Port to Domain Access
        }
        return items.Count > 0 ? new JsonObject { ["Items"] = items } : null;
    }

    // The Domain Response: the places it names that are places of the map.
    private async Task<JsonObject?> FromDomain(IAimPorts ports, JsonObject response)
    {
        if ((string?)response["RequestID"] is not { } id || !waiting.Remove(id, out var pa)) return null;
        var named = (response["ResolvedTargets"] as JsonArray ?? []).Select(t => (string?)t).OfType<string>().ToList();
        var found = map is null ? [] : named.SelectMany(n => Understand(n + " " + Words(pa))).Where(i => map.WayPoints.Any(w => w.Id == (string?)i["Reference"])).Take(1).ToList();
        await Answer(ports, pa, found.Count > 0 ? null : "FaultyReq");
        return found.Count > 0 ? new JsonObject { ["Items"] = new JsonArray(found.Select(i => (JsonNode)i.DeepClone()).ToArray()) } : null;
    }

    // The words of a Process Action: the text of the Messages it carries.
    private static string Words(JsonObject pa) => string.Join(' ', (pa["RQ-Complements"] as JsonArray ?? []).OfType<JsonObject>()
        .SelectMany(c => c["Item"]?["MessageData"] as JsonArray ?? []).Select(d => (string?)d?["MessageData"]).OfType<string>()).Trim();

    private static bool Says(string words, string phrase) =>
        phrase.Length > 0 && Regex.IsMatch(words, $@"(?<![\p{{L}}\p{{N}}]){Regex.Escape(phrase)}(?![\p{{L}}\p{{N}}])", RegexOptions.IgnoreCase);

    // What the words name, as items with their References: places and Routes proposed (by their names and synonyms), kinds of route, commands.
    private List<JsonObject> Understand(string words)
    {
        var found = new List<JsonObject>();
        void Add(string reference, string itemId = "") => found.Add(new JsonObject { ["ItemID"] = itemId, ["Reference"] = reference, ["Relevance"] = 1.0 });
        foreach (var item in Now()["Items"]!.AsArray().OfType<JsonObject>())
        {
            if ((string?)item["Reference"] is not { } reference) continue;
            var names = new[] { (string?)item["Name"] }.Concat((item["Synonyms"] as JsonArray ?? []).Select(s => (string?)s)).OfType<string>();
            if (!names.Any(n => Says(words, n))) continue;
            Add(reference, (string?)item["ItemID"] ?? "");
            // a Route proposed, named: it is chosen, and driven with nothing more asked
            if (candidates.Any(c => c.Id == reference) && names.Any(n => n.EndsWith(" route", StringComparison.Ordinal) || n.EndsWith(" one", StringComparison.Ordinal)) && Regex.IsMatch(words, @"\b(one|route)\b", RegexOptions.IgnoreCase))
            { Add("HCIMessage.SelectedRouteID"); Add("HCIMessage.RouteCommand:Execute"); }
        }
        foreach (var criterion in RouteCriteria.All)
            if (Says(words, RouteCriteria.Said(criterion)) || RouteCriteria.AlsoSaid(criterion).Any(w => Says(words, w))) Add(CriterionReference + criterion);
        foreach (var (command, phrases) in new (string, string[])[] { ("Stop", ["stop"]), ("Suspend", ["wait", "suspend", "pause"]), ("Resume", ["resume", "go on", "carry on", "continue"]) })
            if (phrases.Any(p => Says(words, p))) Add("HCIMessage.RouteCommand:" + command);
        if (found.Any(i => map!.WayPoints.Any(w => w.Id == (string?)i["Reference"]))) Add("HCIMessage.RequestedRoutes");
        return found;
    }

    // The Response to a Process Action: Ack, or why it is refused.
    private async Task Answer(IAimPorts ports, JsonObject request, string? error)
    {
        var response = (JsonObject)request.DeepClone();
        response["PAStatus"] = new JsonArray(error is null ? new JsonObject { ["Ack"] = "Ack" } : new JsonObject { ["Error"] = error });
        await Send(ports, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), response);
    }

    // What the AMS tells HCI - the Routes proposed, the state of the Route driven - as the words of an MM-Send.
    private async Task TellPgm(IAimPorts ports, long ms, JsonObject amsMessage)
    {
        string Named(string? id) => map!.WayPoints.FirstOrDefault(w => w.Id == id)?.Name ?? id ?? "";
        string words;
        if (amsMessage["RouteList"] is JsonArray list)
            words = list.Count == 0 ? $"There is no route to the {Named(destination)}."
                : string.Join(' ', candidates.Select((c, i) => (string?)RouteItem(c.Id, i, Named(destination), c.Segments.Sum(s => map!.Length(s)), map!.TravelTime(c.Segments), criteriaOf.GetValueOrDefault(c.Id))["Text"])) + (note is null ? "" : " " + note);
        else if ((string?)amsMessage["RouteStatus"]?["Status"] is { } state)
            words = (string)StateItem(state, Named(destination), routeId)["Text"]!;
        else return;
        words = Regex.Replace(words, @"Route RTE\d+, proposed", "A route");
        var id = $"PA-RSP{++messages:D4}";
        await Send(ports, ms, new JsonObject
        {
            ["Header"] = "MMM-PAC-V3.0", ["MInstanceID"] = mInstance, ["UEnvironmentID"] = uEnvironment, ["ProcessActionID"] = id, ["ProcessActionTime"] = EssJson.SimpleTime(id + "-T", ms),
            ["RQ-Complements"] = new JsonArray(
                new JsonObject { ["NilItem"] = id },
                new JsonObject { ["WithItem"] = id, ["Item"] = new JsonObject { ["Header"] = "MMM-MSG-V3.0", ["MInstanceID"] = mInstance, ["MessageID"] = id + "-M", ["MessageData"] = new JsonArray(new JsonObject { ["MessageData"] = words }) } }),
            ["PAStatus"] = new JsonArray(), ["DescrMetadata"] = "MM-Send"
        });
    }

    private async Task Send(IAimPorts ports, long ms, JsonObject processAction)
    {
        var id = $"AHM-A{++messages:D4}";
        await ports.WriteAsync(PgmMessageType, 1, new JsonObject
        {
            ["Header"] = PgmMessageType, ["AMSHCIMessageID"] = id, ["AMSHCIMessageTime"] = EssJson.SimpleTime(id + "-T", ms),
            ["ProcessActions"] = new JsonArray(processAction)
        }.ToJsonString());
    }
}
