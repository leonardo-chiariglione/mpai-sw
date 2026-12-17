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
    private readonly Dictionary<string, List<string>> statements;   // term IRI -> what is known of it, each as a sentence

    private OntologyIndex(IReadOnlyList<Term> terms, IReadOnlyList<string> ontologies, Dictionary<string, List<string>> statements, IReadOnlyList<string> unreadable)
        => (Terms, Ontologies, this.statements, Unreadable) = (terms, ontologies, statements, unreadable);

    public static OntologyIndex Load(string folder)
    {
        var terms = new List<Term>(); var names = new List<string>(); var said = new Dictionary<string, List<string>>(); var bad = new List<string>();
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
        return new OntologyIndex(terms, names, said, bad);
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
        return statements.TryGetValue(t.Iri, out var known) ? what + ". " + string.Join(". ", known.Take(4)) : what;
    }
}
