namespace Mpai.Cav.Map;

// WHO GOES FIRST WHERE THERE ARE NO LIGHTS (2027-01-01: at the turning to the Stadium a CAV turned left across the lane of another that came straight on, and both stood there for good). From the roads
// that meet at a way point, and how the CAV comes in and goes out, the lanes whose cars go before it:
//   - who turns left gives way to who comes the other way;
//   - who comes out of a side street - its road ends there, and another goes through - gives way to both directions of that other;
//   - at a crossing of equals, who comes from the right goes first. Traffic keeps to the right.
// Headings are radians, anticlockwise from east.
public static class GiveWay
{
    // A lane to be looked along: from Near, a little beyond the middle of the junction, back to Far, where its cars come from.
    public sealed record Lane(string Why, (double East, double North) Near, (double East, double North) Far);

    private static double Angle(double a) => Math.IEEERemainder(a, 2 * Math.PI);
    private static bool About(double a, double b) => Math.Abs(Angle(a - b)) < Math.PI / 5;

    public static IReadOnlyList<Lane> Lanes(RoadMap map, string junction, double headingIn, double headingOut, double look = 65)
    {
        var j = map.Point(junction);
        double Heading(RoadSegment s) { var (a, b) = (map.Point(s.From), map.Point(s.To)); return Math.Atan2(b.North - a.North, b.East - a.East); }
        var into = map.Segments.Where(s => s.To == junction).Select(s => (Segment: s, Heading: Heading(s))).ToList();
        if (into.Count < 3) return [];                                   // a bend, or a place along a road
        var outOf = map.Segments.Where(s => s.From == junction).Select(Heading).ToList();
        bool Goes(double h) => outOf.Any(o => About(o, h));
        // the road of who comes with this heading ends here, while the one across goes through
        bool Side(double h) => !Goes(h) && Goes(h + Math.PI / 2) && Goes(h - Math.PI / 2);

        var turn = Angle(headingOut - headingIn);
        var (left, right) = (turn > Math.PI / 5, turn < -Math.PI / 5);
        var mine = Side(headingIn);
        var lanes = new List<Lane>();
        foreach (var (segment, h) in into)
        {
            var why = About(h, headingIn + Math.PI) ? left ? "the other way" : null
                    : About(h, headingIn + Math.PI / 2) ? !right && (mine || !Side(h)) ? "from the right" : null
                    : About(h, headingIn - Math.PI / 2) ? mine && !Side(h) ? "from the left" : null
                    : null;
            if (why is null) continue;
            // back along the road as far as it goes straight on, look metres at most
            var back = 0.0; var at = segment;
            while (back < look)
            {
                back += map.Length(at);
                if (map.Segments.FirstOrDefault(s => s.To == at.From && s.From != at.To && About(Heading(s), h)) is not { } before) break;
                at = before;
            }
            back = Math.Min(back, look);
            var (ux, uy) = (Math.Cos(h), Math.Sin(h)); var half = RoadMap.LaneWidth / 2;
            (double, double) P(double along) => (j.East + ux * along + uy * half, j.North + uy * along - ux * half);      // along its own right-hand lane
            lanes.Add(new Lane(why, P(4), P(-back)));
        }
        return lanes;
    }
}
