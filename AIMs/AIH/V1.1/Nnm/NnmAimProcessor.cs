using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading.Tasks;

using AIF.Controller;

namespace Mpai.Aih.Nnm;

// AIH-NNM-V1.1 - the AIM that wraps a Neural Network Model and processes AIH Data with it: AIH Data in, the AIH Data resulting from the processing out (a new AIH Data, its
// ParentAIHDataID the one processed). The model (an ML Model Object, AIP-MLO-V1.0, a file the Store keeps with the AIM) does not leave the AIM: the AIM is what is exchanged.
//
// The model of the first round is the stand-in the Front Ends train (see HFL): two 32-bit floats, the mean risk score of the AIH Data the Front Ends held and how many
// they were. What the AIM does with it is the same kind of stand-in: it judges the Health Data by the rule of Anomaly and Risk Alerting and, where the rule can say
// nothing (Blue: too little data), gives the colour of the model's mean risk score; what it finds is the ARA Data of the resulting AIH Data. Finding risks is one processing
// among others: a real model replaces this body and nothing else of the AIM.
//
// THE FALL DETECTION NETWORK (2026-12-18): when the model the AIM wraps is the fall network (the 32-256-128-64-1 network of the federated learning tests, Mlp: its weights are
// Mlp.ParameterCount floats), the AIM is a fall detector. Each Data item of the Health Data of the AIH Data it processes is one window: 32-bit floats, little endian,
// base64: the 32 features of the window, or the label first (1 fall, 0 not) and then the 32 features. The AIM standardises the windows by their own mean and deviation (as each End User
// does: nothing about its data leaves it), says per window whether the network finds a fall (the Risk of its ARA Data: Red if any window is a fall, Green if none), and, for the
// windows that carry a label, trains the network on them (Adam, FallEpochs passes over everything it processed, from the weights of the model it wraps) and gives the network it holds, trained, at its ML Model Object output.
public sealed class NnmAimProcessor : IAimProcessor
{
    private readonly string _in, _out, _modelOut, _modelIn;
    // WHAT THE MODEL LEARNS from the AIH Data this AIM processes (the stand-in: the risk score of each, Red 1, Orange 0.75, Yellow 0.5, Green 0.25, Blue 0). The model it holds after
    // that - the mean of those scores and their number - is what it gives at its ML Model Object output: that is what a Front End returns to the Back End, inside the AIM.
    private readonly List<float> _learned = new();
    private readonly float _mean;
    private readonly string _modelId;
    private float[]? _fall;                                                   // the fall network the AIM holds (null: the AIM wraps the stand-in model)
    private readonly Random _rng = new(20261218);
    public const int FallEpochs = 100;          // the setting of the tests of M3306
    private float[]? _fallStart;                                              // the weights of the model it wraps: training always starts from them
    private readonly List<float[]> _seen = new(); private readonly List<float> _seenLabels = new();   // the labelled windows it processed, standardised
    public const int FallFeatures = 32;
    public bool IsFall => _fall is not null;

    public string InstanceId { get; }

    // MEASURING (2026-12-30, the setting Measure): the fall network does not learn from what it processes; the model it gives carries, as its description, how it did on the
    // labelled windows of the AIH Data: {"falls": windows that are a fall, "found": of those, the ones it found, "others": the other windows, "alarms": of those, the ones it took for a fall}.
    private readonly bool _measure;

    public NnmAimProcessor(string instanceId, AimPortReader ports, string modelPath, bool measure = false)
    {
        InstanceId = instanceId;
        _measure = measure;
        _in  = ports.Input(AihJson.AihData);
        _out = ports.Output(AihJson.AihData);
        _modelOut = ports.Output("AIP-MLO-V1.0");
        _modelIn = ports.InputOrDefault("AIP-MLO-V1.0", "");
        var model = JsonNode.Parse(File.ReadAllText(modelPath)) as JsonObject ?? throw new FormatException($"{modelPath}: not an ML Model Object.");
        _modelId = model["MLModelObjectID"]?.GetValue<string>() ?? "";
        var weights = Weights(model);
        if (weights.Length == FlFall.Mlp.ParameterCount) { _fall = weights; _fallStart = (float[])weights.Clone(); }
        _mean = weights.Length > 0 ? weights[0] : 0f;
    }

