using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading.Tasks;

using AIF.Controller;

namespace Mpai.Pgm;

// PGM-HRM-V1.0 - Harmoniser. The Persona has one body and one voice, but its Actions and Process Actions come from two sources: Execution (they are the accepted Workflow's) and Basic
// Knowledge (the expression of its Final Response). The Harmoniser never judges which is better; it applies rules and reports each decision (the Harmonisation Report, PGM-HRP-V1.0):
//   1. Authority: what Execution gives comes first - an Action when the accepted Workflow names it, a Process Action when the Rights allow its kind. What Basic Knowledge gives is expression only.
//   2. Process Actions: only Execution's pass. Basic Knowledge's are dropped, unless a Rule admits their kind (Rules Data: "AdmitExpressive": [kinds]) and the Rights allow it.
//   3. Body: each Action claims a channel (voice, locomotion, body). Two Actions on one channel do not both pass: the one of Execution wins over Basic Knowledge's; Execution's own go in the
//      order of the Workflow (the later is delayed, not lost); two of Basic Knowledge's: the first wins.
//   4. The same Action given twice is merged into one.
// Each call gives at most one Action and one Process Action Request; what is left waits for the next call (a Message carries one Data to a Port).
public sealed class HrmAim : PgmAim
{
    public const string Report = "PGM-HRP-V1.0", Act = "MMM-ACT-V3.0", Pac = "MMM-PAC-V3.0", Wkf = "MMC-WKF-V2.5", Rul = "MMM-RUL-V3.0", Rgt = "MMM-RGT-V3.0", Evt = "MMM-EVT-V3.0";
    private readonly string _execAct, _bknAct, _execPac, _bknPac, _personaPac, _event, _workflowIn, _rulesIn, _rightsIn, _actOut, _pacOut, _reportOut, _ahmOut;
    private JsonObject? _workflow, _rules, _rights;
    private readonly Queue<(JsonObject Item, string Source, string Id)> _actions = new(), _requests = new();
    private readonly List<JsonObject> _decided = new();
    private string _session = "";

    private readonly string _auc, _aucOut;

    public HrmAim(string instanceId, AimPortReader ports) : base(instanceId, ports)
    {
        _execAct = In(Act, 1); _bknAct = In(Act, 2); _execPac = In(Pac, 1); _bknPac = In(Pac, 2); _personaPac = In(Pac, 3); _event = In(Evt);
        _workflowIn = In(Wkf); _rulesIn = In(Rul); _rightsIn = In(Rgt);
        _actOut = Out(Act); _pacOut = Out(Pac); _reportOut = Out(Report); _ahmOut = Out("PGM-AHM-V1.0");
        _auc = In(Auc.Hrm); _aucOut = Out(Auc.Hrm);   // the directive of A-User Control and the status that answers it
    }

    // The channel of the body an Action (the keyword of a Process Action) claims.
    public static string Channel(string? action) => action switch
    {
        "MM-Animate" or "MU-Animate" => "body",
        "MM-Move" or "MU-Move" => "locomotion",
        "MM-Send" or "MU-Send" or "UM-Send" => "voice",
        null or "" => "body",
        var other => other
    };

    private static string Key(JsonObject item) => (string?)item["Action"] ?? ProcessActionKinds.Of(item) ?? (string?)item["DescrMetadata"] ?? "";

