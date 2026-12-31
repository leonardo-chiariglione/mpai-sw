using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading.Tasks;

using AIF.Controller;

namespace Mpai.Pgm;

// PGM-ASE-V1.0 - AUDIO SCENE ENHANCEMENT and four of its Sub-AIMs (the fifth, Audio Scene Description, is AsdAim in AudioEvents.cs). N-107, 2026-12-31.
//
//   Audio Object -> ASD -> Audio Scene Descriptors -> AEA (Acoustic Profile), AII (Audio Object Types) -> ASM (Ranked Audio Objects) -> EAM -> Enhanced Audio Scene Descriptors
//
// The specification says what goes in and out of each and leaves the methods to the implementer; the methods used are said at each AIM.
// REQUESTS TO DOMAIN ACCESS AND PRIVATE STORAGE are made only when the Request of A-User Control allows them (DomainPolicy.Query, Storage). As the figure of PGM-ASE has it (2026-12-31), each
// Sub-AIM gives its Responses and its Requests to Enhanced Audio Multiplexing, and only that AIM gives them out of the Composite. Audio Instance Identification is the one that asks Domain Access.
// A Response of theirs is used from the next Audio Object on ("in general during a subsequent processing cycle").
internal static class AudioScene
{
    public const string Bao = "OSD-BAO-V1.5", Bas = "OSD-BAS-V1.5", Ead = "OSD-EAD-V1.5", Acp = "CAE-ACP-V1.0", Aot = "PGM-AOT-V1.0", Rao = "PGM-RAO-V1.0",
                        Sar = "PGM-SAR-V1.0", Dom = "PGM-DOM-V1.0", Ihi = "PGM-IHI-V1.0";

    // The Audio Objects a scene carries, each with its identifier.
    public static List<(string Id, JsonObject Object)> Objects(JsonObject scene)
    {
        var all = new List<(string, JsonObject)>();
        foreach (var member in scene["BasicAudioSceneDescriptorsData"] as JsonArray ?? [])
            if ((member?["AObjectIDOrAObject"] as JsonArray)?.FirstOrDefault() is JsonObject o)
                all.Add(((string?)o["BasicAudioObjectID"] ?? $"audio-object-{all.Count + 1}", o));
        return all;
    }

    // 16 kHz, 16 bit, mono PCM as samples from -1 to 1.
    public static float[] Samples(byte[] pcm)
    {
        var x = new float[pcm.Length / 2];
        for (var i = 0; i < x.Length; i++) x[i] = BitConverter.ToInt16(pcm, i * 2) / 32768f;
        return x;
    }

    // The level of the loudest 0.1 s, in dBFS (of the RMS value); -120 when there is nothing.
    public static double Level(float[] x)
    {
        const int N = 1600;
        double loudest = 0;
        for (var at = 0; at < x.Length; at += N)
        {
            var n = Math.Min(N, x.Length - at);
            double s = 0;
            for (var i = at; i < at + n; i++) s += x[i] * x[i];
            loudest = Math.Max(loudest, s / n);
        }
        return loudest <= 1e-12 ? -120 : 10 * Math.Log10(loudest);
    }

    public static bool Asked(string? requirement) => requirement is "required" or "optional";
    public static bool MayQueryDomain(JsonObject? rq) => Asked((string?)rq?["DomainPolicy"]?["Query"]);
    public static bool MayWrite(JsonObject? rq, string category) => (rq?["Storage"]?["Write"] as JsonArray)?.Any(w => (string?)w?["Category"] == category) == true;
    public static bool MayRead(JsonObject? rq, string category) => (rq?["Storage"]?["Read"] as JsonArray)?.Any(r => (string?)r == category) == true;

    // The Request to Private Storage that writes one content.
    public static JsonObject Write(PgmAim.Session session, string source, string category, JsonObject content)
    {
        var q = new JsonObject { ["Header"] = Ihi, ["Mode"] = Auc.Request };
        session.Stamp(q);
        q["ExchangeID"] = PgmAim.NewId("ihi"); q["ExchangeTime"] = PgmAim.Time();
        q["SourceAIM"] = source; q["Subject"] = "audio";
        q["Write"] = new JsonArray(new JsonObject { ["Category"] = category, ["Content"] = content.DeepClone() });
        return q;
    }

    // The Sub-AIMs whose Responses and Requests Enhanced Audio Multiplexing takes, by Port Number (from 1): AII, ASD, ASM, AEA.
    public const int FromAii = 1, FromAsd = 2, FromAsm = 3, FromAea = 4;

