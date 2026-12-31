using System.Text.Json;
using System.Text.Json.Nodes;

using AIF.Controller;
using Mpai.Aif.Api;
using Mpai.Cav.Ams;
using Mpai.Cav.Ess;
using Mpai.Cav.Hci;
using Mpai.Cav.Map;
using Mpai.Cav.Mas;
using Mpai.Cav.Recordings;
using Mpai.Core;
using Mpai.Core.OSD;

namespace Mpai.Aif.Tests;

// THE CAV AS ONE MODULE (M3243 3.4): 1CAV-CAO-V2.0-I01 under one Controller - HCI,
// the ESS, the AMS and the MAS its Sub-AIMs - driven at its boundary by the User
// Agent: each step what the vehicle senses written - the camera, GNSS, the Spatial
// Data, the Weather Data, the Responses of the devices - and the commands of that
// frame read; what the passenger says written to the cabin's audio; what the CAV
// says read. What one subsystem gives another, the Topology carries. The step ends
// when the AMS has decided on the frame (its AMS Data): the simulation waits for the
// CAV.
public sealed class CaoInTheLoop : IDisposable
{
    public const string Cao = "1CAV-CAO-V2.0-I01";
    private readonly ControllerApi api;
    private readonly string settings = Path.Combine(Path.GetTempPath(), "mpai-p11-settings-" + Guid.NewGuid().ToString("N") + ".json");
    private readonly string location = Path.Combine(Path.GetTempPath(), "mpai-p11-cao-" + Guid.NewGuid().ToString("N"));
    private bool commanding;

    public ControllerApi Api => api;
    public int ModuleId { get; }                                                       // the MODULE_ID the Controller returned when it started the CAO

    // What the CAV said: its text, in order; and the AMS Data of each step.
    public List<string> Said { get; } = [];
    public List<string> Recognised { get; } = [];
    // What the CAV said, as the cabin's loudspeaker gives it: its speech, in order.
    public List<byte[]> Spoken { get; } = [];

    // The AMS Data of the last step: the decision, and the Full Environment
    // Descriptors it was taken on.
    public JsonNode? Data { get; private set; }

    // What Route Selection Planning decided, in order, as the black box records it (AMS Data): "Routes proposed: RTE0001 to W21", "Route RTE0001: Executing", ... Since
    // 2026-11-28 the CAV speaks only when spoken to: what the AMS does is seen here, not in what the CAV says (N-62).
    public List<string> Decisions { get; } = [];

    // cavId: the CAV's identity in its city (M3241), which FED sends its Full
    // Environment Descriptors with.
    public CaoInTheLoop(Simulation sim, string? cavId = null, Action<JsonObject>? settingsChange = null)
    {
        var all = JsonNode.Parse(File.ReadAllText(Path.Combine(Repository.Root, "AIMs", "aim-settings.json")))!.AsObject();
        settingsChange?.Invoke(all);
        if (cavId is not null) all[AmsProvider.Fed] = new JsonObject { ["CAVID"] = cavId };
        all[MasProvider.Msa] = new JsonObject { ["InitialHeading"] = (sim.Path.At(0).Heading * 180 / Math.PI).ToString(System.Globalization.CultureInfo.InvariantCulture) };
        File.WriteAllText(settings, all.ToJsonString());
        api = new ControllerApi(Repository.Amds, settings, store => new CompositeProvider(new EssProvider(Repository.Root), new AmsProvider(), new MasProvider(), new HciProvider(store, Repository.Root)));
        var started = api.StartFlow(Cao, out var moduleId);
        if (started != AifError.OK) throw new InvalidOperationException($"{Cao} did not start: {started}");
        ModuleId = moduleId;
        api.SharedStorageInit(ModuleId, location);
        Write("OSD-BOO-V1.5", 1, sim.Map.ToOfflineMapObject(0));
        // The Avatar HCI's replies animate: given once, kept by Portable Avatar Synthesis.
        Write("OSD-B3O-V1.5", 1, TestAvatar.Datum.Json);
    }

