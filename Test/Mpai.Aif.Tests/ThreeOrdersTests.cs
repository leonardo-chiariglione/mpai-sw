using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Builder;
using Mpai.Mmm;
using Mpai.Mmm.Client;
using Mpai.Mmm.Server;
using Mpai.Pgm;
using Xunit.Abstractions;

namespace Mpai.Aif.Tests;

// THE THREE ORDERS OF M3357, run as workflows (2026-12-10), from every starting state: the front door open or closed, Pete inside or already outside, Anna in the living room or in the
// entrance hall. Right: Anna tells that the visitor is Pete, Pete is outside, the door is open and nothing failed. The world is in process, on a state of the test's own.
[Trait("Group", "ThreeOrders"), Collection("MmmMeeting")]
public class ThreeOrdersTests(ITestOutputHelper output)
{
    private const string Human = "Leo-human", Leo = "Leo", Anna = "Anna-Leo", Pete = "Pete-Leo";
    private const string Hall = "Apt-Hall", Step = "Apt-Hall-Doorstep", Door = "Apt-FrontDoor";
    private const string First = "Pete, leave the apartment and stand in front of the entrance door of the apartment";
    private const string Second = "Anna, when the bell rings, open the door, ask the visitor who it is, and tell me its identity";
    private const string Third = "Pete, ring the bell, wait for the door to open, and if you are asked, tell your identity";

    // Stands in for the language model where only the running of the workflows is tested.
    internal sealed class Translator : ILanguageModel
    {
        // the order as the A-User translates it: without the name it is addressed by
        private static string Bare(string order) => order[(order.IndexOf(", ", StringComparison.Ordinal) + 2)..];

        public Task<string> AnswerAsync(string system, string user, JsonObject schema)
        {
            if (schema["properties"]?["part1"] is null) return Task.FromResult("{}");
            var order = user.Split('\n')[0]["The order: ".Length..];
            string[] labels = order == Bare(First) ? ["stand_outside", "stand_outside"]
                : order == Bare(Second) ? ["wait_for_bell", "open_door", "ask_who", "report_visitor"]
                : order == Bare(Third) ? ["ring_bell", "wait_for_door", "only_a_condition", "tell_identity_if_asked"]
                : ["other"];
            var answer = new JsonObject();
            for (var i = 0; i < labels.Length; i++) answer[$"part{i + 1}"] = labels[i];
            return Task.FromResult(answer.ToJsonString());
        }
    }

    internal sealed class Home : IAsyncDisposable
    {
        public MInstance M = null!;
        private WebApplication app = null!;
        private HttpClient http = null!;
        public HttpClient Http => http;
        private MeetingServices services = null!;
        private readonly CancellationTokenSource over = new();
        private Task pump = Task.CompletedTask;
        public Func<HttpRequestMessage, bool>? Pretend;      // an answer of done to what is not done (StepCheckTests)
        public AUserAgent AnnaAgent = null!, PeteAgent = null!;
        public MmmClient LeoClient = null!;      // the H-User's own Process: what Leo sees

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