    // The Responses of the Sub-AIMs to one Request, as one: the properties each speaks of, together; missing where one is missing; failed where one failed.
    public static JsonObject? Merged(IReadOnlyList<JsonObject> responses)
    {
        if (responses.Count == 0) return null;
        if (responses.FirstOrDefault(r => (string?)r["AudioOutcome"]?["Outcome"] == "failed") is { } failed) return (JsonObject)failed.DeepClone();
        var one = (JsonObject)(responses.FirstOrDefault(r => (string?)r["AudioOutcome"]?["Outcome"] == "partial") ?? responses[0]).DeepClone();
        var fulfilment = new JsonObject();
        foreach (var response in responses)
            foreach (var (property, done) in response["AudioOutcome"]?["PropertyFulfilment"] as JsonObject ?? []) fulfilment[property] = done?.DeepClone();
        if (fulfilment.Count > 0) one["AudioOutcome"]!["PropertyFulfilment"] = fulfilment;
        var missing = responses.Select(r => (string?)r["Reason"]?["Description"]).OfType<string>().Where(d => d.StartsWith(NotProduced, StringComparison.Ordinal)).Select(d => d[NotProduced.Length..]).ToList();
        if (missing.Count > 0) one["Reason"]!["Description"] = NotProduced + string.Join(", ", missing);
        return one;
    }

    private const string NotProduced = "not produced: ";

    // The Requests of the Sub-AIMs to Private Storage, as one: what each writes and reads.
    public static JsonObject? MergedHistory(IReadOnlyList<JsonObject> requests)
    {
        if (requests.Count == 0) return null;
        var one = (JsonObject)requests[0].DeepClone();
        one["ExchangeID"] = PgmAim.NewId("ihi"); one["SourceAIM"] = EamAim.Source;
        foreach (var what in new[] { "Write", "Read" })
        {
            var all = requests.SelectMany(r => r[what] as JsonArray ?? []).Select(x => x!.DeepClone()).ToArray();
            if (all.Length > 0) one[what] = new JsonArray(all); else one.Remove(what);
        }
        return one;
    }

    // The Response to a Request: for each property the Request asks for and this AIM can speak of, whether it was produced.
    public static JsonObject Response(JsonObject? rq, IReadOnlyDictionary<string, bool> produced, string? failure = null)
    {
        var rs = Auc.Make(Auc.Cxt, Auc.Response, PgmAim.Session.Of(rq), rq is null ? "" : Auc.IdOf(rq), (string?)rq?["Goal"]?["Objective"] ?? "Describe the audio scene");
        var fulfilment = new JsonObject();
        var missing = new List<string>();
        foreach (var (property, requirement) in rq?["Audio"]?["Properties"] as JsonObject ?? [])
        {
            if (!produced.TryGetValue(property, out var done)) continue;
            if (!Asked((string?)requirement)) { fulfilment[property] = "not_requested"; continue; }
            fulfilment[property] = done ? "produced" : "missing";
            if (!done && (string?)requirement == "required") missing.Add(property);
        }
        var outcome = new JsonObject { ["Outcome"] = failure is not null ? "failed" : missing.Count > 0 ? "partial" : "produced", ["ChannelState"] = failure is not null ? "inactive" : "active" };
        if (fulfilment.Count > 0) outcome["PropertyFulfilment"] = fulfilment;
        rs["Outcome"] = failure is not null ? "not_achieved" : missing.Count > 0 ? "achieved_differently" : "achieved";
        if (failure is not null) rs["Reason"] = new JsonObject { ["Code"] = "no_signal", ["Description"] = failure };
        else if (missing.Count > 0) rs["Reason"] = new JsonObject { ["Code"] = "insufficient_data", ["Description"] = NotProduced + string.Join(", ", missing) };
        rs["AudioOutcome"] = outcome;
        return rs;
    }
}

// PGM-AEA-V1.0 - Acoustic Environment Analysis. The Acoustic Profile of the scene.
// METHOD. What the scene already says of its acoustics (its AcousticProfile) is kept. The decay times (EDT, RT20) are measured on a short impulsive sound (a Knock), by integrating its
// energy backwards from the end (Schroeder): the sound of an impulse after it has ended is the room's. Any other sound - a bell rings by itself, a person speaks - says nothing safe
// about the room, and then nothing is said. Reflectivity, diffusion and absorption are not estimated from one Audio Object. What is not measured is absent from the profile, and
// "missing" in the Response; no value is made up.
public sealed class AeaAim : PgmAim
{
    private readonly string _scene, _request, _domainIn, _historyIn, _profile, _response, _domainOut, _historyOut;

