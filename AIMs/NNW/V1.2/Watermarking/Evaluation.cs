using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.Json.Nodes;
using System.Threading.Tasks;

using AIF.Controller;
using AIF.SharedStorage;
using AIF.Store;
using Mpai.Onnx;

namespace Mpai.Nnw.Watermarking;

// THE SUB-AIMs OF THE EVALUATION MODULES OF NNW-NNT V1.2 (No Training Imperceptibility, With Training Imperceptibility, No Inference Robustness).
//
// None of them knows a watermarking method. The Module Trainer, the Modules that infer, the Modification Module and the Comparator work on parameters, datasets, inferences and Payloads
// whatever method marked the network. Only the AIMs that put the mark in or take the Payload out (the embedders and the decoder) depend on the method, and they do it through the
// insertion and the extraction of the AIMs of Aims.cs, where the Locator names the method.
//
// THE FORMATS (the Implementer's: MPAI-NNW leaves them open). Parameters (NNW-PRM-V1.2): ParametersData is the base64 of the UTF-8 JSON of an ML Model Object (Model.cs); DescrMetadata
// is JSON that says what was done and how long it took. Inference (NNW-INF-V1.2): InferenceData is the base64 of the UTF-8 JSON { "Cases", "Accuracy", "Outputs" }.
// A modification is asked for in the DescrMetadata of the Parameters the Modification Module is given: { "Modification": "pruning" | "noise" | "quantisation", "Strength": number }.
public static class NnwEvaluation
{
    public const string Parameters = "NNW-PRM-V1.2", Inference = "NNW-INF-V1.2", CountError = "NNW-CER-V1.2";

    public static JsonObject ParametersOf(string id, JsonObject model, JsonObject? what = null)
    {
        var o = new JsonObject
        {
            ["Header"] = Parameters, ["ParametersID"] = id,
            ["ParametersData"] = Convert.ToBase64String(Encoding.UTF8.GetBytes(model.ToJsonString()))
        };
        if (what is not null) o["DescrMetadata"] = what.ToJsonString();
        return o;
    }

    public static JsonObject ModelOf(JsonObject parameters)
    {
        var b64 = parameters["ParametersData"]?.GetValue<string>() ?? throw new FormatException("the Parameters have no ParametersData.");
        try { return JsonNode.Parse(Encoding.UTF8.GetString(Convert.FromBase64String(b64))) as JsonObject ?? throw new FormatException("not a JSON object"); }
        catch (Exception e) when (e is FormatException or System.Text.Json.JsonException) { throw new FormatException("the Parameters are not of the format this Implementation reads: " + e.Message); }
    }

    // What a step says about itself (DescrMetadata, Parameters or Inference).
    public static JsonObject Said(JsonObject data) =>
        data["DescrMetadata"]?.GetValue<string>() is { Length: > 0 } s && s.StartsWith('{') ? (JsonNode.Parse(s) as JsonObject ?? new JsonObject()) : new JsonObject();

    public static JsonObject InferenceOf(JsonObject inference)
    {
        var b64 = inference["InferenceData"]?.GetValue<string>() ?? throw new FormatException("the Inference has no InferenceData.");
        return JsonNode.Parse(Encoding.UTF8.GetString(Convert.FromBase64String(b64))) as JsonObject ?? new JsonObject();
    }

    public static string Ask(string modification, double strength) =>
        new JsonObject { ["Modification"] = modification, ["Strength"] = strength }.ToJsonString();

    // The same Parameters with the request of a modification in their description.
    public static JsonObject Asking(JsonObject parameters, string modification, double strength)
    {
        var o = parameters.DeepClone().AsObject();
        o["DescrMetadata"] = Ask(modification, strength);
        return o;
    }

    internal static JsonObject Step(string step, double seconds, params (string Key, JsonNode? Value)[] more)
    {
        var o = new JsonObject { ["Step"] = step, ["Seconds"] = Math.Round(seconds, 3) };
        foreach (var (k, v) in more) o[k] = v;
        return o;
    }

