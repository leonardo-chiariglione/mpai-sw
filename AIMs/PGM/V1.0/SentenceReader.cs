using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Mpai.Pgm;

// THE RULES OF M3369, IN ONE PLACE (2026-12-27): how Interpretation in Context reads a sentence, whoever is spoken to. What a sentence is made of - who is told, the propositions, the order in
// time, the means, the place, the words that point - is found by its grammar (coordination and ellipsis, subordination, verbs of motion, reference); nothing here knows a place, a door or a
// person of the world: the names of the Users are given with the sentence. The rules are named by their numbers in M3369. Null when the rules do not read the sentence: the language model is asked.
public sealed class SentenceReader
{
    // Users: the names that can be spoken to. Speaker: who speaks. To: who is spoken to when the sentence names nobody.
    public sealed record Context(IReadOnlyList<string> Users, string Speaker, string To);

    private sealed record Token(string Text, int Mark = 0)      // Mark 1: a comma, a semicolon, a stop
    {
        public string Low { get; } = Text.ToLowerInvariant();
    }
    private sealed class Clause
    {
        public string Join = "";                     // what joins it to what is before: "", and, then, but, without
        public string? When;                         // a subordinate clause: when, if, while, before, after ...
        public List<string> Subjects = [];
        public bool Named;                           // the subject is said here
        public List<Token> Words = [];
    }

    // ---- what is remembered from one sentence to the next (G2, F3)
    private string? _place, _thing, _person, _to;
    private readonly Dictionary<string, Understanding.Said> _last = new(StringComparer.OrdinalIgnoreCase);

    // ---- the words

    private static readonly HashSet<string> Determiners = [.. "the a an my your his her its our their this that these those".Split(' ')];
    private static readonly HashSet<string> Fillers = [.. "please also now just kindly immediately again both".Split(' ')];
    private static readonly HashSet<string> Prepositions = [.. "to in at on from into of by near behind beside inside outside towards toward between with for around".Split(' ')];
    private static readonly HashSet<string> Vehicles = [.. "car cav taxi cab vehicle".Split(' ')];
    // Things, which are not places: "there" is never one of them, "it" may be.
    private static readonly Regex Things = new(@"\b(door|doors|gate|car|cav|taxi|cab|vehicle|table|chair|seat|sofa|desk|bell|doorbell|window|lamp|screen|light|box|microphone|visitor|body)$", RegexOptions.IgnoreCase);
    private static readonly string[] Nouns = "library studio apartment kitchen entrance theatre theater building meeting room door doorbell bell hall cafe atrium table visitor house villa home square seat desk office living bedroom corner stadium auditorium foyer counter car taxi".Split(' ');
    // A NAME ONE LETTER WRONG (W30, 2026-12-28: "close the doord"): the word that stands where a thing is named ("the ...", "front ...") and is one letter from the name of just one
    // thing is that thing; what the User then says names it, so its human knows what was taken. A word two names are as near to is left as it was said.
    private static readonly HashSet<string> ThingNames = [.. Nouns.Concat("gate cab vehicle chair sofa doorbell window lamp screen light box microphone body".Split(' '))];
    private static readonly HashSet<string> RealWords = [.. "cable fable sable horse mouse house choir chain floor flight fight night right sight might tight eight bight".Split(' ')];
    private static readonly HashSet<string> BeforeAName = [.. "the a an my your this that front room".Split(' ')];

    private static List<Token> Spelt(List<Token> t)
    {
        for (var i = 1; i < t.Count; i++)
        {
            var w = t[i].Low;
            if (t[i].Mark != 0 || w.Length < 4 || !BeforeAName.Contains(t[i - 1].Low)) continue;
            if (ThingNames.Contains(w) || RealWords.Contains(w) || EnglishVerbs.Of(w) is not null) continue;
            if (w.EndsWith('s') && (ThingNames.Contains(w[..^1]) || w.EndsWith("es") && ThingNames.Contains(w[..^2]))) continue;      // more than one of them
            var near = ThingNames.Where(n => OneLetterOff(w, n)).Select(British).Distinct().Take(2).ToList();
            if (near.Count == 1) t[i] = new(near[0], 0);
        }
        for (var i = 0; i < t.Count; i++) if (t[i].Mark == 0 && British(t[i].Low) != t[i].Low) t[i] = new(British(t[i].Low), 0);
        return t;
    }

    // ONE WORD, TWO SPELLINGS (N-108, 2026-12-31: "go to the theater" was answered "I do not know a place called theater"): the American one is read as the British one, which the world uses
    private static string British(string word) => word == "theater" ? "theatre" : word;

    // one letter more, one less or one other, in a word of five or more; two letters next to each other swapped, in any word of four or more
    private static bool OneLetterOff(string said, string name)
    {
        var i = 0;
        while (i < said.Length && i < name.Length && said[i] == name[i]) i++;
        if (said.Length == name.Length && i + 1 < said.Length && said[i] == name[i + 1] && said[i + 1] == name[i] && said[(i + 2)..] == name[(i + 2)..]) return true;
        if (said.Length < 5 || Math.Abs(said.Length - name.Length) > 1) return false;
        return said.Length == name.Length ? i < said.Length && said[(i + 1)..] == name[(i + 1)..]
             : said.Length > name.Length ? said[(i + 1)..] == name[i..] : said[i..] == name[(i + 1)..];
    }

    private static readonly HashSet<string> Subordinators = [.. "when whenever if once unless while before after until till".Split(' ')];
    private static readonly HashSet<string> Conditions = [.. "when whenever if once unless".Split(' ')];
    private static readonly HashSet<string> Auxiliaries = [.. "is are am was were do does did have has had will shall should may might must can could would".Split(' ')];
    private static readonly HashSet<string> Asking = [.. "where who whom whose what which why how".Split(' ')];
    private static readonly HashSet<string> Pronouns = [.. "i you he she it we they there this that".Split(' ')];

    private static List<Token> Split(string sentence)
    {
        var s = sentence.Replace('\u2019', '\'').Replace('\u2018', '\'').Replace('\u201c', ' ').Replace('\u201d', ' ').Replace('"', ' ');
        s = Regex.Replace(s, @"\b(ca)n't\b|\bcannot\b", "can not", RegexOptions.IgnoreCase);
        s = Regex.Replace(s, @"\bwon't\b", "will not", RegexOptions.IgnoreCase);
        s = Regex.Replace(s, @"n't\b", " not", RegexOptions.IgnoreCase);
        s = Regex.Replace(s, @"\bI'm\b", "I am", RegexOptions.IgnoreCase);
        s = Regex.Replace(s, @"\b(you|we|they)'re\b", "$1 are", RegexOptions.IgnoreCase);
        s = Regex.Replace(s, @"\b(he|she|it|who|where|what|there)'s\b", "$1 is", RegexOptions.IgnoreCase);
        s = Regex.Replace(s, @"\b(I|you|we|they|he|she|it)'ll\b", "$1 will", RegexOptions.IgnoreCase);
        return Regex.Matches(s, @"[\p{L}\p{N}]+(?:['.\-][\p{L}\p{N}]+)*|[,;:.!?]").Select(m => m.Value).Select(w => new Token(w, w is "," or ";" or ":" or "." or "!" or "?" ? 1 : 0)).ToList();
    }

