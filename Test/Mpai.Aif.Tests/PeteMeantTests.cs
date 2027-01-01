using System.Text.Json.Nodes;
using Mpai.Mmm.Server;
using Xunit;

namespace Mpai.Aif.Tests;

// A SUMMARY HOLDS WHAT WAS SAID (2027-01-01): what the model answers is kept only when the minutes say it.
public sealed class SummaryOfMinutesTests(Xunit.Abstractions.ITestOutputHelper log)
{
    private const string Budget = "CarlaChair: The first item is the budget of the project. I propose 9,000 euros for the next year.\nLeaTester: I agree with 9000 euros. Paul will write the plan before the end of March.\nPaulTester: Yes, I will write the plan.\nLeaTester: Should we also change the provider?";

    [Theory, Trait("Group", "Fast")]
    [InlineData("The budget is 9000 euros", true)]
    [InlineData("The budget is 900 euros", false)]
    [InlineData("The June meeting is moved to July", false)]
    [InlineData("Change the provider", false)]
    [InlineData("write the plan", true)]
    public void OnlyWhatWasSaid(string line, bool was) => Assert.Equal(was, SummaryServices.WasSaid(line, Budget, asked: false));

    [Fact, Trait("Group", "Fast")]
    public async Task TheAnswersAreCheckedAndPutInTheForm()
    {
        var made = await SummaryServices.SummaryOfAsync(Budget, _ => Task.FromResult("They talked of the budget."), (question, _) => Task.FromResult(
            question.Contains("Which tasks") ? """{"list":[{"who":"PaulTester","what":"write the plan","when":"before the end of March"},{"who":"LeaTester","what":"review the quarterly report","when":""}]}"""
            : question.Contains("settle") ? """{"list":[{"proposedBy":"CarlaChair","agreedBy":"LeaTester","what":"The budget for the next year is 9,000 euros."},{"proposedBy":"LeaTester","agreedBy":"PaulTester","what":"Paul will write the plan"},{"proposedBy":"LeaTester","agreedBy":"CarlaChair","what":"change the provider"}]}"""
            : """{"list":["Should we also change the provider?"]}"""));
        Assert.Equal("Discussed: They talked of the budget.\n\nDecisions: The budget for the next year is 9,000 euros.\n\nActions: PaulTester - write the plan - before the end of March.\n\nOpen: Should we also change the provider?.".Replace("?.", "?."), made);
        // the summaries of two pieces become one
        var both = await SummaryServices.SummaryOfAsync(made + "\n" + made.Replace("PaulTester", "LeaTester"), _ => Task.FromResult("Twice."), (_, _) => throw new InvalidOperationException());
        Assert.Contains("Discussed: Twice.", both); Assert.Contains("Actions: PaulTester - write the plan - before the end of March; LeaTester - write the plan - before the end of March.", both);
    }

    // the real model (nothing is asserted when Ollama is not there): agreed is decided, refused or only proposed is not; and it ends
    [Theory]
    [InlineData("agreed", Budget, true)]
    [InlineData("proposed", "CarlaChair: The first item is the budget of the project. I propose 9,000 euros for the next year.", false)]
    [InlineData("refused", "Anna: I propose to cancel the June meeting.\nBruno: No, I am against it. We need that meeting.", false)]
    [InlineData("nothing", "Anna: The weather was very good at the lake.\nBruno: Yes, the children swam all day.", false)]
    [InlineData("longer", "Anna: Good morning. First the web site: it is slow.\nBruno: I looked at it, the pictures are too large. I will make them smaller this week.\nCarla: Thank you. Should we also change the provider?\nAnna: Let us decide that in February.\nCarla: Second, the conference. I suggest Lisbon.\nBruno: Lisbon is fine for me.\nAnna: Good, Lisbon then. Who books the rooms?\nCarla: I can do it by Friday.", null)]
    public async Task TheRealModel(string what, string minutes, bool? decided)
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
        try { await http.GetStringAsync("http://127.0.0.1:11434/api/tags"); } catch { return; }
        using var services = new SummaryServices(Repository.Root, "llama3.2:3b");
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var made = await services.SummariseAsync(minutes);
        log.WriteLine($"{what} {clock.Elapsed.TotalSeconds:0.0} s\n{made}");
        if (decided is { } is_) Assert.Equal(is_, !made.Contains("Decisions: None."));
    }
}

