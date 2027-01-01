using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Mpai.Mmm.Client;

// WHAT A PARTICIPANT ASKS OF THE SECRETARY (M3371, 2026-12-26). The ways of asking are many (the user: "there is a good variety of ways to express a request"), and they are all here: what is
// written and what is said are read by this, for the chair and for the participants alike. What it does not read goes to the language model. Not in the standard: a convention of this implementation.
public static class SecretaryRequests
{
    private const string Mic = @"(?:(?:my |the )?microphone)", Off = @"(?:switch|turn|put|set|shut)";

    private static readonly (string Pattern, Func<Match, JsonObject> Request)[] Ways =
    [
        (@"^(?:(?:raise|put up|lift) (?:my )?hands?(?: up)?|put (?:my )?hands? up|(?:my )?hand up|i (?:want|would like|wish) to speak)$", _ => new() { ["Hand"] = "Raise" }),
        (@"^(?:(?:lower|put down|take down|drop) (?:my )?(?:hands?|it)(?: down)?|put (?:my )?(?:hands?|it) down|(?:my )?hand down)$", _ => new() { ["Hand"] = "Lower" }),
        (@"^(?:lower|put down|take down) (?<who>[\p{L}-]+?)(?:'s)? hand$", m => new() { ["LowerHandOf"] = m.Groups["who"].Value }),
        (@"^put (?<who>[\p{L}-]+?)(?:'s)? hand down$", m => new() { ["LowerHandOf"] = m.Groups["who"].Value }),
        ($@"^(?:mute(?: me| {Mic})?|silence (?:me|{Mic})|{Off} (?:me|{Mic}) off|{Off} off (?:me|{Mic})|{Mic} off|(?:close|stop|disable) {Mic})$", _ => new() { ["Microphone"] = "Off" }),
        ($@"^(?:unmute(?: me| {Mic})?|{Off} (?:me|{Mic}) (?:back )?on|{Off} (?:back )?on (?:me|{Mic})|{Mic} on|(?:open|start|enable) {Mic})$", _ => new() { ["Microphone"] = "On" }),
        (@"^(?:share|show) (?:my |the )?(?:screen|window|slides)$", _ => new() { ["Screen"] = "Share" }),
        (@"^edit (?:the |my )?(?:slides|presentation)$", _ => new() { ["Screen"] = "Edit" }),
        (@"^(?:(?:stop|end) (?:sharing|showing)(?: (?:my|the) (?:screen|window|slides))?|stop the sharing|close (?:the )?screen)$", _ => new() { ["Screen"] = "Stop" }),
        (@"^(?:(?:summari[sz]e|sum up) (?:the )?(?:meeting|discussion)|(?:make|give me|prepare|write|start)(?: me)? (?:a )?summary|a summary)$", _ => new() { ["Summary"] = new JsonObject() }),
        (@"^(?:(?:hide|close|remove) the summary|take the summary away)$", _ => new() { ["Display"] = "Hide" }),
        (@"^stop reading(?: it| the summary)?$", _ => new() { ["Display"] = "StopReading" }),
        (@"^(?:(?:(?:answer|reply|speak|talk)(?: to me)?(?: your answers)?(?: also)? )?(?:out loud|aloud|by voice|in voice|with voice|in speech)|speak your answers|answer out loud)$", _ => new() { ["Answers"] = "Spoken" }),
        (@"^(?:(?:(?:answer|reply|write)(?: to me)? )?(?:in writing|in text|by text)|write your answers)$", _ => new() { ["Answers"] = "Written" }),
        (@"^(?:(?:close|end|finish|adjourn)(?: the)? meeting|(?:the )?meeting is (?:closed|over|adjourned)|i (?:close|declare) the meeting(?: closed)?)$", _ => new() { ["CloseMeeting"] = true }),
        (@"^(?:thank you|thanks|that is all|that's all|(?:go )?back to the meeting|goodbye)$", _ => new() { ["ReturnToMeeting"] = true }),
        (@"^(?:exit|leave(?: the)? (?:room|meeting|world)|close the world)$", _ => new() { ["View"] = "Exit" }),
        (@"^(?:leave|get out of) my body$", _ => new() { ["View"] = "LeaveBody" }),
        (@"^(?:(?:return|go back|come back|get back) (?:in)?to my body|(?:get )?back (?:in|into) my body|re ?enter my body)$", _ => new() { ["View"] = "ReturnBody" }),
        (@"^(?:(?:go|switch to|make it) )?(?:to )?full ?screen$", _ => new() { ["View"] = "FullScreen" }),
        (@"^(?:leave|exit|close|stop) (?:the )?full ?screen$", _ => new() { ["View"] = "Window" }),
    ];

    // The words as they count: no punctuation, no courtesy, no "Secretary"; "mike" and "mic" are the microphone.
    private static string Normal(string words)
    {
        var w = Regex.Replace(words.ToLowerInvariant().Replace('\u2019', '\''), @"[^\p{L}\p{N}' -]+", " ");
        w = Regex.Replace(w, @"\b(please|secretary|now|can you|could you|would you|will you|kindly)\b", " ");
        w = Regex.Replace(w, @"\b(mike|mic)\b", "microphone");
        return Regex.Replace(w, @"\s+", " ").Trim();
    }

