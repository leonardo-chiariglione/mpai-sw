// NOTICE. The NoConstraint watermarking method and its code is made available here by Institut Mines-Telecom for demonstration purposes.
// Any other use, notably any commercial or industrial use of the software, shall be subject to specific and written agreement with Institut Mines Telecom.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading.Tasks;

using AIF.Controller;
using AIF.SharedStorage;
using AIF.Store;
using Mpai.Onnx;

namespace Mpai.Nnw.Watermarking;

// THE THREE AIMs OF NNW-NNT V1.2 OF THIS IMPLEMENTATION, with the method NCT, No-Constraint Traceability (Institut Mines-Telecom; Nct.cs; MPAI-NNW TEC V1.0, Evaluations,
// section 2; the notice of NOTICE.txt applies):
//   During-Training Watermark Insertion (NNW-DWI-V1.2): trains the model with the Training Dataset; the mark is inserted in the network before it trains, and the weights
//     it set are kept at their values after every update - the network learns around the mark.
//   Post-Training Watermark Insertion (NNW-PWI-V1.2): inserts the mark in a trained model without training it.
//   Watermark Extraction (NNW-WEX-V1.2): retrieves the Payload; its DescrMetadata says whether the mark is present.
// A Locator (NNW-WLC), where given, must name NCT (NnwJson.NctMethod: the number of bits and of values a bit) and may name the tensors (Targets).
// THE KEY IS IN STORAGE (NNW-NNT V1.2, Locator: "The Locator never carries a secret key, only a reference to it. The key is kept in Storage ... under a rule that names the
// AIMs that may read it"): the AIMs read it from the Storage the Controller gives them, at the Locator's KeyReference. It is kept there in this Implementation's own form
// (NnwJson.KeyRecord): the sequence of reals from which NCT draws the positions and the values, and the method it was used with. Without a Locator the method decides:
// the insertion AIMs use the key at NnwJson.DefaultKeyReference - made there the first time - and write there the method they used; Extraction reads the method from there.
// The Payload is the Symbols of NNW-PLD-V1.2: for NCT, binary Symbols, 0 and 1. The models and the datasets these AIMs read are described in Model.cs.

internal sealed record MethodChoice(string Name, int Bits, int ValuesPerBit, IReadOnlyCollection<string>? Targets);

internal static class Methods
{
    // The method a Locator names (no Locator: NCT with its defaults, for the number of bits of the Payload).
    public static MethodChoice Of(string? method, IReadOnlyCollection<string>? targets, int payloadBits)
    {
        if (method is not null && !NoConstraint.Names(method))
            throw new FormatException($"the Locator names the method '{method}', which this Implementation does not implement (it implements NCT).");
        var bits = NoConstraint.BitsOf(method) ?? payloadBits;
        var vpb = NoConstraint.ValuesPerBitOf(method) ?? NoConstraint.ValuesPerBit;
        return new MethodChoice(NoConstraint.MethodName(bits, vpb), bits, vpb, targets);
    }
}

// NCT DURING TRAINING: the mark inserted in the network before it trains; the weights it set kept at their values after every update.
internal sealed class NctMark(byte[] seed, bool[] payload, int valuesPerBit, IReadOnlyCollection<string>? targets) : ITrainingMark
{
    private readonly List<(int P, int I, float V)> _held = new();
    public int Held => _held.Count;

    public void Begin(Network net)
    {
        var before = net.Weights();
        var tensors = OnnxFloats.Weights(net.ToOnnx());
        var marked = OnnxFloats.Read(NoConstraint.InsertOnnx(net.ToOnnx(), seed, payload, targets, valuesPerBit), tensors);
        var parameters = net.Parameters().ToList();
        for (int p = 0, at = 0; p < parameters.Count; at += parameters[p].Values.Length, p++)
            for (var i = 0; i < parameters[p].Values.Length; i++)
                if (marked[at + i] != before[at + i]) _held.Add((p, i, marked[at + i]));
        if (_held.Count == 0) throw new InvalidOperationException("the mark changed no weight of the network.");
        AfterUpdate(net);
    }

