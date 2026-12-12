using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace Mpai.Pgm;

// AN ORDER AS A GOAL (PGM-AUA 4.4, Translation). Basic Knowledge asks the language model one thing, what each clause of the sentence asks, and writes the Goal (MMC-GOA) of what
// was asked. The model cannot add a step nor reword the order. The places are not named here: ?frontDoor and ?home are those of the State Planning reads.
public static class OrderGoal
{
    private static readonly string[] Steps = ["stand_outside", "ring_bell", "wait_for_door", "tell_identity_if_asked", "open_door", "ask_who", "report_visitor", "greet_visitor", "other"];

    public sealed record Order(JsonObject Goal, bool OnBell, bool EveryTime, IReadOnlyList<string> Asked);

    // True for the words that accept, false for those that refuse, null for anything else (a new order).
    public static bool? Answer(string said)
    {
        var t = said.Trim().TrimEnd('.', '!').ToLowerInvariant();
        if (Regex.IsMatch(t, @"^(yes|yes please|yes do|yes do it|do it|ok|okay|go ahead|proceed|please do|sure|oui|oui merci|d'accord|bien sûr|vas-y|ja|ja bitte|klar|sí|si|claro|vale|adelante|sim|claro que sim|pode|sì|certo|va bene|certamente)$")) return true;
        if (Regex.IsMatch(t, @"^(no|no thanks|no thank you|do not|don't|don't do it|do not do it|not now|non|non merci|pas maintenant|nein|nein danke|nicht jetzt|não|nao|agora não|no gracias|ahora no|no grazie|non adesso)$")) return false;
        return null;
    }

    // Null when the order is not made of these steps: Basic Knowledge then answers it as any other command.
    public static async Task<Order?> Of(ILanguageModel model, string order, PgmAim.Session session)
    {
        var parts = Regex.Split(order, @"[,;.!]+|\b(?:and|then|et|puis|ensuite|und|dann|y|luego|e|poi|depois)\b", RegexOptions.IgnoreCase).Select(p => p.Trim()).Where(p => p.Length > 0).Take(8).ToList();
        if (parts.Count == 0) return null;
        var labels = new JsonArray(Steps.Concat(["wait_for_bell", "only_a_condition"]).Select(l => (JsonNode)l).ToArray());
        var properties = new JsonObject();
        for (var i = 0; i < parts.Count; i++) properties[$"part{i + 1}"] = new JsonObject { ["type"] = "string", ["enum"] = labels.DeepClone() };
        var schema = new JsonObject { ["type"] = "object", ["properties"] = properties, ["required"] = new JsonArray(properties.Select(p => (JsonNode)p.Key).ToArray()) };
        const string system = "A User gives an order to another User who serves it, in their apartment. The order is given to you whole and then in parts. For each part, say what it asks: "
            + "stand_outside: leave the apartment, go out, stand or wait in front of the entrance door; "
            + "ring_bell: ring or press the doorbell; "
            + "wait_for_door: wait until the door OPENS (only when the part speaks of the door opening); "
            + "tell_identity_if_asked: say YOUR OWN name to somebody (the part says 'your identity', 'your name' or 'who you are'); "
            + "open_door: open the door, answer the door, let somebody in; "
            + "ask_who: ask or find out who the visitor is; "
            + "report_visitor: tell ME, who gives the order, something about the visitor (the part says 'tell me' or 'let me know': 'tell me its name' is report_visitor); "
            + "greet_visitor: say a greeting or a welcome to the visitor (hello, hi, welcome, good morning, bonjour, ciao ...); "
            + "wait_for_bell: when or if the bell rings, somebody rings or somebody comes; "
            + "only_a_condition: a part that asks nothing by itself, such as 'if you are asked' or 'if they want it'; "
            + "other: anything that is none of these (cooking, singing, fetching, any other task). "
            + "Examples of parts: 'wait by the doorstep' is stand_outside; 'step outside' is stand_outside; 'if there is a ring at the door answer it' is wait_for_bell; "
            + "'once it opens' is wait_for_door; 'stay there' is stand_outside; 'tell me his name' is report_visitor; 'give your name' is tell_identity_if_asked; 'say welcome' is greet_visitor; 'greet him' is greet_visitor; 'make me a coffee' is other; 'water the plants' is other.";
        var user = $"The order: {order}\n" + string.Join("\n", parts.Select((p, i) => $"part{i + 1}: {p}"));
        List<string> said;
        try
        {
            var answer = JsonNode.Parse(await model.AnswerAsync(system, user, schema)) as JsonObject;
            said = Enumerable.Range(1, parts.Count).Select(i => (string?)answer?[$"part{i}"] ?? "other").ToList();
        }
        catch (Exception e) { Console.WriteLine($"Basic Knowledge: the order was not turned into a Goal: {e.Message}"); return null; }
        // WHO IS MEANT AND WHAT IS WAITED FOR, from the grammar of the part itself: "tell me its identity" is about another, told to the human (own identity needs "you" or "your");
        // waiting for the door is waiting for it to open ("wait there" is staying outside).
        for (var i = 0; i < said.Count; i++)
        {
            var part = " " + parts[i].ToLowerInvariant() + " ";
            if (said[i] == "tell_identity_if_asked" && !Regex.IsMatch(part, @"\byou(r|rs)?\b")) said[i] = "report_visitor";
            // a greeting is known by its words (any language of the list), whatever the model made of it
            if (said[i] != "report_visitor" && Greeting(parts[i]) is not null) said[i] = "greet_visitor";
            if (said[i] == "wait_for_door" && !Regex.IsMatch(part, @"\bopen")) said[i] = "stand_outside";
            // going out is only for a part that speaks of out or of the door: the model took "sing me a song" for it, and an A-User never does what was not ordered
            if (said[i] == "stand_outside" && !Regex.IsMatch(part, @"\b(out|outside|leave|exit|door|doorstep|entrance|there|porte|dehors|sors|sortir|quitte|quitter|devant|entrée|tür|raus|hinaus|verlasse|verlassen|vor|eingang|puerta|salir|sal|fuera|frente|entrada|sair|sai|fora|frente|porta|uscire|esci|fuori|davanti|ingresso)\b")) said[i] = "other";
        }
        var steps = said.Where(l => l is not ("wait_for_bell" or "only_a_condition")).Distinct().ToList();
        if (steps.Count == 0 || steps.Any(l => l == "other" || !Steps.Contains(l))) return null;
        var onBell = said.Contains("wait_for_bell");
        var everyTime = onBell && Regex.IsMatch(order, @"\b(whenever|every time)\b", RegexOptions.IgnoreCase);
        var greeting = parts.Select(Greeting).FirstOrDefault(g => g is not null) ?? "Hello.";
        return new Order(GoalOf(steps, onBell, everyTime, session, greeting), onBell, everyTime, steps);
    }

