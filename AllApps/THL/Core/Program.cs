using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.Json.Nodes;

using Mpai.Mas.Server;

// THALIA - first version of the Full Profile of MPAI-THL V1.0 WD0.1.
//
//   dotnet Thalia.dll [--Urls http://localhost:5199] [--Mas https://localhost:5105/] [--Apps MTS,MCA,AMQ,NPR]
//
// The Launcher (http://localhost:5199/) shows one catalogue: the local Apps of this machine and the Apps of the MPAI as a Service instance, each with
// what its Module needs. Run starts an App, local or MAS-based, with the same control:
//   local      an instance of the local Controller for this App (AllApps\THL\Controller, its own process: GEN-1), then the App's client pointed at it;
//   MAS-based  the App's client pointed at the MPAI as a Service instance (started here if it is on this machine and not running).
// The App's client is the browser User Agent of the MAS App (AIF\UserAgent\Clients\Browser): it reads the App's Workflow from the Controller it is
// given and runs it with the browser's devices, so a local App and a MAS-based App behave the same (GEN-3). Stop ends the App's client and, for a
// local App, its Controller instance.

// THE PROFILE (MPAI-THL V1.0 WD0.1, Profiles): Full - local and MAS-based Apps, a Controller on this machine (the default);
// Remote - MAS-based Apps only, no Controller here: the User's laptop or phone using the MPAI as a Service of the User's own machine, over Tailscale.
//   dotnet Thalia.dll --Profile Remote        (reads remote.json - {"Service": "https://...", "Token": "..."} - from the folder of the package)
var remote = args.Zip(args.Skip(1)).Any(p => p.First.Equals("--Profile", StringComparison.OrdinalIgnoreCase) && p.Second.Equals("Remote", StringComparison.OrdinalIgnoreCase));
var root = remote ? RemotePackageRoot(AppContext.BaseDirectory) : RepositoryRoot(AppContext.BaseDirectory);
string? masToken = null;
string? remoteService = null;
string? abvAddress = null;          // remote.json Abv (2026-11-30)
string? mmmJoin = null;            // the stable join page of the MMM meeting (remote.json MmmJoin): the MMM User's address by default (2026-11-26)
if (remote)
{
    var rj = Path.Combine(root, "remote.json");
    if (!File.Exists(rj)) throw new InvalidOperationException($"{rj} is missing: it names the Service of the User's machine and the User's token.");
    var j = JsonNode.Parse(File.ReadAllText(rj))!.AsObject();
    remoteService = (string?)j["Service"] ?? throw new InvalidOperationException("remote.json has no Service");
    masToken = (string?)j["Token"];
    mmmJoin = (string?)j["Mmm"] ?? (string?)j["MmmJoin"];
    abvAddress = (string?)j["Abv"];                                // the organiser's Avatar Videoconference Server on the Tailscale network (else derived from Mmm)         // the MMM world on the Tailscale network (Mmm), or a join page (MmmJoin)
}
// The Launcher's page is in AllApps\THL\Core\wwwroot (Full) or beside the program (Remote), wherever the program is started from.
var builder = WebApplication.CreateBuilder(new WebApplicationOptions { Args = args, ContentRootPath = remote ? AppContext.BaseDirectory : Path.Combine(root, "AllApps", "THL", "Core") });
builder.WebHost.UseUrls(builder.Configuration["Urls"] ?? "http://localhost:5199");
var app = builder.Build();

var appsRoot = Path.Combine(root, "Apps");
var amds     = Path.Combine(root, "AIMs", "AMDs");
var thaliaData   = builder.Configuration["Data"] ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Thalia");     // --Data: another folder of the User's data (tests)
var prefsFile = builder.Configuration["Prefs"] ?? Path.Combine(thaliaData, "preferences.json");
var outcomeFile = Path.Combine(thaliaData, "conference-now.json");          // the MMM Conference now (Run-Meeting.ps1 -Outcome, N-72/N-73)
JsonObject ReadPrefsEarly() { try { return File.Exists(prefsFile) ? (JsonNode.Parse(File.ReadAllText(prefsFile)) as JsonObject ?? new JsonObject()) : new JsonObject(); } catch { return new JsonObject(); } }
// ANOTHER MACHINE AS THIS THALIA'S SERVICE (2026-12-03): the Thalia built from the code, on a laptop say, uses the MPAI as a Service of the person's desktop where
// direct-service.json - the remote.json that desktop writes: Service, Token, Mmm - is in Thalia's folder of this User. The token is the Service's; without the file, as before.
if (!remote && Path.Combine(thaliaData, "direct-service.json") is var directFile && File.Exists(directFile))
{
    var d = JsonNode.Parse(File.ReadAllText(directFile))!.AsObject();
    remoteService = (string?)d["Service"] ?? throw new InvalidOperationException($"{directFile} has no Service");
    masToken = (string?)d["Token"];
    mmmJoin = (string?)d["Mmm"];
}
var masUrl   = new Uri(remoteService ?? builder.Configuration["Mas"] ?? (!remote ? (string?)ReadPrefsEarly()["masUrl"] : null) ?? "https://localhost:5105/");
var appIds   = (builder.Configuration["Apps"] ?? "MTS,MCA,AMQ,NPR,TEC,LIFE").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
var logs     = Path.Combine(Path.GetTempPath(), "Thalia");
Directory.CreateDirectory(logs);

// THE APPS THE USER OBTAINED (APP-4): each in its own folder under Thalia's data of this User, apart from the Apps that come with the software (appsRoot); installed.json says where each came from.
var userApps     = Path.Combine(thaliaData, "Apps");
var installedFile = Path.Combine(thaliaData, "installed.json");
Directory.CreateDirectory(userApps);
var storeUrl = new Uri(builder.Configuration["Store"] ?? (string?)ReadPrefsEarly()["storeUrl"] ?? "http://127.0.0.1:5020/");
var installed = new InstalledApps(installedFile);
string[] AllIds() => appIds.Concat(installed.Ids()).Distinct().ToArray();

var fromStore = new Dictionary<string, JsonObject>();                       // L3s asked of the Store, kept for the session
var controllerAims = Path.Combine(thaliaData, "Controller", "AIMs");       // what the Controller of this machine obtained from the Store: its folder of its own
var controllerDll = Path.Combine(root, "AllApps", "THL", "Controller", "bin", "Debug", "net10.0", "ThaliaController.dll");
var hostProject   = remote ? Path.Combine(root, "Host") : Path.Combine(root, "AIF", "UserAgent", "Clients", "Browser", "Host");
var hostDll       = remote ? Path.Combine(hostProject, "RcaWeb.Host.dll") : Path.Combine(hostProject, "bin", "Debug", "net10.0", "RcaWeb.Host.dll");
var hostExe       = Path.Combine(hostProject, RuntimeInformation.IsOSPlatform(OSPlatform.Windows) ? "RcaWeb.Host.exe" : "RcaWeb.Host");
var masProject    = Path.Combine(root, "Apps", "MAS", "Service", "src", "MasService.csproj");
var masConfig     = Path.Combine(root, "Apps", "MAS", "Service", "mas-server-AI.json");
var ollamaExe     = Path.Combine(root, "Support", "Ollama", "bin", RuntimeInformation.IsOSPlatform(OSPlatform.Windows) ? "ollama.exe" : "ollama");

// A Service on this machine's loopback has a development certificate, accepted; any other Service must present a certificate that is valid for its name.
var masHandler = new HttpClientHandler { ServerCertificateCustomValidationCallback = (message, _, _, errors) => errors == System.Net.Security.SslPolicyErrors.None || (message.RequestUri?.IsLoopback ?? false) };
var masHttp = new HttpClient(masHandler) { Timeout = TimeSpan.FromSeconds(10) };
if (!string.IsNullOrEmpty(masToken)) masHttp.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", masToken);
// THE DISTRIBUTED THALIA IS USED BY A REGISTERED PERSON (ServiceAccount.cs): email and password, given to the Service over https only.
var account = remote ? new ServiceAccount(masHttp, () => masUrl, thaliaData) : null;
var running = new ConcurrentDictionary<string, Run>();
var shownReset = 0;
var gpu = Gpu.Probe();

// THE SERVICE OF THIS MACHINE, STARTED WHEN THE USER LOOKS THERE (2026-12-04): with no App listed there was no Run to press, so an instance that was off stayed off. The page asks
// when the User chooses MPAI as a Service and the instance - on this machine - does not answer; one start at a time; the instance is left running, as when an App starts it.
Task? masStart = null;
string? masStartFailed = null;
var masStartLock = new object();

