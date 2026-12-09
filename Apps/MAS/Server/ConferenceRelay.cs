using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;

namespace Mpai.Mas.Server;

// THE MMM CONFERENCE ASKED FROM THE DISTRIBUTED THALIA (N-72, night 2026-12-04). The Remote Thalia of a signed-in person asks MPAI as a Service to create an MMM Conference;
// the Service hands the request to the Thalia of the desktop it runs on, which creates it as its own MMM Conference does. That Thalia is not opened to the network: the
// Service passes the request over this machine's loopback, with the key that Thalia wrote for it at its start (service-link.json in Thalia's folder of the User).
//   - Only a signed-in person (MPAI-Session): the chair is the email of the session, never an email given in the request.
//   - One conference at a time: a second request while one runs is answered by who convened it and until when; nothing is built a second time.
//   - Thalia of the desktop not running: said at once; nothing is kept to be done later.
//   - The invitations: Thalia gives the emails it composed (to, subject, text); the Service sends them through its mailbox (mail.json), with Reply-To the chair.
//     Without a mailbox they are written to the Service's outbox and the chair is told they were NOT sent.
public interface IConferenceDesk
{
    // Status 0: the desktop's Thalia does not answer.
    Task<(int Status, JsonObject Body)> AskAsync(HttpMethod method, JsonObject? given);
}

// The desktop's Thalia over loopback: service-link.json {"Url": "http://localhost:5199/", "Key": "..."} names where it answers and the key it accepts (header MPAI-Thalia-Key).
// The file is read at each request: Thalia writes a new key at each start.
public sealed class LoopbackThaliaDesk(string linkFile) : IConferenceDesk
{
    public static string DefaultLinkFile =>
        Environment.GetEnvironmentVariable("MPAI_THALIA_LINK") is { Length: > 0 } f ? f
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Thalia", "service-link.json");

    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(15) };

    public async Task<(int Status, JsonObject Body)> AskAsync(HttpMethod method, JsonObject? given)
    {
        JsonObject? link = null;
        try { if (File.Exists(linkFile)) link = JsonNode.Parse(File.ReadAllText(linkFile)) as JsonObject; } catch { }
        if (link is null || (string?)link["Url"] is not { } url || (string?)link["Key"] is not { Length: > 0 } key)
            return (0, new JsonObject { ["Message"] = "Thalia is not running on the desktop of MPAI as a Service (it has not said where it answers)." });
        if (!Uri.TryCreate(url, UriKind.Absolute, out var at) || !at.IsLoopback)
            return (0, new JsonObject { ["Message"] = "The desktop's Thalia names an address that is not of this machine: not asked." });
        using var request = new HttpRequestMessage(method, new Uri(at, "api/service/conference"));
        request.Headers.Add("MPAI-Thalia-Key", key);
        if (given is not null) request.Content = new StringContent(given.ToJsonString(), Encoding.UTF8, "application/json");
        try
        {
            using var answer = await Http.SendAsync(request);
            JsonObject? body = null;
            try { body = JsonNode.Parse(await answer.Content.ReadAsStringAsync()) as JsonObject; } catch { }
            return ((int)answer.StatusCode, body ?? new JsonObject { ["Message"] = "The desktop's Thalia did not answer as expected." });
        }
        catch (Exception) { return (0, new JsonObject { ["Message"] = "Thalia is not running on the desktop of MPAI as a Service: the conference cannot be created now. Nothing is kept for later." }); }
    }
}

public sealed class ConferenceRelay(IConferenceDesk desk, IMailSender mail, bool mailboxSends)
{
    // How often the Service looks whether the desktop's Thalia has composed the invitations, and for how long (the MMM world takes minutes to come up).
    public TimeSpan Every { get; init; } = TimeSpan.FromSeconds(3);
    public TimeSpan AtMost { get; init; } = TimeSpan.FromMinutes(15);

    private readonly SemaphoreSlim one = new(1, 1);
    private Asked? asked;                                     // the last conference this Service asked for

    private sealed class Asked
    {
        public required string ChairEmail { get; init; }
        public string[] Mailed = [];
        public string? MailProblem;
        public bool MailsDone;
        public required CancellationTokenSource Watch { get; init; }
        public Task? Watching;
    }

    // Waits until the invitations of the last request are dealt with (tests).
    public Task? Watching => asked?.Watching;

