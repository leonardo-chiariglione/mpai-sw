using System.Text.Json.Nodes;

using Mpai.Mmm.Server;
using Mpai.Pgm;

namespace Mpai.Aif.Tests;

// SPATIAL AWARENESS (2026-12-08): what is said of a position in a geometry, and that it reaches the language model of an A-User through Domain Access, Context Description,
// Prompt Creation and Basic Knowledge.
[Trait("Group", "Fast"), Collection("AUserHost")]
public class SpaceTests
{
    [Fact]
    public void ThePositionIsSaidWithTheDoorsToPass()
    {
        var home = Space.Location("Flat", "flat", "home",
        [
            Space.Place("Hall", "Hall", "room", 0, 0, 4, 10, 3), Space.Place("Study", "Study", "room", 4, 0, 8, 10, 3),
            Space.Place("StudyDoor", "study door", "door Hall Study open", 3.9, 4, 4.1, 5, 2.2),
            Space.Place("FrontDoor", "front door", "door Square Hall closed", 1, -0.1, 2, 0.1, 2.2),
            Space.Place("Hall-Doorstep", "outside the front door", "doorstep FrontDoor", 0, -2, 3, -0.5, 3)
        ], []);
        var world = Space.Location("W", "world", "world", [], [home]);
        var inStudy = Space.Describe(world, 6, 5);
        Assert.Contains("You are in Study (Study), inside the flat.", inStudy);
        Assert.Contains("The front door (FrontDoor) is closed and joins outside and Hall (Hall).", inStudy);
        Assert.Contains("From where you are to outside you pass: the study door, then the front door.", inStudy);
        Assert.Contains("You are at Hall-Doorstep, outside the front door of the flat.", Space.Describe(world, 1.5, -1));
        Assert.Equal((1.5, -2.0), Space.Position("At: 1.5 -2"));
        Assert.Null(Space.Position("Seen: Leo"));
    }

    [Theory]
    [InlineData("ring the bell, wait for the door to open, and if you are asked, tell your identity", false)]
    [InlineData("ring and wait until the door is opened", false)]
    [InlineData("wait for the door to open", false)]
    [InlineData("when the bell rings, open the door", true)]
    [InlineData("wait for the bell, then open the door", true)]
    public void WhatIsWaitedForIsNotOrdered(string said, bool change) => Assert.Equal(change, BknAim.Asked(said).Change);

    private sealed class Listening : ILanguageModel
    {
        public readonly List<string> Systems = [];
        public Task<string> AnswerAsync(string system, string user, JsonObject schema)
        {
            lock (Systems) Systems.Add(system);
            var answer = new JsonObject { ["condition"] = "", ["sound"] = "", ["reply"] = "All right.", ["worldActions"] = new JsonArray(), ["personaMoves"] = new JsonArray(), ["processActions"] = new JsonArray(), ["functions"] = new JsonArray() };
            foreach (var key in answer.Select(p => p.Key).ToList()) if (schema["properties"]?[key] is null) answer.Remove(key);
            return Task.FromResult(answer.ToJsonString());
        }
    }

    [Fact]
    public async Task WhereThingsAreReachesTheLanguageModel()
    {
        var m = new Mpai.Mmm.MInstance(Repository.Schemas);
        DoorUseCase.Setup(m);
        Assert.NotNull(m.InfoOf("Host")?["X"]);
        await using var app = MmmServer.Build(m, "http://127.0.0.1:0");
        await app.StartAsync();
        using var http = new HttpClient { BaseAddress = new Uri(app.Urls.First()) };
        var places = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["Room"] = "Room", ["Doorway"] = "Doorway", ["Hall"] = "Hall" };
        var doors = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["Door"] = "Door" };
        var model = new Listening();
        var agent = new AUserAgent(m, http, "Host", "HostPersona", places, doors, model, new SilentSynthesiser(), Repository.Root);
        try
        {
            agent.Start();
            for (var i = 0; i < 200 && !agent.Ready; i++) await Task.Delay(100);
            Assert.True(agent.Ready);
            await agent.CommandAsync("Go to the hall.");
            bool Told() { lock (model.Systems) return model.Systems.Any(s => s.Contains("Where things are: You are ")); }
            for (var i = 0; i < 150 && !Told(); i++) await Task.Delay(200);
            Assert.True(Told(), string.Join(" | ", agent.Since(0).Select(e => e.Text)));
        }
        finally { agent.Stop(); await Task.Delay(500); }
    }
}
