namespace Mpai.Aif.Tests;

// "TURN TO THE DOOR" (2026-12-26): answered "I find no place of that name in this world". To turn is not to go: an A-User says it back and, on yes, turns where it stands.
[Collection("MmmMeeting")]                       // it opens the home of MMM Life, whose state all these tests share: one at a time
public class TurnToTests
{
    // The one order the sentence gives to Pete, as Interpretation in Context reads it (M3369).
    private static Mpai.Pgm.Understanding.Said? Only(string order) => new Mpai.Pgm.SentenceReader().Read(order, new(["Leo", "Anna", "Pete"], "Leo", "Pete")) is { } r && r.Propositions.Count(p => p.IsAction) == 1 ? r.Propositions.First(p => p.IsAction) : null;

    [Theory]
    [InlineData("turn to the door", "door")]
    [InlineData("Turn towards the front door.", "front door")]
    [InlineData("face Anna", "Anna")]
    [InlineData("look at the car", "car")]
    [InlineData("turn around", "around")]
    [InlineData("turn to the left please", "left")]
    [InlineData("turn on the microphone", null)]
    [InlineData("go to the door", null)]
    [InlineData("turn to the door and open it", null)]
    public void TheWordsAreRead(string order, string? target) => Assert.Equal(target, Only(order) is { } p && System.Text.RegularExpressions.Regex.IsMatch(p.Predicate, "^turn (to|left|right|around)$") ? p.Predicate == "turn to" ? p.Object : p.Predicate[5..] : null);

    [Theory]
    [InlineData("make two steps back", 2, "back")]
    [InlineData("Step back.", 1, "back")]
    [InlineData("take 3 steps to the left", 3, "left")]
    [InlineData("move a step forward please", 1, "forward")]
    [InlineData("go back", 0, null)]
    [InlineData("go back to the studio", 0, null)]
    [InlineData("go forward with the meeting", 0, null)]
    public void StepsAreRead(string order, int count, string? way) => Assert.Equal(way is null ? null : $"make {count} step{(count == 1 ? "" : "s")} {way}", Only(order)?.Predicate is { } p && p.StartsWith("make ", StringComparison.Ordinal) ? p : null);

    [Fact]
    public async Task AnAUserStepsBackOnYes()
    {
        await using var home = await ThreeOrdersTests.Home.OpenAsync(new ThreeOrdersTests.Translator(), doorOpen: false, leoOutside: false, annaInHall: true);
        var pete = home.PeteAgent;
        var from = pete.Since(0).LastOrDefault()?.N ?? 0;
        var before = Mpai.Mmm.Server.AUserAgent.Placed(home.M, "Pete-Leo")!;
        await pete.CommandAsync("Pete, make two steps back");
        Assert.Contains(pete.Since(from), e => e.Text == "I will make 2 steps back. Shall I?");
        await pete.CommandAsync("yes");
        Assert.Contains(pete.Since(from), e => e.Text == "I have made 2 steps back.");
        var after = Mpai.Mmm.Server.AUserAgent.Placed(home.M, "Pete-Leo")!;
        Assert.Equal((string?)before["Location"], (string?)after["Location"]);
        Assert.True(Math.Abs((double)before["X"]! - (double)after["X"]!) + Math.Abs((double)before["Y"]! - (double)after["Y"]!) > 0.5);
    }

    [Theory]
    [InlineData("come close to the door", "door")]
    [InlineData("walk to the door", "door")]
    [InlineData("get closer to the front door", "front door")]
    [InlineData("move near the door", "door")]
    [InlineData("come over to the door", "door")]
    [InlineData("approach the entrance door", "entrance door")]
    [InlineData("stand next to the door", "door")]
    [InlineData("come close to Anna", "Anna")]
    [InlineData("go near the car", "car")]
    [InlineData("stand by the gate", "gate")]
    [InlineData("go by car", null)]
    [InlineData("come close to the chair", "chair")]
    [InlineData("go near the traffic light", "traffic light")]
    [InlineData("go to the door and open it", null)]
    [InlineData("close the door", null)]
    [InlineData("go out", null)]
    [InlineData("stand in front of the door", null)]
    public void TheWaysOfGoingToSomethingAreRead(string order, string? what) => Assert.Equal(what, Only(order) is { } p && p.Predicate is "go to" or "walk to" or "go close to" or "walk close to" ? p.Object : null);

