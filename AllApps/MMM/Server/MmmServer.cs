using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace Mpai.Mmm.Server;

// THE MMM-API OF AN M-INSTANCE (MMM-API chapter). One POST per Process Action under
// /api/v3.0/<service>/<action>; the Items and Capabilities read-only under GET. A
// Request carries a bearer token, which the M-Instance resolves to the Process it was
// given to; and an Idempotency-Key: a Request retried with the same key is not
// performed twice, its first Response is returned. A Registration's Response carries
// the tokens of the User Processes it created, in the header MMM-Tokens
// (Process=token, comma-separated): how a token reaches its Process is not specified
// by MMM-TEC.
public static class MmmServer
{
    // How long a Visitor may be silent (its page closed) before its visit ends and its Persona is offered again (2026-11-26).
    public static TimeSpan VisitEnds { get; set; } = TimeSpan.FromSeconds(60);

    // viewer: the folder of the viewer (AllApps/MMM/Viewer), served at /viewer/ with the
    // M-Instance as it can be seen at /viewer/state; null, no viewer.
    // onNext, onBack: what the viewer's "next step" (Space, up arrow, a click) and "previous
    // step" (down arrow) do in a manual demonstration; state: what the viewer is shown instead
    // of the M-Instance as it is now (a step already performed, shown again).
    // --register-only: who may open an Account for a request that comes from outside this machine (null: anybody)
    public static Func<string?, bool>? MayRegisterFromOutside { get; set; }