    // ---- misheard and mistyped (I2)

    private static int Apart(string x, string y)      // letters added, left out, changed or exchanged with the next
    {
        var d = new int[x.Length + 1, y.Length + 1];
        for (var i = 0; i <= x.Length; i++) d[i, 0] = i;
        for (var j = 0; j <= y.Length; j++) d[0, j] = j;
        for (var i = 1; i <= x.Length; i++)
            for (var j = 1; j <= y.Length; j++)
            {
                d[i, j] = Math.Min(Math.Min(d[i - 1, j], d[i, j - 1]) + 1, d[i - 1, j - 1] + (x[i - 1] == y[j - 1] ? 0 : 1));
                if (i > 1 && j > 1 && x[i - 1] == y[j - 2] && x[i - 2] == y[j - 1]) d[i, j] = Math.Min(d[i, j], d[i - 2, j - 2] + 1);
            }
        return d[x.Length, y.Length];
    }
    private static string? Only(string word, IEnumerable<string> among) => among.Where(w => Apart(word, w) == 1).Distinct().Take(2).ToList() is { Count: 1 } one ? one[0] : null;
    private static string Single(string n) => Regex.Replace(n.ToLowerInvariant(), @"(.)\1+", "$1");      // speech recognition writes Ana for Anna

    private static string? Named(string word, Context c) => c.Users.FirstOrDefault(u => Single(u) == Single(word));
    // At the head of a sentence, a name heard nearly right is that name: the same first letter, at most two letters wrong, and one User only so near.
    private static string? NearlyNamed(string word, Context c) =>
        Named(word, c) ?? (Known(word) ? null : c.Users.Where(u => Single(u)[0] == Single(word)[0] && Apart(Single(u), Single(word)) <= 2).Take(2).ToList() is { Count: 1 } near ? near[0] : null);
    private static bool Known(string word) => word.ToLowerInvariant() is var w && (EnglishVerbs.Of(w) is not null || Determiners.Contains(w) || Fillers.Contains(w) || Prepositions.Contains(w) || Subordinators.Contains(w) || Auxiliaries.Contains(w)
        || Asking.Contains(w) || Pronouns.Contains(w) || Nouns.Contains(w) || w is "and" or "then" or "but" or "not" or "never" or "without" or "no" or "yes" or "ok" or "okay" or "me" or "him" or "them" or "us" or "here" or "hello" or "hi" or "good" or "thanks" or "thank" or "all" or "let" or "as");

    private static void Mend(List<Token> t, Context c)
    {
        for (var i = 1; i < t.Count; i++)
        {
            if (t[i].Mark == 1 || Known(t[i].Text) || Named(t[i].Text, c) is not null) continue;
            var (w, before, after) = (t[i].Low, t[i - 1].Low, i + 1 < t.Count ? t[i + 1].Low : "");
            // between a preposition and a noun: the, my, your ... ("mu studio")
            if (Prepositions.Contains(before) && Nouns.Contains(after) && Only(w, Determiners) is { } det) t[i] = new(det);
            // between a verb and a determiner: to, in, at ... ("tom your seat")
            else if (EnglishVerbs.Of(before) is not null && Determiners.Contains(after) && Only(w, ["to", "in", "at", "on", "from", "into"]) is { } prep) t[i] = new(prep);
            // after a determiner, a longer noun ("the libary")
            else if (w.Length >= 5 && Determiners.Contains(before) && Only(w, Nouns.Where(n => n.Length >= 6)) is { } noun) t[i] = new(noun);
            // where a verb is due, letters exchanged, added or left out ("wlak") - not changed: "hide" is not "ride"
            else if (w.Length >= 4 && (t[i - 1].Mark == 1 || Named(before, c) is not null || before is "and" or "then" or "please")
                     && EnglishVerbs.Orders.Where(v => Apart(w, v) == 1 && (v.Length != w.Length || v.Order().SequenceEqual(w.Order()))).Take(2).ToList() is { Count: 1 } verb) t[i] = new(verb[0]);
        }
    }

    // ---- the sentence

    private static bool IsVerb(Token t, bool any = false) => t.Mark == 0 && EnglishVerbs.Of(t.Low) is { } v && v.Verb != "be" && (v.Form is EnglishVerbs.Form.Base or EnglishVerbs.Form.Third || any);
    private static string Text(IEnumerable<Token> t) => string.Join(" ", t.Where(x => x.Mark == 0).Select(x => x.Text));

