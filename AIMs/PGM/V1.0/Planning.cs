using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Mpai.Pgm;

// PLANNING (M3360, 4.8): from a Goal, the knowledge and the State, the Workflow that reaches the Goal, with its waits and the Rights it needs; or why there is none.
// No model takes part, and nothing here is about a door or a bell: that is in the knowledge files (the data of the Planning AIM, AIMs/PGM/V1.0/Planning). A fact is a list of words,
// ["at", "Leo", "Apt-Hall"]; a word that starts with ? is a variable. The search is forward, shortest first, over the Actions of the one who is to reach the Goal;
// an expectation about others is a step that only waits.
public sealed class Planning
{
    public sealed record Result(string? Workflow, string? Reason, bool Waits, IReadOnlyList<string> Lines, IReadOnlyList<string> Rights);

    private const string Header = "workflow Order over 1PGM-ATU-V1.0-I01";

    private const int Longest = 10;     // actions and waits for one Objective

    private sealed record Step(string Name, IReadOnlyList<string> Lines, string? Right, IReadOnlyDictionary<string, string> Binding);

    private readonly JsonArray actions, expectations, events, rules, derived;
    private readonly JsonObject relations;
    private readonly List<string[]> space;

    public Planning(string knowledge)
    {
        JsonObject Read(string name) => (JsonObject)JsonNode.Parse(File.ReadAllText(Path.Combine(knowledge, name)))!;
        var where = Read("space.json");
        actions = Read("actions.json")["Actions"]!.AsArray();
        expectations = Read("others.json")["Expectations"]!.AsArray();
        events = Read("events.json")["Events"]!.AsArray();
        rules = Read("rules.json")["Rules"]!.AsArray();
        derived = where["Derived"]!.AsArray();
        relations = (JsonObject)where["Relations"]!;
        space = where["Facts"]!.AsArray().Select(Words).ToList();
    }

