using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.FileProviders;

using Mpai.Abv.Client;
using Mpai.Abv.Server;

// THE AVATAR VIDEOCONFERENCE SERVER OF THE LIVE DEMO. HTTP on 5180 and HTTPS on 5181 (browsers allow the microphone only on localhost or over HTTPS: the certificate is the server's own,
// made once for this machine's names and addresses - a participant accepts the warning once). ABV/PROTOCOL.md says what the browser client and the server say to each other.

var root = FindRoot();
var here = AppContext.BaseDirectory;
var siteRoot = Directory.Exists(Path.Combine(Directory.GetCurrentDirectory(), "wwwroot")) ? Directory.GetCurrentDirectory() : Path.Combine(root, "Apps", "ABV", "AVS", "Server");
var avatarDir = Path.Combine(siteRoot, "avatars");
Directory.CreateDirectory(avatarDir); Directory.CreateDirectory(Path.Combine(siteRoot, "wwwroot"));

// The avatars to choose from: four men and a woman (Rocketbox, MIT). The other woman, Thalia, is the Secretary's and is not offered.
var labels = new Dictionary<string, string> { ["Persona2"] = "Man 1", ["Male03"] = "Man 2", ["Male05"] = "Man 3", ["Male08"] = "Man 4", ["Persona1"] = "Woman" };
var offered = labels.Keys.ToList();
var avatars = Directory.EnumerateFiles(avatarDir, "*.glb").Select(Path.GetFileNameWithoutExtension).Where(n => n is not null && offered.Contains(n!)).OrderBy(n => offered.IndexOf(n!))
    .Select(n => new AvatarInfo(n!, "/avatars/" + n + ".glb", labels[n!])).ToList();
if (avatars.Count == 0) { Console.WriteLine($"[ABV] no avatars (*.glb) in {avatarDir}"); return 1; }

var builder = WebApplication.CreateBuilder(new WebApplicationOptions { Args = args, ContentRootPath = siteRoot, WebRootPath = Path.Combine(siteRoot, "wwwroot") });
var httpPort = int.TryParse(Environment.GetEnvironmentVariable("ABV_PORT"), out var hp) ? hp : 5180;
var httpsPort = int.TryParse(Environment.GetEnvironmentVariable("ABV_HTTPS_PORT"), out var hsp) ? hsp : httpPort + 1;   // Thalia: 8444, the port the guests' Thalia looks at
var cert = Certificate(Path.Combine(siteRoot, "abv-cert.pfx"));
builder.WebHost.ConfigureKestrel(k =>
{
    // Closed by default: this PC only. Open to the network only when the run script says so (ABV_LAN=1) - the others on the LAN, or a tunnel, then reach it.
    if (Environment.GetEnvironmentVariable("ABV_LAN") == "1")
    {
        k.ListenAnyIP(httpPort);
        k.ListenAnyIP(httpsPort, o => { o.Protocols = HttpProtocols.Http1; o.UseHttps(cert); });
    }
    else
    {
        k.ListenLocalhost(httpPort);
        k.ListenLocalhost(httpsPort, o => { o.Protocols = HttpProtocols.Http1; o.UseHttps(cert); });
    }
});
builder.Logging.SetMinimumLevel(LogLevel.Warning);

var meetingCode = Environment.GetEnvironmentVariable("ABV_CODE") ?? "";       // where set (the tunnel script), nobody joins without it
// THE CONFERENCE IN THALIA (2026-11-30): Thalia gives the organiser's page a key (ABV_CHAIR_KEY) that makes its holder the chair, the organiser's name (ABV_ORGANISER) and the folder
// where the minutes are kept at the end (ABV_MINUTES_DIR).
var chairKey = Environment.GetEnvironmentVariable("ABV_CHAIR_KEY") ?? "";
var organiser = Environment.GetEnvironmentVariable("ABV_ORGANISER") ?? "";
var minutesDir = Environment.GetEnvironmentVariable("ABV_MINUTES_DIR");
// THE PARTS (2026-12-30): the AVS (Avs.cs) - the server of the conference; for each browser a client with its TX/RX terminal (Apps/ABV/Client), hosted here in Thalia-web; the
// Virtual Meeting Secretary (Apps/ABV/VMS/App), a program of its own. Client and Secretary speak to the AVS over a connection, in Portable Avatars.
var avs = new Avs(root, offered, chairKey) { MinutesFolder = minutesDir };
var subtitles = new Subtitles(root);
var linkKey = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
var avsAddress = new Uri($"ws://127.0.0.1:{httpPort}/avs?key={linkKey}");
var clients = new System.Collections.Concurrent.ConcurrentDictionary<ParticipantClient, bool>();
var languages = new[] { "it", "en", "fr", "pt", "es", "de" };
// TWO MICROPHONES IN ONE ROOM: the louder microphone is the speaker's; what reaches the quieter one, while the other is clearly louder (3 times), is not its owner's speech.
var services = new ClientServices(
    (text, from, to) => subtitles.TranslateAsync(text, from, to),
    me => clients.Keys.Any(c => c != me && Environment.TickCount64 - c.LastRelayed < 300 && c.Level > me.Level * 3));