    // The network a Module has when it is given none: its architecture, from its settings (the ONNX file "Network"; "Shape" is channels,height,width).
    internal static JsonObject Architecture(IReadOnlyDictionary<string, string> settings, string id)
    {
        if (!settings.TryGetValue("Network", out var file) || !System.IO.File.Exists(file))
            throw new InvalidOperationException("no architecture: the setting 'Network' names the ONNX file of the network this Module trains.");
        var shape = Shape(settings);
        var bytes = System.IO.File.ReadAllBytes(file);
        return NnwJson.UntrainedModel(id, bytes, Trainer.NetworkOf(bytes, shape).FeatureCount);
    }

    internal static int[] Shape(IReadOnlyDictionary<string, string> settings)
    {
        var text = settings.TryGetValue("Shape", out var s) ? s : "1,64,64";
        var shape = text.Split(',').Select(v => int.Parse(v, CultureInfo.InvariantCulture)).ToArray();
        return shape.Length == 3 ? shape : throw new FormatException("the setting 'Shape' is channels,height,width.");
    }
}

// A training that puts no mark in the network (the Module Trainer).
internal sealed class NoMark : ITrainingMark { public void Begin(Network net) { } }

internal abstract class EvalAim(string instanceId, string name) : IAimProcessor
{
    public string InstanceId { get; } = instanceId;

    public async Task<Message> ProcessAsync(Message message)
    {
        try { return await Run(message); }
        catch (Exception e) when (e is FormatException or InvalidOperationException or ArgumentException or NotSupportedException or System.Text.Json.JsonException or OverflowException)
        { return Message.Error(message.MessageId, InstanceId, $"{name}: {e.Message}"); }
    }

    protected abstract Task<Message> Run(Message m);

    protected static Message Gives(Message m, string messageType, string dataType, string port, JsonObject data) =>
        new() { MessageId = m.MessageId, MessageType = messageType, DataType = dataType, Payload = data.ToJsonString(), Ports = new() { [port] = data.ToJsonString() } };
}

// Module Trainer (NNW-MTR): trains the Module on the Training Dataset and gives the (unwatermarked) parameters. Without Untrained Parameters, those of its architecture.
internal sealed class ModuleTrainerAim : EvalAim
{
    private readonly string _in, _data, _out;
    private readonly IReadOnlyDictionary<string, string> _settings;
    private readonly Trainer.Settings _train;

    public ModuleTrainerAim(string id, AimPortReader ports, IReadOnlyDictionary<string, string> settings) : base(id, "NNW-MTR-V1.2")
    {
        _in = ports.InputOrDefault(NnwEvaluation.Parameters, "UntrainedParameters"); _data = ports.Input(NnwJson.Dataset); _out = ports.Output(NnwEvaluation.Parameters);
        _settings = settings; _train = Trainer.From(settings);
    }

    protected override Task<Message> Run(Message m)
    {
        var (shape, cases) = Dataset.Read(NnwJson.Required(m, _data, "TrainingDataset"));
        var start = m.Ports.TryGetValue(_in, out var given) && !string.IsNullOrWhiteSpace(given) && JsonNode.Parse(given) is JsonObject p
            ? NnwEvaluation.ModelOf(p) : NnwEvaluation.Architecture(_settings, "untrained");
        var clock = Stopwatch.StartNew();
        var model = HspModel.From(start);
        var net = Trainer.NetworkOf(model.NetworkFile, shape);
        var head = model.Head.Length == net.FeatureCount + 1 ? (float[])model.Head.Clone() : new float[net.FeatureCount + 1];
        Trainer.Train(net, head, cases, _train, new NoMark());
        var trained = new HspModel { Head = head, Cases = cases.Count, NetworkFile = net.ToOnnx() }.Into(start, "trained", $"trained on {cases.Count} cases");
        var result = NnwEvaluation.ParametersOf("trained", trained, NnwEvaluation.Step("trained", clock.Elapsed.TotalSeconds, ("Cases", cases.Count)));
        return Task.FromResult(Gives(m, "Parameters", NnwEvaluation.Parameters, _out, result));
    }
}

// Unwatermarked Module, Watermarked Module, Modified Module (NNW-UWM, NNW-WMM, NNW-MDM): infer from the Testing Dataset with the parameters they have.
internal sealed class InferringModuleAim : EvalAim
{
    private readonly string _in, _data, _out, _what;

