using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading.Tasks;

using AIF.Controller;

namespace Mpai.Pgm;

// PGM-AUC-V1.0 - A-User Control. Takes the Human Command and drives the partners of the A-User with Requests (Mode RQ), taking their Responses (Mode RS):
//   Human Command RQ -> CXT Request -> CXT Response -> PRC Request -> PRC Response -> BKN Request -> BKN Response (the Final Response goes from BKN to AUF, not here)
//   -> Human Command Response (as soon as it has decided) + AUF Request -> the Portable Avatar and the Process Actions of AUF, which it authorises (or stops).
// An authorised Portable Avatar goes on (to Portable Avatar Demultiplexing, then to the Units); an authorised Process Action is requested of the M-Instance (Process Action Request),
// whose Process Action Response it takes. Nothing else leaves it.
//
// AN ORDER (PGM-AUA 4.4): Basic Knowledge translates it into a Goal; A-User Control sends Planning its limits (AUC-PLN), keeps the Workflow Planning composes, has it said back,
// and gives it at the Workflow output when the H-User accepts. A step of the Workflow that needs a Process Action asks for it (the Process Actions input, PortNumber 2): A-User
// Control agrees, and the Request appears at the Process Action Request output with the identifier asked, or refuses with the same identifier and an error.
//
// In this slice A-User Control authorises everything that arrives, except when the Human Command is of a kind that stops (pause, terminate): then it stops the Process Actions
// and the Portable Avatar. The partners DAC, USR, PAL and AUS (history) are not asked by A-User Control in this slice; the partners ask each other.
public sealed class AucAim : PgmAim
{
    private readonly string _ahmIn;
    private readonly string _humanIn, _paResponse, _paIn, _cxtIn, _prcIn, _bknIn, _dacIn, _usrIn, _palIn, _aufIn, _ausIn;
    private readonly string _action, _paRequest, _cxtOut, _prcOut, _bknOut, _dacOut, _usrOut, _palOut, _aufOut, _humanOut, _ausOut;

    // THE DIALOGUE OF THE H-A USER DIALOGUE ARCHITECTURE (PGM-UDA): A-User Control directs Translation, Planning, State Generation, Read-back & Acceptance, Execution and the Harmoniser with
    // a Request each and takes the Response (the status) of each. It gives Planning and the Harmoniser the Rules and the Rights, relays the Response of the M-Instance to a Process Action to
    // the Harmoniser and tells State Generation and Planning of the Workflow's run (the Exec Report). The Rights are not its own to change: they come to it through the Rights Change
    // Process Action.
    public static readonly string[] Dialogue = [Auc.Trl, Auc.Pln, Auc.Stg, Auc.Rba, Auc.Exe, Auc.Hrm];
    private readonly Dictionary<string, (string In, string Out)> _dialogue = new(StringComparer.Ordinal);
    private readonly string _rulesOut, _rightsOut, _reportIn, _execOut, _personaOut, _attitudeIn;
    // The Spatial Attitude of the A-User's own Persona, as the User Agent acquires it from the M-Instance and offers it at the boundary (2026-12-21): the Point of View of the Context and the
    // Spatial Output of what A-User Formation forms.
    private JsonNode? _attitude;
    public List<JsonObject> Statuses { get; } = new();         // the Responses of the dialogue AIMs taken, in order
    public JsonObject? HarmonisationReport { get; private set; }

    private JsonObject? _command;
    private bool _authorised = true;
    private readonly string _plnIn, _asked, _eventIn, _plnOut, _workflowOut;
    private JsonObject? _proposed;                                            // the Workflow said to the H-User and not yet accepted
    private readonly HashSet<string> _needed = new(StringComparer.Ordinal);   // the Process Actions the accepted Workflows need
    public const string WorkflowReady = "Workflow: ready", WorkflowNone = "Workflow: none: ", WorkflowAccepted = "Workflow: accepted", WorkflowRefused = "Workflow: refused", Plan = "Plan";

    // A PENDING GOAL (M3313 2): a command to be done when something happens. Basic Knowledge understood it with a Condition (in the Constraints of GoalUnderstood);
    // A-User Control keeps it, asks Context Description to report the event, and when it is reported asks Basic Knowledge again, the Condition held.
    public JsonObject? PendingGoal { get; private set; }
    private string _bknResponseId = "", _watchId = "";

    // THE PROCESS ACTIONS IN ORDER (M3313 4). The Process Actions of a formation are requested of the M-Instance one at a time: the next when the M-Instance has answered the
    // previous one (the Persona has reached the place before the door opens). The Portable Avatar of the same formation waits until they are all done (the Persona says
    // "welcome" when the door is open).
    private readonly Queue<(string Kind, JsonObject PA, JsonObject? Avatar)> _toRequest = new();
    private string? _awaiting, _awaitingId;   // the Process Action requested and not yet answered, and the ID of its Request: only the Response to it is taken
    private JsonObject? _avatar;          // the Portable Avatar formed last, not yet requested
    private bool _formingMotion, _actionsArrived, _speakAfter, _conditionHeld;
    private string _bknHeldId = "";
    public List<string> Requested { get; } = new();
    public bool SpeechToCome => _speakAfter;
    // What was taken already: a Datum that reaches A-User Control again (by its ID) is not acted on twice.
    private readonly HashSet<string> _taken = new(StringComparer.Ordinal);
    private bool Fresh(string? id) => id is null || _taken.Add(id);
    public List<string> Trace { get; } = new();   // what A-User Control decided, in order (for a report)

    // THE PERSONA IS ANIMATED (M3313). Every Portable Avatar of A-User Formation is the Stream with which A-User Control requests MM-Animate of its Persona (setting
    // Persona.ItemId): the walk to a place (the MM-Animate of the Final Response, At the M-Location) and the speech with its gestures. A Persona is not moved with MM-Move.
    public string Persona { get; init; } = "a-user-persona";

    // What the Controller of the test (or the Module) may ask: how the command ended.
    public string Outcome { get; private set; } = "";

