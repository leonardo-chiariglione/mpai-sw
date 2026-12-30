using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading.Tasks;

using AIF.Controller;
using Mpai.Osd.Speech;

namespace Mpai.Cae.Usc.Ees;

// The Speech Descriptors Object (MMC-SDO-V2.5) as the AIMs of Add Emotion to Speech and of Speak Model with Emotion use it to carry the speech features between them. Its Data is a
// text in the format of CAE-USC V2.5 (CAE1/V2.5/formats), and its Qualifier (TFA-SDQ-V1.5) states which: Prosodic Speech Features (what Speech Feature Analysis 1 gives Prosodic Emotion
// Insertion): one intonation, with the pitch (Hz), the intensity (the level, dB) and the duration of a syllable (s, the inverse of the speaking rate); Emotionless Speech Features
// (Speech Feature Analysis 2 to Emotion Feature Production) and Neural Speech Features (Emotion Feature Production to Neural Emotion Insertion): the three numbers pitch (Hz),
// level (dB) and speaking rate (syllables a second), in this order.
public static class SpeechDescriptors
{
    public const string Header = "MMC-SDO-V2.5";
    // The Formats the Qualifier states (TFA-SDQ-V1.5, Formats, OtherSpeechDescriptorsFormats: SpeechDescriptorsFormats.json of MPAI-TFA V1.5).
    public const string ProsodicFormat = "Prosodic Speech Features (CAE-USC V2.5)";
    public const string EmotionlessFormat = "Emotionless Speech Features (CAE-USC V2.5)";
    public const string NeuralFormat = "Neural Speech Features (CAE-USC V2.5)";

    public static string MakeProsodic(SpeechFeatures f) => Wrap(ProsodicFormat, new JsonObject
    {
        ["intonations"] = new JsonArray(new JsonObject { ["pitch"] = f.MeanF0Hz, ["intensity"] = f.RmsDb, ["duration"] = f.SpeakingRate > 0 ? 1 / f.SpeakingRate : 0 }),
        ["unit"] = "Hz, dB, s"
    });
    public static string MakeEmotionless(SpeechFeatures f) => Wrap(EmotionlessFormat, Numbers(f));
    public static string MakeNeural(SpeechFeatures f) => Wrap(NeuralFormat, Numbers(f));
    // The emotion the features are of goes with them, as a second piece of data: a Neural Emotion Insertion that is a network is given the emotion, not three numbers.
    public static string MakeNeural(SpeechFeatures f, string? category, double degree)
    {
        var made = JsonNode.Parse(MakeNeural(f))!;
        if (category is not null) made["SpeechDescriptorsData"]!.AsArray().Add(new JsonObject { ["Data"] = new JsonObject { ["EmotionCategory"] = category, ["Degree"] = degree }.ToJsonString() });
        return made.ToJsonString();
    }
    // The model utterance goes with its prosodic features, as a second piece of data: a Prosodic Emotion Insertion that is a network takes the emotion from the voice itself.
    public static string WithModel(string json, Audio model)
    {
        var made = JsonNode.Parse(json)!;
        made["SpeechDescriptorsData"]!.AsArray().Add(new JsonObject { ["Data"] = new JsonObject { ["ModelUtterance"] = Convert.ToBase64String(model.ToWav()) }.ToJsonString() });
        return made.ToJsonString();
    }
    public static Audio? ModelIn(string json)
    {
        foreach (var o in (JsonNode.Parse(json)?["SpeechDescriptorsData"] as JsonArray)?.OfType<JsonObject>() ?? [])
            if (o["Data"]?.GetValue<string>() is { } text && JsonNode.Parse(text) is JsonObject d && d["ModelUtterance"] is { } wav)
                return Audio.FromWav(Convert.FromBase64String(wav.GetValue<string>()));
        return null;
    }
    public static (string? Category, double Degree) EmotionIn(string json)
    {
        foreach (var o in (JsonNode.Parse(json)?["SpeechDescriptorsData"] as JsonArray)?.OfType<JsonObject>() ?? [])
            if (o["Data"]?.GetValue<string>() is { } text && JsonNode.Parse(text) is JsonObject d && d["EmotionCategory"] is { } c)
                return (c.GetValue<string>(), d["Degree"]?.GetValue<double>() ?? 0.5);
        return (null, 0.5);
    }

    private static JsonArray Numbers(SpeechFeatures f) => new(f.MeanF0Hz, f.RmsDb, f.SpeakingRate);