    public void AfterUpdate(Network net)
    {
        var parameters = net.Parameters().ToList();
        foreach (var (p, i, v) in _held) parameters[p].Values[i] = v;
    }
}

public sealed class DwiAimProcessor : IAimProcessor
{
    private readonly string _model, _dataset, _payload, _locator, _out;
    private readonly Trainer.Settings _settings;
    private readonly ISharedStorage? _storage;
    public string InstanceId { get; }

    public DwiAimProcessor(string instanceId, AimPortReader ports, IReadOnlyDictionary<string, string>? settings = null, ISharedStorage? storage = null)
    {
        InstanceId = instanceId; _storage = storage;
        _model = ports.InputOrDefault(NnwJson.Model, "UntrainedModel"); _dataset = ports.Input(NnwJson.Dataset); _payload = ports.Input(NnwJson.Payload);
        _locator = ports.InputOrDefault(NnwJson.Locator, "Locator"); _out = ports.Output(NnwJson.Model);
        _settings = Trainer.From(settings ?? new Dictionary<string, string>());
    }

    public Task<Message> ProcessAsync(Message message)
    {
        try
        {
            if (!message.Ports.TryGetValue(_model, out var mj) || string.IsNullOrWhiteSpace(mj))
                return Fail(message, "this Implementation trains the model it is given: the Untrained Model (its architecture and starting weights) is needed.");
            var start = NnwJson.Required(message, _model, "UntrainedModel");
            var (shape, cases) = Dataset.Read(NnwJson.Required(message, _dataset, "TrainingDataset"));
            var payload = NnwJson.Symbols(NnwJson.Required(message, _payload, "Payload"));
            var targets = NnwJson.Targets(message, _locator, out var method, out var reference);
            var choice = Methods.Of(method, targets, payload.Length);
            if (choice.Bits != payload.Length) return Fail(message, $"the Locator's method carries {choice.Bits} bits, the Payload has {payload.Length}.");
            var seed = NnwJson.KeyForInsertion(_storage, reference, method is null, choice.Name);

            var result = Train(start, shape, cases, payload, choice, seed, _settings);
            return Task.FromResult(new Message { MessageId = message.MessageId, MessageType = "WatermarkedModel", DataType = NnwJson.Model, Payload = result.ToJsonString(), Ports = new() { [_out] = result.ToJsonString() } });
        }
        catch (Exception e) when (e is FormatException or InvalidOperationException or ArgumentException or NotSupportedException) { return Fail(message, e.Message); }
    }

    private Task<Message> Fail(Message m, string why) => Task.FromResult(Message.Error(m.MessageId, InstanceId, "NNW-DWI-V1.2: " + why));

    // The During-Training insertion itself: the model trained on the cases with the mark inserted before it trains (the AIMs that insert during training use it).
    internal static JsonObject Train(JsonObject start, int[] shape, List<TrainingCase> cases, bool[] payload, MethodChoice choice, byte[] seed, Trainer.Settings settings)
    {
        var model = HspModel.From(start);
        var net = Trainer.NetworkOf(model.NetworkFile, shape);
        var head = model.Head.Length == net.FeatureCount + 1 ? (float[])model.Head.Clone() : new float[net.FeatureCount + 1];
        Trainer.Train(net, head, cases, settings, new NctMark(seed, payload, choice.ValuesPerBit, choice.Targets));
        var trained = new HspModel { Head = head, Cases = cases.Count, NetworkFile = net.ToOnnx() };
        var from = start["MLModelObjectID"]?.GetValue<string>() ?? "model";
        return trained.Into(start, from + ">dwi", $"trained on {cases.Count} cases with the watermark inserted during training: {choice.Name}");
    }
}

public sealed class PwiAimProcessor : IAimProcessor
{
    private readonly string _model, _payload, _locator, _out;
    private readonly ISharedStorage? _storage;
    public string InstanceId { get; }