    public Understanding.Result? Read(string sentence, Context context)
    {
        var t = Spelt(Split(sentence));
        var asks = t.Count > 0 && t[^1].Text == "?";
        while (t.Count > 0 && t[^1].Mark == 1) t.RemoveAt(t.Count - 1);
        while (t.Count > 0 && t[0].Low is "please" or "ok" or "okay" or "and" or "so" && t.Count > 1 && NearlyNamed(t.SkipWhile(x => x.Mark == 1 || x.Low is "please" or "ok" or "okay" or "and" or "so").Select(x => x.Text).FirstOrDefault() ?? "x", context) is not null) t.RemoveAt(0);
        while (t.Count > 0 && t[0].Mark == 1) t.RemoveAt(0);
        if (t.Count == 0) return null;

        // the names said at the end, after a comma ("go to the library, Pete"), are those told, as at the head; without a comma the name is what is acted on ("wait for Pete")
        if (NearlyNamed(t[0].Text, context) is null)
        {
            var end = t.Count;
            while (end > 0 && (Named(t[end - 1].Text, context) is not null || end < t.Count && (t[end - 1].Low == "and" || t[end - 1].Mark == 1))) end--;
            if (end < t.Count && t[end].Mark == 1 && end > 0) t = [.. t.Skip(end + 1), new(",", 1), .. t.Take(end)];
        }

        // WHO IS TOLD (A1, A2): the names at the head, however they are joined
        var to = new List<string>();
        var at = 0;
        var comma = false;
        while (at < t.Count && t[at].Mark == 0 && (at == 0 || to.Count > 0) && NearlyNamed(t[at].Text, context) is { } name)
        {
            var k = at + 1;
            while (k < t.Count && (t[k].Mark == 1 || t[k].Low == "and" && k + 1 < t.Count && NearlyNamed(t[k + 1].Text, context) is not null)) k++;
            comma |= k > at + 1 && t[k - 1].Mark == 1;
            to.Add(name); at = k;
        }
        var named = to.Count > 0;
        t = t[at..];
        if (!named && context.To.Length > 0) to.Add(context.To);
        if (t.Count == 0) return null;
        t.Insert(0, new(",", 1)); Mend(t, context); t.RemoveAt(0);

        // a statement about the one named, not said to it: "Pete is walking to the library"
        if (named && !comma && to.Count == 1 && t[0].Low is "is" or "was" or "has" && !asks)
            return Told("inform", [State(to[0], t.Skip(1), to[0], context)], [], to);

        // A YES OR A NO (F2, F3)
        var plain = Text(t).ToLowerInvariant();
        bool Is(string area, string said) => OrderVocabulary.Is(area, said);
        var parts = string.Join(" ", t.Select(x => x.Mark == 1 ? "|" : x.Low)).Split('|').Select(p => p.Trim()).Where(p => p.Length > 0).ToList();
        if (Is("Yes", plain) || parts.All(p => Is("Yes", p))) return Told("confirm", [], [], to);
        if (Is("No", plain) || parts.All(p => Is("No", p)) || plain is "do not" or "no do not") return Told("disconfirm", [], [], to);
        if (t[0].Low == "no" && t.Count > 1) return Corrected(t.Skip(1).ToList(), to, context);

        // WHAT THE SPEAKER DOES WITH IT (H1, H5)
        var function = "instruct";
        var rest = t.SkipWhile(x => x.Mark == 1 || Fillers.Contains(x.Low)).ToList();
        if (rest.Count == 0) return null;
        if (rest[0].Low is "can" or "could" or "would" or "will" && rest.Count > 2 && rest[1].Low == "you")
        {
            var asked = rest.Skip(2).SkipWhile(x => x.Mark == 1 || Fillers.Contains(x.Low) || x.Low is "mind").ToList();
            // what one can perceive or know is a question about the world, not an action
            if (asked.Count == 0 || !IsVerb(asked[0], any: true) || EnglishVerbs.Of(asked[0].Low)!.Value.Verb is "see" or "have" or "be" or "do" or "learn") return Question("propositionalQuestion", rest, to, context);
            (function, t) = ("request", asked);
        }
        // "YOU CAN ..." GIVES THE PERMISSION, AND IS AN ORDER (2026-12-29: "you can take any seat" was read as a statement, and nothing was answered)
        else if (!asks && rest[0].Low == "you" && rest.Count > 2 && rest[1].Low is "can" or "may"
                 && rest.Skip(2).SkipWhile(x => x.Mark == 1 || Fillers.Contains(x.Low) || x.Low is "now" or "also").ToList() is { Count: > 0 } allowed
                 && IsVerb(allowed[0], any: true) && EnglishVerbs.Of(allowed[0].Low)!.Value.Verb is not ("see" or "be" or "do" or "learn")) (function, t) = ("request", allowed);
        else if (Regex.IsMatch(plain, @"^i(?: would|'d)? (?:want|need|like) you to ") && rest.FindIndex(x => x.Low == "to") is var from and > 0) (function, t) = ("request", rest[(from + 1)..]);
        // "I WANT TO KNOW ..." asks a question (2026-12-27): what follows is the question, or what is asked about
        else if (Regex.IsMatch(plain, @"^i(?: would|'d)? (?:want|need|wish|like) to know\b") && rest.FindIndex(x => x.Low == "know") is var known and >= 0 && known + 1 < rest.Count)
        {
            var what = rest[(known + 1)..];
            // one's position, and "where you are", are the question "where are you"
            if (Regex.IsMatch(string.Join(" ", what.Where(x => x.Mark == 0).Select(x => x.Low)), @"^(your (exact |precise |current )?(position|location)|where you are( exactly| now)?)$"))
                return Question("setQuestion", [new("where"), new("are"), new("you")], to, context);
            if (what[0].Low is "if" or "whether" && what.Count > 1) return Question("propositionalQuestion", what[1..], to, context);
            return Question("setQuestion", Asking.Contains(what[0].Low) ? what : [new("what"), new("is"), .. what], to, context);
        }
        else if (Regex.IsMatch(plain, @"^i (?:want|need|wish|would like)\b")) return null;      // what one wants done is asked for, but of whom and how is not in the grammar
        else if (Asking.Contains(rest[0].Low)) return Question("setQuestion", rest, to, context);
        else if (rest[0].Low == "when" && rest.Count > 1 && Auxiliaries.Contains(rest[1].Low)) return Question("setQuestion", rest, to, context);
        else if (Auxiliaries.Contains(rest[0].Low) && !(rest[0].Low is "do" or "have" && !(rest.Count > 1 && Pronouns.Contains(rest[1].Low) && rest[1].Low is not ("it" or "that" or "this")))) return Question("propositionalQuestion", rest, to, context);
        else t = rest;

        // A LESSON SAYS WHAT WORDS MEAN (H2)
        if (Regex.IsMatch(plain, @"^(?:to )?[\w' ]+ means\b|\bi mean\b|^when i (?:say|tell you)\b|\bis called\b")) return Told("inform", [], [], to);

        var clauses = Clauses(t, to, context);
        if (clauses is null)
        {
            // A STATEMENT (H5), or words that are an order to nobody (H3)
            if (asks) return Question("checkQuestion", t, to, context);
            if (Determiners.Contains(t[0].Low) || Pronouns.Contains(t[0].Low))
            {
                var be = t.FindIndex(x => x.Low is "is" or "are" or "was" or "were" or "am");
                return Told("inform", be is > 0 and <= 5 && t.Take(be).All(x => x.Mark == 0) ? [State(Subject(t.Take(be), to.FirstOrDefault() ?? "", context), t.Skip(be + 1), to.FirstOrDefault() ?? "", context)] : [], [], to);
            }
            return null;
        }
        if (to.Count == 0 && !clauses.Any(k => k.Named)) return clauses.Count > 0 ? Built(function, clauses, [""], context) : null;
        return Built(function, clauses, to, context);
    }

    private Understanding.Result Told(string function, List<Understanding.Said> said, List<Understanding.Link> links, IReadOnlyList<string> to)
    {
        if (to.Count > 0) _to = to[^1];
        return new(function, said, links) { To = to };
    }

    // "NO" WITH MORE WORDS REJECTS AND CORRECTS (F3): the last order to the same User, with what is said now in the place of what was said then
    private Understanding.Result Corrected(List<Token> t, IReadOnlyList<string> to, Context c)
    {
        while (t.Count > 0 && t[0].Mark == 1) t.RemoveAt(0);
        if (t.Count > 1 && t[0].Low == "i" && t[1].Low is "said" or "meant" or "mean" or "asked") t = t[2..];
        while (t.Count > 0 && (t[0].Mark == 1 || t[0].Low is "rather" or "but" or "instead" or "actually" or "please")) t.RemoveAt(0);
        var me = to.Count > 0 ? to[0] : _to ?? "";
        if (t.Count == 0) return Told("disconfirm", [], [], to);
        // what states something ("there are no bells inside", "you should ...") teaches; it is not another order (H2)
        if (t.Any(x => x.Low is "is" or "are" or "was" or "were" or "should" or "must" or "means" or "always")) return Told("disconfirm", [], [], to);
        if (Clauses(t, [me], c) is { } clauses && Built("disconfirm", clauses, [me], c) is { } made) return made;
        if (_last.GetValueOrDefault(me) is not { } last || last.Object.Length == 0 || t.Count > 6) return Told("disconfirm", [], [], to);
        if (Prepositions.Contains(t[0].Low)) t = t[1..];
        var (target, words) = Thing(t, me, c, last.Predicate);
        var again = last with { Object = target, Words = $"{last.Predicate} {words}", Negative = false };
        _last[me] = again;
        Remember(again, c);
        return Told("disconfirm", [again], [], to);
    }

