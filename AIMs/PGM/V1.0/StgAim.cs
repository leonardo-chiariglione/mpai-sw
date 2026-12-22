using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using System.Text.RegularExpressions;

using AIF.Controller;

namespace Mpai.Pgm;

// PGM-STG-V1.0 - State Generation. Says how things are: the State (MMC-STT-V2.5) of the part of the domain that matters to a Goal, which Planning composes a Workflow from. When the Context
// Descriptors come it asks Domain Access (an Ontology Query), and it gives, stamped anew, the State the Response carries; with none in the Response, the State it already holds (Initial). What comes
// back of the Workflow (the Exec Report) tells it of the Process Actions that were refused and of a Workflow that failed: each is a Plan Obstacle for Planning. It does not yet change the State
// by what the Context Descriptors describe.
public sealed class StgAim : PgmAim
{
    private readonly string _cxd, _exec, _onqIn, _auc, _state, _obstacle, _onqOut, _aucOut;
    public JsonObject? Initial { get; set; }
    // The Ontology Queries asked of Domain Access and not yet answered, each with the session it was asked for.
    private readonly Dictionary<string, Session> _asked = new();

    public StgAim(string instanceId, AimPortReader ports) : base(instanceId, ports)
    {
        _cxd = In("PGM-CXD-V1.0"); _exec = In("MMC-EXR-V2.5"); _onqIn = In("MMC-ONQ-V2.5"); _auc = In(Auc.Stg);
        _state = Out("MMC-STT-V2.5"); _obstacle = Out("MMC-OBS-V2.5"); _onqOut = Out("MMC-ONQ-V2.5"); _aucOut = Out(Auc.Stg);
    }

    public override Task<Message> ProcessAsync(Message message)
    {
        var outputs = new List<(string, JsonNode?)>();
        var directive = Read(message, _auc);
        if (directive is not null && Auc.IsRequest(directive)) outputs.Add((_aucOut, Auc.Status(directive)));
        // The State is asked of Domain Access when the Context Descriptors come and when A-User Control directs it (GST), and given when Domain Access answers.
        var cxd = Read(message, _cxd);
        var generate = directive is not null && Auc.IsRequest(directive) && (string?)directive["Instruction"] == "GST";
        if (cxd is not null || generate)
        {
            var query = new JsonObject { ["Header"] = "MMC-ONQ-V2.5", ["Mode"] = "RQ" };
            var session = Session.Of(cxd ?? directive);
            session.Stamp(query);
            var id = NewId("onq");
            query["OntologyQueryID"] = id; query["OntologyQueryTime"] = Time(); query["Part"] = "ItemsAndSpace";
            _asked[id] = session;
            outputs.Add((_onqOut, query));
        }
        if (Read(message, _onqIn) is { } answer && (string?)answer["Mode"] == "RS" && _asked.Remove((string?)answer["RequestID"] ?? "", out var askedFor))
        {
            if (answer["State"] is JsonObject given) Initial = (JsonObject)given.DeepClone();
            var state = new JsonObject { ["Header"] = "MMC-STT-V2.5" };
            askedFor.Stamp(state);
            state["StateID"] = NewId("stt"); state["StateTime"] = Time();
            state["Relations"] = Initial?["Relations"]?.DeepClone() ?? new JsonArray();
            outputs.Add((_state, state));
        }
        if (Read(message, _exec) is { } report)
        {
            var session = Session.Of(report);
            JsonObject Obstacle(string kind, string reason, string? paId)
            {
                var o = new JsonObject { ["Header"] = "MMC-OBS-V2.5" };
                session.Stamp(o);
                o["PlanObstacleID"] = NewId("obs"); o["PlanObstacleTime"] = Time(); o["Kind"] = kind; o["WorkflowID"] = (string?)report["WorkflowID"] ?? "";
                if (paId is not null) o["ProcessActionID"] = paId;
                o["Reason"] = reason;
                return o;
            }
            var refused = (report["Responses"] as JsonArray ?? []).OfType<JsonObject>().FirstOrDefault(r => (r["PAStatus"]?.ToJsonString() ?? "").Contains("refused", StringComparison.OrdinalIgnoreCase));
            if (refused is not null) outputs.Add((_obstacle, Obstacle("Refused", "a Process Action was refused", ProcessActionKinds.IdOf(refused) ?? (string?)refused["ProcessActionID"])));
            else if ((string?)report["End"]?["Status"] == "failed") outputs.Add((_obstacle, Obstacle("Missing", (string?)report["End"]?["Reason"] ?? "the Workflow failed", null)));
        }
        return Done(Give(message, outputs));
    }
}
