using Mpai.Pgm;
using Xunit.Abstractions;

namespace Mpai.Aif.Tests;

// THE READ-BACK IN THE LANGUAGE OF THE ORDER, end to end (N-86, 2026-12-13): the first order of M3357 given to Leo in each of the six languages of the voices, in the world of
// ThreeOrdersTests (in process, on a state of the test's own), with a scripted model. Right: the A-User says what it will do in that language, the yes of that language accepts it,
// the A-User says the short reply of that language, and it does what it does for the English order: Leo ends outside and the door it opened is closed behind it.
[Trait("Group", "ThreeOrders"), Collection("MmmMeeting")]
public class ReadBackLanguagesTests(ITestOutputHelper output)
{
    private const string Leo = "Pete-Leo", Step = "Apt-Hall-Doorstep";

    [Theory, MemberData(nameof(PlanningTests.Orders), MemberType = typeof(PlanningTests))]
    public async Task AnOrderIsSaidBackAndDoneInItsLanguage(string language, string order, string readBack, string bellOrder, string bellReadBack, string yes, string greeting)
    {
        _ = (bellOrder, bellReadBack, greeting);
        await using var home = await ThreeOrdersTests.Home.OpenAsync(new PlanningTests.Scripted(), doorOpen: false, leoOutside: false, annaInHall: false);
        var leo = home.PeteAgent;
        var from = leo.Since(0).LastOrDefault()?.N ?? 0;
        await leo.CommandAsync(order);
        var question = OrderVocabulary.Reply(language, "Question");
        string? said = null;
        for (var i = 0; i < 360 && said is null; i++)
        {
            said = leo.Since(from).Where(e => e.Who == "A-User").Select(e => e.Text).FirstOrDefault(t => t.EndsWith(question, StringComparison.Ordinal));
            if (said is null) await Task.Delay(250);
        }
        Assert.Equal(readBack, said);
        await leo.CommandAsync(yes);
        var accepted = OrderVocabulary.Reply(language, "Accepted");
        for (var i = 0; i < 360 && home.Where(Leo) != Step; i++) await Task.Delay(250);
        await Task.Delay(9000);                                   // the door is closed behind
        var lines = leo.Since(from).Where(e => e.Who == "A-User").Select(e => e.Text).ToList();
        foreach (var l in lines) output.WriteLine($"{language} Leo: {l}");
        output.WriteLine($"{language}: Leo ends at {home.Where(Leo)}, door {(home.DoorIsOpen ? "open" : "closed")}");
        Assert.Contains(accepted, lines);
        Assert.Equal(Step, home.Where(Leo));
        Assert.False(home.DoorIsOpen);
        Assert.DoesNotContain(lines, l => l.Contains("I cannot") || l.Contains("I could not") || l.Contains("I do not know"));
    }
}
