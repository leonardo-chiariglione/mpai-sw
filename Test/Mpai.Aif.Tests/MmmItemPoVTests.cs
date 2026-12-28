using System.Text.Json.Nodes;
using Mpai.Mmm;
using Mpai.Mmm.Client;
using Mpai.Mmm.Server;
using Mpai.Pgm;

namespace Mpai.Aif.Tests;

// POINTS OF VIEW ARE ASKED OF MMM ITEM PoV (N-103, RULES.md W1, W26): what the service and the Geometry answer, to whom; the answer to "where are you"; and when the H-User has arrived.
[Collection("MmmMeeting")]
public class MmmItemPoVTests
{
    // The world of a home with an owner, its A-User and a friend, and the services answering.
    internal sealed class Town : IAsyncDisposable
    {
        public MInstance M = null!; public JsonObject World_ = null!; public HttpClient Http = null!; public string Home = "", Hall = "", Living = "";
        private Microsoft.AspNetCore.Builder.WebApplication app = null!; private readonly CancellationTokenSource stop = new(); private Task pump = Task.CompletedTask;

        public static async Task<Town> OpenAsync(bool services = true)
        {
            var t = new Town { M = new MInstance(Repository.Schemas) };
            t.World_ = World.Setup(t.M, Repository.Root);
            t.M.AddUser("Owner", "human-owner"); t.M.AddUser("Friend", "human-friend");
            t.M.AddItem("Owner-Persona", "OSD-3DO-V1.5", "Owner", "MVS", 1, 1, yaw: 30);
            t.M.AddItem("Friend-Persona", "OSD-3DO-V1.5", "Friend", "MVS", 2, 2);
            Assert.NotNull(t.M.AssignHome("Owner"));
            t.Home = t.M.HomeIdOf("Owner")!;
            var rooms = Spatial.Rooms(t.M, t.World_, "Owner", t.Home).Select(r => (string)r!["Room"]!).ToList();
            (t.Hall, t.Living) = (rooms.First(r => r.EndsWith("-Hall", StringComparison.Ordinal)), rooms.First(r => r.EndsWith("-Living", StringComparison.Ordinal)));
            t.app = MmmServer.Build(t.M, "http://127.0.0.1:0");
            await t.app.StartAsync();
            t.Http = new HttpClient { BaseAddress = new Uri(t.app.Urls.First()) };
            var spatial = new SpatialServices(t.Http, t.M, t.World_);
            if (services) t.pump = Task.Run(async () => { while (!t.stop.IsCancellationRequested) { await spatial.PumpAsync(); await Task.Delay(50); } });
            return t;
        }
        public Task<string?> Ask(string who, string what) => SpatialServices.AskAsync(Http, M, who, what);
        public void Put(string persona, string place, double x, double y) { M.MoveOut(persona, place); M.Get(persona)!.SpatialAttitude = DoorUseCase.Attitude("SA-" + persona, x, y, 0); }
        public async ValueTask DisposeAsync() { stop.Cancel(); await pump; Http.Dispose(); await app.DisposeAsync(); Meeting.Reset(); }
    }

    [Fact]
    public async Task ThePointOfViewIsGivenWithTheRightAndRefusedWithout()
    {
        await using var t = await Town.OpenAsync();
        var own = await SpatialServices.PoVAsync(t.Http, t.M, "Owner", "Owner-Persona");
        Assert.Equal(new[] { 1.0, 1.0, 0.0 }, own!["PointOfView"]!["CartPosition"]!.AsArray().Select(v => (double)v!));
        Assert.Equal(30.0, (double)own["PointOfView"]!["Orientation"]![0]!);
        Assert.Null(new Schemas(Repository.Schemas).Check((JsonObject)own["PointOfView"]!));
        var door = Spatial.Rooms(t.M, t.World_, "Owner", t.Home).Select(r => (string)r!["Door"]!).Last();
        t.Put("Owner-Persona", t.Living, 0, 0);
        Assert.NotNull(await SpatialServices.PoVAsync(t.Http, t.M, "Owner", "Owner-Persona"));
        Assert.Equal(Spatial.Refused, await t.Ask("Friend", "pov Owner-Persona"));                 // in its home, not told to one that may not know it
        Assert.Equal(Spatial.Refused, await t.Ask("Friend", "state " + door));
        Assert.Equal("Open", (string?)(await SpatialServices.AskForAsync(t.Http, t.M, "Owner", "state " + door))!["Properties"]!["OpenState"]);
    }

