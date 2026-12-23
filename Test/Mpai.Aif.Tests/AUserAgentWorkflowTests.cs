using System.Text.Json.Nodes;

using Mpai.Pgm;

namespace Mpai.Aif.Tests;

// AN A-USER OF THE WORLD RUNS ITS WORKFLOW (night request N-80, 2026-12-07). AllApps/MMM/Server/AUserAgent.cs - the User Agent of each A-User of "MMM Life" - runs
// Apps/MMM/LIFE/A-User/MMM-LIFE-A-User.orch with the interpreter of the User Agent: the workflow starts the A-User Module and binds the agent's devices to its boundary;
// until then the agent started the Module and read its Ports itself. In process: the door M-Instance (DoorUseCase.Setup) and its MMM-API, an agent for the Host with a
// language model of the test and the silent voice; the human commands "when the bell rings, open the door", the Visitor rings, and the door opens.
[Trait("Group", "Fast"), Collection("AUserHost")]
public class AUserAgentWorkflowTests
{
    // The model of the test: the Condition of the command first; when it holds, open the door from the Doorway and say welcome.
    private sealed class BellModel : ILanguageModel
    {
        public Task<string> AnswerAsync(string system, string user, JsonObject schema)
        {
            // Translation asks for a label for each part of the order (2026-12-17)
            if (System.Text.RegularExpressions.Regex.IsMatch(user, @"^part\d+: ", System.Text.RegularExpressions.RegexOptions.Multiline))
            {
                var labels = new JsonObject();
                foreach (System.Text.RegularExpressions.Match part in System.Text.RegularExpressions.Regex.Matches(user, @"^(part\d+): (.*)$", System.Text.RegularExpressions.RegexOptions.Multiline))
                {
                    var t = part.Groups[2].Value.ToLowerInvariant();
                    labels[part.Groups[1].Value] = t.Contains("when") ? "wait_for_bell" : t.Contains("open") ? "open_door" : t.Contains("welcome") ? "say_welcome" : "other";
                }
                return Task.FromResult(labels.ToJsonString());
            }
            if (schema["properties"]?["condition"] is not null && schema["properties"]?["reply"] is null)
                return Task.FromResult(new JsonObject { ["condition"] = "when the bell rings", ["sound"] = "Bell" }.ToJsonString());
            var answer = system.Contains("it has happened now")
                ? new JsonObject { ["reply"] = "Welcome!", ["worldActions"] = new JsonArray(new JsonObject { ["verb"] = "Property Change", ["target"] = "Door", ["change"] = "open" }), ["personaMoves"] = new JsonArray("Doorway"), ["processActions"] = new JsonArray() }
                : new JsonObject { ["reply"] = "I will do it when the bell rings.", ["worldActions"] = new JsonArray(), ["personaMoves"] = new JsonArray(), ["processActions"] = new JsonArray() };
            if (schema["properties"]?["processActions"] is null) answer.Remove("processActions");
            if (schema["properties"]?["functions"] is not null) answer["functions"] = new JsonArray();
            return Task.FromResult(answer.ToJsonString());
        }
    }