// ---- the catalogue (APP-2): local Apps and MAS-based Apps, each with the needs of its Module ----------------------------------------------------
app.MapGet("/api/catalogue", async () =>
{
    var local = remote ? AppCatalogue.Scan(null) : AppCatalogue.Scan(appsRoot, appIds);
    var obtained = remote ? AppCatalogue.Scan(null) : AppCatalogue.Scan(userApps, installed.Ids());
    var items = new JsonArray();
    foreach (var e in local.Apps.OrderBy(a => Array.IndexOf(appIds, a.Id)))
    {
        var item = Item(e.Id, e.Name, e.Description, "local", e.Module, $"/api/icon/local/{e.Id}", e);
        item["version"] = VersionOf(e); item["obtained"] = false;
        items.Add(item);
    }
    foreach (var e in obtained.Apps.Where(o => !local.Apps.Any(l => l.Id == o.Id)))          // what the User obtained, after what comes with the software
    {
        var item = Item(e.Id, e.Name, e.Description, "local", e.Module, $"/api/icon/local/{e.Id}", e);
        item["version"] = VersionOf(e); item["obtained"] = true; item["from"] = installed.Get(e.Id)?.From;
        items.Add(item);
    }

    string? masProblem = null;
    try
    {
        var list = JsonNode.Parse(await masHttp.GetStringAsync(new Uri(masUrl, "MPAI/AIFU/Apps")))!.AsArray();
        // EVERY App the instance offers (the User looks for an App there too), those of this Thalia's list first, in its order, then the others by name. The Module is known where the App is also in the software.
        var offered = list.OfType<JsonObject>().Where(a => (string?)a["id"] is not null).ToList();
        var known = remote ? local : AppCatalogue.Scan(appsRoot, offered.Select(a => (string)a["id"]!).ToArray());
        int Rank(string id) { var i = Array.IndexOf(AllIds(), id); return i < 0 ? int.MaxValue : i; }
        foreach (var a in offered.OrderBy(a => Rank((string)a["id"]!)).ThenBy(a => (string?)a["name"] ?? "", StringComparer.CurrentCultureIgnoreCase))
        {
            var id = (string)a["id"]!;
            // THE MMM CONFERENCE (N-72): the Service offers it to the distributed Thalia, and has the Thalia of its desktop create it; the desktop's own Thalia creates it itself
            if (!remote && id == "TEC") continue;
            var software = known.Apps.FirstOrDefault(l => l.Id == id);
            items.Add(Item(id, (string?)a["name"] ?? id, (string?)a["description"] ?? "", "mas", software?.Module, $"/api/icon/mas/{id}", software));
        }
    }
    catch (Exception ex) { masProblem = remote
        ? $"MPAI as a Service ({masUrl.Host}) does not answer now: its Apps appear here while it is on (during the MPAI meetings). Your MMM User is on Home."
        : masUrl.IsLoopback
            ? (masStart is { IsCompleted: false } ? "MPAI as a Service is starting on this machine: its Apps appear here when it is ready (a few minutes; the first time, longer)."
               : masStartFailed is not null ? $"MPAI as a Service did not start on this machine: {masStartFailed}"
               : "MPAI as a Service is not running on this machine: choose MPAI as a Service to start it.")
            : $"The MPAI as a Service instance at {masUrl} does not answer ({ex.GetBaseException().Message.Split('\n')[0]}). Its Apps appear when it runs."; }

    return Results.Json(new JsonObject
    {
        ["machine"] = new JsonObject { ["os"] = RuntimeInformation.OSDescription, ["arch"] = RuntimeInformation.OSArchitecture.ToString(), ["gpu"] = gpu.Text },
        ["profile"] = remote ? "remote" : "full",
        ["account"] = account?.Json(),
        ["mas"] = masUrl.ToString(),
        ["masProblem"] = masProblem,
        ["masStartable"] = !remote && masUrl.IsLoopback && masProblem is not null && masStart is not { IsCompleted: false },
        ["masStarting"] = masProblem is not null && masStart is { IsCompleted: false },
        ["apps"] = items,
        ["running"] = new JsonArray(running.Values.Select(r => (JsonNode)RunJson(r)).ToArray())
    });
});

app.MapPost("/api/mas/start", (HttpRequest req) =>
{
    if (req.Headers.Origin.ToString() is { Length: > 0 } origin && !string.Equals(origin, $"{req.Scheme}://{req.Host}", StringComparison.OrdinalIgnoreCase)) return Results.StatusCode(403);
    if (remote || !masUrl.IsLoopback) return Results.BadRequest(new { error = "this Thalia does not start that Service" });
    lock (masStartLock)
    {
        if (masStart is { IsCompleted: false }) return Results.Ok();
        masStartFailed = null;
        var run = new Run("mas:service", "", "mas");
        masStart = Task.Run(async () =>
        {
            try { await EnsureMasAsync(run); }
            catch (Exception e) { masStartFailed = e.Message; Console.WriteLine("  MPAI as a Service: " + e.Message); }
        });
    }
    return Results.Ok();
});

app.MapGet("/api/icon/{where}/{id}", async (string where, string id) =>
{
    if (where == "local")
    {
        var e = AppCatalogue.Scan(appsRoot, new[] { id }).Apps.FirstOrDefault() ?? AppCatalogue.Scan(userApps, new[] { id }).Apps.FirstOrDefault();
        var f = e?.IconFile is { } name ? (Path.IsPathRooted(name) ? name : Path.Combine(e.Folder, name)) : null;
        if (f is not null && File.Exists(f)) return Results.File(f, f.EndsWith(".svg", StringComparison.OrdinalIgnoreCase) ? "image/svg+xml" : "image/png");
        return Results.NotFound();
    }
    try
    {
        var r = await masHttp.GetAsync(new Uri(masUrl, $"MPAI/AIFU/Apps/{Uri.EscapeDataString(id)}/Icon"));
        return r.IsSuccessStatusCode ? Results.File(await r.Content.ReadAsByteArrayAsync(), r.Content.Headers.ContentType?.ToString() ?? "image/svg+xml") : Results.NotFound();
    }
    catch { return Results.NotFound(); }
});

// WHAT AN APP DOES AND HOW TO USE IT (2026-11-30): shown beside the Apps of a Type when the mouse rests on one. Its app.json says it: "WhatItDoes" (two or
// three sentences) and "Manual" (the lines of "How to use it"). An App whose app.json does not say it yet gives its Description.
app.MapGet("/api/appinfo/{id}", (string id) =>
{
    var e = remote ? null : AppCatalogue.Scan(appsRoot, new[] { id }).Apps.FirstOrDefault() ?? AppCatalogue.Scan(userApps, new[] { id }).Apps.FirstOrDefault();
    if (e is null) return Results.Json(new JsonObject { ["id"] = id });
    JsonNode? d = null; try { d = JsonNode.Parse(e.Descriptor); } catch { }
    return Results.Json(new JsonObject
    {
        ["id"] = id, ["name"] = e.Name,
        ["whatItDoes"] = (string?)d?["WhatItDoes"] ?? e.Description,
        ["manual"] = d?["Manual"]?.DeepClone(),
        ["warning"] = (string?)d?["Warning"]
    });
});

// THE CONFERENCE (ABV, 2026-11-30): where the open Avatar-Based Videoconference is, for the Avatar Videoconference App (VCA) and Join the conference on Home. The organiser's own AVS
// if it runs here; otherwise the organiser's machine on the Tailscale network, port 8444 - remote.json "Abv", or the machine of the MMM ("Mmm"). The page opens with the
// person's name as registered with Thalia.
app.MapGet("/api/conference", async () =>
{
    var person = PersonName();
    if (person.Length == 0) return Results.Json(new { open = false, problem = "Register with Thalia first: the conference takes your name from your registration." });
    string? bases = null;
    if (running.TryGetValue("local:AVS", out var mine) && mine.Alive && mine.Url is { } u) bases = new Uri(u).GetLeftPart(UriPartial.Authority) + "/";
    bases ??= abvAddress;
    if (bases is null && mmmJoin is not null && Uri.TryCreate(mmmJoin, UriKind.Absolute, out var mm)) bases = $"https://{mm.Host}:8444/";
    if (bases is null) return Results.Json(new { open = false, problem = "Thalia does not know where the conference is: no conference is held on this PC." });
    try
    {
        var info = JsonNode.Parse(await masHttp.GetStringAsync(new Uri(new Uri(bases), "api/info")))!;
        if ((bool?)info["ended"] == true) return Results.Json(new { open = false, problem = "The conference has ended." });
        var url = new Uri(new Uri(bases), "?name=" + Uri.EscapeDataString(person)).ToString();
        return Results.Json(new { open = true, url, title = (string?)info["title"], organiser = (string?)info["organiser"] });
    }
    catch { return Results.Json(new { open = false, problem = "No conference is open now." }); }
});

// ---- the App life cycle (APP-6): run and stop, local and MAS-based alike ------------------------------------------------------------------------
app.MapPost("/api/run/{where}/{id}", async (string where, string id, HttpRequest req) =>
{
    // An App of the MPAI as a Service instance is run from here whether or not it is also in this Thalia's own list: the catalogue shows every App the instance offers.
    if (where != "mas" && !AllIds().Contains(id)) return Results.BadRequest(new { error = $"{id} is not in the catalogue" });
    if (remote && where != "mas") return Results.BadRequest(new { error = "this is a Remote Thalia: it runs the Apps of MPAI as a Service only" });
    if (account is { SignedIn: false }) return Results.BadRequest(new { error = "sign in with your email and password first" });
    var key = $"{where}:{id}";
    // WHAT THE USER SAID BEFORE RUN (TEC, 2026-11-30: the guests, how long, spoken or written): given to the App with its start
    var said = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    if (req.ContentLength is > 0) { try { if (await JsonNode.ParseAsync(req.Body) is JsonObject given) foreach (var (k, v) in given) if (v is JsonValue && k is not ("ChairEmail" or "ChairName" or "By")) said[k] = v.ToString(); } catch { } }
    // THE MMM CONFERENCE OF THIS DESKTOP (N-73): one at a time - a second Run is told who convened the running one and until when, not given the running one in silence
    if (where == "local" && id == "TEC")
    {
        var (made, busy) = await StartConferenceAsync(said);
        return made is null ? Results.Json(new { error = busy, busy = true }, statusCode: 409) : Results.Json(made.Json());
    }
    if (running.TryGetValue(key, out var already) && already.Alive) return Results.Json(already.Json());
    var run = new Run(key, id, where);
    foreach (var (k, v) in said) run.Given[k] = v;
    running[key] = run;
    _ = Task.Run(() => StartAsync(run));
    return Results.Json(run.Json());
});

app.MapPost("/api/stop/{where}/{id}", async (string where, string id) =>
{
    // THE MMM CONFERENCE (N-73): ended only by its chair - here, the person of this Thalia when that person convened it
    if (where == "local" && id == "TEC" && running.TryGetValue("local:TEC", out var conf) && conf.Alive && !conf.MineFor(OwnEmail()))
        return Results.Json(new { error = $"Only its chair ends the conference ({conf.Given.GetValueOrDefault("ChairName") ?? conf.Given.GetValueOrDefault("ChairEmail")})." }, statusCode: 403);
    // THE CONFERENCE ASKED OF MPAI AS A SERVICE (N-72): ended at the desktop, by the Service, for its chair (the session's email)
    if (where == "mas" && id == "TEC" && running.TryGetValue("mas:TEC", out var asked) && asked.Alive && account?.Session is { } session)
    {
        var (status, body) = await AskServiceAsync(HttpMethod.Delete, null, session);
        if (status != 200 && status != 404) return Results.Json(new { error = (string?)body["Message"] ?? "The Service did not end the conference." }, statusCode: status == 0 ? 503 : status);
    }
    if (running.TryRemove($"{where}:{id}", out var run)) run.Stop("stopped by the User");
    return Results.Ok();
});