    // THE COMMUNICATIVE FUNCTIONS (M3308 3.5). The Level wanted (setting Auc.FunctionLevel, 1 by default) and the Functions allowed (all of the closed list by default); A-User Control
    // never requests a Level above the one Basic Knowledge declared (LevelDeclared of its AUC-BKN Response). What it learnt: Basic Knowledge's FunctionsOutcome and, from
    // A-User Formation, the status of each function.
    public const string LevelSetting = "Auc.FunctionLevel";
    public int FunctionLevel { get; set; } = 1;
    public string[] FunctionsAllowed { get; set; } = Communicative.Functions;
    public int? BknLevelDeclared { get; set; }
    public int LevelRequested { get; private set; }
    public JsonObject? FunctionsOutcome { get; private set; }
    public JsonArray? FunctionStatus { get; private set; }

    // WHAT BECAME OF EACH PROCESS ACTION, in the Private Storage of this AIM (PGM Architecture 13.1: A-User Control holds the central control of the Module's Storage).
    public AIF.SharedStorage.ISharedStorage? Records { get; set; }

    private void Record(string id, JsonObject answer)
    {
        try { Records?.MPAI_AIFM_SharedStorage_Put($"actions/{Uri.EscapeDataString(id)}.json", System.Text.Encoding.UTF8.GetBytes(answer.ToJsonString())); }
        catch (Exception e) { Console.WriteLine($"A-User Control: the outcome of {id} was not recorded: {e.Message}"); }
    }

    public AucAim(string instanceId, AimPortReader ports) : base(instanceId, ports)
    {
        _humanIn = In("PGM-HCM-V1.0"); _paResponse = In("MMM-PAC-V3.0"); _paIn = In("MMM-PAT-V3.0"); _ahmIn = In("PGM-AHM-V1.0");
        _cxtIn = In(Auc.Cxt); _prcIn = In(Auc.Prc); _bknIn = In(Auc.Bkn); _dacIn = In(Auc.Dac); _usrIn = In(Auc.Usr); _palIn = In(Auc.Pal); _aufIn = In(Auc.Auf); _ausIn = In(Auc.Aus);
        _action = Out("MMM-ACT-V3.0"); _paRequest = Out("MMM-PAC-V3.0");
        _cxtOut = Out(Auc.Cxt); _prcOut = Out(Auc.Prc); _bknOut = Out(Auc.Bkn); _dacOut = Out(Auc.Dac); _usrOut = Out(Auc.Usr); _palOut = Out(Auc.Pal); _aufOut = Out(Auc.Auf);
        _humanOut = Out("PGM-HCM-V1.0"); _ausOut = Out(Auc.Aus);
        _plnIn = In("PGM-UCN-V1.0"); _eventIn = In("MMM-EVT-V3.0"); _asked = In("MMM-PAT-V3.0", 2);
        _plnOut = Out("PGM-UCN-V1.0"); _workflowOut = Out("MMC-WKF-V2.5");
        _rulesOut = Out("MMM-RUL-V3.0"); _rightsOut = Out("MMM-RGT-V3.0"); _reportIn = In("PGM-HRP-V1.0"); _execOut = Out("MMC-EXR-V2.5"); _personaOut = Out("MMM-PAC-V3.0", 2); _attitudeIn = In("OSD-OSA-V1.5");
        // the directives to and the statuses of the dialogue AIMs (Translation, Planning, State Generation, Read-back & Acceptance, Execution) and of the Harmoniser
        foreach (var code in Dialogue) _dialogue[code] = (In(code), Out(code));
    }

    // What A-User Formation forms, with the Spatial Output taken from the Persona's own Spatial Attitude when the User Agent has given it.
    private JsonObject Formation(JsonObject control)
    {
        if (_attitude is not null) control["SpatialOutput"] = _attitude.DeepClone();
        return control;
    }

    // The Response to a Process Action Request.
    private void Answered(JsonObject paResponse, List<(string, JsonNode?)> outputs)
    {
        var ack = paResponse["PAStatus"] is JsonArray st && st.Any(s => s is JsonObject o && o.ContainsKey("Ack"));
        var own = _awaitingId is not null && (string?)paResponse["ProcessActionID"] == _awaitingId;
        if (own)
        {
            Record(_awaitingId!, paResponse);
            _awaitingId = null;
            Outcome = ack ? "done" : "failed";
            _awaiting = null;
            if (!ack) { _toRequest.Clear(); _speakAfter = false; }
            else RequestNext(outputs);
        }
        var relayed = (JsonObject)paResponse.DeepClone(); relayed["Header"] = "MMM-PAC-V3.0";
        outputs.Add((_personaOut, relayed));
        var done = own && ack && _toRequest.Count == 0 && _awaitingId is null;
        outputs.Add((_execOut, ExecReport(Session.Of(paResponse), relayed, ack ? (done ? "completed" : null) : "failed")));
    }

