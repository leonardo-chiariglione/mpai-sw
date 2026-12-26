using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using AIF.Controller;
using AIF.Store;
using Mpai.Pgm;

namespace Mpai.Aif.Tests;

// THE AIMS OF THE H-A USER DIALOGUE ARCHITECTURE (PGM-UDA): Translation, Planning, State Generation, Read-back & Acceptance, Execution - each on its own Ports, and then the Data of one
// handed to the next, as the Topology of the Autonomous User does, down to the Harmoniser.
public class UdaAimTests
{
    private const string Mmm = "https://ontologies.mpai.community/MMM4/V3.0/mmm#", Hall = "Apt-Hall", Step = "Apt-Hall-Doorstep", Door = "Apt-FrontDoor";
    private static readonly AmdStore Store = Scanned();
    private static AmdStore Scanned() { var s = new AmdStore(Repository.Amds); s.Scan(); return s; }
    private static AimPortReader Reader(string name) => AimPortReader.Load(Store, name);

    private static InterpretationAim Translation() => new("1PGM-IIC-V1.0-I01", Reader("1PGM-IIC-V1.0-I01"), new FakeModel());
    private static PlnAim Planning() => new("1PGM-PLN-V1.0-I01", Reader("1PGM-PLN-V1.0-I01"), Path.Combine(Repository.Root, "AIMs", "PGM", "V1.0", "Planning"));
    private static StgAim StateGeneration() => new("1PGM-STG-V1.0-I01", Reader("1PGM-STG-V1.0-I01")) { Initial = Home() };
    private static ReadbackAim Readback() => new("1PGM-RBA-V1.0-I01", Reader("1PGM-RBA-V1.0-I01"));
    private static ExeAim Execution() => new("1PGM-EXE-V1.0-I01", Reader("1PGM-EXE-V1.0-I01"));
    private static HrmAim Harmoniser() => new("1PGM-HRM-V1.0-I01", Reader("1PGM-HRM-V1.0-I01"));

    // A model that labels each part of an order by the words in it.
    private sealed class FakeModel : ILanguageModel
    {
        public Task<string> AnswerAsync(string system, string user, JsonObject schema)
        {
            var answer = new JsonObject();
            foreach (Match m in Regex.Matches(user, @"^(part\d+): (.*)$", RegexOptions.Multiline))
            {
                var text = m.Groups[2].Value.ToLowerInvariant();
                answer[m.Groups[1].Value] = text.Contains("ring") ? "ring_bell" : text.Contains("out") ? "stand_outside" : "other";
            }
            return Task.FromResult(answer.ToJsonString());
        }
    }

    private static JsonObject Tdo(string text) => new()
    {
        ["Header"] = "MMC-TDO-V2.5", ["TextDescriptorsObjectID"] = "t1", ["MInstanceID"] = "mi", ["UEnvironmentID"] = "ue",
        ["TextDescriptorsData"] = new JsonArray(new JsonObject { ["Data"] = text })
    };

    private static JsonObject Relation(string subject, string relation, string obj) => new() { ["Relation"] = new JsonObject { ["Subject"] = subject, ["Relation"] = relation, ["Object"] = obj } };

    // Leo, who serves Pete, in the hall of a home with a front door to the doorstep.
    private static JsonObject Home() => new()
    {
        ["Header"] = "MMC-STT-V2.5", ["MInstance"] = "mi", ["UEnvironment"] = "ue", ["SessionID"] = "s1", ["StateID"] = "state0",
        ["Relations"] = new JsonArray(Relation("Leo", Mmm + "at", Hall), Relation("Leo", Mmm + "serves", "Pete"), Relation(Door, Mmm + "leadsInto", Hall), Relation(Door, Mmm + "leadsOutTo", Step))
    };

    private static async Task<Dictionary<string, JsonObject>> Run(PgmAim aim, params (string Key, JsonNode Data)[] given)
    {
        var result = await aim.ProcessAsync(new Message { MessageId = "m", Ports = given.ToDictionary(g => g.Key, g => g.Data.ToJsonString()) });
        return result.Ports.ToDictionary(p => p.Key, p => (JsonNode.Parse(p.Value) as JsonObject)!);
    }

    private static JsonObject? Out(PgmAim aim, Dictionary<string, JsonObject> result, string dataType, int port = 1) => result.GetValueOrDefault(aim.OutputKey(dataType, port));