var app = builder.Build();
System.Diagnostics.Process? secretary = null;
app.Lifetime.ApplicationStopping.Register(() =>                    // the Modules of the conference stop with the server
{
    try { if (secretary is { HasExited: false }) secretary.Kill(true); } catch { }
    foreach (var c in clients.Keys) c.Dispose();
    subtitles.Dispose(); avs.Dispose();
});
app.UseWebSockets(new WebSocketOptions { KeepAliveInterval = TimeSpan.FromSeconds(20) });
app.UseDefaultFiles();
var types = new Microsoft.AspNetCore.StaticFiles.FileExtensionContentTypeProvider(); types.Mappings[".glb"] = "model/gltf-binary"; types.Mappings[".mjs"] = "text/javascript";
app.UseStaticFiles(new StaticFileOptions { ContentTypeProvider = types, OnPrepareResponse = c => c.Context.Response.Headers.CacheControl = "no-cache" });
app.UseStaticFiles(new StaticFileOptions { FileProvider = new PhysicalFileProvider(avatarDir), RequestPath = "/avatars", ContentTypeProvider = types });
// THE UNITS OF A BROWSER (AIF\UserAgent\PhysicalLayer\Browser\mpai-units.js): one file for every page, served from where it is, never copied.
app.MapGet("/mpai-units.js", (HttpContext ctx) =>
{
    var units = Path.Combine(root, "AIF", "UserAgent", "PhysicalLayer", "Browser", "mpai-units.js");
    ctx.Response.Headers.CacheControl = "no-store";
    return File.Exists(units) ? Results.File(units, "text/javascript") : Results.NotFound();
});

// The join page's pictures: the first browser to render an avatar leaves its picture here (a PNG, as the body of the request), so that the next page opens with them at once.
Directory.CreateDirectory(Path.Combine(siteRoot, "wwwroot", "thumbs"));
app.MapPost("/api/thumb/{id}", async (string id, HttpRequest request) =>
{
    if (avatars.All(a => a.Id != id)) return Results.NotFound();
    using var body = new MemoryStream(); await request.Body.CopyToAsync(body);
    if (body.Length is 0 or > 2_000_000) return Results.BadRequest();
    await File.WriteAllBytesAsync(Path.Combine(siteRoot, "wwwroot", "thumbs", id + ".png"), body.ToArray());
    return Results.Ok();
});

app.MapGet("/api/info", () => Results.Json(new { codeRequired = meetingCode.Length > 0, open = !avs.Ended, ended = avs.Ended, title = avs.Title, organiser, participants = avs.People }));

// The minutes, once the conference has ended: for every participant to take.
app.MapGet("/api/minutes", () => avs.Ended
    ? Results.File(Encoding.UTF8.GetBytes(avs.MinutesText() + "\n"), "text/plain; charset=utf-8", $"Minutes {DateTime.Now:yyyy-MM-dd}.txt")
    : Results.NotFound());

app.MapGet("/api/avatars", () => Results.Json(avatars.Select(a => new { id = a.Id, file = a.File, label = a.Label })));

