using System.Text.Json.Nodes;

using Mpai.Mmm.Server;
using Mpai.Pgm;

namespace Mpai.Aif.Tests;

// TEACHING AN A-USER, PHASE 1 (night request N-82, 2026-12-08; M3349): the vocabulary of the ontology and its check, what is kept, and the dialogue of the front door case with an A-User
// in process and a language model that stands in. The run with the real model is TeachingRealModelTests.
[Trait("Group", "Fast"), Collection("AUserHost")]
public class TeachingTests
{
    private const string Correction = "Host, no: stay outside the door, there are no bells inside.";

    // The stand-in: translates the front door case; anything else is an order, for which it also answers the Module (nothing to do).
    private sealed class StandIn : ILanguageModel
    {
        public int Translations;
        public Task<string> AnswerAsync(string system, string user, JsonObject schema)
        {
            if (schema["properties"]?["statements"] is not null)
            {
                Translations++;
                var correction = user.Contains("no bells inside") || user.Contains("bell is outside");
                JsonObject S(string s, string r, string o) => new() { ["subject"] = s, ["relation"] = r, ["object"] = o };
                // the second statement has a Place where a Role is asked: the check must drop it
                var statements = !correction ? new JsonArray()
                    : user.Contains("bell is outside") ? new JsonArray(S("Doorbell", "isAt", "Doorstep"))
                    : new JsonArray(S("Doorbell", "isNotAt", "Inside"), S("Doorstep", "waitsAt", "Outside"), S("Visitor", "waitsAt", "Doorstep"));
                return Task.FromResult(new JsonObject { ["kind"] = correction ? "correction" : "order", ["statements"] = statements }.ToJsonString());
            }
            var answer = new JsonObject { ["condition"] = "", ["sound"] = "", ["reply"] = "All right.", ["worldActions"] = new JsonArray(), ["personaMoves"] = new JsonArray(), ["processActions"] = new JsonArray(), ["functions"] = new JsonArray() };
            foreach (var key in answer.Select(p => p.Key).ToList()) if (schema["properties"]?[key] is null) answer.Remove(key);
            return Task.FromResult(answer.ToJsonString());
        }
    }

    [Fact]
    public void AStatementIsCheckedAgainstTheOntologyAndSaidBack()
    {
        var v = Vocabulary.Load(Repository.Root);
        Assert.True(v.Check(new("Doorbell", "isNotAt", "Inside")));
        Assert.False(v.Check(new("Doorbell", "isNotAt", "Garage")));     // an unknown thing
        Assert.False(v.Check(new("Doorbell", "likes", "Inside")));       // an unknown relation
        Assert.False(v.Check(new("Doorstep", "waitsAt", "Outside")));    // a place does not wait
        Assert.Equal("the doorbell is not to be found inside the apartment", v.Say(new Statement("Doorbell", "isNotAt", "Inside")));
        // every statement of the ontology about an apartment in general passes the same check
        var all = JsonNode.Parse(File.ReadAllText(Path.Combine(Repository.Root, "Services", "ontologies", "APT", "V0.1", "apartment.vocabulary.json")))!["Statements"]!.AsArray();
        foreach (var s in all.Select(s => s!.AsArray()).Where(s => (string?)s[1] != "partOf"))
            Assert.True(v.Check(new((string)s[0]!, (string)s[1]!, (string)s[2]!)), s.ToJsonString());
    }

    [Theory]
    [InlineData("Anna, no: stay outside the door, there are no bells inside", true)]
    [InlineData("That was wrong.", true)]
    [InlineData("The bell is outside.", true)]
    [InlineData("You should ring from outside.", true)]
    [InlineData("Anna, go to the front door and ring the bell.", false)]
    [InlineData("When the bell rings, open the door.", false)]
    [InlineData("Remember: ringing is done from outside.", true)]
    [InlineData("Remember to open the door when the bell rings.", false)]
    [InlineData("Sit down on the sofa.", false)]
    public void OnlyWhatOpensAsACorrectionIsAskedAbout(string said, bool asked) => Assert.Equal(asked, Vocabulary.MayBeCorrection(said));