    // ---- questions and statements

    private Understanding.Result Question(string function, List<Token> t, IReadOnlyList<string> to, Context c)
    {
        var me = to.FirstOrDefault() ?? "";
        if (function == "setQuestion")
        {
            // "where are you" is asked of the one spoken to; "who is at the door" of who
            var be = t.FindIndex(x => Auxiliaries.Contains(x.Low));
            var after = be >= 0 ? t[(be + 1)..] : t[1..];
            if (after.Count > 0 && (Pronouns.Contains(after[0].Low) || Determiners.Contains(after[0].Low) || Named(after[0].Text, c) is not null))
            {
                var n = SubjectLength(after);
                return Told(function, [new(Subject(after.Take(n), me, c), false, "is", string.Join(" ", new[] { Text(t.Take(Math.Max(be, 1))).ToLowerInvariant(), Referred(after.Skip(n), me, c) }.Where(x => x.Length > 0)), false)], [], to);
            }
            return Told(function, [new(t[0].Low, false, "is", Referred(after, me, c), false)], [], to);
        }
        var body = Auxiliaries.Contains(t[0].Low) ? t[1..] : t;
        if (body.Count == 0) return Told(function, [], [], to);
        var length = SubjectLength(body);
        return Told(function, [State(Subject(body.Take(length), me, c), body.Skip(length), me, c)], [], to);
    }

    // How many words the subject has: a pronoun or a name is one; else the determiner and the words up to a preposition, a participle, an adjective of state or the last word.
    private static int SubjectLength(List<Token> t)
    {
        if (!Determiners.Contains(t[0].Low)) return 1;
        for (var i = 2; i < t.Count; i++)
            if (Prepositions.Contains(t[i].Low) || Regex.IsMatch(t[i].Low, @"(ing|ed)$|^(open|closed|shut|locked|free|ready|there|here|rung|not|still|already|full|empty|on|off)$")) return i;
        return Math.Max(1, t.Count > 2 ? t.Count - 1 : t.Count);
    }

    private string Subject(IEnumerable<Token> words, string me, Context c)
    {
        var w = words.Where(x => x.Mark == 0).ToList();
        if (w.Count == 0) return "";
        return w[0].Low switch
        {
            "i" => c.Speaker, "you" => me.Length > 0 ? me : "you",
            "he" or "she" or "they" when w.Count == 1 => _person ?? w[0].Low,
            "it" when w.Count == 1 => _thing ?? "it",
            _ => w.Count == 1 && Named(w[0].Text, c) is { } n ? n : Thing(w, me, c, "").Target
        };
    }
    private string Referred(IEnumerable<Token> words, string me, Context c) => string.Join(" ", words.Where(x => x.Mark == 0).Select(x => x.Low switch { "my" => c.Speaker + "'s", "me" => c.Speaker, _ => x.Text }));
    private Understanding.Said State(string subject, IEnumerable<Token> what, string me, Context c)
    {
        var w = what.Where(x => x.Mark == 0).ToList();
        var not = w.Count > 0 && w[0].Low is ("not" or "never");
        return new(subject, false, "is", Referred(not ? w[1..] : w, me, c), not);
    }

    // ---- the clauses of an order (A3, A4, A5, A6, B1, B2, B3, B4, H4)

    // Whether a clause begins at i: a verb, a "not" before one, a name with its verb, a name with a place and no verb (A6), a word of time or condition.
    private static bool Begins(List<Token> t, int i, Context c, bool placed, bool inCondition)
    {
        while (i < t.Count && (Fillers.Contains(t[i].Low) || t[i].Low is "then" or "and" || t[i].Mark == 1)) i++;
        if (i >= t.Count) return false;
        if (Subordinators.Contains(t[i].Low) || t[i].Low == "as" && i + 2 < t.Count && t[i + 1].Low == "soon") return true;
        if (Negation(t, i) is > 0 and var n) return i + n < t.Count && IsVerb(t[i + n], any: true);
        if (IsVerb(t[i])) return true;
        if (Named(t[i].Text, c) is null) return false;
        // the names, joined, and then a verb - or, after a proposition that says where, a place with no verb
        var (j, comma) = (i, false);
        while (j < t.Count && t[j].Mark == 0 && Named(t[j].Text, c) is not null)
        {
            var k = j + 1;
            while (k < t.Count && (t[k].Mark == 1 || t[k].Low == "and" && k + 1 < t.Count && Named(t[k + 1].Text, c) is not null)) { comma |= t[k].Mark == 1; k++; }
            j = k;
        }
        while (j < t.Count && Fillers.Contains(t[j].Low)) j++;
        if (j >= t.Count) return false;
        if (inCondition && !comma) return false;      // "when the bell rings and Pete answers"
        if (IsVerb(t[j]) || Negation(t, j) is > 0 and var m && j + m < t.Count && IsVerb(t[j + m], any: true)) return true;
        return placed && t[j].Low is "to" or "into";
    }

    // How many words say "not" at i: do not, does not, never, not, without.
    private static int Negation(List<Token> t, int i) =>
        i >= t.Count ? 0 : t[i].Low is "never" or "without" ? 1 : t[i].Low is "do" or "does" && i + 1 < t.Count && t[i + 1].Low == "not" ? 2 : t[i].Low == "not" ? 1 : 0;

