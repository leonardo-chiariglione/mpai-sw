using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading.Tasks;

using AIF.Controller;

namespace Mpai.Pgm;

// PGM-PLN-V1.0 - Planning. Composes the Workflow that reaches a Goal of the Entity State of who gave the order, from the State, the Rules and the Rights; its knowledge of the Actions,
// of the space and of the others is its own data (the setting Planning.Knowledge). It performs no Process Action: it composes, and others agree and execute.
public sealed class PlnAim : PgmAim
{
    public const string KnowledgeSetting = "Planning.Knowledge";
    // INTERACTION HISTORY (2026-12-26): what the human taught and the A-User learned is history, not knowledge of the domain. Where one is kept, Planning reads it before it plans.
    public bool KeepsHistory { get; init; }
    private readonly string _historyIn, _historyOut;
    private string? _recalling;
    private List<JsonObject>? _taught;
    public const string AucPln = "PGM-UCN-V1.0", BknPln = "PGM-KPL-V1.0", Domain = "PGM-DOM-V1.0";
    private const string Mmm = "https://ontologies.mpai.community/MMM4/V3.0/mmm#";
    public const string At = Mmm + "at", OpenState = Mmm + "openState", Serves = Mmm + "serves";
    // The front door of a home: the place it leads into and the place in front of it.
    public const string LeadsInto = Mmm + "leadsInto", LeadsOutTo = Mmm + "leadsOutTo";
    // The context a place or an Item is in: a Doorway within the Room, a Room within the M-Instance.
    public const string Within = Mmm + "within", PlaceOf = Mmm + "placeOf";
    public const string AwayFrom = Mmm + "awayFrom";     // the one served is not in that home: nothing that sounds there is heard

    private readonly string _goalIn, _stateIn, _rulesIn, _rightsIn, _obstacleIn, _execIn, _onqIn, _auc, _workflow, _nun, _onqOut, _aucOut;
    private readonly Planning _planner;
    private JsonObject? _goal, _state, _act, _relations;
    private JsonArray? _propositions;
    private readonly string _actIn, _propositionsIn, _relationsIn;
    public string? MotionProcess { get; init; }
    public JsonObject? Rules { get; private set; }
    public JsonObject? Rights { get; private set; }
    public JsonObject? Obstacle { get; private set; }

    public PlnAim(string instanceId, AimPortReader ports, string knowledge) : base(instanceId, ports)
    {
        _planner = new Planning(knowledge);
        _goalIn = In("MMC-EST-V2.5"); _stateIn = In("MMC-STT-V2.5"); _rulesIn = In("MMM-RUL-V3.0"); _rightsIn = In("MMM-RGT-V3.0"); _obstacleIn = In("OSD-BTO-V1.5");
        _execIn = In("MMC-EXR-V2.5"); _onqIn = In("MMC-ONQ-V2.5"); _auc = In(Auc.Pln);
        _workflow = Out("MMC-WKF-V2.5"); _nun = Out("OSD-BTO-V1.5"); _onqOut = Out("MMC-ONQ-V2.5"); _aucOut = Out(Auc.Pln);
        _historyIn = In("PGM-IHI-V1.0"); _historyOut = Out("PGM-IHI-V1.0");
        _actIn = In(Understanding.ActType); _propositionsIn = In(Understanding.PropositionType); _relationsIn = In(Understanding.RelationType);
    }

