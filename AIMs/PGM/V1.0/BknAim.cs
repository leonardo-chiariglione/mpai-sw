using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading.Tasks;

using AIF.Controller;

namespace Mpai.Pgm;

// PGM-BKN-V1.0 - Basic Knowledge. The one AIM of the A-User that is not a composite: it consults its partners (Prompt Creation, Domain Access, User State Refinement, Personality
// Alignment) in a turn of queries and responses, then asks the language model, and gives its Final Response to A-User Formation ONLY (never to A-User Control, never to the
// M-Instance); to A-User Control it gives the response to its Request, which names the Final Response.
//
// The language model is the AIM's configuration, not its code: the model name is a setting of the implementation.
public sealed class BknAim : PgmAim
{
    // Where things are, as the PC Prompt says it: what its scene context (the Context Descriptors) says of the scene.
    private static string? SceneOf(JsonObject prompt) => (string?)prompt["SceneContext"]?["DescrMetadata"];

    public const string PersonaSetting = "Persona.ItemId";

    private readonly string _request, _prompt, _prcIn, _dacIn, _usrIn, _palIn, _final, _response, _prcOut, _dacOut, _usrOut, _palOut;
    private readonly ILanguageModel _model;
    private readonly string _persona;

    private JsonObject? _pendingRequest, _pendingPrompt;
    private JsonObject? _lastPrompt;      // the PC Prompt of the last deliberation: a continuation Request (a Condition that now holds) is concluded on it
    private JsonObject? _wordsToCome;     // what the A-User says once the Process Actions of a Condition that held are done: the Text and its Communicative Functions

    // The Constraint of a continuation Request that reports the Process Actions of the last Final Response done (M3313 4: the greeting when the door is open).
    public const string ActionsDone = "Process Actions done: ";
    private bool _consulting;
    private string _dialog = "";
    private readonly Dictionary<string, JsonObject> _answers = new();
    // The last grounding Domain Access gave (its BKN-DAC Answer): the Items and the M-Locations of the domain, and what is known of them; kept for a continuation.
    private JsonObject? _grounding;
    public const string MmmItem = "https://ontologies.mpai.community/MMM4/V3.0/mmm#Item", MmmMLocation = "https://ontologies.mpai.community/MMM4/V3.0/mmm#MLocation";
    // N-56: an Audio Object the A-User may MM-Add (play), and a U-Location where a human is (MU-Actuate renders to it), as the Domain Knowledge types them.
    public const string OsdAudioObject = "https://ontologies.mpai.community/OSD/V1.5/osd#AudioObject", MmmULocation = "https://ontologies.mpai.community/MMM4/V3.0/mmm#ULocation";
    // The Process Actions besides Property Change and MM-Animate that Basic Knowledge forms when they are allowed, each with its small form (N-56).
    public static readonly string[] FormedActions = ["MM-Add", "MU-Actuate"];

    public BknAim(string instanceId, AimPortReader ports, ILanguageModel model, string persona = "a-user-persona") : base(instanceId, ports)
    {
        _model = model; _persona = persona;
        _request = In(Auc.Bkn); _prompt = In("PGM-PCP-V1.0"); _prcIn = In("PGM-KPR-V1.0"); _dacIn = In("PGM-KDA-V1.0"); _usrIn = In("PGM-KUS-V1.0"); _palIn = In("PGM-KPA-V1.0");
        _plnIn = In("PGM-KPL-V1.0"); _plnOut = Out("PGM-KPL-V1.0");
        _final = Out("PGM-FRS-V1.0"); Out("MMM-ACT-V3.0"); Out("MMM-PAC-V3.0");   // its own Actions and Process Actions, for the Harmoniser (nothing is sent yet)
        _response = Out(Auc.Bkn); _prcOut = Out("PGM-KPR-V1.0"); _dacOut = Out("PGM-KDA-V1.0"); _usrOut = Out("PGM-KUS-V1.0"); _palOut = Out("PGM-KPA-V1.0");
    }

    public override async Task<Message> ProcessAsync(Message message)
    {
        if (Read(message, _request) is { } rq && Auc.IsRequest(rq)) _pendingRequest = rq;
        if (Read(message, _prompt) is { } pcp) _pendingPrompt = pcp;
        Read(message, _plnIn);          // Planning's answer to Basic Knowledge: the Workflow itself goes to A-User Control
        foreach (var (key, header) in new[] { (_prcIn, "PGM-KPR-V1.0"), (_dacIn, "PGM-KDA-V1.0"), (_usrIn, "PGM-KUS-V1.0"), (_palIn, "PGM-KPA-V1.0") })
            if (Read(message, key) is { } a && (string?)a["Mode"] == "RS") _answers[header] = a;

        var outputs = new List<(string, JsonNode?)>();

        // A CONDITION THAT NOW HOLDS. A-User Control kept a goal pending (its Condition is in the Constraints of the Goal BKN understood); when Context Description reports the
        // event, it sends a continuation Request, the Condition held in the Constraints of the Goal. BKN concludes it on the PC Prompt of the command, without a new consultation.
        // The Process Actions of a Condition that held are done: the words that come after them, in a Final Response of their own (no model is asked).
        if (_pendingRequest is { } done && (string?)done["Exchange"]?["Phase"] == "continuation"
            && ((done["Goal"]?["Constraints"] as JsonArray)?.Select(x => (string?)x) ?? []).Any(c => c is not null && c.StartsWith(ActionsDone, StringComparison.Ordinal)))
        {
            _pendingRequest = null;
            var session = Session.Of(done);
            var rs = Auc.Make(Auc.Bkn, Auc.Response, session, Auc.IdOf(done));
            rs["Outcome"] = "achieved";
            rs["DeliberationState"] = "concluded";
            rs["ActionsOutcome"] = new JsonObject { ["Outcome"] = "not_requested", ["StepCount"] = 0 };
            if (_wordsToCome is { } words)
            {
                _wordsToCome = null;
                var fr2 = new JsonObject { ["Header"] = "PGM-FRS-V1.0" };
                session.Stamp(fr2);
                fr2["FinalResponseID"] = NewId("frs");
                fr2["FinalResponseTime"] = Time();
                fr2["AUCBKNRequestID"] = Auc.IdOf(done);
                fr2["DialogID"] = _dialog;
                foreach (var (k, v) in words) fr2[k] = v?.DeepClone();
                rs["Conclusion"] = new JsonObject { ["Headline"] = TextOf(words["Text"] as JsonObject) ?? "", ["FinalResponseID"] = (string)fr2["FinalResponseID"]! };
                outputs.Add((_final, fr2));
            }
            outputs.Add((_response, rs));
            return Give(message, outputs);
        }
        // WHAT A STEP OF A WORKFLOW SAYS: given as the Final Response, for A-User Formation to form the speech.
        if (_pendingRequest is { } toForm && (toForm["Goal"]?["Constraints"] as JsonArray)?.Select(x => (string?)x)
                .FirstOrDefault(c => c?.StartsWith(AucAim.Say, StringComparison.Ordinal) == true) is { } line2)
        {
            _pendingRequest = null;
            outputs.AddRange(Spoken(toForm, line2[AucAim.Say.Length..]));
            return Give(message, outputs);
        }
        // THE WORKFLOW OF AN ORDER, said to the H-User: what the A-User will do, that it does it or does not, or why it cannot.
        if (_pendingRequest is { } about && (about["Goal"]?["Constraints"] as JsonArray)?.Select(x => (string?)x)
                .FirstOrDefault(c => c?.StartsWith("Workflow: ", StringComparison.Ordinal) == true) is { } what && _order is { } order)
        {
            _pendingRequest = null;
            // in the language of the order (N-86, 2026-12-13); the reason Planning gives is in English (its knowledge is)
            var words = what == AucAim.WorkflowReady ? OrderGoal.ReadBack(order)
                      : what == AucAim.WorkflowAccepted ? OrderGoal.Reply(order, "Accepted")
                      : what == AucAim.WorkflowRefused ? OrderGoal.Reply(order, "Refused")
                      : OrderGoal.Reply(order, "Cannot", what[AucAim.WorkflowNone.Length..]);
            outputs.AddRange(Spoken(about, words));
            return Give(message, outputs);
        }
        // Somebody else said something to the A-User (OthersSpeech).
        if (_pendingRequest is { } heardRequest && (heardRequest["Goal"]?["Constraints"] as JsonArray)?.Select(x => (string?)x)
                .FirstOrDefault(c => c?.StartsWith(OthersSpeech.SaidBy, StringComparison.Ordinal) == true) is { } line)
        {
            _pendingRequest = null;
            outputs.AddRange(await AnswerOther(heardRequest, line));
            return Give(message, outputs);
        }
        if (!_consulting && _pendingPrompt is null && _pendingRequest is { } cont&& (string?)cont["Exchange"]?["Phase"] == "continuation" && _lastPrompt is not null)
        {
            _pendingRequest = null;
            outputs.AddRange(await Conclude(cont, _lastPrompt));
            return Give(message, outputs);
        }
        // TRANSLATION (PGM-AUA 4.4): an order made of steps Planning knows is a Goal, given to Planning; A-User Control is told that it is to be planned.
        if (PlansOrders && !_consulting && _pendingRequest is { } fresh && _pendingPrompt is { } asked && !AsksNothing(asked) && (string?)fresh["Exchange"]?["Phase"] == "new"
            && await OrderGoal.Of(_model, (string?)asked["Prompt"] ?? "", Session.Of(fresh)) is { } found)
        {
            _order = found;
            _dialog = (string?)asked["DialogID"] ?? Auc.IdOf(fresh);
            _pendingRequest = null; _pendingPrompt = null; _lastPrompt = asked;
            var goal = Knowledge.Query("PGM-KPL-V1.0", Session.Of(fresh), _dialog, 0); goal["Kind"] = "plan"; goal["Goal"] = found.Goal;
            outputs.Add((_plnOut, goal));
            var planning = Auc.Make(Auc.Bkn, Auc.Response, Session.Of(fresh), Auc.IdOf(fresh));
            planning["DeliberationState"] = "deliberating";
            planning["GoalUnderstood"] = new JsonObject { ["Objective"] = (string?)asked["Prompt"] ?? "", ["Constraints"] = new JsonArray((JsonNode)AucAim.Plan) };
            outputs.Add((_response, planning));
            return Give(message, outputs);
        }
        // Turn 1: the request and the prompt are here - ask the four partners.
        if (!_consulting && _pendingRequest is not null && _pendingPrompt is not null)
        {
            _consulting = true;
            var session = Session.Of(_pendingRequest);
            _dialog = (string?)_pendingPrompt["DialogID"] ?? Auc.IdOf(_pendingRequest);
            var q = Knowledge.Query("PGM-KPR-V1.0", session, _dialog, 1); q["Kind"] = "action_context"; q["Question"] = "What may the A-User do, and how many steps?";
            outputs.Add((_prcOut, q));
            // Domain Access grounds what the human said in the domain: the things it names, and those the A-User may act on or go to (2026-11-30).
            var d = Knowledge.Query("PGM-KDA-V1.0", session, _dialog, 1); d["Kind"] = "semantic_grounding"; d["Question"] = (string?)_pendingPrompt["Prompt"] ?? "";
            outputs.Add((_dacOut, d));
            outputs.Add((_usrOut, Knowledge.Query("PGM-KUS-V1.0", session, _dialog, 1)));
            outputs.Add((_palOut, Knowledge.Query("PGM-KPA-V1.0", session, _dialog, 1)));
        }

        // Turn 2: the four answers are here - the model answers.
        if (_consulting && _answers.Count == 4 && _pendingRequest is not null && _pendingPrompt is not null)
        {
            var request = _pendingRequest; var prompt = _pendingPrompt;
            _grounding = _answers.GetValueOrDefault("PGM-KDA-V1.0");
            _pendingRequest = null; _pendingPrompt = null; _consulting = false; _answers.Clear();
            _lastPrompt = prompt;
// one that only forbids is answered here, for nothing else will
            if (LeavesInstructionsToTranslation && !AsksNothing(prompt) && !Forbids(prompt) && await OrderGoal.IsInstructionAsync(_model, (string?)prompt["Prompt"] ?? ""))
            {
                var quiet = Auc.Make(Auc.Bkn, Auc.Response, Session.Of(request), Auc.IdOf(request));
                quiet["Outcome"] = "achieved"; quiet["DeliberationState"] = "concluded"; quiet["ActionsOutcome"] = new JsonObject { ["Outcome"] = "not_requested", ["StepCount"] = 0 };
                outputs.Add((_response, quiet));
            }
            else outputs.AddRange(await Conclude(request, prompt));
        }
        return Give(message, outputs);
    }


