using System.Collections.Concurrent;
using System.Text.Json.Nodes;
using AIF.Controller;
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
public sealed partial class AUserAgent
{
    public const string Module = AUserModule.Atu;
    public string User { get; }
    public string Persona { get; }
    private readonly MInstance m;
    private readonly MmmClient me;
    private readonly HttpClient inside;
    private readonly IReadOnlyDictionary<string, string> places;      // the name of a place, as the human says it -> its M-Location
    private readonly IReadOnlyDictionary<string, string> doors;       // the name of a door, as the human says it -> the Item (2026-11-27: the doors are Items)
    private readonly ILanguageModel model;
    private readonly ISpeechSynthesiser voice;
    private readonly string repo;
    private ControllerApi api = null!;
    private int commands, acceptedOf;
    private HostDevice command = new(), hearing = new(), seeing = new(), room = new();      // new ones with each Module (StartModule)
    private CancellationTokenSource? moduleStop;
    private volatile int generation;                                                       // of the Module: what an earlier one still gives is dropped
    private readonly ConcurrentDictionary<string, JsonObject> avatars = new(StringComparer.Ordinal);
    private readonly HashSet<string> heard = new(StringComparer.Ordinal);
    private readonly CancellationTokenSource stop = new();
    private AUserModule? module;

    // WHAT THE HUMAN IS TOLD: the A-User's words and how its commands go, numbered, for the page (it asks for those after the last it has).
    // Seq is the order of what is said among all the A-Users: the page, which asks each A-User separately, shows the lines in that order (2026-12-08).
    public sealed record Entry(long N, long Seq, string Time, string Who, string Text, string? Speech);
    // THE NUMBERS NEVER GO BACK (2026-12-26, "Pete is working on it" for ever): a page asks for what is after the last number it has; an A-User started anew, or a world started anew,
    // that numbered from 1 again was never heard. They start from the time and only grow.
    private static long spoken_ = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
    private readonly List<Entry> log = [];
    public IReadOnlyList<Entry> Since(long n) { lock (log) return log.Where(e => e.N > n).ToList(); }
    public volatile bool Ready;
    // EVERY REPLY OF AN A-USER CAN BE HEARD (2026-12-07: "I did not hear anything from Leo"): one that A-User Formation gave no speech for is given its words to be spoken.
    private readonly ConcurrentDictionary<string, string> toSpeak = new();
    private int said;
    private volatile bool asking, reaccepting;

    // WHAT IS SPOKEN IS WHAT IS SAID (2026-12-23): the report of an action ("walking to the front door") is written only; a sound the A-User makes (the bell) is heard with its report
    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, byte[]> sounds = new();
    private void Did(string what, byte[]? sound = null, string? item = null)
    {
        var id = "";
        if (sound is not null) sounds[id = $"sound-{Interlocked.Increment(ref said)}"] = sound;
        Say("A-User", what, id, rendered: true);
        if (sound is not null && item is not null) _ = ActuateAsync(id, item, null);
    }

    // EACH THING HEARD IN THE UNIVERSE IS AN MU-ACTUATE (2026-12-23): what the human hears of the A-User - its words, the bell it rings - is rendered at the human's U-Location
    public System.Collections.Concurrent.ConcurrentQueue<string> Actuated { get; } = new();   // the sounds of the lines already rendered
    private async Task ActuateAsync(string heard, string item, JsonObject? speech)
    {
        try
        {
            var r = await me.PerformAsync("MU-Actuate", Uc2.C(item, at: $"ULoc-{m.HumanOf(User) ?? User}", with: speech is null ? [] : [speech]));
            if (r.Http is >= 200 and < 300) Actuated.Enqueue(heard);
            else Console.WriteLine($"A-User {User}: not rendered to its human: {r.Response.PaStatus.Detail ?? r.Response.PaStatus.Code}");
        }
        catch (Exception e) { Console.WriteLine($"A-User {User}: not rendered to its human: {e.Message}"); }
    }
    private void Say(string who, string text, string? speech = null, bool rendered = false)
    {
        if (who == "A-User" && speech is null) toSpeak[speech = $"say-{Interlocked.Increment(ref said)}"] = text;
        if (who == "A-User" && !rendered && speech is { Length: > 0 })
        {
            var item = $"said-{User}-{speech}-{DateTime.UtcNow:yyyyMMddHHmmssfff}";
            _ = ActuateAsync(speech, item, new JsonObject { ["Header"] = "OSD-BSO-V1.5", ["BasicSpeechObjectID"] = item, ["DescrMetadata"] = text });
        }
        lock (log) { var next = Interlocked.Increment(ref spoken_); log.Add(new Entry(next, next, DateTime.Now.ToString("HH:mm:ss"), who, text, speech)); if (log.Count > 400) log.RemoveRange(0, 100); }
        Console.WriteLine($"A-User {User} - {who}: {text}");
        if (who == "A-User" && text.TrimEnd().EndsWith('?') && reaccepting) { reaccepting = false; asking = true; _ = Task.Run(() => GiveAsync("yes")); }      // an order the human accepted before and the A-User remembers is read back again, and the human's earlier yes is its answer
        else if (who == "A-User" && text.TrimEnd().EndsWith('?')) asking = true;      // what was said back ends in a question: the human's yes or no answers it; other lines (e.g. "this one comes next") do not cancel it, the answer does
        if (who != "Heard") Record(who == "You", text);
        else
        {
            var colon = text.IndexOf(':');
            if (colon > 0) try { OrderRecord.Add(false, text[..colon], User.Split('-')[0], text[(colon + 1)..].Trim()); } catch (Exception e) { Console.WriteLine(e.Message); }
        }
    }

    // who gave which order to whom, who responded and what (OrderRecord)
    private void Record(bool order, string text)
    {
        var human = m.HumanOf(User) is { } h ? h.Replace("-human", "") : "the human";
        var me = User.Split('-')[0];
        try { OrderRecord.Add(order, order ? human : me, order ? me : human, text); }
        catch (Exception e) { Console.WriteLine($"A-User {User}: the record of orders was not written: {e.Message}"); }
    }

    public AUserAgent(MInstance m, HttpClient inside, string user, string persona, IReadOnlyDictionary<string, string> places, IReadOnlyDictionary<string, string> doors, ILanguageModel model, ISpeechSynthesiser voice, string repo)
    {
        this.m = m; this.inside = inside; User = user; Persona = persona; this.places = places; this.doors = doors; this.model = model; this.voice = voice; this.repo = repo;
        me = new MmmClient(inside, user, m.Resume(user)?.Token);
    }

    // THE A-USER MODULE, on a Controller of its own: the L3s of the repository with the settings of this A-User - its Persona, and the places of the world it may go to.
    public void Start()
    {
        StartModule();
        _ = Task.Run(ListenAsync);
        if (Lessons is not null) Lessons.Changed += Teach;
    }

    // A Module of its own, with its own Controller and devices; the one before, if any, is stopped and whatever it still gives is dropped.
    private void StartModule()
    {
        moduleStop?.Cancel();
        var mine = ++generation;
        lock (attitudeLock) told = null;      // a new Module has not been told where the Persona is
        var token = (moduleStop = CancellationTokenSource.CreateLinkedTokenSource(stop.Token)).Token;
        command = new(); hearing = new(); seeing = new(); room = new();
        Interlocked.Exchange(ref thinking, 0);
        var folder = Path.Combine(Path.GetTempPath(), "mmm-a-user", mine == 1 ? $"{User}-{Environment.ProcessId}" : $"{User}-{Environment.ProcessId}-{mine}");
        // ITS DOMAIN KNOWLEDGE AND ITS RIGHTS (2026-12-01, "MMM Life"), written from the world: the places and the doors by their names, and the sounds it may make - the bell and a
        // knock - so that "ring the bell" is a Process Action it can do (an MM-Add of the bell's sound); the Process Actions it may perform: walk its Persona, change a door, add a sound.
        module = new AUserModule(repo, folder, Persona, doors.Keys, places.Keys, places.Values.Concat(places.Values.Select(v => v + "-Doorstep")).Distinct(), KnowledgeOf(), RightsOf(), new Counted(model, this, mine), voice, rules: RulesOf(), keepsHistory: true);
        api = module.Api;

        // THE WORKFLOW asks the Controller to start the Module, binds the devices and says that the A-User is ready; it runs until the A-User is no more.
        Workflow workflow;
        try { workflow = new WorkflowReader().Read(File.ReadAllText(Path.Combine(repo, "Apps", "MMM", "LIFE", "A-User", "MMM-LIFE-A-User.orch"))); }
        catch (Exception e) { Say("A-User", $"my workflow cannot be read ({e.Message})."); return; }
        Task Delivered(string type, string json) { if (AIF.Controller.TurnTrace.Enabled) Console.WriteLine($"A-User {User} [module gave] {type} {(type == "PAF-PAV-V1.6" ? "speech=[" + AUserModule.SpokenWordsOf(JsonNode.Parse(json)!.AsObject()) + "] body=[" + (JsonNode.Parse(json)!["BodyDescriptorsObject"]?["BodyDescriptorsData"]?.ToJsonString() ?? "") + "] " + DateTime.Now.ToString("HH:mm:ss.fff") : json[..Math.Min(200, json.Length)])}"); return DeliveredNow(type, json); }
        Task DeliveredNow(string type, string json) => mine == generation ? OnOutputAsync(type, JsonNode.Parse(json)!.AsObject()) : Task.CompletedTask;
        room.OnDeliver = Delivered;   // a Process Action Request, performed on the M-Instance
        var devices = new DeviceRegistry()
            .RegisterDevice("Command", command).RegisterDevice("Hearing", hearing).RegisterDevice("Seeing", seeing).RegisterDevice("Room", room)
            .RegisterDevice("History", History())
            .RegisterDevice("Response", new HostDevice { OnDeliver = Delivered })
            .RegisterDevice("Doing",    new HostDevice { OnDeliver = Delivered })
            .RegisterDevice("Avatar",   new HostDevice { OnDeliver = Delivered })
            .RegisterDevice("Plan",     new HostDevice { OnDeliver = Delivered })
            // the prompts of the workflow: said on the human's panel; the first, that the A-User is ready, is only logged: nothing was asked of it
            .RegisterPresent("screen", data => { if (data.TryGetValue("Prompt", out var words)) { var first = !Ready; if (first) Console.WriteLine($"A-User {User} - A-User: {words}"); else Say("A-User", words); Ready = true; if (first) _ = Task.Run(RememberAsync); } return Task.CompletedTask; });
        RegisterEvents(devices);
        interpreter = new WorkflowInterpreter(api.Async(), devices, line => Console.WriteLine($"A-User {User} [workflow] {line}"));
        var run = interpreter;
        _ = Task.Run(async () =>
        {
            try { await run.RunAsync(workflow, token); }
            catch (OperationCanceledException) { }
            catch (Exception e) { Ready = false; Say("A-User", $"my Module did not start ({e.Message})."); Console.Error.WriteLine($"A-User {User}: {e}"); }
        });
    }

    private WorkflowInterpreter? interpreter;

    // THE INTERACTION HISTORY (M3367): the User Agent keeps it for the life of the Module and gives back what is asked for. It reads nothing in it.
    private HostDevice History()
    {
        var turns = new List<JsonNode>();
        var device = new HostDevice();
        device.OnDeliver = (_, json) =>
        {
            var q = JsonNode.Parse(json)!.AsObject();
            if ((string?)q["Mode"] != "RQ") return Task.CompletedTask;
            foreach (var write in q["Write"] as JsonArray ?? [])
                if ((string?)write?["Category"] == "Turns") turns.Add(write!["Content"]!.DeepClone());
            while (turns.Count > 100) turns.RemoveAt(0);
            var r = (JsonObject)q.DeepClone();
            r.Remove("Write"); r.Remove("Read");
            r["Mode"] = "RS"; r["RequestID"] = (string?)q["ExchangeID"]; r["ExchangeID"] = $"{(string?)q["ExchangeID"]}-rs";
            // What the human taught it is part of the history: read with the turns, before them.
            if (q["Read"] is not null) r["Items"] = new JsonArray((Lessons?.Of(Human) ?? []).Select(l => (JsonNode)new JsonObject { ["Lesson"] = l.N, ["Taught"] = new JsonArray(l.Statements
                    .Select(s => (JsonNode)new JsonObject { ["Subject"] = s.Subject, ["Relation"] = s.Relation, ["Object"] = s.Object }).ToArray()) })
                .Concat(turns.Select(t => t.DeepClone())).Select(c => (JsonNode)new JsonObject { ["Category"] = "Turns", ["Content"] = c }).ToArray());
            device.Produce("PGM-IHI-V1.0", r.ToJsonString());
            return Task.CompletedTask;
        };
        return device;
    }