    // The M-Instance's answer to a Process Action Request: an Ack with its ID.
    private static JsonObject Ack(JsonObject request) { var r = (JsonObject)request.DeepClone(); r["PAStatus"] = new JsonArray(new JsonObject { ["Ack"] = "Ack" }); return r; }

    private static JsonObject Directive(string header, string acr, string instruction) => new()
    {
        ["Header"] = header, ["Mode"] = "RQ", ["MInstance"] = "mi", ["UEnvironment"] = "ue", ["SessionID"] = "s1", [$"AUC{acr}ID"] = "rq-1", [$"AUC{acr}Time"] = PgmAim.Time(),
        ["Instruction"] = instruction, ["Exchange"] = new JsonObject { ["Phase"] = "new" }
    };

    // ---- Translation

    [Fact]
    public async Task TranslationGivesTheGoalOfAnOrderWithItsSource()
    {
        var aim = Translation();
        var r = await Run(aim, (aim.InputKey("MMC-TDO-V2.5"), Tdo("step outside and ring the bell")), (aim.InputKey("string"), JsonValue.Create("pete")!));
        var goal = (JsonObject)Out(aim, r, "MMC-EST-V2.5")!["Goals"]![0]!;
        Assert.Equal("MMC-GOA-V2.5", (string?)goal["Header"]);
        Assert.Equal(2, ((JsonArray)goal["Objectives"]!).Count);
        Assert.Equal("pete", (string?)goal["Provenance"]!["SourceID"]);
        Assert.Null(Out(aim, r, "OSD-BTO-V1.5", 2));
    }

    [Fact]
    public async Task ASentenceThatIsNotAnOrderIsPassedOnUnchanged()
    {
        var aim = Translation();
        var sentence = Tdo("sing me a song");
        var r = await Run(aim, (aim.InputKey("MMC-TDO-V2.5"), sentence));
        Assert.Null(Out(aim, r, "MMC-EST-V2.5"));
        Assert.Equal("sing me a song", Understanding.SentenceOf(Out(aim, r, "MMC-TEE-V2.5")));
    }

    // ---- Planning

    private static JsonObject Speaker(JsonObject goal) => new() { ["Header"] = "MMC-EST-V2.5", ["EntityStateID"] = "est-1", ["Goals"] = new JsonArray(goal.DeepClone()) };

    private static JsonObject Goal1() => (JsonObject)JsonNode.Parse(File.ReadAllText(Path.Combine(Repository.Root, "AllApps", "MMM", "Planning", "goals", "order1.json")))!;

    [Fact]
    public async Task PlanningComposesTheWorkflowOfAGoalFromTheState()
    {
        var aim = Planning();
        var r = await Run(aim, (aim.InputKey("MMC-EST-V2.5"), Speaker(Goal1())), (aim.InputKey("MMC-STT-V2.5"), Home()));
        var workflow = Out(aim, r, "MMC-WKF-V2.5")!;
        Assert.Equal("MMC-WKF-V2.5", (string?)workflow["Header"]);
        Assert.Equal((string?)Goal1()["GoalID"], (string?)workflow["GoalID"]);
        Assert.Contains("MM-Animate", (string?)workflow["WDL"]);
        Assert.Null(Out(aim, r, "OSD-BTO-V1.5"));
    }

    [Fact]
    public async Task PlanningWaitsForTheStateAndThenComposes()
    {
        var aim = Planning();
        var first = await Run(aim, (aim.InputKey("MMC-EST-V2.5"), Speaker(Goal1())));
        Assert.Empty(first.Where(p => p.Key != aim.OutputKey(Auc.Pln)));
        var second = await Run(aim, (aim.InputKey("MMC-STT-V2.5"), Home()));
        Assert.NotNull(Out(aim, second, "MMC-WKF-V2.5"));
    }

    [Fact]
    public async Task PlanningSaysItDoesNotUnderstandWhenItDoesNotKnowWhereItIs()
    {
        var aim = Planning();
        var state = Home(); state["Relations"] = new JsonArray(Relation(Door, Mmm + "leadsInto", Hall));
        var r = await Run(aim, (aim.InputKey("MMC-EST-V2.5"), Speaker(Goal1())), (aim.InputKey("MMC-STT-V2.5"), state));
        Assert.Contains(": ", PgmAim.TextOf(Out(aim, r, "OSD-BTO-V1.5")));
        Assert.Null(Out(aim, r, "MMC-WKF-V2.5"));
    }

    // ---- State Generation

