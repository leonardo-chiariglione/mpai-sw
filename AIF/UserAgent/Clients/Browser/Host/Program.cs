// THE HOST OF THE BROWSER RCA.
//
//   /                   the client (Blazor WebAssembly) and its files
//   /avatar/...         the avatar page and its model, from AIF\UserAgent\Assets, adapted
//                       as they are served: the page was written for WebView2,
//                       and the file itself is left as it is
//   /mas/MPAI-MAS.orch  the client's own workflow, from AIF\UserAgent\Orchestration
//   /MPAI/AIFU/...      passed on to the MPAI-MAS Service
//
//   dotnet run --project AIF\UserAgent\Clients\Browser\Host -- --Service https://localhost:5005/ --Urls https://localhost:5010
//
// A Service on another machine listens beyond its loopback, and so requires a bearer
// token: this host adds it to what it passes on - the ServiceToken setting, or the
// MPAI_MAS_TOKEN environment variable the desktop client reads too.

// PUBLISHED, OR RUN FROM ITS BUILD (M3248 3.1). Published - the client's files in a
// wwwroot beside this program - it is a public server: its own folder its content
// root, whatever folder it is started from, and Production unless told otherwise.
// Run from its build, the client's files are served from the build output as
// static web assets, which ASP.NET does in Development: that is then the default.
var published = File.Exists(Path.Combine(AppContext.BaseDirectory, "wwwroot", "index.html"));
var builder = WebApplication.CreateBuilder(new WebApplicationOptions
{
    Args = args,
    ContentRootPath = published ? AppContext.BaseDirectory : null,
    EnvironmentName = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT") ?? (published ? Environments.Production : Environments.Development)
});
builder.WebHost.UseStaticWebAssets();
builder.WebHost.UseUrls(builder.Configuration["Urls"] ?? "https://localhost:5010");

var service = new Uri(builder.Configuration["Service"] ?? "https://localhost:5005/");
var serviceToken = builder.Configuration["ServiceToken"] is { Length: > 0 } configured ? configured
                 : Environment.GetEnvironmentVariable("MPAI_MAS_TOKEN") is { Length: > 0 } fromEnvironment ? fromEnvironment
                 : null;
var root    = RepositoryRoot(AppContext.BaseDirectory);
var assets  = Path.Combine(root, "AIF", "UserAgent", "Assets");
var masOrch = Path.Combine(root, "AIF", "UserAgent", "Orchestration", "MPAI-MAS.orch");

// THL WEB (MPAI-THL, 2026-12-04): --Thl true. This host serves the web application of THL Web to people on the internet. Each person signs in with their own email and password
// (the accounts of the Service) and everything done for them carries their session: without one only the account routes are passed on. The address of whoever asks is passed on
// (X-Forwarded-For), so the Service counts wrong passwords by the guesser. What is meant for a person at this machine (Test files, submissions to the Store) is not served.
// The Service should be run with "RequireSession": true. Off by default: the other uses of this host are unchanged.
var thl = string.Equals(builder.Configuration["Thl"], "true", StringComparison.OrdinalIgnoreCase);

var app = builder.Build();
// WHO USES THE SERVICE, when it is reached through a proxy whose own addresses are all a host sees:
// off unless Usage:Enabled in appsettings.json (UsageLog.cs). It sits before everything else.
var usage = UsageLog.Create(app.Configuration, root);
if (usage is not null)
{
    app.Use(usage.Invoke);
    app.MapGet("/MPAI/Usage", usage.Summary);
}
// WHAT A PUBLIC SITE SENDS (M3248 3.1): HTTPS only from now on; content types as
// declared; no referrer to other sites; framed by this origin (the avatar's page is)
// or by Thalia on this machine; the camera and the microphone for this origin alone.
if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
    app.Use(async (ctx, next) =>
    {
        var h = ctx.Response.Headers;
        h["X-Content-Type-Options"] = "nosniff";
        h["Referrer-Policy"] = "same-origin";
        // framed by this origin, or by Thalia on this same machine (it shows the App between its rail and its functions); no other site may frame it
        h["Content-Security-Policy"] = "frame-ancestors 'self' http://localhost:* http://127.0.0.1:*";
        h["Permissions-Policy"] = "camera=(self), microphone=(self)";
        await next();
    });
}
// _framework and the client's files are served by MapStaticAssets, the .NET 10 way,
// compression included; the older UseBlazorFrameworkFiles would compete with it.
app.UseStaticFiles();
if (File.Exists(Path.Combine(AppContext.BaseDirectory, $"{builder.Environment.ApplicationName}.staticwebassets.endpoints.json")))
    app.MapStaticAssets();

