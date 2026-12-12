using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;

using Mpai.Wdl;

namespace Mpai.Ua;

// THE PROCESS ACTION A 'perform' STEP ASKS FOR, as the Data of MPAI-MMM: a Process Actions Data (MMM-PAT-V2.2) holding the one Process Action, its Request Complements at the
// places (RQ1, RQ2, ...) the schema of that Process Action gives them. The Response is a Process Action (MMM-PAC) with the same identifier.
public static class ProcessActionData
{
    // The Data code of each Process Action, as in the Header of its schema.
    private static readonly Dictionary<string, string> Code = new(StringComparer.Ordinal)
    {
        ["Authenticate"] = "AUP", ["Author"] = "ATP", ["Convert"] = "CVP", ["Discover"] = "DSP", ["Execute"] = "EXP", ["Hide"] = "HDP", ["Identify"] = "IDP", ["Interpret"] = "ITP",
        ["License"] = "LCS", ["MM-Add"] = "2DP", ["MM-Animate"] = "2AP", ["MM-Capture"] = "2CP", ["MM-Move"] = "2MP", ["MM-Send"] = "2SP", ["MU-Actuate"] = "3CP", ["MU-Add"] = "3DP",
        ["MU-Animate"] = "3AP", ["MU-Move"] = "3MP", ["MU-Send"] = "3SP", ["Modify"] = "MDP", ["Post"] = "PTP", ["Property Change"] = "PCP", ["Register"] = "RGP", ["Resolve"] = "RVP",
        ["Rights Change"] = "RCP", ["Transact"] = "TRP", ["UM-Actuate"] = "1AP", ["UM-Capture"] = "1CP", ["UM-Send"] = "1SP", ["Validate"] = "VLP"
    };

    public static string Of(Step step, string id, Func<string, string> fill)
    {
        var action = step.ProcessAction!;
        var name = action.Replace("-", "").Replace(" ", "");
        var rq = new JsonObject();
        var n = 0;
        foreach (var c in step.Complements)
        {
            var value = fill(c.Value);
            var slot = new JsonObject { ["Complement"] = c.Kind };
            switch (action, c.Kind)
            {
                case ("MM-Send", "Nil"):
                    slot["Message"] = new JsonObject
                    {
                        ["Header"] = "MMM-MSG-V3.0", ["MessageID"] = id + "-message", ["MessageData"] = new JsonArray(new JsonObject { ["MessageData"] = value })
                    };
                    rq["RQ1"] = slot; break;
                case ("MM-Send", "To"): slot["To"] = new JsonArray((JsonNode)value); rq["RQ2"] = slot; break;
                case ("MM-Add", "Nil"): slot["Item"] = value; rq["RQ1"] = slot; break;
                case ("MM-Add", "At"): slot["MLocationID"] = value; rq["RQ2"] = slot; break;
                case ("MM-Animate", "At"): slot["MLocationID"] = value; rq["RQ3"] = slot; break;
                case ("MM-Animate", "With"): slot["Stream"] = value; rq["RQ4"] = slot; break;
                // a Property and its value, written "<name>=<value>"
                case ("Property Change", "With"):
                    var at = value.IndexOf('=');
                    slot["Properties"] = new JsonArray(new JsonObject { ["Name"] = at < 0 ? value : value[..at], ["Value"] = at < 0 ? "" : value[(at + 1)..] });
                    rq["RQ12"] = slot; break;
                case ("MU-Actuate", "At"): slot["ULocation"] = value; rq["RQ3"] = slot; break;
                case (_, "Nil"): slot["ItemID"] = value; rq["RQ1"] = slot; break;
                default:
                    slot["ItemID"] = value;
                    rq["RQ" + (2 + n++)] = slot; break;
            }
        }
        var time = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() / 1000.0;
        var pa = new JsonObject
        {
            ["Header"] = "MMM-" + Code[action] + "-V2.2",
            [name + "PAID"] = id,
            ["Time"] = new JsonObject
            {
                ["Header"] = "OSD-STM-V1.5", ["SimpleTimeID"] = id + "-time",
                ["SimpleTimeData"] = new JsonArray(new JsonObject { ["FlagsByte"] = 1, ["StartTime"] = time, ["EndTime"] = time, ["AccuracyMode"] = "single", ["AccuracyPlusMinus"] = 0 })
            },
            [name + "PARQ"] = rq
        };
        return new JsonObject { ["Header"] = step.Port!.DataType, ["ProcessActions"] = new JsonObject { [action] = pa } }.ToJsonString();
    }

    // The Process Action a Process Action Data (MMM-PAC) is about, and its status: null while it has none (a Request to the M-Instance).
    public static (string? Id, bool? Done, string Why) StatusOf(string json)
    {
        if (JsonNode.Parse(json) is not JsonObject pac) return (null, null, "");
        var id = (string?)pac["ProcessActionID"];
        if (pac["PAStatus"] is not JsonArray status || status.Count == 0) return (id, null, "");
        var ack = status.OfType<JsonObject>().Any(s => s.ContainsKey("Ack"));
        return (id, ack, ack ? "" : string.Join(", ", status.OfType<JsonObject>().Select(s => (string?)s["Error"]).Where(e => e is not null)));
    }
}