// THE INVITATION (2026-12-21, the user): the organiser, after joining, invites the participants from the Organiser panel: the people of the MPAI list (their names; the emails stay here),
// others by their emails, a message. The email says to go to Thalia and run the Avatar Conference App. It is composed through Outlook, the account of this PC: sent only if the
// organiser ticked "Send now", otherwise saved as drafts in Outlook. Only the chair (the key Thalia gave the organiser's page) may ask.
bool IsChair(string? key) => chairKey.Length > 0 && CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(key ?? ""), Encoding.UTF8.GetBytes(chairKey));
List<(string Name, string Email)> People()
{
    var list = new List<(string, string)>();
    try
    {
        var file = Path.Combine(root, "AllApps", "MMM", "Registry", "people.json");
        if (File.Exists(file) && System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(file)) is System.Text.Json.Nodes.JsonArray all)
            foreach (var o in all.OfType<System.Text.Json.Nodes.JsonObject>())
                if ((string?)o["Name"] is { Length: > 0 } n && (string?)o["Email"] is { Length: > 0 } e) list.Add((n, e));
    }
    catch (Exception) { }
    return list.OrderBy(x => x.Item1, StringComparer.CurrentCultureIgnoreCase).ToList();
}
app.MapGet("/api/people", (HttpRequest r) => !IsChair(r.Query["chair"]) ? Results.StatusCode(403) : Results.Json(new { people = People().Select(x => new { name = x.Name }) }));
app.MapPost("/api/invite", async (HttpRequest r) =>
{
    var j = await System.Text.Json.Nodes.JsonNode.ParseAsync(r.Body) as System.Text.Json.Nodes.JsonObject;
    if (j is null || !IsChair((string?)j["chair"])) return Results.StatusCode(403);
    var title = ((string?)j["title"] ?? "").Trim(); if (title.Length > 0) avs.Title = title.Length > 100 ? title[..100] : title;
    var note = ((string?)j["message"] ?? "").Trim(); if (note.Length > 2000) note = note[..2000];
    var people = People();
    var to = new List<(string Name, string Email)>();
    foreach (var n in (j["guests"] as System.Text.Json.Nodes.JsonArray ?? new()).Select(x => (string?)x ?? ""))
        if (people.FirstOrDefault(p => p.Name == n) is { Email.Length: > 0 } hit) to.Add(hit);
    foreach (var e in ((string?)j["others"] ?? "").Split(new[] { ',', ';', ' ', '\n' }, StringSplitOptions.RemoveEmptyEntries))
        if (System.Text.RegularExpressions.Regex.IsMatch(e, @"^[\w.+-]+@[\w.-]+\.\w+$")) to.Add((e, e));
    to = to.GroupBy(x => x.Email, StringComparer.OrdinalIgnoreCase).Select(g => g.First()).ToList();
    if (to.Count == 0) return Results.Json(new { ok = false, problem = "Nobody to invite: tick a person or give an email." });
    var heading = avs.Title.Length > 0 ? $"the avatar conference \"{avs.Title}\"" : "an avatar conference";
    string Body(string name) =>
        $"Dear {name},\r\n\r\n{(organiser.Length > 0 ? organiser : "The organiser")} invites you to {heading}, held now at a round table where you sit as an avatar and hear the others from where they sit; a Secretary writes the minutes.\r\n\r\n"
        + (note.Length > 0 ? note + "\r\n\r\n" : "")
        + "To take part:\r\n  1. Go to Thalia (https://thalia.mpai.community:4443) and sign in.\r\n  2. Click Apps, then Avatar, then the Avatar Conference App, and press Start.\r\n"
        + "  3. Choose your avatar and your language and press Join. Allow the microphone when the browser asks.\r\n\r\nThe conference is open only while the organiser holds it.\r\n";
    var mails = to.Select(x => (To: x.Email, Subject: (avs.Title.Length > 0 ? avs.Title + " - " : "") + "Invitation to an avatar conference", Body: Body(x.Name == x.Email ? "colleague" : x.Name.Split(' ')[0]))).ToArray();
    // THROUGH THE MAILBOX OF THE SERVICE (mail.json of the Windows user who runs it, as MPAI as a Service sends its codes); the replies come to the organiser.
    // A PC with no such mailbox (Thalia of a desktop): the emails are saved as drafts in Outlook, never sent without the organiser reading them.
    var mailFile = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MPAI", "MAS", "mail.json");
    var replyTo = Environment.GetEnvironmentVariable("ABV_ORGANISER_EMAIL");
    var sent = false;
    try
    {
        var mailbox = Mpai.Mas.Server.SmtpMailSender.Load(mailFile);
        if (mailbox is not null)
        {
            await Task.Run(() => { foreach (var m in mails) mailbox.Send(m.To, m.Subject, m.Body, replyTo); });
            sent = true;
        }
        else
        {
            var tmp = Path.Combine(Path.GetTempPath(), "abv-invite-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tmp);
            try
            {
                File.WriteAllText(Path.Combine(tmp, "mails.json"), System.Text.Json.JsonSerializer.Serialize(mails.Select(m => new { to = m.To, subject = m.Subject, body = m.Body })), new UTF8Encoding(true));
                File.WriteAllText(Path.Combine(tmp, "send.ps1"), "param([string]$Dir)\r\n$ErrorActionPreference='Stop'\r\n$m=Get-Content (Join-Path $Dir 'mails.json') -Raw -Encoding UTF8 | ConvertFrom-Json\r\n$ol=New-Object -ComObject Outlook.Application\r\nforeach($x in @($m)){ $i=$ol.CreateItem(0); $i.To=$x.to; $i.Subject=$x.subject; $i.Body=$x.body; $i.Save() }\r\n", new UTF8Encoding(true));
                using var ps = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("powershell", $"-NoProfile -ExecutionPolicy Bypass -File \"{Path.Combine(tmp, "send.ps1")}\" -Dir \"{tmp}\"") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true })!;
                var err = await ps.StandardError.ReadToEndAsync(); await ps.WaitForExitAsync();
                if (ps.ExitCode != 0) return Results.Json(new { ok = false, problem = "This machine has no mailbox for the invitations (mail.json) and Outlook could not make the drafts: " + err.Trim().Split('\n')[0] });
            }
            finally { try { Directory.Delete(tmp, true); } catch { } }
        }
    }
    catch (Exception e) { return Results.Json(new { ok = false, problem = "The invitations were not sent: " + e.GetBaseException().Message }); }
    Console.WriteLine($"[ABV] {to.Count} invitation(s) {(sent ? "sent" : "saved as drafts")}");
    return Results.Json(new { ok = true, sent, invited = to.Select(x => x.Name).ToArray() });
});

