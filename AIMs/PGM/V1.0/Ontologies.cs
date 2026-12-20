using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Mpai.Pgm;

// THE ONTOLOGIES DOMAIN ACCESS DRAWS UPON (2026-12-17). Domain Access resolves what the AIMs of the A-User ask against knowledge outside the Module (PGM-AUA, Domain Access: "external domain
// knowledge sources"); the ontologies of the standards and of the drafts beside them are one such source. Each ontology is given as the vocabulary file made with it (<name>.vocabulary.json:
// its terms with the words for them, its relations and its statements); the folder of all of them is the setting Domain.Ontologies. A word is looked for in all of them: an App is not
// bound to the ontology it was made with (the MMM Life A-User is told "go to the MMM room" and the meeting ontology knows the room).
public sealed class OntologyIndex
{
    public sealed record Term(string Ontology, string Base, string Id, string Kind, string Words, IReadOnlyList<string> Names)
    {
        public string Iri => Base + Id;
        public string KindIri => Base + Kind;
    }
    public sealed record Hit(Term Term, string Named);

    public static readonly OntologyIndex Empty = new([], [], new Dictionary<string, List<string>>(), []);

    public IReadOnlyList<Term> Terms { get; }
    public IReadOnlyList<string> Ontologies { get; }
    // What could not be read (a missing folder, a file that is no vocabulary): Domain Access tells A-User Control, it does not hide it.
    public IReadOnlyList<string> Unreadable { get; }
    // WHAT AN ACTION NEEDS AND CHANGES (2026-12-17, M3360): an Action of an ontology says, in facts, what must hold for it, what it adds and removes, which Right it takes and how it fails.
    // The sentences are made when the ontology is read, with the facts said in the words the ontology gives them.
    public sealed record ActionInfo(string Iri, string Words, string Performer, string Needs, string Adds, string Removes, string Right, string Fails, string Basis, string PlanKind, string Name = "", IReadOnlyDictionary<string, string>? Ask = null, string Say = "");
    private readonly Dictionary<string, ActionInfo> actions = new();                  // Action IRI -> what it needs and changes
    private readonly Dictionary<string, List<string>> realisedBy = new();             // Activity IRI -> the Actions that carry it out
    public int ActionCount => actions.Count;
    public ActionInfo? ActionOf(Term t) => actions.GetValueOrDefault(t.Iri);
    // The Actions an A-User may be asked for (they say what they need to be told) and what they take: name (what it is), separated by ' | '.
    public const string AskedForBy = "It can be asked for by giving: ", ReadBackAs = "It is read back as: ";
    public IEnumerable<(Term Term, ActionInfo Action)> Askable => Terms.Where(t => actions.TryGetValue(t.Iri, out var a) && a.Ask is not null).Select(t => (t, actions[t.Iri]));
    // WHETHER WHAT WAS SAID IS ASKING FOR SOMETHING THE A-USER MAY BE ASKED FOR (2026-12-18): its words name an Action that has an Ask, or an Activity such an Action carries out (a saying of the Activity).
    public bool AsksForAnAction(string text) => NamedAskable(text).Count > 0;
    private List<(Term Term, ActionInfo Action)> NamedAskable(string text)
    {
        var named = Find(text).SelectMany(h => realisedBy.GetValueOrDefault(h.Term.Iri, []).Append(h.Term.Iri)).ToHashSet(StringComparer.Ordinal);
        return Askable.Where(a => named.Contains(a.Term.Iri)).ToList();
    }
    // What to offer for a sentence (N-88, 2026-12-19): the Actions its words name, when they name any - "I want to get out" is a saying of the ontology, for one Action, and is not to be guessed among the
    // others (the language model took it for going to a seat once the Actions every domain shares were offered beside it); otherwise all that can be asked for.
    public IEnumerable<(Term Term, ActionInfo Action)> AskableFor(string text) => NamedAskable(text) is { Count: > 0 } named ? named : Askable;

    private readonly Dictionary<string, List<string>> statements;   // term IRI -> what is known of it, each as a sentence