    // goal: the draft Goal. state: what is the case now, e.g. at|Leo|Apt-Hall and open|Apt-FrontDoor. me: who is to act, as it is called. human: its H-User.
    public Result Plan(JsonObject goal, IEnumerable<string[]> state, string me, string human)
    {
        // WHAT THE ORDER TOLD OF AN ACTION is what the Action is planned with: its Needs are met by the thing asked for ("seat"), not by any one (2026-12-18, "go to the seat")
        var asking = (goal["Objectives"] as JsonArray ?? []).OfType<JsonObject>().Select(Asked).Where(a => a is not null).Select(a => a!.Value).ToList();
        if (asking.Count > 0)
        {
            state = state as IReadOnlyList<string[]> ?? state.ToList();
            var named = state.Where(f => f.Length == 3 && f[0] == "placeOf").Select(f => f[1]).ToList();
            for (var i = 0; i < asking.Count; i++)
                if (asking[i] is { Action: "GoToAThing" } go && go.Parameters.TryGetValue("to", out var to))
                    asking[i] = (go.Action, new Dictionary<string, string>(go.Parameters) { ["to"] = Named(to, named) });
            // A PLACE NOT KNOWN IS SAID BY ITS NAME (2026-12-29: "entrance halll" was answered "I do not know how to: go to a place or to a thing")
            if (asking.FirstOrDefault(x => x.Action == "GoToAThing" && x.Parameters.TryGetValue("to", out var t) && t.Length > 0 && !named.Contains(t)) is { Action: not null } lost)
                return new Result(null, Several(lost.Parameters["to"], named) is { Count: > 1 } several
                    ? $"I know {several.Count} places of that name: {string.Join(", ", several.Take(6))}{(several.Count > 6 ? "..." : "")}. Which one do you mean?"
                    : $"I do not know a place called \"{lost.Parameters["to"]}\"", false, [], []);
            var made = new JsonArray();
            foreach (var a in actions.OfType<JsonObject>())
            {
                var text = a.ToJsonString();
                if (asking.FirstOrDefault(x => x.Action == (string?)a["Name"]) is { Action: not null } given)
                    foreach (var (n, v) in given.Parameters) if (v.Length > 0 && n != "secretary") text = text.Replace("\"?" + n + "\"", "\"" + v.Replace("\\", "").Replace("\"", "") + "\"");
                made.Add(JsonNode.Parse(text));
            }
            return new Planning(this, made).Plan(goal, state, me, human, true);
        }
        return Plan(goal, state, me, human, true);
    }
    private Planning(Planning from, JsonArray actionsGiven) { actions = actionsGiven; expectations = from.expectations; events = from.events; rules = from.rules; derived = from.derived; relations = from.relations; space = from.space; }
    private Result Plan(JsonObject goal, IEnumerable<string[]> state, string me, string human, bool _)
    {
        var objectives = Ordered(goal["Objectives"]!.AsArray().OfType<JsonObject>().ToList());
        if (objectives.Count == 0) return No("the Goal has no objective");
        var facts = new HashSet<string>(state.Select(Key), StringComparer.Ordinal) { Key(["serves", me, human]) };
        // THE SPACE IS THE DOMAIN'S: the front door, the place in front of it and the place behind it are among the facts of the State, and what the knowledge says of them
        // (?frontDoor, ?doorstep, ?hall) is filled with them.
        var here = new Dictionary<string, string>(StringComparer.Ordinal) { ["H-User"] = human, ["?me"] = me };
        foreach (var f in state.Concat(space))
            if (f.Length == 2 && f[0] is "frontDoor" or "doorstep" or "hall") here["?" + f[0]] = f[1];
        // THE RIGHTS THE ORDER BRINGS (M3357): to be at, add at and change the places and doors it may concern.
        foreach (var f in facts.Select(f => f.Split('|')).Concat(space).Where(f => f[0] == "connects").ToList())
        {
            facts.Add(Key(["mayChange", me, f[1]]));
            foreach (var place in new[] { f[2], f[3] }) { facts.Add(Key(["mayBeAt", me, place])); facts.Add(Key(["mayAdd", me, place])); }
        }

        var lines = new List<string>();
        var needs = new SortedSet<string>(StringComparer.Ordinal);
        var opened = new HashSet<string>(StringComparer.Ordinal);    // doors this plan has opened
        var waits = false;

        // AN ORDER FOR LATER: what may change before the Event (an open door) is not counted on; what the Event implies is.
        if (objectives.Select(o => o["When"] as JsonObject).FirstOrDefault(w => w is not null) is { } when)
        {
            if (EventOf(when) is not { } later) return No("I do not know the event to wait for");
            facts.RemoveWhere(f => f.StartsWith("open|", StringComparison.Ordinal));
            foreach (var a in later["Assume"]!.AsArray()) facts.Add(Key(Filled(Words(a), here)));
            // WHAT IS WAITED FOR MUST BE HEARD (2026-12-29: Anna waited on the Square for a bell she could not hear): away from the home, the plan goes in first
            if (later["Reach"] is not null && facts.Any(f => f.StartsWith("away|" + me + "|", StringComparison.Ordinal)))
            {
                lines.AddRange(Texts(later["Reach"]).Select(l => l.Replace("?hall", here.GetValueOrDefault("?hall") ?? "?hall")));
                needs.Add($"MM-Animate \"{here.GetValueOrDefault("?hall")}\"");
            }
            lines.AddRange(Texts(later["Wait"]));
            waits = true;
        }

        foreach (var objective in objectives)
        {
            if ((string?)objective["Of"] is { } of && of != me) return No($"an objective is of {of}, not of {me}");
            var what = (string?)objective["Description"] ?? (string?)objective["ObjectiveID"] ?? "an objective";
            var within = (int?)objective["Within"] ?? 90;

            if (objective["If"] is JsonObject condition)
            {
                // A CONDITIONAL DUTY: planned from what the condition implies, and run each time the condition is met within its time.
                if (EventOf(condition) is not { } met || met["Open"] is null) return No($"I do not know the condition of: {what}");
                var asker = (string?)objective["Knows"]?["Who"]?["Label"] ?? "Asker";
                var then = new HashSet<string>(facts, StringComparer.Ordinal);
                foreach (var a in met["Assume"]!.AsArray()) then.Add(Key(Filled(Words(a), here).Select(w => w == "?asker" ? asker : w).ToArray()));
                if (Search(then, me, Wanted(objective, here), expect: false) is not { } body) return No($"I do not know how to: {what}");
                lines.AddRange(Texts(met["Open"]).Select(l => l.Replace("{s}", within.ToString())));
                foreach (var step in body.Steps) { lines.AddRange(step.Lines); if (step.Right is not null) needs.Add(step.Right); }
                lines.AddRange(Texts(met["Close"]));
                waits = true;
                continue;
            }

            // A CONVERSATION UNTIL AN EVENT (MMC-GOA Converses, Until): it is opened, and the Workflow waits for the event; what is heard meanwhile is answered as it comes
            if (objective["Converses"] is not null)
            {
                if (objective["Until"] is not JsonObject end || EventOf(end) is not { } ended) return No($"I do not know until when: {what}");
                lines.AddRange(Texts(ended["Wait"]).Select(l => l.Replace("?hall", here.GetValueOrDefault("?hall") ?? "?hall")));
                waits = true;
                continue;
            }

            if (objective["Await"] is JsonObject awaited)
            {
                if (EventOf(awaited) is not { } expected) return No($"I do not know what to wait for: {what}");
                lines.AddRange(Texts(expected["Wait"]).Select(l => l.Replace("{s}", within.ToString())));
                facts.Add(Key(Filled(Words(expected["Fact"]), here)));
                waits = true;
                continue;
            }

            if (Wanted(objective, here) is not { } wanted) return No($"I cannot express as facts: {what}");
            if ((Search(facts, me, wanted, expect: true) ?? Direct(facts, me, wanted)) is not { } found) return No($"I do not know how to: {what}");
            facts = found.State;
            var spoken = (string?)objective["Says"]?["Words"] ?? "Hello.";
            foreach (var step in found.Steps)
            {
                lines.AddRange(step.Lines.Select(l => l.Replace("?words", spoken)));
                if (step.Right is not null) needs.Add(step.Right);
                waits |= step.Name == "wait";
                if (step.Name == "open") opened.Add(step.Binding["?d"]);
                if (step.Name != "walk") continue;
                // THE RULE: a door opened to pass is closed after passing.
                var door = step.Binding["?d"];
                if (!opened.Contains(door) || !rules.OfType<JsonObject>().Any(r => (string?)r["Do"]?["Then"] == "close")) continue;
                var close = Apply(facts, me, "close", new Dictionary<string, string> { ["?d"] = door });
                if (close is null) continue;
                (var closing, facts) = close.Value;
                lines.AddRange(closing.Lines);
                if (closing.Right is not null) needs.Add(closing.Right);
                opened.Remove(door);
            }
        }

        // WHAT THE ORDER TOLD OF AN ACTION goes into the lines of its steps (?guests, ?start, ...): no quote nor semicolon, which would end the words of a step
        foreach (var asked in objectives.Select(Asked).Where(a => a is not null))
            foreach (var (name, value) in asked!.Value.Parameters)
            {
                var clean = value.Replace("\"", "").Replace(";", ",").Trim();
                if (name == "secretary" && clean.ToLowerInvariant() is "me" or "myself" or "i") clean = "me";
                lines = lines.Select(l => l.Replace("?" + name, clean)).ToList();
            }
        lines = lines.Select(l => System.Text.RegularExpressions.Regex.Replace(l, @";\w+=\?\w+", "")).ToList();      // what the order did not tell is not said
        // an A-User gives its name, not its identifier ("Leo" of "Leo-Pete")
        lines = lines.Select(l => l.Replace("?name", me.Split('-')[0])).ToList();
        if (lines.Count == 0) lines.Add("prompt \"It is already so.\"");
        // AN ORDER FOR EVERY TIME (When with Persistence Always) goes round again.
        else if (waits && objectives.Any(o => (string?)o["Persistence"] == "Every time" && o["When"] is not null)) lines = ["loop until Stop:", .. lines, "<"];
        var workflow = Header + "\n" + (needs.Count > 0 ? "needs " + string.Join(", ", needs) + "\n" : "") + "on Start:\n"
            + string.Join("\n", Indented(lines)) + "\n";
        return new Result(workflow, null, waits, lines.Where(l => l != "<").ToList(), needs.ToList());

        static Result No(string why) => new(null, why, false, [], []);
    }

