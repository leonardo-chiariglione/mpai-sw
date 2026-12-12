using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Mpai.Pgm;

// THE WORDS OF THE LANGUAGES (2026-12-12): one file per language in Planning/vocabulary, the same areas in each, English the reference (a test fails when a language lacks an area).
// Areas: Joiners (what joins the parts of an order), GoingOut (what says out, or the door), Yes, No, Greetings, GreetVerbs (what asks for a greeting without giving its words), and the
// DefaultGreeting of the language. A person may mix languages, so each area is the union of all of them: a word of any language matches whole, in any case.
public static class OrderVocabulary
{
    public static readonly string[] Areas = ["Joiners", "GoingOut", "Yes", "No", "Greetings", "GreetVerbs"];

    public static string Folder => Path.Combine(Mpai.Core.MpaiPaths.Root, "AIMs", "PGM", "V1.0", "Planning", "vocabulary");

    // English first (the reference), then the others by name.
    public static IReadOnlyList<(string Language, JsonObject File)> Languages => languages.Value;
    private static readonly Lazy<IReadOnlyList<(string, JsonObject)>> languages = new(() =>
    {
        if (!Directory.Exists(Folder)) throw new InvalidOperationException("The vocabulary of the languages is missing: " + Folder);
        return Directory.GetFiles(Folder, "*.json").OrderBy(f => Path.GetFileNameWithoutExtension(f) == "en" ? "" : Path.GetFileNameWithoutExtension(f), StringComparer.Ordinal)
            .Select(f => (Path.GetFileNameWithoutExtension(f), (JsonObject)JsonNode.Parse(File.ReadAllText(f))!)).ToList();
    });

    public static IReadOnlyList<string> Words(string area, string? language = null) =>
        Languages.Where(l => language is null || l.Language == language).SelectMany(l => (l.File[area] as JsonArray)?.Select(n => (string?)n ?? "") ?? []).Where(w => w.Length > 0).Distinct().ToList();

    private static readonly Dictionary<string, Regex> cache = new();
    private static readonly Dictionary<string, string> patterns = new();

    // The words of an area as one pattern (whole words, the longest first): for splitting an order or looking in a part of it.
    public static string Pattern(string area)
    {
        lock (patterns)
        {
            if (!patterns.TryGetValue(area, out var p))
                patterns[area] = p = @"(?<![\p{L}\p{N}])(?:" + string.Join("|", Words(area).OrderByDescending(w => w.Length).Select(Regex.Escape)) + @")(?![\p{L}\p{N}])";
            return p;
        }
    }

    public static Regex Of(string area)
    {
        lock (cache) { if (!cache.TryGetValue(area, out var r)) cache[area] = r = new Regex(Pattern(area), RegexOptions.IgnoreCase | RegexOptions.CultureInvariant); return r; }
    }

    // Whether what was said is, whole, one of the words of the area ("oui", "d'accord").
    public static bool Is(string area, string said) => Words(area).Any(w => string.Equals(w, said, StringComparison.OrdinalIgnoreCase));

    // The greeting a part asks for without giving its words ("greet him", "salue-le"): that of the language of the verb; null when the part does not ask for one.
    public static string? DefaultGreetingFor(string part)
    {
        foreach (var (_, file) in Languages)
        {
            var verbs = (file["GreetVerbs"] as JsonArray)?.Select(n => (string?)n ?? "").Where(v => v.Length > 0).ToList() ?? [];
            if (verbs.Count > 0 && Regex.IsMatch(part, @"(?<![\p{L}\p{N}])(?:" + string.Join("|", verbs.Select(Regex.Escape)) + @")(?![\p{L}\p{N}])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
                return (string?)file["DefaultGreeting"];
        }
        return null;
    }
}