    public async Task<(int Status, JsonObject Body)> CreateAsync(ThaliaAccounts.Session session, JsonObject given)
    {
        await one.WaitAsync();
        try
        {
            // ONE AT A TIME: asked of the desktop's Thalia, which holds the conference
            var (s0, now) = await desk.AskAsync(HttpMethod.Get, null);
            if (s0 == 0) return (503, Said(now));
            if ((string?)now["State"] is "starting" or "running") return (409, Said(Busy(now)));

            string Text(string name, int max) => new(((string?)given[name] ?? "").Trim().Take(max).ToArray());
            var request = new JsonObject
            {
                ["ChairEmail"] = session.Email,                                  // the session's, never the request's
                ["ChairName"] = new string(Text("Name", 80).Where(c => char.IsLetter(c) || c is ' ' or '-' or '\'' or '.').ToArray()).Trim(),
                ["Guests"] = Text("Guests", 2000),
                ["Title"] = Text("Title", 100),
                ["Hours"] = Text("Hours", 5),
                ["Mode"] = Text("Mode", 10),
                ["Via"] = Text("Via", 12),
                ["Mail"] = (string?)given["Mail"] == "none" ? "none" : "send"
            };
            var (status, body) = await desk.AskAsync(HttpMethod.Post, request);
            if (status == 0) return (503, Said(body));
            if (status != 200) return (status, Said(body));
            asked?.Watch.Cancel();
            var a = new Asked { ChairEmail = session.Email, Watch = new CancellationTokenSource() };
            asked = a;
            a.Watching = Task.Run(() => InviteWhenReadyAsync(a, (string?)request["Mail"] == "send"));
            var message = (string?)body["Message"] ?? "OK: the conference is being created on the desktop.";
            return (200, new JsonObject { ["Ok"] = true, ["Message"] = message, ["Chair"] = session.Email });
        }
        finally { one.Release(); }
    }

    public async Task<(int Status, JsonObject Body)> StatusAsync(ThaliaAccounts.Session session)
    {
        var (status, now) = await desk.AskAsync(HttpMethod.Get, null);
        if (status == 0) return (503, Said(now));
        var answer = new JsonObject
        {
            ["Ok"] = true,
            ["State"] = (string?)now["State"] ?? "none",
            ["Phase"] = (string?)now["Phase"],
            ["ChairName"] = (string?)now["ChairName"],
            ["ChairEmail"] = (string?)now["ChairEmail"],
            ["Until"] = (string?)now["Until"],
            ["Address"] = (string?)now["Address"],
            ["Invited"] = now["Invited"]?.DeepClone(),
            ["Yours"] = string.Equals((string?)now["ChairEmail"], session.Email, StringComparison.OrdinalIgnoreCase)
        };
        // what the Service did with the invitations, said to the chair only
        if (asked is { } a && string.Equals(a.ChairEmail, session.Email, StringComparison.OrdinalIgnoreCase) && (bool)answer["Yours"]!)
        {
            answer["Mailed"] = new JsonArray(a.Mailed.Select(m => (JsonNode)m).ToArray());
            answer["MailProblem"] = a.MailProblem;
            answer["MailsDone"] = a.MailsDone;
        }
        return (200, answer);
    }

    public async Task<(int Status, JsonObject Body)> StopAsync(ThaliaAccounts.Session session)
    {
        var (status, body) = await desk.AskAsync(HttpMethod.Delete, new JsonObject { ["ChairEmail"] = session.Email });
        return (status == 0 ? 503 : status, Said(body));
    }

    // THE INVITATIONS: when Thalia has composed them (the world is up and its address known), each is sent once.
    private async Task InviteWhenReadyAsync(Asked a, bool send)
    {
        var until = DateTimeOffset.UtcNow + AtMost;
        try
        {
            while (DateTimeOffset.UtcNow < until && !a.Watch.IsCancellationRequested)
            {
                await Task.Delay(Every, a.Watch.Token);
                var (status, now) = await desk.AskAsync(HttpMethod.Get, null);
                if (status == 0) continue;
                var state = (string?)now["State"];
                if (state is "failed" or "none" or "ended") { a.MailProblem = "The conference was not created: " + ((string?)now["Phase"] ?? state); return; }
                if (state != "running" || now["Mails"] is not JsonArray mails) continue;
                if (!send) { a.MailProblem = "No invitation was sent: you asked so."; return; }
                var sent = new System.Collections.Generic.List<string>();
                foreach (var m in mails.OfType<JsonObject>())
                {
                    if ((string?)m["To"] is not { Length: > 0 } to) continue;
                    try { mail.Send(to, (string?)m["Subject"] ?? "MMM meeting", (string?)m["Body"] ?? "", a.ChairEmail); sent.Add(to); }
                    catch (Exception e) { a.MailProblem = $"The invitation to {to} could not be sent: {e.GetBaseException().Message}"; }
                }
                a.Mailed = [.. sent];
                if (!mailboxSends && sent.Count > 0)
                    a.MailProblem = "MPAI as a Service has no mailbox (Set-Mail.ps1): the invitations were written to its outbox, NOT sent. Send the address to the guests yourself.";
                return;
            }
            if (!a.Watch.IsCancellationRequested) a.MailProblem ??= "The conference did not come up in time: no invitation was sent.";
        }
        catch (OperationCanceledException) { }
        finally { a.MailsDone = true; }
    }

    private static string Busy(JsonObject now)
    {
        var who = (string?)now["ChairName"] is { Length: > 0 } n ? n : (string?)now["ChairEmail"] ?? "somebody";
        var until = (string?)now["Until"] is { Length: > 0 } u ? $" until {u}" : "";
        return $"A conference is already running on the desktop, convened by {who}{until}. Only one conference at a time: it was not created.";
    }

    private static JsonObject Said(JsonObject body) => new() { ["Ok"] = false, ["Message"] = (string?)body["Message"] ?? (string?)body["error"] ?? "Not done." };
    private static JsonObject Said(string message) => new() { ["Ok"] = false, ["Message"] = message };
}