    public override Task<Message> ProcessAsync(Message message)
    {
        var outputs = new List<(string, JsonNode?)>();

        if (Read(message, _attitudeIn) is { } attitude) _attitude = attitude.DeepClone();

        if (Read(message, _humanIn) is { } hc && (string?)hc["Mode"] == "RQ")
        {
            _command = hc;
            var stops = (string?)hc["CommandType"] is "pause" or "terminate" or "override";
            _authorised = !stops;
            var session = Session.Of(hc);
            if (stops) _needed.Clear();
            DirectDialogue(outputs, session, stops);
            var answer = _proposed is null ? null : OrderGoal.Answer(Command("CommandIntent") ?? "");
            if (answer is { } accepted && _proposed is not null)
            {
                if (accepted)
                {
                    foreach (var right in _proposed["Rights"] as JsonArray ?? []) _needed.Add(Kind((string)right!));
                    outputs.Add((_workflowOut, _proposed));
                }
                _proposed = null;
                outputs.Add((_bknOut, Wording(session, accepted ? WorkflowAccepted : WorkflowRefused)));
                return Done(Give(message, Merge(outputs)));
            }
            _proposed = null;
            var rq = Auc.Make(Auc.Cxt, Auc.Request, session);
            if (_attitude is not null) rq["Visual"] = new JsonObject { ["Capture"] = new JsonObject { ["Requirement"] = "optional", ["PointOfView"] = _attitude.DeepClone() } };
            outputs.Add((_cxtOut, rq));
        }

        // THE STATUS OF A DIALOGUE AIM, and what the Harmoniser reports: kept, in order.
        foreach (var code in Dialogue)
            if (Read(message, _dialogue[code].In) is { } status && !Auc.IsRequest(status))
            {
                Statuses.Add(status);
                Trace.Add($"status {code}: {(string?)status["Outcome"]}");
                if (code == Auc.Trl && (string?)status["Outcome"] == "not_achieved") outputs.Add((_humanOut, HumanResponse("rejected")));
            }
        if (Read(message, _reportIn) is { } harmony) HarmonisationReport = harmony;

        // A STEP OF AN ACCEPTED WORKFLOW ASKS FOR A PROCESS ACTION: agreed when the Workflow needs it and nothing has stopped the A-User, else refused.
        if (Read(message, _asked) is { } asking && asking["ProcessActions"] is JsonObject wanted)
        {
            foreach (var (kind, node) in wanted)
            {
                if (node is not JsonObject pa) continue;
                var id = ProcessActionKinds.IdOf(pa) ?? NewId("pa");
                var session = Session.Of(_command);
                if (!_authorised || !_needed.Contains(kind))
                {
                    var refused = ProcessActionRequest(session, id, kind, new JsonArray());
                    refused["PAStatus"] = new JsonArray(new JsonObject { ["Error"] = "InsRights" });
                    outputs.Add((_paRequest, refused));
                    Record(id, refused);
                    continue;
                }
                if (kind == "MM-Send" && SpeechOf(pa) is { Length: > 0 } words && Places.Contains(ToOf(pa)))
                {
                    outputs.Add((_bknOut, Wording(session, Say + words)));
                    var said = ProcessActionRequest(session, id, kind, new JsonArray());
                    said["PAStatus"] = new JsonArray(new JsonObject { ["Ack"] = "Ack" });
                    outputs.Add((_paRequest, said));
                    Record(id, said);
                    Requested.Add(kind);
                    continue;
                }
                var complements = Complements(session, kind, pa);
                // A WALK IS THE ACTION MM-Animate: A-User Formation forms its animation (the Final Response of Basic Knowledge gives the Action) and the Portable Avatar it forms is the
                // Stream of the Process Action, which is requested when the Portable Avatar is here. A-User Control directs; it makes no data.
                if (kind == "MM-Animate" && !complements.Any(c => c?["WithItem"] is not null))
                {
                    _walk = (id, session, complements);
                    Requested.Add(kind);
                    var form = Auc.Make(Auc.Auf, Auc.Request, session);
                    form["FormationControl"] = Formation(new JsonObject { ["Speech"] = "not_requested", ["Face"] = "optional", ["Body"] = "required", ["Avatar"] = "required" });
                    form["ActionControl"] = new JsonArray(new JsonObject { ["Action"] = "MM-Animate", ["Control"] = "proceed" });
                    outputs.Add((_aufOut, form));
                    continue;
                }
                Requested.Add(kind);
                var agreed = ProcessActionRequest(session, id, kind, complements);
                outputs.Add((_paRequest, agreed));
                Record(id, agreed);
            }
        }

        // PLANNING'S ANSWER: the Workflow is kept and said back; with none, the reason is said.
        if (Read(message, _plnIn) is { } plan && !Auc.IsRequest(plan) && (plan["Workflow"] is not null || plan["Reason"] is not null))   // a plain status of Planning (achieved, no Workflow) says nothing to say
        {
            _proposed = (plan["Workflow"] as JsonObject)?.DeepClone() as JsonObject;
            var why = (string?)plan["Reason"]?["Description"] ?? "no reason was given";
            outputs.Add((_bknOut, Wording(Session.Of(plan), _proposed is not null ? WorkflowReady : WorkflowNone + why)));
        }

        // Somebody else said something (OthersSpeech): Basic Knowledge is asked for the answer, with the human's command as the Objective it is judged against.
        if (Read(message, _cxtIn) is { } other && !Auc.IsRequest(other) && (other["GoalUnderstood"]?["Constraints"] as JsonArray)?.Select(c => (string?)c)
                .FirstOrDefault(c => c?.StartsWith(OthersSpeech.SaidBy, StringComparison.Ordinal) == true) is { } line)
        {
            if (_command is not null && _authorised)
            {
                var rq = Auc.Make(Auc.Bkn, Auc.Request, Session.Of(other), objective: Command("CommandIntent") ?? "");
                rq["Exchange"] = new JsonObject { ["Phase"] = "continuation", ["ResponseID"] = _bknResponseId };
                rq["Goal"] = new JsonObject { ["Objective"] = Command("CommandIntent") ?? "", ["Constraints"] = new JsonArray((JsonNode)line) };
                rq["Actions"] = ActionsBlock();
                outputs.Add((_bknOut, rq));
            }
            return Done(Give(message, Merge(outputs)));
        }

        // The event of a pending goal is heard: Basic Knowledge is asked again, with the Condition held.
        if (Read(message, _cxtIn) is { } heard && !Auc.IsRequest(heard) && _watchId.Length > 0 && (string?)heard["RequestID"] == _watchId)
        {
            _watchId = "";
            if (PendingGoal is { } goal && (string?)heard["Outcome"] == "achieved")
            {
                PendingGoal = null;
                var what = string.Join("; ", (heard["GoalUnderstood"]?["Constraints"] as JsonArray ?? []).Select(c => (string?)c));
                var rq = Auc.Make(Auc.Bkn, Auc.Request, Session.Of(heard), objective: (string?)goal["Objective"] ?? "");
                rq["Exchange"] = new JsonObject { ["Phase"] = "continuation", ["ResponseID"] = _bknResponseId };
                rq["Goal"] = new JsonObject
                {
                    ["Objective"] = (string?)goal["Objective"] ?? "",
                    ["Constraints"] = new JsonArray((JsonNode)(BknAim.ConditionHeld + ConditionOf(goal) + " - " + what))
                };
                rq["Actions"] = ActionsBlock();
                outputs.Add((_bknOut, rq));
                _conditionHeld = true;
            }
            return Done(Give(message, Merge(outputs)));
        }

        if (Read(message, _cxtIn) is { } cxt && !Auc.IsRequest(cxt))
        {
            if ((string?)cxt["Outcome"] == "not_achieved")
                outputs.Add((_humanOut, HumanResponse("rejected")));
            else
            {
                var rq = Auc.Make(Auc.Prc, Auc.Request, Session.Of(cxt));
                // the Process Actions allowed, for the Repertoire of the PC Prompt (AUC-PRC Actions)
                rq["Actions"] = new JsonObject { ["Requirement"] = "optional", ["Allowed"] = new JsonArray(AllowedActions.Select(a => (JsonNode)a).ToArray()) };
                outputs.Add((_prcOut, rq));
            }
        }

        if (Read(message, _prcIn) is { } prc && !Auc.IsRequest(prc))
        {
            var rq = Auc.Make(Auc.Bkn, Auc.Request, Session.Of(prc));
            rq["Actions"] = ActionsBlock();
            outputs.Add((_bknOut, rq));
        }

        // Basic Knowledge has a Goal: Planning is told within what limits to compose its Workflow.
        if (Read(message, _bknIn) is { } goalOf && !Auc.IsRequest(goalOf) && (goalOf["GoalUnderstood"]?["Constraints"] as JsonArray)?.Any(c => (string?)c == Plan) == true && Fresh(Auc.IdOf(goalOf)))
        {
            if (!_authorised) outputs.Add((_humanOut, HumanResponse("rejected")));
            else
            {
                var rq = new JsonObject { ["Header"] = "PGM-UCN-V1.0", ["Mode"] = Auc.Request };
                Session.Of(goalOf).Stamp(rq);
                rq["AUCPLNID"] = NewId("aucpln"); rq["AUCPLNTime"] = Time();
                rq["Instruction"] = "GLA";
                rq["Exchange"] = new JsonObject { ["Phase"] = "new" };
                rq["Limits"] = new JsonObject { ["Rights"] = new JsonArray(AllowedActions.Select(a => (JsonNode)a).ToArray()), ["Rules"] = new JsonArray() };
                outputs.Add((_plnOut, rq));
            }
        }
        else if (Read(message, _bknIn) is { } bkn && !Auc.IsRequest(bkn) && Fresh(Auc.IdOf(bkn)))
        {
            if (bkn["FunctionsOutcome"] is JsonObject fo)
            {
                FunctionsOutcome = (JsonObject)fo.DeepClone();
                BknLevelDeclared = (int?)fo["LevelDeclared"];
            }
            // A conditional command: accepted, pending. A-User Formation says what the A-User will do; Context Description is asked to report the event.
            var condition = (bkn["GoalUnderstood"]?["Constraints"] as JsonArray)?.Select(c => (string?)c).FirstOrDefault(c => c?.StartsWith(BknAim.ConditionPrefix, StringComparison.Ordinal) == true);
            if ((string?)bkn["DeliberationState"] == "deliberating" && condition is not null && _authorised)
            {
                PendingGoal = (JsonObject)bkn["GoalUnderstood"]!.DeepClone();
                _bknResponseId = Auc.IdOf(bkn);
                outputs.Add((_humanOut, HumanResponse("accepted")));
                var say = Auc.Make(Auc.Auf, Auc.Request, Session.Of(bkn));
                say["FormationControl"] = Formation(new JsonObject { ["Speech"] = "required", ["Face"] = "required", ["Body"] = "optional", ["Avatar"] = "required" });
                outputs.Add((_aufOut, say));
                var watch = Auc.Make(Auc.Cxt, Auc.Request, Session.Of(bkn), objective: "Report when: " + condition[BknAim.ConditionPrefix.Length..]);
                watch["Goal"] = new JsonObject
                {
                    ["Objective"] = "Report when: " + condition[BknAim.ConditionPrefix.Length..],
                    ["Constraints"] = new JsonArray((PendingGoal["Constraints"] as JsonArray)!.Select(c => (JsonNode?)c?.DeepClone()).Where(c => ((string?)c)?.StartsWith(BknAim.AudioEventPrefix, StringComparison.Ordinal) == true).ToArray())
                };
                // N-57 (2026-12-01): the condition also as an Event of MMM-TEC V3.0 (MMM-EVT), the Condition of the Goal: a sound at the door is an MM-Add of an Audio Object by
                // any User (an APA, its Actor open and labelled "who"), once. What the Basic Event cannot say - the class of the sound, Bell or Knock - stays in the Constraints.
                watch["Goal"]!["Condition"] = ConditionEvent(Session.Of(bkn), condition[BknAim.ConditionPrefix.Length..]);
                watch["Audio"] = new JsonObject { ["Capture"] = new JsonObject { ["Requirement"] = "required", ["Priority"] = "high" } };
                _watchId = Auc.IdOf(watch);
                outputs.Add((_cxtOut, watch));
                return Done(Give(message, Merge(outputs)));
            }
            // Decided: the Human Command is answered at once; A-User Formation is asked to form what BKN concluded.
            var concluded = (string?)bkn["DeliberationState"] == "concluded";
            var actionsToCome = (int?)bkn["ActionsOutcome"]?["StepCount"] > 0;
            outputs.Add((_humanOut, HumanResponse(concluded ? (_authorised ? "accepted" : "rejected") : "escalated")));
            if (concluded && _authorised)
            {
                // The Portable Avatar of a formation with Process Actions is the Stream of the MM-Animate among them (the walk). When the Condition of a pending goal held,
                // what the A-User says comes after the Process Actions: Basic Knowledge is asked for it when they are done (a continuation Request).
                // (N-37, 2026-11-17: also for a command done at once - the words when the Process Actions are done, as Basic Knowledge now holds them for every command with Process Actions)
                _formingMotion = actionsToCome; _actionsArrived = false; _speakAfter = actionsToCome; _conditionHeld = false;
                if (_speakAfter) _bknHeldId = Auc.IdOf(bkn);
                Trace.Add($"concluded: actions {actionsToCome}, words after them {_speakAfter}");
                if (bkn["Conclusion"]?["FinalResponseID"] is not null)
                    outputs.Add((_aufOut, FormationRequest(Session.Of(bkn), speech: true)));
            }
        }

        // The Process Actions of A-User Formation: A-User Control requests them. (The Portable Avatar they carry is for the User Agent: it is taken out here; below, the Response of
        // A-User Formation says that it is formed and gives its ID.)
        if (Read(message, _paIn) is { } carried && AufAim.WithoutPortableAvatar(carried) is var actions && actions["ProcessActions"] is JsonObject { Count: > 0 } pas && _authorised
            && Fresh("pat:" + string.Join(",", pas.Select(p => (string?)p.Value?[p.Key.Replace("-", "").Replace(" ", "") + "PAID"]))))
        {
            foreach (var (kind, pa) in pas) if (pa is JsonObject o) _toRequest.Enqueue((kind, (JsonObject)o.DeepClone(), null));
            _actionsArrived = true;
            Proceed(outputs);
        }

        // The M-Instance's answer to a Process Action Request (for an MM-Animate: when the animation is over - the Persona has reached the place, the speech is said):
        // the next one is requested; when none is left, A-User Formation is asked for the speech, if it is still to come.
        // Every Response of the M-Instance goes on (to the Harmoniser and, as the Exec Report, to State Generation and Planning); one to a Request of A-User Control's own also moves its queue.
        if (Read(message, _paResponse) is { } paResponse) Answered(paResponse, outputs);

        // PGM-HCI: an AMS-HCI Message of the Autonomous Motion Subsystem is unpacked: a Response is taken as any other; the words it sends are for the passenger to be told.
        if (Read(message, _ahmIn) is { } ahm)
            foreach (var pa in (ahm["ProcessActions"] as JsonArray ?? []).OfType<JsonObject>())
            {
                if ((pa["PAStatus"] as JsonArray)?.Count > 0) { Answered(pa, outputs); continue; }
                var words = string.Join(' ', (pa["RQ-Complements"] as JsonArray ?? []).OfType<JsonObject>()
                    .SelectMany(c => c["Item"]?["MessageData"] as JsonArray ?? []).Select(d => (string?)d?["MessageData"]).OfType<string>()).Trim();
                if (words.Length > 0 && _command is not null && _authorised)
                    outputs.Add((_bknOut, Wording(Session.Of(_command), "Tell the passenger what the Autonomous Motion Subsystem says: " + words)));
            }

        if (Read(message, _aufIn) is { } auf && !Auc.IsRequest(auf))
        {
            if (auf["FunctionStatus"] is JsonArray fs) FunctionStatus = (JsonArray)fs.DeepClone();
            if (Outcome.Length == 0) Outcome = "formed";
            // THE PORTABLE AVATAR IS FORMED (its ID is in the Response; the Portable Avatar is not): each becomes the Stream of an MM-Animate of the Persona.
            if ((string?)auf["PortableAvatarID"] is { Length: > 0 } avatarId && _authorised && Fresh(avatarId))
            {
                var avatar = new JsonObject { ["Header"] = "PAF-PAV-V1.6", ["PortableAvatarID"] = avatarId };
                if (_walk is { } walk)
                {
                    _walk = null;
                    walk.Complements.Add(new JsonObject { ["WithItem"] = avatarId });
                    var agreedWalk = ProcessActionRequest(walk.Session, walk.Id, "MM-Animate", walk.Complements);
                    outputs.Add((_paRequest, agreedWalk));
                    Record(walk.Id, agreedWalk);
                }
                else { _avatar = avatar; Proceed(outputs); }
            }
        }

        return Done(Give(message, Merge(outputs)));
    }

