using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json.Nodes;

using Mpai.Mas.Server;

namespace Mpai.Aif.Tests;

// N-75 (night 2026-12-04): THE WORLD BEHIND A TUNNEL OR A REVERSE PROXY OF THIS MACHINE. Such a program connects from loopback for people of the internet; the world names a person
// by ?user= only for a browser of this machine itself, with nothing in between (no X-Forwarded-For, no Tailscale login, a Host of this machine).
[Trait("Group", "Fast")]
[Trait("Blocks", "Yes")]
[Collection("MmmMeeting")]
public class MmmBehindAProxyTests
{
    [Fact]
    public async Task UserInTheAddressNamesOnlyABrowserOfThisMachineItself()
    {
        var m = new Mpai.Mmm.MInstance(Repository.Schemas);
        var app = Mpai.Mmm.Server.MmmServer.Build(m, "http://127.0.0.1:0", Path.Combine(Repository.Root, "AllApps", "MMM", "Viewer"));
        await app.StartAsync();
        try
        {
            using var http = new HttpClient { BaseAddress = new Uri(app.Urls.First()) };
            async Task<HttpStatusCode> Ask(Action<HttpRequestMessage>? through)
            {
                using var rq = new HttpRequestMessage(HttpMethod.Get, "/viewer/whoami?user=Leonardo");
                through?.Invoke(rq);
                return (await http.SendAsync(rq)).StatusCode;
            }
            Assert.Equal(HttpStatusCode.OK, await Ask(null));                                                  // the chair's own browser
            Assert.Equal(HttpStatusCode.NotFound, await Ask(r => r.Headers.Add("X-Forwarded-For", "203.0.113.9")));   // a proxy or tunnel that says so
            Assert.Equal(HttpStatusCode.NotFound, await Ask(r => r.Headers.Host = "thalia.mpai.community"));          // a proxy that passes the public name
        }
        finally { await app.DisposeAsync(); Mpai.Mmm.Client.Meeting.Reset(); }
    }
}

// N-72 / N-73 (night 2026-12-04): THE MMM CONFERENCE ASKED FROM THE DISTRIBUTED THALIA, AND ONE CONFERENCE AT A TIME. MPAI as a Service (ConferenceRelay.cs) hands the request of a signed-in
// person to the Thalia of its desktop over loopback (the key of service-link.json) and sends the invitations that Thalia composed through its mailbox, Reply-To the chair.
// No mail is sent to a person: the outbox sender only; test accounts only; no MMM world is started (a conference "running" is a listener on the world's port, as a meeting started
// outside Thalia). Judged: the chair is the session's email, never the request's; a second request while one runs is refused with who and until when, and nothing is built;
// the desktop's Thalia not running is said at once and nothing is kept for later; the invitations sent once, when the world is up, with Reply-To the chair - and said NOT sent
// without a mailbox; the status tells the chair what was emailed and nobody else; only the chair ends it; the desktop's Thalia answers only with its key.
[Trait("Group", "Fast")]
[Trait("Blocks", "Yes")]
public class ThaliaConferenceTests
{
    private static ThaliaAccounts.Session Anna => new("anna@example.org", "laptop", DateTimeOffset.UtcNow.AddHours(1));
    private static ThaliaAccounts.Session Bob => new("bob@example.org", "laptop", DateTimeOffset.UtcNow.AddHours(1));