    public AeaAim(string instanceId, AimPortReader ports) : base(instanceId, ports)
    {
        _scene = In(AudioScene.Bas); _request = In(Auc.Cxt); _domainIn = In(AudioScene.Dom); _historyIn = In(AudioScene.Ihi);
        _profile = Out(AudioScene.Acp); _response = Out(Auc.Cxt); _domainOut = Out(AudioScene.Dom); _historyOut = Out(AudioScene.Ihi);
    }

    public override Task<Message> ProcessAsync(Message message)
    {
        if (Read(message, _scene) is not { } scene) return Done(Give(message, []));
        var profile = scene["AcousticProfile"]?.DeepClone() as JsonObject ?? new JsonObject { ["Header"] = AudioScene.Acp, ["AcousticProfileID"] = NewId("acp") };
        if (profile["Reverberation"] is null && AudioEvents.EventOf(scene) is { Class: AudioEvents.Knock })
            foreach (var (_, sound) in AudioScene.Objects(scene))
                if (AudioEvents.PcmOf(sound) is { } pcm && Decay(AudioScene.Samples(pcm)) is { } d)
                {
                    profile["Reverberation"] = new JsonArray(new JsonObject
                    {
                        ["RT20"] = new JsonObject { ["Header"] = "OSD-PLT-V1.5", ["PlotID"] = NewId("plt"), ["Plot"] = new JsonObject { ["2D"] = new JsonArray(new JsonArray(1000.0, Math.Round(d.Rt20, 3))) } },
                        ["EDT"] = Math.Round(d.Edt, 3)
                    });
                    break;
                }
        var outputs = new List<(string, JsonNode?)> { (_profile, profile) };
        if (Read(message, _request) is { } rq && Auc.IsRequest(rq)) outputs.Add((_response, AudioScene.Response(rq, Produced(profile))));
        return Done(Give(message, outputs));
    }

    public static Dictionary<string, bool> Produced(JsonObject? profile) =>
        new[] { "Reflectivity", "Reverberation", "Diffusion", "Absorption", "Doppler" }.ToDictionary(p => p, p => profile?[p] is not null);

    // The decay times after the peak, in seconds: EDT from the first 10 dB, RT20 from -5 to -25 dB, each extended to 60 dB. Null when the sound does not fall 25 dB before the noise.
    public static (double Edt, double Rt20)? Decay(float[] x, int rate = 16000)
    {
        if (x.Length < rate / 10) return null;
        var peak = 0;
        for (var i = 1; i < x.Length; i++) if (Math.Abs(x[i]) > Math.Abs(x[peak])) peak = i;
        // the noise: the mean energy of the last tenth of the recording; the sound ends where 10 ms of it are no louder than twice the noise
        var tail = x.Length / 10;
        double noise = 0;
        for (var i = x.Length - tail; i < x.Length; i++) noise += x[i] * x[i];
        noise /= tail;
        var step = rate / 100;
        var end = peak + step;
        while (end + step <= x.Length)
        {
            double s = 0;
            for (var i = end; i < end + step; i++) s += x[i] * x[i];
            if (s / step <= 2 * noise + 1e-12) break;
            end += step;
        }
        end = Math.Min(end, x.Length);
        var left = new double[end - peak + 1];
        for (var i = end - 1; i >= peak; i--) left[i - peak] = left[i - peak + 1] + Math.Max(0, x[i] * x[i] - noise);
        if (left[0] <= 0) return null;
        double? At(double db) { var e = left[0] * Math.Pow(10, db / 10); for (var i = 0; i < left.Length - 1; i++) if (left[i] <= e) return i / (double)rate; return null; }
        // 10 dB more than is read: the end of the integration bends the curve down
        if (At(-10) is not { } t10 || At(-5) is not { } t5 || At(-25) is not { } t25 || At(-35) is null) return null;
        return (6 * t10, 3 * (t25 - t5));
    }
}

