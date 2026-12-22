using System.Text.Json.Nodes;
using AIF.Controller;
using Mpai.Aif.Api;
using Mpai.Mmm.Client;
using Mpai.Mmm.Server;
using Mpai.Pgm;
using Mpai.Ua;          // WorkflowInterpreter, DeviceRegistry
using Mpai.Wdl;         // WorkflowReader

namespace Mpai.Cav.Mmm;

// THE HCI OF A CAV WORKING AS AN A-USER (2026-12-18, CAV-HCI-A-User-plan). Where the passenger gives the CAV an order that the automobile ontology (AUTO) knows - "I want to get out" - the HCI is
// an A-User of PGM-AUA: this is its User Agent. It runs Apps/CAV/CAO/Mmm/CAV-HCI-A-User.orch with the interpreter of the User Agent, whose one Module, the A-User Module (PGM-ATU), runs on an
// AIF Controller of its own - in the program of the CAV, not in the world's. The Module reads only AUTO and plans with the Actions of AUTO (settings of its Controller); it translates the order
// into a Goal, plans the Workflow, says it back and waits for the passenger's yes; on the yes its Execution asks for the Process Actions, and this User Agent performs them as the CAV:
// a Property Change of the door of its Vehicle Item, and the stop (the CAV's own driving: a stop line ahead, which its perception obeys). It gives the Module the State: who is aboard, whether the
// vehicle moves. What it is not asked for is not an order of the ontology: TakesAsync says so and the dialogue of the CAV answers as it did.
// The Rights of the CAV for its vehicle are those of the first slice of A-User Control (Property Change, MM-Move, MM-Animate); the M-Instance checks each Process Action with its own.
public sealed class CavHciAUser
{
    private const string Auto = "https://ontologies.mpai.community/AUTO/V0.1/automobile#", Mmm = "https://ontologies.mpai.community/MMM4/V3.0/mmm#";

    private readonly string repo, vehicle;
    private readonly MmmClient process;
    private readonly Func<Task<bool>> stopTheCav;
    private readonly Func<string, Task> tell;
    private readonly Func<bool> moving;
    private readonly OntologyIndex ontology;
    private readonly AUserModule module;
    private readonly CancellationTokenSource stopping = new();
    private readonly HostDevice command = new(), hearing = new(), seeing = new(), room = new();
    private int commands;
    private volatile string? passenger;
    private DateTime waitingSince = DateTime.MinValue;
    private readonly JsonObject geometry;

    // True from the first words the A-User says back to an order, until the passenger answers (or a minute has passed).
    public bool Waiting => DateTime.UtcNow - waitingSince < TimeSpan.FromMinutes(1) && waitingSince != DateTime.MinValue;
    public bool Ready { get; private set; }

    // process: the CAV as a Process of the M-Instance. vehicle: its Vehicle Item. stopTheCav: the CAV stops where it is, and says when it has (false: it could not).
    // moving: whether the vehicle is moving now. tell: what the A-User says to the passenger.
    public CavHciAUser(string repo, MmmClient process, string vehicle, ILanguageModel model, Func<Task<bool>> stopTheCav, Func<bool> moving, Func<string, Task> tell)
    {
        (this.repo, this.process, this.vehicle, this.stopTheCav, this.moving, this.tell) = (repo, process, vehicle, stopTheCav, moving, tell);
        // THE GEOMETRY OF THE WORLD, which Domain Access holds for the A-User and answers from as its Location Service (2026-12-18): the one the A-Users of the MMM are given, built from the same data
        geometry = Space.OfWorld(JsonNode.Parse(File.ReadAllText(Path.Combine(repo, "AllApps", "MMM", "Viewer", "world", "world.json")))!.AsObject(), "MI1", (_, _) => [], _ => false);
        var folder = Path.Combine(Path.GetTempPath(), "cav-hci-a-user", $"{vehicle}-{Environment.ProcessId}");
        // THE ONTOLOGIES IT READS: AUTO and, for the Actions every domain shares, MMM - the apartment's and the meeting's Actions are not those of a CAV
        foreach (var (domain, version, file) in new[] { ("AUTO", "V0.1", "automobile.vocabulary.json"), ("MMM4", "V3.0", "mmm.vocabulary.json") })
        {
            var into = Directory.CreateDirectory(Path.Combine(folder, "ontologies", domain, version)).FullName;
            File.Copy(Path.Combine(repo, "Services", "ontologies", domain, version, file), Path.Combine(into, file), overwrite: true);
        }
        ontology = OntologyIndex.Load(Path.Combine(folder, "ontologies"));
        var knowledge = new JsonObject
        {
            ["Header"] = "MMC-DKN-V2.5", ["DomainKnowledgeID"] = $"CAV-{vehicle}", ["Domain"] = "The CAV and its passenger: the vehicle, its door and the ride.",
            ["Items"] = new JsonArray(new JsonObject
            {
                ["ItemID"] = vehicle, ["Name"] = "the taxi", ["Synonyms"] = new JsonArray("the CAV", "my CAV", "the car"), ["Reference"] = vehicle, ["Type"] = Mmm + "Item",
                ["Text"] = "The CAV's vehicle: its Item Properties are OpenState (Open or Closed). Opening the door is a Property Change of OpenState."
            })
        };
        var more = new JsonObject
        {
            ["1MMC-TRL-V2.5-I01"] = new JsonObject { [Mpai.Mmc.Trl.TranslationAim.FixedOrdersSetting] = "0" },
            ["1PGM-DAC-V1.0-I01"] = new JsonObject { [DacAim.OntologiesSetting] = Path.Combine(folder, "ontologies") },
            ["1MMC-PLN-V2.5-I01"] = new JsonObject { [PlnAim.KnowledgeSetting] = Path.Combine(repo, "Services", "ontologies", "AUTO", "V0.1", "planning") }
        };
        module = new AUserModule(repo, folder, vehicle, [], [], [], knowledge, [], model, new SilentSynthesiser(), settingsMore: more);
    }

