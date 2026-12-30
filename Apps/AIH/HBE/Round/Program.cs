using System.Text.Json.Nodes;
using Mpai.Aif.Api;
using Mpai.Aih;
using Mpai.Aih.FlFall;
using Mpai.Aih.Hsp;
using Mpai.Aih.Nnm;
using AIF.Store;

// A ROUND OF FEDERATED LEARNING (AIH-HSP V1.1), as the Health Back End's User Agent runs it:  Mpai.Aih.Round <root> <health folder> [<back end folder>]
// <back end folder> holds who the Back End is in the MPAI Store (implementer.json) and its key (back-end.key): with it, the network of the round is uploaded as a new AIH-FAD.
// <health folder> holds round.json (who joined: the data set and the End User each chose; read only), and receives fall-model.json (the Back End's network, from which the
// next round starts) and result.json. The round is two workflows: Round.orch (Health Federated Learning) and, once for each Front End, Train.orch (the AIM that wraps the
// network). This program only carries Data between their Ports; the learning is done by the AIMs.
// NOT DONE HERE, and said so: the Front Ends run on this machine, without the registration, the trust between Controllers and the licences that AIH-HSP V1.1 has (the tests AihFirstSliceTests and AihModelAimTests run those).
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
void Settings(int seed) => File.WriteAllText(settings, new JsonObject { ["1AIH-HFL-V1.1-I01"] = new JsonObject
    { ["Method"] = "Distill", ["ModelPath"] = Path.Combine(work, "current.json"), ["Seed"] = seed.ToString() } }.ToJsonString());
Settings(65537);
ControllerApi Controller() => new(amds, settings, store => new AihProvider(store));

static JsonObject Learn(JsonArray items) => new()
{
    ["Header"] = "AIH-FDL-V1.1", ["FederatedLearnID"] = AihJson.NewId("fdl"), ["FederatedLearnTime"] = AihJson.Time(), ["FederatedLearnData"] = items
};
static string Take(ModuleSession s, string device, int seconds, string what) =>
    s.Receive(device, seconds * 1000) ?? throw new TimeoutException($"{what}: nothing came in {seconds} s.");

// ONE RUN OF A MODULE FOR EACH RESULT. Both Modules are one AIM that is not Continuous, and only the first result at an output can be read from a running one: so
// the Back End's Module is started for each network that arrives (from the network it made last), and the measure for each End User.
// THE FEDERATION AS IN THE TESTS OF M3306 (Test\FlFall): 25 rounds; in each, every Front End trains from the network the Back End has at the start of the round, and the
// trained networks arrive one at a time in random order, each the teacher of the Back End's network on made-up inputs of its own.
const int Rounds = 25;
var windows = 0;
string? made = downloaded;
var current = Path.Combine(work, "current.json");              // the Back End's network as the federation goes on
File.WriteAllText(current, downloaded);
var earlier = File.Exists(Path.Combine(state, "result.json")) ? (int?)JsonNode.Parse(File.ReadAllText(Path.Combine(state, "result.json")))!["rounds"] ?? 0 : 0;
var order = new Random(1009 + earlier);
var frontEnds = joins.Select((j, i) => (Id: $"hfe-{i + 1}", j.Set, j.User)).Select(f => { var (data, n) = AihData(f.Set, f.User, f.Id); windows += n; return (f.Id, f.Set, Data: data, Windows: n); }).ToList();
foreach (var f in frontEnds) Console.WriteLine($"{f.Id}: {f.Windows} windows of {f.Set}.");
for (var r = 0; r < Rounds; r++)
{
    var start = made!;
    var sent = new string[frontEnds.Count];
    for (var i = 0; i < frontEnds.Count; i++)
    {
        var f = frontEnds[i];
        using var frontEnd = new ModuleSession(Controller(), Path.Combine(root, "Apps", "AIH", "HFE", "Train.orch"), Path.Combine(work, f.Id), null,
            ("ModelIn", "AIP-MLO-V1.0"), ("DataIn", "AIH-AHD-V1.1"), ("DataOut", ""), ("ModelOut", ""));
        frontEnd.Start();
        frontEnd.Send("ModelIn", start);
        frontEnd.Send("DataIn", f.Data);
        sent[i] = Take(frontEnd, "ModelOut", 600, "the training of " + f.Id);
    }
    foreach (var i in Enumerable.Range(0, frontEnds.Count).OrderBy(_ => order.Next()))
    {
        var id = frontEnds[i].Id;
        Settings(65537 * (earlier + r + 1) + 257 + i);
        using var backEnd = new ModuleSession(Controller(), Path.Combine(root, "Apps", "AIH", "HBE", "Round.orch"), Path.Combine(work, "hbe"), null,
            ("LearnIn", "AIH-FDL-V1.1"), ("RequestOut", ""), ("ModelOut", ""));
        backEnd.Start();
        backEnd.Send("LearnIn", Learn(new JsonArray(new JsonObject { ["Request"] = new JsonObject { ["HFEID"] = id, ["PreLearnNNModelID"] = "fall" } })).ToJsonString());
        Take(backEnd, "RequestOut", 60, "the request of " + id);
        backEnd.Send("LearnIn", Learn(new JsonArray(new JsonObject { ["Response"] = new JsonObject { ["AIHDataID"] = "aih-" + id, ["PostLearnNNModel"] = JsonNode.Parse(sent[i]) } })).ToJsonString());
        made = Take(backEnd, "ModelOut", 600, "what the Back End learned from " + id);
        File.WriteAllText(current, made);
    }
    Console.WriteLine($"{DateTime.Now:HH:mm:ss} round {r + 1} of {Rounds} done.");
}