    public static WebApplication Build(MInstance m, string url, string? viewer = null, Action? onNext = null,
                                       Action? onBack = null, Func<System.Text.Json.Nodes.JsonObject>? state = null,
                                       string? code = null, string? avatars = null, string? internalKey = null, Identity? identity = null, ISet<string>? officers = null, DirectHttps? https = null, string? serviceKey = null)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        if (https is null) builder.WebHost.UseUrls(url);
        else
        {
            // the services of this PC go on at url (http, loopback); the people outside come to the https port of every address of this PC
            builder.WebHost.UseKestrelHttpsConfiguration();
            builder.WebHost.ConfigureKestrel(k => k.ConfigureHttpsDefaults(o => o.ServerCertificate = https.Certificate));
            builder.WebHost.UseUrls(url, $"https://0.0.0.0:{https.Port}");
        }
        var app = builder.Build();
        // THE API IS OF MMM-TEC V3.0 (2026-11-28): /api/v3.0 and /ws/v3.0. A program made before - a Thalia given to the participants, the XRV-LTP venues - still calls
        // /api/v2.2 and /ws/v2.2: the same API, answered at the same place.
        app.Use(async (ctx, next) =>
        {
            var p = ctx.Request.Path.Value;
            if (p is not null && (p.StartsWith("/api/v2.2/", StringComparison.Ordinal) || p.StartsWith("/ws/v2.2/", StringComparison.Ordinal)))
                ctx.Request.Path = p.Replace("/v2.2/", "/v3.0/");
            await next();
        });
        app.UseRouting();   // the routes are matched after that, on the V3.0 path
        // THE JOIN PAGE (2026-11-18): the invitation emails link to it, at a stable address (Tailscale Funnel forwards its /mmm to /join here), and it sends the guest on to the address
        // of the meeting. It holds nothing private, so it is answered to anybody, before any identity or code: join.html and meeting.json of AllApps/MMM/Join, and nothing else.
        var joinFolder = viewer is null ? null : Path.Combine(Path.GetDirectoryName(Path.GetFullPath(viewer).TrimEnd('/', '\\'))!, "Join");
        app.Use(async (ctx, next) =>
        {
            if (joinFolder is null || ctx.Request.Method != "GET" || !ctx.Request.Path.StartsWithSegments("/join", out var rest)) { await next(); return; }
            var name = rest.Value?.Trim('/') is { Length: > 0 } n ? n : "join.html";
            var file = Path.Combine(joinFolder, name);
            if (name is not ("join.html" or "meeting.json") || !File.Exists(file)) { ctx.Response.StatusCode = 404; return; }
            // The meeting is open (meeting.json has its address): the guest is sent on from here, with its invitation - no script, no second request, which a browser may block.
            var invite = ctx.Request.Query["invite"].ToString();
            var meeting = Path.Combine(joinFolder, "meeting.json");
            if (name == "join.html" && System.Text.RegularExpressions.Regex.IsMatch(invite, "^[0-9a-f]{8,64}$") && File.Exists(meeting))
            {
                string? address = null;
                try { address = (string?)System.Text.Json.Nodes.JsonNode.Parse(await File.ReadAllTextAsync(meeting))?["Address"]; } catch (System.Text.Json.JsonException) { }
                if (address is not null && System.Text.RegularExpressions.Regex.IsMatch(address, "^https://[A-Za-z0-9.-]+$"))
                {
                    ctx.Response.Headers.CacheControl = "no-store";
                    ctx.Response.Redirect($"{address}/viewer/?world=1&mic=1&invite={invite}");
                    return;
                }
            }
            ctx.Response.Headers.CacheControl = "no-store";
            ctx.Response.ContentType = name.EndsWith(".html", StringComparison.Ordinal) ? "text/html; charset=utf-8" : "application/json";
            await ctx.Response.SendFileAsync(file);
        });
        // WHO IS ASKING (identity): an invitation link (?invite=) is turned into its guest's name and kept in a cookie; the chair is whoever browses on this machine; a visitor, if the chair
        // allows them, is named at random. Nobody else is answered. The services of the M-Instance carry the internal key. What a person may do is the M-Instance's: the Rights the chair has given.
        if (identity is not null)
            app.Use(async (ctx, next) =>
            {
                if (internalKey is not null && ctx.Request.Headers["X-Mmm-Internal"] == internalKey) { await next(); return; }
                var secure = ctx.Request.IsHttps || ctx.Request.Headers["X-Forwarded-Proto"] == "https";
                if (identity.NameOfInvitation(ctx.Request.Query["invite"]) is not null)
                {
                    ctx.Response.Cookies.Append(Identity.Cookie, ctx.Request.Query["invite"].ToString(), new CookieOptions { HttpOnly = true, SameSite = SameSiteMode.Lax, Secure = secure, MaxAge = TimeSpan.FromHours(12) });
                    var back = Microsoft.AspNetCore.WebUtilities.QueryHelpers.AddQueryString(ctx.Request.Path, ctx.Request.Query.Where(q => q.Key != "invite").ToDictionary(q => q.Key, q => (string?)q.Value.ToString()));
                    ctx.Response.Redirect(back);
                    return;
                }
                var who = identity.Of(ctx);
                if (who is null && (identity.Visitors || identity.Accounts) && !ctx.Request.Headers.ContainsKey("Tailscale-User-Login"))          // a visitor, the first time: named at random, kept in a cookie
                {
                    var v = Identity.NewToken();
                    ctx.Response.Cookies.Append(Identity.VisitorCookie, v, new CookieOptions { HttpOnly = true, SameSite = SameSiteMode.Lax, Secure = secure, MaxAge = TimeSpan.FromHours(12) });
                    who = new Identity.Who("Visitor-" + v[..6], "visitor", "");
                }
                if (who is null)
                {
                    ctx.Response.StatusCode = 401; ctx.Response.ContentType = "text/html; charset=utf-8";
                    await ctx.Response.WriteAsync("<!doctype html><meta charset=utf-8><meta name=viewport content='width=device-width,initial-scale=1'><title>MMM</title><body style='font:18px system-ui;background:#1d2128;color:#e6e8eb;display:flex;height:90vh;align-items:center;justify-content:center;text-align:center'><div><h2>By invitation</h2><p>Open the personal link the chair sent you.</p></div>");
                    return;
                }
                ctx.Items["who"] = who;
                await next();
            });
        // A MEETING CODE (code): nobody gets anything from this server - the viewer, the API, the speech sockets - without it. It is given once, in the address (?code=), and the
        // browser then keeps it in a cookie of this site, which every later request, WebSockets included, carries. Without it a page asks for it and the rest is refused (401).
        if (code is not null)
            app.Use(async (ctx, next) =>
            {
                if (ctx.Request.Cookies["mmm"] == code || (internalKey is not null && ctx.Request.Headers["X-Mmm-Internal"] == internalKey)) { await next(); return; }   // the services of the M-Instance carry the internal key
                if (ctx.Request.Query["code"] == code)
                {
                    ctx.Response.Cookies.Append("mmm", code, new CookieOptions { HttpOnly = true, SameSite = SameSiteMode.Lax, Secure = ctx.Request.IsHttps, MaxAge = TimeSpan.FromHours(12) });
                    var back = Microsoft.AspNetCore.WebUtilities.QueryHelpers.AddQueryString(ctx.Request.Path, ctx.Request.Query.Where(q => q.Key != "code").ToDictionary(q => q.Key, q => (string?)q.Value.ToString()));
                    ctx.Response.Redirect(back);
                    return;
                }
                if (ctx.Request.Path.StartsWithSegments("/viewer") && ctx.Request.Method == "GET" && !ctx.Request.Path.Value!.Contains('.') && !ctx.Request.Path.Value.EndsWith("/state", StringComparison.Ordinal))
                {
                    ctx.Response.StatusCode = 401; ctx.Response.ContentType = "text/html; charset=utf-8";
                    var name = Uri.EscapeDataString(ctx.Request.Query["user"].ToString());
                    await ctx.Response.WriteAsync("<!doctype html><meta charset=utf-8><meta name=viewport content='width=device-width,initial-scale=1'><title>MMM</title><body style='font:18px system-ui;background:#1d2128;color:#e6e8eb;display:grid;place-items:center;height:100vh;margin:0'>"
                        + "<form method=get style='text-align:center'><h2>The meeting</h2>"
                        + (ctx.Request.Query.ContainsKey("user") ? "" : "<p><input name=user required placeholder='your name' autocomplete=off style='font-size:22px;padding:6px;text-align:center;width:9em'></p>")
                        + (ctx.Request.Query.ContainsKey("world") ? "" : "<input type=hidden name=world value=1>") + (ctx.Request.Query.ContainsKey("mic") ? "" : "<input type=hidden name=mic value=1>")
                        + "<p><input name=code required placeholder='meeting code' autocomplete=off style='font-size:22px;padding:6px;text-align:center;width:9em'></p> "
                        + string.Concat(ctx.Request.Query.Where(q => q.Key != "code").Select(q => $"<input type=hidden name='{System.Net.WebUtility.HtmlEncode(q.Key)}' value='{System.Net.WebUtility.HtmlEncode(q.Value.ToString())}'>"))
                        + "<button style='font-size:22px;padding:6px 16px'>Enter</button></form>");
                    return;
                }
                ctx.Response.StatusCode = 401;
            });
        app.UseWebSockets();
        // Who may be offered, and may take, the MPAI Officer Account Level: with no identity (a private visit) anybody; with identity, the chair and the people the chair designates.
        // With Accounts the person designated is named by the email of its Account (2026-11-26): the chair designates emails (or names).
        bool MayBeOfficer(HttpContext ctx, string? email = null) => identity is null || (ctx.Items["who"] is Identity.Who w && (w.Kind == "host" || (officers?.Contains(w.Name) ?? false)
            || (email is { Length: > 0 } && (officers?.Any(o => string.Equals(o, email.Trim(), StringComparison.OrdinalIgnoreCase)) ?? false))));
        var streams = new SpeechStreams();
        var screens = new ScreenStreams();
        var animations = new AnimationStreams();
        var replies = new ConcurrentDictionary<string, (int Http, string Body, string? Tokens)>();

