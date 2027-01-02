using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

using AIF.Store;

using Mpai.Core;
using Mpai.Aif.Api;
using Mpai.Aif.PortData;
using Mpai.Mas.Server;

using AIF.Controller;
using Mpai.Providers;

namespace Mpai.Mas.Service;

// MasService (formerly AmqServer) - the Modules of the Apps behind the MPAI-MAS API.
//
// FOR WHOEVER INSTALLS THIS. Everything the server needs is in mas-server.json,
// beside the executable or at a path given as the only argument. See
// MasServerConfig.cs for the file''s shape and the meaning of each value. You
// should not need to change any code.
//
//   MasService [path-to-mas-server.json]
//
// IT REFUSES RATHER THAN IMPROVISES. A server reachable from outside that
// quietly served a development certificate, or accepted every caller because no
// token was configured, would look exactly like one that was working. On a
// machine nobody is watching, that is the worst possible failure. So each of
// those conditions stops the server with a message naming what was missing.
internal static class Program
{
    private const string AcrModule = "1OSD-ACR-V1.5-I01";
    internal const string AmqModule = "1MMC-AMQ-V2.5-I01";
    private const string MacModule = "1OSD-MAC-V1.5-I01";
    internal const string MasModule = "1MAS-APP-V1.1-I01";
    private const string AsmModule = "1CAE-ASM-V1.0-I01";

    // THE MODULES THIS SERVICE RUNS: those of the Apps it offers - the Module each App's app.json names - and the launcher's. A Service given no Apps runs
    // the four of MPAI as a Service. What a Service offers is what it is configured with, so the same program is the AIF of a user of the MPAI Store.
    private static string[] ModulesOf(MasServerConfig config)
    {
        var found = new List<string>();
        if (config.Apps is { Length: > 0 } && config.AppDirectory is { } directory && Directory.Exists(directory))
            foreach (var app in config.Apps)
                foreach (var file in Directory.EnumerateFiles(directory, "app.json", SearchOption.AllDirectories)
                                              .Where(f => string.Equals(Path.GetFileName(Path.GetDirectoryName(f)), app, StringComparison.OrdinalIgnoreCase)))
                    try
                    {
                        using var descriptor = System.Text.Json.JsonDocument.Parse(File.ReadAllText(file));
                        if (descriptor.RootElement.TryGetProperty("Module", out var module) && module.GetString() is { Length: > 0 } name && !found.Contains(name))
                            found.Add(name);
                    }
                    catch (System.Text.Json.JsonException) { }
        if (found.Count == 0) return [AmqModule, MasModule, MacModule, AcrModule];
        // the launcher's Module, where the L3 of it is here; the MPAI Store has none
        if (!found.Contains(MasModule) && (config.AmdDirectory is null ? !string.Equals(config.L3Source, "Store", StringComparison.OrdinalIgnoreCase)
                                                                                            : File.Exists(Path.Combine(config.AmdDirectory, MasModule + ".json")))) found.Add(MasModule);
        return [.. found];
    }

    // who is told of unusual use: the configuration's AlertEmail, or the line in alert-email.txt beside the accounts
    private static string? AlertAddress(MasServerConfig config, string accountsRoot)
    {
        if (config.AlertEmail is { Length: > 0 } set) return set;
        var file = Path.Combine(accountsRoot, "alert-email.txt");
        return File.Exists(file) && File.ReadAllText(file).Trim() is { Length: > 0 } line ? line : null;
    }

    private static async Task<int> Main(string[] args)
    {
        // "approve <config>": the Store's approval of what this Service deploys (below).
        var approving = args.Length > 0 && args[0] == "approve";
        if (approving) args = args[1..];

        var configPath = args.Length > 0
            ? args[0]
            : Path.Combine(AppContext.BaseDirectory, "mas-server.json");

        Console.WriteLine("=== MPAI-MAS server (AMQ) ===");

        MasServerConfig config;
        try
        {
            config = MasServerConfig.Load(configPath);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"FATAL: {configPath} could not be read: {ex.Message}");
            return 1;
        }

        Console.WriteLine(File.Exists(configPath)
            ? $"  Configuration: {configPath}"
            : $"  Configuration: none found at {configPath} - using defaults");

