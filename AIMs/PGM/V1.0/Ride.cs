using System;
using System.Linq;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Mpai.Pgm;

// WHAT IS FOR THE AUTONOMOUS MOTION SUBSYSTEM (PGM-HCI, 2026-12-28): a ride request - where to go, which route, stop, wait, go on - is not planned by Human-CAV Interaction. It is a
// message to the AMS carrying the passenger's words, sent at once: an order of the passenger needs no read-back. Interpretation in Context knows it by these words, Planning makes it a
// Workflow of one step, Read-back & Acceptance accepts it, Execution sends it.
public static class Ride
{
    public const string Mark = "To the AMS: ";
    public const string ProcessSetting = "Translation.MotionProcess";

    private static readonly Regex Asked = new(
        @"^\s*((cav|car|taxi)\s*[,:]?\s+)?(please\s+)?(" +
        @"(take|drive|bring)\s+(me|us)\b.+|(i\s+(want|would\s+like)\s+to\s+)?(go|drive)\s+to\b.+|" +
        @"(stop|wait|pause|resume|carry\s+on|go\s+on|continue)(\s+(here|the\s+(car|ride)|please))?[\s.!]*|" +
        // A CHOICE OF ROUTE, however it is said (2026-12-29: "take the quicker one" was answered "I will consider the alternative route" and the taxi stood still)
        @"((i('ll|\s+will|\s+want(\s+to)?|\s+would\s+like(\s+to)?)\s+|let'?s\s+)?((take|choose|drive|use|go\s+(with|by|on))\s+)?)?" +
        @"(the\s+)?(first|second|third|other|quicker|quickest|faster|fastest|shorter|shortest|longer|(one|route|way)\s+with\s+(the\s+)?(fewer|fewest|more|most)\s+[\w\s]+?)" +
        @"(\s+(one|route|way))?([\s,]+please)?[\s.!]*)$", RegexOptions.IgnoreCase);

    public static bool Is(string sentence) => Asked.IsMatch(sentence);

    public static JsonObject Goal(string words, PgmAim.Session session) => new()
    {
        ["GoalID"] = PgmAim.NewId("goal"), ["DescrMetadata"] = Mark + words,
        ["Objectives"] = new JsonArray(new JsonObject { ["ObjectiveID"] = "O1", ["Description"] = "tell the Autonomous Motion Subsystem what the passenger asks" })
    };

    // The Workflow that sends the words to the Process.
    public static string Wdl(string process, string words) => $"perform (MMM-PAT-V3.0) MM-Send Nil \"{words.Replace('"', '\'').Replace('\n', ' ')}\" To \"{process}\"";

    // Whether a Workflow does nothing but send messages to the Process.
    public static bool OnlyTells(string wdl, string process) =>
        wdl.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) is { Length: > 0 } lines
        && lines.All(l => l.StartsWith("perform (MMM-PAT-V3.0) MM-Send ", StringComparison.Ordinal) && l.EndsWith($"To \"{process}\"", StringComparison.Ordinal));
}