// PAUSE AND RESUME (APP-6): Thalia asks the local Controller of the App, through the Controller-User Agent API, to pause the Module - every AIM completes what it is doing and waits - and to resume it.
// This Controller serves this one App for this one User, so the Module is theirs to pause. A MAS-based App's Module is the Service's, shared with others: its Pause is a label, not offered here.
app.MapPost("/api/pause/{id}", (string id) => Control(id, "Pause"));
app.MapPost("/api/resume/{id}", (string id) => Control(id, "Resume"));

app.MapGet("/api/runs", () => Results.Json(new JsonArray(running.Values.Select(r => (JsonNode)RunJson(r)).ToArray())));
app.MapGet("/api/log/{where}/{id}", (string where, string id) =>
    running.TryGetValue($"{where}:{id}", out var r) ? Results.Text(string.Join('\n', r.Lines.TakeLast(200))) : Results.NotFound());

// The User's choices (season, side of the functions, search scope, welcome): one small file for this User on this machine, so that they stay whatever window shows Thalia.
var prefsKeys = new[] { "season", "side", "welcomeHidden", "micLabel", "camLabel", "screenLabel", "masUrl", "storeUrl", "micCheck" };   // micCheck: what the last Find my microphone found (text)
var prefsLock = new object();
JsonObject ReadPrefs() { try { return File.Exists(prefsFile) ? (JsonNode.Parse(File.ReadAllText(prefsFile)) as JsonObject ?? new JsonObject()) : new JsonObject(); } catch { return new JsonObject(); } }
app.MapGet("/api/prefs", () => { lock (prefsLock) return Results.Json(ReadPrefs()); });
app.MapPost("/api/prefs", async (HttpRequest req) =>
{
    JsonObject? change;
    try { change = await JsonNode.ParseAsync(req.Body) as JsonObject; } catch { return Results.BadRequest(); }
    if (change is null) return Results.BadRequest();
    lock (prefsLock)
    {
        var now = ReadPrefs();
        foreach (var k in prefsKeys)
            if (change.ContainsKey(k)) now[k] = change[k] is JsonValue v && (v.TryGetValue<string>(out _) || v.TryGetValue<bool>(out _)) ? v.DeepClone() : null;
        Directory.CreateDirectory(Path.GetDirectoryName(prefsFile)!);
        File.WriteAllText(prefsFile, now.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
        return Results.Json(now);
    }
});

// Return to Windows: Thalia fills the screen; this minimises the window that shows it (the foreground one: the click that called this is in it).
app.MapPost("/api/windows", () =>
{
    if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows)) NativeWindows.MinimiseForeground();
    return Results.Ok();
});

// THE WINDOW OF AN APP, ON THE STAGE (2026-11-25). An App with a window of its own (ASM's) is shown where Thalia shows Apps: its page says where the stage is on the screen, and Thalia
// places the App's window there, in front of Thalia's (owned by it: it stays in front of Thalia and goes with it); hide=true hides it, when the User hides the App or shows another.
// A dialog (it cannot be resized) is only brought in front. Only the windows of the processes this run started, and of theirs.
app.MapPost("/api/place/{where}/{id}", (string where, string id, int x, int y, int w, int h, bool? hide, int? fx, int? fy, int? fw, int? fh) =>
{
    if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows) || !running.TryGetValue($"{where}:{id}", out var run)) return Results.NotFound();
    return Results.Json(new { windows = ThaliaWindow.Place(run.Pids(), x, y, w, h, hide == true, fx ?? 0, fy ?? 0, fw ?? 0, fh ?? 0) });
});

// THE RESULTS OF AN APP, SHOWN IN THALIA (2026-11-25). An App that works with files (ARP, EES, EAE, CAS, ...) writes its results in a folder under the User's Downloads and says where;
// Thalia lists that folder and gives its files to its page (a WAV to play, a JSON to read), and opens it in Windows when the User asks. Only folders under Downloads.
string? UnderDownloads(string? path)
{
    if (string.IsNullOrWhiteSpace(path)) return null;
    var downloads = Path.GetFullPath(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads")) + Path.DirectorySeparatorChar;
    try { var full = Path.GetFullPath(path); return full.StartsWith(downloads, StringComparison.OrdinalIgnoreCase) ? full : null; } catch { return null; }
}
app.MapGet("/api/results", (string dir) =>
{
    if (UnderDownloads(dir) is not { } d || !Directory.Exists(d)) return Results.NotFound();
    var files = Directory.GetFiles(d, "*", SearchOption.AllDirectories).Take(200)
        .Select(f => new { path = f, name = Path.GetRelativePath(d, f), size = new FileInfo(f).Length });
    return Results.Json(new { dir = d, files });
});
app.MapGet("/api/results/file", (string path) =>
{
    if (UnderDownloads(path) is not { } f || !File.Exists(f)) return Results.NotFound();
    var type = Path.GetExtension(f).ToLowerInvariant() switch
    {
        ".wav" => "audio/wav", ".mp3" => "audio/mpeg", ".json" => "application/json; charset=utf-8", ".txt" or ".log" or ".csv" => "text/plain; charset=utf-8",
        ".png" => "image/png", ".jpg" or ".jpeg" => "image/jpeg", ".html" => "text/plain; charset=utf-8", ".mp4" => "video/mp4", _ => "application/octet-stream"
    };
    return Results.File(f, type, enableRangeProcessing: true);
});
app.MapPost("/api/results/open", (string dir) =>
{
    if (UnderDownloads(dir) is not { } d || !Directory.Exists(d)) return Results.NotFound();
    if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows)) Process.Start(new ProcessStartInfo("explorer.exe", $"\"{d}\"") { UseShellExecute = true });
    return Results.Ok();
});

// CLOSE: Thalia ends. The windows of the browser that show it (those titled Thalia) are closed, and Thalia stops with the Apps it started (ApplicationStopping below). Return to Windows only
// hides the window; this ends Thalia.
app.MapPost("/api/quit", () =>
{
    _ = Task.Run(async () =>
    {
        await Task.Delay(300);                                                              // the answer goes first
        if (builder.Configuration["NoWindows"] != "true")                                    // --NoWindows true: a test instance leaves the windows alone
          foreach (var name in new[] { "msedge", "chrome" })
            foreach (var p in Process.GetProcessesByName(name))
                try { if (p.MainWindowTitle.StartsWith("Thalia", StringComparison.Ordinal)) p.CloseMainWindow(); } catch { }
        await Task.Delay(300);
        app.Lifetime.StopApplication();
    });
    return Results.Ok();
});

// The Store: finding, obtaining, updating and removing Apps (APP-4, APP-5, APP-8). A Remote Thalia runs the Apps of MPAI as a Service only, and has no Store.
StoreContext? storeContext = null;
if (!remote)
    StoreRoutes.Map(app, storeContext = new StoreContext
    {
        StoreUrl = storeUrl, Root = root, AppsRoot = appsRoot, UserApps = userApps, Data = thaliaData, Installed = installed, Amds = amds,
        ControllerAims = controllerAims, L3Of = L3Of,
        NeedsOf = Needs,
        IsRunning = id => running.Values.Any(r => r.App == id && r.Alive),
        IsBundled = id => appIds.Contains(id),
        ModuleOfLocal = id => (AppCatalogue.Scan(appsRoot, new[] { id }).Apps.FirstOrDefault() ?? AppCatalogue.Scan(userApps, new[] { id }).Apps.FirstOrDefault())?.Module
    });

// SETTINGS (APP-1): where Thalia looks. The MPAI as a Service instance and the Store the User uses: the address of each, tested before it is kept. A Remote Thalia has the Service of its package.
// THE PERSON'S MMM USER (MmmAccount.cs, 2026-11-26): Thalia keeps the person's Account of the MMM world and registers or enters for it.
UserProfile.Map(app, thaliaData);                                   // the person registers once, with Thalia; the Apps obtain it from Thalia
MmmAccount.Map(app, thaliaData, mmmJoin, autoEnter: true);        // every Thalia enters the MMM by itself at start (2026-11-26: no MMM tile)
if (account is not null)
{
    account.SignedOut = () => { foreach (var key in running.Keys) if (running.TryRemove(key, out var r)) r.Stop("signed out"); };
    account.Map(app); _ = Task.Run(account.SignInFromProfileAsync);
    // N-74: a session that ends (12 hours, or the Service restarted) is renewed by Thalia itself
    _ = Task.Run(() => account.WatchAsync(app.Lifetime.ApplicationStopping));
}

