using System.Collections.Concurrent;
using System.Text.Json.Nodes;
using AIF.Controller;
using AIF.Store;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;
using Mpai.Aif.Api;
using Mpai.Core;
using Mpai.Core.OSD;
using Mpai.Mmm.Client;
using Mpai.Pgm;
using Mpai.Ua;          // WorkflowInterpreter, DeviceRegistry, IDevice
using Mpai.Wdl;         // WorkflowReader

namespace Mpai.Mmm.Server;

// "OPEN THE DOOR WHEN THE BELL RINGS" (M3313), WITH THE A-USER OF PGM-AUA. A room with one door; the human of the Host User gives a spoken or written command and sees and
// hears the room (the room and its sound rendered to the human: the only MU-Actuate); the Persona of another User (the Visitor) comes to the door and rings the bell; the
// Host's Persona walks to the door; the door opens (Property Change, Item Property OpenState); the Persona says "welcome". Everything else is MM.
// A PERSONA WALKS WITH MM-ANIMATE (author, 2026-11-16: a walk with MM-Move would be a very long list of MM-Moves): MM-Animate of the Persona, At the M-Location it goes to,
// With its Stream - for the A-User, the Portable Avatar that A-User Formation formed. The M-Instance takes the Persona there along the walk and says when it is over.
//
// The Host User is an A-User App: its User Agent (this class, the Host part) and the A-User Module (1PGM-ATU-V1.0-I01) that the AIF Controller runs, through the Controller
// API only. The User Agent writes to the Module the Human Command and the words, and the sounds its Persona hears in the room (each Audio Object of an MM-Capture of the room,
// as a Basic Audio Object); it reads from the Module the Human Command Responses, the Actions, the Portable Avatars and the Process Action Requests, which it performs on the
// M-Instance through the MMM-API (MM-Animate With the Portable Avatar named as its Stream) and whose Responses it writes back - for an MM-Animate, when the M-Instance says the
// animation is over (the Persona has reached the place, the speech is said).
// In the Module: Basic Knowledge reads the command with a language model and finds its Condition; A-User Control keeps the goal pending and asks Context Description to report
// the event; Context Description recognises the bell in the Basic Audio Object; A-User Control asks Basic Knowledge again, the Condition held; A-User Formation forms the walk;
// A-User Control requests MM-Animate (walk), then Property Change (door), then has the speech formed and requests MM-Animate (speech).
// What is a stand-in: the walk is a straight line at WalkSpeed (the M-Instance's reading of the Stream); the wave of the Greeting is drawn by the page while the Persona speaks.
// THE WORKFLOW OF THE APP (N-80, 2026-12-07): the Host's User Agent runs Apps/PGM/AUA/PGM-AUA.orch with the interpreter of the User Agent. The workflow asks the Controller
// to start and stop the Module and binds the User Agent's devices to its boundary: Command (the Human Command and its words), Hearing (the sounds of the room), Seeing, Room
// (the M-Instance: Process Action Requests performed, their Responses given back), Response, Doing and Avatar. This class supplies those devices; it no longer starts the
// Module or reads its Ports itself. A new scene ends the workflow (its On Stop stops the Module) and runs it again.
public sealed class DoorUseCase
{
    public const string Room = "Room", Doorway = "Doorway", Porch = "Porch", Hall = "Hall", Street = "Street", Door = "Door", Host = "Host", Visitor = "Visitor", HostPersona = "HostPersona", VisitorPersona = "VisitorPersona", Human = "ULocHuman";
    public const string Module = "1PGM-ATU-V1.0-I01";
    public const double WalkSpeed = 1.0;            // metres a second: the page draws the walk at this speed
    public const double RoomSize = 6;               // the room is 6 m by 6 m, its centre at 0,0; the door in the south wall, at 0,-3
    private static readonly double[] DoorAt = [0, -3], HostStart = [1.6, 1.4], DoorwayAt = [0, -2.2], StreetCentre = [0, -7.5], VisitorStart = [3.5, -9.5], OutsideDoor = [0, -3.8], VisitorIn = [0.6, -1.6];

    private static string MI = "MI1";
    private readonly MInstance m;
    private readonly HttpClient http;
    private readonly SummaryServices voice;
    private readonly WhisperAsr? whisper;
    private readonly string repo, llm;
    private MmmClient host = null!, visitor = null!;
    private IControllerApi api = null!;
    private readonly string? controllerUrl;   // --controller: the A-User Module runs on that Controller (an instance of MPAI as a Service), not on one of this program
    private WorkflowInterpreter? interpreter;          // the run of PGM-AUA.orch; its Module's MODULE_ID is the one the Controller returned
    private CancellationTokenSource? workflowStop;
    private Task? workflowRun;
    private int moduleId => interpreter?.ModuleId ?? -1;
    private readonly HostDevice command = new(), hearing = new(), seeing = new(), room = new();
    private readonly List<string> log = [];
    private readonly HashSet<string> heard = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, double[]> positions = new() { [HostPersona] = HostStart, [VisitorPersona] = VisitorStart };
    private readonly SemaphoreSlim toModule = new(1, 1);
    private readonly ConcurrentDictionary<string, JsonObject> avatars = new(StringComparer.Ordinal);   // the Portable Avatars of the Module, by ID: the Streams its MM-Animates name
    private readonly ConcurrentDictionary<string, bool> streamed = new(StringComparer.Ordinal);   // the Portable Avatars some MM-Animate named as its Stream
    private int sounds, commands;
    private string? pending, lastCommand;   // the page shows the last command accepted until the Module requests a Property Change
    private int acceptedOf;                 // the command (its number) whose first acceptance was seen

    public DoorUseCase(MInstance m, HttpClient http, SummaryServices voice, WhisperAsr? whisper, string repo, string llm, string? controllerUrl = null)
    {
        this.controllerUrl = controllerUrl;
        this.m = m; this.http = http; this.voice = voice; this.whisper = whisper; this.repo = repo; this.llm = llm;
    }

    // ---------------------------------------------------------------- the M-Instance as it starts
    public static void Setup(MInstance m)
    {
        MI = m.ID;
        m.AddLocation(Street, isPublic: true, x: StreetCentre[0], y: StreetCentre[1], size: 9);
        m.AddLocation(Room, holder: Host, isPublic: true, x: 0, y: 0, size: RoomSize);
        m.AddLocation(Doorway, holder: Host, isPublic: true, x: DoorwayAt[0], y: DoorwayAt[1], size: 1, at: Room);   // the place inside the door, an M-Location in the Room
        m.AddLocation(Hall, holder: Host, isPublic: true, x: VisitorIn[0], y: VisitorIn[1], size: 1, at: Room);       // where a visitor stands, inside
        m.AddLocation(Porch, isPublic: true, x: OutsideDoor[0] - StreetCentre[0], y: OutsideDoor[1] - StreetCentre[1], size: 1, at: Street);   // outside the door
        m.AddLocation(Human, universe: true);
        PlaceItems(m);
        m.AddUser(Host, "human1");
        m.AddUser(Visitor, "human2");
    }

