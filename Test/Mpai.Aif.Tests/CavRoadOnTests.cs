using Mpai.Cav.Map;
using Xunit;

namespace Mpai.Aif.Tests;

// A CAV STARTED AGAIN IN THE MIDDLE OF A ROAD GOES ON THE WAY IT FACES (2027-01-01).
[Trait("Group", "Fast")]
public sealed class CavRoadOnTests
{
    private static readonly RoadMap Map = RoadMap.Grid(seed: 1);
    private static double HeadingOf(RoadSegment s) { var (a, b) = (Map.Point(s.From), Map.Point(s.To)); return Math.Atan2(b.North - a.North, b.East - a.East); }
    // where a vehicle is that has gone part of a segment, on the right-hand lane
    private static (double E, double N) On(RoadSegment s, double part)
    {
        var (a, h) = (Map.Point(s.From), HeadingOf(s)); var d = Map.Length(s) * part;
        return (a.East + d * Math.Cos(h) + Math.Sin(h) * RoadMap.LaneWidth / 2, a.North + d * Math.Sin(h) - Math.Cos(h) * RoadMap.LaneWidth / 2);
    }

    [Theory, InlineData(0.05), InlineData(0.3), InlineData(0.5), InlineData(0.9)]
    public void EveryRoadIsKnownInBothDirections(double part)
    {
        foreach (var s in Map.Segments) { var (e, n) = On(s, part); Assert.Equal(s.Id, Map.RoadOn(e, n, HeadingOf(s))?.Id); Assert.Equal(s.Id, Map.RoadOn(e, n, HeadingOf(s) + 0.2)?.Id); }
    }

    [Fact]
    public void TheRouteBeginsWithThatRoadAndDoesNotTurnBackAtItsEnd()
    {
        var turned = 0; var checkedAll = 0;
        foreach (var s in Map.Segments)
            foreach (var to in Map.WayPoints)
            {
                if (Map.RouteFrom(s, to.Id) is not { } route) continue;
                checkedAll++;
                Assert.Equal(s.Id, route[0].Id); Assert.Equal(to.Id, route[^1].To);
                for (var i = 1; i < route.Count; i++) Assert.Equal(route[i - 1].To, route[i].From);
                if (route.Zip(route.Skip(1)).Any(p => p.First.From == p.Second.To)) turned++;
            }
        Assert.True(checkedAll > 50); Assert.Equal(0, turned);
    }

    [Fact]
    public void OffEveryRoadItIsOnNone() => Assert.Null(Map.RoadOn(-500, -500, 0));
}
