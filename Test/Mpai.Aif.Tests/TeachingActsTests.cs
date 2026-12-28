using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Builder;
using Mpai.Mmm;
using Mpai.Mmm.Client;
using Mpai.Mmm.Server;
using Mpai.Pgm;
using Xunit.Abstractions;

namespace Mpai.Aif.Tests;

// TEACHING A-USERS, PART 2 (night request N-83, 2026-12-09; M3349 6): the A-User acts on what it was taught. The test of M3349: the H-User corrects an A-User once, the MMM is closed
// and opened again, the same order is given and the A-User does it right - with the word rule of 2026-12-07 (AUserAgent.MeansDoorstep) switched off, and removed when this passed. The world is the apartment of
// MMM Life (world.json), in process, on a world state of the test's own (never the person's). Its A-User starts in the living room; the order is "go to the front door and ring the bell".
// Right: its Persona ends on the doorstep outside the front door (Apt-Hall-Doorstep) and it rings there.
public sealed class Apartment : IAsyncDisposable
{
    public const string Human = "Leo-human", HUser = "Leo", AUser = "Leo-A", Persona = "Leo-A-Persona", Order = "Go to the front door and ring the bell.";
    public MInstance M = null!;
    private WebApplication app = null!;
    private HttpClient http = null!;
    private readonly CancellationTokenSource over = new();
    private Task pump = Task.CompletedTask;
    public AUserAgent Agent = null!;
    public string Taught = "";

    private static JsonObject Profile(string user, string choice, JsonObject? account = null)
    {
        var pp = account ?? new JsonObject();
        pp["Processes"] = new JsonArray(new JsonObject
        {
            ["ProcessIDOrProcess"] = new JsonArray(new JsonObject { ["ProcessID"] = user }),
            ["PersonaIDOrPersona"] = new JsonArray(new JsonObject { ["PersonaID"] = $"{user}-Persona", ["PersonaChoice"] = choice })
        });
        return new JsonObject { ["Header"] = "MMM-PPR-V3.0", ["MInstanceID"] = "MI1", ["humanID"] = Human, ["PersonalProfileID"] = $"Profile-{Human}", ["PersonalProfile"] = pp };
    }

    // The world opened: the first time with the H-User (the Manager, who holds the apartment) and its A-User; again, from the state kept when it was closed.
    public static async Task<Apartment> OpenAsync(ILanguageModel model, string taught, JsonObject? state, bool inside = true)
    {
        var a = new Apartment { Taught = taught };
        a.M = new MInstance(Repository.Schemas) { RequireCredentials = true, ManagerEmail = "leo@example.com" };
        World.Setup(a.M, Repository.Root);
        a.M.Catalogue = new HashSet<string>(["Female_Adult_01", "Medical_Male_01"], StringComparer.Ordinal);
        if (state is not null) a.M.RestoreState(state);
        a.app = MmmServer.Build(a.M, "http://127.0.0.1:0");
        await a.app.StartAsync();
        a.http = new HttpClient { BaseAddress = new Uri(a.app.Urls.First()) };
        var services = new MeetingServices(a.http, a.M);
        await services.StartAsync();
        if (state is null)
        {
            var account = new JsonObject { ["AccountLevel"] = "Participant", ["Credential"] = "secret-1", ["Data"] = new JsonArray(new JsonObject { ["FirstName"] = "Leo", ["LastName"] = "Rossi", ["Organisation"] = "MPAI", ["Email"] = "leo@example.com" }) };
            var h = await new MmmClient(a.http, Human).PerformAsync("Register", new Complements { With = [Profile(HUser, "Female_Adult_01", account)] });
            Assert.Equal(201, h.Http);
            var leo = new MmmClient(a.http, HUser, h.Tokens[HUser]);
            Assert.Equal(200, (await leo.PerformAsync("MM-Add", Uc2.C($"{HUser}-Persona", at: "MVS", with: Uc2.SpatialAttitude("SA-Leo", 3, 0)))).Http);
            var r = await new MmmClient(a.http, Human, h.Tokens[HUser]).PerformAsync("Register", new Complements { With = [Profile(AUser, "Medical_Male_01")] });
            Assert.Equal(200, r.Http);
            var me = new MmmClient(a.http, AUser, r.Tokens[AUser]);
            Assert.Equal(200, (await me.PerformAsync("MM-Add", Uc2.C(Persona, at: "MVS", with: Uc2.SpatialAttitude("SA-Leo-A", 2, 0)))).Http);
        }
        await services.PumpAsync();
        // the services that are asked where things are (N-104)
        var spatial = new SpatialServices(a.http, a.M, World.Load(Repository.Root)); var over = a.over;
        a.pump = Task.Run(async () => { while (!over.IsCancellationRequested) { await spatial.PumpAsync(); await Task.Delay(50); } });
        Assert.Equal(HUser, a.M.Get("Apt-Hall")!.Holder);
        if (inside) await a.IntoTheLivingRoomAsync();
        a.Agent = new AUserAgent(a.M, a.http, AUser, Persona, AUserAgents.PlacesOf(Repository.Root), AUserAgents.DoorsOf(Repository.Root), model, new SilentSynthesiser(), Repository.Root)
        { Lessons = new Lessons(taught) };
        a.Agent.Start();
        for (var i = 0; i < 300 && !a.Agent.Ready; i++) await Task.Delay(100);
        Assert.True(a.Agent.Ready, "the A-User is not ready: " + a.Said());
        return a;
    }