    // The desktop's Thalia as the Service sees it: its answers, and what it was asked.
    private sealed class Desk : IConferenceDesk
    {
        public bool Off;
        public JsonObject Now = new() { ["State"] = "none" };
        public readonly List<(HttpMethod Method, JsonObject? Given)> Asked = [];
        public Func<JsonObject, (int, JsonObject)>? OnCreate;
        public Task<(int Status, JsonObject Body)> AskAsync(HttpMethod method, JsonObject? given)
        {
            lock (Asked) Asked.Add((method, given?.DeepClone().AsObject()));
            if (Off) return Task.FromResult((0, new JsonObject { ["Message"] = "Thalia is not running on the desktop of MPAI as a Service: the conference cannot be created now. Nothing is kept for later." }));
            if (method == HttpMethod.Post)
            {
                var r = OnCreate?.Invoke(given!) ?? (200, new JsonObject { ["Ok"] = true, ["Message"] = "OK" });
                if (r.Item1 == 200) Now = new JsonObject { ["State"] = "starting", ["ChairEmail"] = (string?)given!["ChairEmail"], ["ChairName"] = (string?)given["ChairName"] };
                return Task.FromResult(r);
            }
            if (method == HttpMethod.Delete)
                return Task.FromResult(string.Equals((string?)Now["ChairEmail"], (string?)given?["ChairEmail"], StringComparison.OrdinalIgnoreCase)
                    ? (200, new JsonObject { ["Ok"] = true, ["Message"] = "The conference is ended." })
                    : (403, new JsonObject { ["Message"] = "Only its chair ends the conference." }));
            return Task.FromResult((200, Now.DeepClone().AsObject()));
        }
        public int Posts { get { lock (Asked) return Asked.Count(a => a.Method == HttpMethod.Post); } }
    }

    private static ConferenceRelay Relay(Desk desk, IMailSender mail, bool mailbox = true) => new(desk, mail, mailbox) { Every = TimeSpan.FromMilliseconds(20), AtMost = TimeSpan.FromSeconds(10) };

    private static JsonObject Running(string chair, params string[] to) => new()
    {
        ["State"] = "running", ["ChairEmail"] = chair, ["ChairName"] = "Anna Rossi", ["Until"] = "19:30 (UTC+01:00)",
        ["Address"] = "https://mmm.example.org/viewer/?world=1&mic=1", ["Invited"] = new JsonArray(to.Select(t => (JsonNode)t).ToArray()),
        ["Mails"] = new JsonArray(to.Select(t => (JsonNode)new JsonObject { ["To"] = t, ["Subject"] = "MMM meeting now, until 19:30", ["Body"] = "Hello,\n\nyou are invited...\n\nAnna Rossi" }).ToArray())
    };

    [Fact]
    public async Task TheChairIsTheEmailOfTheSessionNeverOneGivenInTheRequest()
    {
        var desk = new Desk(); var mail = new OutboxMailSender();
        var (status, body) = await Relay(desk, mail).CreateAsync(Anna, new JsonObject
        {
            ["ChairEmail"] = "mallory@example.org", ["Name"] = "Anna <script>Rossi", ["Guests"] = "carla@example.org, dario@example.org", ["Hours"] = "2", ["Mode"] = "written", ["Via"] = "direct"
        });
        Assert.Equal(200, status);
        Assert.Equal("anna@example.org", (string?)body["Chair"]);
        var sent = desk.Asked.Single(a => a.Method == HttpMethod.Post).Given!;
        Assert.Equal("anna@example.org", (string?)sent["ChairEmail"]);
        Assert.Equal("Anna scriptRossi", (string?)sent["ChairName"]);               // letters, spaces and - ' . only
        Assert.Equal("carla@example.org, dario@example.org", (string?)sent["Guests"]);
        Assert.Equal("2", (string?)sent["Hours"]);
        Assert.Equal("send", (string?)sent["Mail"]);
        Assert.DoesNotContain("mallory", sent.ToJsonString());
    }

    [Fact]
    public async Task ASecondRequestWhileOneRunsIsRefusedWithWhoAndUntilWhenAndNothingIsBuilt()
    {
        var desk = new Desk { Now = Running("anna@example.org", "carla@example.org") };
        var (status, body) = await Relay(desk, new OutboxMailSender()).CreateAsync(Bob, new JsonObject { ["Guests"] = "eva@example.org" });
        Assert.Equal(409, status);
        Assert.Contains("already running", (string?)body["Message"]);
        Assert.Contains("convened by Anna Rossi", (string?)body["Message"]);
        Assert.Contains("until 19:30", (string?)body["Message"]);
        Assert.Equal(0, desk.Posts);
        // starting counts as running
        desk.Now = new JsonObject { ["State"] = "starting", ["ChairEmail"] = "anna@example.org" };
        Assert.Equal(409, (await Relay(desk, new OutboxMailSender()).CreateAsync(Bob, new JsonObject())).Status);
        Assert.Equal(0, desk.Posts);
    }