    [Fact]
    public async Task TheRoomIsToldToWhoMayKnowIt()
    {
        await using var t = await Town.OpenAsync();
        t.Put("Owner-Persona", t.Living, 0, 0);
        var pov = (await SpatialServices.PoVAsync(t.Http, t.M, "Owner", "Owner-Persona"))!;
        var room = await SpatialServices.InsideAsync(t.Http, t.M, "Owner", pov);
        Assert.Equal((t.Living, t.Home, true), ((string?)room!["Room"], (string?)room["Building"], (bool)room["Home"]!));
        Assert.Null(await SpatialServices.InsideAsync(t.Http, t.M, "Friend", pov));
        t.Put("Owner-Persona", t.Hall + "-Doorstep", 0, 0);                                        // outside the front door is not in the home, whatever the place is called
        Assert.Null((string?)(await SpatialServices.InsideAsync(t.Http, t.M, "Owner", (await SpatialServices.PoVAsync(t.Http, t.M, "Owner", "Owner-Persona"))!))!["Room"]);
    }

    [Fact]
    public async Task WhereAreYouNamesTheRoomAndTheClosestThingThatDoesNotMove()
    {
        await using var t = await Town.OpenAsync();
        t.Put("Owner-Persona", t.Hall, 0, 0);
        var inside = await SpatialServices.WhereAsync(t.Http, t.M, "Owner", "Owner-Persona", "I am", "my CAV");
        Assert.Matches("^I am in Entrance hall, (next to|\\d+ m from) the door \".+\"\\.$", inside);
        t.Put("Owner-Persona", t.Hall + "-Doorstep", 0, 0);
        Assert.Equal("You are next to the door \"front door\".", await SpatialServices.WhereAsync(t.Http, t.M, "Owner", "Owner-Persona", "You are", "your CAV"));
        t.Put("Owner-Persona", "MVS", -16.7, -20);
        t.Put("Friend-Persona", "MVS", -16.7, -20.2);                                               // somebody right beside is not named
        Assert.Equal("I am 4 m from the taxi rank.", await SpatialServices.WhereAsync(t.Http, t.M, "Owner", "Owner-Persona", "I am", "my CAV"));
        t.Put("Owner-Persona", t.Living, 0, 0);
        Assert.StartsWith("I may not know", await SpatialServices.WhereAsync(t.Http, t.M, "Friend", "Owner-Persona", "You are", "your CAV"));      // without the Right
    }

    [Fact]
    public async Task QuestionsAskedTogetherGetTheirOwnAnswersAndNothingIsKept()
    {
        await using var t = await Town.OpenAsync();
        var answers = await Task.WhenAll(Enumerable.Range(0, 12).Select(i => t.Ask("Owner", i % 2 == 0 ? "pov Owner-Persona" : "pov Friend-Persona")));
        for (var i = 0; i < answers.Length; i++) Assert.Contains(i % 2 == 0 ? "PoV-Owner-Persona" : "PoV-Friend-Persona", answers[i]);
        await Task.Delay(300);
        Assert.Empty(t.M.InboxWithSenders("Owner"));
        Assert.Empty(t.M.InboxWithSenders(Spatial.Access));
    }

    [Fact]
    public async Task WithNobodyAnsweringNothingIsGuessed()
    {
        await using var t = await Town.OpenAsync(services: false);
        Assert.Equal("Nobody answers about places now.", await SpatialServices.WhereAsync(t.Http, t.M, "Owner", "Owner-Persona", "I am", "my CAV"));
    }

    private sealed class Company : ILanguageModel
    {
        public Task<string> AnswerAsync(string system, string user, JsonObject schema)
        {
            if (System.Text.RegularExpressions.Regex.IsMatch(user, @"^part\d+: ", System.Text.RegularExpressions.RegexOptions.Multiline))
                return Task.FromResult(new JsonObject((schema["properties"] as JsonObject)!.Select(p => KeyValuePair.Create(p.Key, (JsonNode?)"keep_company"))).ToJsonString());
            if (system.Contains("keep a visitor company")) return Task.FromResult(new JsonObject { ["reply"] = "Noted: " + user }.ToJsonString());
            if (schema["properties"]?["condition"] is not null && schema["properties"]?["reply"] is null) return Task.FromResult(new JsonObject { ["condition"] = "", ["sound"] = "" }.ToJsonString());
            var answer = new JsonObject { ["reply"] = "All right.", ["worldActions"] = new JsonArray(), ["personaMoves"] = new JsonArray() };
            if (schema["properties"]?["processActions"] is not null) answer["processActions"] = new JsonArray();
            if (schema["properties"]?["functions"] is not null) answer["functions"] = new JsonArray();
            if (schema["properties"]?["instruction"] is not null) answer = new JsonObject { ["instruction"] = true };
            return Task.FromResult(answer.ToJsonString());
        }
    }