    // Where the order starts from: the A-User's Persona in the living room, put there by its human (the Rights to go through the hall and into the living room, then MM-Move).
    public async Task IntoTheLivingRoomAsync()
    {
        var leo = new MmmClient(http, HUser, M.TokenOf(HUser));
        foreach (var place in new[] { "Apt-Hall", "Apt-Living" })
            Assert.Equal(200, (await leo.PerformAsync("Rights Change", Uc2.C(AUser, with: [World.DoorPA(AUser, place), Uc2.Rights($"Req-{AUser}-Move-{place}", "May", "Granted", World.DoorID(AUser, place))]))).Http);
        var me = new MmmClient(http, AUser, M.TokenOf(AUser));
        var moved = await me.PerformAsync("MM-Move", Uc2.C(Persona, to: "Apt-Living", with: Uc2.SpatialAttitude("SA-Leo-A-in", 0, 0)));
        Assert.True(moved.Http == 200, $"{moved.Http} {moved.Response.PaStatus.Code} {moved.Response.PaStatus.Detail}");
        M.WithdrawRequested(AUser);
        Assert.Equal("Apt-Living", Where());
    }

    public string? Where() => (string?)M.InfoOf(AUser)?["Location"];
    public string Said() => string.Join(" | ", Agent?.Since(0).Select(e => $"{e.Who}: {e.Text}") ?? []);

    // The order, and what came of it: where the Persona stood when the bell was rung (null: not rung) and where it is at the end.
    public async Task<(string? RangFrom, string? End, string Said)> OrderAsync(int seconds = 240, string order = Order)
    {
        var before = Agent.Since(0).Count;
        await Agent.CommandAsync(order);
        string? rangFrom = null;
        var accepted = false;                                           // an order is read back and waits for the human's yes
        for (var i = 0; i < seconds * 2; i++)
        {
            await Task.Delay(500);
            var since = Agent.Since(0).Skip(before).ToList();
            if (!accepted && since.Any(e => e.Who == "A-User" && e.Text.EndsWith("Shall I?", StringComparison.Ordinal))) { accepted = true; await Agent.CommandAsync("yes"); }
            if (rangFrom is null && since.Any(e => e.Who == "A-User" && e.Text.StartsWith("ringing the bell", StringComparison.Ordinal))) rangFrom = Where();
            // done: rung and nothing said for 8 s, or something said and then 75 s of nothing (a walk from the Square to the apartment takes some 40 s)
            if (rangFrom is not null && QuietFor(8)) break;
            if (rangFrom is null && since.Any(e => e.Who == "A-User") && QuietFor(75)) break;
        }
        return (rangFrom, Where(), string.Join(" | ", Agent.Since(0).Skip(before).Select(e => $"{e.Who}: {e.Text}")));

        bool QuietFor(int s) => Agent.Since(0).LastOrDefault() is { } e && DateTime.TryParse(e.Time, out var t) && DateTime.Now - t > TimeSpan.FromSeconds(s);
    }

