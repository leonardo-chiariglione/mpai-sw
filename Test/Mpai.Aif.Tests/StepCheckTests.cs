using System.Text.Json.Nodes;
using Mpai.Mmm;
using Mpai.Mmm.Client;
using Mpai.Mmm.Server;
using Mpai.Pgm;
using Xunit.Abstractions;

namespace Mpai.Aif.Tests;

// A STEP IS DONE WHEN THE WORLD SHOWS IT (N-104). The M-Instance is made to answer "done" to a Process Action that it has not performed: the User must say that the step was not done, and must not
// take the step that follows. The same orders, with nothing pretended, are done whole.
[Collection("MmmMeeting")]
public class StepCheckTests(ITestOutputHelper output)
{
    private const string Pete = "Pete-Leo", Hall = "Apt-Hall", Step = "Apt-Hall-Doorstep", Car = "CAV-MyLeo-Vehicle";

    // Orders that go to the Module: each part by its words.
    private sealed class Parts : ILanguageModel
    {
        public Task<string> AnswerAsync(string system, string user, JsonObject schema)
        {
            var answer = new JsonObject();
            foreach (var p in schema["properties"] as JsonObject ?? [])
            {
                var line = user.Split('\n').FirstOrDefault(l => l.StartsWith(p.Key + ": ", StringComparison.Ordinal)) ?? user;
                answer[p.Key] = line.Contains("bell") ? "ring_bell" : line.Contains("open the") ? "open_door" : "other";
            }
            return Task.FromResult(answer.ToJsonString());
        }
    }

    private static async Task<List<string>> OrderAsync(ThreeOrdersTests.Home home, string order, int seconds = 40)
    {
        var a = home.PeteAgent;
        var from = a.Since(0).LastOrDefault()?.N ?? 0;
        List<string> Said() => a.Since(from).Where(e => e.Who == "A-User").Select(e => e.Text).ToList();
        await a.CommandAsync(order);
        var (answered, seen, quiet) = (0, -1, DateTime.UtcNow);
        for (var clock = System.Diagnostics.Stopwatch.StartNew(); clock.Elapsed.TotalSeconds < seconds;)
        {
            await Task.Delay(200);
            var now = Said();
            if (now.Count != seen) { seen = now.Count; quiet = DateTime.UtcNow; }
            var asks = now.Count(t => t.EndsWith("Shall I?", StringComparison.Ordinal));
            if (asks > answered) { answered = asks; await a.CommandAsync("yes"); quiet = DateTime.UtcNow; continue; }
            if (now.Any(t => t.StartsWith("I have not done the rest", StringComparison.Ordinal))) { await Task.Delay(1500); break; }
            if (seen > 0 && DateTime.UtcNow - quiet > TimeSpan.FromSeconds(11)) break;
        }
        return Said();
    }

    private async Task<ThreeOrdersTests.Home> OpenAsync(string at, bool doorOpen, ILanguageModel? model = null)
    {
        var home = await ThreeOrdersTests.Home.OpenAsync(model ?? new Parts(), doorOpen, leoOutside: at == Step, annaInHall: false);
        if (at != Step && at != "Apt-Living") await home.PlaceAsync(Pete, at);
        return home;
    }
    private static bool Of(HttpRequestMessage r, string action) => r.RequestUri!.AbsolutePath.EndsWith("/" + action, StringComparison.Ordinal);

    // kind | where Pete is | door open | the order: the step, then another | the Process Action pretended | how the failure is said | what must not be said
    [Theory]
    [InlineData("turning", Hall, false, "Pete, turn around, then make two steps back.", "mm-move", "I could not turn:", "I will make")]
    [InlineData("pacing", Hall, false, "Pete, make two steps back, then turn around.", "mm-move", "I could not make 2 steps back:", "I will turn")]
    [InlineData("sitting", "Apt-Living", false, "Pete, sit down, then stand up.", "mm-move", "I could not sit in the living room:", "I will stand")]
    [InlineData("standing", "seat", false, "Pete, stand up, then turn around.", "mm-move", "I could not stand up:", "I will turn")]
    [InlineData("closing a door", Hall, true, "Pete, close the door, then turn around.", "property-change", "I could not close the front door:", "I will turn")]
    [InlineData("going close", "Apt-Living", false, "Pete, come close to the living room door, then turn around.", "mm-move", "I could not go close to", "I will turn")]
    [InlineData("ringing", Step, false, "Pete, ring the bell, then turn around.", "mm-add", "I could not ring the bell:", "I will turn")]
    public async Task AStepThatDidNotHappenIsSaidAndTheNextIsNotTaken(string kind, string at, bool doorOpen, string order, string pretended, string said, string never)
    {
        await using var home = await OpenAsync(at == "seat" ? "Apt-Living" : at, doorOpen);
        if (at == "seat") Assert.Contains(await OrderAsync(home, "Pete, sit down."), t => t.StartsWith("I am sitting", StringComparison.Ordinal));
        home.Pretend = r => Of(r, pretended);
        var lines = await OrderAsync(home, order);
        output.WriteLine(kind + ": " + string.Join(" / ", lines));
        Assert.Contains(lines, t => t.StartsWith(said, StringComparison.Ordinal));
        Assert.DoesNotContain(lines, t => t.StartsWith(never, StringComparison.Ordinal));
        Assert.Contains(lines, t => t.StartsWith("I have not done the rest: ", StringComparison.Ordinal));
        Assert.DoesNotContain(lines, t => System.Text.RegularExpressions.Regex.IsMatch(t, "^(I have (turned|made)|I am (sitting|standing|in |close|at )|ringing|the front door: )"));
    }

