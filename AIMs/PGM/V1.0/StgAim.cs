using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using System.Text.RegularExpressions;

using AIF.Controller;

namespace Mpai.Pgm;

// PGM-STG-V1.0 - State Generation. Says how things are: the State (MMC-STT-V2.5) of the part of the domain that matters to a Goal, which Planning composes a Workflow from. It holds the State
// the domain gave it (the property Initial: a State with its Relations, set from the Domain Knowledge of the App) and gives it, stamped anew, whenever the Context Descriptors come. What comes
// back of the Workflow (the Exec Report) tells it of the Process Actions that were refused and of a Workflow that failed: each is a Plan Obstacle for Planning. It does not yet change the State
// by what the Context Descriptors describe.
public sealed class StgAim : PgmAim
{
    private readonly string _cxd, _exec, _onqIn, _auc, _state, _obstacle, _onqOut, _aucOut, _domain;
    public JsonObject? Initial { get; set; }

    public StgAim(string instanceId, AimPortReader ports) : base(instanceId, ports)
    {
        _domain = In("MMC-STT-V2.5"); _cxd = In("PGM-CXD-V1.0"); _exec = In("MMC-EXR-V2.5"); _onqIn = In("MMC-ONQ-V2.5"); _auc = In(Auc.Stg);
        _state = Out("MMC-STT-V2.5"); _obstacle = Out("MMC-OBS-V2.5"); _onqOut = Out("MMC-ONQ-V2.5"); _aucOut = Out(Auc.Stg);
    }

    public override Task<Message> ProcessAsync(Message message)
    {
        var outputs = new List<(string, JsonNode?)>();
        // THE STATE THE DOMAIN GIVES (2026-12-17): the User Agent gives the State of the domain as it is now before each Human Command; State Generation holds it as the State it gives.
        if (Read(message, _domain) is { } given) Initial = given;
        var directive = Read(message, _auc);
        if (directive is not null && Auc.IsRequest(directive)) outputs.Add((_aucOut, Auc.Status(directive)));
        // The State is given when the Context Descriptors come and when A-User Control directs it (GST).
        var cxd = Read(message, _cxd);
        var generate = directive is not null && Auc.IsRequest(directive) && (string?)directive["Instruction"] == "GST";
        if (cxd is not null || generate)
        {
            var state = new JsonObject { ["Header"] = "MMC-STT-V2.5" };
            Session.Of(cxd ?? directive).Stamp(state);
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