// A SUMMARY IS TRANSLATED PART BY PART (2027-01-01): headings, "none" and names are not the model's.
public sealed class SummaryTranslationTests(Xunit.Abstractions.ITestOutputHelper log)
{
    private const string English = "Discussed: Carla proposed 9,000 euros and Paul agreed.\n\nDecisions: The budget is 9,000 euros.\n\nActions: Paul - write the plan - before the end of March; Lea - send it.\n\nOpen: None.";

    [Fact, Trait("Group", "Fast")]
    public async Task TheModelIsGivenOnlyWhatWasSaid()
    {
        var given = new List<string>();
        var made = await SummaryServices.TranslateByPartsAsync(English, "fr", t => { given.Add(t); return Task.FromResult($"<{t}>"); });
        Assert.Equal("Discuté: <Carla proposed 9,000 euros and Paul agreed.>\n\nDécisions: <The budget is 9,000 euros.>\n\nActions: Paul - <write the plan, before the end of March>; Lea - <send it.>.\n\nEn suspens: Aucun.", made);
        Assert.Equal(4, given.Count);
    }

    // the real model, in every language: it ends (nothing is asserted when Ollama is not there)
    [Theory, InlineData("ja"), InlineData("fr"), InlineData("de"), InlineData("it"), InlineData("el"), InlineData("zh"), InlineData("es"), InlineData("pt")]
    public async Task TheRealModelEnds(string language)
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
        try { await http.GetStringAsync("http://127.0.0.1:11434/api/tags"); } catch { return; }
        using var services = new SummaryServices(Repository.Root, "llama3.2:3b");
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var made = await services.TranslateAsync(English, language);
        log.WriteLine($"{language} {clock.Elapsed.TotalSeconds:0.0} s\n{made}");
        Assert.Contains("Paul - ", made);
        Assert.InRange(made.Length, 40, 900);
    }
}

// A STEP IS TAKEN ONLY WHEN THE WORDS SPEAK OF IT (2027-01-01, RULES.md W31): "fly to the moon" called the CAV.
[Trait("Group", "Fast")]
public sealed class PeteMeantTests
{
    // THE SHOW, READ WITH NO LANGUAGE MODEL (2027-01-01)
    [Theory]
    [InlineData("start the show", "start_show")]
    [InlineData("Start the show, please.", "start_show")]
    [InlineData("please start the show now", "start_show")]
    [InlineData("Can you start the show?", "start_show")]
    [InlineData("let the show begin", "start_show")]
    [InlineData("Let's begin the performance", "start_show")]
    [InlineData("The show can start", "start_show")]
    [InlineData("I want the show to start", "start_show")]
    [InlineData("We are ready for the performance", "start_show")]
    [InlineData("start the show again", "start_show")]
    [InlineData("stop the show", "stop_show")]
    [InlineData("please end the performance", "stop_show")]
    [InlineData("do not start the show", null)]
    [InlineData("start the show and go full screen", null)]
    [InlineData("when does the show start?", null)]
    [InlineData("did the show start", null)]
    [InlineData("take me to the show", null)]
    [InlineData("start the meeting", null)]
    public void TheShowIsReadByRule(string said, string? what) => Assert.Equal(what, Pete.ShowAsked(said));

    [Theory]
    [InlineData("fly to the moon", "leave_body,call_cav,board_cav,full_screen,start_show", "cannot")]
    [InlineData("dance", "sit,stand_up,create_meeting,leave_body,return_body", "cannot")]
    [InlineData("bring my car round", "call_cav", "call_cav")]
    [InlineData("get on board", "board_cav", "board_cav")]
    [InlineData("let me fly", "leave_body", "leave_body")]
    [InlineData("get up and walk over to the kitchen", "stand_up,go_to_place", "stand_up,go_to_place")]
    [InlineData("make your way to the living room, then take a seat", "go_to_place,sit", "go_to_place,sit")]
    [InlineData("we are ready for the performance", "start_show", "start_show")]
    [InlineData("arrange a conference", "create_meeting", "create_meeting")]
    [InlineData("go to the library", "go_to_place,sit", "go_to_place")]
    public void OnlyWhatTheWordsSpeakOfIsKept(string said, string listed, string kept)
    {
        var answer = new JsonObject { ["steps"] = new JsonArray(listed.Split(',').Select(s => (JsonNode)new JsonObject { ["do"] = s, ["target"] = "" }).ToArray()) };
        Assert.Equal(kept, string.Join(",", Pete.Meant(answer, said)["steps"]!.AsArray().Select(s => (string)s!["do"]!)));
    }
}