    // THE PROCESS ACTIONS THE A-USER MAY PERFORM (N-56, 2026-12-01): those its User's Rights in the M-Instance allow (setting Auc.Rights: MMM-RGT-V3.0 Rights and the Process
    // Actions they name, as a Rights Change carries them). A Process Action is allowed when a Rights Data with DeonticVerb May or Must names it and none with May Not does.
    // Without Rights (none given) the three of the first slice: Property Change, MM-Move, MM-Animate.
    public const string RightsSetting = "Auc.Rights", RulesSetting = "Auc.Rules";
    // The Rules of the M-Instance (MMM-RUL-V3.0), as the A-User's User Agent obtained them from the M-Instance: given to Planning and the Harmoniser with each Human Command.
    public JsonObject? Rules { get; init; }

    // WORDS FOR A PLACE ARE SPEECH (PGM-AUA 4.4): an MM-Send of a Workflow step to one of these M-Locations is not requested of the M-Instance. A-User Control directs the speech -
    // Basic Knowledge gives the words as the Final Response, A-User Formation forms the speech and the Portable Avatar - and answers the step; the Portable Avatar goes to the
    // User Agent, which delivers it. (Setting Auc.Places, the M-Locations the A-User may speak at.)
    public const string PlacesSetting = "Auc.Places", Say = "Say: ";
    private (string Id, Session Session, JsonArray Complements)? _walk;   // a walk agreed: A-User Formation is directed to form its animation (the Action Planning gave); the step is requested when its Response gives the Portable Avatar
    public string[] Places { get; init; } = [];
    public JsonArray? Rights { get; init; }
    public static readonly string[] SliceActions = ["Property Change", "MM-Move", "MM-Animate"];
    public const int MaxSteps = 8;   // a sequence: the walk, the door, the music, the words to the human, ...
    public string[] AllowedActions => Rights is { Count: > 0 } r ? ProcessActionKinds.Allowed(r) : SliceActions;
    public string[] RightsRefs => (Rights ?? []).OfType<JsonObject>().Where(o => (string?)o["Header"] is { } h && h.StartsWith("MMM-RGT-", StringComparison.Ordinal))
                                                .Select(o => (string?)o["RightsID"]).Where(x => x is not null).Select(x => x!).ToArray();