    // Starts the Module on its Controller and runs the workflow, which binds the devices of this User Agent to the Module's boundary until Stop.
    public void Start()
    {
        var token = stopping.Token;
        var workflow = new WorkflowReader().Read(File.ReadAllText(Path.Combine(repo, "Apps", "CAV", "CAO", "Mmm", "CAV-HCI-A-User.orch")));
        Task Delivered(string type, string json) => OnOutputAsync(type, JsonNode.Parse(json)!.AsObject());
        room.OnDeliver = Delivered;
        var devices = new DeviceRegistry()
            .RegisterDevice("Command", command).RegisterDevice("Hearing", hearing).RegisterDevice("Seeing", seeing).RegisterDevice("Room", room)
            .RegisterDevice("Response", new HostDevice { OnDeliver = Delivered }).RegisterDevice("Doing", new HostDevice { OnDeliver = Delivered })
            .RegisterDevice("Avatar", new HostDevice { OnDeliver = Delivered }).RegisterDevice("Plan", new HostDevice { OnDeliver = Delivered })
            .RegisterPresent("screen", _ => { Ready = true; return Task.CompletedTask; });
        var run = new WorkflowInterpreter(module.Api.Async(), devices, line => Console.WriteLine($"CAV HCI A-User [workflow] {line}"));
        _ = Task.Run(async () =>
        {
            try { await run.RunAsync(workflow, token); }
            catch (OperationCanceledException) { }
            catch (Exception e) { Ready = false; Console.Error.WriteLine($"CAV HCI A-User: its Module did not run ({e.Message})"); }
        });
    }

    public void Stop() => stopping.Cancel();