    public override Task<Message> ProcessAsync(Message message)
    {
        var outputs = new List<(string, JsonNode?)>();
        if (Read(message, _auc) is { } rq && Auc.IsRequest(rq))
        {
            if ((string?)rq["Instruction"] == "STP") (_goal, _recalling, _taught, _act, _propositions, _relations) = (null, null, null, null, null, null);
            outputs.Add((_aucOut, Auc.Status(rq)));
        }
        if (Read(message, _goalIn) is { } state_ && state_["Goals"] is JsonArray { Count: > 0 } goals && goals[0] is JsonObject goal) _goal = (JsonObject)goal.DeepClone();
        // A ride request (PGM-HCI) needs no planning and no State: it is one message to the Autonomous Motion Subsystem.
        if (_goal is not null && MotionProcess is not null && (string?)_goal["DescrMetadata"] is { } told && told.StartsWith(Ride.Mark, StringComparison.Ordinal))
        {
            var send = new JsonObject { ["Header"] = "MMC-WKF-V2.5" };
            Session.Of(_goal).Stamp(send);
            send["WorkflowID"] = NewId("wkf"); send["WorkflowTime"] = Time(); send["GoalID"] = (string?)_goal["GoalID"] ?? ""; send["ProcessID"] = "HCI";
            send["Rights"] = new JsonArray($"MM-Send \"{MotionProcess}\"");
            send["WDL"] = Ride.Wdl(MotionProcess, told[Ride.Mark.Length..]);
            _goal = null;
            outputs.Add((_workflow, send));
        }
        // what Interpretation in Context understood of the sentence: a new Dialogue Act takes the place of all of the previous one
        if (Read(message, _actIn) is { } act) { _act = act; _propositions = null; _relations = null; }
        if (message.Ports.TryGetValue(_propositionsIn, out var said) && JsonNode.Parse(said) is JsonArray propositions) _propositions = propositions;
        if (Read(message, _relationsIn) is { } relations) _relations = relations;
        if (Read(message, _stateIn) is { } state) _state = state;
        if (Read(message, _rulesIn) is { } rules) Rules = rules;
        if (Read(message, _rightsIn) is { } rights) Rights = rights;
        if (Read(message, _obstacleIn) is { } obstacle) Obstacle = obstacle;

        if (AIF.Controller.TurnTrace.Enabled) Console.WriteLine($"DIAGPLN goal={_goal is not null} state={_state is not null}");
        if (_recalling is not null && Read(message, _historyIn) is { } history && (string?)history["Mode"] == "RS" && (string?)history["RequestID"] == _recalling)
        {
            _recalling = null;
            _taught = (history["Items"] as JsonArray ?? []).SelectMany(i => i?["Content"]?["Taught"] as JsonArray ?? []).OfType<JsonObject>().Select(t => (JsonObject)t.DeepClone()).ToList();
        }
        if (_goal is not null && _state is not null && KeepsHistory && _taught is null)
        {
            if (_recalling is null) outputs.Add((_historyOut, HistoryRequest(Session.Of(_goal))));
        }
        else if (_goal is not null && _state is not null)
        {
            var (facts, me, human) = PlnAim.Facts(_state);
            Taught(facts, _taught ?? []);
            var session = Session.Of(_goal);
            if (Understood(_goal) is { } why)
            {
                outputs.Add((_nun, Text(why)));
                _goal = null; _taught = null;
                return Done(Give(message, outputs));
            }
            var planned = me is null ? new Planning.Result(null, "I do not know where I am", false, [], []) : _planner.Plan(_goal, facts, me, human ?? "my H-User");
            if (AIF.Controller.TurnTrace.Enabled) Console.WriteLine($"DIAGPLN planned workflow={(planned.Workflow is null ? "none" : "yes")} reason=[{planned.Reason}] me=[{me}] human=[{human}] facts={facts.Count()}");
            if (planned.Workflow is not null && (string?)_goal["Language"] is null or "en" && AlreadyThere(_goal, planned.Lines, facts, me!) is { } there)
                outputs.Add((_nun, Text(there)));
            else if (planned.Workflow is null)
            {
                var sought = string.Join(", ", (_goal["Objectives"] as JsonArray ?? []).Select(o => (string?)o?["Description"]).Where(d => d is { Length: > 0 }));
                outputs.Add((_nun, Text((planned.Reason ?? "no Workflow reaches the Goal").TrimEnd('.') + ": " + sought)));
            }
            else
            {
                var workflow = new JsonObject { ["Header"] = "MMC-WKF-V2.5" };
                session.Stamp(workflow);
                workflow["WorkflowID"] = NewId("wkf"); workflow["WorkflowTime"] = Time(); workflow["GoalID"] = (string?)_goal["GoalID"] ?? ""; workflow["ProcessID"] = me;
                workflow["Rights"] = new JsonArray(planned.Rights.Select(r => (JsonNode)r).ToArray());
                workflow["WDL"] = planned.Workflow;
                workflow["DescrMetadata"] = string.Join("\n", planned.Lines);
                if ((string?)_goal["Language"] is { } language) workflow["Language"] = language;
                if ((string?)_goal["ReadBack"] is { } readBack) workflow["ReadBack"] = readBack;
                outputs.Add((_workflow, workflow));
            }
            _goal = null;
            _taught = null;
        }
        return Done(Give(message, outputs));
    }

    // What the Dialogue Act and the Semantic Relations say of the Goal (PGM-PLN): no Workflow for what was no order, none when the sentence has a condition the Goal does not carry (no When
    // and no If). The Goal is not modified. Returns why nothing can be planned, or null.
    private string? Understood(JsonObject goal)
    {
        var sentence = Understanding.SentenceOf(_act);
        if (Understanding.FunctionOf(_act) is { } function && function is not ("instruct" or "request" or "confirm" or "disconfirm"))
            return "What you said was not an order, so I have done nothing: " + sentence;
        var conditional = (_relations?["Relations"] as JsonArray ?? []).OfType<JsonObject>().Any(r => (string?)r["type"] == Understanding.Condition);
        if (conditional && !(goal["Objectives"] as JsonArray ?? []).OfType<JsonObject>().Any(o => o["When"] is not null || o["If"] is not null || o["Until"] is not null))
            return "I cannot yet check that condition, so I have done nothing: " + sentence;
        return null;
    }

    private JsonObject HistoryRequest(Session session)
    {
        var q = new JsonObject { ["Header"] = "PGM-IHI-V1.0", ["Mode"] = "RQ" };
        session.Stamp(q);
        q["SourceAIM"] = "PGM-PLN-V1.0"; q["Subject"] = "user";
        q["ExchangeID"] = _recalling = NewId("ihi"); q["ExchangeTime"] = Time();
        q["Read"] = new JsonArray(new JsonObject { ["Category"] = "Turns" });
        return q;
    }