    [Fact]
    public async Task TheDesktopsThaliaNotRunningIsSaidAndNothingIsKeptForLater()
    {
        var desk = new Desk { Off = true }; var mail = new OutboxMailSender();
        var relay = Relay(desk, mail);
        var (status, body) = await relay.CreateAsync(Anna, new JsonObject { ["Guests"] = "carla@example.org" });
        Assert.Equal(503, status);
        Assert.Contains("not running on the desktop", (string?)body["Message"]);
        Assert.Contains("Nothing is kept for later", (string?)body["Message"]);
        var asked = desk.Asked.Count;
        desk.Off = false;
        await Task.Delay(200);
        Assert.Equal(asked, desk.Asked.Count);                                          // nothing asked again by itself
        Assert.Equal(0, desk.Posts);
        Assert.Null(relay.Watching);
        Assert.Empty(mail.Sent);
    }

    [Fact]
    public async Task TheInvitationsAreSentOnceWhenTheWorldIsUpWithReplyToTheChair()
    {
        var desk = new Desk(); var mail = new OutboxMailSender();
        var relay = Relay(desk, mail);
        Assert.Equal(200, (await relay.CreateAsync(Anna, new JsonObject { ["Guests"] = "carla@example.org, dario@example.org" })).Status);
        await Task.Delay(150);
        Assert.Empty(mail.Sent);                                                        // starting: nothing yet
        desk.Now = Running("anna@example.org", "carla@example.org", "dario@example.org");
        await relay.Watching!;
        Assert.Equal(["carla@example.org", "dario@example.org"], mail.Sent.Select(m => m.To));
        Assert.All(mail.ReplyTo, r => Assert.Equal("anna@example.org", r));
        Assert.Equal("MMM meeting now, until 19:30", mail.Sent[0].Subject);
        await Task.Delay(100);
        Assert.Equal(2, mail.Sent.Count);                                               // once

        // the chair is told what was emailed; another person is not, and sees no mail text
        var (_, mine) = await relay.StatusAsync(Anna);
        Assert.True((bool)mine["Yours"]!);
        Assert.Equal(2, mine["Mailed"]!.AsArray().Count);
        Assert.Null((string?)mine["MailProblem"]);
        Assert.Null(mine["Mails"]);
        var (_, other) = await relay.StatusAsync(Bob);
        Assert.False((bool)other["Yours"]!);
        Assert.Null(other["Mailed"]);
        Assert.Equal("https://mmm.example.org/viewer/?world=1&mic=1", (string?)other["Address"]);
    }

    [Fact]
    public async Task WithoutAMailboxTheChairIsToldTheInvitationsWereNotSent()
    {
        var folder = Path.Combine(Path.GetTempPath(), "mpai-n72-" + Guid.NewGuid().ToString("N"));
        try
        {
            var desk = new Desk(); var mail = new OutboxMailSender(folder);
            var relay = Relay(desk, mail, mailbox: false);
            await relay.CreateAsync(Anna, new JsonObject { ["Guests"] = "carla@example.org" });
            desk.Now = Running("anna@example.org", "carla@example.org");
            await relay.Watching!;
            var (_, now) = await relay.StatusAsync(Anna);
            Assert.Contains("NOT sent", (string?)now["MailProblem"]);
            var written = File.ReadAllText(Directory.GetFiles(folder).Single());
            Assert.Contains("Reply-To: anna@example.org", written);
            Assert.Contains("To: carla@example.org", written);
        }
        finally { try { Directory.Delete(folder, true); } catch { } }
    }