    // The Items as the scene starts: the door closed, each Persona at its place. Called again for a new scene (the M-Instance as it was set up, not a Process Action).
    private static void PlaceItems(MInstance m)
    {
        // The door is the Host's: an Item (a 3D Model Object) in the south wall, with its Item Properties.
        m.AddItem(Door, "OSD-3DO-V1.5", Host, Room, DoorAt[0], DoorAt[1], yaw: 0, kind: "Door", ("OpenState", JsonValue.Create("Closed")), ("LockState", JsonValue.Create("Unlocked")));
        m.AddItem(HostPersona, "OSD-3DO-V1.5", Host, Room, HostStart[0], HostStart[1], yaw: 160);
        m.AddItem(VisitorPersona, "OSD-3DO-V1.5", Visitor, Street, VisitorStart[0] - StreetCentre[0], VisitorStart[1] - StreetCentre[1], yaw: 0);
        m.SetModel(HostPersona, "Persona1.glb");
        m.SetModel(VisitorPersona, "Persona2.glb");
        // A table with two stools in the middle of the room, between the Host's Persona and the door: its walk goes round it (the M-Instance computes the way).
        m.AddItem(Table, "OSD-3DO-V1.5", Host, Room, TableAt[0], TableAt[1], yaw: 0, kind: "Table");
        m.SetFootprint(Table, 1.8, 0.7);
    }
    public const string Table = "Table";
    // The Domain Knowledge of this M-Instance (MMC-DKN-V2.5): its Items and M-Locations with their Names, Synonyms, References and Types.
    public const string DoorKnowledge = "Apps/PGM/AUA/Access/DoorDomainKnowledge.json";
    // The Rights of the Host User in this M-Instance (MMM-RGT-V3.0 and the Process Actions they name): A-User Control offers what they allow (N-56).
    public const string DoorRights = "Apps/PGM/AUA/Access/DoorRights.json";
    // The Host's Audio Object "Music" (the door Domain Knowledge): ten seconds of guitar of the repository, which the User Agent gives with an MM-Add of the A-User (N-56).
    public const string Music = "Music", MusicFile = "Test/Data/Music/guitar-el-noi-de-la-mare.wav";
    private static readonly double[] TableAt = [0.8, -0.4];

    // dotnet run --project AllApps/MMM/Server -- [url] --door [--llm llama3.2:3b] [--controller <MPAI as a Service>]: the M-Instance of the door, its page at <url>/viewer/door.html.
    public static async Task<int> RunAsync(MInstance m, string url, string repo, string[] args)
    {
        Setup(m);
        var app = MmmServer.Build(m, url, Path.Combine(repo, "AllApps", "MMM", "Viewer"));
        using var voice = new SummaryServices(repo);
        var llm = Array.IndexOf(args, "--llm") is var k and >= 0 && k + 1 < args.Length ? args[k + 1] : "llama3.2:3b";   // the language model of Basic Knowledge
        var whisper = new WhisperAsr(repo);          // started by the warm-up, AFTER the language model is loaded (N-48)
        var http = new HttpClient { BaseAddress = new Uri(url) };
        var controller = Array.IndexOf(args, "--controller") is var c and >= 0 && c + 1 < args.Length ? args[c + 1] : null;
        var door = new DoorUseCase(m, http, voice, whisper.Available ? whisper : null, repo, llm, controller);
        // The human's side (outside the MMM-API): the command to its User, written or spoken; what its User tells it; the sound of the room, rendered (MU-Actuate).
        app.MapPost("/door/command", async (HttpContext ctx) => { var text = await new StreamReader(ctx.Request.Body).ReadToEndAsync(); await door.CommandAsync(text); return Results.Ok(); });
        app.MapPost("/door/speak", async (HttpContext ctx) => { using var ms = new MemoryStream(); await ctx.Request.Body.CopyToAsync(ms); return Results.Text(await door.SpokenAsync(ms.ToArray())); });
        app.MapPost("/door/visitor", (string? sound) => { _ = Task.Run(() => door.VisitAsync(sound ?? "bell")); return Results.Ok(); });
        app.MapGet("/door/log", () => Results.Json(new
        {
            log = door.Log, pending = door.pending, walkSpeed = WalkSpeed, asr = whisper.Available && door.asrReady,
            ready = door.Ready, readiness = door.Readiness, scene = door.scene, resetting = door.resetting
        }));
        // The Face and Body Descriptors of a Portable Avatar that animates a Persona (the Stream of an MM-Animate), as the page renders it: their Data, the timed Behaviours.
        app.MapGet("/door/avatar/{id}", (string id) =>
        {
            if (m.Get(id)?.Body is not { } b) return Results.NotFound();
            var pav = b["ItemValueOrRef"]?[0] as JsonObject ?? b;
            static string[] Data(JsonNode? o, string key) => (o?[key] as JsonArray ?? []).Select(d => (string?)d?["Data"]).Where(d => d is not null).Select(d => d!).ToArray();
            return Results.Json(new { body = Data(pav["BodyDescriptorsObject"], "BodyDescriptorsData"), face = Data(pav["FaceDescriptorsObject"], "FaceDescriptorsData") });
        });
        app.MapPost("/door/reset",async () => { await door.ResetAsync(); return Results.Ok(); });   // "New scene": the door closed, the Personae at their places, the Module started again
        app.MapGet("/door/status", () => Results.Json(door.ModuleStatus()));   // the AIMs of the A-User Module, as the Controller reports them
        app.MapGet("/door/sound/{id}", (string id) => m.Get(id) is { } it && it.Body is { } body && PcmOf(body) is { } pcm ? Results.Bytes(Wav(pcm), "audio/wav") : Results.NotFound());
        await app.StartAsync();
        Console.WriteLine($"M-Instance {m.ID} on {url}; the door page at {url.TrimEnd('/')}/viewer/door.html");
        await door.StartAsync();
        await app.WaitForShutdownAsync();
        return 0;
    }

    public object ModuleStatus()
    {
        var s = api.Status(moduleId);   // over MPAI-MAS: FAILED, no AIMs (the instance does not report them yet)
        return new { error = s.Error.ToString(), aims = s.Aims.Select(a => new { a.Aim, status = a.Status.ToString(), a.Reason, a.Reports }) };   // only what the Controller reports: no AIM is looked into
    }