        // WHEN A VISIT ENDS (2026-11-26): every request a User makes with its token is noted; a Visitor heard from no more (its page closed) for VisitEnds has ended its visit, and its
        // Persona is offered again to whoever registers (MInstance.EndVisit).
        var lastSeen = new ConcurrentDictionary<string, DateTimeOffset>(StringComparer.Ordinal);
        var links = new ConcurrentDictionary<string, LinkRequest>(StringComparer.Ordinal);      // the requests of devices to be linked to an Account (2026-11-26)
        IResult Read(string process, string id, MInstance.Item item) { m.NoteRead(process, id); return Results.Json(m.AsAnyItem(item)); }   // a Message read is kept a little longer, then discarded
        string? Caller(HttpContext ctx)
        {
            var who = ctx.Request.Headers.Authorization.ToString() is { } a && a.StartsWith("Bearer ", StringComparison.Ordinal) ? m.ProcessOf(a["Bearer ".Length..].Trim()) : null;
            if (who is not null) { lastSeen[who] = DateTimeOffset.UtcNow; m.NoteHuman(who); }
            return who;
        }
        if (m.RequireCredentials)
            app.Lifetime.ApplicationStarted.Register(() => _ = Task.Run(async () =>
            {
                while (!app.Lifetime.ApplicationStopping.IsCancellationRequested)
                {
                    try { await Task.Delay(TimeSpan.FromSeconds(10), app.Lifetime.ApplicationStopping); } catch (OperationCanceledException) { break; }
                    foreach (var (user, at) in lastSeen.ToArray())
                        if (DateTimeOffset.UtcNow - at > VisitEnds && lastSeen.TryRemove(user, out _) && m.EndVisit(user))
                            Console.WriteLine($"The visit of {user} ended: its Persona is offered again.");
                }
            }));

        // THL WEB (2026-12-04): MPAI as a Service of this machine enters a person it has signed in. Only a caller of this machine itself, with nothing in between, holding the key the
        // server wrote for it (service-link.json) is answered. {Email, FirstName, LastName, Organisation} -> {User, Token}; 422 with NeedsName where the email has no Account yet.
        if (serviceKey is not null)
            app.MapPost("/api/service/enter", async (HttpContext ctx) =>
            {
                if (!Identity.Direct(ctx) || !System.Security.Cryptography.CryptographicOperations.FixedTimeEquals(
                        System.Text.Encoding.UTF8.GetBytes(ctx.Request.Headers["MMM-Service-Key"].ToString()), System.Text.Encoding.UTF8.GetBytes(serviceKey)))
                    return Results.Json(new Dictionary<string, object> { ["Message"] = "Not asked by the MPAI as a Service of this machine." }, statusCode: 403);
                var given = await JsonNode.ParseAsync(ctx.Request.Body) as JsonObject;
                string G(string n) => ((string?)given?[n] ?? "").Trim();
                var email = G("Email");
                if (email.Length == 0) return Results.Json(new Dictionary<string, object> { ["Message"] = "No email was given." }, statusCode: 400);
                var human = m.HumanOfEmail(email);
                JsonObject profile;
                if (human is not null)
                    profile = new JsonObject { ["Header"] = "MMM-PPR-V3.0", ["MInstanceID"] = m.ID, ["humanID"] = human, ["PersonalProfileID"] = $"Profile-{human}", ["PersonalProfile"] = new JsonObject() };
                else
                {
                    // the User's identifier: the letters of the name, as the world's own page makes it
                    var user = new string((G("FirstName") + G("LastName")).Normalize(System.Text.NormalizationForm.FormD).Where(c => c < 128 && char.IsLetterOrDigit(c)).ToArray());
                    if (G("FirstName").Length == 0 || G("LastName").Length == 0 || G("Organisation").Length == 0 || user.Length == 0)
                        return Results.Json(new Dictionary<string, object> { ["Message"] = "This is your first time in the MMM. Please register by giving your first name, last name and organisation.", ["NeedsName"] = true }, statusCode: 422);
                    profile = new JsonObject
                    {
                        ["Header"] = "MMM-PPR-V3.0", ["MInstanceID"] = m.ID, ["humanID"] = user + "-human", ["PersonalProfileID"] = $"Profile-{user}-human",
                        ["PersonalProfile"] = new JsonObject
                        {
                            ["Data"] = new JsonArray(new JsonObject { ["FirstName"] = G("FirstName"), ["LastName"] = G("LastName"), ["Organisation"] = G("Organisation"), ["Email"] = email }),
                            ["Processes"] = new JsonArray(new JsonObject { ["ProcessIDOrProcess"] = new JsonArray(new JsonObject { ["ProcessID"] = user }), ["PersonaIDOrPersona"] = new JsonArray(new JsonObject { ["PersonaID"] = user + "-Persona" }) })
                        }
                    };
                }
                var outcome = m.RegisterVouched("identity", profile);
                // the person's own User, not one of its A-Users
                var entered = outcome.Tokens.Where(t => !m.IsAUser(t.Key)).Select(t => (t.Key, t.Value)).FirstOrDefault();
                return entered.Value is null
                    ? Results.Json(new Dictionary<string, object> { ["Message"] = "Not entered: " + (outcome.Response.PaStatus?.Detail ?? outcome.Http.ToString()) }, statusCode: 409)
                    : Results.Json(new Dictionary<string, object> { ["User"] = entered.Key, ["Token"] = entered.Value, ["New"] = outcome.Http == 201 });
            });

