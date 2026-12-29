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
    private static readonly string[] Steps = ["stand_outside", "go_to_door", "ring_bell", "wait_for_door", "tell_identity_if_asked", "open_door", "ask_who", "report_visitor", "greet_visitor", "keep_company", "other"];

    // Language: that of the order (OrderVocabulary.LanguageOf), in which the A-User answers. Greeting: the words of the greeting, when one is asked.
    public sealed record Order(JsonObject Goal, bool OnBell, bool EveryTime, IReadOnlyList<string> Asked, string Language = "en", string Greeting = "Hello.");

    // True for the words that accept, false for those that refuse, null for anything else (a new order).
    public static bool? Answer(string said)
    {
        var t = said.Trim().TrimEnd('.', '!').ToLowerInvariant();
        if (OrderVocabulary.Is("Yes", t)) return true;
        if (OrderVocabulary.Is("No", t)) return false;
        return null;
    }

    // Whether the sentence asks the one it is said to to DO something (an instruction or a request), as against a question, a statement or a greeting. Translation and Basic Knowledge ask the same.
    public static async Task<bool> IsInstructionAsync(ILanguageModel model, string sentence)
    {
        var schema = new JsonObject { ["type"] = "object", ["properties"] = new JsonObject { ["instruction"] = new JsonObject { ["type"] = "boolean" } }, ["required"] = new JsonArray("instruction") };
        const string system = "A User says something to another User who serves it. Say whether the sentence asks the other User to DO something (an order, an instruction, a request for an action) "
            + "or not (a question, a statement, a greeting, thanks). 'where are you' and 'hello' are not; 'go to the kitchen', 'bring me a glass' and 'please close the window' are. "
            + "What the speaker says they want or need done ('I want to ...', 'I need to ...') is a request too.";
        try { return JsonNode.Parse(await model.AnswerAsync(system, "The sentence: " + sentence, schema)) is JsonObject a && a["instruction"]?.GetValue<bool>() == true; }
        catch (Exception e) { Console.WriteLine($"Could not tell whether the sentence is an order: {e.Message}"); return false; }
    }

    // Null when the order is not made of these steps: Basic Knowledge then answers it as any other command.
    public static async Task<Order?> Of(ILanguageModel model, string order, PgmAim.Session session)
    {
        // "GO AND OPEN THE DOOR" IS TO OPEN THE DOOR (2026-12-29: cut at "and", a bare "go" was a step of its own, and the whole order was lost): the going is part of what follows it.
        var whole = Regex.Replace(order, @"\b(go|come)\s+(and|then)\s+(?=\w)", "", RegexOptions.IgnoreCase);
        var parts = Regex.Split(whole, @"[,;.!]+|" + OrderVocabulary.Pattern("Joiners"), RegexOptions.IgnoreCase).Select(p => p.Trim()).Where(p => p.Length > 0).Take(8).ToList();
        if (parts.Count == 0) return null;
        var labels = new JsonArray(Steps.Concat(["wait_for_bell", "only_a_condition"]).Select(l => (JsonNode)l).ToArray());
        var properties = new JsonObject();
        for (var i = 0; i < parts.Count; i++) properties[$"part{i + 1}"] = new JsonObject { ["type"] = "string", ["enum"] = labels.DeepClone() };
        var schema = new JsonObject { ["type"] = "object", ["properties"] = properties, ["required"] = new JsonArray(properties.Select(p => (JsonNode)p.Key).ToArray()) };
        const string system = "A User gives an order to another User who serves it, in their apartment. The order is given to you whole and then in parts. For each part, say what it asks: "
            + "stand_outside: leave the apartment, go out, stand or wait in front of the entrance door; "
            + "go_to_door: walk up to the door and stay there, inside, next to it (the part does not say out, outside, leave or the doorstep); "
            + "ring_bell: ring or press the doorbell; "
            + "wait_for_door: wait until the door OPENS (only when the part speaks of the door opening); "
            + "tell_identity_if_asked: say YOUR OWN name to somebody (the part says 'your identity', 'your name' or 'who you are'); "
            + "open_door: open the door, answer the door, let somebody in; "
            + "ask_who: ask or find out who the visitor is; "
            + "report_visitor: tell ME, who gives the order, something about the visitor (the part says 'tell me' or 'let me know': 'tell me its name' is report_visitor); "
            + "greet_visitor: say a greeting or a welcome to the visitor (hello, hi, welcome, good morning, bonjour, ciao ...); "
            + "keep_company: entertain the visitor, keep the visitor company, chat or talk with the visitor (also while or until I get there); "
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
            // "ENTERTAIN THE VISITOR WHILE I AM GETTING THERE" (2026-12-26): "entertain means asking or answering questions"; known by its words, whatever the model made of it
            if (Regex.IsMatch(part, @"\bentertain\b|\bkeep\b.*\bcompany\b|\b(chat|talk|speak)\b.*\b(with|to)\b.*\b(visitor|guest)\b")) said[i] = "keep_company";
            if (said[i] == "wait_for_door" && !Regex.IsMatch(part, @"\bopen")) said[i] = "stand_outside";
            // "walk to the door" (2026-12-18, the user: Anna left the room): the door is walked up to, on this side of it; going out needs the words out, outside, leave, exit or the doorstep
            if (said[i] is "stand_outside" or "other" && Regex.IsMatch(part, @"\b(go|walk|come|move|head|get|step)\b[^.]*\b(to|toward|towards|up to|next to)\b[^.]*\bdoor\b|\b(next to|beside|near|approach)\b[^.]*\bdoor\b")
                && !Regex.IsMatch(part, @"\b(out|outside|outdoors|leave|exit|doorstep|front of|behind)\b")) said[i] = "go_to_door";
            // OUT IS NOT IN (2026-12-26: "stand in front of the entrance door" was read back as also walking to the door inside): a part that says out, outside, the doorstep or in front of is outside
            if (said[i] == "go_to_door" && Regex.IsMatch(part, @"\b(out|outside|outdoors|leave|exit|doorstep|in front of)\b")) said[i] = "stand_outside";
            // TO CLOSE A DOOR IS NOT TO GO TO IT (2026-12-26: "close the door" was read back as "I will go to door" and the door stayed open)
            if (said[i] == "go_to_door" && Regex.IsMatch(part, @"\b(close|shut)\b") && !Regex.IsMatch(part, @"\b(go|walk|come|move|head|get|step)\b")) said[i] = "other";
            // AN ORDER THAT SPEAKS OF NO DOOR IS NO ORDER ABOUT ONE (2026-12-26: "go to the library" was taken as "walk up to the door" and answered "I do not know how to: be next to the door")
            if (said[i] == "go_to_door" && OrderVocabulary.LanguageOf(order) == "en" && !Regex.IsMatch(part, @"\bdoor\b")) said[i] = "other";
            // going out is only for a part that speaks of out or of the door: the model took "sing me a song" for it, and an A-User never does what was not ordered
            if (said[i] == "stand_outside" && !OrderVocabulary.Of("GoingOut").IsMatch(part)) said[i] = "other";
        }
        var steps = said.Where(l => l is not ("wait_for_bell" or "only_a_condition")).Distinct().ToList();
        if (steps.Count == 0 || steps.Any(l => l == "other" || !Steps.Contains(l))) return null;
        var onBell = said.Contains("wait_for_bell");
        var everyTime = onBell && Regex.IsMatch(order, @"\b(whenever|every time)\b", RegexOptions.IgnoreCase);
        var language = OrderVocabulary.LanguageOf(order);
        var greeting = parts.Select(Greeting).FirstOrDefault(g => g is not null)
            ?? (string?)OrderVocabulary.Languages.FirstOrDefault(l => l.Language == language).File?["DefaultGreeting"] ?? "Hello.";
        var made = new Order(GoalOf(steps, onBell, everyTime, session, greeting), onBell, everyTime, steps, language, greeting);
        // The language of the order and what is said back in it go with the Goal to Planning and, with the Workflow, to Read-back & Acceptance (2026-12-17): the human is answered in its own language.
        made.Goal["Language"] = language; made.Goal["ReadBack"] = ReadBack(made);
        return made;
    }

    // THE WORDS OF A GREETING OR A WELCOME, in the languages of the vocabulary (Planning/vocabulary): what the order says is what is said, with a capital and a full stop.
    // The greeting a part of an order asks to say ("say welcome" -> "Welcome."); a part that only says "greet him" gets that of its language ("Hello."); null when it is none.
    public static string? Greeting(string part)
    {
        if (OrderVocabulary.Of("Greetings").Match(part) is { Success: true } hit) return char.ToUpperInvariant(hit.Value[0]) + hit.Value[1..].ToLowerInvariant() + ".";
        return OrderVocabulary.DefaultGreetingFor(part);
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
                case "stand_outside": Add("be outside, in front of the entrance door")["States"] = new JsonArray(State("outsideOf", "?home"), State("inFrontOf", "?frontDoor")); break;
                case "go_to_door": Add("be next to the door, inside")["States"] = new JsonArray(State("byDoor", "?frontDoor")); break;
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
                case "keep_company":
                    var company = Add("keep the visitor company until you arrive");
                    company["Converses"] = new JsonObject { ["With"] = new JsonObject { ["Label"] = "Visitor" } };
                    company["Until"] = Event("arrived", "MM-Move", Item("Persona"));
                    break;
                case "report_visitor": Add("tell you who it is")["Knows"] = Knows(new JsonObject { ["Label"] = "H-User" }, new JsonObject { ["Label"] = "Visitor" }); break;
            }
        if (onBell && objectives.Count > 0)
        {
            var first = (JsonObject)objectives[0]!;
            first["When"] = Event("bell", "MM-Add", Item("DoorbellSound"));
            first["Persistence"] = everyTime ? "Every time" : "Once";
        }
        var goal = new JsonObject { ["Header"] = "MMC-GOA-V2.5" };
        session.Stamp(goal);
        goal["GoalID"] = PgmAim.NewId("goa"); goal["GoalTime"] = PgmAim.Time();
        goal["Provenance"] = new JsonObject { ["Source"] = "human_command" };
        goal["Objectives"] = objectives;
        return goal;
    }

    // THE READ-BACK: what the A-User will do, said to its human before it is accepted, in the language of the order (the sentences are in Planning/vocabulary, area Replies).
    public static string ReadBack(Order order)
    {
        var l = order.Language;
        var parts = order.Asked.Select(s => OrderVocabulary.StepSentence(l, s).Replace("{greeting}", order.Greeting.TrimEnd('.'))).ToList();
        var all = parts.Count == 1 ? parts[0] : string.Join(OrderVocabulary.Reply(l, "Comma"), parts[..^1]) + OrderVocabulary.Reply(l, "And") + parts[^1];
        var sentence = OrderVocabulary.Reply(l, order.OnBell ? (order.EveryTime ? "EveryTime" : "When") : "Now").Replace("{0}", all);
        return sentence + " " + OrderVocabulary.Reply(l, "Question");
    }

    // A short reply about the order (Accepted, Refused, AlreadySo, Cannot with its reason), in the language of the order; English when there is none.
    public static string Reply(Order? order, string key, string? reason = null) => OrderVocabulary.Reply(order?.Language ?? "en", key).Replace("{0}", reason ?? "");
}