// THE UNITS OF A BROWSER (AIF\UserAgent\PhysicalLayer\Browser\mpai-units.js): one file for every page of an App, served from where it is in the repository, or, published, from units\ beside this program.
app.MapGet("/units/mpai-units.js", (HttpContext ctx) =>
{
    var inRepository = Path.Combine(root, "AIF", "UserAgent", "PhysicalLayer", "Browser", "mpai-units.js");
    var beside = Path.Combine(AppContext.BaseDirectory, "units", "mpai-units.js");
    var file = File.Exists(inRepository) ? inRepository : beside;
    ctx.Response.Headers.CacheControl = "no-store";
    return File.Exists(file) ? Results.File(file, "text/javascript") : Results.NotFound();
});

// THE AVATAR PAGE, AS A BROWSER NEEDS IT. Its model and lighting are fetched from
// here instead of WebView2's virtual host, and a few lines give it the
// chrome.webview messaging it listens to, carried by the browser's own
// postMessage from the page around it.
const string WebViewShim = """
<script>
  window.chrome = window.chrome || {};
  if (!window.chrome.webview) {
    window.chrome.webview = {
      addEventListener: (type, handler) => {
        if (type === 'message')
          window.addEventListener('message', e => {
            if (e.origin === window.location.origin || (e.source === window.parent && /^https?:\/\/(localhost|127\.0\.0\.1)(:\d+)?$/.test(e.origin))) handler({ data: e.data });
          });
      },
      postMessage: m => window.parent.postMessage(m, window.location.origin)
    };
  }
</script>
""";

// THE WORKFLOW OF AUDIO SCENE MANAGEMENT, which its page in the browser runs (Client\Asm), from the App's folder.
app.MapGet("/asm/ASM-VCI.orch", () =>
{
    var file = Path.Combine(root, "Apps", "CAE", "ASM", "ASM-VCI.orch");
    return File.Exists(file) ? Results.Content(File.ReadAllText(file), "text/plain; charset=utf-8") : Results.NotFound();
});

// THE WORKFLOW OF NEWSPAPER READING, which its page in the browser runs (Client\Npr), from the App's folder.
app.MapGet("/npr/MMC-NPR.orch", () =>
{
    var file = Path.Combine(root, "Apps", "MMC", "NPR", "MMC-NPR.orch");
    return File.Exists(file) ? Results.Content(File.ReadAllText(file), "text/plain; charset=utf-8") : Results.NotFound();
});

// THE WORKFLOW OF ADD EMOTION TO SPEECH, which its page in the browser runs (Client\Aes), from the App's folder.
app.MapGet("/aes/AES.orch", () =>
{
    var file = Path.Combine(root, "Apps", "CAE", "AES", "AES.orch");
    return File.Exists(file) ? Results.Content(File.ReadAllText(file), "text/plain; charset=utf-8") : Results.NotFound();
});

// THE WORKFLOW OF SPEAK MODEL WITH EMOTION, which its page in the browser runs (Client\Sme), from the App's folder.
app.MapGet("/sme/SME.orch", () =>
{
    var file = Path.Combine(root, "Apps", "CAE", "SME", "SME.orch");
    return File.Exists(file) ? Results.Content(File.ReadAllText(file), "text/plain; charset=utf-8") : Results.NotFound();
});

// THE WORKFLOW OF AUDIO RECORDING PRESERVATION, which its page in the browser runs (Client\Arp), from the App's folder.
app.MapGet("/arp/ARP.orch", () =>
{
    var file = Path.Combine(root, "Apps", "CAE", "ARP", "ARP.orch");
    return File.Exists(file) ? Results.Content(File.ReadAllText(file), "text/plain; charset=utf-8") : Results.NotFound();
});