    private static IEnumerable<string> Indented(IEnumerable<string> lines)
    {
        var depth = 1;
        foreach (var l in lines)
        {
            if (l == "<") { depth--; continue; }        // the end of a loop's block, which indentation closes
            if (l == "}") depth--;
            yield return new string(' ', 4 * depth) + l;
            if (l.EndsWith('{') || l == "loop until Stop:") depth++;
        }
    }

    // The objectives each after those it names; the conditional duties last (they are watched for, once the rest is done).
    private static List<JsonObject> Ordered(List<JsonObject> all)
    {
        var done = new List<JsonObject>();
        var left = all.OrderBy(o => o["If"] is null ? 0 : 1).ToList();
        while (left.Count > 0)
        {
            var next = left.FirstOrDefault(o => (o["After"] as JsonArray ?? []).All(a => done.Any(d => (string?)d["ObjectiveID"] == (string?)a)));
            if (next is null) return [];
            done.Add(next); left.Remove(next);
        }
        return done;
    }

    // THE PLACE OR THING MEANT, among those the State names: what was asked may say more than the name ("the studio in the apartment"). The name that comes first in the words,
    // and of those the longest. When they hold none, the one place whose name ends with what was asked ("the foyer" where there is only the theatre foyer, 2026-12-29); else the words as asked.
    // ("The door" is no short name of the entrance door.)
    private static string Named(string asked, IReadOnlyList<string> named)
    {
        var words = " " + Regex.Replace(asked.ToLowerInvariant(), @"[^\p{L}\p{N}]+", " ").Trim() + " ";
        if (named.Select(n => (Name: n, At: words.IndexOf(" " + n.ToLowerInvariant() + " ", StringComparison.Ordinal)))
                 .Where(x => x.At >= 0).OrderBy(x => x.At).ThenByDescending(x => x.Name.Length).Select(x => x.Name).FirstOrDefault() is { } whole) return whole;
        var bare = Regex.Replace(words.Trim(), "^(?:the|a|an) ", "");
        var ends = named.Where(n => n.EndsWith(" " + bare, StringComparison.OrdinalIgnoreCase)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var ending = ends.Where(n => !ends.Any(o => n.EndsWith(" " + o, StringComparison.OrdinalIgnoreCase))).ToList();      // a full name and the short one are one place
        return bare.Length > 0 && bare != "door" && ending.Count == 1 ? ending[0] : asked;
    }

    // The places whose names end with what was asked, when they are more than one (N-108: "the meeting room", where there are eleven, was answered "I do not know a place called ...").
    private static List<string> Several(string asked, IReadOnlyList<string> named)
    {
        var bare = Regex.Replace(Regex.Replace(asked.ToLowerInvariant(), @"[^\p{L}\p{N}]+", " ").Trim(), "^(?:the|a|an) ", "");
        var ends = named.Where(n => bare.Length > 0 && n.EndsWith(" " + bare, StringComparison.OrdinalIgnoreCase)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        return ends.Where(n => !ends.Any(o => n.EndsWith(" " + o, StringComparison.OrdinalIgnoreCase))).ToList();
    }

    // What an objective asks to be true: a test of the facts.
    private Func<HashSet<string>, bool>? Wanted(JsonObject objective, IReadOnlyDictionary<string, string> here)
    {
        static string Local(string iri) => iri[(iri.IndexOf('#') + 1)..];
        string Filled_(string word) => here.GetValueOrDefault(word, word);
        string Named(JsonNode? field) => Filled_((string?)field?["ID"] ?? (string?)field?["Label"] ?? "?");
        if (objective["States"] is JsonArray states)
        {
            var patterns = new List<string[]>();
            var n = 0;
            foreach (var s in states.OfType<JsonObject>())
            {
                if (relations[Local((string)s["Relation"]!)] is not JsonArray how) return null;
                var binding = new Dictionary<string, string> { ["?s"] = Filled_((string)s["Subject"]!), ["?o"] = Filled_((string)s["Object"]!) };
                n++;
                patterns.AddRange(how.Select(p => Words(p).Select(w => binding.GetValueOrDefault(w, w.StartsWith('?') ? w + n : w)).ToArray()));
            }
            return facts => Bindings(patterns, 0, Everything(facts), new()).Any();       // with what the space says
        }
        // AN ACTION OF AN ONTOLOGY, ASKED FOR WITH ITS PARAMETERS (2026-12-17, "send an MMM meeting notice to ..."): the Objective is an act whose IntentPayload names the Action; it is done when the Action's
        // Adds hold.
        if ((string?)objective["ActionType"] == "act" && Asked(objective) is { } asked && actions.OfType<JsonObject>().FirstOrDefault(a => (string?)a["Name"] == asked.Action) is { } named)
        {
            // (what the Action adds may name a thing the order did not give - the CAV, in doorOpen ?cav: it is done when the Adds hold for some thing the State has)
            var done = named["Adds"]!.AsArray().Select(a => Filled(Words(a), new Dictionary<string, string> { ["?a"] = here["?me"] })).ToList();
            return facts => Bindings(done, 0, Everything(facts), new()).Any();
        }
        if (objective["Happens"] is JsonObject happens)
        {
            var type = Local((string?)happens["Item"]?["Type"] ?? "");
            if (events.OfType<JsonObject>().FirstOrDefault(e => (string?)e["ItemType"] == type)?["Fact"] is not { } fact) return null;
            var goal = new List<string[]> { Words(fact).Select(w => w == "?a" ? happens["Actor"] is { } actor ? Named(actor) : here["?me"] : w).ToArray() };
            return facts => Bindings(goal, 0, Parse(facts), new()).Any();
        }
        // A GREETING: said to somebody (the Visitor) who hears it; the words are the order's own.
        if (objective["Says"] is JsonObject says)
        {
            var key = Key(["greeted", here["?me"], Named(says["To"])]);
            return facts => facts.Contains(key);
        }
        if (objective["Knows"] is JsonObject knows)
        {
            var key = Key(["knows", Named(knows["Who"]), Local((string)knows["What"]!), Named(knows["About"])]);
            return facts => facts.Contains(key);
        }
        return null;
    }

    // The Action an Objective asks for, and what it was told of it (the IntentPayload: {"Action": the name, "Parameters": {name: value}}).
    private static (string Action, Dictionary<string, string> Parameters)? Asked(JsonObject objective)
    {
        try
        {
            if (JsonNode.Parse((string?)objective["IntentPayload"] ?? "") is not JsonObject p || (string?)p["Action"] is not { } action) return null;
            return (action, (p["Parameters"] as JsonObject ?? []).ToDictionary(x => x.Key, x => (string?)x.Value ?? "", StringComparer.Ordinal));
        }
        catch (System.Text.Json.JsonException) { return null; }
    }

    private JsonObject? EventOf(JsonObject basicEvent)
    {
        var apa = basicEvent["APA1"];
        var type = (string?)apa?["Item"]?["Type"] is { } iri ? iri[(iri.IndexOf('#') + 1)..] : null;
        var id = (string?)apa?["Item"]?["ID"];
        return events.OfType<JsonObject>().FirstOrDefault(e => type is not null ? (string?)e["ItemType"] == type : id is not null && (string?)e["ItemID"] == id);
    }

    private (List<Step> Steps, HashSet<string> State)? Search(HashSet<string> from, string me, Func<HashSet<string>, bool>? wanted, bool expect)
    {
        if (wanted is null) return null;
        var queue = new Queue<(HashSet<string> State, List<Step> Steps)>();
        var seen = new HashSet<string>(StringComparer.Ordinal) { Fingerprint(from) };
        queue.Enqueue((from, []));
        while (queue.Count > 0)
        {
            var (state, steps) = queue.Dequeue();
            if (wanted(state)) return (steps, state);
            if (steps.Count >= Longest) continue;
            foreach (var (step, next) in Successors(state, me, expect))
                if (seen.Add(Fingerprint(next))) queue.Enqueue((next, [.. steps, step]));
        }
        return null;
    }

    // FROM THE ORDERED STATE TO A PLACE (2026-12-29, W43 and W44: "when a final state is in an order the A-User shall engineer a workflow to reach the ordered state"). Where no way door
    // by door is found: the place in which the ordered state holds is looked for among those known, and the Workflow sends the A-User there. The M-Instance computes the way round
    // what stands on it, checks the doors and the Rights, and refuses what may not be done.
    private (List<Step> Steps, HashSet<string> State)? Direct(HashSet<string> from, string me, Func<HashSet<string>, bool> wanted)
    {
        var there = from.Where(f => f.StartsWith($"at|{me}|", StringComparison.Ordinal)).ToList();
        foreach (var place in from.Concat(space.Select(Key)).SelectMany(f => f.Split('|').Skip(1)).Distinct().Order(StringComparer.Ordinal).ToList())
        {
            if (place == me) continue;
            var next = new HashSet<string>(from, StringComparer.Ordinal);
            next.ExceptWith(there);
            next.Add(Key(["at", me, place]));
            if (!wanted(next)) continue;
            return ([new Step("go", [$"perform (MMM-PAT-V3.0) MM-Animate At \"{place}\""], $"MM-Animate \"{place}\"", new Dictionary<string, string> { ["?a"] = me, ["?to"] = place })], next);
        }
        return null;
    }

    private static string Fingerprint(HashSet<string> state) => string.Join(";", state.Order(StringComparer.Ordinal));

    private (Step, HashSet<string>)? Apply(HashSet<string> state, string me, string name, Dictionary<string, string> given) =>
        Successors(state, me, false).Where(s => s.Step.Name == name && given.All(g => s.Step.Binding.GetValueOrDefault(g.Key) == g.Value))
            .Select(s => ((Step, HashSet<string>)?)(s.Step, s.Next)).FirstOrDefault();

    private IEnumerable<(Step Step, HashSet<string> Next)> Successors(HashSet<string> state, string me, bool expect)
    {
        var facts = Everything(state);
        foreach (var action in actions.OfType<JsonObject>())
        {
            var needs = action["Needs"]!.AsArray().Select(n => n!.AsArray()).ToList();
            var positive = needs.Where(n => (string?)n[0] != "not").Select(Words).ToList();
            var negative = needs.Where(n => (string?)n[0] == "not").Select(n => Words(n[1])).ToList();
            foreach (var binding in Bindings(positive, 0, facts, new() { ["?a"] = me }).ToList())
            {
                if (negative.Any(n => facts.Any(f => Match(n, f, binding) is not null))) continue;
                var next = new HashSet<string>(state, StringComparer.Ordinal);
                foreach (var r in action["Removes"]!.AsArray()) next.Remove(Key(Filled(Words(r), binding)));
                var changed = next.Count != state.Count;
                foreach (var a in action["Adds"]!.AsArray()) changed |= next.Add(Key(Filled(Words(a), binding)));
                if (!changed) continue;
                yield return (new Step((string)action["Name"]!, Texts(action["WDL"]).Select(l => Filled(l, binding)).ToList(),
                    action["Right"] is { } right ? Filled((string)right!, binding) : null, binding), next);
            }
        }
        if (!expect) yield break;
        foreach (var expectation in expectations.OfType<JsonObject>())
        {
            var after = expectation["After"]!.AsArray().Select(Words).ToList();
            foreach (var binding in Bindings(after, 0, facts, new()).ToList())
            {
                // who may be the other: those whose whereabouts are known
                var others = expectation["May"]!.AsArray().Any(m => Words(m).Contains("?o") && !binding.ContainsKey("?o"))
                    ? facts.Where(f => f[0] == "at" && f[1] != me).Select(f => f[1]).Distinct().ToList()
                    : [binding.GetValueOrDefault("?o", "")];
                foreach (var other in others)
                {
                    var b = new Dictionary<string, string>(binding);
                    if (other.Length > 0) b["?o"] = other;
                    var next = new HashSet<string>(state, StringComparer.Ordinal);
                    var changed = false;
                    foreach (var may in expectation["May"]!.AsArray()) changed |= next.Add(Key(Filled(Words(may), b)));
                    if (changed) yield return (new Step("wait", Texts(expectation["WDL"]), null, b), next);
                }
            }
        }
    }

    // The facts of the State, those of the space, and what follows from them.
    private List<string[]> Everything(HashSet<string> state)
    {
        var facts = Parse(state).Concat(space).ToList();
        var more = new List<string[]>();
        foreach (var rule in derived.OfType<JsonObject>())
            foreach (var b in Bindings(rule["From"]!.AsArray().Select(Words).ToList(), 0, facts, new()))
            {
                var fact = Filled(Words(rule["Fact"]), b);
                if (fact[0] != "hears" || fact[1] != fact[2]) more.Add(fact);
            }
        facts.AddRange(more);
        return facts;
    }

    private static IEnumerable<Dictionary<string, string>> Bindings(List<string[]> patterns, int i, List<string[]> facts, Dictionary<string, string> binding)
    {
        if (i == patterns.Count) { yield return binding; yield break; }
        foreach (var fact in facts)
            if (Match(patterns[i], fact, binding) is { } next)
                foreach (var done in Bindings(patterns, i + 1, facts, next)) yield return done;
    }

    private static Dictionary<string, string>? Match(string[] pattern, string[] fact, Dictionary<string, string> binding)
    {
        if (pattern.Length != fact.Length) return null;
        var next = new Dictionary<string, string>(binding);
        for (var i = 0; i < pattern.Length; i++)
            if (!pattern[i].StartsWith('?')) { if (pattern[i] != fact[i]) return null; }
            else if (next.TryGetValue(pattern[i], out var bound)) { if (bound != fact[i]) return null; }
            else next[pattern[i]] = fact[i];
        return next;
    }

    private static string[] Filled(string[] fact, IReadOnlyDictionary<string, string> b) => fact.Select(w => b.GetValueOrDefault(w, w)).ToArray();
    private static string Filled(string text, IReadOnlyDictionary<string, string> b) => Regex.Replace(text, @"\?\w+", x => b.GetValueOrDefault(x.Value, x.Value));
    private static string[] Words(JsonNode? fact) => fact!.AsArray().Select(w => (string)w!).ToArray();
    private static IReadOnlyList<string> Texts(JsonNode? lines) => (lines as JsonArray ?? []).Select(l => (string)l!).ToList();
    private static string Key(string[] fact) => string.Join("|", fact);
    private static List<string[]> Parse(IEnumerable<string> facts) => facts.Select(f => f.Split('|')).ToList();
}
