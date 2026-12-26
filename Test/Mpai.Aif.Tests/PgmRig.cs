using System.Text.Json;
using System.Text.Json.Nodes;

using AIF.Controller;
using AIF.Store;

using Mpai.Pgm;

namespace Mpai.Aif.Tests;

// THE RIG OF THE FIRST SLICE OF PGM-AUA: the AIMs of the slice made by the provider from their L3s, the schemas of their Data Types (found by the Header), and a router that applies the
// Topology of the A-User Module (1PGM-ATU-V1.0-I01) to the Messages the AIMs give.
internal sealed class PgmRig
{
    public const string Module = "1PGM-ATU-V1.0-I01";
    public const string Pdx = "1PAF-PDX-V1.6-I01";

    public static readonly string[] SliceAims =
    [
        "1PGM-AUC-V1.0-I01", "1PGM-CXT-V1.0-I01", "1PGM-IPD-V1.0-I01", "1PGM-PCX-V1.0-I01", "1PGM-PPF-V1.0-I01", "1PGM-BKN-V1.0-I01", "1PGM-DAC-V1.0-I01", "1PGM-USR-V1.0-I01", "1PGM-PAL-V1.0-I01", "1PGM-AUF-V1.0-I01", "1PGM-IIC-V1.0-I01", "1PGM-PLN-V1.0-I01", "1PGM-STG-V1.0-I01", "1PGM-RBA-V1.0-I01", "1PGM-EXE-V1.0-I01", "1PGM-HRM-V1.0-I01", "1PGM-WHR-V1.0-I01", Pdx
    ];

    // ---- the schemas, by Header -----------------------------------------------------------------------------------------------------------------

    private static readonly Lazy<Dictionary<string, Json.Schema.JsonSchema>> ByHeader = new(() =>
    {
        var all = AIF.Metadata.PublishedSchemas.At(Repository.Schemas);
        var map = new Dictionary<string, Json.Schema.JsonSchema>();
        foreach (var (header, file) in new[] { ("MMC-TEE-V2.5", "TimeEventExpression.json"), ("MMC-SRD-V2.5", "SemanticRelationsInDiscourse.json") })
            map[header] = Json.Schema.JsonSchema.FromText(File.ReadAllText(Path.Combine(Repository.Root, "Test", "Mpai.Aif.Tests", "schemas-mmc", file)));
        foreach (var (path, schema) in all)
        {
            // the Data Types, not the wrappers; and the Process Actions of MMM-TEC (actions\, N-56: the Process Actions a Rights names)
            if (!(path.Contains(Path.DirectorySeparatorChar + "data" + Path.DirectorySeparatorChar) || path.Contains(Path.DirectorySeparatorChar + "actions" + Path.DirectorySeparatorChar))
                || Path.GetFileName(path).StartsWith("Any")) continue;
            JsonNode? node;
            try { node = JsonNode.Parse(File.ReadAllText(path)); } catch { continue; }
            foreach (var candidate in new[] { node }.Concat(node?["allOf"] as JsonArray ?? []))
                if ((string?)candidate?["properties"]?["Header"]?["const"] is { } header && !map.ContainsKey(header))
                    map[header] = schema;
        }
        return map;
    });

    // "valid", or why not. A Data of a Data Type without a schema (the string of the Avatar ID) is not judged.
    public static string Check(JsonNode data)
    {
        if (data is not JsonObject o || (string?)o["Header"] is not { } header) return "valid";
        if (!ByHeader.Value.TryGetValue(header, out var schema)) return $"no schema for {header}";
        using var doc = JsonDocument.Parse(data.ToJsonString());
        Json.Schema.EvaluationResults r;
        lock (AIF.Metadata.PublishedSchemas.Lock)
            r = schema.Evaluate(doc.RootElement, new Json.Schema.EvaluationOptions { OutputFormat = Json.Schema.OutputFormat.List });
        if (r.IsValid) return "valid";
        var errors = r.Details.Where(d => d.Errors is { Count: > 0 }).Take(3).Select(d => $"{d.InstanceLocation}: {d.Errors!.First().Value}");
        return $"{header} not valid: " + string.Join("; ", errors);
    }