    private void Write(string dataType, int port, string json, int timeoutMs = 10_000)
    {
        var written = api.InputWrite(ModuleId, dataType, port, json, timeoutMs);
        if (written != AifError.OK) throw new InvalidOperationException($"{dataType}#{port} not written to the CAV: {written}");
    }

    // What the passenger says, into the cabin's microphone.
    public void Hears(string passengerAudio) => Write("OSD-BAO-V1.5", 2, passengerAudio);

    // A step: what was sensed and the Responses in; the commands of the frame out.
    public List<(string DataType, string Json)> Step(Simulation.Sensed sensed, IEnumerable<(string DataType, string Json)> responses, int timeoutMs = 60_000)
    {
        foreach (var (dataType, json) in responses) Write(dataType, 1, json);
        foreach (var (dataType, json) in sensed.Messages.Where(m => m.DataType != "OSD-OSA-V1.5")) Write(dataType, 1, json);

        // The AMS's decision on the frame.
        var clock = System.Diagnostics.Stopwatch.StartNew();
        while (true)
        {
            var read = api.OutputRead(ModuleId, AmsTypes.Data, 1, Math.Max(1, timeoutMs - (int)clock.ElapsedMilliseconds));
            if (read.Error != AifError.OK) throw new InvalidOperationException($"no AMS Data for {sensed.FrameMs}: {read.Error}");
            Data = JsonNode.Parse(read.Json!)!;
            if ((string?)Data["DescrMetadata"] is { } what && what.StartsWith("Route Selection Planning. ", StringComparison.Ordinal)) Decisions.Add(what["Route Selection Planning. ".Length..]);
            if (AmsTypes.Ms(Data["AMSDataTime"]) >= sensed.FrameMs) break;
        }
        // The commands of the frame: once the MAS follows a Message, one Wheel Command
        // for each Spatial Data, the Brake and Motor Commands before it.
        var commands = new List<(string, string)>();
        while (true)
        {
            var read = api.OutputRead(ModuleId, MasTypes.WheelCommand, 1, commanding ? 10_000 : 0);
            if (read.Error != AifError.OK) break;
            commanding = true;
            foreach (var type in new[] { MasTypes.BrakeCommand, MasTypes.MotorCommand })
                while (api.OutputRead(ModuleId, type, 1, 0) is { Error: AifError.OK, Json: { } c }) commands.Add((type, c));
            commands.Add((MasTypes.WheelCommand, read.Json!));
            if (MasTypes.Ms(JsonNode.Parse(read.Json!)!["WheelCommandTime"]) >= sensed.FrameMs) break;
            commands.Clear();
        }
        // What the CAV says, and what HCI heard.
        while (api.OutputRead(ModuleId, "OSD-BTO-V1.5", 1, 0) is { Error: AifError.OK, Json: { } t }) Said.Add(MpaiJson.FromJson<BasicTextObject>(t)?.GetText() ?? "");
        while (api.OutputRead(ModuleId, "OSD-BTO-V1.5", 2, 0) is { Error: AifError.OK, Json: { } r }) Recognised.Add(MpaiJson.FromJson<BasicTextObject>(r)?.GetText() ?? "");
        while (api.OutputRead(ModuleId, "PAF-PAV-V1.6", 1, 0) is { Error: AifError.OK, Json: { } sp }) Spoken.Add(MpaiJson.FromJson<PortableAvatar>(sp)?.Speech()?.Data ?? []);
        foreach (var type in new[] { "OSD-IID-V1.5" })
            while (api.OutputRead(ModuleId, type, 1, 0) is { Error: AifError.OK }) { }
        return commands;
    }

    public void Dispose()
    {
        api.StopFlow(ModuleId);
        api.Dispose();
        try { File.Delete(settings); Directory.Delete(location, recursive: true); } catch { }
    }
}

