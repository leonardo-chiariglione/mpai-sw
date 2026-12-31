using System.Text.Json.Nodes;

using AIF.Controller;
using AIF.Store;

using Mpai.Pgm;

namespace Mpai.Aif.Tests;

// PGM-AUA: THE LEVELS OF BASIC KNOWLEDGE (M3308 3.5). Level 0: no Communicative Functions; Level 1: functions; Level 2: functions that may carry their Behaviour. A-User Control requests
// a Level no higher than Basic Knowledge declares; A-User Formation realises every Level, choosing and timing a Behaviour for each function that carries none, and reports, for each
// FunctionID, Realised, Modified or Not Realised. Every Data validates against its schema.
[Trait("Group", "Fast")]
[Trait("Blocks", "Yes")]
public class PgmLevelsTests
{
    private const string Doors = "go and open the doors";

    internal static async Task<PgmRig> RunAsync(ILanguageModel model, string words, int aucLevel, int bknLevel, string? personaBehaviours = null)
    {
        var settings = new Dictionary<string, string> { [AucAim.LevelSetting] = aucLevel.ToString(), [BknAim.LevelSetting] = bknLevel.ToString() };
        if (personaBehaviours is not null) settings[BplAim.BehavioursSetting] = personaBehaviours;
        var rig = new PgmRig(model, settings: settings);
        rig.AnswerProcessActions = true;   // the Portable Avatar leaves the Module when its Process Actions are answered
        rig.Write("PGM-HCM-V1.0", PgmRig.HumanCommand());
        rig.Write("OSD-BTO-V1.5", PgmAim.Text(words));
        await rig.RunAsync();
        return rig;
    }

    private static void AssertAllValid(PgmRig rig)
    {
        var bad = rig.Seen.Where(s => s.Verdict != "valid").Select(s => $"{s.Aim} {s.Direction} {s.DataType}: {s.Verdict}").Distinct().ToList();
        Assert.True(bad.Count == 0, "Data not valid against its schema:\n" + string.Join("\n", bad));
    }

    internal static JsonObject Final(PgmRig rig) => (JsonObject)JsonNode.Parse(rig.Latest["PGM-FRS-V1.0"])!;
    internal static AucAim Auc(PgmRig rig) => (AucAim)rig.Aims["1PGM-AUC-V1.0-I01"];
    internal static AufAim Auf(PgmRig rig) => (AufAim)rig.Aims["1PGM-AUF-V1.0-I01"];
    // The Portable Avatar of the speech: with Process Actions, the motion is formed first and the speech last.
    private static string BodyOf(PgmRig rig) => rig.At("PAF-PAV-V1.6").Last()["BodyDescriptorsObject"]?.ToJsonString() ?? "";

    // Level 0: the Final Response has no functions; A-User Formation moves the avatar from the speech and the Personal Status only; nothing to report per function.
    [Fact]
    public async Task Level0()
    {
        var rig = await RunAsync(new ScriptedModel(), Doors, aucLevel: 0, bknLevel: 1);
        AssertAllValid(rig);
        var final = Final(rig);
        Assert.False(final.ContainsKey("CommunicativeFunctions"));
        Assert.Equal(0, (int?)Auc(rig).FunctionsOutcome?["LevelProduced"]);
        Assert.Null(Auc(rig).FunctionStatus);
        Assert.Null(Auf(rig).LastPlan);
        Assert.DoesNotContain("Point", BodyOf(rig));
    }