    [Fact]
    public async Task StateGenerationAsksDomainAccessAndGivesTheStateItAnswersWith()
    {
        var aim = StateGeneration();
        aim.Initial = null;
        var r = await Run(aim, (aim.InputKey("PGM-CXD-V1.0"), new JsonObject { ["Header"] = "PGM-CXD-V1.0", ["MInstance"] = "mi", ["UEnvironment"] = "ue", ["SessionID"] = "s1" }));
        var query = Out(aim, r, "MMC-ONQ-V2.5")!;
        Assert.Equal("RQ", (string?)query["Mode"]);
        Assert.Null(Out(aim, r, "MMC-STT-V2.5"));
        var answered = await Run(aim, (aim.InputKey("MMC-ONQ-V2.5"), new JsonObject { ["Header"] = "MMC-ONQ-V2.5", ["Mode"] = "RS", ["RequestID"] = (string?)query["OntologyQueryID"], ["State"] = Home() }));
        var state = Out(aim, answered, "MMC-STT-V2.5")!;
        Assert.Equal(4, ((JsonArray)state["Relations"]!).Count);
        Assert.NotEqual("state0", (string?)state["StateID"]);
    }

    [Fact]
    public async Task StateGenerationMakesAPlanObstacleOfARefusalAndOfAFailure()
    {
        var aim = StateGeneration();
        var refused = await Run(aim, (aim.InputKey("MMC-EXR-V2.5"), new JsonObject { ["Header"] = "MMC-EXR-V2.5", ["WorkflowID"] = "w1",
            ["Responses"] = new JsonArray(new JsonObject { ["ProcessActionID"] = "pa-9", ["PAStatus"] = new JsonArray("refused") }) }));
        Assert.Equal("Refused: the Process Action pa-9 was refused", PgmAim.TextOf(Out(aim, refused, "OSD-BTO-V1.5")));
        var failed = await Run(aim, (aim.InputKey("MMC-EXR-V2.5"), new JsonObject { ["Header"] = "MMC-EXR-V2.5", ["WorkflowID"] = "w1", ["End"] = new JsonObject { ["Status"] = "failed", ["Reason"] = "no door" } }));
        Assert.Equal("Missing: no door", PgmAim.TextOf(Out(aim, failed, "OSD-BTO-V1.5")));
        var done = await Run(aim, (aim.InputKey("MMC-EXR-V2.5"), new JsonObject { ["Header"] = "MMC-EXR-V2.5", ["WorkflowID"] = "w1", ["End"] = new JsonObject { ["Status"] = "completed" } }));
        Assert.Null(Out(aim, done, "OSD-BTO-V1.5"));
    }

    // ---- Read-back & Acceptance

    private static JsonObject Workflow() => new() { ["Header"] = "MMC-WKF-V2.5", ["WorkflowID"] = "w1", ["WDL"] = "perform (MMM-PAT-V3.0) MM-Animate At \"x\"", ["DescrMetadata"] = "walk to the door\nopen it" };

    [Fact]
    public async Task ReadbackSaysTheWorkflowAndAYesAcceptsIt()
    {
        var aim = Readback();
        var said = await Run(aim, (aim.InputKey("MMC-WKF-V2.5"), Workflow()));
        Assert.Equal("MM-Send", (string?)Out(aim, said, "MMM-ACT-V3.0")!["Action"]);
        Assert.Contains("walk to the door; open it", aim.Said);
        Assert.Contains("walk to the door; open it", PgmAim.TextOf(Out(aim, said, "OSD-BTO-V1.5")));
        Assert.True(aim.Waiting);
        var other = await Run(aim, (aim.InputKey("OSD-BTO-V1.5"), PgmAim.Text("what time is it")));
        Assert.Empty(other);
        Assert.True(aim.Waiting);
        var yes = await Run(aim, (aim.InputKey("OSD-BTO-V1.5"), PgmAim.Text("Yes.")));
        Assert.Equal("w1", (string?)Out(aim, yes, "MMC-WKF-V2.5")!["WorkflowID"]);
        Assert.False(aim.Waiting);
    }

    [Fact]
    public async Task ReadbackDropsTheWorkflowOnANo()
    {
        var aim = Readback();
        await Run(aim, (aim.InputKey("MMC-WKF-V2.5"), Workflow()));
        var no = await Run(aim, (aim.InputKey("OSD-BTO-V1.5"), PgmAim.Text("no")));
        Assert.Null(Out(aim, no, "MMC-WKF-V2.5"));
        Assert.Contains("will not", aim.Said);
        Assert.False(aim.Waiting);
    }

    // ---- Execution