    private static string Wrap(string format, JsonNode data)
    {
        var id = Guid.NewGuid().ToString("N")[..12];
        return new JsonObject
        {
            ["Header"] = Header, ["SpeechDescriptorsObjectID"] = "sdo-" + id,
            ["SpeechDescriptorsData"] = new JsonArray(new JsonObject { ["Data"] = data.ToJsonString() }),
            ["SpeechDescriptorsQualifier"] = new JsonObject { ["Header"] = "TFA-SDQ-V1.5", ["SpeechDescriptorsQualifierID"] = "sdq-" + id, ["SubTypes"] = new JsonObject(), ["Formats"] = new JsonObject { ["OtherSpeechDescriptorsFormats"] = format } }
        }.ToJsonString();
    }

    public static SpeechFeatures Read(string json)
    {
        var root = JsonNode.Parse(json) as JsonObject ?? throw new FormatException("Speech Descriptors are a JSON object.");
        if (root["Header"]?.GetValue<string>() != Header) throw new FormatException($"Not Speech Descriptors: Header {root["Header"]}.");
        var text = (root["SpeechDescriptorsData"] as JsonArray)?.OfType<JsonObject>().Select(o => o["Data"]?.GetValue<string>()).FirstOrDefault(d => !string.IsNullOrEmpty(d))
                   ?? throw new FormatException("The Speech Descriptors carry no data.");
        var data = JsonNode.Parse(text);
        if (data is JsonArray n && n.Count == 3) return new SpeechFeatures(n[0]!.GetValue<double>(), n[1]!.GetValue<double>(), n[2]!.GetValue<double>());
        if (data is JsonObject o && o["intonations"] is JsonArray { Count: > 0 } tones && tones[0] is JsonObject t)
        {
            var duration = t["duration"]!.GetValue<double>();
            return new SpeechFeatures(t["pitch"]!.GetValue<double>(), t["intensity"]!.GetValue<double>(), duration > 0 ? 1 / duration : 0);
        }
        throw new FormatException("The Speech Descriptors data is not in the format of the speech features of CAE-USC V2.5.");
    }
}

// An Emotion (MMC-EEM-V2.5): its category (the first one named) and its Degree in [0, 1]; the Medium value, 0.5, if the Degree is not given. Where no category is named, there is no emotion.
public static class EmotionOf
{
    public static (string? Category, double Degree) Read(string json)
    {
        var root = JsonNode.Parse(json) as JsonObject ?? throw new FormatException("An Emotion is a JSON object.");
        if (root["Header"]?.GetValue<string>() != "MMC-EEM-V2.5") throw new FormatException($"Not an Emotion: Header {root["Header"]}.");
        var category = (root["EmotionCategory"] as JsonObject)?.Select(p => p.Key).FirstOrDefault();
        return (category, root["Degree"]?.GetValue<double>() ?? 0.5);
    }

    // What each category does to speech, at the Medium degree: the pitch and the rate multiplied, the level raised or lowered in dB. A RULE, not a neural network: the stand-in
    // for the network that Emotion Feature Production is in the specification.
    public static readonly IReadOnlyDictionary<string, (double Pitch, double Rate, double Db)> Table = new Dictionary<string, (double, double, double)>
    {
        ["HAPPINESS"] = (1.20, 1.15, 3), ["SADNESS"] = (0.90, 0.80, -4), ["ANGER"] = (1.10, 1.20, 6), ["FEAR"] = (1.25, 1.25, 0),
        ["CALMNESS"] = (0.95, 0.90, -2), ["DISGUST"] = (0.95, 0.90, 1), ["HURT"] = (0.95, 0.90, -1), ["PRIDE/SHAME"] = (0.95, 0.95, -1), ["RETROSPECTION"] = (0.95, 0.90, -2)
    };

    // The target the features of the emotionless speech move to for an emotion of a degree: the table at the Medium degree, stronger above it and weaker below.
    public static SpeechFeatures Target(SpeechFeatures own, string? category, double degree)
    {
        if (category is null || !Table.TryGetValue(category, out var t)) return own;
        var s = degree / 0.5;
        return new SpeechFeatures(own.MeanF0Hz * Math.Pow(t.Pitch, s), own.RmsDb + t.Db * s, own.SpeakingRate * Math.Pow(t.Rate, s));
    }
}

internal static class Insertion
{
    // The speech moved from its own features towards the target ones, `mix` of the way (1: all the way), and no further than `bounds`: what an emotion does to speech. The absolute level
    // and rate of a model utterance say how it was recorded and who spoke it, not the emotion (2026-12-06: a quiet recording of sadness made the speech inaudible, and a fast one speeded
    // it up 1.6 times, to what could not be understood), so Prosodic Emotion Insertion keeps to the small bounds Model; the features of an emotion, which Emotion Feature Production
    // makes from the table of EmotionOf at the Degree asked, are given more room (Emotion). The peaks are kept below clipping.
    public sealed record Bounds(double PitchLow, double PitchHigh, double RateLow, double RateHigh, double Db, double? LevelTo = null);
    public const double SpeechLevelDb = -26;
    public static readonly Bounds Model = new(0.87, 1.15, 0.8, 1.2, 4, SpeechLevelDb), Emotion = new(0.7, 1.5, 0.7, 1.5, 8);