    // Behaviour Planning on a Level 2 Communicative Functions written by hand: the Behaviour given is realised when the Persona has it, replaced by another of its Function
    // (Modified) when it has not, and an Optional function the Persona cannot perform is left out.
    [Fact]
    public async Task BehaviourPlanningOfALevel2FinalResponse()
    {
        var store = new AmdStore(Repository.Amds); store.Scan();
        var bpl = (BplAim)new PgmProvider(store, new ScriptedModel()).Make("1PGM-BPL-V1.0-I01", new Dictionary<string, string> { [BplAim.BehavioursSetting] = "HeadPoint,LookAt,Nod,Smile" });
        JsonObject F(string id, string function, string? behaviour, string requirement, int first, int last)
        {
            var f = new JsonObject
            {
                ["FunctionID"] = id, ["Function"] = function, ["Anchor"] = new JsonObject { ["Position"] = "During", ["FirstWord"] = first, ["LastWord"] = last },
                ["Intensity"] = 0.7, ["Requirement"] = requirement
            };
            if (behaviour is not null) f["Behaviour"] = new JsonObject { ["Name"] = behaviour };
            return f;
        }
        var cfn = new JsonObject
        {
            ["Header"] = "PGM-CFN-V1.0", ["CommunicativeFunctionsID"] = "c", ["CommunicativeFunctionsTime"] = PgmAim.Time(), ["Level"] = 2,
            ["Functions"] = new JsonArray(F("f1", "Affirmation", "Nod", "Required", 0, 0), F("f2", "Deictic", "Point", "Required", 5, 6), F("f3", "Iconic", "Trace", "Optional", 6, 6))
        };
        Assert.Equal("valid", PgmRig.Check(cfn));
        var request = Mpai.Pgm.Auc.Make(Mpai.Pgm.Auc.Auf, Mpai.Pgm.Auc.Request, new PgmAim.Session("m", "u", "s"));
        var result = await bpl.ProcessAsync(new Message
        {
            Ports = new Dictionary<string, string>
            {
                [bpl.InputKey("PGM-CFN-V1.0")] = cfn.ToJsonString(), [bpl.InputKey("OSD-BTO-V1.5")] = PgmAim.Text("Yes, I am going to open the doors.").ToJsonString(),
                [bpl.InputKey("PGM-UCF-V1.0")] = request.ToJsonString()
            }
        });
        foreach (var (_, json) in result.Ports) Assert.Equal("valid", PgmRig.Check(JsonNode.Parse(json)!));
        var status = JsonNode.Parse(result.Ports[bpl.OutputKey("PGM-UCF-V1.0")])!["FunctionStatus"]!.AsArray();
        Assert.Equal(["Realised", "Modified", "NotRealised"], status.Select(s => (string)s!["Status"]!).ToArray());
        Assert.Equal("HeadPoint", (string?)status[1]!["Behaviour"]);
        Assert.StartsWith("optional", (string?)status[2]!["Reason"]);
        Assert.Equal(2, JsonNode.Parse(result.Ports[bpl.OutputKey("PGM-CFN-V1.0")])!["Functions"]!.AsArray().Count);
    }

