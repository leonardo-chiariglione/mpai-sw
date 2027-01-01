using System.Text.Json.Nodes;

using Mpai.Pgm;

namespace Mpai.Mmm.Server;

// WHAT IS SAID TO PETE IS UNDERSTOOD, NOT MATCHED (2026-12-10, the user: "a flexible world, where a response is obtained by saying Somebody, ... where ... should not be pre-cooked phrases
// but are decently understood"; "Pete leave the building and go where Leo is" was taken as the name of a place). The language model turns the sentence into the steps Pete takes, in order;
// the person's page performs them. The names of the places and of the others come from the world as it is now.
public static class Pete
{
    // THE SHOW IS STARTED AND STOPPED AT ONCE (2027-01-01: "start the show" waited for the language model, 3 to 7 s, and 19 s when the model had to be loaded): these ways of saying it are read by rule, here
    // on the server, for whoever says it. What they do not read - more than one thing asked, a no, a question, other words - goes to the language model as before.
    private const string TheShow = @"(?:(?:the|this|that|our|a) )?(?:show|performance|spectacle|play)", Go = @"(?:start|begin|commence)", End = @"(?:stop|end|finish|interrupt)";
    private static readonly string Lead = @"^(?:(?:please|ok|okay|now|so|well|yes|right|then|(?:can|could|will|would) (?:you|we)|i (?:want|would like|wish) (?:you )?to|i'd like (?:you )?to|let's|let us|we can|you can|you may|we may) )*";
    private static readonly string Tail = @"(?: (?:now|please|then|at once|right now|again|immediately|for (?:me|us)))*$";
    public static string? ShowAsked(string said)
    {
        var w = System.Text.RegularExpressions.Regex.Replace(said.ToLowerInvariant().Replace('\u2019', '\''), @"[^\p{L}\p{N}']+", " ").Trim();
        bool Is(string pattern) => System.Text.RegularExpressions.Regex.IsMatch(w, pattern);
        if (Is($"{Lead}{Go}(?: with)? {TheShow}{Tail}") || Is($"{Lead}(?:let|have) {TheShow} {Go}{Tail}") || Is($"{Lead}{TheShow} (?:can|may|should|must|is to) {Go}{Tail}")
            || Is($"{Lead}i (?:want|would like) {TheShow} to {Go}{Tail}") || Is(@"^(?:i am|i'm|we are|we're) ready for (?:the|this|our) (?:show|performance)" + Tail)) return "start_show";
        return Is($"{Lead}{End} {TheShow}{Tail}") || Is($"{Lead}(?:let|have) {TheShow} {End}{Tail}") || Is($"{Lead}i (?:want|would like) {TheShow} to {End}{Tail}") ? "stop_show" : null;
    }