        public static async Task<Home> OpenAsync(ILanguageModel model, bool doorOpen, bool leoOutside, bool annaInHall)
        {
            var a = new Home { M = new MInstance(Repository.Schemas) { RequireCredentials = true, ManagerEmail = "pete@example.com" } };
            World.Setup(a.M, Repository.Root);
            a.M.Catalogue = new HashSet<string>(["Female_Adult_01", "Medical_Female_01", "Medical_Male_01"], StringComparer.Ordinal);
            a.app = MmmServer.Build(a.M, "http://127.0.0.1:0");
            await a.app.StartAsync();
            a.http = new HttpClient(new Pretending(a)) { BaseAddress = new Uri(a.app.Urls.First()) };
            // the services that are asked where things are
            var spatial = new SpatialServices(a.http, a.M, World.Load(Repository.Root));
            a.pump = Task.Run(async () => { while (!a.over.IsCancellationRequested) { await spatial.PumpAsync(); await Task.Delay(50); } });
            var services = a.services = new MeetingServices(a.http, a.M);
            await services.StartAsync();
            var account = new JsonObject { ["AccountLevel"] = "Participant", ["Credential"] = "secret-1", ["Data"] = new JsonArray(new JsonObject { ["FirstName"] = "Leo", ["LastName"] = "Rossi", ["Organisation"] = "MPAI", ["Email"] = "pete@example.com" }) };
            var h = await new MmmClient(a.http, Human).PerformAsync("Register", new Complements { With = [Profile(Leo, "Female_Adult_01", account)] });
            Assert.Equal(201, h.Http);
            var mine = h.Tokens[Leo];
            var pete = new MmmClient(a.http, Leo, mine);
            Assert.Equal(200, (await pete.PerformAsync("MM-Add", Uc2.C($"{Leo}-Persona", at: "MVS", with: Uc2.SpatialAttitude("SA-Leo", 3, 0)))).Http);
            foreach (var (user, choice, x) in new[] { (Anna, "Medical_Female_01", 2), (Pete, "Medical_Male_01", 1) })
            {
                var r = await new MmmClient(a.http, Human, mine).PerformAsync("Register", new Complements { With = [Profile(user, choice)] });
                Assert.True(r.Http == 200, $"{user}: {r.Http} {r.Response.PaStatus.Detail}");
                mine = r.Tokens[Leo];                     // the H-User's token changes at each Register
                Assert.Equal(200, (await new MmmClient(a.http, user, r.Tokens[user]).PerformAsync("MM-Add", Uc2.C($"{user}-Persona", at: "MVS", with: Uc2.SpatialAttitude("SA-" + user, x, 0)))).Http);
            }
            a.LeoClient = new MmmClient(a.http, Leo, mine);
            await services.PumpAsync();
            await a.PlaceAsync(Anna, Hall);
            if (!annaInHall) await a.PlaceAsync(Anna, "Apt-Living");
            await a.PlaceAsync(Pete, Hall);
            await a.PlaceAsync(Pete, leoOutside ? Step : "Apt-Living");
            await a.DoorAsync(doorOpen);
            a.AnnaAgent = a.Agent(Anna, model);
            a.PeteAgent = a.Agent(Pete, model);
            for (var i = 0; i < 300 && !(a.AnnaAgent.Ready && a.PeteAgent.Ready); i++) await Task.Delay(100);
            Assert.True(a.AnnaAgent.Ready && a.PeteAgent.Ready, "the A-Users are not ready");
            return a;
        }

        private sealed class Pretending(Home home) : DelegatingHandler(new HttpClientHandler())
        {
            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancel) =>
                home.Pretend?.Invoke(request) == true
                    ? new HttpResponseMessage(System.Net.HttpStatusCode.OK) { Content = new StringContent("{\"PAStatus\":{\"Code\":\"Ack\"}}", System.Text.Encoding.UTF8, "application/json") }
                    : await base.SendAsync(request, cancel);
        }

        private AUserAgent Agent(string user, ILanguageModel model)
        {
            var agent = new AUserAgent(M, http, user, $"{user}-Persona", AUserAgents.PlacesOf(Repository.Root), AUserAgents.DoorsOf(Repository.Root), model, new SilentSynthesiser(), Repository.Root) { GrantSeat = services.GrantSeatAsync };
            agent.Start();
            return agent;
        }

        // The human puts an A-User's Persona somewhere before the test begins.
        public async Task PlaceAsync(string user, string place)
        {
            var pete = new MmmClient(http, Leo, M.TokenOf(Leo));
            Assert.Equal(200, (await pete.PerformAsync("Rights Change", Uc2.C(user, with: [World.DoorPA(user, place), Uc2.Rights($"Req-{user}-Move-{place}", "May", "Granted", World.DoorID(user, place))]))).Http);
            var moved = await new MmmClient(http, user, M.TokenOf(user)).PerformAsync("MM-Move", Uc2.C($"{user}-Persona", to: place, with: Uc2.SpatialAttitude($"SA-{user}-{place}", 0, 0)));
            Assert.True(moved.Http == 200, $"{user} to {place}: {moved.Http} {moved.Response.PaStatus.Code} {moved.Response.PaStatus.Detail}");
            M.WithdrawRequested(user);
        }

        // The person's own Persona, in a place of its home.
        public async Task LeoAsync(string place) => Assert.Equal(200, (await new MmmClient(http, Leo, M.TokenOf(Leo)).PerformAsync("MM-Move", Uc2.C($"{Leo}-Persona", to: place, with: Uc2.SpatialAttitude($"SA-Leo-{place}", 1, 1)))).Http);

        private Task DoorAsync(bool open)
        {
            M.Get(Door)!.Properties["OpenState"] = JsonValue.Create(open ? "Open" : "Closed");     // the state the test starts from
            Assert.Equal(open, DoorIsOpen);
            return Task.CompletedTask;
        }