    private OntologyIndex(IReadOnlyList<Term> terms, IReadOnlyList<string> ontologies, Dictionary<string, List<string>> statements, IReadOnlyList<string> unreadable,
        Dictionary<string, ActionInfo>? actions = null, Dictionary<string, List<string>>? realisedBy = null)
    {
        (Terms, Ontologies, this.statements, Unreadable) = (terms, ontologies, statements, unreadable);
        if (actions is not null) this.actions = actions;
        if (realisedBy is not null) this.realisedBy = realisedBy;
    }

    public static OntologyIndex Load(string folder)
    {
        var terms = new List<Term>(); var names = new List<string>(); var said = new Dictionary<string, List<string>>(); var bad = new List<string>();
        var actions = new Dictionary<string, ActionInfo>(); var realised = new Dictionary<string, List<string>>();
        if (!Directory.Exists(folder)) return new OntologyIndex([], [], said, [folder]);
        foreach (var file in Directory.EnumerateFiles(folder, "*.vocabulary.json", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal))
        {
            try
            {
                var v = JsonNode.Parse(File.ReadAllText(file)) as JsonObject ?? throw new InvalidDataException("not an object");
                var @base = (string)v["Ontology"]!;
                var parts = file.Replace('\\', '/').Split('/');
                var name = parts.Length >= 3 ? $"{parts[^3]} {parts[^2]}" : Path.GetFileNameWithoutExtension(file);
                names.Add(name);
                var words = new Dictionary<string, string>();
                foreach (var t in v["Terms"]!.AsArray().OfType<JsonObject>())
                {
                    var id = (string)t["Id"]!; var w = (string)t["Words"]!; words[id] = w;
                    var all = new List<string> { w, StripLead(w) };
                    all.AddRange((t["Sayings"] as JsonArray ?? []).Select(s => (string?)s ?? ""));
                    all.AddRange(all.ToList().Select(StripLead));
                    var distinct = all.Select(n => n.Trim()).Where(n => n.Length >= 3).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                    terms.Add(new Term(name, @base, id, (string)t["Kind"]!, w, distinct));
                }
                ReadActions(v, @base, name, actions, realised);
                var relations = v["Relations"]!.AsArray().OfType<JsonObject>().ToDictionary(r => (string)r["Id"]!, r => (string)r["Said"]!);
                foreach (var s in v["Statements"]!.AsArray().OfType<JsonArray>())
                {
                    var (a, r, b) = ((string)s[0]!, (string)s[1]!, (string)s[2]!);
                    if (!words.TryGetValue(a, out var wa) || !words.TryGetValue(b, out var wb)) continue;
                    var sentence = relations.TryGetValue(r, out var tmpl) ? tmpl.Replace("{s}", wa).Replace("{o}", wb) : r == "partOf" ? $"{wa} is part of {wb}" : null;
                    if (sentence is null) continue;
                    if (!said.TryGetValue(@base + a, out var list)) said[@base + a] = list = [];
                    list.Add(sentence);
                }
            }
            catch (Exception e) { bad.Add($"{file}: {e.Message}"); }
        }
        return new OntologyIndex(terms, names, said, bad, actions, realised);
    }

    private static void ReadActions(JsonObject v, string @base, string name, Dictionary<string, ActionInfo> actions, Dictionary<string, List<string>> realised)
    {
        if (v["Actions"] is not JsonArray list) return;
        var facts = (v["Facts"] as JsonArray ?? []).OfType<JsonObject>().ToDictionary(f => (string)f["Id"]!, f => (string)f["Said"]!);
        string Fact(JsonArray f)
        {
            var not = f.Count == 2 && f[0] is JsonValue && (string?)f[0] == "not" && f[1] is JsonArray;
            var body = not ? (JsonArray)f[1]! : f;
            var id = (string)body[0]!; var args = body.Skip(1).Select(a => ((string?)a ?? "").TrimStart('?')).ToArray<object>();
            string said;
            try { said = facts.TryGetValue(id, out var t) ? string.Format(t, args) : id + " " + string.Join(' ', args); }
            catch (FormatException) { said = id + " " + string.Join(' ', args); }
            return not ? "not so that " + said : said;
        }
        string All(JsonNode? n) => string.Join("; ", (n as JsonArray ?? []).OfType<JsonArray>().Select(Fact));
        foreach (var a in list.OfType<JsonObject>())
        {
            var id = (string)a["Id"]!; var iri = @base + id;
            actions[iri] = new ActionInfo(iri, (string?)a["Words"] ?? id, (string?)a["Performer"] ?? "", All(a["Needs"]), All(a["Adds"]), All(a["Removes"]), (string?)a["Right"] ?? "",
                string.Join("; ", (a["Fails"] as JsonArray ?? []).Select(x => (string?)x ?? "")), (string?)a["Basis"] ?? "", (string?)v["PlanKind"] ?? "",
                (string?)a["Name"] ?? id, (a["Ask"] as JsonObject)?.ToDictionary(x => x.Key, x => (string?)x.Value ?? "", StringComparer.Ordinal), (string?)a["Say"] ?? "");
            if ((string?)a["Realises"] is { } act) { if (!realised.TryGetValue(@base + act, out var l)) realised[@base + act] = l = []; l.Add(iri); }
        }
    }

