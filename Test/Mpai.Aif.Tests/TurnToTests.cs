namespace Mpai.Aif.Tests;

// "TURN TO THE DOOR" (2026-12-26): answered "I find no place of that name in this world". To turn is not to go: an A-User says it back and, on yes, turns where it stands.
[Collection("AUserHost")]
public class TurnToTests
{
    [Theory]
    [InlineData("turn to the door", "door")]
    [InlineData("Turn towards the front door.", "front door")]
    [InlineData("face Anna", "anna")]
    [InlineData("look at the car", "car")]
    [InlineData("turn around", "around")]
    [InlineData("turn to the left please", "left")]
    [InlineData("turn on the microphone", null)]
    [InlineData("go to the door", null)]
    [InlineData("turn to the door and open it", null)]
    public void TheWordsAreRead(string order, string? target) => Assert.Equal(target, Mpai.Mmm.Client.World.Turning(order));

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
    }
}