    // Already with the visitor when the order is given: it is said once, and the visitor is not greeted after it.
    [Fact]
    public async Task WithTheHUserAlreadyThereTheVisitorIsNotGreeted()
    {
        await using var t = await Town.OpenAsync();
        t.M.AddUser("Anna-Owner", "human-owner", autonomous: true);
        t.M.AddItem("Anna-Owner-Persona", "OSD-3DO-V1.5", "Anna-Owner", t.Living, 0, 1);
        t.Put("Friend-Persona", t.Living, 0, 0); t.Put("Owner-Persona", t.Living, 0, -1);
        var agent = new AUserAgent(t.M, t.Http, "Anna-Owner", "Anna-Owner-Persona", AUserAgents.PlacesOf(Repository.Root), AUserAgents.DoorsOf(Repository.Root), new Company(), new SilentSynthesiser(), Repository.Root);
        try
        {
            agent.Start();
            List<string> Said() => agent.Since(0).Where(e => e.Who == "A-User").Select(e => e.Text).ToList();
            async Task<bool> Until(Func<bool> so, int seconds) { for (var i = 0; i < seconds * 5 && !so(); i++) await Task.Delay(200); return so(); }
            Assert.True(await Until(() => agent.Ready, 25), "not ready");
            await agent.CommandAsync("Entertain the visitor while I am getting there.");
            Assert.True(await Until(() => Said().Any(s => s.EndsWith("Shall I?", StringComparison.Ordinal)), 20), string.Join(" | ", Said()));
            await agent.CommandAsync("yes");
            Assert.True(await Until(() => Said().Any(s => s.Contains("I leave you with your visitor", StringComparison.Ordinal)), 15), string.Join(" | ", Said()));
            await Task.Delay(6000);
            Assert.Contains("I leave you with your visitor", Said()[^1]);                            // the last thing said
            // the next order is taken as always; and where it is, and where its human is, is asked of the services
            await agent.CommandAsync("Anna, where are you?");
            Assert.Matches("^I am in Living room, .*the door \"living room door\"\\.$", Said()[^1]);
            await agent.CommandAsync("Anna, where am I?");
            Assert.Matches("^You are in Living room, .*the door \"living room door\"\\.$", Said()[^1]);
        }
        finally { agent.Stop(); await Task.Delay(500); }
    }

    // The A-User of the owner entertains the friend in the living room; the owner comes home, first to another room, then to the living room but far from the friend, then up to the friend.
    [Fact]
    public async Task TheHUserHasArrivedWhenItIsWithTheVisitor_AndTheVisitorIsThenLeftToIt()
    {
        await using var t = await Town.OpenAsync();
        t.M.AddUser("Anna-Owner", "human-owner", autonomous: true);
        t.M.AddItem("Anna-Owner-Persona", "OSD-3DO-V1.5", "Anna-Owner", t.Living, 0, 1);
        t.Put("Friend-Persona", t.Living, 0, 0);
        var agent = new AUserAgent(t.M, t.Http, "Anna-Owner", "Anna-Owner-Persona", AUserAgents.PlacesOf(Repository.Root), AUserAgents.DoorsOf(Repository.Root), new Company(), new SilentSynthesiser(), Repository.Root);
        try
        {
            agent.Start();
            string Said() => string.Join(" | ", agent.Since(0).Select(e => $"{e.Who}: {e.Text}"));
            async Task<bool> Until(Func<bool> so, int seconds) { for (var i = 0; i < seconds * 5 && !so(); i++) await Task.Delay(200); return so(); }
            Assert.True(await Until(() => agent.Ready, 25), "not ready");
            await agent.CommandAsync("Entertain the visitor while I am getting there.");
            Assert.True(await Until(() => Said().Contains("Shall I?", StringComparison.Ordinal), 20), Said());
            await agent.CommandAsync("yes");
            await Task.Delay(4000);
            const string Leaves = "I leave you with your visitor";
            t.Put("Owner-Persona", t.Hall, 0, 0); await Task.Delay(4000);
            Assert.DoesNotContain(Leaves, Said());                                                   // in the home, in another room
            t.Put("Owner-Persona", t.Living, 0, -2.6); await Task.Delay(4000);
            Assert.DoesNotContain(Leaves, Said());                                                   // in the room, too far
            t.Put("Owner-Persona", t.Living, 0, -1.5);
            Assert.True(await Until(() => Said().Contains(Leaves, StringComparison.Ordinal), 12), Said());
            var n = agent.Since(0).Count(e => e.Who == "A-User");
            var friend = new MmmClient(t.Http, "Friend", t.M.TokenOf("Friend"));
            t.M.Get(t.Living)!.Public = true;                                                        // so that the friend may speak there
            var spoken = DoorUseCase.AudioObject("Speech-Friend-1", new byte[3200], OthersSpeech.SaidBy + "Friend: Is there a chair?");
            var r = await friend.PerformAsync("MM-Add", Uc2.C("Speech-Friend-1", at: t.Living, with: [spoken, DoorUseCase.Attitude("SA-f1", 0, 0, 0)]));
            Assert.True(r.Http is >= 200 and < 300, $"{r.Http} {r.Response.PaStatus.Detail}");
            await Task.Delay(5000);
            Assert.Equal(n, agent.Since(0).Count(e => e.Who == "A-User"));                          // nothing more is said to the visitor
        }
        finally { agent.Stop(); await Task.Delay(500); }
    }
}
