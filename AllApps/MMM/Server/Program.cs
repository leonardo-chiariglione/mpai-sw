using System.Text.Json.Nodes;
using Mpai.Mmm;
using Mpai.Mmm.Client;
using Mpai.Mmm.Server;
using Microsoft.Extensions.Hosting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Mpai.Pgm;

// THE MMM SERVER, ALONE. dotnet run --project AllApps/MMM/Server -- [url] [--demo [seconds|manual]]
// The M-Instance of Use Case 2 behind the MMM-API, its viewer at <url>/viewer/.
// --demo: Use Case 2 is played against it a step at a time (default 3 s apart), for
// the viewer to show; the server stays up after it.
// --demo manual: the presenter decides. In the viewer, Space, the up arrow, the right arrow or
// a click shows the next step; the down arrow (or left arrow) the previous one - the scene
// as it was shown, replayed from a record of each step, nothing is undone in the M-Instance.
// Enter in this window is also "next".
// EVERY PROGRAM THIS ONE STARTS (the CAVs, the taxi driver) KEEPS TWO OF ITS THREADS WAITING FOR WHAT IT WRITES (2027-01-01: nine CAVs took all of them, and the M-Instance answered nobody): threads are
// made as they are needed, not one by one while everybody waits.
ThreadPool.SetMinThreads(256, 256);
var url = args.FirstOrDefault(a => a.StartsWith("http", StringComparison.Ordinal)) ?? "http://127.0.0.1:7099";
var demo = Array.IndexOf(args, "--demo");
var manual = demo >= 0 && demo + 1 < args.Length && args[demo + 1] == "manual";
var pause = demo >= 0 && !manual && demo + 1 < args.Length && double.TryParse(args[demo + 1], out var s) ? s : 3.0;
const int Steps = 19;

var repo = AppContext.BaseDirectory;
Mpai.Core.AimLog.ToConsole();   // why an AIM failed is in the log (2026-12-23: a voice failed and the log did not say why)
while (repo is not null && !Directory.Exists(Path.Combine(repo, "AllApps", "MMM", "Viewer"))) repo = Path.GetDirectoryName(repo.TrimEnd(Path.DirectorySeparatorChar));
if (repo is null) { Console.Error.WriteLine("The repository (AllApps/MMM/Viewer, schemas) is not above this program."); return 1; }