// THE AVS'S OWN DOOR: clients and the Secretary, with the key of this run.
app.Map("/avs", async context =>
{
    if (!context.WebSockets.IsWebSocketRequest || context.Request.Query["key"] != linkKey) { context.Response.StatusCode = 403; return; }
    using var ws = await context.WebSockets.AcceptWebSocketAsync();
    var link = new Link(ws);
    await avs.Serve(link);
    await link.Close("left");
});

// THE BROWSER'S DOOR: it talks to its client, which is here on the server.
app.Map("/ws", async context =>
{
    if (!context.WebSockets.IsWebSocketRequest) { context.Response.StatusCode = 400; return; }
    using var ws = await context.WebSockets.AcceptWebSocketAsync();
    var page = new Link(ws);
    ParticipantClient? client = null;
    try
    {
        await page.Receive(async json =>
        {
            switch ((string?)json["t"])
            {
                case "join" when client is null && meetingCode.Length > 0 && !CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(((string?)json["code"] ?? "").Trim().ToUpperInvariant()), Encoding.UTF8.GetBytes(meetingCode.ToUpperInvariant())):
                    Console.WriteLine("[ABV] a join was refused: wrong meeting code");
                    page.Send(new JsonObject { ["t"] = "error", ["text"] = "wrong meeting code" });
                    break;
                case "join" when client is null:
                    try
                    {
                        var lang = (string?)json["lang"] ?? "auto";
                        client = await ParticipantClient.Join(root, avsAddress, page, services, (string?)json["name"] ?? "", (string?)json["organisation"] ?? "", (string?)json["avatar"] ?? "",
                                                              languages.Contains(lang) ? lang : "auto", (string?)json["chair"]);
                        if (client is not null) { clients[client] = true; if (client.Language != "auto" && clients.Keys.Any(c => c.Language != "auto" && c.Language != client.Language)) _ = subtitles.Start(); }
                    }
                    catch (Exception e) { Console.WriteLine("[ABV] join: " + e.Message); page.Send(new JsonObject { ["t"] = "error", ["text"] = "Your terminal did not start: " + e.GetBaseException().Message }); }
                    break;
                case "audio-qualifier" when client is not null:
                    var refusal = AudioQualifierGate.Check(json["Qualifier"]);
                    client.AudioAccepted = refusal is null;
                    if (refusal is not null) page.Send(new JsonObject { ["t"] = "error", ["text"] = refusal });
                    break;
                case "chat" when client is not null: client.Chat((string?)json["text"] ?? ""); break;
                case "secretary" or "remove" or "end" when client is not null: client.Control(json); break;
            }
        }, bytes =>
        {
            if (client is { AudioAccepted: true } && bytes.Length > 1 && bytes[0] == 1) client.Audio(bytes[1..]);
            else if (client is not null && bytes.Length > 1 && bytes[0] == 3) client.Picture(bytes[1..]);      // a camera picture (JPEG)
            return Task.CompletedTask;
        });
    }
    finally
    {
        if (client is not null) { clients.TryRemove(client, out _); client.Dispose(); }
        await page.Close("left");
    }
});