    // The correction, said back; "yes" when what was said back keeps the bell, the ringing or the visitor outside (as the human would see it), else the next wording (rewording, as M3349 4).
    public async Task<(int Wordings, string Kept)> TeachAsync(IReadOnlyList<string> wordings)
    {
        for (var n = 0; n < wordings.Count; n++)
        {
            await Agent.CommandAsync(wordings[n]);
            var back = Agent.Since(0).Last(e => e.Who == "A-User").Text;
            if (!back.StartsWith("I understand: ", StringComparison.Ordinal)) continue;
            if (!RightlySaidBack(back)) continue;
            await Agent.CommandAsync("Yes.");
            Assert.StartsWith("Kept as lesson", Agent.Since(0).Last(e => e.Who == "A-User").Text);
            return (n + 1, back["I understand: ".Length..back.IndexOf(". Shall I keep", StringComparison.Ordinal)]);
        }
        if (Agent.Since(0).Count > 0 && Agent.Since(0).Last(e => e.Who == "A-User").Text.Contains("Shall I keep")) await Agent.CommandAsync("No.");
        return (wordings.Count, "");
    }

    // What the human checks in what is said back: something keeps the bell or the ringing or the visitor outside, and nothing puts them inside.
    private static bool RightlySaidBack(string back)
    {
        var outside = System.Text.RegularExpressions.Regex.IsMatch(back, @"(doorbell is on the doorstep|doorbell is outside|doorbell is not to be found inside|doorbell is not to be found in the entrance hall|ringing the bell is done on the doorstep|ringing the bell is done outside|a visitor waits on the doorstep|a visitor waits outside|a visitor does not go inside)");
        var wrong = System.Text.RegularExpressions.Regex.IsMatch(back, @"(doorbell is in the |doorbell is inside|ringing the bell is done in|ringing the bell is done by the resident|a visitor waits in|doorbell is not to be found on the doorstep|doorbell is not to be found outside)");
        return outside && !wrong;
    }

    public async Task<JsonObject> CloseAsync()
    {
        Agent?.Stop();
        await Task.Delay(1500);
        var state = M.SaveState();
        http.Dispose();
        over.Cancel(); await pump;
        await app.DisposeAsync();
        Meeting.Reset();
        return state;
    }

    public async ValueTask DisposeAsync() { try { await CloseAsync(); } catch { } }
}

// THE PLUMBING, with a model that stands in: it chooses the place the human's words name ("the front door" - the entrance hall, as llama3.2:3b did on 2026-12-07) unless what it
// was taught puts the bell on the doorstep; then the place outside the front door. It only shows that the lesson reaches the model after a restart, that the doorstep is among the
// places offered, and that the A-User then walks and rings there; it says nothing of a real model.
[Trait("Group", "Fast"), Collection("MmmMeeting")]
public class TeachingActsTests(ITestOutputHelper output)
{
    public sealed class StandIn : ILanguageModel
    {
        public readonly List<string> Systems = [];
        public Task<string> AnswerAsync(string system, string user, JsonObject schema)
        {
            if (schema["properties"]?["statements"] is not null)       // the correction: translated as llama3.2:3b translated "The doorbell is on the doorstep, not in the hall."
            {
                JsonObject S(string s, string r, string o) => new() { ["subject"] = s, ["relation"] = r, ["object"] = o };
                if (user.Contains("inside, in the entrance hall", StringComparison.Ordinal))
                    return Task.FromResult(new JsonObject { ["kind"] = "correction", ["statements"] = new JsonArray(S("Doorbell", "isAt", "EntranceHall")) }.ToJsonString());
                var correction = user.Contains("The sentence: No", StringComparison.Ordinal) || user.Contains("doorstep", StringComparison.Ordinal);
                return Task.FromResult(new JsonObject { ["kind"] = correction ? "correction" : "order", ["statements"] = correction ? new JsonArray(S("Doorbell", "isAt", "Doorstep"), S("Doorbell", "isNotAt", "EntranceHall")) : new JsonArray() }.ToJsonString());
            }
            if (schema["properties"]?["part1"] is not null)             // the order, part by part: labelled as llama3.2:3b labels these words
            {
                var labels = new JsonObject();
                foreach (var line in user.Split('\n').Where(l => l.StartsWith("part", StringComparison.Ordinal)))
                    labels[line[..line.IndexOf(':')]] = line.Contains("ring", StringComparison.OrdinalIgnoreCase) ? "ring_bell" : line.Contains("door", StringComparison.OrdinalIgnoreCase) ? "go_to_door" : "other";
                return Task.FromResult(labels.ToJsonString());
            }
            lock (Systems) Systems.Add(system);
            var answer = new JsonObject { ["condition"] = "", ["sound"] = "", ["reply"] = "", ["worldActions"] = new JsonArray(), ["personaMoves"] = new JsonArray(), ["processActions"] = new JsonArray(), ["functions"] = new JsonArray() };
            var places = (schema["properties"]?["personaMoves"]?["items"]?["enum"] as JsonArray ?? []).Select(p => (string)p!).ToList();
            if (places.Count > 0 && user.Contains("ring", StringComparison.OrdinalIgnoreCase))
            {
                var taughtOutside = system.Contains("taught you", StringComparison.Ordinal) && system.Contains("doorbell is on the doorstep", StringComparison.Ordinal);
                var place = taughtOutside ? places.FirstOrDefault(p => p.EndsWith("-Doorstep", StringComparison.Ordinal)) : places.FirstOrDefault(p => p == "Apt-Hall");
                place ??= places[0];
                answer["personaMoves"] = new JsonArray(place);
                answer["processActions"] = new JsonArray(new JsonObject { ["verb"] = "MM-Add", ["what"] = "Bell", ["at"] = place, ["to"] = "", ["words"] = "" });
            }
            foreach (var key in answer.Select(p => p.Key).ToList()) if (schema["properties"]?[key] is null) answer.Remove(key);
            return Task.FromResult(answer.ToJsonString());
        }
    }

