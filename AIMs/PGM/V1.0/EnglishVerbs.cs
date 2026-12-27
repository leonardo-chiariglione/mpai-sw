using System;
using System.Collections.Generic;
using System.Linq;

namespace Mpai.Pgm;

// THE FORMS OF AN ENGLISH VERB (2026-12-26; moved here from the MMM client on 2026-12-27): from the base form, the third person (-s), the -ing form, the past and past participle (-ed) by rule;
// the exceptions are listed. A verb is the same order in any of its forms (M3369, I1).
public static class EnglishVerbs
{
    public enum Form { Base, Third, Ing, Past }

    private static readonly Dictionary<string, string[]> Irregular = new()
    {
        ["go"] = ["went", "gone"], ["come"] = ["came"], ["take"] = ["took", "taken"], ["drive"] = ["drove", "driven"], ["ride"] = ["rode", "ridden"], ["sit"] = ["sat"], ["stand"] = ["stood"], ["begin"] = ["began", "begun"], ["forget"] = ["forgot", "forgotten"], ["forbid"] = ["forbade", "forbidden"],
        ["upset"] = ["upset"], ["quit"] = ["quit"], ["leave"] = ["left"], ["ring"] = ["rang", "rung"], ["get"] = ["got", "gotten"], ["make"] = ["made"], ["tell"] = ["told"], ["say"] = ["said"], ["keep"] = ["kept"], ["shut"] = ["shut"], ["put"] = ["put"], ["let"] = ["let"],
        ["speak"] = ["spoke", "spoken"], ["give"] = ["gave", "given"], ["bring"] = ["brought"], ["meet"] = ["met"], ["find"] = ["found"], ["withdraw"] = ["withdrew", "withdrawn"], ["send"] = ["sent"], ["write"] = ["wrote", "written"], ["sing"] = ["sang", "sung"], ["fly"] = ["flew", "flown"], ["do"] = ["did", "done"],
        ["run"] = ["ran"], ["show"] = ["showed", "shown"], ["buy"] = ["bought"], ["lie"] = ["lay", "lain"], ["read"] = ["read"], ["wake"] = ["woke", "woken"]
    };
    // SPELLING DOES NOT SHOW THE STRESS: the longer verbs stressed at the end, which double their last consonant (prefer - preferred), and those British English doubles whatever the stress
    // (travel - travelled; the American form is read too), are listed.
    private static readonly HashSet<string> Stressed = [.. "abet abhor acquit admit allot befit begin commit compel concur confer control deter defer emit enrol equip excel expel forbid forget incur infer occur omit patrol permit prefer propel rebel recur refer regret remit repel submit transfer transmit unplug unzip upset outfit".Split(' ')];
    private static readonly HashSet<string> BritishDouble = [.. "travel cancel label signal model level dial fuel quarrel marvel counsel tunnel".Split(' ')];

    public static IEnumerable<string> FormsOf(string verb) => Forms(verb).Select(f => f.Word);

    private static IEnumerable<(string Word, Form Form)> Forms(string verb)
    {
        static bool Vowel(char c) => "aeiou".Contains(c);
        var (last, before) = (verb[^1], verb[^2]);
        var consonantY = last == 'y' && !Vowel(before);
        // a last consonant after one vowel is doubled (sit - sitting), in a word of one syllable
        // (the u of qu is no vowel: quit - quitting); a final c takes a k (panic - panicked)
        var doubled = Stressed.Contains(verb) || !Vowel(last) && !"wxy".Contains(last) && Vowel(before) && verb.Replace("qu", "q").Count(Vowel) == 1 ? verb + last
                    : verb.EndsWith("ic", StringComparison.Ordinal) ? verb + "k" : verb;
        yield return (consonantY ? verb[..^1] + "ies" : "sxzo".Contains(last) || verb.EndsWith("ch", StringComparison.Ordinal) || verb.EndsWith("sh", StringComparison.Ordinal) ? verb + "es" : verb + "s", Form.Third);
        yield return (verb.EndsWith("ie", StringComparison.Ordinal) ? verb[..^2] + "ying" : last == 'e' && before != 'e' ? verb[..^1] + "ing" : doubled + "ing", Form.Ing);
        if (Irregular.TryGetValue(verb, out var own)) foreach (var f in own) yield return (f, Form.Past);
        else yield return (last == 'e' ? verb + "d" : consonantY ? verb[..^1] + "ied" : doubled + "ed", Form.Past);
        if (BritishDouble.Contains(verb)) { yield return (verb + last + "ing", Form.Ing); yield return (verb + last + "ed", Form.Past); }
    }

    // The verbs an order may begin with.
    public static readonly string[] Orders = ("go walk stroll head return come move teleport drive ride enter leave exit get step climb hop alight take make do accompany escort follow join sit stand stay wait approach turn face look "
        + "open close shut lock unlock ring press knock tell ask say answer greet welcome entertain keep stop cancel forget withdraw remember raise lower start begin call board create convene arrange organise organize watch bring give fetch sing play "
        + "talk speak write read send invite find meet reach run jump dance wave put pick switch push pull let help repeat describe count clean water cook buy fly listen wake lie lean kneel nod smile introduce show use check try have be "
        + "add remove set change move print record explain translate summarise summarize teach learn admit seat mute unmute share visit see bow point hold drop throw rest sleep eat drink prepare serve order pause resume continue finish end").Split(' ').Distinct().ToArray();

    private static readonly Dictionary<string, (string Verb, Form Form)> ByForm = Build();
    private static Dictionary<string, (string, Form)> Build()
    {
        var all = new Dictionary<string, (string, Form)>(StringComparer.OrdinalIgnoreCase);
        foreach (var v in Orders) all[v] = (v, Form.Base);
        foreach (var v in Orders) foreach (var (w, f) in Forms(v)) all.TryAdd(w, (v, f));
        all["am"] = all["is"] = all["are"] = ("be", Form.Third); all["was"] = all["were"] = all["been"] = ("be", Form.Past); all["has"] = ("have", Form.Third); all["had"] = ("have", Form.Past);
        return all;
    }
    public static (string Verb, Form Form)? Of(string word) => ByForm.TryGetValue(word, out var v) ? v : null;
}