    // BEHAVIOUR PLANNING ASKS DOMAIN ACCESS WHERE THE TARGETS ARE (2026-12-31): the plan does not wait; what is answered holds for the next one. A Target the domain does not have is not pointed at;
    // an answer to somebody else, and a Domain Access with no domain, change nothing.
    [Fact]
    public async Task BehaviourPlanningAsksWhereTheTargetsAre()
    {
        var store = new AmdStore(Repository.Amds); store.Scan();
        var provider = new PgmProvider(store, new ScriptedModel());
        var bpl = (BplAim)provider.Make("1PGM-BPL-V1.0-I01", new Dictionary<string, string>());
        var dac = (DacAim)provider.Make("1PGM-DAC-V1.0-I01", new Dictionary<string, string>());
        const string Dom = "PGM-DOM-V1.0", Cfn = "PGM-CFN-V1.0";
        JsonObject F(string id, string kind, string? target, int word)
        {
            var t = new JsonObject { ["Kind"] = kind }; if (target is not null) t["ID"] = target;
            return new() { ["FunctionID"] = id, ["Function"] = "Deictic", ["Target"] = t, ["Anchor"] = new JsonObject { ["Position"] = "During", ["FirstWord"] = word, ["LastWord"] = word }, ["Intensity"] = 0.5, ["Requirement"] = "Required" };
        }
        async Task<(JsonObject? Asked, bool[] Directed, JsonArray Status)> Plan(params JsonObject[] functions)
        {
            var cfn = new JsonObject { ["Header"] = Cfn, ["CommunicativeFunctionsID"] = "c", ["CommunicativeFunctionsTime"] = PgmAim.Time(), ["Level"] = 1, ["Functions"] = new JsonArray(functions) };
            var r = await bpl.ProcessAsync(new Message { Ports = new Dictionary<string, string>
            {
                [bpl.InputKey(Cfn)] = cfn.ToJsonString(), [bpl.InputKey("OSD-BTO-V1.5")] = PgmAim.Text("The door and the piano.").ToJsonString(),
                [bpl.InputKey("PGM-UCF-V1.0")] = Mpai.Pgm.Auc.Make(Mpai.Pgm.Auc.Auf, Mpai.Pgm.Auc.Request, new PgmAim.Session("m", "u", "s")).ToJsonString()
            } });
            foreach (var (_, json) in r.Ports) Assert.Equal("valid", PgmRig.Check(JsonNode.Parse(json)!));
            return (r.Ports.TryGetValue(bpl.OutputKey(Dom), out var q) ? (JsonObject)JsonNode.Parse(q)! : null,
                JsonNode.Parse(r.Ports[bpl.OutputKey(Cfn)])!["Functions"]!.AsArray().Select(f => (bool)f!["Behaviour"]!["TowardsTarget"]!).ToArray(),
                JsonNode.Parse(r.Ports[bpl.OutputKey("PGM-UCF-V1.0")])!["FunctionStatus"]!.AsArray());
        }
        async Task<JsonObject> Answer(JsonObject asked)
        {
            var r = await dac.ProcessAsync(new Message { Ports = new Dictionary<string, string> { [dac.InputKey(Dom)] = asked.ToJsonString() } });
            var a = (JsonObject)JsonNode.Parse(r.Ports[dac.OutputKey(Dom)])!;
            Assert.Equal("valid", PgmRig.Check(a));
            return a;
        }
        async Task Give(JsonObject answer) => Assert.Empty((await bpl.ProcessAsync(new Message { Ports = new Dictionary<string, string> { [bpl.InputKey(Dom)] = answer.ToJsonString() } })).Ports);

        Assert.Null((await Plan(F("f0", "User", null, 1))).Asked);                       // towards the User: nothing to ask

        var first = await Plan(F("f1", "Item", "Apartment-Door", 1), F("f2", "Item", "Piano", 4));
        Assert.Equal(["Apartment-Door", "Piano"], first.Asked!["Targets"]!.AsArray().Select(t => (string)t!).ToArray());
        Assert.Equal([true, true], first.Directed);                                     // it does not wait for the answer
        var nothing = await Answer(first.Asked);
        Assert.Equal("Inconclusive", (string?)nothing["ResponseStatus"]);               // no domain was given to Domain Access
        await Give(nothing);

        dac.Knowledge = new JsonObject { ["Items"] = new JsonArray(new JsonObject { ["Reference"] = "Apartment-Door", ["Name"] = "door" }) };
        var second = await Plan(F("f1", "Item", "Apartment-Door", 1), F("f2", "Item", "Piano", 4));
        Assert.Equal([true, true], second.Directed);
        var some = await Answer(second.Asked!);
        Assert.Equal("Conditional", (string?)some["ResponseStatus"]);
        var others = (JsonObject)some.DeepClone(); others["RequestID"] = "somebody-else"; await Give(others);
        await Give(some);
        var third = await Plan(F("f1", "Item", "Apartment-Door", 1), F("f2", "Item", "Piano", 4));
        Assert.Equal([true, false], third.Directed);
        Assert.Equal(["Realised", "Modified"], third.Status.Select(s => (string)s!["Status"]!).ToArray());
        Assert.Contains("does not know where Piano is", (string?)third.Status[1]!["Reason"]);
    }

