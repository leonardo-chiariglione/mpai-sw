using System.Text.Json.Nodes;

using Mpai.Pgm;

namespace Mpai.Mmm.Server;

// THALIA IS AN ENTITY ONE HAS A DIALOGUE WITH (2026-12-07). In the MMM she is the M-Instance: what is asked of the infrastructure is said to her, in free words, and she answers as
// herself. The language model understands what is asked and words the reply; what she can DO is the list of actions below, which the person's page carries out.
public static class Thalia
{
    // WHAT THALIA KNOWS (2027-01-01: asked when the next show starts, Thalia answered "tomorrow evening, Olga": nothing was scheduled, and Olga is an A-User of the person). The language model says what the
    // question is about; the answer is the MMM's, here. What is about none of these is not known, and that is said (W40).
    public const string Greeting = "greeting", Unknown = "something_else";
    public static IReadOnlyDictionary<string, (string About, string Answer)> Facts(JsonObject world, bool showRunning, IReadOnlyList<string> aUsers, string? person, DateTime now)
    {
        static string And(IReadOnlyList<string> a) => a.Count < 2 ? string.Concat(a) : string.Join(", ", a.Take(a.Count - 1)) + " and " + a[^1];
        static string The(string name) => name.StartsWith("the ", StringComparison.OrdinalIgnoreCase) ? name : name == "MPAI" ? "the MPAI building" : "the " + name;
        var places = new List<string?> { (string?)world["square"]?["name"] }
            .Concat((world["buildings"] as JsonArray ?? []).OfType<JsonObject>().Where(b => (bool?)b["home"] != true).Select(b => (string?)b["name"]))
            .Append((string?)world["city"]?["taxiRank"]?["name"]).Concat((world["environments"] as JsonArray ?? []).Select(e => (string?)e?["name"])).OfType<string>().Select(The).ToList();
        return new Dictionary<string, (string, string)>
        {
            ["shows"] = ("the show or event of the Theatre: what it is, when it starts, the timetable, tickets, performers", Mpai.Mmm.Client.Spatial.Events(showRunning) + " There is no timetable: it starts when somebody in the Theatre asks for it."),
            ["places"] = ("which places, buildings or things to visit there are in this world", $"These are the places you can visit: {And(places)}. Say, for example: Thalia, take me to the theatre."),
            ["mall"] = ("the shop, the mall, shopping, glasses", "In the MMM mall there is an eyewear shop, where Anna sells sunglasses. Say: Thalia, take me to the mall."),
            ["cars"] = ("taxis, cars, a CAV, driving, a ride", "For a taxi, say: Thalia, take me to the taxi rank. To call your own CAV, say: CAV, come here."),
            ["meetings"] = ("meetings: how to hold or join one", "To create a meeting, say: Thalia, create a meeting. To go to one you are invited to, say: Thalia, take me to the meeting."),
            ["list_of_a_users"] = ("the person's A-Users: who they are, how to speak to them", aUsers.Count == 0 ? "You have no A-Users yet." : $"Your A-User{(aUsers.Count > 1 ? "s are" : " is")} {And(aUsers)}. Begin with the name, for example: {aUsers[0]}, come here."),
            ["help"] = ("the word help; what Thalia can do for the person", "I can take you to a place, start and stop the show, create a meeting, and fill the screen. Say, for example: Thalia, take me to the theatre."),
            ["thalia_herself"] = ("who or what you, Thalia, are; whether you are human", "I am Thalia, and I look after the MMM for you. I am a virtual assistant, not a human."),
            ["name_of_the_person"] = ("the person asks for their own name", person is { Length: > 0 } ? $"In the MMM your name is {person}." : "I do not know your name."),
            ["clock"] = ("what time it is now, what day it is today", string.Create(System.Globalization.CultureInfo.InvariantCulture, $"Where the MMM runs it is {now:HH:mm} on {now:dddd, d MMMM yyyy}."))
        };
    }

