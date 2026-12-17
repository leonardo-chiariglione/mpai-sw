using System.Text.Json.Nodes;

namespace Mpai.Pgm;

// The AUC-XXX Data Types (PGM-UCC, UCR, UCK, UCD, UCU, UCP, UCF, UCS): one type per partner of A-User Control, Mode RQ or RS. They differ in the Header and in the names of the
// ID and Time properties, which follow the pattern AUC<partner>ID and AUC<partner>Time.
public static class Auc
{
    public const string Request = "RQ", Response = "RS";

    // The Data Type of each partner: its Header and the acronym its properties use.
    public const string Cxt = "PGM-UCC-V1.0", Prc = "PGM-UCR-V1.0", Bkn = "PGM-UCK-V1.0", Dac = "PGM-UCD-V1.0", Usr = "PGM-UCU-V1.0", Pal = "PGM-UCP-V1.0", Auf = "PGM-UCF-V1.0", Aus = "PGM-UCS-V1.0";

    public static string Acr(string header) => header switch
    {
        Cxt => "CXT", Prc => "PRC", Bkn => "BKN", Dac => "DAC", Usr => "USR", Pal => "PAL", Auf => "AUF", Aus => "AUS", _ => throw new System.ArgumentException(header)
    };

    // A Request (Mode RQ) or a Response (Mode RS) of the partner the Header names, with the properties its Data Type requires of that Mode. For a Response, requestId is the ID of the
    // Request it answers. The Instruction code of a Request is GLA in this slice: the Data Type does not say what the codes mean (open question).
    public static JsonObject Make(string header, string mode, PgmAim.Session session, string? requestId = null, string objective = "Serve the human command")
    {
        var acr = Acr(header);
        var o = new JsonObject { ["Header"] = header, ["Mode"] = mode };
        session.Stamp(o);
        o[$"AUC{acr}ID"] = PgmAim.NewId("auc" + acr.ToLowerInvariant());
        o[$"AUC{acr}Time"] = PgmAim.Time();
        var six = header is Cxt or Prc or Bkn or Dac or Usr or Pal;
        if (mode == Request && six)
        {
            o["Instruction"] = "GLA";
            o["Exchange"] = new JsonObject { ["Phase"] = "new" };
            o["Goal"] = new JsonObject { ["Objective"] = objective };
            switch (header)
            {
                case Prc: o["Operation"] = "generate"; break;
                case Usr: o["Operation"] = "estimate"; break;
                case Pal: o["Operation"] = "align"; break;
                case Dac: o["DomainContext"] = new JsonObject { ["DomainType"] = "building", ["DomainInstance"] = "demo-building" }; break;
            }
        }
        if (mode == Response)
        {
            o["RequestID"] = requestId ?? "";
            if (six) o["GoalUnderstood"] = new JsonObject { ["Objective"] = objective };
            switch (header)
            {
                case Prc: o["PromptState"] = "ready"; break;
                case Bkn: o["DeliberationState"] = "concluded"; break;
                case Usr: o["Engagement"] = new JsonObject { ["Level"] = 0.5, ["Mode"] = "interactive" }; break;
                case Pal: o["AdoptedStance"] = new JsonObject { ["Headline"] = "default A-User state" }; break;
            }
        }
        return o;
    }

    // THE DIALOGUE AIMS OF THE UDA: the directive (Mode RQ) of A-User Control to Translation (TRL), Planning (PLN, PGM-UCN), State Generation (STG), Read-back & Acceptance (RBA), Execution (EXE)
    // or the Harmoniser (HRM), and the status (Mode RS) that answers it.
    public const string Trl = "PGM-UCT-V1.0", Pln = "PGM-UCN-V1.0", Stg = "PGM-UCG-V1.0", Rba = "PGM-UCA-V1.0", Exe = "PGM-UCE-V1.0", Hrm = "PGM-UCH-V1.0";

    // The status that answers a directive of one of these types: achieved, or not with the Reason.
    public static JsonObject Status(JsonObject request, string outcome = "achieved", string? reason = null)
    {
        var header = (string)request["Header"]!;
        var acr = header switch { Trl => "TRL", Pln => "PLN", Stg => "STG", Rba => "RBA", Exe => "EXE", Hrm => "HRM", _ => throw new System.ArgumentException(header) };
        var o = new JsonObject { ["Header"] = header, ["Mode"] = Response };
        PgmAim.Session.Of(request).Stamp(o);
        o[$"AUC{acr}ID"] = PgmAim.NewId("auc" + acr.ToLowerInvariant());
        o[$"AUC{acr}Time"] = PgmAim.Time();
        o["RequestID"] = (string?)request[$"AUC{acr}ID"] ?? "";
        o["Outcome"] = outcome;
        if (outcome != "achieved") o["Reason"] = new JsonObject { ["Code"] = reason ?? "not_permitted", ["Description"] = reason ?? "" };
        return o;
    }

    // A directive (Mode RQ) of A-User Control to one of the dialogue AIMs, under an Instruction its Data Type names (TRA, GST, RBK, ACC, EXE, PAU, HRM or STP).
    public static JsonObject Directive(string header, PgmAim.Session session, string instruction)
    {
        var acr = header switch { Trl => "TRL", Pln => "PLN", Stg => "STG", Rba => "RBA", Exe => "EXE", Hrm => "HRM", _ => throw new System.ArgumentException(header) };
        var o = new JsonObject { ["Header"] = header, ["Mode"] = Request };
        session.Stamp(o);
        o[$"AUC{acr}ID"] = PgmAim.NewId("auc" + acr.ToLowerInvariant());
        o[$"AUC{acr}Time"] = PgmAim.Time();
        o["Instruction"] = instruction;
        o["Exchange"] = new JsonObject { ["Phase"] = "new" };
        return o;
    }

    // The words an AIM of the dialogue says (the read-back, a Workflow's MM-Send): a Final Response with only its Text, which A-User Formation forms into speech. It answers no Request
    // of Basic Knowledge (AUCBKNRequestID is absent), which is how A-User Formation tells it from one of Basic Knowledge's.
    public static JsonObject Words(PgmAim.Session session, string text)
    {
        var o = new JsonObject { ["Header"] = "PGM-FRS-V1.0" };
        session.Stamp(o);
        o["FinalResponseID"] = PgmAim.NewId("frs"); o["FinalResponseTime"] = PgmAim.Time();
        o["Text"] = PgmAim.Text(text);
        return o;
    }

    public static string IdOf(JsonObject o) => (string?)o[$"AUC{Acr((string)o["Header"]!)}ID"] ?? "";

    public static bool IsRequest(JsonObject? o) => (string?)o?["Mode"] == Request;
}