    public Task<Message> ProcessAsync(Message message)
    {
        // A NETWORK GIVEN TO START FROM (NNModelIn, 2026-12-30): the Back End's current fall network, which the AIM holds from now on and trains in place of the one it wraps.
        if (_modelIn.Length > 0 && message.Ports.TryGetValue(_modelIn, out var given) && !string.IsNullOrWhiteSpace(given))
        {
            try
            {
                var start = Weights(JsonNode.Parse(given)!.AsObject());
                if (start.Length != FlFall.Mlp.ParameterCount) throw new FormatException($"the network given holds {start.Length} values, the fall network {FlFall.Mlp.ParameterCount}.");
                _fall = start; _fallStart = (float[])start.Clone(); _seen.Clear(); _seenLabels.Clear();
            }
            catch (Exception ex) { return Task.FromResult(Message.Error(message.MessageId, InstanceId, "AIH-NNM-V1.1: " + ex.Message)); }
            if (!message.Ports.ContainsKey(_in)) return Task.FromResult(new Message { MessageId = message.MessageId, MessageType = "MLModel", DataType = "AIP-MLO-V1.0" });
        }
        if (!message.Ports.TryGetValue(_in, out var json) || string.IsNullOrWhiteSpace(json))
            return Task.FromResult(Message.Error(message.MessageId, InstanceId, $"AIH-NNM-V1.1: no AIH Data on input port '{_in}'."));
        try
        {
            var data = AihJson.Parse(json, "AIH Data");
            var id = data["AIHDataID"]?.GetValue<string>() ?? throw new FormatException("the AIH Data has no AIHDataID.");
            // AIH Data that an AIM made (it names its parent) is not processed again.
            if (data["AIHData"]?["ParentAIHDataID"] is not null)
                return Task.FromResult(new Message { MessageId = message.MessageId, MessageType = "AIHData", DataType = AihJson.AihData });
            if (_fall is not null) return Task.FromResult(ProcessFall(message, data, id));
            var (risk, anomaly) = Ara.AraAimProcessor.Assess(data["AIHData"]?["HealthData"] as JsonObject);
            if (risk == "Blue") (risk, anomaly) = FromModel(_mean);
            var found = new JsonObject
            {
                ["Header"] = AihJson.AraData, ["ARADataID"] = AihJson.NewId("ara"), ["ARADataTime"] = AihJson.Time(),
                ["UserID"] = data["UserID"]?.GetValue<string>(),
                ["ARAData"] = new JsonObject { ["AIHDataID"] = id, ["Risk"] = risk }
            };
            if (anomaly is not null) found["ARAData"]!["Anomalies"] = new JsonObject { ["Anomaly"] = anomaly };
            // THE RESULTING AIH DATA: the AIH Data processed, under an identifier of its own, naming it as its parent, with what the model found.
            var result = (JsonObject)data.DeepClone();
            result["AIHDataID"] = $"{id}-{InstanceId}";
            result["AIHDataTime"] = AihJson.Time();
            var content = (JsonObject)result["AIHData"]!;
            content["ParentAIHDataID"] = id;
            content["ARAData"] = found;
            var text = result.ToJsonString();
            _learned.Add(risk switch { "Red" => 1f, "Orange" => 0.75f, "Yellow" => 0.5f, "Green" => 0.25f, _ => 0f });
            return Task.FromResult(new Message
            {
                MessageId = message.MessageId, MessageType = "AIHData", DataType = AihJson.AihData, Payload = text,
                Ports = new Dictionary<string, string> { [_out] = text, [_modelOut] = Trained().ToJsonString() }
            });
        }
        catch (Exception ex) { return Task.FromResult(Message.Error(message.MessageId, InstanceId, "AIH-NNM-V1.1: " + ex.Message)); }
    }

