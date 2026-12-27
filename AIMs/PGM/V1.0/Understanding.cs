using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace Mpai.Pgm;

// WHAT INTERPRETATION IN CONTEXT GIVES FOR A SENTENCE (PGM-IIC): its Dialogue Act (what the speaker does with it, ISO 24617-2; MMC-TEE-V2.5), its Propositions (what it says, one for
// each thing said; MMC-PRP-V2.5) and the Semantic Relations between them (a condition, one before another; MMC-SRD-V2.5). Only an instruct or a request is an order, and what is
// asked not to be done is never done.
public static class Understanding
{
    public const string Instruct = "instruct", Request = "request", Nobody = "A-User";      // Nobody: no User is named, whoever receives the sentence
    public const string ActType = "MMC-TEE-V2.5", PropositionType = "MMC-PRP-V2.5", RelationType = "MMC-SRD-V2.5";
    public const string Condition = "Condition", Before = "Temporal-Before", Overlap = "Synchrony";

    public static readonly string[] Functions = ["instruct", "request", "inform", "propositionalQuestion", "setQuestion", "checkQuestion", "confirm", "disconfirm", "initialGreeting", "thanking"];

    // An action: Predicate is what is done (with where it leads or how: "go to", "walk to", "close"), Object the Item it is applied to (the Target of the Proposition).
    // Words: the order in words, said by itself, with what points replaced by what it points to. With: who goes along (read here, not given).
    public sealed record Said(string Subject, bool IsAction, string Predicate, string Object, bool Negative)
    {
        public string Words { get; init; } = "";
        internal IReadOnlyList<string> With { get; init; } = [];
    }
    public sealed record Link(string Type, int First, int Second);
    public sealed record Result(string Function, IReadOnlyList<Said> Propositions, IReadOnlyList<Link> Relations)
    {
        public IReadOnlyList<string> To { get; init; } = [];      // who is spoken to; empty when it is not known here
        public bool IsOrder => Function is "instruct" or "request";
        // All it asks to be done, it asks not to be done.
        public bool OnlyForbids => Propositions.Any(p => p.IsAction) && Propositions.Where(p => p.IsAction).All(p => p.Negative);
        // To stop and to wait for nothing in particular: there is nothing to plan and no action to make.
        public bool OnlyHolds => Propositions.Any(p => p.IsAction) && Propositions.Where(p => p.IsAction).All(p => p.Predicate is "stop" or "wait" && p.Object.Length == 0);
    }

    private const string System_ =
        "A User says a sentence to another User who serves it. Analyse the sentence. Do not carry it out.\n"
        + "function: what the speaker does with it. instruct: tells the other to do or not to do something ('open the door', 'do not open the door', 'I want you to sing'). "
        + "request: the same, asked politely, also in the form of a question ('can you ring the bell?', 'please close the window'). propositionalQuestion: a yes/no question ('is the door open?'). "
        + "setQuestion: a what/who/where/when/how question ('where are you?'). checkQuestion: asks to confirm something ('the door is closed, isn't it?'). "
        + "inform: states, corrects or teaches ('the bell is rung inside'). confirm: yes. disconfirm: no. initialGreeting: hello. thanking: thank you.\n"
        + "propositions: one for each thing said. For something to be done: action true, subject 'A-User' (the one addressed), predicate the verb ('open'), object the thing it is done to ('door', or empty). "
        + "For something stated or asked: action false, subject the thing spoken of, predicate the verb ('is'), object what is said of it.\n"
        + "relations: between two propositions, by their numbers from 1. Condition: the first is the condition of the second ('if Anna is there, say hello'). "
        + "Temporal-Before: the first is done before the second ('ring the bell and then open the door'; in 'before you open the door, ring the bell' ringing is the first). No relation when there is none.";

    private static JsonObject Schema()
    {
        JsonObject Str() => new() { ["type"] = "string" };
        JsonObject Enum(IEnumerable<string> values) => new() { ["type"] = "string", ["enum"] = new JsonArray(values.Select(v => (JsonNode)v).ToArray()) };
        JsonObject Obj(JsonObject properties) => new() { ["type"] = "object", ["required"] = new JsonArray(properties.Select(p => (JsonNode)p.Key).ToArray()), ["properties"] = properties };
        JsonObject List(JsonObject items) => new() { ["type"] = "array", ["maxItems"] = 6, ["items"] = items };
        return Obj(new JsonObject
        {
            ["function"] = Enum(Functions),
            ["propositions"] = List(Obj(new JsonObject { ["subject"] = Str(), ["action"] = new JsonObject { ["type"] = "boolean" }, ["predicate"] = Str(), ["object"] = Str() })),
            ["relations"] = List(Obj(new JsonObject { ["type"] = Enum([Condition, Before]), ["first"] = new JsonObject { ["type"] = "integer" }, ["second"] = new JsonObject { ["type"] = "integer" } }))
        });
    }