var m = new MInstance(Path.Combine(repo, "Services", "schemas"));
// --door: "open the door when the bell rings" (M3313), its page at <url>/viewer/door.html.
if (args.Contains("--door")) return await DoorUseCase.RunAsync(m, url, repo, args);
// --world: the world of the MMM - the Metaverse Square, buildings with doors, the MPAI building with its meeting room - instead of Use Case 2 (AllApps/MMM/World/world.json).
// --code 123456 (or MMM_CODE): nobody gets anything from the server without the meeting code. --invite A,B,C: the Users that are invited from the start, the first the convener.
var worldMode = args.Contains("--world");
string? Arg(string name) { var i = Array.IndexOf(args, name); return i >= 0 && i + 1 < args.Length ? args[i + 1] : null; }
var code = Arg("--code") ?? Environment.GetEnvironmentVariable("MMM_CODE");
var invite = (Arg("--invite") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
// --identity: no meeting code; whoever asks is named (AllApps/MMM/Server/Identity.cs). --chair Name (default: the first of --invite) is whoever browses on this machine. --invites Anna=token,Bruno=token: the
// personal links of the guests the chair invited (?invite=token). --guests login=Name: the same for people who come through `tailscale serve`. --visitors: anybody else may come in as a visitor,
// to the atrium, which is public, and no further; without it nobody else is answered.
var chairName = Arg("--chair") ?? invite.FirstOrDefault() ?? "Chair";
Dictionary<string, string> Pairs(string? list) => (list ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(p => p.Split('=', 2)).Where(p => p.Length == 2)
    .ToDictionary(p => p[0].Trim(), p => p[1].Trim(), StringComparer.OrdinalIgnoreCase);
var guests = Pairs(Arg("--guests"));                                                                           // login -> name
var tokens = Pairs(Arg("--invites")).ToDictionary(p => p.Value, p => p.Key, StringComparer.Ordinal);            // token -> name
var officerNames = (Arg("--officers") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToHashSet(StringComparer.Ordinal);   // --officers A,B: who else may take the MPAI Officer Account Level (the chair always may)
var hostName = Arg("--host") ?? chairName;                          // whoever browses on this machine (the President); --chair is who convenes the meeting
Identity? identity = args.Contains("--identity") || args.Contains("--tailscale") ? new Identity(chairName, guests, tokens, args.Contains("--visitors"), hostName) : null;
// THE ONE WHO INVITES IS INVITED: the chair (who convenes) and the host (who runs the meeting on this machine) are always the first of the invited, whether or not they are on the list.
if (identity is not null || Arg("--chair") is not null || Arg("--host") is not null)
    invite = [.. new[] { chairName, hostName }.Concat(invite).Concat(tokens.Values).Concat(guests.Values).Distinct()];
// WHAT THE SERVER SAYS IS KEPT IN A FILE (2026-12-03): its window closes with it.
if (worldMode && ServerLog.Start() is { } logFile) Console.WriteLine($"This run is written in {logFile}.");
if (worldMode)
{
    // The people invited and the Secretary: the room has that many seats. WITH ACCOUNTS the invited are the emails of --invite-emails (and the Manager), not the names of --invite
    // (2026-12-03: counting the names left one chair for all the people).
    var emailsInvited = args.Contains("--no-accounts") ? [] : (Arg("--invite-emails") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .Concat(Arg("--invite-emails") is null || Arg("--manager") is null ? [] : new[] { Arg("--manager")! }).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
    if (identity is not null) Mpai.Mmm.Client.Meeting.PlannedSeats = (emailsInvited.Length > 0 ? emailsInvited.Length : invite.Length) + 1;
    World.Setup(m, repo);
    // The Personae a registering human chooses from (AllApps/MMM/Viewer/personae/catalogue): the Rocketbox avatars.
    var catalogue = Path.Combine(repo, "AllApps", "MMM", "Viewer", "personae", "catalogue", "catalogue.json");
    if (File.Exists(catalogue))
    {
        var entries = JsonNode.Parse(File.ReadAllText(catalogue))!.AsArray();
        m.Catalogue = entries.Select(e => (string)e!["Name"]!).ToHashSet(StringComparer.Ordinal);
        m.CatalogueEntries = new JsonArray(entries.Select(e => (JsonNode)new JsonObject { ["Name"] = (string)e!["Name"]!, ["Group"] = (string)e["Group"]!, ["Gender"] = (string)e["Gender"]! }).ToArray());
    }
    // Rocketbox avatars (MIT) of the ABV demo, in turn to the Users that register: five humans, and the Secretary has Persona2.
    m.DefaultModels = ["Persona1.glb", "Male03.glb", "Thalia.glb", "Male05.glb", "Male08.glb", "Persona2.glb"];
    // --models Anna=Thalia.glb,Bruno=Male03.glb: the avatar of each User's Persona (the files of Apps/ABV/AVS/Server/avatars); the others take the list above in turn.
    foreach (var pair in (Arg("--models") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(p => p.Split('=', 2)).Where(p => p.Length == 2))
        m.SetModel($"{pair[0]}-Persona", pair[1]);
}
// THE WORLD GOES ON FROM ITS LAST RUN (2026-11-26, KeptState.cs): the Users that registered, their Personae where they were, the Items, the Rights, the Messages. --state <folder>: where
// the state is kept (default %LOCALAPPDATA%\MPAI\MMM\<M-Instance>-world); --fresh: start as the first time. The demonstrations (Use Case 2, the door) start as the first time, always.
// ACCOUNTS (2026-11-26): in the world, nobody enters without registering and opening an Account with its credentials, then entering with them; --no-accounts: as before (a name is enough).
if (worldMode && !args.Contains("--no-accounts")) m.RequireCredentials = true;
if (identity is not null) identity.Accounts = m.RequireCredentials;
// --manager <email>: the email of the Account of the MMM Chair (2026-11-26); the level is not offered to anybody, the Account with this email is the Manager's.
if (Arg("--manager") is { Length: > 0 } managerEmail) { m.ManagerEmail = managerEmail; Console.WriteLine("The MMM Chair: the Account with the email given by --manager."); }
KeptState? kept = null;
if (worldMode)
{
    kept = new KeptState(m, Arg("--state") ?? KeptState.DefaultFolder(m.ID + "-world"));
    Console.WriteLine(kept.Restore(args.Contains("--fresh")));
    // ONE PASSWORD (2026-12-03): the world shares the list of accounts with MPAI as a Service. A world with its own state folder (--state) keeps to itself unless --accounts <file> names a list.
    if (m.RequireCredentials && (Arg("--accounts") is not null || Arg("--state") is null))
    {
        m.Shared = new Mpai.Accounts.AccountList(Arg("--accounts") ?? Mpai.Accounts.AccountList.DefaultFile);
        var added = m.ShareAccounts();
        Console.WriteLine($"Accounts are shared with Thalia (one password){(added > 0 ? $": {added} of this world added to the list" : "")}.");
    }
}
else
{
    Uc2.Setup(m);
    m.DefaultModels = ["Persona1.glb", "Persona2.glb"];   // the Personae of the Users that join from a client are drawn with these in turn
    Meeting.Setup(m);                                      // the meeting room, its seats, MPAI and the Secretary
}

// What a step means, said under its caption - for the steps whose point is not seen on the stage.
var notes = new Dictionary<int, string>
{
    [4] = "Persona1 is added at Metaverse Square, but nothing can be seen yet: it has no identified data.",
    [5] = "Friend1 operates from the Universe (ULocFriend1): its human is captured there. Until identified, nothing of Friend1 is seen in the M-Instance.",
    [6] = "Identified: now Persona1 exists in the M-Instance, and is seen.",
    [7] = "Persona1 is animated from the identified stream.",
    [11] = "Only now is the Room perceptible: Friend1 can see it.",
    [16] = "Friend1 grants Friend2 the right to enter the Room.",
    [19] = "Access revoked: Friend2's next attempt to enter is refused (403, insufficient rights)."
};
// What the viewer's voice says for each step: what happens, and why.
var speech = new Dictionary<int, string>
{
    [1] = "Human1 registers with the M-Instance, and receives Friend1, the identity its Persona will act under.",
    [2] = "Friend1 buys a parcel of land from the Seller, from the Universe. The transaction also gives Friend1 the rights to add things on the parcel and to move to it.",
    [3] = "Friend1 buys a room, and with it the right to enter it.",
    [4] = "Friend1 adds its Persona at Metaverse Square. Nothing can be seen yet: the Persona has no identified data, and what is not identified does not exist in the M-Instance.",
    [5] = "Friend1 operates from the Universe. There, the data of its human is captured. Until it is identified, nothing of Friend1 is seen in the M-Instance.",
    [6] = "The captured stream is identified. Now Persona1 exists in the M-Instance, and it is seen.",
    [7] = "Friend1 animates its Persona from the identified stream, so the Persona moves as its human does.",
    [8] = "Friend1 signals its presence to the presence service, with a message.",
    [9] = "Friend1 moves its Persona to the parcel, and stops at its edge. It cannot enter the room: the room is not there yet.",
    [10] = "Friend1 places the room on the parcel. The room exists, but nobody can see it yet.",
    [11] = "Friend1 makes the room perceptible. Only now can the room be seen, and so only now can Friend1 enter it.",
    [12] = "Friend1 enters the room.",
    [13] = "Friend1 renders the room to its human, in the Universe, so that the human sees it too.",
    [14] = "Friend1 invites Friend2 with a message: come to my room. Friend2 reads it.",
    [15] = "Friend2 accepts, with a message back to Friend1.",
    [16] = "Friend2 has no right to enter the room yet. Friend1 grants it that right.",
    [17] = "With the right granted, Friend2 enters the room, and the two friends are together.",
    [18] = "Friend2 leaves the room.",
    [19] = "Friend1 revokes the right. Friend2's next attempt to enter is refused: insufficient rights."
};
// Friend1 operates from the Universe: nothing of it is seen until its captured data is identified
// (step 6). Friend2 is already at its place when the Use Case begins.
string[] HiddenAt(int n) => n < 6 ? ["Persona1ID"] : [];

// The record of the steps, for the previous-step key: the scene after each one, and the one shown.
var shots = new List<JsonObject>();
var cursor = 0;
var gate = new object();
void Record() { lock (gate) { shots.Add(m.Snapshot()); cursor = shots.Count - 1; } }
JsonObject Shown() { lock (gate) return shots.Count > 0 ? shots[cursor] : m.Snapshot(); }
void Back() { lock (gate) { if (cursor > 0) cursor--; } }

// One "next" waits at a time: pressing it twice quickly does not skip a step. A step already
// performed is shown again; at the last one performed, the next step is performed.
var next = new SemaphoreSlim(0, 1);
void Next()
{
    lock (gate) { if (cursor < shots.Count - 1) { cursor++; return; } }
    try { next.Release(); } catch (SemaphoreFullException) { }
}

var internalKey = Guid.NewGuid().ToString("N");        // how the services of the M-Instance (MPAI, the Secretary, the ASR Service) get past the meeting code: they are not guests
var avatarFolder = Path.Combine(repo, "Apps", "ABV", "AVS", "Server", "avatars");
// --https-port <port> --public-address <address>[,<address>]: the world also answers https on that port, with a certificate of its own for those addresses (DirectHttps.cs).
var https = int.TryParse(Arg("--https-port"), out var httpsPort)
    ? DirectHttps.Create(httpsPort, (Arg("--public-address") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries),
                         Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MPAI", "MMM", "direct-https.pfx"))
    : null;
if (https is not null) Console.WriteLine($"Also at https on port {https.Port}, with a certificate of this PC's own (a browser warns the first time).");
// THL WEB (2026-12-04): a world with Accounts lets MPAI as a Service of this machine enter the people it has signed in, with a key written beside the world at each start
// (%LOCALAPPDATA%\MPAI\MMM\service-link.json; a world with a state folder of its own writes it there).
var serviceKey = worldMode && m.RequireCredentials ? Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32)) : null;
if (serviceKey is not null)
    try
    {
        var linkFolder = Arg("--state") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MPAI", "MMM");
        Directory.CreateDirectory(linkFolder);
        File.WriteAllText(Path.Combine(linkFolder, "service-link.json"), new System.Text.Json.Nodes.JsonObject { ["Url"] = url.TrimEnd('/') + "/", ["Key"] = serviceKey }.ToJsonString());
    }
    catch (Exception e) { Console.WriteLine($"service-link.json not written ({e.Message}): MPAI as a Service cannot enter people into this world"); }
// --register-only <file> (2026-12-05, "MMM Life" from Thalia-web): a world that stays up behind a public address opens a new Account, for a request that comes from outside this
// machine, only to the emails of the file (one per line). Entering an Account that is there is unchanged.
if (Arg("--register-only") is { Length: > 0 } onlyFile)
    MmmServer.MayRegisterFromOutside = email => File.Exists(onlyFile) && email is { Length: > 0 }
        && File.ReadAllLines(onlyFile).Any(l => string.Equals(l.Trim(), email.Trim(), StringComparison.OrdinalIgnoreCase));
var app = MmmServer.Build(m, url, Path.Combine(repo, "AllApps", "MMM", "Viewer"), manual ? Next : null, manual ? Back : null, manual ? Shown : null, code, Directory.Exists(avatarFolder) ? avatarFolder : null, internalKey, identity, officerNames, https, serviceKey);
// THE A-USERS (2026-11-27): the human commands its A-User from its page, as its H-User (its token): the words written or spoken, and what the A-User says back.
AUserAgents? aUsers = null;
ILanguageModel? thaliaModel = null;      // Thalia's: the same language model
SummaryServices? thaliaVoice = null;
WhisperAsr? aUserEars = null;
// WHICH A-USER (2026-12-01: the Manager may have several): ?a=<its ProcessID>, one of the caller's human's A-Users; without it, the first, as before.
AUserAgent? AUserOfCaller(HttpContext ctx)
{
    if (!(ctx.Request.Headers.Authorization.ToString() is { } auth && auth.StartsWith("Bearer ", StringComparison.Ordinal) && m.ProcessOf(auth["Bearer ".Length..].Trim()) is { } caller
          && m.HumanOf(caller) is { } human)) return null;
    var wanted = ctx.Request.Query["a"].ToString();
    var aUser = wanted.Length > 0 ? (m.AUsersOf(human).Contains(wanted) ? wanted : null) : m.AUserOf(human);
    return aUser is null ? null : aUsers?.Of(aUser);
}
// THE TOKEN OF ONE OF THE CALLER'S OWN A-USERS (2026-12-01, "MMM Life"): the desk of the human's H-User page puts the A-User's Persona in a room or a seat - an MM-Add or an
// MM-Move of the A-User, done with its own token, as at its registration. Only to the H-User of the same human.
app.MapGet("/viewer/auser/token", (HttpContext ctx, string a) =>
{
    if (!(ctx.Request.Headers.Authorization.ToString() is { } auth && auth.StartsWith("Bearer ", StringComparison.Ordinal) && m.ProcessOf(auth["Bearer ".Length..].Trim()) is { } caller
          && !m.IsAUser(caller) && m.HumanOf(caller) is { } human && m.AUsersOf(human).Contains(a) && m.TokenOf(a) is { } token)) return Results.NotFound();
    return Results.Json(new { user = a, token });
});
// A SEAT OF THE APARTMENT FOR THE MANAGER'S PERSONA OR ONE OF ITS A-USERS' (2026-12-01, "MMM Life"): MPAI grants the Right to sit there, as it grants a seat of
// the meeting room; the page then moves the Persona there. Only the Manager's H-User asks; only for the seats of the apartment.
MeetingServices? seatsGiver = null;      // the meeting services, made below: their MPAI grants the seats
Mpai.Mmm.Client.TheatreShow? theatreShow = null;      // the scripted show of the Theatre (MMM show), made below
// MMM SHOW (2026-12-16): the person seated in the auditorium starts the show if none is going on (one at a time); every registered User may.
app.MapGet("/viewer/show/state", (HttpContext ctx) =>
{
    if (!(ctx.Request.Headers.Authorization.ToString() is { } auth && auth.StartsWith("Bearer ", StringComparison.Ordinal) && m.ProcessOf(auth["Bearer ".Length..].Trim()) is { } caller && !m.IsAUser(caller))) return Results.StatusCode(403);
    return theatreShow is null ? Results.NotFound() : Results.Json(theatreShow.Status());
});
app.MapPost("/viewer/show/start", (HttpContext ctx) =>
{
    if (!(ctx.Request.Headers.Authorization.ToString() is { } auth && auth.StartsWith("Bearer ", StringComparison.Ordinal) && m.ProcessOf(auth["Bearer ".Length..].Trim()) is { } caller && !m.IsAUser(caller))) return Results.StatusCode(403);
    return theatreShow is null ? Results.NotFound() : Results.Json(new { started = theatreShow.Start(), running = theatreShow.Running });
});
app.MapPost("/viewer/show/stop", (HttpContext ctx) =>
{
    if (!(ctx.Request.Headers.Authorization.ToString() is { } auth && auth.StartsWith("Bearer ", StringComparison.Ordinal) && m.ProcessOf(auth["Bearer ".Length..].Trim()) is { } caller && !m.IsAUser(caller))) return Results.StatusCode(403);
    return theatreShow is null ? Results.NotFound() : Results.Json(new { stopped = theatreShow.Stop() });
});
app.MapPost("/viewer/life/seat", async (HttpContext ctx, string persona, string seat) =>
{
    if (!(ctx.Request.Headers.Authorization.ToString() is { } auth && auth.StartsWith("Bearer ", StringComparison.Ordinal) && m.ProcessOf(auth["Bearer ".Length..].Trim()) is { } caller
          && !m.IsAUser(caller) && m.HumanOf(caller) is { } human)) return Results.StatusCode(403);
    // a seat of the caller's own home (the Apartment of the Chair, the Villa of anybody else: 2026-12-16)
    if (m.OwnerOfHomeItem(seat) != caller || !System.Text.RegularExpressions.Regex.IsMatch(seat, @"-S\d+$")) return Results.BadRequest("not a seat of your home");
    var holder = m.Get(persona)?.Holder;
    if (holder is null || !(holder == caller || m.AUsersOf(human).Contains(holder))) return Results.StatusCode(403);
    return seatsGiver is not null && await seatsGiver.GrantSeatAsync(holder, persona, seat) ? Results.Ok() : Results.StatusCode(409);
});
// THE DESK HEARS (2026-12-01, "MMM Life"): what the human says at the desk, recognised and given back as text; the page's desk understands it (where the A-Users go, how they are talked to).
app.MapPost("/viewer/desk/hear", async (HttpContext ctx) =>
{
    if (!(ctx.Request.Headers.Authorization.ToString() is { } auth && auth.StartsWith("Bearer ", StringComparison.Ordinal) && m.ProcessOf(auth["Bearer ".Length..].Trim()) is { } speaker)) return Results.Unauthorized();
    if (aUserEars is not { Available: true } ears) return Results.Text("");
    using var ms = new MemoryStream(); await ctx.Request.Body.CopyToAsync(ms);
    // THE NAMES A COMMAND BEGINS WITH ARE TOLD TO THE RECOGNITION (2026-12-31: "Thalia, take me to the mall", spoken, was heard "Failure, take me to the mall")
    var names = new[] { "Thalia", "Secretary", (string?)m.InfoOf(speaker)?["HUserName"] }.Concat(m.AUsersOf(m.HumanOf(speaker) ?? speaker).Select(a => a.Split('-')[0])).Where(n => n is { Length: > 0 }).Distinct();
    return Results.Text((await ears.RecognizeAsync(ms.ToArray(), string.Join(", ", names) + ".")).Trim());
});
// THALIA, TO WHOM ONE TALKS (2026-12-07): what is said to her goes to the language model, which answers as her and says what is to be done; her words are also given as speech.
app.MapPost("/viewer/thalia/ask", async (HttpContext ctx) =>
{
    if (!(ctx.Request.Headers.Authorization.ToString() is { } auth && auth.StartsWith("Bearer ", StringComparison.Ordinal) && m.ProcessOf(auth["Bearer ".Length..].Trim()) is { } caller)) return Results.Unauthorized();
    var asked = await System.Text.Json.Nodes.JsonNode.ParseAsync(ctx.Request.Body) as System.Text.Json.Nodes.JsonObject;
    var said = (string?)asked?["said"] ?? "";
    // INVITATIONS (2026-12-07): the Manager's, whose members' list it is; understood and said back - nothing is sent yet
    if (System.Text.RegularExpressions.Regex.IsMatch(said, @"\binvite\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase))
    {
        var words = m.AccountLevelOf(caller) != MInstance.Manager ? "Only the MMM Chair invites the members."
            : Mpai.Mmm.Server.ThaliaInvites.Words(Mpai.Mmm.Server.ThaliaInvites.Read(said, Mpai.Mmm.Server.ThaliaInvites.Members(Path.Combine(repo, "AllApps", "MMM", "Registry", "people.json")), DateTimeOffset.UtcNow));
        return Results.Json(new { action = "none", reply = words });
    }
    if (said.Length == 0 || thaliaModel is null) return Results.Json(new { action = "none", reply = "I cannot answer now." });
    var names = (asked?["aUsers"] as System.Text.Json.Nodes.JsonArray)?.Select(n => (string?)n ?? "").Where(n => n.Length > 0).ToList() ?? [];
    Console.WriteLine($"Thalia - {caller}: {said}");
    try
    {
        var answer = await Mpai.Mmm.Server.Thalia.AskAsync(thaliaModel, said, (string?)asked?["before"], names,
            Mpai.Mmm.Server.Thalia.Facts(Mpai.Mmm.Client.World.Load(repo), theatreShow?.Running == true, names, (string?)m.InfoOf(caller)?["HUserName"], DateTime.Now));
        Console.WriteLine($"Thalia - answers: {answer.ToJsonString()}");
        if (thaliaVoice is not null && (string?)answer["reply"] is { Length: > 0 } words)
            try { answer["wav"] = Convert.ToBase64String(Mpai.Mmm.Server.DoorUseCase.Wav(await thaliaVoice.SynthesiseAsync(words, "en"))); } catch (Exception e) { Console.WriteLine("Thalia has no voice now: " + e.Message); }
        return Results.Content(answer.ToJsonString(), "application/json");
    }
    catch (Exception e) { Console.WriteLine("Thalia: " + e.Message); return Results.Json(new { action = "none", reply = "I could not answer: " + e.Message }); }
});
// WHAT IS SAID IN MMM LIFE IS READ ONCE, FOR EVERY USER (M3369, 2026-12-27): the sentence goes to Interpretation in Context (PGM-IIC); the page is given who is told what, in which order, and carries out
// what is for the person's own User; the A-Users are given the sentence and carry out what is for them.
app.MapPost("/viewer/understand", async (HttpContext ctx) =>
{
    if (!(ctx.Request.Headers.Authorization.ToString() is { } auth && auth.StartsWith("Bearer ", StringComparison.Ordinal) && m.ProcessOf(auth["Bearer ".Length..].Trim()) is { } caller)) return Results.Unauthorized();
    if (aUsers is null || m.HumanOf(caller) is not { } human) return Results.StatusCode(503);
    var asked = await System.Text.Json.Nodes.JsonNode.ParseAsync(ctx.Request.Body) as System.Text.Json.Nodes.JsonObject;
    var hName = (string?)asked?["name"] ?? "";
    try
    {
        var read = await aUsers.ReaderOf(human).ReadAsync((string?)asked?["said"] ?? "", hName, m.AUsersOf(human).Select(u => u.Split('-')[0]).Append(hName).Where(n => n.Length > 0));
        return read is null ? Results.StatusCode(503) : Results.Json(new { function = read.Function, to = read.To,
            propositions = read.Propositions.Select(x => new { user = x.User, isAction = x.IsAction, action = x.Action, target = x.Target, negative = x.Negative, words = x.Words }),
            relations = read.Relations.Select(x => new { type = x.Type, first = x.First, second = x.Second }) });
    }
    catch (Exception e) { Console.WriteLine("Interpretation in Context: " + e.Message); return Results.StatusCode(503); }
});
// PETE UNDERSTANDS (2026-12-10): what the human says to its H-User becomes the steps the H-User takes; the page performs them.
app.MapPost("/viewer/pete/understand", async (HttpContext ctx) =>
{
    if (!(ctx.Request.Headers.Authorization.ToString() is { } auth && auth.StartsWith("Bearer ", StringComparison.Ordinal) && m.ProcessOf(auth["Bearer ".Length..].Trim()) is { } caller)) return Results.Unauthorized();
    var asked = await System.Text.Json.Nodes.JsonNode.ParseAsync(ctx.Request.Body) as System.Text.Json.Nodes.JsonObject;
    var said = (string?)asked?["said"] ?? "";
    if (said.Length == 0 || thaliaModel is null) return Results.StatusCode(503);
    List<string> Of(string key) => (asked?[key] as System.Text.Json.Nodes.JsonArray)?.Select(n => (string?)n ?? "").Where(n => n.Length > 0).ToList() ?? [];
    try
    {
        var steps = await Mpai.Mmm.Server.Pete.UnderstandAsync(thaliaModel, said, Of("places"), Of("others"), (string?)asked?["home"] ?? "");
        Console.WriteLine($"H-User command - {caller}: {said} - {steps.ToJsonString()}");
        return Results.Content(steps.ToJsonString(), "application/json");
    }
    catch (Exception e) { Console.WriteLine("H-User command: " + e.Message); return Results.StatusCode(503); }
});
// THE SHOW ASKED OF THALIA (2027-01-01: "Thalia, start the show" was taken for conversation): whether the words start or stop it, by the same rule as for everybody else; empty when they do neither.
app.MapPost("/viewer/show/asked", async (HttpContext ctx) =>
{
    if (!(ctx.Request.Headers.Authorization.ToString() is { } auth && auth.StartsWith("Bearer ", StringComparison.Ordinal) && m.ProcessOf(auth["Bearer ".Length..].Trim()) is not null)) return Results.Unauthorized();
    return Results.Text(Mpai.Mmm.Server.Pete.ShowAsked(await new StreamReader(ctx.Request.Body).ReadToEndAsync()) ?? "");
});
// MMM MALL (M3373): what a visitor says in the eyewear shop (nothing: the visitor has just come in). Anna, when the visitor has an A-User of that name, comes to the shop; Pete,
// the manager, comes only when called (2026-12-28: "the manager should not be seen together with anna").
Mpai.Mmm.Server.Mall? mall = null;
const string shopService = "MallShop", clerkUser = "Anna-MallShop", managerUser = "Pete-MallShop";
// A PAIR SENT TO AN ADDRESS IN THE UNIVERSE (2026-12-28): the shop renders it there as an R-Item, an MU-Actuate whose U-Location is the address
void Deliver(string buyer, string pair, string address)
{
    var thing = $"Pair-{pair}-{buyer}-{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}";
    m.AddThing(thing, shopService);
    var done = m.Perform(shopService, new ProcessActionRequest { SourceProcessID = shopService, Action = "MU-Actuate", Complements = new Complements { Nil = thing, At = address } });
    if (done.Http >= 400) throw new InvalidOperationException($"{pair} could not be sent: {done.Response.PaStatus.Code}");
}
app.MapPost("/viewer/mall/say", async (HttpContext ctx) =>
{
    if (!(ctx.Request.Headers.Authorization.ToString() is { } auth && auth.StartsWith("Bearer ", StringComparison.Ordinal) && m.ProcessOf(auth["Bearer ".Length..].Trim()) is { } caller)) return Results.Unauthorized();
    var said = (await new StreamReader(ctx.Request.Body).ReadToEndAsync()).Trim();
    try
    {
        mall ??= new Mpai.Mmm.Server.Mall(repo, thaliaModel, thaliaVoice);
        List<string> staff = [clerkUser, managerUser];
        if (said.Length == 0)
            foreach (var aUser in staff)
                if (aUsers?.Of(aUser) is { } agent)
                    _ = aUser.StartsWith("Anna", StringComparison.Ordinal) ? agent.AttendAsync("Mall", 0, -2.4, 0) : agent.WithdrawAsync("Mall", "MVS", 0, -40, 0);      // behind the shop, out of sight
        var answer = await mall.HeardAsync(caller, said);
        foreach (var sent in answer["acts"]!.AsArray().Where(a => (string?)a!["kind"] == "send"))
            Deliver(caller, (string)sent!["item"]!, (string)sent["to"]!);
        if (answer["acts"]!.AsArray().Any(a => (string?)a!["kind"] == "manager"))
            foreach (var aUser in staff.Where(a => a.StartsWith("Pete", StringComparison.Ordinal)))
                if (aUsers?.Of(aUser) is { } agent) _ = agent.AttendAsync("Mall", 2.8, -2.4, 0);
        return Results.Content(answer.ToJsonString(), "application/json");
    }
    catch (Exception e) { Console.WriteLine("Mall: " + e.Message); return Results.StatusCode(503); }
});
// THE SALE IS A TRANSACTION (M3373; 2026-12-28): the buyer's User pays MV$ to the shop; the shop takes what the M-Instance has as paid, once each.
var taken = new System.Collections.Concurrent.ConcurrentDictionary<string, bool>();
void OpenShop()
{
    m.AddService(shopService, legalPerson: MInstance.MallCo); m.OpenWallet(shopService, 0m);
    // the salesclerk and the manager are the mall service's A-Users, not a visitor's (2026-12-28)
    m.AddAUser(clerkUser, MInstance.MallCo, clerkUser + "-Persona", "catalogue/Medical_Female_01.glb", "Mall");
    m.AddAUser(managerUser, MInstance.MallCo, managerUser + "-Persona", "catalogue/Medical_Male_01.glb", "MVS");
    foreach (var (user, persona) in m.AUsers())       // a visitor's Anna or Pete left at the mall by earlier visits goes back to the Square
        if (m.HumanOf(user) is not null && user.Split('-')[0] is "Anna" or "Pete" && (string?)m.InfoOf(user)?["Location"] == "Mall") m.MoveOut(persona, "MVS");
}
if (m.Get("Mall") is not null) OpenShop();
app.MapPost("/viewer/mall/paid", async (HttpContext ctx, string id) =>
{
    if (!(ctx.Request.Headers.Authorization.ToString() is { } auth && auth.StartsWith("Bearer ", StringComparison.Ordinal) && m.ProcessOf(auth["Bearer ".Length..].Trim()) is { } caller)) return Results.Unauthorized();
    if (m.Get(id)?.Body is not { } t || (string?)t["TransactionStatus"] != "Final" || (string?)t["SenderData"]?["SenderID"] != caller || (string?)t["ReceiverData"]?["ReceiverID"] != shopService) return Results.NotFound();
    var amount = (t["SenderData"]?["SToSPValues"] as System.Text.Json.Nodes.JsonArray ?? []).OfType<System.Text.Json.Nodes.JsonObject>()
                 .Where(v => (string?)v["WalletID"] == MInstance.WalletOf(shopService)).Sum(v => v["Value"]?["Amount"]?.GetValue<decimal>() ?? 0m);
    if (amount <= 0 || !taken.TryAdd(id, true)) return Results.Conflict();
    try
    {
        mall ??= new Mpai.Mmm.Server.Mall(repo, thaliaModel, thaliaVoice);
        return Results.Content((await mall.PaidAsync(caller, (int)amount)).ToJsonString(), "application/json");
    }
    catch (Exception e) { Console.WriteLine("Mall: " + e.Message); return Results.StatusCode(503); }
});
// WHICH EVENT, asked for the person (by their own User, as Leo): Domain Access passes it to whoever manages the events
app.MapPost("/viewer/events", async (HttpContext ctx) =>
{
    if (!(ctx.Request.Headers.Authorization.ToString() is { } auth && auth.StartsWith("Bearer ", StringComparison.Ordinal) && m.ProcessOf(auth["Bearer ".Length..].Trim()) is { } caller)) return Results.Unauthorized();
    var building = Mpai.Mmm.Client.Spatial.EventsQuestion(await new StreamReader(ctx.Request.Body).ReadToEndAsync());
    if (building is null) return Results.NoContent();       // not a question about events: the page goes on as before
    var self = new HttpClient { BaseAddress = new Uri(app.Urls.First()) }; self.DefaultRequestHeaders.Add("X-Mmm-Internal", internalKey);
    using (self) return Results.Text(await Mpai.Mmm.Client.SpatialServices.AskAsync(self, m, caller, "events " + building) ?? "Nobody answers about the events now.");
});
// WHERE AM I, WHERE ARE YOU (N-103): asked by the person's own User, in its own name, of MMM Item PoV and MMM Geometry. own: the User speaks of itself ("I am"); otherwise it is told to the person.
app.MapPost("/viewer/where", async (HttpContext ctx, bool? own) =>
{
    if (!(ctx.Request.Headers.Authorization.ToString() is { } auth && auth.StartsWith("Bearer ", StringComparison.Ordinal) && m.ProcessOf(auth["Bearer ".Length..].Trim()) is { } caller)) return Results.Unauthorized();
    if ((string?)m.InfoOf(caller)?["Persona"] is not { } persona) return Results.Text(own == true ? "I am nowhere in the world." : "You are nowhere in the world.");
    var self = new HttpClient { BaseAddress = new Uri(app.Urls.First()) }; self.DefaultRequestHeaders.Add("X-Mmm-Internal", internalKey);
    using (self) return Results.Text(await Mpai.Mmm.Client.SpatialServices.WhereAsync(self, m, caller, persona, own == true ? "I am" : "You are", own == true ? "my CAV" : "your CAV"));
});
// WHAT THE PERSON'S OWN USER ASKS IN ORDER TO ACT (N-105, RULES.md W28, W36): the page puts the question, it is asked of Domain Access in the User's own name, and the keeper's rule decides what is told.
app.MapPost("/viewer/ask", async (HttpContext ctx) =>
{
    if (!(ctx.Request.Headers.Authorization.ToString() is { } auth && auth.StartsWith("Bearer ", StringComparison.Ordinal) && m.ProcessOf(auth["Bearer ".Length..].Trim()) is { } caller)) return Results.Unauthorized();
    var question = (await new StreamReader(ctx.Request.Body).ReadToEndAsync()).Trim();
    if (question.Length > 200 || question.Split(' ')[0] is not ("pov" or "state" or "items" or "doors" or "plan" or "inside" or "closest" or "free")) return Results.BadRequest();
    var self = new HttpClient { BaseAddress = new Uri(app.Urls.First()) }; self.DefaultRequestHeaders.Add("X-Mmm-Internal", internalKey);
    using (self) return await Mpai.Mmm.Client.SpatialServices.AskForAsync(self, m, caller, question) is { } answer ? Results.Content(answer.ToJsonString(), "application/json") : Results.NoContent();
});
// THE SECRETARY'S ANSWERS TO THE CALLER (N-108): which comes after number n, and which is the last.
app.MapGet("/viewer/secretary/next", (HttpContext ctx, int after) =>
    ctx.Request.Headers.Authorization.ToString() is { } auth && auth.StartsWith("Bearer ", StringComparison.Ordinal) && m.ProcessOf(auth["Bearer ".Length..].Trim()) is { } caller
        ? m.Numbered($"Secretary-{caller}-", after) is var (next, last) ? Results.Json(new { next, last }) : Results.NoContent() : Results.Unauthorized());
// WHETHER WORDS ASK FOR THE PERSON'S MICROPHONE (N-108): "On", "Off", or nothing. To whom they are said does not matter.
app.MapPost("/viewer/microphone", async (HttpContext ctx) =>
    ctx.Request.Headers.Authorization.ToString() is { } auth && auth.StartsWith("Bearer ", StringComparison.Ordinal) && m.ProcessOf(auth["Bearer ".Length..].Trim()) is not null
        ? Results.Text(Mpai.Mmm.Client.SecretaryRequests.Microphone((await new StreamReader(ctx.Request.Body).ReadToEndAsync()).Trim()) ?? "") : Results.Unauthorized());
// WHETHER A STEP THE PERSON'S OWN USER TOOK IS DONE (N-104): the page says what the step was to bring about; the services that hold it are asked in the User's own name. Empty: it is so; else what is wrong.
app.MapPost("/viewer/step/check", async (HttpContext ctx) =>
{
    if (!(ctx.Request.Headers.Authorization.ToString() is { } auth && auth.StartsWith("Bearer ", StringComparison.Ordinal) && m.ProcessOf(auth["Bearer ".Length..].Trim()) is { } caller)) return Results.Unauthorized();
    if ((string?)m.InfoOf(caller)?["Persona"] is not { } persona) return Results.Text("I am nowhere in the world");
    if (await System.Text.Json.Nodes.JsonNode.ParseAsync(ctx.Request.Body) is not System.Text.Json.Nodes.JsonObject step) return Results.BadRequest();
    var self = new HttpClient { BaseAddress = new Uri(app.Urls.First()) }; self.DefaultRequestHeaders.Add("X-Mmm-Internal", internalKey);
    using (self) return Results.Text(await new Mpai.Mmm.Client.StepCheck(self, m, caller, persona).AskedAsync(step) ?? "");
});
app.MapPost("/viewer/auser/forget", (HttpContext ctx) =>                  // the App is started again: its A-Users remember no unfinished order
{
    if (!(ctx.Request.Headers.Authorization.ToString() is { } auth && auth.StartsWith("Bearer ", StringComparison.Ordinal) && m.ProcessOf(auth["Bearer ".Length..].Trim()) is { } caller)) return Results.Unauthorized();
    if (aUsers is not null && m.HumanOf(caller) is { } human) aUsers.Forget(m.AUsers().Where(x => m.HumanOf(x.User) == human).Select(x => x.User).ToList());
    return Results.Ok();
});
app.MapPost("/viewer/auser/command", async (HttpContext ctx) =>
{
    if (AUserOfCaller(ctx) is not { } a) return Results.NotFound();
    await a.CommandAsync(await new StreamReader(ctx.Request.Body).ReadToEndAsync());
    return Results.Ok();
});
app.MapPost("/viewer/auser/speak", async (HttpContext ctx) =>           // 16 kHz, 16 bit, mono PCM: recognised here (Whisper), then the command
{
    if (AUserOfCaller(ctx) is not { } a) return Results.NotFound();
    if (aUserEars is not { Available: true } ears) return Results.Text("");
    using var ms = new MemoryStream(); await ctx.Request.Body.CopyToAsync(ms);
    var text = (await ears.RecognizeAsync(ms.ToArray())).Trim();
    if (text.Length > 0) await a.CommandAsync(text);
    return Results.Text(text);
});
app.MapGet("/viewer/auser/log", (HttpContext ctx, long? since) => AUserOfCaller(ctx) is { } a
    ? Results.Json(new { ready = a.Ready, entries = a.Since(since ?? 0), speech = aUserEars?.Available == true })
    : Results.Json(new { ready = false, entries = Array.Empty<object>(), speech = false }));
app.MapGet("/viewer/auser/speech/{id}", (HttpContext ctx, string id) => AUserOfCaller(ctx)?.SpeechOf(id) is { } wav ? Results.Bytes(wav, "audio/wav") : Results.NotFound());
// A TAXI, CALLED BY A HUMAN AT THE RANK (2026-11-28, M3329): the taxi operator's Service starts a CAV Process when none drives a taxi (TaxiDrivers).
TaxiDrivers? drivers = null;
// THE CAVS OF THE PROVING GROUND, CALLED BY A HUMAN THERE (2026-11-29): its operator brings Alpha, Beta and Gamma to their bays on the Entrance Plaza when they are not there (GroundCavs).
GroundCavs? groundCavs = null;
app.MapPost("/viewer/ground/cavs", (HttpContext ctx) =>
    !(ctx.Request.Headers.Authorization.ToString() is { } auth && auth.StartsWith("Bearer ", StringComparison.Ordinal) && m.ProcessOf(auth["Bearer ".Length..].Trim()) is not null) ? Results.Unauthorized()
    : groundCavs is null ? Results.Json(new { state = "none", text = "This M-Instance has no Proving Ground." }) : Results.Json(groundCavs.Call()));
// MY CAV, CALLED BY ITS OWNER through Pete (2026-12-12): its Service starts the owner's own CAV Process, whose vehicle waits in front of the Apartment (PersonalCavs).
PersonalCavs? personalCavs = null;
app.MapPost("/viewer/cav/call", (HttpContext ctx) =>
    !(ctx.Request.Headers.Authorization.ToString() is { } auth && auth.StartsWith("Bearer ", StringComparison.Ordinal) && m.ProcessOf(auth["Bearer ".Length..].Trim()) is { } owner) ? Results.Unauthorized()
    : personalCavs is null ? Results.Json(new { state = "none", text = "This M-Instance has no CAV to call." }) : Results.Json(personalCavs.Call(owner)));
app.MapPost("/viewer/taxi/call", (HttpContext ctx) =>
    !(ctx.Request.Headers.Authorization.ToString() is { } auth && auth.StartsWith("Bearer ", StringComparison.Ordinal) && m.ProcessOf(auth["Bearer ".Length..].Trim()) is not null) ? Results.Unauthorized()
    : drivers is null ? Results.Json(new { state = "none", text = "This M-Instance has no taxis." }) : Results.Json(drivers.Call()));
// RIDING A TAXI OR A CAV (2026-12-28, W36): decided by the User Process here; the page sends what its person did and shows what comes back.
Rides? rides = null;
string? RiderOfCaller(HttpContext ctx) => ctx.Request.Headers.Authorization.ToString() is { } auth && auth.StartsWith("Bearer ", StringComparison.Ordinal) && m.ProcessOf(auth["Bearer ".Length..].Trim()) is { } rider ? rider : null;
app.MapGet("/viewer/ride", async (HttpContext ctx, long? since) => RiderOfCaller(ctx) is not { } user ? Results.Unauthorized() : rides is null ? Results.NotFound() : Results.Json(await rides.GetAsync(user, since ?? 0)));
app.MapPost("/viewer/ride", async (HttpContext ctx) =>
{
    if (RiderOfCaller(ctx) is not { } user) return Results.Unauthorized();
    if (rides is null) return Results.NotFound();
    var said = await System.Text.Json.JsonSerializer.DeserializeAsync<System.Text.Json.Nodes.JsonObject>(ctx.Request.Body);
    return Results.Json(await rides.DoAsync(user, (string?)said?["do"] ?? "", (string?)said?["words"], (bool?)said?["yes"] ?? false));
});
await app.StartAsync();
Console.WriteLine($"M-Instance {m.ID} on {url}; its viewer at {url.TrimEnd('/')}/viewer/");
if (kept is not null)
{
    _ = Task.Run(() => kept.KeepAsync(app.Lifetime.ApplicationStopping));
    app.Lifetime.ApplicationStopping.Register(() => { try { kept.Save(); Console.WriteLine($"The state of the M-Instance is kept in {kept.Folder}."); } catch (Exception e) { Console.Error.WriteLine("keeping the state: " + e.Message); } });
}
// The meeting's Processes: MPAI and the Secretary, acting through the MMM-API like any Process.
// The ASR Service recognises with Whisper (from Access: the L3 of ASR declares the program and the model), if they can be had.
// --no-asr: no speech recognition (no Whisper): no minutes, and the participants write to the Secretary.
var noAsr = args.Contains("--no-asr");
var whisper = new WhisperAsr(repo);
if (noAsr) Console.WriteLine("No speech recognition (--no-asr): the participants write to the Secretary.");
else if (whisper.Available) Console.WriteLine("Whisper starts for the ASR Service after the language model is loaded (the model loads in a few seconds).");
else Console.WriteLine("Whisper (the program and the model the L3 of ASR declares) is not in Access: the ASR Service finds no words.");
// --meeting-demo [seconds]: the bots of the meeting use case play it against this server, a step at a time (default 5 s apart), for the viewer - open /viewer/?look=12,0 -
// to show. The bots have no voices, so the ASR Service recognises the words of a script instead of Whisper.
var meetingDemo = Array.IndexOf(args, "--meeting-demo");
var meetingPause = meetingDemo >= 0 && meetingDemo + 1 < args.Length && double.TryParse(args[meetingDemo + 1], out var mp) ? mp : 5.0;
var inside = new HttpClient { BaseAddress = new Uri(url) }; inside.DefaultRequestHeaders.Add("X-Mmm-Internal", internalKey);
if (worldMode) theatreShow = new Mpai.Mmm.Client.TheatreShow(m, inside, Path.Combine(repo, "Apps", "MMM", "SHOW", "Show"));
// TWO ANNAS ON THE STAGE (2026-12-22): a world kept from before the show had its own names (Anna-Show) has the Anna-Persona of the first slice still standing on the stage. Only the show's is taken away:
// a person who registered as Anna holds its own Anna-Persona.
if (m.Get("Anna-Persona") is { Holder: "TheatreShow" }) { m.Remove("Anna-Persona"); Console.WriteLine("The Anna of an earlier show, kept from an earlier run, is taken off the stage."); }
rides = new Rides(m, inside, repo, () => personalCavs, () => drivers);
var meeting = new MeetingServices(inside, m, meetingDemo >= 0 ? MeetingUseCase.ScriptedRecognizer() : !noAsr && whisper.Available ? whisper.RecognizeAsync : null) { TranscribeAlways = meetingDemo >= 0 };
seatsGiver = meeting;
// --llm llama3.1: the language model of the Secretary and of the summary (default llama3.2:3b, which fits on a 4 GB card and leaves the processor to Whisper).
var llm = Arg("--llm") ?? "llama3.2:3b";
// THE LANGUAGE MODEL FIRST, THEN WHISPER (as the door demo, N-48): both use the card; the model loaded after Whisper reads and writes 2.3 times slower. Ollama is asked to load the model and keep it; when it is loaded - or cannot be reached - Whisper starts.
if (!noAsr && whisper.Available)
    _ = Task.Run(async () =>
    {
        try
        {
            await new OllamaModel(llm).LoadAsync();
            Console.WriteLine($"The language model {llm} is loaded; Whisper starts.");
        }
        catch (Exception e) { Console.WriteLine($"The language model {llm} could not be loaded ({e.Message}); Whisper starts anyway."); }
        whisper.Start();
    });
// The summary, for who asks (--no-summary: none): the language model and the voices are asked only when somebody does.
using var summary = new SummaryServices(repo, llm);
if (!args.Contains("--no-summary")) { meeting.Summarise = summary.SummariseAsync; meeting.Translate = summary.TranslateAsync; meeting.Synthesise = summary.SynthesiseAsync; }
// What the Secretary understands when a participant speaks to it: the JSON Interface of the Voice Command Interface, with the Application Context of the Secretary (the language model is loaded at the first request).
using var secretaryUnderstands = new SecretaryInterpreter(repo, llm);
if (!args.Contains("--no-summary")) meeting.Interpret = secretaryUnderstands.InterpretAsync;
meeting.SecretaryOnCreation = args.Contains("--world");      // in the world of Thalia the Secretary comes when a meeting is created: the convener's A-User (2026-12-17)
// THE SECRETARY IS A ROLE, NOT A USER (2026-12-18, the user: "there is no user as Secretary: that is a role played in the MMM meeting"): in this world the room has no Secretary Persona of its own; one kept
// from an earlier run (it stood in the Square) is taken away. The convener's A-User plays the role when a meeting is created.
if (meeting.SecretaryOnCreation && m.Get(Meeting.SecretaryPersona) is not null) { m.Remove(Meeting.SecretaryPersona); Console.WriteLine("The room's own Secretary Persona, kept from an earlier run, is taken out of the Square: the Secretary is a role of an A-User."); }
await meeting.StartAsync();
// CreateMeeting (2026-12-10): the Process an Officer or the MMM Chair calls to create a meeting in this world.
// the invitations go from the mailbox of MPAI as a Service (mail.json, Set-Mail.ps1), when this machine has one
Mpai.Mas.Server.SmtpMailSender? invitations = null;
try { invitations = Mpai.Mas.Server.SmtpMailSender.Load(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MPAI", "MAS", "mail.json")); }
catch (Exception e) { Console.Error.WriteLine("mailbox: " + e.Message); }
var createMeeting = new CreateMeetingProcess(inside, m, meeting, Path.Combine(repo, "AllApps", "MMM", "Registry", "people.json"),
    invitations is null ? null : invitations.Send, Environment.GetEnvironmentVariable("THL_MMM_ADDRESS") is { Length: > 0 } publicAt ? publicAt : "https://thalia.mpai.community:4443",
    // an invitation lets the guest into Thalia: the emails go on the list this world is given (--register-only), once each
    Arg("--register-only") is { Length: > 0 } listFile ? emails =>
    {
        lock (listFile)
        {
            var have = File.Exists(listFile) ? File.ReadAllText(listFile) : "";
            var known = new HashSet<string>(have.Split('\n').Select(l => l.Trim()), StringComparer.OrdinalIgnoreCase);
            var add = emails.Select(e => e.Trim()).Where(e => e.Length > 0 && known.Add(e)).ToList();
            if (add.Count > 0) File.AppendAllText(listFile, (have.Length > 0 && !have.EndsWith('\n') ? Environment.NewLine : "") + string.Join(Environment.NewLine, add) + Environment.NewLine);
        }
    } : null);
createMeeting.Start();
_ = Task.Run(async () => { while (true) { try { await createMeeting.PumpAsync(); } catch (Exception e) { Console.Error.WriteLine("create meeting: " + e.Message); } await Task.Delay(300); } });
// The A-Users of the world (with Accounts): each with its agent and its A-User Module; the language model of the Secretary (Ollama keeps one copy), the voices of the summary.
if (m.RequireCredentials)
{
    aUserEars = !noAsr && whisper.Available ? whisper : null;
    aUsers = new AUserAgents(m, inside, AUserAgents.PlacesOf(repo), AUserAgents.DoorsOf(repo), new OllamaModel(llm) { KeepAlive = "2m" }, new AUserAgents.Voice(summary), repo);
    aUsers.MaleVoice = new AUserAgents.Voice(summary, male: true);
    aUsers.OrdersFolder = kept is null ? null : Path.Combine(kept.Folder, "waiting-orders");
    if (args.Contains("--fresh") && aUsers.OrdersFolder is { } old && Directory.Exists(old)) Directory.Delete(old, true);
    // What the humans taught their A-Users (N-82), kept with the world's state; --fresh keeps it aside, as the state
    var taught = kept is null ? null : Path.Combine(kept.Folder, "taught.json");
    if (args.Contains("--fresh") && taught is not null && File.Exists(taught)) File.Move(taught, Path.Combine(kept!.Folder, $"taught-{DateTime.Now:yyyy-MM-dd-HHmmss}.json"));
    aUsers.Lessons = new Lessons(taught);
    thaliaModel = new OllamaModel(llm) { KeepAlive = "2m" }; thaliaVoice = summary;
    aUsers.GrantSeat = async (user, persona, seat) => seatsGiver is not null && await seatsGiver.GrantSeatAsync(user, persona, seat);
    aUsers.CallCav = owner => personalCavs?.Call(owner);      // an A-User boards its human's CAV (2026-12-27)
    _ = Task.Run(() => aUsers.KeepAsync(app.Lifetime.ApplicationStopping));
    // WHEN THE PEOPLE LEAVE (2026-12-09, the user): the A-Users of a human not heard from for --hibernate-after minutes (default 10) hibernate; with --idle-exit <minutes> the world ends when
    // no human has been heard from for that long and no A-User is awake (it is started again by the next press of an App). A meeting's world (Run-Meeting) is given neither: its convener ends it.
    double Minutes(string name, double otherwise) => Arg(name) is { } t && double.TryParse(t, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v) ? v : otherwise;
    var hibernateAfter = TimeSpan.FromMinutes(Minutes("--hibernate-after", 10));
    TimeSpan? idleExit = Arg("--idle-exit") is null ? null : TimeSpan.FromMinutes(Minutes("--idle-exit", 20));
    var worldStarted = DateTimeOffset.UtcNow;
    _ = Task.Run(async () =>
    {
        while (!app.Lifetime.ApplicationStopping.IsCancellationRequested)
        {
            try { await Task.Delay(TimeSpan.FromSeconds(30), app.Lifetime.ApplicationStopping); } catch (OperationCanceledException) { break; }
            try
            {
                var now = DateTimeOffset.UtcNow;
                // KEPT WHILE SOMEBODY HAS AN MMM APP OPEN (2026-12-29: unloaded after 2 quiet minutes, the next order waited for it to load): an open page asks the world all the time; 2 minutes
                // after the last has gone, the model leaves the card
                if (m.HumanSeen.Any(h => h.Key.EndsWith("-human", StringComparison.Ordinal) && h.Key != $"{TaxiDrivers.Driver}-human" && now - h.Value < TimeSpan.FromSeconds(90)))
                    try { await new OllamaModel(llm).LoadAsync(); } catch (Exception e) { Console.Error.WriteLine("language model: " + e.Message); }
                foreach (var user in aUsers.Running.ToList())
                {
                    var seen = m.HumanOf(user) is { } human && m.HumanSeen.TryGetValue(human, out var at) ? at : worldStarted;
                    if (now - seen > hibernateAfter) aUsers.Hibernate([user]);
                }
                var last = m.HumanSeen.Where(h => h.Key.EndsWith("-human", StringComparison.Ordinal) && h.Key != $"{TaxiDrivers.Driver}-human").Select(h => h.Value).DefaultIfEmpty(worldStarted).Max();      // people only: the Services and the taxi operator's driver, kept loaded, are nobody's presence
                if (idleExit is { } ends && now - (last > worldStarted ? last : worldStarted) > ends && !aUsers.Any)
                {
                    Console.WriteLine($"Nobody has been in the MMM for {ends.TotalMinutes:0} minutes: the world ends and frees its memory.");
                    app.Lifetime.StopApplication();
                }
            }
            catch (Exception e) { Console.Error.WriteLine("idle: " + e.Message); }
        }
    });
    Console.WriteLine("A-Users: each deployed A-User runs its A-User Module (PGM-AUA); its human commands it from its page.");
}
if (m.RequireCredentials && Arg("--invite-emails") is { Length: > 0 } emails)
{
    // WITH ACCOUNTS the invited are the emails of their Accounts, the chair's first; the names of --invite are not used to name anybody.
    meeting.PreinviteEmails(emails.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
    Console.WriteLine($"Invited (the emails of their Accounts): {emails} (the first convenes the meeting).");
}
else meeting.Preinvite(invite);
if (invite.Length > 0 && !(m.RequireCredentials && Arg("--invite-emails") is { Length: > 0 })) Console.WriteLine($"Invited from the start: {string.Join(", ", invite)} (the first convenes the meeting).");
// --until 19:00 (today, or tomorrow if it has passed) or --hours 2: when the meeting ends; its rights end with it. Without either, the convener ends it.
if (Arg("--until") is { } until && TimeSpan.TryParse(until, out var clock)) { var at = DateTime.Today + clock; if (at < DateTime.Now) at = at.AddDays(1); meeting.EndsAt = new DateTimeOffset(at); }
else if (Arg("--hours") is { } hours && double.TryParse(hours, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var h)) meeting.EndsAt = DateTimeOffset.UtcNow.AddHours(h);
if (meeting.EndsAt is { } ends) Console.WriteLine($"The meeting ends at {ends.ToLocalTime():HH:mm}: its rights end with it.");                                      // the first of --invite is the convener, the others are invited
_ = Task.Run(async () => { while (true) { try { await meeting.PumpAsync(); } catch (Exception e) { Console.Error.WriteLine("meeting: " + e.Message); } await Task.Delay(200); } });
if (m.Get(ProvingGround.ID) is not null)        // the CAV Proving Ground: its Service gives the Rights to change its conditions and runs its traffic lights
{
    var provingGround = new ProvingGroundService(inside, m) { RandomRed = args.Contains("--random-red") };      // --random-red: now and then every light is held red (a CAV stopped by the world)
    _ = Task.Run(async () => { while (true) { try { await provingGround.PumpAsync(); } catch (Exception e) { Console.Error.WriteLine("proving ground: " + e.Message); } await Task.Delay(500); } });
    Console.WriteLine("CAV Proving Ground: at the east end of Street y=-66 of the city.");
    groundCavs = new GroundCavs(m, repo, url, kept?.Folder ?? Path.Combine(Path.GetTempPath(), "MMM"));
    // ALPHA, BETA AND GAMMA STAND AT THEIR BAYS FROM THE START (2026-12-30): the button that asked for them is gone, so the operator brings them once the M-Instance listens,
    // and again should one of them have stopped.
    var ground = groundCavs;
    _ = Task.Run(async () => { await Task.Delay(TimeSpan.FromSeconds(30)); while (true) { try { var a = ground.Call(); if ((string?)a["state"] == "none") Console.Error.WriteLine("proving ground CAVs: " + a["text"]); } catch (Exception e) { Console.Error.WriteLine("proving ground CAVs: " + e.Message); } await Task.Delay(TimeSpan.FromMinutes(2)); } });
}
if (m.TokenOf(Geometry.Service) is not null)    // the Geometry Service answers the places of the world to a Process that asks (the CAV: where the Proving Ground is)
{
    var spatial = new SpatialServices(inside, m, World.Load(repo), () => theatreShow?.Running == true);
    _ = Task.Run(async () => { while (true) { try { await spatial.PumpAsync(); } catch (Exception e) { Console.Error.WriteLine("spatial: " + e.Message); } await Task.Delay(50); } });
    var geometry = new GeometryService(inside, m, World.Load(repo));
    _ = Task.Run(async () => { while (true) { try { await geometry.PumpAsync(); } catch (Exception e) { Console.Error.WriteLine("geometry: " + e.Message); } await Task.Delay(300); } });
    Console.WriteLine("Geometry Service: answers the places of the world.");
}
if (m.Get("Taxi-1") is not null)                // the taxis of the Square: their Service hires them to the CAV Processes that ask, and takes them back (M3329)
{
    var taxis = new TaxiService(inside, m);
    _ = Task.Run(async () => { while (true) { try { await taxis.PumpAsync(); } catch (Exception e) { Console.Error.WriteLine("taxis: " + e.Message); } await Task.Delay(300); } });
    Console.WriteLine($"Taxis: {Taxis.Bays.Count} at the rank on Rank Street.");
    if (PersonalCavs.SendHome(m, World.Load(repo)) is { Count: > 0 } home) Console.WriteLine($"Put in front of their owners' homes: {string.Join(", ", home)}.");
    personalCavs = new PersonalCavs(m, repo, url, kept?.Folder ?? Path.Combine(Path.GetTempPath(), "MMM"));
    drivers = new TaxiDrivers(m, repo, url, kept?.Folder ?? Path.Combine(Path.GetTempPath(), "MMM"));
    // four other CAVs drive about while somebody is riding (CityCavs)
    var city = new CityCavs(repo, url, kept?.Folder ?? Path.Combine(Path.GetTempPath(), "MMM"), () => rides?.AnyoneRiding == true);
    _ = Task.Run(async () => { while (true) { try { city.Pump(); } catch (Exception e) { Console.Error.WriteLine("city CAVs: " + e.Message); } await Task.Delay(5000); } });
    // THE MODEL IS LOADED AT LAUNCH, BESIDE EVERYTHING ELSE (2026-12-29, W41). A driver that has waited may not name its Routes: "first" and "second" are understood all the same, which is what matters.
    if (worldMode) { var keep = drivers; app.Lifetime.ApplicationStopping.Register(keep.End); _ = Task.Run(() => keep.KeepAsync(app.Lifetime.ApplicationStopping)); }
}
var minutesShown = 0;
_ = Task.Run(async () => { while (true) { try { await meeting.PumpSummaryAsync(); } catch (Exception e) { Console.Error.WriteLine("summary: " + e.Message); } await Task.Delay(300); } });
_ = Task.Run(async () => { while (true) { try { await meeting.PumpRunningSummariesAsync(); } catch (Exception e) { Console.Error.WriteLine("running summary: " + e.Message); } await Task.Delay(2000); } });   // a summary asked by voice grows as the meeting goes on
_ = Task.Run(async () => { while (true) { try { await meeting.PumpDialogueAsync(); } catch (Exception e) { Console.Error.WriteLine("dialogue: " + e.Message); } await Task.Delay(300); } });
_ = Task.Run(async () => { while (true) { try { await meeting.PumpAsrAsync(); } catch (Exception e) { Console.Error.WriteLine("asr: " + e.Message); } await Task.Delay(200); } });
_ = Task.Run(async () => { while (true) { var minutes = meeting.TheMinutes; while (minutesShown < minutes.Count) Console.WriteLine("minutes: " + minutes[minutesShown++]); await Task.Delay(200); } });
if (meetingDemo >= 0)
{
    using var bots = new HttpClient { BaseAddress = new Uri(url) };
    m.Caption = "A meeting in the MMM"; m.Say = "A meeting in the M M M: three participants and the Secretary meet in a room, through the M M M A P I only.";
    await Task.Delay(TimeSpan.FromSeconds(meetingPause));
    var record = await MeetingUseCase.RunAsync(bots, m, meeting, async (step, note) =>
    {
        Console.WriteLine(step);
        m.Caption = step; m.Note = note; m.Say = note;
        await Task.Delay(TimeSpan.FromSeconds(meetingPause));
    });
    m.Caption = "The meeting is over"; m.Note = null; m.Say = "The meeting is over.";
    Console.WriteLine("Meeting use case done.");
}
if (demo >= 0)
{
    using var http = new HttpClient { BaseAddress = new Uri(url) };
    m.Hidden = HiddenAt(0);
    if (manual)
    {
        m.Manual = true;
        m.Caption = "Use Case 2: Friends meet in the metaverse";
        m.Say = "Use Case 2: two friends meet in the metaverse. Friend2 is already at its place. Friend1 will register, buy a parcel and a room, bring its Persona in, and invite Friend2.";
        Record();
        Console.WriteLine("Manual: Space / up arrow / right arrow / click in the viewer, or Enter here, shows the next step; down arrow the previous one.");
        _ = Task.Run(() => { while (Console.ReadLine() is not null) Next(); });
        await next.WaitAsync();
    }
    else await Task.Delay(TimeSpan.FromSeconds(pause * 2));
    await Uc2.RunAsync(http, m, async (step, r) =>
    {
        Console.WriteLine($"{step,-48} {Uc2.Said(r)}");
        var n = int.TryParse(step.AsSpan(0, 2), out var k) ? k : 0;
        m.Caption = $"Step {n} of {Steps}: {step[3..]}";
        m.Note = notes.GetValueOrDefault(n);
        m.Say = speech.GetValueOrDefault(n);
        m.Hidden = HiddenAt(n);
        if (manual) { Record(); if (n < Steps) await next.WaitAsync(); }
        else await Task.Delay(TimeSpan.FromSeconds(pause));
    });
    m.Caption = "Use Case 2 done: all " + Steps + " steps";
    m.Note = null;
    m.Say = "The use case is complete: all " + Steps + " steps.";
    m.Manual = manual;
    if (manual) Record();
    Console.WriteLine("Use Case 2 done.");
}
await app.WaitForShutdownAsync();
return 0;