    public IReadOnlyList<string> Log { get { lock (log) return log.ToList(); } }
    private void Say(string who, string text) { lock (log) log.Add($"{DateTime.Now:HH:mm:ss} {who}: {text}"); Console.WriteLine($"{who}: {text}"); }

    // ---------------------------------------------------------------- the Host: the User Agent of the A-User App
    public async Task StartAsync()
    {
        host = new MmmClient(http, Host, m.TokenOf(Host));
        visitor = new MmmClient(http, Visitor, m.TokenOf(Visitor));
        // The room and its sound are rendered to the human of the Host: MU-Actuate (M-Instance -> Universe), the one Process Action of the use case that is not MM.
        var r = await host.PerformAsync("MU-Actuate", Uc2.C(Room, at: Human));
        Say("M-Instance", $"MU-Actuate of the Room to the human of the Host: {r.Http} {r.Response.PaStatus.Code}");

        // ON AN INSTANCE OF MPAI AS A SERVICE (2026-11-26): the A-User Module is the instance's, built with its settings and its language model; this program only asks its Controller.
        if (controllerUrl is not null)
        {
            api = new Mpai.Mas.Client.RemoteControllerApi(controllerUrl, Environment.GetEnvironmentVariable("MPAI_MAS_TOKEN"));
            Say("Controller", $"the A-User Module {Module} runs on {controllerUrl}");
            llmReady = true;   // the language model is the instance's
        }
        else
        {
        // The A-User Module, on the Controller: the L3s of the repository, copied with the settings of this App.
        var folder = Path.Combine(Path.GetTempPath(), "door-a-user-" + Environment.ProcessId);
        Directory.CreateDirectory(folder);
        // The language model stays loaded for the whole demonstration (Ollama unloads an idle model after 5 minutes: the next command would wait for it to load again).
        model = new OllamaModel(llm) { KeepAlive = "3h" };
        // The Module is configured by the same host class as the MMM A-User's (AUserModule): its AIMs, their L3s and settings, the Domain Knowledge and the Rights of the door M-Instance.
        // The orders go through Planning (translation, read-back, acceptance), as for the MMM A-User: Planning has the State of the door M-Instance (DomainState), and this User Agent
        // runs the accepted Workflow (OrderWorkflow) and takes the "yes".
        string[] places = [Room, Doorway, Hall, Porch, Street];
        module = new AUserModule(repo, folder, HostPersona, [Door], places, places, JsonNode.Parse(File.ReadAllText(Path.Combine(repo, DoorKnowledge)))!.AsObject(),
            JsonNode.Parse(File.ReadAllText(Path.Combine(repo, DoorRights)))!.AsArray(), model, new Voice(voice),
            // Interpretation in Context only interprets here: the orders of this use case are translated by Basic Knowledge
            settingsMore: new JsonObject { ["1PGM-IIC-V1.0-I01"] = new JsonObject { [Mpai.Pgm.InterpretationAim.FixedOrdersSetting] = "0", [Mpai.Pgm.InterpretationAim.AsksDomainAccessSetting] = "0" } });
        api = module.Api;
        Say("Controller", $"the A-User Module {Module} runs on the Controller of this program (Basic Knowledge with {llm})");
        }

        _ = Task.Run(ListenAsync);
        // THE WORKFLOW AFTER THE WARM-UP (N-81): its prompt says "The A-User is ready"; started before, it said so while the page still said the language model, the voice and
        // the speech recognition were loading. A command written meanwhile waits on its device and reaches the Module when the workflow starts. A New scene pressed during
        // the warm-up has started it already.
        _ = Task.Run(async () => { await WarmUpAsync(); if (interpreter is null) await StartWorkflowAsync(); });
    }

    private OllamaModel? model;

    // READY WHEN THE PAGE OPENS (N-37 1): the language model, the voice and Whisper are loaded before the first command; the page says when the A-User is ready.
    private volatile bool llmReady, voiceReady;
    internal volatile bool asrReady;
    private volatile string? warmUpProblem;
    public bool Ready => llmReady && voiceReady && (whisper is null || asrReady);
    public string Readiness => Ready ? "The A-User is ready." + (whisper is null ? " (No speech recognition on this machine: write the command.)" : "")
        : "The A-User is getting ready: " + string.Join(", ", new[] { llmReady ? null : $"the language model ({llm})", voiceReady ? null : "the voice", whisper is null || asrReady ? null : "the speech recognition" }.Where(x => x is not null))
          + (warmUpProblem is null ? "..." : " - " + warmUpProblem);

    private async Task WarmUpAsync()
    {
        var t = DateTime.Now;
        var llmTask = Task.Run(async () =>
        {
            for (var i = 0; i < 30 && !llmReady && model is not null; i++)
                try { await model.AnswerAsync("Answer in JSON.", "Say ready.", new JsonObject { ["type"] = "object" }); llmReady = true; Say("User Agent", $"the language model {llm} is loaded ({(DateTime.Now - t).TotalSeconds:0.0} s)"); }
                catch (Exception e) { warmUpProblem = "the language model does not answer (is Ollama running?): " + e.Message; await Task.Delay(2000); }
        });
        var voiceTask = Task.Run(async () =>
        {
            try { await voice.SynthesiseAsync("Ready.", "en"); voiceReady = true; Say("User Agent", $"the voice is loaded ({(DateTime.Now - t).TotalSeconds:0.0} s)"); }
            catch (Exception e) { warmUpProblem = "the voice: " + e.Message; }
        });
        var asrTask = Task.Run(async () =>
        {
            if (whisper is null) return;
            // THE LANGUAGE MODEL FIRST, THEN WHISPER (N-48, 2026-11-24). Both use the 4 GB card. When Whisper was started first, the model loaded after it read and wrote 2.3 times slower
            // (the same 83 % of it on the card): the command was accepted in 10-16 s instead of 4-5 and the door opened 17-20 s after the bell instead of 10. Loaded first, it keeps its speed.
            await llmTask;
            whisper.Start();
            using var probe = new HttpClient { Timeout = TimeSpan.FromSeconds(2) };
            var up = false;
            for (var i = 0; i < 120 && !up; i++)
            {
                try { using var r = await probe.GetAsync("http://127.0.0.1:18179/"); up = true; }
                catch { await Task.Delay(500); }
            }
            if (up) { await whisper.RecognizeAsync(new byte[16000]); asrReady = true; Say("User Agent", $"the speech recognition is loaded ({(DateTime.Now - t).TotalSeconds:0.0} s)"); }
            else warmUpProblem = "the speech recognition (Whisper) did not start";
        });
        await Task.WhenAll(llmTask, voiceTask, asrTask);
        if (Ready) { warmUpProblem = null; Say("User Agent", "the A-User is ready: give the command"); }
    }