    // The words that forbid are read from the sentence itself, whatever the model made of them.
    private static readonly Regex Forbidding = new(@"\b(?:do not|don't|don’t|never)\s+(\w+)(?:\s+(?:the|a|an|my|your)?\s*(\w+))?", RegexOptions.IgnoreCase);

    // Null when the model gives no analysis.
    public static async Task<Result?> OfAsync(ILanguageModel model, string sentence)
    {
        JsonObject? a;
        try { a = JsonNode.Parse(await model.AnswerAsync(System_, "The sentence: " + sentence, Schema())) as JsonObject; }
        catch (Exception e) { Console.WriteLine($"Interpretation: the sentence was not analysed: {e.Message}"); return null; }
        if ((string?)a?["function"] is not { } function || !Functions.Contains(function)) return null;
        var said = (a["propositions"] as JsonArray ?? []).OfType<JsonObject>().Select(p => new Said(
            (string?)p["subject"] ?? "", p["action"]?.GetValue<bool>() == true, (string?)p["predicate"] ?? "", (string?)p["object"] ?? "", false)).ToList();
        var links = (a["relations"] as JsonArray ?? []).OfType<JsonObject>()
            .Select(r => new Link((string?)r["type"] ?? "", (int?)r["first"] ?? 0, (int?)r["second"] ?? 0))
            .Where(l => l.Type is Condition or Before && l.First != l.Second && l.First >= 1 && l.First <= said.Count && l.Second >= 1 && l.Second <= said.Count).ToList();
        return Guarded(new Result(function, said, links), sentence);
    }

    // What the sentence itself forbids is negative, and a condition is one only when the sentence has a word for one.
    public static Result Guarded(Result r, string sentence)
    {
        var said = r.Propositions.ToList();
        foreach (Match m in Forbidding.Matches(sentence))
        {
            var (verb, thing) = (m.Groups[1].Value, m.Groups[2].Value);
            var at = said.FindIndex(p => p.IsAction && p.Predicate.Contains(verb, StringComparison.OrdinalIgnoreCase));
            if (at >= 0) said[at] = said[at] with { Negative = true };
            else said.Add(new Said("A-User", true, verb.ToLowerInvariant(), thing.ToLowerInvariant(), true));
        }
        // a statement or a question of one thing only, with a word that denies it
        if (said.Count == 1 && !said[0].IsAction && Regex.IsMatch(sentence, @"\b(not|never|no longer)\b|n't\b|n’t\b", RegexOptions.IgnoreCase)) said[0] = said[0] with { Negative = true };
        var conditional = Regex.IsMatch(sentence, @"\b(if|when|whenever|unless|in case|once|as soon as)\b", RegexOptions.IgnoreCase);
        return r with { Propositions = said, Relations = r.Relations.Where(l => l.Type != Condition || conditional).ToList() };
    }

    private static readonly Dictionary<string, string> Dimensions = new() { ["initialGreeting"] = "SocialObligationsManagement", ["thanking"] = "SocialObligationsManagement" };

    // The three Data of a sentence. The Propositions are an array of MMC-PRP instances; there are Semantic Relations only when there are some.
    public static (JsonObject Act, JsonArray Propositions, JsonObject? Relations) DataOf(Result r, string sentence, string? from, JsonObject tdo)
    {
        var dimension = Dimensions.GetValueOrDefault(r.Function, "Task");
        var ids = r.Propositions.Select((_, i) => PgmAim.NewId("prp") + "-P" + (i + 1)).ToList();
        var propositions = new JsonArray();
        JsonObject One(string id, JsonObject body, string words)
        {
            var p = new JsonObject { ["Header"] = PropositionType, ["PropositionID"] = id, ["Proposition"] = body };
            if (words.Length > 0) p["DescrMetadata"] = words;
            foreach (var key in new[] { "MInstanceID", "UEnvironmentID" }) if ((string?)tdo[key] is { } v) p[key] = v;
            return p;
        }
        for (var i = 0; i < r.Propositions.Count; i++)
        {
            var s = r.Propositions[i];
            var body = new JsonObject
            {
                ["Subject"] = s.Subject, ["PredicateCategory"] = s.IsAction ? "Action" : "State", ["PredicateClass"] = s.IsAction ? "performs" : "is",
                ["Object"] = s.IsAction ? s.Predicate : s.Object, ["Polarity"] = s.Negative ? "negative" : "positive", ["Domain"] = s.IsAction ? "Task" : "PhysicalWorld"
            };
            if (s.IsAction && s.Object.Length > 0) body["Target"] = s.Object;
            propositions.Add(One(ids[i], body, s.Words));
        }

        string[] to = r.To.Count > 0 ? [.. r.To] : ["A-User"];
        var act = new JsonObject
        {
            ["Header"] = ActType, ["TimeEventExpressionID"] = PgmAim.NewId("dac"),
            ["Participants"] = new JsonArray(new JsonObject { ["id"] = from ?? "speaker", ["role"] = "speaker" }),
            ["FunctionalSegments"] = new JsonArray(new JsonObject { ["id"] = "fs1", ["source"] = from ?? "speaker", ["modality"] = "text", ["text"] = sentence }),
            ["CommunicativeFunctions"] = new JsonArray(new JsonObject { ["id"] = r.Function, ["label"] = r.Function, ["dimension"] = dimension }),
            ["DialogueActs"] = new JsonArray(new JsonObject
            {
                ["id"] = "da1", ["segmentRef"] = "fs1", ["senderRef"] = from ?? "speaker", ["addresseeRefs"] = new JsonArray(to.Select(x => (JsonNode)x).ToArray()), ["functionRef"] = r.Function, ["dimension"] = dimension,
                ["semanticContent"] = new JsonObject { ["PropositionRefs"] = new JsonArray(ids.Select(x => (JsonNode)x).ToArray()) }
            })
        };
        foreach (var x in to) ((JsonArray)act["Participants"]!).Add((JsonNode)new JsonObject { ["id"] = x, ["role"] = "addressee", ["type"] = "agent" });
        if ((string?)tdo["MInstanceID"] is { } mi) act["MInstanceID"] = mi;

        JsonObject? relations = r.Relations.Count == 0 ? null : new JsonObject
        {
            ["Header"] = RelationType, ["SemRelDisID"] = PgmAim.NewId("srd"),
            ["Relations"] = new JsonArray(r.Relations.Select((l, i) => (JsonNode)new JsonObject
            {
                ["relationId"] = "r" + (i + 1), ["type"] = l.Type,
                ["arguments"] = new JsonArray(new JsonObject { ["role"] = "Arg1", ["contentRef"] = ids[l.First - 1] }, new JsonObject { ["role"] = "Arg2", ["contentRef"] = ids[l.Second - 1] })
            }).ToArray())
        };
        return (act, propositions, relations);
    }