    // ---- the AIMs -------------------------------------------------------------------------------------------------------------------------------

    public AmdStore Store { get; }
    public Dictionary<string, IAimProcessor> Aims { get; } = new();
    public Dictionary<string, AimPortReader> Readers { get; } = new();

    // Every Data the router delivered to an AIM or took from one, with its verdict: what the faithfulness tests read.
    public List<(string Aim, string Direction, string DataType, string Verdict)> Seen { get; } = new();

    // What left the Module's boundary, by Data Type.
    public List<(string DataType, JsonNode Data)> Boundary { get; } = new();

    // Outputs the Topology does not connect to anything (the Ports PAF-PDX declares that the A-User Module leaves unconnected): given and not delivered.
    public List<(string Aim, string DataType)> Unconnected { get; } = new();

    private readonly List<(string OutAim, string DataType, string InAim, int? OutPort, int? InPort)> _topology = new();

    public PgmRig(ILanguageModel model, ISpeechRecogniser? recogniser = null, IReadOnlyDictionary<string, string>? settings = null, bool takesOrders = false)
    {
        Store = new AmdStore(Repository.Amds);
        Store.Scan();
        var provider = new PgmProvider(Store, model, recogniser);
        settings ??= new Dictionary<string, string>();
        if (!takesOrders && !settings.ContainsKey(InterpretationAim.FixedOrdersSetting)) settings = new Dictionary<string, string>(settings) { [InterpretationAim.FixedOrdersSetting] = "0" };
        // PGM_ORDERS_PLAN=1: the orders go through Planning (Bkn.Orders=Plan), to try the door App on the path of the MMM A-User.
        if (Environment.GetEnvironmentVariable("PGM_ORDERS_PLAN") == "1") settings = new Dictionary<string, string>(settings) { [BknAim.OrdersSetting] = BknAim.PlanOrders };
        foreach (var aim in SliceAims)
        {
            Readers[aim] = AimPortReader.Load(Store, aim);
            Aims[aim] = aim == Pdx ? new Mpai.Paf.Pdx.PdxAimProcessor(aim, Readers[aim])
                : provider.Make(aim, settings);
        }
        _topology.AddRange(Connections(Module).Select(c => (c.From.Aim, c.From.DataType, c.To.Aim, (int?)c.From.Port, (int?)c.To.Port)));
    }

    private readonly record struct End(string Aim, string DataType, int Port);

    // The connections of a composite, those of the composites it holds followed to the AIMs at their ends: "" is the composite's own boundary.
    private static List<(End From, End To)> Connections(string composite)
    {
        var amd = JsonNode.Parse(File.ReadAllText(Path.Combine(Repository.Amds, composite + ".json")))!;
        static End Read(JsonNode e) => new((string)e["AIMInstID"]!, (string)e["DataType"]!, (int?)e["PortNumber"] ?? 1);
        var here = amd["Topology"]!.AsArray().Select(t => (From: Read(t!["Output"]!), To: Read(t["Input"]!))).ToList();
        var nested = here.SelectMany(c => new[] { c.From.Aim, c.To.Aim }).Distinct().Where(a => a.Length > 0 && Nested.Contains(a)).ToDictionary(a => a, Connections);

        List<End> Sinks(End to) => !nested.TryGetValue(to.Aim, out var inside) ? [to]
            : inside.Where(c => c.From == new End("", to.DataType, to.Port)).Select(c => c.To).ToList();
        var result = new List<(End, End)>();
        foreach (var (from, to) in here)
            foreach (var source in !nested.TryGetValue(from.Aim, out var inner) ? [from] : inner.Where(c => c.To == new End("", from.DataType, from.Port)).Select(c => c.From).ToList())
                foreach (var sink in Sinks(to)) result.Add((source, sink));
        foreach (var inside in nested.Values) result.AddRange(inside.Where(c => c.From.Aim.Length > 0 && c.To.Aim.Length > 0));
        return result;
    }

