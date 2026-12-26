using System.Text.Json.Nodes;
using Mpai.Pgm;
using Xunit.Abstractions;

namespace Mpai.Aif.Tests;

// PLANNING (M3360, PGM-PLN): the Workflows made from the Goals written by hand (AllApps/MMM/Planning), from several States.
// The fourth order, "go out, ring the bell and come back in", is one the knowledge was not written for.
public class PlanningTests(ITestOutputHelper output)
{
    private const string Hall = "Apt-Hall", Step = "Apt-Hall-Doorstep", Door = "Apt-FrontDoor";

    private static string Folder => Path.Combine(Repository.Root, "AllApps", "MMM", "Planning");
    private static string Knowledge => Path.Combine(Repository.Root, "AIMs", "PGM", "V1.0", "Planning");
    private static JsonObject Goal(int n) => (JsonObject)JsonNode.Parse(File.ReadAllText(Path.Combine(Folder, "goals", $"order{n}.json")))!;

    // The State of the home as Planning takes it from Domain Access.
    private static List<string[]> State(string me, string at, bool doorOpen)
    {
        List<string[]> state = [["at", me, at], ["frontDoor", Door], ["hall", Hall], ["doorstep", Step], ["connects", Door, Hall, Step], ["connects", Door, Step, Hall],
            ["reaches", Hall, Door], ["reaches", Step, Door], ["inside", Hall, "Home"], ["outsideOf", Step, "Home"], ["inFrontOf", Step, Door], ["bellAt", Step, Hall]];
        if (doorOpen) state.Add(["open", Door]);
        return state;
    }

    // human: the H-User the A-User serves. Order 2 names it: "Leo knows who the visitor is" (order2.json, 2026-12-17).
    private Planning.Result Plan(int n, string me, string at, bool doorOpen, string human = "Pete")
    {
        var r = new Planning(Knowledge).Plan(Goal(n), State(me, at, doorOpen), me, human);
        output.WriteLine($"=== order {n}, {me} at {at}, door {(doorOpen ? "open" : "closed")}");
        output.WriteLine(r.Workflow ?? r.Reason);
        // what Planning composes is a Workflow the interpreter reads, its 'needs' covering its 'perform' steps
        if (r.Workflow is not null) new Mpai.Wdl.WorkflowReader().Read(r.Workflow);
        return r;
    }

    private static void Is(Planning.Result r, params string[] lines) => Assert.Equal(lines, r.Lines);

    private const string Perform = "perform (MMM-PAT-V3.0) ";
    private static readonly string Open = $"{Perform}Property Change Nil \"{Door}\" With \"OpenState=Open\"", Close = $"{Perform}Property Change Nil \"{Door}\" With \"OpenState=Closed\"";
    private static readonly string Out = $"{Perform}MM-Animate At \"{Step}\"", In = $"{Perform}MM-Animate At \"{Hall}\"";
    private static readonly string Ring = $"{Perform}MM-Add Nil \"Bell\" At \"{Hall}\"";
    private const string Opened = "offer Opened (MMM-EVT-V3.0) from device \"DoorOpened\"", Bell = "offer Bell (MMM-EVT-V3.0) from device \"Bell\"",
        Answer = "offer Answer (OSD-BTO-V1.5) from device \"Voice\"";
    private static string Send(string words, string to) => $"{Perform}MM-Send Nil \"{words}\" To \"{to}\"";
    private static readonly string[] IfAsked = ["loop until Stop:", "offer Heard (OSD-BTO-V1.5) from device \"Voice\"", "branch on Heard contains \"who\" {",
        Send("I am Leo.", Step), "end", "}"];