    public PwiAimProcessor(string instanceId, AimPortReader ports, ISharedStorage? storage = null)
    {
        InstanceId = instanceId; _storage = storage;
        _model = ports.Input(NnwJson.Model); _payload = ports.Input(NnwJson.Payload);
        _locator = ports.InputOrDefault(NnwJson.Locator, "Locator"); _out = ports.Output(NnwJson.Model);
    }

    public Task<Message> ProcessAsync(Message message)
    {
        try
        {
            var model = NnwJson.Required(message, _model, "UnwatermarkedModel");
            var payload = NnwJson.Symbols(NnwJson.Required(message, _payload, "Payload"));
            var targets = NnwJson.Targets(message, _locator, out var method, out var reference);
            var choice = Methods.Of(method, targets, payload.Length);
            if (choice.Bits != payload.Length) return Fail(message, $"the Locator's method carries {choice.Bits} bits, the Payload has {payload.Length}.");
            var seed = NnwJson.KeyForInsertion(_storage, reference, method is null, choice.Name);

            var marked = Insert(model, payload, choice, seed);
            return Task.FromResult(new Message { MessageId = message.MessageId, MessageType = "WatermarkedModel", DataType = NnwJson.Model, Payload = marked.ToJsonString(), Ports = new() { [_out] = marked.ToJsonString() } });
        }
        catch (Exception e) when (e is FormatException or InvalidOperationException or ArgumentException or NotSupportedException) { return Fail(message, e.Message); }
    }

    private Task<Message> Fail(Message m, string why) => Task.FromResult(Message.Error(m.MessageId, InstanceId, "NNW-PWI-V1.2: " + why));

    // The Post-Training insertion itself (the AIMs that insert without training use it).
    internal static JsonObject Insert(JsonObject model, bool[] payload, MethodChoice choice, byte[] seed)
    {
        var marked = model.DeepClone().AsObject();
        var items = (marked["MLModelData"] as JsonArray)?.OfType<JsonObject>().ToList() ?? new List<JsonObject>();
        var done = 0;
        foreach (var item in items)
        {
            if (item["Data"]?.GetValue<string>() is not { Length: > 0 } b64) continue;
            byte[] bytes; try { bytes = Convert.FromBase64String(b64); } catch (FormatException) { continue; }
            if (!OnnxFloats.IsOnnx(bytes)) continue;
            item["Data"] = Convert.ToBase64String(NoConstraint.InsertOnnx(bytes, seed, payload, choice.Targets, choice.ValuesPerBit));
            done++;
        }
        if (done == 0) throw new FormatException("the model carries no ONNX file with float tensors: a format this Implementation does not support.");
        marked["MLModelObjectID"] = (model["MLModelObjectID"]?.GetValue<string>() ?? "model") + "-wm";
        marked["DescrMetadata"] = $"{model["DescrMetadata"]?.GetValue<string>()} - watermarked: {choice.Name}".TrimStart(' ', '-');
        return marked;
    }
}

public sealed class WexAimProcessor : IAimProcessor
{
    private readonly string _model, _locator, _out;
    private readonly ISharedStorage? _storage;
    public string InstanceId { get; }

    public WexAimProcessor(string instanceId, AimPortReader ports, ISharedStorage? storage = null)
    {
        InstanceId = instanceId; _storage = storage;
        _model = ports.Input(NnwJson.Model);
        _locator = ports.InputOrDefault(NnwJson.Locator, "Locator"); _out = ports.Output(NnwJson.Payload);
    }

    public Task<Message> ProcessAsync(Message message)
    {
        try
        {
            var model = NnwJson.Required(message, _model, "ModifiedModel");
            var targets = NnwJson.Targets(message, _locator, out var method, out var reference);
            var result = Extract(model, _storage, targets, method, reference);
            return Task.FromResult(new Message { MessageId = message.MessageId, MessageType = "RetrievedPayload", DataType = NnwJson.Payload, Payload = result.ToJsonString(), Ports = new() { [_out] = result.ToJsonString() } });
        }
        catch (Exception e) when (e is FormatException or InvalidOperationException or ArgumentException or NotSupportedException) { return Fail(message, e.Message); }
    }