        foreach (var (path, action) in Api.Paths)
        {
            app.MapPost($"/api/v3.0/{path}", async (HttpContext ctx) =>
            {
                var key = ctx.Request.Headers["Idempotency-Key"].ToString();
                if (key.Length == 0) return Results.BadRequest("Idempotency-Key is required");
                var caller = Caller(ctx);
                var memo = $"{caller ?? "-"}|{key}";
                if (replies.TryGetValue(memo, out var seen)) return Reply(ctx, seen);

                ProcessActionRequest? rq;
                try { rq = await JsonSerializer.DeserializeAsync<ProcessActionRequest>(ctx.Request.Body, Wire.Json); }
                catch (JsonException e) { return Results.BadRequest(e.Message); }
                if (rq is null) return Results.BadRequest("no Request");
                if (rq.Action.Length == 0) rq.Action = action;
                if (rq.Action != action) return Results.BadRequest($"{path} performs {action}, the Request asks {rq.Action}");
                // A person registers as who Tailscale (or the invitation) says it is, and only as that: its human, its User. A visitor, whom nobody named, registers - and enters - under the
                // name it gives, if it is not one of the people the chair invited (2026-11-26: with Accounts, the name is the Account's).
                if (identity is not null && action == "Register" && ctx.Items["who"] is Identity.Who me)
                {
                    var users = (rq.Complements?.With ?? []).SelectMany(w => w?["PersonalProfile"]?["Processes"]?.AsArray() ?? []).SelectMany(p => p?["ProcessIDOrProcess"]?.AsArray() ?? [])
                                .Select(p => p?["ProcessID"]?.GetValue<string>()).ToList();
                    var byAccount = m.RequireCredentials && (identity.Accounts || me.Kind == "visitor");
                    // its A-User (2026-11-27) is <name>-A: a User of the same person (the M-Instance allows one H-User and one A-User per human); a Process the person controls itself,
                    // with no H-User - a CAV that drives a Vehicle Item - is <what>-<name> (2026-11-27). In a world with Accounts the person is the human that registers: <name>-human.
                    var name = byAccount ? (rq.SourceProcessID.EndsWith("-human", StringComparison.Ordinal) ? rq.SourceProcessID[..^6] : users.FirstOrDefault() ?? "") : me.Name;
                    bool Its(string? u) => u == name || u == name + "-A" || (u is not null && name.Length > 0 && u.EndsWith("-" + name, StringComparison.Ordinal) && u.Length > name.Length + 1);
                    if (byAccount && (name.Length == 0 || (!identity.Accounts && identity.IsReserved(name))))
                        return Results.Json(new { paStatus = new { code = "InsRights", detail = $"{name} is the name of someone invited: choose another" } }, statusCode: 403);
                    if (rq.SourceProcessID != name + "-human" || users.Any(u => !Its(u)))
                        return Results.Json(new { paStatus = new { code = "InsRights", detail = $"{me.Login}{(me.Login.Length > 0 ? " is" : "")} {me.Name}: it registers only as that" } }, statusCode: 403);
                }

                // OFFICER BY REQUEST (the author, 2026-11-27): a person who chooses Officer and is not one the chair designated is registered as a Participant, and its request goes to
                // the MMM Manager (the Manager Console); it is told the outcome.
                string? officerRequest = null;
                if (action == "Register" && (rq.Complements?.With ?? []).FirstOrDefault(w => (string?)w?["PersonalProfile"]?["AccountLevel"] == "Officer") is { } asksOfficer
                    && !MayBeOfficer(ctx, (string?)asksOfficer["PersonalProfile"]?["Data"]?[0]?["Email"] ?? m.EmailOfHuman((string?)asksOfficer["humanID"])))
                {
                    // a meeting without Accounts: the Officer level is offered only to the chair and the designated, as before
                    if (!m.RequireCredentials) return Results.Json(new { paStatus = new { code = "InsRights", detail = "The Officer Account Level is not offered to you" } }, statusCode: 403);
                    asksOfficer["PersonalProfile"]!["AccountLevel"] = "Participant";
                    officerRequest = (string?)asksOfficer["humanID"];
                }
                // WHO MAY OPEN AN ACCOUNT FROM OUTSIDE (--register-only): a Register that would make a new human is refused to an email that is not on the list
                if (action == "Register" && MayRegisterFromOutside is { } may && !Identity.Direct(ctx)
                    && (rq.Complements?.With ?? []).FirstOrDefault(w => (string?)w?["Header"] == "MMM-PPR-V3.0") is { } asked)
                {
                    var email = (string?)asked["PersonalProfile"]?["Data"]?[0]?["Email"];
                    var isThere = (string?)asked["humanID"] is { } h && m.Get($"Account-{h}") is not null || email is { Length: > 0 } && m.HumanOfEmail(email.Trim()) is not null;
                    if (!isThere && !may(email))
                        return Results.Json(new { paStatus = new { code = "InsRights", detail = "This M-Instance opens Accounts by invitation only" } }, statusCode: 403);
                }
                var outcome = m.Perform(caller, rq);
                // the human the M-Instance took (N-71: the email decides, not the humanID proposed): its Account is in the answer
                if (officerRequest is not null && outcome.Http is 200 or 201)
                    m.RequestOfficer(outcome.Response.Complements?.With?.FirstOrDefault()?.GetValue<string>() is { } acc && acc.StartsWith("Account-", StringComparison.Ordinal) ? acc["Account-".Length..] : officerRequest);
                var reply = (outcome.Http, JsonSerializer.Serialize(outcome.Response, Wire.Json),
                             outcome.Tokens.Count == 0 ? null : string.Join(",", outcome.Tokens.Select(t => $"{Uri.EscapeDataString(t.Key)}={t.Value}")));   // a header is ASCII: a name with an accent (Gérard) goes percent-encoded
                replies.TryAdd(memo, reply);
                return Reply(ctx, reply);
            });
        }