// ---- THE MMM CONFERENCE: ONE AT A TIME (N-73), AND ASKED BY MPAI AS A SERVICE FOR A PERSON OF THE DISTRIBUTED THALIA (N-72, night 2026-12-04) --------------------------------------
// The conference is the run "local:TEC" of this Thalia (Run-Meeting.ps1 -Stay). When the world is up the script writes conference-now.json (-Outcome): its address, its end, its chair,
// who is invited and - asked by the Service - the invitations composed, which the Service sends from its mailbox. This Thalia is not opened to the network: the Service of this
// machine asks it over loopback, with the key written in service-link.json at each start (the Service reads it there); nobody else is answered.
var serviceKey = Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32));
if (!remote)
{
    try
    {
        Directory.CreateDirectory(thaliaData);
        var linkUrl = (builder.Configuration["Urls"] ?? "http://localhost:5199").Split(';')[0].Replace("://+", "://localhost").Replace("://*", "://localhost").Replace("://0.0.0.0", "://localhost").TrimEnd('/') + "/";
        File.WriteAllText(Path.Combine(thaliaData, "service-link.json"), new JsonObject { ["Url"] = linkUrl, ["Key"] = serviceKey }.ToJsonString());
    }
    catch (Exception e) { Console.WriteLine($"  service-link.json not written ({e.Message}): MPAI as a Service cannot ask this Thalia for a conference"); }

    app.MapMethods("/api/service/conference", new[] { "GET", "POST", "DELETE" }, async (HttpContext ctx) =>
    {
        var from = ctx.Connection.RemoteIpAddress;
        if (from is null || !IPAddress.IsLoopback(from) || !System.Security.Cryptography.CryptographicOperations.FixedTimeEquals(
                System.Text.Encoding.UTF8.GetBytes(ctx.Request.Headers["MPAI-Thalia-Key"].ToString()), System.Text.Encoding.UTF8.GetBytes(serviceKey)))
            return Results.Json(new JsonObject { ["Message"] = "Not asked by the MPAI as a Service of this machine." }, statusCode: 403);
        JsonObject given = new();
        if (ctx.Request.ContentLength is > 0) { try { given = await JsonNode.ParseAsync(ctx.Request.Body) as JsonObject ?? new JsonObject(); } catch { } }
        string G(string n) => ((string?)given[n] ?? "").Trim();
        switch (ctx.Request.Method)
        {
            case "GET":
                return Results.Json(await ConferenceNowAsync(withMails: true));
            case "DELETE":
            {
                var now = await ConferenceNowAsync(withMails: false);
                if ((string?)now["State"] is not ("starting" or "running")) return Results.Json(new JsonObject { ["Message"] = "No conference is running." }, statusCode: 404);
                if (!string.Equals((string?)now["ChairEmail"], G("ChairEmail"), StringComparison.OrdinalIgnoreCase))
                    return Results.Json(new JsonObject { ["Message"] = "Only its chair ends the conference." }, statusCode: 403);
                if (running.TryRemove("local:TEC", out var r)) r.Stop("stopped by its chair");
                return Results.Json(new JsonObject { ["Ok"] = true, ["Message"] = "The conference is ended." });
            }
            default:
            {
                if (!System.Text.RegularExpressions.Regex.IsMatch(G("ChairEmail"), @"^[\w.+-]+@[\w.-]+\.\w+$")) return Results.Json(new JsonObject { ["Message"] = "The Service gave no chair." }, statusCode: 400);
                var given2 = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (var k in new[] { "Guests", "Hours", "Mode", "Via" }) if (G(k).Length > 0) given2[k] = G(k);
                given2["ChairEmail"] = G("ChairEmail"); given2["ChairName"] = G("ChairName");
                given2["Mail"] = G("Mail") == "none" ? "none" : "file";               // composed here, sent by the Service
                given2["By"] = "service";
                var (run, busy) = await StartConferenceAsync(given2);
                if (run is null) return Results.Json(new JsonObject { ["Message"] = busy }, statusCode: 409);
                return Results.Json(new JsonObject { ["Ok"] = true, ["Message"] = "OK: the Thalia of the desktop is creating the conference; the guests are emailed when the world is up." });
            }
        }
    });
}