    // THE WORDS OF A GREETING are the order's own, in any of the languages of the voices.
    [Theory]
    [InlineData("say welcome", "Welcome.")]
    [InlineData("say hello to him", "Hello.")]
    [InlineData("Say Good Morning", "Good morning.")]
    [InlineData("dis bonjour", "Bonjour.")]
    [InlineData("sag willkommen", "Willkommen.")]
    [InlineData("di bienvenido", "Bienvenido.")]
    [InlineData("diga bem-vindo", "Bem-vindo.")]
    [InlineData("di ciao", "Ciao.")]
    [InlineData("greet the visitor", "Hello.")]
    public void TheWordsOfAGreeting(string part, string said) => Assert.Equal(said, OrderGoal.Greeting(part));

    // An order in French is an order: its parts are split at "et", and "la porte d'entrée" is the door (it was answered as a chat, with no plan and no door closed behind).
    [Fact]
    public async Task AnOrderInFrenchIsAnOrder()
    {
        var order = await OrderGoal.Of(new OnePerPart("stand_outside"), "quitte l'appartement et place-toi devant la porte d'entrée de l'appartement", default);
        Assert.NotNull(order);
        Assert.Equal(["stand_outside"], order.Asked);
        Assert.Null(await OrderGoal.Of(new OnePerPart("stand_outside"), "prépare-moi un café", default));
    }

    // "WALK TO THE DOOR" (2026-12-18, the user: Anna left the room): the door is walked up to, on this side of it; the A-User does not go out and does not close the door behind it.
    [Fact]
    public async Task WalkToTheDoorStaysInsideTheRoom()
    {
        var order = await OrderGoal.Of(new OnePerPart("stand_outside"), "walk to the door", default);
        Assert.NotNull(order);
        Assert.Equal(["go_to_door"], order.Asked);
        Assert.Equal(["stand_outside"], (await OrderGoal.Of(new OnePerPart("stand_outside"), "go out and stand in front of the door", default))!.Asked);
        Assert.Equal(["stand_outside"], (await OrderGoal.Of(new OnePerPart("stand_outside"), "leave the room through the door", default))!.Asked);
        JsonObject Rel(string s, string r, string o) => new() { ["Relation"] = new JsonObject { ["Subject"] = s, ["Relation"] = r, ["Object"] = o } };
        var state = new JsonObject { ["Relations"] = new JsonArray(Rel("Anna", PlnAim.At, "MeetingRoom"), Rel("Anna", PlnAim.Serves, "Pete"), Rel("MeetingRoom-door", PlnAim.OpenState, "Open"),
            Rel("MeetingRoom-door", PlnAim.LeadsInto, "MeetingRoom"), Rel("MeetingRoom-door", PlnAim.LeadsOutTo, "MeetingsWing")) };
        var (facts, me, human) = PlnAim.Facts(state);
        var r = new Planning(Knowledge).Plan(order.Goal, facts, me!, human!);
        output.WriteLine(r.Workflow ?? r.Reason);
        Assert.NotNull(r.Workflow);
        Assert.Equal([$"{Perform}MM-Animate At \"MeetingRoom-ByDoor\""], r.Lines);
        Assert.Equal("go to the door of the meeting room", Mpai.Pgm.ReadbackAim.Describe(r.Lines[0]));
    }