        // LOADING (2027-01-02): a note with the number of this process, until the Service answers; the host of the web page reads it (ServiceStart.cs), so that a person is told that the Models are being
        // loaded only when they are.
        var loadingNote = Path.Combine(Path.GetTempPath(), $"mpai-mas-loading-{new Uri(config.ListenUrl.Replace("*", "localhost").Replace("+", "localhost")).Port}.txt");
        try { File.WriteAllText(loadingNote, Environment.ProcessId.ToString()); } catch (IOException) { }

        var amdDir       = config.AmdDirectory ?? MpaiPaths.Amds;
        var settingsPath = config.SettingsPath ?? MpaiPaths.Settings;

        // L3s FROM THE STORE, when so configured: the L3s of the Modules this
        // Service serves, and of their Sub-AIMs, fetched into a cache - which is
        // then the folder the Controller reads, in place of AmdDirectory.
        if (string.Equals(config.L3Source, "Store", StringComparison.OrdinalIgnoreCase))
        {
            if (string.IsNullOrWhiteSpace(config.StoreUrl))
            {
                Console.WriteLine("FATAL: L3Source is Store, but no StoreUrl is configured.");
                return 1;
            }
            amdDir = config.L3Cache ?? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MPAI", "SCI", "L3");
            Console.WriteLine($"  L3s:           from the Store at {config.StoreUrl}, kept in {amdDir}");
            var fetched = await StoreL3Source.FetchAsync(config.StoreUrl,
                ModulesOf(config), amdDir, Console.WriteLine);
            Console.WriteLine($"  L3s:           {fetched.Fetched} from the Store, {fetched.FromCache} from the cache, " +
                              $"{fetched.Missing.Count} missing{(fetched.Missing.Count > 0 ? ": " + string.Join(", ", fetched.Missing) : "")}");
        }

        // ASM and TMA: the deployment their own Controllers prepare (Deployments.cs, N-49)
        if (!string.Equals(config.L3Source, "Store", StringComparison.OrdinalIgnoreCase))
            (amdDir, settingsPath) = Deployments.Prepare(config.Apps ?? Array.Empty<string>(), amdDir, settingsPath);

        Console.WriteLine($"  Listen:        {config.ListenUrl}");
        Console.WriteLine($"  AMDs:          {amdDir}");
        Console.WriteLine($"  Settings:      {settingsPath}");
        Console.WriteLine();

        // ---- preflight -----------------------------------------------------
        // Each check names the thing it could not find. This is the only
        // diagnostic channel available when the server runs somewhere its
        // author cannot see.

        if (!Directory.Exists(amdDir))
        {
            Console.WriteLine($"FATAL: the AMD directory does not exist: {amdDir}");
            return 1;
        }

        if (!File.Exists(settingsPath))
        {
            Console.WriteLine($"FATAL: the settings file does not exist: {settingsPath}");
            return 1;
        }

        // ---- the certificate ------------------------------------------------
        System.Security.Cryptography.X509Certificates.X509Certificate2? certificate;
        System.Security.Cryptography.X509Certificates.X509Certificate2Collection? authority;
        try
        {
            certificate = config.LoadCertificate();
            authority   = config.LoadAuthority();
        }
        catch (Exception ex)
        {
            Console.WriteLine($"FATAL: {ex.Message}");
            return 1;
        }

        if (config.IsHttps && certificate is null && !config.IsLoopback)
        {
            Console.WriteLine("FATAL: no certificate configured, and the listening");
            Console.WriteLine("       address is not loopback. Set CertificatePath and");
            Console.WriteLine("       PrivateKeyPath in mas-server.json.");
            Console.WriteLine();
            Console.WriteLine("       Serving a development certificate on a reachable");
            Console.WriteLine("       address would look like it was working.");
            return 1;
        }

