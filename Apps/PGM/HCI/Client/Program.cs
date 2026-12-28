using System.Text.Json.Nodes;

using AIF.Controller;
using AIF.Store;
using Mpai.Aif.Api;
using Mpai.Cav.Ams;
using Mpai.Cav.Map;
using Mpai.Pgm;

// CAV PASSENGER (PGM), first version (2026-12-28): the Module PGM-HCI and the AIM PGM-RSP, each started by a Controller; this program carries the AMS-HCI Messages between them and the
// Domain Requests of RSP to HCI's Domain Access, and stands for what the CAV does not yet give here: where it is on its map (Full Environment Descriptors, the start of a segment).
// What the passenger says is typed; the sentences given as arguments are said first. --trace shows every output of the Module.
const string Hci = "1PGM-HCI-V1.0-I01", Rsp = "1PGM-AMS-V1.0-I01";
var trace = args.Contains("--trace");
var repo = AppContext.BaseDirectory;
while (!Directory.Exists(Path.Combine(repo, "AIMs", "AMDs"))) repo = Path.GetDirectoryName(repo.TrimEnd('\\', '/')) ?? throw new InvalidOperationException("not inside the repository");
var amds = Path.Combine(repo, "AIMs", "AMDs");

var map = RoadMap.Grid(1).Named(new Dictionary<string, string> { ["W22"] = "Cafe", ["W20"] = "Theatre", ["W02"] = "Stadium", ["W00"] = "Library" });
var places = map.WayPoints.Where(w => w.Name is { Length: > 0 }).Select(w => w.Name!).ToList();
Console.WriteLine("Places on the map: " + string.Join(", ", places));

var folder = Path.Combine(Path.GetTempPath(), "pgm-hci-app");
foreach (var (domain, version, file) in new[] { ("AUTO", "V0.1", "automobile.vocabulary.json"), ("MMM4", "V3.0", "mmm.vocabulary.json") })
    File.Copy(Path.Combine(repo, "Services", "ontologies", domain, version, file), Path.Combine(Directory.CreateDirectory(Path.Combine(folder, "ontologies", domain, version)).FullName, file), true);
var settings = Path.Combine(folder, "settings.json");
File.WriteAllText(settings, new JsonObject
{
    // what HCI may do: sending messages included (to the passenger and to the AMS)
    ["1PGM-AUC-V1.0-I01"] = new JsonObject { [AucAim.RightsSetting] = Path.Combine(repo, "Apps", "PGM", "HCI", "rights.json") },
    // a ride request goes to the Autonomous Motion Subsystem as a message
    ["1PGM-IIC-V1.0-I01"] = new JsonObject { [Ride.ProcessSetting] = "AMS" },
    ["1PGM-RBA-V1.0-I01"] = new JsonObject { [Ride.ProcessSetting] = "AMS" },
    ["1PGM-EXE-V1.0-I01"] = new JsonObject { [ExeAim.ProcessesSetting] = "AMS" },
    ["1PGM-DAC-V1.0-I01"] = new JsonObject { [DacAim.OntologiesSetting] = Path.Combine(folder, "ontologies") },
    ["1PGM-PLN-V1.0-I01"] = new JsonObject { [PlnAim.KnowledgeSetting] = Path.Combine(repo, "Services", "ontologies", "AUTO", "V0.1", "planning"), [Ride.ProcessSetting] = "AMS" }
}.ToJsonString());

var model = new OllamaModel("llama3.2:3b") { KeepAlive = "30m" };
using var hci = new ControllerApi(amds, settings, store => new PgmProvider(store, model));
using var ams = new ControllerApi(amds, settings, new AmsProvider());
if (hci.StartFlow(Hci, out var h) is var a && a != AifError.OK) { Console.WriteLine($"{Hci} did not start: {a}"); return 1; }
if (ams.StartFlow(Rsp, out var r) is var b && b != AifError.OK) { Console.WriteLine($"{Rsp} did not start: {b}"); return 1; }
Console.WriteLine($"Started {Hci} and {Rsp}.");

void Write(ControllerApi api, int id, string type, JsonNode data)
{
    var written = api.InputWrite(id, type, 1, data.ToJsonString(), 5000);
    if (written != AifError.OK) Console.WriteLine($"  NOT WRITTEN to {(api == hci ? "HCI" : "RSP")} {type}: {written}");
    else if (trace) Console.WriteLine($"  -> {(api == hci ? "HCI" : "RSP")} {type}");
}

