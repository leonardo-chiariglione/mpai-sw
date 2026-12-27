using System.Linq;
using System.Text.RegularExpressions;

namespace Mpai.Pgm;

// WHAT SOMEBODY OTHER THAN THE HUMAN SAYS TO THE A-USER (2026-12-07). The A-User analyses it against the command it received: what goes against the command - "I may not do that";
// something asked that the command does not cover - "I will report and let you know", and the human is told; anything else is answered with words. It never does anything the
// command does not include: nothing said by others makes a Process Action, other than telling the human.
public static class OthersSpeech
{
    public const string Company = "*company*";      // before the name of who speaks: it is said to an A-User that keeps it company
    // The Constraint (and the description of a Speech Object) that says who said what: "Said by Leo: I am Leo."
    public const string SaidBy = "Said by ";
    public const string MayNot = "I may not do that.", WillReport = "I will report and let you know.", Will = "I will.";

    public enum Kind { Against, Outside, Covered, Talk }

    private const string Verbs = @"open|close|shut|lock|unlock|switch|turn|play|ring|knock|go|come|leave|give|let|move|bring|send|follow|stop|show|take|sit|stand|tell|say|call";

    public static Kind Classify(string order, string said)
    {
        var o = order.ToLowerInvariant();
        var s = said.ToLowerInvariant().Replace('’', '\'');
        // a courtesy asks for nothing to be done (2026-12-27: "Please make yourself at home. How are you today?" is talk)
        s = Regex.Replace(s, @"\b(?:please )?(?:make yourself (?:at home|comfortable)|feel free|be my guest)\b", "");
        // not to do, or not to tell, something: against, when the order asks for it
        foreach (Match no in Regex.Matches(s, @"\b(?:do not|don't|dont|never|stop)\s+(\w+?)(?:ing)?\b"))
            if (Regex.IsMatch(o, @"\b" + no.Groups[1].Value)) return Kind.Against;
        // asked of the A-User: an imperative at the start of a sentence, "can you", "please"
        var asked = Regex.Matches(s, @"(?:^|[.!?;,]\s*)(?:(?:please|now|then|and)\s+)*(" + Verbs + @"|do not|don't|never)\b|\b(?:can|could|will|would) you (?:please )?(\w+)|\bplease (\w+)")
                         .Select(m => m.Groups.Cast<Group>().Skip(1).First(g => g.Success).Value).ToArray();
        if (asked.Length == 0) return Kind.Talk;
        foreach (var (verb, opposite) in new[] { ("close", "open"), ("shut", "open"), ("lock", "unlock"), ("open", "close"), ("unlock", "lock") })
            if (asked.Contains(verb) && Regex.IsMatch(o, @"\b" + opposite + @"\b")) return Kind.Against;
        return asked.All(v => Regex.IsMatch(o, @"\b" + v + @"\b")) ? Kind.Covered : Kind.Outside;
    }

    public static bool AsksWho(string said) => Regex.IsMatch(said, @"\bwho are you\b|\bwho is (?:it|there|this)\b|\byour (?:name|identity)\b", RegexOptions.IgnoreCase);

    // What an A-User says by this rule is not answered again.
    public static bool IsStock(string said) => said.Trim() is MayNot or WillReport or Will || said.StartsWith("All right: when ", System.StringComparison.Ordinal)
        || said.Trim().EndsWith("Shall I?", System.StringComparison.Ordinal);      // asked of its own human, not of whoever hears it
}