// STEP 4 (M3243 3.4, 3.7): THE CAV AS ONE MODULE, ON THE DRIVE OF PHASE 9. The CAV
// standing at the start of the Route of Phase 8, on the free road, the map's places
// named; the passenger asks, in speech, for Central Station - the Route's end - and,
// answered and the Routes proposed, agrees; arrived, asks whether they have arrived. Judged: the
// Routes to the place proposed; where there are several, the CAV stands until the passenger agrees (one Route: it sets off, W20); no
// collision; the Destination reached; within the speed limit; the arrival told when asked.
// Reported: what HCI heard, what the CAV said and when, what the AMS decided, the drive's steps, a step.
// REWRITTEN 2026-12-03 (N-62) FOR THE DIALOGUE OF DOMAIN KNOWLEDGE (2026-11-28, M3328 3.7): the CAV speaks only when
// spoken to - the language model answers from the Domain Knowledge, and the AMS decides on the Passenger Request - so the
// passenger no longer waits for "Shall we" (the words of the earlier dialogue, which no AIM says now): it agrees when the
// CAV has answered and the AMS has proposed the Routes (its AMS Data say so), and asks "Have we arrived?" once the AMS has
// recorded the arrival. Before, the test waited 300 steps for a "Shall we" that never came, and failed.
[Trait("Group", "Models")]
[Trait("Blocks", "Yes")]
[Collection(Timing.Name)]
public class CaoTests
{
    [SkippableFact]
    [Trait("Duration", "Long")]
    public void Step4OneModule()
    {
        Skip.IfNot(TestModels.Can("yolox_s.onnx"), "yolox_s.onnx cannot be had: the L3 declares it, and Access holds it or cannot obtain it.");
        var result = new Dictionary<string, string>();
        var report = new Dictionary<string, object>();
        var d = Drive(
        [
            new(When.Start, "Please take me to the central station."),
            new(When.Proposed, "Yes, let's go."),
        ], 150, report);
        var sim = d.Sim;
        double? askedAt = d.Spoke.Count > 0 ? d.Spoke[0].At : null, agreedAt = d.Spoke.Count > 1 ? d.Spoke[1].At : null;
        var proposed = d.Decisions.FirstOrDefault(x => x.What.StartsWith("Routes proposed", StringComparison.Ordinal) && x.What.Contains("to W21"));
        result["the passenger's Destination"] = proposed.What is not null && d.Said.Count > 0 && (agreedAt is null || proposed.At <= agreedAt) ? "understood; the Routes to it proposed" : $"not understood: {(proposed.What ?? "no Route proposed")}";
        // ONE ROUTE IS NO CHOICE (RULES.md W20): with one Route to the station the CAV sets off once it has proposed it; with several it stands until the passenger agrees
        var routes = (proposed.What?.Split("to W21").Length ?? 1) - 1;
        result["before the passenger agrees"] = d.MovedAt is { } m && agreedAt is { } a && (routes == 1 ? m >= proposed.At && m < a : routes > 1 && m >= a)
            ? "one Route sets off at once; a choice of Routes waits" : $"{routes} Route(s) proposed at {proposed.At:0.0} s; moved at {d.MovedAt:0.0} s, agreed at {agreedAt:0.0} s";
        result["the drive"] = $"{(sim.Collided ? "collision" : "no collision")}; {(sim.Path.Length - sim.EgoS < 15 ? "Destination reached" : "Destination not reached")}; {(d.OverLimit <= 0.5 ? "within the speed limit" : "above the speed limit")}";
        result["the arrival"] = d.ToldArrivalAt("Central Station") ? "told" :
                                d.ArrivedAt is null ? "not arrived" : $"not told: said \"{d.ArrivalSaid}\"";
        var latencies = d.Latencies.Order().ToList();
        report["heard"] = d.Heard;
        report["said"] = d.Said;
        report["decided"] = d.Decisions.Select(x => $"{x.At:0.0} s: {x.What}").ToList();
        report["the drive"] = $"asked at {askedAt:0.0} s, agreed at {agreedAt:0.0} s, moved at {d.MovedAt:0.0} s, arrived at {d.ArrivedAt:0.0} s, {sim.Path.Length - sim.EgoS:0.0} m from the end; {d.Steps} steps; " +
                              $"a step of the CAV median {latencies[latencies.Count / 2]:0} ms, 95% {latencies[(int)(latencies.Count * 0.95)]:0} ms";
        File.WriteAllText(Path.Combine(Repository.Root, "Test", "Reports", "cav-stage1-cao.json"),
            JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }) + Environment.NewLine);
        Expected.Match("cav-stage1-cao.json", result);
    }

    // WHEN THE PASSENGER SPEAKS (N-62): at the start (the fifth step); or when the CAV has answered the line before (Answered); or when it has, and the AMS has proposed Routes since
    // that line (Proposed); or when the CAV has been driving After seconds (Driving). Never sooner than 2 s after the line before; after 30 s, whatever was waited for has not come:
    // the line is said all the same, and the judgement says what did not come.
    public enum When { Start, Answered, Proposed, Driving }
    private sealed record Line(When When, string Says, double After = 0);

    private sealed record Drove(Simulation Sim, List<string> Said, List<string> Heard, List<(double At, string Says)> Spoke, List<(double At, string What, double Speed)> Decisions,
                                double? MovedAt, double? ArrivedAt, string? ArrivalAnswer, double OverLimit, List<double> Latencies, int Steps, List<(double At, string Says)> SaidAt)
    {
        // THE ARRIVAL TOLD (N-70, night 2026-12-05): the CAV tells the state of the trip unasked, so the arrival is told when, once the AMS has recorded it, the CAV names the
        // place - unasked, or answering "Have we arrived?". Before, only the answer to the question counted, and an announcement said meanwhile was taken for that answer.
        public bool ToldArrivalAt(string place) => ArrivedAt is { } a && SaidAt.Any(x => x.At >= a - 0.05 && x.Says.Contains(place, StringComparison.OrdinalIgnoreCase));
        public string? ArrivalSaid => ArrivedAt is { } a ? string.Join(" / ", SaidAt.Where(x => x.At >= a - 0.05).Select(x => x.Says)) : null;
    }

    // A drive of the CAV as one Module on the free road, the passenger saying the lines in turn; once the AMS has recorded the arrival and every line is said, the passenger asks
    // whether they have arrived ("Where are we?" is, in the CAV-TEC Domain Knowledge, a Synonym of the definition Point of View, and is answered with it). Until the CAV answers that, collides, or maxSeconds pass.
    private static Drove Drive(Line[] lines, double maxSeconds, Dictionary<string, object>? report = null, string arrivedQuestion = "Have we arrived?")
    {
        var map = RoadMap.Grid(3).Named(CavDialogueTests.Places);
        var sim = new Simulation(map, map.FastestRoute("W00", "W21")!, [], seed: 7);
        sim.Mechanical(seed: 9);
        using var cav = new CaoInTheLoop(sim);
        const string voice = "en_GB-alan-medium";
        var said = new List<string>();
        var saidAt = new List<(double At, string Says)>();
        var spoke = new List<(double At, string Says)>();
        var decisions = new List<(double At, string What, double Speed)>();
        var latencies = new List<double>();
        int next = 0, seen = 0, decided = 0, saidBefore = 0, decidedBefore = 0, saidBeforeWhere = 0, steps = 0;
        double lastLine = double.NegativeInfinity, overLimit = 0;
        double? movedAt = null, arrivedAt = null, askedWhere = null;
        string? arrivalAnswer = null;
        IReadOnlyList<(string DataType, string Json)> responses = [];
        for (; sim.Time < maxSeconds && !sim.Collided; steps++)
        {
            if (next < lines.Length && Due(lines[next])) Say(lines[next++].Says);
            else if (next >= lines.Length && arrivedAt is { } arrived && askedWhere is null && sim.Time >= arrived + 2) { Say(arrivedQuestion); askedWhere = sim.Time; saidBeforeWhere = cav.Said.Count; }
            var sensed = sim.Sense();
            var clock = System.Diagnostics.Stopwatch.StartNew();
            var commands = cav.Step(sensed, responses);
            latencies.Add(clock.Elapsed.TotalMilliseconds);
            for (; seen < cav.Said.Count; seen++)
            {
                said.Add($"{sim.Time:0.0} s: {cav.Said[seen]}");
                saidAt.Add((sim.Time, cav.Said[seen]));
                if (askedWhere is not null && seen >= saidBeforeWhere) arrivalAnswer ??= cav.Said[seen];
            }
            for (; decided < cav.Decisions.Count; decided++)
            {
                decisions.Add((sim.Time, cav.Decisions[decided], sim.EgoSpeed));
                if (arrivedAt is null && cav.Decisions[decided].EndsWith(": Arrived", StringComparison.Ordinal)) arrivedAt = sim.Time;
            }
            if (movedAt is null && sim.EgoS > 0.5) movedAt = sim.Time;
            overLimit = Math.Max(overLimit, (double)sensed.Truth["Ego"]!["Speed"]! - (double)sensed.Truth["Ego"]!["SpeedLimit"]!);
            if (arrivalAnswer is not null || (askedWhere is { } w && sim.Time > w + 30)) break;
            sim.Actuate(commands);
            responses = sim.Advance();
        }
        if (report is not null) report["the passenger"] = spoke.Select(x => $"{x.At:0.0} s: {x.Says}").ToList();
        if (report is not null) report["placed at the end"] = $"{cav.Data?["FED"]?["EgoPlacement"]?.ToJsonString()}; {cav.Data?["DescrMetadata"]}; truth: {sim.EgoS:0.0} m of {sim.Path.Length:0.0}, {sim.EgoSpeed:0.00} m/s";
        return new(sim, said, cav.Recognised.ToList(), spoke, decisions, movedAt, arrivedAt, arrivalAnswer, overLimit, latencies, steps, saidAt);

        void Say(string text)
        {
            cav.Hears(HciSpeechTests.Passenger(text, voice));
            spoke.Add((sim.Time, text));
            lastLine = sim.Time; saidBefore = cav.Said.Count; decidedBefore = decisions.Count;
        }
        bool Due(Line l)
        {
            if (l.When == When.Start) return steps >= 5;
            var waited = sim.Time - lastLine;
            if (waited < 2) return false;
            var answered = cav.Said.Count > saidBefore;
            var holds = l.When switch
            {
                When.Answered => answered,
                When.Proposed => answered && decisions.Skip(decidedBefore).Any(x => x.What.StartsWith("Routes proposed", StringComparison.Ordinal)),
                When.Driving => movedAt is { } m && sim.Time >= Math.Max(m, lastLine) + l.After,
                _ => true
            };
            return holds || waited >= 30;
        }
    }

    // STEP 5 (M3243 3.5): THE CAV END TO END, the other cases. A place the map does not
    // have, one named ambiguously, a Route declined - the CAV standing - then another
    // place asked for, agreed, driven to and arrived at; and a Destination changed while
    // driving: the new Route proposed, the CAV driving on, agreed, driven to, arrived at.
    // Judged: each, on what the AMS decided (its AMS Data) and where the CAV went; no collision. Reported: the dialogue, the
    // decisions, the drive. REWRITTEN 2026-12-03 (N-62) for the dialogue of Domain Knowledge, as Step 4: what the CAV
    // answers is the language model's (reported, not judged); what it does is the AMS's (judged).
    [SkippableFact]
    [Trait("Duration", "Long")]
    public void Step5TheOtherCases()
    {
        Skip.IfNot(TestModels.Can("yolox_s.onnx"), "yolox_s.onnx cannot be had: the L3 declares it, and Access holds it or cannot obtain it.");
        var result = new Dictionary<string, string>();
        var report = new Dictionary<string, object>();
        double Hospital(Simulation sim) => sim.Map.Length(sim.Path.Segments[0]) + sim.Map.Length(sim.Path.Segments[1]);
        static bool Proposed(Drove d, string wayPoint, double from, double to) =>
            d.Decisions.Any(x => x.At >= from && x.At < to && x.What.StartsWith("Routes proposed", StringComparison.Ordinal) && x.What.Contains("to " + wayPoint));
        static bool AnyProposed(Drove d, double from, double to) => d.Decisions.Any(x => x.At >= from && x.At < to && x.What.StartsWith("Routes proposed", StringComparison.Ordinal));
        static double At(Drove d, int line) => line < d.Spoke.Count ? d.Spoke[line].At : double.PositiveInfinity;

        // Unknown, ambiguous, declined, then the hospital.
        var d = Drive(
        [
            new(When.Start, "Take me to the airport."),
            new(When.Answered, "Then take me to the station."),
            new(When.Answered, "The North Station."),
            new(When.Proposed, "No, thanks."),
            new(When.Answered, "Take me to the hospital, please."),
            new(When.Proposed, "Yes, let's go."),
        ], 150);
        var sim = d.Sim;
        result["a place the map does not have"] = d.Said.Count > 0 && !AnyProposed(d, At(d, 0), At(d, 1)) ? "answered; no Route proposed" : "a Route proposed, or no answer";
        result["a place named ambiguously"] = !AnyProposed(d, At(d, 1), At(d, 2)) && Proposed(d, "W02", At(d, 2), At(d, 3)) ? "no station chosen until the passenger said which" :
                                              AnyProposed(d, At(d, 1), At(d, 2)) ? "a station chosen by the CAV" : "the station said not proposed";
        // ONE ROUTE IS NO CHOICE (RULES.md W20): with one Route to the station the CAV sets off at once; with several it stands until one is chosen or agreed - here declined, so until the passenger
        // asks for the hospital, to which there may be one Route, driven at once
        var offered = (d.Decisions.FirstOrDefault(x => x.At >= At(d, 2) && x.At < At(d, 3) && x.What.StartsWith("Routes proposed", StringComparison.Ordinal)).What?.Split("to W02").Length ?? 1) - 1;
        result["a Route declined"] = offered == 1 && d.MovedAt is not null || offered > 1 && (d.MovedAt is null || d.MovedAt >= At(d, 4))
            ? "one Route sets off at once; a choice of Routes waits" : $"{offered} Route(s) offered; moved at {d.MovedAt:0.0} s";
        result["then the hospital"] = Proposed(d, "W20", At(d, 4), At(d, 5) + 1) && d.ArrivedAt is not null && !sim.Collided && Math.Abs(sim.EgoS - Hospital(sim)) < 15
                                      && d.ToldArrivalAt("Hospital")
            ? "driven to, arrived at, the arrival told" : $"{(sim.Collided ? "collision" : "no collision")}; {sim.EgoS - Hospital(sim):0.0} m from it; after the arrival said \"{d.ArrivalSaid}\"";
        report["unknown, ambiguous, declined, the hospital"] = new { passenger = d.Spoke.Select(x => $"{x.At:0.0} s: {x.Says}"), heard = d.Heard, said = d.Said, decided = d.Decisions.Select(x => $"{x.At:0.0} s: {x.What}"),
                                                                     drive = $"moved at {d.MovedAt:0.0} s, arrived at {d.ArrivedAt:0.0} s, {sim.EgoS - Hospital(sim):0.0} m from the hospital" };

        // Changed while driving.
        d = Drive(
        [
            new(When.Start, "Take me to the central station."),
            new(When.Proposed, "Yes."),
            new(When.Driving, "Actually, take me to the hospital instead.", After: 15),
            new(When.Proposed, "Yes, go."),
        ], 150);
        sim = d.Sim;
        var changed = d.Decisions.FirstOrDefault(x => x.At >= At(d, 2) && x.What.StartsWith("Routes proposed", StringComparison.Ordinal) && x.What.Contains("to W20"));
        result["a Destination changed while driving"] = changed.What is not null && d.MovedAt is { } moved && changed.At > moved + 5 && changed.Speed > 1 && d.ArrivedAt is not null && !sim.Collided && Math.Abs(sim.EgoS - Hospital(sim)) < 15
            ? "the new Route proposed, the CAV driving on; agreed, driven to, arrived at" : $"{changed.What ?? "not proposed"} at {changed.At:0.0} s, {changed.Speed:0.0} m/s; {(sim.Collided ? "collision" : "no collision")}; {sim.EgoS - Hospital(sim):0.0} m from the hospital";
        report["changed while driving"] = new { passenger = d.Spoke.Select(x => $"{x.At:0.0} s: {x.Says}"), heard = d.Heard, said = d.Said, decided = d.Decisions.Select(x => $"{x.At:0.0} s: {x.What}"),
                                                drive = $"moved at {d.MovedAt:0.0} s, the new Route proposed at {changed.At:0.0} s, arrived at {d.ArrivedAt:0.0} s, {sim.EgoS - Hospital(sim):0.0} m from the hospital" };

        File.WriteAllText(Path.Combine(Repository.Root, "Test", "Reports", "cav-stage1-cao-cases.json"),
            JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }) + Environment.NewLine);
        Expected.Match("cav-stage1-cao-cases.json", result);
    }

    // STEP 5 (M3243 3.6; the author: both CAOs, A drives): THE TWO CAVs OF PHASE 10,
    // EACH A CAO. On the first straight of the Route, a vehicle stopped in the lane at
    // 200 m; CAV A standing 30 m ahead of CAV B, in the same lane. Each a whole CAO -
    // HCI, the ESS with the detector, the AMS, the MAS - in a simulation of its own:
    // A's with the stopped vehicle; B's with it and with A, placed at each step where
    // A's simulation has it. Both admitted by Turin, their External Ports joined in
    // range; each passenger asks for Central Station and agrees. A drives itself and
    // stops behind the stopped vehicle; B, behind A, cannot see it. Judged: B places
    // the stopped vehicle, from A's report, where it is; what B received signed and
    // verified, none refused; no collision. Reported: when B placed it, where each
    // stopped, the Messages exchanged.
    [SkippableFact]
    [Trait("Duration", "Long")]
    public async Task Step5TwoCaos()
    {
        Skip.IfNot(TestModels.Can("yolox_s.onnx"), "yolox_s.onnx cannot be had: the L3 declares it, and Access holds it or cannot obtain it.");
        const double StoppedAt = RemoteStage1Tests.StoppedAt, AStart = RemoteStage1Tests.AStart;
        var result = new Dictionary<string, string>();
        var map = RoadMap.Grid(3).Named(CavDialogueTests.Places);
        var route = map.FastestRoute("W00", "W21")!;
        var simA = new Simulation(map, route, [new ScenarioVehicle("stopped", 0, StoppedAt, [(0, 0.0)], CameraRenderer.DarkRed)], seed: 7);
        simA.StartAt(AStart);
        simA.Mechanical(seed: 9);
        var simB = new Simulation(map, route,
            [new ScenarioVehicle("A", 0, AStart, [(0, 0.0)], CameraRenderer.Silver), new ScenarioVehicle("stopped", 0, StoppedAt, [(0, 0.0)], CameraRenderer.DarkRed)], seed: 8);
        simB.Mechanical(seed: 10);
        using var a = new CaoInTheLoop(simA, "CAV-A");
        using var b = new CaoInTheLoop(simB, "CAV-B");

        var turin = new AIF.Trust.TrustAuthority("Turin");
        var port = 45000 + Environment.ProcessId % 1000;
        var discoveries = new List<AIF.Channels.UdpDiscovery>();
        AIF.Channels.ExternalHub? hubB = null;
        foreach (var (id, cav) in new[] { ("CAV-A", a), ("CAV-B", b) })
        {
            var trust = new AIF.Controller.CityTrust(turin, turin.Admit(id));
            var discovery = new AIF.Channels.UdpDiscovery(port);
            discoveries.Add(discovery);
            var hub = cav.Api.StartExternal(cav.ModuleId, new AIF.Channels.ExternalHub.Options
            {
                ControllerId = id, ModuleType = "CAV-CAO-V2.0", Discovery = discovery, Admission = trust.Admission,
                InRange = _ => Math.Abs(simA.EgoS - simB.EgoS) <= 300
            }, trust.Sign, trust.Verify);
            if (id == "CAV-B") hubB = hub;
        }
        var clock = System.Diagnostics.Stopwatch.StartNew();
        while (hubB!.Linked.Count == 0 && clock.ElapsedMilliseconds < 5000) await Task.Delay(20);

        const string voice = "en_GB-alan-medium";
        var agreed = new HashSet<string>();
        var askedAt = double.PositiveInfinity;
        double? placedAt = null, placedError = null, seenAt = null;
        IReadOnlyList<(string DataType, string Json)> respA = [], respB = [];
        var steps = 0;
        for (; steps < 900 && !simA.Collided && !simB.Collided; steps++)
        {
            if (steps == 5)
            {
                foreach (var cav in new[] { a, b }) cav.Hears(HciSpeechTests.Passenger("Please take me to the central station.", voice));
                askedAt = simA.Time;
            }
            simB.Place("A", simA.EgoS, simA.EgoSpeed);
            var sensedA = simA.Sense();
            var sensedB = simB.Sense();
            var cmdA = a.Step(sensedA, respA);
            var cmdB = b.Step(sensedB, respB);
            // Each passenger agrees when its CAV has answered and its AMS has proposed the Routes (N-62: the dialogue of Domain Knowledge; no "Shall we" is said now) - or 30 s after asking.
            foreach (var (name, cav) in new[] { ("A", a), ("B", b) })
                if (!agreed.Contains(name) && steps > 5 && simA.Time >= askedAt + 2
                    && ((cav.Said.Count > 0 && cav.Decisions.Any(x => x.StartsWith("Routes proposed", StringComparison.Ordinal))) || simA.Time >= askedAt + 30))
                { cav.Hears(HciSpeechTests.Passenger("Yes, let's go.", voice)); agreed.Add(name); }

            // B's map: a Remote object in its lane, where the stopped vehicle is.
            var stopped = simB.Around().First(x => x.Id == "stopped");
            if (placedAt is null && b.Data?["FED"]?["FullEnvironmentObjects"] is JsonArray objects)
                foreach (var o in objects)
                {
                    if ((string?)o?["Source"] != "Remote" || (int?)o["Placement"]?["Lane"] != 0) continue;
                    if (EssJson.Vector(o["BasicEnvironmentObject"]?["SpatialAttitude"]?["Position"]?["CartPosition"]) is not { } p) continue;
                    if (Math.Abs(p.X - stopped.Ahead) > 10) continue;
                    placedAt = simB.Time; placedError = p.X - stopped.Ahead;
                }
            if (seenAt is null && stopped.Ahead < 90 && simB.Around().All(x => x.Id == "stopped" || x.Lane != 0 || x.Ahead > stopped.Ahead)) seenAt = simB.Time;

            simA.Actuate(cmdA);
            simB.Actuate(cmdB);
            respA = simA.Advance();
            respB = simB.Advance();
            if (agreed.Count == 2 && simA.Time > 15 && simA.EgoSpeed < 0.05 && simB.EgoSpeed < 0.05) break;
        }
        var gapA = StoppedAt - simA.EgoS - Simulation.VehicleLength;
        var gapB = simA.EgoS - simB.EgoS - Simulation.VehicleLength;
        result["the stopped vehicle, from A's report"] = placedAt is not null && (seenAt is null || placedAt < seenAt - 1)
            ? "placed where it is before B's camera could see it" : placedAt is null ? "not placed" : "placed only when B could see it";
        result["what B received"] = hubB.Received > 0 && hubB.Refused == 0 ? "signed by A, verified, none refused" : $"{hubB.Received} received, {hubB.Refused} refused";
        result["the drive"] = !simA.Collided && !simB.Collided && agreed.Count == 2 && simA.EgoS > AStart + 50 ? "both drove; no collision" : $"{(simA.Collided || simB.Collided ? "collision" : "no collision")}; agreed {agreed.Count}";
        var report = new Dictionary<string, string>
        {
            ["the stopped vehicle"] = $"placed by B at {placedAt:0.0} s, {placedError:0.0} m from where it is; B's camera could see it at {(seenAt is { } v ? v.ToString("0.0") + " s" : "no time: A hid it")}",
            ["where they stopped"] = $"A {gapA:0.0} m behind the stopped vehicle, B {gapB:0.0} m behind A, at {simA.Time:0.0} s; {steps} steps",
            ["the exchange"] = $"B received {hubB.Received} Messages, refused {hubB.Refused}"
        };
        foreach (var d in discoveries) await d.DisposeAsync();
        File.WriteAllText(Path.Combine(Repository.Root, "Test", "Reports", "cav-stage1-two-caos.json"),
            JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }) + Environment.NewLine);
        Expected.Match("cav-stage1-two-caos.json", result);
    }
}