    // "in the meeting room" is also "the meeting room" and "meeting room": the words of a term in a sentence are found with or without what leads them.
    private static string StripLead(string w) =>
        Regex.Replace(Regex.Replace(w.Trim(), @"^(in|at|to|on|of|by|from)\s+", "", RegexOptions.IgnoreCase), @"^(the|a|an)\s+", "", RegexOptions.IgnoreCase);

    // The words of a text, lower case, separated by single spaces and with a space at each end, so that a phrase is found only as whole words.
    private static string Spaced(string s) => " " + string.Join(' ', Regex.Split(s.ToLowerInvariant(), @"[^\p{L}\p{N}']+").Where(w => w.Length > 0)) + " ";

    // The terms the text names: each with the longest of its names the text contains; the longest names first, and a name inside a longer one that was found is not a term of its own.
    public IReadOnlyList<Hit> Find(string text, int most = 8)
    {
        var said = Spaced(text);
        var found = new List<Hit>();
        foreach (var t in Terms)
        {
            var named = t.Names.OrderByDescending(n => n.Length).FirstOrDefault(n => said.Contains(Spaced(n)));
            if (named is not null) found.Add(new Hit(t, named));
        }
        var ordered = found.OrderByDescending(h => h.Named.Length).ToList();
        var kept = new List<Hit>();
        foreach (var h in ordered)
            if (!kept.Any(k => Spaced(k.Named).Contains(Spaced(h.Named)) && k.Named.Length > h.Named.Length)) kept.Add(h);
        return kept.Take(most).ToList();
    }

    // What an ontology says of a term, for the one who asked: what it is, and what is known of it.
    public string Meaning(Term t)
    {
        var what = $"{Regex.Replace(t.Words.Trim(), @"^(in|at|to|on|of|by|from)\s+", "", RegexOptions.IgnoreCase)}: {("AEIOU".Contains(t.Kind[0]) ? "an" : "a")} {t.Kind} of the {t.Ontology} ontology";
        var text = statements.TryGetValue(t.Iri, out var known) ? what + ". " + string.Join(". ", known.Take(4)) : what;
        if (actions.TryGetValue(t.Iri, out var self))
            return text + ". " + DoSentence(self) + (self.Say.Length > 0 ? ". " + ReadBackAs + self.Say : "") + (self.Ask is { } ask ? (self.Say.Length > 0 && ".?!".Contains(self.Say[^1]) ? " " : ". ") + AskedForBy + string.Join(" | ", ask.Select(x => $"{x.Key} ({x.Value})")) : "");
        if (realisedBy.TryGetValue(t.Iri, out var by))
            text += ". It is carried out by " + string.Join(" or ", by.Take(2).Select(i => actions[i]).Select(a => $"the Action \"{a.Words}\" ({DoSentence(a)})"));
        return text;
    }

    // What an Action needs, adds, removes and which Right it takes, in one sentence.
    public static string DoSentence(ActionInfo a)
    {
        var parts = new List<string>();
        if (a.Needs.Length > 0) parts.Add("it needs that " + a.Needs);
        if (a.Adds.Length > 0) parts.Add("it brings about that " + a.Adds);
        if (a.Removes.Length > 0) parts.Add("it ends that " + a.Removes);
        if (a.Right.Length > 0) parts.Add("it takes the Right " + a.Right);
        if (a.Fails.Length > 0) parts.Add("it fails when " + a.Fails);
        return string.Join(", ", parts);
    }
}