    // ---------------------------------------------------------------- a new scene (N-37 2)
    // The door closed, the Personae back at their places, the A-User Module stopped and started again on the Controller (nothing pending), without restarting the server.
    internal volatile int scene;
    internal volatile bool resetting;
    private readonly SemaphoreSlim resetOne = new(1, 1);
    public async Task ResetAsync()
    {
        await resetOne.WaitAsync();
        try
        {
            resetting = true;
            Interlocked.Increment(ref visit);                 // the Visitor stops waiting at the door
            await toModule.WaitAsync();
            try
            {
                await StopWorkflowAsync();                    // its On Stop asks the Controller to stop the Module
                avatars.Clear(); pending = null; lastCommand = null;
                foreach (var (id, _) in m.List("OSD-AUO-V1.5")) m.Remove(id);   // the sounds of the last scene
                PlaceItems(m);
                scene++;
                var started = await StartWorkflowAsync();
                Say("M-Instance", $"New scene: the door closed, the Personae at their places; the A-User Module started again: {started}");
            }
            finally { toModule.Release(); }
        }
        finally { resetting = false; resetOne.Release(); }
    }

    private AUserModule? module;

    // THE ORDER WORKFLOW the App shares with the MMM A-User (OrderWorkflow): the door is the front door; the waiting for the bell is the Visitor's.
    private OrderWorkflow Orders => orders ??= new OrderWorkflow("A-User of the door App", MI, () => interpreter, () => workflowStop?.Token ?? CancellationToken.None, words => Say("A-User", words),
        () => Task.FromResult<string?>(Door), IsOpen);
    private OrderWorkflow? orders;

    private bool IsOpen(string door) => (string?)m.Get(door)?.Properties.GetValueOrDefault("OpenState") == "Open";

    // THE STATE OF THE DOOR M-INSTANCE, as Domain Access gives it to Planning: where the Host's Persona is, whom it serves, whether the door is open, and where the door leads - into the
    // Room (the hall: the place behind it, as for the MMM A-User) and out to the Porch (the doorstep).
    private JsonObject? DomainState() => DomainStateOf(m);

    // The same State for any A-User whose Persona is in the door M-Instance and in no place of the building's world (its Items are the Door, the Room, the Porch).
    public static JsonObject? DomainStateOf(MInstance m)
    {
        if (m.Get(HostPersona)?.Location is not { } at) return null;
        var relations = new JsonArray();
        void Is(string subject, string relation, string value) => relations.Add(new JsonObject
        {
            ["Relation"] = new JsonObject { ["Subject"] = subject, ["Relation"] = relation, ["Object"] = value }, ["Source"] = "captured"
        });
        Is(HostPersona, PlnAim.At, at is Porch or Street ? Porch : Room);
        Is(HostPersona, PlnAim.Serves, Host);
        Is(Door, PlnAim.OpenState, (string?)m.Get(Door)?.Properties.GetValueOrDefault("OpenState") == "Open" ? "Open" : "Closed");
        Is(Door, PlnAim.LeadsInto, Room);
        Is(Door, PlnAim.LeadsOutTo, Porch);
        // ALL THE M-LOCATIONS, EACH IN ITS CONTEXT: a place within the place that contains it, the outermost within the M-Instance; and the Items that stand in a place.
        foreach (var (id, _) in m.List("MMM-LOC")) Is(id, PlnAim.Within, m.Get(id)?.Location ?? m.ID);
        foreach (var item in new[] { Door, HostPersona, VisitorPersona, Table }) if (m.Get(item)?.Location is { } place) Is(item, PlnAim.Within, place);
        return new JsonObject { ["Header"] = "MMC-STT-V2.5", ["StateID"] = PgmAim.NewId("stt"), ["StateTime"] = PgmAim.Time(), ["Relations"] = relations };
    }

