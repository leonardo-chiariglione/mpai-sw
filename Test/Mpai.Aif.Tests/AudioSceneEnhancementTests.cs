using System.Text.Json.Nodes;

using AIF.Controller;
using AIF.Store;
using Mpai.Aif.Api;
using Mpai.Pgm;

namespace Mpai.Aif.Tests;

// AUDIO SCENE ENHANCEMENT (PGM-ASE) AND ITS SUB-AIMS (N-107, 2026-12-31): through their Ports, each Data checked against its published schema; on a Controller; and inside Context Description.
[Trait("Group", "Fast")]
public class AudioSceneEnhancementTests(Xunit.Abstractions.ITestOutputHelper output)
{
    private const string Ase = "1PGM-ASE-V1.0-I01", Aea = "1PGM-AEA-V1.0-I01", Aii = "1PGM-AII-V1.0-I01", Asm = "1PGM-ASM-V1.0-I01", Eam = "1PGM-EAM-V1.0-I01", Cxt = "1PGM-CXT-V1.0-I01";
    private const string Bao = "OSD-BAO-V1.5", Bas = "OSD-BAS-V1.5", Ead = "OSD-EAD-V1.5", Ucc = "PGM-UCC-V1.0", Dom = "PGM-DOM-V1.0", Ihi = "PGM-IHI-V1.0";
    private static readonly AmdStore Amds = Scan();
    private static AmdStore Scan() { var s = new AmdStore(Repository.Amds); s.Scan(); return s; }
    private static readonly Dictionary<string, string> None = new();

    private static PgmAim Make(string aim, Dictionary<string, string>? settings = null) => new PgmProvider(Amds).Make(aim, settings ?? None);

    private static JsonObject Sound(string id, byte[] pcm) => new()
    {
        ["Header"] = Bao, ["BasicAudioObjectID"] = id, ["BasicAudioObjectData"] = new JsonArray(new JsonObject { ["Data"] = Convert.ToBase64String(pcm) })
    };
    private static byte[] Pcm(IEnumerable<double> x) => x.SelectMany(v => BitConverter.GetBytes((short)(Math.Clamp(v, -1, 1) * 32767))).ToArray();
    private static byte[] Bell() => Mpai.Mmm.Server.DoorUseCase.Bell();
    private static byte[] Silence() => new byte[32000];

    // Noise that falls by 60 dB in `rt60` seconds: an impulse in a room of that reverberation time.
    private static double[] Impulse(double rt60, double seconds = 2)
    {
        var random = new Random(7);
        return Enumerable.Range(0, (int)(seconds * 16000)).Select(i => i < 800 ? 0 : 0.9 * (random.NextDouble() * 2 - 1) * Math.Pow(10, -3 * (i - 800) / 16000.0 / rt60)).ToArray();
    }

    private static JsonObject Request(JsonObject? properties = null, string? waitFor = null, string? query = null, JsonObject? storage = null)
    {
        var rq = Auc.Make(Auc.Cxt, Auc.Request, new PgmAim.Session("MI1", "U1", "S1"));
        if (properties is not null) rq["Audio"] = new JsonObject { ["Properties"] = properties };
        if (waitFor is not null) rq["Goal"]!["Constraints"] = new JsonArray((JsonNode)(BknAim.AudioEventPrefix + waitFor));
        if (query is not null) rq["DomainPolicy"] = new JsonObject { ["Query"] = query };
        if (storage is not null) rq["Storage"] = storage;
        Assert.Equal("valid", PgmRig.Check(rq));
        return rq;
    }

    // What the AIM gives by Data Type, each output checked against its schema.
    private static async Task<Dictionary<string, JsonObject>> Give(PgmAim aim, params JsonObject[] inputs)
    {
        var reply = await aim.ProcessAsync(new Message { MessageId = "m", Ports = inputs.ToDictionary(i => aim.InputKey((string)i["Header"]!), i => i.ToJsonString()) });
        var given = new Dictionary<string, JsonObject>();
        foreach (var (key, json) in reply.Ports)
        {
            var data = (JsonObject)JsonNode.Parse(json)!;
            Assert.Equal("valid", PgmRig.Check(data));
            Assert.Equal(aim.OutputPorts[key], (string)data["Header"]!);
            given[(string)data["Header"]!] = data;
        }
        return given;
    }

