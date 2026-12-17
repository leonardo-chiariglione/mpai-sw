using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using System.Text.RegularExpressions;

using AIF.Controller;

namespace Mpai.Pgm;

// PGM-EXE-V1.0 - Execution. Runs the Accepted Workflow (MMC-WKF-V2.5) one step at a time: a step that performs a Process Action ("perform (MMM-PAT-V2.2) <kind> ...") gives a Process Action
// Request (MMM-PAC-V3.0, the kind in its DescrMetadata), and the steps that move or animate the Persona or send words also give the Action (MMM-ACT-V3.0, the kind as its keyword: an Action
// carries no words); a step "offer <Name> ... from device" waits for the Event that is that of the Name. The next step is taken when the M-Instance has answered the Process Action with
// an Ack (its Response, with the ID of the Request) and, after an offer, when its Event comes; a Process Action refused or not acknowledged ends the run (Failed). The Workflow ends
// where it ends or where a step is a loop or a branch, which the Controller's interpreter runs and Execution does not (Truncated). The Harmoniser orders what Execution and Basic Knowledge
// give; the run's end is told to A-User Control through the Process Action Responses it relays as the Exec Report.
public sealed class ExeAim : PgmAim
{
    private readonly string _workflowIn, _responseIn, _eventIn, _contextIn, _onqIn, _auc, _action, _request, _words, _onqOut, _aucOut;
    private readonly Queue<(string Kind, string Detail)> _steps = new();   // Kind "offer" for a wait, the Detail its name
    private Session _session;
    private string? _awaitingId, _waitingFor, _answer;   // _answer: the words of the last Event heard (what {Answer} stands for)
    // THE PROCESSES OF THE M-INSTANCE an MM-Send may go To (2026-12-17, "CreateMeeting"): a Message to one of them is requested of the M-Instance as a Process Action; a Message to anybody
    // else - a place, a person - is words, formed into speech. (Setting Exe.Processes.)
    public const string ProcessesSetting = "Exe.Processes";
    public string[] Processes { get; init; } = [];
    public int Pending => _steps.Count;
    public bool Truncated { get; private set; }
    public bool Failed { get; private set; }
    public bool Ended => _steps.Count == 0 && _awaitingId is null && _waitingFor is null;
    public List<string> Requested { get; } = new();

    public ExeAim(string instanceId, AimPortReader ports) : base(instanceId, ports)
    {
        _workflowIn = In("MMC-WKF-V2.5"); _responseIn = In("MMM-PAC-V3.0"); _eventIn = In("MMM-EVT-V3.0"); _contextIn = In("PGM-CXD-V1.0"); _onqIn = In("MMC-ONQ-V2.5"); _auc = In(Auc.Exe);
        _action = Out("MMM-ACT-V3.0"); _request = Out("MMM-PAC-V3.0"); _words = Out("PGM-FRS-V1.0"); _onqOut = Out("MMC-ONQ-V2.5"); _aucOut = Out(Auc.Exe);
    }

    // The steps of a Workflow that perform a Process Action (kind, and what follows it) or wait for an offer, up to a loop or a branch (Truncated).
    public static IEnumerable<(string Kind, string Detail)> Steps(string wdl, Action? truncated = null)
    {
        var kinds = ProcessActionKinds.ByCode.Values.OrderByDescending(k => k.Length).ToArray();
        foreach (var line in wdl.Split('\n'))
        {
            if (Regex.IsMatch(line, @"^\s*(loop|branch)\b")) { truncated?.Invoke(); yield break; }
            var offer = Regex.Match(line, @"^\s*offer\s+(?<name>\w+)\b");
            if (offer.Success) { yield return ("offer", offer.Groups["name"].Value); continue; }
            var m = Regex.Match(line, @"^\s*perform\s*(\([^)]*\))?\s*(?<rest>.+?)\s*$");
            if (!m.Success) continue;
            var rest = m.Groups["rest"].Value;
            var kind = kinds.FirstOrDefault(k => rest.StartsWith(k, StringComparison.Ordinal));
            if (kind is not null) yield return (kind, rest[kind.Length..].Trim());
        }
    }

    private static IEnumerable<string> SoundsOf(JsonObject cxd) =>
        (cxd["EnhancedAudioSceneDescriptors"]?["Entities"] as JsonArray ?? []).OfType<JsonObject>().Select(e => (string?)e["EntityID"] ?? "");

    // Whether an Event is that an offer waits for: its words or its Items name it (Bell: a Doorbell; Opened: an open state), or it carries no name at all.
    private static bool Answers(string name, JsonObject ev)
    {
        var text = ev.ToJsonString();
        if (text.Contains(name, StringComparison.OrdinalIgnoreCase)) return true;
        return name switch { "Bell" => text.Contains("Doorbell", StringComparison.OrdinalIgnoreCase), "Opened" => text.Contains("Open", StringComparison.OrdinalIgnoreCase), _ => false };
    }