    public static async Task<JsonObject> AskAsync(ILanguageModel model, string said, string? before, IReadOnlyList<string> aUsers, IReadOnlyDictionary<string, (string About, string Answer)> facts)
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
                ["about"] = Of([.. facts.Keys, Greeting, Unknown]),
                ["reply"] = new JsonObject { ["type"] = "string" }
            },
            ["required"] = new JsonArray("action", "aUser", "mode", "place", "about", "reply")
        };
        var system = "You are Thalia, the lady who looks after the MMM, a virtual world, for the person you are talking with. You speak in the first person, briefly (one or two short sentences), politely and plainly. "
            + $"The person has {(aUsers.Count == 0 ? "no A-Users yet" : "A-Users called " + string.Join(" and ", aUsers))}: they are other beings, who the person talks to directly, not through you. "
            + "What you can do: (1) action talk_mode: the person says they will talk or write to an A-User - set aUser and mode (voice or text). "
            + "(2) action take_me: the person asks to be taken or to go somewhere - set place (studio, living room, entrance hall, square). "
            + "(3) action full_screen: the person asks for the full screen, or for the picture to fill the screen. (4) action leave_full_screen: the person asks to leave the full screen. "
            + "For anything else the action is none. Always set about, what the person's words are about: "
            + string.Join("; ", facts.Select(f => $"{f.Key} = {f.Value.About}")) + $"; {Greeting} = only a greeting, thanks, a goodbye or a kind word, with no question about the world; "
            + $"{Unknown} = anything else: people and where they are, the news, the weather, sport, history, opinions, prices, other facts. When in doubt, {Unknown}. Examples: 'who are you?' is thalia_herself; 'who am I?' and 'what is my name?' are name_of_the_person; 'who are my A-Users?' is list_of_a_users; 'help' is help; 'is there a show?' is shows with action none; 'bye' is greeting; 'where is John?' is something_else. "
            + "The reply is used only for a greeting: one short kind sentence, with no fact, no name and no promise.";
        var user = (before is { Length: > 0 } ? "Our conversation so far:\n" + before + "\n" : "") + "The person says: " + said;
        var answer = JsonNode.Parse(await model.AnswerAsync(system, user, schema)) as JsonObject ?? new JsonObject { ["action"] = "none", ["reply"] = "I did not understand: please say it again." };
        // NOTHING IS ASSUMED (2026-12-07: to "I will talk to you" the model chose Anna and text by itself): how one talks to an A-User is set only when the sentence names it.
        // ...nor is a sentence about talking that does not speak of it ("is there a show tonight?")
        if ((string?)answer["action"] == "talk_mode" && !System.Text.RegularExpressions.Regex.IsMatch(said, @"\b(talk|speak|write|chat|answer|voice|text|writing)\w*\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase)) answer["action"] = "none";
        if ((string?)answer["action"] == "talk_mode" && !(said.Contains((string?)answer["aUser"] ?? "none", StringComparison.OrdinalIgnoreCase) || said.Contains("ana", StringComparison.OrdinalIgnoreCase) && (string?)answer["aUser"] == "Anna"))
        {
            answer["action"] = "none";
            answer["reply"] = aUsers.Count == 0 ? "You have no A-Users yet." : $"Very well. If you mean one of your A-Users, tell me which - {string.Join(" or ", aUsers)} - and whether in voice or in text.";
        }
        if ((string?)answer["action"] is "none" or null && !((string?)answer["reply"] ?? "").StartsWith("Very well. If you mean", StringComparison.Ordinal)) answer["reply"] = Answered((string?)answer["about"], (string?)answer["reply"], aUsers, facts);
        return answer;
    }

    // What is said back: the fact; for a greeting the model's own words, when they say nothing but that; otherwise that it is not known.
    public static string Answered(string? about, string? reply, IReadOnlyList<string> aUsers, IReadOnlyDictionary<string, (string About, string Answer)> facts)
    {
        if (about is not null && facts.TryGetValue(about, out var fact)) return fact.Answer;
        if (about != Greeting) return "I do not know that. You can ask me about the shows, the places of the MMM, the mall, cars and taxis, meetings, your A-Users, and what I can do.";
        var kind = (reply ?? "").Trim();
        var more = kind.Length is 0 or > 120 || System.Text.RegularExpressions.Regex.IsMatch(kind, @"\d|\b(today|tonight|tomorrow|yesterday|(?<!good )(?:morning|afternoon|evening)|scheduled|next|soon|will|there (?:is|are))\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase)
            || aUsers.Any(a => kind.Contains(a, StringComparison.OrdinalIgnoreCase));
        return more ? "I am here. What can I do for you?" : kind;
    }
}