    // "GO TO THE SEAT", "GO TO THE DOOR" (2026-12-18, the user: "if I want to tell her go to the coffee machine, that action should also be defined: this is not sustainable"): one Action,
    // whatever the thing; where it is, is the State.
    [Theory]
    [InlineData("seat", "MeetingRoom-S2")]
    [InlineData("door", "MeetingRoom-ByDoor")]
    [InlineData("coffee machine", "MeetingRoom-Coffee")]
    public void GoToAThingIsOneActionWhateverTheThingIs(string thing, string place)
    {
        var goal = new JsonObject { ["Objectives"] = new JsonArray(new JsonObject { ["ObjectiveID"] = "O1", ["Description"] = "go to " + thing, ["ActionType"] = "act",
            ["IntentPayload"] = new JsonObject { ["Action"] = "GoToAThing", ["Parameters"] = new JsonObject { ["to"] = thing } }.ToJsonString() }) };
        JsonObject Rel(string s, string r, string o) => new() { ["Relation"] = new JsonObject { ["Subject"] = s, ["Relation"] = r, ["Object"] = o } };
        var state = new JsonObject { ["Relations"] = new JsonArray(Rel("Anna", PlnAim.At, "MeetingRoom"), Rel("Anna", PlnAim.Serves, "Pete"), Rel("seat", PlnAim.PlaceOf, "MeetingRoom-S2"),
            Rel("door", PlnAim.PlaceOf, "MeetingRoom-ByDoor"), Rel("coffee machine", PlnAim.PlaceOf, "MeetingRoom-Coffee")) };
        var (facts, me, human) = PlnAim.Facts(state);
        var r = new Planning(Knowledge).Plan(goal, facts, me!, human!);
        output.WriteLine(r.Workflow ?? r.Reason);
        Assert.Equal([$"{Perform}MM-Animate At \"{place}\""], r.Lines);
    }

    // "RETURN TO THE STUDIO IN THE APARTMENT" (2026-12-22): from the doorstep of the home, with the places Domain Access adds to the State from the geometry of the world.
    [Theory]
    [InlineData("studio", "Apt-Studio")]
    [InlineData("studio in the apartment", "Apt-Studio")]
    [InlineData("the living room", "Apt-Living")]
    [InlineData("door", "Apt-Hall-ByDoor")]
    [InlineData("library", "Library")]        // a building with no rooms is a place too (2026-12-26)
    [InlineData("the cafe", "Cafe")]
    public void GoToARoomOfTheHomeByThePlacesOfTheGeometry(string thing, string place)
    {
        var world = (JsonObject)JsonNode.Parse(File.ReadAllText(Path.Combine(Repository.Root, "AllApps", "MMM", "Viewer", "world", "world.json")))!;
        var geometry = Space.OfWorld(world, "MI", (_, _) => [], _ => true);
        JsonObject Rel(string s, string r, string o) => new() { ["Relation"] = new JsonObject { ["Subject"] = s, ["Relation"] = r, ["Object"] = o } };
        var state = new JsonObject { ["Relations"] = new JsonArray(Rel("Pete", PlnAim.At, Step), Rel("Pete", PlnAim.Serves, "Leo"), Rel(Door, PlnAim.OpenState, "Open"),
            Rel(Door, PlnAim.LeadsInto, Hall), Rel(Door, PlnAim.LeadsOutTo, Step), Rel("door", PlnAim.PlaceOf, Hall + PlnAim.ByDoor), Rel("doorstep", PlnAim.PlaceOf, Step)) };
        Space.AddPlaces(state, geometry);
        Assert.DoesNotContain(state["Relations"]!.AsArray(), r => ((string)r!["Relation"]!["Object"]!).StartsWith("Villa", StringComparison.Ordinal));   // other homes are not given
        var goal = new JsonObject { ["Objectives"] = new JsonArray(new JsonObject { ["ObjectiveID"] = "O1", ["Description"] = "go to " + thing, ["ActionType"] = "act",
            ["IntentPayload"] = new JsonObject { ["Action"] = "GoToAThing", ["Parameters"] = new JsonObject { ["to"] = thing } }.ToJsonString() }) };
        var (facts, me, human) = PlnAim.Facts(state);
        var r = new Planning(Knowledge).Plan(goal, facts, me!, human!);
        output.WriteLine(r.Workflow ?? r.Reason);
        Assert.Equal([$"{Perform}MM-Animate At \"{place}\""], r.Lines);
    }

