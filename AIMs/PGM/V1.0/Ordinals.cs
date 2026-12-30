using System;
using System.Text.RegularExpressions;

namespace Mpai.Pgm;

// WHICH ONE IN A ROW OF THINGS (2026-12-30: "i choose route 1" - "it does not understand the obvious"; "not just for routes: for anything that is ordinal"). One rule for every thing and every App:
// whatever way the place in the row is said - "1st", "door number two", "seat 3", "number 2", "option #2", "RTE0002", "take 1", "2" alone - becomes the same words: "the second seat",
// "the second one". What is not a place in a row is left as it was said ("there are 2 of us", "room 101", "Taxi-3").
public static class Ordinals
{
    private static readonly string[] Words = ["first", "second", "third", "fourth", "fifth", "sixth", "seventh", "eighth", "ninth", "tenth"];
    private const string Num = @"(?<n>10|[1-9]|one|two|three|four|five|six|seven|eight|nine|ten)(?![\w-]|[.,:]\d)";
    // things that come in a row, numbered without the word "number"
    private const string Counted = @"(?<t>route|option|choice|door|seat|floor|row|table|chair|room|item|window|lamp|screen|show|stop|place)";
    private const string End = @"(?=(?:\s+please)?\s*[.!]*\s*$)";

    private static string Nth(string said) => int.TryParse(said, out var i) ? Words[i - 1]
        : Words[Array.IndexOf(["one", "two", "three", "four", "five", "six", "seven", "eight", "nine", "ten"], said.ToLowerInvariant())];

    private static string Replace(string text, string pattern, MatchEvaluator with) => Regex.Replace(text, pattern, with, RegexOptions.IgnoreCase);

    public static string Read(string text)
    {
        text = Replace(text, @"\b(10th|[1-9](?:st|nd|rd|th))\b", m => Words[int.Parse(m.Value[..^2]) - 1]);
        text = Replace(text, @"\bRTE0*(?<n>10|[1-9])\b", m => $"the {Nth(m.Groups["n"].Value)} route");
        text = Replace(text, @"(?<![\w-])(?:the\s+)?" + Counted + @"\s+(?:(?:number|no\.?)\s*|#\s*)?" + Num, m => $"the {Nth(m.Groups["n"].Value)} {m.Groups["t"].Value}");
        text = Replace(text, @"(?<![\w-])(?:the\s+)?(?:number\s+|#\s*)" + Num, m => $"the {Nth(m.Groups["n"].Value)} one");
        // a figure alone, or what is taken: "2", "take two", "i choose the 1"
        text = Replace(text, @"(?<lead>^\s*|\b(?:choose|chose|take|pick|want|select|prefer)\s+)(?:the\s+)?" + Num + End, m => $"{m.Groups["lead"].Value}the {Nth(m.Groups["n"].Value)} one");
        return text;
    }

    // Which of the things of a kind is chosen - "first", "second", ..., "other" - or null: none named, a question asked, or the choice refused.
    public static string? Chosen(string said, string kind)
    {
        const string Which = @"(?<n>first|second|third|fourth|fifth|sixth|seventh|eighth|ninth|tenth|other)";
        var m = Regex.Match(Read(said),
            @"^(?!\s*(?:how|what|why|which|is|are|does|do|where|when|can|could|tell)\b)(?!.*(?:\?|\bnot\b|n't\b)).*?(?:\b" + Which + @"\s+(?:proposed\s+)?(?:" + kind + @"|one|option|choice)\b"
            + @"|(?:\bthe\s+|^\s*)" + Which + End + ")", RegexOptions.IgnoreCase);
        return m.Success ? m.Groups["n"].Value.ToLowerInvariant() : null;
    }
}