// THE WORKFLOW OF TELEVISION MEDIA ANALYSIS, which its page in the browser runs (Client\Tma), from the App's folder.
app.MapGet("/tma/OSD-TMA.orch", () =>
{
    var file = Path.Combine(root, "Apps", "OSD", "TMA", "OSD-TMA.orch");
    return File.Exists(file) ? Results.Content(File.ReadAllText(file), "text/plain; charset=utf-8") : Results.NotFound();
});

// THE WORKFLOW OF ENHANCED AUDIOCONFERENCE EXPERIENCE, which its page in the browser runs (Client\Eae), from the App's folder.
app.MapGet("/eae/EAE.orch", () =>
{
    var file = Path.Combine(root, "Apps", "CAE", "EAE", "EAE.orch");
    return File.Exists(file) ? Results.Content(File.ReadAllText(file), "text/plain; charset=utf-8") : Results.NotFound();
});

app.MapGet("/avatar/cav-webview.html", async () =>
{
    var html = await File.ReadAllTextAsync(Path.Combine(assets, "cav-webview.html"));
    html = html.Replace("https://cavapp.local/", "/avatar/").Replace("https://mpaiunits.local/", "/units/");
    var head = html.IndexOf("<head>", StringComparison.OrdinalIgnoreCase);
    html = head >= 0 ? html.Insert(head + "<head>".Length, "\n" + WebViewShim) : WebViewShim + html;
    return Results.Content(html, "text/html; charset=utf-8");
});

var avatarFiles = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
{
    ["cav-avatar.glb"] = "model/gltf-binary",
    ["studio.hdr"]     = "application/octet-stream"
};
// The page that plays the video of a Basic AudioVisual Object on the stage (the client shows it in a frame).
app.MapGet("/avatar/stage-video.html", async () =>
{
    var html = (await File.ReadAllTextAsync(Path.Combine(assets, "stage-video.html"))).Replace("https://mpaiunits.local/", "/units/");
    return Results.Content(html, "text/html; charset=utf-8");
});

app.MapGet("/avatar/{file}", (string file) =>
    avatarFiles.TryGetValue(file, out var type) && File.Exists(Path.Combine(assets, file))
        ? Results.File(Path.Combine(assets, file), type)
        : Results.NotFound());