    // FROM A MEETING ROOM (2026-12-24, "Pete, return to the studio in my apartment": "I do not know how to"): the State says where the person's home is, and the geometry gives its rooms
    [Theory]
    [InlineData("studio", "Apt-Studio")]
    [InlineData("studio in my apartment", "Apt-Studio")]
    [InlineData("the studio in my apartment", "Apt-Studio")]
    public void ReturnFromAMeetingRoomToARoomOfOnesHome(string thing, string place)
    {
        var world = (JsonObject)JsonNode.Parse(File.ReadAllText(Path.Combine(Repository.Root, "AllApps", "MMM", "Viewer", "world", "world.json")))!;
        var geometry = Space.OfWorld(world, "MI", (_, _) => [], _ => true);
        JsonObject Rel(string s, string r, string o) => new() { ["Relation"] = new JsonObject { ["Subject"] = s, ["Relation"] = r, ["Object"] = o } };
        var state = new JsonObject { ["Relations"] = new JsonArray(Rel("Pete", PlnAim.At, "MeetingRoom"), Rel("Pete", PlnAim.Serves, "Leo"), Rel("MeetingRoom-door", PlnAim.OpenState, "Open"),
            Rel("MeetingRoom-door", PlnAim.LeadsInto, "MeetingRoom"), Rel("MeetingRoom-door", PlnAim.LeadsOutTo, "MeetingsWing"), Rel("door", PlnAim.PlaceOf, "MeetingRoom" + PlnAim.ByDoor), Rel("home", PlnAim.PlaceOf, "Apt-Hall")) };
        Space.AddPlaces(state, geometry);
        Assert.DoesNotContain(state["Relations"]!.AsArray(), r => ((string)r!["Relation"]!["Object"]!).StartsWith("Villa", StringComparison.Ordinal));
        var goal = new JsonObject { ["Objectives"] = new JsonArray(new JsonObject { ["ObjectiveID"] = "O1", ["Description"] = "go to " + thing, ["ActionType"] = "act",
            ["IntentPayload"] = new JsonObject { ["Action"] = "GoToAThing", ["Parameters"] = new JsonObject { ["to"] = thing } }.ToJsonString() }) };
        var (facts, me, human) = PlnAim.Facts(state);
        var r = new Planning(Knowledge).Plan(goal, facts, me!, human!);
        output.WriteLine(r.Workflow ?? r.Reason);
        Assert.Equal([$"{Perform}MM-Animate At \"{place}\""], r.Lines);
    }

    // The vocabulary is one file per language, English the reference: every language has every area English has, and says its own default greeting.
    [Fact]
    public void EveryLanguageHasEveryAreaOfEnglish()
    {
        var languages = OrderVocabulary.Languages;
        Assert.Equal("en", languages[0].Language);
        Assert.True(languages.Count >= 6, "en, fr, de, es, pt, it");
        var missing = new List<string>();
        foreach (var (language, file) in languages)
        {
            foreach (var area in OrderVocabulary.Areas) if ((file[area] as JsonArray)?.Count is not > 0) missing.Add($"{language}: {area}");
            if (string.IsNullOrWhiteSpace((string?)file["DefaultGreeting"])) missing.Add($"{language}: DefaultGreeting");
            if (!string.Equals((string?)file["Language"], language)) missing.Add($"{language}: Language");
            // the read-back and the short replies (N-86): every sentence English has, with the places to fill in
            foreach (var key in OrderVocabulary.ReplyKeys)
            {
                var s = (string?)file["Replies"]?[key];
                if (string.IsNullOrEmpty(s)) missing.Add($"{language}: Replies.{key}");
                else if (key is "Now" or "When" or "EveryTime" or "Cannot" && !s.Contains("{0}")) missing.Add($"{language}: Replies.{key} without {{0}}");
            }
            foreach (var step in OrderVocabulary.StepKeys)
            {
                var s = (string?)file["Replies"]?["Steps"]?[step];
                if (string.IsNullOrWhiteSpace(s)) missing.Add($"{language}: Replies.Steps.{step}");
                else if (step == "greet_visitor" && !s.Contains("{greeting}")) missing.Add($"{language}: Replies.Steps.greet_visitor without {{greeting}}");
            }
        }
        // and English has no sentence the others lack
        var english = languages[0].File["Replies"]!.AsObject().Select(p => p.Key).Where(k => k != "Note" && k != "Steps").ToList();
        Assert.True(english.All(OrderVocabulary.ReplyKeys.Contains), "Replies of English not checked: " + string.Join(", ", english.Where(k => !OrderVocabulary.ReplyKeys.Contains(k))));
        Assert.True(missing.Count == 0, "Missing from the vocabulary: " + string.Join(", ", missing));
    }