var first = map.Segments[0];
JsonObject Where() => new()
{
    ["Header"] = "CAV-FED-V2.0", ["FullEnvironmentDescriptorsTime"] = PgmAim.Time(),
    ["EgoPlacement"] = new JsonObject { ["SegmentID"] = first.Id, ["Along"] = 0 }
};
Write(ams, r, "OSD-BOO-V1.5", JsonNode.Parse(map.ToOfflineMapObject(0))!);
Write(ams, r, "CAV-FED-V2.0", Where());

JsonObject Relation(string s, string relation, string o) => new() { ["Relation"] = new JsonObject { ["Subject"] = s, ["Relation"] = relation, ["Object"] = o } };
const string Mmm = "https://ontologies.mpai.community/MMM4/V3.0/mmm#", Auto = "https://ontologies.mpai.community/AUTO/V0.1/automobile#";
JsonObject State() => new()
{
    ["Header"] = "MMC-STT-V2.5", ["MInstance"] = "MI1", ["UEnvironment"] = "UE1", ["SessionID"] = "s1", ["StateID"] = PgmAim.NewId("state"),
    ["Relations"] = new JsonArray(Relation("CAV", Mmm + "serves", "passenger"), Relation("passenger", Auto + "aboard", "CAV"), Relation("CAV", Auto + "stopped", ""))
};
Write(hci, h, "MMC-DKN-V2.5", new JsonObject
{
    ["Header"] = "MMC-DKN-V2.5", ["DomainKnowledgeID"] = "CAV-1", ["Domain"] = "A connected autonomous vehicle and its one passenger.",
    ["Items"] = new JsonArray(map.WayPoints.Where(w => w.Name is { Length: > 0 }).Select(w => (JsonNode)new JsonObject { ["ItemID"] = w.Id, ["Name"] = w.Name, ["Reference"] = w.Id, ["Text"] = $"{w.Name} is a place the CAV can take the passenger to." }).ToArray())
});

var turn = 0;
void Say(string words)
{
    turn++;
    Console.WriteLine($"\nPassenger: {words}");
    var tdo = new JsonObject
    {
        ["Header"] = "MMC-TDO-V2.5", ["TextDescriptorsObjectID"] = $"t-{turn}", ["MInstanceID"] = "MI1", ["UEnvironmentID"] = "UE1",
        ["TextDescriptorsData"] = new JsonArray(new JsonObject { ["Data"] = words })
    };
    Write(hci, h, "MMC-STT-V2.5", State());
    Write(hci, h, "PGM-HCM-V1.0", new JsonObject
    {
        ["Header"] = "PGM-HCM-V1.0", ["Mode"] = "RQ", ["MInstance"] = "MI1", ["UEnvironment"] = "UE1", ["SessionID"] = "s1",
        ["HumanCommandID"] = $"hc-{turn}", ["HumanCommandTime"] = PgmAim.Time(), ["CommandType"] = "instruct", ["CommandIntent"] = words
    });
    Write(hci, h, "OSD-BTO-V1.5", PgmAim.Text(words));
    Write(hci, h, "string", JsonValue.Create("passenger")!);
    Write(hci, h, "MMC-TDO-V2.5", tdo);
}

void Ask(string words)
{
    var id = PgmAim.NewId("pa");
    Console.WriteLine($"\n(as from HCI) {words}");
    Write(ams, r, "PGM-AHM-V1.0", new JsonObject
    {
        ["Header"] = "PGM-AHM-V1.0", ["AMSHCIMessageID"] = PgmAim.NewId("ahm"), ["AMSHCIMessageTime"] = PgmAim.Time(),
        ["ProcessActions"] = new JsonArray(new JsonObject
        {
            ["Header"] = "MMM-PAC-V3.0", ["MInstanceID"] = "MI1", ["UEnvironmentID"] = "UE1", ["ProcessActionID"] = id,
            ["RQ-Complements"] = new JsonArray(new JsonObject { ["NilItem"] = id },
                new JsonObject { ["WithItem"] = id, ["Item"] = new JsonObject { ["Header"] = "MMM-MSG-V3.0", ["MInstanceID"] = "MI1", ["MessageID"] = id, ["MessageData"] = new JsonArray(new JsonObject { ["MessageData"] = words }) } }),
            ["PAStatus"] = new JsonArray(), ["DescrMetadata"] = "MM-Send"
        })
    });
    Write(ams, r, "CAV-FED-V2.0", Where());
}