    [Theory]
    [InlineData(Hall, false, "Pete, turn around, then make two steps back.", "I have turned around.", "I have made 2 steps back.")]
    [InlineData(Step, false, "Pete, turn around, then turn to the door.", "I have turned around.", "I am facing the door.")]
    [InlineData("Apt-Living", false, "Pete, sit down, then stand up.", "I am sitting in the living room.", "I am standing.")]
    [InlineData(Hall, true, "Pete, close the door, then turn around.", "the front door: closed", "I have turned around.")]
    [InlineData(Step, false, "Pete, ring the bell, then turn around.", "ringing the bell", "I have turned around.")]
    public async Task TheSameOrdersAreDoneWholeWhenTheWorldDoesThem(string at, bool doorOpen, string order, string first, string second)
    {
        await using var home = await OpenAsync(at, doorOpen);
        var lines = await OrderAsync(home, order);
        output.WriteLine(string.Join(" / ", lines));
        Assert.True(lines.IndexOf(first) >= 0 && lines.IndexOf(second) > lines.IndexOf(first), string.Join(" / ", lines));
        Assert.DoesNotContain(lines, t => t.StartsWith("I could not", StringComparison.Ordinal));
    }

    // Going somewhere is the Module's, with the real language model (skipped when Ollama does not answer).
    [SkippableTheory]
    [InlineData("teleporting", "Pete, go to the library, then turn around.", "mm-move")]
    [InlineData("walking", "Pete, walk to the studio, then turn around.", "mm-animate")]
    public async Task AGoingThatDidNotHappenIsSaidAndTheNextIsNotTaken(string kind, string order, string pretended)
    {
        using (var probe = new HttpClient { Timeout = TimeSpan.FromSeconds(3) })
            try { await probe.GetStringAsync("http://127.0.0.1:11434/api/tags"); } catch { Skip.If(true, "Ollama does not answer"); }
        await using var home = await OpenAsync("Apt-Living", false, new OllamaModel("llama3.2:3b") { KeepAlive = "10m" });
        home.Pretend = r => Of(r, pretended);
        var lines = await OrderAsync(home, order, 80);
        output.WriteLine(kind + ": " + string.Join(" / ", lines));
        Assert.Contains(lines, t => t.StartsWith("I could not go to", StringComparison.Ordinal));
        Assert.Contains(lines, t => t.StartsWith("I have not done the rest: ", StringComparison.Ordinal));
        Assert.DoesNotContain(lines, t => t.StartsWith("I will turn", StringComparison.Ordinal) || t.StartsWith("I am in", StringComparison.Ordinal));
        Assert.Equal("Apt-Living", home.Where(Pete));
    }

    // What the Module does not know how to do is not done either: the next step is not taken.
    [Fact]
    public async Task WhatTheModuleCannotDoStopsTheOrder()
    {
        await using var home = await OpenAsync("Apt-Living", false);
        var lines = await OrderAsync(home, "Pete, go to the library, then turn around.");      // this model knows no going
        output.WriteLine(string.Join(" / ", lines));
        Assert.Contains(lines, t => t.StartsWith("I do not know how", StringComparison.Ordinal));
        Assert.Contains(lines, t => t.StartsWith("I have not done the rest: ", StringComparison.Ordinal));
        Assert.DoesNotContain(lines, t => t.StartsWith("I will turn", StringComparison.Ordinal));
    }