    [Theory]
    [InlineData("greet him", "Hello.")]
    [InlineData("salue-le", "Bonjour.")]
    [InlineData("begrüße ihn", "Hallo.")]
    [InlineData("saluda al visitante", "Hola.")]
    [InlineData("cumprimenta o visitante", "Olá.")]
    [InlineData("saluta il visitatore", "Ciao.")]
    public void AGreetingAskedForWithoutItsWords(string part, string said) => Assert.Equal(said, OrderGoal.Greeting(part));

    [Theory]
    [InlineData("oui", true)]
    [InlineData("d'accord", true)]
    [InlineData("ja", true)]
    [InlineData("non merci", false)]
    [InlineData("nein", false)]
    public void YesAndNoInOtherLanguages(string said, bool yes) => Assert.Equal(yes, OrderGoal.Answer(said));

    // THE READ-BACK IN THE LANGUAGE OF THE ORDER (N-86): the same two orders in six languages, with a scripted model; the A-User says what it will do in that language, the yes of that
    // language accepts, and Planning makes the same Workflow as for the English order (the greeting's own words apart). The sentences are not checked by a native speaker.
    private const string EnglishOrder = "leave the apartment and stand in front of the entrance door of the apartment", EnglishBellOrder = "when the bell rings, open the door and say welcome";
    public static readonly TheoryData<string, string, string, string, string, string, string> Orders = new()
    {
        { "en", EnglishOrder, "I will go out, close the door behind me and stand in front of it. Shall I?",
          EnglishBellOrder, "When the bell rings, I will open the door and say \"Welcome\" to the visitor. Shall I?", "yes", "Welcome." },
        { "fr", "quitte l'appartement et place-toi devant la porte d'entrée de l'appartement", "Je vais sortir, fermer la porte derrière moi et me tenir devant. Je le fais ?",
          "quand on sonne, ouvre la porte et dis bienvenue", "Quand on sonnera, je vais ouvrir la porte et dire « Bienvenue » au visiteur. Je le fais ?", "oui", "Bienvenue." },
        { "de", "verlasse die Wohnung und stell dich vor die Eingangstür", "Ich werde hinausgehen, die Tür hinter mir schließen und mich davor stellen. Soll ich?",
          "wenn es klingelt, öffne die Tür und sag willkommen", "Wenn es klingelt, werde ich die Tür öffnen und zum Besucher „Willkommen“ sagen. Soll ich?", "ja", "Willkommen." },
        { "es", "sal del apartamento y quédate frente a la puerta de entrada", "Voy a salir, cerrar la puerta detrás de mí y quedarme delante de ella. ¿Lo hago?",
          "cuando suene el timbre, abre la puerta y di bienvenido", "Cuando suene el timbre, voy a abrir la puerta y decir «Bienvenido» al visitante. ¿Lo hago?", "sí", "Bienvenido." },
        { "pt", "sai do apartamento e fica à frente da porta de entrada", "Vou sair, fechar a porta atrás de mim e ficar à frente dela. Posso fazê-lo?",
          "quando tocar a campainha, abre a porta e diz bem-vindo", "Quando a campainha tocar, vou abrir a porta e dizer «Bem-vindo» ao visitante. Posso fazê-lo?", "sim", "Bem-vindo." },
        { "it", "esci dall'appartamento e mettiti davanti alla porta d'ingresso", "Farò questo: uscire, chiudermi la porta alle spalle e stare davanti alla porta. Lo faccio?",
          "quando suona il campanello, apri la porta e di benvenuto", "Quando suonerà il campanello, farò questo: aprire la porta e dire «Benvenuto» al visitatore. Lo faccio?", "sì", "Benvenuto." },
    };

