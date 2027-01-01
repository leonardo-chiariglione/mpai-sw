using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading.Tasks;

using AIF.Controller;

namespace Mpai.Pgm;

// PGM-RBA-V1.0 - Read-back & Acceptance. The Workflow Planning composed is read back to the H-User (an Action MM-Send with the words), and the H-User's answer (a Text Descriptors Object, Answer)
// is taken: a yes gives the Accepted Workflow, which Execution runs; a no is said back and the Workflow dropped; any other words leave the Workflow waiting (they are a new order for Translation).
// It gives no Rights: the A-User has no control over its Rights.
public sealed class ReadbackAim : PgmAim
{
    public string? MotionProcess { get; init; }
    private readonly string _workflowIn, _answerIn, _onqIn, _auc, _accepted, _action, _words, _onqOut, _aucOut;
    private JsonObject? _proposed;
    private string _language = "en";
    public bool Waiting => _proposed is not null;
    public JsonObject? Proposed => _proposed;       // the Workflow read back and waiting for the yes

    public ReadbackAim(string instanceId, AimPortReader ports) : base(instanceId, ports)
    {
        _workflowIn = In("MMC-WKF-V2.5"); _answerIn = In("OSD-BTO-V1.5"); _onqIn = In("MMC-ONQ-V2.5"); _auc = In(Auc.Rba);
        _accepted = Out("MMC-WKF-V2.5"); _action = Out("MMM-ACT-V3.0"); _words = Out("OSD-BTO-V1.5"); _onqOut = Out("MMC-ONQ-V2.5"); _aucOut = Out(Auc.Rba);
    }

    // The Action of MMM-TEC V3.0 is the keyword of a Process Action and carries no words: what is said back is kept (Said) and the Action MM-Send is given.
    public string Said { get; private set; } = "";

    private JsonObject Say(string words) { Said = words; return new JsonObject { ["Header"] = "MMM-ACT-V3.0", ["Action"] = "MM-Send" }; }

    // What is said back: the Action MM-Send and, as the Final Response of the words, the words themselves.
    private void SayBack(List<(string, JsonNode?)> outputs, JsonObject source, string words)
    {
        outputs.Add((_action, Say(words)));
        outputs.Add((_words, Text(words)));
    }

    // A STEP OF THE WORKFLOW IN WORDS (2026-12-17): the H-User is told what the A-User will do, not the lines of the Workflow Description Language.
    public static string Describe(string line)
    {
        string Quoted(string slot) => System.Text.RegularExpressions.Regex.Match(line, slot + @"\s+""([^""]*)""") is { Success: true } m ? m.Groups[1].Value : "";
        static string Name(string id)
        {
            if (id.Length == 0) return "";
            var parts = id.Split('-').ToList();
            if (parts.Count > 1 && System.Text.RegularExpressions.Regex.IsMatch(parts[0], @"^(Apt|Villa\d+)$")) parts.RemoveAt(0);      // the room of a home is said as its people say it: the studio
            string Words(string x) => System.Text.RegularExpressions.Regex.Replace(x, "(?<=[a-z])(?=[A-Z])", " ").ToLowerInvariant();
            if (parts.Count > 1 && parts[^1] == "ByDoor") return $"the door of the {Words(string.Join(" ", parts.Take(parts.Count - 1)))}";
            return parts.Count > 1 && parts[^1] == "Doorstep" ? $"the doorstep of the {Words(string.Join(" ", parts.Take(parts.Count - 1)))}" : "the " + Words(string.Join(" ", parts));
        }
        var offer = System.Text.RegularExpressions.Regex.Match(line, @"^\s*offer\s+(\w+)");
        if (offer.Success) return offer.Groups[1].Value switch { "Bell" => "wait for the bell", "Opened" => "wait for the door to open", var n => "wait for " + n.ToLowerInvariant() };
        var step = System.Text.RegularExpressions.Regex.Match(line, @"^\s*perform\s*(?:\([^)]*\))?\s*(?<kind>[A-Za-z]+(?:-[A-Za-z]+)?(?: [A-Za-z]+)?)");
        if (!step.Success) return "";
        var kind = step.Groups["kind"].Value;
        if (kind.StartsWith("Property Change", StringComparison.Ordinal))
        {
            var change = Quoted("With");
            var verb = change.EndsWith("=Open", StringComparison.Ordinal) ? "open" : change.EndsWith("=Closed", StringComparison.Ordinal) ? "close" : "change";
            return $"{verb} {Name(Quoted("Nil"))}";
        }
        if (kind.StartsWith("MM-Animate", StringComparison.Ordinal) || kind.StartsWith("MM-Move", StringComparison.Ordinal)) return "go to " + Name(Quoted("At"));
        if (kind.StartsWith("MM-Add", StringComparison.Ordinal)) return Quoted("Nil").ToLowerInvariant() switch { "bell" => "ring the bell", "knock" => "knock", var n => "add " + n };
        if (kind.StartsWith("MM-Send", StringComparison.Ordinal) || kind.StartsWith("MU-Actuate", StringComparison.Ordinal)) return $"say \"{Quoted("Nil")}\"" + (Quoted("To") is { Length: > 0 } to ? " to " + to : "");
        return kind;
    }

    public override Task<Message> ProcessAsync(Message message)
    {
        var outputs = new List<(string, JsonNode?)>();
        if (Read(message, _auc) is { } rq && Auc.IsRequest(rq))
        {
            if ((string?)rq["Instruction"] == "STP") _proposed = null;
            outputs.Add((_aucOut, Auc.Status(rq)));
        }
        if (Read(message, _workflowIn) is { } told && MotionProcess is not null && Ride.OnlyTells((string?)told["WDL"] ?? "", MotionProcess))
        {
            // what only tells the Autonomous Motion Subsystem what the passenger asked is accepted at once
            _proposed = null;
            outputs.Add((_accepted, told));
        }
        else if (Read(message, _workflowIn) is { } workflow)
        {
            _proposed = workflow;
            var lines = ((string?)workflow["DescrMetadata"] ?? "").Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            // a Workflow of the Workflow Description Language is said in words; steps already in words are said as they are
            var described = lines.Any(l => l.TrimStart().StartsWith("perform", StringComparison.Ordinal) || l.TrimStart().StartsWith("offer", StringComparison.Ordinal))
                ? "I will " + string.Join(", then ", lines.Select(Describe).Where(l => l.Length > 0)) : lines.Length > 0 ? "I will: " + string.Join("; ", lines) : "";
            _language = (string?)workflow["Language"] ?? "en";
            SayBack(outputs, workflow, (string?)workflow["ReadBack"] is { Length: > 0 } inItsLanguage ? inItsLanguage
                : described.Length > 0 ? described + ". Is that right?" : "I will do it. Is that right?");
        }
        else if (_proposed is not null && Read(message, _answerIn) is { } answer && TextOf(answer) is { Length: > 0 } said && OrderGoal.Answer(said) is { } yes)
        {
            if (yes) { outputs.Add((_accepted, _proposed)); SayBack(outputs, answer, OrderVocabulary.Reply(_language, "Accepted")); }
            else SayBack(outputs, answer, _language == "en" ? "Understood, I will not do it." : OrderVocabulary.Reply(_language, "Refused"));
            _proposed = null;
        }
        return Done(Give(message, outputs));
    }
}