// PGM-AII-V1.0 - Audio Instance Identification. The type of each Audio Object of the scene.
// METHOD. A Bell and a Knock are recognised by Audio Scene Description, and those are the types an A-User is told to wait for: they are kept as they are. Any other sound is classified by
// YAMNet, the classifier of Audio Instance Identification of the CAE reference software (Mpai.Cae.Aii), when the settings YamnetModel and YamnetClassMap give it; without it the type is
// what Audio Scene Description says (Silence, Other). A type validated by Domain Access, or known from Interaction History for the same Audio Object, is taken where the
// classification gives none.
public sealed class AiiAim : PgmAim
{
    public const string ModelSetting = "YamnetModel", ClassesSetting = "YamnetClassMap";
    public const string Source = "PGM-AII-V1.0", Category = "AudioObjectTypes";
    private const double Enough = 0.1;                   // the mean score over the frames below which YAMNet is taken not to know (its 521 scores are independent, and low for a short sound)

    private readonly string _request, _scene, _domainIn, _historyIn, _response, _types, _domainOut, _historyOut;
    private readonly Func<float[], (string Label, double Score)?>? _classify;
    private readonly Dictionary<string, string> _validated = new(), _remembered = new();
    private readonly Queue<string> _order = new();       // of the two above: only the latest are kept
    private (string Query, string Target)? _asked;
    private JsonObject? _rq;

    public AiiAim(string instanceId, AimPortReader ports, Func<float[], (string Label, double Score)?>? classify = null) : base(instanceId, ports)
    {
        _classify = classify;
        _request = In(Auc.Cxt); _scene = In(AudioScene.Bas); _domainIn = In(AudioScene.Dom); _historyIn = In(AudioScene.Ihi);
        _response = Out(Auc.Cxt); _types = Out(AudioScene.Aot); _domainOut = Out(AudioScene.Dom); _historyOut = Out(AudioScene.Ihi);
    }

    public override Task<Message> ProcessAsync(Message message)
    {
        var asks = Read(message, _request) is { } r && Auc.IsRequest(r);
        if (asks) _rq = Read(message, _request);
        if (Read(message, _domainIn) is { } d && (string?)d["Mode"] == Auc.Response && _asked is { } q && (string?)d["RequestID"] == q.Query)
        {
            _asked = null;
            if ((d["ValidatedClasses"] as JsonArray)?.Select(ClassOf).FirstOrDefault(c => c is not null) is { } c) Keep(_validated, q.Target, c);
        }
        if (Read(message, _historyIn) is { } h && (string?)h["Mode"] == Auc.Response)
            foreach (var item in h["Items"] as JsonArray ?? [])
                if ((string?)item?["Category"] == Category)
                    foreach (var t in item!["Content"]?["Types"] as JsonArray ?? [])
                        if ((string?)t?["AudioObjectID"] is { } of && (string?)t["ObjectType"] is { } known && known != AudioEvents.Other) Keep(_remembered, of, known);
        if (Read(message, _scene) is not { } scene) return Done(Give(message, []));

        var session = _rq is null ? Session.Of(null) : Session.Of(_rq);
        var types = new JsonArray();
        var unknown = new List<string>();
        var objects = AudioScene.Objects(scene);
        var heard = objects.Count == 1 ? AudioEvents.EventOf(scene)?.Class : null;
        foreach (var (id, sound) in objects)
        {
            var pcm = AudioEvents.PcmOf(sound);
            var type = heard ?? (pcm is null ? AudioEvents.Other : AudioEvents.Classify(pcm).Class);
            double? score = null; var basis = "classification";
            if (type == AudioEvents.Other && pcm is not null && _classify?.Invoke(AudioScene.Samples(pcm)) is { } found && found.Score >= Enough) (type, score) = (found.Label, found.Score);
            else if (type == AudioEvents.Other && _validated.TryGetValue(id, out var v)) (type, basis) = (v, "domain");
            else if (type == AudioEvents.Other && _remembered.TryGetValue(id, out var m)) (type, basis) = (m, "history");
            if (type == AudioEvents.Other) unknown.Add(id);
            var entry = new JsonObject { ["AudioObjectID"] = id, ["ObjectType"] = type };
            if (score is { } s) entry["Confidence"] = Math.Round(Math.Clamp(s, 0, 1), 3);
            entry["Basis"] = new JsonArray((JsonNode)basis);
            types.Add((JsonNode)entry);
        }
        var given = new JsonObject { ["Header"] = AudioScene.Aot };
        session.Stamp(given);
        given["AudioObjectTypesID"] = NewId("aot"); given["AudioObjectTypesTime"] = Time(); given["Types"] = types;

        var outputs = new List<(string, JsonNode?)> { (_types, given) };
        if (asks) outputs.Add((_response, AudioScene.Response(_rq, Produced(given))));
        // what it writes to Private Storage, and what it reads back there
        var (writes, reads) = (AudioScene.MayWrite(_rq, Category), AudioScene.MayRead(_rq, Category));
        if (writes || reads)
        {
            var exchange = AudioScene.Write(session, Source, Category, given);
            if (!writes) exchange.Remove("Write");
            if (reads) exchange["Read"] = new JsonArray(new JsonObject { ["Category"] = Category });
            outputs.Add((_historyOut, exchange));
        }
        // what the classification does not know is asked of Domain Access, if the Request allows it: one object at a time, as a Port carries one Data
        if (unknown.Count > 0 && AudioScene.MayQueryDomain(_rq))
        {
            var ask = new JsonObject { ["Header"] = AudioScene.Dom, ["Mode"] = Auc.Request };
            session.Stamp(ask);
            ask["QueryID"] = NewId("dom"); ask["QueryTime"] = Time(); ask["SourceAIM"] = Source; ask["Subject"] = "audio";
            ask["Targets"] = new JsonArray((JsonNode)unknown[0]);
            ask["RequestedOperations"] = new JsonObject { ["ResolveAmbiguities"] = true };
            ask["AudioSceneDescriptors"] = scene.DeepClone();
            _asked = ((string)ask["QueryID"]!, unknown[0]);
            outputs.Add((_domainOut, ask));
        }
        return Done(Give(message, outputs));
    }