    private static List<Clause>? Clauses(List<Token> t, IReadOnlyList<string> to, Context c)
    {
        if (!Begins(t, 0, c, false, false)) return null;
        var all = new List<Clause>();
        var subjects = to.ToList();
        var i = 0;
        var join = "";
        while (i < t.Count)
        {
            while (i < t.Count && (t[i].Mark == 1 || t[i].Low is "and" or "then" or "but")) { if (t[i].Low is "then") join = "then"; else if (join.Length == 0) join = "and"; i++; }
            while (i < t.Count && Fillers.Contains(t[i].Low)) i++;
            if (i >= t.Count) break;
            var k = new Clause { Join = all.Count == 0 ? "" : join, Subjects = subjects };
            join = "";
            if (Subordinators.Contains(t[i].Low)) { k.When = t[i].Low; i++; }
            else if (t[i].Low == "as" && i + 1 < t.Count && t[i + 1].Low == "soon") { k.When = "once"; i += 2; if (i < t.Count && t[i].Low == "as") i++; }
            // after "when": another condition joined to it
            else if (all.Count > 0 && all[^1].When is { } w && Conditions.Contains(w) && k.Join == "and" && !IsVerb(t[i]) && Negation(t, i) == 0 && Named(t[i].Text, c) is not null
                     && i + 1 < t.Count && t[i + 1].Mark == 0 && !(t[i + 1].Low == "and")) k.When = w;
            if (k.When is null)
            {
                var names = new List<string>();
                while (i < t.Count && t[i].Mark == 0 && Named(t[i].Text, c) is { } n)
                {
                    names.Add(n); i++;
                    while (i < t.Count && (t[i].Mark == 1 || t[i].Low == "and" && i + 1 < t.Count && Named(t[i + 1].Text, c) is not null)) i++;
                }
                if (names.Count > 0) { k.Subjects = subjects = names; k.Named = true; }
                while (i < t.Count && Fillers.Contains(t[i].Low)) i++;
                if (i < t.Count && t[i].Low == "without") k.Join = "without";
            }
            // its words, up to where the next clause begins
            var (start, placed) = (i, false);
            var verbs = 0;
            for (; i < t.Count; i++)
            {
                if (i > start)
                {
                    var joined = t[i].Mark == 1 || t[i].Low is "and" or "then" or "but";
                    if (joined && (Begins(t, i + 1, c, placed, k.When is not null && Conditions.Contains(k.When) && t[i].Mark == 0) || k.When is not null && t[i].Mark == 1 && i + 1 < t.Count)) break;
                    if (joined && t[i].Low == "and" && k.When is { } cw && Conditions.Contains(cw) && i + 2 < t.Count && Named(t[i + 1].Text, c) is not null) break;
                    if (t[i].Low == "without" && i + 1 < t.Count && EnglishVerbs.Of(t[i + 1].Low) is { Form: EnglishVerbs.Form.Ing }) break;
                    if (Subordinators.Contains(t[i].Low) && i + 1 < t.Count && (k.When is null || verbs > 0)) break;
                    if (t[i].Low == "as" && i + 2 < t.Count && t[i + 1].Low == "soon") break;
                    // "if the bell rings open the door", with no comma: after the verb of the condition, a verb in its base form begins the order
                    if (k.When is not null && verbs > 0 && t[i - 1].Low is not ("to" or "not" or "the" or "a") && EnglishVerbs.Of(t[i].Low) is { Form: EnglishVerbs.Form.Base, Verb: not ("be" or "have") } && !(t[i].Low == "open" && EnglishVerbs.Of(t[i - 1].Low)?.Verb == "be")) break;
                }
                if (EnglishVerbs.Of(t[i].Low) is not null && !(i > start && Determiners.Contains(t[i - 1].Low))) verbs++;
                if (t[i].Low is "to" or "into") placed = true;
                k.Words.Add(t[i]);
            }
            if (k.Words.Count == 0) return null;
            all.Add(k);
        }
        return all.Any(k => k.When is null) ? all : null;
    }

    // ---- the Propositions

    private Understanding.Result? Built(string function, List<Clause> clauses, IReadOnlyList<string> to, Context c)
    {
        var said = new List<Understanding.Said>();
        var links = new List<Understanding.Link>();
        void Link(string type, int a, int b) { if (a >= 0 && b >= 0 && a != b) links.Add(new(type, a + 1, b + 1)); }

        // a new subject begins a segment; the names that share a segment each have it whole (A2)
        var segments = new List<List<Clause>>();
        foreach (var k in clauses) { if (segments.Count == 0 || k.Named) segments.Add([]); segments[^1].Add(k); }
        var previous = -1;
        List<Token>? lastVerb = null;
        foreach (var segment in segments)
        {
            var shared = segment.FirstOrDefault(k => k.When is null)?.Subjects ?? segment[0].Subjects;
            var firsts = new List<int>();
            var memory = (_place, _thing, _person);
            var before = previous;
            foreach (var me in shared.Count > 0 ? shared : [""])
            {
                (_place, _thing, _person) = memory;
                var bell = segment.Any(k => k.Words.Any(w => w.Low is "bell" or "doorbell" or "rings"));
                var (last, first) = (-1, -1);
                var waiting = new List<(string When, int At)>();
                for (var n = 0; n < segment.Count; n++)
                {
                    var k = segment[n];
                    var start = said.Count;
                    if (k.When is { } when)
                    {
                        // TOGETHER (B3): "accompany Pete while he walks to the library" is one going, of both
                        if (when is "while" && last >= 0 && said[last].Predicate == "accompany" && Going(k.Words, me, c) is { } joint)
                        {
                            said[last] = said[last] with { Predicate = "walk to", Object = joint.Target, Words = "walk " + joint.Words };
                            var people = said[last].With;
                            foreach (var p in people) { said.Add(new(p, true, "walk to", joint.Target, false) { Words = "walk " + joint.Words }); Link(Understanding.Overlap, last, said.Count - 1); }
                            said[last] = said[last] with { With = [] };
                            Remember(said[last], c);
                            continue;
                        }
                        var s = Subordinate(k, me, c, bell);
                        said.Add(s);
                        // said after the order it belongs to, or before it
                        if (last >= 0 && (n + 1 >= segment.Count || k.Join.Length == 0 && !(n > 0 && segment[n].Join == "and") )) Relate(when, start, last);
                        else if (last >= 0 && !HasOrderAfter(segment, n)) Relate(when, start, last);
                        else waiting.Add((when, start));
                        continue;
                    }
                    // A PROPOSITION WITH NO VERB KEEPS THE VERB OF THE ONE BEFORE (A6)
                    var words = k.Words;
                    if (words[0].Low is "to" or "into" && lastVerb is not null) words = [.. lastVerb, .. words];
                    var next = n + 1 < segment.Count && segment[n + 1].When is null ? segment[n + 1].Words : null;
                    var made = Order(words, me, c, bell, next);
                    if (made is null) return null;
                    if (made.Count == 0) continue;
                    lastVerb = VerbOf(words);
                    said.AddRange(made);
                    for (var j = 1; j < made.Count; j++) Link(Understanding.Overlap, start, start + j);
                    if (first < 0) first = start;
                    if (last >= 0 && k.Join != "without") Link(Understanding.Before, last, start);
                    else if (last < 0 && before >= 0) Link(Understanding.Before, before, start);
                    foreach (var (w, a) in waiting) Relate(w, a, start);
                    waiting.Clear();
                    last = start;
                    foreach (var m in made) Remember(m, c);
                }
                if (last >= 0) { firsts.Add(first); previous = last; _last[me] = said[last]; }
            }
        }
        if (!said.Any(s => s.IsAction)) return null;
        return Told(function, said, links.Distinct().ToList(), clauses.SelectMany(k => k.When is null ? k.Subjects : []).Concat(to).Where(x => x.Length > 0).Distinct().ToList());

        void Relate(string when, int sub, int main)
        {
            if (Conditions.Contains(when)) Link(Understanding.Condition, sub, main);
            else if (when == "before") Link(Understanding.Before, main, sub);
            else if (when == "after") Link(Understanding.Before, sub, main);
            else Link(Understanding.Overlap, main, sub);
        }
    }
    private static bool HasOrderAfter(List<Clause> segment, int n) => segment.Skip(n + 1).Any(k => k.When is null);
    private static List<Token> VerbOf(List<Token> words) => words.TakeWhile((w, i) => i == 0 || w.Low is "on" or "foot").Take(3).ToList();