// THE CONFERENCE NOW: none, starting, running, failed or ended; its chair, its end, its address and who is invited. A meeting started outside Thalia (MMM meeting.bat) is running too:
// its chair and end are those of the meeting's settings.
async Task<JsonObject> ConferenceNowAsync(bool withMails)
{
    JsonObject? outcome = null;
    running.TryGetValue("local:TEC", out var run);
    try { if (File.Exists(outcomeFile) && (run is null || File.GetLastWriteTimeUtc(outcomeFile) >= run.Started)) outcome = JsonNode.Parse(File.ReadAllText(outcomeFile)) as JsonObject; } catch { }
    var worldUp = await PortOpenAsync(7099);
    string state;
    if (run is not null && run.Phase.StartsWith("failed", StringComparison.Ordinal)) state = "failed";
    else if (run is not null && run.Alive) state = run.Phase == "running" ? (worldUp ? "running" : "ended") : "starting";
    else if (worldUp) state = "running";
    else state = run is null ? "none" : "ended";
    var now = new JsonObject { ["State"] = state, ["Phase"] = run?.Phase };
    if (state is "starting" or "running")
    {
        now["ChairName"] = run?.Given.GetValueOrDefault("ChairName") is { Length: > 0 } cn ? cn : (string?)outcome?["Chair"];
        now["ChairEmail"] = run?.Given.GetValueOrDefault("ChairEmail") is { Length: > 0 } ce ? ce : (string?)outcome?["ChairEmail"];
        now["Until"] = (string?)outcome?["Until"] ?? run?.Given.GetValueOrDefault("Until");
        now["Address"] = (string?)outcome?["Address"];
        now["Invited"] = outcome?["Invited"]?.DeepClone();
        now["Outside"] = run is null;
        if (run is null)                                          // started outside Thalia: what the meeting's settings say
        {
            try
            {
                var s = JsonNode.Parse(File.ReadAllText(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MPAI", "MMM", "MI1-world", "meeting-settings.json")));
                now["ChairName"] ??= (string?)s?["Chair"];
                now["Until"] ??= (string?)s?["Until"] is { Length: > 0 } u ? u : null;
            }
            catch { }
        }
        if (withMails && state == "running" && outcome?["Mails"] is JsonArray mails) now["Mails"] = mails.DeepClone();
    }
    return now;
}

// ONE CONFERENCE AT A TIME (N-73): a second one is not created; the answer says who convened the one that runs and until when.
async Task<(Run? Run, string Busy)> StartConferenceAsync(Dictionary<string, string> given)
{
    var now = await ConferenceNowAsync(withMails: false);
    if ((string?)now["State"] is "starting" or "running") return (null, ConferenceBusy(now));
    var run = new Run("local:TEC", "TEC", "local");
    foreach (var (k, v) in given) run.Given[k] = v;
    // the chair of a conference this Thalia's own person creates: that person, as registered with Thalia
    if (!run.Given.ContainsKey("ChairEmail"))
    {
        var p = UserProfile.Read(thaliaData);
        run.Given["ChairEmail"] = ((string?)p["email"] ?? "").Trim();
        run.Given["ChairName"] = PersonName();
    }
    if (run.Given.TryGetValue("Hours", out var h) && double.TryParse(h, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var hours) && hours is > 0 and <= 24)
        run.Given["Until"] = DateTime.Now.AddHours(hours).ToString("HH:mm");
    try { File.Delete(outcomeFile); } catch { }
    if (!running.TryAdd(run.Key, run))
    {
        if (running.TryGetValue(run.Key, out var old) && !old.Alive) { running[run.Key] = run; }
        else return (null, ConferenceBusy(await ConferenceNowAsync(withMails: false)));
    }
    _ = Task.Run(() => StartAsync(run));
    return (run, "");
}

static string ConferenceBusy(JsonObject now)
{
    var who = (string?)now["ChairName"] is { Length: > 0 } n ? n : (string?)now["ChairEmail"] is { Length: > 0 } e ? e : null;
    var until = (string?)now["Until"] is { Length: > 0 } u ? $" until {u}" : "";
    var outside = (bool?)now["Outside"] == true ? " (started outside Thalia)" : "";
    return $"A conference is already running{outside}{(who is null ? "" : $", convened by {who}")}{until}. Only one conference at a time: no other was created.";
}

app.MapGet("/api/settings", () => Results.Json(new JsonObject
{
    ["profile"] = remote ? "remote" : "full", ["mas"] = masUrl.ToString(), ["store"] = remote ? null : storeUrl.ToString(),
    ["data"] = remote ? null : thaliaData, ["apps"] = remote ? null : userApps, ["fixed"] = remote
}));

app.MapPost("/api/settings/test", async (HttpRequest req) =>
{
    JsonObject? body = null;
    try { body = await JsonNode.ParseAsync(req.Body) as JsonObject; } catch { }
    var kind = (string?)body?["kind"]; var text = (string?)body?["url"];
    if (!Uri.TryCreate(text, UriKind.Absolute, out var u) || (u.Scheme != "http" && u.Scheme != "https")) return Results.Json(new { ok = false, text = "That is not an address (http:// or https://...)." });
    try
    {
        using var r = await masHttp.GetAsync(new Uri(u, kind == "store" ? "MPAI/Store/App" : "MPAI/AIFU/Apps"));
        if (!r.IsSuccessStatusCode) return Results.Json(new { ok = false, text = $"It answers, but not as {(kind == "store" ? "an MPAI Store" : "an MPAI as a Service instance")} does (HTTP {(int)r.StatusCode})." });
        var n = JsonNode.Parse(await r.Content.ReadAsStringAsync()) is JsonArray a ? a.Count : 0;
        return Results.Json(new { ok = true, text = kind == "store" ? $"It is an MPAI Store with {n} Apps." : $"It is an MPAI as a Service instance offering {n} Apps." });
    }
    catch (Exception ex) { return Results.Json(new { ok = false, text = "It does not answer: " + ex.GetBaseException().Message.Split('\n')[0] }); }
});

app.MapPost("/api/settings", async (HttpRequest req) =>
{
    if (remote) return Results.BadRequest(new { error = "A Remote Thalia uses the Service of its package." });
    JsonObject? body = null;
    try { body = await JsonNode.ParseAsync(req.Body) as JsonObject; } catch { }
    if (body is null) return Results.BadRequest();
    var changes = new JsonObject();
    foreach (var (key, prefKey) in new[] { ("mas", "masUrl"), ("store", "storeUrl") })
    {
        if (!body.ContainsKey(key)) continue;
        var text = (string?)body[key];
        if (string.IsNullOrWhiteSpace(text)) { changes[prefKey] = null; continue; }                               // empty: the address Thalia came with
        if (!Uri.TryCreate(text.Trim(), UriKind.Absolute, out var u) || (u.Scheme != "http" && u.Scheme != "https")) return Results.BadRequest(new { error = $"{key}: that is not an address." });
        changes[prefKey] = u.ToString();
    }
    lock (prefsLock)
    {
        var now = ReadPrefs();
        foreach (var (k, v) in changes) now[k] = v?.DeepClone();
        Directory.CreateDirectory(Path.GetDirectoryName(prefsFile)!);
        File.WriteAllText(prefsFile, now.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
    }
    if (changes.ContainsKey("masUrl")) masUrl = new Uri((string?)changes["masUrl"] ?? builder.Configuration["Mas"] ?? "https://localhost:5105/");
    if (changes.ContainsKey("storeUrl") && storeContext is not null) { storeUrl = new Uri((string?)changes["storeUrl"] ?? builder.Configuration["Store"] ?? "http://127.0.0.1:5020/"); storeContext.StoreUrl = storeUrl; }
    shownReset++;
    return Results.Json(new JsonObject { ["mas"] = masUrl.ToString(), ["store"] = storeUrl.ToString() });
});

// The launcher is never taken from the browser's cache (2026-11-30: a window kept an old copy and showed no "What it does" column)
app.MapGet("/", (HttpContext ctx) => { ctx.Response.Headers.CacheControl = "no-cache, no-store, must-revalidate"; return Results.File(Path.Combine(app.Environment.WebRootPath, "launcher.html"), "text/html; charset=utf-8"); });
// THE UNITS OF A BROWSER (AIF\UserAgent\PhysicalLayer\Browser\mpai-units.js): one file for every page, served from where it is in the repository, or, in the Remote package, from units\ beside the program.
app.MapGet("/mpai-units.js", (HttpContext ctx) =>
{
    var inRepository = Path.Combine(root, "AIF", "UserAgent", "PhysicalLayer", "Browser", "mpai-units.js");
    var beside = Path.Combine(AppContext.BaseDirectory, "units", "mpai-units.js");
    var file = File.Exists(inRepository) ? inRepository : beside;
    ctx.Response.Headers.CacheControl = "no-store";
    return File.Exists(file) ? Results.File(file, "text/javascript") : Results.NotFound();
});
// The four seasonal pictures of the Launcher (Sacra di San Michele, CC BY-SA 4.0) are kept in Access, with the data of the other standards: Access\THL\seasons.
var seasons = Path.Combine(root, "Access", "THL", "seasons");
if (Directory.Exists(seasons))
    app.UseStaticFiles(new StaticFileOptions { FileProvider = new Microsoft.Extensions.FileProviders.PhysicalFileProvider(seasons), RequestPath = "/seasons" });
app.UseStaticFiles();

app.Lifetime.ApplicationStopping.Register(() => { foreach (var r in running.Values) r.Stop("Thalia closed"); try { if (Shared.Store is { HasExited: false }) Shared.Store.Kill(entireProcessTree: true); } catch { } });
// THALIA'S WINDOW IS THALIA'S (ThaliaWindow.cs): on the taskbar with Thalia's icon, apart from Edge; pinned, it starts this Thalia again (the demonstration or the User's)
if (!remote && builder.Configuration["NoWindows"] != "true")
{
    var demo = thaliaData.TrimEnd('\\', '/').EndsWith("Thalia-demo", StringComparison.OrdinalIgnoreCase);
    ThaliaWindow.Keep(Path.Combine(app.Environment.WebRootPath, "thalia.ico"), $"\"{Path.Combine(root, "AllApps", "THL", demo ? "Thalia-demo.bat" : "Thalia-server.bat")}\"",
                      () => app.Lifetime.ApplicationStopping.IsCancellationRequested);
}

Console.WriteLine($"=== Thalia (MPAI-THL V1.0, {(remote ? "Remote" : "Full")} Profile, first version) ===");
Console.WriteLine($"  Launcher:  {builder.Configuration["Urls"] ?? "http://localhost:5199"}");
Console.WriteLine($"  Apps:      {string.Join(", ", appIds)} (local: {appsRoot})");
Console.WriteLine($"  MAS:       {masUrl}");
Console.WriteLine($"  Machine:   {RuntimeInformation.OSDescription}, {RuntimeInformation.OSArchitecture}, {gpu.Text}");
await app.RunAsync();
return;

// ---- starting an App ----------------------------------------------------------------------------------------------------------------------------
async Task StartAsync(Run run)
{
    try
    {
        // THE MMM CONFERENCE OF MPAI AS A SERVICE (N-72): asked of the Service, which has the Thalia of its desktop create it; nothing runs here
        if (run.Where == "mas" && run.App == "TEC") { await ServiceConferenceAsync(run); return; }
        // AN APP WITH ITS OWN CONTROLLER AND CLIENT (OwnClients.cs, N-49): started as its launcher of AllApps starts it, on a port Thalia chooses.
        if (!remote && run.Where == "local" && OwnClients.Of(run.App, root) is { } own) { await StartOwnAsync(run, own); return; }
        // An App of the MPAI as a Service instance that needs its own window (ASM, CAS, CPS, TMA: the browser client has not the devices they use): the window is started on this machine and told where
        // the instance is. The Controller is the instance's: none is started here.
        // MPAI AS A SERVICE IS STARTED FIRST if it does not answer (2026-11-30: ASM was started while the instance was down and its window had no Module behind it).
        if (!remote && run.Where == "mas" && OwnClients.Of(run.App, root) is { } ownMas && (ownMas.ControllerExe is not null || ownMas.MasArgs is not null)) { await EnsureMasAsync(run); await StartOwnAsync(run, ownMas, masUrl.ToString()); return; }
        if (!File.Exists(hostDll)) throw new InvalidOperationException($"the App client is not built: {hostDll} (dotnet build {hostProject})");
        // A package with no program of its own (2026-11-26: an antivirus took the unsigned Thalia.exe of the participants' package for a threat): the App client is run by the same
        // dotnet that runs Thalia - the package's own copy of Microsoft's, signed - not by a dotnet the PC may not have.
        var ownDotnet = Environment.ProcessPath is { } pp && Path.GetFileNameWithoutExtension(pp).Equals("dotnet", StringComparison.OrdinalIgnoreCase) ? pp : "dotnet";
        var hostFile = remote && File.Exists(hostExe) ? hostExe : ownDotnet;
        var hostArgs = hostFile != hostExe ? $"\"{hostDll}\" " : "";
        if (run.App == "MCA") await EnsureOllamaAsync(run);

        Uri service;
        if (run.Where == "local")
        {
            if (!File.Exists(controllerDll)) throw new InvalidOperationException($"the local Controller is not built: {controllerDll}");
            var port = FreePort();
            run.Phase = "starting its local Controller (its Module and AIMs load: up to a minute or two)";
            // An App the User obtained is in the User's folder of Apps; the Controller is told where.
            var appsArg = installed.Get(run.App) is not null && AppCatalogue.Scan(appsRoot, new[] { run.App }).Apps.Count == 0 ? $" --apps \"{userApps}\"" : "";
            // The Store and the Controller's folder of its own: a Module that is not in the software is obtained from the Store, verified, and run from its package (ThaliaController).
            var storeArg = $" --store {storeUrl.GetLeftPart(UriPartial.Authority)} --aims \"{controllerAims}\"";
            var controller = run.Spawn("controller", "dotnet", $"\"{controllerDll}\" --listen http://127.0.0.1:{port} --app {run.App}{appsArg}{storeArg}", root, null);
            if (!await run.WaitForAsync(controller, "[MAS] Listening", TimeSpan.FromMinutes(5)))
                throw new InvalidOperationException("its local Controller did not come up: " + run.LastLine(controller));
            service = new Uri($"http://127.0.0.1:{port}/");
            run.Controller = service;
        }
        else
        {
            await EnsureMasAsync(run);
            service = masUrl;
        }

        var hostPort = FreePort();
        run.Phase = "starting the App's client";
        // Remote: the client is published (no development certificate on this machine): http on localhost is a secure context for the microphone and the camera.
        var scheme = remote ? "http" : "https";
        var hostEnv = new Dictionary<string, string>();
        if (!remote) hostEnv["ASPNETCORE_ENVIRONMENT"] = "Development";
        if (!string.IsNullOrEmpty(masToken) && run.Where == "mas") hostEnv["MPAI_MAS_TOKEN"] = masToken;   // the client adds it to what it passes to the Service
        if (account is not null && run.Where == "mas") hostEnv["MPAI_MAS_SESSION_FILE"] = account.SessionFile;   // N-74: and the session of the person signed in (MPAI-Session)
        var host = run.Spawn("client", hostFile, $"{hostArgs}--Service {service} --Urls {scheme}://localhost:{hostPort}", hostProject, hostEnv);
        if (!await run.WaitForAsync(host, "Now listening on", TimeSpan.FromMinutes(2)))
            throw new InvalidOperationException("the App's client did not come up: " + run.LastLine(host));
        run.Url = $"{scheme}://localhost:{hostPort}/app/{Uri.EscapeDataString(run.App)}";
        run.Phase = "running";
    }
    catch (Exception ex)
    {
        run.Phase = "failed: " + ex.Message;
        run.Stop(null);
    }
}

// THE MPAI AS A SERVICE INSTANCE, started on this machine if it does not answer (one for every App that runs on it), waited for until it answers.
async Task EnsureMasAsync(Run run)
{
    if (await AnswersAsync(masUrl)) return;
    if (!masUrl.IsLoopback) throw new InvalidOperationException(remote
        ? $"MPAI as a Service ({masUrl.Host}) does not answer now: it is on during the MPAI meetings"
        : $"the MPAI as a Service instance {masUrl} does not answer");
    run.Phase = "starting the MPAI as a Service instance on this machine (the first time: several minutes)";
    if (Shared.Mas is { HasExited: true }) Shared.Mas = null;
    Shared.Mas ??= run.Spawn("mas-service", "dotnet", $"run --project \"{masProject}\" -- \"{masConfig}\"", root, null, keep: true);
    var until = DateTime.UtcNow.AddMinutes(10);
    while (!await AnswersAsync(masUrl))
    {
        if (DateTime.UtcNow > until || run.Cancelled) throw new InvalidOperationException("the MPAI as a Service instance did not come up");
        await Task.Delay(2000);
    }
}

// THE APP'S OWN CONTROLLER, THEN ITS OWN CLIENT; when the client ends (the User closed its window), the App ends and its Controller is stopped.
async Task StartOwnAsync(Run run, OwnClients.Own own, string? serviceUrl = null)
{
    if (own.LanguageModel && serviceUrl is null) await EnsureOllamaAsync(run);
    string controller = serviceUrl?.TrimEnd('/') ?? "";
    var clientPort = FreePort();
    // {name}: the person as registered with Thalia ({nameq} for an address); {key}: a secret of this run (the AVS page's chair key); {downloads}: the User's Downloads folder
    var person = PersonName(); var runKey = Guid.NewGuid().ToString("N");
    var downloads = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
    string Fill(string t) => t.Replace("{controller}", controller).Replace("{root}", root).Replace("{data}", thaliaData).Replace("{port}", clientPort.ToString()).Replace("{page}", (clientPort + 1).ToString())
                              .Replace("{nameq}", Uri.EscapeDataString(person)).Replace("{name}", person).Replace("{key}", runKey).Replace("{downloads}", downloads)
                              .Replace("{meeting}", MeetingArgs(run));
    // On the instance of MPAI as a Service the Module's storage is the instance's: the window is not given a storage of its own.
    var clientArgs = serviceUrl is null ? own.ClientArgs : System.Text.RegularExpressions.Regex.Replace(own.ClientArgs, @"\s*--storage\s+""[^""]*""", "");
    if (serviceUrl is not null && own.MasArgs is { } masArgs) clientArgs += " " + masArgs;   // an App whose Controller is inside its program (AUA): told to use the instance's
    if (own.ControllerExe is { } exe && serviceUrl is null)
    {
        if (!File.Exists(exe)) throw new InvalidOperationException($"its Controller is not built: {exe} (dotnet build {own.ControllerProject})");
        var port = FreePort();
        run.Phase = "starting its Controller (its Module and AIMs load: up to a minute or two)";
        var p = run.Spawn("controller", exe, $"--listen http://127.0.0.1:{port} {Fill(own.ControllerArgs)}".TrimEnd(), root, null);
        var until = DateTime.UtcNow.AddMinutes(5);
        while (!await PortOpenAsync(port))
        {
            if (p.HasExited) throw new InvalidOperationException("its Controller ended: " + run.LastLine(p));
            if (DateTime.UtcNow > until || run.Cancelled) throw new InvalidOperationException("its Controller did not come up");
            await Task.Delay(500);
        }
        controller = $"http://127.0.0.1:{port}";
        run.Controller = new Uri(controller + "/");
    }
    if (own.ClientBuilt is { } built && !File.Exists(built)) throw new InvalidOperationException($"the App is not built: {built}");
    run.Phase = "starting the App's own client";
    var env = own.Env?.ToDictionary(kv => kv.Key, kv => Fill(kv.Value)) ?? new Dictionary<string, string>();
    env["MPAI_IN_THALIA"] = "1";          // the App's client knows it is in Thalia (ASM puts its lady in Thalia's pane)
    var client = run.Spawn("client", own.ClientFile, Fill(clientArgs), root, env);
    if (own.Page is { } page)
    {
        var until = DateTime.UtcNow.AddMinutes(3);
        var pagePort = own.PagePort ?? clientPort;
        while (!await PortOpenAsync(pagePort))
        {
            if (client.HasExited && !(own.Detached && client.ExitCode == 0)) throw new InvalidOperationException("the App ended: " + run.LastLine(client));
            if (DateTime.UtcNow > until || run.Cancelled) throw new InvalidOperationException("the App did not come up");
            await Task.Delay(500);
        }
        run.Url = Fill(page);
        // ON THE TAILSCALE NETWORK (the AVS): `tailscale serve` in the foreground, a process of this run - the address goes when the App is stopped
        if (own.Tailnet is { } tailPort)
        {
            // HOW THE GUESTS REACH IT (2026-11-30, as for MMM-TEC): the Tailscale network (the default) or a public https address of a Cloudflare quick tunnel, a process of this run
            if (run.Given.TryGetValue("Via", out var via) && via == "cloudflare")
            {
                var cf = new[] { Path.Combine(root, "Apps", "ABV", "AVS", "tools", "cloudflared.exe"), Path.Combine(root, "AllApps", "MMM", "tools", "cloudflared.exe") }.FirstOrDefault(File.Exists);
                if (cf is not null) run.Spawn("tunnel", cf, $"tunnel --no-autoupdate --url http://127.0.0.1:{clientPort}", root, null);
                else run.Lines.Enqueue(@"[tunnel] cloudflared.exe is not found (Apps\ABV\AVS\tools): the conference is on this PC only");
            }
            else if (@"C:\Program Files\Tailscale\tailscale.exe" is var ts && File.Exists(ts)) { run.Spawn("tailnet", ts, $"serve --https={tailPort} http://127.0.0.1:{clientPort}", root, null); run.Lines.Enqueue($"[tailnet] offered on the Tailscale network at port {tailPort}"); }
            else run.Lines.Enqueue("[tailnet] Tailscale is not installed: the conference is on this PC only");
        }
    }
    run.Phase = "running";
    // An App whose processes are not Thalia's is stopped by its own stop command (TEC: _stop-mmm.ps1)
    if (own.StopFile is { } stopFile) run.OnStop = () => { try { using var s = Process.Start(new ProcessStartInfo(stopFile, Fill(own.StopArgs ?? "")) { WorkingDirectory = root, UseShellExecute = false, CreateNoWindow = true }); s?.WaitForExit(30000); } catch { } };
    _ = Task.Run(async () => { await client.WaitForExitAsync(); if (run.Cancelled) return; if (own.Detached && client.ExitCode == 0) return; run.Stop("ended: its window was closed (exit code " + client.ExitCode + ")"); });
}

// THE MEETING OF THE METAVERSE CONFERENCE (TEC): the chair is the person (their first name, letters only, as Run-Meeting.ps1 names people), the guests, how long and spoken or written
// as the User said them before Run; what is not said is as at the last meeting (Run-Meeting.ps1 keeps it).
string MeetingArgs(Run run)
{
    string Safe(string s) => new string(s.Where(ch => char.IsLetterOrDigit(ch) || ch is ' ' or ',' or '@' or '.' or '-' or '_' or '=').ToArray());
    var a = new List<string>();
    // WHOEVER CREATES THE MEETING (2026-12-03): the chair is that person - its email and name as registered with Thalia, not those of the last meeting; the invitations are signed so.
    // N-72 (2026-12-04): the person may be one of the distributed Thalia, signed in to MPAI as a Service: the run says who (ChairEmail, ChairName - StartConferenceAsync).
    string Letters(string s) => new(s.Normalize(System.Text.NormalizationForm.FormD).Where(char.IsLetter).ToArray());
    var chairEmail = run.Given.GetValueOrDefault("ChairEmail") ?? "";
    var chairName = run.Given.GetValueOrDefault("ChairName") ?? "";
    if (run.Given.GetValueOrDefault("By") != "service")
        try { var p = UserProfile.Read(thaliaData); if (chairEmail.Length == 0) chairEmail = ((string?)p["email"] ?? "").Trim(); if (chairName.Length == 0) chairName = PersonName(); } catch { }
    var first = Letters(chairName.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "");
    if (first.Length == 0) first = Letters(chairEmail.Split('@')[0]);
    if (first.Length > 0) a.Add($"-Chair {first}");
    if (System.Text.RegularExpressions.Regex.IsMatch(chairEmail, @"^[\w.+-]+@[\w.-]+\.\w+$")) a.Add($"-ChairEmail \"{chairEmail}\"");
    if (Safe(chairName).Trim() is { Length: > 0 } name) a.Add($"-ChairName \"{name}\"");
    // what Thalia shows and passes on when the world is up: the address, the end, the invited - and the invitations composed, for the Service to send (-Mail file)
    a.Add($"-Outcome \"{outcomeFile}\"");
    if (run.Given.TryGetValue("Guests", out var g) && Safe(g).Trim() is { Length: > 0 } guests) a.Add($"-Guests \"{guests}\"");
    if (run.Given.TryGetValue("Hours", out var h) && double.TryParse(h, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var hours) && hours is > 0 and <= 24) a.Add($"-Hours {hours.ToString(System.Globalization.CultureInfo.InvariantCulture)}");
    if (run.Given.TryGetValue("Mode", out var m)) a.Add(m == "written" ? "-Written" : "-Spoken");
    // HOW THE GUESTS REACH IT (2026-11-30): the Tailscale network (the default), or a public https address of a Cloudflare quick tunnel that anybody with the link can open
    if (run.Given.TryGetValue("Via", out var via) && via is "tailscale" or "cloudflare" or "direct") a.Add($"-Via {via}");
    // Over Cloudflare the guests have no Tailscale and the chair may have none: no join page (it is a Tailscale Funnel; asking Funnel could wait for the Tailscale console) - the address is sent by the chair (2026-12-02).
    if (run.Given.TryGetValue("Via", out var viaCf) && viaCf is "cloudflare" or "direct") a.Add("-Join none");
    // THE INVITATIONS (2026-12-03): sent to the guests when the chair creates the meeting; none only if the User said so, or if nothing was asked (nothing is sent unasked).
    // N-72: "file" - asked by MPAI as a Service: composed, not sent here (the Service sends them from its mailbox, not this PC's Outlook)
    a.Add(run.Given.TryGetValue("Mail", out var mail) && mail is "send" or "file" ? $"-Mail {mail}" : "-Mail none");
    return string.Join(" ", a);
}

// THE MMM CONFERENCE ASKED OF MPAI AS A SERVICE (N-72): the request with the person's session; the Service answers OK (or why not) at once, then the run follows the conference
// at the desktop: starting, running (its address, who was emailed), ended. The chair is the person signed in.
async Task ServiceConferenceAsync(Run run)
{
    if (account?.Session is not { } session) throw new InvalidOperationException("sign in with your email and password first: the chair is the person signed in");
    run.Phase = "asking MPAI as a Service";
    var request = new JsonObject { ["Name"] = PersonName() };
    foreach (var k in new[] { "Guests", "Hours", "Mode", "Via", "Mail" }) if (run.Given.TryGetValue(k, out var v)) request[k] = v;
    var (status, body) = await AskServiceAsync(HttpMethod.Post, request, session);
    if (status != 200) throw new InvalidOperationException((string?)body["Message"] ?? $"the Service answered {status}");
    run.Lines.Enqueue("[conference] " + ((string?)body["Message"] ?? "OK"));
    run.Phase = "the desktop is creating the conference (the world takes a few minutes)";
    var said = new HashSet<string>();
    void Say(string line) { if (said.Add(line)) run.Lines.Enqueue("[conference] " + line); }
    var quiet = 0;
    while (!run.Cancelled)
    {
        await Task.Delay(TimeSpan.FromSeconds(run.Phase == "running" ? 15 : 3));
        if (run.Cancelled) return;
        var (s, now) = await AskServiceAsync(HttpMethod.Get, null, session);
        if (s == 0 || s >= 500) { if (++quiet >= 20) { run.Stop("MPAI as a Service no longer answers: " + ((string?)now["Message"] ?? "")); return; } continue; }
        quiet = 0;
        var state = (string?)now["State"];
        if (state is "failed") { run.Phase = "failed: the desktop could not create the conference: " + ((string?)now["Phase"] ?? ""); run.Stop(null); return; }
        if (state is "none" or "ended" || (state == "running" && (bool?)now["Yours"] == false)) { run.Stop("ended"); return; }
        if ((string?)now["Address"] is { Length: > 0 } address)
        {
            Say($"the address, the same for everybody: {address}");
            run.Url = address;
            if ((string?)now["Until"] is { Length: > 0 } until) Say($"until {until}");
        }
        if (now["Mailed"] is JsonArray mailed && mailed.Count > 0) run.Note = "Emailed by MPAI as a Service: " + string.Join(", ", mailed.Select(m => (string?)m));
        if ((string?)now["MailProblem"] is { Length: > 0 } problem) run.Note = (run.Note is null ? "" : run.Note + ". ") + problem;
        if (state == "running" && run.Url is not null) run.Phase = "running";
    }
}

async Task<(int Status, JsonObject Body)> AskServiceAsync(HttpMethod method, JsonObject? given, string session)
{
    using var request = new HttpRequestMessage(method, new Uri(masUrl, "MPAI/AIFU/Conference"));
    request.Headers.Add("MPAI-Session", session);
    if (given is not null) request.Content = new StringContent(given.ToJsonString(), System.Text.Encoding.UTF8, "application/json");
    try
    {
        using var answer = await masHttp.SendAsync(request);
        JsonObject? body = null;
        try { body = JsonNode.Parse(await answer.Content.ReadAsStringAsync()) as JsonObject; } catch { }
        // a session the Service no longer knows (12 hours, or the Service restarted): signed in again by the account, then asked once more (N-74)
        if ((int)answer.StatusCode == 401 && account is not null && given is not null && await account.RenewAsync() is { } renewed && renewed != session)
            return await AskServiceAsync(method, given, renewed);
        return ((int)answer.StatusCode, body ?? new JsonObject { ["Message"] = $"MPAI as a Service answered {(int)answer.StatusCode}." });
    }
    catch (Exception e) { return (0, new JsonObject { ["Message"] = $"MPAI as a Service ({masUrl.Host}) does not answer: the desktop is off or the Service is not running ({e.GetBaseException().Message.Split('\n')[0]})." }); }
}

// The email of the person of this Thalia, as registered with it (signed in, for the distributed Thalia)
string OwnEmail() { if (account?.Email is { } signed) return signed; try { return ((string?)UserProfile.Read(thaliaData)["email"] ?? "").Trim(); } catch { return ""; } }

// A run as the page sees it: with "mine" - whether the person of this Thalia is its chair (the conference's Stop is offered only to its chair, N-73)
JsonObject RunJson(Run r) { var j = r.Json(); j["mine"] = r.Where == "mas" || r.MineFor(OwnEmail()); return j; }

// THE PERSON, AS REGISTERED WITH THALIA: first and last name (the AVS gives it to the organiser and to the participants; nobody types a name)
string PersonName()
{
    try { var p = UserProfile.Read(thaliaData); return $"{(string?)p["first"]} {(string?)p["last"]}".Trim(); } catch { return ""; }
}

async Task EnsureOllamaAsync(Run run)
{
    if (await PortOpenAsync(11434)) return;
    if (!File.Exists(ollamaExe)) return;
    run.Phase = "starting the language model (Ollama)";
    Shared.Ollama ??= run.Spawn("ollama", ollamaExe, "serve", root,
        new Dictionary<string, string> { ["OLLAMA_MODELS"] = Path.Combine(root, "Support", "Ollama", "models"), ["OLLAMA_KEEP_ALIVE"] = "30m" }, keep: true);
    for (var i = 0; i < 60 && !await PortOpenAsync(11434); i++) await Task.Delay(1000);
}

async Task<bool> AnswersAsync(Uri service)
{
    try { using var r = await masHttp.GetAsync(new Uri(service, "MPAI/AIFU/Apps")); return r.IsSuccessStatusCode; }
    catch { return false; }
}

static async Task<bool> PortOpenAsync(int port)
{
    try { using var c = new TcpClient(); await c.ConnectAsync(IPAddress.Loopback, port).WaitAsync(TimeSpan.FromSeconds(1)); return true; }
    catch { return false; }
}

static int FreePort()
{
    var l = new TcpListener(IPAddress.Loopback, 0); l.Start();
    var p = ((IPEndPoint)l.LocalEndpoint).Port; l.Stop(); return p;
}

async Task<IResult> Control(string id, string verb)
{
    if (!running.TryGetValue($"local:{id}", out var run) || !run.Alive || run.Controller is null || run.Phase != "running")
        return Results.BadRequest(new { error = $"{id} is not running on this machine." });
    var module = AppCatalogue.Scan(appsRoot, new[] { id }).Apps.FirstOrDefault()?.Module ?? AppCatalogue.Scan(userApps, new[] { id }).Apps.FirstOrDefault()?.Module;
    if (module is null) return Results.BadRequest(new { error = $"{id} names no Module." });
    try
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
        var made = JsonNode.Parse(await (await http.PostAsync(new Uri(run.Controller, "MPAI/AIFU/Controller"), new StringContent("{}", System.Text.Encoding.UTF8, "application/json"))).Content.ReadAsStringAsync())!;
        var cid = (string)made["id"]!;
        var started = await http.PostAsync(new Uri(run.Controller, $"MPAI/AIFU/{cid}/MODULE/Start"), new StringContent(new JsonObject { ["module"] = module }.ToJsonString(), System.Text.Encoding.UTF8, "application/json"));
        var mid = (string)JsonNode.Parse(await started.Content.ReadAsStringAsync())!["id"]!;
        var r = await http.GetAsync(new Uri(run.Controller, $"MPAI/AIFU/{cid}/MODULE/{mid}/{verb}"));
        if (!r.IsSuccessStatusCode) return Results.Json(new { error = $"The Controller did not {verb.ToLowerInvariant()} the Module: {(await r.Content.ReadAsStringAsync()).Trim()}" }, statusCode: 502);
        run.Paused = verb == "Pause";
        return Results.Json(run.Json());
    }
    catch (Exception ex) { return Results.Json(new { error = $"The Controller of {id} does not answer: {ex.GetBaseException().Message}" }, statusCode: 502); }
}

// The Version an App states in its descriptor (app.json).
static string VersionOf(Mpai.Mas.Server.AppCatalogue.Entry e)
{
    try { return (string?)JsonNode.Parse(e.Descriptor)?["Version"] ?? ""; } catch { return ""; }
}

// WHAT THE APP ITSELF NEEDS (APP-2): what it will ask the User for (devices and inputs) and what it keeps, as its app.json states them.
(JsonNode? Asks, string? Keeps) AsksOf(AppCatalogue.Entry? e)
{
    if (e is null) return (null, null);
    try { var d = JsonNode.Parse(e.Descriptor); return (d?["Asks"]?.DeepClone(), (string?)d?["Keeps"]); } catch { return (null, null); }
}

// AN APP THAT IS NOT STANDALONE (2026-11-26): the "Warning" of its app.json (VMS, bundled with Avatar-Based Videoconference).
string? WarningOf(AppCatalogue.Entry? e)
{
    if (e is null) return null;
    try { return (string?)JsonNode.Parse(e.Descriptor)?["Warning"]; } catch { return null; }
}

JsonObject Item(string id, string name, string description, string where, string? module, string icon, AppCatalogue.Entry? descriptor = null)
{
    var needs = Needs(module);
    var (asks, keeps) = AsksOf(descriptor);
    return new JsonObject
    {
        ["id"] = id, ["name"] = name, ["description"] = description, ["where"] = where, ["module"] = module, ["icon"] = icon, ["asks"] = asks, ["keeps"] = keeps, ["warning"] = WarningOf(descriptor),
        ["aims"] = needs.Aims, ["licences"] = needs.Licences, ["resources"] = needs.Resources, ["accelerators"] = needs.Accelerators,
        ["canRun"] = where == "mas" ? true : needs.CanRun, ["why"] = needs.Why
    };
}

// THE L3 OF AN AIM: in the software (AIMs\AMDs), or obtained by this machine's Controller (its folder of its own), or - only asked, not obtained - in the MPAI Store.
(JsonObject? L3, string Where) L3Of(string aim)
{
    foreach (var (folder, where) in new[] { (amds, "software"), (controllerAims, "controller") })
    {
        var f = Path.Combine(folder, aim + ".json");
        if (File.Exists(f)) { try { return (JsonNode.Parse(File.ReadAllText(f))!.AsObject(), where); } catch { } }
    }
    if (remote || aim.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) return (null, "none");
    lock (fromStore)
    {
        if (fromStore.TryGetValue(storeUrl + aim, out var known)) return (known, "store");
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
            var text = http.GetStringAsync(new Uri(storeUrl, "MPAI/Store/L3/" + Uri.EscapeDataString(aim))).GetAwaiter().GetResult();
            var l3 = JsonNode.Parse(text)!.AsObject();
            fromStore[storeUrl + aim] = l3;
            return (l3, "store");
        }
        catch { return (null, "none"); }
    }
}

// WHAT THE MODULE NEEDS, from its L3 (AIM Instance Metadata): its AIMs, the AIM Licences, the computing resources, and whether this machine can run it.
Needs Needs(string? module)
{
    var n = new Needs();
    if (module is null) { n.Why = "no Module named"; return n; }
    if (L3Of(module).L3 is not { } l3) { n.CanRun = false; n.Why = $"its L3 {module}.json is neither on this machine nor in the Store"; return n; }
    try
    {
        foreach (var s in l3["SubAIMs"]?.AsArray().OfType<JsonObject>() ?? Enumerable.Empty<JsonObject>())
            if ((string?)(s["Identifier"]?["AIMInstID"] ?? s["AIMInstID"]) is { } a && !n.Aims.Any(x => (string?)x == a)) n.Aims.Add(a);
        foreach (var r in l3["ResourcePolicies"]?.AsArray().OfType<JsonObject>() ?? Enumerable.Empty<JsonObject>())
            n.Resources.Add($"{r["Name"]}: {r["Request"]?.ToJsonString().Trim('"')}");
        // THE MODULE AND ITS SUB-AIMS, each by its own L3: an Implementation for this machine, the Terms of the data each obtains, and the builds by processing unit.
        var os = RuntimeInformation.IsOSPlatform(OSPlatform.Windows) ? "Windows" : RuntimeInformation.IsOSPlatform(OSPlatform.Linux) ? "Linux" : "macOS";
        var arch = RuntimeInformation.OSArchitecture == Architecture.Arm64 ? "ARM64" : "x86-64";
        var gpuWanted = false;
        foreach (var a in n.Aims.Select(x => x!.ToString()).Append(module))
        {
            if (L3Of(a).L3 is not { } sub) { n.CanRun = false; n.Why = $"the L3 of {a} is neither on this machine nor in the Store"; continue; }
            var impls = sub["Implementations"]?.AsArray().OfType<JsonObject>().ToList() ?? new();
            if (impls.Count > 0 && !impls.Any(i => ((string?)i["OperatingSystem"] ?? os) == os && ((string?)i["Architecture"] ?? arch) == arch))
            { n.CanRun = false; n.Why = $"{a} has no Implementation for {os} {arch}"; }
            foreach (var s in sub["AccessSources"]?.AsArray().OfType<JsonObject>() ?? Enumerable.Empty<JsonObject>())
            {
                if ((string?)s["Accelerator"] is { } acc && !n.Accelerators.Any(x => (string?)x == $"{a}: {acc}")) n.Accelerators.Add($"{a}: {acc}");
                if ((string?)s["Terms"]?["Licence"] is { } lic && !n.Licences.Any(x => (string?)x == lic)) n.Licences.Add(lic);
            }
            foreach (var r in sub["ResourcePolicies"]?.AsArray().OfType<JsonObject>() ?? Enumerable.Empty<JsonObject>())
                if ((string?)r["Name"] == "GPU:Number" && r["Request"] is JsonValue v && v.TryGetValue<int>(out var want) && want >= 1) gpuWanted = true;
        }
        if (n.CanRun) n.Why = gpuWanted ? (gpu.Present ? $"yes - its speech recognition uses this machine's card ({gpu.Text})" : "yes - on the processor (no NVIDIA card)") : "yes";
    }
    catch (Exception ex) { n.CanRun = false; n.Why = "its L3 could not be read: " + ex.Message; }
    return n;
}

// The folder of a Remote package: the first one above this program that holds remote.json and the Host folder.
static string RemotePackageRoot(string from)
{
    for (var d = new DirectoryInfo(from); d is not null; d = d.Parent)
        if (File.Exists(Path.Combine(d.FullName, "remote.json")) && Directory.Exists(Path.Combine(d.FullName, "Host"))) return d.FullName;
    throw new InvalidOperationException("The Remote package is not complete (no remote.json and Host folder above " + from + ")");
}

static string RepositoryRoot(string from)
{
    for (var d = new DirectoryInfo(from); d is not null; d = d.Parent)
        if (Directory.Exists(Path.Combine(d.FullName, "AIMs", "AMDs")) && Directory.Exists(Path.Combine(d.FullName, "Apps"))) return d.FullName;
    throw new InvalidOperationException("Thalia is not inside the MPAI software folder (no AIMs\\AMDs and Apps above " + from + ")");
}

sealed class Needs
{
    public JsonArray Aims { get; } = new();
    public JsonArray Licences { get; } = new();
    public JsonArray Resources { get; } = new();
    public JsonArray Accelerators { get; } = new();
    public bool CanRun { get; set; } = true;
    public string Why { get; set; } = "";
}

static class Shared { public static Process? Mas, Ollama, Store; }

sealed record GpuInfo(bool Present, string Text);
static class Gpu
{
    public static GpuInfo Probe()
    {
        try
        {
            using var p = Process.Start(new ProcessStartInfo("nvidia-smi", "--query-gpu=name,compute_cap,memory.total --format=csv,noheader") { RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true })!;
            var line = p.StandardOutput.ReadLine(); p.WaitForExit(5000);
            return string.IsNullOrWhiteSpace(line) ? new(false, "no NVIDIA card") : new(true, line.Trim());
        }
        catch { return new(false, "no NVIDIA card"); }
    }
}

// ONE RUNNING APP: its processes, what it is doing, and where its client is.
sealed class Run(string key, string app, string where)
{
    public string Key { get; } = key; public string App { get; } = app; public string Where { get; } = where;
    public volatile string Phase = "starting";
    public volatile string? Url;
    public volatile string? Note;                // what the App's card says besides its state (N-72: who was emailed)
    public DateTime Started { get; } = DateTime.UtcNow;
    // THE CONFERENCE'S CHAIR (N-73): the person whose email convened it; a run with no chair's email is everybody's
    public bool MineFor(string email) => Given.GetValueOrDefault("ChairEmail") is not { Length: > 0 } chair || string.Equals(chair, email, StringComparison.OrdinalIgnoreCase);
    public volatile bool Paused;
    public Uri? Controller;                     // the local Controller of this App: where Thalia, as a User Agent, asks it to pause and resume
    public bool Cancelled { get; private set; }
    public bool Alive => !Cancelled && !Phase.StartsWith("failed", StringComparison.Ordinal);
    public ConcurrentQueue<string> Lines { get; } = new();
    private readonly List<(Process P, bool Keep)> processes = new();
    private readonly ConcurrentDictionary<Process, string> last = new();

    public Process Spawn(string name, string file, string arguments, string workDir, Dictionary<string, string>? env, bool keep = false)
    {
        var info = new ProcessStartInfo(file, arguments) { WorkingDirectory = workDir, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true };
        if (env is not null) foreach (var (k, v) in env) info.Environment[k] = v;
        var p = Process.Start(info) ?? throw new InvalidOperationException($"{name} could not be started");
        void Line(string? s) { if (s is null) return; last[p] = s; Lines.Enqueue($"[{name}] {s}"); while (Lines.Count > 2000) Lines.TryDequeue(out _); }
        p.OutputDataReceived += (_, e) => Line(e.Data);
        p.ErrorDataReceived  += (_, e) => Line(e.Data);
        p.BeginOutputReadLine(); p.BeginErrorReadLine();
        lock (processes) processes.Add((p, keep));
        return p;
    }

    public async Task<bool> WaitForAsync(Process p, string marker, TimeSpan limit)
    {
        var until = DateTime.UtcNow + limit;
        while (DateTime.UtcNow < until && !Cancelled)
        {
            if (Lines.Any(l => l.Contains(marker, StringComparison.Ordinal))) return true;
            if (p.HasExited) return false;
            await Task.Delay(500);
        }
        return false;
    }

    public string LastLine(Process p) => last.TryGetValue(p, out var s) ? s : (p.HasExited ? $"it ended (exit code {p.ExitCode})" : "no output");

    public Action? OnStop;
    public Dictionary<string, string> Given { get; } = new(StringComparer.OrdinalIgnoreCase);      // what the User said before Run (TEC: Guests, Hours, Mode)                       // an App whose processes are not this run's (TEC): what stops it

    public void Stop(string? why)
    {
        var first = !Cancelled;
        Cancelled = true;
        if (why is not null) Phase = why;
        if (first && OnStop is { } stop) _ = Task.Run(stop);
        lock (processes)
            foreach (var (p, keep) in processes)
                if (!keep) try { if (!p.HasExited) p.Kill(entireProcessTree: true); } catch { }
    }

    public JsonObject Json() => new() { ["key"] = Key, ["app"] = App, ["where"] = Where, ["phase"] = Phase, ["url"] = Url, ["controller"] = Controller?.ToString(), ["paused"] = Paused, ["share"] = Share(),
                                        ["note"] = Note, ["chair"] = Given.GetValueOrDefault("ChairName") is { Length: > 0 } cn ? cn : Given.GetValueOrDefault("ChairEmail"),
                                        ["chairEmail"] = Given.GetValueOrDefault("ChairEmail"), ["until"] = Given.GetValueOrDefault("Until") };

    // THE ADDRESS FOR THE GUESTS, as the App printed it (TEC: Run-Meeting.ps1 "the address, the same for everybody"): shown on the App's card for the organiser to send
    string? Share()
    {
        foreach (var l in Lines.Reverse())
        {
            var m = System.Text.RegularExpressions.Regex.Match(l, @"the address, the same for everybody: (https://\S+)");
            if (m.Success) return m.Groups[1].Value;
        }
        // the AVS: the address its Cloudflare tunnel or its Tailscale serve printed
        foreach (var l in Lines.Reverse())
        {
            if (!l.StartsWith("[tunnel]") && !l.StartsWith("[tailnet]")) continue;
            var m = System.Text.RegularExpressions.Regex.Match(l, @"https://\d{1,3}(\.\d{1,3}){3}:\d+|https://[a-z0-9-]+\.trycloudflare\.com|https://[a-z0-9.-]+\.ts\.net(:\d+)?/?");
            if (m.Success) return m.Value.TrimEnd('/') + "/";
        }
        return null;
    }

    // the processes this run started that still run (their windows are the App's own)
    public int[] Pids() { lock (processes) return processes.Where(x => { try { return !x.P.HasExited; } catch { return false; } }).Select(x => x.P.Id).ToArray(); }
}

static class NativeWindows
{
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
    public static void MinimiseForeground() { var w = GetForegroundWindow(); if (w != IntPtr.Zero) ShowWindow(w, 6); }   // SW_MINIMIZE
}
