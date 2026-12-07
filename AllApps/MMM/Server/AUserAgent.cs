using System.Collections.Concurrent;
using System.Text.Json.Nodes;
using AIF.Controller;
using AIF.Store;
using Mpai.Aif.Api;
using Mpai.Core;
using Mpai.Core.OSD;
using Mpai.Mmm.Client;
using Mpai.Pgm;
using Mpai.Ua;          // WorkflowInterpreter, DeviceRegistry
using Mpai.Wdl;         // WorkflowReader

namespace Mpai.Mmm.Server;

// THE A-USER IN THE WORLD (the author, 2026-11-27: "build the A-User Module so it takes commands"). A registered human may deploy an A-User: a User of its own, commanded by text or
// speech, that acts with autonomy. This is its User Agent: it runs the A-User Module (1PGM-ATU-V1.0-I01, the PGM-AUA AIMs) on an AIF Controller, writes to it the human's
// command (the Human Command and its words) and what the A-User's Persona hears, and performs the Process Action Requests of the Module on the M-Instance through the MMM-API,
// as the A-User (its own token) - a walk is MM-Animate At the M-Location With the Portable Avatar the Module formed - writing back their Responses. What the A-User says goes to
// its human's page (the words and the speech). It is the door demo's Host (DoorUseCase), for any A-User of the world: the places it knows are the world's.
// THE WORKFLOW OF THE A-USER APP (N-80, 2026-12-07): it runs Apps/MMM/LIFE/A-User/MMM-LIFE-A-User.orch with the interpreter of the User Agent, which starts and stops the
// Module and binds this class's devices (HostDevice) to its boundary; it no longer starts the Module or reads its Ports itself.
public sealed class AUserAgent
{
    public const string Module = "1PGM-ATU-V1.0-I01";
    private static readonly string[] ModuleAims =
    [
        "1PGM-AUC-V1.0-I01", "1PGM-CXT-V1.0-I01", "1PGM-PRC-V1.0-I01", "1PGM-BKN-V1.0-I01", "1PGM-DAC-V1.0-I01", "1PGM-USR-V1.0-I01", "1PGM-PAL-V1.0-I01", "1PGM-AUF-V1.0-I01",
        "1PAF-PDX-V1.6-I01", Module, "1PGM-PSD-V1.0-I01", "1PGM-FRD-V1.0-I01", "1PGM-BPL-V1.0-I01", "1PGM-AOG-V1.0-I01", "1PGM-EFD-V1.0-I01", "1PGM-EBD-V1.0-I01", "1PGM-ASD-V1.0-I01"
    ];

    public string User { get; }
    public string Persona { get; }
    private readonly MInstance m;
    private readonly MmmClient me;
    private readonly IReadOnlyDictionary<string, string> places;      // the name of a place, as the human says it -> its M-Location
    private readonly IReadOnlyDictionary<string, string> doors;       // the name of a door, as the human says it -> the Item (2026-11-27: the doors are Items)
    private readonly ILanguageModel model;
    private readonly ISpeechSynthesiser voice;
    private readonly string repo;
    private ControllerApi api = null!;
    private int commands, acceptedOf;
    private readonly HostDevice command = new(), hearing = new(), seeing = new(), room = new();
    private readonly ConcurrentDictionary<string, JsonObject> avatars = new(StringComparer.Ordinal);
    private readonly HashSet<string> heard = new(StringComparer.Ordinal);
    private readonly CancellationTokenSource stop = new();
    private Provider? provider;

    // WHAT THE HUMAN IS TOLD: the A-User's words and how its commands go, numbered, for the page (it asks for those after the last it has).
    public sealed record Entry(int N, string Time, string Who, string Text, string? Speech);
    private readonly List<Entry> log = [];
    public IReadOnlyList<Entry> Since(int n) { lock (log) return log.Where(e => e.N > n).ToList(); }
    public volatile bool Ready;
    // EVERY REPLY OF AN A-USER CAN BE HEARD (2026-12-07: "I did not hear anything from Leo"): one that A-User Formation gave no speech for is given its words to be spoken.
    private readonly ConcurrentDictionary<string, string> toSpeak = new();
    private int said;

    private void Say(string who, string text, string? speech = null)
    {
        if (who == "A-User" && speech is null) toSpeak[speech = $"say-{Interlocked.Increment(ref said)}"] = text;
        lock (log) { log.Add(new Entry(log.Count + 1, DateTime.Now.ToString("HH:mm:ss"), who, text, speech)); if (log.Count > 400) log.RemoveRange(0, 100); }
        Console.WriteLine($"A-User {User} - {who}: {text}");
    }

    public AUserAgent(MInstance m, HttpClient inside, string user, string persona, IReadOnlyDictionary<string, string> places, IReadOnlyDictionary<string, string> doors, ILanguageModel model, ISpeechSynthesiser voice, string repo)
    {
        this.m = m; User = user; Persona = persona; this.places = places; this.doors = doors; this.model = model; this.voice = voice; this.repo = repo;
        me = new MmmClient(inside, user, m.Resume(user)?.Token);
    }