    public static Dictionary<string, bool> Produced(JsonObject? types) => new()
    {
        ["ObjectIdentifiers"] = (types?["Types"] as JsonArray)?.Any(t => (string?)t?["ObjectType"] is { } of && of != AudioEvents.Other) == true
    };

    // A class of a Domain Response is a URI: the type is its last part (".../ontology#Doorbell": Doorbell).
    internal static string? ClassOf(JsonNode? c) => c is JsonValue v && v.TryGetValue<string>(out var uri) && uri.TrimEnd('/', '#') is { Length: > 0 } s ? s[(s.LastIndexOfAny(['/', '#']) + 1)..] : null;

    private void Keep(Dictionary<string, string> where, string id, string type)
    {
        where[id] = type;
        _order.Enqueue(id);
        while (_order.Count > 100) { var old = _order.Dequeue(); if (!_order.Contains(old)) { _validated.Remove(old); _remembered.Remove(old); } }
    }
}

// PGM-ASM-V1.0 - Audio Salience Mapping (not the Audio Scene Manager CAE-ASM). The Audio Objects ranked by salience.
// METHOD. Three components from 0 to 1, their mean the score. Physical: the level of the loudest 0.1 s, -60 dBFS being 0 and 0 dBFS 1. Semantic: 1 for a sound that calls for attention
// (bell, knock, alarm, speech ...), 0.5 for another. Contextual: 1 for the type that A-User Control waits for or that Domain Access calls salient, 0 for another type while one is
// waited for, 0.5 when none is. Silence scores 0.
public sealed class AsmAim : PgmAim
{
    public const string Source = "PGM-ASM-V1.0", Category = "SalienceResults";
    private static readonly string[] Calling = ["bell", "knock", "ding-dong", "alarm", "siren", "speech", "shout", "scream", "cry", "horn", "telephone", "buzzer"];

    private readonly string _scene, _profile, _types, _request, _domainIn, _historyIn, _ranked, _response, _domainOut, _historyOut;
    private JsonObject? _rq;
    private string[] _salient = [];                      // the classes Domain Access called salient last

    public AsmAim(string instanceId, AimPortReader ports) : base(instanceId, ports)
    {
        _scene = In(AudioScene.Bas); _profile = In(AudioScene.Acp); _types = In(AudioScene.Aot); _request = In(Auc.Cxt); _domainIn = In(AudioScene.Dom); _historyIn = In(AudioScene.Ihi);
        _ranked = Out(AudioScene.Rao); _response = Out(Auc.Cxt); _domainOut = Out(AudioScene.Dom); _historyOut = Out(AudioScene.Ihi);
    }