    // Whether the sentence is the A-User's: an answer to what it said back, or words that name something the ontology says the A-User may be asked for. If so it is taken - given to the Module with
    // the State - and the answer is the Module's; if not, false, and the dialogue of the CAV answers.
    public async Task<bool> TakesAsync(string words, string from, string? human = null)
    {
        if (!Ready) return false;
        words = System.Text.RegularExpressions.Regex.Replace(words.Trim(), @"^(cav|taxi)\s*[,:]\s+", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        var answers = Waiting && OrderGoal.Answer(words) is not null;
        if (!answers && !ontology.AsksForAnAction(words)) return false;
        passenger = from;
        var tdo = new JsonObject
        {
            ["Header"] = "MMC-TDO-V2.5", ["TextDescriptorsObjectID"] = $"t-cav-{++commands}", ["MInstanceID"] = "MI1", ["UEnvironmentID"] = "ULocHuman",
            ["TextDescriptorsData"] = new JsonArray(new JsonObject { ["Data"] = words })
        };
        room.Produce("MMC-STT-V2.5", StateOf(from).ToJsonString());
        room.Produce("OSD-LOC-V1.5", geometry.ToJsonString());      // the geometry, to Domain Access, with the State
        if (answers)
        {
            // every sentence goes to Translation; it knows that a read-back is waiting and gives the yes or no to Read-back & Acceptance
            waitingSince = DateTime.MinValue;
            command.Produce("string", JsonValue.Create(from)!.ToJsonString());
            command.Produce("MMC-TDO-V2.5", tdo.ToJsonString());
            return true;
        }
        var hc = new JsonObject
        {
            ["Header"] = "PGM-HCM-V1.0", ["Mode"] = "RQ", ["MInstance"] = "MI1", ["UEnvironment"] = "ULocHuman", ["SessionID"] = "cav-session",
            ["HumanCommandID"] = $"hc-cav-{commands}", ["HumanCommandTime"] = PgmAim.Time(), ["CommandType"] = "instruct", ["CommandIntent"] = words
        };
        command.Produce("PGM-HCM-V1.0", hc.ToJsonString());
        command.Produce("OSD-BTO-V1.5", PgmAim.Text(words).ToJsonString());
        command.Produce("string", JsonValue.Create(from)!.ToJsonString());
        command.Produce("MMC-TDO-V2.5", tdo.ToJsonString());
        waitingSince = DateTime.UtcNow;
        return true;
    }

    // THE STATE the Module plans from: whom the CAV serves, who is aboard, whether it moves.
    private JsonObject StateOf(string from)
    {
        JsonObject Rel(string s, string r, string o) => new() { ["Relation"] = new JsonObject { ["Subject"] = s, ["Relation"] = r, ["Object"] = o } };
        var relations = new JsonArray(Rel(vehicle, Mmm + "serves", from), Rel(from, Auto + "aboard", vehicle), Rel(vehicle, Auto + (moving() ? "moving" : "stopped"), ""));
        return new JsonObject { ["Header"] = "MMC-STT-V2.5", ["MInstance"] = "MI1", ["UEnvironment"] = "ULocHuman", ["SessionID"] = "cav-session", ["StateID"] = $"cav-state-{commands}", ["Relations"] = relations };
    }

    // What the Module gives: the words to say (the read-back, the answers), a Process Action Request to perform, the Response of a refusal.
    private async Task OnOutputAsync(string type, JsonObject data)
    {
        // the Portable Avatar comes in the Process Actions (M3367): it is taken from there; Process Actions that carry none are nothing to do here (A-User Control requests them)
        if (type == "MMM-PAT-V3.0")
        {
            if (AufAim.PortableAvatarIn(data) is not { } carried) return;
            (type, data) = ("PAF-PAV-V1.6", (JsonObject)carried.DeepClone());
        }
        try
        {
            switch (type)
            {
                case "MMM-PAC-V3.0": await PerformAsync(data); break;
                case "PAF-PAV-V1.6":
                    if (data["SPOOrSPOID"] is not null && AUserModule.SpokenWordsOf(data) is { } words) { Console.WriteLine($"CAV HCI A-User: {words}"); await Tell(words); }
                    break;
                case "PGM-HCM-V1.0":
                    if ((string?)data["ExecutionResult"] is { } result && result != "accepted") await Tell($"I cannot do that ({result}).");
                    break;
            }
        }
        catch (Exception e) { Console.WriteLine($"CAV HCI A-User: {type}: {e.Message}"); }
    }

    private Task Tell(string words) => tell(words);

    // A Process Action Request of the Module, performed as the CAV: the door of its vehicle (Property Change), or the stop (MM-Move of its vehicle with Speed=0: the CAV's own driving).
    private async Task PerformAsync(JsonObject pac)
    {
        var kind = (string?)pac["DescrMetadata"] ?? "";
        var rq = pac["RQ-Complements"] as JsonArray ?? [];
        string? Of(string key) => rq.OfType<JsonObject>().Select(o => (string?)o[key]).FirstOrDefault(v => v is not null);
        var with = rq.OfType<JsonObject>().Select(o => o["Item"]).OfType<JsonObject>().Select(i => (JsonNode)i.DeepClone()).ToArray();
        bool ok; var error = "InsRights";
        switch (kind)
        {
            case "Property Change":
                var item = Of("NilItem") ?? vehicle;
                foreach (var w in with.OfType<JsonObject>().Where(w => (string?)w["Header"] == "MMM-IPR-V3.0")) w["ItemID"] = item;
                var r = await process.PerformAsync("Property Change", Uc2.C(item, with: with));
                ok = r.Http is >= 200 and < 300; error = "FaultyReq";
                Console.WriteLine($"CAV HCI A-User: Property Change of {item}: {r.Http}");
                break;
            case "MM-Move":
                ok = await stopTheCav(); error = "FaultyReq";
                Console.WriteLine($"CAV HCI A-User: the CAV stops: {(ok ? "stopped" : "could not")}");
                break;
            default:
                ok = false;
                Console.WriteLine($"CAV HCI A-User: no Right for {kind}");
                break;
        }
        room.Produce("MMM-PAC-V3.0", new JsonObject
        {
            ["Header"] = "MMM-PAC-V3.0", ["MInstanceID"] = "MI1", ["ProcessActionID"] = (string?)pac["ProcessActionID"] ?? "", ["ProcessActionTime"] = PgmAim.Time(),
            ["RQ-Complements"] = rq.DeepClone(), ["PAStatus"] = new JsonArray(ok ? new JsonObject { ["Ack"] = "Ack" } : new JsonObject { ["Error"] = error })
        }.ToJsonString());
    }
}