    private static JsonObject Scene(params (string Id, byte[] Pcm)[] sounds)
    {
        var scene = new JsonObject
        {
            ["Header"] = Bas, ["MInstanceID"] = "MI1", ["BasicAudioSceneDescriptorsID"] = "bas-1",
            ["BASSpaceTime"] = new JsonObject { ["Header"] = "OSD-SPT-V1.5", ["SpaceTimeID"] = "spt-1" },
            ["UserPoV"] = new JsonObject { ["Header"] = "OSD-OPV-V1.5", ["PointOfViewID"] = "pov-1", ["CartPosition"] = new JsonArray(0.0, 0.0, 0.0), ["Orientation"] = new JsonArray(0.0, 0.0, 0.0) },
            ["AudioObjectCount"] = sounds.Length,
            ["BasicAudioSceneDescriptorsData"] = new JsonArray(sounds.Select(s => (JsonNode)new JsonObject { ["AObjectIDOrAObject"] = new JsonArray(Sound(s.Id, s.Pcm)) }).ToArray())
        };
        Assert.Equal("valid", PgmRig.Check(scene));
        return scene;
    }

    private static string[] Strings(JsonNode? a) => (a as JsonArray ?? []).Select(x => (string)x!).ToArray();

    [Theory]
    [InlineData(Ase)] [InlineData(Aea)] [InlineData(Aii)] [InlineData(Asm)] [InlineData(Eam)]
    public void TheAimUsesThePortsOfItsMetadata(string name)
    {
        var aim = Make(name);
        var ports = JsonNode.Parse(File.ReadAllText(Path.Combine(Repository.Amds, name + ".json")))!["ExternalPorts"]!.AsArray();
        string[] Of(string direction) => ports.Where(p => (string)p!["Direction"]! == direction).Select(p => (string)p!["DataType"]!).Order().ToArray();
        Assert.Equal(Of("Input"), aim.InputPorts.Values.Order());
        Assert.Equal(Of("Output"), aim.OutputPorts.Values.Order());
    }

    [Fact]
    public async Task ABellComesOutAsAnEnhancedScene()
    {
        var ase = Make(Ase);
        var rq = Request(waitFor: "Bell");
        var given = await Give(ase, Sound("b1", Bell()), rq);
        var ead = given[Ead];
        var entity = Assert.Single(ead["Entities"]!.AsArray())!;
        Assert.Equal("bell-b1", (string)entity["EntityID"]!);
        Assert.Equal("b1", (string)entity["ASDItemID"]!);
        Assert.Equal(["bell-b1"], Strings(ead["RankedEntities"]));
        Assert.Null(ead["FilteredEntities"]);                                             // only a ranking: nothing is left out
        Assert.Equal("Bell", AudioEvents.EventOf(ead)!.Value.Class);
        Assert.Equal(Auc.IdOf(rq), (string)given[Ucc]["RequestID"]!);
        Assert.Equal("achieved", (string)given[Ucc]["Outcome"]!);
        Assert.False(given.ContainsKey(Dom)); Assert.False(given.ContainsKey(Ihi));         // nothing is asked that the Request does not allow
    }

    // A bell rings by itself: it says nothing of the room, and the Response says so.
    [Fact]
    public async Task WhatCannotBeMeasuredIsSaidToBeMissing()
    {
        var given = await Give(Make(Ase), Sound("b1", Bell()), Request(new JsonObject { ["Reverberation"] = "required", ["RankedObjects"] = "required", ["Loudness"] = "optional", ["Doppler"] = "not_requested" }));
        var rs = given[Ucc];
        Assert.Equal("achieved_differently", (string)rs["Outcome"]!);
        Assert.Contains("Reverberation", (string)rs["Reason"]!["Description"]!);
        var fulfilment = rs["AudioOutcome"]!["PropertyFulfilment"]!;
        Assert.Equal(("missing", "produced", "missing", "not_requested"), ((string)fulfilment["Reverberation"]!, (string)fulfilment["RankedObjects"]!, (string)fulfilment["Loudness"]!, (string)fulfilment["Doppler"]!));
        Assert.Null(given[Ead]["SceneState"]!["AcousticProfile"]!["Reverberation"]);
    }

    [Fact]
    public async Task AnAudioObjectWithoutSoundIsNotAchieved()
    {
        var given = await Give(Make(Ase), new JsonObject { ["Header"] = Bao, ["BasicAudioObjectID"] = "empty" }, Request());
        Assert.False(given.ContainsKey(Ead));
        Assert.Equal(("not_achieved", "no_signal"), ((string)given[Ucc]["Outcome"]!, (string)given[Ucc]["Reason"]!["Code"]!));
    }