    public override Task<Message> ProcessAsync(Message message)
    {
        var outputs = new List<(string, JsonNode?)>();
        var directive = Read(message, _auc);
        var stopped = directive is not null && Auc.IsRequest(directive) && (string?)directive["Instruction"] == "STP";
        if (directive is not null && Auc.IsRequest(directive))
        {
            if (stopped) { _steps.Clear(); _awaitingId = null; _waitingFor = null; }
            outputs.Add((_aucOut, Auc.Status(directive)));
        }
        var advance = false;
        if (Read(message, _workflowIn) is { } workflow)
        {
            _steps.Clear(); _awaitingId = null; _waitingFor = null; Truncated = false; Failed = false; _session = Session.Of(workflow);
            foreach (var step in Steps((string?)workflow["WDL"] ?? "", () => Truncated = true)) _steps.Enqueue(step);
            advance = true;
        }
        if (Read(message, _responseIn) is { } response && _awaitingId is not null && (string?)response["ProcessActionID"] == _awaitingId)
        {
            _awaitingId = null;
            var ack = response["PAStatus"] is JsonArray st && st.Any(s => s is JsonObject o && o.ContainsKey("Ack"));
            if (ack) advance = true; else { Failed = true; _steps.Clear(); }
        }
        if (Read(message, _eventIn) is { } ev && _waitingFor is { } name && Answers(name, ev)) { _waitingFor = null; advance = true; _answer = (string?)ev["DescrMetadata"] ?? _answer; }
        // A sound the Context Descriptors name (an audio entity "bell-<id>", "knock-<id>") is the Event of a bell or a knock.
        if (Read(message, _contextIn) is { } context && _waitingFor is { } offered && SoundsOf(context).Any(id => id.StartsWith(offered, StringComparison.OrdinalIgnoreCase)
                || (offered == "Bell" && id.StartsWith("bell", StringComparison.OrdinalIgnoreCase)))) { _waitingFor = null; advance = true; }
        if (advance && !stopped && !Failed && _awaitingId is null && _waitingFor is null && _steps.Count > 0) Step(outputs);
        return Done(Give(message, outputs));
    }

    // A Message to a Process of the M-Instance: its ID the Nil Item, the Message With the Request, the Process To.
    private JsonArray MessageTo(string process, string rest)
    {
        var id = NewId("msg");
        var words = Regex.Match(rest, "Nil\\s+\"(?<v>[^\"]*)\"") is { Success: true } n ? n.Groups["v"].Value : "";
        return new JsonArray(
            new JsonObject { ["NilItem"] = id },
            new JsonObject { ["WithItem"] = id, ["Item"] = new JsonObject { ["Header"] = "MMM-MSG-V3.0", ["MInstanceID"] = _session.MInstance, ["MessageID"] = id, ["MessageData"] = new JsonArray(new JsonObject { ["MessageData"] = words }) } },
            new JsonObject { ["ToItem"] = process });
    }

    // THE REQUEST COMPLEMENTS OF A STEP (2026-12-17): what the step names - Nil, At, To, From, With, each with its value in quotes - is what the M-Instance is asked, as the Request
    // Complements of the Process Action (NilItem, AtItem, ToItem, FromItem, WithItem). A Property Change With "Name=Value" carries the Item Property Report of that change.
    private JsonArray Complements(string kind, string rest)
    {
        var complements = new JsonArray();
        string? nil = null;
        foreach (Match m in Regex.Matches(rest, "(?<slot>Nil|At|To|From|With)\\s+\"(?<v>[^\"]*)\""))
        {
            var (slot, value) = (m.Groups["slot"].Value, m.Groups["v"].Value);
            if (slot == "Nil") nil = value;
            if (slot == "With" && kind == "Property Change" && value.Split('=', 2) is [var name, var to])
                complements.Add(new JsonObject { ["WithItem"] = NewId("ipr"), ["Item"] = new JsonObject
                {
                    ["Header"] = "MMM-IPR-V3.0", ["MInstanceID"] = _session.MInstance, ["ItemID"] = nil ?? "", ["Properties"] = new JsonArray(new JsonObject { ["Name"] = name, ["Value"] = to })
                } });
            else complements.Add(new JsonObject { [slot + "Item"] = value });
        }
        return complements;
    }

    // The next step: an offer is waited for; a Process Action is requested (and the Action that goes with it given) and its Response waited for.
    private void Step(List<(string, JsonNode?)> outputs)
    {
        var (kind, rest) = _steps.Dequeue();
        if (kind == "offer") { _waitingFor = rest; return; }
        Requested.Add(kind);
        var toProcess = kind == "MM-Send" && Regex.Match(rest, "\\bTo\\s+\"(?<v>[^\"]*)\"") is { Success: true } tm && Processes.Contains(tm.Groups["v"].Value) ? tm.Groups["v"].Value : null;
        if (kind != "MM-Send" || toProcess is not null)
        {
            _awaitingId = NewId("pa");
            outputs.Add((_request, new JsonObject { ["Header"] = "MMM-PAC-V3.0", ["MInstanceID"] = _session.MInstance, ["UEnvironmentID"] = _session.UEnvironment, ["ProcessActionID"] = _awaitingId,
                ["ProcessActionTime"] = Time(), ["RQ-Complements"] = toProcess is null ? Complements(kind, rest) : MessageTo(toProcess, rest), ["PAStatus"] = new JsonArray(), ["DescrMetadata"] = kind }));
        }
        if (kind is "MM-Animate" or "MM-Move" or "MU-Animate" or "MU-Move" or "MM-Send" or "MU-Send" or "UM-Send")
            outputs.Add((_action, new JsonObject { ["Header"] = "MMM-ACT-V3.0", ["Action"] = kind }));
        // the words of an MM-Send (the first text in quotes: Nil "Hello." To "Pete") go to A-User Formation, which forms the speech
        if (kind == "MM-Send" && toProcess is null && Regex.Match(rest, "\"(?<w>[^\"]+)\"") is { Success: true } said) outputs.Add((_words, Auc.Words(_session, said.Groups["w"].Value.Replace("{Answer}", _answer ?? "", StringComparison.Ordinal))));
        // words are not waited for (no Process Action is requested for them): the next step follows
        if (kind == "MM-Send" && toProcess is null && _steps.Count > 0) Step(outputs);
    }
}