// HOW WELL IT DETECTS FALLS, before and after the round: the same AIM, set to measure and not to learn, on the End Users of the repository who did not join. Their data
// only measure; nothing is learned from them.
var joined = joins.Select(j => (j.Set, j.User)).ToHashSet();
var others = joins.Select(j => j.Set).Distinct().SelectMany(set => Windows(set).Select(u => (Set: set, User: u))).Where(u => !joined.Contains((u.Set, u.User))).ToList();
var measuring = Path.Combine(work, "measure-settings.json");
File.WriteAllText(measuring, new JsonObject { ["1AIH-NNM-V1.1-I01"] = new JsonObject { ["Measure"] = "true" } }.ToJsonString());
JsonObject Measure(string network, string name)
{
    var sum = new JsonObject { ["falls"] = 0, ["found"] = 0, ["others"] = 0, ["alarms"] = 0 };
    foreach (var (set, user) in others)
    {
        using var session = new ModuleSession(new ControllerApi(amds, measuring, store => new AihProvider(store)), Path.Combine(root, "Apps", "AIH", "HFE", "Train.orch"),
            Path.Combine(work, name), null, ("ModelIn", "AIP-MLO-V1.0"), ("DataIn", "AIH-AHD-V1.1"), ("DataOut", ""), ("ModelOut", ""));
        session.Start();
        session.Send("ModelIn", network);
        session.Send("DataIn", AihData(set, user, name).Json);
        var counts = JsonNode.Parse((string)JsonNode.Parse(Take(session, "ModelOut", 120, $"the measure on End User {user} of {set}"))!["DescrMetadata"]!)!;
        foreach (var key in new[] { "falls", "found", "others", "alarms" }) sum[key] = (int)sum[key]! + (int)counts[key]!;
    }
    return sum;
}
var measuredBefore = Measure(downloaded, "before");
var measuredAfter = Measure(made!, "after");
Console.WriteLine($"Measured on {others.Count} End Users who did not join: before {measuredBefore.ToJsonString()}, after {measuredAfter.ToJsonString()}.");

// THE NEW NETWORK HAS AN ID OF ITS OWN (AIH-FAD: no network without an ID)
var backEndFolder = args.Length > 2 ? Path.GetFullPath(args[2]) : null;
var implementerFile = backEndFolder is null ? null : Path.Combine(backEndFolder, "implementer.json");
var implementer = implementerFile is not null && File.Exists(implementerFile) ? (string?)JsonNode.Parse(File.ReadAllText(implementerFile))!["implementerId"] : null;
var network = JsonNode.Parse(made!)!.AsObject();
network["MLModelObjectID"] = $"{implementer ?? "hbe"}-fall-{DateTime.UtcNow:yyyyMMddHHmmss}";
made = network.ToJsonString();

File.WriteAllText(modelFile + ".new", made!);
File.Move(modelFile + ".new", modelFile, true);
// THE UPLOAD (2026-12-30): a new AIH-FAD wrapping the network, submitted to the MPAI Store under the Back End's signature. A Store that refuses it, or does not answer,
// does not lose the round: the network is kept, and the result says why it was not uploaded.
string? uploaded = null, notUploaded = null;
try
{
    if (implementer is null) throw new InvalidOperationException("This machine holds no registration of the Back End in the MPAI Store.");
    var store = Environment.GetEnvironmentVariable("THL_STORE_URL") ?? "http://127.0.0.1:5020";
    var publisher = new ModelAimPublisher(store, implementer, ImplementerKey.LoadOrCreate(Path.Combine(backEndFolder!, "back-end.key")),
        Path.Combine(backEndFolder!, "implementations", "fad")) { AimType = ModelAimPublisher.FallType };
    uploaded = publisher.Upload(network.DeepClone().AsObject(), null,
        $"Fall detection. It says, for windows of movement data, whether a fall happened. It wraps the Neural Network Model {network["MLModelObjectID"]}, made by federated learning with {joins.Count} Front Ends.");
    Console.WriteLine($"Uploaded to the MPAI Store: {uploaded}.");
}
catch (Exception e) { notUploaded = e.Message; Console.WriteLine("Not uploaded to the MPAI Store: " + e); }

File.WriteAllText(Path.Combine(state, "result.json"), new JsonObject
{
    ["aim"] = uploaded, ["notUploaded"] = notUploaded,
    ["finished"] = DateTime.UtcNow.ToString("o"), ["rounds"] = earlier + Rounds, ["frontEnds"] = joins.Count, ["windows"] = windows,
    ["seconds"] = (int)(DateTime.UtcNow - started).TotalSeconds,
    ["testUsers"] = others.Count, ["before"] = measuredBefore, ["after"] = measuredAfter
}.ToJsonString());
return 0;

// the End Users of a data set of the repository
IEnumerable<string> Windows(string set) =>
    File.ReadLines(Path.Combine(root, "Test", "Data", "Fall", Path.GetFileName(set) + "-windows.csv")).Skip(1).Select(l => l[..l.IndexOf(',')]).Distinct().ToList();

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
