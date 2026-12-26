using System.Text.Json.Nodes;
using Mpai.Pgm;

namespace Mpai.Aif.Tests;

// "PETE IS WORKING ON IT" FOR EVER (2026-12-26): an A-User started anew numbers its messages after those of the one before, so that a page that asks for what is new gets it.
[Trait("Group", "Fast"), Collection("AUserHost")]
public class MessageNumbersTests
{
    private sealed class Model : ILanguageModel
    {
        public Task<string> AnswerAsync(string system, string user, JsonObject schema) => Task.FromResult("{}");
    }

    [Fact]
    public async Task AnAUserStartedAnewNumbersAfterTheOneBefore()
    {
        var m = new Mpai.Mmm.MInstance(Repository.Schemas);
        Mpai.Mmm.Server.DoorUseCase.Setup(m);
        await using var app = Mpai.Mmm.Server.MmmServer.Build(m, "http://127.0.0.1:0");
        await app.StartAsync();
        using var http = new HttpClient { BaseAddress = new Uri(app.Urls.First()) };
        var places = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["Room"] = "Room" };
        var doors = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["Door"] = "Door" };
        long last = 0;
        for (var time = 0; time < 2; time++)
        {
            var agent = new Mpai.Mmm.Server.AUserAgent(m, http, "Host", "HostPersona", places, doors, new Model(), new SilentSynthesiser(), Repository.Root);
            agent.Start();
            await agent.CommandAsync("stop");
            for (var i = 0; i < 100 && agent.Since(last).Count == 0; i++) await Task.Delay(100);
            var got = agent.Since(last);
            Assert.NotEmpty(got);
            last = got[^1].N;
            agent.Stop();
            await Task.Delay(1000);
        }
    }
}