        if (certificate is not null)
        {
            Console.WriteLine("  Certificate:");
            Console.WriteLine($"    Subject:    {certificate.Subject}");
            Console.WriteLine($"    Issuer:     {certificate.Issuer}");
            Console.WriteLine($"    Valid:      {certificate.NotBefore:u} to {certificate.NotAfter:u}");
            Console.WriteLine($"    Thumbprint: {certificate.Thumbprint}");

            // Said plainly, because a certificate that expired last week
            // produces a client-side error that looks like anything but.
            if (DateTime.Now > certificate.NotAfter)
                Console.WriteLine("    WARNING: THIS CERTIFICATE HAS EXPIRED.");
            else if (DateTime.Now.AddDays(14) > certificate.NotAfter)
                Console.WriteLine("    WARNING: this certificate expires within 14 days.");

            Console.WriteLine();
            Console.WriteLine("    A certificate replaced on disk is not used until this");
            Console.WriteLine("    process restarts.");
        }
        else if (config.IsHttps)
        {
            Console.WriteLine("  Certificate:  none configured - the ASP.NET development");
            Console.WriteLine("                certificate will be used. Loopback only.");
        }

        // ---- the token -------------------------------------------------------
        if (string.IsNullOrWhiteSpace(config.BearerToken) && !config.IsLoopback)
        {
            Console.WriteLine();
            Console.WriteLine("FATAL: no bearer token configured, and the listening");
            Console.WriteLine("       address is not loopback. Set BearerToken in");
            Console.WriteLine("       mas-server.json.");
            Console.WriteLine();
            Console.WriteLine("       Without one, any caller that can reach the port can");
            Console.WriteLine("       run Modules on this machine.");
            return 1;
        }

        Console.WriteLine();

        // ---- the Framework ----------------------------------------------------
        // WHAT CROSSES THE WIRE, CHECKED AGAINST THE PUBLISHED SCHEMA. Reports
        // only: a Module stopped because a schema was revised would be worse than
        // one that says so.
        PortDataSchema.Sink = (dataType, direction, complaint) =>
            Console.WriteLine($"{Mpai.Core.AimLog.Stamp} [SCHEMA] {dataType} {direction} {complaint}");
        // WHAT THE AIMs REPORT (the time of their language model, their steps) is in the log, with its time (2026-12-12).
        Mpai.Core.AimLog.Sink = (aim, message) => Console.WriteLine($"{Mpai.Core.AimLog.Stamp} [{aim}] {message}");

        // What is heard and said in other scripts - Japanese, Chinese - written as
        // it is, not as question marks.
        Console.OutputEncoding = System.Text.Encoding.UTF8;

        if (!string.IsNullOrWhiteSpace(config.SchemaDirectory))
        {
            if (!Directory.Exists(config.SchemaDirectory))
            {
                Console.WriteLine($"FATAL: SchemaDirectory {config.SchemaDirectory} does not exist.");
                return 1;
            }
            PortDataSchema.Root = config.SchemaDirectory;
        }

        Console.WriteLine(PortDataSchema.Root is null
            ? "  Schemas:      NOT FOUND - port data will not be validated"
            : $"  Schemas:      {PortDataSchema.Root}");

        var store = new AmdStore(amdDir);
        store.Scan();
        Console.WriteLine($"  AMDs found: {store.Count}");

        // A SERVICE OFFERS SEVERAL APPS, SO IT HOLDS SEVERAL PROVIDERS. Adding an
        // App to this Service is adding its provider here - the providers live
        // with the Modules they build, not with the windows that drive them.
        // MODELS FROM THE PARTIES THAT PUBLISH THEM, when configured: a model a
        // setting names and this machine does not have is fetched and checked.
        if (string.Equals(config.ModelSource, "Fetch", StringComparison.OrdinalIgnoreCase))
        {
            var modelCache = config.ModelCache ?? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MPAI", "SCI", "Models");
            Console.WriteLine($"  Models:        fetched when missing, kept in {modelCache}");
            AimSettings.Resolve = (aim, values) =>
                AIF.Store.ModelSource.Resolve(aim, values, MpaiPaths.Root, modelCache, Console.WriteLine);
        }

        // AIMs FROM PACKAGES, when configured: the package provider is asked first,
        // and what it cannot build - a package missing, or for another machine - the
        // providers compiled into this Service build, as they always have.
        var fromPackages = string.Equals(config.AimSource, "Packages", StringComparison.OrdinalIgnoreCase);
        var packageCache = config.PackageCache ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MPAI", "SCI", "Packages");
        if (fromPackages) Console.WriteLine($"  AIMs:          from their packages, kept in {packageCache}");
        AIF.Store.HttpAimSource? packageApprovals = fromPackages && !string.IsNullOrWhiteSpace(config.StoreUrl) && config.VerifyPackages != false
            ? new AIF.Store.HttpAimSource(config.StoreUrl) : null;
        if (fromPackages)
            Console.WriteLine(packageApprovals is null
                ? "  Packages:      NOT verified - no Store to ask (set StoreUrl), or VerifyPackages is false"
                : $"  Packages:      each one measured and put to the Store at {config.StoreUrl}; one it does not approve is refused");