    // The voice of A-User Formation: the Text-To-Speech of MMC (Piper), as a Speech Object whose data is a WAV file (16 kHz, 16 bit, mono).
    private sealed class Voice(SummaryServices tts) : ISpeechSynthesiser
    {
        public async Task<JsonObject> SynthesiseAsync(string text)
        {
            var pcm = await tts.SynthesiseAsync(text, "en");
            var speech = BasicSpeechObject.FromData(Wav(pcm), new SpeechQualifier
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

    // WHAT THE USER AGENT GIVES THE MODULE goes to the device the workflow streams it from: the Human Command and its words to Command, the sounds of the room to Hearing,
    // the Responses of the M-Instance to Room. The interpreter writes them to the Module's Ports, in the order each device produced them.
    private Task WriteAsync(string dataType, JsonNode data)
    {
        var device = dataType switch { "PGM-HCM-V1.0" or "OSD-BTO-V1.5" or "MMC-TDO-V2.5" => command, "MMM-PAC-V3.0" or "MMC-STT-V2.5" => room, _ => hearing };
        device.Produce(dataType, data.ToJsonString());
        return Task.CompletedTask;
    }

    // ---------------------------------------------------------------- the workflow of the App and its devices

    private DeviceRegistry Devices()
    {
        room.OnDeliver = (type, json) => OnOutputAsync(type, JsonNode.Parse(json)!.AsObject());   // a Process Action Request, performed on the M-Instance
        var response = new HostDevice { OnDeliver = (type, json) => OnOutputAsync(type, JsonNode.Parse(json)!.AsObject()) };
        var doing    = new HostDevice { OnDeliver = (type, json) => OnOutputAsync(type, JsonNode.Parse(json)!.AsObject()) };
        var avatar   = new HostDevice { OnDeliver = (type, json) => OnOutputAsync(type, JsonNode.Parse(json)!.AsObject()) };
        var registry = new DeviceRegistry()
            .RegisterDevice("Command", command).RegisterDevice("Hearing", hearing).RegisterDevice("Seeing", seeing).RegisterDevice("Room", room)
            .RegisterDevice("Response", response).RegisterDevice("Doing", doing).RegisterDevice("Avatar", avatar)
            .RegisterDevice("Plan", new HostDevice { OnDeliver = (type, json) => OnOutputAsync(type, JsonNode.Parse(json)!.AsObject()) })
            // the prompts of the workflow, said on the page's log
            .RegisterPresent("screen", data => { if (data.TryGetValue("Prompt", out var words)) Say("A-User App", words); return Task.CompletedTask; });
        return Orders.Register(registry);
    }

    // The workflow runs until a new scene or the end of the program; returns when the Module has been started (or the workflow ended without starting it).
    private async Task<string> StartWorkflowAsync()
    {
        var workflow = new WorkflowReader().Read(File.ReadAllText(Path.Combine(repo, "Apps", "PGM", "AUA", "PGM-AUA.orch")));
        // What a device produced after the last run stopped is NOT dropped: the new run writes it. The Response to an MM-Animate that was being performed when New scene was
        // pressed comes after the old run stopped; A-User Control keeps its state across a new scene (seen on /door/status, a defect noted in N-80) and waits for that Response,
        // which the code before the workflow also wrote to the new Module. A Response that comes after the scene changed is not given (PerformAsync checks the scene).
        workflowStop = new CancellationTokenSource();
        var run = new WorkflowInterpreter(api.Async(), Devices(), line => Console.WriteLine("[workflow] " + line));
        interpreter = run;
        workflowRun = Task.Run(async () =>
        {
            try { await run.RunAsync(workflow, workflowStop.Token); }
            catch (OperationCanceledException) { }
            catch (Exception e) { Say("User Agent", "the workflow ended: " + e.Message); }
        });
        for (var i = 0; i < 600 && run.ModuleId < 0 && !workflowRun.IsCompleted; i++) await Task.Delay(50);
        return run.ModuleId >= 0 ? "OK" : "not started";
    }

    private async Task StopWorkflowAsync()
    {
        // WHAT WAS PRODUCED BEFORE THE NEW SCENE IS WRITTEN FIRST (found by the end-to-end test of N-80): the Response to the last MM-Animate, given back as "New scene" was
        // pressed, was dropped, and A-User Control - whose state the next scene still showed - waited for it: in the second scene the command was accepted and nothing done.
        // The code before the workflow wrote each Response at once.
        for (var i = 0; i < 40 && (command.Pending + hearing.Pending + room.Pending) > 0; i++) await Task.Delay(50);
        await Task.Delay(300);   // the last one read is being written
        orders?.Stop();
        workflowStop?.Cancel();
        if (workflowRun is { } r) try { await r.WaitAsync(TimeSpan.FromSeconds(20)); } catch { }
    }

    // The human's command: the Human Command (PGM-HCM, instruct) and its words (a Basic Text Object).
    public async Task CommandAsync(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        text = text.Trim();
        Say("Human", text);
        lastCommand = text;
        var hc = new JsonObject
        {
            ["Header"] = "PGM-HCM-V1.0", ["Mode"] = "RQ", ["MInstance"] = MI, ["UEnvironment"] = Human, ["SessionID"] = "door-session",
            ["HumanCommandID"] = $"hc-{++commands}", ["HumanCommandTime"] = PgmAim.Time(), ["CommandType"] = "instruct", ["CommandIntent"] = text
        };
        if (DomainState() is { } domainState) await WriteAsync("MMC-STT-V2.5", domainState);   // the State as it is now, given to Domain Access at its Port
        await WriteAsync("PGM-HCM-V1.0", hc);
        await WriteAsync("OSD-BTO-V1.5", PgmAim.Text(text));
        // the sentence as Text Descriptors, to Interpretation in Context: it gives the Dialogue Act and the Propositions Conversation works from
        await WriteAsync("MMC-TDO-V2.5", new JsonObject
        {
            ["Header"] = "MMC-TDO-V2.5", ["TextDescriptorsObjectID"] = $"t-door-{commands}", ["MInstanceID"] = MI, ["UEnvironmentID"] = Human,
            ["TextDescriptorsData"] = new JsonArray(new JsonObject { ["Data"] = text })
        });
    }

    // A spoken command: recognised with Whisper (the ASR of the L3 of Automatic Speech Recognition) by the User Agent.
    public async Task<string> SpokenAsync(byte[] pcm)
    {
        if (whisper is null || !whisper.Available) return "";
        var text = (await whisper.RecognizeAsync(pcm)).Trim();
        if (text.Length > 0) await CommandAsync(text);
        return text;
    }

    // What the Persona hears: the User Agent MM-Captures the room from the Persona and gives the Module each new sound (the Basic Audio Object of an Audio Object).
    private async Task ListenAsync()
    {
        while (true)
        {
            try
            {
                var r = await host.PerformAsync("MM-Capture", Uc2.C(at: Room, with: Uc2.PointOfView("PoV-Host")));
                var things = r.Response.Complements?.With?.OfType<JsonObject>().FirstOrDefault()?["ItemValueOrRef"]?[0]?["Things"]?.AsArray().OfType<JsonObject>() ?? [];
                foreach (var t in things.Where(t => (string?)t["Kind"] == "Audio" && heard.Add((string)t["ID"]!)))
                {
                    var (_, item) = await host.ReadAsync((string)t["ID"]!);
                    var bao = (item?["ItemValueOrRef"]?[0]?["BasicAudioObjects"]?[0]?["BAObjectIDOrBAObject"]?[0] as JsonObject)?.DeepClone();
                    if (bao is null) continue;
                    // a workflow of an order that waits for the bell takes it, not the Module
                    if (orders?.Publish(((string)t["ID"]!).StartsWith("Knock", StringComparison.Ordinal) ? "knock" : "bell", "") == true) { Say("User Agent", $"the Persona hears {t["ID"]}: the workflow of the order has it"); continue; }
                    Say("User Agent", $"the Persona hears {t["ID"]}: its Basic Audio Object goes to the A-User Module");
                    await WriteAsync("OSD-BAO-V1.5", bao);
                }
            }
            catch (Exception e) { Say("User Agent", "listening: " + e.Message); }
            await Task.Delay(300);
        }
    }

    // What the Module gives, delivered by the workflow to a device of this User Agent.
    private async Task OnOutputAsync(string type, JsonObject data)
    {
        try { await OnOutputCoreAsync(type, data); }
        catch (Exception e) { Say("User Agent", $"{type}: {e.Message}"); }
    }

    private async Task OnOutputCoreAsync(string type, JsonObject data)
    {
        // the Portable Avatar comes in the Process Actions (M3367): it is taken from there; Process Actions that carry none are nothing to do here (A-User Control requests them)
        if (type == "MMM-PAT-V3.0")
        {
            if (AufAim.PortableAvatarIn(data) is not { } carried) return;
            (type, data) = ("PAF-PAV-V1.6", (JsonObject)carried.DeepClone());
        }
        switch (type)
        {
            case "PGM-HCM-V1.0":
                Say("A-User Control", $"Human Command Response: {data["ExecutionResult"]}");
                // the first acceptance of a command makes it pending (A-User Control answers again as it goes on: those leave it as it is)
                if ((string?)data["ExecutionResult"] == "accepted" && acceptedOf != commands) { acceptedOf = commands; pending = lastCommand; }
                break;
            case "MMM-ACT-V3.0":
                Say("A-User Control", $"Action: {data["Action"]}");
                break;
            case "MMM-PAC-V3.0":
                await PerformAsync(data);
                break;
            case "MMC-WKF-V2.5":
                Orders.Run(data);
                break;
            case "PAF-PAV-V1.6":
                avatars[(string?)data["PortableAvatarID"] ?? ""] = data;
                Say("A-User Formation", $"Portable Avatar {data["PortableAvatarID"]}{(data["SPOOrSPOID"] is null ? " (motion)" : " (speech)")}");
                // The words of a speech, for the log and the page's speech bubble: from the report of A-User Formation (the Controller's report of the Module, as /door/status).
                if (data["SPOOrSPOID"] is not null && AUserModule.SpokenWordsOf(data) is { } formed)
                    Say("A-User", $"says \"{formed}\"");
                // THE USER AGENT DELIVERS THE SPEECH to the M-Instance (the Module gives the Portable Avatar at its output, never as a Process Action): the Persona is animated With it.
                // A Portable Avatar that only walks is the Stream of the MM-Animate the Module asked for (PerformAsync).
                if (data["SPOOrSPOID"] is not null && AUserModule.SpokenWordsOf(data) is not null) _ = Task.Run(() => SpeakAsync(data));
                break;
        }
    }

    // A Process Action Request of the Module, performed on the M-Instance through the MMM-API; its Response written back to the Module.
    private async Task PerformAsync(JsonObject pac)
    {
        var kind = (string?)pac["DescrMetadata"] ?? "";
        var sceneOf = scene;   // a Response that comes after a new scene started is not written to the new Module
        if (kind is not "MM-Animate") pending = null;   // the command is being done (its first words - "I will open the door when..." - leave it pending)
        var rq = pac["RQ-Complements"] as JsonArray ?? [];
        string? Of(string key) => rq.OfType<JsonObject>().Select(o => (string?)o[key]).FirstOrDefault(v => v is not null);
        var with = rq.OfType<JsonObject>().Select(o => o["Item"]).OfType<JsonObject>().Select(i => (JsonNode)i.DeepClone()).ToArray();
        MmmClient.Result? r = null;
        switch (kind)
        {
            case "MM-Animate":
                // The Stream is a Portable Avatar of the Module: it goes to the M-Instance with the Request.
                var stream = Of("WithItem") ?? "";
                streamed[stream] = true;
                JsonObject? avatar = null;
                for (var i = 0; i < 50 && !avatars.TryGetValue(stream, out avatar); i++) await Task.Delay(100);
                // NO PORTABLE AVATAR: the Module is answered with an error all the same (2026-12-01: it was not answered, and A-User Control waited for that answer for ever - every
                // command after it was accepted and nothing was done, also after New scene)
                if (avatar is null) { Say("User Agent", $"MM-Animate: no Portable Avatar {stream}"); break; }
                r = await host.PerformAsync("MM-Animate", Uc2.C(Of("NilItem"), at: Of("AtItem"), with: [avatar.DeepClone()]));
                Say("User Agent", $"MM-Animate of {Of("NilItem")}{(Of("AtItem") is { } at ? " At " + at : "")} With the Portable Avatar {stream}: the M-Instance answers {r.Http} {r.Response.PaStatus.Code}{(r.Response.PaStatus.Detail is { } d1 ? " (" + d1 + ")" : "")}");
                if (r.Http is >= 200 and < 300) await AnimatedAsync(host, Of("NilItem") ?? HostPersona);
                break;
            case "Property Change":
                r = await host.PerformAsync("Property Change", Uc2.C(Of("NilItem"), with: with));
                // THE DOOR IS OUT OF REACH (the Workflow of an order names the door, not the way to it): the User Agent takes its Persona to the Doorway, as the MMM A-User's does, and asks again
                if (r.Http == 409 && r.Response.PaStatus.Code == "LocOOR")
                {
                    Say("User Agent", $"{HostPersona} is out of reach of {Of("NilItem")}: it walks to the Doorway first: {await WalkAsync(host, HostPersona, Doorway)}");
                    r = await host.PerformAsync("Property Change", Uc2.C(Of("NilItem"), with: with));
                }
                var detail = string.Join(" ", rq.OfType<JsonObject>().Select(o => o.ToJsonString()));
                Say("User Agent", $"Property Change {detail}: the M-Instance answers {r.Http} {r.Response.PaStatus.Code}{(r.Response.PaStatus.Detail is { } d2 ? " (" + d2 + ")" : "")}");
                break;
            // N-56: the A-User plays an Audio Object of the Host At an M-Location: the User Agent gives the Audio Object (its data, as the Host has it) with the Request.
            case "MM-Add":
                var item = Of("NilItem") ?? "";
                var at2 = Of("AtItem") ?? Room;
                var audio = with.FirstOrDefault(w => (string?)w["Header"] == "OSD-AUO-V1.5") ?? (item == Music ? AudioObject($"{Music}-{++sounds}", MusicPcm(repo), "the Host's music: guitar, 16 kHz, 16 bit, mono PCM") : null);
                if (audio is null) { Say("User Agent", $"MM-Add of {item}: the Host has no such Audio Object"); break; }
                var placed = (string)audio["AudioObjectID"]!;
                r = await host.PerformAsync("MM-Add", Uc2.C(placed, at: at2, with: [audio, Attitude($"SA-{placed}", 0, 0, 0)]));
                Say("User Agent", $"MM-Add of the Audio Object {placed} ({item}) At {at2}: the M-Instance answers {r.Http} {r.Response.PaStatus.Code}{(r.Response.PaStatus.Detail is { } d3 ? " (" + d3 + ")" : "")}");
                break;
            // N-56: the A-User tells the human something: MU-Actuate of its Speech Object (formed by A-User Formation) At the human's U-Location.
            case "MU-Actuate":
                var speech = with.FirstOrDefault(w => (string?)w["Header"] == "OSD-BSO-V1.5");
                r = await host.PerformAsync("MU-Actuate", Uc2.C(Of("NilItem"), at: Of("AtItem") ?? Human, with: speech is null ? [] : [speech.DeepClone()]));
                Say("User Agent", $"MU-Actuate of the Speech Object {Of("NilItem")} At {Of("AtItem") ?? Human}: the M-Instance answers {r.Http} {r.Response.PaStatus.Code}{(r.Response.PaStatus.Detail is { } d4 ? " (" + d4 + ")" : "")}");
                if (r.Http is >= 200 and < 300 && (string?)speech?["DescrMetadata"] is { Length: > 0 } told)
                    Say("A-User", $"tells the human \"{told}\"");
                break;
            default:
                Say("User Agent", $"{kind}: not performed by this App");      // answered with an error, as above
                break;
        }
        var ok = r is not null && r.Http is >= 200 and < 300;
        if (sceneOf != scene) return;
        var rs = new JsonObject
        {
            ["Header"] = "MMM-PAC-V3.0", ["MInstanceID"] = MI, ["ProcessActionID"] = (string?)pac["ProcessActionID"] ?? "", ["ProcessActionTime"] = PgmAim.Time(),
            ["RQ-Complements"] = rq.DeepClone(),
            ["PAStatus"] = new JsonArray(ok ? new JsonObject { ["Ack"] = "Ack" } : new JsonObject { ["Error"] = r is null ? "IncID" : ErrorOf(r.Response.PaStatus.Code) })
        };
        await WriteAsync("MMM-PAC-V3.0", rs);
        Say("User Agent", $"the Response of {kind} ({(ok ? "Ack" : "Error")}) goes to the A-User Module");
    }

    // The Persona says what a Portable Avatar of the Module carries: MM-Animate of the Persona With it, until the M-Instance says the speech is over.
    private async Task SpeakAsync(JsonObject avatar)
    {
        // a Process Action Request that names this Portable Avatar as its Stream (the words of a conversation) speaks it already
        await Task.Delay(1500);
        if (streamed.ContainsKey((string?)avatar["PortableAvatarID"] ?? "")) return;
        var r = await host.PerformAsync("MM-Animate", Uc2.C(HostPersona, with: [avatar.DeepClone()]));
        Say("User Agent", $"MM-Animate of {HostPersona} With the Portable Avatar {avatar["PortableAvatarID"]} (speech): the M-Instance answers {r.Http} {r.Response.PaStatus.Code}{(r.Response.PaStatus.Detail is { } d ? " (" + d + ")" : "")}");
        if (r.Http is >= 200 and < 300) await AnimatedAsync(host, HostPersona);
    }

    private static string ErrorOf(string code) => code switch
    {
        "Clash" or "IncID" or "IncDQ" or "InsRights" or "InsValue" or "LocOOR" or "PostRef" or "QualNS" => code,
        _ => "FaultyReq"
    };

    // Until the M-Instance says that the animation of the Item is over (its walk, its speech): what it captures of the Item's M-Location.
    private async Task AnimatedAsync(MmmClient who, string item, string where = Room)
    {
        for (var i = 0; i < 600; i++)
        {
            await Task.Delay(200);
            var cap = await who.PerformAsync("MM-Capture", Uc2.C(at: where, with: Uc2.PointOfView("PoV-" + who.ProcessID)));
            var things = cap.Response.Complements?.With?.OfType<JsonObject>().FirstOrDefault()?["ItemValueOrRef"]?[0]?["Things"]?.AsArray().OfType<JsonObject>() ?? [];
            var t = things.FirstOrDefault(x => (string?)x["ID"] == item);
            if (t is null || (bool?)t["Animating"] != true) { Say("M-Instance", $"the animation of {item} is over{(t is null ? "" : $" (at {t["At"]})")}"); return; }
        }
    }

    // ---------------------------------------------------------------- the Visitor
    // The Visitor's Persona walks to an M-Location: MM-Animate At it, With a Stream of its own (a Portable Avatar that only walks). Returns when the walk is over.
    private async Task<int> WalkAsync(MmmClient who, string persona, string to)
    {
        var stream = new JsonObject { ["Header"] = "PAF-PAV-V1.6", ["MInstanceID"] = MI, ["PortableAvatarID"] = $"pav-{persona}-{++sounds}" };
        var r = await who.PerformAsync("MM-Animate", Uc2.C(persona, at: to, with: [stream]));
        if (r.Http is >= 200 and < 300) await AnimatedAsync(who, persona, to == Porch ? Street : Room);
        return r.Http;
    }

    public static JsonObject Attitude(string id, double x, double y, double yaw)
    {
        var a = Uc2.SpatialAttitude(id, x, y);
        yaw %= 360; if (yaw > 180) yaw -= 360; else if (yaw <= -180) yaw += 360;      // the schema: above -180, at most 180
        a["Orientation"]!["Orientation"] = new JsonArray(yaw, 0.0, 0.0);
        return a;
    }

    private int visit;

    public async Task VisitAsync(string sound = "bell")
    {
        var me = Interlocked.Increment(ref visit);   // a new visit (the Visitor rings after knocking) ends the wait of the earlier one
        // To the door, from the street.
        Say("Visitor", $"MM-Animate of {VisitorPersona} At the Porch: {await WalkAsync(visitor, VisitorPersona, Porch)}");
        if (me != visit) return;   // a new scene started during the walk
        // The bell: the sound of the bell at the door, an Audio Object MM-Added in the room (the bell rings inside).
        var id = $"{(sound == "knock" ? "Knock" : "Sound")}-{++sounds}";
        var pcm = sound == "knock" ? Knock() : Bell();
        var audio = new JsonObject
        {
            ["Header"] = "OSD-AUO-V1.5", ["MInstanceID"] = MI, ["AudioObjectID"] = id,
            ["AudioObjectSpaceTime"] = new JsonObject { ["Header"] = "OSD-SPT-V1.5", ["SpaceTimeID"] = id + "-ST" },
            ["BasicAudioObjects"] = new JsonArray(new JsonObject
            {
                ["BAObjectIDOrBAObject"] = new JsonArray(new JsonObject
                {
                    ["Header"] = "OSD-BAO-V1.5", ["BasicAudioObjectID"] = id + "-B",
                    ["BasicAudioObjectData"] = new JsonArray(new JsonObject { ["Data"] = Convert.ToBase64String(pcm) })
                })
            }),
            ["DescrMetadata"] = "a sound at the door, 16 kHz, 16 bit, mono PCM"
        };
        var r = await visitor.PerformAsync("MM-Add", Uc2.C(id, at: Room, with: [audio, Attitude($"SA-{id}", DoorAt[0], DoorAt[1] + 0.3, 0)]));
        Say("Visitor", $"{(sound == "knock" ? "knocks" : "rings the bell")}: MM-Add of the Audio Object {id} at the door: {r.Http} {r.Response.PaStatus.Code}");
        // The Visitor waits for the door to open (its MM-Capture of the room), then goes in; if nobody opens, it stays outside.
        var opened = false;
        for (var i = 0; i < 90 && !opened; i++)
        {
            if (me != visit) return;
            var cap = await visitor.PerformAsync("MM-Capture", Uc2.C(at: Room, with: Uc2.PointOfView("PoV-Visitor")));
            var things = cap.Response.Complements?.With?.OfType<JsonObject>().FirstOrDefault()?["ItemValueOrRef"]?[0]?["Things"]?.AsArray().OfType<JsonObject>() ?? [];
            opened = things.Any(t => (string?)t["ID"] == Door && (string?)t["Properties"]?["OpenState"] == "Open");
            if (!opened) await Task.Delay(500);
        }
        if (!opened) { if (me == visit) Say("Visitor", "nobody opened the door: the Visitor waits outside"); return; }
        await Task.Delay(4000);
        if (me != visit) return;   // a new scene started meanwhile: the Visitor is back in the street
        Say("Visitor", $"MM-Animate of {VisitorPersona} At the Hall, inside: {await WalkAsync(visitor, VisitorPersona, Hall)}");
    }

    // An Audio Object of one Basic Audio Object (16 kHz, 16 bit, mono PCM), as the Visitor's bell.
    public static JsonObject AudioObject(string id, byte[] pcm, string what) => new()
    {
        ["Header"] = "OSD-AUO-V1.5", ["MInstanceID"] = MI, ["AudioObjectID"] = id,
        ["AudioObjectSpaceTime"] = new JsonObject { ["Header"] = "OSD-SPT-V1.5", ["SpaceTimeID"] = id + "-ST" },
        ["BasicAudioObjects"] = new JsonArray(new JsonObject
        {
            ["BAObjectIDOrBAObject"] = new JsonArray(new JsonObject
            {
                ["Header"] = "OSD-BAO-V1.5", ["BasicAudioObjectID"] = id + "-B",
                ["BasicAudioObjectData"] = new JsonArray(new JsonObject { ["Data"] = Convert.ToBase64String(pcm) })
            })
        }),
        ["DescrMetadata"] = what
    };

    // The music of the Host, as the M-Instance plays its sounds: 16 kHz, 16 bit, mono (the file is 48 kHz stereo: the two channels averaged, every three samples averaged).
    public static byte[] MusicPcm(string repo)
    {
        var wav = File.ReadAllBytes(Path.Combine(repo, MusicFile));
        int channels = BitConverter.ToInt16(wav, 22), rate = BitConverter.ToInt32(wav, 24);
        var data = Speech.PcmOfWav(wav);
        var frames = data.Length / (2 * channels); var step = Math.Max(1, rate / 16000);
        var o = new byte[frames / step * 2];
        for (var f = 0; f + step <= frames; f += step)
        {
            double sum = 0;
            for (var k = 0; k < step; k++) for (var c = 0; c < channels; c++) sum += BitConverter.ToInt16(data, ((f + k) * channels + c) * 2);
            BitConverter.GetBytes((short)Math.Round(sum / (step * channels))).CopyTo(o, f / step * 2);
        }
        return o;
    }

    public static byte[]? PcmOf(JsonObject anyItem)
    {
        var body = anyItem["ItemValueOrRef"]?[0] ?? anyItem;
        foreach (var b in body["BasicAudioObjects"]?.AsArray() ?? [])
            foreach (var o in b?["BAObjectIDOrBAObject"]?.AsArray() ?? [])
                foreach (var d in o?["BasicAudioObjectData"]?.AsArray() ?? [])
                    if ((string?)d?["Data"] is { } b64) return Convert.FromBase64String(b64);
        foreach (var d in body["BasicSpeechObjectData"]?.AsArray() ?? [])
            if ((string?)d?["Data"] is { } b64) return Bare(Convert.FromBase64String(b64));
        // A Portable Avatar: the speech it carries (in the wire form, or with its data as the reference software keeps it)
        if (body["SPOOrSPOID"]?[0] is JsonObject spo) return PcmOf(spo) ?? ((string?)spo["Data"] is { Length: > 0 } d64 ? Bare(Convert.FromBase64String(d64)) : null);
        return null;
    }

    // PCM, without the WAV header when there is one.
    private static byte[] Bare(byte[] data) => data.Length > 44 && data[0] == 'R' && data[1] == 'I' && data[2] == 'F' && data[3] == 'F' ? Speech.PcmOfWav(data) : data;

    // A doorbell: two strikes (E5, then C5), each with its partials, dying away. 16 kHz, 16 bit, mono.
    public static byte[] Bell()
    {
        const int Rate = 16000; var n = (int)(Rate * 2.4); var s = new double[n];
        foreach (var (start, f) in new[] { (0.0, 659.3), (0.75, 523.3) })
            for (var i = (int)(start * Rate); i < n; i++)
            {
                var t = (i - start * Rate) / Rate;
                s[i] += Math.Exp(-t * 2.2) * (Math.Sin(2 * Math.PI * f * t) + 0.45 * Math.Sin(2 * Math.PI * f * 2.76 * t) * Math.Exp(-t * 3) + 0.25 * Math.Sin(2 * Math.PI * f * 5.4 * t) * Math.Exp(-t * 6));
            }
        return Pcm(s, 0.35);
    }

    // A knock: three short bursts of filtered noise.
    public static byte[] Knock()
    {
        const int Rate = 16000; var n = Rate * 1; var s = new double[n]; var rnd = new Random(7); double lp = 0;
        foreach (var start in new[] { 0.05, 0.3, 0.55 })
            for (var i = 0; i < Rate * 0.06; i++) { var t = (double)i / Rate; lp = 0.7 * lp + 0.3 * (rnd.NextDouble() * 2 - 1); s[(int)(start * Rate) + i] += lp * Math.Exp(-t * 60) * 3; }
        return Pcm(s, 0.5);
    }

    private static byte[] Pcm(double[] s, double gain)
    {
        var max = s.Max(Math.Abs); var b = new byte[s.Length * 2];
        for (var i = 0; i < s.Length; i++) BitConverter.GetBytes((short)(s[i] / max * gain * 32767)).CopyTo(b, i * 2);
        return b;
    }

    public static byte[] Wav(byte[] pcm, int rate = 16000)
    {
        using var ms = new MemoryStream(); using var w = new BinaryWriter(ms);
        w.Write("RIFF"u8); w.Write(36 + pcm.Length); w.Write("WAVEfmt "u8); w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(rate); w.Write(rate * 2); w.Write((short)2); w.Write((short)16);
        w.Write("data"u8); w.Write(pcm.Length); w.Write(pcm); w.Flush();
        return ms.ToArray();
    }
}