    // On a doorstep it stays on the doorstep when it turns: the centre of a doorstep was taken to be at the origin of the world, and it was put elsewhere.
    [Fact]
    public async Task WhoTurnsOnADoorstepStaysThere()
    {
        await using var home = await OpenAsync(Step, false);
        var before = AUserAgent.Placed(home.M, Pete)!;
        await OrderAsync(home, "Pete, turn around.");
        var after = AUserAgent.Placed(home.M, Pete)!;
        Assert.True(Math.Abs((double)before["X"]! - (double)after["X"]!) + Math.Abs((double)before["Y"]! - (double)after["Y"]!) < 0.1, $"{before["X"]} {before["Y"]} -> {after["X"]} {after["Y"]}");
    }

    // A car whose door is open and that nobody drives: nobody takes the A-User on board, and none lets it out.
    [Fact]
    public async Task BoardingAndGettingOutAreAskedOfTheWorld()
    {
        await using var home = await OpenAsync(Step, false);
        home.M.AddService("CAV-MyLeo");
        home.M.AddItem(Car, "OSD-3DO-V1.5", "CAV-MyLeo", "MVS", -35, 20, kind: "Vehicle", properties: [("OpenState", JsonValue.Create("Open"))]);
        home.PeteAgent.CallCav = _ => new JsonObject { ["state"] = "ready" };
        var lines = await OrderAsync(home, "Pete, get on board the CAV, then turn around.");
        output.WriteLine(string.Join(" / ", lines));
        Assert.Contains(lines, t => t.StartsWith("I could not get on board", StringComparison.Ordinal));
        Assert.Contains(lines, t => t.StartsWith("I have not done the rest", StringComparison.Ordinal));
        Assert.DoesNotContain(lines, t => t.StartsWith("I am on board", StringComparison.Ordinal));
        // on board, as the world has it; the way out is pretended
        var car = AUserAgent.Placed(home.M, Pete)!;
        home.M.Get(Car)!.Properties["Passengers"] = $"[{{\"User\":\"{Pete}\",\"Persona\":\"{Pete}-Persona\",\"Seat\":[0.42,0.15]}}]";
        await new MmmClient(home.Http, Pete, home.M.TokenOf(Pete)).PerformAsync("MM-Move", Uc2.C($"{Pete}-Persona", to: "MVS", with: [DoorUseCase.Attitude("SA-seat", -34.58, 20.15, 0)]));
        home.Pretend = r => Of(r, "mm-move");
        lines = await OrderAsync(home, "Pete, get out of the CAV, then turn around.");
        output.WriteLine(string.Join(" / ", lines));
        Assert.Contains(lines, t => t.StartsWith("I could not get out of the CAV", StringComparison.Ordinal));
        Assert.DoesNotContain("I am out of the CAV.", lines);
    }

    // What the page asks for the H-User, and what the services answer: so, and not so.
    [Fact]
    public async Task ThePageIsToldWhatIsNotSo()
    {
        await using var t = await MmmItemPoVTests.Town.OpenAsync();
        var check = new StepCheck(t.Http, t.M, "Owner", "Owner-Persona");
        Task<string?> Ask(string json) => check.AskedAsync(JsonNode.Parse(json)!.AsObject());
        var door = Spatial.Rooms(t.M, t.World_, "Owner", t.Home).Select(r => (string)r!["Door"]!).First();
        var right = await Task.WhenAll(Ask("""{"on":null,"in":"MVS","x":1,"y":1,"yaw":30}"""), Ask($$"""{"door":"{{door}}","open":true}"""), Ask("""{"show":false}"""));
        Assert.All(right, Assert.Null);
        var wrong = await Task.WhenAll(Ask("""{"on":null,"in":"Library","x":1,"y":1,"yaw":30}"""), Ask("""{"on":null,"in":"MVS","x":4,"y":1,"yaw":30}"""), Ask("""{"on":null,"in":"MVS","x":1,"y":1,"yaw":200}"""),
            Ask($$"""{"door":"{{door}}","open":false}"""), Ask("""{"show":true}"""), Ask("""{"on":"CAV-MyOwner-Vehicle"}"""), check.PlacedAsync("Speech-never-said", "MVS"), check.PlacedAsync("Message-never-sent", null));
        foreach (var w in wrong) output.WriteLine(w ?? "(so)");
        Assert.All(wrong, Assert.NotNull);
        Assert.Contains("not in Library", wrong[0]); Assert.Contains("3.0 m from there", wrong[1]); Assert.Contains("another way", wrong[2]); Assert.Contains("open", wrong[3]); Assert.Contains("no show", wrong[4]);
    }

    [Fact]
    public async Task WithNobodyToAskNothingIsSaidToBeDone()
    {
        await using var t = await MmmItemPoVTests.Town.OpenAsync(services: false);
        Assert.Contains("cannot tell", await new StepCheck(t.Http, t.M, "Owner", "Owner-Persona").AtAsync("MVS", seconds: 2));
    }
}