    // THE SCENE DESCRIPTORS VALIDATE THE EXECUTION OF THE WALK ORDER (2026-12-31): the order names the place, Domain Access gives its extent, the scene says where the Persona is.
    [Fact]
    public async Task TheSceneValidatesTheWalkOrder()
    {
        var rig = await RunAsync(new ScriptedModel(), Doors, aucLevel: 1, bknLevel: 1);
        const string Auf = "1PGM-AUF-V1.0-I01";
        var session = new PgmAim.Session("m", "u", "s");
        var world = Mpai.Mmm.Client.World.Load(Repository.Root);
        var geometry = Space.OfWorld(world, "MI1", (_, _) => [], _ => false);
        var studio = world["buildings"]!.AsArray().Select(b => (JsonObject)b!).SelectMany(b => b["rooms"]!.AsArray().Select(r => (B: b, R: (JsonObject)r!))).First(p => (string?)p.R["id"] == "Apt-Studio");
        var (x, y) = ((double)studio.B["x"]! + (double)studio.R["x"]!, (double)studio.B["y"]! + (double)studio.R["y"]!);
        Assert.True(Space.Holds(geometry, "Apt-Studio", x, y)); Assert.False(Space.Holds(geometry, "Apt-Studio", x + 500, y)); Assert.Null(Space.Holds(geometry, "Nowhere", x, y));
        rig.Write("OSD-LOC-V1.5", geometry);

        // the scene as Context Description gives it: the User Agent says where the Persona is, then the words
        var turns = 0;
        async Task Turn(double px, double py)
        {
            rig.Write("OSD-BVO-V1.5", new JsonObject { ["Header"] = "OSD-BVO-V1.5", ["BasicVisualObjectID"] = $"at-{++turns}", ["DescrMetadata"] = FormattableString.Invariant($"At: {px} {py}") });
            rig.Write("PGM-HCM-V1.0", PgmRig.HumanCommand($"hc-turn-{turns}")); rig.Write("OSD-BTO-V1.5", PgmAim.Text("hello"));
            await rig.RunAsync(2000);
        }
        async Task Form(string words, string? walkTo)
        {
            var final = Mpai.Pgm.Auc.Words(session, words); final["FinalResponseID"] = PgmAim.NewId("frs");
            if (walkTo is not null)
            {
                final["Actions"] = new JsonArray(new JsonObject { ["Header"] = "MMM-ACT-V3.0", ["Action"] = "MM-Animate" });
                final["ProcessActions"] = new JsonObject { ["Header"] = "MMM-PAT-V3.0", ["ProcessActions"] = new JsonObject { ["MM-Animate"] = new JsonObject
                    { ["Header"] = "MMM-2AP-V3.0", ["Time"] = PgmAim.Time(), ["MMAnimatePARQ"] = new JsonObject { ["RQ1"] = new JsonObject { ["Complement"] = "Nil", ["ItemID"] = "Persona" }, ["RQ3"] = new JsonObject { ["Complement"] = "At", ["MLocationID"] = walkTo } } } } };
            }
            rig.Give(Auf, "PGM-UCF-V1.0", Mpai.Pgm.Auc.Make(Mpai.Pgm.Auc.Auf, Mpai.Pgm.Auc.Request, session));
            rig.Give(Auf, "PGM-FRS-V1.0", final);
            await rig.RunAsync(2000);
        }
        string[] Told() => ((AufAim)rig.Aims[Auf]).Trace.Where(t => t.StartsWith("the walk ordered before", StringComparison.Ordinal)).Select(t => t[(t.LastIndexOf(' ') + 1)..]).ToArray();

        await Form("I walk to the studio.", "Apt-Studio");
        Assert.Contains(rig.Seen, s => s.Aim == Auf && s.Direction == "Output" && s.DataType == "PGM-DOM-V1.0");      // where that place is, is asked
        await Turn(x + 500, y);                                                    // on its way
        await Form("Still walking.", null); Assert.Empty(Told());
        await Turn(x, y);
        Assert.Contains(rig.Seen, s => s.Aim == Auf && s.Direction == "Input" && s.DataType == "PGM-CXD-V1.0");
        await Form("Here I am.", null);
        Assert.Equal(["completed"], Told());
        await Form("Again.", null); Assert.Single(Told());                        // told once

        await Form("I walk to the studio.", "Apt-Studio");
        await Turn(x + 500, y); await Turn(x + 500, y);                            // it stands elsewhere, and does not move
        await Form("I did not get there.", null);
        Assert.Equal(["completed", "failed"], Told());
        AssertAllValid(rig);
    }