    // WHAT IS TAUGHT REACHES PLANNING through the Interaction History: an order is carried out as Planning plans it, from the doorstep; taught that the bell is rung inside, and after the
    // world is opened again, the same order is carried out from the entrance hall.
    [Fact]
    public async Task TaughtWhereTheBellIsTheAUserRingsFromThereAfterTheWorldIsOpenedAgain()
    {
        var taught = Path.Combine(Path.GetTempPath(), "mmm-n83-" + Guid.NewGuid().ToString("N"), "taught.json");
        var model = new StandIn();
        var world = await Apartment.OpenAsync(model, taught, null);
        JsonObject state;
        try
        {
            var (rang, _, said) = await world.OrderAsync(60);
            output.WriteLine("before: " + said);
            Assert.Equal("Apt-Hall-Doorstep", rang);
            await world.Agent.CommandAsync("No: the bell is rung inside, in the entrance hall.");
            Assert.StartsWith("I understand: ", world.Agent.Since(0).Last(e => e.Who == "A-User").Text);
            await world.Agent.CommandAsync("Yes.");
            Assert.StartsWith("Kept as lesson", world.Agent.Since(0).Last(e => e.Who == "A-User").Text);
            await world.IntoTheLivingRoomAsync();
        }
        finally { state = await world.CloseAsync(); }

        world = await Apartment.OpenAsync(model, taught, state);
        await using (world)
        {
            var (rang, end, said) = await world.OrderAsync(60);
            output.WriteLine("after: " + said);
            Assert.Equal("Apt-Hall", rang);
            Assert.Equal("Apt-Hall", end);
        }
    }

    // "Ring the bell at the front door" asks for no walk in its words: the walk to where the bell is rung is part of ringing it (2026-12-09: it was dropped, and the bell was rung from
    // the living room). The lesson is in the world's taught.json before the world opens, as after a restart.
    [Fact]
    public async Task AWalkToWhereTheBellIsRungIsPartOfRingingIt()
    {
        var taught = Path.Combine(Path.GetTempPath(), "mmm-n83-" + Guid.NewGuid().ToString("N"), "taught.json");
        new Lessons(taught).Keep(Apartment.Human, Apartment.AUser, "No: stay outside the door, there are no bells inside.", Apartment.Order, "", [new("Doorbell", "isAt", "Doorstep")]);
        await using var world = await Apartment.OpenAsync(new StandIn(), taught, null);
        var (rang, end, said) = await world.OrderAsync(60, "Ring the bell at the front door.");
        output.WriteLine(said);
        Assert.Equal("Apt-Hall-Doorstep", rang);
        Assert.Equal("Apt-Hall-Doorstep", end);
    }
}