    private Task<Message> Fail(Message m, string why) => Task.FromResult(Message.Error(m.MessageId, InstanceId, "NNW-WEX-V1.2: " + why));

    // The extraction itself (the AIMs that retrieve the Payload from the parameters use it).
    internal static JsonObject Extract(JsonObject model, ISharedStorage? storage, IReadOnlyCollection<string>? targets, string? method, string? reference)
    {
        var key = NnwJson.KeyRecordIn(storage, reference ?? NnwJson.DefaultKeyReference);
        method ??= key.Method;          // without a Locator: the method the insertion wrote with the key
        if (method is null) throw new FormatException("no Locator, and no method with the key in Storage: the method gives the number of bits of the Payload.");
        var seed = NoConstraint.Seed(key.Reals);
        var choice = Methods.Of(method, targets, 0);
        var onnx = HspModel.OnnxFiles(model).FirstOrDefault() ?? throw new FormatException("the model carries no ONNX file with float tensors.");
        var found = NoConstraint.ExtractOnnx(onnx, seed, choice.Bits, targets, choice.ValuesPerBit);
        return new JsonObject
        {
            ["Header"] = NnwJson.Payload, ["PayloadID"] = "pld-" + Guid.NewGuid().ToString("N")[..12], ["PayloadTime"] = DateTime.UtcNow.ToString("o"),
            ["PayloadData"] = NnwJson.SymbolsOf(found.Payload),
            ["DescrMetadata"] = $"{(found.Present ? "mark present" : "mark NOT present")}: strength {found.Strength:F2}, threshold {found.Threshold:F2}, correlation {found.Correlation:F4} ({choice.Name})"
        };
    }
}

// The Data these AIMs take and give, made and read (for the User Agents and the parties that send them Data).
public static class NnwJson
{
    public const string Model = "AIP-MLO-V1.0", Payload = "NNW-PLD-V1.2", Locator = "NNW-WLC-V1.2", Dataset = "NNW-DST-V1.2";

    // The notice of Institut Mines-Telecom on NCT (NOTICE.txt): a program that uses these AIMs shows it.
    public const string NctNotice = NoConstraint.Notice;

    public static JsonObject Required(Message m, string port, string name) =>
        m.Ports.TryGetValue(port, out var json) && !string.IsNullOrWhiteSpace(json) && JsonNode.Parse(json) is JsonObject o ? o : throw new FormatException($"no {name} on its input Port.");

    // The tensors a Locator names (null: the method chooses), the method it names and the reference of its key (null: no Locator, or none given).
    public static IReadOnlyCollection<string>? Targets(Message m, string port, out string? method, out string? keyReference)
    {
        method = null; keyReference = null;
        if (!m.Ports.TryGetValue(port, out var json) || string.IsNullOrWhiteSpace(json) || JsonNode.Parse(json) is not JsonObject locator) return null;
        method = locator["Method"]?.GetValue<string>();
        keyReference = locator["KeyReference"]?.GetValue<string>() is { Length: > 0 } r ? r : null;
        var names = (locator["Targets"] as JsonArray)?.Select(n => n!.GetValue<string>()).ToArray();
        return names is { Length: > 0 } ? names : null;
    }

    // THE KEY IN STORAGE. Where the method decides (no Locator), the key NCT uses is at this reference.
    public const string DefaultKeyReference = "nnw-nct/key";
    public sealed record KeyRecord(double[] Reals, string? Method);

    // The key at `reference` in the Storage the Controller gave the AIM: the UTF-8 JSON { "KeyData": [reals], "Method": "..." (optional) }, this Implementation's form.
    public static KeyRecord KeyRecordIn(ISharedStorage? storage, string reference)
    {
        if (storage is null) throw new InvalidOperationException("no Storage: the key is read from Storage, at the Locator's KeyReference.");
        if (!storage.MPAI_AIFM_SharedStorage_Exists(reference)) throw new InvalidOperationException($"no key in Storage at '{reference}'.");
        var o = JsonNode.Parse(System.Text.Encoding.UTF8.GetString(storage.MPAI_AIFM_SharedStorage_Get(reference))) as JsonObject ?? throw new FormatException($"the key at '{reference}' is not a key.");
        var reals = (o["KeyData"] as JsonArray)?.Select(n => n!.GetValue<double>()).ToArray() ?? throw new FormatException($"the key at '{reference}' has no KeyData.");
        if (reals.Length == 0) throw new FormatException($"the key at '{reference}' is empty.");
        return new KeyRecord(reals, o["Method"]?.GetValue<string>());
    }

