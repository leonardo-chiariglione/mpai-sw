using System.Collections.Generic;
using System.Text.Json.Nodes;
using System.Threading.Tasks;

using AIF.Controller;

namespace Mpai.Pgm;

// PGM-WHR-V1.0 - W-Harmoniser (M3367). Three AIMs propose what the A-User says: Basic Knowledge (its Final Response), Read-back and Acceptance (the steps it asks about) and Execution
// (the words that go with what it does). The Action is decided first, by the A-Harmoniser, and the words follow it: the W-Harmoniser gives A-User Formation one sentence at a time.
// Where several are there together: the words of Execution when an Action or a Process Action was decided, else the read-back (it asks for an answer), else Basic Knowledge's, else
// those of Execution. None is lost: the others follow, one at a time, at the next calls.
public sealed class WhrAim : PgmAim
{
    private const string Words = "PGM-FRS-V1.0";
    private readonly string _basic, _readback, _execution, _action, _request, _out;
    private readonly List<(JsonObject Sentence, int Source)> _waiting = new();
    private bool _decided;

    public WhrAim(string instanceId, AimPortReader ports) : base(instanceId, ports)
    {
        _basic = In(Words); _readback = In("OSD-BTO-V1.5", 1); _execution = In("OSD-BTO-V1.5", 2); _action = In("MMM-ACT-V3.0"); _request = In("MMM-PAC-V3.0");
        _out = Out(Words);
    }

    public override Task<Message> ProcessAsync(Message message)
    {
        if (Read(message, _action) is not null || Read(message, _request) is not null) _decided = true;
        var source = 0;
        foreach (var key in new[] { _basic, _readback, _execution })
        {
            source++;
            // What Read-back and Execution say arrives as a Basic Text Object; A-User Formation is given a Final Response.
            if (Read(message, key) is { } sentence) _waiting.Add((source == 1 ? sentence : Auc.Words(Session.Of(sentence), TextOf(sentence) ?? ""), source));
        }
        if (_waiting.Count == 0) return Done(Give(message, []));

        // the order of choice: 1 Basic Knowledge, 2 read-back, 3 Execution
        int Rank(int from) => from == 3 && _decided ? 0 : from == 2 ? 1 : from == 1 ? 2 : 3;
        var best = 0;
        for (var i = 1; i < _waiting.Count; i++) if (Rank(_waiting[i].Source) < Rank(_waiting[best].Source)) best = i;
        var said = _waiting[best].Sentence;
        _waiting.RemoveAt(best);
        _decided = false;
        return Done(Give(message, [(_out, said)]));
    }
}