    // THE A-USER MODULE, on a Controller of its own: the L3s of the repository with the settings of this A-User - its Persona, and the places of the world it may go to.
    public void Start()
    {
        var folder = Path.Combine(Path.GetTempPath(), "mmm-a-user", $"{User}-{Environment.ProcessId}");
        Directory.CreateDirectory(folder);
        foreach (var aim in ModuleAims) File.Copy(Path.Combine(repo, "AIMs", "AMDs", aim + ".json"), Path.Combine(folder, aim + ".json"), overwrite: true);
        // ITS DOMAIN KNOWLEDGE AND ITS RIGHTS (2026-12-01, "My MMM Life"), written from the world: the places and the doors by their names, and the sounds it may make - the bell and a
        // knock - so that "ring the bell" is a Process Action it can do (an MM-Add of the bell's sound); the Process Actions it may perform: walk its Persona, change a door, add a sound.
        // (in a folder of their own: the Controller reads each .json of its folder as an AIM Metadata)
        var data = Directory.CreateDirectory(Path.Combine(folder, "data")).FullName;
        var knowledge = Path.Combine(data, "domain-knowledge.json"); File.WriteAllText(knowledge, KnowledgeOf().ToJsonString());
        var rights = Path.Combine(data, "rights.json"); File.WriteAllText(rights, RightsOf().ToJsonString());
        var settings = new JsonObject
        {
            ["1PGM-PRC-V1.0-I01"] = new JsonObject { [PrcAim.ItemsSetting] = doors.Count > 0 ? string.Join(",", doors.Keys) : " ", [PrcAim.MLocationsSetting] = string.Join(",", places.Keys) },
            ["1PGM-BKN-V1.0-I01"] = new JsonObject { [BknAim.PersonaSetting] = Persona, [BknAim.LevelSetting] = "1" },
            ["1PGM-DAC-V1.0-I01"] = new JsonObject { [DacAim.KnowledgeSetting] = knowledge },
            ["1PGM-AUC-V1.0-I01"] = new JsonObject { [AucAim.LevelSetting] = "1", [BknAim.PersonaSetting] = Persona, [AucAim.RightsSetting] = rights },
            ["1PGM-AUF-V1.0-I01"] = new JsonObject { ["Avatar.Id"] = Persona, [BknAim.PersonaSetting] = Persona }
        };
        File.WriteAllText(Path.Combine(folder, "settings.json"), settings.ToJsonString());
        api = new ControllerApi(folder, Path.Combine(folder, "settings.json"), store => provider = new Provider(store, model, voice));

        // THE WORKFLOW asks the Controller to start the Module, binds the devices and says that the A-User is ready; it runs until the A-User is no more.
        Workflow workflow;
        try { workflow = new WorkflowReader().Read(File.ReadAllText(Path.Combine(repo, "Apps", "MMM", "LIFE", "A-User", "MMM-LIFE-A-User.orch"))); }
        catch (Exception e) { Say("A-User", $"my workflow cannot be read ({e.Message})."); return; }
        room.OnDeliver = (type, json) => OnOutputAsync(type, JsonNode.Parse(json)!.AsObject());   // a Process Action Request, performed on the M-Instance
        var devices = new DeviceRegistry()
            .RegisterDevice("Command", command).RegisterDevice("Hearing", hearing).RegisterDevice("Seeing", seeing).RegisterDevice("Room", room)
            .RegisterDevice("Response", new HostDevice { OnDeliver = (type, json) => OnOutputAsync(type, JsonNode.Parse(json)!.AsObject()) })
            .RegisterDevice("Doing",    new HostDevice { OnDeliver = (type, json) => OnOutputAsync(type, JsonNode.Parse(json)!.AsObject()) })
            .RegisterDevice("Avatar",   new HostDevice { OnDeliver = (type, json) => OnOutputAsync(type, JsonNode.Parse(json)!.AsObject()) })
            // the prompts of the workflow: said on the human's panel; the first says the A-User is ready
            .RegisterPresent("screen", data => { if (data.TryGetValue("Prompt", out var words)) { Say("A-User", words); var first = !Ready; Ready = true; if (first) _ = Task.Run(RememberAsync); } return Task.CompletedTask; });
        interpreter = new WorkflowInterpreter(api.Async(), devices, line => Console.WriteLine($"A-User {User} [workflow] {line}"));
        var run = interpreter;
        _ = Task.Run(async () =>
        {
            try { await run.RunAsync(workflow, stop.Token); }
            catch (OperationCanceledException) { }
            catch (Exception e) { Ready = false; Say("A-User", $"my Module did not start ({e.Message})."); Console.Error.WriteLine($"A-User {User}: {e}"); }
        });
        _ = Task.Run(ListenAsync);
    }

    private WorkflowInterpreter? interpreter;

    // The A-User is no more: its workflow ends, and its On Stop asks the Controller to stop the Module.
    public void Stop() => stop.Cancel();

    // The Module's provider: the PGM-AUA AIMs, with the language model, the voice, and PAF-PDX.
    private sealed class Provider(AmdStore store, ILanguageModel model, ISpeechSynthesiser voice) : IAimProvider
    {
        private readonly PgmProvider pgm = new(store, model, null, voice);
        public readonly ConcurrentDictionary<string, IAimProcessor> Made = new();
        public bool CanCreate(string aimName) => pgm.CanCreate(aimName) || aimName == "1PAF-PDX-V1.6-I01";
        public IAimProcessor Create(string aimName, IReadOnlyDictionary<string, string> settings, AIF.SharedStorage.ISharedStorage? storage) =>
            Made[aimName] = aimName == "1PAF-PDX-V1.6-I01" ? new Mpai.Paf.Pdx.PdxAimProcessor(aimName, AimPortReader.Load(store, aimName)) : pgm.Make(aimName, settings);
    }

    // What the User Agent gives the Module goes to the device the workflow streams it from: the command and its words to Command, a sound heard to Hearing, a Response of the
    // M-Instance to Room. The interpreter writes them to the Module's Ports in the order each device produced them.
    private Task WriteAsync(string dataType, JsonNode data)
    {
        var device = dataType switch { "PGM-HCM-V1.0" or "OSD-BTO-V1.5" => command, "MMM-PAC-V2.2" => room, _ => hearing };
        device.Produce(dataType, data.ToJsonString());
        return Task.CompletedTask;
    }

