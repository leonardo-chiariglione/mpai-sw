using System.Text.Json.Nodes;
using Mpai.Pgm;

namespace Mpai.Aif.Tests;

// THE VISITOR IS KEPT COMPANY (2026-12-26), run by the A-User of the world as in AUserAgentWorkflowTests: ordered and accepted, the A-User speaks first, and what the visitor
// says - a question or not - is answered, more than the two times others are otherwise answered. A language model of the test.
[Trait("Group", "Fast"), Collection("AUserHost")]
public class KeepCompanySceneTests
{
    private sealed class Model : ILanguageModel
    {
        public Task<string> AnswerAsync(string system, string user, JsonObject schema)
        {
            if (System.Text.RegularExpressions.Regex.IsMatch(user, @"^part\d+: ", System.Text.RegularExpressions.RegexOptions.Multiline))
                return Task.FromResult(new JsonObject((schema["properties"] as JsonObject)!.Select(p => KeyValuePair.Create(p.Key, (JsonNode?)"keep_company"))).ToJsonString());
            if (system.Contains("keep a visitor company")) return Task.FromResult(new JsonObject { ["reply"] = "Noted: " + user }.ToJsonString());
            if (schema["properties"]?["condition"] is not null && schema["properties"]?["reply"] is null)
                return Task.FromResult(new JsonObject { ["condition"] = "", ["sound"] = "" }.ToJsonString());
            var answer = new JsonObject { ["reply"] = "All right.", ["worldActions"] = new JsonArray(), ["personaMoves"] = new JsonArray() };
            if (schema["properties"]?["processActions"] is not null) answer["processActions"] = new JsonArray();
            if (schema["properties"]?["functions"] is not null) answer["functions"] = new JsonArray();
            if (schema["properties"]?["instruction"] is not null) answer = new JsonObject { ["instruction"] = true };
            return Task.FromResult(answer.ToJsonString());
        }
    }

    [Fact]
    public async Task ANoByItselfOnlyRejects()
    {
        var m = new Mpai.Mmm.MInstance(Repository.Schemas);
        Mpai.Mmm.Server.DoorUseCase.Setup(m);
        await using var app = Mpai.Mmm.Server.MmmServer.Build(m, "http://127.0.0.1:0");
        await app.StartAsync();
        using var http = new HttpClient { BaseAddress = new Uri(app.Urls.First()) };
        var places = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["Room"] = "Room", ["Doorway"] = "Doorway", ["Hall"] = "Hall" };
        var doors = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["Door"] = "Door" };
        var agent = new Mpai.Mmm.Server.AUserAgent(m, http, "Host", "HostPersona", places, doors, new Model(), new SilentSynthesiser(), Repository.Root) { Lessons = new Mpai.Mmm.Server.Lessons(null) };
        try
        {
            agent.Start();
            string Said() => string.Join(" | ", agent.Since(0).Select(e => $"{e.Who}: {e.Text}"));
            for (var i = 0; i < 200 && !agent.Ready; i++) await Task.Delay(100);
            Assert.True(agent.Ready, "not ready: " + Said());
            await agent.CommandAsync("Entertain the visitor while I am getting there.");
            for (var i = 0; i < 100 && !Said().Contains("Shall I?", StringComparison.Ordinal); i++) await Task.Delay(200);
            var from = agent.Since(0).Count();
            await agent.CommandAsync("no");
            await Task.Delay(5000);
            var after = string.Join(" | ", agent.Since(0).Skip(from).Select(e => $"{e.Who}: {e.Text}"));
            Assert.DoesNotContain("keep this", after);
            Assert.DoesNotContain("correction", after);
            Assert.Contains("will not", after);
        }
        finally { agent.Stop(); await Task.Delay(500); }
    }

    [Fact]
    public async Task WhatTheVisitorSaysIsAnsweredUntilTheHumanArrives()
    {
        var m = new Mpai.Mmm.MInstance(Repository.Schemas);
        Mpai.Mmm.Server.DoorUseCase.Setup(m);
        await using var app = Mpai.Mmm.Server.MmmServer.Build(m, "http://127.0.0.1:0");
        await app.StartAsync();
        using var http = new HttpClient { BaseAddress = new Uri(app.Urls.First()) };
        var places = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["Room"] = "Room", ["Doorway"] = "Doorway", ["Hall"] = "Hall" };
        var doors = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["Door"] = "Door" };
        var agent = new Mpai.Mmm.Server.AUserAgent(m, http, "Host", "HostPersona", places, doors, new Model(), new SilentSynthesiser(), Repository.Root);
        try
        {
            agent.Start();
            string Said() => string.Join(" | ", agent.Since(0).Select(e => $"{e.Who}: {e.Text}"));
            for (var i = 0; i < 200 && !agent.Ready; i++) await Task.Delay(100);
            Assert.True(agent.Ready, "not ready: " + Said());
            await agent.CommandAsync("Entertain the visitor while I am getting there.");
            for (var i = 0; i < 100 && !Said().Contains("keep the visitor company", StringComparison.Ordinal); i++) await Task.Delay(200);
            Assert.Contains("keep the visitor company until you arrive", Said());
            await agent.CommandAsync("yes");
            await Task.Delay(5000);
            var visitor = new Mpai.Mmm.Client.MmmClient(http, "Visitor", m.TokenOf("Visitor"));
            var n = 0;
            async Task SaysAsync(string words)
            {
                var spoken = Mpai.Mmm.Server.DoorUseCase.AudioObject($"Speech-Visitor-{++n}", new byte[3200], OthersSpeech.SaidBy + "Visitor: " + words);
                var r = await visitor.PerformAsync("MM-Add", Mpai.Mmm.Client.Uc2.C($"Speech-Visitor-{n}", at: "Room", with: [spoken, Mpai.Mmm.Server.DoorUseCase.Attitude($"SA-v{n}", 0, -2.7, 0)]));
                Assert.True(r.Http is >= 200 and < 300, $"{r.Http} {r.Response.PaStatus.Code}");
                for (var i = 0; i < 80 && !agent.Since(0).Any(e => e.Who == "A-User" && e.Text.Contains(words, StringComparison.Ordinal)); i++) await Task.Delay(200);
                Assert.True(agent.Since(0).Any(e => e.Who == "A-User" && e.Text.Contains(words, StringComparison.Ordinal)), $"not answered: {words} -- {Said()}");
            }
            await SaysAsync("When will Leo be here?");
            await SaysAsync("I brought some flowers.");
            await SaysAsync("Is there a chair?");
            await SaysAsync("It was a long walk.");
        }
        finally { agent.Stop(); await Task.Delay(500); }
    }
}