    // The question and its answer go through A-User Formation, APA Generation and the A-User Module to Domain Access and back.
    [Fact]
    public async Task TheDomainRequestOfBehaviourPlanningReachesDomainAccess()
    {
        var rig = await RunAsync(new ScriptedModel(), Doors, aucLevel: 1, bknLevel: 1);
        var session = new PgmAim.Session("m", "u", "s");
        var final = Mpai.Pgm.Auc.Words(session, "I look at the door."); final["FunctionLevel"] = 1;
        final["CommunicativeFunctions"] = new JsonArray(new JsonObject
        {
            ["FunctionID"] = "f1", ["Function"] = "Deictic", ["Target"] = new JsonObject { ["Kind"] = "Item", ["ID"] = "Apartment-Door" },
            ["Anchor"] = new JsonObject { ["Position"] = "During", ["FirstWord"] = 4, ["LastWord"] = 4 }, ["Intensity"] = 0.5, ["Requirement"] = "Required"
        });
        rig.Give("1PGM-AUF-V1.0-I01", "PGM-UCF-V1.0", Mpai.Pgm.Auc.Make(Mpai.Pgm.Auc.Auf, Mpai.Pgm.Auc.Request, session));
        rig.Give("1PGM-AUF-V1.0-I01", "PGM-FRS-V1.0", final);
        await rig.RunAsync();
        AssertAllValid(rig);
        foreach (var (aim, direction) in new[] { ("1PGM-AUF-V1.0-I01", "Output"), ("1PGM-DAC-V1.0-I01", "Input"), ("1PGM-DAC-V1.0-I01", "Output"), ("1PGM-AUF-V1.0-I01", "Input") })
            Assert.Contains(rig.Seen, s => s.Aim == aim && s.Direction == direction && s.DataType == "PGM-DOM-V1.0");
    }

