using System.Text.Json.Nodes;
using Mpai.Cav.Ams;
using Mpai.Cav.Ess;
using Mpai.Cav.Map;

namespace Mpai.Aif.Tests;

// TWO CAVs AT REST BESIDE EACH OTHER, IN OPPOSITE LANES (2027-01-01: "cav stopped after a few metres"): at rest, a CAV's velocity does not say which way it faces, and each took the other for one
// standing ahead in its own lane; both stood for good. The Trajectory says the way the CAV faces.
[Trait("Group", "Fast")]
public class OncomingAtRestTests
{
    private const long At = 1_767_000_000_000;

    private static JsonObject Bed(double east, double north, double heading) => new()
    {
        ["BasicEnvironmentDescriptorsTime"] = EssJson.SimpleTime("T", At), ["BasicEnvironmentObjects"] = new JsonArray(),
        ["EgoSpatialAttitude"] = EssJson.Attitude("ego", At, (east, north, 0), (1, 1, 1), (0, 0, 0),
            new JsonObject { ["Header"] = "OSD-OOR-V1.5", ["OrientationID"] = "ego-O", ["Orientation"] = EssJson.YawPitchRoll(heading) }, EssJson.EnuQualifier("the origin of the Offline Map of the CAV"))
    };

    private static int? LaneOfTheOther(double itFaces)
    {
        var map = new RoadMap("M", 45, 7, [new("S", 0, -100), new("N", 0, 100)], [new("SN", "S", "N", 13.9, 1), new("NS", "N", "S", 13.9, 1)]);
        var offline = JsonNode.Parse(map.ToOfflineMapObject(0))!;
        FullEnvironmentDescription Fed(string who) { var f = new FullEnvironmentDescription(AmsProvider.Fed, new Dictionary<string, string> { ["CAVID"] = who, ["KeepRight"] = "true" }); f.Know(offline); return f; }
        var (a, b) = (Fed("CAV-A"), Fed("CAV-B"));
        var rests = new MotionSelectionPlanning(AmsProvider.Msp, new Dictionary<string, string>()).Plan(b.Describe(Bed(0, 8, itFaces)));      // no Route yet: B stays where it stands
        b.Describe(Bed(0, 8, itFaces)); a.Describe(Bed(0, 0, 90));
        Assert.Null(a.Heard(b.Intention(rests)!));
        var seen = a.Describe(Bed(0, 0, 90))["FullEnvironmentObjects"]!.AsArray().Single(o => (string?)o!["BasicEnvironmentObject"]!["BasicEnvironmentObjectID"] == "CAV-B/CAV-B");
        return (int?)seen!["Placement"]!["Lane"];
    }

    [Fact] public void OneThatFacesTheOtherWayIsInTheOtherLane() => Assert.NotEqual(0, LaneOfTheOther(-90));
    [Fact] public void OneThatFacesTheSameWayIsInTheSameLane() => Assert.Equal(0, LaneOfTheOther(90));

    // 2027-01-01: a CAV stood for a car 57 m away on the next, parallel street: its Lane, 0, is a lane of that street.
    [Theory]
    [InlineData(57, true)]
    [InlineData(0, false)]
    public void OnlyACarOnItsOwnWayHoldsIt(double aside, bool goes)
    {
        var map = new RoadMap("M", 45, 7, [new("S", 0, -100), new("N", 0, 100), new("S2", 57, -100), new("N2", 57, 100)], [new("SN", "S", "N", 13.9, 1), new("SN2", "S2", "N2", 13.9, 1)]);
        var fed = new FullEnvironmentDescription(AmsProvider.Fed); fed.Know(JsonNode.Parse(map.ToOfflineMapObject(0))!);
        var bed = Bed(0, 0, 90);
        bed["BasicEnvironmentObjects"] = new JsonArray(new JsonObject { ["BasicEnvironmentObjectID"] = "T", ["ExistenceConfidence"] = 1.0, ["SpatialAttitude"] = EssJson.Attitude("T", At, (4, -aside, 0), (1, 1, 1), (0, 0, 0), qualifier: EssJson.EgoQualifier()) });
        var seen = fed.Describe(bed); Assert.Equal(0, (int?)seen["FullEnvironmentObjects"]![0]!["Placement"]!["Lane"]);
        var msp = new MotionSelectionPlanning(AmsProvider.Msp, new Dictionary<string, string>());
        msp.Follow(new JsonObject { ["Path"] = new JsonArray(Enumerable.Range(0, 101).Select(k => (JsonNode)new JsonObject { ["PointOfView"] = new JsonObject { ["CartPosition"] = new JsonArray(0.0, (double)k, 0.0), ["Orientation"] = new JsonArray(90.0, 0.0, 0.0) } }).ToArray()) });
        var last = EssJson.Vector(msp.Plan(seen)["Trajectory"]!.AsArray()[^1]!["ExpectedSpaceTime"]!["SpatialAttitude1"]!["Position"]!["CartVelocity"])!.Value;
        Assert.Equal(goes, last.Y > 2);
    }
}