    public override Task<Message> ProcessAsync(Message message)
    {
        var asks = Read(message, _request) is { } r && Auc.IsRequest(r);
        if (asks) _rq = Read(message, _request);
        if (Read(message, _domainIn) is { } d && (string?)d["Mode"] == Auc.Response && (string?)d["Subject"] == "audio" && d["SalientClasses"] is JsonArray classes)
            _salient = classes.Select(AiiAim.ClassOf).OfType<string>().ToArray();
        if (Read(message, _scene) is not { } scene) return Done(Give(message, []));

        var session = Session.Of(_rq);
        var types = (Read(message, _types)?["Types"] as JsonArray ?? []).OfType<JsonObject>().GroupBy(t => (string)t["AudioObjectID"]!).ToDictionary(g => g.Key, g => (string)g.First()["ObjectType"]!);
        var waited = (_rq?["Goal"]?["Constraints"] as JsonArray ?? []).Select(c => (string?)c).OfType<string>().Where(c => c.StartsWith(BknAim.AudioEventPrefix, StringComparison.Ordinal))
                     .Select(c => c[BknAim.AudioEventPrefix.Length..].Trim()).Concat(_salient).ToArray();
        var scored = AudioScene.Objects(scene).Select(o =>
        {
            var type = types.GetValueOrDefault(o.Id, AudioEvents.Other);
            var level = AudioEvents.PcmOf(o.Object) is { } pcm ? AudioScene.Level(AudioScene.Samples(pcm)) : -120;
            var silent = type == AudioEvents.Silence;
            double physical = silent ? 0 : Math.Clamp((level + 60) / 60, 0, 1);
            double semantic = silent ? 0 : Calling.Any(c => type.Contains(c, StringComparison.OrdinalIgnoreCase)) ? 1 : 0.5;
            double contextual = silent ? 0 : waited.Length == 0 ? 0.5 : waited.Contains(type, StringComparer.OrdinalIgnoreCase) ? 1 : 0;
            return (o.Id, Score: Math.Round((physical + semantic + contextual) / 3, 3), physical, semantic, contextual);
        }).OrderByDescending(o => o.Score).ToList();

        var ranked = new JsonObject { ["Header"] = AudioScene.Rao };
        session.Stamp(ranked);
        ranked["RankedAudioObjectsID"] = NewId("rao"); ranked["RankedAudioObjectsTime"] = Time();
        ranked["Ranking"] = new JsonArray(scored.Select((o, n) => (JsonNode)new JsonObject
        {
            ["AudioObjectID"] = o.Id, ["Rank"] = n + 1, ["SalienceScore"] = o.Score,
            ["Components"] = new JsonObject { ["Physical"] = Math.Round(o.physical, 3), ["Semantic"] = o.semantic, ["Contextual"] = o.contextual }
        }).ToArray());
        var outputs = new List<(string, JsonNode?)> { (_ranked, ranked) };
        if (asks) outputs.Add((_response, AudioScene.Response(_rq, Produced(true))));
        if (AudioScene.MayWrite(_rq, Category)) outputs.Add((_historyOut, AudioScene.Write(session, Source, Category, Results(session, ranked))));
        return Done(Give(message, outputs));
    }

    public static Dictionary<string, bool> Produced(bool done) => new() { ["RankedObjects"] = done };

    // The Salience Results (PGM-SAR): the ranking, as it is kept in the Interaction History.
    private static JsonObject Results(Session session, JsonObject ranked)
    {
        var o = new JsonObject { ["Header"] = AudioScene.Sar };
        session.Stamp(o);
        o["SalienceResultsID"] = NewId("sar"); o["SalienceResultsTime"] = Time(); o["RankedAudioObjects"] = ranked.DeepClone();
        return o;
    }
}

// PGM-EAM-V1.0 - Enhanced Audio Multiplexing. What the others found, put together by Audio Object in the Enhanced Audio Scene Descriptors; it finds nothing new. Their Responses to A-User Control
// become one, and so do their Requests to Private Storage; of their Audio Domain Requests the first is given, as a Port carries one Data at a time.
// An Entity is named for the type of its sound ("bell-<id>"), as the AIMs of the A-User read it. The type YAMNet gave, with its score, is also the Basic Audio Object Identifier of the
// Audio Object; the Descriptive Metadata of the scene ("Audio Event: Bell; ...") goes on as it came.
public sealed class EamAim : PgmAim
{
    public const string Source = "PGM-EAM-V1.0";
    private readonly string _scene, _profile, _types, _ranked, _enhanced, _response, _domainOut, _historyOut;
    private readonly string[] _responses, _domains, _histories;

