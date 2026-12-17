using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading.Tasks;

using AIF.Controller;
using Mpai.Pgm;

namespace Mpai.Mmc.Pln;

// MMC-PLN-V2.5 - Planning. Composes the Workflow (MMC-WKF-V2.5) that reaches a Goal (MMC-GOA-V2.5) from the State (MMC-STT-V2.5): what it knows of the Actions, the space, the others and the
// Rules is its own data (the setting Planning.Knowledge). It performs no Process Action: it composes, and Read-back & Acceptance and the H-User agree. A Goal for which no Workflow can be composed
// is Not Understood by Planning, with the reason. A Goal waits for the State and the State for a Goal; each is used once for a Workflow. The Rules and the Rights are kept (the Workflow names the
// Rights it needs); the Plan Obstacle and the Exec Report are kept too, but a Workflow is not yet composed anew because of them.
public sealed class PlanningAim : PgmAim
{
    private readonly string _goalIn, _stateIn, _rulesIn, _rightsIn, _obstacleIn, _execIn, _onqIn, _auc, _workflow, _nun, _onqOut, _aucOut;
    private readonly Mpai.Pgm.Planning _planner;
    private JsonObject? _goal, _state;
    public JsonObject? Rules { get; private set; }
    public JsonObject? Rights { get; private set; }
    public JsonObject? Obstacle { get; private set; }

    public PlanningAim(string instanceId, AimPortReader ports, string knowledge) : base(instanceId, ports)
    {
        _planner = new Mpai.Pgm.Planning(knowledge);
        _goalIn = In("MMC-GOA-V2.5"); _stateIn = In("MMC-STT-V2.5"); _rulesIn = In("MMM-RUL-V3.0"); _rightsIn = In("MMM-RGT-V3.0"); _obstacleIn = In("MMC-OBS-V2.5");
        _execIn = In("MMC-EXR-V2.5"); _onqIn = In("MMC-ONQ-V2.5"); _auc = In(Auc.Pln);
        _workflow = Out("MMC-WKF-V2.5"); _nun = Out("MMC-NUN-V2.5"); _onqOut = Out("MMC-ONQ-V2.5"); _aucOut = Out(Auc.Pln);
    }

    public override Task<Message> ProcessAsync(Message message)
    {
        var outputs = new List<(string, JsonNode?)>();
        if (Read(message, _auc) is { } rq && Auc.IsRequest(rq))
        {
            if ((string?)rq["Instruction"] == "STP") _goal = null;
            outputs.Add((_aucOut, Auc.Status(rq)));
        }
        if (Read(message, _goalIn) is { } goal) _goal = goal;
        if (Read(message, _stateIn) is { } state) _state = state;
        if (Read(message, _rulesIn) is { } rules) Rules = rules;
        if (Read(message, _rightsIn) is { } rights) Rights = rights;
        if (Read(message, _obstacleIn) is { } obstacle) Obstacle = obstacle;

        if (AIF.Controller.TurnTrace.Enabled) Console.WriteLine($"DIAGPLN goal={_goal is not null} state={_state is not null}");
        if (_goal is not null && _state is not null)
        {
            var (facts, me, human) = PlnAim.Facts(_state);
            var session = Session.Of(_goal);
            var planned = me is null ? new Mpai.Pgm.Planning.Result(null, "I do not know where I am", false, [], []) : _planner.Plan(_goal, facts, me, human ?? "my H-User");
            if (AIF.Controller.TurnTrace.Enabled) Console.WriteLine($"DIAGPLN planned workflow={(planned.Workflow is null ? "none" : "yes")} reason=[{planned.Reason}] me=[{me}] human=[{human}] facts={facts.Count()}");
            if (planned.Workflow is null)
            {
                var nun = new JsonObject { ["Header"] = "MMC-NUN-V2.5" };
                session.Stamp(nun);
                nun["NotUnderstoodID"] = NewId("nun"); nun["NotUnderstoodTime"] = Time(); nun["From"] = "Planning";
                nun["GoalID"] = (string?)_goal["GoalID"] ?? ""; nun["Reason"] = planned.Reason ?? "no Workflow reaches the Goal";
                outputs.Add((_nun, nun));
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
        }
        return Done(Give(message, outputs));
    }
}