// THE PICTURES OF TEST (2026-11-27: the search for a file starts from the test folders). A browser's file window cannot be told where to start, so the client lists the folders here,
// and (2026-12-05: no folder outside the repository is opened) the browser's own window is not offered beside the list. Listed to a person on this same machine, and in THL Web to a
// person signed in; only below Test, and only pictures (and WAV files, for speech).
// 2026-11-30: all of Test - Test\App\<App> holds the files to try each App with (the choosing starts there), Test\Data the rest - and WAV files too, for the Apps
// that take speech from a file (AES, SME, SRS).
var testData = Path.Combine(root, "Test");
string[] pictureTypes = [".jpg", ".jpeg", ".png", ".bmp", ".gif"];
string[] audioTypes = [".wav"];
string[] TypesOf(string? kind) => kind == "audio" ? audioTypes : pictureTypes;
string? InTestData(string? relative)
{
    var full = Path.GetFullPath(Path.Combine(testData, (relative ?? "").Replace('/', Path.DirectorySeparatorChar)));
    return full.Equals(testData, StringComparison.OrdinalIgnoreCase) || full.StartsWith(testData + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) ? full : null;
}
bool Local(HttpContext ctx) => !thl && ctx.Connection.RemoteIpAddress is { } ip && System.Net.IPAddress.IsLoopback(ip);   // THL Web: behind a front program every caller looks local
// THL Web is reached from other machines: Test\App, the newspaper pages and the speech of Test\Data are shown, nothing else of Test (reports, results, recordings)
Func<HttpContext, Task<bool>>? signedIn = null;                          // given by ThlWeb.Map, below
// AMQ's pictures by subject (2026-12-07). Not shown: the photographs of persons by name, of the faces of the research set and of the single expressions.
string[] pictureGroups = ["Data/Images/Animals", "Data/Images/Landscapes", "Data/Images/Landscapes-public-domain", "Data/Images/Monuments", "Data/Images/People"];
string[] shown = ["App", "Data/Newspapers", "Data/Speech", .. pictureGroups];
string Rel(string p) => Path.GetRelativePath(testData, p).Replace(Path.DirectorySeparatorChar, '/');
bool Holds(string rel) => !thl || shown.Any(s => rel.Equals(s, StringComparison.OrdinalIgnoreCase) || rel.StartsWith(s + "/", StringComparison.OrdinalIgnoreCase));   // its files are shown
bool Leads(string rel) => Holds(rel) || rel == "." || shown.Any(s => s.StartsWith(rel + "/", StringComparison.OrdinalIgnoreCase));                                   // it is walked through
async Task<bool> May(HttpContext ctx) => thl ? signedIn is not null && await signedIn(ctx) : Local(ctx);
app.MapGet("/testdata/list", async Task<IResult> (string? dir, string? kind, HttpContext ctx) =>
{
    if (!await May(ctx) || !Directory.Exists(testData) || InTestData(dir) is not { } full || !Directory.Exists(full) || !Leads(Rel(full))) return Results.NotFound();
    var folders = Directory.GetDirectories(full).Select(Rel).Where(Leads).OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToArray();
    var types = TypesOf(kind);
    var files = !Holds(Rel(full)) ? [] : Directory.GetFiles(full).Where(f => types.Contains(Path.GetExtension(f).ToLowerInvariant())).Select(Rel).OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToArray();
    var here = Rel(full);
    return Results.Json(new { dir = here == "." ? "" : here, folders, files });
});
// The table of pictures to ask about: the App's own, then each group of Test\Data\Images, one row a subject.
app.MapGet("/testdata/pictures", async Task<IResult> (HttpContext ctx) =>
{
    if (!await May(ctx)) return Results.NotFound();
    var rows = new List<object>();
    void Add(string group, string subject, string dir)
    {
        var files = Directory.GetFiles(dir).Where(f => pictureTypes.Contains(Path.GetExtension(f).ToLowerInvariant())).Select(Rel).OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToArray();
        if (files.Length > 0) rows.Add(new { group, subject, files });
    }
    if (InTestData("App/AMQ") is { } own && Directory.Exists(own)) Add("Examples", "", own);
    foreach (var g in pictureGroups)
        if (InTestData(g) is { } full && Directory.Exists(full))
            foreach (var subject in Directory.GetDirectories(full).OrderBy(n => n, StringComparer.OrdinalIgnoreCase))
                Add(g[(g.LastIndexOf('/') + 1)..].Replace("-public-domain", " (public domain)"), Path.GetFileName(subject).Replace('-', ' '), subject);
    return Results.Json(rows);
});
app.MapGet("/testdata/file",async Task<IResult> (string path, HttpContext ctx) =>
    await May(ctx) && InTestData(path) is { } full && File.Exists(full) && Holds(Rel(Path.GetDirectoryName(full)!)) && (pictureTypes.Contains(Path.GetExtension(full).ToLowerInvariant()) || audioTypes.Contains(Path.GetExtension(full).ToLowerInvariant()))
        ? Results.File(full, "application/octet-stream", Path.GetFileName(full))
        : Results.NotFound());

// NEVER FROM THE BROWSER'S CACHE: a workflow changed on disk is the one run
// next, not a copy the browser kept (it did, and ran the old one).
app.MapGet("/mas/MPAI-MAS.orch", (HttpContext ctx) =>
{
    ctx.Response.Headers.CacheControl = "no-cache";
    return File.Exists(masOrch) ? Results.File(masOrch, "text/plain; charset=utf-8") : Results.NotFound();
});

// THE SERVICE, THROUGH THIS ORIGIN. A Service on this machine's loopback is
// accepted as it is; one reached over a network presents a certificate this
// machine trusts (M3248 3.1).
var forward = new HttpClient(new HttpClientHandler
{
    ServerCertificateCustomValidationCallback = Mpai.Rca.ServiceCertificates.Validator(service)
})
{ BaseAddress = service, Timeout = TimeSpan.FromMinutes(3) };