    [Theory]
    [InlineData(0.3)] [InlineData(0.6)] [InlineData(1.2)]
    public void TheDecayTimesAreThoseOfTheRoom(double rt60)
    {
        var d = AeaAim.Decay(Impulse(rt60).Select(v => (float)v).ToArray());
        Assert.NotNull(d);
        Assert.InRange(d.Value.Rt20, rt60 * 0.9, rt60 * 1.1);
        Assert.InRange(d.Value.Edt, rt60 * 0.8, rt60 * 1.2);
    }

    [Fact]
    public void ASteadySoundHasNoDecayTimes() => Assert.Null(AeaAim.Decay(Enumerable.Range(0, 16000).Select(i => (float)(0.3 * Math.Sin(i * 0.2))).ToArray()));

    [Fact]
    public async Task AKnockGivesTheReverberationOfTheScene()
    {
        var given = await Give(Make(Ase), Sound("k1", Pcm(Impulse(0.4))), Request(new JsonObject { ["Reverberation"] = "required" }));
        Assert.Equal("knock-k1", (string)given[Ead]["Entities"]![0]!["EntityID"]!);
        Assert.Equal("achieved", (string)given[Ucc]["Outcome"]!);
        Assert.InRange((double)given[Ead]["SceneState"]!["AcousticProfile"]!["Reverberation"]![0]!["RT20"]!["Plot"]!["2D"]![0]![1]!, 0.36, 0.44);
    }

    // Three sounds in one scene: ranked by salience, silence last; the ranking goes from Audio Salience Mapping to Enhanced Audio Multiplexing as it is.
    [Fact]
    public async Task SeveralObjectsAreRankedAndSilenceIsLast()
    {
        var scene = Scene(("quiet", Silence()), ("tone", Pcm(Enumerable.Range(0, 32000).Select(i => 0.05 * Math.Sin(i * 0.05)))), ("ring", Bell()));
        var types = (await Give(Make(Aii), scene))["PGM-AOT-V1.0"];
        Assert.Equal(["Silence", "Other", "Bell"], types["Types"]!.AsArray().Select(t => (string)t!["ObjectType"]!));
        var mapped = await Give(Make(Asm), scene, types, Request(waitFor: "Bell"));
        var ranked = mapped["PGM-RAO-V1.0"];
        Assert.Equal(["ring", "tone", "quiet"], ranked["Ranking"]!.AsArray().Select(r => (string)r!["AudioObjectID"]!));
        Assert.Equal(0, (double)ranked["Ranking"]![2]!["SalienceScore"]!);
        var ead = (await Give(Make(Eam), scene, types, ranked))[Ead];
        Assert.Equal(["bell-ring", "other-tone", "silence-quiet"], Strings(ead["RankedEntities"]));
    }

    // Every connection of the Topology joins an Output Port to an Input Port the Metadata of the two AIMs declare, each Input Port of a Sub-AIM is joined, and only Enhanced Audio Multiplexing gives anything
    // out of the Composite, as in the figure of PGM-ASE.
    [Fact]
    public void TheTopologyIsThatOfTheFigure()
    {
        JsonNode Amd(string name) => JsonNode.Parse(File.ReadAllText(Path.Combine(Repository.Amds, name + ".json")))!;
        string PortOf(JsonNode p) => $"{(string)p["DataType"]!}#{(int?)p["PortNumber"] ?? 1}";
        HashSet<string> Ports(string name, string direction) => Amd(name)["ExternalPorts"]!.AsArray().Where(p => (string)p!["Direction"]! == direction).Select(p => PortOf(p!)).ToHashSet();
        var lines = Amd(Ase)["Topology"]!.AsArray().Select(l => (From: (string)l!["Output"]!["AIMInstID"]!, Given: PortOf(l["Output"]!), To: (string)l["Input"]!["AIMInstID"]!, Taken: PortOf(l["Input"]!))).ToList();
        Assert.Equal(lines.Count, lines.Distinct().Count());
        foreach (var l in lines)
        {
            Assert.Contains(l.Given, l.From == "" ? Ports(Ase, "Input") : Ports(l.From, "Output"));
            Assert.Contains(l.Taken, l.To == "" ? Ports(Ase, "Output") : Ports(l.To, "Input"));
        }
        foreach (var aim in new[] { "1PGM-ASD-V1.0-I01", Aea, Aii, Asm, Eam }) Assert.Equal(Ports(aim, "Input").Order(), lines.Where(l => l.To == aim).Select(l => l.Taken).Order());
        Assert.All(lines.Where(l => l.To == ""), l => Assert.Equal(Eam, l.From));
        Assert.Contains((Asm, "PGM-RAO-V1.0#1", Eam, "PGM-RAO-V1.0#1"), lines);
    }