    [Fact]
    public async Task NoInvitationWhenThePersonSaidNoneAndNoneWhenTheConferenceFails()
    {
        var desk = new Desk(); var mail = new OutboxMailSender();
        var relay = Relay(desk, mail);
        await relay.CreateAsync(Anna, new JsonObject { ["Guests"] = "carla@example.org", ["Mail"] = "none" });
        Assert.Equal("none", (string?)desk.Asked.Single(a => a.Method == HttpMethod.Post).Given!["Mail"]);
        desk.Now = Running("anna@example.org", "carla@example.org");
        await relay.Watching!;
        Assert.Empty(mail.Sent);

        var desk2 = new Desk(); var relay2 = Relay(desk2, mail);
        await relay2.CreateAsync(Anna, new JsonObject { ["Guests"] = "carla@example.org" });
        desk2.Now = new JsonObject { ["State"] = "failed", ["Phase"] = "failed: the App ended: Port 7099 is in use." };
        await relay2.Watching!;
        Assert.Empty(mail.Sent);
        desk2.Now = new JsonObject { ["State"] = "none" };
        Assert.Null((await relay2.StatusAsync(Anna)).Body["Mailed"]);
    }

    [Fact]
    public async Task OnlyTheChairEndsTheConference()
    {
        var desk = new Desk { Now = Running("anna@example.org") };
        var relay = Relay(desk, new OutboxMailSender());
        Assert.Equal(403, (await relay.StopAsync(Bob)).Status);
        Assert.Equal(200, (await relay.StopAsync(Anna)).Status);
        Assert.All(desk.Asked.Where(a => a.Method == HttpMethod.Delete), a => Assert.NotNull((string?)a.Given!["ChairEmail"]));
    }