// What the two give, until nothing has come for a while.
void Carry(int quietSeconds = 20, int mostSeconds = 120)
{
    var last = DateTime.UtcNow; var start = last;
    while ((DateTime.UtcNow - last).TotalSeconds < quietSeconds && (DateTime.UtcNow - start).TotalSeconds < mostSeconds)
    {
        var any = false;
        foreach (var type in new[] { "PGM-AHM-V1.0", "PGM-DOM-V1.0", "PGM-HCM-V1.0", "MMM-ACT-V3.0", "MMC-WKF-V2.5", "MMM-PAT-V3.0" })
        {
            if (hci.OutputRead(h, type, 1, 0) is not { Error: AifError.OK, Json: { } json }) continue;
            any = true;
            var o = JsonNode.Parse(json)!.AsObject();
            switch (type)
            {
                case "PGM-AHM-V1.0": Console.WriteLine("  HCI -> RSP: " + Told(o)); Write(ams, r, "PGM-AHM-V1.0", o); break;
                case "PGM-DOM-V1.0": Console.WriteLine("  HCI Domain Access -> RSP: resolved " + (o["ResolvedTargets"]?.ToJsonString() ?? "nothing")); Write(ams, r, "PGM-DOM-V1.0", o); break;
                case "MMM-PAT-V3.0":
                    if (AufAim.PortableAvatarIn(o) is JsonObject pav && AUserSpeech(pav) is { Length: > 0 } said) Console.WriteLine("  CAV says: " + said);
                    else if (trace) Console.WriteLine("  HCI Process Actions: " + Short(o));
                    break;
                default: Console.WriteLine($"  HCI {type}: {Short(o)}"); break;
            }
        }
        foreach (var type in new[] { "PGM-AHM-V1.0", "PGM-DOM-V1.0", "CAV-INT-V2.0", "CAV-RTE-V2.0" })
        {
            if (ams.OutputRead(r, type, 1, 0) is not { Error: AifError.OK, Json: { } json }) continue;
            any = true;
            var o = JsonNode.Parse(json)!.AsObject();
            switch (type)
            {
                case "PGM-AHM-V1.0": Console.WriteLine("  RSP -> HCI: " + Told(o)); Write(hci, h, "PGM-AHM-V1.0", o); Write(ams, r, "CAV-FED-V2.0", Where()); break;
                case "PGM-DOM-V1.0": Console.WriteLine("  RSP -> HCI Domain Access: " + o["Targets"]?.ToJsonString()); Write(hci, h, "PGM-DOM-V1.0", o); break;
                case "CAV-RTE-V2.0": Console.WriteLine($"  RSP gives the Route {o["RouteID"]}: {o["RouteSegments"]?.AsArray().Count} segments"); Write(ams, r, "CAV-FED-V2.0", Where()); break;
            }
        }
        if (any) last = DateTime.UtcNow;
        else Thread.Sleep(100);
    }
}

static string Short(JsonObject o) { var s = o.ToJsonString(); return s.Length > 300 ? s[..300] + "..." : s; }
// The words and the status of the Process Actions of an AMS-HCI Message.
static string Told(JsonObject message) => string.Join(" | ", (message["ProcessActions"] as JsonArray ?? []).OfType<JsonObject>().Select(p =>
    $"{p["DescrMetadata"]}" + ((p["PAStatus"] as JsonArray)?.Count > 0 ? " " + p["PAStatus"]!.ToJsonString() : " \"" + string.Join(' ', (p["RQ-Complements"] as JsonArray ?? []).OfType<JsonObject>()
        .SelectMany(c => c["Item"]?["MessageData"] as JsonArray ?? []).Select(d => (string?)d?["MessageData"])) + "\"")));
static string? AUserSpeech(JsonObject pav) =>
    pav["SPOOrSPOID"] is JsonArray { Count: > 0 } speeches && speeches[0] is JsonObject speech ? (string?)speech["DescrMetadata"] : null;

var given = args.Where(x => x != "--trace").ToList();
foreach (var sentence in given)
{
    // "ams:<words>" hands the words to the AMS as the Process Action Request HCI is to send: what is after HCI can be tried on its own.
    if (sentence.StartsWith("ams:", StringComparison.Ordinal)) Ask(sentence[4..]); else Say(sentence);
    Carry();
}
if (given.Count == 0)
    while (true)
    {
        Console.Write("\n> ");
        if (Console.ReadLine() is not { Length: > 0 } line) break;
        Say(line); Carry();
    }
return 0;
