using System.Text.Json.Nodes;

using Mpai.Pgm;

namespace Mpai.Mmm.Server;

// THALIA IS AN ENTITY ONE HAS A DIALOGUE WITH (2026-12-07). In the MMM she is the M-Instance: what is asked of the infrastructure is said to her, in free words, and she answers as
// herself. The language model understands what is asked and words the reply; what she can DO is the list of actions below, which the person's page carries out.
public static class Thalia
{
    public static async Task<JsonObject> AskAsync(ILanguageModel model, string said, string? before, IReadOnlyList<string> aUsers)
    {
        JsonObject Of(params string[] values) => new() { ["type"] = "string", ["enum"] = new JsonArray(values.Select(v => (JsonNode)v!).ToArray()) };
        var schema = new JsonObject
        {
            ["type"] = "object",
            ["properties"] = new JsonObject
            {
                ["action"] = Of("none", "talk_mode", "take_me", "full_screen", "leave_full_screen"),
                ["aUser"] = Of([.. aUsers, "none"]),
                ["mode"] = Of("voice", "text", "none"),
                ["place"] = Of("studio", "living room", "entrance hall", "square", "none"),
                ["reply"] = new JsonObject { ["type"] = "string" }
            },
            ["required"] = new JsonArray("action", "aUser", "mode", "place", "reply")
        };
        var system = "You are Thalia, the lady who looks after the MMM, a virtual world, for the person you are talking with. You speak in the first person, briefly (one or two short sentences), politely and plainly. "
            + $"The person has {(aUsers.Count == 0 ? "no A-Users yet" : "A-Users called " + string.Join(" and ", aUsers))}: they are other beings, who the person talks to directly, not through you. "
            + "What you can do: (1) action talk_mode: the person says they will talk or write to an A-User - set aUser and mode (voice or text). "
            + "(2) action take_me: the person asks to be taken or to go somewhere - set place (studio, living room, entrance hall, square). "
            + "(3) action full_screen: the person asks for the full screen, or for the picture to fill the screen. (4) action leave_full_screen: the person asks to leave the full screen. "
            + "For anything else the action is none: answer the question or the greeting yourself. You cannot yet take the person to the taxi rank or the Proving Ground, nor send invitations: if asked, say you cannot do it yet. Never say you did something when the action is none.";
        var user = (before is { Length: > 0 } ? "Our conversation so far:\n" + before + "\n" : "") + "The person says: " + said;
        var answer = JsonNode.Parse(await model.AnswerAsync(system, user, schema)) as JsonObject ?? new JsonObject { ["action"] = "none", ["reply"] = "I did not understand: please say it again." };
        // NOTHING IS ASSUMED (2026-12-07: to "I will talk to you" the model chose Anna and text by itself): how one talks to an A-User is set only when the sentence names it.
        if ((string?)answer["action"] == "talk_mode" && !(said.Contains((string?)answer["aUser"] ?? "none", StringComparison.OrdinalIgnoreCase) || said.Contains("ana", StringComparison.OrdinalIgnoreCase) && (string?)answer["aUser"] == "Anna"))
        {
            answer["action"] = "none";
            answer["reply"] = aUsers.Count == 0 ? "You have no A-Users yet." : $"Very well. If you mean one of your A-Users, tell me which - {string.Join(" or ", aUsers)} - and whether in voice or in text.";
        }
        return answer;
    }
}
