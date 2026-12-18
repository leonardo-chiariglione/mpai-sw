using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading.Tasks;

using AIF.Controller;

namespace Mpai.Pgm;

// PGM-PLN-V1.0 - Planning. Composes the Workflow that reaches a Goal. The Goal comes from Basic Knowledge (BKN-PLN), the limits from A-User Control (AUC-PLN), the State from Domain
// Access (Domain Request and Response); its knowledge of the Actions, of the space, of the others and of the Rules is its own data (the setting Planning.Knowledge). It performs no
// Process Action: it composes, and A-User Control and the H-User agree.
public sealed class PlnAim : PgmAim
{
    public const string KnowledgeSetting = "Planning.Knowledge";
    public const string AucPln = "PGM-UCN-V1.0", BknPln = "PGM-KPL-V1.0", Domain = "PGM-DOM-V1.0";
    private const string Mmm = "https://ontologies.mpai.community/MMM4/V3.0/mmm#";
    public const string At = Mmm + "at", OpenState = Mmm + "openState", Serves = Mmm + "serves";
    // The front door of a home: the place it leads into and the place in front of it.
    public const string LeadsInto = Mmm + "leadsInto", LeadsOutTo = Mmm + "leadsOutTo";
    // The context a place or an Item is in: a Doorway within the Room, a Room within the M-Instance.
    public const string Within = Mmm + "within", PlaceOf = Mmm + "placeOf";

    private readonly string _aucIn, _bknIn, _domainIn, _aucOut, _bknOut, _domainOut, _actionOut;
    private readonly Planning _planner;
    private JsonObject? _limits, _query;
    private string _asked = "";

    public PlnAim(string instanceId, AimPortReader ports, string knowledge) : base(instanceId, ports)
    {
        _planner = new Planning(knowledge);
        _aucIn = In(AucPln); _bknIn = In(BknPln); _domainIn = In(Domain);
        _aucOut = Out(AucPln); _bknOut = Out(BknPln); _domainOut = Out(Domain); _actionOut = Out("MMM-ACT-V2.2");
    }

    public override Task<Message> ProcessAsync(Message message)
    {
        var outputs = new List<(string, JsonNode?)>();
        if (Read(message, _aucIn) is { } limits && (string?)limits["Mode"] == Auc.Request) _limits = limits;
        if (Read(message, _bknIn) is { } query && (string?)query["Mode"] == Auc.Request && query["Goal"] is JsonObject) _query = query;

        // Both are here: the State is asked of Domain Access.
        if (_limits is not null && _query is not null && _asked.Length == 0)
        {
            var ask = new JsonObject { ["Header"] = Domain, ["Mode"] = "RQ" };
            Session.Of(_limits).Stamp(ask);
            ask["SourceAIM"] = "PGM-PLN-V1.0"; ask["Subject"] = "planning";
            ask["QueryID"] = _asked = NewId("dom"); ask["QueryTime"] = Time();
            outputs.Add((_domainOut, ask));
        }

        if (Read(message, _domainIn) is { } domain && (string?)domain["Mode"] == Auc.Response && (string?)domain["RequestID"] == _asked && _limits is { } rq && _query is { } goalQuery)
        {
            var goal = (JsonObject)goalQuery["Goal"]!;
            var (facts, me, human) = Facts(domain["State"] as JsonObject);
            var session = Session.Of(rq);
            var planned = me is null ? new Planning.Result(null, "I do not know where I am", false, [], []) : _planner.Plan(goal, facts, me, human ?? "my H-User");

            var rs = new JsonObject { ["Header"] = AucPln, ["Mode"] = "RS" };
            session.Stamp(rs);
            rs["AUCPLNID"] = NewId("aucpln"); rs["AUCPLNTime"] = Time(); rs["RequestID"] = (string?)rq["AUCPLNID"] ?? "";
            rs["Outcome"] = planned.Workflow is null ? "not_achieved" : "achieved";
            if (planned.Workflow is null) rs["Reason"] = new JsonObject { ["Code"] = "insufficient_context", ["Description"] = planned.Reason };
            else
            {
                var workflow = new JsonObject { ["Header"] = "MMC-WKF-V2.5" };
                session.Stamp(workflow);
                workflow["WorkflowID"] = NewId("wkf"); workflow["WorkflowTime"] = Time(); workflow["GoalID"] = (string?)goal["GoalID"] ?? ""; workflow["ProcessID"] = me;
                workflow["Rights"] = new JsonArray(planned.Rights.Select(r => (JsonNode)r).ToArray());
                workflow["WDL"] = planned.Workflow;
                workflow["DescrMetadata"] = string.Join("\n", planned.Lines);
                if ((string?)goal["Language"] is { } language) workflow["Language"] = language;
                if ((string?)goal["ReadBack"] is { } readBack) workflow["ReadBack"] = readBack;
                rs["Workflow"] = workflow;
            }
            outputs.Add((_aucOut, rs));
            // THE ACTIONS OF THE WORKFLOW go to A-User Formation, which forms their animation when A-User Control directs it to proceed (the Process Actions are the steps'
            // own, built by the User Agent from the Workflow). In this slice the one Action A-User Formation animates: MM-Animate, a walk.
            if (planned.Workflow?.Contains("MM-Animate", StringComparison.Ordinal) == true)
                outputs.Add((_actionOut, new JsonObject { ["Header"] = "MMM-ACT-V2.2", ["Action"] = "MM-Animate" }));

            var answer = new JsonObject { ["Header"] = BknPln, ["Mode"] = "RS" };
            session.Stamp(answer);
            answer["DialogID"] = (string?)goalQuery["DialogID"] ?? ""; answer["TurnIndex"] = (int?)goalQuery["TurnIndex"] ?? 0;
            answer["QueryID"] = NewId("kpl"); answer["QueryTime"] = Time(); answer["RequestID"] = (string?)goalQuery["QueryID"] ?? "";
            answer["Outcome"] = planned.Workflow is null ? "not_possible" : "planned";
            if (planned.Reason is not null) answer["Reason"] = planned.Reason;
            outputs.Add((_bknOut, answer));

            _limits = _query = null; _asked = "";
        }
        return Done(Give(message, outputs));
    }

    // The State of Domain Access as the facts Planning searches: where each is, which doors are open, and who serves whom (the one that is to act, and its H-User).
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