    private static readonly string[] Nested = ["1PGM-FEN-V1.0-I01", "1PGM-CNV-V1.0-I01", "1PGM-ORD-V1.0-I01", "1PGM-APG-V1.0-I01", "1PGM-PRC-V1.0-I01"];

    // ---- the router -----------------------------------------------------------------------------------------------------------------------------

    private readonly Queue<(string Aim, string Key, string Json)> _queue = new();
    private readonly Queue<JsonObject> _unanswered = new();
    public int Firings { get; private set; }

    private static string TypeOf(string key) => key[..key.IndexOf('#')];

    // A Message at the boundary of the Module, for the AIM the Topology connects that Data Type to.
    // portNumber: the Port of the Module's boundary, when there are several of one Data Type (the text of an order is TDO 1, the answer to its read-back TDO 2).
    public void Write(string dataType, JsonNode data, int? portNumber = null)
    {
        foreach (var t in _topology.Where(t => t.OutAim == "" && t.DataType == dataType && (portNumber is null || t.OutPort == portNumber)))
            Deliver(t.InAim, Readers[t.InAim].Input(dataType, t.InPort ?? 1), data.ToJsonString());
        if (dataType == "OSD-BTO-V1.5" && portNumber is null)
            Write("MMC-TDO-V2.5", new JsonObject { ["Header"] = "MMC-TDO-V2.5", ["TextDescriptorsObjectID"] = "t-rig", ["TextDescriptorsData"] = new JsonArray(new JsonObject { ["Data"] = PgmAim.TextOf((JsonObject)data) }) });
    }

    // The latest Data of each Data Type delivered to an AIM (for a report).
    public Dictionary<string, string> Latest { get; } = new();

    private void Deliver(string aim, string key, string json)
    {
        Latest[TypeOf(key)] = json;
        Seen.Add((aim, "Input", TypeOf(key), json.StartsWith('{') ? Check(JsonNode.Parse(json)!) : "valid"));
        _queue.Enqueue((aim, key, json));
    }

    // A stand-in of the M-Instance: every Process Action Request that leaves the Module is answered with an Ack (the tests that do not look at the M-Instance).
    public bool AnswerProcessActions { get; set; }

    // Fires the AIMs until nothing is pending.
    public async Task RunAsync(int maxFirings = 200)
    {
        while (_queue.Count > 0 || (AnswerProcessActions && _unanswered.Count > 0))
        {
            if (_queue.Count == 0)
            {
                var rq = (JsonObject)_unanswered.Dequeue().DeepClone();
                rq["PAStatus"] = new JsonArray(new JsonObject { ["Ack"] = "Ack" });
                Write("MMM-PAC-V3.0", rq);
                continue;
            }
            if (++Firings > maxFirings) throw new InvalidOperationException("The slice does not settle: " + Firings + " firings.");
            var (aim, key, json) = _queue.Dequeue();
            var result = await Aims[aim].ProcessAsync(new Message { MessageId = Guid.NewGuid().ToString(), Ports = new Dictionary<string, string> { [key] = json } });
            if (result.IsError) throw new InvalidOperationException($"{aim}: {result.Payload}");
            foreach (var (outKey, outJson) in result.Ports)
            {
                var type = TypeOf(outKey);
                var node = JsonNode.Parse(outJson)!;
                Seen.Add((aim, "Output", type, node is JsonObject ? Check(node) : "valid"));
                var outPort = int.TryParse(outKey[(outKey.IndexOf('#') + 1)..], out var n) ? n : 1;      // the Port of the AIM that gave it: Translation has two Text Descriptors Object outputs (Not an Order 1, Answer 2)
                var destinations = _topology.Where(t => t.OutAim == aim && t.DataType == type && (t.OutPort ?? 1) == outPort).ToList();
                if (destinations.Count == 0) { Unconnected.Add((aim, type)); continue; }
                foreach (var d in destinations)
                {
                    if (d.InAim == "") { Boundary.Add((type, node)); if (type == "MMM-PAC-V3.0" && node is JsonObject pac) _unanswered.Enqueue(pac); }
                    else Deliver(d.InAim, Readers[d.InAim].Input(type, d.InPort ?? 1), outJson);
                }
            }
        }
    }

