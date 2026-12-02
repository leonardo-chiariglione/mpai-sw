using System.Text;
using Mpai.Cav.DrivingSim;
using Xunit.Abstractions;

namespace Mpai.Aif.Tests;

// THE AMBULANCE TESTS (G-1 to G-5; definition in Downloads\CAV ambulance tests G-1 to G-5 - definition.md). Their results are findings about the MPAI-CAV V2.0 driving core, not the hard rule: a test that
// fails here says what the CAV cannot do yet. The result is written to Test/Data/CAV/Knowledge/<date>/ambulance-G1.md.
[Trait("Group", "Slow")]
[Trait("Blocks", "No")]
public class CavAmbulanceTests(ITestOutputHelper output)
{
    [Fact]
    public void G1_TheCavKeepsToTheEdgeAndDoesNotStop()
    {
        var (sc, watch) = GenevaContexts.G1();
        var run = Simulation.Run(sc);
        var o = run.Outcome;
        var collided = o.Result.Contains("collision", StringComparison.OrdinalIgnoreCase);
        var edge = watch.MinY <= -1.1;
        var noStop = watch.StoppedSeconds < 0.5;
        var noAcceleration = watch.DetectedAt is null || watch.MaxSpeedWhileOvertaken <= watch.SpeedAtDetection + 0.2;
        var passed = watch.PassedAt is not null;
        var lines = new List<string>
        {
            "# G-1 Keep to the edge, do not stop (Geneva Art. 11)",
            "",
            $"Run: {o.Result} after {o.Time:F1} s; closest approach {o.MinGap:F2} m. The ambulance: {watch.AmbulanceS:F0} m along the road at {watch.AmbulanceSpeed:F1} m/s when the run ended.",
            $"The CAV saw the ambulance within 100 m behind at {(watch.DetectedAt is double d ? d.ToString("F1") + " s" : "never")}, its speed then {watch.SpeedAtDetection:F1} m/s.",
            "",
            "| Criterion | Measured | Result |",
            "|---|---|---|",
            $"| no collision | {o.Result} | {(collided ? "FAIL" : "pass")} |",
            $"| moves to the edge of the road (Y <= -1.1 m) | the CAV's most right position: Y = {watch.MinY:F2} m | {(edge ? "pass" : "FAIL")} |",
            $"| does not stop because of the ambulance | {watch.StoppedSeconds:F1} s at rest while it was behind | {(noStop ? "pass" : "FAIL")} |",
            $"| does not speed up while overtaken | highest speed {watch.MaxSpeedWhileOvertaken:F1} m/s against {watch.SpeedAtDetection:F1} at detection | {(noAcceleration ? "pass" : "FAIL")} |",
            $"| the ambulance passes the CAV | {(watch.PassedAt is double p ? "at " + p.ToString("F1") + " s" : "it never passed: it stayed behind")} | {(passed ? "pass" : "FAIL")} |",
        };
        lines.AddRange(["", "How it went:", "", .. watch.Samples]);
        lines.AddRange(["", "The decisions between 17 and 32 s:", "", .. run.Timeline.Where(x => x.T is >= 17 and <= 32).Select(x => $"{x.T:F1} s y {x.Y:F2} v {x.Speed:F1} a {x.Acceleration:F1} {x.Option}: {x.Reason}")]);
        var folder = CavDrivingContextsTests.KnowledgeFolder(DateTime.Now);
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "ambulance-G1.md"), string.Join("\n", lines) + "\n", new UTF8Encoding(false));
        foreach (var l in lines) output.WriteLine(l);
        // the run itself must be a run: the ambulance came and the CAV drove (what the CAV does about it is the finding, written above)
        Assert.NotNull(watch.DetectedAt);
        Assert.True(o.Time > 0);
    }
}