    private JsonObject ActionsBlock() => new()
    {
        ["Requirement"] = "optional",
        ["Allowed"] = new JsonArray(AllowedActions.Select(a => (JsonNode)a).ToArray()),
        ["MaxSteps"] = MaxSteps,
        ["RightsRefs"] = new JsonArray(RightsRefs.Select(a => (JsonNode)a).ToArray()),
        ["Syntax"] = "MMM-TEC-V3.0",
        // The Level of Communicative Functions: the one wanted, never above the Level Basic Knowledge declared in its last Response.
        ["FunctionLevel"] = LevelRequested = Math.Min(FunctionLevel, BknLevelDeclared ?? FunctionLevel),
        ["Functions"] = new JsonArray(FunctionsAllowed.Select(f => (JsonNode)f).ToArray())
    };

    public const string MmmUser = "https://ontologies.mpai.community/MMM4/V3.0/mmm#User", OsdAudioObject = "https://ontologies.mpai.community/OSD/V1.5/osd#AudioObject";

    public static JsonObject ConditionEvent(Session session, string words) => new()
    {
        ["Header"] = "MMM-EVT-V3.0", ["MInstanceID"] = session.MInstance, ["EventID"] = NewId("evt"),
        ["BasicEvent"] = new JsonObject
        {
            ["Header"] = "MMM-BEV-V3.0", ["BasicEventID"] = NewId("bev"),
            ["APA1"] = new JsonObject
            {
                ["Kind"] = "Either", ["Action"] = "MM-Add",
                ["Actor"] = new JsonObject { ["Type"] = MmmUser, ["Label"] = "who" },
                ["Item"] = new JsonObject { ["Type"] = OsdAudioObject }
            }
        },
        ["Condition"] = new JsonObject { ["If"] = "If", ["Persistence"] = new JsonObject { ["Kind"] = "Once" } },
        ["DescrMetadata"] = "When " + words
    };