    public static JsonObject? Read(string words)
    {
        var w = Normal(words);
        foreach (var (pattern, request) in Ways) if (Regex.Match(w, pattern) is { Success: true } m && request(m) is { } r && (string?)r["LowerHandOf"] != "my") return r;
        return null;
    }

    // THE MICROPHONE, TOLD TO ANYBODY (N-108, 2026-12-31: "Paul, turn the microphone on", "Pete, open my mic", "turn on panos mic in the meeting room" were not understood, or taken for a place): "On", "Off",
    // or null when the words are not about switching it. The name spoken to, whose microphone it is and where are not needed: a person has one, its own.
    public static string? Microphone(string words)
    {
        var w = Normal(words);
        w = Regex.Replace(w, @"^(?!mute\b|unmute\b|silence\b|switch\b|turn\b|put\b|set\b|open\b|close\b|start\b|stop\b|enable\b|disable\b|activate\b|microphone\b)\S+ ", "");
        w = Regex.Replace(w, @" in (?:the )?(?:mmm )?(?:meeting|room|meeting room)$", "");
        const string Its = @"(?:(?:\S+ )?microphone)";
        if (Regex.IsMatch(w, $@"^(?:unmute(?: me| {Its})?|(?:switch|turn|put|set) {Its} (?:back )?on|(?:switch|turn|put|set) (?:back )?on {Its}|{Its} on|(?:open|start|enable|activate) {Its})$")) return "On";
        return Regex.IsMatch(w, $@"^(?:mute(?: me| {Its})?|silence (?:me|{Its})|(?:switch|turn|put|set|shut) {Its} off|(?:switch|turn|put|set|shut) off {Its}|{Its} off|(?:close|stop|disable) {Its})$") ? "Off" : null;
    }

    // THE SUMMARY THERE IS, READ, WRITTEN OR TRANSLATED (2027-01-01): "read the summary to me in French", "voice the summary in German", "write the summary in Japanese", "the summary in Italian, aloud".
    // Language: its code, the word said when it is none of these, null when none is said. Null: the words do not ask for it.
    public static readonly IReadOnlyDictionary<string, string> Languages = new Dictionary<string, string>
    { ["english"] = "en", ["greek"] = "el", ["french"] = "fr", ["german"] = "de", ["spanish"] = "es", ["portuguese"] = "pt", ["italian"] = "it", ["japanese"] = "ja", ["chinese"] = "zh" };
    public static (string? Language, string Form)? Again(string words)
    {
        const string How = @"out loud|aloud|by voice|in voice|in writing|in text|again|once more|back";
        var q = Regex.Match(Normal(words), $@"^(?:i (?:want|would like) (?:you )?to )?(?:(?<verb>read|voice|speak|say|play|hear|write|show|display|see|give|translate|put|repeat)(?: (?:me|us|out|{How}))* )?(?:the|this|that|your|our) summary(?: (?:(?:to|for) (?:me|us)|(?<how>{How})|(?:in|into|to) (?<lang>(?!voice|writing|text)\p{{L}}+)))*$");
        if (!q.Success || !q.Groups["verb"].Success && !q.Groups["lang"].Success || q.Groups["verb"].Value is "give" && !q.Groups["lang"].Success) return null;
        var hows = q.Groups["how"].Captures.Select(c => c.Value).ToList();
        var spoken = !hows.Any(h => h is "in writing" or "in text") && (q.Groups["verb"].Value is "read" or "voice" or "speak" or "say" or "play" or "hear" || Regex.IsMatch(Normal(words), @"\b(?:out loud|aloud|by voice|in voice)\b"));
        var said = q.Groups["lang"].Success ? q.Groups["lang"].Value : null;
        return (said is null ? null : Languages.GetValueOrDefault(said, said), spoken ? "spoken" : "written");
    }
    // The words are about the summary there is, and do not ask to make one.
    public static bool SpeaksOfTheSummary(string words) => Regex.IsMatch(Normal(words), @"\b(?:the|this|that|your|our) summary\b") && !Regex.IsMatch(Normal(words), @"\b(?:make|start|begin|prepare|create|new|another)\b");

    // "Let Paul share their screen", "allow Paul to share", "stop Paul sharing": the name said, and whether it is let. Null when the words ask neither.
    public static (string Name, bool Grant)? Sharing(string words)
    {
        var w = Normal(words);
        var let = Regex.Match(w, @"\b(?:let|allow|permit) (.+?) (?:to )?(?:share|show)(?: (?:their|his|her|a|the))?(?: (?:screen|window|slides))?$");
        if (let.Success) return (let.Groups[1].Value, true);
        var may = Regex.Match(w, @"^(\S+) (?:may|can) (?:share|show)(?: (?:their|his|her|a|the))?(?: (?:screen|window|slides))?$");
        if (may.Success && may.Groups[1].Value is not ("i" or "you")) return (may.Groups[1].Value, true);
        var stop = Regex.Match(w, @"\bstop (.+?)(?:'s)? (?:from )?(?:sharing|showing)(?: (?:(?:their|his|her|the) )?(?:screen|window|slides))?$");
        return stop.Success && stop.Groups[1].Value is not ("the" or "my") ? (stop.Groups[1].Value, false) : null;
    }
}