    [Fact]
    public async Task AnAUserClosesTheDoorOnYesAndSaysWhenItIsClosed()
    {
        await using var home = await ThreeOrdersTests.Home.OpenAsync(new ThreeOrdersTests.Translator(), doorOpen: true, leoOutside: false, annaInHall: true);
        var anna = home.AnnaAgent;
        var from = anna.Since(0).LastOrDefault()?.N ?? 0;
        await anna.CommandAsync("Anna, close the door");
        Assert.Contains(anna.Since(from), e => e.Text == "I will close the door. Shall I?");
        await anna.CommandAsync("yes");
        Assert.Contains(anna.Since(from), e => e.Text.EndsWith("door: closed", StringComparison.Ordinal));
        // having closed it she stands within reach of it: going to it would change nothing
        var close = anna.Since(0)[^1].N;
        await anna.CommandAsync("Anna, come close to the door");
        Assert.Contains(anna.Since(close), e => e.Text == "I am already at the door.");
        var again = anna.Since(0)[^1].N;
        await anna.CommandAsync("Anna, close the front door");
        Assert.Contains(anna.Since(again), e => e.Text == "The front door is already closed.");
        Assert.False(home.DoorIsOpen);
    }

    [Fact]
    public async Task AnAUserComesCloseToAPersonOnceAndThenIsAlreadyThere()
    {
        await using var home = await ThreeOrdersTests.Home.OpenAsync(new ThreeOrdersTests.Translator(), doorOpen: false, leoOutside: false, annaInHall: false);
        var pete = home.PeteAgent;
        var from = pete.Since(0).LastOrDefault()?.N ?? 0;
        await pete.CommandAsync("Pete, come close to Anna");
        if (pete.Since(from).Any(e => e.Text.EndsWith("Shall I?", StringComparison.Ordinal)))
        {
            await pete.CommandAsync("yes");
            Assert.Contains(pete.Since(from), e => e.Text == "I am close to Anna.");
        }
        var again = pete.Since(0)[^1].N;
        await pete.CommandAsync("Pete, come close to Anna");
        Assert.Contains(pete.Since(again), e => e.Text == "I am already close to Anna.");
    }

    [Theory]
    [InlineData("leave the apartment and turn to the door", 2)]
    [InlineData("make two steps back, then turn left", 2)]
    [InlineData("when the bell rings, open the door and ask who it is", 1)]
    public void JoinedOrdersAreReadOneByOne(string order, int parts) => Assert.Equal(parts, new Mpai.Pgm.SentenceReader().Read(order, new([], "Leo", "Pete"))!.Relations.Count(l => l.Type == Mpai.Pgm.Understanding.Before) + (parts == 1 ? 0 : 1));

    [Fact]
    public async Task AnAUserDoesJoinedOrdersOneAfterTheOther()
    {
        await using var home = await ThreeOrdersTests.Home.OpenAsync(new ThreeOrdersTests.Translator(), doorOpen: false, leoOutside: false, annaInHall: false);
        var pete = home.PeteAgent;
        var from = pete.Since(0).LastOrDefault()?.N ?? 0;
        bool Said(string s) => pete.Since(from).Any(e => e.Text.StartsWith(s, StringComparison.Ordinal));
        async Task Until(string s) { for (var i = 0; i < 100 && !Said(s); i++) await Task.Delay(200); Assert.True(Said(s), s + " | " + string.Join(" / ", pete.Since(from).Select(e => e.Text))); }
        await pete.CommandAsync("Pete, make one step back and turn left");
        await Until("I will make");
        Assert.False(Said("I will turn"));
        await pete.CommandAsync("yes");
        await Until("I will turn");
    }

    [Fact]
    public async Task AnAUserTurnsToTheFrontDoorOnYes()
    {
        await using var home = await ThreeOrdersTests.Home.OpenAsync(new ThreeOrdersTests.Translator(), doorOpen: false, leoOutside: false, annaInHall: true);
        var pete = home.PeteAgent;
        var from = pete.Since(0).LastOrDefault()?.N ?? 0;
        await pete.CommandAsync("Pete, turn to the front door");
        Assert.Contains(pete.Since(from), e => e.Text == "I will turn to the front door. Shall I?");
        var at = home.Where("Pete-Leo");
        await pete.CommandAsync("yes");
        Assert.Contains(pete.Since(from), e => e.Text == "I am facing the front door.");
        Assert.Equal(at, home.Where("Pete-Leo"));
        // asked again, nothing would change: it is said so, and nothing is asked
        var again = pete.Since(0)[^1].N;
        await pete.CommandAsync("Pete, turn to the front door");
        Assert.Contains(pete.Since(again), e => e.Text == "I am already facing the front door.");
        Assert.DoesNotContain(pete.Since(again), e => e.Text.EndsWith("Shall I?", StringComparison.Ordinal));
    }
}
