using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading.Tasks;

using AIF.Controller;

namespace Mpai.Pgm;

// PGM-IIC-V1.0 - Interpretation in Context. Interprets the sentence once, in the context in which it was said. An order is a Goal in the Entity State of who spoke (MMC-EST-V2.5, the
// Source ID in the Goal's Provenance). Every sentence gives its Dialogue Act, its Propositions and the Semantic Relations between them (see Understanding), which Conversation and
// Planning receive: only an instruct or a request can become a Goal, and what is asked not to be done never does. One that cannot be taken
// further is Not Understood: a Basic Text Object with the reason, a colon and the sentence. The sentence arrives as a Text Descriptors Object.
public sealed class InterpretationAim : PgmAim
{
    private readonly string _tdo, _sdo, _source, _cxd, _onqIn, _auc, _wordsIn, _goal, _nun, _act, _propositions, _relations, _answer, _onqOut, _aucOut;
    private readonly ILanguageModel _model;

    public InterpretationAim(string instanceId, AimPortReader ports, ILanguageModel model) : base(instanceId, ports)
    {
        _model = model;
        _tdo = In("MMC-TDO-V2.5"); _sdo = In("MMC-SDO-V2.5"); _source = In("string"); _cxd = In("PGM-CXD-V1.0"); _onqIn = In("MMC-ONQ-V2.5"); _auc = In(Auc.Trl); _wordsIn = In("OSD-BTO-V1.5");
        _goal = Out("MMC-EST-V2.5"); _nun = Out("OSD-BTO-V1.5", 1); _answer = Out("OSD-BTO-V1.5", 2);
        _act = Out(Understanding.ActType); _propositions = Out(Understanding.PropositionType); _relations = Out(Understanding.RelationType); _onqOut = Out("MMC-ONQ-V2.5"); _aucOut = Out(Auc.Trl);
    }

    // EVERY SENTENCE COMES HERE (2026-12-21). The User Agent does not tell a yes or a no from other words: its speech goes to Context Description and its sentence to Translation, like any other. Translation
    // knows from the words Read-back & Acceptance said (Readback Words) that a read-back is waiting; a yes or a no to it is the Answer (Text Descriptors Object, port 2) for Read-back & Acceptance, and
    // nothing else is made of it. Any other words are what they were: an order, or not an order. The words Read-back & Acceptance says after the Answer (accepted, refused) are not a new read-back.
    private bool _readbackWaiting;
    private int _echoes;
    public bool ReadbackWaiting => _readbackWaiting;

    // The words of a Text Descriptors Object (its inline data).
    public static string TextOf(JsonObject tdo) => string.Concat((tdo["TextDescriptorsData"] as JsonArray ?? []).OfType<JsonObject>().Select(d => (string?)d["Data"]));

    // DOMAIN ACCESS (2026-12-17). A sentence that is no order of the steps Translation knows is asked of Domain Access (an Ontology Query: what do the ontologies hold of its words?) and held
    // until it answers. Then, if the sentence asks for something to be done, the order is Not Understood - with what is known of its words, or that nothing is - and the H-User is told;
    // any other sentence is passed on as before. Without Domain Access (the setting Translation.AsksDomainAccess) a sentence that is no order is passed on at once.
    public const string AsksDomainAccessSetting = "Translation.AsksDomainAccess";
    public bool AsksDomainAccess { get; init; }

    // THE FIXED ORDERS (2026-12-18). The steps Translation knows beforehand (OrderGoal: the door, the bell, the greeting) belong to the apartment use case. A Module of another domain - the HCI A-User of a CAV -
    // turns them off (Translation.FixedOrders = 0) and every sentence goes to Domain Access, to be matched to an Action of the ontologies it is given. The default is on, as before.
    public const string FixedOrdersSetting = "Translation.FixedOrders";
    public bool FixedOrders { get; init; } = true;
    // PGM-HCI: the Process of the Autonomous Motion Subsystem, to which a ride request goes (Ride); null where there is none.
    public string? MotionProcess { get; init; }
    private readonly Dictionary<string, (JsonObject Tdo, string Sentence, string? From, Understanding.Result? Meaning)> _asked = new();

    // THE RULES FIRST (M3369, 2026-12-27): the sentence is read by the rules, held in SentenceReader and the same for every User; the language model is asked only for one they do not read.
    // WHO CAN BE SPOKEN TO is part of the context: Context Descriptors with "Users: Leo, Anna, Pete; To: Pete" in their DescrMetadata (To: who is spoken to when the sentence names nobody).
    // With them the Module interprets for all the Users - each Proposition has its Subject - and makes no Goal: that is for the Module of the A-User told.
    public const string UsersMark = "Users: ", ToMark = "; To: ";
    private readonly SentenceReader _reader = new();
    private (IReadOnlyList<string> Users, string To)? _users;

