using System.Text.Json;
using System.Text.Json.Nodes;
using AIF.Controller;
using AIF.Store;
using Mpai.Pgm;

namespace Mpai.Aif.Tests;

// A SENTENCE IS UNDERSTOOD BEFORE ANYTHING ACTS ON IT (M3368): Interpretation in Context gives its Dialogue Act, its Propositions and the Semantic Relations between them;
// Conversation and Planning receive them.
[Trait("Group", "Fast")]
[Trait("Blocks", "Yes")]
public class UnderstandingTests
{
    private static readonly AmdStore Store = Scanned();
    private static AmdStore Scanned() { var s = new AmdStore(Repository.Amds); s.Scan(); return s; }
    private static AimPortReader Reader(string name) => AimPortReader.Load(Store, name);

    // A model that gives the analysis it is told to give; no part of an order is a step it knows unless it says "ring" or "open".
    private sealed class Analyst(string function, JsonArray? propositions = null, JsonArray? relations = null) : ILanguageModel
    {
        public Task<string> AnswerAsync(string system, string user, JsonObject schema)
        {
            if (schema["properties"]?["function"] is not null)
                return Task.FromResult(new JsonObject { ["function"] = function, ["propositions"] = propositions?.DeepClone() ?? new JsonArray(), ["relations"] = relations?.DeepClone() ?? new JsonArray() }.ToJsonString());
            var answer = new JsonObject();
            foreach (var line in user.Split('\n').Where(l => l.StartsWith("part")))
                answer[line[..line.IndexOf(':')]] = line.Contains("ring") ? "ring_bell" : line.Contains("open") ? "open_door" : "other";
            return Task.FromResult(answer.ToJsonString());
        }
    }

    private static JsonObject Said(bool action, string subject, string predicate, string obj, bool negative = false) =>
        new() { ["subject"] = subject, ["action"] = action, ["predicate"] = predicate, ["object"] = obj, ["negative"] = negative };
    private static JsonObject Link(string type, int first, int second) => new() { ["type"] = type, ["first"] = first, ["second"] = second };
    private static JsonObject Tdo(string text) => new() { ["Header"] = "MMC-TDO-V2.5", ["TextDescriptorsObjectID"] = "t1", ["TextDescriptorsData"] = new JsonArray(new JsonObject { ["Data"] = text }) };

    private static async Task<Dictionary<string, JsonNode>> Run(PgmAim aim, params (string Key, JsonNode Data)[] given)
    {
        var result = await aim.ProcessAsync(new Message { MessageId = "m", Ports = given.ToDictionary(g => g.Key, g => g.Data.ToJsonString()) });
        return result.Ports.ToDictionary(p => p.Key, p => JsonNode.Parse(p.Value)!);
    }

    private static InterpretationAim Iic(ILanguageModel model) => new("1PGM-IIC-V1.0-I01", Reader("1PGM-IIC-V1.0-I01"), model);
    private static async Task<(InterpretationAim Aim, Dictionary<string, JsonNode> Out)> Heard(ILanguageModel model, string sentence)
    {
        var aim = Iic(model);
        return (aim, await Run(aim, (aim.InputKey("MMC-TDO-V2.5"), Tdo(sentence))));
    }
    private static bool HasGoal((InterpretationAim Aim, Dictionary<string, JsonNode> Out) h) => h.Out.ContainsKey(h.Aim.OutputKey("MMC-EST-V2.5"));
    private static JsonNode Act((InterpretationAim Aim, Dictionary<string, JsonNode> Out) h) => h.Out[h.Aim.OutputKey(Understanding.ActType)];

    [Fact]
    public async Task ASentenceGivesItsDialogueActPropositionsAndRelations()
    {
        var model = new Analyst("instruct", new JsonArray(Said(true, "A-User", "ring", "bell"), Said(true, "A-User", "open", "door")), new JsonArray(Link("Temporal-Before", 1, 2)));
        var h = await Heard(model, "ring the bell and then open the door");
        Assert.True(HasGoal(h));
        Assert.Equal("instruct", Understanding.FunctionOf((JsonObject)Act(h)));
        Assert.Equal("valid", PgmRig.Check(Act(h)));
        var propositions = (JsonArray)h.Out[h.Aim.OutputKey(Understanding.PropositionType)];
        Assert.Equal(2, propositions.Count);
        Assert.Equal(("ring", "bell"), ((string?)propositions[0]!["Proposition"]!["Object"], (string?)propositions[0]!["Proposition"]!["Target"]));
        Assert.All(propositions, p => Assert.Equal("positive", (string?)p!["Proposition"]!["Polarity"]));
        Assert.Equal("valid", PgmRig.Check(h.Out[h.Aim.OutputKey(Understanding.RelationType)]));
    }