        // What a human that has not registered yet is shown: the Personae the M-Instance offers (Register takes the choice). No token: there is no User yet.
        // Registration options: the Account Levels, then (for the one chosen) the Personae the M-Instance makes available. No token: there is no User yet.
        // THE OFFICER LEVEL IS NOT OFFERED (2026-12-16): only Visitor and Participant are chosen at registration. To re-instate it, set officerOffered to true (the rest of the Officer
        // mechanism - the request to the MMM Chair, the Manager Console - is kept as it was).
        const bool officerOffered = false;
        app.MapGet("/api/v3.0/register/options", (HttpContext ctx) => Results.Json(m.AccountLevels.Where(l => l.Id != "Officer" || (officerOffered && (MayBeOfficer(ctx) || m.RequireCredentials))).Select(l => new { id = l.Id, name = l.Name, description = l.Description, price = 0 })));
        app.MapGet("/api/v3.0/register/personae", () => Results.Json(m.AvailableCatalogueEntries()));      // the Personae nobody has chosen
        // THE PERSON'S ANSWERS (2026-11-27): Never to an A-User; the outcome of its Officer request seen.
        // the name of the person's H-User (2026-12-09): {"Name": "Leonardo"}; refused with the reason
        app.MapPost("/viewer/huser/name", async (HttpContext ctx) =>
        {
            if (Caller(ctx) is not { } u) return Results.Unauthorized();
            var given = await System.Text.Json.Nodes.JsonNode.ParseAsync(ctx.Request.Body) as System.Text.Json.Nodes.JsonObject;
            var why = m.NameHUser(u, (string?)given?["Name"] ?? "");
            return why is null ? Results.Ok() : Results.Json(new { error = why }, statusCode: 422);
        });
        app.MapPost("/viewer/auser/never", (HttpContext ctx) => { if (Caller(ctx) is not { } u) return Results.Unauthorized(); m.NeverAUser(u); return Results.Ok(); });
        app.MapPost("/viewer/officer/seen", (HttpContext ctx) => { if (Caller(ctx) is not { } u) return Results.Unauthorized(); m.OfficerAnswerSeen(u); return Results.Ok(); });
        // THE MANAGER CONSOLE (2026-11-27): the Officer requests, for the MMM Manager only; Approve, or Refuse with a reason.
        app.MapGet("/viewer/manager/requests", (HttpContext ctx) => Caller(ctx) is { } u && m.ActsForTheService(u) ? Results.Json(m.OfficerRequests()) : Results.StatusCode(403));
        app.MapPost("/viewer/manager/answer", (HttpContext ctx, string human, bool approve, string? reason) =>
            Caller(ctx) is not { } u || !m.ActsForTheService(u) ? Results.StatusCode(403)
            : m.AnswerOfficer(human, approve, reason) ? Results.Ok() : Results.NotFound());
        app.MapGet("/api/v3.0/items", (HttpContext ctx, string? dataType) => Caller(ctx) is { } p
            ? Results.Json(m.List(dataType).Where(i => m.MayRead(p, i.ID)).Select(i => new { itemID = i.ID, dataType = i.DataType }))
            : Results.Unauthorized());
        app.MapGet("/api/v3.0/items/{itemID}", (HttpContext ctx, string itemID) =>
            Caller(ctx) is not { } p ? Results.Unauthorized()
            : m.Get(itemID) is not { } it ? Results.NotFound()
            : m.MayRead(p, itemID) ? Read(p, itemID, it) : Results.StatusCode(403));
        app.MapGet("/api/v3.0/items/{itemID}/rights", (HttpContext ctx, string itemID) =>
            Caller(ctx) is not { } p ? Results.Unauthorized() : Results.Json(m.RightsOn(p, itemID).Select(h => new { processID = h.Process, rights = h.Rights })));
        // Not in MMM-TEC V3.0: how a Process learns which Messages reached it (it reads each by its identifier with GET items/{itemID}).
        app.MapGet("/api/v3.0/processes/{processID}/inbox", (HttpContext ctx, string processID) =>
            Caller(ctx) != processID ? Results.StatusCode(403) : Results.Json(m.InboxWithSenders(processID).Select(i => new { itemID = i.ID, from = i.From })));
        app.MapGet("/api/v3.0/processes/{processID}/rights", (HttpContext ctx, string processID) =>
            Caller(ctx) is not { } p ? Results.Unauthorized() : m.MayReadRightsOf(p, processID) ? Results.Json(m.RightsOf(processID)) : Results.StatusCode(403));
        app.MapGet("/api/v3.0/processes/{processID}/capabilities", (HttpContext ctx, string processID) =>
            Caller(ctx) is null ? Results.Unauthorized() : Results.Json(new { processID, rights = m.RightsOf(processID).Count }));
        app.MapGet("/api/v3.0/m-instance/capabilities", () => Results.Json(new JsonObject
        {
            ["MInstanceID"] = m.ID, ["MEnvironmentID"] = m.EnvironmentID,
            ["Actions"] = new JsonArray(m.Performed.Select(a => (JsonNode)a).ToArray())
        }));
        // The Speech Objects that are streams. The client feeds the M-Instance with a WebSocket (a browser cannot give a WebSocket a header, so its token is in the address);
        // whoever may hear the Speech Object listens on a WebSocket, the stream format of its Speech Qualifier: 16 kHz mono Int16 PCM, from the start, as it goes on.
        app.Map("/ws/v3.0/speech/{itemID}", async (HttpContext ctx, string itemID) =>
        {
            var p = ctx.Request.Query["token"].ToString() is { Length: > 0 } t ? m.ProcessOf(t) : null;
            if (!ctx.WebSockets.IsWebSocketRequest) { ctx.Response.StatusCode = 400; return; }
            if (p is null) { ctx.Response.StatusCode = 401; return; }
            if (!m.StreamToFeed(p, itemID)) { ctx.Response.StatusCode = 403; return; }   // only its User feeds a Speech Object, and only while it is a stream
            using var socket = await ctx.WebSockets.AcceptWebSocketAsync();
            await streams.FeedAsync(socket, itemID, m, ctx.RequestAborted);
        });
        // An Animation Stream that arrives as it is captured (the mouth of a Persona that follows the speech of its human): the feed of its User, and whoever may see the Persona watches.
        app.Map("/ws/v3.0/animation/{itemID}", async (HttpContext ctx, string itemID) =>
        {
            var p = ctx.Request.Query["token"].ToString() is { Length: > 0 } t ? m.ProcessOf(t) : null;
            if (!ctx.WebSockets.IsWebSocketRequest) { ctx.Response.StatusCode = 400; return; }
            if (p is null) { ctx.Response.StatusCode = 401; return; }
            if (!m.AnimationToFeed(p, itemID)) { ctx.Response.StatusCode = 403; return; }
            using var socket = await ctx.WebSockets.AcceptWebSocketAsync();
            await animations.FeedAsync(socket, itemID, m, ctx.RequestAborted);
        });
        app.Map("/ws/v3.0/animation/{itemID}/watch", async (HttpContext ctx, string itemID) =>
        {
            var p = ctx.Request.Query["token"].ToString() is { Length: > 0 } t ? m.ProcessOf(t) : null;
            if (!ctx.WebSockets.IsWebSocketRequest) { ctx.Response.StatusCode = 400; return; }
            if (p is null) { ctx.Response.StatusCode = 401; return; }
            if (!m.AnimationSeenBy(p, itemID)) { ctx.Response.StatusCode = 403; return; }
            using var socket = await ctx.WebSockets.AcceptWebSocketAsync();
            await animations.WatchAsync(socket, itemID, ctx.RequestAborted);
        });
        // A shared screen: the sharer's feed (its own Visual Object, a stream: only the User with the Right to share has placed one), and whoever may see it, in the room, watches.
        app.Map("/ws/v3.0/screen/{itemID}", async (HttpContext ctx, string itemID) =>
        {
            var p = ctx.Request.Query["token"].ToString() is { Length: > 0 } t ? m.ProcessOf(t) : null;
            if (!ctx.WebSockets.IsWebSocketRequest) { ctx.Response.StatusCode = 400; return; }
            if (p is null) { ctx.Response.StatusCode = 401; return; }
            if (m.ScreenToFeed(p, itemID) is null) { ctx.Response.StatusCode = 403; return; }
            using var socket = await ctx.WebSockets.AcceptWebSocketAsync();
            await screens.FeedAsync(socket, itemID, m, ctx.RequestAborted);
        });
        app.Map("/ws/v3.0/screen/{itemID}/watch", async (HttpContext ctx, string itemID) =>
        {
            var p = ctx.Request.Query["token"].ToString() is { Length: > 0 } t ? m.ProcessOf(t) : null;
            if (!ctx.WebSockets.IsWebSocketRequest) { ctx.Response.StatusCode = 400; return; }
            if (p is null) { ctx.Response.StatusCode = 401; return; }
            if (!m.ScreenLive(itemID)) { ctx.Response.StatusCode = 404; return; }
            if (!m.MayRead(p, itemID)) { ctx.Response.StatusCode = 403; return; }
            using var socket = await ctx.WebSockets.AcceptWebSocketAsync();
            await screens.WatchAsync(socket, itemID, () => m.MayRead(p, itemID), m, ctx.RequestAborted);
        });
        // Whoever hears a Speech Object chooses to: its User's client opens the Speech Object's address, a WebSocket (the stream format its Speech Qualifier declares), and receives
        // the PCM from the start of the Speech Object and as it goes on, then the end. Receiving is the receiver's decision (from this User, not from that one); the M-Instance
        // only refuses whoever may not hear: outside the room, or taken out of the meeting.
        app.Map("/ws/v3.0/speech/{itemID}/listen", async (HttpContext ctx, string itemID) =>
        {
            var p = ctx.Request.Query["token"].ToString() is { Length: > 0 } t ? m.ProcessOf(t) : null;
            if (!ctx.WebSockets.IsWebSocketRequest) { ctx.Response.StatusCode = 400; return; }
            if (p is null) { ctx.Response.StatusCode = 401; return; }
            if (m.Get(itemID) is null) { ctx.Response.StatusCode = 404; return; }
            if (!m.MayRead(p, itemID)) { ctx.Response.StatusCode = 403; return; }
            using var socket = await ctx.WebSockets.AcceptWebSocketAsync();
            try
            {
                if (m.SpeechData(itemID) is { } done)                           // already over: what it was, then the end
                    for (var i = 0; i < done.Length; i += 8192) await socket.SendAsync(done.AsMemory(i, Math.Min(8192, done.Length - i)), WebSocketMessageType.Binary, true, ctx.RequestAborted);
                else
                    await foreach (var chunk in streams.ReadAsync(itemID, ctx.RequestAborted)) await socket.SendAsync(chunk, WebSocketMessageType.Binary, true, ctx.RequestAborted);
                await socket.CloseAsync(WebSocketCloseStatus.NormalClosure, "over", CancellationToken.None);
            }
            catch (OperationCanceledException) { }
            catch (WebSocketException) { }
        });        if (viewer is not null)
        {
            var root = Path.GetFullPath(viewer);
            app.MapGet("/viewer/state", (HttpContext ctx) => Results.Json(state?.Invoke() ?? (m.RequireCredentials ? m.SnapshotFor(Caller(ctx)) : m.Snapshot())));   // with accounts, only what the caller may know
            var thisRun = Guid.NewGuid().ToString("N");                  // a page left open sees the server was started again, and asks for its seat again
            app.MapGet("/viewer/run", () => Results.Text(thisRun));
            app.MapGet("/viewer/doors/locked", (HttpContext ctx, string persona) => Caller(ctx) is { } user ? Results.Json(m.DoorsNotPassable(user, persona)) : Results.Unauthorized());
            app.MapGet("/viewer/seats", () => Results.Json(Mpai.Mmm.Client.Meeting.Seats.Select(s => s.ID)));      // the seats that were planned for the meeting (the viewer draws only their chairs)
            // Who the person is, through Tailscale; and if it registered before (its browser was closed), its Process is given a new token and told where its Persona stands.
            // On this machine (loopback), where nobody is told by Tailscale, the person is the one the address names (?user=): so that reloading the page does not lose its place either.
            app.MapGet("/viewer/whoami", (HttpContext ctx) =>
            {
                var (name, kind) = ctx.Items["who"] is Identity.Who w ? (w.Name, w.Kind)
                    // N-75 (night 2026-12-04): loopback is not enough - a tunnel, Tailscale serve or a reverse proxy on this machine also connects from loopback, for people of the
                    // internet; only a browser of this machine itself, with nothing in between (Identity.Direct), is named by ?user=
                    : Identity.Direct(ctx) && ctx.Request.Query["user"].ToString() is { Length: > 0 } u ? (u, "local") : (null, "");
                if (name is null) return Results.NotFound();
                // WITH ACCOUNTS (2026-11-26) nobody is let in by being named: the person enters with the credentials of its Account (Register), or registers first.
                if (m.RequireCredentials)
                {
                    var byAccount = identity is null || identity.Accounts || kind == "visitor";      // the person is the Account it registers or enters with, not a name it was given
                    return Results.Json(new { name, kind, accounts = true, byAccount, registered = !byAccount && m.IsRegistered(name + "-human"), minimumPassword = MInstance.MinimumPassword });
                }
                return Results.Json(new { name, kind, resume = m.Resume(name) is { } r ? new { token = r.Token, persona = r.Info } : null });
            });
            // What a User's own client is told when it comes with its token (from Thalia, or after entering): its Persona and where it stands.
            app.MapGet("/viewer/me", (HttpContext ctx) => Caller(ctx) is { } user && m.InfoOf(user) is { } info ? Results.Json(info) : Results.Unauthorized());
            // LINKING A DEVICE TO AN ACCOUNT (2026-11-26). A device that acts for the person (Thalia) asks to be linked: it is given a request and a short code, which it shows. The
            // person, entered in the world with its password, opens the request (the world page with ?link=) and, if the code is the one its device shows, approves it: the M-Instance
            // makes a key for the device (MInstance.LinkDevice) and gives it ONCE to the device that asks for the request's state. A request lasts 10 minutes. The person lists its
            // devices and removes a link at any time.
            app.MapPost("/api/link/request", async (HttpContext ctx) =>
            {
                var body = await JsonNode.ParseAsync(ctx.Request.Body) as JsonObject;
                var name = ((string?)body?["device"])?.Trim() is { Length: > 0 } d ? (d.Length > 80 ? d[..80] : d) : "a device";
                var id = Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(12)).ToLowerInvariant();
                var code = System.Security.Cryptography.RandomNumberGenerator.GetInt32(100000, 1000000).ToString();
                foreach (var (k, old) in links.ToArray()) if (old.Until < DateTimeOffset.UtcNow.AddMinutes(-30)) links.TryRemove(k, out _);
                links[id] = new LinkRequest { Id = id, Code = code, Device = name, Until = DateTimeOffset.UtcNow.AddMinutes(10) };
                return Results.Json(new { id, code, minutes = 10 });
            });
            app.MapGet("/api/link/info", (string id) => links.TryGetValue(id, out var r) ? Results.Json(new { device = r.Device, code = r.Code, status = r.StatusNow() }) : Results.NotFound());
            app.MapPost("/api/link/approve", (HttpContext ctx, string id, string? refuse) =>
            {
                if (Caller(ctx) is not { } user) return Results.Unauthorized();
                if (!links.TryGetValue(id, out var r) || r.StatusNow() != "pending") return Results.Json(new { ok = false, text = "This request is no longer waiting (it expired, or was answered)." });
                lock (r)
                {
                    if (refuse == "1") { r.Status = "refused"; return Results.Json(new { ok = true, text = "Refused: the device is not linked." }); }
                    if (m.LinkDevice(user, r.Device) is not { } linked) return Results.Json(new { ok = false, text = "Your User has no Account here." });
                    (r.User, r.DeviceId, r.Key, r.Status) = (user, linked.Id, linked.Key, "approved");
                }
                return Results.Json(new { ok = true, text = $"Linked: {r.Device} enters as you from now on. You can remove it at any time." });
            });
            app.MapGet("/api/link/status", (string id) =>
            {
                if (!links.TryGetValue(id, out var r)) return Results.Json(new { status = "unknown" });
                lock (r)
                {
                    var status = r.StatusNow();
                    if (status != "approved") return Results.Json(new { status });
                    var key = r.Key; r.Key = null;                                     // the key is given once
                    return Results.Json(new { status, user = r.User, device = r.DeviceId, key });
                }
            });
            app.MapGet("/api/link/devices", (HttpContext ctx) => Caller(ctx) is { } user ? Results.Json(m.DevicesOf(user).Select(d => new { d.Id, d.Name, d.Linked })) : Results.Unauthorized());
            app.MapPost("/api/link/remove", (HttpContext ctx, string id) => Caller(ctx) is { } user ? Results.Json(new { removed = m.UnlinkDevice(user, id) }) : Results.Unauthorized());
            // THE UNITS OF A BROWSER (AIF\UserAgent\PhysicalLayer\Browser\mpai-units.js): one file for every page, served from where it is, never copied.
            app.MapGet("/viewer/mpai-units.js", (HttpContext ctx) =>
            {
                var units = Path.GetFullPath(Path.Combine(root, "..", "..", "..", "AIF", "UserAgent", "PhysicalLayer", "Browser", "mpai-units.js"));
                ctx.Response.Headers.CacheControl = "no-store";
                return File.Exists(units) ? Results.File(units, "text/javascript") : Results.NotFound();
            });
            app.MapPost("/viewer/next", () => { onNext?.Invoke(); return Results.Ok(); });
            app.MapPost("/viewer/back", () => { onBack?.Invoke(); return Results.Ok(); });
            app.MapGet("/viewer/{**path}", (HttpContext ctx, string? path) =>
            {
                ctx.Response.Headers.CacheControl = "no-store";   // a presenter must never see a stale page
                var file = Path.GetFullPath(Path.Combine(root, string.IsNullOrEmpty(path) ? "index.html" : path));
                if (!File.Exists(file) && avatars is not null && path is not null && path.StartsWith("personae/", StringComparison.Ordinal))
                    file = Path.GetFullPath(Path.Combine(avatars, Path.GetFileName(path)));      // the avatars of the ABV demo (Rocketbox), without a second copy of each
                if (!(file.StartsWith(root, StringComparison.OrdinalIgnoreCase) || (avatars is not null && file.StartsWith(Path.GetFullPath(avatars), StringComparison.OrdinalIgnoreCase))) || !File.Exists(file)) return Results.NotFound();
                var type = Path.GetExtension(file).ToLowerInvariant() switch
                {
                    ".html" => "text/html; charset=utf-8", ".js" => "text/javascript", ".glb" => "model/gltf-binary",
                    ".json" => "application/json", ".md" => "text/plain; charset=utf-8", _ => "application/octet-stream"
                };
                // THE MODELS ARE KEPT BY THE BROWSER (2026-11-26): a Persona or a building (6-13 MB a Persona) is downloaded once; afterwards the browser only asks whether it changed
                // (its date and tag: 304, nothing sent), so entering again does not download the Personae again. The pages and the scripts are still never kept (no-store).
                if (type == "model/gltf-binary")
                {
                    var info = new FileInfo(file);
                    ctx.Response.Headers.CacheControl = "no-cache";
                    return Results.File(file, type, lastModified: info.LastWriteTimeUtc,
                        entityTag: new Microsoft.Net.Http.Headers.EntityTagHeaderValue($"\"{info.Length:x}-{info.LastWriteTimeUtc.Ticks:x}\""));
                }
                return Results.File(file, type);
            });
        }
        return app;
    }

    private static IResult Reply(HttpContext ctx, (int Http, string Body, string? Tokens) r)
    {
        if (r.Tokens is not null) ctx.Response.Headers["MMM-Tokens"] = r.Tokens;
        return Results.Content(r.Body, "application/json", statusCode: r.Http);
    }
}

// A request of a device to be linked to an Account: its code, who approved it, and the key it is given once.
public sealed class LinkRequest
{
    public required string Id { get; init; }
    public required string Code { get; init; }
    public required string Device { get; init; }
    public required DateTimeOffset Until { get; init; }
    public string Status { get; set; } = "pending";
    public string? User { get; set; }
    public string? DeviceId { get; set; }
    public string? Key { get; set; }
    public string StatusNow() => Status == "pending" && DateTimeOffset.UtcNow > Until ? "expired" : Status;
}