    // THE FALL DETECTOR: windows in, a Risk out, and the network trained on the windows that carry a label.
    private Message ProcessFall(Message message, JsonObject data, string id)
    {
        var (windows, labels) = Windows(data["AIHData"]?["HealthData"]);
        if (windows.Count == 0) throw new FormatException("the Health Data holds no window (32 floats, or a label and 32 floats, in a Data item).");
        var x = Standardised(windows);
        var falls = x.Count(w => FlFall.Mlp.Logit(_fall!, w) > 0);                 // logit above 0: probability above one half
        var risk = falls > 0 ? "Red" : "Green";
        var found = new JsonObject
        {
            ["Header"] = AihJson.AraData, ["ARADataID"] = AihJson.NewId("ara"), ["ARADataTime"] = AihJson.Time(),
            ["UserID"] = data["UserID"]?.GetValue<string>(),
            ["ARAData"] = new JsonObject { ["AIHDataID"] = id, ["Risk"] = risk }
        };
        if (falls > 0) found["ARAData"]!["Anomalies"] = new JsonObject { ["Anomaly"] = "Medical Condition Anomaly" };
        var result = (JsonObject)data.DeepClone();
        result["AIHDataID"] = $"{id}-{InstanceId}";
        result["AIHDataTime"] = AihJson.Time();
        var content = (JsonObject)result["AIHData"]!;
        content["ParentAIHDataID"] = id;
        content["ARAData"] = found;
        var text = result.ToJsonString();
        if (_measure)
        {
            int actual = 0, hit = 0, others = 0, alarms = 0;
            for (var i = 0; i < x.Count; i++)
            {
                if (labels[i] is not { } label) continue;
                var said = FlFall.Mlp.Logit(_fall!, x[i]) > 0;
                if (label >= 0.5f) { actual++; if (said) hit++; } else { others++; if (said) alarms++; }
            }
            var measured = TrainedFall();
            measured["DescrMetadata"] = new JsonObject { ["falls"] = actual, ["found"] = hit, ["others"] = others, ["alarms"] = alarms }.ToJsonString();
            return new Message
            {
                MessageId = message.MessageId, MessageType = "AIHData", DataType = AihJson.AihData, Payload = text,
                Ports = new Dictionary<string, string> { [_out] = text, [_modelOut] = measured.ToJsonString() }
            };
        }
        // It learns from what it processed: the windows with a label, from the weights it holds.
        // Training always starts from the model the AIM wraps and runs over every labelled window it has processed (a few windows at a time make a network forget).
        var labelled = Enumerable.Range(0, x.Count).Where(i => labels[i] is not null).ToList();
        if (labelled.Count > 0)
        {
            foreach (var i in labelled) { _seen.Add(x[i]); _seenLabels.Add(labels[i]!.Value); }
            _fall = FlFall.Mlp.Train(_fallStart!, _seen, _seenLabels, FallEpochs, _rng);
        }
        return new Message
        {
            MessageId = message.MessageId, MessageType = "AIHData", DataType = AihJson.AihData, Payload = text,
            Ports = new Dictionary<string, string> { [_out] = text, [_modelOut] = TrainedFall().ToJsonString() }
        };
    }

    // The windows of a Health Data: each Data item, base64 of 32-bit floats - 32 features, or a label and 32 features.
    private static (List<float[]> Windows, List<float?> Labels) Windows(JsonNode? health)
    {
        var windows = new List<float[]>(); var labels = new List<float?>();
        foreach (var item in (health?["HealthDataData"] as JsonArray)?.OfType<JsonObject>() ?? Enumerable.Empty<JsonObject>())
        {
            var text = item["Data"]?.GetValue<string>();
            if (string.IsNullOrEmpty(text)) continue;
            var bytes = Convert.FromBase64String(text);
            if (bytes.Length != 4 * FallFeatures && bytes.Length != 4 * (FallFeatures + 1)) throw new FormatException($"a window is {FallFeatures} floats, or a label and {FallFeatures}: this one is {bytes.Length / 4}.");
            var all = new float[bytes.Length / 4];
            Buffer.BlockCopy(bytes, 0, all, 0, bytes.Length);
            if (all.Length == FallFeatures) { windows.Add(all); labels.Add(null); }
            else { windows.Add(all[1..]); labels.Add(all[0] >= 0.5f ? 1f : 0f); }
        }
        return (windows, labels);
    }