// The session of the person signed in to the Service (N-74): read again only when Thalia has rewritten its file.
var sessionFile = Environment.GetEnvironmentVariable("MPAI_MAS_SESSION_FILE") is { Length: > 0 } sf ? sf : null;
string? sessionText = null; var sessionAt = DateTime.MinValue;
string? SessionNow()
{
    if (sessionFile is null) return null;
    try
    {
        if (!File.Exists(sessionFile)) return null;
        var at = File.GetLastWriteTimeUtc(sessionFile);
        if (at != sessionAt) { sessionText = File.ReadAllText(sessionFile).Trim(); sessionAt = at; }
        return string.IsNullOrEmpty(sessionText) ? null : sessionText;
    }
    catch (IOException) { return sessionText; }
}

app.Map("/MPAI/AIFU/{**rest}", async (HttpContext http) =>
{
    // THL WEB: nothing is done for nobody. The account routes are how a session is obtained; everything else needs one (the Service says whether it is good).
    // The session is the one in the person's cookie (ThlWeb.cs): the App client in the page needs to know nothing of it.
    var cookieSession = thl && http.Request.Cookies[ThlWeb.SessionCookie] is { Length: > 0 } c ? c : null;
    if (cookieSession is not null && !ThlWeb.FromThisSite(http.Request)) { http.Response.StatusCode = StatusCodes.Status403Forbidden; return; }
    var rest = (http.Request.RouteValues["rest"] as string) ?? "";
    // (and the description of the Apps - their list, icons and Workflows - which a page asks for as pictures and files, with no header of ours)
    var describesApps = HttpMethods.IsGet(http.Request.Method) && (rest.Equals("Apps", StringComparison.OrdinalIgnoreCase) || rest.StartsWith("Apps/", StringComparison.OrdinalIgnoreCase));
    // (and the count of the clients now present, and a page saying it is closing)
    var counts = (HttpMethods.IsGet(http.Request.Method) && rest.Equals("Status", StringComparison.OrdinalIgnoreCase)) || rest.Equals("Leave", StringComparison.OrdinalIgnoreCase);
    if (thl && !describesApps && !counts && !rest.StartsWith("Account/", StringComparison.OrdinalIgnoreCase) && http.Request.Headers["MPAI-Session"].ToString().Length == 0 && cookieSession is null)
    {
        http.Response.StatusCode = StatusCodes.Status401Unauthorized;
        await http.Response.WriteAsJsonAsync(new Dictionary<string, object> { ["Ok"] = false, ["Message"] = "Sign in with your email and password first." });
        return;
    }
    var target = new Uri(service, http.Request.Path.Value!.TrimStart('/') + http.Request.QueryString);
    using var request = new HttpRequestMessage(new HttpMethod(http.Request.Method), target);

    if (http.Request.ContentLength is > 0 || http.Request.Headers.ContainsKey("Transfer-Encoding"))
    {
        var body = new MemoryStream();
        await http.Request.Body.CopyToAsync(body);
        body.Position = 0;
        // THL WEB: a capture the page holds as a mark (EAE) is given to the Module with its audio, which is kept here (SceneKept.cs)
        if (cookieSession is not null && HttpMethods.IsPost(http.Request.Method) && SceneKept.TakesCapture(rest))
        {
            var given = System.Text.Encoding.UTF8.GetString(body.ToArray());
            var whole = SceneKept.Restore(cookieSession, given);
            if (whole is null) { http.Response.StatusCode = StatusCodes.Status422UnprocessableEntity; return; }
            if (!ReferenceEquals(whole, given)) { SceneKept.Gave(cookieSession, rest); body = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(whole)); }
        }
        request.Content = new StreamContent(body);
        if (http.Request.ContentType is { } contentType)
            request.Content.Headers.TryAddWithoutValidation("Content-Type", contentType);
    }
    else if (http.Request.Method is "POST" or "PUT")
    {
        request.Content = new ByteArrayContent(Array.Empty<byte>());
    }
    // THL WEB: who asks, as seen here (what the caller itself says in this header is not passed on). Behind a front program of this machine, what that program says of its caller.
    if (thl && ThlWeb.Caller(http) is { } caller)
        request.Headers.TryAddWithoutValidation("X-Forwarded-For", caller);
    if (http.Request.Headers.TryGetValue("MPAI-Client", out var clientId))
        request.Headers.TryAddWithoutValidation("MPAI-Client", clientId.ToString());
    // THE PERSON SIGNED IN (N-74, 2026-12-04): the session Thalia holds for the person, in the file Thalia names (MPAI_MAS_SESSION_FILE) and rewrites when it signs in again;
    // what the browser sent otherwise. A host started without it sends none, as before.
    if (SessionNow() is { } personSession)
        request.Headers.TryAddWithoutValidation("MPAI-Session", personSession);
    else if (http.Request.Headers.TryGetValue("MPAI-Session", out var sentSession))
        request.Headers.TryAddWithoutValidation("MPAI-Session", sentSession.ToString());
    else if (cookieSession is not null)
        request.Headers.TryAddWithoutValidation("MPAI-Session", cookieSession);
    // The Service's token, where this host has one; otherwise what the browser sent.
    if (serviceToken is not null)
        request.Headers.TryAddWithoutValidation("Authorization", "Bearer " + serviceToken);
    else if (http.Request.Headers.Authorization.Count > 0)
        request.Headers.TryAddWithoutValidation("Authorization", http.Request.Headers.Authorization.ToString());

    HttpResponseMessage answered;
    try { answered = await forward.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, http.RequestAborted); }
    catch (HttpRequestException)          // the Service is loading its Models, or stopped: said, in words (2027-01-02: without THL Web too; the page waits for a Service that is loading)
    {
        if (ServiceStart.Loading(service.Port)) http.Response.Headers["MPAI-Loading"] = "true";
        http.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
        await http.Response.WriteAsJsonAsync(new Dictionary<string, object> { ["Ok"] = false, ["Message"] = ServiceStart.Loading(service.Port) ? "Thalia is loading its Models: it answers in a minute or two." : "The service does not answer now: try again in a few minutes." });
        return;
    }
    using var response = answered;
    http.Response.StatusCode = (int)response.StatusCode;
    if (response.Content.Headers.ContentType is { } type)
        http.Response.ContentType = type.ToString();
    // THL WEB: a scene goes to the page without its audio, which is kept here (SceneKept.cs).
    if (cookieSession is not null && HttpMethods.IsGet(http.Request.Method) && response.StatusCode == System.Net.HttpStatusCode.OK
        && response.Content.Headers.ContentType?.MediaType == "application/json" && (SceneKept.Carries("/" + rest) || SceneKept.CarriesVoices(cookieSession, rest)))
    {
        var slim = SceneKept.Slim(cookieSession, await response.Content.ReadAsByteArrayAsync(http.RequestAborted));
        http.Response.ContentLength = slim.Length;
        await http.Response.Body.WriteAsync(slim, http.RequestAborted);
        return;
    }
    await response.Content.CopyToAsync(http.Response.Body, http.RequestAborted);
});