    // The human's command: the Human Command (PGM-HCM, instruct) and its words (a Basic Text Object).
    public async Task CommandAsync(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        text = text.Trim();
        Say("You", text);
        // TO SIT IS THE A-USER'S OWN DOING (2026-12-07: "what happens is their doing"; until then the human's page moved the Persona for it). A command for later ("when ...") goes to the Module.
        if (System.Text.RegularExpressions.Regex.IsMatch(text, @"\bsits?\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase)
            && !System.Text.RegularExpressions.Regex.IsMatch(text, @"\b(when|if|once|as soon)\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase))
        {
            try { await SitAsync(text.ToLowerInvariant()); }
            catch (Exception e) { Say("A-User", $"I could not sit: {e.Message}"); }
            return;
        }
        if (ForLater(text)) Keep(text);
        await GiveAsync(text);
    }

    // The order, given to the Module.
    // "THE FRONT DOOR" IS OUTSIDE (2026-12-07): one who is told to go there goes to the doorstep, to ring; inside only if the order is also to open or close it, or says inside or the hall.
    private string lastCommand = "";
    public static bool MeansDoorstep(string command) =>
        System.Text.RegularExpressions.Regex.IsMatch(command, @"\bfront door\b|\bapartment('s)? door\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase)
        && !System.Text.RegularExpressions.Regex.IsMatch(command, @"\b(open|close|shut|inside|hall)\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

    private async Task GiveAsync(string text)
    {
        lastCommand = text;
        var hc = new JsonObject
        {
            ["Header"] = "PGM-HCM-V1.0", ["Mode"] = "RQ", ["MInstance"] = m.ID, ["UEnvironment"] = "ULocHuman", ["SessionID"] = $"{User}-session",
            ["HumanCommandID"] = $"hc-{++commands}", ["HumanCommandTime"] = PgmAim.Time(), ["CommandType"] = "instruct", ["CommandIntent"] = text
        };
        await WriteAsync("PGM-HCM-V1.0", hc);
        await WriteAsync("OSD-BTO-V1.5", PgmAim.Text(text));
    }

    // The Building Service's grant of a seat (user, persona, seat): the host gives it.
    public Func<string, string, string, Task<bool>>? GrantSeat { get; set; }

    // A WAITING ORDER SURVIVES A RESTART OF THE WORLD (2026-12-07: "MMM is an intermittently persistent world"). An order for later ("when the bell rings, ...") is kept in a file
    // with the world; the A-User that starts again is given it again; once it has acted on what it waited for, the file goes - unless the order is for every time.
    public string? OrderFile { get; set; }
    private volatile bool heardSinceOrder;
    private static bool ForLater(string text) => System.Text.RegularExpressions.Regex.IsMatch(text, @"\b(when|whenever|if|once|as soon|every time)\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

    private void Keep(string text)
    {
        if (OrderFile is null) return;
        Directory.CreateDirectory(Path.GetDirectoryName(OrderFile)!);
        File.WriteAllText(OrderFile, text);
        heardSinceOrder = false;
    }

    private void Acted()
    {
        if (!heardSinceOrder || OrderFile is null || !File.Exists(OrderFile)) return;
        var order = File.ReadAllText(OrderFile);
        if (!System.Text.RegularExpressions.Regex.IsMatch(order, @"\b(whenever|every time)\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase)) File.Delete(OrderFile);
        heardSinceOrder = false;
    }

    private async Task RememberAsync()
    {
        if (OrderFile is null || !File.Exists(OrderFile)) return;
        var order = (await File.ReadAllTextAsync(OrderFile)).Trim();
        if (order.Length == 0) return;
        Say("A-User", $"I still remember what you told me: {order}");
        await GiveAsync(order);
    }

    // The A-User takes a seat of the room named, else of the room it is in: it asks the Building Service for the Right, and moves its Persona there itself (MM-Move, sitting).
    private async Task SitAsync(string said)
    {
        var world = World.Load(repo);
        var all = world["buildings"]!.AsArray().OfType<JsonObject>().SelectMany(b => b["rooms"]!.AsArray().OfType<JsonObject>().Select(r => (Building: b, Room: r))).ToList();
        var from = Where();
        if (from is null) { Say("A-User", "I am nowhere yet: I cannot sit."); return; }
        bool Named((JsonObject Building, JsonObject Room) x) => x.Room["seats"] is JsonArray && (said.Contains(((string?)x.Room["name"] ?? "").ToLowerInvariant()) || (string?)x.Room["kind"] is { } k && said.Contains(k));
        var home = HomeOf(from);
        var target = all.Where(Named).OrderByDescending(x => (string?)x.Building["id"] == home).FirstOrDefault();
        if (target.Room is null && said.Contains("sofa")) target = all.FirstOrDefault(x => (string?)x.Room["kind"] == "living");
        if (target.Room is null) target = all.FirstOrDefault(x => x.Room["seats"] is JsonArray s && ((string?)x.Room["id"] == from || s.Any(q => (string?)q?["id"] == from)));
        if (target.Room is null) { Say("A-User", "Where shall I sit? Say for example: sit down in the living room."); return; }
        var name = ((string?)target.Room["name"] ?? "room").ToLowerInvariant();
        var taken = m.View().Split(", ").Select(v => v.TrimEnd('~')).Where(v => !v.StartsWith(Persona + "@", StringComparison.Ordinal)).Select(v => v[(v.IndexOf('@') + 1)..]).ToHashSet();
        var seat = target.Room["seats"]!.AsArray().OfType<JsonObject>().FirstOrDefault(q => (string?)q["id"] == from) ?? target.Room["seats"]!.AsArray().OfType<JsonObject>().FirstOrDefault(q => !taken.Contains((string)q["id"]!));
        if (seat is null) { Say("A-User", $"There is no free seat in the {name}."); return; }
        var id = (string)seat["id"]!;
        var yaw = (double)seat["yaw"]!;
        if (said.Contains("looking at me") || said.Contains("facing me"))
        {
            var human = m.HumanOf(User) is { } h && h.EndsWith("-human", StringComparison.Ordinal) ? h[..^6] : null;
            if (human is not null && m.InfoOf(human) is { } info && info["X"] is not null)
            {
                var x = (double)target.Building["x"]! + (double)target.Room["x"]! + (double)seat["x"]!; var y = (double)target.Building["y"]! + (double)target.Room["y"]! + (double)seat["y"]!;
                yaw = (Math.Atan2(-((double)info["X"]! - x), (double)info["Y"]! - y) * 180 / Math.PI + 360) % 360;
            }
        }
        if (GrantSeat is null || !await GrantSeat(User, Persona, id)) { Say("A-User", $"I was not given a seat in the {name}."); return; }
        var pa = $"PA-Sit-{Persona}-{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}";
        var sit = Uc2.PA("MMM-2MP-V3.0", "MMMove", pa, ("RQ1", "Nil", "ItemID", Persona), ("RQ3", "To", "PointOfView2", Uc2.PointOfView(id)));
        var r = await me.PerformAsync("MM-Move", Uc2.C(Persona, from: from, to: id, with: [DoorUseCase.Attitude($"SA-{User}-Seat", 0, 0, yaw), sit, Uc2.Rights($"Seat-Move-{Persona}", "May", "Acquired", pa)]));
        Say("A-User", r.Http is >= 200 and < 300 ? $"I am sitting in the {name}." : $"I could not sit in the {name}: {r.Response.PaStatus.Detail ?? r.Response.PaStatus.Code}");
    }

    // Where the A-User's Persona is: the M-Location it stands in.
    private string? Where() => (string?)m.InfoOf(User)?["Location"];
    // The building that is not public (an apartment) the place is in, if any.
    private string? HomeOf(string place)
    {
        var world = homes ??= World.Load(repo)["buildings"]!.AsArray().OfType<JsonObject>().Where(b => (bool?)b["public"] != true && b["rooms"] is JsonArray { Count: > 0 } rs && rs.OfType<JsonObject>().All(r => (bool?)r["public"] != true))
                                  .ToDictionary(b => (string)b["id"]!, b => b["rooms"]!.AsArray().OfType<JsonObject>().SelectMany(r => new[] { (string)r["id"]! }.Concat((r["seats"] as JsonArray ?? []).OfType<JsonObject>().Select(q => (string)q["id"]!))).ToHashSet());
        return world.FirstOrDefault(h => h.Value.Contains(place)).Key;
    }
    private Dictionary<string, HashSet<string>>? homes;

    // WHAT THE PERSONA HEARS: each new sound where it stands (an Audio Object of its M-Location, as MM-Capture gives it) goes to the Module - a bell, a knock - for a command that
    // waits for one ("when the bell rings, ...").
    private bool listening;
    private async Task ListenAsync()
    {
        while (!stop.IsCancellationRequested)
        {
            try
            {
                if (Where() is { } at)
                {
                    // IN A HOME, A DOORBELL IS HEARD FROM EVERY ROOM (2026-12-01): in a building that is not public, the A-User hears what sounds anywhere in it - it captures the building
                    at = HomeOf(at) ?? at;
                    var r = await me.PerformAsync("MM-Capture", Uc2.C(at: at, with: Uc2.PointOfView("PoV-" + User)));
                    var things = r.Response.Complements?.With?.OfType<JsonObject>().FirstOrDefault()?["ItemValueOrRef"]?[0]?["Things"]?.AsArray().OfType<JsonObject>() ?? [];
                    // the sounds already there when the A-User starts are past: heard, not passed on (2026-12-01: after a restart of the world, an old bell was taken for a new one)
                    if (!listening) { if (r.Http is >= 200 and < 300) { foreach (var t in things.Where(t => (string?)t["Kind"] == "Audio")) heard.Add((string)t["ID"]!); listening = true; } await Task.Delay(500); continue; }
                    foreach (var t in things.Where(t => (string?)t["Kind"] == "Audio" && heard.Add((string)t["ID"]!)))
                    {
                        var (_, item) = await me.ReadAsync((string)t["ID"]!);
                        if ((item?["ItemValueOrRef"]?[0]?["BasicAudioObjects"]?[0]?["BAObjectIDOrBAObject"]?[0] as JsonObject)?.DeepClone() is { } bao) { heardSinceOrder = true; await WriteAsync("OSD-BAO-V1.5", bao); }
                    }
                }
            }
            catch (Exception e) { Console.WriteLine($"A-User {User}: listening: {e.Message}"); }
            await Task.Delay(500);
        }
    }

    // What the Module gives, delivered by the workflow to a device of this User Agent.
    private async Task OnOutputAsync(string type, JsonObject data)
    {
        try { await OnOutputCoreAsync(type, data); }
        catch (Exception e) { Console.WriteLine($"A-User {User}: {type}: {e.Message}"); }
    }

    private async Task OnOutputCoreAsync(string type, JsonObject data)
    {
        switch (type)
        {
            case "PGM-HCM-V1.0":
                if ((string?)data["ExecutionResult"] is { } result && acceptedOf != commands)
                {
                    acceptedOf = commands;
                    if (result != "accepted") Say("A-User", $"I cannot do that ({result}).");
                }
                break;
            case "MMM-PAC-V2.2":
                await PerformAsync(data);
                break;
            case "PAF-PAV-V1.6":
                avatars[(string?)data["PortableAvatarID"] ?? ""] = data;
                // what it says: the words A-User Formation formed (its report), with the speech of the Portable Avatar for the human's page
                if (data["SPOOrSPOID"] is not null && (provider?.Made.GetValueOrDefault("1PGM-AUF-V1.0-I01") as AufAim)?.Trace.LastOrDefault() is { } formed
                    && formed.IndexOf("speech \"", StringComparison.Ordinal) is var q and >= 0 && formed.IndexOf('"', q + 8) is var e and > 0)
                    Say("A-User", formed[(q + 8)..e], (string?)data["PortableAvatarID"]);
                break;
        }
    }

    // The speech of a Portable Avatar the A-User formed, as a WAV file (for its human's page).
    public byte[]? SpeechOf(string avatarId)
    {
        if (avatars.TryGetValue(avatarId, out var a) && DoorUseCase.PcmOf(a) is { } pcm) return DoorUseCase.Wav(pcm);
        if (!toSpeak.TryGetValue(avatarId, out var words)) return null;
        try { return DoorUseCase.PcmOf(new JsonObject { ["SPOOrSPOID"] = new JsonArray(voice.SynthesiseAsync(words).GetAwaiter().GetResult()) }) is { } spoken ? DoorUseCase.Wav(spoken) : null; }
        catch (Exception e) { Console.WriteLine($"A-User {User}: no voice now: {e.Message}"); return null; }
    }

    // A Process Action Request of the Module, performed on the M-Instance as the A-User; its Response written back to the Module.
    private async Task PerformAsync(JsonObject pac)
    {
        Acted();                                    // something heard, and now something done: the order waited for it
        var kind = (string?)pac["DescrMetadata"] ?? "";
        var rq = pac["RQ-Complements"] as JsonArray ?? [];
        string? Of(string key) => rq.OfType<JsonObject>().Select(o => (string?)o[key]).FirstOrDefault(v => v is not null);
        var with = rq.OfType<JsonObject>().Select(o => o["Item"]).OfType<JsonObject>().Select(i => (JsonNode)i.DeepClone()).ToArray();
        MmmClient.Result r;
        switch (kind)
        {
            case "MM-Animate":
                var stream = Of("WithItem") ?? "";
                JsonObject? avatar = null;
                for (var i = 0; i < 50 && !avatars.TryGetValue(stream, out avatar); i++) await Task.Delay(100);
                // NO PORTABLE AVATAR: the Module is answered with an error all the same (2026-12-01: unanswered, A-User Control waits for ever)
                if (avatar is null) { await AnswerAsync(pac, rq, false, "FaultyReq"); return; }
                // the place as the Module names it (the name the human says) is the M-Location of that name
                var at = Of("AtItem") is { } place ? places.GetValueOrDefault(place, place) : null;
                if (at is not null && MeansDoorstep(lastCommand))
                {
                    // the room behind the door, or the door itself, as the Module names it: its doorstep
                    var room = doors.Values.Contains(at) || doors.ContainsKey(at) ? BehindNearestFrontDoor() : at;
                    if (room is not null && m.Get(room + "-Doorstep") is not null) at = room + "-Doorstep";
                }
                // A CLOSED DOOR ON THE WAY is opened first, as the A-User may (2026-11-27: the doors are Items; closed, a door stops a Persona)
                if (at is not null)
                    foreach (var door in m.ClosedBetween(Where(), at))
                    {
                        var opened = await me.PerformAsync("Property Change", Uc2.C(door, with: [OpenState(door, "Open")]));
                        Say("A-User", opened.Http is >= 200 and < 300 ? $"opening {NameOfDoor(door)}" : $"{NameOfDoor(door)} is closed and I may not open it");
                    }
                r = await me.PerformAsync("MM-Animate", Uc2.C(Of("NilItem") ?? Persona, at: at, with: [avatar.DeepClone()]));
                if (r.Http is >= 200 and < 300) { if (at is not null) Say("A-User", $"walking to {NameOfPlace(at)}"); await AnimatedAsync(Of("NilItem") ?? Persona); }
                else Say("A-User", $"I could not {(at is null ? "do it" : "go to " + NameOfPlace(at))}: {r.Response.PaStatus.Detail ?? r.Response.PaStatus.Code}");
                break;
            case "Property Change":
                // the Item as the Module names it (a door, by the name the human says) is the Item of that name
                var item = Of("NilItem") is { } named ? doors.GetValueOrDefault(named, named) : null;
                foreach (var w in with.OfType<JsonObject>().Where(w => (string?)w["Header"] == "MMM-IPR-V3.0")) w["ItemID"] = item;
                r = await me.PerformAsync("Property Change", Uc2.C(item, with: with));
                Say("A-User", r.Http is >= 200 and < 300 ? $"{NameOfDoor(item ?? "")}: {StateIn(with)}" : $"I could not change {NameOfDoor(item ?? "")}: {r.Response.PaStatus.Detail ?? r.Response.PaStatus.Code}");
                break;
            // A SOUND THE A-USER MAKES (2026-12-01): "ring the bell" - an MM-Add of the bell's sound; a doorbell sounds inside, in the room behind the front door nearest to the A-User
            // (the entrance hall of the apartment); a knock, at that door too.
            case "MM-Add":
                var what = Of("NilItem") ?? "";
                var pcm = what.Equals("Bell", StringComparison.OrdinalIgnoreCase) ? DoorUseCase.Bell() : what.Equals("Knock", StringComparison.OrdinalIgnoreCase) ? DoorUseCase.Knock() : null;
                if (pcm is null) { Say("A-User", $"I have no sound called {what}"); await AnswerAsync(pac, rq, false, "IncID"); return; }
                var hall = BehindNearestFrontDoor() ?? (Of("AtItem") is { } p2 ? places.GetValueOrDefault(p2, p2) : Where());
                var sound = DoorUseCase.AudioObject($"{what}-{User}-{DateTime.UtcNow:yyyyMMddHHmmss}-{++made}", pcm, what.Equals("Bell", StringComparison.OrdinalIgnoreCase) ? "a doorbell" : "a knock at the door");
                var placed = (string)sound["AudioObjectID"]!;
                r = await me.PerformAsync("MM-Add", Uc2.C(placed, at: hall, with: [sound, DoorUseCase.Attitude($"SA-{placed}", 0, 0, 0)]));
                Say("A-User", r.Http is >= 200 and < 300 ? (what.Equals("Bell", StringComparison.OrdinalIgnoreCase) ? "ringing the bell" : "knocking") : $"I could not {(what.Equals("Bell", StringComparison.OrdinalIgnoreCase) ? "ring the bell" : "knock")}: {r.Response.PaStatus.Detail ?? r.Response.PaStatus.Code}");
                break;
            // THE A-USER TELLS ITS HUMAN SOMETHING (2026-12-01, as the door App, N-56): MU-Actuate of its Speech Object At the human's U-Location; the words go to the human's panel
            case "MU-Actuate":
                var speech = with.OfType<JsonObject>().FirstOrDefault(w => (string?)w["Header"] == "OSD-BSO-V1.5");
                var uloc = Of("AtItem") ?? $"ULoc-{m.HumanOf(User) ?? User}";
                r = await me.PerformAsync("MU-Actuate", Uc2.C(Of("NilItem"), at: uloc, with: speech is null ? [] : [speech.DeepClone()]));
                var told = (provider?.Made.GetValueOrDefault("1PGM-AUF-V1.0-I01") as AufAim)?.Trace.LastOrDefault(t => t.Contains("words to the human")) is { } tr
                           && tr.IndexOf('"') is var t1 and >= 0 && tr.IndexOf('"', t1 + 1) is var t2 and > 0 ? tr[(t1 + 1)..t2] : null;
                if (r.Http is >= 200 and < 300) { if (told is not null) Say("A-User", told); }
                else Say("A-User", $"I could not tell you{(told is null ? "" : $" \"{told}\"")}: {r.Response.PaStatus.Detail ?? r.Response.PaStatus.Code}");
                break;
            default:
                await AnswerAsync(pac, rq, false, "FaultyReq");      // not performed by this agent: the Module is told so
                return;
        }
        var ok = r.Http is >= 200 and < 300;
        await WriteAsync("MMM-PAC-V2.2", new JsonObject
        {
            ["Header"] = "MMM-PAC-V2.2", ["MInstanceID"] = m.ID, ["ProcessActionID"] = (string?)pac["ProcessActionID"] ?? "", ["ProcessActionTime"] = PgmAim.Time(),
            ["RQ-Complements"] = rq.DeepClone(),
            ["PAStatus"] = new JsonArray(ok ? new JsonObject { ["Ack"] = "Ack" } : new JsonObject { ["Error"] = r.Response.PaStatus.Code is "Clash" or "IncID" or "InsRights" or "LocOOR" ? r.Response.PaStatus.Code : "FaultyReq" })
        });
    }

    private int made;
    private Task AnswerAsync(JsonObject pac, JsonArray rq, bool ok, string error) => WriteAsync("MMM-PAC-V2.2", new JsonObject
    {
        ["Header"] = "MMM-PAC-V2.2", ["MInstanceID"] = m.ID, ["ProcessActionID"] = (string?)pac["ProcessActionID"] ?? "", ["ProcessActionTime"] = PgmAim.Time(),
        ["RQ-Complements"] = rq.DeepClone(),
        ["PAStatus"] = new JsonArray(ok ? new JsonObject { ["Ack"] = "Ack" } : new JsonObject { ["Error"] = error })
    });

    // THE WORLD AS DOMAIN KNOWLEDGE (MMC-DKN): each place (its M-Location) and each door (its Item) by the name the human says, the room behind a front door said to be where a
    // Persona stands to open it, and the two sounds an A-User makes (Audio Objects).
    private JsonObject KnowledgeOf()
    {
        const string Mmm = "https://ontologies.mpai.community/MMM4/V3.0/mmm#", Osd = "https://ontologies.mpai.community/OSD/V1.5/osd#";
        var world = World.Load(repo);
        var rooms = world["buildings"]!.AsArray().OfType<JsonObject>().SelectMany(b => b["rooms"]!.AsArray().OfType<JsonObject>()).ToList();
        var items = new JsonArray();
        foreach (var (name, id) in places)
        {
            var room = rooms.FirstOrDefault(r => (string?)r["id"] == id);
            var door = room?["door"] as JsonObject;
            var text = room is null ? $"{name}: a place of the MMM." : $"{name}: a room." + (door is not null ? $" It is entered by the {(string?)door["name"]} ({(string?)door["id"]}): a Persona stands here to open the {(string?)door["name"]} ({(string?)door["id"]})." : "");
            // the room behind a front door is also what is meant by "the front door" and by the name of its home
            var synonyms = (string?)door?["from"] == "MVS" && (bool?)room?["public"] != true ? new JsonArray("the front door", "front door", "the apartment front door", "the apartment") : new JsonArray();
            items.Add(new JsonObject { ["ItemID"] = id, ["Name"] = name, ["Synonyms"] = synonyms, ["Reference"] = id, ["Type"] = Mmm + "MLocation", ["Text"] = text });
        }
        foreach (var (name, id) in doors)
            items.Add(new JsonObject { ["ItemID"] = id, ["Name"] = name, ["Synonyms"] = new JsonArray(), ["Reference"] = id, ["Type"] = Mmm + "Item",
                                       ["Text"] = $"The {name}, a door: its Item Properties are OpenState (Open or Closed) and LockState (Locked or Unlocked). Opening it is a Property Change of OpenState." });
        items.Add(new JsonObject { ["ItemID"] = "bell", ["Name"] = "bell", ["Synonyms"] = new JsonArray("doorbell", "the bell", "ring the bell"), ["Reference"] = "Bell", ["Type"] = Osd + "AudioObject",
                                   ["Text"] = "The doorbell: rung by an MM-Add of its sound; it sounds in the entrance hall behind the front door." });
        // ITS HUMAN (2026-12-01: "when the bell rings, tell me" said nothing - Basic Knowledge offers MU-Actuate only when the domain names the human to tell): the U-Location of
        // the human of the A-User's Account, where what the A-User tells is rendered (its panel)
        items.Add(new JsonObject { ["ItemID"] = "my-human", ["Name"] = "the human", ["Synonyms"] = new JsonArray("me", "tell me", "let me know", "inform me", "the owner"), ["Reference"] = $"ULoc-{m.HumanOf(User) ?? User}",
                                   ["Type"] = "https://ontologies.mpai.community/MMM4/V3.0/mmm#ULocation", ["Text"] = "The U-Location of this A-User's human, in the Universe: what the A-User tells the human is rendered there by an MU-Actuate of a Speech Object." });
        items.Add(new JsonObject { ["ItemID"] = "knock", ["Name"] = "knock", ["Synonyms"] = new JsonArray("knocking", "knock at the door"), ["Reference"] = "Knock", ["Type"] = Osd + "AudioObject",
                                   ["Text"] = "A knock at the door: made by an MM-Add of its sound, at the front door." });
        return new JsonObject { ["Header"] = "MMC-DKN-V2.5", ["DomainKnowledgeID"] = $"MMM-World-{User}", ["Domain"] = "The world of the MMM as this A-User knows it: its places, its doors and the sounds it can make.", ["Items"] = items };
    }

    // ITS RIGHTS, as the door App's (MMM-RGT): to animate its Persona, to change a door, to add a sound. The M-Instance checks each Process Action with its own Rights.
    private JsonArray RightsOf()
    {
        JsonObject Time(string id) => new() { ["Header"] = "OSD-STM-V1.5", ["SimpleTimeID"] = id + "-T", ["SimpleTimeData"] = new JsonArray(new JsonObject { ["FlagsByte"] = 3, ["StartTime"] = 1767254400000, ["EndTime"] = 1767254400000, ["AccuracyMode"] = "single", ["AccuracyPlusMinus"] = 1 }) };
        string Id(string what) => $"PA-{User}-{what}";
        return new JsonArray(
            new JsonObject { ["Header"] = "MMM-RGT-V3.0", ["MInstanceID"] = "MI1", ["RightsID"] = $"Rights-{User}",
                             ["RightsData"] = new JsonArray(new JsonObject { ["DeonticVerb"] = "May", ["Level"] = "Internal", ["PAIDOrPA"] = new JsonArray(new JsonObject { ["ProcessActionID"] = Id("Walk") }, new JsonObject { ["ProcessActionID"] = Id("Door") }, new JsonObject { ["ProcessActionID"] = Id("Sound") }, new JsonObject { ["ProcessActionID"] = Id("Tell") }) }) },
            new JsonObject { ["Header"] = "MMM-2AP-V3.0", ["MInstanceID"] = "MI1", ["MMAnimatePAID"] = Id("Walk"), ["Time"] = Time(Id("Walk")), ["MMAnimatePARQ"] = new JsonObject { ["RQ1"] = new JsonObject { ["Complement"] = "Nil", ["ItemID"] = Persona } } },
            new JsonObject { ["Header"] = "MMM-PCP-V3.0", ["MInstanceID"] = "MI1", ["PropertyChangePAID"] = Id("Door"), ["Time"] = Time(Id("Door")), ["PropertyChangePARQ"] = new JsonObject() },
            new JsonObject { ["Header"] = "MMM-2DP-V3.0", ["MInstanceID"] = "MI1", ["MMAddPAID"] = Id("Sound"), ["Time"] = Time(Id("Sound")), ["MMAddPARQ"] = new JsonObject() },
            // to tell its human something (2026-12-01: "when the bell rings, tell me" - the words were dropped): MU-Actuate of its speech At the human's U-Location
            new JsonObject { ["Header"] = "MMM-3CP-V3.0", ["MInstanceID"] = "MI1", ["MUActuatePAID"] = Id("Tell"), ["Time"] = Time(Id("Tell")), ["MUActuatePARQ"] = new JsonObject() });
    }

    // The room behind the front door (a door from the Square) nearest to the A-User's Persona: where a doorbell sounds.
    private string? BehindNearestFrontDoor()
    {
        var info = m.InfoOf(User); if (info?["X"] is null) return null;
        double x = (double)info["X"]!, y = (double)info["Y"]!;
        var world = World.Load(repo);
        return world["buildings"]!.AsArray().OfType<JsonObject>().SelectMany(b => b["rooms"]!.AsArray().OfType<JsonObject>())
            .Where(r => (string?)r["door"]?["from"] == "MVS" && (bool?)r["public"] != true)
            .OrderBy(r => Math.Pow((double)r["door"]!["x"]! - x, 2) + Math.Pow((double)r["door"]!["y"]!  - y, 2)).Select(r => (string?)r["id"]).FirstOrDefault();
    }

    private static JsonObject OpenState(string item, string value) =>
        new() { ["Header"] = "MMM-IPR-V3.0", ["ItemID"] = item, ["Properties"] = new JsonArray(new JsonObject { ["Name"] = "OpenState", ["Value"] = value }) };
    private string NameOfDoor(string id) => "the " + (doors.FirstOrDefault(d => d.Value == id).Key ?? id).ToLowerInvariant();
    // A place by the name a human says (the living room, the entrance hall), not its ID (2026-12-01: the panels said "walking to Apt-Living")
    private string NameOfPlace(string id) => id.EndsWith("-Doorstep", StringComparison.Ordinal) ? "the front door, outside" : places.FirstOrDefault(p => p.Value == id).Key is { Length: > 1 } n ? (char.IsUpper(n[1]) ? n : "the " + char.ToLowerInvariant(n[0]) + n[1..]) : id;
    // What a Property Change made of the Item: its OpenState (open, closed), else "done"
    private static string StateIn(IEnumerable<JsonNode> with) =>
        with.OfType<JsonObject>().SelectMany(w => (w["Properties"] as JsonArray ?? []).OfType<JsonObject>()).Select(p => (string?)p["Value"]).FirstOrDefault(v => v is not null)?.ToLowerInvariant() ?? "done";

    // Until the M-Instance says that the animation of the Item is over (its walk, its speech).
    private async Task AnimatedAsync(string item)
    {
        for (var i = 0; i < 900 && !stop.IsCancellationRequested; i++)
        {
            await Task.Delay(200);
            if (Where() is not { } at) return;
            var cap = await me.PerformAsync("MM-Capture", Uc2.C(at: at, with: Uc2.PointOfView("PoV-" + User)));
            var things = cap.Response.Complements?.With?.OfType<JsonObject>().FirstOrDefault()?["ItemValueOrRef"]?[0]?["Things"]?.AsArray().OfType<JsonObject>() ?? [];
            var t = things.FirstOrDefault(x => (string?)x["ID"] == item);
            if (t is null || (bool?)t["Animating"] != true) return;
        }
    }
}

// THE A-USERS OF THE WORLD: each A-User whose Persona is in the world has its agent, started when the Persona is placed (at its deployment, or when the world starts again) and
// stopped when the A-User is no more (a Visitor's Account removed).
public sealed class AUserAgents(MInstance m, HttpClient inside, IReadOnlyDictionary<string, string> places, IReadOnlyDictionary<string, string> doors, ILanguageModel model, ISpeechSynthesiser voice, string repo)
{
    public ISpeechSynthesiser? MaleVoice { get; set; }
    public string? OrdersFolder { get; set; }      // where the A-Users' waiting orders are kept, with the world's state
    // The Building Service's grant of a seat, given by the host to each A-User's agent.
    public Func<string, string, string, Task<bool>>? GrantSeat { get; set; }

    private readonly ConcurrentDictionary<string, AUserAgent> agents = new(StringComparer.Ordinal);
    public AUserAgent? Of(string aUser) => agents.GetValueOrDefault(aUser);

    public async Task KeepAsync(CancellationToken stopping)
    {
        while (!stopping.IsCancellationRequested)
        {
            try
            {
                var now = m.AUsers();
                foreach (var (user, persona) in now)
                    if (!agents.ContainsKey(user) && m.InfoOf(user)?["Location"] is not null)
                    {
                        // the voice follows the Persona: a male one speaks with the male voice
                        var speaks = m.Get(persona)?.Model?.Contains("_Male_", StringComparison.Ordinal) == true && MaleVoice is not null ? MaleVoice : voice;
                        var a = new AUserAgent(m, inside, user, persona, places, doors, model, speaks, repo) { GrantSeat = GrantSeat, OrderFile = OrdersFolder is null ? null : Path.Combine(OrdersFolder, user + ".txt") };
                        agents[user] = a;
                        _ = Task.Run(a.Start);
                    }
                foreach (var gone in agents.Keys.Except(now.Select(x => x.User)).ToList())
                    if (agents.TryRemove(gone, out var a)) a.Stop();
            }
            catch (Exception e) { Console.Error.WriteLine("A-Users: " + e.Message); }
            await Task.Delay(3000, stopping).ContinueWith(_ => { });
        }
    }

    // The doors of the world, by the names a human says (world.json): Items of the M-Instance (2026-11-27).
    public static Dictionary<string, string> DoorsOf(string repo)
    {
        var doors = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var w = JsonNode.Parse(File.ReadAllText(Path.Combine(repo, "AllApps", "MMM", "Viewer", "world", "world.json")))!;
        foreach (var b in w["buildings"]?.AsArray() ?? [])
            foreach (var d in (b?["doors"] as JsonArray ?? []).Concat((b?["rooms"]?.AsArray() ?? []).Select(r => r?["door"])).OfType<JsonObject>())
                if ((string?)d["id"] is { } id) doors.TryAdd(((string?)d["name"] ?? id).Replace(",", ""), id);
        return doors;
    }

    // The places of the world, by the names a human says: the square, the buildings and their rooms (world.json).
    public static Dictionary<string, string> PlacesOf(string repo)
    {
        var places = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var w = JsonNode.Parse(File.ReadAllText(Path.Combine(repo, "AllApps", "MMM", "Viewer", "world", "world.json")))!;
        void Add(JsonNode? n) { if ((string?)n?["id"] is { } id) places.TryAdd(((string?)n["name"] ?? id).Replace(",", ""), id); }
        Add(w["square"]);
        foreach (var b in w["buildings"]?.AsArray() ?? [])
        {
            // A HOME ITSELF IS NOT A PLACE TO STAND IN, its rooms are (2026-12-07: "go to the Apartment front door" was taken as going to the Apartment, which is refused).
            var rooms = b?["rooms"]?.AsArray() ?? [];
            var home = rooms.Count > 0 && (bool?)b?["public"] != true && rooms.All(r => (bool?)r?["public"] != true);
            if (!home) Add(b);
            foreach (var r in rooms) Add(r);
        }
        return places;
    }

    // The voice of A-User Formation: the Text-To-Speech of MMC (Piper), as a Speech Object whose data is a WAV file (16 kHz, 16 bit, mono).
    public sealed class Voice(SummaryServices tts, bool male = false) : ISpeechSynthesiser
    {
        public async Task<JsonObject> SynthesiseAsync(string text)
        {
            var pcm = male ? await tts.SynthesiseMaleAsync(text) : await tts.SynthesiseAsync(text, "en");
            var speech = BasicSpeechObject.FromData(DoorUseCase.Wav(pcm), new SpeechQualifier
            {
                SpeechQualifierID = PgmAim.NewId("sq"),
                Format = new SpeechFormat
                {
                    ContentFormats = new SpeechContentFormats { RawData = new Pcm { SamplingFrequency = 16000, Precision = 16 } },
                    TransportFormats = new SpeechTransportFormats { FileFormat = SpeechFileFormat.Wav }
                }
            });
            return (JsonObject)JsonNode.Parse(MpaiJson.ToJson(speech))!;
        }
    }
}