    [Fact]
    public async Task TheAUserRunsItsWorkflowAndOpensTheDoorWhenTheBellRings()
    {
        var m = new Mpai.Mmm.MInstance(Repository.Schemas);
        Mpai.Mmm.Server.DoorUseCase.Setup(m);
        await using var app = Mpai.Mmm.Server.MmmServer.Build(m, "http://127.0.0.1:0");
        await app.StartAsync();
        using var http = new HttpClient { BaseAddress = new Uri(app.Urls.First()) };

        var places = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["Room"] = "Room", ["Doorway"] = "Doorway", ["Hall"] = "Hall" };
        var doors  = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["Door"] = "Door" };
        var order = Path.Combine(Path.GetTempPath(), "mmm-order-test-" + Guid.NewGuid().ToString("N"), "Host.txt");
        Mpai.Mmm.Server.AUserAgent Agent() => new(m, http, "Host", "HostPersona", places, doors, new BellModel(), new SilentSynthesiser(), Repository.Root) { OrderFile = order };
        var agent = Agent();
        try
        {
            agent.Start();
            string Said() => string.Join(" | ", agent.Since(0).Select(e => $"{e.Who}: {e.Text}"));
            for (var i = 0; i < 200 && !agent.Ready; i++) await Task.Delay(100);
            Assert.True(agent.Ready, "not ready: " + Said());
            Assert.DoesNotContain(agent.Since(0), e => e.Text.StartsWith("I am ready"));   // nothing was asked of it: it announces nothing
            // where its Persona stands is given to the Module without any command (2026-12-22)
            for (var i = 0; i < 50 && agent.AttitudeTold is null; i++) await Task.Delay(100);
            var first = agent.AttitudeTold?.ToJsonString();
            Assert.NotNull(first);

            await agent.CommandAsync("When the bell rings, open the door and say welcome.");
            await Task.Delay(3000);   // the command is taken; the agent has begun to listen where the Persona stands
            await agent.CommandAsync("yes");   // the read-back said what it will do: the H-User accepts
            await Task.Delay(3000);
            Assert.True(File.Exists(order), "the waiting order was not kept");

            // THE WORLD IS CLOSED AND OPENED AGAIN (2026-12-07): the A-User stops; another is started for the same User, and still waits for the bell.
            agent.Stop(); await Task.Delay(1000);
            agent = Agent(); agent.Start();
            for (var i = 0; i < 200 && !agent.Ready; i++) await Task.Delay(100);
            await Task.Delay(3000);
            Assert.Contains(agent.Since(0), e => e.Text.StartsWith("I still remember what you told me"));

            // The Visitor rings: the sound of the bell, an Audio Object added in the Room.
            var visitor = new Mpai.Mmm.Client.MmmClient(http, "Visitor", m.TokenOf("Visitor"));
            var bell = Mpai.Mmm.Server.DoorUseCase.AudioObject("Sound-1", Mpai.Mmm.Server.DoorUseCase.Bell(), "a sound at the door");
            var rang = await visitor.PerformAsync("MM-Add", Mpai.Mmm.Client.Uc2.C("Sound-1", at: "Room", with: [bell, Mpai.Mmm.Server.DoorUseCase.Attitude("SA-Sound-1", 0, -2.7, 0)]));
            Assert.True(rang.Http is >= 200 and < 300, $"{rang.Http} {rang.Response.PaStatus.Code}");

            var open = false;
            for (var i = 0; i < 120 && !open; i++)
            {
                var cap = await visitor.PerformAsync("MM-Capture", Mpai.Mmm.Client.Uc2.C(at: "Room", with: Mpai.Mmm.Client.Uc2.PointOfView("PoV-Visitor")));
                var things = cap.Response.Complements?.With?.OfType<JsonObject>().FirstOrDefault()?["ItemValueOrRef"]?[0]?["Things"]?.AsArray().OfType<JsonObject>() ?? [];
                open = things.Any(t => (string?)t["ID"] == "Door" && (string?)t["Properties"]?["OpenState"] == "Open");
                if (!open) await Task.Delay(500);
            }
            Assert.True(open, "the door did not open: " + Said());
            Assert.NotEqual(first, agent.AttitudeTold?.ToJsonString());      // it walked to the Doorway: the Module was given where it is now
            Assert.False(File.Exists(order), "the order was carried out and is still kept");
            // every reply of the A-User can be heard; the reports of its actions (no sound: Speech "") are written only
            foreach (var reply in agent.Since(0).Where(e => e.Who == "A-User" && e.Speech != "").Take(3))
            {
                Assert.True(agent.SpeechOf(reply.Speech ?? "") is { Length: > 44 }, "no speech for: " + reply.Text);
                // and what is heard is an MU-Actuate to the human
                for (var i = 0; i < 100 && !agent.Actuated.Contains(reply.Speech!); i++) await Task.Delay(100);
                Assert.True(agent.Actuated.Contains(reply.Speech!), "not rendered by an MU-Actuate: " + reply.Text);
            }

            // ONE ORDER AT A TIME (2026-12-08): a second order given at once waits for the first, and is then given; "stop" drops what waits.
            await Task.Delay(8000);
            var from = agent.Since(0).Count();
            await agent.CommandAsync("Open the door.");
            await agent.CommandAsync("Say welcome.");
            Assert.Contains(agent.Since(0).Skip(from), e => e.Text == "I am still on your last order; this one comes next.");
            await agent.CommandAsync("Stop.");
            Assert.Contains(agent.Since(0).Skip(from), e => e.Text == "I have stopped.");

            // AFTER "STOP" nothing of the old order comes, and the next order is carried out by the fresh Module.
            var stopped = agent.Since(0).Count();
            await Task.Delay(8000);
            Assert.DoesNotContain(agent.Since(0).Skip(stopped), e => e.Who == "A-User" && e.Text != "I am ready: tell me what to do.");
            await agent.CommandAsync("When the bell rings, open the door and say welcome.");
            for (var i = 0; i < 100 && !agent.Since(0).Skip(stopped).Any(e => e.Text.Contains("bell rings", StringComparison.Ordinal) && e.Who == "A-User"); i++) await Task.Delay(200);
            Assert.Contains(agent.Since(0).Skip(stopped), e => e.Who == "A-User" && e.Text.Contains("bell rings", StringComparison.Ordinal));
        }
        finally { agent.Stop(); await Task.Delay(500); }
    }
}
