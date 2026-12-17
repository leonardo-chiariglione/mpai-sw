using System.Text.Json.Nodes;
using AIF.Controller;
using AIF.Store;
using Mpai.Pgm;

namespace Mpai.Aif.Tests;

// THE HARMONISER (PGM-HRM): the Actions and Process Actions of Execution and of Basic Knowledge, made one sequence by rules; every decision is in the Harmonisation Report.
public class HarmoniserTests
{
    private const string Name = "1PGM-HRM-V1.0-I01";

    private static HrmAim Make()
    {
        var store = new AmdStore(Repository.Amds); store.Scan();
        return new HrmAim(Name, AimPortReader.Load(store, Name));
    }

    private static JsonObject Action(string keyword) => new() { ["Header"] = "MMM-ACT-V3.0", ["Action"] = keyword };
    private static JsonObject Request(string kind) => new() { ["Header"] = "MMM-PAC-V3.0", ["DescrMetadata"] = kind };
    private static JsonObject Workflow(string wdl) => new() { ["Header"] = "MMC-WKF-V2.5", ["WDL"] = wdl };

    private static async Task<(JsonObject? Action, JsonObject? Request, JsonObject? Report)> Run(HrmAim aim, Dictionary<string, JsonNode> given)
    {
        var message = new Message { MessageId = "m", Ports = given.ToDictionary(g => g.Key, g => g.Value.ToJsonString()) };
        var result = await aim.ProcessAsync(message);
        JsonObject? Out(string key) => result.Ports.TryGetValue(key, out var json) ? JsonNode.Parse(json) as JsonObject : null;
        return (Out(aim.OutputKey("MMM-ACT-V3.0")), Out(aim.OutputKey("MMM-PAC-V3.0")), Out(aim.OutputKey("PGM-HRP-V1.0")));
    }

    private static string[] Decisions(JsonObject? report) => (report!["Items"] as JsonArray)!.OfType<JsonObject>().Select(i => $"{i["Source"]} {i["Kind"]} {i["Decision"]} {i["Reason"]}".TrimEnd()).ToArray();

    [Fact]
    public async Task AnActionOfTheWorkflowPassesAndOneOfBasicKnowledgeOnAnotherChannelToo()
    {
        var aim = Make();
        var (act, _, report) = await Run(aim, new()
        {
            [aim.InputKey("MMC-WKF-V2.5")] = Workflow("perform (MMM-PAT-V2.2) MM-Move Nil \"x\""),
            [aim.InputKey("MMM-ACT-V3.0", 1)] = Action("MM-Move"), [aim.InputKey("MMM-ACT-V3.0", 2)] = Action("MM-Animate")
        });
        Assert.Equal("MM-Move", (string?)act!["Action"]);
        Assert.Equal(["Execution Action passed", "BasicKnowledge Action passed"], Decisions(report));
        var (second, _, _) = await Run(aim, []);   // the one that waited
        Assert.Equal("MM-Animate", (string?)second!["Action"]);
    }

    [Fact]
    public async Task OnOneChannelTheWorkflowWinsOverBasicKnowledge()
    {
        var aim = Make();
        var (act, _, report) = await Run(aim, new()
        {
            [aim.InputKey("MMC-WKF-V2.5")] = Workflow("perform MM-Animate At \"Hall\""),
            [aim.InputKey("MMM-ACT-V3.0", 1)] = Action("MM-Animate"),
            [aim.InputKey("MMM-ACT-V3.0", 2)] = new JsonObject { ["Header"] = "MMM-ACT-V3.0", ["Action"] = "MM-Animate", ["DescrMetadata"] = "wave" }
        });
        Assert.Equal("MM-Animate", (string?)act!["Action"]);
        Assert.Null((string?)act["DescrMetadata"]);
        Assert.Equal(["Execution Action passed", "BasicKnowledge Action dropped body_conflict"], Decisions(report));
    }

    [Fact]
    public async Task AnActionTheWorkflowDoesNotNameIsNotAuthorised()
    {
        var aim = Make();
        var (act, _, report) = await Run(aim, new()
        {
            [aim.InputKey("MMC-WKF-V2.5")] = Workflow("perform MM-Move Nil \"x\""), [aim.InputKey("MMM-ACT-V3.0", 1)] = Action("MM-Send")
        });
        Assert.Null(act);
        Assert.Equal(["Execution Action dropped not_authorised"], Decisions(report));
    }

    [Fact]
    public async Task ProcessActionsOfBasicKnowledgeAreDroppedAndThoseOfExecutionNeedTheRights()
    {
        var aim = Make();
        var (_, request, report) = await Run(aim, new()
        {
            [aim.InputKey("MMM-PAC-V3.0", 1)] = Request("MM-Move"), [aim.InputKey("MMM-PAC-V3.0", 2)] = Request("MM-Move")
        });
        Assert.Equal("MM-Move", (string?)request!["DescrMetadata"]);
        Assert.Equal(["Execution ProcessAction passed", "BasicKnowledge ProcessAction dropped not_authorised"], Decisions(report));
        var (_, none, refused) = await Run(Make(), new() { [aim.InputKey("MMM-PAC-V3.0", 1)] = Request("Transact") });
        Assert.Null(none);
        Assert.Equal(["Execution ProcessAction dropped no_rights"], Decisions(refused));
    }

    [Fact]
    public async Task TheSameActionTwiceIsMerged()
    {
        var aim = Make();
        var (act, _, report) = await Run(aim, new()
        {
            [aim.InputKey("MMC-WKF-V2.5")] = Workflow("perform MM-Animate At \"Hall\""),
            [aim.InputKey("MMM-ACT-V3.0", 1)] = Action("MM-Animate"), [aim.InputKey("MMM-ACT-V3.0", 2)] = Action("MM-Animate")
        });
        Assert.Equal("MM-Animate", (string?)act!["Action"]);
        Assert.Equal(["Execution Action passed", "BasicKnowledge Action merged duplicate"], Decisions(report));
    }
}