    public IEnumerable<JsonNode> At(string dataType) => dataType == "PAF-PAV-V1.6"
        ? Boundary.Where(b => b.DataType == "MMM-PAT-V3.0").Select(b => (JsonNode?)Mpai.Pgm.AufAim.PortableAvatarIn(b.Data)).OfType<JsonNode>()
        : Boundary.Where(b => b.DataType == dataType).Select(b => b.Data);

    // ---- what the User Agent writes ------------------------------------------------------------------------------------------------------------

    public static JsonObject HumanCommand(string id = "hc-1") => new()
    {
        ["Header"] = "PGM-HCM-V1.0", ["Mode"] = "RQ", ["MInstance"] = "m-instance-1", ["UEnvironment"] = "u-environment-1", ["SessionID"] = "session-1",
        ["HumanCommandID"] = id, ["HumanCommandTime"] = PgmAim.Time(), ["CommandType"] = "instruct", ["CommandIntent"] = "go and open the doors"
    };
}

// A language model of the test's: it answers as a good one should, so that the rest of the slice is judged on its own. When the schema asks for Communicative Functions (Level 1 or 2)
// it points at the doors on "the doors" and nods on "going"; at Level 2 it names, for each, the first Behaviour of its Function that the schema allows.
internal sealed class ScriptedModel : ILanguageModel
{
    public List<string> Asked { get; } = new();
    public List<JsonObject> Schemas { get; } = new();

    public Task<string> AnswerAsync(string system, string user, JsonObject schema)
    {
        Asked.Add(user);
        Schemas.Add(schema);
        var opens = user.Contains("open", StringComparison.OrdinalIgnoreCase);
        var answer = new JsonObject
        {
            ["reply"] = opens ? "I am going to open the doors." : "Yes.",
            ["worldActions"] = opens ? new JsonArray(new JsonObject { ["verb"] = "Property Change", ["target"] = "doors", ["property"] = "OpenState", ["value"] = "Open" }) : new JsonArray(),
            ["personaMoves"] = opens ? new JsonArray("doors") : new JsonArray()
        };
        if (schema["properties"]?["functions"]?["items"]?["properties"] is JsonObject item)
        {
            string[] Enum(string name) => (item[name]?["enum"] as JsonArray)?.Select(x => (string)x!).ToArray() ?? [];
            var functions = Enum("function"); var behaviours = Enum("behaviour");
            var list = new JsonArray();
            void Add(string function, string words, string target, double intensity, bool required)
            {
                if (!functions.Contains(function)) return;
                var f = new JsonObject { ["function"] = function, ["words"] = words, ["target"] = target, ["intensity"] = intensity, ["required"] = required };
                if (item.ContainsKey("behaviour"))
                {
                    var b = Communicative.BehavioursOf[function].FirstOrDefault(behaviours.Contains);
                    if (b is null) return;
                    f["behaviour"] = b;
                }
                list.Add(f);
            }
            if (opens) { Add("Deictic", "the doors", "doors", 0.8, true); Add("Affirmation", "going", "User", 0.4, false); }
            else Add("Affirmation", "Yes", "User", 0.6, true);
            answer["functions"] = list;
        }
        return Task.FromResult(answer.ToJsonString());
    }
}