    public EamAim(string instanceId, AimPortReader ports) : base(instanceId, ports)
    {
        _scene = In(AudioScene.Bas); _profile = In(AudioScene.Acp); _types = In(AudioScene.Aot); _ranked = In(AudioScene.Rao);
        string[] Each(string type) => [In(type, AudioScene.FromAii), In(type, AudioScene.FromAsd), In(type, AudioScene.FromAsm), In(type, AudioScene.FromAea)];
        (_responses, _domains, _histories) = (Each(Auc.Cxt), Each(AudioScene.Dom), Each(AudioScene.Ihi));
        _enhanced = Out(AudioScene.Ead); _response = Out(Auc.Cxt); _domainOut = Out(AudioScene.Dom); _historyOut = Out(AudioScene.Ihi);
    }

    public override Task<Message> ProcessAsync(Message message)
    {
        List<JsonObject> Given(string[] ports) => ports.Select(p => Read(message, p)).OfType<JsonObject>().ToList();
        var passed = new List<(string, JsonNode?)>
        {
            (_response, AudioScene.Merged(Given(_responses))), (_domainOut, Given(_domains).FirstOrDefault()), (_historyOut, AudioScene.MergedHistory(Given(_histories)))
        };
        if (Read(message, _scene) is not { } scene) return Done(Give(message, passed));
        var types = Read(message, _types);
        var typed = (types?["Types"] as JsonArray ?? []).OfType<JsonObject>().GroupBy(t => (string)t["AudioObjectID"]!).ToDictionary(g => g.Key, g => g.First());
        var names = new Dictionary<string, string>();
        var entities = new JsonArray();
        foreach (var (id, sound) in AudioScene.Objects(scene))
        {
            var type = typed.TryGetValue(id, out var t) ? (string)t["ObjectType"]! : "audio";
            names[id] = System.Text.RegularExpressions.Regex.Replace(type.ToLowerInvariant(), "[^a-z0-9]+", "-").Trim('-') + "-" + id;
            var audio = (JsonObject)sound.DeepClone();
            if (t?["Confidence"] is { } confidence)
            {
                if (audio["BasicAudioObjectProperties"] is not JsonObject properties) audio["BasicAudioObjectProperties"] = properties = new JsonObject();
                properties["BasicAudioObjectIdentifier"] = new JsonObject
                {
                    ["Header"] = "OSD-IID-V1.5", ["MInstanceID"] = (string?)scene["MInstanceID"] ?? "MI1", ["InstanceIdentifier"] = type, ["ObjectID"] = id,
                    ["InstanceIdentifierData"] = new JsonArray(new JsonObject
                    {
                        ["InstanceLabel"] = type, ["LabelConfidenceLevel"] = confidence.DeepClone(),
                        ["Taxonomy"] = new JsonObject { ["TaxonomyLevelIDs"] = new JsonArray((JsonNode)"sound", (JsonNode)type), ["TaxonomyDataURI"] = "https://research.google.com/audioset/ontology/index.html" }
                    })
                };
            }
            entities.Add((JsonNode)new JsonObject { ["EntityID"] = names[id], ["ASDItemID"] = id, ["AudioObject"] = audio });
        }
        var ead = new JsonObject
        {
            ["Header"] = AudioScene.Ead, ["MInstanceID"] = (string?)scene["MInstanceID"] ?? "MI1", ["EnhancedAudioSceneDescriptorsID"] = NewId("ead"), ["EnhancedAudioSceneDescriptorTime"] = Time(),
            ["BaseASDID"] = (string?)scene["BasicAudioSceneDescriptorsID"] ?? NewId("asd"), ["Entities"] = entities
        };
        if (Read(message, _ranked) is { } ranked)
            ead["RankedEntities"] = new JsonArray((ranked["Ranking"] as JsonArray ?? []).Select(o => (string?)o?["AudioObjectID"]).OfType<string>().Where(names.ContainsKey).Select(id => (JsonNode)names[id]).ToArray());
        if (Read(message, _profile) is { } profile) ead["SceneState"] = new JsonObject { ["AcousticProfile"] = profile };
        if ((string?)scene["DescrMetadata"] is { } described) ead["DescrMetadata"] = described;

        return Done(Give(message, [(_enhanced, ead), .. passed]));
    }
}

