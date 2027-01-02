// THL WEB SHOWS THALIA'S OWN SCREEN (MPAI-THL, 2026-12-04). The four Profiles of Thalia have one interface: the page is AllApps\THL\Core\wwwroot\launcher.html, the one the
// installed Thalia shows, and it is not copied or redrawn here. THL Web differs in what it offers: the Apps of MPAI as a Service only - no "This machine", no "MPAI Store".
// This file answers, for a browser on the internet, the requests that page makes of its program. Nothing is kept on this machine for a person: the session, the choices and
// the person's details are in cookies of the person's browser; the runs are remembered only while this host runs. The accounts are the Service's.

using System.Collections.Concurrent;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.Extensions.FileProviders;

static class ThlWeb
{
    public const string SessionCookie = "thl_session";
    private static readonly SemaphoreSlim Rendering = new(1, 1);
    private const string EmailCookie = "thl_email", ProfileCookie = "thl_profile", PrefsCookie = "thl_prefs";
    // THE APPS OF MPAI AS A SERVICE THAT A BROWSER DOES NOT RUN YET: their client is a window or a program of their own (AllApps\THL\Core\OwnClients.cs). They are in the table, as in
    // every Thalia, and their card says so. CAO is the CAV taxi: its client is the MMM world, which a browser opens.
    private static readonly string[] NotYet = ["CAS", "LTP", "AUA"];
    // THE AVATAR APPS (2026-12-20): the Avatar Conference Server and the Avatar Conference App run in a browser through the conference server this host starts (AbvConference.cs)
    private static readonly string[] AbvApps = ["AVS", "VCA"];
    private static readonly string[] AlsoListed = [.. NotYet, "CAO", .. AbvApps];

    private static readonly string[] PrefKeys = ["season", "side", "welcomeHidden", "micLabel", "camLabel", "screenLabel"];

    private sealed class Person
    {
        public string? Email;                                                  // whose session this is, as the Service says
        public ConcurrentDictionary<string, string?> Runs { get; } = new();    // App -> null while it runs, or why it did not start
        public DateTime Seen = DateTime.MinValue;                             // when the Service last accepted the session
        public (DateTime At, int Status, JsonObject Body) Conference;
    }
    private static readonly ConcurrentDictionary<string, Person> People = new();

    // A request that changes something, made with the cookie, is answered only if it comes from this site's own pages.
    public static bool FromThisSite(HttpRequest req) =>
        HttpMethods.IsGet(req.Method) || HttpMethods.IsHead(req.Method) || req.Headers.Origin.ToString() is not { Length: > 0 } origin ||
        (Uri.TryCreate(origin, UriKind.Absolute, out var o) && string.Equals(o.Authority, req.Host.Value, StringComparison.OrdinalIgnoreCase));