    public static Audio Apply(Audio speech, SpeechFeatures target, double mix = 1, Bounds? bounds = null)
    {
        bounds ??= Emotion;
        var own = Prosody.Measure(speech);
        double Ratio(double to, double from, double low, double high) => to > 0 && from > 0 ? Math.Clamp(Math.Pow(to / from, mix), low, high) : 1;
        // Prosodic Emotion Insertion: the level of the speech given is not that of speech heard (a recording may be very quiet or very loud): it is brought to a usual level of speech
        // (-26 dB below full scale, RMS of the active frames), and the level of the emotion is added to that.
        var gainDb = Math.Clamp((target.RmsDb - own.RmsDb) * mix, -bounds.Db, bounds.Db) + (bounds.LevelTo is { } level && own.RmsDb < 0 ? level - own.RmsDb : 0);
        var result = Prosody.Modify(speech, Ratio(target.MeanF0Hz, own.MeanF0Hz, bounds.PitchLow, bounds.PitchHigh), Ratio(target.SpeakingRate, own.SpeakingRate, bounds.RateLow, bounds.RateHigh), Math.Pow(10, gainDb / 20));
        var peak = result.Samples.Length == 0 ? 0 : result.Samples.Max(x => Math.Abs((int)x));
        if (peak > 26000) result = new Audio(result.Samples.Select(x => (short)(x * 26000.0 / peak)).ToArray(), result.Rate);
        return result;
    }

    public static Message Give(Message m, string id, string port, string type, string json) =>
        new() { MessageId = m.MessageId, MessageType = type, DataType = type, Payload = json, Ports = new Dictionary<string, string> { [port] = json } };

    public static string? Get(Message m, string key) => m.Ports.TryGetValue(key, out var v) && !string.IsNullOrWhiteSpace(v) ? v : null;
}

// CAE-SFA-V2.5, Speech Feature Analysis 1: the Model Utterance (a speech segment that shows the emotion) in, its prosodic speech features out. Runs when it has the Mode Selector
// (which says the prosodic pathway is the one asked for) and the Model Utterance.
public sealed class SfaAimProcessor(string instanceId, string selectorKey, string utteranceKey, string outputKey, bool carryModel = false) : IAimProcessor
{
    public string InstanceId { get; } = instanceId;

    public Task<Message> ProcessAsync(Message message)
    {
        if (Insertion.Get(message, selectorKey) is null || Insertion.Get(message, utteranceKey) is not string utterance)
            return Task.FromResult(Message.Error(message.MessageId, InstanceId, "CAE-SFA-V2.5: it needs the Mode Selector and the Model Utterance."));
        try
        {
            var model = SpeechObject.Read(utterance).Single();
            var made = SpeechDescriptors.MakeProsodic(Prosody.Measure(model));
            if (carryModel) made = SpeechDescriptors.WithModel(made, model);
            return Task.FromResult(Insertion.Give(message, InstanceId, outputKey, "MMC-SDO-V2.5", made));
        }
        catch (Exception ex) when (ex is FormatException or InvalidOperationException) { return Task.FromResult(Message.Error(message.MessageId, InstanceId, "CAE-SFA-V2.5: " + ex.Message)); }
    }
}

// CAE-SFB-V2.5, Speech Feature Analysis 2: the Emotionless Speech in, its speech features out (for Emotion Feature Production). Where a Module wires a Mode Selector to it (Emotion
// Enhanced Speech), the Controller fires it only when that has arrived; Add Emotion to Speech has none.
public sealed class SfbAimProcessor(string instanceId, string speechKey, string outputKey) : IAimProcessor
{
    public string InstanceId { get; } = instanceId;

    public Task<Message> ProcessAsync(Message message)
    {
        if (Insertion.Get(message, speechKey) is not string speech)
            return Task.FromResult(Message.Error(message.MessageId, InstanceId, "CAE-SFB-V2.5: it needs the Emotionless Speech."));
        try
        {
            var f = Prosody.Measure(SpeechObject.Read(speech).Single());
            return Task.FromResult(Insertion.Give(message, InstanceId, outputKey, "MMC-SDO-V2.5", SpeechDescriptors.MakeEmotionless(f)));
        }
        catch (Exception ex) when (ex is FormatException or InvalidOperationException) { return Task.FromResult(Message.Error(message.MessageId, InstanceId, "CAE-SFB-V2.5: " + ex.Message)); }
    }
}