// PGM-ASE-V1.0 - Audio Scene Enhancement: the Composite of the five, connected as its Topology says.
public sealed class AseAim : PgmAim
{
    private readonly string _historyIn, _audio, _request, _domainIn, _historyOut, _enhanced, _response, _domainOut;
    private readonly AsdAim _asd; private readonly AeaAim _aea; private readonly AiiAim _aii; private readonly AsmAim _asm; private readonly EamAim _eam;
    private JsonObject? _rq;

    public AseAim(string instanceId, AimPortReader ports, AsdAim asd, AeaAim aea, AiiAim aii, AsmAim asm, EamAim eam) : base(instanceId, ports)
    {
        (_asd, _aea, _aii, _asm, _eam) = (asd, aea, aii, asm, eam);
        _historyIn = In(AudioScene.Ihi); _audio = In(AudioScene.Bao); _request = In(Auc.Cxt); _domainIn = In(AudioScene.Dom);
        _historyOut = Out(AudioScene.Ihi); _enhanced = Out(AudioScene.Ead); _response = Out(Auc.Cxt); _domainOut = Out(AudioScene.Dom);
    }

    // Runs a Sub-AIM on what is there of its inputs.
    private static async Task<Message> Run(PgmAim aim, params (string DataType, int PortNumber, JsonObject? Data)[] inputs) =>
        await aim.ProcessAsync(new Message { Ports = inputs.Where(i => i.Data is not null).ToDictionary(i => aim.InputKey(i.DataType, i.PortNumber), i => i.Data!.ToJsonString()) });

    private static JsonObject? From(PgmAim aim, Message given, string dataType) => Read(given, aim.OutputKey(dataType));

    public override async Task<Message> ProcessAsync(Message message)
    {
        if (Read(message, _request) is { } rq && Auc.IsRequest(rq)) _rq = rq;
        // the answers of Domain Access and Private Storage go to all four: for the scenes to come
        var domain = Read(message, _domainIn); var history = Read(message, _historyIn);
        if (domain is not null || history is not null)
            foreach (var aim in new PgmAim[] { _asd, _aea, _aii, _asm }) await Run(aim, (AudioScene.Dom, 1, domain), (AudioScene.Ihi, 1, history));
        if (Read(message, _audio) is not { } audio) return Give(message, []);
        if ((string?)audio["BasicAudioObjectID"] is null) audio["BasicAudioObjectID"] = NewId("bao");

        var described = await Run(_asd, (AudioScene.Bao, 1, audio), (Auc.Cxt, 1, _rq));
        var scene = From(_asd, described, AudioScene.Bas);
        Message? analysed = null, identified = null, mapped = null;
        if (scene is not null)
        {
            analysed = await Run(_aea, (AudioScene.Bas, 1, scene), (Auc.Cxt, 1, _rq));
            identified = await Run(_aii, (AudioScene.Bas, 1, scene), (Auc.Cxt, 1, _rq));
            mapped = await Run(_asm, (AudioScene.Bas, 1, scene), (AudioScene.Acp, 1, From(_aea, analysed, AudioScene.Acp)), (AudioScene.Aot, 1, From(_aii, identified, AudioScene.Aot)), (Auc.Cxt, 1, _rq));
        }
        var into = new List<(string, int, JsonObject?)> { (AudioScene.Bas, 1, scene) };
        if (analysed is not null) into.Add((AudioScene.Acp, 1, From(_aea, analysed, AudioScene.Acp)));
        if (identified is not null) into.Add((AudioScene.Aot, 1, From(_aii, identified, AudioScene.Aot)));
        if (mapped is not null) into.Add((AudioScene.Rao, 1, From(_asm, mapped, AudioScene.Rao)));
        foreach (var (aim, given, number) in new (PgmAim, Message?, int)[] { (_aii, identified, AudioScene.FromAii), (_asd, described, AudioScene.FromAsd), (_asm, mapped, AudioScene.FromAsm), (_aea, analysed, AudioScene.FromAea) })
            if (given is not null)
                foreach (var type in new[] { Auc.Cxt, AudioScene.Dom, AudioScene.Ihi }) into.Add((type, number, From(aim, given, type)));
        var enhanced = await Run(_eam, [.. into]);
        return Give(message, [(_enhanced, From(_eam, enhanced, AudioScene.Ead)), (_response, From(_eam, enhanced, Auc.Cxt)), (_domainOut, From(_eam, enhanced, AudioScene.Dom)), (_historyOut, From(_eam, enhanced, AudioScene.Ihi))]);
    }
}
