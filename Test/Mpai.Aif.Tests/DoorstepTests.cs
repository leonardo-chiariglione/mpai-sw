using Mpai.Mmm.Server;

namespace Mpai.Aif.Tests;

// "The front door" (2026-12-07): outside, to ring; inside only to open or close it.
[Trait("Group", "Fast")]
public class DoorstepTests
{
    [Theory]
    [InlineData("go to the apartment's front door", true)]
    [InlineData("go to the Apartment front door", true)]
    [InlineData("when the bell rings, go to the front door and open it", false)]
    [InlineData("go to the entrance hall", false)]
    public void TheFrontDoorIsOutsideUnlessItIsToBeOpened(string command, bool outside) => Assert.Equal(outside, AUserAgent.MeansDoorstep(command));
}