        // THE STORE'S APPROVAL OF WHAT THIS SERVICE DEPLOYS (M3223 3.2): for every L3 of
        // an AIM these providers implement, the fingerprint of the binary that
        // implements it, recorded where the Controller will check it. The Store's
        // act, done here by whoever deploys the Service - until the Store takes
        // binaries itself.
        if (approving)
        {
            var approvals = new AIF.Store.MpaiStore(amdDir);
            var providers = new IAimProvider[] { new AmqProvider(store), new MacProvider(store), new AcrProvider(store), new NprProvider(store), new McaProvider(store), new MtsProvider(store), new AmcProvider(store), new Mpai.Cae.Usc.UscProvider(store), new Mpai.Cui.CuiProvider(), new Mpai.Mmc.Cps.CpsProvider(store) };
            foreach (var aim in store.GetCatalog().Select(c => c.AIMName).Distinct().OrderBy(a => a, StringComparer.Ordinal))
            {
                var file = providers.Select(p => p.ImplementationOf(aim)).FirstOrDefault(f => f is not null);
                if (file is null) continue;
                var result = approvals.Approve(aim, new Dictionary<string, string> { [Path.GetFileNameWithoutExtension(file)] = file });
                Console.WriteLine(result.IsValid
                    ? $"  approved {aim}: {Path.GetFileName(file)}{(result.Warnings.Count > 0 ? " - " + string.Join("; ", result.Warnings) : "")}"
                    : $"  NOT approved {aim}: {string.Join("; ", result.Errors)}");
            }
            return 0;
        }

        // ONE MODULE FOR EACH OF ITS USERS (2026-11-26): every Module Instance a client starts runs in a Controller of its own (ControllerApiRunner.StartInstance), so that two
        // people using one App never read each other's outputs or share its AIMs. The providers are built ONCE and given to every Controller: the engines they build (the
        // models) are loaded once and serve every Module; each Module gets AIMs of its own.
        IAimProvider? providersOnce = null;
        IAimProvider? tmaProvider = null;
        var providersLock = new object();
        IAimProvider Providers(AmdStore s) { lock (providersLock) return providersOnce ??= BuildProviders(s); }
        IAimProvider BuildProviders(AmdStore s)
        {
            var providers = new List<IAimProvider>();
            if (fromPackages) providers.Add(new PackageAimProvider(s, packageCache, Console.WriteLine, packageApprovals));
            providers.Add(new AmqProvider(s));
            providers.Add(new MacProvider(s));
            providers.Add(new AcrProvider(s));
            providers.Add(new NprProvider(s));
            providers.Add(new McaProvider(s));
            providers.Add(new MtsProvider(s));
            providers.Add(new AmcProvider(s));
            providers.Add(new Mpai.Cae.Usc.UscProvider(s));     // CAE-USC V2.5: the Modules of Add Emotion to Speech and Speak Model with Emotion
            providers.Add(new Mpai.Cui.CuiProvider());          // MPAI-CUI CPP V2.1: Company Performance Prediction (2026-11-18)
            providers.Add(new Mpai.Mmc.Cps.CpsProvider(s));     // MPAI-MMC CAS and CPS (N-49, 2026-11-24)
            tmaProvider = new Mpai.Osd.Tma.Provider.TmaProvider(s);
            providers.Add(tmaProvider);   // MPAI-OSD TMA (N-49): after the others, so that an AIM another provider builds is built as before; its models come from the settings of the deployment
                                          // (the Module of TMA itself is built with this provider FIRST: MakeController, 2026-12-19)
            providers.Add(new Mpai.Cae.Asm.AsmProvider(amdDir));      // CAE-ASM (N-49): its editing AIMs, and the Voice Command Interface and the leaf AIMs it uses
            providers.Add(new Mpai.Providers.VciProvider(s));
            providers.Add(new Mpai.Providers.LeafAimsProvider(s));
            providers.Add(new MqaProvider(s));                   // MPAI-MMC MQA (N-50, 2026-11-25): last, so that what the others build (ASR, NLU, PMX, VII of TMA) is built as before
            providers.Add(new Mpai.Cav.Hci.HciProvider(s, Mpai.Core.MpaiPaths.Root));   // CAV-HCI (N-50 l, 2026-11-25): the Module of the HCI App on the instance; last, as MQA
            providers.Add(new PgmAuaProvider(s, Mpai.Core.MpaiPaths.Root));        // PGM-AUA (2026-11-26): the A-User Module of the door App
            providers.Add(new Mpai.Nnw.Watermarking.NnwProvider(s));                  // NNW-NNT V1.2 (2026-12-19): the AIMs that watermark and the Sub-AIMs of the Modules that evaluate the watermark
            providers.Add(new Mpai.Xrv.XrvProvider());                              // XRV-LTP (2026-11-26): the Module of the Live Theatrical Performance App
            return new CompositeProvider(providers.ToArray());
        }
        using var north = new ControllerApi(amdDir, settingsPath, Providers);