    // A clause of time or condition: an action when it is one of the User told ("before you ring the bell"), else a state of the world.
    private Understanding.Said Subordinate(Clause k, string me, Context c, bool bell)
    {
        var w = k.Words.Where(x => x.Mark == 0).ToList();
        if (k.When is "before" or "after")
        {
            var own = w[0].Low == "you" ? w[1..] : EnglishVerbs.Of(w[0].Low) is { Form: EnglishVerbs.Form.Ing } ? w : null;
            if (own is { Count: > 0 } && Order(own, me, c, bell, null) is { Count: > 0 } made) { foreach (var m in made) Remember(m, c); return made[0]; }
        }
        var n = SubjectWords(w);
        var subject = Subject(w.Take(n), me, c);
        if (Named(subject, c) is { } person && person != me) _person = person;
        var rest = w.Skip(n).ToList();
        if (rest.Count > 0 && rest[0].Low is "is" or "are" or "am" or "was") rest = rest[1..];
        return State(subject, rest, me, c) with { Words = $"{k.When} {Text(w)}" };
    }
    // The subject of a clause of time or condition: all that is before its verb.
    private static int SubjectWords(List<Token> w)
    {
        for (var i = 1; i < w.Count; i++) if (EnglishVerbs.Of(w[i].Low) is not null && !Determiners.Contains(w[i - 1].Low)) return i;
        return 1;
    }

    // "he walks to the library": where the going of a clause is to
    private (string Target, string Words)? Going(List<Token> words, string me, Context c)
    {
        var i = words.FindIndex(x => EnglishVerbs.Of(x.Low)?.Verb is "walk" or "go" or "head" or "return" or "move" or "come");
        if (i < 0) return null;
        var to = words.FindIndex(i, x => x.Low is "to" or "into");
        if (to < 0) return null;
        var (target, text) = Thing(words[(to + 1)..], me, c, "go to");
        return target.Length > 0 ? (target, "to " + text) : null;
    }

    private void Remember(Understanding.Said s, Context c)
    {
        if (!s.IsAction || s.Object.Length == 0 || s.Negative && s.Predicate is "go to" or "walk to") return;
        if (c.Users.FirstOrDefault(u => string.Equals(u, s.Object, StringComparison.OrdinalIgnoreCase)) is { } person) { _person = person; return; }
        if (s.Predicate is "go to" or "walk to" or "ride to" && !Things.IsMatch(s.Object)) _place = s.Object;
        else if (Things.IsMatch(s.Object)) _thing = s.Object;
        foreach (var p in s.With) _person = p;
    }

    // ---- one order

    // A name of a thing, a place or a person: with no determiner; my is the speaker's, your that of who is told (G1), it, him, there what was named last (G2).
    // The words are kept as they were said, with what points replaced by what it points to.
    private (string Target, string Words) Thing(IEnumerable<Token> words, string me, Context c, string action)
    {
        var w = words.Where(x => x.Mark == 0 && x.Low is not ("please" or "now" or "again" or "too" or "also")).ToList();
        if (w.Count == 0) return ("", "");
        string Person(string p) => p == c.Speaker ? "me" : p;
        if (w.Count == 1)
            switch (w[0].Low)
            {
                case "me": return (c.Speaker, "me");
                case "it" when _thing is not null: return (_thing, "the " + _thing);
                case "him" or "her" or "them" when _person is not null: return (_person, Person(_person));
                case "there" when _place is not null: return (_place, Said(_place));
                case "here": return (c.Speaker, "me");
                case "yourself" or "myself": return (w[0].Low == "yourself" ? me : c.Speaker, w[0].Low);
            }
        var owner = w[0].Low switch { "my" => c.Speaker, "your" => me, "his" or "her" => _person, "its" => _thing, _ => null };
        var names = w.Select(x => Named(x.Text, c)).ToList();
        string One(Token x, int i) => names[i] ?? (x.Low is "me" ? c.Speaker : x.Text);
        var noun = Determiners.Contains(w[0].Low) ? w[1..] : w;
        var offset = w.Count - noun.Count;
        var target = string.Join(" ", noun.Select((x, i) => One(x, i + offset)));
        // the possessor inside ("the door of my studio")
        target = Regex.Replace(target, @"\bmy\b", c.Speaker + "'s", RegexOptions.IgnoreCase);
        if (owner is { Length: > 0 }) target = $"{owner}'s {target}";
        return (target, string.Join(" ", w.Select((x, i) => names[i] ?? x.Text)));

        string Said(string place) => Regex.IsMatch(place, "^" + Regex.Escape(c.Speaker) + "'s ", RegexOptions.IgnoreCase) ? "my" + place[(c.Speaker.Length + 2)..] : char.IsUpper(place[0]) ? place : "the " + place;
    }

    private static readonly string[] Counts = ["one", "two", "three", "four", "five", "six", "seven", "eight", "nine", "ten"];

    // D6: steps back, forward or aside.
    private static string? Paces(string verb, List<Token> w)
    {
        if (verb is not ("make" or "take" or "do" or "go" or "move" or "walk" or "step")) return null;
        var (count, way, paces) = (1, (string?)null, verb == "step");
        // "three steps away from the door", "two steps towards Anna": the way is said by a thing (2026-12-27)
        var all = w.Select(x => x.Low).ToList();
        var from = all.FindIndex(x => x is "towards" or "toward"); var link = "towards";
        var head = from;
        if (from < 0 && (from = all.IndexOf("from")) > 0) { link = "away from"; head = all[from - 1] is "away" or "back" ? from - 1 : from; }
        var thing = from < 0 ? "" : string.Join(" ", all.Skip(from + 1).Where(x => x is not ("the" or "my" or "your" or "please")));
        foreach (var x in from < 0 || thing.Length == 0 ? all : all.Take(head))
        {
            if (Array.IndexOf(Counts, x) is var i and >= 0) count = i + 1;
            else if (x is "a" or "an") count = 1;
            else if (int.TryParse(x, out var n)) count = n;
            else if (x is "step" or "steps" or "pace" or "paces") paces = true;
            else if (x is "back" or "backward" or "backwards") way = "back";
            else if (x is "forward" or "forwards" or "ahead") way = "forward";
            else if (x is "left" or "right") way = x;
            else if (x is not ("to" or "the" or "my" or "your" or "more" or "little" or "bit" or "please")) return null;
        }
        count = Math.Clamp(count, 1, 20);
        if (thing.Length > 0) way = $"{link} {thing}";
        return way is not null && paces ? $"make {count} step{(count == 1 ? "" : "s")} {way}" : null;
    }