// CAE-EFP-V2.5, Emotion Feature Production: the features of the Emotionless Speech, the Language Selector and the Emotion in; the Neural Speech Features out: where the features of
// speech with that emotion lie, for that language. The specification has a neural network here; this is the rule of EmotionOf.Table (the Language Selector is not used).
public sealed class EfpAimProcessor(string instanceId, string featuresKey, string languageKey, string emotionKey, string outputKey) : IAimProcessor
{
    public string InstanceId { get; } = instanceId;

    public Task<Message> ProcessAsync(Message message)
    {
        if (Insertion.Get(message, featuresKey) is not string features || Insertion.Get(message, emotionKey) is not string emotion)
            return Task.FromResult(Message.Error(message.MessageId, InstanceId, "CAE-EFP-V2.5: it needs the Emotionless Speech Features and the Emotion."));
        try
        {
            var own = SpeechDescriptors.Read(features);
            var (category, degree) = EmotionOf.Read(emotion);
            return Task.FromResult(Insertion.Give(message, InstanceId, outputKey, "MMC-SDO-V2.5", SpeechDescriptors.MakeNeural(EmotionOf.Target(own, category, degree), category, degree)));
        }
        catch (Exception ex) when (ex is FormatException or InvalidOperationException) { return Task.FromResult(Message.Error(message.MessageId, InstanceId, "CAE-EFP-V2.5: " + ex.Message)); }
    }
}

// CAE-PEI-V2.5, Prosodic Emotion Insertion: the Emotionless Speech and the Prosodic Speech Features of the model utterance in; the speech with the model's pitch, level and rate
// out. The Emotion List says how far: the Medium degree is all the way, a lower one part of the way, a higher one (to 1) a little beyond.
public sealed class PeiAimProcessor(string instanceId, string speechKey, string featuresKey, string emotionKey, string outputKey, IndexTts? network = null) : IAimProcessor
{
    public string InstanceId { get; } = instanceId;

    public Task<Message> ProcessAsync(Message message)
    {
        if (Insertion.Get(message, speechKey) is not string speech || Insertion.Get(message, featuresKey) is not string features)
            return Task.FromResult(Message.Error(message.MessageId, InstanceId, "CAE-PEI-V2.5: it needs the Emotionless Speech and the Prosodic Speech Features."));
        try
        {
            var degree = Insertion.Get(message, emotionKey) is string e ? EmotionOf.Read(e).Degree : 0.5;
            var given = SpeechObject.Read(speech).Single();
            var result = network is not null && SpeechDescriptors.ModelIn(features) is { } model ? network.SpeakAs(given, model, degree)
                       : Insertion.Apply(given, SpeechDescriptors.Read(features), Math.Clamp(degree / 0.5, 0, 1.5), Insertion.Model);
            return Task.FromResult(Insertion.Give(message, InstanceId, outputKey, SpeechObject.Header, SpeechObject.Make("pei-" + Guid.NewGuid().ToString("N")[..12], result)));
        }
        catch (Exception ex) when (ex is FormatException or InvalidOperationException) { return Task.FromResult(Message.Error(message.MessageId, InstanceId, "CAE-PEI-V2.5: " + ex.Message)); }
    }
}

// CAE-NEI-V2.5, Neural Emotion Insertion: the Emotionless Speech and the Neural Speech Features (the target) in; the speech moved to the target out.
public sealed class NeiAimProcessor(string instanceId, string speechKey, string featuresKey, string outputKey, IndexTts? network = null) : IAimProcessor
{
    public string InstanceId { get; } = instanceId;

    public Task<Message> ProcessAsync(Message message)
    {
        if (Insertion.Get(message, speechKey) is not string speech || Insertion.Get(message, featuresKey) is not string features)
            return Task.FromResult(Message.Error(message.MessageId, InstanceId, "CAE-NEI-V2.5: it needs the Emotionless Speech and the Neural Speech Features."));
        try
        {
            var given = SpeechObject.Read(speech).Single();
            var (category, degree) = SpeechDescriptors.EmotionIn(features);
            var result = network is not null && category is not null ? network.Speak(given, category, degree) : Insertion.Apply(given, SpeechDescriptors.Read(features));
            return Task.FromResult(Insertion.Give(message, InstanceId, outputKey, SpeechObject.Header, SpeechObject.Make("nei-" + Guid.NewGuid().ToString("N")[..12], result)));
        }
        catch (Exception ex) when (ex is FormatException or InvalidOperationException) { return Task.FromResult(Message.Error(message.MessageId, InstanceId, "CAE-NEI-V2.5: " + ex.Message)); }
    }
}
