using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading.Tasks;

using AIF.Controller;

namespace Mpai.Pgm;

// PGM-IPD-V1.0 - Input Prompt Demultiplexing. Gives each Sub-AIM of Prompt Creation the inputs it uses: each Data that arrives leaves on the Output Port of its Data Type, unchanged.
public sealed class IpdAim : PgmAim
{
    private readonly (string In, string Out)[] _ports;

    public IpdAim(string instanceId, AimPortReader ports) : base(instanceId, ports)
    {
        _ports = new[] { "PGM-CXD-V1.0", Auc.Prc, "PGM-IHI-V1.0", "PGM-KPR-V1.0" }.Select(t => (In(t), Out(t))).ToArray();
    }

    public override Task<Message> ProcessAsync(Message message) =>
        Done(Give(message, _ports.Select(p => (p.Out, (JsonNode?)Read(message, p.In))).ToList()));
}

// PGM-PCX-V1.0 - Prompt Contextualisation. From the Entity State of who spoke and the Context Descriptors it gives Prompt Planning and Formatting what the PC Prompt is made with: the Goal
// (that of the Entity State, when there is one), the Personality and the Propositions about the context. It answers the Request of A-User Control when it has given them. It does not ask
// the Interaction History: nothing here needs it yet.
public sealed class PcxAim : PgmAim
{
    private readonly string _state, _request, _history, _context, _goal, _personality, _proposition, _response, _historyOut;
    private JsonObject? _cxd, _speaker, _pending;

    // The Predicates of the two facts Prompt Planning and Formatting reads.
    public const string WasSaid = "said", IsDescribedAs = "is described as";

    // The tone of the A-User (setting Persona.Tone).
    public const string ToneSetting = "Persona.Tone";
    public string Tone { get; init; } = "neutral";

    public PcxAim(string instanceId, AimPortReader ports) : base(instanceId, ports)
    {
        _state = In("MMC-EST-V2.5"); _request = In(Auc.Prc); _history = In("PGM-IHI-V1.0"); _context = In("PGM-CXD-V1.0");
        _goal = Out("MMC-GOA-V2.5"); _personality = Out("PGM-PRS-V1.0"); _proposition = Out("PGM-PRP-V1.0"); _response = Out(Auc.Prc); _historyOut = Out("PGM-IHI-V1.0");
    }

    public override Task<Message> ProcessAsync(Message message)
    {
        var outputs = new List<(string, JsonNode?)>();
        if (Read(message, _state) is { } state) _speaker = state;
        if (Read(message, _context) is { } cxd) _cxd = cxd;
        if (Read(message, _request) is { } rq && Auc.IsRequest(rq)) _pending = rq;
        if (_cxd is null || _pending is null) return Done(Give(message, outputs));

        var session = Session.Of(_pending);
        if (_speaker?["Goals"] is JsonArray { Count: > 0 } goals && goals[0] is JsonObject goal) outputs.Add((_goal, goal.DeepClone()));
        var facts = new List<(string Subject, string Predicate, string Object)>();
        if (CxtAim.WordsOf(_cxd) is { Length: > 0 } words) facts.Add(("the User", WasSaid, words));
        if ((string?)_cxd["DescrMetadata"] is { Length: > 0 } described) facts.Add(("scene", IsDescribedAs, described));
        if (facts.Count > 0)
        {
            var proposition = new JsonObject { ["Header"] = "PGM-PRP-V1.0" };
            session.Stamp(proposition);
            proposition["PropositionID"] = NewId("prp"); proposition["PropositionTime"] = Time();
            proposition["Propositions"] = new JsonArray(facts.Select((f, i) => (JsonNode)new JsonObject { ["PropositionID"] = $"P{i + 1}", ["Kind"] = "contextual_fact", ["Subject"] = f.Subject, ["Predicate"] = f.Predicate, ["Object"] = f.Object }).ToArray());
            outputs.Add((_proposition, proposition));
        }
        var personality = new JsonObject { ["Header"] = "PGM-PRS-V1.0" };
        session.Stamp(personality);
        personality["PersonalityID"] = NewId("prs"); personality["PersonalityTime"] = Time(); personality["Tone"] = Tone;
        outputs.Add((_personality, personality));
        var response = Auc.Make(Auc.Prc, Auc.Response, session, Auc.IdOf(_pending));
        response["Outcome"] = "achieved";
        outputs.Add((_response, response));
        _cxd = null; _pending = null; _speaker = null;
        return Done(Give(message, outputs));
    }
}
