using System.Text.Json.Nodes;
using Mpai.Mmm;
using Mpai.Mmm.Client;

namespace Mpai.Aif.Tests;

// THE MMM WITH SEVERAL PEOPLE (N-108: the faults of the meeting of 2026-12-31): nobody stands in somebody else, the microphone is asked for in any words, the Secretary's answers are found after the old
// ones are gone.
[Trait("Group", "Fast")]
[Trait("Blocks", "Yes")]
[Collection("MmmMeeting")]
public class MmmSeveralPeopleTests
{
    private static (MInstance M, JsonObject World) Open()
    {
        var m = new MInstance(Repository.Schemas);
        World.Setup(m, Repository.Root);
        return (m, World.Load(Repository.Root));
    }
    private static (double X, double Y) Free(MInstance m, JsonObject world, string asker, string place, double x, double y)
    {
        var f = Spatial.Free(m, world, asker, FormattableString.Invariant($"{place} {x} {y}"));
        Assert.NotNull(f); Assert.Null(f["Full"]);
        return ((double)f["X"]!, (double)f["Y"]!);
    }

    // Ten people arrive where the mall puts everybody: each stands at least 0.9 m from all the others.
    [Theory]
    [InlineData("Mall", 0, 2.5)]
    [InlineData("MeetingRoom", 0, 0)]
    [InlineData("Theatre-Foyer", 0, 0)]
    public void TenPeopleArrivingAtOnePlaceStandApart(string place, double dx, double dy)
    {
        var (m, world) = Open();
        var centre = World.CentreOf(world, place);
        var stand = new List<(double X, double Y)>();
        for (var i = 0; i < 10; i++)
        {
            var user = $"P{i}";
            var (x, y) = Free(m, world, user, place, centre.X + dx, centre.Y + dy);
            foreach (var o in stand) Assert.True(Math.Sqrt((o.X - x) * (o.X - x) + (o.Y - y) * (o.Y - y)) >= Spatial.Apart - 0.01, $"{user} at {x:0.00},{y:0.00} stands in the one at {o.X:0.00},{o.Y:0.00}");
            stand.Add((x, y));
            m.AddItem($"{user}-Persona", "OSD-3DO-V1.5", user, place, x - centre.X, y - centre.Y);
        }
    }

    // In a meeting room nobody is given a place at the table or in a chair.
    [Fact]
    public void NobodyStandsInAChairOfTheMeeting()
    {
        var (m, world) = Open();
        var room = world["buildings"]!.AsArray().OfType<JsonObject>().SelectMany(b => b["rooms"]!.AsArray().OfType<JsonObject>().Select(r => (b, r))).Single(p => (string?)p.r["id"] == "MeetingRoom");
        double rx = (double)room.b["x"]! + (double)room.r["x"]!, ry = (double)room.b["y"]! + (double)room.r["y"]!;
        foreach (var s in room.r["seats"]!.AsArray())
        {
            double sx = rx + (double)s!["x"]!, sy = ry + (double)s["y"]!;
            var (x, y) = Free(m, world, "Guest", "MeetingRoom", sx, sy);
            Assert.True(Math.Sqrt((x - sx) * (x - sx) + (y - sy) * (y - sy)) >= 0.5, $"stands in {s["id"]}");
            Assert.InRange(x, rx - 3.61, rx + 3.61); Assert.InRange(y, ry - 3.11, ry + 3.11);
        }
    }

    [Theory]
    [InlineData("turn my mike on", "On")]
    [InlineData("pete, turn my microphone on", "On")]
    [InlineData("pete switch my mike on", "On")]
    [InlineData("Paul, switch the microphone on", "On")]
    [InlineData("Pete, open my microphone", "On")]
    [InlineData("turn on panos mic", "On")]
    [InlineData("turn on panos mic in the meeting room", "On")]
    [InlineData("Pete turn on panos mic in the meeting room", "On")]
    [InlineData("Pete, open the mic", "On")]
    [InlineData("Secretary, unmute me", "On")]
    [InlineData("mute me", "Off")]
    [InlineData("Thalia, turn the microphone off", "Off")]
    [InlineData("Pete, close my mic", "Off")]
    [InlineData("Pete, go to the microphone", null)]
    [InlineData("where is the microphone?", null)]
    public void TheMicrophoneIsAskedForInAnyWords(string words, string? asked) => Assert.Equal(asked, SecretaryRequests.Microphone(words));

    // The answers 1 to 6 were discarded: the next after none is 7, and the last is 9.
    [Fact]
    public void TheAnswersOfTheSecretaryAreFoundAfterTheOldOnesAreGone()
    {
        var (m, _) = Open();
        foreach (var n in new[] { 7, 8, 9 }) m.AddLocation($"Secretary-Leo-{n}", holder: Meeting.BuildingService);      // any Item: the name is what is read
        Assert.Equal((7, 9), m.Numbered("Secretary-Leo-", 0));
        Assert.Equal((9, 9), m.Numbered("Secretary-Leo-", 8));
        Assert.Equal((null, 9), m.Numbered("Secretary-Leo-", 9));
        Assert.Equal((null, 0), m.Numbered("Secretary-Anna-", 0));
    }
}