    public InferringModuleAim(string id, string name, string what, AimPortReader ports) : base(id, name)
    {
        _in = ports.Input(NnwEvaluation.Parameters); _data = ports.Input(NnwJson.Dataset); _out = ports.Output(NnwEvaluation.Inference); _what = what;
    }

    protected override Task<Message> Run(Message m)
    {
        var clock = Stopwatch.StartNew();
        var model = HspModel.From(NnwEvaluation.ModelOf(NnwJson.Required(m, _in, "Parameters")));
        var (shape, cases) = Dataset.Read(NnwJson.Required(m, _data, "TestingDataset"));
        var net = Trainer.NetworkOf(model.NetworkFile, shape);
        var outputs = new JsonArray(); var right = 0;
        foreach (var c in cases)
        {
            var p = Trainer.Probability(net, model.Head, c.X);
            outputs.Add(Math.Round(p, 5));
            if ((p >= 0.5) == (c.Y >= 0.5)) right++;
        }
        var data = new JsonObject { ["Cases"] = cases.Count, ["Accuracy"] = Math.Round(right / (double)cases.Count, 5), ["Outputs"] = outputs };
        var result = new JsonObject
        {
            ["Header"] = NnwEvaluation.Inference, ["InferenceID"] = _what,
            ["InferenceData"] = Convert.ToBase64String(Encoding.UTF8.GetBytes(data.ToJsonString())),
            ["DescrMetadata"] = NnwEvaluation.Step(_what, clock.Elapsed.TotalSeconds, ("Cases", cases.Count), ("Accuracy", data["Accuracy"]!.DeepClone())).ToJsonString()
        };
        return Task.FromResult(Gives(m, "Inference", NnwEvaluation.Inference, _out, result));
    }
}

// NTI Watermark Embedder (NNW-NWE): puts the Payload in the parameters of a trained Module without training it (the insertion of the Post-Training AIM; the Locator is absent, so the
// method is the one the AIM has by default and the key is the one in Storage).
internal sealed class NtiEmbedderAim : EvalAim
{
    private readonly string _in, _payload, _out;
    private readonly ISharedStorage? _storage;

    public NtiEmbedderAim(string id, AimPortReader ports, ISharedStorage? storage) : base(id, "NNW-NWE-V1.2")
    {
        _in = ports.Input(NnwEvaluation.Parameters); _payload = ports.Input(NnwJson.Payload); _out = ports.Output(NnwEvaluation.Parameters); _storage = storage;
    }

    protected override Task<Message> Run(Message m)
    {
        var clock = Stopwatch.StartNew();
        var model = NnwEvaluation.ModelOf(NnwJson.Required(m, _in, "Parameters"));
        var payload = NnwJson.Symbols(NnwJson.Required(m, _payload, "Payload"));
        var choice = Methods.Of(null, null, payload.Length);
        var seed = NnwJson.KeyForInsertion(_storage, null, true, choice.Name);
        var marked = PwiAimProcessor.Insert(model, payload, choice, seed);
        var result = NnwEvaluation.ParametersOf("watermarked", marked, NnwEvaluation.Step("inserted", clock.Elapsed.TotalSeconds, ("Method", choice.Name), ("Symbols", payload.Length)));
        return Task.FromResult(Gives(m, "Parameters", NnwEvaluation.Parameters, _out, result));
    }
}

// WTI Watermark Embedder (NNW-WWE): trains the Module with the Payload put in during the training (the insertion of the During-Training AIM). Without Untrained Parameters, from its architecture.
internal sealed class WtiEmbedderAim : EvalAim
{
    private readonly string _in, _data, _payload, _out;
    private readonly IReadOnlyDictionary<string, string> _settings;
    private readonly Trainer.Settings _train;
    private readonly ISharedStorage? _storage;

    public WtiEmbedderAim(string id, AimPortReader ports, IReadOnlyDictionary<string, string> settings, ISharedStorage? storage) : base(id, "NNW-WWE-V1.2")
    {
        _in = ports.InputOrDefault(NnwEvaluation.Parameters, "UntrainedParameters"); _data = ports.Input(NnwJson.Dataset); _payload = ports.Input(NnwJson.Payload);
        _out = ports.Output(NnwEvaluation.Parameters); _settings = settings; _train = Trainer.From(settings); _storage = storage;
    }

