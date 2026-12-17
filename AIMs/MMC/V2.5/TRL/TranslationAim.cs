using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading.Tasks;

using AIF.Controller;
using Mpai.Pgm;

namespace Mpai.Mmc.Trl;

// MMC-TRL-V2.5 - Translation. Turns the sentence of the H-User into the Goal of an order (a Goal of MMC-GOA-V2.5, with the Source ID of whoever gave it in its Provenance). A sentence that is
// not an order is passed on unchanged as a Text Descriptors Object (Not an Order: Prompt Creation and Basic Knowledge answer it as any other sentence); one that cannot be taken further is
// Not Understood, with the reason. The language model is the one the A-User is given; the sentence is the Text Descriptors Object.
public sealed class TranslationAim : PgmAim
{
    private readonly string _tdo, _sdo, _source, _cxd, _onqIn, _auc, _goal, _nun, _notOrder, _onqOut, _aucOut;
    private readonly ILanguageModel _model;

    public TranslationAim(string instanceId, AimPortReader ports, ILanguageModel model) : base(instanceId, ports)
    {
        _model = model;
        _tdo = In("MMC-TDO-V2.5"); _sdo = In("MMC-SDO-V2.5"); _source = In("string"); _cxd = In("PGM-CXD-V1.0"); _onqIn = In("MMC-ONQ-V2.5"); _auc = In(Auc.Trl);
        _goal = Out("MMC-GOA-V2.5"); _nun = Out("MMC-NUN-V2.5"); _notOrder = Out("MMC-TDO-V2.5"); _onqOut = Out("MMC-ONQ-V2.5"); _aucOut = Out(Auc.Trl);
    }

    // The words of a Text Descriptors Object (its inline data).
    public static string TextOf(JsonObject tdo) => string.Concat((tdo["TextDescriptorsData"] as JsonArray ?? []).OfType<JsonObject>().Select(d => (string?)d["Data"]));

    public override async Task<Message> ProcessAsync(Message message)
    {
        var outputs = new List<(string, JsonNode?)>();
        if (Read(message, _auc) is { } rq && Auc.IsRequest(rq)) outputs.Add((_aucOut, Auc.Status(rq)));
        var from = message.Ports.TryGetValue(_source, out var raw) && !string.IsNullOrWhiteSpace(raw) ? (JsonNode.Parse(raw) is JsonValue v && v.TryGetValue<string>(out var s) ? s : raw) : null;
        if (Read(message, _tdo) is { } tdo && TextOf(tdo) is { Length: > 0 } sentence)
        {
            var session = Session.Of(tdo);
            var order = await OrderGoal.Of(_model, sentence, session);
            if (TurnTrace.Enabled) Console.WriteLine($"DIAGTRL sentence=[{sentence}] from=[{from}] order={(order is null ? "null" : "goal")}");
            if (order is null) outputs.Add((_notOrder, tdo));
            else
            {
                var goal = (JsonObject)order.Goal.DeepClone();
                if (from is not null && goal["Provenance"] is JsonObject provenance) provenance["SourceID"] = from;
                outputs.Add((_goal, goal));
            }
        }
        return Give(message, outputs);
    }
}