// THE MAS APP'S DESKTOP (what the page shows around the Apps), through this origin.
//
//   /mas/wallpaper       the picture behind the icons: the Wallpaper setting, else
//                           %LOCALAPPDATA%\MPAI\MAS\wallpaper.(jpg|png); none if there is none
//   /mas/status          whether the Service and the MPAI Store answer
//   /mas/store/{...}     a GET passed on to the MPAI Store (the Store setting, default
//                           http://127.0.0.1:5020/): what the Store has approved, read from the page
var storeUri = new Uri((builder.Configuration["Store"] ?? "http://127.0.0.1:5020/").TrimEnd('/') + "/");
var storeHttp = new HttpClient { BaseAddress = storeUri, Timeout = TimeSpan.FromSeconds(10) };

string? WallpaperFile()
{
    if (builder.Configuration["Wallpaper"] is { Length: > 0 } configured && File.Exists(configured)) return configured;
    var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MPAI", "MAS");
    return new[] { "wallpaper.jpg", "wallpaper.png" }.Select(f => Path.Combine(folder, f)).FirstOrDefault(File.Exists);
}

app.MapGet("/mas/wallpaper", (HttpContext ctx) =>
{
    ctx.Response.Headers.CacheControl = "no-cache";
    return WallpaperFile() is { } file
        ? Results.File(file, file.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ? "image/png" : "image/jpeg")
        : Results.NotFound();
});