    private static string ConditionOf(JsonObject goal) =>
        (goal["Constraints"] as JsonArray)?.Select(c => (string?)c).FirstOrDefault(c => c?.StartsWith(BknAim.ConditionPrefix, StringComparison.Ordinal) == true)?[BknAim.ConditionPrefix.Length..] ?? "";

    private JsonObject FormationRequest(Session session, bool speech)
    {
        var rq = Auc.Make(Auc.Auf, Auc.Request, session);
        rq["FormationControl"] = Formation(new JsonObject { ["Speech"] = speech ? "required" : "not_requested", ["Face"] = "required", ["Body"] = "required", ["Avatar"] = "required" });
        return rq;
    }

    // A Portable Avatar formed: the Stream of the MM-Animate of the Final Response (the walk), when the motion was formed and its Process Actions are here; otherwise the Stream of
    // an MM-Animate of the Persona of its own (the speech), requested after the Process Actions already queued.
    private void Proceed(List<(string, JsonNode?)> outputs)
    {
        if (_avatar is null) return;
        if (_formingMotion)
        {
            if (!_actionsArrived) return;
            _formingMotion = false;
            var queued = _toRequest.ToList(); _toRequest.Clear();
            var given = false;
            foreach (var (kind, pa, av) in queued)
                if (kind == "MM-Animate" && !given && pa["MMAnimatePARQ"] is JsonObject rq)
                {
                    rq["RQ4"] = new JsonObject { ["Complement"] = "With", ["Stream"] = (string?)_avatar["PortableAvatarID"] ?? "" };
                    _toRequest.Enqueue((kind, pa, _avatar)); given = true;
                }
                else _toRequest.Enqueue((kind, pa, av));
            // NO WALK AND NO ITEM CHANGED, NO MOTION (2026-12-01, "make it do only what I ask": after "tell me that somebody rang" the Persona was animated with a motion of
            // nothing). The motion goes with a change of an Item - the gesture towards it (the doors pointed at as they open) - and is not sent when the Process Actions are only
            // a sound played or words told to the human. Words to be said come after, in a Portable Avatar of their own.
            if (!given && queued.Any(q => q.Item1 == "Property Change")) _toRequest.Enqueue(("MM-Animate", Animate(_avatar, null), _avatar));
        }
        else _toRequest.Enqueue(("MM-Animate", Animate(_avatar, null), _avatar));
        _avatar = null;
        if (_awaiting is null) RequestNext(outputs);
    }

    // MM-Animate of the Persona With a Portable Avatar as its Stream (At an M-Location, for a walk).
    private JsonObject Animate(JsonObject avatar, string? at)
    {
        var rq = new JsonObject
        {
            ["RQ1"] = new JsonObject { ["Complement"] = "Nil", ["ItemID"] = Persona },
            ["RQ4"] = new JsonObject { ["Complement"] = "With", ["Stream"] = (string?)avatar["PortableAvatarID"] ?? "" }
        };
        if (at is not null) rq["RQ3"] = new JsonObject { ["Complement"] = "At", ["MLocationID"] = at };
        return new JsonObject { ["Header"] = "MMM-2AP-V3.0", ["MMAnimatePAID"] = NewId("pa"), ["Time"] = Time(), ["MMAnimatePARQ"] = rq };
    }

    // The next Process Action, as an Action and a Process Action Request (MMM-PAC) whose Request Complements are those of the Process Action: Nil, To, From, At the Items
    // (an M-Location by its Point of View or its ID), With the Item carried (an Item Property of RQ12) or the Stream (a Portable Avatar, which goes on before the Request).
    // When none is left, A-User Formation is asked for the speech if it is still to come.
    private void RequestNext(List<(string, JsonNode?)> outputs)
    {
        if (_toRequest.Count == 0)
        {
            if (_speakAfter && _command is not null)
            {
                _speakAfter = false;
                var rq = Auc.Make(Auc.Bkn, Auc.Request, Session.Of(_command), objective: Command("CommandIntent") ?? "");
                rq["Exchange"] = new JsonObject { ["Phase"] = "continuation", ["ResponseID"] = _bknHeldId };
                rq["Goal"] = new JsonObject
                {
                    ["Objective"] = Command("CommandIntent") ?? "",
                    ["Constraints"] = new JsonArray((JsonNode)(BknAim.ActionsDone + string.Join(", ", Requested)))
                };
                rq["Actions"] = ActionsBlock();
                outputs.Add((_bknOut, rq));
                Trace.Add("Process Actions done: Basic Knowledge asked for what comes after them");
            }
            return;
        }
        var (kind, pa, avatar) = _toRequest.Dequeue();
        _awaiting = kind;
        Requested.Add(kind);
        var session = Session.Of(_command);
        outputs.Add((_action, new JsonObject { ["Header"] = "MMM-ACT-V3.0", ["Action"] = kind }));
        _awaitingId = NewId("pac");
        outputs.Add((_paRequest, ProcessActionRequest(session, _awaitingId, kind, Complements(session, kind, pa))));
    }