    // The windows of one End User, each feature standardised by that End User's own mean and deviation (with one window, as they are).
    private static List<float[]> Standardised(List<float[]> windows)
    {
        if (windows.Count < 2) return windows;
        var mean = new float[FallFeatures]; var sd = new float[FallFeatures];
        for (var f = 0; f < FallFeatures; f++)
        {
            mean[f] = windows.Average(w => w[f]);
            sd[f] = MathF.Sqrt(windows.Average(w => (w[f] - mean[f]) * (w[f] - mean[f])));
            if (sd[f] < 1e-6f) sd[f] = 1;
        }
        return windows.Select(w => { var z = new float[FallFeatures]; for (var f = 0; f < FallFeatures; f++) z[f] = (w[f] - mean[f]) / sd[f]; return z; }).ToList();
    }

    // The network the AIM holds now, as an ML Model Object.
    private JsonObject TrainedFall() => new()
    {
        ["Header"] = "AIP-MLO-V1.0", ["MLModelObjectID"] = $"{_modelId}-trained",
        ["MLModelData"] = new JsonArray(new JsonObject { ["Data"] = Convert.ToBase64String(_fall!.SelectMany(BitConverter.GetBytes).ToArray()) }),
        ["DescrMetadata"] = "The fall detection network (32-256-128-64-1), trained in the Front End on the labelled windows the AIM processed"
    };

    // The model the AIM holds now: the one it wraps, trained on what it processed (the stand-in: the mean risk score and the number of AIH Data).
    public JsonObject Trained()
    {
        if (_fall is not null) return TrainedFall();
        var weights = new[] { _learned.Count == 0 ? _mean : _learned.Average(), (float)_learned.Count };
        return new JsonObject
        {
            ["Header"] = "AIP-MLO-V1.0", ["MLModelObjectID"] = $"{_modelId}-trained",
            ["MLModelData"] = new JsonArray(new JsonObject { ["Data"] = Convert.ToBase64String(weights.SelectMany(BitConverter.GetBytes).ToArray()) }),
            ["DescrMetadata"] = "Trained in the Front End by the AIM that wraps it (stand-in: mean risk score and number of AIH Data)"
        };
    }

    // The model that is wrapped: its identifier, and its mean risk score.
    public string ModelId => _modelId;
    public float MeanRiskScore => _mean;

    private static (string Risk, string? Anomaly) FromModel(float mean) => mean switch
    {
        >= 0.875f => ("Red", "Medical Condition Anomaly"),
        >= 0.625f => ("Orange", "Medical Condition Anomaly"),
        >= 0.375f => ("Yellow", "Contextual Anomaly"),
        >= 0.125f => ("Green", null),
        _ => ("Blue", null)
    };

    // The weights of a model: 32-bit floats, little endian, in the first Data item of the ML Model Object (base64), as HFL reads them.
    public static float[] Weights(JsonObject model)
    {
        var data = (model["MLModelData"] as JsonArray)?.OfType<JsonObject>().Select(o => o["Data"]?.GetValue<string>()).FirstOrDefault(d => !string.IsNullOrEmpty(d))
                   ?? throw new FormatException("the model carries no data.");
        var bytes = Convert.FromBase64String(data);
        if (bytes.Length % 4 != 0) throw new FormatException("the model is not 32-bit floats.");
        var weights = new float[bytes.Length / 4];
        Buffer.BlockCopy(bytes, 0, weights, 0, bytes.Length);
        return weights;
    }
}