    // What was taught takes the place of what Planning would assume. The latest lesson that says where the bell is, or where ringing is done from, says where the bell is rung.
    private static void Taught(List<string[]> facts, List<JsonObject> statements)
    {
        var (hall, doorstep) = (facts.FirstOrDefault(f => f[0] == "hall")?[1], facts.FirstOrDefault(f => f[0] == "doorstep")?[1]);
        if (hall is null || doorstep is null) return;
        var at = statements.Where(s => ((string?)s["Subject"], (string?)s["Relation"]) is ("Doorbell", "isAt") or ("RingTheBell", "doneFrom"))
            .Select(s => (string?)s["Object"] switch { "Doorstep" or "Outside" => doorstep, "EntranceHall" or "Inside" => hall, _ => null }).LastOrDefault(p => p is not null);
        if (at is null) return;
        facts.RemoveAll(f => f[0] == "bellAt");
        facts.Add(["bellAt", at, hall]);
    }

    // ALREADY THERE (2026-12-26, the user: "i expected it to say it wasd there"; "you say pete, but you mean any User"): an order to go to a place in which the A-User's Persona is,
    // as Domain Access says (the Persona within the M-Location, directly or through what holds it), is answered at once: there is nothing to ask a yes for.
    public static string? AlreadyThere(JsonObject goal, IReadOnlyList<string> lines, IEnumerable<string[]> facts, string me)
    {
        if (goal["Objectives"] is not JsonArray { Count: 1 } || lines.Count == 0) return null;
        var last = System.Text.RegularExpressions.Regex.Match(lines[^1], "MM-(Animate|Move) At \"([^\"]+)\"");
        if (!last.Success) return null;
        var target = last.Groups[2].Value;
        var within = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var f in facts) if (f[0] == "within") within[f[1]] = f[2];
        var at = within.Keys.FirstOrDefault(k => k.StartsWith(me + "-", StringComparison.Ordinal) && k.EndsWith("Persona", StringComparison.Ordinal));
        for (var i = 0; at is not null && i < 8; i++, at = within.GetValueOrDefault(at))
            if (at == target)
            {
                var name = ReadbackAim.Describe(lines[^1]);
                name = name.StartsWith("go to ", StringComparison.Ordinal) ? name[6..] : target;
                return $"I am already {(name.StartsWith("the door", StringComparison.Ordinal) ? "at" : "in")} {name}.";
            }
        return null;
    }

    public const string ByDoor = "-ByDoor";      // the place by the door, inside: the id of the room behind the door and this

    public static (List<string[]> Facts, string? Me, string? Human) Facts(JsonObject? state)
    {
        var facts = new List<string[]>();
        string? me = null, human = null, door = null, hall = null, doorstep = null;
        foreach (var relation in (state?["Relations"] as JsonArray ?? []).OfType<JsonObject>().Select(r => r["Relation"]).OfType<JsonObject>())
        {
            var (subject, kind, value) = ((string?)relation["Subject"] ?? "", (string?)relation["Relation"], (string?)relation["Object"] ?? "");
            if (kind == At) facts.Add(["at", subject, value]);
            else if (kind == OpenState && value == "Open") facts.Add(["open", subject]);
            else if (kind == Within) facts.Add(["within", subject, value]);
            else if (kind == PlaceOf) facts.Add(["placeOf", subject, value]);
            else if (kind == AwayFrom) facts.Add(["away", subject, value]);
            else if (kind == Serves) { me = subject; human = value; }
            else if (kind == LeadsInto) (door, hall) = (subject, value);
            else if (kind == LeadsOutTo) (door, doorstep) = (subject, value);
            // ANY OTHER RELATION OF AN ONTOLOGY is a fact under its own name (2026-12-18): aboard(Leo, MyCav), stopped(MyCav), doorOpen(MyCav) - what the Actions of the ontology need and change.
            else if (kind is not null && kind.LastIndexOf('#') is > 0 and var hash && hash < kind.Length - 1)
                facts.Add(value.Length > 0 ? [kind[(hash + 1)..], subject, value] : [kind[(hash + 1)..], subject]);
        }
        if (door is not null && hall is not null && doorstep is not null)
        {
            facts.AddRange([["frontDoor", door], ["hall", hall], ["doorstep", doorstep],
                ["connects", door, hall, doorstep], ["connects", door, doorstep, hall], ["reaches", hall, door], ["reaches", doorstep, door],
                ["inside", hall, "Home"], ["outsideOf", doorstep, "Home"], ["inFrontOf", doorstep, door], ["bellAt", doorstep, hall]]);
            // THE PLACE BY THE DOOR, INSIDE (2026-12-18, "walk to the door"): on this side of the door, in the room behind it; reached by walking in the room, through no door
            var by = hall + ByDoor;
            facts.AddRange([["byDoor", by, door], ["connects", "Beside-" + door, hall, by], ["connects", "Beside-" + door, by, hall], ["open", "Beside-" + door], ["reaches", by, door]]);
        }
        return (facts, me, human);
    }
}