    // The key with which an insertion AIM inserts the mark: at the Locator's KeyReference; without one, at the default reference, made there if there is none yet. Where
    // the method decided (no Locator), the method used is written with the key, so that Extraction given no Locator finds it.
    internal static byte[] KeyForInsertion(ISharedStorage? storage, string? reference, bool methodDecides, string methodUsed)
    {
        var at = reference ?? DefaultKeyReference;
        if (storage is null) throw new InvalidOperationException("no Storage: the key is read from Storage, at the Locator's KeyReference.");
        double[] reals;
        if (storage.MPAI_AIFM_SharedStorage_Exists(at)) reals = KeyRecordIn(storage, at).Reals;
        else if (reference is null) reals = NewKeyData();
        else throw new InvalidOperationException($"no key in Storage at '{reference}', the Locator's KeyReference.");
        if (reference is null && methodDecides) StoreKey(storage, at, reals, methodUsed);
        return NoConstraint.Seed(reals);
    }

    // Puts a key in Storage at `reference`, in this Implementation's form (for the party that holds the key, and for the insertion AIMs).
    public static void StoreKey(ISharedStorage storage, string reference, IEnumerable<double> reals, string? method = null)
    {
        var o = new JsonObject { ["Precision"] = "Double", ["KeyData"] = new JsonArray(reals.Select(r => (JsonNode)r).ToArray()) };
        if (method is not null) o["Method"] = method;
        storage.MPAI_AIFM_SharedStorage_Put(reference, System.Text.Encoding.UTF8.GetBytes(o.ToJsonString()));
    }

    // `count` reals drawn by the system's random generator: a new key.
    public static double[] NewKeyData(int count = 8)
    {
        var bytes = System.Security.Cryptography.RandomNumberGenerator.GetBytes(count * 8);
        return Enumerable.Range(0, count).Select(i => (double)BitConverter.ToUInt64(bytes, i * 8) / ulong.MaxValue).ToArray();
    }

    // THE PAYLOAD, as NNW-PLD-V1.2 has it: PayloadData is an array of Symbols. NCT carries binary Symbols: 0 and 1 (a number, or the string "0" or "1").
    public static bool[] Symbols(JsonObject payload)
    {
        var data = payload["PayloadData"] as JsonArray ?? throw new FormatException("the Payload has no PayloadData: an array of Symbols.");
        var bits = data.Select(Bit).ToArray();
        return bits.Length > 0 ? bits : throw new FormatException("the Payload has no Symbols.");
    }

    private static bool Bit(JsonNode? n)
    {
        if (n is not JsonValue v) throw new FormatException("a Symbol is a binary, numerical or string element.");
        if (v.TryGetValue<double>(out var d) && d is 0 or 1) return d == 1;
        if (v.TryGetValue<string>(out var s) && s is "0" or "1") return s == "1";
        throw new FormatException("NCT carries binary Symbols: 0 and 1.");
    }

    // A string of 0 and 1 as the Symbols of a Payload, and back.
    public static JsonArray SymbolsOf(string bits) => new(NoConstraint.Bits(bits).Select(b => (JsonNode)(b ? 1 : 0)).ToArray());
    public static string BitsOf(JsonObject payload) => new(Symbols(payload).Select(b => b ? '1' : '0').ToArray());

    public static JsonObject PayloadObject(string id, string bits) => new() { ["Header"] = Payload, ["PayloadID"] = id, ["PayloadData"] = SymbolsOf(bits) };

