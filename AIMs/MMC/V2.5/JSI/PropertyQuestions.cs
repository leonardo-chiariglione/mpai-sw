using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Mpai.Mmc.Jsi;

// A QUESTION ABOUT A PROPERTY OF A THING THE APPLICATION HOLDS ("what is the duration of clip777?", "where is the guitar?"): the application is asked for the listing of its scene, as it is for
// "what is in the scene", and what is said is the one fact asked for, not the whole listing. Which words ask for which fact is the application's: the entries of Context.Describe of its
// Application Context carry them (Words), with the Label the fact is told by and the Unit it is told in. A request is such a question when it starts as a question, names a member of the scene
// and has a word of a fact.
public static class PropertyQuestions
{
    public sealed record Asked(string Member, IReadOnlyList<string> Labels)
    {
        // Every property together (MatchAll): Member is the name as said, which may name no member of the scene.
        public bool Everything { get; init; }
    }

    // ALL THE PROPERTIES OF A SOUND TOGETHER (N-67, 2026-12-03): "give the properties of music1", "describe the sound music1". The words are the application's: Context.PropertiesOf of
    // its Application Context - Phrases (what comes before the name), Before ("the sound", "the speech"), NotSounds (what follows a phrase and is not a sound: "the room", "the acoustic
    // profile" - those sentences keep their own meaning), Extra (the facts told after those of Context.Describe), NotASound (what is said of a name that is not in the scene). Null where the
    // application has none of these, or the sentence is not one of them.
    public static Asked? MatchAll(string text, ApplicationContext guide, ApplicationState state)
    {
        if (guide.Context?["PropertiesOf"] is not JsonObject spec) return null;
        var lower = Regex.Replace(text.ToLowerInvariant().Replace("’", "'").Trim().TrimEnd('?', '.', '!').Trim(), @"\s+", " ");
        lower = Regex.Replace(lower, @"^(?:please |can you |could you )", "");
        lower = Regex.Replace(lower, @",? please$", "");
        string? rest = null;
        foreach (var phrase in Strings(spec["Phrases"]).OrderByDescending(p => p.Length))
            if (lower.StartsWith(phrase + " ", StringComparison.Ordinal)) { rest = lower[(phrase.Length + 1)..].Trim(); break; }
        if (rest is null) return null;
        foreach (var before in Strings(spec["Before"]).OrderByDescending(b => b.Length))
            if (rest.StartsWith(before + " ", StringComparison.Ordinal)) { rest = rest[(before.Length + 1)..].Trim(); break; }
        if (rest.Length == 0 || Strings(spec["NotSounds"]).Contains(rest)) return null;
        var member = state.Scenes.SelectMany(s => s.Members).Select(m => m.Name).FirstOrDefault(n => string.Equals(n, rest, StringComparison.OrdinalIgnoreCase));
        return new Asked(member ?? rest, []) { Everything = true };
    }

    private static List<string> Strings(JsonNode? node) => (node as JsonArray)?.Select(x => ((string?)x ?? "").ToLowerInvariant()).Where(x => x.Length > 0).ToList() ?? [];