    [Fact]
    public async Task DomainAccessIsAskedOnlyWhenAllowedAndItsAnswerServesTheNextTime()
    {
        var ase = Make(Ase);
        var tone = Sound("t1", Pcm(Enumerable.Range(0, 32000).Select(i => 0.3 * Math.Sin(i * 0.05))));
        Assert.False((await Give(ase, tone, Request())).ContainsKey(Dom));
        var first = await Give(ase, tone, Request(query: "optional"));
        var ask = first[Dom];
        Assert.Equal(("RQ", "t1"), ((string)ask["Mode"]!, (string)ask["Targets"]![0]!));
        JsonObject Answer(string to) => new()
        {
            ["Header"] = Dom, ["Mode"] = "RS", ["MInstance"] = "MI1", ["UEnvironment"] = "U1", ["SessionID"] = "S1", ["QueryID"] = "a1", ["QueryTime"] = PgmAim.Time(), ["RequestID"] = to,
            ["SourceAIM"] = "PGM-DAC-V1.0", ["Subject"] = "audio", ["ResponseStatus"] = "Affirmed", ["ValidatedClasses"] = new JsonArray((JsonNode)"https://example.org/sounds#Buzzer")
        };
        Assert.Equal("valid", PgmRig.Check(Answer("x")));
        await Give(ase, Answer("another-request"));
        Assert.Equal("other-t1", (string)(await Give(ase, tone))[Ead]["Entities"]![0]!["EntityID"]!);
        // (each scene with an unknown sound asks again: the answer is to the latest Request)
        var again = await Give(ase, tone);
        await Give(ase, Answer((string)again[Dom]["QueryID"]!));
        Assert.Equal("buzzer-t1", (string)(await Give(ase, tone))[Ead]["Entities"]![0]!["EntityID"]!);
    }

    [Fact]
    public async Task WhatTheRequestAllowsIsWrittenToPrivateStorageInOneRequest()
    {
        var storage = new JsonObject
        {
            ["Write"] = new JsonArray(new JsonObject { ["Category"] = "AudioObjectTypes" }, new JsonObject { ["Category"] = "SalienceResults" }),
            ["Read"] = new JsonArray((JsonNode)"AudioObjectTypes")
        };
        var q = (await Give(Make(Ase), Sound("b1", Bell()), Request(storage: storage)))[Ihi];
        Assert.Equal(["AudioObjectTypes", "SalienceResults"], q["Write"]!.AsArray().Select(w => (string)w!["Category"]!));
        foreach (var w in q["Write"]!.AsArray()) Assert.Equal("valid", PgmRig.Check(w!["Content"]!));
        Assert.Equal("AudioObjectTypes", (string)q["Read"]![0]!["Category"]!);
    }

    // With the classifier of the CAE reference software (YAMNet), a sound that is neither a bell nor a knock has a type, with its confidence.
    [SkippableFact]
    public async Task SpeechIsIdentifiedWithTheClassifierOfCae()
    {
        var models = Path.Combine(Repository.Root, "Models");
        Skip.IfNot(File.Exists(Path.Combine(models, "yamnet.onnx")), "Models/yamnet.onnx is not there");
        var ase = Make(Ase, new() { [AiiAim.ModelSetting] = Path.Combine(models, "yamnet.onnx"), [AiiAim.ClassesSetting] = Path.Combine(models, "yamnet_class_map.csv") });
        var file = Directory.GetFiles(Path.Combine(Repository.Root, "Test", "Data", "Speech"), "*.wav").Order().First();
        var given = await Give(ase, Sound("s1", Pcm(Read16k(file))), Request(new JsonObject { ["ObjectIdentifiers"] = "required" }));
        var entity = given[Ead]["Entities"]![0]!;
        Assert.Equal("speech-s1", (string)entity["EntityID"]!);
        Assert.Equal("Speech", (string)entity["AudioObject"]!["BasicAudioObjectProperties"]!["BasicAudioObjectIdentifier"]!["InstanceIdentifier"]!);
        Assert.Equal("produced", (string)given[Ucc]["AudioOutcome"]!["PropertyFulfilment"]!["ObjectIdentifiers"]!);
        Assert.Equal("bell-b1", (string)(await Give(ase, Sound("b1", Bell())))[Ead]["Entities"]![0]!["EntityID"]!);      // a bell stays a Bell
    }

