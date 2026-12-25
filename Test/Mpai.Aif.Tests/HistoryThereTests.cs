using System.Text.Json.Nodes;
using Mpai.Pgm;

namespace Mpai.Aif.Tests;

// INTERACTION HISTORY AND "there" (M3367, 2026-12-25).
[Trait("Group", "Fast")]
[Trait("Blocks", "Yes")]
public class HistoryThereTests
{
    [Theory]
    [InlineData("what shows do they have there?")]
    [InlineData("go there")]
    public void APlaceIsMeant(string words) => Assert.True(CxtAim.SaysThere(words));

    [Theory]
    [InlineData("is there a show?")]
    [InlineData("there are three guests")]
    [InlineData("are there any events?")]
    [InlineData("ring the bell")]
    public void NoPlaceIsMeant(string words) => Assert.False(CxtAim.SaysThere(words));
}