    // The A-User is no more: its workflow ends, and its On Stop asks the Controller to stop the Module.
    public void Stop() { if (Lessons is not null) Lessons.Changed -= Teach; stop.Cancel(); }

    // What the User Agent gives the Module goes to the device the workflow streams it from: the command and its words to Command, a sound heard to Hearing, a Response of the
    // M-Instance to Room. The interpreter writes them to the Module's Ports in the order each device produced them.
    private Task WriteAsync(string dataType, JsonNode data)
    {
        var device = dataType switch { "PGM-HCM-V1.0" or "OSD-BTO-V1.5" or "MMC-TDO-V2.5" or "string" => command, "MMM-PAC-V3.0" or "MMC-STT-V2.5" or "OSD-LOC-V1.5" or "OSD-OSA-V1.5" => room, "MMC-DKN-V2.5" => command, "OSD-BVO-V1.5" => seeing, _ => hearing };
        device.Produce(dataType, data.ToJsonString());
        return Task.CompletedTask;
    }

    // The human's command: the Human Command (PGM-HCM, instruct) and its words (a Basic Text Object).
    public Task CommandAsync(string text) => CommandAsync(text, false);

    private Queue<string> joined = new();                  // the orders of one sentence still to be taken
    private int following;

    // An order this A-User reads and does itself, not the Module.
    private bool Own(string order) =>
        Mpai.Mmm.Client.World.Paces(order) is not null || Mpai.Mmm.Client.World.DoorChange(order) is { Open: false }
        || Mpai.Mmm.Client.World.Turning(order) is { } toward && Toward(toward).Heading is not null
        || Mpai.Mmm.Client.World.ToThing(order) is { Near: true } to && Object(to.What) is not null;

    // Joined orders, when one of them is this A-User's own: each is taken when the one before is done. The others stay together, as said.
    private string First(string text)
    {
        var parts = Mpai.Mmm.Client.World.Parts(text);
        if (parts.Count < 2 || !parts.Any(Own)) return text;
        var orders_ = new List<(string Text, bool Own)>();
        foreach (var p in parts)
            if (!Own(p) && orders_.Count > 0 && !orders_[^1].Own) orders_[^1] = (orders_[^1].Text + " and " + p, false);
            else orders_.Add((p, Own(p)));
        joined = new Queue<string>(orders_.Skip(1).Select(o => o.Text));
        return orders_[0].Text;
    }

    private void Follow()
    {
        if (joined.Count == 0 || Interlocked.Exchange(ref following, 1) == 1) return;
        _ = Task.Run(async () =>
        {
            try
            {
                while (!stop.IsCancellationRequested && joined.Count > 0)
                {
                    await Task.Delay(500);
                    if (turning is not null || pacing is not null || closing is not null || nearing is not null || !Idle) continue;
                    if (joined.TryDequeue(out var next)) await CommandAsync(next, true);
                }
            }
            catch (Exception e) { joined.Clear(); Say("A-User", $"I could not take that order: {e.Message}"); }
            finally { Volatile.Write(ref following, 0); }
        });
    }