    public static Func<HttpContext, Task<bool>> Map(WebApplication app, string root, HttpClient service, string? serviceToken)
    {
        var screen = Path.Combine(root, "AllApps", "THL", "Core", "wwwroot");
        var seasons = Path.Combine(root, "Access", "THL", "seasons");
        app.UseStaticFiles(new StaticFileOptions { FileProvider = new PhysicalFileProvider(screen) });
        if (Directory.Exists(seasons))
            app.UseStaticFiles(new StaticFileOptions { FileProvider = new PhysicalFileProvider(seasons), RequestPath = "/seasons" });
        app.Use(async (ctx, next) =>
        {
            if (ctx.Request.Path.StartsWithSegments("/api") && !FromThisSite(ctx.Request)) { ctx.Response.StatusCode = 403; return; }
            if (ctx.Request.Path.StartsWithSegments("/api")) ctx.Response.Headers.CacheControl = "no-store";
            await next();
        });

        app.MapGet("/", (HttpContext ctx) => { ctx.Response.Headers.CacheControl = "no-store"; return Results.File(Path.Combine(screen, "launcher.html"), "text/html; charset=utf-8"); });
        app.MapGet("/mpai-units.js", (HttpContext ctx) =>
        {
            var inRepository = Path.Combine(root, "AIF", "UserAgent", "PhysicalLayer", "Browser", "mpai-units.js");
            var file = File.Exists(inRepository) ? inRepository : Path.Combine(AppContext.BaseDirectory, "units", "mpai-units.js");
            ctx.Response.Headers.CacheControl = "no-store";
            return File.Exists(file) ? Results.File(file, "text/javascript") : Results.NotFound();
        });

        // ---- the Service ----------------------------------------------------------------------------------------------------------------------------
        async Task<(int Status, JsonNode? Body)> Ask(HttpContext ctx, HttpMethod method, string route, JsonObject? given = null, string? session = null)
        {
            using var request = new HttpRequestMessage(method, "MPAI/AIFU/" + route);
            if (given is not null) request.Content = new StringContent(given.ToJsonString(), Encoding.UTF8, "application/json");
            else if (method == HttpMethod.Post) request.Content = new ByteArrayContent([]);
            if (session is not null) request.Headers.TryAddWithoutValidation("MPAI-Session", session);
            if (serviceToken is not null) request.Headers.TryAddWithoutValidation("Authorization", "Bearer " + serviceToken);
            if (Caller(ctx) is { } caller) request.Headers.TryAddWithoutValidation("X-Forwarded-For", caller);   // who asks: the Service counts wrong passwords by the guesser
            try
            {
                using var answer = await service.SendAsync(request);
                JsonNode? body = null;
                try { body = JsonNode.Parse(await answer.Content.ReadAsStringAsync()); } catch (System.Text.Json.JsonException) { }
                return ((int)answer.StatusCode, body);
            }
            catch (Exception e) when (e is HttpRequestException or TaskCanceledException) { return (0, null); }
        }
        string Said((int Status, JsonNode? Body) r, string otherwise) =>
            r.Status == 0 && ServiceStart.Loading(service.BaseAddress!.Port) ? "Thalia has just been started and is loading its Models: try again in a minute." : r.Status == 0 ? "The service does not answer now: try again in a few minutes." : (string?)(r.Body as JsonObject)?["Message"] ?? otherwise;

        // ---- the person -----------------------------------------------------------------------------------------------------------------------------
        static string? Session(HttpContext ctx) => ctx.Request.Cookies[SessionCookie] is { Length: > 0 } t ? t : null;
        static CookieOptions Kept(bool secret = true, bool lasting = true) => new()
            { HttpOnly = secret, Secure = true, SameSite = SameSiteMode.Strict, Path = "/", IsEssential = true, Expires = lasting ? DateTimeOffset.UtcNow.AddYears(1) : null };
        static void Forget(HttpContext ctx)
        {
            if (Session(ctx) is { } t) People.TryRemove(t, out _);
            ctx.Response.Cookies.Delete(SessionCookie, Kept(lasting: false));
        }
        // The session of a request, if the Service still accepts it (asked again after a minute). A Service that does not answer leaves it alone.
        async Task<(string Token, Person Person)?> SignedIn(HttpContext ctx)
        {
            if (Session(ctx) is not { } token) return null;
            var person = People.GetOrAdd(token, _ => new Person());
            if (DateTime.UtcNow - person.Seen > TimeSpan.FromMinutes(1))
            {
                var r = await Ask(ctx, HttpMethod.Get, "Private", session: token);
                if (r.Status == 401) { Forget(ctx); return null; }
                if (r.Status == 200) { person.Seen = DateTime.UtcNow; person.Email = (string?)(r.Body as JsonObject)?["Email"] ?? person.Email; }
            }
            return (token, person);
        }
        static JsonObject Cookie(HttpContext ctx, string name)
        {
            try { return ctx.Request.Cookies[name] is { Length: > 0 } text ? JsonNode.Parse(text) as JsonObject ?? new JsonObject() : new JsonObject(); }
            catch (System.Text.Json.JsonException) { return new JsonObject(); }
        }
        static async Task<JsonObject> Given(HttpContext ctx)
        {
            if (!ctx.Request.HasJsonContentType()) return new JsonObject();
            try { return await JsonNode.ParseAsync(ctx.Request.Body) as JsonObject ?? new JsonObject(); }
            catch (System.Text.Json.JsonException) { return new JsonObject(); }
        }
        // THE PERSON'S NAME AND ORGANISATION ARE KEPT BY THALIA WITH THE ACCOUNT (2026-12-29: kept only in the browser, a person who had registered was told to register): in
        // Support\THL-Web\profiles, one file for each email the Service has confirmed. Without a sign-in, those given in this browser; another person's are never given.
        string? ProfileFile(HttpContext ctx) => Session(ctx) is { } t && People.TryGetValue(t, out var person) && person.Email is { Length: > 0 } mail
            ? Path.Combine(root, "Support", "THL-Web", "profiles", Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(mail.ToLowerInvariant()))) + ".json") : null;
        static void Keep(string file, JsonObject p) { Directory.CreateDirectory(Path.GetDirectoryName(file)!); File.WriteAllText(file, p.ToJsonString()); }
        JsonObject ProfileOf(HttpContext ctx)
        {
            var email = ctx.Request.Cookies[EmailCookie] ?? "";
            var file = ProfileFile(ctx);
            if (file is not null)
            {
                if (Session(ctx) is { } t && People.TryGetValue(t, out var person)) email = person.Email!;
                if (File.Exists(file)) try { if (JsonNode.Parse(File.ReadAllText(file)) is JsonObject kept) return kept; } catch (System.Text.Json.JsonException) { }
            }
            var p = Cookie(ctx, ProfileCookie);
            if (!string.Equals((string?)p["email"], email, StringComparison.OrdinalIgnoreCase)) p = new JsonObject { ["email"] = email };
            else if (file is not null && Registered(p)) Keep(file, p);      // given in this browser before: Thalia keeps it from now on
            return p;
        }
        static bool Registered(JsonObject p) => (string?)p["first"] is { Length: > 0 } && (string?)p["last"] is { Length: > 0 };

        // ---- the Apps of MPAI as a Service, as their folders describe them ------------------------------------------------------------------------------
        var described = new ConcurrentDictionary<string, JsonObject>();
        JsonObject Described(string id) => described.GetOrAdd(id, key =>
        {
            var apps = Path.Combine(root, "Apps");
            if (key.Length == 0 || !key.All(char.IsLetterOrDigit) || !Directory.Exists(apps)) return new JsonObject();
            foreach (var folder in Directory.GetDirectories(apps))
            {
                var file = Path.Combine(folder, key, "app.json");
                if (File.Exists(file)) try { return JsonNode.Parse(File.ReadAllText(file)) as JsonObject ?? new JsonObject(); } catch (System.Text.Json.JsonException) { }
            }
            return new JsonObject();
        });

        // ---- the MMM Conference (the desktop of MPAI as a Service creates it) --------------------------------------------------------------------------
        async Task<(int Status, JsonObject Body)> Conference(HttpContext ctx, string token, Person person)
        {
            if (DateTime.UtcNow - person.Conference.At < TimeSpan.FromSeconds(5)) return (person.Conference.Status, person.Conference.Body);
            var r = await Ask(ctx, HttpMethod.Get, "Conference", session: token);
            person.Conference = (DateTime.UtcNow, r.Status, r.Body as JsonObject ?? new JsonObject());
            return (person.Conference.Status, person.Conference.Body);
        }
        static JsonObject RunJson(string id, string phase, string? url) => new() { ["key"] = "mas:" + id, ["app"] = id, ["where"] = "mas", ["phase"] = phase, ["url"] = url, ["paused"] = false, ["mine"] = true };
        async Task<JsonArray> Runs(HttpContext ctx, string token, Person person, bool conference)
        {
            var runs = new JsonArray();
            foreach (var (id, failed) in person.Runs)
            {
                if (AbvApps.Contains(id))
                {
                    if (failed is null && !AbvConference.Running) { person.Runs.TryRemove(id, out _); continue; }      // the conference has been closed: the App is not running any more
                    var pr = ProfileOf(ctx); var who = $"{(string?)pr["first"]} {(string?)pr["last"]}".Trim();
                    var run = RunJson(id, failed ?? "running", failed is null ? AbvConference.Page(who, (string?)pr["organisation"] ?? "", id == "AVS") : null);
                    if (id == "AVS") run["mine"] = person.Email is not null && person.Email == AbvConference.OrganiserEmail;
                    runs.Add((JsonNode)run);
                }
                else if (id != "TEC") runs.Add((JsonNode)RunJson(id, failed ?? "running", failed is null ? "/app/" + Uri.EscapeDataString(id) : null));
            }
            if (!conference) return runs;
            var (status, now) = await Conference(ctx, token, person);
            var state = status == 200 ? (string?)now["State"] : null;
            if (state is "starting" or "running")
            {
                var run = RunJson("TEC", state == "running" ? "running" : "the conference is being created (the world takes a few minutes)", null);
                run["mine"] = (bool?)now["Yours"] == true;
                run["chair"] = (string?)now["ChairName"] is { Length: > 0 } n ? n : (string?)now["ChairEmail"];
                run["until"] = (string?)now["Until"];
                run["share"] = (string?)now["Address"];
                var note = (now["Mailed"] as JsonArray) is { Count: > 0 } m ? "Emailed by MPAI as a Service: " + string.Join(", ", m.Select(x => (string?)x)) : "";
                if ((string?)now["MailProblem"] is { Length: > 0 } problem) note = note.Length > 0 ? note + ". " + problem : problem;
                if (note.Length > 0) run["note"] = note;
                runs.Add((JsonNode)run);
            }
            else if (person.Runs.TryGetValue("TEC", out var why) && why is not null) runs.Add((JsonNode)RunJson("TEC", why, null));
            return runs;
        }

        // ---- what the page asks ------------------------------------------------------------------------------------------------------------------------
        // RETURN TO WINDOWS, FOR A PERSON AT THIS MACHINE (2026-12-10): the page opened from localhost fills this machine's screen, so it can be hidden as the desktop Thalia can.
        app.MapPost("/api/windows", (HttpContext ctx) =>
        {
            if (!Here(ctx)) return Results.NotFound();
            if (OperatingSystem.IsWindows()) { var w = GetForegroundWindow(); if (w != IntPtr.Zero) ShowWindow(w, 6); }   // SW_MINIMIZE
            return Results.Ok();
        });

        // WHICH THALIA THIS IS (2027-01-01, the user met an old page with a new server: "this is cryptic"): this program and the page it gives. A page that finds another than it began with says so.
        var launcher = Path.Combine(screen, "launcher.html");
        (DateTime At, string Text) version = default;
        string Version()
        {
            var at = File.GetLastWriteTimeUtc(launcher);
            if (version.Text is null || version.At != at)
                version = (at, typeof(ThlWeb).Module.ModuleVersionId.ToString("N")[..12] + Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(launcher)))[..12]);
            return version.Text;
        }
        app.MapGet("/api/catalogue", async Task<IResult> (HttpContext ctx) =>
        {
            var who = await SignedIn(ctx);
            var items = new JsonArray();
            var running = new JsonArray();
            string? problem = null;
            if (who is { } w)
            {
                var r = await Ask(ctx, HttpMethod.Get, "Apps", session: w.Token);
                if (r.Status == 200 && r.Body is JsonArray list)
                {
                    foreach (var a in list.OfType<JsonObject>())
                    {
                        if ((string?)a["id"] is not { } id || id is "TEC" or "CAO") continue;      // ONE ENTRY (2026-12-09, the user): MMM Life; the taxi rank and the meeting are reached by command inside it
                        var d = Described(id);
                        items.Add((JsonNode)new JsonObject
                        {
                            ["id"] = id, ["name"] = (string?)a["name"] ?? id, ["description"] = (string?)a["description"] ?? "", ["where"] = "mas",
                            ["module"] = (string?)d["Module"], ["icon"] = "/api/icon/mas/" + Uri.EscapeDataString(id), ["warning"] = (string?)d["Warning"]
                        });
                    }
                    // MY MMM LIFE (2026-12-05): its client is the MMM world, which this machine starts at the press; for the MMM Manager only (the apartment is the Manager's)
                    // BUSINESS MEETING (2026-12-16, "MMM meeting"): the first of the Metaverse Apps that replace it; every registered person sees it (the MMM Chair creates the meeting, the others take part)
                    // MMM LIFE is offered again (2026-12-16, the user: "add MMM life to the Metaverse Apps"; it had been taken out until tested): every person has a home now
                    // MMM SHOW (2026-12-16, the user: "make that the MMM Show App"): the Theatre of MMM city; the first slice seats the person in the auditorium
                    // MMM SELF-DRIVE (2026-12-18): the person's own CAV, called in front of the Apartment
                    foreach (var mmmApp in new[] { "MEET", "LIFE", "SHOW", "SDR", "MALL" })
                        if (Described(mmmApp) is { Count: > 0 } life)
                            items.Add((JsonNode)new JsonObject
                            {
                                ["id"] = mmmApp, ["name"] = (string?)life["Name"] ?? mmmApp, ["description"] = (string?)life["Description"] ?? "", ["where"] = "mas",
                                ["module"] = (string?)life["Module"], ["icon"] = "/api/icon/mas/" + mmmApp
                            });
                    foreach (var id in AlsoListed)
                    {
                        if (id == "CAO" || items.Any(i => (string?)i!["id"] == id) || Described(id) is not { Count: > 0 } d) continue;
                        items.Add((JsonNode)new JsonObject
                        {
                            ["id"] = id, ["name"] = (string?)d["Name"] ?? id, ["description"] = (string?)d["Description"] ?? "", ["where"] = "mas",
                            ["module"] = (string?)d["Module"], ["icon"] = "/api/icon/mas/" + id, ["warning"] = (string?)d["Warning"]
                        });
                    }
                    foreach (var item in items.OfType<JsonObject>())
                        if (NotYet.Contains((string?)item["id"])) item["notInBrowser"] = true;
                    running = await Runs(ctx, w.Token, w.Person, items.Any(i => (string?)i!["id"] == "TEC"));
                }
                else problem = r.Status == 0 && ServiceStart.Loading(service.BaseAddress!.Port) ? "Thalia has just been started and is loading its Models: its Apps appear here in a minute or two." : "MPAI as a Service does not answer now: its Apps appear here in a few minutes.";
            }
            return Results.Json(new JsonObject
            {
                ["machine"] = new JsonObject { ["os"] = "", ["arch"] = "", ["gpu"] = "" },
                ["profile"] = "remote", ["web"] = true, ["here"] = Here(ctx), ["version"] = Version(),
                ["account"] = new JsonObject { ["required"] = true, ["signedIn"] = who is not null, ["email"] = ctx.Request.Cookies[EmailCookie] ?? "" },
                ["mas"] = $"https://{ctx.Request.Host.Host}/", ["masProblem"] = problem, ["apps"] = items, ["running"] = running
            });
        });

        app.MapGet("/api/icon/mas/{id}", async (string id) =>
        {
            // an App the Service does not offer to browsers: its picture from its folder
            if ((AlsoListed.Contains(id) || id is "LIFE" or "MEET" or "SHOW" or "SDR" or "MALL") && (string?)Described(id)["Icon"] is { Length: > 0 } picture && Directory.GetDirectories(Path.Combine(root, "Apps"))
                    .Select(f => Path.Combine(f, id, Path.GetFileName(picture))).FirstOrDefault(File.Exists) is { } file)
                return Results.File(file, file.EndsWith(".svg", StringComparison.OrdinalIgnoreCase) ? "image/svg+xml" : "image/png");
            try
            {
                using var r = await service.GetAsync($"MPAI/AIFU/Apps/{Uri.EscapeDataString(id)}/Icon");
                return r.IsSuccessStatusCode ? Results.File(await r.Content.ReadAsByteArrayAsync(), r.Content.Headers.ContentType?.ToString() ?? "image/svg+xml") : Results.NotFound();
            }
            catch (Exception e) when (e is HttpRequestException or TaskCanceledException) { return Results.NotFound(); }
        });

        app.MapGet("/api/appinfo/{id}", (string id) =>
        {
            var d = Described(id);
            return Results.Json(new JsonObject
            {
                ["id"] = id, ["name"] = (string?)d["Name"], ["whatItDoes"] = (string?)d["WhatItDoes"] ?? (string?)d["Description"],
                ["manual"] = (d["WebManual"] ?? d["Manual"])?.DeepClone(), ["warning"] = (string?)d["Warning"]
            });
        });

        // THE FRONT ASKS before it passes a request for the conference (/abv/) on: only a person signed in (Caddyfile, forward_auth)
        app.MapGet("/api/abv/check", async Task<IResult> (HttpContext ctx) => await SignedIn(ctx) is null ? Results.StatusCode(401) : Results.Ok());

        app.MapGet("/api/runs", async Task<IResult> (HttpContext ctx) =>
            Results.Json(await SignedIn(ctx) is { } w ? await Runs(ctx, w.Token, w.Person, true) : new JsonArray()));

        // THE SCENE AS THE USER HEARS IT (ASM): the page gives the Audio Scene Descriptors the Module gave; the host renders them (Steam Audio) and gives the WAV, which the browser plays.
        // The descriptors the page holds carry marks in place of the audio, which this host kept for the session (SceneKept.cs) and puts back. Only for a person signed in; one rendering at a time.
        app.MapPost("/api/asm/render", async Task<IResult> (HttpContext ctx) =>
        {
            if (!FromThisSite(ctx.Request)) return Results.StatusCode(403);
            if (await SignedIn(ctx) is null) return Results.Text("Sign in with your email and password first.", statusCode: 401);
            if (ctx.Features.Get<Microsoft.AspNetCore.Http.Features.IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } limit) limit.MaxRequestBodySize = 200_000_000;
            var given = await new StreamReader(ctx.Request.Body, Encoding.UTF8).ReadToEndAsync();
            if (SceneKept.Restore(ctx.Request.Cookies[SessionCookie] ?? "", given) is not { } scene)
                return Results.Text("A sound of this scene is no longer kept here: stop ASM, run it again and load the sound.", statusCode: 422);
            await Rendering.WaitAsync(ctx.RequestAborted);
            try
            {
                var wav = await Task.Run(() => new Mpai.SpatialAudio.AudioRendering(AppContext.BaseDirectory).Render(scene).Data);
                return wav is { Length: > 0 } ? Results.Bytes(wav, "audio/wav") : Results.Text("The scene gave no sound.", statusCode: 422);
            }
            catch (Exception e) { Console.WriteLine("[ASM] a scene was not rendered: " + e.Message); return Results.Text("The scene could not be rendered" + (e is InvalidOperationException ? ": " + e.Message : "."), statusCode: 422); }
            finally { Rendering.Release(); }
        });

        // THE MATERIALS AND SURFACES ASM UNDERSTANDS (its Room acoustics panel), from the grammar it is built from; each material with its absorption at 1 kHz.
        app.MapGet("/api/asm/acoustics-known", async Task<IResult> (HttpContext ctx) =>
        {
            if (await SignedIn(ctx) is null) return Results.StatusCode(401);
            var file = Path.Combine(root, "Apps", "CAE", "ASM", "Grammar", "asm-grammar.json");
            if (!File.Exists(file) || JsonNode.Parse(await File.ReadAllTextAsync(file)) is not JsonObject grammar) return Results.NotFound();
            static double? Number(JsonNode? n) => n is JsonValue v && v.TryGetValue<double>(out var d) ? d : null;
            var at1k = (grammar["Materials"]?["Bands"] as JsonArray)?.Select(Number).ToList().FindIndex(b => b == 1000) ?? -1;
            var materials = string.Join(", ", (grammar["Materials"] as JsonObject ?? new JsonObject()).Where(m => m.Key is not ("_" or "Bands") && m.Value is JsonArray)
                .Select(m => at1k >= 0 && Number(((JsonArray)m.Value!)[at1k]) is { } a ? $"{m.Key} ({a.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)})" : m.Key));
            var surfaces = string.Join(", ", (grammar["Faces"] as JsonObject ?? new JsonObject()).Select(f => f.Key).Append("walls (the four sides)"));
            return Results.Json(new { materials, surfaces });
        });

        // ENHANCED AUDIOCONFERENCE EXPERIENCE (2026-12-05). The recordings to try it with are the folders of Test\Data\Capture, each a room.wav (a channel for each microphone) and the
        // array.json that says where the microphones are. The page is given the Audio Object the App gives the Module; a person's own two files are made into the same.
        var captures = Path.Combine(root, "Test", "Data", "Capture");
        Dictionary<string, string> Captures() => !Directory.Exists(captures) ? new() : Directory.GetDirectories(captures)
            .Where(d => File.Exists(Path.Combine(d, "room.wav")) && File.Exists(Path.Combine(d, "array.json")))
            .Order(StringComparer.OrdinalIgnoreCase).ToDictionary(d => Path.GetFileName(d), d => d, StringComparer.Ordinal);

        // given: an audio file of any format FFmpeg decodes (its format found in its first bytes and stated in the Qualifier), or an Audio Object (JSON) whose Qualifier states it.
        static IResult CaptureOf(string session, byte[] given, string? geometry)
        {
            try
            {
                string capture;
                var array = string.IsNullOrWhiteSpace(geometry) ? null : Mpai.Cae.Usc.ArrayGeometry.FromJson(JsonNode.Parse(geometry));
                if (given.AsSpan().TrimStart("\uFEFF \t\r\n"u8).StartsWith("{"u8))
                {
                    var o = JsonNode.Parse(Encoding.UTF8.GetString(given).TrimStart('\uFEFF')) as JsonObject;
                    if ((string?)o?["Header"] != Mpai.Cae.Usc.AudioObject.Header) return Results.Text("That JSON file is not an Audio Object.", statusCode: 422);
                    if (Mpai.Cae.Usc.AudioObject.GeometryOf(o) is null)
                    {
                        if (array is null) return Results.Text("This Audio Object carries no Microphone Array Geometry: give it too.", statusCode: 422);
                        Mpai.Cae.Usc.AudioObject.SetGeometry(o, array);
                    }
                    capture = o.ToJsonString();
                }
                else
                {
                    bool At(int i, string mark) => given.Length >= i + mark.Length && Encoding.ASCII.GetString(given, i, mark.Length) == mark;
                    var format = Mpai.Core.AudioFileFormat.Of(given) ?? (At(4, "ftyp") ? "MP4" : At(0, "FORM") && At(8, "AIF") ? "AIFF" : null);
                    if (format is null) return Results.Text("The format of that file is not recognised: give WAV, FLAC, OGG, M4A, AIFF or MP3, or an Audio Object.", statusCode: 422);
                    if (array is null) return Results.Text("Give the Microphone Array Geometry too.", statusCode: 422);
                    capture = Mpai.Cae.Usc.AudioObject.MakeMultichannelFile("capture", given, format, array);
                }
                var (audio, said) = Mpai.Cae.Usc.AudioObject.ReadMultichannel(capture);
                if (audio.Channels.Length != said!.Count)
                    return Results.Text($"The array has {said.Count} microphones and the recording {audio.Channels.Length} channels: there must be a channel for each microphone.", statusCode: 422);
                var seconds = audio.Length / (double)audio.Rate;
                if (seconds > 60) return Results.Text("The recording is longer than a minute.", statusCode: 422);
                var first = new Mpai.Cae.Usc.MultiAudio([audio.Channels[0]], audio.Rate).ToWav();
                string Kept(string json) => Encoding.UTF8.GetString(SceneKept.Slim(session, Encoding.UTF8.GetBytes(json)));
                var heard = (string?)JsonNode.Parse(Kept(new JsonObject { ["Data"] = Convert.ToBase64String(first) }.ToJsonString()))!["Data"];
                var stated = (string?)JsonNode.Parse(capture)!["AudioQualifier"]?["Formats"]?["TransportFormat"]?["FileFormats"] ?? "WAV";
                return Results.Json(new { capture = Kept(capture), listen = heard, microphones = said.Count, seconds = Math.Round(seconds, 1), format = stated });
            }
            catch (Exception e) when (e is ArgumentException or FormatException or InvalidOperationException or System.Text.Json.JsonException or IndexOutOfRangeException or KeyNotFoundException or NullReferenceException)
            { return Results.Text("These files could not be read as a microphone array recording and its geometry: " + e.Message, statusCode: 422); }
        }

        app.MapGet("/api/eae/recordings", async Task<IResult> (HttpContext ctx) => await SignedIn(ctx) is null ? Results.StatusCode(401) : Results.Json(Captures().Keys.OrderBy(n => n.StartsWith("three", StringComparison.OrdinalIgnoreCase)).ThenBy(n => n, StringComparer.OrdinalIgnoreCase)));   // two voices first, then three
        app.MapGet("/api/eae/recordings/{name}", async Task<IResult> (string name, HttpContext ctx) =>
        {
            if (await SignedIn(ctx) is null) return Results.StatusCode(401);
            if (!Captures().TryGetValue(name, out var folder)) return Results.NotFound();
            return CaptureOf(ctx.Request.Cookies[SessionCookie] ?? "", await File.ReadAllBytesAsync(Path.Combine(folder, "room.wav")), await File.ReadAllTextAsync(Path.Combine(folder, "array.json")));
        });
        // a recording as it is (the first microphone), and an audio the page holds as a mark: sent when the person plays it
        app.MapGet("/api/eae/listen/{name}", async Task<IResult> (string name, HttpContext ctx) =>
        {
            if (await SignedIn(ctx) is null) return Results.StatusCode(401);
            if (!Captures().TryGetValue(name, out var folder)) return Results.NotFound();
            var audio = Mpai.Cae.Usc.MultiAudio.FromWav(await File.ReadAllBytesAsync(Path.Combine(folder, "room.wav")));
            return Results.Bytes(new Mpai.Cae.Usc.MultiAudio([audio.Channels[0]], audio.Rate).ToWav(), "audio/wav", enableRangeProcessing: true);
        });
        app.MapGet("/api/eae/audio", async Task<IResult> (string m, HttpContext ctx) =>
        {
            if (await SignedIn(ctx) is null) return Results.StatusCode(401);
            return SceneKept.Take(ctx.Request.Cookies[SessionCookie] ?? "", m) is { } data
                ? Results.Bytes(Convert.FromBase64String(data), "audio/wav", enableRangeProcessing: true) : Results.NotFound();
        });
        app.MapPost("/api/eae/own", async Task<IResult> (HttpContext ctx) =>
        {
            if (!FromThisSite(ctx.Request)) return Results.StatusCode(403);
            if (await SignedIn(ctx) is null) return Results.StatusCode(401);
            if (ctx.Features.Get<Microsoft.AspNetCore.Http.Features.IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } limit) limit.MaxRequestBodySize = 15_000_000;
            try
            {
                var given = JsonNode.Parse(await new StreamReader(ctx.Request.Body, Encoding.UTF8).ReadToEndAsync()) as JsonObject;
                if ((string?)given?["file"] is not { } file) return Results.BadRequest();
                return CaptureOf(ctx.Request.Cookies[SessionCookie] ?? "", Convert.FromBase64String(file), (string?)given["array"]);
            }
            catch (Exception e) when (e is FormatException or System.Text.Json.JsonException or InvalidOperationException) { return Results.BadRequest(); }
        });

        // THE TAPES OF AUDIO RECORDING PRESERVATION (2026-12-05): those of Test\App\ARP (not the known answers beside them), or the person's own. The audio stays here: the page is given
        // the Audio Object and what it plays with marks in the place of the audio (SceneKept.cs).
        var tapeFolder = Path.Combine(root, "Test", "App", "ARP");
        Dictionary<string, string> TapeFiles() => !Directory.Exists(tapeFolder) ? new() : Directory.GetFiles(tapeFolder, "*.wav").Where(f => !Path.GetFileName(f).Contains(".expected-"))
            .OrderByDescending(f => f, StringComparer.OrdinalIgnoreCase).ToDictionary(f => Path.GetFileNameWithoutExtension(f), f => f, StringComparer.Ordinal);
        static IResult TapeOf(string session, string name, byte[] wav)
        {
            if (wav.Length < 44 || Encoding.ASCII.GetString(wav, 0, 4) != "RIFF") return Results.Text("That file is not a WAV file.", statusCode: 422);
            string Kept(string json) => Encoding.UTF8.GetString(SceneKept.Slim(session, Encoding.UTF8.GetBytes(json)));
            var heard = (string?)JsonNode.Parse(Kept(new JsonObject { ["Data"] = Convert.ToBase64String(wav) }.ToJsonString()))!["Data"];
            return Results.Json(new Dictionary<string, object?> { ["object"] = Kept(Mpai.Cae.Usc.AudioObject.MakeFiles("tape", [(name, wav)])), ["listen"] = heard });
        }
        // HEALTH BACK END (2026-12-18): the status of the next federated learning round, its time and how many Front Ends have joined - nobody is named; the Manager sets the time
        HealthRound.Start(root);
        app.MapGet("/api/health/state", async Task<IResult> (HttpContext ctx) => await SignedIn(ctx) is not { } w ? Results.StatusCode(401) : Results.Json(HealthRound.State(IsMmmManager(w.Person))));
        app.MapPost("/api/health/schedule", async Task<IResult> (HttpContext ctx) =>
        {
            if (await SignedIn(ctx) is not { } w) return Results.StatusCode(401);
            if (!IsMmmManager(w.Person)) return Results.Json(new { error = "Only the Manager sets the time of the round." }, statusCode: 403);
            var said = await Given(ctx);
            var (ok, why) = HealthRound.Schedule((string?)said["at"]);
            return ok ? Results.Json(HealthRound.State(true)) : Results.Json(new { error = why }, statusCode: 400);
        });

        // HEALTH FRONT END (2026-12-18): the repository of health data, and joining the next round with the AIM and the End User of a data set chosen; nobody is named, a person sees only their own join
        app.MapGet("/api/health/repository", async Task<IResult> (HttpContext ctx) => await SignedIn(ctx) is null ? Results.StatusCode(401) : Results.Json(await HealthRepository.WithStoreAsync(HealthRepository.Listing(root))));
        app.MapGet("/api/health/mine", async Task<IResult> (HttpContext ctx) =>
            await SignedIn(ctx) is not { } w || w.Person.Email is not { Length: > 0 } email ? Results.StatusCode(401) : Results.Json(HealthRound.Mine(email) ?? new JsonObject()));
        app.MapGet("/api/health/news", async Task<IResult> (HttpContext ctx) =>
            await SignedIn(ctx) is not { } w || w.Person.Email is not { Length: > 0 } email ? Results.StatusCode(401) : Results.Json(HealthRound.News(email)));
        app.MapPost("/api/health/join", async Task<IResult> (HttpContext ctx) =>
        {
            if (await SignedIn(ctx) is not { } w || w.Person.Email is not { Length: > 0 } email) return Results.StatusCode(401);
            var said = await Given(ctx);
            string aim = (string?)said["aim"] ?? "", set = (string?)said["dataset"] ?? "", user = (string?)said["endUser"] ?? "";
            if (!HealthRepository.Valid(root, aim, set, user)) return Results.Json(new { error = "That data is not in the repository." }, statusCode: 400);
            var (ok, why) = HealthRound.Join(email, aim, set, user);
            return ok ? Results.Json(HealthRound.Mine(email)) : Results.Json(new { error = why }, statusCode: 409);
        });
        app.MapPost("/api/health/leave", async Task<IResult> (HttpContext ctx) =>
            await SignedIn(ctx) is not { } w || w.Person.Email is not { Length: > 0 } email ? Results.StatusCode(401) : Results.Json(new { left = HealthRound.Leave(email) }));

        // TELEVISION MEDIA ANALYSIS (2026-12-19): the programmes of Test\App\TMA on this machine. The host splits the part asked for as TV Splitting would (ffmpeg: the pictures, 5 a second
        // at 960 x 540, and the sound, 16 kHz mono); the pictures and the sound stay here and the page is given marks in their place (SceneKept.cs), which this host puts back when the
        // page gives them to the Module. What the Module gives (the Multimodal Event Descriptors) comes to the page the same way, and the person takes the whole file from /api/tma/events.
        var programmeFolder = Path.Combine(root, "Test", "App", "TMA");
        string[] programmeTypes = [".mp4", ".mkv", ".avi", ".mov", ".webm"];
        const string OwnVideo = "Your video";
        const long OwnMost = 150L * 1024 * 1024;                                                     // the most a person can give: their own video, kept here for them alone
        // the video a person gave: one for each person, in a folder named by a hash of their email, replaced by the next they give (or removed by them)
        string? OwnFolder(Person person) => person.Email is not { Length: > 0 } email ? null : Path.Combine(root, "Support", "THL-Web", "tma-own",
            Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(email.Trim().ToLowerInvariant())))[..24]);
        string? OwnFile(Person person) => OwnFolder(person) is { } d && Directory.Exists(d) ? Directory.GetFiles(d).FirstOrDefault(f => Path.GetFileName(f).StartsWith("video", StringComparison.Ordinal)) : null;
        Dictionary<string, string> Programmes(Person person)
        {
            var list = !Directory.Exists(programmeFolder) ? new() : Directory.GetFiles(programmeFolder).Where(f => programmeTypes.Contains(Path.GetExtension(f).ToLowerInvariant()))
                .OrderBy(f => f, StringComparer.OrdinalIgnoreCase).ToDictionary(f => Path.GetFileName(f), f => f, StringComparer.Ordinal);
            if (OwnFile(person) is { } own) list[OwnVideo] = own;
            return list;
        }
        app.MapGet("/api/tma/programmes", async Task<IResult> (HttpContext ctx) => await SignedIn(ctx) is not { } w ? Results.StatusCode(401) : Results.Json(new { programmes = Programmes(w.Person).Keys, canGive = OwnFolder(w.Person) is not null }));
        // THE PERSON'S OWN VIDEO: the body of the request is the file itself (mp4, mkv, avi, mov or webm, at most 150 MB); it stays on this machine and only for this person
        // the programme as it is, to be seen in the page (a person's own video is theirs alone: Programmes() gives it only to them); the browser asks for the parts it plays
        app.MapGet("/api/tma/video/{name}", async Task<IResult> (string name, HttpContext ctx) =>
        {
            if (await SignedIn(ctx) is not { } who) return Results.StatusCode(401);
            if (!Programmes(who.Person).TryGetValue(name, out var video) || !File.Exists(video)) return Results.NotFound();
            var type = Path.GetExtension(video).ToLowerInvariant() switch { ".mp4" => "video/mp4", ".webm" => "video/webm", ".mov" => "video/quicktime", ".mkv" => "video/x-matroska", ".avi" => "video/x-msvideo", _ => "application/octet-stream" };
            return Results.File(video, type, enableRangeProcessing: true);
        });
        app.MapPost("/api/tma/own", async Task<IResult> (HttpContext ctx) =>
        {
            if (!FromThisSite(ctx.Request)) return Results.StatusCode(403);
            if (await SignedIn(ctx) is not { } w) return Results.Text("Sign in with your email and password first.", statusCode: 401);
            if (OwnFolder(w.Person) is not { } folder) return Results.Text("Your video cannot be kept: this server does not know whose it would be.", statusCode: 503);
            var extension = Path.GetExtension(ctx.Request.Query["name"].ToString()).ToLowerInvariant();
            if (!programmeTypes.Contains(extension)) return Results.Text("That is not a video this page takes: mp4, mkv, avi, mov or webm.", statusCode: 415);
            if (ctx.Request.ContentLength is > OwnMost) return Results.Text("That video is too large: at most 150 MB.", statusCode: 413);
            if (ctx.Features.Get<Microsoft.AspNetCore.Http.Features.IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } limit) limit.MaxRequestBodySize = OwnMost;
            Directory.CreateDirectory(folder);
            var part = Path.Combine(folder, "incoming.part");
            try
            {
                await using (var file = File.Create(part)) await ctx.Request.Body.CopyToAsync(file, ctx.RequestAborted);
                foreach (var old in Directory.GetFiles(folder, "video*")) File.Delete(old);
                File.Move(part, Path.Combine(folder, "video" + extension));
                return Results.Json(new { name = OwnVideo });
            }
            catch (Exception e) when (e is IOException or Microsoft.AspNetCore.Http.BadHttpRequestException or OperationCanceledException)
            {
                try { File.Delete(part); } catch (IOException) { }
                return Results.Text("Your video could not be received" + (e is Microsoft.AspNetCore.Http.BadHttpRequestException ? ": it is too large (at most 150 MB)." : "."), statusCode: 400);
            }
        });
        app.MapPost("/api/tma/own/remove", async Task<IResult> (HttpContext ctx) =>
        {
            if (!FromThisSite(ctx.Request)) return Results.StatusCode(403);
            if (await SignedIn(ctx) is not { } w) return Results.StatusCode(401);
            if (OwnFolder(w.Person) is { } folder && Directory.Exists(folder)) foreach (var old in Directory.GetFiles(folder)) File.Delete(old);
            return Results.Ok();
        });
        var splitting = new SemaphoreSlim(1, 1);                                           // one programme is split at a time
        app.MapPost("/api/tma/prepare", async Task<IResult> (HttpContext ctx) =>
        {
            if (!FromThisSite(ctx.Request)) return Results.StatusCode(403);
            if (await SignedIn(ctx) is not { } who) return Results.Text("Sign in with your email and password first.", statusCode: 401);
            var said = await Given(ctx);
            if (!Programmes(who.Person).TryGetValue((string?)said["name"] ?? "", out var video)) return Results.Text("That programme is not here.", statusCode: 404);
            var seconds = Math.Clamp(double.TryParse(said["seconds"]?.ToString(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var n) ? n : 30, 5, 120);
            var ffmpeg = FfmpegPath();
            if (ffmpeg is null) return Results.Text("ffmpeg is not on this machine: the programme cannot be split.", statusCode: 503);
            await splitting.WaitAsync(ctx.RequestAborted);
            var temp = Path.Combine(Path.GetTempPath(), "mpai-tma-web-" + Guid.NewGuid().ToString("N")[..8]);
            try
            {
                Directory.CreateDirectory(Path.Combine(temp, "frames"));
                var span = seconds.ToString(System.Globalization.CultureInfo.InvariantCulture);
                var wav = Path.Combine(temp, "audio.wav");
                await RunFfmpeg(ffmpeg, $"-v error -y -t {span} -i \"{video}\" -an -vf fps=5,scale=960:540 -q:v 4 \"{Path.Combine(temp, "frames", "f%05d.jpg")}\"", ctx.RequestAborted);
                await RunFfmpeg(ffmpeg, $"-v error -y -t {span} -i \"{video}\" -vn -ac 1 -ar 16000 -c:a pcm_s16le \"{wav}\"", ctx.RequestAborted);
                var jpgs = Directory.GetFiles(Path.Combine(temp, "frames"), "*.jpg").Order(StringComparer.Ordinal).ToList();
                if (jpgs.Count == 0 || !File.Exists(wav)) return Results.Text("The programme has no pictures or no sound.", statusCode: 422);
                var played = new FileInfo(wav).Length / 32000.0;
                var visual = new JsonObject
                {
                    ["Header"] = "OSD-BVO-V1.5", ["MInstanceID"] = "tma-web", ["BasicVisualObjectID"] = Path.GetFileNameWithoutExtension(video),
                    ["BasicVisualObjectData"] = new JsonArray(jpgs.Select(f => (JsonNode)new JsonObject { ["Data"] = Convert.ToBase64String(File.ReadAllBytes(f)) }).ToArray()),
                    ["BasicVisualObjectProperties"] = new JsonObject { ["FrameRate"] = 5.0 }
                };
                var speech = new JsonObject
                {
                    ["Header"] = "OSD-BSO-V1.5", ["MInstanceID"] = "tma-web", ["BasicSpeechObjectID"] = "programme-speech",
                    ["BasicSpeechObjectData"] = new JsonArray(new JsonObject { ["Data"] = Convert.ToBase64String(File.ReadAllBytes(wav)) }),
                    // what the bytes are: a WAV file (its sampling frequency and precision are in its header)
                    ["BasicSpeechDataQualifier"] = new JsonObject
                    {
                        ["Header"] = "TFA-SPQ-V1.5", ["SpeechQualifierID"] = "programme-speech-qualifier", ["SubTypes"] = new JsonObject(),
                        ["Formats"] = new JsonObject { ["TransportFormats"] = new JsonObject { ["FileFormat"] = "WAV" } }
                    },
                    ["BasicSpeechObjectTime"] = new JsonObject
                    {
                        ["Header"] = "OSD-STM-V1.5", ["SimpleTimeID"] = "programme",
                        ["SimpleTimeData"] = new JsonArray(new JsonObject { ["FlagsByte"] = 0, ["StartTime"] = 0.0, ["EndTime"] = played, ["AccuracyMode"] = "single", ["AccuracyPlusMinus"] = 0.0, ["TimeType"] = false, ["TimeUnit"] = "00" })
                    }
                };
                var session = ctx.Request.Cookies[SessionCookie] ?? "";
                string Kept(JsonObject o) => Encoding.UTF8.GetString(SceneKept.Slim(session, Encoding.UTF8.GetBytes(o.ToJsonString())));
                return Results.Json(new Dictionary<string, object?> { ["visual"] = Kept(visual), ["speech"] = Kept(speech), ["pictures"] = jpgs.Count, ["played"] = Math.Round(played, 1) });
            }
            catch (Exception e) when (e is InvalidOperationException or IOException) { Console.WriteLine("[TMA] a programme was not split: " + e.Message); return Results.Text("The programme could not be split: " + e.Message, statusCode: 422); }
            finally { try { Directory.Delete(temp, true); } catch (IOException) { } splitting.Release(); }
        });
        // the Multimodal Event Descriptors as the person takes them: the page gives what it holds (marks in place of the pictures and sound) and receives the whole
        app.MapPost("/api/tma/events", async Task<IResult> (HttpContext ctx) =>
        {
            if (!FromThisSite(ctx.Request)) return Results.StatusCode(403);
            if (await SignedIn(ctx) is null) return Results.Text("Sign in with your email and password first.", statusCode: 401);
            if (ctx.Features.Get<Microsoft.AspNetCore.Http.Features.IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } limit) limit.MaxRequestBodySize = 200_000_000;
            var given = await new StreamReader(ctx.Request.Body, Encoding.UTF8).ReadToEndAsync();
            return SceneKept.Restore(ctx.Request.Cookies[SessionCookie] ?? "", given) is { } whole
                ? Results.Text(whole, "application/json") : Results.Text("A picture or a sound of these descriptors is no longer kept here: run the analysis again.", statusCode: 422);
        });

        // THE READY-MADE SAMPLES OF ADD EMOTION TO SPEECH (2026-12-30): the App's Files
        app.MapGet("/api/aes/listen/{name}", async Task<IResult> (string name, HttpContext ctx) =>
        {
            if (await SignedIn(ctx) is null) return Results.StatusCode(401);
            var file = Path.Combine(root, "Apps", "CAE", "AES", "Files", name + ".wav");
            return name is "original" && File.Exists(file) ? Results.File(file, "audio/wav", enableRangeProcessing: true) : Results.NotFound();
        });

        // THE SENTENCE AND THE READY MODELS OF SPEAK MODEL WITH EMOTION (2026-12-30; no ready-made results since 2027-01-01): the App's Files
        app.MapGet("/api/sme/listen/{name}", async Task<IResult> (string name, HttpContext ctx) =>
        {
            if (await SignedIn(ctx) is null) return Results.StatusCode(401);
            var files = Path.Combine(root, "Apps", "CAE", "SME", "Files");
            var file = name is "original" ? Path.Combine(files, "examples", name + ".wav")
                     : name is "model-happiness" or "model-anger" or "model-sadness" or "model-fear" ? Path.Combine(files, "models", name[6..] + ".wav") : null;
            return file is not null && File.Exists(file) ? Results.File(file, "audio/wav", enableRangeProcessing: true) : Results.NotFound();
        });

        app.MapGet("/api/arp/tapes", async Task<IResult> (HttpContext ctx) => await SignedIn(ctx) is null ? Results.StatusCode(401) : Results.Json(TapeFiles().Keys));
        app.MapGet("/api/arp/tapes/{name}", async Task<IResult> (string name, HttpContext ctx) =>
        {
            if (await SignedIn(ctx) is null) return Results.StatusCode(401);
            if (!TapeFiles().TryGetValue(name, out var file)) return Results.NotFound();
            return TapeOf(ctx.Request.Cookies[SessionCookie] ?? "", Path.GetFileName(file), await File.ReadAllBytesAsync(file));
        });
        app.MapGet("/api/arp/listen/{name}", async Task<IResult> (string name, HttpContext ctx) =>
        {
            if (await SignedIn(ctx) is null) return Results.StatusCode(401);
            return TapeFiles().TryGetValue(name, out var file) ? Results.File(file, "audio/wav", enableRangeProcessing: true) : Results.NotFound();
        });
        app.MapPost("/api/arp/own", async Task<IResult> (HttpContext ctx) =>
        {
            if (!FromThisSite(ctx.Request)) return Results.StatusCode(403);
            if (await SignedIn(ctx) is null) return Results.StatusCode(401);
            if (ctx.Features.Get<Microsoft.AspNetCore.Http.Features.IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } limit) limit.MaxRequestBodySize = 15_000_000;
            try
            {
                var given = JsonNode.Parse(await new StreamReader(ctx.Request.Body, Encoding.UTF8).ReadToEndAsync()) as JsonObject;
                return (string?)given?["file"] is { } file ? TapeOf(ctx.Request.Cookies[SessionCookie] ?? "", "tape.wav", Convert.FromBase64String(file)) : Results.BadRequest();
            }
            catch (Exception e) when (e is FormatException or System.Text.Json.JsonException or InvalidOperationException) { return Results.BadRequest(); }
        });

        // THE SCENES A PERSON SAVED IN ASM, each with the names of what is in it: what the page of ASM keeps for itself, as the window of ASM does in a file, so that what was saved is not
        // deleted at the next start. One file for each person, named by a hash of their email.
        string? SavedFile(Person person) => person.Email is not { Length: > 0 } email ? null : Path.Combine(root, "Support", "THL-Web", "asm-saved",
            Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(email.Trim().ToLowerInvariant())))[..24] + ".json");

        app.MapGet("/api/asm/saved", async Task<IResult> (HttpContext ctx) =>
        {
            if (await SignedIn(ctx) is not { } w) return Results.StatusCode(401);
            if (SavedFile(w.Person) is not { } file) return Results.StatusCode(503);      // without knowing whose they are, the page is told nothing - and deletes nothing
            return Results.Text(File.Exists(file) ? await File.ReadAllTextAsync(file) : "{}", "application/json");
        });

        app.MapPost("/api/asm/saved", async Task<IResult> (HttpContext ctx) =>
        {
            if (!FromThisSite(ctx.Request)) return Results.StatusCode(403);
            if (await SignedIn(ctx) is not { } w) return Results.StatusCode(401);
            var text = await new StreamReader(ctx.Request.Body, Encoding.UTF8).ReadToEndAsync();
            if (text.Length > 200_000) return Results.StatusCode(413);
            try { if (JsonNode.Parse(text) is not JsonObject) return Results.BadRequest(); } catch (System.Text.Json.JsonException) { return Results.BadRequest(); }
            if (SavedFile(w.Person) is not { } file) return Results.StatusCode(503);
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            await File.WriteAllTextAsync(file, text);
            return Results.Ok();
        });

        // THE TEST FILES a person may load in ASM (2026-12-04): the sounds are the files directly in Test\Data\Music and the pieces of its corpus (WAV, FLAC, MP3, OGG, told by
        // their first bytes), the speech the WAV files directly in Test\Data\Speech. A web page cannot open the file window of the browser in a folder of this machine, so the
        // page lists them. Only for a person signed in; only a name that is in the list is read.
        Dictionary<string, string> TestFiles(string kind)
        {
            var found = new Dictionary<string, string>(StringComparer.Ordinal);
            var folder = kind == "sounds" ? "Music" : kind == "speech" ? "Speech" : null;
            if (folder is null) return found;
            var top = Path.Combine(root, "Test", "Data", folder);
            if (!Directory.Exists(top)) return found;
            var corpus = Path.Combine(top, "corpus");
            var folders = new List<string> { top };
            if (kind == "sounds" && Directory.Exists(corpus)) folders.AddRange(Directory.GetDirectories(corpus).Order(StringComparer.OrdinalIgnoreCase));
            foreach (var d in folders)
                foreach (var f in new DirectoryInfo(d).GetFiles().OrderBy(f => f.Name, StringComparer.OrdinalIgnoreCase))
                {
                    if (f.Length < 44 || f.Length > 10 * 1024 * 1024) continue;
                    var head = new byte[12];
                    using (var s = f.OpenRead()) s.ReadAtLeast(head, 12, false);
                    var format = Mpai.Core.AudioFileFormat.Of(head);
                    if (format is null || (kind == "speech" && format != Mpai.Core.AudioFileFormat.Wav)) continue;
                    found[Path.GetRelativePath(top, f.FullName).Replace('\\', '/')] = f.FullName;
                }
            return found;
        }
        app.MapGet("/api/asm/testfiles/{kind}", async Task<IResult> (string kind, HttpContext ctx) =>
            await SignedIn(ctx) is null ? Results.StatusCode(401) : Results.Json(TestFiles(kind).Keys));
        // what is said in each speech file, beside the files
        app.MapGet("/api/asm/testwords", async Task<IResult> (HttpContext ctx) =>
            await SignedIn(ctx) is null ? Results.StatusCode(401) : File.Exists(Path.Combine(root, "Test", "Data", "Speech", "words.json")) ? Results.File(Path.Combine(root, "Test", "Data", "Speech", "words.json"), "application/json") : Results.Json(new { }));
        app.MapGet("/api/asm/testfiles/{kind}/{**name}", async Task<IResult> (string kind, string name, HttpContext ctx) =>
        {
            if (await SignedIn(ctx) is null) return Results.StatusCode(401);
            return TestFiles(kind).TryGetValue(name, out var file) ? Results.File(file, "application/octet-stream") : Results.NotFound();
        });

        app.MapPost("/api/run/mas/{id}", async (string id, HttpContext ctx) =>
        {
            if (await SignedIn(ctx) is not { } w) return Results.Json(new { error = "Sign in with your email and password first." }, statusCode: 401);
            if (NotYet.Contains(id) || id == "CAO") return Results.BadRequest(new { error = "This App is not working yet in a browser." });
            if (AbvApps.Contains(id))
            {
                var pr = ProfileOf(ctx); var who = $"{(string?)pr["first"]} {(string?)pr["last"]}".Trim();
                if (who.Length == 0) return Results.Json(new { error = "The conference needs your first name, last name and organisation. Press OK, then F5 to load the new version of Thalia, then Start again: a form will open where you can give them.", needsName = true /* shown only by a page older than the form */ }, statusCode: 400);
                if (id == "AVS")
                {
                    var (ok, text) = await AbvConference.Organise(root, who, w.Person.Email);
                    if (!ok) return Results.Json(new { error = text, busy = AbvConference.Running }, statusCode: AbvConference.Running ? 409 : 400);
                }
                else if (!(await AbvConference.State()).Open) return Results.Json(new { error = "No conference is open now: its organiser runs the Avatar Conference Server first." }, statusCode: 409);
                w.Person.Runs[id] = null;
                return Results.Json(RunJson(id, "running", AbvConference.Page(who, (string?)pr["organisation"] ?? "", id == "AVS")));
            }
            if (id != "TEC")
            {
                if (!id.All(char.IsLetterOrDigit)) return Results.BadRequest(new { error = "No such App." });
                w.Person.Runs[id] = null;
                return Results.Json(RunJson(id, "running", "/app/" + id));
            }
            var said = await Given(ctx);
            var p = ProfileOf(ctx);
            var request = new JsonObject { ["Name"] = $"{(string?)p["first"]} {(string?)p["last"]}".Trim() };
            foreach (var k in new[] { "Guests", "Hours", "Mode", "Via", "Mail", "Title" }) if (said[k] is JsonValue v) request[k] = v.ToString();
            var r = await Ask(ctx, HttpMethod.Post, "Conference", request, w.Token);
            w.Person.Conference = default;
            if (r.Status == 200) { w.Person.Runs.TryRemove("TEC", out _); return Results.Json(new { ok = true }); }
            var why = Said(r, "The conference was not created.");
            if (r.Status == 409) return Results.Json(new { error = why, busy = true }, statusCode: 409);
            w.Person.Runs["TEC"] = "failed: " + why;
            return Results.Json(new { error = why }, statusCode: 400);
        });

        app.MapPost("/api/stop/mas/{id}", async (string id, HttpContext ctx) =>
        {
            if (await SignedIn(ctx) is not { } w) return Results.Json(new { error = "Sign in with your email and password first." }, statusCode: 401);
            if (id == "AVS")
            {
                if (AbvConference.Running && w.Person.Email != AbvConference.OrganiserEmail) return Results.Json(new { error = "Only the organiser closes the conference." }, statusCode: 403);
                AbvConference.Stop();
            }
            if (id == "TEC" && !(w.Person.Runs.TryGetValue("TEC", out var failed) && failed is not null))
            {
                var r = await Ask(ctx, HttpMethod.Delete, "Conference", session: w.Token);
                w.Person.Conference = default;
                if (r.Status is not (200 or 404)) return Results.Json(new { error = Said(r, "The conference was not ended.") }, statusCode: r.Status == 0 ? 503 : r.Status);
            }
            w.Person.Runs.TryRemove(id, out _);
            return Results.Ok();
        });

        ThlGuide.Map(app);      // "Thalia, show guide" and "Thalia, back to app" (AllApps\THL\Core\ThlGuide.cs)

        // the choices of the page (season, side, devices): in the person's browser
        app.MapGet("/api/prefs", (HttpContext ctx) => Results.Json(Cookie(ctx, PrefsCookie)));
        app.MapPost("/api/prefs", async Task<IResult> (HttpContext ctx) =>
        {
            var change = await Given(ctx);
            var now = Cookie(ctx, PrefsCookie);
            foreach (var k in PrefKeys)
                if (change.ContainsKey(k)) now[k] = change[k] is JsonValue v && v.ToString().Length <= 200 ? v.DeepClone() : null;
            ctx.Response.Cookies.Append(PrefsCookie, now.ToJsonString(), Kept(secret: false));
            return Results.Json(now);
        });

        // ---- the account: the Service's -----------------------------------------------------------------------------------------------------------------
        async Task<(bool Ok, string Text, int? Wait)> SignIn(HttpContext ctx, string email, string password)
        {
            var r = await Ask(ctx, HttpMethod.Post, "Account/Login", new JsonObject { ["Email"] = email, ["Password"] = password });
            if (r.Status != 200 || (string?)(r.Body as JsonObject)?["Token"] is not { } token)
                return (false, Said(r, "Not signed in."), (int?)(r.Body as JsonObject)?["WaitSeconds"]);
            ctx.Response.Cookies.Append(SessionCookie, token, Kept(lasting: false));
            ctx.Response.Cookies.Append(EmailCookie, email.Trim().ToLowerInvariant(), Kept());
            People[token] = new Person { Seen = DateTime.UtcNow, Email = email.Trim() };
            return (true, "You are signed in.", null);
        }
        app.MapPost("/api/account/{step}", async (string step, HttpContext ctx) =>
        {
            if (!ctx.Request.HasJsonContentType()) return Results.BadRequest(new { ok = false, text = "Not a request of Thalia." });
            var given = await Given(ctx);
            string F(string n) => ((string?)given[n] ?? "").Trim();
            var password = (string?)given["Password"] ?? "";
            switch (step)
            {
                case "signin":
                {
                    var r = await SignIn(ctx, F("Email"), password);
                    // THE PASSWORD IS RIGHT, THE EMAIL NEVER PROVED (an account the installed Thalia or the MMM made without a code): the code is sent now, with that same
                    // password, and the person gives only the code.
                    if (!r.Ok && r.Text.Contains("not confirmed", StringComparison.OrdinalIgnoreCase))
                    {
                        var sent = await Ask(ctx, HttpMethod.Post, "Account/Register", new JsonObject { ["Email"] = F("Email"), ["Password"] = password });
                        if (sent.Status == 200)
                            return Results.Json(new { ok = false, next = "confirm", text = "Your password is right. Before the first sign-in here, your email must be proved once: a code was sent to it." });
                        return Results.Json(new { ok = false, text = Said(sent, r.Text) });
                    }
                    return Results.Json(new { ok = r.Ok, text = r.Text, wait = r.Wait });
                }
                case "signout":
                    if (Session(ctx) is { } t) await Ask(ctx, HttpMethod.Post, "Account/Logout", new JsonObject(), t);
                    Forget(ctx);
                    return Results.Json(new { ok = true, text = "You are signed out." });
                case "forget":
                {
                    var appName = F("App"); var key = F("Key");
                    if (appName.Length == 0 || appName.Contains('/') || key.Contains('/') || appName.Contains('.') && appName.Trim('.').Length == 0) return Results.Json(new { ok = false, text = "Say what to delete." });
                    if (Session(ctx) is not { } mine) return Results.Json(new { ok = false, text = "Sign in first." });
                    var r = await Ask(ctx, HttpMethod.Delete, "Private/" + Uri.EscapeDataString(appName) + (key.Length > 0 ? "/" + Uri.EscapeDataString(key) : ""), session: mine);
                    return Results.Json(new { ok = r.Status == 200, text = Said(r, r.Status == 200 ? "Deleted." : "Not deleted.") });
                }
                case "register" or "confirm" or "recover" or "reset" or "askunlock" or "unlock":
                {
                    // WHO REGISTERS GIVES FIRST NAME, LAST NAME AND ORGANISATION TOO (2027-01-01, the user: "when registering on thalia 1st and last name and organisation should be requested"). They wait in
                    // this browser until the code proves the email; then ProfileOf keeps them with the account.
                    JsonObject? details = null;
                    if (step == "register")
                    {
                        details = new JsonObject { ["email"] = F("Email").ToLowerInvariant(), ["first"] = F("First"), ["last"] = F("Last"), ["organisation"] = F("Organisation") };
                        if (new[] { "first", "last", "organisation" }.Any(k => (string?)details[k] is not { Length: > 0 and <= 100 }))
                            return Results.Json(new { ok = false, text = "Your first name, last name and organisation are all needed." });
                    }
                    var route = step switch { "register" => "Register", "confirm" => "Confirm", "recover" => "Recover", "reset" => "Reset", "askunlock" => "AskUnlock", _ => "Unlock" };
                    var r = await Ask(ctx, HttpMethod.Post, "Account/" + route, new JsonObject { ["Email"] = F("Email"), ["Code"] = F("Code"), ["Password"] = password });
                    var text = Said(r, r.Status == 200 ? "Done." : "Not done.");
                    if (details is not null && r.Status == 200) ctx.Response.Cookies.Append(ProfileCookie, details.ToJsonString(), Kept());
                    // a registration confirmed, or a new password set: the person is signed in with it at once
                    if (r.Status == 200 && step is "confirm" or "reset" && password.Length > 0)
                    {
                        var after = await SignIn(ctx, F("Email"), password);
                        return Results.Json(new { ok = after.Ok, text = after.Ok ? text : text + " " + after.Text, wait = after.Wait });
                    }
                    return Results.Json(new { ok = r.Status == 200, text });
                }
                default: return Results.NotFound();
            }
        });

        // THE DESCRIPTORS OF REGISTER FOR ACCESS (2027-01-02: the cards said that they can be deleted now, and nothing did it): how many the person registered, and their deletion
        foreach (var verb in new[] { HttpMethod.Get, HttpMethod.Delete })
            app.MapMethods("/api/descriptors", [verb.Method], async Task<IResult> (HttpContext ctx) =>
            {
                if (await SignedIn(ctx) is not { } w) return Results.StatusCode(401);
                var r = await Ask(ctx, verb, "Descriptors", session: w.Token);
                return r.Status == 200 && r.Body is JsonObject b ? Results.Json(new { ok = true, count = (int?)b["Count"] ?? 0, deleted = (int?)b["Deleted"] ?? 0 })
                                                                 : Results.Json(new { ok = false, text = Said(r, "The Service did not say.") });
            });
        app.MapGet("/api/account/private", async Task<IResult> (HttpContext ctx) =>
        {
            if (Session(ctx) is not { } t) return Results.Json(new { ok = false, text = "Sign in first." });
            var r = await Ask(ctx, HttpMethod.Get, "Private", session: t);
            if (r.Status != 200 || r.Body is not JsonObject b) return Results.Json(new { ok = false, text = Said(r, "The Service did not say.") });
            return Results.Json(new { ok = true, used = (long?)b["UsedBytes"], quota = (long?)b["QuotaBytes"], kept = b["Kept"]?.DeepClone() });
        });

        // ---- the person's details, the settings, the MMM -------------------------------------------------------------------------------------------------
        app.MapGet("/api/profile", async (HttpContext ctx) => { await SignedIn(ctx); var p = ProfileOf(ctx); p["registered"] = Registered(p); return Results.Json(p); });
        app.MapPost("/api/profile", async Task<IResult> (HttpContext ctx) =>
        {
            var given = await Given(ctx);
            var p = new JsonObject { ["email"] = ctx.Request.Cookies[EmailCookie] ?? "" };
            foreach (var k in new[] { "first", "last", "organisation" })
            {
                var v = ((string?)given[k] ?? "").Trim();
                if (v.Length == 0 || v.Length > 100) return Results.Json(new { ok = false, text = "Your first name, last name and organisation are all needed." });
                p[k] = v;
            }
            await SignedIn(ctx);
            if (ProfileFile(ctx) is { } file) { p["email"] = People[Session(ctx)!].Email; Keep(file, p); }
            ctx.Response.Cookies.Append(ProfileCookie, p.ToJsonString(), Kept());
            return Results.Json(new { ok = true });
        });

        app.MapGet("/api/settings", (HttpContext ctx) => Results.Json(new { profile = "remote", mas = $"https://{ctx.Request.Host.Host}/", @fixed = true }));

        // ENTERING THE MMM: the Service gives the address that opens the world, entered; the page opens it in a window of its own.
        app.MapPost("/api/mmm/enter", async (string? go, HttpContext ctx) =>
        {
            if (await SignedIn(ctx) is not { } w) return Results.Json(new { ok = false, text = "Sign in with your email and password first." });
            var p = ProfileOf(ctx);
            if (go == "life" && !IsMmmManager(w.Person)) go = null;      // ONE ENTRY (2026-12-09): everybody enters by MMM Life; the apartment's desk is the Manager's, the others enter the world as it is
            // every App of the MMM (MMM Life, CAV - take a taxi, MMM Conference "Enter the MMM"): if the world is not up, the press starts it (2026-12-09, the user)
            // always the whole world: the taxi rank, the studio and the meeting are all reached from it
            if (await StartMmmWorld(root, null) is { } why) return Results.Json(new { ok = false, text = why });
            var r = await Ask(ctx, HttpMethod.Post, "Mmm", new JsonObject { ["FirstName"] = (string?)p["first"], ["LastName"] = (string?)p["last"], ["Organisation"] = (string?)p["organisation"] }, w.Token);
            if (r.Status != 200 || (string?)(r.Body as JsonObject)?["Url"] is not { } url)
                return Results.Json(new { ok = false, needsName = (bool?)(r.Body as JsonObject)?["NeedsName"] == true, text = Said(r, "The MMM did not let you in.") });
            if (go is "taxi" or "life" or "meet" or "show" or "selfdrive" or "mall") url = url.Replace("&mic=1", "&mic=1&go=" + go);
            // A PERSON AT THIS MACHINE (the page opened from localhost) enters the world on this machine, not by the public name the Service gives to people outside (2026-12-09, the user)
            if (ctx.Connection.RemoteIpAddress is { } from && System.Net.IPAddress.IsLoopback(from) && ctx.Request.Host.Host is "localhost" or "127.0.0.1" or "[::1]"
                && Uri.TryCreate(url, UriKind.Absolute, out var given2))
            {
                var worldPort = int.TryParse(Environment.GetEnvironmentVariable("THL_MMM_PORT"), out var wp) ? wp : 7099;
                url = $"http://127.0.0.1:{worldPort}{given2.PathAndQuery}{given2.Fragment}";
            }
            return Results.Json(new { ok = true, url });
        });

        // THE PEOPLE THE CHAIR MAY CALL (2026-12-09): the names of the MPAI registry (AllApps\MMM\Registry\people.json) that have an email; the emails themselves are not sent to the page.
        app.MapGet("/api/people", async (HttpContext ctx) =>
        {
            if (await SignedIn(ctx) is null) return Results.Json(new { ok = false, people = Array.Empty<object>() });
            var list = new List<(string Name, string Company)>();
            try
            {
                if (JsonNode.Parse(File.ReadAllText(Path.Combine(root, "AllApps", "MMM", "Registry", "people.json"))) is JsonArray all)
                    foreach (var p in all.OfType<JsonObject>())
                        if ((string?)p["Name"] is { Length: > 0 } name && (string?)p["Email"] is { Length: > 0 }) list.Add((name, (string?)p["Company"] ?? ""));
            }
            catch (Exception) { }
            return Results.Json(new { ok = true, people = list.OrderBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase).Select(x => new { name = x.Name, company = x.Company }) });
        });

        app.MapGet("/api/conference", () => Results.Json(new { open = false, problem = "The Avatar-Based Videoconference is not reached from THL Web: no conference of it is open here." }));
        return async ctx => await SignedIn(ctx) is not null;      // for the test files the host lists (Program.cs)
    }


    // THE MMM MANAGER (2026-12-05): the email this web application is started with (THL_MMM_MANAGER, Start-THL-Web.ps1); the one signed in is compared with it. None given: nobody.
    // A PERSON AT THIS MACHINE: the page opened from localhost on it (not through a proxy, which says who asks in X-Forwarded-For)
    private static bool Here(HttpContext ctx) =>
        ctx.Connection.RemoteIpAddress is { } from && System.Net.IPAddress.IsLoopback(from) && ctx.Request.Host.Host is "localhost" or "127.0.0.1" or "[::1]"
        && !ctx.Request.Headers.ContainsKey("X-Forwarded-For");

    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr window, int how);


    // THE MANAGER IS THE ACCOUNT THAT SIGNED IN (2027-01-02): the email the Service gives for the session, never the one in the browser's cookie, which the person can change
    private static bool IsMmmManager(Person person) =>
        Environment.GetEnvironmentVariable("THL_MMM_MANAGER") is { Length: > 0 } manager && string.Equals(person.Email, manager, StringComparison.OrdinalIgnoreCase);

    // THE WORLD, STARTED AT THE PRESS (2026-12-05): when nothing answers on its port, AllApps\MMM\Run\Run-Life.ps1 starts it and returns when it answers. One start at a time.
    private static readonly SemaphoreSlim WorldStart = new(1, 1);
    // ffmpeg, as everywhere else in this software (AudioDecoding.cs, ArrayDecoding.cs): the program named by MPAI_FFMPEG, else the one on the PATH, else the one winget installed
    private static string? FfmpegPath()
    {
        if (Environment.GetEnvironmentVariable("MPAI_FFMPEG") is { Length: > 0 } given && File.Exists(given)) return given;
        var exe = OperatingSystem.IsWindows() ? "ffmpeg.exe" : "ffmpeg";
        foreach (var dir in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
            try { var f = Path.Combine(dir.Trim('"'), exe); if (File.Exists(f)) return f; } catch (ArgumentException) { }
        var winget = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft", "WinGet", "Packages");
        if (Directory.Exists(winget))
            foreach (var package in Directory.EnumerateDirectories(winget, "*FFmpeg*"))
                foreach (var f in Directory.EnumerateFiles(package, exe, SearchOption.AllDirectories)) return f;
        return null;
    }

    private static async Task RunFfmpeg(string exe, string arguments, CancellationToken cancel)
    {
        using var p = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(exe, arguments) { RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true })!;
        var err = await p.StandardError.ReadToEndAsync(cancel);
        await p.WaitForExitAsync(cancel);
        if (p.ExitCode != 0) throw new InvalidOperationException("ffmpeg failed: " + err.Trim());
    }

    private static async Task<string?> StartMmmWorld(string root, string? app = null)      // app: the App that is run ("taxi", "life"; none: the conference) - only what that App uses is loaded (2026-12-09, the user)
    {
        var port = int.TryParse(Environment.GetEnvironmentVariable("THL_MMM_PORT"), out var given) ? given : 7099;
        static bool Listening(int p) => System.Net.NetworkInformation.IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners().Any(e => e.Port == p);
        await WorldStart.WaitAsync();
        try
        {
            if (Listening(port)) return null;
            var script = Path.Combine(root, "AllApps", "MMM", "Run", "Run-Life.ps1");
            var start = new System.Diagnostics.ProcessStartInfo("powershell.exe") { UseShellExecute = false, CreateNoWindow = true };
            foreach (var a in new[] { "-NoProfile", "-ExecutionPolicy", "Bypass", "-File", script }) start.ArgumentList.Add(a);
            start.Environment["THL_MMM_APP"] = app ?? "";
            using var run = System.Diagnostics.Process.Start(start);
            if (run is null) return "The MMM could not be started.";
            using var limit = new CancellationTokenSource(TimeSpan.FromMinutes(3));
            try { await run.WaitForExitAsync(limit.Token); } catch (OperationCanceledException) { return "The MMM did not start in time."; }
            return run.ExitCode == 0 ? null : "The MMM could not be started (see Support\\THL-Web\\mmm-world.log).";
        }
        finally { WorldStart.Release(); }
    }

    // who asks, as seen here; behind a front program of this machine, what that program says of its caller
    public static string? Caller(HttpContext ctx)
    {
        if (ctx.Connection.RemoteIpAddress is not { } caller) return null;
        var behind = System.Net.IPAddress.IsLoopback(caller) ? ctx.Request.Headers["X-Forwarded-For"].ToString().Split(',')[^1].Trim() : "";
        return behind.Length > 0 ? behind : caller.ToString();
    }
}