    // THE DESKTOP'S THALIA ITSELF (the built Thalia.dll, data of its own, no windows): it writes service-link.json, answers only with that key, from this machine; a meeting running
    // outside Thalia (a listener on the world's port 7099) is a conference running: a second one is refused - from the Service as from Thalia's own Run - and nobody but its chair ends it.
    [Fact]
    public async Task TheDesktopsThaliaAnswersOnlyWithItsKeyAndRefusesASecondConference()
    {
        var root = RepositoryRoot();
        var dll = Path.Combine(root, "AllApps", "THL", "Core", "bin", "Debug", "net10.0", "Thalia.dll");
        Assert.True(File.Exists(dll), $"Thalia is not built: {dll}");
        var data = Path.Combine(Path.GetTempPath(), "mpai-n72-thalia-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(data);
        File.WriteAllText(Path.Combine(data, "profile.json"), "{\"first\":\"Test\",\"last\":\"Desk\",\"email\":\"" + Anna.Email + "\"}");
        var port = FreePort();
        TcpListener? world = null;
        if (!PortOpen(7099)) { world = new TcpListener(IPAddress.Loopback, 7099); world.Start(); }
        // Anna may create a meeting (the Manager of this Thalia): what is refused here is the second meeting, not the person
        using var thalia = Process.Start(new ProcessStartInfo("dotnet", $"\"{dll}\" --Urls http://localhost:{port} --Data \"{data}\" --NoWindows true --Mas http://127.0.0.1:9/ --Store http://127.0.0.1:9/ --Apps TEC")
        { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true, WorkingDirectory = root, Environment = { ["THL_MMM_MANAGER"] = Anna.Email } })!;
        thalia.OutputDataReceived += (_, _) => { }; thalia.ErrorDataReceived += (_, _) => { };
        thalia.BeginOutputReadLine(); thalia.BeginErrorReadLine();
        try
        {
            var linkFile = Path.Combine(data, "service-link.json");
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
            for (var i = 0; i < 150 && !(File.Exists(linkFile) && PortOpen(port)); i++) await Task.Delay(200);
            Assert.True(File.Exists(linkFile), "service-link.json not written");
            var link = JsonNode.Parse(File.ReadAllText(linkFile))!;
            Assert.Equal($"http://localhost:{port}/", (string?)link["Url"]);
            Assert.Equal(64, ((string)link["Key"]!).Length);

            // without the key, or with another: refused
            Assert.Equal(HttpStatusCode.Forbidden, (await http.GetAsync($"http://localhost:{port}/api/service/conference")).StatusCode);
            var wrong = new HttpRequestMessage(HttpMethod.Get, $"http://localhost:{port}/api/service/conference"); wrong.Headers.Add("MPAI-Thalia-Key", "00");
            Assert.Equal(HttpStatusCode.Forbidden, (await http.SendAsync(wrong)).StatusCode);

            // with it, through the Service's own desk: the meeting running on 7099 is the conference now
            var desk = new LoopbackThaliaDesk(linkFile);
            var (s, now) = await desk.AskAsync(HttpMethod.Get, null);
            Assert.Equal(200, s);
            Assert.Equal("running", (string?)now["State"]);
            Assert.True((bool?)now["Outside"]);

            // a second conference from the Service: refused, with the reason; nothing started
            var (cs, cb) = await new ConferenceRelay(desk, new OutboxMailSender(), true).CreateAsync(Anna, new JsonObject { ["Guests"] = "carla@example.org" });
            Assert.Equal(409, cs);
            Assert.Contains("already running", (string?)cb["Message"]);
            // asked directly with the key, as the Service would after a race: refused by Thalia itself
            var (ps, pb) = await desk.AskAsync(HttpMethod.Post, new JsonObject { ["ChairEmail"] = "anna@example.org", ["ChairName"] = "Anna", ["Guests"] = "carla@example.org" });
            Assert.Equal(409, ps);
            Assert.Contains("started outside Thalia", (string?)pb["Message"]);
            // and from this Thalia's own Run (N-73): said, not silent
            var own = await http.PostAsync($"http://localhost:{port}/api/run/local/TEC", new StringContent("{\"Guests\":\"carla@example.org\"}", Encoding.UTF8, "application/json"));
            Assert.Equal(HttpStatusCode.Conflict, own.StatusCode);
            Assert.Contains("already running", (string?)JsonNode.Parse(await own.Content.ReadAsStringAsync())!["error"]);
            Assert.False(File.Exists(Path.Combine(data, "conference-now.json")));
            // only its chair ends it: the Service, for another person, is refused
            Assert.Equal(403, (await desk.AskAsync(HttpMethod.Delete, new JsonObject { ["ChairEmail"] = "bob@example.org" })).Status);

            // the link file of a Thalia that is gone: said at once
            thalia.Kill(true); thalia.WaitForExit(10000);
            var (gone, gb) = await new ConferenceRelay(desk, new OutboxMailSender(), true).CreateAsync(Anna, new JsonObject());
            Assert.Equal(503, gone);
            Assert.Contains("not running on the desktop", (string?)gb["Message"]);
        }
        finally
        {
            try { if (!thalia.HasExited) thalia.Kill(true); } catch { }
            world?.Stop();
            try { Directory.Delete(data, true); } catch { }
        }
    }

    [Fact]
    public async Task ALinkFileThatNamesAnotherMachineIsNotAsked()
    {
        var file = Path.Combine(Path.GetTempPath(), "mpai-n72-link-" + Guid.NewGuid().ToString("N") + ".json");
        try
        {
            File.WriteAllText(file, "{\"Url\":\"http://192.0.2.10:5199/\",\"Key\":\"abc\"}");
            var (s, b) = await new LoopbackThaliaDesk(file).AskAsync(HttpMethod.Get, null);
            Assert.Equal(0, s);
            Assert.Contains("not of this machine", (string?)b["Message"]);
            File.Delete(file);
            Assert.Equal(0, (await new LoopbackThaliaDesk(file).AskAsync(HttpMethod.Get, null)).Status);
        }
        finally { try { File.Delete(file); } catch { } }
    }

    // N-74: WHAT IS DONE IN A PERSON'S NAME. An App's Controller session records the person of the session given (MPAI-Session); with RequireSession nothing is made for nobody;
    // without it (the default: the participants' package sends no session) a run without a session is made as before.
    [Fact]
    public async Task AnAppsRunRecordsThePersonAndIsRefusedWithoutASessionOnlyWhereRequired()
    {
        var folder = Path.Combine(Path.GetTempPath(), "mpai-n74-" + Guid.NewGuid().ToString("N"));
        try
        {
            var mail = new OutboxMailSender();
            var accounts = new ThaliaAccounts(Path.Combine(folder, "accounts.json"), mail);
            Assert.True(accounts.Register("anna@example.org", "correct horse").Ok);
            Assert.True(accounts.Confirm("anna@example.org", mail.LastCodeTo("anna@example.org")!).Ok);
            var token = accounts.Login("anna@example.org", "correct horse", "laptop").Token!;

            async Task<(HttpStatusCode Status, string? Id, MasServer Server)> Make(bool require, string? session)
            {
                var port = FreePort();
                var server = new MasServer(new NoModules(), Mpai.Aif.PortData.PortDataCodecs.Default(), $"http://127.0.0.1:{port}") { Accounts = accounts, RequireSession = require };
                _ = Task.Run(() => server.RunAsync());
                using var http = new HttpClient();
                HttpResponseMessage? r = null;
                for (var i = 0; i < 50 && r is null; i++)
                {
                    var q = new HttpRequestMessage(HttpMethod.Post, $"http://127.0.0.1:{port}/MPAI/AIFU/Controller") { Content = new StringContent("{}", Encoding.UTF8, "application/json") };
                    if (session is not null) q.Headers.Add("MPAI-Session", session);
                    try { r = await http.SendAsync(q); } catch (HttpRequestException) { await Task.Delay(100); }
                }
                Assert.NotNull(r);
                var id = r!.IsSuccessStatusCode ? (string?)JsonNode.Parse(await r.Content.ReadAsStringAsync())!["id"] : null;
                return (r.StatusCode, id, server);
            }

            var (s1, id1, srv1) = await Make(require: false, session: token);
            Assert.Equal(HttpStatusCode.Created, s1);
            Assert.Equal("anna@example.org", srv1.PersonOf(id1!));
            var (s2, id2, srv2) = await Make(require: false, session: null);              // the participants' package: as before
            Assert.Equal(HttpStatusCode.Created, s2);
            Assert.Null(srv2.PersonOf(id2!));
            var (s3, _, _) = await Make(require: true, session: null);
            Assert.Equal(HttpStatusCode.Unauthorized, s3);
            var (s4, _, _) = await Make(require: true, session: "not-a-session");
            Assert.Equal(HttpStatusCode.Unauthorized, s4);
            var (s5, id5, srv5) = await Make(require: true, session: token);
            Assert.Equal(HttpStatusCode.Created, s5);
            Assert.Equal("anna@example.org", srv5.PersonOf(id5!));
        }
        finally { try { Directory.Delete(folder, true); } catch { } }
    }

    private sealed class NoModules : IModuleRunner
    {
        public IReadOnlyList<BoundaryPort> PortsOf(string moduleName) => [];
        public string? Start(string moduleName) => "no Module here";
        public RunResult Run(string moduleName, IReadOnlyDictionary<string, string> inputs) => new();
        public void Stop(string moduleName) { }
    }

    private static bool PortOpen(int port)
    {
        try { using var c = new TcpClient(); return c.ConnectAsync(IPAddress.Loopback, port).Wait(500) && c.Connected; } catch { return false; }
    }

    private static int FreePort() { var l = new TcpListener(IPAddress.Loopback, 0); l.Start(); var p = ((IPEndPoint)l.LocalEndpoint).Port; l.Stop(); return p; }

    private static string RepositoryRoot()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
            if (Directory.Exists(Path.Combine(d.FullName, "AIMs", "AMDs")) && Directory.Exists(Path.Combine(d.FullName, "Apps"))) return d.FullName;
        throw new InvalidOperationException("not inside the MPAI software folder");
    }
}