    // THE WORDS OF A GREETING OR A WELCOME, in the languages the voices speak (en, fr, de, es, pt, it): what the order says is what is said, with a capital and a full stop.
    private static readonly Regex Greetings = new(
        @"\b(welcome home|welcome|hello|hullo|hi there|hi|hey there|hey|howdy|greetings|good morning|good afternoon|good evening|good day|how do you do|nice to meet you|pleased to meet you|"
        + @"bonjour|bonsoir|salut|bienvenue|coucou|"
        + @"hallo|willkommen|guten tag|guten morgen|guten abend|servus|"
        + @"hola|bienvenid[oa]s?|buenos d[ií]as|buenas tardes|buenas noches|"
        + @"ol[aá]|bem[- ]vind[oa]s?|bom dia|boa tarde|boa noite|"
        + @"ciao|salve|benvenut[oa]|buongiorno|buonasera)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    // The greeting a part of an order asks to say ("say welcome" -> "Welcome."); a part that only says "greet him" gets "Hello."; null when it is none.
    public static string? Greeting(string part)
    {
        if (Greetings.Match(part) is { Success: true } hit) return char.ToUpperInvariant(hit.Value[0]) + hit.Value[1..].ToLowerInvariant() + ".";
        return Regex.IsMatch(part, @"\bgreet(s|ing)?\b", RegexOptions.IgnoreCase) ? "Hello." : null;
    }

    private const string Mmm = "https://ontologies.mpai.community/MMM4/V3.0/mmm#";
    private static JsonObject Item(string type) => new() { ["Type"] = Mmm + type };
    private static JsonObject State(string relation, string @object) => new() { ["Subject"] = "?me", ["Relation"] = Mmm + relation, ["Object"] = @object };
    private static JsonObject Knows(JsonObject who, JsonObject about) => new() { ["Who"] = who, ["About"] = about, ["What"] = Mmm + "identity" };
    private static JsonObject Event(string id, string action, JsonObject item) => new()
    {
        ["Header"] = "MMM-BEV-V3.0", ["BasicEventID"] = id,
        ["APA1"] = new JsonObject { ["Kind"] = "Either", ["Action"] = action, ["Item"] = item }
    };

    private static JsonObject GoalOf(IReadOnlyList<string> steps, bool onBell, bool everyTime, PgmAim.Session session, string greeting)
    {
        var objectives = new JsonArray();
        var last = "";
        JsonObject Add(string description)
        {
            var o = new JsonObject { ["ObjectiveID"] = $"O{objectives.Count + 1}", ["Description"] = description };
            if (last.Length > 0) o["After"] = new JsonArray((JsonNode)last);
            last = (string)o["ObjectiveID"]!;
            objectives.Add(o);
            return o;
        }
        foreach (var step in steps)
            switch (step)
            {
                case "stand_outside": Add("be outside, in front of the front door")["States"] = new JsonArray(State("outsideOf", "?home"), State("inFrontOf", "?frontDoor")); break;
                case "ring_bell": Add("ring the bell")["Happens"] = new JsonObject { ["Action"] = "MM-Add", ["Item"] = Item("DoorbellSound") }; break;
                case "wait_for_door": Add("wait for the door to open")["Await"] = Event("door-opened", "Property Change", new JsonObject { ["ID"] = "?frontDoor" }); break;
                case "tell_identity_if_asked":
                    var asked = Add("say who I am if I am asked");
                    asked["If"] = Event("asked", "MM-Add", Item("IdentityQuestion"));
                    asked["Knows"] = Knows(new JsonObject { ["Label"] = "Asker" }, new JsonObject { ["Label"] = "?me" });
                    break;
                case "open_door": Add("open the door")["States"] = new JsonArray(new JsonObject { ["Subject"] = "?frontDoor", ["Relation"] = Mmm + "openState", ["Object"] = "Open" }); break;
                case "ask_who": Add("ask the visitor who it is")["Knows"] = Knows(new JsonObject { ["Label"] = "?me" }, new JsonObject { ["Label"] = "Visitor" }); break;
                case "greet_visitor": Add("greet the visitor")["Says"] = new JsonObject { ["Words"] = greeting, ["To"] = new JsonObject { ["Label"] = "Visitor" } }; break;
                case "report_visitor": Add("tell you who it is")["Knows"] = Knows(new JsonObject { ["Label"] = "H-User" }, new JsonObject { ["Label"] = "Visitor" }); break;
            }
        if (onBell && objectives.Count > 0)
        {
            var first = (JsonObject)objectives[0]!;
            first["When"] = Event("bell", "MM-Add", Item("DoorbellSound"));
            first["Persistence"] = everyTime ? "Always" : "Once";
        }
        var goal = new JsonObject { ["Header"] = "MMC-GOA-V2.5" };
        session.Stamp(goal);
        goal["GoalID"] = PgmAim.NewId("goa"); goal["GoalTime"] = PgmAim.Time();
        goal["Provenance"] = new JsonObject { ["Source"] = "human_command" };
        goal["Objectives"] = objectives;
        return goal;
    }

    // THE READ-BACK: what the A-User will do, said to its human before it is accepted.
    public static string ReadBack(Order order)
    {
        var parts = order.Asked.Select(s => s switch
        {
            "stand_outside" => "go out, close the door behind me and stand in front of it",
            "ring_bell" => "ring the bell",
            "wait_for_door" => "wait for the door to open",
            "tell_identity_if_asked" => "say who I am if I am asked",
            "open_door" => "open the door",
            "ask_who" => "ask the visitor who it is",
            "report_visitor" => "tell you who it is",
            "greet_visitor" => "greet the visitor",
            _ => s
        }).ToList();
        var all = parts.Count == 1 ? parts[0] : string.Join(", ", parts[..^1]) + " and " + parts[^1];
        return order.OnBell ? $"{(order.EveryTime ? "Every time" : "When")} the bell rings, I will {all}. Shall I?" : $"I will {all}. Shall I?";
    }
}
