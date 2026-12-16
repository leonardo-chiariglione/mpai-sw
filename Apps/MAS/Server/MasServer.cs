using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System.Security.Cryptography.X509Certificates;

using Mpai.Aif.PortData;
using AIF.Bout;
using AIF.Trust;
using System.Security.Cryptography;

namespace Mpai.Mas.Server;

// The MPAI-MAS V1.1 API over a Module runner.
//
// KNOWS NO APPLICATION. No Module name, no AIM name, no Data Type literal
// appears below. The Module name arrives in a request body, the Data Types
// arrive in URL segments, and the codecs come from a registry. Adding an
// application means writing a host; adding a Data Type means writing a codec.
// Neither means editing this file.
//
// ROUTES, from the specification:
//   POST   /MPAI/AIFU/Controller                                -> 201 {id}
//   POST   /MPAI/AIFU/{cid}/MODULE/Start        {"module": "x"} -> 200 {state}
//   GET    /MPAI/AIFU/{cid}/MODULE/{mid}                        -> 200 {state}
//   GET    /MPAI/AIFU/{cid}/MODULE/{mid}/Pause                  -> 200 {state}
//   GET    /MPAI/AIFU/{cid}/MODULE/{mid}/Resume                 -> 200 {state}
//   GET    /MPAI/AIFU/{cid}/MODULE/{mid}/Stop                   -> 200
//   POST   /MPAI/AIFU/{cid}/MODULE/{mid}/Input/{DataType}/{PortNumber}   -> 200
//   GET    /MPAI/AIFU/{cid}/MODULE/{mid}/Output/{DataType}/{PortNumber}  -> 200 application/json
//
// A BOUNDARY PORT IS TWO PATH SEGMENTS (MPAI-MAS V1.1, API 1): the Data Type in canonical form, its Header, and the Port Number, always present. The
// form <DataType>#<PortNumber> is not used in a URL, where # begins a fragment. The body is the JSON object of the Data Type (application/json).
//   POST   /MPAI/AIFU/{cid}/MODULE/{mid}/Output/{DataType}/{PortNumber}/Bout        -> 201 the Bout | 202 {BoutID}
//   GET    /MPAI/AIFU/{cid}/MODULE/{mid}/Output/{DataType}/{PortNumber}/Bout        -> 200 the Bout in force
//   DELETE /MPAI/AIFU/{cid}/MODULE/{mid}/Output/{DataType}/{PortNumber}/Bout        -> 200 the CloseBout Trust Message
//   POST   /MPAI/AIFU/{cid}/MODULE/{mid}/Input/{DataType}/{PortNumber}/Bout         -> 201 (the Bout of the RCA accepted)
//   POST   /MPAI/AIFU/{cid}/MODULE/{mid}/Input/{DataType}/{PortNumber}/Bout/Close   -> 200
//   DELETE /MPAI/AIFU/Controller/{cid}                          -> 200
//
// MODULE, not AIW. The old server used /AIW/ throughout and was non-conformant
// on every route regardless of how its ports were keyed.
public sealed class MasServer
{
    private const string Prefix = "/MPAI/AIFU";

    // WHAT THIS SERVICE OFFERS, if anything. A Service with no catalogue serves
    // Modules to clients that already know which one they want; a Service with
    // one also tells a client what Apps it has, so a client holding no
    // application can be handed one.
    public AppCatalogue Catalogue { get; init; } = AppCatalogue.Scan(null);

    // A Controller that serves ONE User, whose Module nobody else shares (Thalia's local Controller of an App): Pause and Resume then act on the Module, not only on the state label.
    public bool ExclusiveControl { get; init; }

    // WHICH APPS EACH COLLECTION SHOWS. Unless set, the catalogue's Apps are the
    // default collection and there are no others - today's behaviour exactly.
    private AppOffer? offer;
    public AppOffer Offer { get => offer ??= AppOffer.FromCatalogue(Catalogue); init => offer = value; }

    private readonly IModuleRunner runner;
    private readonly PortDataCodecs codecs;
    private readonly string listenUrl;
    private readonly string? bearerToken;

    // The certificate to present, or null to let Kestrel choose - which on a
    // loopback address means the development certificate, and anywhere else
    // means the caller should not have got this far. The server package neither
    // creates nor renews: it presents what the platform placed on disk.
    private readonly X509Certificate2? certificate;

    // The intermediates presented WITH the certificate, so a client can build a
    // path to a root it already trusts. Not a store of what this server trusts.
    private readonly X509Certificate2Collection? authority;

    // One SCI per Controller Instance created by the RCA.
    private readonly ConcurrentDictionary<string, Sci> instances = new();

    // WHO IS USING THE SERVICE NOW. A client names itself with a random
    // identifier, made when it starts, on every request (header MPAI-Client); one
    // person's client uses several Controller Instances - one for MPAI-MAS, one
    // per App - so they are counted by that identifier, not by instance. A client
    // counts while it is open: it says goodbye when it closes (POST /Leave), and
    // while open it makes a request at least every 30 seconds, so one that crashes
    // or loses its connection drops out after 90.
    private readonly ConcurrentDictionary<string, DateTimeOffset> clients = new();
    private static readonly TimeSpan ActiveWindow = TimeSpan.FromSeconds(90);

    public MasServer(
        IModuleRunner runner,
        PortDataCodecs codecs,
        string listenUrl,
        string? bearerToken = null,
        X509Certificate2? certificate = null,
        X509Certificate2Collection? authority = null)
    {
        this.runner      = runner;
        this.codecs      = codecs;
        this.listenUrl   = listenUrl;
        this.bearerToken = bearerToken;
        this.certificate = certificate;
        this.authority   = authority;
    }

    private sealed class Sci
    {
        public string Id { get; init; } = string.Empty;

        // The client that made it (header MPAI-Client): when that client leaves, or
        // is heard from no more, the session of this Controller Instance closes.
        public string Client { get; init; } = string.Empty;

        // The person in whose name it was made (N-74): the email of the session given with it (MPAI-Session), or null.
        public string? Person { get; init; }

        // Module Instance id -> running Module.
        public ConcurrentDictionary<string, ModuleInstance> Modules { get; } = new();

        public DateTime Made { get; } = DateTime.UtcNow;

        // THE CONTROLLER OF THE SCI AS A TRUST ANCHOR: its key signs the Bouts it gives on output Ports and the Instance Credential it issues to the
        // RCA (MPAI-MAS V1.1, API 2.1), with which the RCA gives Bouts on input Ports.
        public ECDsa Key { get; } = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        public BoutCredentials? Credentials { get; set; }
        private int nextBout = 32768 + RandomNumberGenerator.GetInt32(1 << 20);
        public int NewBoutId() => Interlocked.Increment(ref nextBout);
    }

    private sealed class ModuleInstance
    {
        public string Id { get; init; } = string.Empty;
        public string Name { get; init; } = string.Empty;
        // What the runner is told to address the Module by: the Module Instance itself when it has a Module of its own (IInstanceModuleRunner), else the Module.
        public string Key { get; init; } = string.Empty;
        public string State { get; set; } = "ACTIVE";
        public DateTimeOffset Changed { get; set; } = DateTimeOffset.UtcNow;

        // Boundary inputs buffered until the run. Keyed "DataType#PortNumber".
        public Dictionary<string, string> Inputs { get; } = new();

        // Outputs of the last completed run, same keying. Null before a run.
        public Dictionary<string, string>? Outputs { get; set; }

        // The Bouts in force: given on output Ports, received on input Ports, keyed "DataType#PortNumber".
        public ConcurrentDictionary<string, BoutGiver> OutputBouts { get; } = new();
        public ConcurrentDictionary<string, BoutReceiver> InputBouts { get; } = new();

        // One run at a time per Module. A run holds models and takes seconds;
        // two overlapping runs would interleave their boundaries.
        public SemaphoreSlim Gate { get; } = new(1, 1);
    }

    public async Task RunAsync()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls(listenUrl);
        builder.Logging.ClearProviders();