// The Secretary, once this server listens.
app.Lifetime.ApplicationStarted.Register(() =>
{
    var dll = Path.Combine(AppContext.BaseDirectory, "Mpai.Abv.Vms.dll");
    if (!File.Exists(dll)) { Console.WriteLine("[ABV] the Secretary is not installed: the minutes are the words as recognised."); return; }
    var start = new System.Diagnostics.ProcessStartInfo("dotnet") { UseShellExecute = false, CreateNoWindow = true };
    start.ArgumentList.Add(dll);
    start.Environment["ABV_AVS"] = avsAddress.ToString();
    try { secretary = System.Diagnostics.Process.Start(start); } catch (Exception e) { Console.WriteLine("[ABV] the Secretary did not start: " + e.Message); }
});

Console.WriteLine($"[ABV] Avatars: {string.Join(", ", avatars.Select(a => a.Id))}");
Console.WriteLine($"[ABV] Open  http://localhost:{httpPort}/   (this PC only)");
if (Environment.GetEnvironmentVariable("ABV_LAN") == "1")
{
    Console.WriteLine("[ABV] OPEN TO THE NETWORK (ABV_LAN=1): the others open one of");
    foreach (var ip in Addresses()) Console.WriteLine($"[ABV]   https://{ip}:{httpsPort}/   (accept the certificate warning once)");
}
await app.RunAsync();
return 0;

static string FindRoot()
{
    var d = new DirectoryInfo(AppContext.BaseDirectory);
    while (d is not null && !Directory.Exists(Path.Combine(d.FullName, "AIMs", "AMDs"))) d = d.Parent;
    return d?.FullName ?? throw new InvalidOperationException("the repository (AIMs/AMDs) was not found above " + AppContext.BaseDirectory);
}

static IEnumerable<string> Addresses() =>
    NetworkInterface.GetAllNetworkInterfaces().Where(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback)
        .SelectMany(n => n.GetIPProperties().UnicastAddresses).Where(a => a.Address.AddressFamily == AddressFamily.InterNetwork).Select(a => a.Address.ToString()).Distinct();

// The server's own certificate, for localhost, the machine's name and every address it has now; kept in a file so that the browsers' acceptance holds from one run to the next.
static X509Certificate2 Certificate(string path)
{
    var names = new HashSet<string>(Addresses()) { "localhost", Environment.MachineName };
    if (File.Exists(path))
    {
        try
        {
            var existing = X509CertificateLoader.LoadPkcs12FromFile(path, "abv", X509KeyStorageFlags.Exportable);
            var san = existing.Extensions.OfType<X509SubjectAlternativeNameExtension>().FirstOrDefault();
            var covered = san is not null && names.All(n => san.EnumerateDnsNames().Contains(n, StringComparer.OrdinalIgnoreCase) || san.EnumerateIPAddresses().Any(ip => ip.ToString() == n));
            if (covered && existing.NotAfter > DateTime.UtcNow.AddDays(7)) return existing;
        }
        catch (CryptographicException) { }
    }
    using var rsa = RSA.Create(2048);
    var request = new CertificateRequest("CN=ABV demo server", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
    var alt = new SubjectAlternativeNameBuilder();
    foreach (var n in names) { if (IPAddress.TryParse(n, out var ip)) alt.AddIpAddress(ip); else alt.AddDnsName(n); }
    alt.AddIpAddress(IPAddress.Loopback);
    request.CertificateExtensions.Add(alt.Build());
    request.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension([new Oid("1.3.6.1.5.5.7.3.1")], false));
    var made = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(90));
    File.WriteAllBytes(path, made.Export(X509ContentType.Pfx, "abv"));
    return X509CertificateLoader.LoadPkcs12FromFile(path, "abv", X509KeyStorageFlags.Exportable);
}

record AvatarInfo(string Id, string File, string Label);
