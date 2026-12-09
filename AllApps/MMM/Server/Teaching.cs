using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Mpai.Pgm;

namespace Mpai.Mmm.Server;

// TEACHING AN A-USER, PHASE 1 (night request N-82, 2026-12-08; M3349 "Teaching A-Users through dialogue"). The H-User corrects an A-User in the box where it commands it. The language model
// only translates the sentence into statements in the terms of a small ontology of a visit to an apartment (Services/ontologies/APT/V0.1); software checks them (known terms, known
// relations, the right kind at each end) and says them back; the H-User accepts or rewords. Only what is accepted is kept - with the world's state, with who taught it, when and after
// what, so that it can be withdrawn - and it holds for the A-Users of that H-User, given to them with their Domain Knowledge. Nothing here makes an A-User act on it: that is N-83.
public sealed record Statement(string Subject, string Relation, string Object);

public sealed class Vocabulary
{
    private readonly Dictionary<string, (string Kind, string Words)> terms;
    private readonly Dictionary<string, (string Subject, string Object, string Said)> relations;

    private Vocabulary(JsonNode v)
    {
        terms = v["Terms"]!.AsArray().ToDictionary(t => (string)t!["Id"]!, t => ((string)t!["Kind"]!, (string)t["Words"]!));
        relations = v["Relations"]!.AsArray().ToDictionary(r => (string)r!["Id"]!, r => ((string)r!["Subject"]!, (string)r["Object"]!, (string)r["Said"]!));
    }

    public static Vocabulary Load(string repo) =>
        new(JsonNode.Parse(File.ReadAllText(Path.Combine(repo, "Services", "ontologies", "APT", "V0.1", "apartment.vocabulary.json")))!);

    // Known terms, a known relation, and the kind of term the relation asks for at each end.
    public bool Check(Statement s) =>
        relations.TryGetValue(s.Relation, out var r) && terms.TryGetValue(s.Subject, out var a) && terms.TryGetValue(s.Object, out var b) && a.Kind == r.Subject && b.Kind == r.Object;

    public string Say(Statement s) => relations[s.Relation].Said.Replace("{s}", terms[s.Subject].Words).Replace("{o}", terms[s.Object].Words);
    public string Say(IEnumerable<Statement> all) => string.Join("; ", all.Select(Say));

    private string[] OfKind(string kind) => terms.Where(t => t.Value.Kind == kind).Select(t => t.Key).ToArray();

    // The answer the model may give: a correction or an order, and statements each of one relation with terms of its kinds only.
    private JsonObject Schema()
    {
        static JsonObject One(IEnumerable<string> values) => new() { ["type"] = "string", ["enum"] = new JsonArray(values.Select(v => (JsonNode)v).ToArray()) };
        var forms = new JsonArray(relations.Select(r => (JsonNode)new JsonObject
        {
            ["type"] = "object",
            ["properties"] = new JsonObject { ["subject"] = One(OfKind(r.Value.Subject)), ["relation"] = One([r.Key]), ["object"] = One(OfKind(r.Value.Object)) },
            ["required"] = new JsonArray("subject", "relation", "object")
        }).ToArray());
        return new JsonObject
        {
            ["type"] = "object",
            ["properties"] = new JsonObject { ["kind"] = One(["correction", "order"]), ["statements"] = new JsonObject { ["type"] = "array", ["maxItems"] = 3, ["items"] = new JsonObject { ["anyOf"] = forms } } },
            ["required"] = new JsonArray("kind", "statements")
        };
    }

    private string Instructions() =>
        "A person speaks to an assistant that acts for them in a virtual apartment. Decide whether the sentence is an ORDER (it asks the assistant to do something now or later) or a CORRECTION "
        + "(it says that what the assistant did was wrong, or states how things are or should be done in an apartment). For an order, give no statements. For a correction, translate what it says "
        + "into statements (subject, relation, object), only what the sentence says, using only these terms and relations.\nTerms:\n"
        + string.Join("\n", terms.Select(t => $"{t.Key} ({t.Value.Kind}): {t.Value.Words}"))
        + "\nRelations:\n" + string.Join("\n", relations.Select(r => $"{r.Key} ({r.Value.Subject}, {r.Value.Object}): {r.Value.Said.Replace("{s}", "subject").Replace("{o}", "object")}"))
        + "\nExamples:\n"
        + "\"No, we do not sit in the kitchen, the sofa is in the living room.\" -> {\"kind\":\"correction\",\"statements\":[{\"subject\":\"Sofa\",\"relation\":\"isAt\",\"object\":\"LivingRoom\"}]}\n"
        + "\"Wrong: a guest never goes into the bedroom without being asked.\" -> {\"kind\":\"correction\",\"statements\":[{\"subject\":\"Guest\",\"relation\":\"doesNotEnter\",\"object\":\"Bedroom\"}]}\n"
        + "\"No, a guest waits in the entrance hall.\" -> {\"kind\":\"correction\",\"statements\":[{\"subject\":\"Guest\",\"relation\":\"waitsAt\",\"object\":\"EntranceHall\"}]}\n"
        + "\"That was wrong, one takes leave in the entrance hall.\" -> {\"kind\":\"correction\",\"statements\":[{\"subject\":\"TakingLeave\",\"relation\":\"doneFrom\",\"object\":\"EntranceHall\"}]}\n"
        + "\"Go to the kitchen.\" -> {\"kind\":\"order\",\"statements\":[]}";