    [Fact]
    public async Task ExecutionGivesTheStepsOfTheAcceptedWorkflowAsTheMInstanceAnswers()
    {
        var aim = Execution();
        var workflow = new JsonObject { ["Header"] = "MMC-WKF-V2.5", ["WorkflowID"] = "w1", ["WDL"] = string.Join('\n',
            $"perform (MMM-PAT-V3.0) MM-Animate At \"{Step}\"", $"perform (MMM-PAT-V3.0) MM-Add Nil \"Bell\" At \"{Hall}\"", "offer Opened (MMM-EVT-V3.0) from device \"DoorOpened\"", "perform (MMM-PAT-V3.0) MM-Send Nil \"Hello.\" To \"Pete\"") };
        var one = await Run(aim, (aim.InputKey("MMC-WKF-V2.5"), workflow));
        var first = Out(aim, one, "MMM-PAC-V3.0")!;
        Assert.Equal("MM-Animate", (string?)Out(aim, one, "MMM-ACT-V3.0")!["Action"]);
        Assert.Equal("MM-Animate", (string?)first["DescrMetadata"]);
        // nothing moves on until the M-Instance has answered it
        Assert.Empty(await Run(aim));
        var two = await Run(aim, (aim.InputKey("MMM-PAC-V3.0"), Ack(first)));
        Assert.Equal("MM-Add", (string?)Out(aim, two, "MMM-PAC-V3.0")!["DescrMetadata"]);
        Assert.Null(Out(aim, two, "MMM-ACT-V3.0"));
        // the offer is waited for: an Event that is not the door opening does not end the wait
        var wait = await Run(aim, (aim.InputKey("MMM-PAC-V3.0"), Ack(Out(aim, two, "MMM-PAC-V3.0")!)));
        Assert.Empty(wait);
        Assert.Empty(await Run(aim, (aim.InputKey("MMM-EVT-V3.0"), new JsonObject { ["Header"] = "MMM-EVT-V3.0", ["DescrMetadata"] = "a bell" })));
        var three = await Run(aim, (aim.InputKey("MMM-EVT-V3.0"), new JsonObject { ["Header"] = "MMM-EVT-V3.0", ["DescrMetadata"] = "The door Opened" }));
        Assert.Equal("MM-Send", (string?)Out(aim, three, "MMM-ACT-V3.0")!["Action"]);
        Assert.Equal("Hello.", PgmAim.TextOf(Out(aim, three, "OSD-BTO-V1.5")));
        Assert.Null(Out(aim, three, "MMM-PAC-V3.0"));
        Assert.True(aim.Ended);
    }

    [Fact]
    public async Task APrcessActionThatIsNotAcknowledgedEndsTheRunAsFailed()
    {
        var aim = Execution();
        var workflow = new JsonObject { ["Header"] = "MMC-WKF-V2.5", ["WDL"] = $"perform (MMM-PAT-V3.0) MM-Animate At \"{Step}\"\nperform (MMM-PAT-V3.0) MM-Animate At \"{Hall}\"" };
        var one = await Run(aim, (aim.InputKey("MMC-WKF-V2.5"), workflow));
        var refused = (JsonObject)Out(aim, one, "MMM-PAC-V3.0")!.DeepClone(); refused["PAStatus"] = new JsonArray(new JsonObject { ["Error"] = "InsRights" });
        Assert.Empty(await Run(aim, (aim.InputKey("MMM-PAC-V3.0"), refused)));
        Assert.True(aim.Failed);
    }

    [Fact]
    public void AWorkflowIsRunOnlyUpToALoopOrABranch()
    {
        var truncated = false;
        var steps = ExeAim.Steps("perform (MMM-PAT-V3.0) MM-Animate At \"x\"\nloop until Stop:\n  perform (MMM-PAT-V3.0) MM-Add Nil \"Bell\"", () => truncated = true).ToList();
        Assert.Single(steps);
        Assert.True(truncated);
    }

    [Fact]
    public async Task ADirectiveToStopClearsTheSteps()
    {
        var aim = Execution();
        var workflow = new JsonObject { ["Header"] = "MMC-WKF-V2.5", ["WDL"] = $"perform (MMM-PAT-V3.0) MM-Animate At \"{Step}\"\nperform (MMM-PAT-V3.0) MM-Animate At \"{Hall}\"" };
        await Run(aim, (aim.InputKey("MMC-WKF-V2.5"), workflow));
        var stopped = await Run(aim, (aim.InputKey(Auc.Exe), Directive(Auc.Exe, "EXE", "STP")));
        Assert.Equal("achieved", (string?)Out(aim, stopped, Auc.Exe)!["Outcome"]);
        Assert.Equal(0, aim.Pending);
        Assert.Null(Out(aim, stopped, "MMM-PAC-V3.0"));
    }