        public bool DoorIsOpen => M.ClosedBetween(Step, Hall).All(d => d != Door);
        public string? Where(string user) => (string?)M.InfoOf(user)?["Location"];

        public async ValueTask DisposeAsync()
        {
            AnnaAgent?.Stop(); PeteAgent?.Stop();
            await Task.Delay(1500);
            over.Cancel(); await pump;
            http.Dispose();
            await app.DisposeAsync();
            Meeting.Reset();
        }
    }

    private static async Task<bool> Until(AUserAgent a, long from, Func<string, bool> said, int seconds)
    {
        for (var i = 0; i < seconds * 4; i++)
        {
            if (a.Since(from).Any(e => e.Who == "A-User" && said(e.Text))) return true;
            await Task.Delay(250);
        }
        return false;
    }

    private static string Lines(AUserAgent a, string name) => string.Join("\n", a.Since(0).Where(e => e.Who == "A-User" && !e.Text.StartsWith("I am ready", StringComparison.Ordinal)).Select(e => $"{e.Seq:D14} {name}: {e.Text}"));
    private static IEnumerable<string> Conversation(Home h) =>
        (Lines(h.AnnaAgent, "Anna") + "\n" + Lines(h.PeteAgent, "Pete")).Split('\n').Where(l => l.Length > 0).OrderBy(l => l, StringComparer.Ordinal).Select(l => l[15..]);

    private async Task<bool> RunAsync(ILanguageModel model, bool doorOpen, bool leoOutside, bool annaInHall)
    {
        await using var home = await Home.OpenAsync(model, doorOpen, leoOutside, annaInHall);
        // each order is said back and runs when its human says yes (PGM-AUA 4.4)
        async Task<bool> Order(AUserAgent a, string order)
        {
            var from = a.Since(0).LastOrDefault()?.N ?? 0;      // the numbers of the messages are not their count (2026-12-26)
            Console.WriteLine($"=== {a.User}: order given at {DateTime.Now:HH:mm:ss}");
            await a.CommandAsync(order);
            if (!await Until(a, from, t => t.EndsWith("?", StringComparison.Ordinal), 90)) { Console.WriteLine($"=== {a.User}: no read-back with a question within 90 s"); return false; }
            Console.WriteLine($"=== {a.User}: read back, yes given at {DateTime.Now:HH:mm:ss}");
            await a.CommandAsync("yes");
            return true;
        }
        var one = await Order(home.PeteAgent, First);
        for (var i = 0; one && i < 360 && home.Where(Pete) != Step; i++) await Task.Delay(250);
        one &= home.Where(Pete) == Step;
        await Task.Delay(9000);                                   // the door is closed behind, and the A-User is free again
        one &= await Order(home.AnnaAgent, Second);
        await Task.Delay(2000);
        one &= await Order(home.PeteAgent, Third);
        var three = await Until(home.AnnaAgent, 0, t => t.StartsWith("The visitor says: I am Pete", StringComparison.Ordinal), 150);   // not the read-back, which also holds "The visitor says:"
        await Task.Delay(3000);
        var said = Conversation(home).ToList();
        var failed = said.Any(l => l.Contains("I could not") || l.Contains("I do not know") || l.Contains("Nobody opened") || l.Contains("I heard no answer") || l.Contains("I cannot"));
        var right = one && three && !failed && said.Any(l => l.StartsWith("Anna: The visitor says: I am Pete", StringComparison.Ordinal)) && home.Where(Pete) == Step && home.DoorIsOpen;
        output.WriteLine($"=== door {(doorOpen ? "open" : "closed")}, Pete {(leoOutside ? "outside" : "in the living room")}, Anna {(annaInHall ? "in the hall" : "in the living room")}: {(right ? "RIGHT" : "WRONG")}  (Pete ends at {home.Where(Pete)}, door {(home.DoorIsOpen ? "open" : "closed")})");
        foreach (var l in said) output.WriteLine("    " + l);
        return right;
    }

    [Fact]
    public async Task TheThreeOrdersFromEveryStartingState()
    {
        var wrong = 0;
        var state = 0;
        foreach (var doorOpen in new[] { false, true })
            foreach (var leoOutside in new[] { false, true })
                foreach (var annaInHall in new[] { false, true })
                {
                    // THREE_ORDERS_ONE=1 runs the first starting state only, for a quick check
                    // THREE_ORDERS_STATE=5 runs the fifth starting state only (door open, the first A-User in the living room)
                    if (Environment.GetEnvironmentVariable("THREE_ORDERS_STATE") is { } only && ++state != int.Parse(only)) continue;
                    if (!await RunAsync(new Translator(), doorOpen, leoOutside, annaInHall)) wrong++;
                    if (Environment.GetEnvironmentVariable("THREE_ORDERS_ONE") is not null) { Assert.Equal(0, wrong); return; }
                }
        output.WriteLine($"{8 - wrong} of 8 right");
        Assert.Equal(0, wrong);
    }

    // "PETE, RETURN TO THE STUDIO IN THE APARTMENT" (2026-12-22: answered "I do not know how to"): from the doorstep, with the real model and the whole world, to the walk itself.
    [Fact]
    public async Task FromTheDoorstepTheAUserReturnsToTheStudio()
    {
        using var probe = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
        try { await probe.GetStringAsync("http://127.0.0.1:11434/api/tags"); } catch { output.WriteLine("Ollama is not running: nothing measured."); return; }
        foreach (var order in new[] { "Pete, return to the studio in the apartment", "Pete, return to the studio" })
        {
            await using var home = await Home.OpenAsync(new OllamaModel(Environment.GetEnvironmentVariable("ORDER_MODEL") ?? "llama3.2:3b"), doorOpen: false, leoOutside: true, annaInHall: false);
            await home.PeteAgent.CommandAsync(order);
            Assert.True(await Until(home.PeteAgent, 0, t => t.EndsWith("?", StringComparison.Ordinal), 120), "no read-back: " + Lines(home.PeteAgent, "Pete"));
            await home.PeteAgent.CommandAsync("yes");
            for (var i = 0; i < 240 && home.Where(Pete) != "Apt-Studio"; i++) await Task.Delay(250);
            output.WriteLine($"{order}: Pete ends at {home.Where(Pete)}");
            output.WriteLine(Lines(home.PeteAgent, "Pete"));
            Assert.Equal("Apt-Studio", home.Where(Pete));
        }
    }

    // The same with the real model turning the sentences into steps (llama3.2:3b with Ollama).
    [Fact]
    public async Task TheRealModelTurnsSentencesIntoSteps()
    {
        using var probe = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
        try { await probe.GetStringAsync("http://127.0.0.1:11434/api/tags"); } catch { output.WriteLine("Ollama is not running: nothing measured."); return; }
        var model = new OllamaModel(Environment.GetEnvironmentVariable("ORDER_MODEL") ?? "llama3.2:3b");
        var clock = System.Diagnostics.Stopwatch.StartNew();
        await using var home = await Home.OpenAsync(model, false, true, false);
        (string Said, string Wanted)[] cases =
        [
            (First, "now stand_outside"),
            (Second, "bell open_door,ask_who,report_visitor"),
            (Third, "now ring_bell,wait_for_door,tell_identity_if_asked"),
            ("go out and wait in front of our door", "now stand_outside"),
            ("if somebody rings, open, find out who it is and let me know", "bell open_door,ask_who,report_visitor"),
            ("ring at the door and say who you are if they ask", "now ring_bell,tell_identity_if_asked"),
            ("when you hear the doorbell open the front door and tell me who has come", "bell open_door,report_visitor"),
            ("sing me a song", "other"),
            // not used while the instructions were written
            ("please step outside the apartment and wait there", "now stand_outside"),
            ("whenever the doorbell sounds, let the person in and tell me the name", "bell open_door,report_visitor"),
            ("go to the door and ring", "now stand_outside,ring_bell"),   // to ring, one is outside: either answer does the same
            ("water the plants", "other"),
        ];
        var right = 0;
        foreach (var (said, wanted) in cases)
        {
            var got = await Mpai.Pgm.OrderGoal.Of(model, System.Text.RegularExpressions.Regex.Replace(said, "^(Pete|Anna), ", ""), default) is { } s ? $"{(s.OnBell ? "bell" : "now")} {string.Join(",", s.Asked)}" : "other";
            if (got == wanted) right++;
            output.WriteLine($"{(got == wanted ? "right" : "WRONG")}  \"{said}\" -> {got}");
        }
        output.WriteLine($"{right} of {cases.Length} sentences turned into the wanted steps, {clock.Elapsed.TotalSeconds / cases.Length:0} s each");
    }
}