    // ---- what the three say, to whoever receives them

    public static string? FunctionOf(JsonObject? act) => (string?)(act?["DialogueActs"] as JsonArray)?.OfType<JsonObject>().FirstOrDefault()?["functionRef"];
    public static string? SentenceOf(JsonObject? act) => (string?)(act?["FunctionalSegments"] as JsonArray)?.OfType<JsonObject>().FirstOrDefault()?["text"];
    public static IEnumerable<(string Id, JsonObject Body)> Bodies(JsonArray? propositions) =>
        (propositions ?? []).OfType<JsonObject>().Where(p => p["Proposition"] is JsonObject).Select(p => ((string?)p["PropositionID"] ?? "", (JsonObject)p["Proposition"]!));

    // The Objective of a Goal that says what is said: all the words (the verb and what it is done to) are in the Objective's description. Null when none or more than one.
    public static JsonObject? ObjectiveOf(string said, IEnumerable<JsonObject> objectives)
    {
        var words = said.ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries).Where(w => w is not ("the" or "a" or "an")).ToArray();
        if (words.Length == 0) return null;
        var found = objectives.Where(o => words.All(w => Regex.IsMatch(((string?)o["Description"] ?? "").ToLowerInvariant(), $@"\b{Regex.Escape(w)}\b"))).Take(2).ToList();
        return found.Count == 1 ? found[0] : null;
    }

    // The Goal of a sentence, made as the sentence says: what it asks not to be done is not in it, and what it says comes before another is before it. Null when nothing is left.
    public static JsonObject? GoalAsSaid(JsonObject goal, Result? meaning)
    {
        if (meaning is null || goal["Objectives"] is not JsonArray { Count: > 0 } all) return goal;
        var objectives = all.OfType<JsonObject>().ToList();
        string Words(Said s) => $"{s.Predicate.Split(' ')[0]} {s.Object.Split(' ')[^1]}".Trim();      // the verb, and the noun of what it is done to
        foreach (var s in meaning.Propositions.Where(p => p.IsAction && p.Negative))
            if (ObjectiveOf(Words(s), objectives) is { } forbidden) objectives.Remove(forbidden);
        if (objectives.Count == 0) return null;
        foreach (var link in meaning.Relations.Where(l => l.Type == Before))
        {
            if (ObjectiveOf(Words(meaning.Propositions[link.First - 1]), objectives) is not { } first
                || ObjectiveOf(Words(meaning.Propositions[link.Second - 1]), objectives) is not { } second || ReferenceEquals(first, second)) continue;
            if (objectives.IndexOf(first) < objectives.IndexOf(second)) continue;
            objectives.Remove(first); objectives.Insert(objectives.IndexOf(second), first);
        }
        if (objectives.SequenceEqual(all.OfType<JsonObject>())) return goal;
        // the Objectives that follow one another do so in the new order
        var chained = objectives.Any(o => o["After"] is not null);
        var made = objectives.Select(o => (JsonObject)o.DeepClone()).ToList();
        for (var i = 0; i < made.Count && chained; i++)
        {
            made[i].Remove("After");
            if (i > 0) made[i]["After"] = new JsonArray((JsonNode?)(string?)made[i - 1]["ObjectiveID"]);
        }
        goal["Objectives"] = new JsonArray(made.Select(o => (JsonNode)o).ToArray());
        return goal;
    }
}