    [Theory]
    [InlineData("propositionalQuestion", "is the door open?")]
    [InlineData("inform", "the bell is rung inside")]
    public async Task AQuestionOrAStatementIsNoOrder(string function, string sentence)
    {
        var h = await Heard(new Analyst(function), sentence);
        Assert.False(HasGoal(h));
        Assert.Equal(function, Understanding.FunctionOf((JsonObject)Act(h)));
    }

    [Theory]
    [InlineData("do not open the door")]
    [InlineData("don't ring the bell")]
    public async Task WhatIsAskedNotToBeDoneIsNotDone(string sentence)
    {
        // whatever the model makes of the negation, the sentence says it
        var verb = sentence.Contains("open") ? "open" : "ring";
        var h = await Heard(new Analyst("instruct", new JsonArray(Said(true, "A-User", verb, "door"))), sentence);
        Assert.False(HasGoal(h));
        Assert.Equal("negative", (string?)((JsonArray)h.Out[h.Aim.OutputKey(Understanding.PropositionType)])[0]!["Proposition"]!["Polarity"]);
    }

    [Fact]
    public async Task WhatTheModelCallsNegatedIsNotBelieved()
    {
        var said = Said(true, "A-User", "open", "door");
        said["negative"] = true;
        var h = await Heard(new Analyst("instruct", new JsonArray(said)), "open the door");
        Assert.True(HasGoal(h));
        Assert.Equal("positive", (string?)((JsonArray)h.Out[h.Aim.OutputKey(Understanding.PropositionType)])[0]!["Proposition"]!["Polarity"]);
    }

    private static PlnAim Pln() => new("1PGM-PLN-V1.0-I01", Reader("1PGM-PLN-V1.0-I01"), Path.Combine(Repository.Root, "AIMs", "PGM", "V1.0", "Planning"));
    private static JsonObject Home()
    {
        const string mmm = "https://ontologies.mpai.community/MMM4/V3.0/mmm#";
        JsonObject R(string s, string r, string o) => new() { ["Relation"] = new JsonObject { ["Subject"] = s, ["Relation"] = mmm + r, ["Object"] = o } };
        return new() { ["Header"] = "MMC-STT-V2.5", ["StateID"] = "s0", ["Relations"] = new JsonArray(R("Leo", "at", "Hall"), R("Leo", "serves", "Pete"), R("Door", "leadsInto", "Hall"), R("Door", "leadsOutTo", "Step")) };
    }

    [Fact]
    public async Task PlanningDoesNotActOnAConditionItCannotCheck()
    {
        var model = new Analyst("instruct", new JsonArray(Said(false, "Anna", "is", "there"), Said(true, "A-User", "open", "door")), new JsonArray(Link("Condition", 1, 2)));
        var h = await Heard(model, "open the door if Anna is there");
        var pln = Pln();
        var given = new List<(string, JsonNode)>
        {
            (pln.InputKey(Understanding.ActType), Act(h).DeepClone()), (pln.InputKey(Understanding.PropositionType), h.Out[h.Aim.OutputKey(Understanding.PropositionType)].DeepClone()),
            (pln.InputKey(Understanding.RelationType), h.Out[h.Aim.OutputKey(Understanding.RelationType)].DeepClone()), (pln.InputKey("MMC-STT-V2.5"), Home()),
            (pln.InputKey("MMC-EST-V2.5"), new JsonObject { ["Header"] = "MMC-EST-V2.5", ["Goals"] = new JsonArray(new JsonObject { ["GoalID"] = "g", ["Objectives"] = new JsonArray(new JsonObject { ["ObjectiveID"] = "O1", ["Description"] = "open the door" }) }) })
        };
        var r = await Run(pln, given.ToArray());
        Assert.False(r.ContainsKey(pln.OutputKey("MMC-WKF-V2.5")));
        Assert.Contains("condition", PgmAim.TextOf((JsonObject)r[pln.OutputKey("OSD-BTO-V1.5")]));
    }

    [Fact]
    public void TheGoalIsMadeAsTheSentenceSays()
    {
        JsonObject Goal() => new() { ["Objectives"] = new JsonArray(new JsonObject { ["ObjectiveID"] = "O1", ["Description"] = "open the door" }, new JsonObject { ["ObjectiveID"] = "O2", ["Description"] = "ring the bell", ["After"] = new JsonArray("O1") }) };
        var before = new Understanding.Result("instruct", [new("A-User", true, "ring", "bell", false), new("A-User", true, "open", "door", false)], [new(Understanding.Before, 1, 2)]);
        var ordered = (JsonArray)Understanding.GoalAsSaid(Goal(), before)!["Objectives"]!;
        Assert.Equal("O2", (string?)ordered[0]!["ObjectiveID"]);
        Assert.Equal("O2", (string?)ordered[1]!["After"]![0]);
        var not = new Understanding.Result("instruct", [new("A-User", true, "open", "door", true), new("A-User", true, "ring", "bell", false)], []);
        Assert.Single((JsonArray)Understanding.GoalAsSaid(Goal(), not)!["Objectives"]!);
    }
}