    [Theory, MemberData(nameof(Orders))]
    public async Task TheReadBackIsInTheLanguageOfTheOrder(string language, string order, string readBack, string bellOrder, string bellReadBack, string yes, string greeting)
    {
        var model = new Scripted();
        var one = await OrderGoal.Of(model, order, default);
        Assert.NotNull(one);
        Assert.Equal(language, one.Language);
        Assert.Equal(readBack, OrderGoal.ReadBack(one));
        var bell = await OrderGoal.Of(model, bellOrder, default);
        Assert.NotNull(bell);
        Assert.Equal(language, bell.Language);
        Assert.Equal(bellReadBack, OrderGoal.ReadBack(bell));
        Assert.True(OrderGoal.Answer(yes));
        Assert.Equal(OrderVocabulary.Reply(language, "Accepted"), OrderGoal.Reply(one, "Accepted"));
        output.WriteLine($"{language}: {OrderGoal.ReadBack(one)} / {OrderGoal.ReadBack(bell)} / {OrderGoal.Reply(one, "Accepted")} / {OrderGoal.Reply(one, "Refused")} / {OrderGoal.Reply(one, "Cannot", "why")}");
        // the same Workflow as for the English order
        var enOne = (await OrderGoal.Of(model, EnglishOrder, default))!;
        var enBell = (await OrderGoal.Of(model, EnglishBellOrder, default))!;
        foreach (var at in new[] { Hall, "Apt-Living" })
        {
            Assert.Equal(new Planning(Knowledge).Plan(enOne.Goal, State("Leo", at, false), "Leo", "Pete").Lines, new Planning(Knowledge).Plan(one.Goal, State("Leo", at, false), "Leo", "Pete").Lines);
            Assert.Equal(new Planning(Knowledge).Plan(enBell.Goal, State("Anna", at, false), "Anna", "Pete").Lines.Select(l => l.Replace("\"Welcome.\"", $"\"{greeting}\"")),
                         new Planning(Knowledge).Plan(bell.Goal, State("Anna", at, false), "Anna", "Pete").Lines);
        }
    }

    // An order whose words are of no language of the vocabulary is answered in English.
    [Fact]
    public void AnOrderOfNoKnownWordsIsAnsweredInEnglish() => Assert.Equal("en", OrderVocabulary.LanguageOf("xyz qqq"));

    // A model scripted for the two orders of every language: an order of 2 parts is going out (stand_outside twice); one of 3 parts is the bell order (wait_for_bell, open_door,
    // greet_visitor).
    internal sealed class Scripted : ILanguageModel
    {
        public Task<string> AnswerAsync(string system, string user, JsonObject schema)
        {
            var n = schema["properties"]!.AsObject().Count;
            var labels = n == 2 ? new[] { "stand_outside", "stand_outside" } : new[] { "wait_for_bell", "open_door", "greet_visitor" };
            var answer = new JsonObject();
            for (var i = 0; i < n; i++) answer[$"part{i + 1}"] = i < labels.Length ? labels[i] : "other";
            return Task.FromResult(answer.ToJsonString());
        }
    }

    private sealed class OnePerPart(string label) : ILanguageModel
    {
        public Task<string> AnswerAsync(string system, string user, JsonObject schema)
        {
            var answer = new JsonObject();
            foreach (var p in schema["properties"]!.AsObject()) answer[p.Key] = label;
            return Task.FromResult(answer.ToJsonString());
        }
    }

    [Theory]
    [InlineData("open the door")]
    [InlineData("ask who it is")]
    [InlineData("highlight the door")]
    public void NotAGreeting(string part) => Assert.Null(OrderGoal.Greeting(part));