    protected override Task<Message> Run(Message m)
    {
        var clock = Stopwatch.StartNew();
        var (shape, cases) = Dataset.Read(NnwJson.Required(m, _data, "TrainingDataset"));
        var payload = NnwJson.Symbols(NnwJson.Required(m, _payload, "Payload"));
        var start = m.Ports.TryGetValue(_in, out var given) && !string.IsNullOrWhiteSpace(given) && JsonNode.Parse(given) is JsonObject p
            ? NnwEvaluation.ModelOf(p) : NnwEvaluation.Architecture(_settings, "untrained");
        var choice = Methods.Of(null, null, payload.Length);
        var seed = NnwJson.KeyForInsertion(_storage, null, true, choice.Name);
        var trained = DwiAimProcessor.Train(start, shape, cases, payload, choice, seed, _train);
        var result = NnwEvaluation.ParametersOf("watermarked", trained, NnwEvaluation.Step("trained with the insertion", clock.Elapsed.TotalSeconds, ("Method", choice.Name), ("Symbols", payload.Length), ("Cases", cases.Count)));
        return Task.FromResult(Gives(m, "Parameters", NnwEvaluation.Parameters, _out, result));
    }
}

// Modification Module (NNW-MFM): alters the parameters of a watermarked network and gives the modified parameters. What it does is asked for in the description of the Parameters it is
// given: pruning (Strength = the fraction of the weights, the smallest, set to zero), noise (Strength = the standard deviation of Gaussian noise, in units of the standard
// deviation of the weights), quantisation (Strength = the number of bits of each weight, 2 to 16). It works on the weights of the network, whatever put the mark in.
internal sealed class ModificationAim : EvalAim
{
    private readonly string _in, _out;

    public ModificationAim(string id, AimPortReader ports) : base(id, "NNW-MFM-V1.2")
    {
        _in = ports.Input(NnwEvaluation.Parameters); _out = ports.Output(NnwEvaluation.Parameters);
    }

    protected override Task<Message> Run(Message m)
    {
        var clock = Stopwatch.StartNew();
        var given = NnwJson.Required(m, _in, "Parameters");
        var asked = NnwEvaluation.Said(given);
        var kind = asked["Modification"]?.GetValue<string>() ?? "pruning";
        var strength = asked["Strength"]?.GetValue<double>() ?? 0.3;
        var model = NnwEvaluation.ModelOf(given);
        var changed = 0;
        foreach (var item in (model["MLModelData"] as JsonArray)?.OfType<JsonObject>() ?? [])
        {
            if (item["Data"]?.GetValue<string>() is not { Length: > 0 } b64) continue;
            byte[] bytes; try { bytes = Convert.FromBase64String(b64); } catch (FormatException) { continue; }
            if (!OnnxFloats.IsOnnx(bytes)) continue;
            var tensors = OnnxFloats.Weights(bytes);
            var w = OnnxFloats.Read(bytes, tensors);
            Alter(kind, strength, w, tensors);
            item["Data"] = Convert.ToBase64String(OnnxFloats.Write(bytes, tensors, w));
            changed++;
        }
        if (changed == 0) throw new FormatException("the parameters carry no ONNX file with float tensors: a format this Implementation does not support.");
        var result = NnwEvaluation.ParametersOf("modified", model, NnwEvaluation.Step("modified", clock.Elapsed.TotalSeconds, ("Modification", kind), ("Strength", strength)));
        return Task.FromResult(Gives(m, "Parameters", NnwEvaluation.Parameters, _out, result));
    }