app.MapGet("/mas/status", async () =>
{
    async Task<bool> Answers(HttpClient client, string path)
    {
        try { using var r = await client.GetAsync(path); return r.IsSuccessStatusCode; }
        catch { return false; }
    }
    var serviceUp = await Answers(forward, "MPAI/AIFU/Status");
    var storeUp = await Answers(storeHttp, "MPAI/Store/L3");
    return Results.Json(new { service = serviceUp, store = storeUp });
});

// A SUBMISSION to the Store, passed on with the two headers the Store knows (the administrator key; an Implementer's signature).
app.MapPost("/mas/store/L3", async (HttpContext http) =>
{
    if (thl) { http.Response.StatusCode = StatusCodes.Status404NotFound; return; }
    try
    {
        using var body = new MemoryStream();
        await http.Request.Body.CopyToAsync(body);
        body.Position = 0;
        using var request = new HttpRequestMessage(HttpMethod.Post, "MPAI/Store/L3") { Content = new StreamContent(body) };
        request.Content.Headers.TryAddWithoutValidation("Content-Type", "application/json");
        foreach (var h in new[] { "MPAI-Admin", "MPAI-Signature" })
            if (http.Request.Headers.TryGetValue(h, out var v)) request.Headers.TryAddWithoutValidation(h, v.ToString());
        using var response = await storeHttp.SendAsync(request, http.RequestAborted);
        http.Response.StatusCode = (int)response.StatusCode;
        http.Response.ContentType = "application/json";
        await response.Content.CopyToAsync(http.Response.Body, http.RequestAborted);
    }
    catch (HttpRequestException)
    {
        http.Response.StatusCode = StatusCodes.Status502BadGateway;
        await http.Response.WriteAsync("The MPAI Store does not answer.");
    }
});

app.MapGet("/mas/store/{**rest}", async (string rest, HttpContext http) =>
{
    // THL WEB: the Store of this machine is not reached from the internet through this host (2026-12-04).
    if (thl) { http.Response.StatusCode = StatusCodes.Status404NotFound; return; }
    try
    {
        using var response = await storeHttp.GetAsync("MPAI/Store/" + rest + http.Request.QueryString, http.RequestAborted);
        http.Response.StatusCode = (int)response.StatusCode;
        if (response.Content.Headers.ContentType is { } type) http.Response.ContentType = type.ToString();
        await response.Content.CopyToAsync(http.Response.Body, http.RequestAborted);
    }
    catch (HttpRequestException)
    {
        http.Response.StatusCode = StatusCodes.Status502BadGateway;
        await http.Response.WriteAsync("The MPAI Store does not answer.");
    }
});

// THL WEB: Thalia's own screen, and what it asks (ThlWeb.cs); the App client is at /app/{id}, shown on that screen's stage.
if (thl) signedIn = ThlWeb.Map(app, root, forward, serviceToken);

app.MapFallbackToFile("index.html");

Console.WriteLine($"=== MPAI-MAS browser client ===");
Console.WriteLine($"  Open:     {builder.Configuration["Urls"] ?? "https://localhost:5010"}");
Console.WriteLine($"  Service:  {service}{(serviceToken is null ? "" : " (with its bearer token)")}");
Console.WriteLine($"  Store:    {storeUri}");
Console.WriteLine($"  Assets:   {assets}");
if (thl) Console.WriteLine("  THL Web:  sign-in required; run the Service with \"RequireSession\": true");
app.Run();

// The repository root is the first folder above this program holding AIF\UserAgent\Assets.
static string RepositoryRoot(string from)
{
    for (var dir = new DirectoryInfo(from); dir is not null; dir = dir.Parent)
        if (File.Exists(Path.Combine(dir.FullName, "AIF", "UserAgent", "Assets", "cav-webview.html")))
            return dir.FullName;
    throw new DirectoryNotFoundException($"No AIF\\UserAgent\\Assets\\cav-webview.html above {from}.");
}