    [Fact]
    public void WhatIsKeptComesBackAfterARestartAndCanBeWithdrawn()
    {
        var file = Path.Combine(Path.GetTempPath(), "mmm-taught-" + Guid.NewGuid().ToString("N"), "taught.json");
        var first = new Lessons(file);
        first.Keep("ann-human", "Anna-1", "no bells inside", "ring the bell", "ringing the bell", [new("Doorbell", "isNotAt", "Inside")]);
        var again = new Lessons(file);
        var lesson = Assert.Single(again.Of("ann-human"));
        Assert.Equal(("ann-human", "Anna-1", "ring the bell"), (lesson.TaughtBy, lesson.ToldTo, lesson.AfterOrder));
        Assert.Empty(again.Of("bob-human"));                       // only for the H-User who taught it
        Assert.False(again.Withdraw("bob-human", lesson.N));
        Assert.True(again.Withdraw("ann-human", lesson.N));
        Assert.Empty(new Lessons(file).Of("ann-human"));
        Assert.Contains("Doorbell", File.ReadAllText(file));       // withdrawn, not erased
    }

    [Fact]
    public async Task TheFrontDoorCaseIsSaidBackKeptOnlyIfAcceptedAndGivenToTheAUser()
    {
        var m = new Mpai.Mmm.MInstance(Repository.Schemas);
        DoorUseCase.Setup(m);
        await using var app = MmmServer.Build(m, "http://127.0.0.1:0");
        await app.StartAsync();
        using var http = new HttpClient { BaseAddress = new Uri(app.Urls.First()) };
        var places = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["Room"] = "Room", ["Doorway"] = "Doorway", ["Hall"] = "Hall" };
        var doors = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["Door"] = "Door" };
        var file = Path.Combine(Path.GetTempPath(), "mmm-taught-" + Guid.NewGuid().ToString("N"), "taught.json");
        var lessons = new Lessons(file);
        var model = new StandIn();
        AUserAgent Agent(Lessons l) => new(m, http, "Host", "HostPersona", places, doors, model, new SilentSynthesiser(), Repository.Root) { Lessons = l };
        var agent = Agent(lessons);
        string Last() => agent.Since(0).Last(e => e.Who == "A-User").Text;
        string Knowledge() => File.ReadAllText(Path.Combine(Path.GetTempPath(), "mmm-a-user", $"Host-{Environment.ProcessId}", "data", "domain-knowledge.json"));
        async Task ReadyAsync()
        {
            agent.Start();
            for (var i = 0; i < 200 && !agent.Ready; i++) await Task.Delay(100);
            Assert.True(agent.Ready);
        }
        try
        {
            await ReadyAsync();
            // an order is not asked about
            await agent.CommandAsync("Go to the hall.");
            Assert.Equal(0, model.Translations);
            // its answer comes when the Module has it: waited for, so that it does not fall among the answers below (2026-12-27)
            for (var i = 0; i < 100 && !agent.Since(0).Any(e => e.Text.StartsWith("I do not know", StringComparison.Ordinal)); i++) await Task.Delay(100);

            await agent.CommandAsync(Correction);
            Assert.Contains("I understand: the doorbell is not to be found inside the apartment; a visitor waits on the doorstep", Last());
            Assert.Empty(lessons.Of(m.HumanOf("Host") ?? "Host"));          // nothing kept before the yes

            await agent.CommandAsync("no");
            Assert.Equal("I have not kept it.", Last());
            Assert.False(File.Exists(file));

            await agent.CommandAsync(Correction);
            await agent.CommandAsync("The bell is outside.");               // reworded
            Assert.Contains("the doorbell is on the doorstep", Last());
            await agent.CommandAsync("Yes.");
            Assert.Equal("Kept as lesson 1.", Last());
            var kept = Assert.Single(lessons.Of(m.HumanOf("Host") ?? "Host"));
            Assert.Equal(("Go to the hall.", "Doorbell"), (kept.AfterOrder, kept.Statements.Single().Subject));

            // the world is closed and opened again: the A-User starts with what it was taught
            agent.Stop(); await Task.Delay(1000);
            agent = Agent(new Lessons(file));
            await ReadyAsync();
            Assert.Contains("Your human taught you: the doorbell is on the doorstep", Knowledge());

            await agent.CommandAsync("What did I teach you?");
            Assert.Contains("Lesson 1:", Last());
            await agent.CommandAsync("Forget the last lesson.");
            Assert.Equal("Lesson 1 is withdrawn.", Last());
        }
        finally { agent.Stop(); await Task.Delay(500); }
    }
}