        // ONE LINE, AND IT IS THE WHOLE OF TLS. Kestrel negotiates from a
        // certificate held in memory, identically on Windows and Linux. This is
        // why the listener had to be Kestrel: HttpListener binds a certificate
        // to a port administratively on Windows and cannot serve HTTPS on Linux
        // at any price, so with it there was no OS-independent HTTPS layer to
        // write. Here the platform difference is reduced to a file path.
        if (certificate is not null)
            builder.WebHost.ConfigureKestrel(
                options => options.ConfigureHttpsDefaults(https =>
                {
                    https.ServerCertificate = certificate;

                    // A CLIENT THAT CANNOT BUILD THE CHAIN REFUSES BEFORE ASKING.
                    // It sends no request, so the server sees nothing and reports
                    // nothing - the failure is visible only at the client, as a
                    // trust error. Presenting the intermediates is what prevents it.
                    if (authority is not null && authority.Count > 0)
                        https.ServerCertificateChain = authority;
                }));

        var app = builder.Build();
        app.Run(HandleAsync);

        Console.WriteLine($"{Stamp} [MAS] Listening on {listenUrl}");
        Console.WriteLine(certificate is null
            ? "[MAS] No certificate supplied - Kestrel default."
            : $"[MAS] Certificate: {certificate.Subject} (expires {certificate.NotAfter:u})");
        Console.WriteLine($"{Stamp} [MAS] Data Types: {string.Join(", ", codecs.KnownDataTypes)}");
        Console.WriteLine(bearerToken is null
            ? "[MAS] No bearer token configured - every caller is accepted."
            : "[MAS] Bearer token required.");