    // The directives of a Human Command: STP to every dialogue AIM when it stops the A-User; else Translation translates it, State Generation gives the State, Planning composes within the
    // limits (the Rights it may have are the Process Actions it is allowed) and the Harmoniser harmonises; the Rules and the Rights go to Planning and the Harmoniser.
    private void DirectDialogue(List<(string, JsonNode?)> outputs, Session session, bool stops)
    {
        // (the Data Type of Planning has no instruction to stop: what it holds is its Goal, which a stopped A-User never gets a State for)
        if (stops) { foreach (var code in Dialogue.Where(c => c != Auc.Pln)) outputs.Add((_dialogue[code].Out, Auc.Directive(code, session, "STP"))); return; }
        outputs.Add((_dialogue[Auc.Trl].Out, Auc.Directive(Auc.Trl, session, "TRA")));
        outputs.Add((_dialogue[Auc.Stg].Out, Auc.Directive(Auc.Stg, session, "GST")));
        var plan = Auc.Directive(Auc.Pln, session, "GLA");
        plan["Limits"] = new JsonObject { ["Rights"] = new JsonArray(AllowedActions.Select(a => (JsonNode)a).ToArray()), ["Rules"] = new JsonArray() };
        outputs.Add((_dialogue[Auc.Pln].Out, plan));
        outputs.Add((_dialogue[Auc.Hrm].Out, Auc.Directive(Auc.Hrm, session, "HRM")));
        // A-User Formation is directed to form the speech of the words the dialogue AIMs give it (the read-back, the MM-Send of a Workflow); the Body is not asked for.
        var form = FormationRequest(session, speech: true);
        form["FormationControl"]!["Body"] = "not_requested";
        outputs.Add((_aufOut, form));
        // the Rules of the M-Instance, when A-User Control has them (none held: the Rules output stays unsent)
        if (Rules is not null) outputs.Add((_rulesOut, Rules.DeepClone()));
        var rights = new JsonObject { ["Header"] = "MMM-RGT-V3.0", ["MInstanceID"] = session.MInstance, ["RightsID"] = NewId("rgt"),
            ["RightsData"] = new JsonArray(new JsonObject { ["DeonticVerb"] = "May", ["Level"] = "Internal",
                ["PAIDOrPA"] = new JsonArray(AllowedActions.Select(a => (JsonNode)new JsonObject { ["ProcessAction"] = Version3(ProcessActionRequest(session, NewId("pa"), a, new JsonArray())) }).ToArray()) }) };
        outputs.Add((_rightsOut, rights));
    }

    // The same Process Action in the Header of MMM-TEC V3.0 (the Harmoniser and the dialogue AIMs speak V3.0).
    private static JsonObject Version3(JsonObject pa) { pa["Header"] = "MMM-PAC-V3.0"; return pa; }

    // What came back of the Process Actions: the Response, and the end of the Workflow when it has ended.
    private JsonObject ExecReport(Session session, JsonObject response, string? end)
    {
        var report = new JsonObject { ["Header"] = "MMC-EXR-V2.5" };
        session.Stamp(report);
        report["ExecReportID"] = NewId("exr"); report["ExecReportTime"] = Time(); report["WorkflowID"] = "";
        report["Responses"] = new JsonArray(response.DeepClone());
        if (end is not null) report["End"] = end == "failed" ? new JsonObject { ["Status"] = "failed", ["Reason"] = "a Process Action was not acknowledged" } : new JsonObject { ["Status"] = "completed" };
        return report;
    }

    // The words of an MM-Send, and the Process it goes To.
    private static string? SpeechOf(JsonObject pa) => (pa["MMSendPARQ"]?["RQ1"]?["Message"]?["MessageData"] as JsonArray)?.FirstOrDefault()?["MessageData"]?.GetValue<string>();
    private static string ToOf(JsonObject pa) => (pa["MMSendPARQ"]?["RQ2"]?["To"] as JsonArray)?.FirstOrDefault()?.GetValue<string>() ?? "";

    private static string Kind(string need) => need.IndexOf(" \"", StringComparison.Ordinal) is var q and >= 0 ? need[..q] : need;

    private JsonObject Wording(Session session, string what)
    {
        var rq = Auc.Make(Auc.Bkn, Auc.Request, session, objective: Command("CommandIntent") ?? "");
        rq["Exchange"] = new JsonObject { ["Phase"] = "continuation", ["ResponseID"] = _bknResponseId };
        rq["Goal"] = new JsonObject { ["Objective"] = Command("CommandIntent") ?? "", ["Constraints"] = new JsonArray((JsonNode)what) };
        rq["Actions"] = ActionsBlock();
        return rq;
    }

    private static JsonObject ProcessActionRequest(Session session, string id, string kind, JsonArray complements) => new()
    {
        ["Header"] = "MMM-PAC-V3.0", ["MInstanceID"] = session.MInstance, ["UEnvironmentID"] = session.UEnvironment,
        ["ProcessActionID"] = id, ["ProcessActionTime"] = Time(),
        ["RQ-Complements"] = complements, ["PAStatus"] = new JsonArray(), ["DescrMetadata"] = kind
    };

