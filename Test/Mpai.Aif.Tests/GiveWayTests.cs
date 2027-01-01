using Mpai.Cav.Map;

namespace Mpai.Aif.Tests;

// WHO GOES FIRST AT A JUNCTION WITHOUT LIGHTS (2027-01-01: two CAVs ended on the same spot at the turning to the Stadium, one turning left across the lane of the other).
[Trait("Group", "Fast")]
public class GiveWayTests
{
    private const double East = 0, North = Math.PI / 2, West = Math.PI, South = -Math.PI / 2;

    // A main street from west to east, a side street to the south at T (the Stadium's), a crossing of equals at X.
    private static RoadMap Map()
    {
        WayPoint[] points = [new("A", 0, 0), new("T", 100, 0), new("S", 100, -40), new("X", 200, 0), new("N", 200, 80), new("B", 200, -80), new("E", 300, 0)];
        RoadSegment[] roads = [.. new[] { ("A", "T"), ("T", "S"), ("T", "X"), ("X", "N"), ("X", "B"), ("X", "E") }
            .SelectMany(r => new[] { new RoadSegment(r.Item1 + r.Item2, r.Item1, r.Item2, 13.9, 1), new RoadSegment(r.Item2 + r.Item1, r.Item2, r.Item1, 13.9, 1) })];
        return new RoadMap("T", 45, 7, points, roads);
    }
    private static string Who(string at, double into, double outOf) => string.Join(", ", GiveWay.Lanes(Map(), at, into, outOf).Select(l => l.Why).Order());

    [Fact]
    public void OnTheMainStreetOnlyWhoTurnsLeftGivesWay()
    {
        Assert.Equal("the other way", Who("T", West, South));      // from the east, left into the side street: the CAV that did not
        Assert.Equal("", Who("T", East, East));                    // the one that came straight on goes first
        Assert.Equal("", Who("T", West, West));
        Assert.Equal("", Who("T", East, South));                   // right into the side street crosses nobody
    }

    // 2027-01-01: on the street that ends at the Square, facing it, the CAV told to go to the Stadium had to turn back along the street it was on.
    [Fact]
    public void WhereTheStreetEndsTheRouteTurnsBack()
    {
        var map = Map(); RoadSegment Road(string id) => map.Segments.First(s => s.Id == id);
        Assert.True(map.TurnsBack(map.RouteFrom(Road("TS"), "E")!));       // into the end of the side street, then out of it again
        Assert.False(map.TurnsBack(map.RouteFrom(Road("ST"), "E")!));      // turned round, no more
        Assert.False(map.TurnsBack(map.RouteFrom(Road("AT"), "E")!));
        foreach (var by in new[] { "Time", "Distance", "Turns" }) Assert.NotEqual("TA", RouteCriteria.Best(map, "T", "A", by, Road("AT"))?[0].Id);      // a place behind: not straight back
    }

    [Fact]
    public void OutOfTheSideStreetBothDirectionsGoFirst()
    {
        Assert.Equal("from the left, from the right", Who("T", North, West));
        Assert.Equal("from the left", Who("T", North, East));      // to the right only who comes from the left is met
    }

    [Fact]
    public void AtACrossingOfEqualsTheRightGoesFirst()
    {
        Assert.Equal("from the right", Who("X", East, East));
        Assert.Equal("from the right, the other way", Who("X", East, North));
        Assert.Equal("", Who("X", East, South));
        Assert.Equal("", Who("S", South, North));                  // the end of a road is no junction
    }

    [Fact]
    public void TheLaneLookedAlongIsTheOneItsCarsDriveIn()
    {
        var lane = Assert.Single(GiveWay.Lanes(Map(), "T", West, South));
        Assert.Equal(-RoadMap.LaneWidth / 2, lane.Near.North, 3);      // eastbound cars keep to the south side
        Assert.True(lane.Near.East > 100 && lane.Far.East is > 34 and < 36, $"{lane}");
    }
}
