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

    private Planning.Result Plan(int n, string me, string at, bool doorOpen)
    {
        var r = new Planning(Knowledge).Plan(Goal(n), State(me, at, doorOpen), me, "Pete");
        output.WriteLine($"=== order {n}, {me} at {at}, door {(doorOpen ? "open" : "closed")}");
        output.WriteLine(r.Workflow ?? r.Reason);
        // what Planning composes is a Workflow the interpreter reads, its 'needs' covering its 'perform' steps
        if (r.Workflow is not null) new Mpai.Wdl.WorkflowReader().Read(r.Workflow);
        return r;
    }

    private static void Is(Planning.Result r, params string[] lines) => Assert.Equal(lines, r.Lines);

    private const string Perform = "perform (MMM-PAT-V2.2) ";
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
        }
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
            Is(Plan(2, "Anna", Hall, open), Bell, Open, Send("Who are you?", Hall), Answer, Send("The visitor says: {Answer}", "Pete"));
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
