using System.Text.Json.Nodes;
using Mpai.Aif.Api;
using Mpai.Aih;
using Mpai.Aih.FlFall;
using Mpai.Aih.Hsp;

// A ROUND OF FEDERATED LEARNING (AIH-HSP V1.1), as the Health Back End's User Agent runs it:  Mpai.Aih.Round <root> <health folder>
// <health folder> holds round.json (who joined: the data set and the End User each chose; read only), and receives fall-model.json (the Back End's network, from which the
// next round starts) and result.json. The round is two workflows: Round.orch (Health Federated Learning) and, once for each Front End, Train.orch (the AIM that wraps the
// network). This program only carries Data between their Ports; the learning is done by the AIMs.
// NOT DONE HERE, and said so: the Front Ends run on this machine, without the registration, the trust between Controllers, the licences and the upload of the AIM to the
// MPAI Store that AIH-HSP V1.1 has (the tests AihFirstSliceTests and AihModelAimTests run those).
var root = Path.GetFullPath(args[0]);
var state = Path.GetFullPath(args[1]);
var amds = Path.Combine(root, "AIMs", "AMDs");
var started = DateTime.UtcNow;

var joins = (JsonNode.Parse(File.ReadAllText(Path.Combine(state, "round.json")))!["Joins"] as JsonArray ?? []).OfType<JsonObject>()
    .Select(j => (Set: (string)j["Dataset"]!, User: (string)j["EndUser"]!)).ToList();
if (joins.Count == 0) throw new InvalidOperationException("Nobody has joined the round.");

// the Back End's network: the one the last round made, else the initial one (it has learned nothing; the same as PublishFall's)
var modelFile = Path.Combine(state, "fall-model.json");
if (!File.Exists(modelFile))
    File.WriteAllText(modelFile, new JsonObject
    {
        ["Header"] = "AIP-MLO-V1.0", ["MLModelObjectID"] = "fall-0",
        ["MLModelData"] = new JsonArray(new JsonObject { ["Data"] = Convert.ToBase64String(Mlp.Init(new Random(20261218)).SelectMany(BitConverter.GetBytes).ToArray()) }),
        ["DescrMetadata"] = "The initial fall detection network (32-256-128-64-1): it has learned nothing."
    }.ToJsonString());
var downloaded = File.ReadAllText(modelFile);                       // every Front End of the round starts from this one

var work = Path.Combine(state, "work");
Directory.CreateDirectory(work);
var settings = Path.Combine(work, "aim-settings.json");
File.WriteAllText(settings, new JsonObject { ["1AIH-HFL-V1.1-I01"] = new JsonObject { ["Method"] = "Distill", ["ModelPath"] = modelFile } }.ToJsonString());
ControllerApi Controller() => new(amds, settings, store => new AihProvider(store));

static JsonObject Learn(JsonArray items) => new()
{
    ["Header"] = "AIH-FDL-V1.1", ["FederatedLearnID"] = AihJson.NewId("fdl"), ["FederatedLearnTime"] = AihJson.Time(), ["FederatedLearnData"] = items
};
static string Take(ModuleSession s, string device, int seconds, string what) =>
    s.Receive(device, seconds * 1000) ?? throw new TimeoutException($"{what}: nothing came in {seconds} s.");

var windows = 0;
string? made = null;
using (var backEnd = new ModuleSession(Controller(), Path.Combine(root, "Apps", "AIH", "HBE", "Round.orch"), Path.Combine(work, "hbe"), null,
           ("LearnIn", "AIH-FDL-V1.1"), ("RequestOut", ""), ("ModelOut", "")))
{
    backEnd.Start();
    var ids = joins.Select((_, i) => $"hfe-{i + 1}").ToList();
    backEnd.Send("LearnIn", Learn(new JsonArray(ids.Select(id => (JsonNode)new JsonObject { ["Request"] = new JsonObject { ["HFEID"] = id, ["PreLearnNNModelID"] = "fall" } }).ToArray())).ToJsonString());
    foreach (var id in ids) Take(backEnd, "RequestOut", 60, "the request of " + id);

    for (var i = 0; i < joins.Count; i++)
    {
        var (set, user) = joins[i];
        var (data, n) = AihData(set, user, ids[i]);
        string trained;
        using (var frontEnd = new ModuleSession(Controller(), Path.Combine(root, "Apps", "AIH", "HFE", "Train.orch"), Path.Combine(work, ids[i]), null,
                   ("ModelIn", "AIP-MLO-V1.0"), ("DataIn", "AIH-AHD-V1.1"), ("DataOut", ""), ("ModelOut", "")))
        {
            frontEnd.Start();
            frontEnd.Send("ModelIn", downloaded);
            frontEnd.Send("DataIn", data);
            trained = Take(frontEnd, "ModelOut", 300, "the training of " + ids[i]);
        }
        backEnd.Send("LearnIn", Learn(new JsonArray(new JsonObject { ["Response"] = new JsonObject { ["AIHDataID"] = "aih-" + ids[i], ["PostLearnNNModel"] = JsonNode.Parse(trained) } })).ToJsonString());
        made = Take(backEnd, "ModelOut", 300, "what the Back End learned from " + ids[i]);
        windows += n;
        Console.WriteLine($"{ids[i]}: {n} windows of {set}; the Back End learned from its network.");
    }
}

File.WriteAllText(modelFile + ".new", made!);
File.Move(modelFile + ".new", modelFile, true);
var before = File.Exists(Path.Combine(state, "result.json")) ? (int?)JsonNode.Parse(File.ReadAllText(Path.Combine(state, "result.json")))!["rounds"] ?? 0 : 0;
File.WriteAllText(Path.Combine(state, "result.json"), new JsonObject
{
    ["finished"] = DateTime.UtcNow.ToString("o"), ["rounds"] = before + 1, ["frontEnds"] = joins.Count, ["windows"] = windows,
    ["seconds"] = (int)(DateTime.UtcNow - started).TotalSeconds
}.ToJsonString());
return 0;

// The labelled windows of one End User of the repository, as AIH Data: each Data item is a label and 32 features (32-bit floats).
(string Json, int Windows) AihData(string set, string user, string hfe)
{
    var items = new JsonArray();
    foreach (var line in File.ReadLines(Path.Combine(root, "Test", "Data", "Fall", Path.GetFileName(set) + "-windows.csv")).Skip(1))
    {
        var c = line.Split(',');
        if (c.Length < 36 || c[0] != user) continue;
        var values = c.Skip(3).Take(33).Select(v => float.Parse(v, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
        items.Add((JsonNode)new JsonObject { ["Data"] = Convert.ToBase64String(values.SelectMany(BitConverter.GetBytes).ToArray()) });
    }
    if (items.Count == 0) throw new InvalidOperationException($"The repository has no window of End User {user} of {set}.");
    var n = items.Count;
    return (new JsonObject
    {
        ["Header"] = AihJson.AihData, ["AIHDataID"] = "aih-" + hfe, ["AIHDataTime"] = AihJson.Time(), ["UserID"] = hfe,
        ["AIHData"] = new JsonObject { ["HealthData"] = new JsonObject { ["HealthDataData"] = items } }
    }.ToJsonString(), n);
}