        await app.RunAsync();
    }

    private async Task HandleAsync(HttpContext ctx)
    {
        try
        {
            if (!Authorised(ctx))
            {
                await Write(ctx, 401, "text/plain", "Unauthorised.");
                return;
            }

            var path   = (ctx.Request.Path.Value ?? string.Empty).TrimEnd('/');
            var method = ctx.Request.Method;

            var client = ctx.Request.Headers["MPAI-Client"].ToString();
            if (client.Length is > 0 and <= 64) clients[client] = DateTimeOffset.UtcNow;

            if (!path.StartsWith(Prefix, StringComparison.Ordinal))
            {
                await Write(ctx, 404, "text/plain", "Not an MPAI AIFU route.");
                return;
            }

            // Segments after the prefix.
            var rest = path.Substring(Prefix.Length).Trim('/');
            var segs = rest.Length == 0
                ? Array.Empty<string>()
                : rest.Split('/');

            // POST /Leave - the caller is closing: it no longer counts
            if (method == "POST" && segs.Length == 1 && segs[0] == "Leave")
            {
                if (client.Length > 0) clients.TryRemove(client, out _);
                Left(client);
                await Write(ctx, 200, "text/plain", "Goodbye.");
                return;
            }

            // THALIA'S ACCOUNTS AND THE PERSON'S PRIVATE STORAGE (N-66): /Account/..., /Private/... - over https only.
            if (segs.Length >= 1 && segs[0] is "Account" or "Private" && Accounts is not null)
            {
                await AccountRoutes(ctx, method, segs);
                return;
            }

            // THE MMM CONFERENCE OF THE DISTRIBUTED THALIA (N-72): /Conference - POST creates, GET says how it is, DELETE ends it (its chair only); a signed-in person only, over https.
            // ENTERING THE MMM FROM THL WEB (2026-12-04): POST /Mmm {FirstName, LastName, Organisation} -> {Url}; a signed-in person only, over https.
            if (method == "POST" && segs.Length == 1 && segs[0] == "Mmm" && Mmm is not null)
            {
                await MmmRoute(ctx);
                return;
            }

            if (segs.Length == 1 && segs[0] == "Conference" && Conference is not null)
            {
                await ConferenceRoute(ctx, method);
                return;
            }

            // GET /Status - how many clients are active now, the caller included
            if (method == "GET" && segs.Length == 1 && segs[0] == "Status")
            {
                var since = DateTimeOffset.UtcNow - ActiveWindow;
                foreach (var old in clients.Where(c => c.Value < since).Select(c => c.Key).ToList())
                {
                    clients.TryRemove(old, out _);
                    Left(old);
                }
                await Write(ctx, 200, "application/json", $"{{\"activeClients\":{clients.Count}}}");
                return;
            }

            // THE APP ROUTES: /Apps, /Apps/{id}, /Apps/{id}/Icon as always, for the
            // default collection; /Apps?q=&category=, /Apps/{id}/Descriptor,
            // /Categories and /Collections; and all of them under /c/{collection}.
            if (method == "GET" && await ServeApps(ctx, segs))
                return;

            // POST /Controller
            if (method == "POST" && segs.Length == 1 && segs[0] == "Controller")
            {
                await CreateController(ctx);
                return;
            }

            // DELETE /Controller/{cid}
            if (method == "DELETE" && segs.Length == 2 && segs[0] == "Controller")
            {
                await DeleteController(ctx, segs[1]);
                return;
            }

            // Everything else is {cid}/MODULE/...
            if (segs.Length < 2 || segs[1] != "MODULE")
            {
                await Write(ctx, 404, "text/plain", "Unknown route.");
                return;
            }

            if (!instances.TryGetValue(segs[0], out var sci))
            {
                await Write(ctx, 404, "text/plain", "No such Controller Instance.");
                return;
            }
            // WITH RequireSession EVERY CALL of a run carries the session of the person it was made for (THL Web, 2026-12-04), not only its creation.
            if (RequireSession && !Owns(ctx, sci)) { await Write(ctx, 401, "application/json", "{\"Ok\":false,\"Message\":\"This run belongs to a person who is not signed in here.\"}"); return; }

            // POST {cid}/MODULE/Start
            if (method == "POST" && segs.Length == 3 && segs[2] == "Start")
            {
                await StartModule(ctx, sci);
                return;
            }

            if (segs.Length < 3)
            {
                await Write(ctx, 404, "text/plain", "Unknown route.");
                return;
            }

            if (!sci.Modules.TryGetValue(segs[2], out var module))
            {
                await Write(ctx, 404, "text/plain", "No such Module Instance.");
                return;
            }

            // GET {cid}/MODULE/{mid}
            if (method == "GET" && segs.Length == 3)
            {
                await WriteState(ctx, sci, module);
                return;
            }

            // GET {cid}/MODULE/{mid}/{Pause|Resume|Stop}
            if (method == "GET" && segs.Length == 4)
            {
                switch (segs[3])
                {
                    case "Pause":
                        if (ExclusiveControl && runner is IPausableModuleRunner pausable && pausable.Pause(module.Key) is { } notPaused)
                        { await Write(ctx, 500, "text/plain", notPaused); return; }
                        module.State   = "PAUSED";
                        module.Changed = DateTimeOffset.UtcNow;
                        await WriteState(ctx, sci, module);
                        return;

                    case "Resume":
                        if (ExclusiveControl && runner is IPausableModuleRunner resumable && resumable.Resume(module.Key) is { } notResumed)
                        { await Write(ctx, 500, "text/plain", notResumed); return; }
                        module.State   = "ACTIVE";
                        module.Changed = DateTimeOffset.UtcNow;
                        await WriteState(ctx, sci, module);
                        return;

                    case "Stop":
                        runner.Stop(module.Key);
                        sci.Modules.TryRemove(module.Id, out _);
                        await Write(ctx, 200, "text/plain", "OK");
                        return;
                }
            }

            // {cid}/MODULE/{mid}/Output/{DataType}/{PortNumber}/Bout: Open (POST), Get (GET), Close (DELETE)
            if (segs.Length == 7 && segs[3] == "Output" && segs[6] == "Bout" && method is "POST" or "GET" or "DELETE")
            {
                await OutputBout(ctx, sci, module, method, segs[4], segs[5]);
                return;
            }

            // POST {cid}/MODULE/{mid}/Input/{DataType}/{PortNumber}/Bout, and .../Bout/Close
            if (method == "POST" && segs.Length >= 7 && segs[3] == "Input" && segs[6] == "Bout" && (segs.Length == 7 || (segs.Length == 8 && segs[7] == "Close")))
            {
                await InputBout(ctx, sci, module, segs[4], segs[5], close: segs.Length == 8);
                return;
            }

            // POST {cid}/MODULE/{mid}/Input/{DataType}/{PortNumber}
            if (method == "POST" && segs.Length == 6 && segs[3] == "Input")
            {
                await ReceiveInput(ctx, module, segs[4], segs[5]);
                return;
            }

            // GET {cid}/MODULE/{mid}/Output/{DataType}/{PortNumber}
            if (method == "GET" && segs.Length == 6 && segs[3] == "Output")
            {
                await SendOutput(ctx, sci, module, segs[4], segs[5]);
                return;
            }

            await Write(ctx, 404, "text/plain", "Unknown route.");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"{Stamp} [MAS] EXCEPTION: {ex}");
            await Write(ctx, 500, "text/plain", ex.Message);
        }
    }

    private async Task<bool> ServeApps(HttpContext ctx, string[] segs)
    {
        if (segs.Length == 1 && segs[0] == "Collections")
        {
            await Write(ctx, 200, "application/json", Offer.CollectionsJson());
            return true;
        }

        // Which collection: named by /c/{id}/..., or the default.
        AppOffer.Collection collection = Offer.Default;
        string prefix = "";
        var rest = segs;
        if (segs.Length >= 3 && segs[0] == "c")
        {
            var named = Offer.Find(segs[1]);
            if (named is null) { await Write(ctx, 404, "text/plain", "No such collection."); return true; }
            collection = named; prefix = $"c/{named.Id}/"; rest = segs[2..];
        }
        if (rest.Length == 0) return false;

        if (rest.Length == 1 && rest[0] == "Categories")
        {
            await Write(ctx, 200, "application/json", AppOffer.CategoriesJson(collection));
            return true;
        }
        if (rest[0] != "Apps") return false;

        // GET /Apps - the collection's Apps; with ?q= or ?category=, a search
        if (rest.Length == 1)
        {
            var q = ctx.Request.Query["q"].ToString();
            var category = ctx.Request.Query["category"].ToString();
            await Write(ctx, 200, "application/json",
                q.Length == 0 && category.Length == 0
                    ? AppOffer.ListJson(collection.Apps, prefix)
                    : AppOffer.ResultJson(AppOffer.Search(collection, q, category), prefix));
            return true;
        }

        // An App of this collection - or the shell, which is served by name to any client.
        var app = collection.Find(rest[1]) ??
                  (string.Equals(rest[1], Catalogue.ShellId, StringComparison.OrdinalIgnoreCase) ? Catalogue.Find(rest[1]) : null);
        if (app is null) { await Write(ctx, 404, "text/plain", "No such App."); return true; }

        // GET /Apps/{id} - the Workflow Description itself
        if (rest.Length == 2)
        {
            if (app.WorkflowPath.Length == 0) { await Write(ctx, 404, "text/plain; charset=utf-8", "This App has no AIF Module, so no Workflow Description."); return true; }
            await Write(ctx, 200, "text/plain; charset=utf-8", await System.IO.File.ReadAllTextAsync(app.WorkflowPath));
            return true;
        }
        // GET /Apps/{id}/Icon
        if (rest.Length == 3 && rest[2] == "Icon")
        {
            if (app.IconFile is null) { await Write(ctx, 404, "text/plain", "No icon."); return true; }
            var bytes = await System.IO.File.ReadAllBytesAsync(System.IO.Path.Combine(app.Folder, app.IconFile));
            ctx.Response.StatusCode  = 200;
            ctx.Response.ContentType = IconType(app.IconFile);
            await ctx.Response.Body.WriteAsync(bytes);
            return true;
        }
        // GET /Apps/{id}/Files/{path} - a file the App offers with its workflow (ready-made inputs a person may pick, e.g. the damaged recordings of the
        // Speech Restoration System): only what is under the folder Files of the App.
        if (rest.Length >= 4 && rest[2] == "Files")
        {
            var files = System.IO.Path.GetFullPath(System.IO.Path.Combine(app.Folder, "Files"));
            var wanted = System.IO.Path.GetFullPath(System.IO.Path.Combine(files, System.IO.Path.Combine(rest[3..].Select(Uri.UnescapeDataString).ToArray())));
            if (!wanted.StartsWith(files + System.IO.Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) || !System.IO.File.Exists(wanted))
            { await Write(ctx, 404, "text/plain", "No such file."); return true; }
            ctx.Response.StatusCode  = 200;
            ctx.Response.ContentType = System.IO.Path.GetExtension(wanted).ToLowerInvariant() switch { ".wav" => "audio/wav", ".json" => "application/json", _ => IconType(wanted) };
            await ctx.Response.Body.WriteAsync(await System.IO.File.ReadAllBytesAsync(wanted));
            return true;
        }
        // GET /Apps/{id}/Descriptor
        if (rest.Length == 3 && rest[2] == "Descriptor")
        {
            await Write(ctx, 200, "application/json", AppOffer.DescriptorJson(app, prefix));
            return true;
        }
        return false;
    }

    // The SLA chooses among BASIC, DIGEST and BEARER; this implements BEARER,
    // and no token configured means no check - which is correct on a loopback
    // demonstration and wrong the moment the port is reachable.
    private bool Authorised(HttpContext ctx)
    {
        if (bearerToken is null) return true;

        var header = ctx.Request.Headers["Authorization"].ToString();
        return header.StartsWith("Bearer ", StringComparison.Ordinal) &&
               string.Equals(header.Substring(7).Trim(), bearerToken, StringComparison.Ordinal);
    }

    private async Task CreateController(HttpContext ctx)
    {
        // IN A PERSON'S NAME (N-74): the session given is recorded; with RequireSession nothing is made for nobody.
        var person = SessionFor(ctx);
        if (RequireSession && person is null)
        {
            await Write(ctx, 401, "application/json", "{\"Ok\":false,\"Message\":\"Sign in with your email and password first: this Service runs Apps only for a person signed in.\"}");
            return;
        }
        var id = Guid.NewGuid().ToString();
        var sci = new Sci { Id = id, Client = ctx.Request.Headers["MPAI-Client"].ToString(), Person = person?.Email };
        sci.Credentials = new BoutCredentials(new PtfIssuer(id, sci.Key, id));
        // The Trust Anchor of the SCI (PTF-TRA), over the TLS of this request: with it the RCA verifies the Bouts the SCI gives on output Ports.
        var response = new JsonObject { ["id"] = id, ["anchor"] = new TrustAnchorKey(id, sci.Key, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddYears(10)).Object() };

        // AN RCA THAT WILL GIVE BOUTS ON INPUT PORTS sends {"Proof": its Cryptographic Instance Identity}, whose CryptographicInstanceTime is fresh; the
        // SCI verifies it and returns the Instance Credential it issues, valid until the SCI is deleted (MPAI-MAS V1.1, API 2.1).
        var body = await ReadBody(ctx);
        if (body.Trim().Length > 0)
        {
            JsonObject? proof = null;
            try { proof = (JsonNode.Parse(body) as JsonObject)?["Proof"] as JsonObject; } catch (System.Text.Json.JsonException) { }
            if (proof is not null)
            {
                var (credential, reason) = sci.Credentials.Issue(proof, BoutCredentials.RemoteClientApplication);
                if (credential is null)
                {
                    await Write(ctx, 401, "application/json", Refusal(BoutReceiver.SignatureFailure, reason));
                    return;
                }
                response["credential"] = credential.DeepClone();
            }
        }
        // SO MANY RUNS FOR ONE PERSON (2026-12-04), where a run is made only for a person: each holds Modules, memory and engines of this machine. One more closes the oldest
        // (a page that was reloaded leaves its run behind, and its person is not to be locked out by it).
        lock (instances)
        {
            if (RequireSession)
            {
                // The runs of this person left with no Module (the Module was stopped; the lady of a page that was reloaded) go first, when they are older than a few seconds (one
                // just made has not started its Module yet); then the oldest. A run that is working is closed only if nothing else is left (2026-12-06: the Speak Model with
                // Emotion run was closed under a person who had only reloaded the page, because the runs of the lady were counted).
                var mine = instances.Values.Where(i => string.Equals(i.Person, sci.Person, StringComparison.OrdinalIgnoreCase)).ToList();
                while (mine.Count >= MaxRunsPerPerson)
                {
                    var old = mine.Where(i => i.Modules.IsEmpty && DateTime.UtcNow - i.Made > TimeSpan.FromSeconds(10)).OrderBy(i => i.Made).FirstOrDefault() ?? mine.OrderBy(i => i.Made).First();
                    mine.Remove(old);
                    Console.WriteLine($"{Stamp} [MAS] a person has {MaxRunsPerPerson} runs: {(old.Modules.IsEmpty ? "the oldest without a Module" : "the oldest")}, {old.Id}, is closed");
                    Close(old.Id);
                }
            }
            instances[id] = sci;
        }

        Console.WriteLine($"{Stamp} [MAS] Controller Instance {id}");

        // The optional "prefix" field is not returned: this server serves the
        // standard /MPAI/AIFU prefix, and an RCA must cope with either.
        await Write(ctx, 201, "application/json", response.ToJsonString());
    }

    private const int MaxRunsPerPerson = 3, MaxModulesPerRun = 4;

    private bool Owns(HttpContext ctx, Sci sci) => SessionFor(ctx) is { } s && string.Equals(s.Email, sci.Person, StringComparison.OrdinalIgnoreCase);

    private async Task DeleteController(HttpContext ctx, string cid)
    {
        if (RequireSession && instances.TryGetValue(cid, out var running) && !Owns(ctx, running)) { await Write(ctx, 401, "text/plain", "Not yours."); return; }
        Close(cid);
        await Write(ctx, 200, "text/plain", "OK");
    }

    // THE SESSION CLOSED (M3245 3.3): the Controller Instance ends - its Modules
    // stopped - and what its runs kept for the session goes with it.
    private void Close(string cid)
    {
        if (instances.TryRemove(cid, out var sci))
        {
            foreach (var module in sci.Modules.Values)
                runner.Stop(module.Key);
            // The Instance Credential of the RCA is revoked, and the Bouts it gives are closed (MPAI-MAS V1.1, API 4.2).
            sci.Credentials?.RevokeAll();
        }
        runner.SessionEnded(cid);
        Console.WriteLine($"{Stamp} [MAS] Controller Instance {cid} closed");
    }

    // The sessions of a client that left, or is heard from no more.
    private void Left(string client)
    {
        if (client.Length == 0) return;
        foreach (var sci in instances.Values.Where(i => i.Client == client).ToList()) Close(sci.Id);
    }

    private async Task StartModule(HttpContext ctx, Sci sci)
    {
        var body = await ReadBody(ctx);
        var name = (JsonNode.Parse(body) as JsonObject)?["module"]?.GetValue<string>();

        if (string.IsNullOrWhiteSpace(name))
        {
            await Write(ctx, 400, "text/plain", "Body must be {\"module\": \"...\"}.");
            return;
        }

        if (RequireSession && sci.Modules.Count >= MaxModulesPerRun)
        {
            await Write(ctx, 429, "text/plain", $"A run holds at most {MaxModulesPerRun} Modules.");
            return;
        }

        // A Module of its own for this Module Instance, where the runner can give one (2026-11-26); else the Module the Service runs for every client.
        var id = Guid.NewGuid().ToString();
        var own = runner is IInstanceModuleRunner instanceRunner;
        var failure = own ? ((IInstanceModuleRunner)runner).StartInstance(name!, id, RequireSession ? sci.Person : null) : runner.Start(name!);
        if (failure is not null)
        {
            await Write(ctx, 500, "text/plain", failure);
            return;
        }

        var module = new ModuleInstance { Id = id, Name = name!, Key = own ? id : name! };
        sci.Modules[module.Id] = module;

        Console.WriteLine($"{Stamp} [MAS] Module {name} started as {module.Id}");

        await WriteState(ctx, sci, module);
    }

    private async Task ReceiveInput(HttpContext ctx, ModuleInstance module, string typeSegment, string numberSegment)
    {
        // A request whose segments do not have the form of the specification is refused with 404 (MPAI-MAS V1.1, API 1).
        if (!PortSegment.TryParse(typeSegment, numberSegment, out var dataType, out var portNumber))
        {
            await Write(ctx, 404, "text/plain", $"Not a boundary Port: '{typeSegment}/{numberSegment}'.");
            return;
        }

        var port = PortSegment.Resolve(
            runner.PortsOf(module.Name), "Input", dataType, portNumber);

        if (port is null)
        {
            await Write(ctx, 404, "text/plain",
                $"No input Port {portNumber} accepting '{dataType}'.");
            return;
        }

        if (!codecs.Knows(dataType))
        {
            await Write(ctx, 415, "text/plain",
                $"No codec for the Data Type '{dataType}'.");
            return;
        }

        // A Bout Instance, where the RCA gives a Bout on this Port (MPAI-MAS V1.1, API 3.3.4).
        if (IsZstd(ctx.Request.ContentType))
        {
            if (!module.InputBouts.TryGetValue(port.Key, out var receiver))
            {
                await Write(ctx, 404, "application/json", Refusal(BoutReceiver.InvalidValue, "no Bout is in force on the Port"));
                return;
            }
            var got = receiver.Receive(await ReadBodyBytes(ctx));
            if (!got.Ok)
            {
                await Write(ctx, 422, "application/json", Refusal(got.ErrorCode!, got.Reason));
                return;
            }
            foreach (var instance in got.Delivered)
                if (await Deliver(module, port, codecs.ToInternal(dataType, Encoding.UTF8.GetBytes(instance.ToJsonString()))) is { } failed)
                {
                    await Write(ctx, 500, "text/plain", failed);
                    return;
                }
            await Write(ctx, got.Held ? 202 : 200, "text/plain", got.Held ? "Held until its segment verifies." : "OK");
            return;
        }

        // The body is the JSON object of the Data Type of the Port (MPAI-MAS V1.1, API 3).
        if (!IsJson(ctx.Request.ContentType))
        {
            await Write(ctx, 415, "text/plain", "The body of an input is application/json or application/zstd.");
            return;
        }

        var wire = await ReadBodyBytes(ctx);
        var value = codecs.ToInternal(dataType, wire);
        if (await Deliver(module, port, value) is { } refusedWrite)
        {
            await Write(ctx, 500, "text/plain", refusedWrite);
            return;
        }
        Console.WriteLine($"{Stamp} [MAS] input {port.Key} ({wire.Length:N0} bytes)");
        await Write(ctx, 200, "text/plain", "OK");
    }

    // An input of the Port, given to the Module: written at once to a continuous Module, buffered for the next run of the others. null, or why not.
    private async Task<string?> Deliver(ModuleInstance module, BoundaryPort port, string value)
    {

        // A continuous Module is written to at once, as the Controller API has it.
        if (runner is IContinuousModuleRunner continuous && continuous.IsContinuous(module.Key))
        {
            return await Task.Run(() => continuous.Write(module.Key, port.Key, value));
        }

        // Under the Module's gate: a run in progress reads these inputs, and must
        // not see them change beneath it.
        await module.Gate.WaitAsync();
        try
        {
            // The RCA names the Data Type it is SENDING, which may be any type the
            // Port accepts. The boundary key comes from the PORT, because that is
            // what the Controller routes on - the Port''s own DataType, the first of
            // its declared set. This is the one place the two conventions meet.
            module.Inputs[port.Key] = value;

            // The first input after a completed run begins a new round. Over MAS the
            // inputs arrive one request at a time and nothing in the API says when a
            // round has ended; this is the only moment that can mean it.
            if (module.Outputs is not null)
            {
                module.Inputs.Clear();
                module.Inputs[port.Key] = value;
                module.Outputs = null;
            }
        }
        finally
        {
            module.Gate.Release();
        }
        return null;
    }

    // The time of a line of the log (2026-12-12): where the time of an App goes is read from the stamps of its steps.
    private static string Stamp => DateTime.Now.ToString("HH:mm:ss.fff");

    private async Task SendOutput(HttpContext ctx, Sci sci, ModuleInstance module, string typeSegment, string numberSegment)
    {
        if (!PortSegment.TryParse(typeSegment, numberSegment, out var dataType, out var portNumber))
        {
            await Write(ctx, 404, "text/plain", $"Not a boundary Port: '{typeSegment}/{numberSegment}'.");
            return;
        }

        var port = PortSegment.Resolve(
            runner.PortsOf(module.Name), "Output", dataType, portNumber);

        if (port is null)
        {
            await Write(ctx, 404, "text/plain",
                $"No output Port {portNumber} carrying '{dataType}'.");
            return;
        }

        if (!codecs.Knows(dataType))
        {
            await Write(ctx, 415, "text/plain",
                $"No codec for the Data Type '{dataType}'.");
            return;
        }

        // A continuous Module is read from, as the Controller API has it: what the Port gives within the time the reader states (?timeout=, in milliseconds).
        if (runner is IContinuousModuleRunner continuous && continuous.IsContinuous(module.Key))
        {
            var limit = int.TryParse(ctx.Request.Query["timeout"], out var ms) && ms > 0 ? ms : 60_000;
            var waited = System.Diagnostics.Stopwatch.StartNew();
            var (json, outcome) = await Task.Run(() => continuous.Read(module.Key, port.Key, limit));
            if (json is null)
            {
                await Write(ctx, outcome == "NotProduced" ? 404 : 500, "text/plain", $"No output for Port {port.Key} ({outcome}).");
                return;
            }
            Console.WriteLine($"{Stamp} [MAS] output {dataType}#{portNumber}: {json.Length:N0} bytes, waited {waited.Elapsed.TotalSeconds:0.0} s");
            if (Environment.GetEnvironmentVariable("MPAI_DIAG") == "1") Console.WriteLine($"{Stamp} [MAS] output {dataType}#{portNumber} read {json.Length} bytes at {DateTime.Now:HH:mm:ss.fff} (client port {ctx.Connection.RemotePort}, request {ctx.TraceIdentifier})");
            try { await WriteOutput(ctx, module, port, codecs.ToWire(dataType, json)); }
            catch (Exception lost) { Console.WriteLine($"{Stamp} [MAS] output {dataType}#{portNumber} read {json.Length} bytes and NOT sent: {lost.GetType().Name}: {lost.Message}"); throw; }
            return;
        }

        // The run happens on the first Output request after inputs were written.
        // Reading a second output port then serves the same run rather than
        // running again.
        await module.Gate.WaitAsync();
        try
        {
            if (module.Outputs is null)
            {
                var running = System.Diagnostics.Stopwatch.StartNew();
                var result = runner.Run(module.Key, module.Inputs, sci.Id);
                Console.WriteLine($"{Stamp} [MAS] run of {module.Name}: {running.Elapsed.TotalSeconds:0.0} s");

                if (result.Error is not null)
                {
                    await Write(ctx, 500, "text/plain", result.Error);
                    return;
                }

                module.Outputs = new Dictionary<string, string>(result.Outputs);
            }
        }
        finally
        {
            module.Gate.Release();
        }

        if (!module.Outputs.TryGetValue(port.Key, out var internalJson))
        {
            await Write(ctx, 404, "text/plain", $"No output for Port {port.Key}.");
            return;
        }

        await WriteOutput(ctx, module, port, codecs.ToWire(dataType, internalJson));
    }

    // AN OUTPUT, AS A JSON OBJECT OR, WHERE A BOUT IS IN FORCE ON THE PORT, AS A BOUT INSTANCE (MPAI-MAS V1.1, API 3.3). Where the Bout was opened
    // before the Port gave anything, the Bout is made from the first output, which is given as a full JSON object: the RCA then gets the Bout (Get
    // Bout) before the first Bout Instance.
    private static async Task WriteOutput(HttpContext ctx, ModuleInstance module, BoundaryPort port, byte[] wire)
    {
        if (module.OutputBouts.TryGetValue(port.Key, out var giver) && JsonNode.Parse(wire) is JsonObject instance)
        {
            if (giver.Bout is null) giver.Open(instance);
            else
            {
                var frame = giver.Instance(instance);
                ctx.Response.StatusCode    = 200;
                ctx.Response.ContentType   = "application/zstd";
                ctx.Response.ContentLength = frame.Length;
                await ctx.Response.Body.WriteAsync(frame);
                return;
            }
        }
        ctx.Response.StatusCode    = 200;
        ctx.Response.ContentType   = "application/json";
        ctx.Response.ContentLength = wire.Length;
        await ctx.Response.Body.WriteAsync(wire);
    }

    // OPEN, GET AND CLOSE A BOUT ON AN OUTPUT PORT (MPAI-MAS V1.1, API 3.3.1 to 3.3.3): given and signed by the Controller of the SCI.
    private async Task OutputBout(HttpContext ctx, Sci sci, ModuleInstance module, string method, string typeSegment, string numberSegment)
    {
        if (!PortSegment.TryParse(typeSegment, numberSegment, out var dataType, out var portNumber) ||
            PortSegment.Resolve(runner.PortsOf(module.Name), "Output", dataType, portNumber) is not { } port)
        {
            await Write(ctx, 404, "text/plain", $"Not an output Port: '{typeSegment}/{numberSegment}'.");
            return;
        }

        if (method == "GET")
        {
            if (module.OutputBouts.TryGetValue(port.Key, out var held) && held.Bout is { } bout) await Write(ctx, 200, "application/json", bout.ToJsonString());
            else await Write(ctx, 404, "application/json", Refusal(BoutReceiver.InvalidValue, "no Bout is in force on the Port"));
            return;
        }

        if (method == "DELETE")
        {
            if (!module.OutputBouts.TryRemove(port.Key, out var giver) || giver.Bout is null)
            {
                await Write(ctx, 404, "application/json", Refusal(BoutReceiver.InvalidValue, "no Bout is in force on the Port"));
                return;
            }
            await Write(ctx, 200, "application/json", giver.Close().ToJsonString());
            return;
        }

        // POST: Open Bout.
        if (!port.Bout)
        {
            await Write(ctx, 409, "application/json", Refusal(BoutReceiver.PolicyViolation, "the AIM Description states no Bout for the Port"));
            return;
        }
        if (!Accepts(ctx, "application/zstd"))
        {
            await Write(ctx, 415, "application/json", Refusal(BoutReceiver.UnsupportedAlgorithm, "the RCA does not accept application/zstd"));
            return;
        }
        var request = JsonNode.Parse(await ReadBody(ctx) is { Length: > 0 } b ? b : "{}") as JsonObject ?? new JsonObject();
        var mode = (string?)request["SigningMode"] ?? BoutSecurity.EachInstance;
        var interval = BoutSecurity.AsLong(request["ChainInterval"]) ?? 1;
        if (mode is not (BoutSecurity.EachInstance or BoutSecurity.Chain) || interval < 1 || interval > int.MaxValue)
        {
            await Write(ctx, 400, "application/json", Refusal(BoutReceiver.InvalidValue, "SigningMode is EachInstance or Chain, ChainInterval from 1"));
            return;
        }
        var opened = new BoutGiver(new BoutGiver.Options
        {
            DataType = dataType, PortNumber = portNumber, BoutId = sci.NewBoutId(), SigningMode = mode, ChainInterval = (int)interval,
            Key = sci.Key, KeyId = sci.Id, Issuer = $"urn:mpai:mas:sci:{sci.Id}", SourceAimId = module.Name
        });
        if (module.OutputBouts.TryGetValue(port.Key, out var previous) && previous.Bout is not null) previous.Close();
        module.OutputBouts[port.Key] = opened;

        // The Bout is made from the first Message of the Port: the last output, where there is one.
        if (module.Outputs is { } outputs && outputs.TryGetValue(port.Key, out var last) && JsonNode.Parse(codecs.ToWire(dataType, last)) is JsonObject sample)
        {
            await Write(ctx, 201, "application/json", opened.Open(sample).ToJsonString());
            return;
        }
        await Write(ctx, 202, "application/json", new JsonObject { ["BoutID"] = opened.BoutId }.ToJsonString());
    }

    // GIVE AND END A BOUT ON AN INPUT PORT (MPAI-MAS V1.1, API 3.3.4 and 3.3.5): made and signed by the RCA with the key of its Instance Credential.
    private async Task InputBout(HttpContext ctx, Sci sci, ModuleInstance module, string typeSegment, string numberSegment, bool close)
    {
        if (!PortSegment.TryParse(typeSegment, numberSegment, out var dataType, out var portNumber) ||
            PortSegment.Resolve(runner.PortsOf(module.Name), "Input", dataType, portNumber) is not { } port)
        {
            await Write(ctx, 404, "text/plain", $"Not an input Port: '{typeSegment}/{numberSegment}'.");
            return;
        }
        JsonObject? message = null;
        try { message = JsonNode.Parse(await ReadBody(ctx)) as JsonObject; } catch (System.Text.Json.JsonException) { }
        if (message is null)
        {
            await Write(ctx, 400, "application/json", Refusal(BoutReceiver.SchemaViolation, "the body is not a JSON object"));
            return;
        }

        if (close)
        {
            if (!module.InputBouts.TryGetValue(port.Key, out var receiving))
            {
                await Write(ctx, 404, "application/json", Refusal(BoutReceiver.InvalidValue, "no Bout is in force on the Port"));
                return;
            }
            var ended = receiving.Close(message);
            if (ended.ErrorCode == BoutReceiver.SignatureFailure)
            {
                await Write(ctx, 422, "application/json", Refusal(ended.ErrorCode, ended.Reason));
                return;
            }
            module.InputBouts.TryRemove(port.Key, out _);
            foreach (var instance in ended.Delivered)
                await Deliver(module, port, codecs.ToInternal(dataType, Encoding.UTF8.GetBytes(instance.ToJsonString())));
            await Write(ctx, ended.Ok ? 200 : 422, "application/json", ended.Ok ? "{}" : Refusal(ended.ErrorCode!, ended.Reason));
            return;
        }

        if (!port.Bout)
        {
            await Write(ctx, 409, "application/json", Refusal(BoutReceiver.PolicyViolation, "the AIM Description states no Bout for the Port"));
            return;
        }
        var credentials = sci.Credentials!;
        if (BoutSecurity.KeyIdOf(message) is not { } signer || credentials.KeyFor(signer) is null)
        {
            await Write(ctx, 401, "application/json", Refusal(BoutReceiver.PolicyViolation, "the RCA holds no valid Instance Credential of the SCI"));
            return;
        }
        var receiver = module.InputBouts.GetOrAdd(port.Key, _ => new BoutReceiver(new BoutReceiver.Options
        {
            DataType = dataType, PortNumber = portNumber, KeyFor = credentials.KeyFor, MayGive = credentials.MayGive,
            Clock = () => DateTimeOffset.UtcNow
        }));
        var accepted = receiver.Accept(message);
        if (!accepted.Ok)
        {
            await Write(ctx, 422, "application/json", Refusal(accepted.ErrorCode!, accepted.Reason));
            return;
        }
        await Write(ctx, 201, "application/json", "{}");
    }

    private async Task WriteState(HttpContext ctx, Sci sci, ModuleInstance module)
    {
        var state = new JsonObject
        {
            ["controller"] = sci.Id,
            ["id"]         = module.Id,
            ["name"]       = module.Name,
            ["state"]      = module.State,
            ["change"]     = module.Changed.ToString("o")
        };

        await Write(ctx, 200, "application/json", state.ToJsonString());
    }

    private static bool IsZstd(string? contentType) =>
        contentType is not null && contentType.Split(';')[0].Trim().Equals("application/zstd", StringComparison.OrdinalIgnoreCase);

    private static bool Accepts(HttpContext ctx, string mediaType) =>
        ctx.Request.Headers.Accept.Any(a => a is not null && (a.Contains(mediaType, StringComparison.OrdinalIgnoreCase) || a.Contains("*/*", StringComparison.Ordinal)));

    // A refusal: the MPAI-PTF Error Code of the check that failed (MPAI-MAS V1.1, API 3.3.6).
    private static string Refusal(string errorCode, string? reason) => new JsonObject { ["ErrorCode"] = errorCode, ["Reason"] = reason }.ToJsonString();

    private static bool IsJson(string? contentType) =>
        contentType is not null && contentType.Split(';')[0].Trim().Equals("application/json", StringComparison.OrdinalIgnoreCase);

    private static async Task<string> ReadBody(HttpContext ctx)
    {
        using var reader = new StreamReader(ctx.Request.Body, Encoding.UTF8);
        return await reader.ReadToEndAsync();
    }

    private static async Task<byte[]> ReadBodyBytes(HttpContext ctx)
    {
        using var buffer = new MemoryStream();
        await ctx.Request.Body.CopyToAsync(buffer);
        return buffer.ToArray();
    }

    private static string IconType(string file) =>
        System.IO.Path.GetExtension(file).ToLowerInvariant() switch
        {
            ".png"  => "image/png",
            ".jpg"  => "image/jpeg",
            ".jpeg" => "image/jpeg",
            ".svg"  => "image/svg+xml",
            _       => "application/octet-stream"
        };

    // ---- THALIA'S ACCOUNTS (N-66) ---------------------------------------------------------------------------------------------------------------------------------------------
    // The accounts of the people who use Thalia, and their private storage; none unless the Service is given them.
    public ThaliaAccounts? Accounts { get; init; }
    public PrivateStorage? Private { get; init; }

    // POST /Account/Register {Email, Password}; /Account/Confirm {Email, Code}; /Account/Login {Email, Password} -> {Token}; /Account/Logout (MPAI-Session);
    // /Account/Recover {Email}; /Account/Reset {Email, Code, Password}; /Account/AskUnlock {Email}; /Account/Unlock {Code}.
    // GET /Private (MPAI-Session): what is kept for the person; DELETE /Private/{App}[/{Key}]: the person deletes it.
    // Only over https - the local Service too: an email and a password never travel in clear. The guesser who waits is the address that asks.
    private async Task AccountRoutes(HttpContext ctx, string method, string[] segs)
    {
        static string Json(object o) => System.Text.Json.JsonSerializer.Serialize(o);
        if (!ctx.Request.IsHttps) { await Write(ctx, 403, "application/json", Json(new { Ok = false, Message = "Accounts are reached over https only." })); return; }
        var accounts = Accounts!;
        // THE GUESSER (THL Web, 2026-12-04): a front program of this machine (the host of a web application, a tunnel) connects from loopback for everybody; what it says of its caller
        // is taken then, and only then. Otherwise one guesser would make everybody wait.
        var peer = ctx.Connection.RemoteIpAddress;
        var forwarded = peer is not null && System.Net.IPAddress.IsLoopback(peer) ? ctx.Request.Headers["X-Forwarded-For"].ToString().Split(',')[^1].Trim() : "";
        var guesser = forwarded.Length > 0 ? forwarded : peer?.ToString() ?? "unknown";
        var session = SessionFor(ctx);
        if (segs[0] == "Private")
        {
            if (session is null || Private is null) { await Write(ctx, 401, "application/json", Json(new { Ok = false, Message = "Enter with your email and password first." })); return; }
            if (method == "GET" && segs.Length == 1)
            {
                var kept = Private.List(session.Email);
                await Write(ctx, 200, "application/json", Json(new { Ok = true, session.Email, UsedBytes = Private.Used(session.Email), QuotaBytes = PrivateStorage.Quota, Kept = kept.Select(k => new { k.App, k.Key, k.Bytes }) }));
                return;
            }
            if (method == "DELETE" && segs.Length is 2 or 3)
            {
                bool done;
                try { done = Private.Delete(segs[1], session.Email, segs.Length == 3 ? segs[2] : null); }
                catch (ArgumentException e) { await Write(ctx, 400, "application/json", Json(new { Ok = false, e.Message })); return; }
                await Write(ctx, done ? 200 : 404, "application/json", Json(new { Ok = done, Message = done ? "Deleted." : "Nothing of that is kept." }));
                return;
            }
            await Write(ctx, 405, "application/json", Json(new { Ok = false, Message = "Not a route of the private storage." }));
            return;
        }
        if (method != "POST" || segs.Length != 2) { await Write(ctx, 405, "application/json", Json(new { Ok = false, Message = "Not a route of the accounts." })); return; }
        JsonNode? body = null;
        try { body = await JsonNode.ParseAsync(ctx.Request.Body); } catch (System.Text.Json.JsonException) { }
        string F(string name) => (string?)body?[name] ?? "";
        if (segs[1] == "Decide") { await Decide(ctx, body); return; }
        // WHAT WAS TURNED DOWN, WHEN AND WHY (2026-12-08: an invited person could not enter and the log said nothing). Never a password or a code.
        void Refused(string why) => Console.WriteLine($"[Accounts] {DateTime.Now:yyyy-MM-dd HH:mm:ss} {segs[1]} refused for '{new string(F("Email").Where(c => !char.IsControl(c)).Take(254).ToArray())}': {why}");
        // A REGISTRATION OF SOMEBODY NOT YET ON THE LIST (2026-12-15): not turned down. It is kept (registration-requests.txt, beside the list of invited people) for whoever invites people,
        // no code is sent and no account is made; the person is told a message will confirm the registration. Everything else for such an email is refused as before.
        // 2026-12-16: the person proves the email first, with a code sent to it, as an invited person does; only when the code comes back is the request kept and the notice sent to whoever
        // invites people, and the person is thanked. The account made by the code cannot be used (every route checks the list) until the person is enabled.
        if (segs[1] is "Register" or "Confirm" && !Invited(F("Email")))
        {
            var asked = F("Email").Trim();
            if (asked.Length is < 3 or > 254 || !asked.Contains('@') || asked.Any(char.IsControl))
            { await Write(ctx, 400, "application/json", Json(new { Ok = false, Message = "Write a valid email address." })); return; }
            const string thanks = "Thank you for your registration. You will receive further confirmation.";
            if (segs[1] == "Confirm")
            {
                var conf = accounts.Confirm(asked, F("Code"));
                if (!conf.Ok) { Refused(conf.Message); await Write(ctx, 400, "application/json", Json(new { conf.Ok, conf.Message })); return; }
                KeepRequest(asked);
                Console.WriteLine($"[Accounts] {DateTime.Now:yyyy-MM-dd HH:mm:ss} Register confirmed by '{asked}', not on the list: kept for the invitations.");
                await Write(ctx, 200, "application/json", Json(new { Ok = true, Pending = true, Message = thanks }));
                return;
            }
            if (accounts.Exists(asked)) { await Write(ctx, 200, "application/json", Json(new { Ok = true, Pending = true, Message = thanks })); return; }
            if (!MayAskCode(asked)) { await Write(ctx, 429, "application/json", Json(new { Ok = false, Message = "A code was sent a moment ago: look for it in your email, or try again in a minute." })); return; }
            var rr = Mailed(() => accounts.Register(asked, F("Password")), true);
            await Write(ctx, rr.Ok ? 200 : 400, "application/json", Json(new { rr.Ok, rr.Message }));
            return;
        }
        if (segs[1] is "Register" or "Confirm" or "Login" or "Recover" or "Reset" or "AskUnlock" && !Invited(F("Email")))
        {
            Refused("this email is not on the list of invited people.");
            await Write(ctx, 403, "application/json", Json(new { Ok = false, Message = "This email is not registered. Choose \"I have no account\" to register." }));
            return;
        }
        (bool Ok, string Message) r;
        // A mailbox that does not answer is said to whoever registers; for a forgotten password and an unlock the answer stays the same, so that it never says who has an account.
        (bool Ok, string Message) Mailed(Func<(bool Ok, string Message)> act, bool say)
        {
            try { return act(); }
            catch (System.Net.Mail.SmtpException e)
            {
                Console.WriteLine($"[MAS] {DateTime.Now:yyyy-MM-dd HH:mm:ss} the code could not be sent: {e.GetBaseException().Message}");
                return say ? (false, "The code could not be sent by email now: try again later.") : (true, "If there is an account for this email, a code was sent to it.");
            }
        }
        switch (segs[1])
        {
            case "Register": r = Mailed(() => accounts.Register(F("Email"), F("Password")), true); break;
            case "Confirm": r = accounts.Confirm(F("Email"), F("Code")); break;
            case "Recover": r = Mailed(() => accounts.Recover(F("Email")), false); break;
            case "Reset": r = accounts.Reset(F("Email"), F("Code"), F("Password")); break;
            case "AskUnlock": r = Mailed(() => accounts.AskUnlock(F("Email"), guesser), false); break;
            case "Unlock": r = accounts.Unlock(guesser, F("Code")); break;
            case "Logout":
                if (ctx.Request.Headers["MPAI-Session"].ToString() is { Length: > 0 } tok) accounts.Logout(tok);
                r = (true, "Goodbye."); break;
            case "Login":
                var (token, message, wait) = accounts.Login(F("Email"), F("Password"), guesser);
                if (token is null) Refused(message);
                await Write(ctx, token is null ? 401 : 200, "application/json", Json(new { Ok = token is not null, Message = message, Token = token, WaitSeconds = wait is { } w ? (int?)Math.Ceiling(w.TotalSeconds) : null }));
                return;
            default: await Write(ctx, 404, "application/json", Json(new { Ok = false, Message = "Not a route of the accounts." })); return;
        }
        if (!r.Ok) Refused(r.Message);
        await Write(ctx, r.Ok ? 200 : 400, "application/json", Json(new { r.Ok, r.Message }));
    }

    // ---- THE MMM CONFERENCE OF THE DISTRIBUTED THALIA (N-72, ConferenceRelay.cs) ----------------------------------------------------------------------------------------------
    public ConferenceRelay? Conference { get; init; }

    // N-74: a Controller session (an App's run) only for a person signed in; see MasServerConfig.RequireSession.
    public bool RequireSession { get; init; }

    // INVITED PEOPLE ONLY (THL Web, 2026-12-04): where a list of emails is given (one per line; read each time, so that it can be changed while the Service runs), only they
    // register, sign in, recover a password and are served; a session of anybody else counts as none. No list: everybody, as before.
    public string? AllowedEmailsFile { get; init; }
    private bool Invited(string email)
    {
        if (AllowedEmailsFile is not { Length: > 0 } file) return true;
        try { return System.IO.File.ReadLines(file).Any(l => string.Equals(l.Trim(), email.Trim(), StringComparison.OrdinalIgnoreCase) && email.Trim().Length > 0); }
        catch (System.IO.IOException) { return false; }                       // a list that cannot be read lets nobody in
    }
    private static readonly object requestsLock = new();
    // A code to an email not on the list is sent once a minute per email and at most 30 an hour in all, so that the registration page cannot be used to fill somebody's mailbox.
    private static readonly Dictionary<string, DateTime> codesAsked = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Queue<DateTime> codesHour = new();
    private static bool MayAskCode(string email)
    {
        lock (requestsLock)
        {
            var t = DateTime.UtcNow;
            while (codesHour.Count > 0 && t - codesHour.Peek() > TimeSpan.FromHours(1)) codesHour.Dequeue();
            if (codesHour.Count >= 30) return false;
            if (codesAsked.TryGetValue(email, out var last) && t - last < TimeSpan.FromMinutes(1)) return false;
            if (codesAsked.Count > 2000) codesAsked.Clear();
            codesAsked[email] = t; codesHour.Enqueue(t);
            return true;
        }
    }
    // The mailbox of the Service (the one of the codes), used to tell whoever invites people that somebody asked to register. The addresses to tell are in registration-notify.txt, one per
    // line, beside the list of invited people (not in the repository, as the list is not).
    public IMailSender? Mailer { get; init; }
    private void KeepRequest(string email)
    {
        if (AllowedEmailsFile is not { Length: > 0 } list) return;
        try
        {
            var folder = System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(list)) ?? ".";
            var file = System.IO.Path.Combine(folder, "registration-requests.txt");
            lock (requestsLock)
            {
                var have = System.IO.File.Exists(file) ? System.IO.File.ReadAllLines(file) : Array.Empty<string>();
                if (have.Length >= 5000 || have.Any(l => l.Split('\t').Last().Trim().Equals(email, StringComparison.OrdinalIgnoreCase))) return;     // once each; a flood does not fill the disk
                System.IO.File.AppendAllText(file, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss}\t{email}{Environment.NewLine}");
            }
            var tell = System.IO.Path.Combine(folder, "registration-notify.txt");
            if (Mailer is not null && System.IO.File.Exists(tell))
                foreach (var to in System.IO.File.ReadAllLines(tell).Select(l => l.Trim()).Where(l => l.Contains('@') && !l.Any(char.IsControl)).Take(5))
                {
                    var target = to;
                    _ = Task.Run(() =>
                    {
                        try { Mailer.Send(target, "Thalia: a registration to decide", $"{email} asked to register at Thalia on {DateTime.Now:yyyy-MM-dd HH:mm}. The person proved the email with a code, but the email is not on the list of invited people, so it cannot sign in yet.\n\nTo decide, open this link and press Yes (the person is enabled and told by email) or No (nothing happens):\n{PublicUrl}/decide?t={MakeDecisionToken(email)}\n\nThe link is valid for 30 days. Opening it changes nothing until you press a button."); }
                        catch (Exception e) { Console.WriteLine($"[Accounts] {DateTime.Now:yyyy-MM-dd HH:mm:ss} the notice of a registration could not be sent: {e.GetBaseException().Message}"); }
                    });
                }
        }
        catch (System.IO.IOException) { }
    }
    // THE DECISION OF A REGISTRATION (2026-12-15): the notice carries a link whose token (the email and its expiry, signed with a key kept beside the list) lets whoever holds it enable that one
    // email, or not. The page of the link only shows the question; the Yes and the No are a POST, so that a program that opens the links of a mail changes nothing.
    private static string PublicUrl => (Environment.GetEnvironmentVariable("THALIA_PUBLIC_URL") is { Length: > 0 } u ? u : "https://thalia.mpai.community:4443").TrimEnd('/');
    private static string B64(byte[] b) => Convert.ToBase64String(b).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    private static byte[] UnB64(string s) { s = s.Replace('-', '+').Replace('_', '/'); return Convert.FromBase64String(s + new string('=', (4 - s.Length % 4) % 4)); }
    private byte[] DecisionKey()
    {
        var file = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(AllowedEmailsFile!)) ?? ".", "registration-secret.key");
        lock (requestsLock)
        {
            if (System.IO.File.Exists(file)) return Convert.FromBase64String(System.IO.File.ReadAllText(file).Trim());
            var k = System.Security.Cryptography.RandomNumberGenerator.GetBytes(32);
            System.IO.File.WriteAllText(file, Convert.ToBase64String(k));
            return k;
        }
    }
    private string MakeDecisionToken(string email)
    {
        var payload = B64(System.Text.Encoding.UTF8.GetBytes(email + "\t" + DateTimeOffset.UtcNow.AddDays(30).ToUnixTimeSeconds()));
        return payload + "." + B64(System.Security.Cryptography.HMACSHA256.HashData(DecisionKey(), System.Text.Encoding.UTF8.GetBytes(payload)));
    }
    private string? EmailOfDecisionToken(string token)
    {
        try
        {
            if (AllowedEmailsFile is not { Length: > 0 }) return null;
            var parts = token.Split('.'); if (parts.Length != 2) return null;
            var want = System.Security.Cryptography.HMACSHA256.HashData(DecisionKey(), System.Text.Encoding.UTF8.GetBytes(parts[0]));
            if (!System.Security.Cryptography.CryptographicOperations.FixedTimeEquals(want, UnB64(parts[1]))) return null;
            var fields = System.Text.Encoding.UTF8.GetString(UnB64(parts[0])).Split('\t');
            return fields.Length == 2 && long.TryParse(fields[1], out var exp) && DateTimeOffset.UtcNow.ToUnixTimeSeconds() <= exp ? fields[0] : null;
        }
        catch (FormatException) { return null; }
    }
    private async Task Decide(HttpContext ctx, JsonNode? body)
    {
        static string Json(object o) => System.Text.Json.JsonSerializer.Serialize(o);
        var email = EmailOfDecisionToken((string?)body?["Token"] ?? "");
        if (email is null) { await Write(ctx, 400, "application/json", Json(new { Ok = false, Message = "This link is not valid, or it has expired." })); return; }
        var decision = ((string?)body?["Decision"] ?? "").ToLowerInvariant();
        var enabled = Invited(email);
        if (decision.Length == 0) { await Write(ctx, 200, "application/json", Json(new { Ok = true, Email = email, Enabled = enabled, Message = enabled ? "This email is already enabled." : "This email asked to register." })); return; }
        var folder = System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(AllowedEmailsFile!)) ?? ".";
        if (decision == "no")
        {
            lock (requestsLock) System.IO.File.AppendAllText(System.IO.Path.Combine(folder, "registration-decided.txt"), $"{DateTime.Now:yyyy-MM-dd HH:mm:ss}\t{email}\tno{Environment.NewLine}");
            Console.WriteLine($"[Accounts] {DateTime.Now:yyyy-MM-dd HH:mm:ss} registration of '{email}' not enabled.");
            await Write(ctx, 200, "application/json", Json(new { Ok = true, Email = email, Enabled = enabled, Message = "Not enabled. Nothing was sent." })); return;
        }
        if (decision != "yes") { await Write(ctx, 400, "application/json", Json(new { Ok = false, Message = "Say Yes or No." })); return; }
        if (enabled) { await Write(ctx, 200, "application/json", Json(new { Ok = true, Email = email, Enabled = true, Message = "Already enabled. Nothing more was sent." })); return; }
        lock (requestsLock)
        {
            var text = System.IO.File.Exists(AllowedEmailsFile!) ? System.IO.File.ReadAllText(AllowedEmailsFile!) : "";
            System.IO.File.AppendAllText(AllowedEmailsFile!, (text.Length > 0 && !text.EndsWith('\n') ? Environment.NewLine : "") + email + Environment.NewLine);
            System.IO.File.AppendAllText(System.IO.Path.Combine(folder, "registration-decided.txt"), $"{DateTime.Now:yyyy-MM-dd HH:mm:ss}\t{email}\tyes{Environment.NewLine}");
        }
        Console.WriteLine($"[Accounts] {DateTime.Now:yyyy-MM-dd HH:mm:ss} registration of '{email}' enabled.");
        var sent = "The person was told by email.";
        var made = Accounts?.Exists(email) == true;       // the person gave the code already: the account is there, only the list was missing
        try { Mailer?.Send(email, "Your registration to Thalia is confirmed", made
            ? $"Your registration to Thalia, the demo service of AI-based applications based on MPAI standards, is confirmed.\n\nOpen {PublicUrl} and sign in with this email address and the password you chose."
            : $"Your registration to Thalia, the demo service of AI-based applications based on MPAI standards, is confirmed.\n\nOpen {PublicUrl}, choose \"I have no account\", and register with this email address and a password. A code is sent to this address; give it back and your account is made."); }
        catch (Exception e) { sent = "The email to the person could not be sent: " + e.GetBaseException().Message; }
        await Write(ctx, 200, "application/json", Json(new { Ok = true, Email = email, Enabled = true, Message = "Enabled. " + sent }));
    }
    private ThaliaAccounts.Session? SessionFor(HttpContext ctx)
    {
        var s = Accounts?.SessionOf(ctx.Request.Headers["MPAI-Session"].ToString() is { Length: > 0 } t ? t : null);
        return s is not null && Invited(s.Email) ? s : null;
    }

    // The person in whose name a Controller session was made, or null (tests; the Modules' binding to the private storage, not built).
    public string? PersonOf(string controllerId) => instances.TryGetValue(controllerId, out var s) ? s.Person : null;

    // The world of the MMM on this machine, where people signed in to this Service may be entered; none unless the Service is given it.
    public MmmDoor? Mmm { get; init; }

    private async Task MmmRoute(HttpContext ctx)
    {
        static string Json(object o) => System.Text.Json.JsonSerializer.Serialize(o);
        if (!ctx.Request.IsHttps) { await Write(ctx, 403, "application/json", Json(new { Ok = false, Message = "The MMM is entered over https only." })); return; }
        var session = SessionFor(ctx);
        if (session is null) { await Write(ctx, 401, "application/json", Json(new { Ok = false, Message = "Sign in with your email and password first." })); return; }
        JsonObject given = new();
        try { given = await JsonNode.ParseAsync(ctx.Request.Body) as JsonObject ?? new JsonObject(); } catch (System.Text.Json.JsonException) { }
        // where the person's browser reaches the world: the one configured, else the address of the conference now, else the world as this machine reaches it
        string? now = null;
        if (Conference is not null)
        {
            var (s, body) = await Conference.StatusAsync(session);
            if (s == 200) now = (string?)body["Address"];
        }
        var (status, answer) = await Mmm.EnterAsync(session.Email, given, now);
        await Write(ctx, status, "application/json", answer.ToJsonString());
    }

    private async Task ConferenceRoute(HttpContext ctx, string method)
    {
        static string Json(object o) => System.Text.Json.JsonSerializer.Serialize(o);
        if (!ctx.Request.IsHttps) { await Write(ctx, 403, "application/json", Json(new { Ok = false, Message = "The conference is asked over https only." })); return; }
        var session = SessionFor(ctx);
        if (session is null) { await Write(ctx, 401, "application/json", Json(new { Ok = false, Message = "Sign in with your email and password first: the chair is the person signed in." })); return; }
        (int Status, JsonObject Body) r;
        switch (method)
        {
            case "POST":
                JsonObject given = new();
                try { given = await JsonNode.ParseAsync(ctx.Request.Body) as JsonObject ?? new JsonObject(); } catch (System.Text.Json.JsonException) { }
                r = await Conference!.CreateAsync(session, given); break;
            case "GET": r = await Conference!.StatusAsync(session); break;
            case "DELETE": r = await Conference!.StopAsync(session); break;
            default: await Write(ctx, 405, "application/json", Json(new { Ok = false, Message = "Not a route of the conference." })); return;
        }
        await Write(ctx, r.Status, "application/json", r.Body.ToJsonString());
    }

    private static async Task Write(
        HttpContext ctx, int status, string contentType, string body)
    {
        var bytes = Encoding.UTF8.GetBytes(body);
        ctx.Response.StatusCode    = status;
        ctx.Response.ContentType   = contentType;
        ctx.Response.ContentLength = bytes.Length;
        await ctx.Response.Body.WriteAsync(bytes);
    }
}