    // The A-User has YAMNet: Context Description, started by the Controller on its Metadata alone, is given the model its AccessSources declare, and tells what it hears by name.
    [SkippableTheory]
    [InlineData("Music/guitar-el-noi-de-la-mare.wav")]
    [InlineData("Music/piano-beethoven-op101.wav")]
    [InlineData("Music/piano-orchestra-mozart-k595.wav")]
    [InlineData("Music/voice-zappatore.wav")]
    [InlineData("Music/trnecek-op77.wav")]
    public void TheAUserNamesTheSoundsItHears(string file)
    {
        var wav = Path.Combine(Repository.Root, "Test", "Data", file.Replace('/', Path.DirectorySeparatorChar));
        Skip.IfNot(File.Exists(wav), wav + " is not there");
        var folder = Path.Combine(Path.GetTempPath(), "pgm-cxt-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            foreach (var aim in new[] { Cxt, Ase, "1PGM-ASD-V1.0-I01", Aea, Aii, Asm, Eam }) File.Copy(Path.Combine(Repository.Amds, aim + ".json"), Path.Combine(folder, aim + ".json"));
            var settings = Path.Combine(folder, "settings.json"); File.WriteAllText(settings, "{}");
            using var api = new ControllerApi(folder, settings, store => new PgmProvider(store));
            Assert.Equal(AifError.OK, api.StartFlow(Cxt, out var module));
            Assert.Equal(AifError.OK, api.InputWrite(module, Bao, 1, Sound("m1", Pcm(Read16k(wav))).ToJsonString(), 5000));
            var cxd = api.OutputRead(module, "PGM-CXD-V1.0", 1, 30000);
            Assert.Equal(AifError.OK, cxd.Error);
            var entity = JsonNode.Parse(cxd.Json!)!["EnhancedAudioSceneDescriptors"]!["Entities"]![0]!;
            output.WriteLine($"{file}: {(string?)entity["EntityID"]} {entity["AudioObject"]?["BasicAudioObjectProperties"]?["BasicAudioObjectIdentifier"]?.ToJsonString()}");
            Assert.Matches("^(music|guitar|piano|acoustic guitar|musical instrument|singing|opera|plucked string instrument|classical music|orchestra|keyboard)", (string)entity["EntityID"]!);
        }
        finally { try { Directory.Delete(folder, recursive: true); } catch (IOException) { } }
    }

    // The first channel of a 16 bit PCM WAV, at 16 kHz (linear), 4 s at most.
    private static IEnumerable<double> Read16k(string path)
    {
        var b = File.ReadAllBytes(path); int rate = 0, channels = 1, at = 0, length = 0;
        for (var p = 12; p + 8 <= b.Length;)
        {
            var id = System.Text.Encoding.ASCII.GetString(b, p, 4); var len = BitConverter.ToInt32(b, p + 4);
            if (id == "fmt ") { channels = BitConverter.ToInt16(b, p + 10); rate = BitConverter.ToInt32(b, p + 12); Assert.Equal(16, BitConverter.ToInt16(b, p + 22)); }
            if (id == "data") { at = p + 8; length = Math.Min(len, b.Length - at); break; }
            p += 8 + len + (len & 1);
        }
        var frames = length / (2 * channels);
        double At(int f) => BitConverter.ToInt16(b, at + f * 2 * channels) / 32768.0;
        for (var i = 0; i < 64000; i++) { var pos = i / 16000.0 * rate; var f = (int)pos; if (f + 1 >= frames) yield break; yield return At(f) + (At(f + 1) - At(f)) * (pos - f); }
    }