    // ---- the directives of A-User Control: every AIM answers with a status

    [Fact]
    public async Task EveryAimAnswersTheDirectiveOfAUserControlWithAStatus()
    {
        foreach (var (aim, header, acr) in new (PgmAim, string, string)[] { (Translation(), Auc.Trl, "TRL"), (Planning(), Auc.Pln, "PLN"), (StateGeneration(), Auc.Stg, "STG"), (Readback(), Auc.Rba, "RBA"), (Execution(), Auc.Exe, "EXE"), (Harmoniser(), Auc.Hrm, "HRM") })
        {
            var r = await Run(aim, (aim.InputKey(header), Directive(header, acr, "STP")));
            var status = Out(aim, r, header)!;
            Assert.Equal("RS", (string?)status["Mode"]);
            Assert.Equal("rq-1", (string?)status["RequestID"]);
            Assert.Equal("achieved", (string?)status["Outcome"]);
        }
    }

    // ---- the Topology of the Autonomous User: the order, the plan, the read-back, the acceptance, the execution and the harmony

    [Fact]
    public async Task AnOrderGoesFromTheSentenceToTheActionOfTheHarmoniser()
    {
        var trl = Translation(); var stg = StateGeneration(); var pln = Planning(); var rba = Readback(); var exe = Execution(); var hrm = Harmoniser();
        var cxd = new JsonObject { ["Header"] = "PGM-CXD-V1.0", ["MInstance"] = "mi", ["UEnvironment"] = "ue", ["SessionID"] = "s1" };
        // the sentence becomes a Goal; the Context gives the State; Planning composes
        var speaker = Out(trl, await Run(trl, (trl.InputKey("MMC-TDO-V2.5"), Tdo("step outside and ring the bell"))), "MMC-EST-V2.5")!;
        var asked = Out(stg, await Run(stg, (stg.InputKey("PGM-CXD-V1.0"), cxd)), "MMC-ONQ-V2.5")!;
        var answer = new JsonObject { ["Header"] = "MMC-ONQ-V2.5", ["Mode"] = "RS", ["RequestID"] = (string?)asked["OntologyQueryID"], ["State"] = Home() };
        var state = Out(stg, await Run(stg, (stg.InputKey("MMC-ONQ-V2.5"), answer)), "MMC-STT-V2.5")!;
        var workflow = Out(pln, await Run(pln, (pln.InputKey("MMC-EST-V2.5"), speaker), (pln.InputKey("MMC-STT-V2.5"), state)), "MMC-WKF-V2.5")!;
        // it is said back and accepted
        var said = Out(rba, await Run(rba, (rba.InputKey("MMC-WKF-V2.5"), workflow)), "MMM-ACT-V3.0")!;
        Assert.Equal("MM-Send", (string?)said["Action"]);
        var accepted = Out(rba, await Run(rba, (rba.InputKey("OSD-BTO-V1.5"), PgmAim.Text("yes"))), "MMC-WKF-V2.5")!;
        // Execution gives its steps one at a time: the door is opened (a Process Action only), then the Persona goes out (a Process Action and the Action that animates it)
        var open = await Run(exe, (exe.InputKey("MMC-WKF-V2.5"), accepted));
        Assert.Equal("Property Change", (string?)Out(exe, open, "MMM-PAC-V3.0")!["DescrMetadata"]);
        Assert.Null(Out(exe, open, "MMM-ACT-V3.0"));
        var step = await Run(exe, (exe.InputKey("MMM-PAC-V3.0"), Ack(Out(exe, open, "MMM-PAC-V3.0")!)));
        var action = Out(exe, step, "MMM-ACT-V3.0")!;
        Assert.Equal("MM-Animate", (string?)action["Action"]);
        // the Harmoniser, told the Workflow, lets the Action through
        var harmony = await Run(hrm, (hrm.InputKey("MMC-WKF-V2.5"), accepted), (hrm.InputKey("MMM-ACT-V3.0", 1), action));
        Assert.Equal("MM-Animate", (string?)Out(hrm, harmony, "MMM-ACT-V3.0")!["Action"]);
        var report = Out(hrm, harmony, "PGM-HRP-V1.0")!;
        Assert.All(((JsonArray)report["Items"]!).OfType<JsonObject>(), i => Assert.Equal("passed", (string?)i["Decision"]));
    }
}