    // The name of the method, as a Locator gives it.
    public static string NctMethod(int bits, int valuesPerBit = NoConstraint.ValuesPerBit) => NoConstraint.MethodName(bits, valuesPerBit);

    public static JsonObject LocatorObject(string id, string method, string? keyReference = null, IEnumerable<string>? targets = null)
    {
        var o = new JsonObject { ["Header"] = Locator, ["LocatorID"] = id, ["Method"] = method };
        if (targets is not null) o["Targets"] = new JsonArray(targets.Select(t => (JsonNode)t).ToArray());
        if (keyReference is not null) o["KeyReference"] = keyReference;
        return o;
    }

    // A Training Dataset (NNW-DST-V1.2) of cases (the inputs as the network takes them, and a label), in this Implementation's format (Model.cs).
    public static JsonObject DatasetObject(string id, int[] shape, IEnumerable<(float[] X, bool Y)> cases) =>
        new() { ["Header"] = Dataset, ["DatasetID"] = id, ["DatasetData"] = Watermarking.Dataset.Write(shape, cases) };

    // An untrained model in this Implementation's format: the network file and a final layer of zeros.
    public static JsonObject UntrainedModel(string id, byte[] network, int featureCount) =>
        new HspModel { Head = new float[featureCount + 1], Cases = 0, NetworkFile = network }.Into(new JsonObject { ["Header"] = Model }, id, "untrained");
}

// Builds the AIMs for a Controller: the three that watermark, and the Sub-AIMs of the evaluation Modules (Evaluation.cs).
public sealed class NnwProvider : IAimProvider
{
    public const string Dwi = "1NNW-DWI-V1.2-I01", Pwi = "1NNW-PWI-V1.2-I01", Wex = "1NNW-WEX-V1.2-I01";
    public const string Mtr1 = "1NNW-MTR-V1.2-I01", Mtr2 = "1NNW-MTR-V1.2-I02", Uwm = "1NNW-UWM-V1.2-I01", Wmm = "1NNW-WMM-V1.2-I01", Nwe = "1NNW-NWE-V1.2-I01",
                        Wwe = "1NNW-WWE-V1.2-I01", Mfm = "1NNW-MFM-V1.2-I01", Nwd = "1NNW-NWD-V1.2-I01", Cmp = "1NNW-CMP-V1.2-I01";
    private static readonly HashSet<string> Aims = [Dwi, Pwi, Wex, Mtr1, Mtr2, Uwm, Wmm, Nwe, Wwe, Mfm, Nwd, Cmp];
    private readonly AmdStore _amds;
    public NnwProvider(AmdStore amds) => _amds = amds;

    public bool CanCreate(string aimName) => Aims.Contains(aimName);
    public string? ImplementationOf(string aimName) => CanCreate(aimName) ? typeof(NnwProvider).Assembly.Location : null;

    public IAimProcessor Create(string aimName, IReadOnlyDictionary<string, string> settings, ISharedStorage? storage)
    {
        if (!CanCreate(aimName)) throw new InvalidOperationException($"{aimName} is not an AIM of this provider.");
        var ports = AimPortReader.Load(_amds, aimName);
        // each AIM is given the Storage of its Module, where the key is (NNW-NNT V1.2, Locator)
        return aimName switch
        {
            Dwi => new DwiAimProcessor(aimName, ports, settings, storage),
            Pwi => new PwiAimProcessor(aimName, ports, storage),
            Wex => new WexAimProcessor(aimName, ports, storage),
            Mtr1 or Mtr2 => new ModuleTrainerAim(aimName, ports, settings),
            Uwm => new InferringModuleAim(aimName, "NNW-UWM-V1.2", "unwatermarked", ports),
            Wmm => new InferringModuleAim(aimName, "NNW-WMM-V1.2", "watermarked", ports),
            Nwe => new NtiEmbedderAim(aimName, ports, storage),
            Wwe => new WtiEmbedderAim(aimName, ports, settings, storage),
            Mfm => new ModificationAim(aimName, ports),
            Nwd => new NirDecoderAim(aimName, ports, storage),
            _ => new ComparatorAim(aimName, ports)
        };
    }
}