    // Context Description gives the scene of Audio Scene Enhancement in its Context Descriptors, and answers the watch of A-User Control as before.
    [Fact]
    public async Task ContextDescriptionUsesAudioSceneEnhancement()
    {
        var cxt = (CxtAim)Make(Cxt);
        Assert.NotNull(cxt.Ase);
        var watched = await Give(cxt, Request(waitFor: "Bell"));
        Assert.False(watched.ContainsKey("PGM-CXD-V1.0"));
        var given = await Give(cxt, Sound("b1", Bell()));
        var ead = given["PGM-CXD-V1.0"]["EnhancedAudioSceneDescriptors"]!;
        Assert.Equal(["bell-b1"], Strings(ead["RankedEntities"]));
        Assert.Equal("achieved", (string)given[Ucc]["Outcome"]!);
        Assert.Contains(given[Ucc]["GoalUnderstood"]!["Constraints"]!.AsArray(), c => ((string)c!).StartsWith("Heard: b1", StringComparison.Ordinal));
        // not waited for any more: a bell is still told as context, a tone is not
        Assert.Equal(["bell-b2"], Strings((await Give(cxt, Sound("b2", Bell())))["PGM-CXD-V1.0"]["EnhancedAudioSceneDescriptors"]!["RankedEntities"]));
        Assert.Empty(await Give(cxt, Sound("t1", Pcm(Enumerable.Range(0, 32000).Select(i => 0.3 * Math.Sin(i * 0.05))))));
    }

    // What A-User Control allows Audio Scene Enhancement to ask leaves by the Ports of Context Description, and the answer comes back to it.
    [Fact]
    public async Task ContextDescriptionCarriesTheRequestsOfAudioSceneEnhancement()
    {
        var cxt = (CxtAim)Make(Cxt);
        await Give(cxt, Request(waitFor: "Bell", query: "optional", storage: new JsonObject { ["Write"] = new JsonArray(new JsonObject { ["Category"] = "AudioObjectTypes" }) }));
        var tone = Sound("t1", Pcm(Enumerable.Range(0, 32000).Select(i => 0.3 * Math.Sin(i * 0.05))));
        var asked = await Give(cxt, tone);
        Assert.Equal("AudioObjectTypes", (string)asked[Ihi]["Write"]![0]!["Category"]!);
        await Give(cxt, new JsonObject
        {
            ["Header"] = Dom, ["Mode"] = "RS", ["MInstance"] = "MI1", ["UEnvironment"] = "U1", ["SessionID"] = "S1", ["QueryID"] = "a1", ["QueryTime"] = PgmAim.Time(),
            ["RequestID"] = (string)asked[Dom]["QueryID"]!, ["SourceAIM"] = "PGM-DAC-V1.0", ["Subject"] = "audio", ["ResponseStatus"] = "Affirmed",
            ["ValidatedClasses"] = new JsonArray((JsonNode)"https://example.org/sounds#Buzzer")
        });
        await Give(cxt, tone);
        Assert.Equal("buzzer-t1", (string)cxt.LastAudioScene!["Entities"]![0]!["EntityID"]!);
    }

    // Audio Scene Enhancement as a Module of its own: started by the Controller on its Metadata, written and read at its Ports.
    [Fact]
    public void ItRunsOnAController()
    {
        var folder = Path.Combine(Path.GetTempPath(), "pgm-ase-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            foreach (var aim in new[] { Ase, "1PGM-ASD-V1.0-I01", Aea, Aii, Asm, Eam }) File.Copy(Path.Combine(Repository.Amds, aim + ".json"), Path.Combine(folder, aim + ".json"));
            var settings = Path.Combine(folder, "settings.json"); File.WriteAllText(settings, "{}");
            using var api = new ControllerApi(folder, settings, store => new PgmProvider(store));
            Assert.Equal(AifError.OK, api.StartFlow(Ase, out var module));
            Assert.Equal(AifError.OK, api.InputWrite(module, Ucc, 1, Request(waitFor: "Bell").ToJsonString(), 5000));
            Assert.Equal(AifError.OK, api.InputWrite(module, Bao, 1, Sound("b1", Bell()).ToJsonString(), 5000));
            var ead = api.OutputRead(module, Ead, 1, 20000);
            Assert.Equal(AifError.OK, ead.Error);
            Assert.Equal("bell-b1", (string)JsonNode.Parse(ead.Json!)!["Entities"]![0]!["EntityID"]!);
            Assert.Equal(["bell-b1"], Strings(JsonNode.Parse(ead.Json!)!["RankedEntities"]));        // the ranking reaches the scene: no connection of the Topology carries it
            Assert.Equal(AifError.OK, api.OutputRead(module, Ucc, 1, 20000).Error);
        }
        finally { try { Directory.Delete(folder, recursive: true); } catch (IOException) { } }
    }
}