    // The Propositions of one order to one User: one, or one for each who goes together. Null when it is not read here; none when it adds nothing ("turn and face the door").
    private List<Understanding.Said>? Order(List<Token> words, string me, Context c, bool bell, List<Token>? next)
    {
        var w = words.Where(x => x.Mark == 0 && !(x.Low is "please" or "now" or "just" or "kindly" or "both")).ToList();
        var n = Negation(w, 0);
        var negative = n > 0;
        w = w[n..];
        if (w.Count == 0 || EnglishVerbs.Of(w[0].Low) is not { } head) return null;
        var (verb, rest) = (head.Verb, w[1..]);
        List<Understanding.Said> One(string action, string target = "", string? said = null) =>
            [new(me, true, action, target, negative) { Words = (negative ? "do not " : "") + (said ?? (target.Length > 0 ? $"{action} {target}" : action)) }];
        string Rest(IEnumerable<Token> x) => string.Join(" ", x.Select(y => y.Text));
        // "close the door behind you" is of the door
        if (rest.Count > 3 && rest[^2].Low == "behind" && rest[^1].Low is "you" or "me") rest = rest[..^2];
        bool Starts(params string[] x) => rest.Count >= x.Length && x.Select((y, i) => rest[i].Low == y).All(b => b);
        List<Understanding.Said> To(string action, IEnumerable<Token> what, string said)
        {
            var (target, text) = Thing(what, me, c, action);
            if (bell && target == "door") (target, text) = ("entrance door", "the entrance door");      // D4: the door the bell is at
            return One(action, target, $"{said} {text}".Trim());
        }

        List<Understanding.Said> Out(bool afoot, List<Token> what) => To(afoot ? "walk out of" : "leave", what, what.Count == 0 ? afoot ? "walk out" : "go out" : afoot ? "walk out of" : "leave");

        if (Paces(verb, rest) is { } paces) return One(paces);
        switch (verb)
        {
            case "sit" or "take" or "have" when verb == "sit" || Starts("a", "seat") || Starts("any", "seat") || Starts("seat"):
                if (verb != "sit") rest = rest.SkipWhile(x => x.Low is "a" or "any" or "seat").ToList();
                if (rest.Count > 0 && rest[0].Low == "down") rest = rest[1..];
                if (rest.Count == 0 || rest is [{ Low: "here" }] || rest is [{ Low: "there" }] && _place is null) return One("sit", said: "sit down");
                if (rest is [{ Low: "there" }]) { var (p, t) = Thing(rest, me, c, "sit in"); return One("sit in", p, "sit down in " + t); }
                if (rest[0].Low is "in" or "on" or "at" or "inside" && !Starts("in", "front") ) return To("sit in", rest[1..], "sit down " + rest[0].Low);
                return One("sit", said: "sit down " + Rest(rest));
            case "stand" when Starts("up") || rest.Count == 0: return One("stand up");
            case "get" when Starts("up") && rest.Count == 1: return One("stand up");
            case "stop" or "cancel" when rest.All(x => x.Low is "it" or "that" or "this" or "everything" or "there" or "here" or "right" or "at" or "once" or "moving" or "walking" or "going" or "running"): return One("stop");
            case "turn" or "look" or "face":
                if (verb == "turn" && rest.Count == 0 && next is not null && next.Count > 0 && EnglishVerbs.Of(next[0].Low)?.Verb is "look" or "face") return [];
                if (verb == "turn" && rest.Count > 0 && rest[0].Low is "on" or "off") return To("turn " + rest[0].Low, rest[1..], "turn " + rest[0].Low);
                if (rest.Count > 0 && rest[0].Low is "to" or "towards" or "toward" or "at") rest = rest[1..]; else if (verb == "look" || rest.Count == 0) return verb == "look" ? One("look", said: Rest(w)) : null;
                if (rest.Count > 0 && rest[0].Low == "face") rest = rest[1..];
                if (rest.Count > 0 && rest[0].Low == "the" && rest.Count == 2 && rest[1].Low is "left" or "right") rest = rest[1..];
                if (rest is [{ Low: "left" or "right" or "around" or "round" }]) return One(rest[0].Low is "round" ? "turn around" : "turn " + rest[0].Low);
                return rest.Count == 0 ? null : To("turn to", rest, "turn to");
            case "open" or "close" or "shut" or "lock" or "unlock":
                return rest.Count == 0 ? null : To(verb == "shut" ? "close" : verb, rest, verb == "shut" ? "close" : verb);
            case "ring" or "press" when rest.Count == 0 && verb == "ring" || rest.Any(x => x.Low is "bell" or "doorbell") || rest.Count > 0 && rest[0].Low == "at": return One("ring", "bell", rest.Count == 0 ? "ring the bell" : "ring " + Rest(rest));
            case "entertain": return To("entertain", rest, "entertain");
            case "keep" when rest.Count > 1 && rest[^1].Low == "company": return To("entertain", rest[..^1], "entertain");
            case "wait":
                if (Starts("for"))
                {
                    var to = rest.FindIndex(x => x.Low == "to");
                    var what = To("wait for", to > 0 ? rest[1..to] : rest[1..], "wait for");
                    return to > 0 ? [what[0] with { Words = what[0].Words + " " + Rest(rest[to..]) }] : what;
                }
                return One("wait", said: Rest(w));
            case "tell" or "ask" or "answer":
                if (rest.Count > 0 && (rest[0].Low is "me" or "him" or "her" or "them" && !(rest.Count > 1 && rest[0].Low == "her" && !Asking.Contains(rest[1].Low) && rest[1].Low is not ("to" or "that" or "its" or "the" or "your" or "if")) || Named(rest[0].Text, c) is not null))
                {
                    var (whom, _) = Thing(rest[..1], me, c, verb);
                    return One(verb, whom, $"{verb} {Rest(rest)}");
                }
                if (rest.Count > 1 && Determiners.Contains(rest[0].Low))
                {
                    // the one asked, and what is asked ("ask the visitor who it is")
                    var what = rest.FindIndex(1, x => Asking.Contains(x.Low) || x.Low is "to" or "if" or "for" or "about" or "that");
                    var (whom, _) = Thing(what > 0 ? rest[..what] : rest, me, c, verb);
                    if (whom.Contains("visitor")) _thing = whom;
                    return One(verb, whom, $"{verb} {Rest(rest)}");
                }
                return One(verb, Rest(rest), $"{verb} {Rest(rest)}");
            case "say": return One("say", Rest(rest), "say " + Rest(rest));
            case "leave" or "exit" or "alight":
                rest = rest.Where(x => x.Low is not ("from" or "of")).ToList();
                var afoot = Afoot(ref rest);
                return Out(afoot, rest);
            case "approach": return To("go close to", rest, "go close to");
            case "enter": return To("go to", rest, "go to");
            case "join" or "reach" or "find" or "meet" when rest.Count == 1 && (Named(rest[0].Text, c) is not null || rest[0].Low is "me" or "him" or "her"): return To("go to", rest, "go to");
        }

        // GOING (C1 to C7, D1, D2)
        var accompanies = verb is "accompany" or "escort" || verb == "follow" && rest.Any(x => x.Low == "to");
        // TO TAKE SOMEBODY TO A PLACE IS TO GO THERE, BOTH (N-108, 2026-12-31: told "take me to the mall", the A-User said "I will go to mall", went, and left the person where it was). By what
        // means is not said: as with "go", they are there at once
        var brings = verb is "take" or "bring" && rest.Count > 2 && (rest[0].Low is "me" or "us" or "him" or "her" or "them" || Named(rest[0].Text, c) is not null) && rest.Any(x => x.Low is "to" or "into" or "home");
        if (accompanies || brings || verb is "go" or "walk" or "stroll" or "head" or "return" or "come" or "move" or "teleport" or "drive" or "ride" or "get" or "step" or "climb" or "hop" or "stand" or "stay" or "run")
        {
            var ride = verb is "drive" or "ride";
            var foot = Afoot(ref rest) || verb is "walk" or "stroll" or "step" or "run" || accompanies;
            for (var i = 0; i + 1 < rest.Count; i++)      // C3: by CAV
            {
                if (rest[i].Low != "by") continue;
                var j = i + 1; if (Determiners.Contains(rest[j].Low)) j++;
                if (j < rest.Count && Vehicles.Contains(rest[j].Low) && verb is not ("stand" or "stay")) { ride = true; rest = [.. rest[..i], .. rest[(j + 1)..]]; break; }
            }
            // C6: with whom
            var with = new List<string>();
            var k = 0;
            if (accompanies || brings) k = People(rest, 0, with, me, c);
            with.RemoveAll(p => p.Length == 0);      // a person whose User has no name
            if (k > 0) rest = rest[k..];
            for (var i = 0; i < rest.Count; i++)
                if (rest[i].Low == "with" && People(rest, i + 1, with, me, c) is var end && end > i + 1)
                {
                    var from = i; while (from > 0 && rest[from - 1].Low is "together" or "along") from--;
                    rest = [.. rest[..from], .. rest[end..]]; break;
                }
            if (rest.Count > 0 && rest[0].Low == "together") rest = rest[1..];
            if (with.Count > 0 && !ride && !brings) foot = true;
            if (accompanies && rest.Count == 0) return [One("accompany", string.Join(" and ", with), Rest(w))[0] with { With = with }];
            if (accompanies && with.Count == 0) return null;

            var go = ride ? "ride to" : foot ? "walk to" : "go to";
            var close = foot && !accompanies ? "walk close to" : "go close to";
            while (rest.Count > 1 && rest[0].Low is "back" or "over" or "up" or "right" or "straight" or "down" && rest[1].Low is "to" or "into" or "here" or "there" or "home" or "in" or "near") rest = rest[1..];
            List<Understanding.Said> Go(string action, List<Token> what, string said)
            {
                var made = To(action, what, said);
                if (with.Count == 0) return made;
                foreach (var p in with) made.Add(made[0] with { Subject = p });
                return made;
            }
            if (rest.Count == 0 || rest is [{ Low: "back" }])
            {
                if (verb == "come") return One(go, c.Speaker, (foot ? "walk" : "go") + " to me");
                // "go and ring the bell": the going is to where the next order is done
                if (verb is "go" or "walk" && next is { Count: > 0 } && Order(next, me, c, bell, null) is { Count: > 0 } then && then[0].Object.Length > 0 && !then[0].Predicate.Contains(" to")) return One(go, then[0].Object, $"{(foot ? "walk" : "go")} to the {then[0].Object}");
                return negative ? One(verb, said: verb) : verb is "go" or "walk" or "return" && next is not null ? [] : null;
            }
            var stands = verb is "stand" or "stay" or "get";
            // ON BOARD a car is on it (2027-01-01, M3369 C3: "get on board the CAV and go to the stadium")
            if (verb is "get" or "hop" or "climb" or "step" && (rest.Count > 2 && rest[0].Low == "on" && rest[1].Low == "board" ? rest[2..] : rest.Count > 1 && rest[0].Low == "aboard" ? rest[1..] : null) is { } boarded
                && boarded.Where(x => x.Low != "of").ToList() is { Count: > 0 } onto) return Go("get on", onto, "get on board");
            // GET ON and GET OFF mean the same of anything one can be on - a car, a chair, a stage (2026-12-27, the user: "super general verbs with universal meaning")
            if (verb is "get" or "hop" or "climb" or "step" && rest.Count > 1 && rest[0].Low is "on" or "onto" or "off" && rest[1].Low is not ("with" or "to" or "it" or "board" or "of" or "from"))
                return rest[0].Low == "off" ? Out(false, rest.Skip(1).ToList()) : Go("get on", rest[1..], "get on");
            if (rest[0].Low is "out" or "off" or "outside" or "outdoors" && (rest.Count == 1 || rest[1].Low == "of" || rest[1].Low == "from"
                || rest[0].Low == "out" && rest.Count <= 3 && rest[^1].Low is "cav" or "car" or "taxi" or "cab" or "vehicle"))
            {
                var what = rest.Skip(1).Where(x => x.Low is not ("of" or "from")).ToList();
                if (rest[0].Low == "outside" && what.Count > 0) return Go("stand in front of", what, "stand in front of");
                var outside = Out(foot && verb != "step", what);
                return what.Count == 0 && verb is ("stand" or "stay") ? [outside[0] with { Words = (negative ? "do not " : "") + verb + " outside" }] : outside;
            }
            if (rest[0].Low == "outside") return Go("stand in front of", rest[1..], "stand in front of");
            if (Starts("in", "front", "of")) return Go("stand in front of", rest[3..], "stand in front of");
            if (Starts("behind")) return Go("stand behind", rest[1..], "stand behind");
            if (Starts("between"))
            {
                var (both, text) = Thing(rest[1..], me, c, "stand between");
                return One("stand between", both, "stand between " + text);
            }
            foreach (var near in new[] { new[] { "close", "to" }, ["closer", "to"], ["near", "to"], ["nearer", "to"], ["next", "to"], ["close", "by"], ["near"], ["nearer"], ["beside"], ["by"] })
                if (Starts(near)) return Go(close, rest[near.Length..], close);
            if (rest is [{ Low: "here" }]) return One(go, c.Speaker, (foot ? "walk" : "go") + " to me");
            if (rest is [{ Low: "there" }]) return _place is null ? stands ? One(verb, said: Rest(w)) : null : Go(go, rest, ride ? "drive to" : go);
            if (rest is [{ Low: "home" }]) return Go(go, rest, ride ? "drive" : foot ? "walk" : "go");
            if (stands && rest[0].Low is not ("to" or "into")) return verb == "get" ? One("get", Rest(rest), Rest(w)) : One(verb, said: Rest(w));
            if (rest[0].Low is "to" or "into" or "inside" or "in" or "towards" or "toward" or "at") return rest.Count == 1 ? null : Go(go, rest[1..], ride ? "drive to" : go);
            return One(verb, Rest(rest), Rest(w));
        }

        // any other order: its verb and what it is done to
        var (thing, words_) = Thing(rest, me, c, verb);
        return One(verb, thing, $"{verb} {words_}".Trim());
    }

    // C2: "on foot" is taken out of the words and said to have been there.
    private static bool Afoot(ref List<Token> rest)
    {
        for (var i = 0; i + 1 < rest.Count; i++)
            if (rest[i].Low is "on" or "by" && rest[i + 1].Low is "foot") { rest = [.. rest[..i], .. rest[(i + 2)..]]; return true; }
        return false;
    }

    // The persons named from i on ("Pete and Leo", "me"); returns where they end.
    private int People(List<Token> t, int i, List<string> into, string me, Context c)
    {
        while (i < t.Count)
        {
            var who = t[i].Low switch { "me" or "us" => c.Speaker, "him" or "her" or "them" => _person, _ => Named(t[i].Text, c) };
            if (who is null) break;
            if (who != me && !into.Contains(who)) into.Add(who);
            i++;
            if (i + 1 < t.Count && t[i].Low == "and" && (t[i + 1].Low is "me" or "him" or "her" || Named(t[i + 1].Text, c) is not null)) i++;
            else break;
        }
        return i;
    }
}