    // A QUESTION IS ANSWERED, NOT CARRIED OUT (M3369 H1, 2026-12-27: "is the door open?" was taken for an opening, and nothing was said): when no Proposition of the sentence is an action, there is
    // nothing to act on, nor to plan. The same for "stop" and "wait a moment".
    private static bool AsksNothing(JsonObject prompt) => prompt["Propositions"] is JsonArray { Count: > 0 } said && said.OfType<JsonObject>().All(p => (string?)p["Predicate"] is "is" or "not is" || (string?)p["Predicate"] is "stop" or "wait" && ((string?)p["Object"] ?? "").Length == 0);

    // Whether all the sentence asks to be done it asks not to be done.
    private static bool Forbids(JsonObject prompt) => (prompt["Propositions"] as JsonArray)?.OfType<JsonObject>().Where(p => (string?)p["Subject"] == "A-User").ToList() is { Count: > 0 } asked
        && asked.All(p => ((string?)p["Predicate"])?.StartsWith("not ", StringComparison.Ordinal) == true);

    private OrderGoal.Order? _order;       // the order being planned, or planned last
    private readonly string _plnIn, _plnOut;

    // Words of the A-User to its H-User, with nothing to do: a Final Response and the Response that concludes the Request.
    private List<(string, JsonNode?)> Spoken(JsonObject request, string words)
    {
        var session = Session.Of(request);
        var fr = new JsonObject { ["Header"] = "PGM-FRS-V1.0" };
        session.Stamp(fr);
        fr["FinalResponseID"] = NewId("frs");
        fr["FinalResponseTime"] = Time();
        fr["AUCBKNRequestID"] = Auc.IdOf(request);
        fr["DialogID"] = _dialog;
        fr["Text"] = Text(words);
        var rs = Auc.Make(Auc.Bkn, Auc.Response, session, Auc.IdOf(request));
        rs["Outcome"] = "achieved";
        rs["DeliberationState"] = "concluded";
        rs["Conclusion"] = new JsonObject { ["Headline"] = words, ["FinalResponseID"] = (string)fr["FinalResponseID"]! };
        rs["ActionsOutcome"] = new JsonObject { ["Outcome"] = "not_requested", ["StepCount"] = 0 };
        return [(_final, fr), (_response, rs)];
    }

    private string? _asker;      // somebody whose request was reported to the human, and waits for the answer
    private int _answered;       // how many ANSWERS were given to others since the human's last command: two A-Users do not talk for ever
    private const int MostAnswers = 20;

    private int _company;        // the things a visitor kept company has said