    // Every property of the member, one line each: the facts of Context.Describe in their order (with their unit, or "not set"), then the Extra ones - the name, and what the listing of
    // the scene does not give ("not set").
    private static string AnswerAll(Asked asked, ApplicationState state, ApplicationContext guide)
    {
        var spec = guide.Context?["PropertiesOf"] as JsonObject;
        var members = state.Scenes.SelectMany(s => s.Members).ToList();
        var member = members.LastOrDefault(m => string.Equals(m.Name, asked.Member, StringComparison.OrdinalIgnoreCase));
        if (member is null)
        {
            var names = members.Select(m => m.Name).Distinct(StringComparer.Ordinal).ToList();
            return ((string?)spec?["NotASound"] ?? "There is no sound called {name}. The sounds in the scene are: {names}.")
                .Replace("{name}", asked.Member).Replace("{names}", names.Count > 0 ? string.Join(", ", names) : "none");
        }
        var lines = new List<string>();
        foreach (var d in (guide.Context?["Describe"] as JsonArray)?.OfType<JsonObject>() ?? [])
        {
            var label = (string?)d["Label"] ?? "";
            if (label.Length == 0 || lines.Any(l => l.StartsWith(label + ":", StringComparison.Ordinal))) continue;
            var value = member.Facts.FirstOrDefault(f => f.Label == label).Value;
            var unit = (string?)d["Unit"] ?? "";
            lines.Add(value is { Length: > 0 } ? $"{label}: {value}{(unit.Length > 0 ? " " + unit : "")}" : $"{label}: not set");
        }
        foreach (var e in (spec?["Extra"] as JsonArray)?.OfType<JsonObject>() ?? [])
        {
            var label = (string?)e["Label"] ?? "";
            if (label.Length == 0) continue;
            lines.Add((string?)e["Is"] == "name" ? $"{label}: {member.Name}" : $"{label}: not set");
        }
        return $"{member.Name}:\n" + string.Join("\n", lines);
    }

    private static readonly Regex Starts = new(@"^\s*(?:please\s+|can you\s+|could you\s+)?(?:what|what's|whats|how|where|when|which|tell me|show me|give me|say|display)\b", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private sealed record Fact(string Label, string Unit, IReadOnlyList<string> Words);

    private static List<Fact> Facts(ApplicationContext guide) =>
        (guide.Context?["Describe"] as JsonArray)?.OfType<JsonObject>()
            .Where(d => d["Words"] is JsonArray { Count: > 0 })
            .Select(d => new Fact((string?)d["Label"] ?? "", (string?)d["Unit"] ?? "", ((JsonArray)d["Words"]!).Select(w => ((string?)w ?? "").ToLowerInvariant()).Where(w => w.Length > 0).ToList()))
            .ToList() ?? [];

    // The question the request is, or null: the member of a scene it is about and the Labels of the facts it asks for.
    public static Asked? Match(string text, ApplicationContext guide, ApplicationState state)
    {
        var facts = Facts(guide);
        if (facts.Count == 0 || !Starts.IsMatch(text)) return null;
        var lower = text.ToLowerInvariant().Replace("’", "'").Replace("?", " ");
        string? member = null;
        foreach (var name in state.Scenes.SelectMany(s => s.Members).Select(m => m.Name).Distinct(StringComparer.Ordinal).OrderByDescending(n => n.Length))
            if (Regex.IsMatch(lower, @"(?<![\p{L}\p{N}-])" + Regex.Escape(name.ToLowerInvariant()) + @"(?![\p{L}\p{N}-])")) { member = name; break; }
        if (member is null) return null;
        var rest = lower.Replace(member.ToLowerInvariant(), " ");
        var labels = new List<string>();
        foreach (var fact in facts)
            if (fact.Words.Any(w => Regex.IsMatch(rest, @"(?<![\p{L}\p{N}])" + Regex.Escape(w) + @"(?![\p{L}\p{N}])")) && !labels.Contains(fact.Label)) labels.Add(fact.Label);
        return labels.Count == 0 ? null : new Asked(member, labels);
    }

    // What is said of it, from the listing the application has just sent: the member, and each fact asked for with its value and unit.
    public static string Answer(Asked asked, ApplicationState state, ApplicationContext guide)
    {
        if (asked.Everything) return AnswerAll(asked, state, guide);
        var units = Facts(guide).ToDictionary(f => f.Label, f => f.Unit);
        var member = state.Scenes.SelectMany(s => s.Members).LastOrDefault(m => m.Name == asked.Member);
        if (member is null) return $"{asked.Member} is not in the scene.";
        var said = new List<string>();
        foreach (var label in asked.Labels)
        {
            var value = member.Facts.FirstOrDefault(f => f.Label == label).Value;
            var unit = units.GetValueOrDefault(label, "");
            said.Add(value is { Length: > 0 } ? $"{label} {value}{(unit.Length > 0 ? " " + unit : "")}" : $"{label} not set");
        }
        return $"{member.Name}: {string.Join("; ", said)}.";
    }
}