    public override Task<Message> ProcessAsync(Message message)
    {
        if (Read(message, _workflowIn) is { } wkf) _workflow = wkf;
        if (Read(message, _rulesIn) is { } rules) _rules = rules;
        if (Read(message, _rightsIn) is { } rights) _rights = rights;
        var session = Session.Of(Read(message, _execAct) ?? Read(message, _execPac) ?? Read(message, _bknAct) ?? _workflow);
        _session = session.SessionId;

        var batchActions = new List<(JsonObject Item, string Source, string Id)>();
        var batchRequests = new List<(JsonObject Item, string Source, string Id)>();
        void Take(string key, string source, bool action)
        {
            if (Read(message, key) is not { } item) return;
            var id = NewId(action ? "act" : "pa");
            (action ? batchActions : batchRequests).Add((item, source, id));
        }
        Take(_execAct, "Execution", true); Take(_bknAct, "BasicKnowledge", true);
        Take(_execPac, "Execution", false); Take(_bknPac, "BasicKnowledge", false);

        var allowed = _rights is null ? AucAim.SliceActions : ProcessActionKinds.Allowed(new JsonArray(_rights.DeepClone()));
        var admitted = (_rules?["RulesData"] as JsonArray ?? []).OfType<JsonObject>().SelectMany(d => d["AdmitExpressive"] as JsonArray ?? []).Select(k => (string?)k).ToHashSet();
        var wdl = (string?)_workflow?["WDL"] ?? "";

        // Process Actions: authority and Rights
        foreach (var (item, source, id) in batchRequests)
        {
            var kind = Key(item);
            if (source == "BasicKnowledge" && !admitted.Contains(kind)) Decide(id, source, "ProcessAction", "dropped", "not_authorised", null);
            else if (!allowed.Contains(kind)) Decide(id, source, "ProcessAction", "dropped", "no_rights", null);
            else { Decide(id, source, "ProcessAction", "passed", null, null); _requests.Enqueue((item, source, id)); }
        }
        // Actions: authority, duplicates, body
        var passed = new List<(JsonObject Item, string Source, string Id, string Channel)>();
        var later = new List<(JsonObject Item, string Source, string Id)>();
        foreach (var (item, source, id) in batchActions.OrderBy(a => a.Source == "Execution" ? 0 : 1))
        {
            var action = (string?)item["Action"] ?? "";
            var channel = Channel(action);
            if (source == "Execution" && (_workflow is null || (wdl.Length > 0 && !wdl.Contains(action, StringComparison.Ordinal))))
            { Decide(id, source, "Action", "dropped", "not_authorised", null); continue; }
            var same = passed.FirstOrDefault(p => p.Channel == channel);
            if (same.Item is not null)
            {
                if (same.Item.ToJsonString() == item.ToJsonString()) Decide(id, source, "Action", "merged", "duplicate", same.Id);
                else if (source == "Execution" && same.Source == "Execution") { Decide(id, source, "Action", "delayed", "timing", same.Id); later.Add((item, source, id)); }
                else Decide(id, source, "Action", "dropped", "body_conflict", same.Id);
                continue;
            }
            passed.Add((item, source, id, channel)); Decide(id, source, "Action", "passed", null, null);
        }
        foreach (var p in passed) _actions.Enqueue((p.Item, p.Source, p.Id));
        foreach (var l in later) _actions.Enqueue(l);

        var outputs = new List<(string, JsonNode?)>();
        if (_actions.Count > 0) { var (a, _, _) = _actions.Dequeue(); outputs.Add((_actOut, Stamp(a, session))); }
        if (_requests.Count > 0) { var (r, _, _) = _requests.Dequeue(); var request = Stamp(r, session);
            outputs.Add((_pacOut, request));
            // PGM-HCI: what leaves the Module for the Autonomous Motion Subsystem leaves in an AMS-HCI Message
            var message0 = new JsonObject { ["Header"] = "PGM-AHM-V1.0", ["AMSHCIMessageID"] = NewId("ahm"), ["AMSHCIMessageTime"] = Time(), ["ProcessActions"] = new JsonArray(request.DeepClone()) };
            outputs.Add((_ahmOut, message0)); }
        if (_decided.Count > 0)
        {
            var report = new JsonObject { ["Header"] = Report };
            session.Stamp(report);
            report["HarmonisationID"] = NewId("hrp"); report["HarmonisationTime"] = Time(); report["Items"] = new JsonArray(_decided.Select(d => (JsonNode)d).ToArray());
            outputs.Add((_reportOut, report));
            _decided.Clear();
        }
        if (Read(message, _auc) is { } directive && Auc.IsRequest(directive)) outputs.Add((_aucOut, Auc.Status(directive)));
        return Done(Give(message, outputs));
    }

    private static JsonObject Stamp(JsonObject item, Session session) => item;

    private void Decide(string id, string source, string kind, string decision, string? reason, string? conflicts)
    {
        var d = new JsonObject { ["ItemID"] = id, ["Source"] = source, ["Kind"] = kind, ["Decision"] = decision };
        if (reason is not null) d["Reason"] = reason;
        if (conflicts is not null) d["ConflictsWith"] = conflicts;
        _decided.Add(d);
    }
}