    // What the model makes of a sentence: whether it is a correction and, if so, the statements that pass the check, with no repetitions.
    public async Task<(bool Correction, List<Statement> Statements)> TranslateAsync(ILanguageModel model, string said, string order, string did)
    {
        var context = (order.Length > 0 ? $"The last order was: {order}\n" : "") + (did.Length > 0 ? $"The assistant then said: {did}\n" : "");
        var answer = JsonNode.Parse(await model.AnswerAsync(Instructions(), context + "The sentence: " + said, Schema()));
        var all = (answer?["statements"] as JsonArray ?? []).OfType<JsonObject>()
            .Select(s => new Statement((string?)s["subject"] ?? "", (string?)s["relation"] ?? "", (string?)s["object"] ?? "")).Where(Check).Distinct().ToList();
        return ((string?)answer?["kind"] == "correction", all);
    }

    // WHICH SENTENCES THE MODEL IS ASKED ABOUT: those that open as a correction or as a statement of how things are. An order ("go to the door") goes to the Module as before, without the
    // model being asked first. No word of any particular case is here.
    public static bool MayBeCorrection(string said) => Regex.IsMatch(Unaddressed(said),
        @"^(no\b|nope\b|wrong\b|not like that|that('s| is| was) (not|wrong)|you should|you shouldn't|you must|you mustn't|next time|remember\b(?! to\b)|never\b|always\b|there (is|are)\b|(a|an|the) \w+|(visitors?|guests?|residents?|bells?|doorbells?|one) \w+)",
        RegexOptions.IgnoreCase);

    // Without the name the A-User is addressed by ("Anna, no: ...").
    public static string Unaddressed(string said) => Regex.Replace(said.Trim(), @"^(?!(no|nope|wrong|yes|ok|okay|remember|never|always)\b)\p{L}+\s*[,:]\s*", "", RegexOptions.IgnoreCase);

    public static bool Accepts(string said) => Regex.IsMatch(Unaddressed(said), @"^(yes|yes,? please|accept|accepted|keep it|ok|okay|right|correct|that's right|that is right|exactly)[.! ]*$", RegexOptions.IgnoreCase);
    public static bool Refuses(string said) => Regex.IsMatch(Unaddressed(said), @"^(no|cancel|forget it|drop it|do not keep it|don't keep it)[.! ]*$", RegexOptions.IgnoreCase);
}

public sealed record Lesson(int N, string When, string TaughtBy, string ToldTo, string Said, string AfterOrder, string AfterDoing, List<Statement> Statements, string? Withdrawn);

// WHAT HAS BEEN ACCEPTED, kept in a file with the world's state (no file: kept only while the server runs). A lesson withdrawn stays in the file, marked with when.
public sealed class Lessons
{
    private readonly string? file;
    private readonly List<Lesson> all = [];
    public event Action<string>? Changed;      // whose lessons changed (the human)

    public Lessons(string? file)
    {
        this.file = file;
        if (file is not null && File.Exists(file))
            try { all = System.Text.Json.JsonSerializer.Deserialize<List<Lesson>>(File.ReadAllText(file)) ?? []; }
            catch (Exception e)
            {
                var aside = file + $".unreadable-{DateTime.Now:yyyy-MM-dd-HHmmss}";
                File.Move(file, aside);
                Console.Error.WriteLine($"What the A-Users were taught could not be read ({e.Message}): the file is kept in {aside}.");
            }
    }

    // Those that hold for a human: its own, not withdrawn.
    public IReadOnlyList<Lesson> Of(string human) { lock (all) return all.Where(l => l.TaughtBy == human && l.Withdrawn is null).ToList(); }

    public Lesson Keep(string human, string aUser, string said, string order, string did, List<Statement> statements)
    {
        Lesson lesson;
        lock (all) { lesson = new Lesson(all.Count + 1, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"), human, aUser, said, order, did, statements, null); all.Add(lesson); Write(); }
        Changed?.Invoke(human);
        return lesson;
    }

    public bool Withdraw(string human, int n)
    {
        lock (all)
        {
            var i = all.FindIndex(l => l.N == n && l.TaughtBy == human && l.Withdrawn is null);
            if (i < 0) return false;
            all[i] = all[i] with { Withdrawn = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") };
            Write();
        }
        Changed?.Invoke(human);
        return true;
    }

    private void Write()
    {
        if (file is null) return;
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file + ".writing", System.Text.Json.JsonSerializer.Serialize(all, new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
        File.Move(file + ".writing", file, overwrite: true);
    }
}