        // SUB-AIMs ON ANOTHER MACHINE (M3217 3.4): each runs on the AIM host named
        // for it, under this Service's Controller.
        foreach (var (aim, where) in config.AimHosts ?? new())
        {
            north.Controller.AimHosts[aim] = where;
            Console.WriteLine($"  AIM host:      {aim} at {where}");
        }
        north.Controller.AimHostKey = config.AimHostKey ?? "";

        // ZERO TRUST, where configured (M3223).
        if (config.Trust is { Anchor: { Length: > 0 } anchorFile } trust)
        {
            AIF.RootOfTrust.SimulatedTpm? tpm = null;
            AIF.Trust.TrustAnchorKey anchor;
            System.Security.Cryptography.ECDsa key;
            if (AIF.RootOfTrust.TpmParty.Is(anchorFile)) { (anchor, tpm) = AIF.RootOfTrust.TpmParty.Load(anchorFile); key = tpm.IdentityKey; }
            else (anchor, key) = AIF.Trust.TrustAnchorKey.Load(anchorFile);
            north.Controller.Trust = new AIF.Trust.TrustDomain(anchor, key, null, trust.Trace);
            if (tpm is not null) north.Controller.Attest(tpm);
            // A host's Trust Anchor object: the file holds it, or holds a party that has it.
            foreach (var hostAnchor in trust.HostAnchors ?? [])
            {
                var read = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(hostAnchor))!.AsObject();
                north.Controller.HostAnchors.Add(read["Anchor"] as System.Text.Json.Nodes.JsonObject ?? read);
            }
            if (trust.Manufacturer is { Length: > 0 } manufacturer)
                north.Controller.Manufacturer = AIF.RootOfTrust.TpmParty.Manufacturer(manufacturer);
            if (trust.HostCode is { Length: > 0 } hostCode)
                foreach (var (file, sha256) in System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(hostCode))!.AsObject())
                    north.Controller.HostCode[file] = (string)sha256!;
            Console.WriteLine($"  Trust:         the Controller is the Trust Anchor {anchor.AnchorId}{(tpm is null ? "" : ", its key in a TPM, its code measured")}; " +
                              $"{north.Controller.HostAnchors.Count} host anchor(s){(north.Controller.Manufacturer is null ? "" : ", hosts attested")}" +
                              (trust.Trace is null ? "" : $"; traced in {trust.Trace}"));
        }
        else Console.WriteLine("  Trust:         no Trust Anchor configured (the Trust Protocol is off)");

        // A Controller of a Module Instance: as this one, the same AIM hosts and the same Trust.
        // The Multimodal Scene Multiplexing and the second speech recogniser are built by two providers, with the behaviour each App needs (the Conversation App of HMC: the last Scene of
        // each kind in one message; Television Media Analysis: each Scene once, given again with its words and its speaker). The Module of TMA is therefore built with the provider of
        // TMA first; every other Module keeps the order above.
        IAimProvider ProvidersFor(string module, AmdStore s)
        {
            var shared = Providers(s);
            return module == "1OSD-TMA-V1.5-I01" && tmaProvider is not null ? new CompositeProvider(tmaProvider, shared) : shared;
        }
        ControllerApi MakeController(string module)
        {
            var c = new ControllerApi(amdDir, settingsPath, s => ProvidersFor(module, s));
            foreach (var (aim, where) in north.Controller.AimHosts) c.Controller.AimHosts[aim] = where;
            c.Controller.AimHostKey = north.Controller.AimHostKey;
            if (north.Controller.Trust is { } domain)
            {
                c.Controller.Trust = domain;
                foreach (var a in north.Controller.HostAnchors) c.Controller.HostAnchors.Add(a);
                c.Controller.Manufacturer = north.Controller.Manufacturer;
                foreach (var (file, sha) in north.Controller.HostCode) c.Controller.HostCode[file] = sha;
            }
            return c;
        }
        var runner = new ControllerApiRunner(north, store, MakeController);

        Console.WriteLine();
        Console.WriteLine("Loading models. This is the slow part.");

        // ONE CONTROLLER, ONE MODULE. PAF-RSR-V1.6 is an AIM of MMC-AMQ-V2.5 and
        // is built with it; starting it separately would put a second Module under
        // this Controller, which cannot be.
        var modules = ModulesOf(config);
        var loading = System.Diagnostics.Stopwatch.StartNew();
        foreach (var module in modules)
        {
            var failure = runner.Start(module);
            Console.WriteLine(failure is null
                ? $"{Mpai.Core.AimLog.Stamp}   {module}: ready after {loading.Elapsed.TotalSeconds:0.0} s"
                : $"{Mpai.Core.AimLog.Stamp}   {module}: FAILED - {failure}");
            loading.Restart();
        }

        // THE GALLERY (M3245 3.2): the Shared Storage of Access Control Registration,
        // which registers into it, and of Access Control, which recognises from it.
        var gallery = config.Gallery ?? Mpai.Core.MpaiPaths.SharedStorage;
        // HOW LONG A REGISTRATION IS KEPT with ForgetOnClose (2026-12-10): 24 hours. Until then it was deleted with the Controller Instance that made it - that is, when the App
        // Register for access closed - so that no other App could recognise the person.
        var Registrations = new AIF.SharedStorage.StorageTime(AIF.SharedStorage.StorageLifetime.Scope, TimeSpan.FromHours(24));
        foreach (var module in new[] { AcrModule, MacModule }.Where(m => modules.Contains(m)))
            north.SharedStorageInit(runner.IdOf(module), gallery);
        // On the server, what a person registers is kept for 24 hours, then deleted.
        if (config.ForgetOnClose)
            north.SharedStorageKeep(gallery, AIF.SharedStorage.RuledStore.Default, Registrations);
        // DELETED WHEN ITS TIME HAS PASSED, whether or not anyone reads it: at the start, and every ten minutes
        using var sweeping = config.ForgetOnClose ? new System.Threading.Timer(_ => AIF.SharedStorage.RuledStore.SweepAll(), null, TimeSpan.Zero, TimeSpan.FromMinutes(10)) : null;
        Console.WriteLine($"  Gallery:       {gallery}{(config.ForgetOnClose ? ", what is registered deleted after 24 hours" : "")}");
        // A Module Instance's Controller holds the same storage as this one: the gallery of ACR and MAC, the scenes of ASM.
        runner.Prepare = (api, id, module, person) =>
        {
            if (module is AcrModule or MacModule)
            {
                api.SharedStorageInit(id, gallery);
                // WHOSE DESCRIPTORS (2027-01-02): what a person registers is marked with the account that registered it, so that only that person can have it deleted before its 24 hours
                if (person is not null) api.Controller.OnBehalfOf = MasServer.OwnerOf(person);
                if (config.ForgetOnClose) api.SharedStorageKeep(gallery, AIF.SharedStorage.RuledStore.Default, Registrations);
            }
            // WITH SESSIONS REQUIRED (THL Web) the sounds and scenes of a person are in an area of that person's alone, named by a hash of their email: nobody hears or lists another's.
            if (module == AsmModule)
            {
                var area = person is null ? Path.Combine(gallery, "CAE-ASM")
                         : Path.Combine(gallery, "CAE-ASM-persons", Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(person.Trim().ToLowerInvariant())))[..24]);
                Directory.CreateDirectory(area);
                api.SharedStorageInit(id, area);
            }
        };
        Console.WriteLine("  Modules:       each Module Instance a client starts has a Controller of its own (its own AIMs, sessions and storage); the engines are shared");

        // THE SCENES OF AUDIO SCENE MANAGEMENT (2026-11-25): its Objects and Scenes, with their versions, are kept in an area of this server's Shared Storage, as the ASM Controller of a
        // machine keeps them in its folder: they outlive the session, the App and a restart of the server.
        if (modules.Contains(AsmModule))
        {
            var asmArea = Path.Combine(gallery, "CAE-ASM");
            Directory.CreateDirectory(asmArea);
            Console.WriteLine($"  ASM storage:   {asmArea} ({north.SharedStorageInit(runner.IdOf(AsmModule), asmArea)})");
        }

        // THE FIRST ANSWER WARM (WarmUp.cs): every engine's first-request work done
        // here, before anyone connects, not at the first person's first question.
        Console.WriteLine();
        if (config.WarmUp) WarmUp.Run(runner, settingsPath, config.WarmUpDirectory, Console.WriteLine);
        else Console.WriteLine("Warm-up: off (WarmUp is false) - the first answer of each App will be slow.");

        Console.WriteLine();

        // WHAT IS OFFERED, AND TO WHOM. With collections or a Store configured, the
        // offer is built from them; without, the Apps listed are the offer, as ever.
        var offer = (config.Collections is { Length: > 0 } || !string.IsNullOrWhiteSpace(config.StoreUrl))
            ? await AppOffer.BuildAsync(config.AppDirectory, config.Apps, config.Shell,
                                        config.Collections, config.DefaultCollection, config.StoreUrl,
                                        Console.WriteLine)
            : null;
        var catalogue = offer?.Catalogue ?? AppCatalogue.Scan(config.AppDirectory, config.Apps, config.Shell);
        offer ??= AppOffer.FromCatalogue(catalogue);

        var accountsRoot = config.AccountsDirectory is { Length: > 0 } own ? own : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MPAI", "MAS", "accounts");
        // THE MAILBOX OF THE CODES (2026-12-03): mail.json beside the accounts, written by Set-Mail.ps1. Without it, or with one that cannot be used, the codes go to the outbox folder.
        var mailFile = Path.Combine(Path.GetDirectoryName(accountsRoot)!, "mail.json");
        SmtpMailSender? mailbox = null;
        try { mailbox = SmtpMailSender.Load(mailFile); }
        catch (Exception e) { Console.WriteLine($"  Mail:          {mailFile} cannot be used ({e.Message})"); }
        IMailSender sender = mailbox is not null ? mailbox : new OutboxMailSender(Path.Combine(accountsRoot, "outbox"));
        // THE MMM CONFERENCE (N-72, phase 3 2026-12-09): made by the shared component of this machine when the repository with Run-Meeting.ps1 is here; otherwise asked of the desktop's Thalia over loopback.
        var repositoryRoot = config.RepositoryRoot is { Length: > 0 } rr ? rr : config.AppDirectory is { Length: > 0 } ad ? Path.GetDirectoryName(Path.GetFullPath(ad).TrimEnd('\\', '/')) : null;
        var componentHere = repositoryRoot is not null && File.Exists(Path.Combine(repositoryRoot, "AllApps", "MMM", "Run", "Run-Meeting.ps1"));
        IConferenceDesk conferenceDesk = componentHere
            ? new ComponentConferenceDesk(new Mpai.Mmm.Conference.ScriptConferenceService(new Mpai.Mmm.Conference.ScriptConferenceOptions
              {
                  Root = repositoryRoot!, DataFolder = Path.Combine(accountsRoot, "conference"),
                  SettingsFile = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MPAI", "MMM", "MI1-world", "meeting-settings.json")
              }))
            : new LoopbackThaliaDesk(LoopbackThaliaDesk.DefaultLinkFile);
        var server = new MasServer(
            runner,
            PortDataCodecs.Default(),
            config.ListenUrl,
            string.IsNullOrWhiteSpace(config.BearerToken) ? null : config.BearerToken,
            certificate,
            authority)
        {
            // WHAT THIS SERVICE OFFERS. Empty unless a catalogue is configured, in
            // which case a client holding no application can ask what is here.
            Catalogue = catalogue,
            Offer     = offer,
            // THALIA'S ACCOUNTS AND THE PERSON'S PRIVATE STORAGE (N-66): kept beside the Service's data, outside the gallery, so ForgetOnClose does not touch them. No mail is sent
            // unless a mailbox is configured: without one the codes are written to the outbox folder.
            Accounts  = new ThaliaAccounts(Path.Combine(accountsRoot, "accounts.json"), sender),
            Runs      = new RunCounts(Path.Combine(accountsRoot, "runs.json"), config.RunsPerDayAlert, AlertAddress(config, accountsRoot) is { } alert
                ? (who, count) => sender.Send(alert, "Thalia: unusual use of an account", $"The account {who} has run Apps {count} times today.") : null),
            Gallery   = gallery,
            Private   = new PrivateStorage(Path.Combine(accountsRoot, "private")),
            AllowedEmailsFile = config.AllowedEmailsFile,
            Mmm      = new MmmDoor(config.MmmLinkFile is { Length: > 0 } link ? link : MmmDoor.DefaultLinkFile, config.MmmAddress),
            // THE MMM CONFERENCE OF THE DISTRIBUTED THALIA (N-72): handed to the Thalia of this machine over loopback; the invitations sent by the same mailbox, replies to the chair
            Conference = new ConferenceRelay(conferenceDesk, sender, mailbox is not null),
            // WHAT IS DONE IN A PERSON'S NAME (N-74): the session of an App's run recorded; required only where the configuration says so (the participants' package sends none)
            RequireSession = config.RequireSession
        };
        Console.WriteLine(config.RequireSession ? "  Sessions:      an App runs only for a person signed in (RequireSession)" : "  Sessions:      an App's run records the person signed in, if any (RequireSession is false)");
        Console.WriteLine(componentHere ? $"  Conference:    made by the conference component of this machine ({repositoryRoot})" : $"  Conference:    asked of this machine's Thalia ({LoopbackThaliaDesk.DefaultLinkFile})");
        Console.WriteLine($"  Accounts:      {accountsRoot} (over https only)");
        Console.WriteLine(mailbox is not null
            ? $"  Mail:          the codes are sent from {mailbox.From} through {mailbox.Host}:{mailbox.Port}"
            : "  Mail:          no mailbox (Set-Mail.ps1): the codes are written to the outbox folder of the accounts");

        // WHAT THIS SERVICE CAN ACTUALLY RUN. An App is listed only if the Service
        // was told to offer it; whether its Modules can be built is a separate
        // question, and one worth answering at startup rather than at the click.
        foreach (var app in server.Offer.Default.Apps)
            Console.WriteLine($"    {app.Id,-6} {app.Name}");
        foreach (var collection in server.Offer.Named)
            Console.WriteLine($"  Collection {collection.Id} (/MPAI/AIFU/c/{collection.Id}): " +
                              string.Join(", ", collection.Apps.Select(a => a.Id)));

        Console.WriteLine(server.Catalogue.Root is null
            ? "  Apps:         none configured"
            : $"  Apps:         {server.Catalogue.Apps.Count} in {server.Catalogue.Root}");

        // WHAT THE WATCH OF THALIA DID (Watch-Thalia.ps1, 2027-01-02): a program that stopped by itself and was started again is told by email to the address of the unusual use
        using var telling = new System.Threading.Timer(_ =>
        {
            try
            {
                var tell = Path.Combine(accountsRoot, "tell.txt");
                if (!File.Exists(tell) || AlertAddress(config, accountsRoot) is not { } whom) return;
                var words = File.ReadAllText(tell);
                sender.Send(whom, "Thalia was started again", words.Trim() + "\n\nThis message is sent by Thalia itself.");
                File.Delete(tell);
            }
            catch (Exception e) { Console.WriteLine($"  The restart was not told by email: {e.Message}"); }
        }, null, TimeSpan.FromSeconds(20), TimeSpan.FromMinutes(10));

        _ = Task.Delay(5000).ContinueWith(_ => { try { File.Delete(loadingNote); } catch (IOException) { } });      // it answers from now on
        await server.RunAsync();
        return 0;
    }
}