    public static async Task<JsonObject> UnderstandAsync(ILanguageModel model, string said, IReadOnlyList<string> places, IReadOnlyList<string> others, string home = "")
    {
        if (ShowAsked(said) is { } show) return new JsonObject { ["steps"] = new JsonArray(new JsonObject { ["do"] = show, ["target"] = "" }) };
        var schema = new JsonObject
        {
            ["type"] = "object",
            ["properties"] = new JsonObject
            {
                ["steps"] = new JsonObject
                {
                    ["type"] = "array",
                    ["maxItems"] = 5,
                    ["items"] = new JsonObject
                    {
                        ["type"] = "object",
                        ["properties"] = new JsonObject
                        {
                            ["do"] = new JsonObject { ["type"] = "string", ["enum"] = new JsonArray("go_to_place", "go_outside", "go_to_someone", "sit", "stand_up", "create_meeting", "call_cav", "board_cav", "leave_body", "return_body", "full_screen", "leave_full_screen", "start_show", "stop_show", "cannot") },
                            ["target"] = new JsonObject { ["type"] = "string" }
                        },
                        ["required"] = new JsonArray("do", "target")
                    }
                }
            },
            ["required"] = new JsonArray("steps")
        };
        var system = "A human tells Pete, who moves in a virtual world on the human's behalf, what to do. Turn the sentence into the steps Pete takes, in the order asked. The steps are: "
            + "go_to_place (target: the place, in the human's words); go_outside (leave the building Pete is in, with no other place named; target empty); "
            + "go_to_someone (go to, reach, join or find a person, or go where a person is; target: the person's name); sit (target empty); stand_up (target empty); create_meeting (target empty); leave_body (the human's Persona leaves its body and the human flies around as a free camera; target empty); return_body (ONLY when the words speak of the body: the human, out of the body, goes back into it; target empty); call_cav (call the human's own CAV, the car that takes the human for a ride, to the front of the human's home; target empty); board_cav (get on board, get into or board the human's own CAV; this one step calls it and goes to it; target empty); "
            + "full_screen (the picture fills the screen or the display; target empty); leave_full_screen (back from the full screen to the normal view; target empty); "
            + "start_show (the show of the Theatre is to start or begin now; target empty): 'start the show', 'let the show begin' or 'we are ready for the performance' is start_show, never go_outside; "
            + "stop_show (the show of the Theatre is to stop or end now; target empty): 'stop the show' or 'end the performance' is stop_show; "
            + "cannot (anything else; target: what was asked). One step for each thing asked: never add a step that was not asked. "
            + "Examples. 'head outside and then see Maria' is go_outside, go_to_someone Maria. 'get up and walk over to the kitchen' is stand_up, go_to_place kitchen. "
            + "'would you take yourself to the library' is go_to_place library. 'arrange a conference' is create_meeting. 'call my CAV' or 'bring my car round' is call_cav. 'out you go' is go_outside. 'leave your body' or 'let me fly' is leave_body; 'come back into your body' is return_body. "
            + "To return, to go back or to come back TO A PLACE is going to that place: 'return to my desk' is go_to_place desk, 'go back to the kitchen' is go_to_place kitchen; never return_body, which names the body. 'buy me a coffee' is cannot. 'go to the bus station' is go_to_place bus station: a named place is always go_to_place. "
            + "'go in front of my apartment' is the single step go_to_place in front of apartment, and 'wait outside the library' is go_to_place outside library: the words in front of and outside stay in the target. "
            + (home.Length > 0 ? $"The human's own home is {home}: 'my home', 'my villa' or 'my apartment' is go_to_place {home}. " : "")
            + (places.Count > 0 ? $"Places of this world: {string.Join(", ", places)}. " : "")
            + (others.Count > 0 ? $"Persons: {string.Join(", ", others)}." : "");
        var answer = JsonNode.Parse(await model.AnswerAsync(system, said, schema)) as JsonObject;
        return answer?["steps"] is JsonArray ? Meant(answer, said) : new JsonObject { ["steps"] = new JsonArray() };
    }

    // A STEP IS TAKEN ONLY WHEN THE WORDS SPEAK OF IT (2027-01-01, W31: "fly to the moon" called the CAV, "dance" looked for a seat): the language model, given words that are none of the steps, lists some of
    // them. What no word of the sentence speaks of is not done; when nothing is left, it cannot be done, and that is said.
    private static readonly Dictionary<string, string> Speaks = new()
    {
        ["sit"] = @"sit|sits|sitting|seat|seated|chair|armchair|sofa|couch|bench|desk|table|settle|comfortable|rest",
        ["stand_up"] = @"stand|standing|up|rise|feet",
        ["create_meeting"] = @"meeting|meetings|meet|conference|call|gathering|session|assembly",
        ["call_cav"] = @"cav|car|vehicle|automobile|ride|drive", ["board_cav"] = @"cav|car|vehicle|automobile|ride|drive|board|aboard",
        ["leave_body"] = @"body|let me fly|fly (?:around|about|over|free|freely)|camera|ghost", ["return_body"] = @"body",
        ["full_screen"] = @"screen|display|monitor|view|picture", ["leave_full_screen"] = @"screen|display|monitor|view|picture|window",
        ["start_show"] = @"show|performance|play|concert|curtain|begin|spectacle", ["stop_show"] = @"show|performance|play|concert|curtain|spectacle"
    };
    public static JsonObject Meant(JsonObject answer, string said)
    {
        var all = answer["steps"]!.AsArray().OfType<JsonObject>().Select(s => (JsonObject)s.DeepClone()).ToList();
        var kept = all.Where(s => (string?)s["do"] is { } what && what != "cannot" && (!Speaks.TryGetValue(what, out var words) || System.Text.RegularExpressions.Regex.IsMatch(said, $@"\b(?:{words})\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase))).ToList();
        if (kept.Count < all.Count && kept.Count == 0) kept.Add(new JsonObject { ["do"] = "cannot", ["target"] = said });
        return new JsonObject { ["steps"] = new JsonArray(kept.ToArray<JsonNode?>()) };
    }
}