    // "When the bell rings, open the door and say welcome": the door, then the words said to the Visitor who now hears.
    [Fact]
    public void TheGreetingIsSaidAfterTheDoorOpens()
    {
        var goal = JsonNode.Parse("""
            { "Header": "MMC-GOA-V2.5", "Objectives": [
              { "ObjectiveID": "O1", "Description": "open the door", "When": { "APA1": { "Kind": "Either", "Action": "MM-Add", "Item": { "Type": "https://ontologies.mpai.community/MMM4/V3.0/mmm#DoorbellSound" } } },
                "Persistence": "Once", "States": [ { "Subject": "?frontDoor", "Relation": "https://ontologies.mpai.community/MMM4/V3.0/mmm#openState", "Object": "Open" } ] },
              { "ObjectiveID": "O2", "Description": "greet the visitor", "After": [ "O1" ], "Says": { "Words": "Welcome.", "To": { "Label": "Visitor" } } } ] }
            """)!.AsObject();
        var r = new Planning(Knowledge).Plan(goal, State("Anna", Hall, false), "Anna", "Pete");
        output.WriteLine(r.Workflow ?? r.Reason);
        Is(r, Bell, Open, Send("Welcome.", Hall));
    }

    [Fact]
    public void TheWorkflowsOfTheOrders()
    {
        // order 1: leave and stand in front of the door; the door is closed behind only when the A-User opened it
        Is(Plan(1, "Leo", Hall, false), Open, Out, Close);
        Is(Plan(1, "Leo", Hall, true), Out);
        Is(Plan(1, "Leo", Step, false), "prompt \"It is already so.\"");
        // order 2: when the bell rings - whatever the door is when the order is given
        foreach (var open in new[] { false, true })
            Is(Plan(2, "Anna", Hall, open, "Leo"), Bell, Open, Send("Who are you?", Hall), Answer, Send("The visitor says: {Answer}", "Leo"));
        // order 3: ring, wait for the door, say who you are if asked
        Is(Plan(3, "Leo", Step, false), [Ring, Opened, .. IfAsked]);
        Is(Plan(3, "Leo", Hall, false), [Open, Out, Close, Ring, Opened, .. IfAsked]);
        // order 4, not written for: go out, ring, come back in
        Is(Plan(4, "Anna", Hall, false), Open, Out, Close, Ring, Open, In, Close);
        // a Goal that cannot be reached is said, not guessed
        var r = new Planning(Knowledge).Plan((JsonObject)JsonNode.Parse("""
            {"Objectives":[{"ObjectiveID":"O1","Of":"Leo","Description":"the lamp is on","States":[{"Subject":"Lamp","Relation":"x#powerState","Object":"On"}]}]}
            """)!, [["at", "Leo", Hall]], "Leo", "Pete");
        Assert.Null(r.Workflow);
        output.WriteLine(r.Reason);
    }

    // The Goals Basic Knowledge makes of the three orders call the A-User "?me": Planning fills it in.
    [Fact]
    public async Task TheGoalsOfTheOrdersAsSpokenAreReached()
    {
        foreach (var (order, me, at) in new[] {
            ("leave the apartment and stand in front of the entrance door of the apartment", "Leo-Pete", Hall),
            ("when the bell rings, open the door, ask the visitor who it is, and tell me its identity", "Anna-Pete", Hall),
            ("ring the bell, wait for the door to open, and if you are asked, tell your identity", "Leo-Pete", Step) })
        {
            var goal = (await OrderGoal.Of(new ThreeOrdersTests.Translator(), order, default))!.Goal;
            var r = new Planning(Knowledge).Plan(goal, State(me, at, false), me, "Pete-human");
            output.WriteLine($"=== {order}\n{r.Workflow ?? r.Reason}");
            Assert.True(r.Workflow is not null, r.Reason);
            new Mpai.Wdl.WorkflowReader().Read(r.Workflow);
        }
    }
}