    private static (IReadOnlyList<string>, string)? UsersIn(JsonObject cxd)
    {
        if ((string?)cxd["DescrMetadata"] is not { } said || !said.StartsWith(UsersMark, StringComparison.Ordinal)) return null;
        var at = said.IndexOf(ToMark, StringComparison.Ordinal);
        return (said[UsersMark.Length..(at < 0 ? said.Length : at)].Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries), at < 0 ? "" : said[(at + ToMark.Length)..].Trim());
    }

    private async Task<Understanding.Result?> MeaningAsync(string sentence, string? from)
    {
        var (users, to) = _users ?? ([], "A-User");
        if (_reader.Read(sentence, new(users, from ?? "speaker", to)) is { } read) return read;
        if (await Understanding.OfAsync(_model, sentence) is not { } asked) return null;
        // the model is told of no names: what it says is asked is asked of who is spoken to
        return _users is null ? asked : asked with { To = to.Length > 0 ? [to] : [], Propositions = asked.Propositions.Select(p => p.IsAction ? p with { Subject = to, Words = $"{p.Predicate} {p.Object}".Trim() } : p).ToList() };
    }

    private Task<bool> IsInstructionAsync(string sentence) => OrderGoal.IsInstructionAsync(_model, sentence);

    // The three Data of the sentence, given together with what is made of it. With no analysis from the model the Dialogue Act says only whether it is an order.
    private void Say(List<(string, JsonNode?)> outputs, Understanding.Result? meaning, string sentence, string? from, JsonObject tdo, bool order)
    {
        var (act, propositions, relations) = Understanding.DataOf(meaning ?? Understanding.Guarded(new(order ? "instruct" : "inform", [], []), sentence), sentence, from, tdo);
        outputs.Add((_act, act)); outputs.Add((_propositions, propositions)); outputs.Add((_relations, relations));
    }

    // What the H-User is told when an order cannot be taken further: what the ontologies hold of its words, or that they hold nothing.
    private static string ReasonOf(JsonObject answer)
    {
        var known = (answer["Entries"] as JsonArray ?? []).OfType<JsonObject>().Where(e => ((string?)e["Meaning"] ?? "").Contains(Asked) is false).Take(3).Select(e => (string?)e["Meaning"] ?? "")
            .Select(m => m.IndexOf(". ", StringComparison.Ordinal) is var i and > 0 ? m[..i] : m).Where(m => m.Length > 0)
            .Select(m => m.IndexOf(": ", StringComparison.Ordinal) is var j and > 0 ? $"{m[..j]} ({m[(j + 2)..]})" : m).ToList();
        if (answer["Found"]?.GetValue<bool>() == true && known.Count > 0) return "I do not know how to do that. I know " + string.Join(", ", known) + ", but not how to carry out what you ask.";
        if (answer["Found"]?.GetValue<bool>() == false && (string?)answer["DescrMetadata"] is { Length: > 0 }) return "I do not know how to do that, and I could not read my ontologies.";
        return "I do not know how to do that.";
    }

    // WHAT THE A-USER MAY BE ASKED FOR (2026-12-17): the Actions Domain Access gives with what each needs to be told. The sentence is matched to one of them by the language model, which also
    // takes from the sentence what the Action needs; the Goal is an act (an Objective whose IntentPayload names the Action and its Parameters), read back and carried out like any order.
    private const string Asked = "It can be asked for by giving: ", ReadAs = "It is read back as: ";
    private async Task<JsonObject?> AskedForAsync(JsonObject answer, JsonObject tdo, string sentence, string? from)
    {
        var options = new List<(string Id, string Name, string Words, List<(string Name, string What)> Wants, string Say)>();
        foreach (var e in (answer["Entries"] as JsonArray ?? []).OfType<JsonObject>())
        {
            var meaning = (string?)e["Meaning"] ?? ""; var at = meaning.IndexOf(Asked, StringComparison.Ordinal);
            if (at < 0 || (string?)e["Term"] is not { } iri) continue;
            var said = meaning.IndexOf(ReadAs, StringComparison.Ordinal) is var r and >= 0 && r < at ? meaning[(r + ReadAs.Length)..at].Trim() : "";
            var wants = meaning[(at + Asked.Length)..].Split(" | ", StringSplitOptions.RemoveEmptyEntries)
                .Select(p => p.IndexOf(" (", StringComparison.Ordinal) is var i and > 0 ? (p[..i], p[(i + 2)..].TrimEnd(')')) : (p, "")).ToList();
            var id = iri[(iri.IndexOf('#') + 1)..];
            options.Add((id, id, meaning.Split(':')[0], wants, said));
        }
        if (options.Count == 0) return null;
        var properties = new JsonObject { ["action"] = new JsonObject { ["type"] = "string", ["enum"] = new JsonArray(options.Select(o => (JsonNode)o.Id).Append("none").ToArray()) } };
        foreach (var w in options.SelectMany(o => o.Wants).GroupBy(w => w.Name)) properties[w.Key] = new JsonObject { ["type"] = "string" };
        var schema = new JsonObject { ["type"] = "object", ["properties"] = properties, ["required"] = new JsonArray("action") };
        var system = "A User says something to another User who serves it. Say which of these things the sentence asks the other User to do, or none - answer none unless the sentence clearly asks for one of them - and take from the sentence what that thing needs to be told; "
            + "leave out what the sentence does not say - above all a title, which is only what the sentence calls the meeting (the words 'MMM meeting' are no title) and a message, which is only what is to be said to the guests. "
            + "'You will serve as secretary' said to the one addressed means the secretary is me. The time now is " + DateTimeOffset.UtcNow.ToString("yyyy-MM-dd'T'HH:mm'Z'") + " UTC. Things: "
            + string.Join(" ", options.Select(o => $"{o.Id}: {o.Words}. Needs: " + string.Join("; ", o.Wants.Select(w => $"{w.Name} = {w.What}")) + "."));
        JsonObject? chosen;
        try { chosen = JsonNode.Parse(await _model.AnswerAsync(system, "The sentence: " + sentence, schema)) as JsonObject; }
        catch (Exception e) { Console.WriteLine($"Translation: could not match the sentence to an Action: {e.Message}"); return null; }
        if ((string?)chosen?["action"] is not { } picked || options.FirstOrDefault(o => o.Id == picked) is not { Id: not null } option) return null;
        var parameters = new JsonObject();
        foreach (var w in option.Wants)
            if (CleanValue(w.Name, (string?)chosen![w.Name], option.Words, sentence) is { Length: > 0 } value) parameters[w.Name] = value;
        var session = Session.Of(tdo);
        var goal = new JsonObject { ["Header"] = "MMC-GOA-V2.5" };
        session.Stamp(goal);
        goal["GoalID"] = NewId("goa"); goal["GoalTime"] = Time();
        goal["Provenance"] = new JsonObject { ["Source"] = "human_command" };
        if (from is not null) goal["Provenance"]!["SourceID"] = from;
        goal["Objectives"] = new JsonArray(new JsonObject
        {
            ["ObjectiveID"] = "O1", ["Description"] = option.Words, ["ActionType"] = "act",
            ["IntentPayload"] = new JsonObject { ["Action"] = option.Id, ["Parameters"] = parameters }.ToJsonString()
        });
        goal["Language"] = "en";
        goal["ReadBack"] = ReadBackOf(option.Say, option.Words, parameters);
        return goal;
    }

    private static readonly Dictionary<string, double> NumberWords = new(StringComparer.OrdinalIgnoreCase)
        { ["half"] = 0.5, ["one"] = 1, ["two"] = 2, ["three"] = 3, ["four"] = 4, ["five"] = 5, ["six"] = 6, ["seven"] = 7, ["eight"] = 8, ["nine"] = 9, ["ten"] = 10, ["eleven"] = 11, ["twelve"] = 12 };

    // What the model gave for a value, made what the Action can use. A value it fills in when the sentence gave none ("None", "N/A") is none; a number of hours is a number ("One" is 1); a title that only
    // repeats the words of the thing asked for ("MMM meeting" for "send an MMM meeting notice") is no title; "you" or "yourself" for the one who serves is me.
    private static string? CleanValue(string name, string? value, string actionWords, string sentence)
    {
        var v = (value ?? "").Trim().Trim('"', '\'');
        if (v.Length == 0 || v.ToLowerInvariant() is "none" or "null" or "n/a" or "na" or "nil" or "-" or "unknown" or "not given" or "not specified") return null;
        switch (name)
        {
            case "hours":
                if (double.TryParse(v.Split(' ')[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var h)) return h.ToString(System.Globalization.CultureInfo.InvariantCulture);
                return NumberWords.TryGetValue(v.Split(' ')[0], out var n) ? n.ToString(System.Globalization.CultureInfo.InvariantCulture) : null;
            case "title" or "message":
                // words of the person: they are in the sentence; what the model made up to fill the place ("Some unspecified message") is not
                if (!sentence.Contains(v, StringComparison.OrdinalIgnoreCase)) return null;
                if (name == "message") return v;
                var own = new HashSet<string>(System.Text.RegularExpressions.Regex.Split(actionWords.ToLowerInvariant(), @"\W+"));
                return System.Text.RegularExpressions.Regex.Split(v.ToLowerInvariant(), @"\W+").Where(x => x.Length > 0).All(own.Contains) ? null : v;
            case "to":
                // the thing or place in the sentence's words: "the seat", "my seat" is "seat"
                return System.Text.RegularExpressions.Regex.Replace(v.ToLowerInvariant(), @"^(the|a|an|my|your|our)\s+", "").Trim();
            case "secretary":
                return v.ToLowerInvariant() is "you" or "yourself" or "myself" or "i" ? "me" : v;
            default: return v;
        }
    }

    // What the A-User says it will do: the sentences of the Action's own template whose values were given ("me" is "I"); with no template, the Action's words and its values.
    private static string ReadBackOf(string template, string words, JsonObject values)
    {
        if (template.Length == 0) return "I will " + words + (values.Count > 0 ? ": " + string.Join(", ", values.Select(p => $"{p.Key} {p.Value}")) : "") + ". Shall I?";
        var sentences = System.Text.RegularExpressions.Regex.Split(template, @"(?<=[.?!])\s+").Select(t => System.Text.RegularExpressions.Regex.Replace(t, @"\{(\w+)\}", m =>
            (string?)values[m.Groups[1].Value] is { Length: > 0 } v ? (v.ToLowerInvariant() is "me" or "myself" ? "I" : v.TrimEnd('.')) : "\u0001"));
        return string.Join(" ", sentences.Where(t => !t.Contains('\u0001')));
    }

    // A GOING IS SAID BACK AS IT WAS ORDERED (M3369 F2, C1, C2): where, and on foot when that was said. Null when the order is anything else.
    private static string? GoingSaidBack(Understanding.Result? meaning)
    {
        if (meaning?.Propositions.Where(p => p.IsAction && !p.Negative).ToList() is not [{ Predicate: "go to" or "walk to" or "walk out of", Words.Length: > 0 } going]) return null;
        var words = System.Text.RegularExpressions.Regex.Replace(going.Words, @"\b(my|me|your)\b", x => x.Value.ToLowerInvariant() switch { "my" => "your", "me" => "you", _ => "my" }, System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        return $"I will {words}. Shall I?";
    }

    // Set where the User Agent keeps the Interaction History.
    public bool ResolvesThere { get; set; }
    private JsonObject? _context;
    private (JsonObject Tdo, string? From)? _waiting;

    // The sentence with "there" replaced by the place the Context Descriptors give; unchanged when they give none.
    private static JsonObject Resolved(JsonObject tdo, string? context)
    {
        var at = context?.IndexOf(CxtAim.ThereMark, StringComparison.Ordinal) ?? -1;
        if (at < 0) return tdo;
        var place = context![(at + CxtAim.ThereMark.Length)..];
        var words = TextOf(tdo)!;
        var way = System.Text.RegularExpressions.Regex.IsMatch(words, @"\b(go|take|drive|bring|walk|get)\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase) ? "to" : "at";
        var resolved = (JsonObject)tdo.DeepClone();
        resolved["TextDescriptorsData"] = new JsonArray(new JsonObject { ["Data"] = System.Text.RegularExpressions.Regex.Replace(words, @"\b(over\s+)?there\b", $"{way} the {place}", System.Text.RegularExpressions.RegexOptions.IgnoreCase) });
        return resolved;
    }

    // The Entity State of who gave the order: its Goals are the order.
    private static JsonObject StateOf(JsonObject goal, JsonObject tdo)
    {
        var state = new JsonObject { ["Header"] = "MMC-EST-V2.5" };
        foreach (var id in new[] { "MInstanceID", "UEnvironmentID" }) if ((string?)tdo[id] is { } v) state[id] = v;
        state["EntityStateID"] = NewId("est");
        state["Goals"] = new JsonArray(goal);
        return state;
    }

    public override async Task<Message> ProcessAsync(Message message)
    {
        var outputs = new List<(string, JsonNode?)>();
        if (Read(message, _onqIn) is { } answer && (string?)answer["Mode"] == "RS" && _asked.Remove((string?)answer["RequestID"] ?? "", out var held))
        {
            var isOrder = held.Meaning?.IsOrder ?? await IsInstructionAsync(held.Sentence);
            Say(outputs, held.Meaning, held.Sentence, held.From, held.Tdo, isOrder);
            if (!isOrder) { }
            else if (await AskedForAsync(answer, held.Tdo, held.Sentence, held.From) is { } asked) { if (Understanding.GoalAsSaid(asked, held.Meaning) is { } wanted) { if (((string?)wanted["ReadBack"])?.StartsWith("I will go to ", StringComparison.Ordinal) == true && GoingSaidBack(held.Meaning) is { } back) wanted["ReadBack"] = back; outputs.Add((_goal, StateOf(wanted, held.Tdo))); } }
            else
            {
                outputs.Add((_nun, Text(ReasonOf(answer).TrimEnd('.') + ": " + held.Sentence)));
            }
        }
        if (Read(message, _auc) is { } rq && Auc.IsRequest(rq)) outputs.Add((_aucOut, Auc.Status(rq)));
        if (Read(message, _wordsIn) is not null) { if (_echoes > 0) _echoes--; else _readbackWaiting = true; }
        var from = message.Ports.TryGetValue(_source, out var raw) && !string.IsNullOrWhiteSpace(raw) ? (JsonNode.Parse(raw) is JsonValue v && v.TryGetValue<string>(out var s) ? s : raw) : null;
        // A SENTENCE THAT SAYS "there" (2026-12-25) waits for the Context Descriptors of its own words, in which Context Description says where that is; Translation alone resolves it (M3367).
        if (Read(message, _cxd) is { } cxd) { if (UsersIn(cxd) is { } users) _users = users; else _context = cxd; }
        var tdo = Read(message, _tdo);
        if (ResolvesThere && tdo is not null && TextOf(tdo) is { } words && CxtAim.SaysThere(words)) { _waiting = (tdo, from); tdo = null; }
        if (_waiting is { } held2 && _context is not null && CxtAim.WordsOf(_context) == TextOf(held2.Tdo))
        {
            tdo = Resolved(held2.Tdo, (string?)_context["DescrMetadata"]);
            from = held2.From; _waiting = null; _context = null;
        }
        if (tdo is not null && TextOf(tdo) is { Length: > 0 } sentence)
        {
            var session = Session.Of(tdo);
            if (_readbackWaiting && OrderGoal.Answer(sentence) is not null)
            {
                _readbackWaiting = false; _echoes = 1;
                outputs.Add((_answer, Text(sentence)));
                Say(outputs, new(OrderGoal.Answer(sentence) == true ? "confirm" : "disconfirm", [], []), sentence, from, tdo, false);
                return Give(message, outputs);
            }
            if (MotionProcess is not null && Ride.Is(sentence))
            {
                outputs.Add((_goal, StateOf(Ride.Goal(sentence.Trim(), session), tdo)));
                return Give(message, outputs);
            }
            // THE SENTENCE IS UNDERSTOOD BEFORE ANYTHING ACTS ON IT (PGM-FEN). A question or a statement is no order; neither is one that only forbids.
            var meaning = await MeaningAsync(sentence, from);
            if (_users is not null || meaning is { } m0 && (!m0.IsOrder || m0.OnlyForbids || m0.OnlyHolds))
            {
                Say(outputs, meaning, sentence, from, tdo, false);
                return Give(message, outputs);
            }
            var order = FixedOrders ? await OrderGoal.Of(_model, sentence, session) : null;
            if (TurnTrace.Enabled) Console.WriteLine($"DIAGTRL sentence=[{sentence}] from=[{from}] order={(order is null ? "null" : "goal")}");
            if (order is null && AsksDomainAccess)
            {
                var id = NewId("onq");
                _asked[id] = (tdo, sentence, from, meaning);
                var query = new JsonObject { ["Header"] = "MMC-ONQ-V2.5", ["Mode"] = "RQ" };
                session.Stamp(query);
                query["OntologyQueryID"] = id; query["OntologyQueryTime"] = Time(); query["Part"] = "ActionsAndProcessActions"; query["Query"] = sentence;
                outputs.Add((_onqOut, query));
            }
            else if (order is null) Say(outputs, meaning, sentence, from, tdo, meaning?.IsOrder ?? Understanding.Guarded(new("", [], []), sentence).OnlyForbids);
            else
            {
                Say(outputs, meaning, sentence, from, tdo, true);
                var goal = (JsonObject)order.Goal.DeepClone();
                if (from is not null && goal["Provenance"] is JsonObject provenance) provenance["SourceID"] = from;
                if (Understanding.GoalAsSaid(goal, meaning) is { } made) outputs.Add((_goal, StateOf(made, tdo)));
            }
        }
        return Give(message, outputs);
    }
}