    // The Request Complements of a Process Action, as those of its Request.
    private static JsonArray Complements(Session session, string kind, JsonObject pa)
    {
        var complements = new JsonArray();
        foreach (var (_, slot) in pa[kind.Replace("-", "").Replace(" ", "") + "PARQ"] as JsonObject ?? [])
        {
            if (slot is not JsonObject s) continue;
            var c = (string?)s["Complement"];
            // the Item: ItemID, or Item (the name of MM-Add's RQ1); the place: an M-Location, a U-Location (MU-Actuate RQ3), a Point of View
            var id = (string?)s["ItemID"] ?? (s["Item"] as JsonValue)?.GetValue<string>() ?? (string?)s["MLocationID"] ?? (string?)s["ULocation"]
                     ?? (string?)s["PointOfView2"]?["PointOfViewID"] ?? (string?)s["PointOfView1"]?["PointOfViewID"];
            switch (c)
            {
                // The Message of an MM-Send (RQ1) goes With the Request, its ID the Nil Item; the Process it goes To (RQ2) is the To Item.
                case "Nil" when s["Message"] is JsonObject msg:
                    complements.Add(new JsonObject { ["NilItem"] = (string?)msg["MessageID"] ?? NewId("msg") });
                    complements.Add(new JsonObject { ["WithItem"] = (string?)msg["MessageID"] ?? "", ["Item"] = msg.DeepClone() });
                    break;
                case "To" when s["To"] is JsonArray toList && toList.Count > 0 && (string?)toList[0] is { } firstTo: complements.Add(new JsonObject { ["ToItem"] = firstTo }); break;
                // The Speech Object to render (MU-Actuate of the A-User's words to a human): formed by A-User Formation, it goes With the Request; its ID is the Nil Item.
                case "With" when s["SpeechObject"] is JsonObject spo:
                    complements.Add(new JsonObject { ["WithItem"] = (string?)spo["BasicSpeechObjectID"] ?? NewId("spo"), ["Item"] = spo.DeepClone() });
                    break;
                case "Nil" when id is not null: complements.Add(new JsonObject { ["NilItem"] = id }); break;
                case "To" when id is not null: complements.Add(new JsonObject { ["ToItem"] = id }); break;
                case "From" when id is not null: complements.Add(new JsonObject { ["FromItem"] = id }); break;
                case "At" when id is not null: complements.Add(new JsonObject { ["AtItem"] = id }); break;
                case "With" when (string?)s["Stream"] is { Length: > 0 } stream: complements.Add(new JsonObject { ["WithItem"] = stream }); break;
                case "With" when s["Properties"] is JsonArray props:
                    var target = (string?)pa[kind.Replace("-", "").Replace(" ", "") + "PARQ"]?["RQ1"]?["ItemID"] ?? "";
                    var ipr = new JsonObject { ["Header"] = "MMM-IPR-V3.0", ["MInstanceID"] = session.MInstance, ["ItemID"] = target, ["Properties"] = props.DeepClone() };
                    complements.Add(new JsonObject { ["WithItem"] = NewId("ipr"), ["Item"] = ipr });
                    break;
            }
        }
        return complements;
    }

    // Several Data for the same Port in one firing: the Port carries the last (a Port is a Channel of one Message at a time in a firing).
    private static IEnumerable<(string, JsonNode?)> Merge(List<(string Key, JsonNode? Value)> outputs) =>
        outputs.GroupBy(o => o.Key).Select(g => (g.Key, g.Last().Value));

    private string? Command(string property) => (string?)_command?[property];

    private JsonObject HumanResponse(string result)
    {
        var rs = new JsonObject { ["Header"] = "PGM-HCM-V1.0", ["Mode"] = "RS" };
        Session.Of(_command).Stamp(rs);
        rs["HumanCommandID"] = Command("HumanCommandID") ?? NewId("hc");
        rs["HumanCommandTime"] = Time();
        rs["RequestID"] = Command("HumanCommandID") ?? "";
        rs["ExecutionResult"] = result;
        return rs;
    }
}

// THE KIND OF A PROCESS ACTION (N-56): MMM-TEC names a Process Action by the Data Type of its schema (MMM-2DP is MM-Add, MMM-3CP is MU-Actuate, ...), in V2.2 and V3.0 alike.
// What a User's Rights allow: the kinds of the Process Actions a Rights Data with DeonticVerb May or Must names (by ProcessActionID, the Process Action given beside the Rights,
// or the Process Action itself, whose kind is then its DescrMetadata: the generic Process Action of MMM-TEC V3.0 does not say it), less those a May Not names.
public static class ProcessActionKinds
{
    public static readonly IReadOnlyDictionary<string, string> ByCode = new Dictionary<string, string>
    {
        ["AUP"] = "Authenticate", ["ATP"] = "Author", ["CVP"] = "Convert", ["DSP"] = "Discover", ["EXP"] = "Execute", ["HDP"] = "Hide", ["IDP"] = "Identify", ["ITP"] = "Interpret",
        ["LCS"] = "License", ["2DP"] = "MM-Add", ["2AP"] = "MM-Animate", ["2CP"] = "MM-Capture", ["2MP"] = "MM-Move", ["2SP"] = "MM-Send", ["3CP"] = "MU-Actuate", ["3DP"] = "MU-Add",
        ["3AP"] = "MU-Animate", ["3MP"] = "MU-Move", ["3SP"] = "MU-Send", ["MDP"] = "Modify", ["PTP"] = "Post", ["PCP"] = "Property Change", ["RGP"] = "Register", ["RVP"] = "Resolve",
        ["RCP"] = "Rights Change", ["TRP"] = "Transact", ["1AP"] = "UM-Actuate", ["1CP"] = "UM-Capture", ["1SP"] = "UM-Send", ["VLP"] = "Validate"
    };

    // The kind of a Process Action, from its Header ("MMM-2DP-V3.0" -> MM-Add); null if it is not one.
    public static string? Of(JsonObject pa) =>
        (string?)pa["Header"] is { } h && h.Split('-') is { Length: >= 3 } parts && parts[0] == "MMM" && ByCode.TryGetValue(parts[1], out var kind) ? kind : null;

    // The ID of a Process Action of a kind (MM-Add: MMAddPAID).
    public static string? IdOf(JsonObject pa) => pa.Where(p => p.Key.EndsWith("PAID", StringComparison.Ordinal)).Select(p => (string?)p.Value).FirstOrDefault();

    public static string[] Allowed(JsonArray rightsAndActions)
    {
        var objects = rightsAndActions.OfType<JsonObject>().ToList();
        var byId = objects.Where(o => Of(o) is not null && IdOf(o) is not null).GroupBy(o => IdOf(o)!).ToDictionary(g => g.Key, g => Of(g.First())!);
        var may = new List<string>(); var mayNot = new HashSet<string>();
        foreach (var rights in objects.Where(o => ((string?)o["Header"])?.StartsWith("MMM-RGT-", StringComparison.Ordinal) == true))
            foreach (var data in (rights["RightsData"] as JsonArray ?? []).OfType<JsonObject>())
            {
                var verb = (string?)data["DeonticVerb"];
                foreach (var pa in (data["PAIDOrPA"] as JsonArray ?? []).OfType<JsonObject>())
                {
                    var kind = (string?)pa["ProcessActionID"] is { } id ? byId.GetValueOrDefault(id) : pa["ProcessAction"] is JsonObject inline ? Of(inline) ?? (string?)inline["DescrMetadata"] : null;
                    if (kind is null || !ByCode.Values.Contains(kind)) continue;
                    if (verb == "May Not") mayNot.Add(kind); else if (!may.Contains(kind)) may.Add(kind);
                }
            }
        return may.Where(k => !mayNot.Contains(k)).ToArray();
    }
}
