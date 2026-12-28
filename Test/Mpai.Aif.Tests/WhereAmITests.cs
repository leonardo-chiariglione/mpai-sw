using Mpai.Mmm;
using Mpai.Mmm.Client;
using Mpai.Mmm.Server;
using Mpai.Pgm;
using Xunit;

namespace Mpai.Aif.Tests;

// "WHERE ARE YOU" (2026-12-26): asked in the Library, Pete answered "I am outside the Apartment" - its position, counted from the middle of the room, was read as metres of the world.
[Collection("MmmMeeting")]
public sealed class WhereAmITests
{
    [Theory]
    [InlineData("Library", "inside the Library")]
    [InlineData("Apt-Studio", "inside the Apartment")]
    public void TheAUserIsToldWhereItIsInMetresOfTheWorld(string location, string words)
    {
        var m = new MInstance(Repository.Schemas);
        var world = World.Setup(m, Repository.Root);
        m.AddUser("Pete", "human");
        m.AddItem("Pete-Persona", "OSD-3DO-V1.5", "Pete", location, 0, 0);
        var at = AUserAgent.Placed(m, "Pete")!;
        Assert.Contains(words, Space.Describe(Space.OfWorld(world, m.ID, (_, _) => [], _ => true), (double)at["X"]!, (double)at["Y"]!));
    }
}