    // CONFORMANCE of a Final Response: the schema refuses a Behaviour at Level 1 and functions without a Level; the checks of M3308 3.5 refuse a Level above the one requested, an
    // Anchor outside the Text, a Target that the PC Prompt does not give, a Function not allowed and a Behaviour of another Function.
    [Fact]
    public void ConformanceOfAFinalResponse()
    {
        JsonObject Fr(int level, params JsonObject[] functions) => new()
        {
            ["Header"] = "PGM-FRS-V1.0", ["MInstance"] = "m", ["UEnvironment"] = "u", ["SessionID"] = "s", ["FinalResponseID"] = "f", ["FinalResponseTime"] = PgmAim.Time(),
            ["Text"] = PgmAim.Text("Look at the doors."), ["FunctionLevel"] = level, ["CommunicativeFunctions"] = new JsonArray(functions)
        };
        JsonObject F(string function, int first, int last, string? target = null, string? behaviour = null)
        {
            var f = new JsonObject
            {
                ["FunctionID"] = "f" + function, ["Function"] = function, ["Anchor"] = new JsonObject { ["Position"] = "During", ["FirstWord"] = first, ["LastWord"] = last },
                ["Intensity"] = 0.5, ["Requirement"] = "Required"
            };
            if (target is not null) f["Target"] = new JsonObject { ["Kind"] = "Item", ["ID"] = target };
            if (behaviour is not null) f["Behaviour"] = new JsonObject { ["Name"] = behaviour };
            return f;
        }
        string[] targets = ["doors"];

        var good = Fr(1, F("Deictic", 2, 3, "doors"));
        Assert.Equal("valid", PgmRig.Check(good));
        Assert.Empty(Communicative.Check(good, 1, Communicative.Functions, targets));

        Assert.NotEqual("valid", PgmRig.Check(Fr(1, F("Deictic", 2, 3, "doors", "Point"))));                        // a Behaviour at Level 1
        var noLevel = Fr(1, F("Deictic", 2, 3, "doors")); noLevel.Remove("FunctionLevel");
        Assert.NotEqual("valid", PgmRig.Check(noLevel));                                                                // functions without a Level
        Assert.NotEqual("valid", PgmRig.Check(Fr(2, F("Deictic", 2, 3, "doors", "Wave"))));                            // Wave is not a Deictic Behaviour (schema)

        Assert.Contains(Communicative.Check(Fr(2, F("Deictic", 2, 3, "doors", "Point")), 1, Communicative.Functions, targets), p => p.Contains("higher than the Level requested"));
        Assert.Contains(Communicative.Check(Fr(1, F("Deictic", 2, 9, "doors")), 1, Communicative.Functions, targets), p => p.Contains("not within"));
        Assert.Contains(Communicative.Check(Fr(1, F("Deictic", 2, 3, "window")), 1, Communicative.Functions, targets), p => p.Contains("not in the PC Prompt"));
        Assert.Contains(Communicative.Check(Fr(1, F("Deictic", 2, 3, "doors")), 1, ["Gaze"], targets), p => p.Contains("not allowed"));
    }

    // Basic Knowledge's own Final Responses conform, at every Level (with the model of the test).
    [Theory]
    [InlineData(0)] [InlineData(1)] [InlineData(2)]
    public async Task BasicKnowledgeConforms(int level)
    {
        var rig = await RunAsync(new ScriptedModel(), Doors, aucLevel: level, bknLevel: 2);
        var final = Final(rig);
        Assert.True(Communicative.LevelOf(final) <= level);
        Assert.Empty(Communicative.Check(final, level, Communicative.Functions, ["doors", "window", "table", "lamp"]));
    }

    // The closed lists of the code are those of the schema.
    [Fact]
    public void TheClosedListsAreThoseOfTheSchema()
    {
        var schema = JsonNode.Parse(File.ReadAllText(Path.Combine(Repository.Schemas, "PGM1", "V1.0", "data", "CommunicativeFunctions.json")))!;
        string[] Enum(string def) => schema["$defs"]![def]!["enum"]!.AsArray().Select(x => (string)x!).ToArray();
        Assert.Equal(Enum("FunctionName"), Communicative.Functions);
        Assert.Equal(Enum("BehaviourName"), Communicative.Behaviours);
        foreach (var rule in schema["$defs"]!["Function"]!["allOf"]!.AsArray().Skip(1))
        {
            var function = (string)rule!["if"]!["properties"]!["Function"]!["const"]!;
            var allowed = rule["then"]!["properties"]!["Behaviour"]!["properties"]!["Name"]!["enum"]!.AsArray().Select(x => (string)x!).ToArray();
            Assert.Equal(allowed, Communicative.BehavioursOf[function]);
        }
    }

    // The times of the words fill the speech, in order.
    [Fact]
    public void WordTimesFillTheSpeech()
    {
        var times = Communicative.WordTimes("I am going to open the doors.", 2.0);
        Assert.Equal(7, times.Length);
        Assert.Equal(0, times[0].Start);
        Assert.Equal(2.0, times[^1].End, 2);
        for (var i = 1; i < times.Length; i++) Assert.Equal(times[i - 1].End, times[i].Start, 3);
    }
}