    private async Task CommandAsync(string text, bool part)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        text = text.Trim();
        if (!part) Say("You", text);
        // an order is addressed by name ("Pete, leave the apartment ..."): the name of this A-User is not part of the order
        if (System.Text.RegularExpressions.Regex.Match(text, "^" + System.Text.RegularExpressions.Regex.Escape(User.Split('-')[0]) + @"\s*[,:]\s+(?<order>.+)$", System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.Singleline) is { Success: true } addressed)
            text = addressed.Groups["order"].Value;
        if (OrderGoal.Answer(text) == false || System.Text.RegularExpressions.Regex.IsMatch(text, @"^(?:please )?(?:stop|cancel)\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase)) joined.Clear();
        else if (!part && OrderGoal.Answer(text) is null && !ForLater(text)) { joined.Clear(); text = First(text); }
        try { await TakeAsync(text); }
        finally { Follow(); }
    }

    private async Task Doing(Func<Task> act)
    {
        Interlocked.Increment(ref performing);
        try { await act(); }
        finally { Interlocked.Decrement(ref performing); Active(); }
    }

    private async Task TakeAsync(string text)
    {
        // TO TURN (2026-12-26): read back as every order to an A-User is, and done on yes
        if (turning is { } asked && OrderGoal.Answer(text) is { } yes)
        {
            turning = null;
            if (yes) await Doing(() => TurnAsync(asked)); else Say("A-User", "All right: I will not.");
            return;
        }
        turning = null;
        // STEPS (2026-12-26): read back, and made on yes
        if (pacing is { } steps && OrderGoal.Answer(text) is { } go)
        {
            pacing = null;
            if (go) await Doing(() => PaceAsync(steps.Count, steps.Way)); else Say("A-User", "All right: I will not.");
            return;
        }
        pacing = null;
        if (Mpai.Mmm.Client.World.Paces(text) is { } paced) { pacing = paced; Say("A-User", $"I will make {Paced(paced.Count, paced.Way)}. Shall I?"); return; }
        // A DOOR TO CLOSE (2026-12-26): read back, and closed on yes. "Open the door" is the Module's (it can be taught); closing had no step of its own.
        if (closing is { } shutting && OrderGoal.Answer(text) is { } shut)
        {
            closing = null;
            if (shut) await Doing(() => CloseAsync(shutting)); else Say("A-User", "All right: I will not.");
            return;
        }
        closing = null;
        if (Mpai.Mmm.Client.World.DoorChange(text) is { Open: false } change)
        {
            var door = DoorSaid(change.Door);
            if (door is null) Say("A-User", $"I see no {change.Door}.");
            else if (!IsOpen((string)door["id"]!)) Say("A-User", $"The {change.Door} is already closed.");
            else { closing = door; Say("A-User", $"I will close the {change.Door}. Shall I?"); }
            return;
        }
        // ALREADY AT THE DOOR (2026-12-26, the user: "anna WAS already close to the door. why did she not say so?"): within reach of it, going to it would change nothing
        if (nearing is { } asked_ && OrderGoal.Answer(text) is { } come)
        {
            nearing = null;
            if (come) await Doing(() => NearAsync(asked_)); else Say("A-User", "All right: I will not.");
            return;
        }
        nearing = null;
        // Within reach of it already, that is said. A door, and "go to" somebody, are the Module's when farther; the rest is read back and done here.
        if (Mpai.Mmm.Client.World.ToThing(text) is { } to && Object(to.What) is { } it)
        {
            var named = to.What == "me" ? "you" : it.Person ? char.ToUpper(to.What[0]) + to.What[1..] : "the " + to.What;
            if (it.Within) { Say("A-User", $"I am already {(it.Door ? "at" : "close to")} {named}."); return; }
            if (!it.Door && (to.Near || !it.Person)) { nearing = (it, named, to.OnFoot); Say("A-User", $"I will {(to.OnFoot ? "walk" : "go")} close to {named}. Shall I?"); return; }
        }
        if (Mpai.Mmm.Client.World.Turning(text) is { } toward)
        {
            // what would change nothing is not asked: it is so (2026-12-26, the user: "it should have said that it was already turned to the door")
            var (heading, facing, _, _) = Toward(toward);
            if (heading is null) Say("A-User", $"I see nothing called {toward} to turn to.");
            else if (toward is not ("left" or "right" or "around" or "round") && Math.Abs(((heading.Value - facing) % 360 + 540) % 360 - 180) < 20) Say("A-User", $"I am already facing the {toward}.");
            else { turning = toward; Say("A-User", $"I will {Turned(toward)}. Shall I?"); }
            return;
        }
        // WHICH EVENT (2026-12-25): a question about the events of a building is asked of Domain Access by the A-User itself, and it says the answer
        if (Mpai.Mmm.Client.Spatial.EventsQuestion(text) is { } building)
        {
            Say("A-User", await Mpai.Mmm.Client.SpatialServices.AskAsync(inside, m, User, "events " + building) ?? "Nobody answers about the events now.");
            return;
        }
        // A CORRECTION IS NOT AN ORDER (N-82, Teaching.cs): it is translated, said back and kept only if accepted.
        try { if (await TaughtAsync(text)) return; }
        catch (Exception e) { pending = null; Say("A-User", $"I could not take that as a correction ({e.Message}). Nothing is kept."); return; }
        // ONE ORDER AT A TIME (2026-12-08: an order given while the last was being worked out replaced it, and the actions of both came out mixed). While the A-User is at work the
        // next order waits; "stop" drops what is in hand and what waits.
        if (System.Text.RegularExpressions.Regex.IsMatch(text, @"^(?:please )?(?:stop|stop it|cancel|cancel that)[.!]*$", System.Text.RegularExpressions.RegexOptions.IgnoreCase)) { await StopOrderAsync(); return; }
        // the yes or no to what the A-User said it would do does not wait behind the order it answers
        if (OrderGoal.Answer(text) is not null) { await GiveAsync(text); return; }      // (2026-12-17: not held back while the waiting orders are given: the yes to an order given from the queue waited behind that very order, for five minutes)
        lock (orders)
        {
            if (pumping || !Idle) { if (AIF.Controller.TurnTrace.Enabled) Console.WriteLine($"A-User {User} [busy] pumping={pumping} thinking={thinking} performing={performing} accepted={acceptedOf}/{commands} quiet={Environment.TickCount64 - Interlocked.Read(ref active)} ms"); orders.Enqueue(text); Say("A-User", "I am still on your last order; this one comes next."); Pump(); return; }
            pumping = true;
        }
        try { await ObeyAsync(text); }
        finally { lock (orders) { pumping = false; if (orders.Count > 0) Pump(); } }
    }

    private async Task ObeyAsync(string text)
    {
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

    // At work: the language model is asked, a Process Action is performed, the command is not yet answered, or the Module has just said or done something.
    private readonly Queue<string> orders = new();
    private bool pumping;
    private int thinking, performing;
    private long active;                                      // Environment.TickCount64 of the last thing done
    private const int Quiet_ms = 6000, GiveUp_ms = 300_000;
    private void Active() => Interlocked.Exchange(ref active, Environment.TickCount64);
    private bool Idle => Volatile.Read(ref thinking) == 0 && Volatile.Read(ref performing) == 0 && acceptedOf == commands && Environment.TickCount64 - Interlocked.Read(ref active) >= Quiet_ms
                         || commands > 0 && Environment.TickCount64 - Interlocked.Read(ref active) >= GiveUp_ms;       // an order that was never answered does not hold the others for ever

    // Gives the waiting orders, each when the A-User is free. Called with the lock on orders held.
    private void Pump()
    {
        if (pumping) return;
        pumping = true;
        _ = Task.Run(async () =>
        {
            while (!stop.IsCancellationRequested)
            {
                if (!Idle) { await Task.Delay(500); continue; }
                string next;
                lock (orders) { if (orders.Count == 0) { pumping = false; return; } next = orders.Dequeue(); }
                try { await ObeyAsync(next); }
                catch (Exception e) { Say("A-User", $"I could not take that order: {e.Message}"); }
            }
        });
    }

    private Task StopOrderAsync()
    {
        lock (orders) orders.Clear();
        StopWorkflows();
        if (OrderFile is not null && File.Exists(OrderFile)) { File.Delete(OrderFile); File.Delete(OrderFile + Accepted); }
        // NOTHING OF THE OLD ORDER SURVIVES (2026-12-08: told to stop, the Module still opened a door and rang, and then did nothing with the next order): a fresh Module.
        acceptedOf = commands; Interlocked.Exchange(ref active, 0);
        lastCommand = ""; m.WithdrawRequested(User);
        Say("A-User", "I have stopped.");
        StartModule();
        return Task.CompletedTask;
    }

    // The language model of the Module, counted while it is being asked.
    private sealed class Counted(ILanguageModel model, AUserAgent agent, int mine) : ILanguageModel
    {
        public async Task<string> AnswerAsync(string system, string user, JsonObject schema)
        {
            if (mine != agent.generation) throw new OperationCanceledException("The order was stopped.");
            Interlocked.Increment(ref agent.thinking);
            try { return await model.AnswerAsync(system, user, schema); }
            finally { if (mine == agent.generation) { agent.Active(); Interlocked.Decrement(ref agent.thinking); } }
        }
    }

    // WHAT THE HUMAN TEACHES (N-82): null, no teaching here (the door demo). A correction waits for the human's yes; another wording replaces it; an order sets it aside.
    public Lessons? Lessons { get; set; }
    private (string Said, string After, string Did, List<Statement> Statements)? pending;
    private Vocabulary? vocabulary;
    private string Human => m.HumanOf(User) ?? User;

    private async Task<bool> TaughtAsync(string text)
    {
        if (Lessons is not { } lessons) return false;
        var said = Vocabulary.Unaddressed(text);
        if (System.Text.RegularExpressions.Regex.IsMatch(said, @"^what (did|have) I (teach|taught) you", System.Text.RegularExpressions.RegexOptions.IgnoreCase))
        {
            vocabulary ??= Vocabulary.Load(repo);
            var mine = lessons.Of(Human);
            Say("A-User", mine.Count == 0 ? "You have taught me nothing." : "You taught me: " + string.Join(" ", mine.Select(l => $"Lesson {l.N}: {vocabulary.Say(l.Statements)}.")));
            return true;
        }
        if (System.Text.RegularExpressions.Regex.Match(said, @"^(forget|withdraw) (lesson (?<n>\d+)|the last lesson)[.! ]*$", System.Text.RegularExpressions.RegexOptions.IgnoreCase) is { Success: true } forget)
        {
            var n = forget.Groups["n"].Success && int.TryParse(forget.Groups["n"].Value, out var number) ? number : lessons.Of(Human).LastOrDefault()?.N ?? 0;
            Say("A-User", lessons.Withdraw(Human, n) ? $"Lesson {n} is withdrawn." : "I have no such lesson from you.");
            return true;
        }
        if (pending is { } waiting)
        {
            if (Vocabulary.Accepts(text))
            {
                pending = null;
                var kept = lessons.Keep(Human, User, waiting.Said, waiting.After, waiting.Did, waiting.Statements);
                Say("A-User", $"Kept as lesson {kept.N}.");
                return true;
            }
            if (Vocabulary.Refuses(text)) { pending = null; Say("A-User", "I have not kept it."); return true; }
        }
        // A NO BY ITSELF ONLY REJECTS (2026-12-26, the user: "a no in response to shall i should always say that the response is reject. different meaning can be attached if there are additional words")
        else if (OrderGoal.Answer(text) == false || !Vocabulary.MayBeCorrection(text)) return false;

        vocabulary ??= Vocabulary.Load(repo);
        var did = string.Join(" | ", Since(0).Where(e => e.Who == "A-User").TakeLast(3).Select(e => e.Text));
        var (correction, statements) = await vocabulary.TranslateAsync(model, said, lastCommand, did);
        if (!correction)
        {
            if (pending is not null) { pending = null; Say("A-User", "I have not kept what you were correcting."); }
            return false;
        }
        if (statements.Count == 0)
        {
            Say("A-User", "I take that as a correction, but I cannot put it in the terms I know. Please say it in other words. Nothing is kept.");
            Console.WriteLine($"A-User {User}: does not fit the ontology: {said}");
            return true;
        }
        pending = (said, lastCommand, did, statements);
        Say("A-User", $"I understand: {vocabulary.Say(statements)}. Shall I keep this? Say yes, or say it in other words.");
        return true;
    }

    // What its human has taught it, given again when something is accepted or withdrawn: Domain Access has it from then on.
    private void Teach(string human)
    {
        if (human == Human) _ = WriteAsync("MMC-DKN-V2.5", KnowledgeOf());   // given to the Module at its Port
    }

    // The order, given to the Module.
    // (THE WORD RULE "THE FRONT DOOR IS OUTSIDE" of 2026-12-07, MeansDoorstep, is removed - N-83, 2026-12-09: without it the A-User went to the doorstep for every order it was made for,
    // from the living room and from the Square, and rang from there; the place outside the front door is now in the geometry and the Domain Knowledge it is given.)
    private string lastCommand = "";
    private string lastGoing = "";      // the last order that says to go: its words say the means (a "yes" that follows does not)

    private async Task GiveAsync(string text)
    {
        lastCommand = text;
        if (World.IsGoing(text)) lastGoing = text;
        Active();
        var hc = new JsonObject
        {
            ["Header"] = "PGM-HCM-V1.0", ["Mode"] = "RQ", ["MInstance"] = m.ID, ["UEnvironment"] = "ULocHuman", ["SessionID"] = $"{User}-session",
            ["HumanCommandID"] = $"hc-{++commands}", ["HumanCommandTime"] = PgmAim.Time(), ["CommandType"] = "instruct", ["CommandIntent"] = text
        };
        // WHERE IT IS (2026-12-08): the position of its Persona, given before the command, and the geometry as it is now (doors open or closed) to Domain Access.
        if (DomainState() is { } domainState) await WriteAsync("MMC-STT-V2.5", domainState);   // the State of the domain, as it is now, at the Port of Domain Access
        await GiveMeetingAsync();      // in a meeting room: its State and Knowledge (AUserMeeting.cs)
        if (m.InfoOf(User) is { } info && info["X"] is not null && Placed(m, User) is { } placed)
        {
            await WriteAsync("OSD-LOC-V1.5", GeometryOf());
            await TellAttitudeAsync(info);      // before the command, should the Persona have just moved
            var at = string.Create(System.Globalization.CultureInfo.InvariantCulture, $"At: {(double)placed["X"]!} {(double)placed["Y"]!}");
            await WriteAsync("OSD-BVO-V1.5", new JsonObject { ["Header"] = "OSD-BVO-V1.5", ["BasicVisualObjectID"] = $"at-{User}-{++made}", ["DescrMetadata"] = at });
            await Task.Delay(300);
        }
        // A yes or a no to a question the A-User asked is the answer to it and no sentence of the conversation: it is not said to the others (2026-12-17: it was answered "Yes, I am here.").
        var answers = asking && OrderGoal.Answer(text) is not null;
        if (answers) asking = false;
        if (answers && OrderGoal.Answer(text) == true && OrderFile is not null && File.Exists(OrderFile)) File.WriteAllText(OrderFile + Accepted, "");      // the human accepted what is kept: after a restart it is not asked again
        if (!answers) { await WriteAsync("PGM-HCM-V1.0", hc); await WriteAsync("OSD-BTO-V1.5", PgmAim.Text(text)); }
        // THE SENTENCE FOR THE AUTONOMOUS USER (2026-12-21): every sentence goes to Text Descriptors Object 1 with the name of whom it comes from (Translation). The User Agent does not tell a yes
        // or a no from other words: Translation, which knows that a read-back is waiting, gives a yes or a no to Read-back & Acceptance as the Answer.
        var tdo = new JsonObject
        {
            ["Header"] = "MMC-TDO-V2.5", ["TextDescriptorsObjectID"] = $"t-{User}-{commands}", ["MInstanceID"] = m.ID, ["UEnvironmentID"] = "ULocHuman",
            ["TextDescriptorsData"] = new JsonArray(new JsonObject { ["Data"] = text })
        };
        if (OrderGoal.Answer(text) is not null) acceptedOf = commands;      // a yes or a no to what was said back: nothing else is waited for; the steps of an accepted order keep the A-User at work (performing)
        command.Produce("string", JsonValue.Create(HUserId())!.ToJsonString()); command.Produce("MMC-TDO-V2.5", tdo.ToJsonString());
    }

    // THE PERSONA'S MOVEMENTS ARE TRACKED (2026-12-22, the user: "it moves but its movements are tracked; hence the Persona's spatatt is always known"): its Spatial Attitude is given to the
    // Module each time its position or orientation changes, not only with a command.
    private readonly object attitudeLock = new();
    private string? told;
    public JsonObject? AttitudeTold { get; private set; }      // the last one given to the Module
    private Task TellAttitudeAsync(JsonObject? info = null)
    {
        lock (attitudeLock)
        {
            if ((info ?? m.InfoOf(User)) is not { } now || AttitudeOf(now) is not { } attitude) return Task.CompletedTask;
            var held = attitude["Position"]!["CartPosition"]!.ToJsonString() + attitude["Orientation"]!["Orientation"]!.ToJsonString();
            if (held == told) return Task.CompletedTask;
            told = held; AttitudeTold = attitude;
            return WriteAsync("OSD-OSA-V1.5", attitude.DeepClone());
        }
    }

    // THE SPATIAL ATTITUDE OF ITS OWN PERSONA, acquired from the M-Instance by the User Agent (2026-12-21): the Persona is the manifestation of this User; the A-User Module takes its Point of View
    // and the Spatial Output of its speech from it. Position and Orientation are the Persona's, as the M-Instance holds them; the Object is the Persona.
    private JsonObject? AttitudeOf(JsonObject info)
    {
        if (info["Persona"] is null || info["X"] is null) return null;
        var held = info["SpatialAttitude"] as JsonObject;
        var cart = held?["Position"]?["CartPosition"]?.DeepClone() ?? new JsonArray((double)info["X"]!, (double)info["Y"]!, 0.0);
        var turn = held?["Orientation"]?["Orientation"]?.DeepClone() ?? new JsonArray((double?)info["Yaw"] ?? 0.0, 0.0, 0.0);
        var id = $"{User}-{++made}";
        return new JsonObject
        {
            ["Header"] = "OSD-OSA-V1.5", ["MInstanceID"] = m.ID, ["ObjectSpatialAttitudeID"] = $"osa-{id}", ["ObjectID"] = (string)info["Persona"]!,
            ["Position"] = new JsonObject { ["Header"] = "OSD-OPS-V1.5", ["PositionID"] = $"pos-{id}", ["CartPosition"] = cart },
            ["Orientation"] = new JsonObject { ["Header"] = "OSD-OOR-V1.5", ["OrientationID"] = $"ori-{id}", ["Orientation"] = turn }
        };
    }

    // THE GEOMETRY OF THE WORLD as a Location Object (Space): each building, its rooms, their doors and, outside each front door of a home, the place to stand in front of it.
    // In world.json a room is placed from its building and its footprint from the room; a door is placed in the world.
    private JsonObject GeometryOf() => Space.OfWorld(World.Load(repo), m.ID, (from, to) => m.ClosedBetween(from, to), step => m.Get(step) is not null);

    // The Building Service's grant of a seat (user, persona, seat): the host gives it.
    public Func<string, string, string, Task<bool>>? GrantSeat { get; set; }

    // A WAITING ORDER SURVIVES A RESTART OF THE WORLD (2026-12-07: "MMM is an intermittently persistent world"). An order for later ("when the bell rings, ...") is kept in a file
    // with the world; the A-User that starts again is given it again; once it has acted on what it waited for, the file goes - unless the order is for every time.
    public string? OrderFile { get; set; }
    internal const string Accepted = ".accepted";
    private volatile bool heardSinceOrder;
    private static bool ForLater(string text) => System.Text.RegularExpressions.Regex.IsMatch(text, @"\b(when|whenever|if|once|as soon|every time)\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

    private void Keep(string text)
    {
        if (OrderFile is null) return;
        Directory.CreateDirectory(Path.GetDirectoryName(OrderFile)!);
        File.WriteAllText(OrderFile, text);
        File.Delete(OrderFile + Accepted);
        heardSinceOrder = false;
    }

    private void Acted()
    {
        if (!heardSinceOrder || OrderFile is null || !File.Exists(OrderFile)) return;
        var order = File.ReadAllText(OrderFile);
        if (!System.Text.RegularExpressions.Regex.IsMatch(order, @"\b(whenever|every time)\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase)) { File.Delete(OrderFile); File.Delete(OrderFile + Accepted); }
        heardSinceOrder = false;
    }

    private async Task RememberAsync()
    {
        if (OrderFile is null || !File.Exists(OrderFile)) return;
        var order = (await File.ReadAllTextAsync(OrderFile)).Trim();
        if (order.Length == 0) return;
        // ONLY AN ORDER FOR ANOTHER TIME IS TAKEN UP AGAIN (2026-12-10, the user: "Leo has nothing to do"): "when ...", "whenever ...", "every time ...". What was to be done at once
        // - "ring the bell, and if you are asked, tell your identity" - is not done again at a later entry; it is forgotten.
        if (!System.Text.RegularExpressions.Regex.IsMatch(order, @"\b(when|whenever|every time|as soon as)\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase)) { File.Delete(OrderFile); File.Delete(OrderFile + Accepted); return; }
        reaccepting = File.Exists(OrderFile + Accepted);
        Did($"I still remember what you told me: {order}");
        await ObeyAsync(order);      // what the human says meanwhile waits for it, as for any order
    }

    // The A-User takes a seat of the room named, else of the room it is in: it asks the Building Service for the Right, and moves its Persona there itself (MM-Move, sitting).
    private async Task<bool> SitAsync(string said, string? seatId = null)
    {
        var world = World.Load(repo);
        var all = world["buildings"]!.AsArray().OfType<JsonObject>().SelectMany(b => b["rooms"]!.AsArray().OfType<JsonObject>().Select(r => (Building: b, Room: r))).ToList();
        var from = Where();
        if (from is null) { Say("A-User", "I am nowhere yet: I cannot sit."); return false; }
        bool Named((JsonObject Building, JsonObject Room) x) => x.Room["seats"] is JsonArray && (said.Contains(((string?)x.Room["name"] ?? "").ToLowerInvariant()) || (string?)x.Room["kind"] is { } k && said.Contains(k));
        var home = HomeOf(from);
        var target = all.Where(Named).OrderByDescending(x => (string?)x.Building["id"] == home).FirstOrDefault();
        if (seatId is not null && all.FirstOrDefault(x => x.Room["seats"] is JsonArray ss && ss.Any(q => (string?)q?["id"] == seatId)) is { Room: not null } owning) target = owning;
        if (target.Room is null && said.Contains("sofa")) target = all.FirstOrDefault(x => (string?)x.Room["kind"] == "living");
        if (target.Room is null) target = all.FirstOrDefault(x => x.Room["seats"] is JsonArray s && ((string?)x.Room["id"] == from || s.Any(q => (string?)q?["id"] == from)));
        if (target.Room is null) { Say("A-User", "Where shall I sit? Say for example: sit down in the living room."); return false; }
        var name = ((string?)target.Room["name"] ?? "room").ToLowerInvariant();
        var taken = m.View().Split(", ").Select(v => v.TrimEnd('~')).Where(v => !v.StartsWith(Persona + "@", StringComparison.Ordinal)).Select(v => v[(v.IndexOf('@') + 1)..]).ToHashSet();
        // THE HUMAN'S OWN CHAIR (the one behind the desk) is taken only when the human asks for it.
        var mine = System.Text.RegularExpressions.Regex.IsMatch(said, @"\b(on|in|at) my (own )?(chair|seat)\b");
        var seats = target.Room["seats"]!.AsArray().OfType<JsonObject>().Where(q => seatId is not null || ((bool?)q["own"] == true) == mine).ToList();
        var seat = (seatId is not null ? seats.FirstOrDefault(q => (string?)q["id"] == seatId) : null) ?? seats.FirstOrDefault(q => (string?)q["id"] == from) ?? seats.FirstOrDefault(q => !taken.Contains((string)q["id"]!));
        if (seat is null) { Say("A-User", $"There is no free seat in the {name}."); return false; }
        var id = (string)seat["id"]!;
        var yaw = (double)seat["yaw"]!;
        // "in front of me": of the free seats, the one the human is looking at most directly; and, as with "facing me", turned to the human
        var inFront = System.Text.RegularExpressions.Regex.IsMatch(said, @"\b(in fron?t? of|opposite( to)?) me\b");
        if (inFront || said.Contains("looking at me") || said.Contains("facing me"))
        {
            var human = m.HumanOf(User) is { } h && h.EndsWith("-human", StringComparison.Ordinal) ? h[..^6] : null;
            if (human is not null && Placed(m, human) is { } info && info["X"] is not null)
            {
                (double X, double Y) At(JsonObject q) => ((double)target.Building["x"]! + (double)target.Room["x"]! + (double)q["x"]!, (double)target.Building["y"]! + (double)target.Room["y"]! + (double)q["y"]!);
                if (inFront && info["Yaw"] is { } looking)
                {
                    var a = (double)looking * Math.PI / 180;
                    double Ahead(JsonObject q) { var (qx, qy) = At(q); var dx = qx - (double)info["X"]!; var dy = qy - (double)info["Y"]!; return (-Math.Sin(a) * dx + Math.Cos(a) * dy) / Math.Max(0.01, Math.Sqrt(dx * dx + dy * dy)); }
                    seat = seats.Where(q => (string)q["id"]! == id || !taken.Contains((string)q["id"]!)).OrderByDescending(Ahead).First();
                    id = (string)seat["id"]!;
                    yaw = (double)seat["yaw"]!;
                }
                var (x, y) = At(seat);
                yaw = (Math.Atan2(-((double)info["X"]! - x), (double)info["Y"]! - y) * 180 / Math.PI + 360) % 360;
            }
        }
        if (GrantSeat is null || !await GrantSeat(User, Persona, id)) { Say("A-User", $"I was not given a seat in the {name}."); return false; }
        var pa = $"PA-Sit-{Persona}-{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}";
        var sit = Uc2.PA("MMM-2MP-V3.0", "MMMove", pa, ("RQ1", "Nil", "ItemID", Persona), ("RQ3", "To", "PointOfView2", Uc2.PointOfView(Mpai.Mmm.Client.Meeting.LocationOfSeat(id))));
        var r = await me.PerformAsync("MM-Move", Uc2.C(Persona, from: from, to: id, with: [DoorUseCase.Attitude($"SA-{User}-Seat", 0, 0, yaw > 180 ? yaw - 360 : yaw), sit, Uc2.Rights($"Seat-Move-{Persona}", "May", "Acquired", pa)]));
        if (r.Http is >= 200 and < 300) Did($"I am sitting in the {name}."); else Say("A-User", $"I could not sit in the {name}: {r.Response.PaStatus.Detail ?? r.Response.PaStatus.Code}");
        return r.Http is >= 200 and < 300;
    }

    private bool IsSeatOfAMeetingRoom(string place) =>
        World.Load(repo)["buildings"]!.AsArray().OfType<JsonObject>().SelectMany(b => b["rooms"]!.AsArray().OfType<JsonObject>())
            .Any(r => (string?)r["kind"] == "meeting" && r["seats"] is JsonArray seats && seats.Any(q => (string?)q?["id"] == place));

    // Where the A-User's Persona is: the M-Location it stands in.
    // WHERE IT IS, IN METRES OF THE WORLD (2026-12-26, "where are you" asked of Pete in the Library: "I am outside the Apartment"): the M-Instance keeps the position of a Persona from the
    // middle of the M-Location it is in, and the geometry, the doors and the seats are in metres of the world.
    public static JsonObject? Placed(MInstance m, string user)
    {
        if (m.InfoOf(user) is not { } info) return null;
        var thing = m.Snapshot()["Things"]!.AsArray().OfType<JsonObject>().FirstOrDefault(x => (string?)x["ID"] == (string?)info["Persona"]);
        if (thing is not null && info["X"] is not null) { info["X"] = (double)thing["X"]!; info["Y"] = (double)thing["Y"]!; }
        return info;
    }
    private string? Where() => (string?)m.InfoOf(User)?["Location"];

    private JsonObject? closing;
    private bool IsOpen(string door) => (string?)m.Get(door)?.Properties.GetValueOrDefault("OpenState") != "Closed";

    // The door the words name: by its name; "front" or "entrance" the one from outside; else the nearest of the place one is in.
    private JsonObject? DoorSaid(string what)
    {
        var self = m.Snapshot()["Things"]!.AsArray().OfType<JsonObject>().FirstOrDefault(t => (string?)t["ID"] == Persona);
        if (Where() is not { } at || self is null) return null;
        double x = (double)self["X"]!, y = (double)self["Y"]!;
        var all = World.Load(repo)["buildings"]!.AsArray().OfType<JsonObject>().SelectMany(b => (b["rooms"] as JsonArray ?? []).OfType<JsonObject>()).Select(r => r["door"]).OfType<JsonObject>().ToList();
        var mine = RoomOf(at).Replace("-Doorstep", "");
        var here = all.Where(d => (string?)d["from"] == mine || (string?)d["to"] == mine).ToList();
        var named = all.Where(d => NameOfDoor((string)d["id"]!) == "the " + what).ToList();
        var front = System.Text.RegularExpressions.Regex.IsMatch(what, @"\b(front|entrance)\b");
        var pool = named.Count > 0 ? named : front ? (here.Any(d => (string?)d["from"] == "MVS") ? here : all).Where(d => (string?)d["from"] == "MVS").ToList()
                 : what == "door" ? (here.Any(d => (string?)d["from"] == "MVS") ? here.Where(d => (string?)d["from"] == "MVS").ToList() : here.Count > 0 ? here : all) : [];      // where there is a front door, "the door" is that one
        return pool.OrderBy(d => Math.Pow((double)d["x"]! - x, 2) + Math.Pow((double)d["y"]! - y, 2)).FirstOrDefault();
    }

    private sealed record Seen(double X, double Y, string Place, double Stand, bool Within, bool Door, bool Person);
    private (Seen It, string Named, bool OnFoot)? nearing;

    // Something of the world by the words for it: a door, a car, a person, or another Item it knows of; null when nothing answers to them.
    private Seen? Object(string what)
    {
        var things = m.Snapshot()["Things"]!.AsArray().OfType<JsonObject>().ToList();
        if (things.FirstOrDefault(t => (string?)t["ID"] == Persona) is not { } self) return null;
        double x = (double)self["X"]!, y = (double)self["Y"]!;
        double Far(JsonNode t, string px, string py) => Math.Sqrt(Math.Pow((double)t[px]! - x, 2) + Math.Pow((double)t[py]! - y, 2));
        if (System.Text.RegularExpressions.Regex.IsMatch(what, @"\bdoor\b"))
            return DoorSaid(what) is { } d ? new Seen((double)d["x"]!, (double)d["y"]!, "", 1.2, Far(d, "x", "y") <= 1.8, true, false) : null;
        if (what is "desk" or "chair" or "seat") return SeatSaid(what, x, y);
        var car = what is "car" or "cav" or "taxi" or "vehicle";
        var found = things.Where(t => (string?)t["ID"] != Persona && (string?)t["At"] is not null).Where(t => (string?)t["Kind"] switch
        {
            "Persona" => what == "me" ? (string?)t["Holder"] is { } h && User.EndsWith("-" + h, StringComparison.Ordinal) : string.Equals(((string?)t["Holder"])?.Split('-')[0], what, StringComparison.OrdinalIgnoreCase),
            "Location" or "Speech" or "Audio" or "Door" => false,       // what is heard has no place to go to; a door is above
            var kind => car ? System.Text.RegularExpressions.Regex.IsMatch((string)t["ID"]!, what == "taxi" ? @"^Taxi-\d+$" : @"^(Taxi-\d+|CAV-My.+-Vehicle)$")
                            : string.Equals((string?)t["ID"], what, StringComparison.OrdinalIgnoreCase) || string.Equals(System.Text.RegularExpressions.Regex.Replace(kind ?? "", "(?<=[a-z])(?=[A-Z])", " "), what, StringComparison.OrdinalIgnoreCase)
        }).OrderBy(t => Far(t, "X", "Y")).FirstOrDefault();
        if (found is null) return null;
        var person = (string?)found["Kind"] == "Persona";
        return new Seen((double)found["X"]!, (double)found["Y"]!, RoomOf((string)found["At"]!), car ? 2.6 : 1.2, Far(found, "X", "Y") <= (car ? 3.2 : 1.8), false, person);
    }

    // A seat (the nearest one of the place one is in), or the desk (the seat at it, one's person's own).
    private Seen? SeatSaid(string what, double x, double y)
    {
        var rooms = World.Load(repo)["buildings"]!.AsArray().OfType<JsonObject>().SelectMany(b => (b["rooms"] as JsonArray ?? []).OfType<JsonObject>().Select(r => (B: b, R: r))).ToList();
        var mine = Where() is { } at ? RoomOf(at) : "";
        var building = rooms.FirstOrDefault(r => (string?)r.R["id"] == mine).B;
        var seats = rooms.Where(r => what == "desk" ? building is null || r.B == building : (string?)r.R["id"] == mine)
            .SelectMany(r => (r.R["seats"] as JsonArray ?? []).OfType<JsonObject>().Where(s => what != "desk" || (bool?)s["own"] == true)
            .Select(s => (Room: (string)r.R["id"]!, X: (double)r.B["x"]! + (double)r.R["x"]! + (double)s["x"]!, Y: (double)r.B["y"]! + (double)r.R["y"]! + (double)s["y"]!))).ToList();
        if (seats.Count == 0) return null;
        var near = seats.OrderBy(s => Math.Pow(s.X - x, 2) + Math.Pow(s.Y - y, 2)).First();
        return new Seen(near.X, near.Y, near.Room, 0.9, Math.Sqrt(Math.Pow(near.X - x, 2) + Math.Pow(near.Y - y, 2)) <= 1.5, false, false);
    }

    // Up to it, from the side one is on: on foot, or there at once.
    private async Task NearAsync((Seen It, string Named, bool OnFoot) asked)
    {
        var (it, named, onFoot) = asked;
        var self = m.Snapshot()["Things"]!.AsArray().OfType<JsonObject>().FirstOrDefault(t => (string?)t["ID"] == Persona);
        if (self is null || Where() is null) { Say("A-User", "I do not know where I am."); return; }
        double dx = (double)self["X"]! - it.X, dy = (double)self["Y"]! - it.Y, far = Math.Max(0.01, Math.Sqrt(dx * dx + dy * dy));
        double px = it.X + dx / far * it.Stand, py = it.Y + dy / far * it.Stand;
        var centre = World.CentreOf(World.Load(repo), it.Place);
        var yaw = MInstance.Heading(it.X - px, it.Y - py);
        if (onFoot) await WalkAsync(it.Place, px - centre.X, py - centre.Y, yaw);
        else
        {
            await MayWalkAsync(it.Place);
            var r = await me.PerformAsync("MM-Move", Uc2.C(Persona, to: it.Place, with: [DoorUseCase.Attitude($"SA-near-{User}-{++made}", px - centre.X, py - centre.Y, yaw)]));
            if (r.Http is < 200 or >= 300) { Say("A-User", $"I could not go close to {named}: {r.Response.PaStatus.Detail ?? r.Response.PaStatus.Code}"); return; }
        }
        Say("A-User", $"I am close to {named}.");
    }

    private async Task CloseAsync(JsonObject door)
    {
        var id = (string)door["id"]!;
        await ApproachAsync(id);
        await MayChangeAsync(id);
        var r = await me.PerformAsync("Property Change", Uc2.C(id, with: [OpenState(id, "Closed")]));
        if (r.Http is >= 200 and < 300) Did($"{NameOfDoor(id)}: closed");
        else Say("A-User", $"I could not close {NameOfDoor(id)}: {r.Response.PaStatus.Detail ?? r.Response.PaStatus.Code}");
    }

    private (int Count, string Way)? pacing;
    private static string Paced(int count, string way) => $"{(count == 1 ? "one step" : count + " steps")} {(way is "back" or "forward" ? way : "to the " + way)}";

    // A few steps from where it stands, facing as it faces; in a room the walls stop it.
    private async Task PaceAsync(int count, string way)
    {
        var self = m.Snapshot()["Things"]!.AsArray().OfType<JsonObject>().FirstOrDefault(t => (string?)t["ID"] == Persona);
        if (Where() is not { } at || self is null) { Say("A-User", "I do not know where I am."); return; }
        double x = (double)self["X"]!, y = (double)self["Y"]!, yaw = (double?)self["Yaw"] ?? 0;
        var toward = (yaw + way switch { "back" => 180, "left" => 90, "right" => -90, _ => 0 }) * Math.PI / 180;
        double px = x - Math.Sin(toward) * count * 0.7, py = y + Math.Cos(toward) * count * 0.7;
        var world = World.Load(repo);
        var room = world["buildings"]!.AsArray().OfType<JsonObject>().SelectMany(b => (b["rooms"] as JsonArray ?? []).OfType<JsonObject>().Select(r => (B: b, R: r))).FirstOrDefault(r => (string?)r.R["id"] == RoomOf(at));
        if (room.R?["footprint"] is JsonArray f)
        {
            double cx = (double)room.B["x"]! + (double)room.R["x"]!, cy = (double)room.B["y"]! + (double)room.R["y"]!;
            px = Math.Clamp(px, cx + (double)f[0]! + 0.35, cx + (double)f[2]! - 0.35);
            py = Math.Clamp(py, cy + (double)f[1]! + 0.35, cy + (double)f[3]! - 0.35);
        }
        if (Math.Sqrt((px - x) * (px - x) + (py - y) * (py - y)) < 0.2) { Say("A-User", "Something is in the way."); return; }
        var centre = World.CentreOf(world, at);
        await MayWalkAsync(at);
        var r = await me.PerformAsync("MM-Move", Uc2.C(Persona, to: at, with: [DoorUseCase.Attitude($"SA-pace-{User}-{++made}", px - centre.X, py - centre.Y, yaw)]));
        if (r.Http is >= 200 and < 300) Say("A-User", $"I have made {Paced(count, way)}.");
        else Say("A-User", $"I could not move: {r.Response.PaStatus.Detail ?? r.Response.PaStatus.Code}");
    }

    private string? turning;
    private static string Turned(string what) => what is "left" or "right" or "around" or "round" ? $"turn {what}" : $"turn to the {what}";

    // The Persona turns where it stands: by a quarter or a half, or to a door, a person, or a place by its front door.
    // The way the Persona would face to do it (null: nothing of that name is seen), the way it faces now, and where it stands.
    private (double? Heading, double Facing, double X, double Y) Toward(string what)
    {
        var things = m.Snapshot()["Things"]!.AsArray().OfType<JsonObject>().ToList();
        if (Where() is not { } at || things.FirstOrDefault(t => (string?)t["ID"] == Persona) is not { } self) return (null, 0, 0, 0);
        double x = (double)self["X"]!, y = (double)self["Y"]!;
        var yaw = what switch { "left" => (double?)self["Yaw"] + 90, "right" => (double?)self["Yaw"] - 90, "around" or "round" => (double?)self["Yaw"] + 180, _ => null };
        var world = World.Load(repo);
        if (yaw is null)
        {
            (double X, double Y)? point = null;
            var rooms = world["buildings"]!.AsArray().OfType<JsonObject>().SelectMany(b => (b["rooms"] as JsonArray ?? []).OfType<JsonObject>().Select(r => (B: b, R: r))).ToList();
            if (System.Text.RegularExpressions.Regex.IsMatch(what, @"\bdoor\b"))
            {
                if (DoorSaid(what) is { } said) point = ((double)said["x"]!, (double)said["y"]!);
            }
            else if (Object(what) is { } seen) point = (seen.X, seen.Y);
            else if (things.FirstOrDefault(t => (string?)t["ID"] != Persona && (string?)t["Kind"] == "Persona" && string.Equals(((string?)t["Holder"])?.Split('-')[0], what, StringComparison.OrdinalIgnoreCase)) is { } someone)
                point = ((double)someone["X"]!, (double)someone["Y"]!);
            else if (rooms.FirstOrDefault(r => string.Equals((string?)r.R["name"], what, StringComparison.OrdinalIgnoreCase) || string.Equals((string?)r.B["name"], what, StringComparison.OrdinalIgnoreCase)) is { R: not null } found && found.R["door"] is JsonObject door)
                point = ((double)door["x"]!, (double)door["y"]!);
            if (point is var (px, py)) yaw = MInstance.Heading(px - x, py - y);
        }
        return (yaw, (double?)self["Yaw"] ?? 0, x, y);
    }

    private async Task TurnAsync(string what)
    {
        var (yaw, _, x, y) = Toward(what);
        if (Where() is not { } at || yaw is not { } heading) { Say("A-User", $"I see nothing called {what} to turn to."); return; }
        var world = World.Load(repo);
        heading = ((heading % 360) + 540) % 360 - 180;
        var centre = World.CentreOf(world, at);
        await MayWalkAsync(at);
        var r = await me.PerformAsync("MM-Move", Uc2.C(Persona, to: at, with: [DoorUseCase.Attitude($"SA-turn-{User}-{++made}", x - centre.X, y - centre.Y, heading)]));
        if (r.Http is >= 200 and < 300) Say("A-User", what is "left" or "right" or "around" or "round" ? $"I have turned {what}." : $"I am facing the {what}.");
        else Say("A-User", $"I could not turn: {r.Response.PaStatus.Detail ?? r.Response.PaStatus.Code}");
    }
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
    private string? listeningAt;
    private bool meeting;       // somebody else has been heard: what the A-User says is said aloud, for them to hear

    // WHAT THE A-USER SAYS ALOUD, in the M-Instance: an MM-Add of an Audio Object that says who said what - in a home or on its doorstep, where the doorbell sounds.
    private async Task AloudAsync(string words, JsonObject avatar)
    {
        if (!meeting || Where() is not { } where || words.StartsWith("All right: when ", StringComparison.Ordinal)) return;
        var place = RoomOf(where);      // a voice is heard where the speaker is
        var spoken = DoorUseCase.AudioObject($"Speech-{User}-{DateTime.UtcNow:yyyyMMddHHmmss}-{++made}", DoorUseCase.PcmOf(avatar) is { Length: > 0 } pcm ? pcm : new byte[3200], OthersSpeech.SaidBy + User.Split('-')[0] + ": " + words);
        var id = (string)spoken["AudioObjectID"]!;
        await MayAddAsync(place);
        var r = await me.PerformAsync("MM-Add", Uc2.C(id, at: place, with: [spoken, DoorUseCase.Attitude($"SA-{id}", 0, 0, 0)]));
        if (r.Http is < 200 or >= 300) Console.WriteLine($"A-User {User}: not heard by others: {r.Response.PaStatus.Detail ?? r.Response.PaStatus.Code}");
    }
    // The room one is in: of a seat, the room it is in.
    private string RoomOf(string at) => System.Text.RegularExpressions.Regex.IsMatch(at, @"-S\d+$") ? m.Get(at)?.Location ?? at : at;

    // A VOICE IS HEARD IN THE ROOM WHERE IT SPEAKS (2026-12-08: "if you are in a room you hear what is said there, if you outside that room you dont hear it"); and across an
    // open front door, between the room behind it and its doorstep. A bell is heard all over the home.
    private bool Audible(string? spokenAt)
    {
        if (Where() is not { } at || spokenAt is null) return false;
        var mine = RoomOf(at); var theirs = RoomOf(spokenAt);
        if (mine == theirs) return true;
        var room = mine + "-Doorstep" == theirs ? mine : theirs + "-Doorstep" == mine ? theirs : null;
        return room is not null && FrontDoorOf(room) is { } door && m.ClosedBetween(room + "-Doorstep", room).All(d => d != (string?)door["id"]);
    }

    private JsonObject? FrontDoorOf(string room) =>
        World.Load(repo)["buildings"]!.AsArray().OfType<JsonObject>().SelectMany(b => b["rooms"]!.AsArray().OfType<JsonObject>())
             .FirstOrDefault(r => (string?)r["id"] == room)?["door"] as JsonObject;

    // UP TO THE DOOR (2026-12-08): before a door is opened, closed or answered, the Persona walks to within reach of it, on its own side of it.
    private async Task ApproachAsync(string doorId)
    {
        var world = World.Load(repo);
        var rooms = world["buildings"]!.AsArray().OfType<JsonObject>().SelectMany(b => b["rooms"]!.AsArray().OfType<JsonObject>().Select(r => (B: b, R: r))).ToList();
        var found = rooms.FirstOrDefault(x => (string?)x.R["door"]?["id"] == doorId);
        if (found.R is null || Where() is not { } at || Placed(m, User) is not { } info || info["X"] is null) return;
        var door = (JsonObject)found.R["door"]!;
        double dx = (double)door["x"]!, dy = (double)door["y"]!;
        if (Math.Sqrt(Math.Pow((double)info["X"]! - dx, 2) + Math.Pow((double)info["Y"]! - dy, 2)) <= 1.8) return;
        var from = (string)door["from"]!; var to = (string)door["to"]!; var mine = RoomOf(at);
        // the side it is on: outside a front door, the doorstep; else the room of the two it is in, else the one behind the door
        var side = from == "MVS" ? (mine.EndsWith("-Doorstep", StringComparison.Ordinal) || mine == "MVS" ? to + "-Doorstep" : to) : mine == from ? from : to;
        if (side.EndsWith("-Doorstep", StringComparison.Ordinal)) { if (mine != side) await WalkAsync(side, 0, 0, 0); return; }
        var r = rooms.FirstOrDefault(x => (string?)x.R["id"] == side);
        if (r.R is null) return;
        double cx = (double)r.B["x"]! + (double)r.R["x"]!, cy = (double)r.B["y"]! + (double)r.R["y"]!;
        var length = Math.Max(0.01, Math.Sqrt(Math.Pow(cx - dx, 2) + Math.Pow(cy - dy, 2)));
        double px = dx + (cx - dx) / length * 1.2, py = dy + (cy - dy) / length * 1.2;
        await WalkAsync(side, px - cx, py - cy, Math.Atan2(-(dx - px), dy - py) * 180 / Math.PI);
    }

    private async Task WalkAsync(string place, double x, double y, double yaw)
    {
        foreach (var shut in m.ClosedBetween(Where(), place))
        {
            await ApproachAsync(shut);
            await MayChangeAsync(shut);
            await me.PerformAsync("Property Change", Uc2.C(shut, with: [OpenState(shut, "Open")]));
        }
        await MayWalkAsync(place);
        var stream = new JsonObject { ["Header"] = "PAF-PAV-V1.6", ["MInstanceID"] = m.ID, ["PortableAvatarID"] = $"pav-walk-{User}-{++made}" };
        var r = await me.PerformAsync("MM-Animate", Uc2.C(Persona, at: place, with: [stream, DoorUseCase.Attitude($"SA-walk-{User}-{made}", x, y, yaw)]));
        if (r.Http is >= 200 and < 300) { if (Since(0).LastOrDefault()?.Text != "going to the door") Did("going to the door"); await AnimatedAsync(Persona); }
        else Say("A-User", $"I could not go to the door: {r.Response.PaStatus.Detail ?? r.Response.PaStatus.Code}");
    }

    // ON FOOT the Persona goes door by door and is in each place as it crosses it, so that who is there sees it pass (2026-12-26: it was put in the place it was going to from the first
    // step, and nobody saw it on the way); with no means said it is there at once. A closed door on the way is opened, as the A-User may.
    private async Task<bool> GoAsync(string from, string to, bool onFoot, JsonObject avatar)
    {
        var world = World.Load(repo);
        var way = World.Way(world, from, to);
        var shut = m.ClosedBetween(from, to).ToHashSet();
        var name = NameOfPlace(to);
        var steps = way.Select(p => (p.Door, p.Location, P: ((double X, double Y)?)(p.X, p.Y))).Append(("", to, null)).ToList();
        if (!onFoot) steps = steps.Where((s, k) => k == steps.Count - 1 || shut.Contains(s.Door) && k % 2 == 0).ToList();      // only as far as each closed door, then there
        else Did($"walking to {name}");
        // on arriving at each place it stands facing the way it came (2026-12-26: every step ended facing north)
        var before = Placed(m, User) is { } start && start["X"] is not null ? ((double)start["X"]!, (double)start["Y"]!) : ((double X, double Y)?)null;
        var heading = 0.0;
        foreach (var (door, location, point) in steps)
        {
            await MayWalkAsync(location);
            var centre = World.CentreOf(world, location);
            var attitude = DoorUseCase.Attitude($"SA-go-{User}-{++made}", point is { } p ? p.X - centre.X : 0, point is { } q ? q.Y - centre.Y : 0, 0);
            var (tx, ty) = point ?? (centre.X, centre.Y);
            if (onFoot && before is var (bx, by) && Math.Abs(tx - bx) + Math.Abs(ty - by) > 0.05) heading = MInstance.Heading(tx - bx, ty - by);
            if (onFoot) attitude["Orientation"]!["Orientation"] = new JsonArray(heading, 0.0, 0.0);
            before = (tx, ty);
            MmmClient.Result r;
            if (onFoot)
            {
                var walk = (JsonObject)avatar.DeepClone();
                walk["PortableAvatarID"] = $"pav-go-{User}-{++made}";
                r = await me.PerformAsync("MM-Animate", Uc2.C(Persona, at: location, with: [walk, attitude]));
            }
            else r = await me.PerformAsync("MM-Move", Uc2.C(Persona, to: location, with: [attitude]));
            if (r.Http is < 200 or >= 300) { Say("A-User", $"I could not go to {name}: {r.Response.PaStatus.Detail ?? r.Response.PaStatus.Code}"); return false; }
            if (onFoot) await AnimatedAsync(Persona);
            if (door.Length > 0 && shut.Remove(door))
            {
                await MayChangeAsync(door);
                var opened = await me.PerformAsync("Property Change", Uc2.C(door, with: [OpenState(door, "Open")]));
                if (opened.Http is >= 200 and < 300) Did($"opening {NameOfDoor(door)}"); else { Say("A-User", $"{NameOfDoor(door)} is closed and I may not open it"); return false; }
            }
        }
        if (!onFoot) Did($"I am in {name}");
        return true;
    }

    private async Task ListenAsync()
    {
        while (!stop.IsCancellationRequested)
        {
            try
            {
                // the request is done (nothing in hand, nothing waiting): the Rights given for it are withdrawn
                if (Idle && orders.Count == 0) m.WithdrawRequested(User);
                await TellAttitudeAsync();
                if (Where() is { } at)
                {
                    // IN A HOME, A DOORBELL IS HEARD FROM EVERY ROOM (2026-12-01): in a building that is not public, the A-User hears what sounds anywhere in it - it captures the building
                    // on the doorstep, it hears what sounds in the home behind the door (the answer to who rang)
                    at = at.EndsWith("-Doorstep", StringComparison.Ordinal) && BehindNearestFrontDoor() is { } inside && HomeOf(inside) is { } home ? home : HomeOf(at) ?? at;
                    if (at != listeningAt) { listening = false; listeningAt = at; }
                    var r = await me.PerformAsync("MM-Capture", Uc2.C(at: at, with: Uc2.PointOfView("PoV-" + User)));
                    var things = (r.Response.Complements?.With?.OfType<JsonObject>().FirstOrDefault()?["ItemValueOrRef"]?[0]?["Things"]?.AsArray().OfType<JsonObject>() ?? []).ToList();
                    // behind a front door, what is said on its doorstep comes in too
                    if (Where() is { } here && m.Get(RoomOf(here) + "-Doorstep") is not null)
                    {
                        var outside = await me.PerformAsync("MM-Capture", Uc2.C(at: RoomOf(here) + "-Doorstep", with: Uc2.PointOfView("PoV-" + User)));
                        things.AddRange(outside.Response.Complements?.With?.OfType<JsonObject>().FirstOrDefault()?["ItemValueOrRef"]?[0]?["Things"]?.AsArray().OfType<JsonObject>() ?? []);
                    }
                    // the sounds already there when the A-User starts are past: heard, not passed on (2026-12-01: after a restart of the world, an old bell was taken for a new one)
                    if (!listening) { if (r.Http is >= 200 and < 300) { foreach (var t in things.Where(t => (string?)t["Kind"] == "Audio")) heard.Add((string)t["ID"]!); listening = true; } await Task.Delay(500); continue; }
                    foreach (var t in things.Where(t => (string?)t["Kind"] == "Audio" && heard.Add((string)t["ID"]!)))
                    {
                        if (((string)t["ID"]!).Contains("-" + User + "-", StringComparison.Ordinal)) continue;      // its own bell, its own words
                        var (_, item) = await me.ReadAsync((string)t["ID"]!);
                        // what somebody said: given to the Module as speech, with who said what
                        if ((string?)item?["ItemValueOrRef"]?[0]?["DescrMetadata"] is { } words && words.StartsWith(OthersSpeech.SaidBy, StringComparison.Ordinal))
                        {
                            meeting = true;
                            if (!Audible((string?)t["At"])) continue;      // said where it cannot be heard
                            Say("Heard",words[OthersSpeech.SaidBy.Length..]);
                            if (InCompany) words = OthersSpeech.SaidBy + OthersSpeech.Company + words[OthersSpeech.SaidBy.Length..];
                            if (Publish("voice", words[OthersSpeech.SaidBy.Length..])) continue;
                            // the words are also an Event of the Module: the answer an Execution waits for ("offer Answer"), whose words fill {Answer} in what it says next
                            await WriteAsync("MMM-EVT-V3.0", new JsonObject { ["Header"] = "MMM-EVT-V3.0", ["MInstanceID"] = m.ID, ["EventID"] = $"evt-{User}-{++made}", ["Offer"] = "Answer", ["DescrMetadata"] = words[OthersSpeech.SaidBy.Length..] is var said && said.IndexOf(": ", StringComparison.Ordinal) is var colon and >= 0 ? said[(colon + 2)..] : words[OthersSpeech.SaidBy.Length..] });      // a workflow is waiting: it has it, not the Module
                            await WriteAsync("OSD-BSO-V1.5", new JsonObject { ["Header"] = "OSD-BSO-V1.5", ["BasicSpeechObjectID"] = $"heard-{User}-{++made}", ["DescrMetadata"] = words });
                            continue;
                        }
                        meeting = true;
                        if (Publish(((string)t["ID"]!).StartsWith("Knock", StringComparison.Ordinal) ? "knock" : "bell", "")) continue;
                        if ((item?["ItemValueOrRef"]?[0]?["BasicAudioObjects"]?[0]?["BAObjectIDOrBAObject"]?[0] as JsonObject)?.DeepClone() is { } bao) { heardSinceOrder = true; await AnswerTheDoorAsync(); await LookAtDoorAsync(); await WriteAsync("OSD-BAO-V1.5", bao); }
                    }
                }
            }
            catch (Exception e) { Console.WriteLine($"A-User {User}: listening: {e.Message}"); }
            await Task.Delay(500);
        }
    }

    // Told to open or answer the door when it hears something, it goes to the front door first, open or closed.
    private async Task AnswerTheDoorAsync()
    {
        if (!System.Text.RegularExpressions.Regex.IsMatch(BknAim.WithoutWaiting(lastCommand), @"\b(open|answer|see who)\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase)) return;
        if (Where() is { } at && HomeOf(RoomOf(at)) is not null && BehindNearestFrontDoor() is { } room && (string?)FrontDoorOf(room)?["id"] is { } door) await ApproachAsync(door);
        // IN THE DOOR M-INSTANCE the door is by the Doorway
        else if (Where() is { } here && !InTheBuilding(here) && m.Get(DoorUseCase.Door) is not null && here != DoorUseCase.Doorway) await WalkAsync(DoorUseCase.Doorway, 0, 0, 0);
    }

    // WHAT THE PERSONA SEES AT THE DOOR when a sound is heard (2026-12-07): the Personae on the doorstep of the nearest front door, as MM-Capture gives them, by name - a Visual Object
    // for the Module, given before the sound.
    private async Task LookAtDoorAsync()
    {
        if (BehindNearestFrontDoor() is not { } room || m.Get(room + "-Doorstep") is null) return;
        var r = await me.PerformAsync("MM-Capture", Uc2.C(at: room + "-Doorstep", with: Uc2.PointOfView("PoV-" + User)));
        if (r.Http is < 200 or >= 300) { Console.WriteLine($"A-User {User}: cannot look at the door: {r.Response.PaStatus.Detail ?? r.Response.PaStatus.Code}"); return; }
        var things = r.Response.Complements?.With?.OfType<JsonObject>().FirstOrDefault()?["ItemValueOrRef"]?[0]?["Things"]?.AsArray().OfType<JsonObject>() ?? [];
        var names = things.Where(t => (string?)t["Kind"] == "Persona").Select(t => ((string)t["ID"]!).Split('-')[0]).ToArray();
        var seen = "Seen: " + (names.Length == 0 ? "nobody" : string.Join(" and ", names));
        Console.WriteLine($"A-User {User}: at the door, {seen}");
        await WriteAsync("OSD-BVO-V1.5", new JsonObject { ["Header"] = "OSD-BVO-V1.5", ["BasicVisualObjectID"] = $"seen-{User}-{++made}", ["DescrMetadata"] = seen });
        await Task.Delay(500);
    }

    // What the Module gives, delivered by the workflow to a device of this User Agent.
    private async Task OnOutputAsync(string type, JsonObject data)
    {
        Interlocked.Increment(ref performing);
        try { await OnOutputCoreAsync(type, data); }
        catch (Exception e) { Console.WriteLine($"A-User {User}: {type}: {e.Message}"); }
        finally { Active(); Interlocked.Decrement(ref performing); }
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
                if ((string?)data["ExecutionResult"] is { } result && acceptedOf != commands)
                {
                    acceptedOf = commands;
                    if (result != "accepted") Say("A-User", $"I cannot do that ({result}).");
                }
                break;
            case "MMM-PAC-V3.0":
                await PerformAsync(data);
                break;
            case "MMC-WKF-V2.5":
                // THE ACCEPTED WORKFLOW IS RUN BY EXECUTION IN THE MODULE (2026-12-17): the User Agent no longer runs its steps itself (two runs of one Workflow did the door twice and failed the walk);
                // it performs the Process Actions the Harmoniser lets through, and is at work while it does.
                Active();
                KeepCompany(data);
                break;
            case "PAF-PAV-V1.6":
                avatars[(string?)data["PortableAvatarID"] ?? ""] = data;
                // an animation of the Persona's walk (A-User Formation formed it for an MM-Animate of Execution): the Stream the next walk step names
                if (data["SPOOrSPOID"] is null && data["BodyDescriptorsObject"]?["BodyDescriptorsData"] is JsonArray { Count: > 0 } bodies
                    && bodies.Any(b => ((string?)b?["Data"] ?? "").Contains("MM-Animate", StringComparison.Ordinal) || ((string?)b?["Data"] ?? "").StartsWith("Walk Body", StringComparison.Ordinal)))
                    walks.Enqueue((string?)data["PortableAvatarID"] ?? "");
                // what it says: the words A-User Formation formed (its report), with the speech of the Portable Avatar for the human's page
                if (data["SPOOrSPOID"] is not null && AUserModule.SpokenWordsOf(data) is { } formed)
                {
                    // A NO, OR ANY WORD THAT ASKS NOTHING, CLOSES THE ORDER (2026-12-26: after "I do not know how to" every later order got "I am still on your last order" for five minutes)
                    if (!formed.TrimEnd().EndsWith('?')) acceptedOf = commands;
                    Say("A-User", formed, (string?)data["PortableAvatarID"]);
                    await AloudAsync(formed, data);
                }
                break;
        }
    }

    // The speech of a Portable Avatar the A-User formed, as a WAV file (for its human's page).
    public byte[]? SpeechOf(string avatarId)
    {
        if (sounds.TryGetValue(avatarId, out var sound)) return DoorUseCase.Wav(sound);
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
        if (AIF.Controller.TurnTrace.Enabled) Console.WriteLine($"A-User {User} [perform] {kind} {DateTime.Now:HH:mm:ss.fff} walks={walks.Count} complements={pac["RQ-Complements"]?.ToJsonString()}");
        var rq = pac["RQ-Complements"] as JsonArray ?? [];
        string? Of(string key) => rq.OfType<JsonObject>().Select(o => (string?)o[key]).FirstOrDefault(v => v is not null);
        var with = rq.OfType<JsonObject>().Select(o => o["Item"]).OfType<JsonObject>().Select(i => (JsonNode)i.DeepClone()).ToArray();
        MmmClient.Result r;
        switch (kind)
        {
            case "MM-Animate":
                var stream = Of("WithItem") ?? "";
                // no Stream named: the walk A-User Formation formed for this step (Execution asks for the walk; it names no Stream)
                for (var w = 0; w < 50 && stream.Length == 0; w++) { if (!walks.TryDequeue(out stream!)) { stream = ""; await Task.Delay(100); } }
                JsonObject? avatar = null;
                for (var i = 0; i < 50 && !avatars.TryGetValue(stream, out avatar); i++) await Task.Delay(100);
                // NO PORTABLE AVATAR: the Module is answered with an error all the same (2026-12-01: unanswered, A-User Control waits for ever)
                if (avatar is null) { await AnswerAsync(pac, rq, false, "FaultyReq"); return; }
                // the place as the Module names it (the name the human says) is the M-Location of that name
                var at = Of("AtItem") is { } place ? places.GetValueOrDefault(place, place) : null;
                // A SEAT IS GIVEN BY THE BUILDING SERVICE (2026-12-18, "return to your seat": "may not take Anna's Persona to MeetingRoom-S2"): going to a seat of a meeting room is taking it, as to sit is
                if (at is not null && IsSeatOfAMeetingRoom(at))
                {
                    await AnswerAsync(pac, rq, await SitAsync("", at), "InsRights");
                    return;
                }
                // THE PLACE BY THE DOOR, INSIDE (2026-12-18, "walk to the door": Anna left the room): the Persona walks up to the door on its own side and stays in the room
                if (at is not null && at.EndsWith(PlnAim.ByDoor, StringComparison.Ordinal) && FrontDoorOf(at[..^PlnAim.ByDoor.Length]) is { } byDoor && (string?)byDoor["id"] is { } byDoorId)
                {
                    await ApproachAsync(byDoorId);
                    Did("walking to the door");
                    await AnswerAsync(pac, rq, true, "");
                    return;
                }
                // ON FOOT, BY A RIDE, OR THERE AT ONCE (2026-12-26): as the words of the order say
                if (at is not null && Of("NilItem") is null && Where() is { } from && from != at)
                {
                    var means = World.Means(lastGoing, NameOfPlace(at).Replace("the ", ""));
                    if (means == "Ride") { Say("A-User", "I cannot go by CAV yet"); await AnswerAsync(pac, rq, false, "FaultyReq"); return; }
                    await AnswerAsync(pac, rq, await GoAsync(from, at, means == "Foot", avatar), "InsRights");
                    return;
                }
                // A CLOSED DOOR ON THE WAY is opened first, as the A-User may (2026-11-27: the doors are Items; closed, a door stops a Persona)
                if (at is not null)
                    foreach (var door in m.ClosedBetween(Where(), at))
                    {
                        await ApproachAsync(door);
                        await MayChangeAsync(door);
                        var opened = await me.PerformAsync("Property Change", Uc2.C(door, with: [OpenState(door, "Open")]));
                        if (opened.Http is >= 200 and < 300) Did($"opening {NameOfDoor(door)}"); else Say("A-User", $"{NameOfDoor(door)} is closed and I may not open it");
                    }
                if (at is not null) await MayWalkAsync(at);
                r = await me.PerformAsync("MM-Animate", Uc2.C(Of("NilItem") ?? Persona, at: at, with: [avatar.DeepClone()]));
                if (r.Http is >= 200 and < 300) { if (at is not null) Did($"walking to {NameOfPlace(at)}"); await AnimatedAsync(Of("NilItem") ?? Persona); }
                else Say("A-User", $"I could not {(at is null ? "do it" : "go to " + NameOfPlace(at))}: {r.Response.PaStatus.Detail ?? r.Response.PaStatus.Code}");
                break;
            case "Property Change":
                // the Item as the Module names it (a door, by the name the human says) is the Item of that name
                var item = Of("NilItem") is { } named ? doors.GetValueOrDefault(named, named) : null;
                foreach (var w in with.OfType<JsonObject>().Where(w => (string?)w["Header"] == "MMM-IPR-V3.0")) w["ItemID"] = item;
                if (item is not null) { await ApproachAsync(item); await MayChangeAsync(item); }
                r = await me.PerformAsync("Property Change", Uc2.C(item, with: with));
                // IN THE DOOR M-INSTANCE the door out of reach: the Persona walks to the Doorway and asks again
                if (r.Http == 409 && r.Response.PaStatus.Code == "LocOOR" && Where() is { } now && !InTheBuilding(now) && m.Get(DoorUseCase.Door) is not null)
                {
                    await WalkAsync(DoorUseCase.Doorway, 0, 0, 0);
                    r = await me.PerformAsync("Property Change", Uc2.C(item, with: with));
                }
                if (r.Http is >= 200 and < 300) Did($"{NameOfDoor(item ?? "")}: {StateIn(with)}"); else Say("A-User", $"I could not change {NameOfDoor(item ?? "")}: {r.Response.PaStatus.Detail ?? r.Response.PaStatus.Code}");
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
                await TurnToDoorAsync();
                if (hall is not null) await MayAddAsync(hall);
                r =await me.PerformAsync("MM-Add", Uc2.C(placed, at: hall, with: [sound, DoorUseCase.Attitude($"SA-{placed}", 0, 0, 0)]));
                if (r.Http is >= 200 and < 300) Did(what.Equals("Bell", StringComparison.OrdinalIgnoreCase) ? "ringing the bell" : "knocking", pcm, placed); else Say("A-User", $"I could not {(what.Equals("Bell", StringComparison.OrdinalIgnoreCase) ? "ring the bell" : "knock")}: {r.Response.PaStatus.Detail ?? r.Response.PaStatus.Code}");
                break;
            // THE A-USER TELLS ITS HUMAN SOMETHING (2026-12-01, as the door App, N-56): MU-Actuate of its Speech Object At the human's U-Location; the words go to the human's panel
            case "MU-Actuate":
                var speech = with.OfType<JsonObject>().FirstOrDefault(w => (string?)w["Header"] == "OSD-BSO-V1.5");
                var uloc = Of("AtItem") ?? $"ULoc-{m.HumanOf(User) ?? User}";
                r = await me.PerformAsync("MU-Actuate", Uc2.C(Of("NilItem"), at: uloc, with: speech is null ? [] : [speech.DeepClone()]));
                var told = (string?)speech?["DescrMetadata"];   // the words the Speech Object says, as the Module gives them in it
                if (r.Http is >= 200 and < 300) { if (told is not null) { var heard = $"say-{Interlocked.Increment(ref said)}"; toSpeak[heard] = told; Actuated.Enqueue(heard); Say("A-User", told, heard, rendered: true); } }
                else Say("A-User", $"I could not tell you{(told is null ? "" : $" \"{told}\"")}: {r.Response.PaStatus.Detail ?? r.Response.PaStatus.Code}");
                break;
            // THE A-USER SENDS ITS HUMAN A MESSAGE (2026-12-09, "tell me its identity" = "The Visitor is Leo."): MM-Send To the Process of the human behind it
            case "MM-Send":
                var message = with.OfType<JsonObject>().FirstOrDefault(w => (string?)w["Header"] == "MMM-MSG-V3.0");
                var toName = Of("ToItem") ?? "";
                // (WORDS TO SOMEBODY AT A PLACE are speech: A-User Control directs A-User Formation to form it, and it comes as a Portable Avatar. Only words to the H-User are a Message.)
                var recipient = m.HumanProcessOf(User) ?? (toName.StartsWith("ULoc-", StringComparison.Ordinal) ? toName["ULoc-".Length..] : toName);
                // A PROCESS OF THE M-INSTANCE (2026-12-17, "send an MMM meeting notice"): the Message goes to CreateMeeting, not to the human; what it answers is told to the human
                if (toName == Mpai.Mmm.Client.CreateMeetingProcess.ID)
                {
                    // the human's request gives the A-User the Right to send to CreateMeeting, as it gives the Right to walk or to open a door
                    if (m.HumanProcessOf(User) is { } owner)
                    {
                        var given = await new MmmClient(inside, owner, m.TokenOf(owner)).PerformAsync("Rights Change", Uc2.C(User, with: [World.SendPA(User, toName), Uc2.Rights($"Req-{User}-Send-{toName}", "May", "Granted", World.SendID(User, toName))]));
                        if (given.Http is < 200 or >= 300) Console.WriteLine($"A-User {User}: no Right to send to {toName}: {given.Response.PaStatus.Detail ?? given.Response.PaStatus.Code}");
                    }
                    var before = m.InboxWithSenders(User).Select(i => i.Item1).Where(i => i.StartsWith("CreateMeeting-reply-", StringComparison.Ordinal)).ToHashSet();
                    r = await me.PerformAsync("MM-Send", Uc2.C(Of("NilItem"), to: toName, with: message is null ? [] : [message.DeepClone()]));
                    if (r.Http is >= 200 and < 300)
                    {
                        string? answer = null;
                        for (var i = 0; i < 60 && answer is null; i++)
                        {
                            await Task.Delay(500);
                            if (m.InboxWithSenders(User).Select(x => x.Item1).FirstOrDefault(x => x.StartsWith("CreateMeeting-reply-", StringComparison.Ordinal) && !before.Contains(x)) is { } reply) answer = Taxis.TextOf(m.Get(reply)?.Body);
                        }
                        // what CreateMeeting answers is a report for a page; the A-User tells its human in its own words what it did
                        var asked = (Taxis.TextOf(message) ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries).Select(x => x.Split('=', 2)).Where(x => x.Length == 2).ToDictionary(x => x[0].Trim(), x => x[1].Trim());
                        string Of2(string k) => asked.GetValueOrDefault(k) ?? "";
                        Say("A-User", answer is null ? "I asked for the meeting, and I have had no answer."
                            : answer.StartsWith("The meeting is created", StringComparison.Ordinal)
                                ? $"Yes, I have sent the notice to {Of2("guests")}."
                                : $"I could not create the meeting: {answer}");
                    }
                    else Say("A-User", $"I could not ask CreateMeeting: {r.Response.PaStatus.Detail ?? r.Response.PaStatus.Code}");
                    break;
                }
                r = await me.PerformAsync("MM-Send", Uc2.C(Of("NilItem"), to: recipient, with: message is null ? [] : [message.DeepClone()]));
                var sentWords = Taxis.TextOf(message);
                recipient = HUserName();
                if (r.Http is >= 200 and < 300) Did($"Message to {recipient}: {sentWords}"); else Say("A-User", $"I could not send {recipient} the message \"{sentWords}\": {r.Response.PaStatus.Detail ?? r.Response.PaStatus.Code}");
                break;
            default:
                await AnswerAsync(pac, rq, false, "FaultyReq");      // not performed by this agent: the Module is told so
                return;
        }
        var ok = r.Http is >= 200 and < 300;
        await WriteAsync("MMM-PAC-V3.0", new JsonObject
        {
            ["Header"] = "MMM-PAC-V3.0", ["MInstanceID"] = m.ID, ["ProcessActionID"] = (string?)pac["ProcessActionID"] ?? "", ["ProcessActionTime"] = PgmAim.Time(),
            ["RQ-Complements"] = rq.DeepClone(),
            ["PAStatus"] = new JsonArray(ok ? new JsonObject { ["Ack"] = "Ack" } : new JsonObject { ["Error"] = r.Response.PaStatus.Code is "Clash" or "IncID" or "InsRights" or "LocOOR" ? r.Response.PaStatus.Code : "FaultyReq" })
        });
    }

    private int made;
    private readonly System.Collections.Concurrent.ConcurrentQueue<string> walks = new();   // the walking Portable Avatars formed and not yet used by a walk step

    // THE HUMAN'S REQUEST GIVES THE RIGHT (2026-12-08): what the Module does is what its human asked; in the human's home, the A-User is given the Right for that one thing, by
    // the human, just before doing it. Elsewhere, and for anybody else's A-User, nothing is given here.
    private async Task AskedAsync(string what, string target, JsonObject pa, string paId)
    {
        if (lastCommand.Length == 0 || !Meeting.Home.Contains(target) || m.OwnerOfHomeItem(target) is not { } owner || m.HumanOf(owner) != m.HumanOf(User)) return;      // the home the place belongs to: its owner's (2026-12-16: every person has one)
        m.GiveHome(owner, m.HomeItemsOf(owner));
        var r = await new MmmClient(inside, owner, m.TokenOf(owner)).PerformAsync("Rights Change", Uc2.C(User, with: [pa, Uc2.Rights($"Req-{User}-{what}-{target}", "May", "Granted", paId)]));
        if (r.Http is < 200 or >= 300) Console.WriteLine($"A-User {User}: no Right for {what} {target}: {r.Response.PaStatus.Detail ?? r.Response.PaStatus.Code}");
    }
    private Task MayWalkAsync(string place) => AskedAsync("Walk", place, World.WalkPA(User, place), World.WalkID(User, place));
    private Task MayAddAsync(string place) => AskedAsync("Add", place, World.AddPA(User, place), World.AddID(User, place));
    private Task MayChangeAsync(string door) => AskedAsync("Change", door, Uc2.PA("MMM-PCP-V3.0", "PropertyChange", $"PA-Change-{User}-{door}", ("RQ1", "Nil", "ItemID", door)), $"PA-Change-{User}-{door}");

    private Task AnswerAsync(JsonObject pac, JsonArray rq, bool ok, string error) => WriteAsync("MMM-PAC-V3.0", new JsonObject
    {
        ["Header"] = "MMM-PAC-V3.0", ["MInstanceID"] = m.ID, ["ProcessActionID"] = (string?)pac["ProcessActionID"] ?? "", ["ProcessActionTime"] = PgmAim.Time(),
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
        // outside the front door of a home is a place too, one the A-User can choose to go to (2026-12-08)
        foreach (var room in rooms.Where(r => (string?)r["door"]?["from"] == "MVS" && (bool?)r["public"] != true && m.Get((string)r["id"]! + "-Doorstep") is not null))
        {
            var step = (string)room["id"]! + "-Doorstep";
            items.Add(new JsonObject { ["ItemID"] = step, ["Name"] = "outside the front door", ["Synonyms"] = new JsonArray("in front of the entrance door", "leave the apartment", "outside the apartment"),
                                       ["Reference"] = step, ["Type"] = Mmm + "MLocation", ["Text"] = "The place outside the home, in front of its entrance door." });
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
        // WHAT ITS HUMAN TAUGHT IT (N-82), in the words it was said back in
        if (Lessons?.Of(Human) is { Count: > 0 } taught)
        {
            vocabulary ??= Vocabulary.Load(repo);
            items.Add(new JsonObject { ["ItemID"] = "taught", ["Name"] = "what the human taught", ["Synonyms"] = new JsonArray(), ["Reference"] = "Taught", ["Type"] = "https://ontologies.mpai.community/APT/V0.1/apartment#Lesson",
                                       ["Text"] = "Your human taught you: " + string.Join(". ", taught.Select(l => vocabulary.Say(l.Statements))) + "." });
        }
        AddMeetingKnowledge(items);      // the meeting room it sits in, if it does (AUserMeeting.cs)
        return new JsonObject { ["Header"] = "MMC-DKN-V2.5", ["DomainKnowledgeID"] = $"MMM-World-{User}", ["Domain"] = "The world of the MMM as this A-User knows it: its places, its doors and the sounds it can make.", ["Items"] = items };
    }

    // ITS RIGHTS, as the door App's (MMM-RGT): to animate its Persona, to change a door, to add a sound. The M-Instance checks each Process Action with its own Rights.
    // The Rules the M-Instance has in force (it holds them as an Item and starts with the file of the MMM App's Planning knowledge).
    private JsonObject? RulesOf() { m.LoadRules(repo); return m.RulesInForce; }

    private JsonArray RightsOf()
    {
        JsonObject Time(string id) => new() { ["Header"] = "OSD-STM-V1.5", ["SimpleTimeID"] = id + "-T", ["SimpleTimeData"] = new JsonArray(new JsonObject { ["FlagsByte"] = 3, ["StartTime"] = 1767254400000, ["EndTime"] = 1767254400000, ["AccuracyMode"] = "single", ["AccuracyPlusMinus"] = 1 }) };
        string Id(string what) => $"PA-{User}-{what}";
        return new JsonArray(
            new JsonObject { ["Header"] = "MMM-RGT-V3.0", ["MInstanceID"] = "MI1", ["RightsID"] = $"Rights-{User}",
                             ["RightsData"] = new JsonArray(new JsonObject { ["DeonticVerb"] = "May", ["Level"] = "Internal", ["PAIDOrPA"] = new JsonArray(new JsonObject { ["ProcessActionID"] = Id("Walk") }, new JsonObject { ["ProcessActionID"] = Id("Door") }, new JsonObject { ["ProcessActionID"] = Id("Sound") }, new JsonObject { ["ProcessActionID"] = Id("Tell") }, new JsonObject { ["ProcessActionID"] = Id("Send") }) }) },
            new JsonObject { ["Header"] = "MMM-2AP-V3.0", ["MInstanceID"] = "MI1", ["MMAnimatePAID"] = Id("Walk"), ["Time"] = Time(Id("Walk")), ["MMAnimatePARQ"] = new JsonObject { ["RQ1"] = new JsonObject { ["Complement"] = "Nil", ["ItemID"] = Persona } } },
            new JsonObject { ["Header"] = "MMM-PCP-V3.0", ["MInstanceID"] = "MI1", ["PropertyChangePAID"] = Id("Door"), ["Time"] = Time(Id("Door")), ["PropertyChangePARQ"] = new JsonObject() },
            new JsonObject { ["Header"] = "MMM-2DP-V3.0", ["MInstanceID"] = "MI1", ["MMAddPAID"] = Id("Sound"), ["Time"] = Time(Id("Sound")), ["MMAddPARQ"] = new JsonObject() },
            // to tell its human something (2026-12-01: "when the bell rings, tell me" - the words were dropped): MU-Actuate of its speech At the human's U-Location
            new JsonObject { ["Header"] = "MMM-3CP-V3.0", ["MInstanceID"] = "MI1", ["MUActuatePAID"] = Id("Tell"), ["Time"] = Time(Id("Tell")), ["MUActuatePARQ"] = new JsonObject() },
            // ...and to send it a Message: MM-Send To the Process of its human
            new JsonObject { ["Header"] = "MMM-2SP-V3.0", ["MInstanceID"] = "MI1", ["MMSendPAID"] = Id("Send"), ["Time"] = Time(Id("Send")), ["MMSendPARQ"] = new JsonObject() });
    }

    // WHO RINGS OR KNOCKS TURNS TO THE DOOR (2026-12-08): on a doorstep, its Persona is animated where it stands, facing the front door (the bell is beside it).
    private async Task TurnToDoorAsync()
    {
        if (Where() is not { } at || !at.EndsWith("-Doorstep", StringComparison.Ordinal) || Placed(m, User) is not { } info || info["X"] is null) return;
        var room = at[..^"-Doorstep".Length];
        var door = World.Load(repo)["buildings"]!.AsArray().OfType<JsonObject>().SelectMany(b => b["rooms"]!.AsArray().OfType<JsonObject>()).FirstOrDefault(r => (string?)r["id"] == room)?["door"];
        if (door is null) return;
        var yaw = Math.Atan2(-((double)door["x"]! - (double)info["X"]!), (double)door["y"]! - (double)info["Y"]!) * 180 / Math.PI;
        var stream = new JsonObject { ["Header"] = "PAF-PAV-V1.6", ["MInstanceID"] = m.ID, ["PortableAvatarID"] = $"pav-turn-{User}-{++made}" };
        var r = await me.PerformAsync("MM-Animate", Uc2.C(Persona, at: at, with: [stream, DoorUseCase.Attitude($"SA-turn-{User}-{made}", 0, 0, yaw)]));
        if (r.Http is < 200 or >= 300) Console.WriteLine($"A-User {User}: cannot turn to the door: {r.Response.PaStatus.Detail ?? r.Response.PaStatus.Code}");
    }

    // The room behind the front door (a door from the Square) nearest to the A-User's Persona: where a doorbell sounds.
    private string? BehindNearestFrontDoor()
    {
        var info = Placed(m, User); if (info?["X"] is null) return null;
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
    public Lessons? Lessons { get; set; }          // what the humans taught their A-Users, kept with the world's state (N-82)
    // The Building Service's grant of a seat, given by the host to each A-User's agent.
    public Func<string, string, string, Task<bool>>? GrantSeat { get; set; }

    private readonly ConcurrentDictionary<string, AUserAgent> agents = new(StringComparer.Ordinal);
    // AN A-USER THAT IS NOT USED STAYS IDLE (2026-12-09, the user: "they stay idle at the same place where they were when the previous existence of the MMM placed them"): its Persona is
    // in the world, where it was left, but its agent - its A-User Module, its workflow, the language model, the voices - is made when a human first uses it, not when the world starts.
    private readonly object making = new();
    public AUserAgent? Of(string aUser)
    {
        if (agents.GetValueOrDefault(aUser) is { } running) return running;
        lock (making)
        {
            if (agents.GetValueOrDefault(aUser) is { } made) return made;
            var persona = m.AUsers().Where(x => x.User == aUser).Select(x => x.Persona).FirstOrDefault();
            if (persona is null || m.InfoOf(aUser)?["Location"] is null) return null;
            // the voice follows the Persona: a male one speaks with the male voice
            var speaks = m.Get(persona)?.Model?.Contains("_Male_", StringComparison.Ordinal) == true && MaleVoice is not null ? MaleVoice : voice;
            var a = new AUserAgent(m, inside, aUser, persona, places, doors, model, speaks, repo) { GrantSeat = GrantSeat, Lessons = Lessons, OrderFile = OrdersFolder is null ? null : Path.Combine(OrdersFolder, aUser + ".txt") };
            agents[aUser] = a;
            a.Start();
            return a;
        }
    }

    // HIBERNATION (2026-12-09, the user: "when the responsible person leaves, their Users should hibernate"): the agent of each A-User of a human who has left is stopped - its Module, its
    // workflow, its voices go - and the Persona stays where it is. The agent is made again at the human's next use (Of); the waiting order is kept in OrderFile.
    public int Hibernate(IEnumerable<string> aUsers)
    {
        var n = 0;
        foreach (var user in aUsers) if (agents.TryRemove(user, out var a)) { a.Stop(); n++; Console.WriteLine($"A-User {user} hibernates: its human has left; its Persona stays where it is."); }
        return n;
    }
    // RESTARTING THE APP ERASES THE MEMORY (2026-12-26, the user): the orders in hand and waiting, the unanswered questions and the orders kept for later of these A-Users are gone; each agent
    // is made again at its next use. Their Personas stay where they are, and what their humans taught them is kept (history).
    public void Forget(IEnumerable<string> aUsers)
    {
        foreach (var user in aUsers)
        {
            if (agents.TryRemove(user, out var a)) a.Stop();
            m.WithdrawRequested(user);
            if (OrdersFolder is null) continue;
            var kept = Path.Combine(OrdersFolder, user + ".txt");
            if (File.Exists(kept)) { File.Delete(kept); File.Delete(kept + AUserAgent.Accepted); }
        }
    }
    public bool Any => !agents.IsEmpty;
    public IEnumerable<string> Running => agents.Keys;

    // Only the end of an A-User is kept watch on here: an A-User that is no more has its agent stopped.
    public async Task KeepAsync(CancellationToken stopping)
    {
        while (!stopping.IsCancellationRequested)
        {
            try
            {
                var now = m.AUsers();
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
            // A FAILED VOICE DOES NOT LOSE THE WORDS (2026-12-23: Pete did not answer "Who are you?"): the speech is then silent and carries the words
            byte[] pcm;
            try { pcm = male ? await tts.SynthesiseMaleAsync(text) : await tts.SynthesiseAsync(text, "en"); }
            catch (Exception e) { Console.WriteLine($"Voice: {e.Message} The words go without sound: \"{text}\""); pcm = []; }
            var speech = BasicSpeechObject.FromData(DoorUseCase.Wav(pcm), new SpeechQualifier
            {
                SpeechQualifierID = PgmAim.NewId("sq"),
                Format = new SpeechFormat
                {
                    ContentFormats = new SpeechContentFormats { RawData = new Pcm { SamplingFrequency = 16000, Precision = 16 } },
                    TransportFormats = new SpeechTransportFormats { FileFormat = SpeechFileFormat.Wav }
                }
            });
            var made = (JsonObject)JsonNode.Parse(MpaiJson.ToJson(speech))!;
            if (pcm.Length == 0 && text.Length > 0) made["DescrMetadata"] = text.Length <= 2048 ? text : text[..2048];
            return made;
        }
    }
}