    internal static void Alter(string kind, double strength, float[] w, IReadOnlyList<OnnxFloats.Tensor> tensors)
    {
        switch (kind)
        {
            case "pruning":
                if (strength is < 0 or >= 1) throw new ArgumentException("pruning: the Strength is the fraction of the weights set to zero, from 0 up to 1.");
                var count = (int)Math.Floor(w.Length * strength);
                if (count == 0) return;
                var cut = w.Select(Math.Abs).OrderBy(v => v).ElementAt(count - 1);
                var zeroed = 0;
                for (var i = 0; i < w.Length && zeroed < count; i++) if (Math.Abs(w[i]) <= cut) { w[i] = 0; zeroed++; }
                break;
            case "noise":
                if (strength < 0) throw new ArgumentException("noise: the Strength is not negative.");
                var mean = w.Average(); var sd = Math.Sqrt(w.Average(v => (v - mean) * (v - mean)));
                var rng = new Random(7);
                for (var i = 0; i < w.Length; i++)
                    w[i] += (float)(strength * sd * Math.Sqrt(-2 * Math.Log(1 - rng.NextDouble())) * Math.Cos(2 * Math.PI * rng.NextDouble()));
                break;
            case "quantisation":
                var bits = (int)Math.Round(strength);
                if (bits is < 2 or > 16) throw new ArgumentException("quantisation: the Strength is the number of bits of a weight, 2 to 16.");
                var levels = (1 << bits) - 1;
                var at = 0;
                foreach (var t in tensors)
                {
                    var from = at; var to = from + t.Count; at = to;
                    var lo = w[from]; var hi = w[from];
                    for (var i = from; i < to; i++) { lo = Math.Min(lo, w[i]); hi = Math.Max(hi, w[i]); }
                    if (hi <= lo) continue;
                    var step = (hi - lo) / levels;
                    for (var i = from; i < to; i++) w[i] = lo + (float)Math.Round((w[i] - lo) / step) * step;
                }
                break;
            default: throw new ArgumentException($"the modification '{kind}' is not one this Implementation does: pruning, noise, quantisation.");
        }
    }
}

// NIR Watermark Decoder (NNW-NWD): retrieves the Payload from the (modified) parameters (the extraction of the Watermark Extraction AIM).
internal sealed class NirDecoderAim : EvalAim
{
    private readonly string _in, _out;
    private readonly ISharedStorage? _storage;

    public NirDecoderAim(string id, AimPortReader ports, ISharedStorage? storage) : base(id, "NNW-NWD-V1.2")
    {
        _in = ports.Input(NnwEvaluation.Parameters); _out = ports.Output(NnwJson.Payload); _storage = storage;
    }

    protected override Task<Message> Run(Message m)
    {
        var model = NnwEvaluation.ModelOf(NnwJson.Required(m, _in, "ModifiedParameters"));
        var result = WexAimProcessor.Extract(model, _storage, null, null, null);
        return Task.FromResult(Gives(m, "RetrievedPayload", NnwJson.Payload, _out, result));
    }
}

// Comparator (NNW-CMP): compares the original Payload with the retrieved one and gives the number of Symbols that differ.
internal sealed class ComparatorAim : EvalAim
{
    private readonly string _original, _retrieved, _out;

    public ComparatorAim(string id, AimPortReader ports) : base(id, "NNW-CMP-V1.2")
    {
        _original = ports.Input(NnwJson.Payload, 1); _retrieved = ports.Input(NnwJson.Payload, 2); _out = ports.Output(NnwEvaluation.CountError);
    }

    protected override Task<Message> Run(Message m)
    {
        var a = NnwJson.Required(m, _original, "OriginalPayload"); var b = NnwJson.Required(m, _retrieved, "RetrievedPayload");
        var x = (a["PayloadData"] as JsonArray ?? throw new FormatException("the original Payload has no Symbols.")).Select(Text).ToArray();
        var y = (b["PayloadData"] as JsonArray ?? throw new FormatException("the retrieved Payload has no Symbols.")).Select(Text).ToArray();
        var errors = Enumerable.Range(0, Math.Max(x.Length, y.Length)).Count(i => i >= x.Length || i >= y.Length || x[i] != y[i]);
        var result = new JsonObject
        {
            ["Header"] = NnwEvaluation.CountError, ["CountErrorID"] = "count-" + Guid.NewGuid().ToString("N")[..8], ["CountErrorData"] = errors,
            ["DescrMetadata"] = new JsonObject { ["Symbols"] = x.Length, ["Errors"] = errors, ["SymbolErrorRate"] = Math.Round(errors / (double)Math.Max(1, x.Length), 4), ["Detection"] = b["DescrMetadata"]?.GetValue<string>() }.ToJsonString()
        };
        return Task.FromResult(Gives(m, "CountError", NnwEvaluation.CountError, _out, result));
    }

    private static string Text(JsonNode? n) => n is JsonValue v && v.TryGetValue<double>(out var d) ? d.ToString(CultureInfo.InvariantCulture) : n?.ToString() ?? "";
}