    private async Task<List<(string, JsonNode?)>> AnswerOther(JsonObject request, string line)
    {
        var session = Session.Of(request);
        var order = (string?)request["Goal"]?["Objective"] ?? "";
        var colon = line.IndexOf(':');
        var speaker = colon > OthersSpeech.SaidBy.Length ? line[OthersSpeech.SaidBy.Length..colon] : "Somebody";
        var said = line[(colon + 1)..].Trim();
        var response = Auc.Make(Auc.Bkn, Auc.Response, session, Auc.IdOf(request));
        response["Outcome"] = "achieved";
        response["DeliberationState"] = "concluded";
        response["ActionsOutcome"] = new JsonObject { ["Outcome"] = "not_requested", ["StepCount"] = 0 };
        // the User Agent marks what is said to an A-User that keeps somebody company (a Workflow that waits for the human runs)
        var company = speaker.StartsWith(OthersSpeech.Company, StringComparison.Ordinal);
        if (company) speaker = speaker[OthersSpeech.Company.Length..];
        _company = company ? _company + 1 : 0;
        company &= _company <= 40;      // no conversation is for ever
        if (said.Length == 0 || OthersSpeech.IsStock(said) || !company && _answered >= MostAnswers) return [(_response, response)];
        // THE SPEAKER IS NOT RECOGNISED as a human recognises somebody known (2026-12-07): its human is told what was said, by the visitor (when the command is about one) or by somebody,
        // never under a name the A-User did not recognise.
        var whom = System.Text.RegularExpressions.Regex.IsMatch(order, @"\bvisitor\b|\b(?:when|if)\b[^,]*\b(?:bell|rings?|knocks?)\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase) ? "The visitor" : "Somebody";

        string reply, report = "";
        // THE VISITOR IS KEPT COMPANY (2026-12-26): what it says is answered, a question or not, and it is asked in turn
        if (company && OthersSpeech.Classify(order, said) != OthersSpeech.Kind.Against)
        {
            var me = _persona.Split('-')[0];
            if (OthersSpeech.AsksWho(said)) reply = "I am " + me + ".";
            else
                try
                {
                    var answer = new JsonObject { ["type"] = "object", ["additionalProperties"] = false, ["required"] = new JsonArray("reply"), ["properties"] = new JsonObject { ["reply"] = new JsonObject { ["type"] = "string" } } };
                    var host = "You are " + me + ", an assistant. Your human asked you to keep a visitor company until your human arrives. The visitor says something to you. 'reply' is one or two short friendly sentences. " +
                               "Answer a question from what you know: your human is on the way here. If you do not know, say that you do not know. Say nothing else about your human and promise nothing. " +
                               (_company % 2 == 0 ? "End with one simple friendly question to the visitor." : "Do not ask a question.");
                    reply = (string?)(JsonNode.Parse(await _model.AnswerAsync(host, said, answer)) as JsonObject)?["reply"] ?? "";
                }
                catch (Exception) { reply = ""; }
        }
        else switch (OthersSpeech.Classify(order, said))
        {
            case OthersSpeech.Kind.Against: reply = OthersSpeech.MayNot; break;
            case OthersSpeech.Kind.Outside: reply = OthersSpeech.WillReport; report = whom + " asks: " + said; _asker = speaker; break;
            case OthersSpeech.Kind.Covered: reply = OthersSpeech.Will; break;
            default:
                var self = _persona.Split('-')[0];
                if (OthersSpeech.AsksWho(said)) reply = "I am " + self + ".";
                // only a question is answered (2026-12-07: "Opening the door now." was answered "Can I help you?", and so on)
                else if (!said.EndsWith('?')) reply = "";
                else
                    try
                    {
                        var schema = new JsonObject { ["type"] = "object", ["additionalProperties"] = false, ["required"] = new JsonArray("reply"), ["properties"] = new JsonObject { ["reply"] = new JsonObject { ["type"] = "string" } } };
                        var system = "You are " + self + ", an assistant. Your human told you: '" + order + "'. Somebody who is not your human, and whom you do not recognise, says something to you. " +
                                     "'reply' is one short polite sentence in answer. Promise nothing, do nothing, and say nothing about your human.";
                        reply = (string?)(JsonNode.Parse(await _model.AnswerAsync(system, said, schema)) as JsonObject)?["reply"] ?? "";
                    }
                    catch (Exception) { reply = ""; }
                // the human is told when the command asks to be told ("tell me"), not "tell your identity" to whoever asks
                // WHO IT IS is what the visitor answered ("I am Leo."): the human is told "The Visitor is Leo." - a name given by the speaker itself, as it gave it.
                if (System.Text.RegularExpressions.Regex.IsMatch(order, @"\b(?:tell me|let me know|inform me|notify me|warn me|call me)\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase))
                    report = IdentityGiven(said) is { } named && whom == "The visitor" ? "The Visitor is " + named + "." : whom + " says: " + said;
                break;
        }

        // an answer is counted when one is given, not for every thing heard (2026-12-27: Pete had heard two things and ignored "How are you today?")
        if (reply.Length > 0) _answered++;
        var fr = new JsonObject { ["Header"] = "PGM-FRS-V1.0" };
        session.Stamp(fr);
        fr["FinalResponseID"] = NewId("frs");
        fr["FinalResponseTime"] = Time();
        fr["AUCBKNRequestID"] = Auc.IdOf(request);
        fr["DialogID"] = _dialog;
        var allowed = (request["Actions"]?["Allowed"] as JsonArray)?.Select(x => (string?)x).ToArray() ?? [];
        var humans = DacAim.OfType(_grounding, MmmULocation);
        _wordsToCome = null;
        if (report.Length > 0 && allowed.Contains("MU-Actuate") && humans.Length > 0)
        {
            // the one Process Action: the human is told; the words to the other come after it
            // ...as a Message too (MM-Send to the human, when the Rights allow it), besides the words rendered to the human
            var told = new JsonObject { ["MU-Actuate"] = Tell("pa1", humans[0], report) };
            if (allowed.Contains("MM-Send")) told["MM-Send"] = Send("pa2", humans[0], report);
            fr["ProcessActions"] = new JsonObject { ["Header"] = "MMM-PAT-V3.0", ["MEnvironmentTime"] = Time(), ["ProcessActions"] = told };
            response["ActionsOutcome"] = new JsonObject { ["Outcome"] = "produced", ["StepCount"] = told.Count };
            if (reply.Length > 0) _wordsToCome = new JsonObject { ["Text"] = Text(reply) };
            else fr["Text"] = Text("");
        }
        else if (reply.Length > 0) fr["Text"] = Text(reply);
        else return [(_response, response)];
        response["Conclusion"] = new JsonObject { ["Headline"] = reply, ["FinalResponseID"] = (string)fr["FinalResponseID"]! };
        return [(_final, fr), (_response, response)];
    }

    // What a speaker says of itself: "I am Leo." / "I'm Leo" (a name, as it was said).
    public static string? IdentityGiven(string said) =>
        System.Text.RegularExpressions.Regex.Match(said, @"\bI(?:'m| am)\s+(?:the\s+|called\s+|a\s+)?([A-Z][\w-]*)") is { Success: true } m ? m.Groups[1].Value : null;

    // MM-Send of a Message to the human (MMM-TEC): RQ1 Nil the Message, RQ2 To the human (its U-Location names it; the User Agent finds the human's Process).
    private static JsonObject Send(string id, string to, string words) => new()
    {
        ["Header"] = "MMM-2SP-V3.0", ["MMSendPAID"] = NewId(id), ["Time"] = Time(),
        ["MMSendPARQ"] = new JsonObject
        {
            ["RQ1"] = new JsonObject
            {
                ["Complement"] = "Nil",
                ["Message"] = new JsonObject { ["Header"] = "MMM-MSG-V3.0", ["MessageID"] = NewId("msg"), ["MessageData"] = new JsonArray(new JsonObject { ["MessageData"] = words }) }
            },
            ["RQ2"] = new JsonObject { ["Complement"] = "To", ["To"] = new JsonArray(to) }
        }
    };

    private static JsonObject Tell(string id, string to, string words) => new()
    {
        ["Header"] = "MMM-3CP-V3.0", ["MUActuatePAID"] = NewId(id), ["Time"] = Time(),
        ["MUActuatePARQ"] = new JsonObject
        {
            ["RQ1"] = new JsonObject { ["Complement"] = "Nil", ["ItemID"] = NewId("spk") },
            ["RQ3"] = new JsonObject { ["Complement"] = "At", ["ULocation"] = to },
            ["RQ8"] = new JsonObject { ["Complement"] = "With", ["Text"] = Text(words) }
        }
    };

    // ---- the Communicative Functions (M3308 3.5)-----------------------------------------------------------------------------------------------------

    // The highest Level this Basic Knowledge produces (a setting of the implementation, Bkn.Level; 1 by default, as M3308 3.6 proposes for the models of the reference software).
    public const string LevelSetting = "Bkn.Level";
    // Orders become Goals for Planning (setting Bkn.Orders = "Plan"): where Domain Access gives the State Planning reads.
    public const string OrdersSetting = "Bkn.Orders", PlanOrders = "Plan";
    // WHAT IS ASKED OF THE A-USER IS TRANSLATION'S (2026-12-17): where Translation takes every instruction (a Goal, or Not Understood with what the ontologies hold), Basic Knowledge does not answer
    // one as a conversation: it invented an invitation and a link for "send an MMM meeting notice". It answers questions, greetings and statements.
    public const string InstructionsSetting = "Bkn.InstructionsToTranslation";
    public bool LeavesInstructionsToTranslation { get; init; }
    public bool PlansOrders { get; init; }
    public int LevelDeclared { get; init; } = 1;

    // WHAT THE WORDS OF A COMMAND ASK FOR (English). A negated request ("do not open the door", "don't play") is taken out before the words are read.
    // WHAT IS WAITED FOR IS NOT ORDERED (2026-12-08: "ring the bell, wait for the door to open" made the A-User go inside and open the door itself).
    public static string WithoutWaiting(string said) => System.Text.RegularExpressions.Regex.Replace(said,
        @"\bwait(?:ing)?\s+(?:for|until|till)\b[^,.;]*?\b(?:to\s+(?:be\s+)?(?:open(?:ed)?|close[d]?)|opens?|(?:is|has been)\s+(?:open(?:ed)?|closed))\b", " ",
        System.Text.RegularExpressions.RegexOptions.IgnoreCase);

    public static (bool Change, bool Walk, bool Play, bool Tell, bool Say) Asked(string said)
    {
        var t = " " + System.Text.RegularExpressions.Regex.Replace(WithoutWaiting(said).ToLowerInvariant(),@"[^a-z' ]", " ") + " ";
        t = System.Text.RegularExpressions.Regex.Replace(t, @"\b(?:do not|don't|dont|never|no need to|without)\s+(?:\w+\s+){0,1}?\w+(?:\s+the\s+\w+)?", " ");
        bool Has(string words) => System.Text.RegularExpressions.Regex.IsMatch(t, @"\b(?:" + words + @")\b");
        var change = Has(@"open|close|shut|lock|unlock|switch|turn on|turn off|let (?:\w+ )*in");
        var walk = change || Has("go|goes|walk|come|move|answer|meet|get up|leave|step out|stand in front|stand outside");
        var play = Has("play|music|song|ring|knock");       // ring the bell, knock at the door: a sound made (2026-12-01); "rings", "knocks" - a condition - are other words
        var tell = Has("tell|let me know|inform|notify|warn|call me");
        var say = Has("say|greet|welcome|hello|hi|ask");
        return (change, walk, play, tell, say);
    }

    // A command for later, said back: its condition and what it asks, the human's "me" and "my" turned to "you" and "your". Null when the command has no words beside the condition.
    public static string? Restated(string said, string conditionEvent)
    {
        var rest = System.Text.RegularExpressions.Regex.Replace(said.Trim().TrimEnd('.', '!'), @"^(?:please\s+)?(?:if|when|whenever|as soon as|once)\s+[^,]*,\s*", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        if (rest.Length == 0 || rest.Equals(said.Trim().TrimEnd('.', '!'), StringComparison.OrdinalIgnoreCase) && rest.Contains(conditionEvent, StringComparison.OrdinalIgnoreCase)) return null;
        rest = System.Text.RegularExpressions.Regex.Replace(rest, @"^(?:please\s+)", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        // Both ways at once (2026-12-07: Leo said back "if you are asked, tell your identity"): the A-User's "you" and "your" are "I" and "my", the human's "me" and "my" are "you" and "your".
        rest = System.Text.RegularExpressions.Regex.Replace(rest, @"\b(?:you are|you're|are you|(?<object>tell|ask|asks|give|call|let|show|to|for|with) you|you|yourself|your|myself|me|my)\b", w =>
            w.Groups["object"].Success ? w.Groups["object"].Value + " me" : w.Value.ToLowerInvariant() switch
            {
                "you are" or "you're" => "I am", "are you" => "am I", "you" => "I", "yourself" => "myself", "your" => "my", "myself" => "yourself", "me" => "you", _ => "your"
            }, System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        rest = System.Text.RegularExpressions.Regex.Replace(rest, @"^just\s+", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        rest = System.Text.RegularExpressions.Regex.Replace(rest, @"^(?:do not|don't)\s+([^:;]+)[:;]\s*(?:just\s+)?", "I will not $1; I will ", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        var will = rest.StartsWith("I will ", StringComparison.Ordinal) ? rest : "I will " + (rest.StartsWith("I ", StringComparison.Ordinal) ? rest[0] : char.ToLowerInvariant(rest[0])) + rest[1..];
        return "All right: when " + conditionEvent + ", " + will + ".";
    }

    private async Task<List<(string, JsonNode?)>> Conclude(JsonObject request, JsonObject prompt)
    {
        var session = Session.Of(request);
        var allowed = (request["Actions"]?["Allowed"] as JsonArray)?.Select(x => (string?)x).Where(x => x is not null).Select(x => x!).ToArray();
        if (allowed is not { Length: > 0 }) allowed = ["Property Change", "MM-Animate"];
        var said = (string?)prompt["Prompt"] ?? "";

        // The Level: what A-User Control requested, no higher than this AIM declares; the Functions: those A-User Control allows that the Persona can perform (PC Prompt).
        var levelRequested = (int?)request["Actions"]?["FunctionLevel"] ?? 0;
        var level = Math.Min(levelRequested, LevelDeclared);
        var context = prompt["ActionContext"] as JsonObject;
        static string[] Strings(JsonNode? n) => (n as JsonArray)?.Select(x => (string?)x).Where(x => x is not null).Select(x => x!).ToArray() ?? [];
        var functionsAllowed = Strings(request["Actions"]?["Functions"]);
        if (functionsAllowed.Length == 0) functionsAllowed = Communicative.Functions;
        var personaFunctions = Strings(context?["Functions"]);
        var functions = personaFunctions.Length > 0 ? functionsAllowed.Intersect(personaFunctions).ToArray() : functionsAllowed;
        var personaBehaviours = Strings(context?["Behaviours"]);
        var referents = (prompt["ResolvedReferents"] as JsonArray)?.Select(r => (string?)r?["EntityID"]).Where(x => x is not null).Select(x => x!) ?? [];
        // The Items and the M-Locations: those of the domain when Domain Access grounded the request in a Domain Knowledge (by their Type), else those of the PC Prompt.
        var groundedItems = DacAim.OfType(_grounding, MmmItem); var groundedPlaces = DacAim.OfType(_grounding, MmmMLocation);
        var grounded = groundedItems.Length > 0 || groundedPlaces.Length > 0;
        var items = (grounded ? groundedItems : Strings(context?["Items"])).Concat(referents).Distinct().ToArray();
        var places = grounded ? groundedPlaces : Strings(context?["MLocations"]);
        var nothingToDo = AsksNothing(prompt);
        var known = grounded ? (string?)_grounding?["Answer"]?["Text"] : null;
        // ONLY WHAT IS AROUND, OR NAMED (2026-12-08: with every room and door of the world listed, the instructions overflowed the model's context and it wrote without end).
        // When where the A-User is has been said (Space), the places and the Items are those it names and those the human names.
        var surroundings = SceneOf(prompt) ?? "";
        bool Around(string id) => System.Text.RegularExpressions.Regex.IsMatch(surroundings, @"(?<![\w-])" + System.Text.RegularExpressions.Regex.Escape(id) + @"(?![\w-])");
        if (grounded && places.Any(Around))
        {
            var named = (_grounding?["Answer"]?["Relations"] as JsonArray ?? []).OfType<JsonObject>().Where(r => (string?)r["Predicate"] == DacAim.NamedAs).Select(r => (string)r["Subject"]!).ToHashSet();
            var dropped = places.Concat(items).Where(i => !Around(i) && !named.Contains(i)).ToHashSet();
            places = places.Where(p => !dropped.Contains(p)).ToArray();
            items = items.Where(i => !dropped.Contains(i)).ToArray();
            if (known is not null) known = string.Join("\n", known.Split('\n').Where(l => l.IndexOf(':') is var c && (c < 0 || !dropped.Contains(l[..c]))));
        }
        // THE OTHER PROCESS ACTIONS ALLOWED (N-56): MM-Add of an Audio Object of the domain At an M-Location (music), MU-Actuate of the A-User's words To a human (a U-Location);
        // each offered only when it is allowed and the domain gives its choices.
        var sounds = DacAim.OfType(_grounding, OsdAudioObject); var humans = DacAim.OfType(_grounding, MmmULocation);
        // ...and MU-Actuate only when the command asks to tell the human something (2026-12-01: offered with "when the bell rings, go to the front door and open it", llama3.2:3b
        // forgot to open the door); what is not asked is removed below in any case
        var others = FormedActions.Where(allowed.Contains).Where(a => a == "MM-Add" ? sounds.Length > 0 && places.Length > 0 : humans.Length > 0 && Asked(said).Tell).ToArray();
        var otherActions = new List<(string Verb, string What, string At, string To, string Words)>();
        if (functions.Length == 0) level = 0;
        // The Condition: held (a continuation Request says so in the Constraints of its Goal), or to be found in the command.
        var held = Strings(request["Goal"]?["Constraints"]).FirstOrDefault(c => c.StartsWith(ConditionHeld, StringComparison.Ordinal));
        string? conditionEvent = null, conditionSound = null;

        string reply; var worldActions = new List<(string Verb, string Target, string Property, string Value)>(); var moves = new List<string>();
        var produced = new JsonArray();
        var failure = "";
        try
        {
            // FIRST, IS THE COMMAND CONDITIONAL? One small question of its own (N-37, 2026-11-17): asked together with the actions, a small model (llama3.2:3b) often wrote a
            // conditional reply but did the action at once, or the reverse. The answer decides what the model is asked next.
            // A command with no word of a condition (if, when, once, ...) is done at once, whatever the model says: asked "ring the bell", llama3.2:3b answered with the
            // condition "the bell rings" (2026-12-01).
            // AND ONLY A CONDITION ON SOMETHING THAT CAN BE HEARD - a bell, a knock, somebody coming (2026-12-07: "ring the bell, wait for the door to open, and if you are asked, tell
            // your identity" became "when the bell rings, I will ring the bell", and the bell was never rung).
            if (held is null && System.Text.RegularExpressions.Regex.IsMatch(said, @"\b(if|when|whenever|as soon as|once|after|until|in case)\b[^,.;]*\b(bell|doorbell|rings?|rang|knocks?|knocked|knocking|somebody|someone|anybody|anyone|they)\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase))
            {
                // The model copies the words of the condition ("if somebody knocks"), or nothing: asked so, llama3.2:3b was right on 20 of 20 wordings, against 18 of 20 asked for
                // a true/false (Night\n37\classify.py). It sometimes copies the words of an example instead of the human's: the event is then said from the sound.
                var c = JsonNode.Parse(await _model.AnswerAsync(ConditionSystem, said, ConditionSchema)) as JsonObject;
                if (((string?)c?["condition"])?.Trim().TrimEnd('.', ',') is { Length: > 0 } words)
                {
                    conditionSound = (string?)c!["sound"] is "Bell" or "Knock" ? (string)c["sound"]! : "None";
                    var bare = System.Text.RegularExpressions.Regex.Replace(words, @"^(if|when|whenever|as soon as|once)\s+", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                    conditionEvent = said.Contains(words, StringComparison.OrdinalIgnoreCase) && bare.Length > 0 ? bare
                                   : conditionSound == "Bell" ? "the bell rings" : conditionSound == "Knock" ? "somebody knocks" : bare.Length > 0 ? bare : "the event";
                }
            }
            var system =
                "You are the A-User, an autonomous assistant of a responsible human in a metaverse building. " +
                "'reply' is what you say aloud to the human: one or two short natural sentences, never a command name. " +
                (nothingToDo ? "What the human says asks for no action (a question, a statement, or to stop or wait): answer it, from what you know of where you are, in 'reply', which is never empty; everything else stays empty. " : "") +
                (items.Length == 0 && places.Length > 0
                    ? "You cannot change items of the building: worldActions stays empty. "
                    : "If the human asks you to change an item of the building (for instance to open the doors, to let somebody in - which is opening the door -, or to switch on the lamp), add one entry to worldActions: verb 'Property Change', target the item, " +
                      "and change: what you do to it, one of: " + string.Join(", ", ItemProperties.Changes.Keys) + ". ") +
                "If you need to go somewhere in the building yourself, put the place in personaMoves (for instance 'doors'). Otherwise leave the lists empty. " +
                (others.Contains("MM-Add") ? "To play a sound (for instance music, or to ring a bell or knock at a door), add to processActions: verb 'MM-Add', what: the sound, one of: " + string.Join(", ", sounds) +
                    "; at: the place where it plays, one of: " + string.Join(", ", places) + "; to and words empty. " : "") +
                (others.Contains("MU-Actuate") ? "To tell the human something (for instance 'tell me', 'let me know', 'inform me'), add to processActions: verb 'MU-Actuate', words: what you tell the human, " +
                    "one short sentence; to: where the human is, one of: " + string.Join(", ", humans) + "; what and at empty. This is not 'reply': 'reply' is said in the building. " : "") +
                (places.Length > 0 ? "The places you can go to are: " + string.Join(", ", places) + "; to act on an item, first go to the place next to it. " : "") +
                // where the A-User is and what is around it, as Context Description found it (Space)
                (SceneOf(prompt) is { Length: > 0 } around ? "Where things are: " + around + " " : "") +
                (known is { Length: > 0 } ? "What is known of the building (name: what it is): " + known.Replace("\n", "; ") + ". " : "") +
                (conditionEvent is not null
                    ? "The command is to be done only later, when this happens: " + conditionEvent + ". Do nothing now: worldActions, personaMoves" + (others.Length > 0 ? " and processActions" : "") + " stay empty, and 'reply' tells " +
                      "the human, in one sentence, what you will do and that you will do it when " + conditionEvent + " (for instance 'I will open the door when " + conditionEvent + ".'). "
                    : (held is null ? "Do now what the command asks. "
                       : "The human gave you this command earlier, to be done when something happened, and it has happened now (" + held[ConditionHeld.Length..].Trim() + "). " +
                         "Do now everything the command asks, in order. ") +
                      (places.Length > 0 ? "You are not next to the items: whenever you change an item, personaMoves must name the place next to it. " : "") +
                      "To let somebody in, the change is 'open'; 'unlock' and 'lock' only when the human says unlock or lock. " +
                      (held is null ? ""
                       : "Example: the command was 'when somebody knocks, open the window and say hi', and somebody knocked: worldActions [{\"verb\":\"Property Change\",\"target\":\"window\"," +
                         "\"change\":\"open\"}], personaMoves [the place next to the window], reply \"Hi!\". " +
                         "'reply' is only what you say now to whoever is there (for instance a short greeting), not to the human. " +
                         // N-56: the other Process Actions, by an example of their own; and only what the command asks (llama3.2:3b opened the door when asked for music)
                         (others.Length > 0 ? "Do only what the command asks. The command is: '" + said + "'. worldActions and personaMoves stay empty unless these words ask to open, close, lock, unlock or switch an item; " +
                                              "an MU-Actuate only if these words ask to tell or let the human know; an MM-Add only if they ask to play a sound. " : "") +
                         (others.Contains("MU-Actuate")
                            ? "What the command asks to tell the human ('tell me', 'let me know') goes in processActions as MU-Actuate with its words, never in 'reply'. " +
                              "Example: the command was 'when somebody knocks, let me know" + (others.Contains("MM-Add") ? " and play " + sounds[0] : "") + "', and somebody knocked: worldActions [], personaMoves [], " +
                              "processActions [" + (others.Contains("MM-Add") ? "{\"verb\":\"MM-Add\",\"what\":\"" + sounds[0] + "\",\"at\":\"" + places[0] + "\",\"to\":\"\",\"words\":\"\"}, " : "") +
                              "{\"verb\":\"MU-Actuate\",\"what\":\"\",\"at\":\"\",\"to\":\"" + humans[0] + "\",\"words\":\"Somebody is at the door.\"}], reply \"\". "
                            : "")));
            if (level >= 1)
                system +=
                    "While you speak, your body can express communicative functions. In 'functions' list the ones that suit your reply (usually one to three): " +
                    "'function' is one of: " + string.Join("; ", functions.Select(f => $"{f} ({Communicative.Meaning[f]})")) + ". " +
                    "'words' are the exact words of your reply that the function goes with (copy them from the reply). " +
                    "'target' is 'User' (the human) or one of the items: " + string.Join(", ", items.Concat(places)) + " - or 'none'. " +
                    "'intensity' is from 0 (slight) to 1 (very marked). 'required' is true if the function is essential to what you mean. " +
                    (level >= 2 ? "'behaviour' is the movement that realises the function, chosen among those allowed for it: " +
                        string.Join("; ", functions.Select(f => $"{f}: {string.Join(", ", Communicative.BehavioursOf[f].Where(b => personaBehaviours.Length == 0 || personaBehaviours.Contains(b)))}")) + ". " : "");
            system +=
                "Example. Human: 'please close the window'. You: {\"reply\":\"Closing the window now.\",\"worldActions\":[{\"verb\":\"Property Change\",\"target\":\"window\",\"change\":\"close\"}],\"personaMoves\":[]" +
                (level >= 1 ? ",\"functions\":[{\"function\":\"Deictic\",\"words\":\"the window\",\"target\":\"window\",\"intensity\":0.6,\"required\":true" + (level >= 2 ? ",\"behaviour\":\"Point\"" : "") + "}]" : "") + "}. " +
                "Example. Human: 'how are you'. You: {\"reply\":\"I am fine, thank you.\",\"worldActions\":[],\"personaMoves\":[]" +
                (level >= 1 ? ",\"functions\":[{\"function\":\"Affirmation\",\"words\":\"fine\",\"target\":\"User\",\"intensity\":0.4,\"required\":false" + (level >= 2 ? ",\"behaviour\":\"Smile\"" : "") + "}]" : "") + "}.";
            var raw = await _model.AnswerAsync(system, said, Schema(allowed, level, functions, items.Concat(places).ToArray(), personaBehaviours, false, items, places, others, sounds, humans));
            var json = JsonNode.Parse(raw) as JsonObject ?? throw new InvalidOperationException("the model did not give a JSON object");
            reply = (string?)json["reply"] ?? "";
            if (nothingToDo && reply.Trim().Length == 0)      // it made an action of it: asked for the answer alone
            {
                var only = new JsonObject { ["type"] = "object", ["additionalProperties"] = false, ["required"] = new JsonArray("reply"), ["properties"] = new JsonObject { ["reply"] = new JsonObject { ["type"] = "string", ["minLength"] = 2 } } };
                reply = (string?)(JsonNode.Parse(await _model.AnswerAsync("You are the A-User of a human in a metaverse building. The human says something that is no order. Answer in one short sentence, from what you know. "
                    + "When you do not know, say so. What you know: " + (surroundings.Length > 0 ? surroundings : known ?? "nothing."), said, only)) as JsonObject)?["reply"] ?? "";
            }
            foreach (var a in json["worldActions"] as JsonArray ?? [])
                // NO ITEMS, NO CHANGE (2026-11-27): an A-User that knows places and no Items (the A-Users of the world) changes nothing; the model named the place it went to
                if (a is JsonObject o && (string?)o["verb"] is { } v && allowed.Contains(v) && !(items.Length == 0 && places.Length > 0) && Known((string?)o["target"], items) is { Length: > 0 } t)
                {
                    // the change the model chose ("open"), as the Item Property and its value (OpenState Open); a model that gives the property and the value is also understood
                    if ((string?)o["change"] is { } ch && ItemProperties.Changes.TryGetValue(ch.Trim().ToLowerInvariant(), out var pc)) worldActions.Add((v, t, pc.Name, pc.Value));
                    else if ((string?)o["property"] is { } pn && ItemProperties.Vocabulary.TryGetValue(pn, out var values) && (string?)o["value"] is { } pv && values.Contains(pv))
                        worldActions.Add((v, t, pn, pv));
                }
            foreach (var g in json["personaMoves"] as JsonArray ?? [])
                if (Known((string?)g, places) is { Length: > 0 } name) moves.Add(name);
            // the form of each other Process Action: kept when its verb is allowed and its choices are of the domain (a place or a human not given: the first of the domain)
            foreach (var a in json["processActions"] as JsonArray ?? [])
                if (a is JsonObject o && (string?)o["verb"] is { } verb && others.Contains(verb))
                {
                    if (verb == "MM-Add" && Known((string?)o["what"], sounds) is { Length: > 0 } what)
                        otherActions.Add((verb, what, Known((string?)o["at"], places) is { Length: > 0 } at ? at : places[0], "", ""));
                    else if (verb == "MU-Actuate" && ((string?)o["words"])?.Trim() is { Length: > 0 } told)
                        otherActions.Add((verb, "", "", Known((string?)o["to"], humans) is { Length: > 0 } to ? to : humans[0], told));
                }
            // ONLY WHAT THE HUMAN ASKED (2026-12-01: "play some music and tell me" also walked to the door and opened it; "do not open the door" still walked): what the model
            // chose is kept only when the words of the command ask for it - a change of an Item (open, close, lock, unlock, switch, let in), a walk (go, walk, come, answer, or the walk
            // to an Item changed), a sound played (play, music), words told to the human (tell, let me know, inform), something said aloud (say, greet, welcome). A thing the words
            // forbid ("do not open the door") is not asked.
            var asked = nothingToDo ? default : Asked(said);
            if (!asked.Change) worldActions.Clear();
            otherActions.RemoveAll(a => a.Verb == "MM-Add" && !asked.Play || a.Verb == "MU-Actuate" && !asked.Tell);
            // A WALK TO WHERE AN ASKED SOUND IS MADE IS PART OF MAKING IT (N-83, 2026-12-09: "ring the bell at the front door" - the model went to the place outside the front door to
            // ring, the walk was dropped as not asked, and the bell was rung from the living room). Any other walk not asked is dropped, as before.
            if (!asked.Walk) moves.RemoveAll(p => !otherActions.Any(a => a.Verb == "MM-Add" && a.At == p));
            // NOBODY WHO RINGS A BELL SAYS "I AM RINGING THE BELL" (2026-12-08): going somewhere, ringing, knocking or playing is done without words, unless the command asks to say
            // something. (A change of an Item keeps its words, said when it is done: "The door is now open".)
            if (!asked.Say && (held is not null || (asked.Walk || asked.Play) && !asked.Change)) reply = "";
            // "ask the visitor who it is": the question is what is said (the model said "Opening the door now.")
            if (held is not null && System.Text.RegularExpressions.Regex.IsMatch(said, @"\bask\b[^,.]*\bwho\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase)) reply = "Who are you?";
            // WHO IS THERE IS WHAT WAS SEEN, never the model's guess (2026-12-07: told to say who the visitor is, with nothing seen, llama3.2:3b answered "the President").
            // ...and when the visitor is ASKED who it is, the human is told after the answer ("The Visitor is Leo."), not at the bell
            var asksVisitor = held is not null && System.Text.RegularExpressions.Regex.IsMatch(said, @"\bask\b[^,.]*\bwho\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            if (asksVisitor) otherActions.RemoveAll(a => a.Verb == "MU-Actuate");
            if (held is not null && !asksVisitor && asked.Tell && others.Contains("MU-Actuate") && System.Text.RegularExpressions.Regex.IsMatch(said, @"\bwho\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase)
                && System.Text.RegularExpressions.Regex.Match(held, @"Seen: ([^;]+)") is { Success: true } sight)       // only an A-User that was given a view
            {
                var seen = sight.Groups[1].Value.Trim();
                otherActions.RemoveAll(a => a.Verb == "MU-Actuate");
                otherActions.Add(("MU-Actuate", "", "", humans[0], seen == "nobody" ? "I cannot see anybody at the door." : seen.Contains(" and ", StringComparison.Ordinal) ? "Visitors are at the door." : "A visitor is at the door."));
                // (a name the M-Instance gives is not a recognition: it is not said until the A-User recognises who it sees)
            }
            // THE PLACE TO ACT ON AN ITEM IS THE DOMAIN'S (2026-12-01: "open the door" walked the Persona to the Hall, where a Visitor stands once let in): when an Item is changed and
            // the Domain Knowledge names the place where the Persona stands to act on it ("Doorway: ... where the Host's Persona stands to open the door"), the walk goes there.
            if (worldActions.Count > 0 && known is { Length: > 0 })
            {
                var target = worldActions[0].Target;
                var lines = known.Split('\n');
                if (places.FirstOrDefault(p => lines.Any(l => l.StartsWith(p + ":", StringComparison.Ordinal) && l.Contains(target, StringComparison.OrdinalIgnoreCase)
                                                             && System.Text.RegularExpressions.Regex.IsMatch(l, @"\bstands?\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase))) is { } spot)
                { moves.Clear(); moves.Add(spot); }
            }
            // THE HUMAN'S ANSWER to what was reported ("yes, switch them off" / "no"): the one who asked is told it.
            if (held is null)
            {
                _answered = 0;
                if (_asker is not null && System.Text.RegularExpressions.Regex.Match(said, @"^\s*(yes|no)\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase) is { Success: true } answer)
                {
                    var yes = answer.Groups[1].Value.Equals("yes", StringComparison.OrdinalIgnoreCase);
                    reply = yes ? "The answer is yes." : "I am sorry, the answer is no.";
                    if (!yes) { worldActions.Clear(); moves.Clear(); otherActions.Clear(); }
                }
                _asker = null;
            }
            if (level >= 1) produced = Functions(json["functions"] as JsonArray, reply, level, functions, items, places);
            // A COMMAND FOR LATER IS ACKNOWLEDGED BY RESTATING IT (2026-12-01: llama3.2:3b answered "Music starts playing, and I say" and "Someone rang the doorbell." before anything
            // happened): "All right: when the bell rings, I will play some music and tell you that somebody is at the door."
            if (conditionEvent is not null && Restated(said, conditionEvent) is { } restated) { reply = restated; produced = new JsonArray(); }
            if (conditionEvent is not null) { worldActions.Clear(); moves.Clear(); otherActions.Clear(); }
            // An Item changed with no walk, when the PC Prompt gives one place only: the Persona goes there first (the prompt asks it; llama3.2:3b sometimes forgot, and the
            // door opened by itself while the Persona stood across the room - N-37, 2026-11-17).
            else if (worldActions.Count > 0 && moves.Count == 0 && places.Length == 1) moves.Add(places[0]);
        }
        catch (Exception e)
        {
            failure = e.Message;
            reply = "";
        }

        var response = Auc.Make(Auc.Bkn, Auc.Response, session, Auc.IdOf(request));
        if (failure.Length > 0)
        {
            response["Outcome"] = "not_achieved";
            response["Reason"] = new JsonObject { ["Code"] = "partner_unavailable", ["Description"] = failure };
            response["DeliberationState"] = "blocked";
            return [(_response, response)];
        }

        var fr = new JsonObject { ["Header"] = "PGM-FRS-V1.0" };
        session.Stamp(fr);
        fr["FinalResponseID"] = NewId("frs");
        fr["FinalResponseTime"] = Time();
        fr["AUCBKNRequestID"] = Auc.IdOf(request);
        fr["DialogID"] = _dialog;
        fr["Text"] = Text(reply);

        var pas = new JsonObject();
        var n = 0;
        // Going to a place: the Persona walks there, animated by a Stream - MM-Animate (MMM-TEC V3.0), RQ1 the Persona, RQ3 At the M-Location it goes to, RQ4 With the
        // Stream, which is the Portable Avatar that A-User Formation forms (A-User Control names it). A Persona is not moved with MM-Move: a walk would be a very long list of
        // MM-Moves. It comes before the change of an Item, which A-User Control sends when the Persona has reached the place.
        foreach (var place in moves.Where(places.Contains).Take(1))
            pas["MM-Animate"] = new JsonObject
            {
                ["Header"] = "MMM-2AP-V3.0", ["MMAnimatePAID"] = NewId("pa" + ++n), ["Time"] = Time(),
                ["MMAnimatePARQ"] = new JsonObject
                {
                    ["RQ1"] = new JsonObject { ["Complement"] = "Nil", ["ItemID"] = _persona },
                    ["RQ3"] = new JsonObject { ["Complement"] = "At", ["MLocationID"] = place },
                    ["RQ4"] = new JsonObject { ["Complement"] = "With", ["Stream"] = "" }
                }
            };
        // A change of an Item of the M-Instance is an MM action: Property Change (MMM-TEC V3.0), RQ1 the Item. RQ12, the Properties (Item Property, MMM-IPR), is in
        // MMM-TEC V3.0 (draft); PGM-AUA V1.0 still refers to MMM-TEC V3.0, whose schema of the Process Action does not forbid it.
        // One Property Change for the first Item changed, with every Property the model changes on it (the last value of a Property given twice).
        var changes = worldActions.Where(w => w.Verb == "Property Change").ToList();
        if (changes.Count > 0)
        {
            var target = changes[0].Target;
            var properties = new JsonArray(changes.Where(c => c.Target == target).GroupBy(c => c.Property)
                                                  .Select(g => (JsonNode)new JsonObject { ["Name"] = g.Key, ["Value"] = g.Last().Value }).ToArray());
            pas["Property Change"] = new JsonObject
            {
                ["Header"] = "MMM-PCP-V3.0", ["PropertyChangePAID"] = NewId("pa" + ++n), ["Time"] = Time(),
                ["PropertyChangePARQ"] = new JsonObject
                {
                    ["RQ1"] = new JsonObject { ["Complement"] = "Nil", ["ItemID"] = target },
                    ["RQ12"] = new JsonObject { ["Complement"] = "With", ["Properties"] = properties }
                }
            };
        }
        // N-56: MM-Add of an Audio Object of the domain At an M-Location (MMM-TEC V3.0, RQ1 Nil the Item, RQ2 At the M-Location); the Audio Object itself is the User's, which its
        // User Agent gives with the Request. MU-Actuate of the A-User's words to a human (RQ1 Nil the Speech Object, RQ3 At the U-Location): the words go With the Process Action
        // as a Text Object (RQ8, beyond the schema's RQ1-RQ7, which has no Complement for the Item rendered), and A-User Formation turns them into the Speech Object.
        // One of each kind (the Process Actions of a Final Response are keyed by their kind): the first the model gave.
        foreach (var (verb, what, at, to, words) in otherActions.GroupBy(o => o.Verb).Select(g => g.First()))
            pas[verb] = verb == "MM-Add"
                ? new JsonObject
                {
                    ["Header"] = "MMM-2DP-V3.0", ["MMAddPAID"] = NewId("pa" + ++n), ["Time"] = Time(),
                    ["MMAddPARQ"] = new JsonObject
                    {
                        ["RQ1"] = new JsonObject { ["Complement"] = "Nil", ["Item"] = what },
                        ["RQ2"] = new JsonObject { ["Complement"] = "At", ["MLocationID"] = at }
                    }
                }
                : new JsonObject
                {
                    ["Header"] = "MMM-3CP-V3.0", ["MUActuatePAID"] = NewId("pa" + ++n), ["Time"] = Time(),
                    ["MUActuatePARQ"] = new JsonObject
                    {
                        ["RQ1"] = new JsonObject { ["Complement"] = "Nil", ["ItemID"] = NewId("spk") },
                        ["RQ3"] = new JsonObject { ["Complement"] = "At", ["ULocation"] = to },
                        ["RQ8"] = new JsonObject { ["Complement"] = "With", ["Text"] = Text(words) }
                    }
                };
        // What is told to the human is also sent as a Message (MM-Send), when the Rights allow it.
        if (otherActions.FirstOrDefault(a => a.Verb == "MU-Actuate") is { Verb: not null } tellAction && allowed.Contains("MM-Send") && !pas.ContainsKey("MM-Send"))
            pas["MM-Send"] = Send("pa" + ++n, tellAction.To, tellAction.Words);
        // The Actions of the Final Response move the Persona in the M-Instance (M3308 Q5): MM-Animate. What the body expresses while speaking is in the Communicative Functions.
        if (moves.Count > 0)
            fr["Actions"] = new JsonArray(new JsonObject { ["Header"] = "MMM-ACT-V3.0", ["Action"] = "MM-Animate" });
        if (pas.Count > 0)
            fr["ProcessActions"] = new JsonObject { ["Header"] = "MMM-PAT-V3.0", ["MEnvironmentTime"] = Time(), ["ProcessActions"] = pas };
        // A Level 1 or 2 request answered with no function: a Level 0 Final Response.
        var levelProduced = produced.Count == 0 ? 0 : produced.Any(f => f is JsonObject o && o.ContainsKey("Behaviour")) ? 2 : 1;
        if (levelProduced > 0)
        {
            fr["FunctionLevel"] = levelProduced;
            fr["CommunicativeFunctions"] = produced;
        }
        // A CONDITION THAT HELD, AND PROCESS ACTIONS: the words are said to whoever is there when the Process Actions are done (the greeting when the door is open). This Final
        // Response carries the Actions and the Process Actions; the Text and its Communicative Functions wait for the continuation Request that reports them done.
        // The same for a command done at once (N-37, 2026-11-17): "The door is now open" is said when the door is open, not as the Persona starts walking to it.
        _wordsToCome = null;
        if (pas.Count > 0 && reply.Length > 0)
        {
            _wordsToCome = new JsonObject { ["Text"] = fr["Text"]!.DeepClone() };
            if (levelProduced > 0) { _wordsToCome["FunctionLevel"] = levelProduced; _wordsToCome["CommunicativeFunctions"] = produced.DeepClone(); }
            fr.Remove("Text"); fr.Remove("FunctionLevel"); fr.Remove("CommunicativeFunctions");
        }

        response["Outcome"] = "achieved";
        response["DeliberationState"] = conditionEvent is null ? "concluded" : "deliberating";
        // A conditional command: the goal is understood with its Condition, and nothing is done until A-User Control reports that it holds.
        if (conditionEvent is not null)
            response["GoalUnderstood"] = new JsonObject
            {
                ["Objective"] = said,
                ["Constraints"] = new JsonArray((JsonNode)(ConditionPrefix + conditionEvent), (JsonNode)(AudioEventPrefix + conditionSound), (JsonNode)"Persistence: Once")
            };
        response["Conclusion"] = new JsonObject { ["Headline"] = reply, ["FinalResponseID"] = (string)fr["FinalResponseID"]! };
        response["ActionsOutcome"] = new JsonObject { ["Outcome"] = pas.Count + moves.Count > 0 ? "produced" : "not_requested", ["StepCount"] = pas.Count + moves.Count };
        var outcome = new JsonObject { ["LevelRequested"] = levelRequested, ["LevelProduced"] = levelProduced, ["LevelDeclared"] = LevelDeclared, ["FunctionCount"] = produced.Count };
        if (levelProduced < levelRequested)
            outcome["Reason"] = levelRequested > LevelDeclared ? $"this Basic Knowledge produces up to Level {LevelDeclared}"
                              : functions.Length == 0 ? "no Function is both allowed and in the repertoire of the Persona"
                              : levelProduced == 0 ? "the model gave no function that conforms" : "the model gave no Behaviour that conforms";
        response["FunctionsOutcome"] = outcome;
        return [(_final, fr), (_response, response)];
    }

    // The functions of the model, kept only if they conform: an allowed Function, words found in the reply (the Anchor), a Target the PC Prompt gives, and at Level 2 a Behaviour of
    // the list of its Function (a wrong Behaviour is dropped, the function kept: a Level 2 Final Response may carry functions without behaviour).
    private static JsonArray Functions(JsonArray? given, string reply, int level, string[] functions, string[] items, string[] places)
    {
        var result = new JsonArray();
        var words = Communicative.Words(reply);
        static string Bare(string w) => new string(w.Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant();
        var bare = words.Select(Bare).ToArray();
        var n = 0;
        foreach (var g in given ?? [])
        {
            if (g is not JsonObject o || (string?)o["function"] is not { } name || !functions.Contains(name)) continue;
            var f = new JsonObject { ["FunctionID"] = $"f{++n}", ["Function"] = name };

            var target = (string?)o["target"] ?? "none";
            if (target.Equals("User", StringComparison.OrdinalIgnoreCase)) f["Target"] = new JsonObject { ["Kind"] = "User" };
            else if (items.Contains(target)) f["Target"] = new JsonObject { ["Kind"] = "Item", ["ID"] = target };
            else if (places.Contains(target)) f["Target"] = new JsonObject { ["Kind"] = "MLocation", ["ID"] = target };
            else if (name is "Gaze" or "Deictic") continue;   // a look or a pointing towards nothing that is known

            // The Anchor: the words of the reply the model named, found in the reply.
            var anchor = Communicative.Words((string?)o["words"] ?? "").Select(Bare).Where(w => w.Length > 0).ToArray();
            var first = -1;
            for (var i = 0; anchor.Length > 0 && i + anchor.Length <= bare.Length && first < 0; i++)
                if (anchor.Select((w, k) => bare[i + k] == w).All(x => x)) first = i;
            if (first < 0 && anchor.Length > 0) first = Array.IndexOf(bare, anchor[0]);
            f["Anchor"] = first >= 0
                ? new JsonObject { ["Position"] = "During", ["FirstWord"] = first, ["LastWord"] = Math.Min(words.Length - 1, first + Math.Max(1, anchor.Length) - 1) }
                : new JsonObject { ["Position"] = "Before" };
            f["Intensity"] = Math.Round(Math.Clamp((double?)o["intensity"] ?? 0.5, 0, 1), 2);
            f["Requirement"] = (bool?)o["required"] == true ? "Required" : "Optional";
            if (level >= 2 && (string?)o["behaviour"] is { } b && Communicative.BehavioursOf[name].Contains(b))
                f["Behaviour"] = new JsonObject { ["Name"] = b, ["BodyPart"] = Communicative.BodyPartOf(b), ["TowardsTarget"] = f.ContainsKey("Target") };
            result.Add(f);
        }
        return result;
    }

    // What the model must give: constrained by a schema, so that a small model cannot invent fields or names outside the closed lists.
    // The Constraints of a Goal that carry a Condition (M3313: Event, Persistence; the Goal of PGM-UCK V1.0 has no Condition element, so they are Constraints).
    public const string ConditionPrefix = "Condition: ", AudioEventPrefix = "Audio Event: ", ConditionHeld = "Condition held: ";

    // The question whether a command is conditional, and its schema (the property "condition" at the top level tells it from the main answer).
    private const string ConditionSystem =
        "Read the human's command. Some commands are to be done only when something happens first: they contain a condition such as 'if somebody knocks', " +
        "'when someone rings', 'as soon as the bell rings', 'whenever there is a knock', 'when they ring'. Others are to be done now. " +
        "First copy into 'condition' the words of the command that say what must happen first (for instance 'if somebody knocks'), or '' if there are none. " +
        "Then 'sound': Bell if the condition is a bell, a doorbell or somebody ringing; Knock if it is a knock or somebody knocking; None if there is no condition. " +
        "Examples. 'Open the door if somebody knocks': {\"condition\":\"if somebody knocks\",\"sound\":\"Knock\"}. " +
        "'When someone rings, say hi': {\"condition\":\"when someone rings\",\"sound\":\"Bell\"}. " +
        "'Open the door': {\"condition\":\"\",\"sound\":\"None\"}. " +
        "'Open the door and greet whoever is there': {\"condition\":\"\",\"sound\":\"None\"}.";
    private static readonly JsonObject ConditionSchema = new()
    {
        ["type"] = "object", ["additionalProperties"] = false, ["required"] = new JsonArray("condition", "sound"),
        ["properties"] = new JsonObject
        {
            ["condition"] = new JsonObject { ["type"] = "string" },
            ["sound"] = new JsonObject { ["type"] = "string", ["enum"] = new JsonArray("Bell", "Knock", "None") }
        }
    };

    // A name the model gave, as the PC Prompt writes it (the model may write "door" for "Door"); when the PC Prompt gives no list, the name as it is.
    private static string? Known(string? name, string[] names) =>
        name is null || names.Length == 0 ? name : names.FirstOrDefault(n => string.Equals(n, name.Trim(), StringComparison.OrdinalIgnoreCase));

    private static JsonObject Schema(string[] allowed, int level, string[] functions, string[] targets, string[] personaBehaviours, bool askCondition = false,
                                     string[]? items = null, string[]? places = null, string[]? others = null, string[]? sounds = null, string[]? humans = null)
    {
        static JsonObject OneOf(string[]? names) => new() { ["type"] = "string", ["enum"] = new JsonArray(new[] { "" }.Concat(names ?? []).Select(x => (JsonNode)x).ToArray()) };
        var properties = new JsonObject
        {
            ["reply"] = new JsonObject { ["type"] = "string" },
            ["worldActions"] = new JsonObject
            {
                ["type"] = "array",
                ["maxItems"] = items is { Length: 0 } && places is { Length: > 0 } || !allowed.Contains("Property Change") ? 0 : 8,      // no Items given while places are: no change of an Item (2026-11-27)
                ["items"] = new JsonObject
                {
                    ["type"] = "object",
                    ["required"] = new JsonArray("verb", "target", "change"),
                    ["properties"] = new JsonObject
                    {
                        ["verb"] = new JsonObject { ["type"] = "string", ["enum"] = new JsonArray((JsonNode)"Property Change") },   // the other Process Actions have their own form (N-56)
                        // the target: one of the Items of the PC Prompt when it gives them
                        ["target"] = items is { Length: > 0 } ? new JsonObject { ["type"] = "string", ["enum"] = new JsonArray(items.Select(i => (JsonNode)i).ToArray()) } : new JsonObject { ["type"] = "string" },
                        // what is done to it, in plain words (a small model chose LockState Unlocked for "let them in"; it chooses "open"): mapped to the Item Property and its value
                        ["change"] = new JsonObject { ["type"] = "string", ["enum"] = new JsonArray(ItemProperties.Changes.Keys.Select(k => (JsonNode)k).ToArray()) }
                    }
                }
            },
            ["personaMoves"] = new JsonObject
            {
                ["type"] = "array",
                // a place: one of the M-Locations of the PC Prompt when it gives them
                ["items"] = places is { Length: > 0 } ? new JsonObject { ["type"] = "string", ["enum"] = new JsonArray(places.Select(p => (JsonNode)p).ToArray()) } : new JsonObject { ["type"] = "string" }
            }
        };
        var required = new JsonArray("reply", "worldActions", "personaMoves");
        // N-56: the small form of the other Process Actions allowed - the verb, what is added, At which M-Location, To which human, the words told - its choices from the domain.
        if (others is { Length: > 0 })
        {
            properties["processActions"] = new JsonObject
            {
                ["type"] = "array", ["maxItems"] = 4,
                ["items"] = new JsonObject
                {
                    ["type"] = "object", ["additionalProperties"] = false, ["required"] = new JsonArray("verb", "what", "at", "to", "words"),
                    ["properties"] = new JsonObject
                    {
                        ["verb"] = new JsonObject { ["type"] = "string", ["enum"] = new JsonArray(others.Select(o => (JsonNode)o).ToArray()) },
                        ["what"] = OneOf(sounds), ["at"] = OneOf(places), ["to"] = OneOf(humans), ["words"] = new JsonObject { ["type"] = "string" }
                    }
                }
            };
            required.Add("processActions");
        }
        if (askCondition)
        {
            properties["condition"] = new JsonObject
            {
                ["type"] = "object", ["required"] = new JsonArray("conditional", "event", "sound"),
                ["properties"] = new JsonObject
                {
                    ["conditional"] = new JsonObject { ["type"] = "boolean" }, ["event"] = new JsonObject { ["type"] = "string" },
                    ["sound"] = new JsonObject { ["type"] = "string", ["enum"] = new JsonArray("Bell", "Knock", "None") }
                }
            };
            required.Add("condition");
        }
        if (level >= 1)
        {
            var item = new JsonObject
            {
                ["function"] = new JsonObject { ["type"] = "string", ["enum"] = new JsonArray(functions.Select(f => (JsonNode)f).ToArray()) },
                ["words"] = new JsonObject { ["type"] = "string" },
                ["target"] = new JsonObject { ["type"] = "string", ["enum"] = new JsonArray(new[] { "User", "none" }.Concat(targets).Distinct().Select(t => (JsonNode)t).ToArray()) },
                ["intensity"] = new JsonObject { ["type"] = "number" },
                ["required"] = new JsonObject { ["type"] = "boolean" }
            };
            var itemRequired = new JsonArray("function", "words", "target", "intensity", "required");
            if (level >= 2)
            {
                var behaviours = functions.SelectMany(f => Communicative.BehavioursOf[f]).Distinct().Where(b => personaBehaviours.Length == 0 || personaBehaviours.Contains(b));
                item["behaviour"] = new JsonObject { ["type"] = "string", ["enum"] = new JsonArray(behaviours.Select(b => (JsonNode)b).ToArray()) };
                itemRequired.Add("behaviour");
            }
            properties["functions"] = new JsonObject
            {
                ["type"] = "array",
                ["items"] = new JsonObject { ["type"] = "object", ["additionalProperties"] = false, ["required"] = itemRequired, ["properties"] = item }
            };
            required.Add("functions");
        }
        return new JsonObject { ["type"] = "object", ["additionalProperties"] = false, ["required"] = required, ["properties"] = properties };
    }
}

// THE PROPERTIES OF ITEMS that a Property Change sets: the starting vocabulary proposed in the M-doc on Property Change (name -> allowed values). A PROPOSAL, not yet MMM-TEC.
public static class ItemProperties
{
    public static readonly IReadOnlyDictionary<string, string[]> Vocabulary = new Dictionary<string, string[]>
    {
        ["OpenState"] = ["Open", "Closed"],
        ["LockState"] = ["Locked", "Unlocked"],
        ["PowerState"] = ["On", "Off"]
    };

    // The same, as what is done to an Item in plain words (what the language model of Basic Knowledge chooses): the Item Property and its value.
    public static readonly IReadOnlyDictionary<string, (string Name, string Value)> Changes = new Dictionary<string, (string, string)>
    {
        ["open"] = ("OpenState", "Open"), ["close"] = ("OpenState", "Closed"),
        ["lock"] = ("LockState", "Locked"), ["unlock"] = ("LockState", "Unlocked"),
        ["switch on"] = ("PowerState", "On"), ["switch off"] = ("PowerState", "Off")
    };
}