// A-USER CONTROL DIRECTS THE DIALOGUE AIMS: a Request each when a Human Command comes, a stop for all that can be stopped, their statuses taken, the Response of the M-Instance relayed.
public class AucDialogueTests
{
    private static readonly AmdStore Store = Scanned();
    private static AmdStore Scanned() { var s = new AmdStore(Repository.Amds); s.Scan(); return s; }

    private static AucAim Auc1() => new("1PGM-AUC-V1.0-I01", AimPortReader.Load(Store, "1PGM-AUC-V1.0-I01"));

    private static JsonObject Command(string intent, string type = "order") => new()
    {
        ["Header"] = "PGM-HCM-V1.0", ["Mode"] = "RQ", ["MInstance"] = "mi", ["UEnvironment"] = "ue", ["SessionID"] = "s1", ["HumanCommandID"] = "hc1", ["HumanCommandTime"] = PgmAim.Time(),
        ["CommandIntent"] = intent, ["CommandType"] = type
    };

    private static async Task<Dictionary<string, JsonObject>> Run(AucAim aim, params (string Key, JsonObject Data)[] given)
    {
        var r = await aim.ProcessAsync(new Message { MessageId = "m", Ports = given.ToDictionary(g => g.Key, g => g.Data.ToJsonString()) });
        return r.Ports.ToDictionary(p => p.Key, p => (JsonNode.Parse(p.Value) as JsonObject)!);
    }

    [Fact]
    public async Task ACommandIsDirectedToTranslationStateGenerationPlanningAndTheHarmoniser()
    {
        var aim = Auc1();
        var r = await Run(aim, (aim.InputKey("PGM-HCM-V1.0"), Command("step outside and ring the bell")));
        Assert.Equal("TRA", (string?)r[aim.OutputKey(Auc.Trl)]["Instruction"]);
        Assert.Equal("GST", (string?)r[aim.OutputKey(Auc.Stg)]["Instruction"]);
        Assert.Equal("GLA", (string?)r[aim.OutputKey(Auc.Pln)]["Instruction"]);
        Assert.Equal("HRM", (string?)r[aim.OutputKey(Auc.Hrm)]["Instruction"]);
        // the Rights it gives are the Process Actions it is allowed; it holds no Rules, so none are sent
        Assert.Contains("Property Change", r[aim.OutputKey("MMM-RGT-V3.0")].ToJsonString());
        Assert.False(r.ContainsKey(aim.OutputKey("MMM-RUL-V3.0")));
        Assert.False(r.ContainsKey(aim.OutputKey(Auc.Rba)));
    }

    [Fact]
    public async Task ACommandThatStopsStopsTheAimsThatCanBeStopped()
    {
        var aim = Auc1();
        var r = await Run(aim, (aim.InputKey("PGM-HCM-V1.0"), Command("stop", "terminate")));
        foreach (var header in new[] { Auc.Trl, Auc.Stg, Auc.Rba, Auc.Exe, Auc.Hrm }) Assert.Equal("STP", (string?)r[aim.OutputKey(header)]["Instruction"]);
        Assert.False(r.ContainsKey(aim.OutputKey(Auc.Pln)));
        Assert.False(r.ContainsKey(aim.OutputKey("MMM-RGT-V3.0")));
    }

    [Fact]
    public async Task TheStatusOfTranslationIsKeptAndARefusalRejectsTheCommand()
    {
        var aim = Auc1();
        await Run(aim, (aim.InputKey("PGM-HCM-V1.0"), Command("step outside")));
        var directive = Auc.Directive(Auc.Trl, new PgmAim.Session("mi", "ue", "s1"), "TRA");
        var status = Auc.Status(directive, "not_achieved", "not_permitted");
        var r = await Run(aim, (aim.InputKey(Auc.Trl), status));
        Assert.Single(aim.Statuses);
        Assert.Equal("rejected", (string?)r[aim.OutputKey("PGM-HCM-V1.0")]["ExecutionResult"]);
    }

    [Fact]
    public async Task TheHarmonisationReportIsKept()
    {
        var aim = Auc1();
        await Run(aim, (aim.InputKey("PGM-HRP-V1.0"), new JsonObject { ["Header"] = "PGM-HRP-V1.0", ["Items"] = new JsonArray() }));
        Assert.NotNull(aim.HarmonisationReport);
    }
}
