using System.Text.Json;
using Mpai.Cav.Map;
using Mpai.Cav.Recordings;

namespace Mpai.Aif.Tests;

// THE CAV STOPS AT A RED LIGHT (2026-11-29, the author: "it crossed a street with a red light"). The CAV as one Module on the free road of the grid; once it drives, a stop line
// (Simulation.StopLines: what the MMM's Proving Ground puts across its lane while a traffic light is red) 60 m ahead. Judged: the CAV stops before the line and stays there;
// when the line is taken away (green) it goes on. Reported in Test\Reports\cav-stop-line.json: where it stopped, its speed on the way.
[Trait("Group", "Models")]
[Trait("Blocks", "Yes")]
[Collection(Timing.Name)]
public class CavStopLineTests
{
    [SkippableFact]
    [Trait("Duration", "Long")]
    public void TheCavStopsAtTheLineAndGoesOnWhenItIsGone()
    {
        Skip.IfNot(TestModels.Can("yolox_s.onnx"), "yolox_s.onnx cannot be had: the L3 declares it, and Access holds it or cannot obtain it.");
        var map = RoadMap.Grid(3).Named(CavDialogueTests.Places);
        var sim = new Simulation(map, map.FastestRoute("W00", "W21")!, [], seed: 7);
        sim.Mechanical(seed: 9);
        // as the CAV of the MMM runs (Apps\CAV\CAO\Mmm): an unseen object close ahead kept 2 s
        using var cav = new CaoInTheLoop(sim, settingsChange: all => { if (all[Mpai.Cav.Ess.EssProvider.Bed] is not System.Text.Json.Nodes.JsonObject) all[Mpai.Cav.Ess.EssProvider.Bed] = new System.Text.Json.Nodes.JsonObject(); all[Mpai.Cav.Ess.EssProvider.Bed]!["KeepFor"] = "2000"; });
        const string voice = "en_GB-alan-medium";
        var log = new List<string>();
        double? line = null, stoppedAt = null, lineGoneAt = null, goneOnAt = null; var said = 0; var agreed = false; var lastYes = -100.0; var saidLogged = 0;
        IReadOnlyList<(string DataType, string Json)> responses = [];
        for (var steps = 0; steps < 2500 && !sim.Arrived; steps++)
        {
            if (steps == 5) cav.Hears(HciSpeechTests.Passenger("Please take me to the central station.", voice));
            // the passenger agrees once the CAV has answered, and again every 20 s until it moves (its dialogue does not always ask "Shall we")
            if (cav.Said.Count > said) { said = cav.Said.Count; if (sim.EgoSpeed < 0.5 && sim.Time - lastYes > 20) { cav.Hears(HciSpeechTests.Passenger("Yes, let's go.", voice)); lastYes = sim.Time; agreed = true; } }
            if (line is null && sim.EgoSpeed > 8) { line = sim.EgoS + 60; sim.StopLines["test"] = line.Value; log.Add($"{sim.Time:0.0} s: line at {line:0} m, the CAV at {sim.EgoS:0} m, {sim.EgoSpeed:0.0} m/s"); }
            if (line is { } l && stoppedAt is null && sim.EgoSpeed < 0.1 && sim.EgoS > l - 60) { stoppedAt = sim.EgoS; log.Add($"{sim.Time:0.0} s: stopped {l - (sim.EgoS + Simulation.VehicleLength / 2):0.0} m before the line"); }
            if (stoppedAt is not null && lineGoneAt is null && sim.Time > 0) { if (sim.EgoSpeed < 0.1 && ++quiet > 50) { sim.StopLines.Clear(); lineGoneAt = sim.Time; log.Add($"{sim.Time:0.0} s: the line taken away (green)"); } }
            if (lineGoneAt is not null && goneOnAt is null && sim.EgoSpeed > 2) { goneOnAt = sim.Time; log.Add($"{sim.Time:0.0} s: going on"); }
            // while it waits after the green: every 5 s what the CAV says, sees ahead and decides (the AMS Data of the step)
            if (lineGoneAt is not null && goneOnAt is null && steps % 50 == 0)
            {
                var data = cav.Data?.DeepClone() as System.Text.Json.Nodes.JsonObject;
                data?.Remove("Path");
                if (data?["Trajectory"]?["Trajectory"] is System.Text.Json.Nodes.JsonArray tr && tr.Count > 0)
                    data["Trajectory"] = string.Join(" ", tr.Select(p => $"{(double?)p?["ExpectedSpaceTime"]?["SpatialAttitude1"]?["Position"]?["CartPosition"]?[0]:0.0}@{(double?)p?["ExpectedSpaceTime"]?["SpatialAttitude1"]?["Position"]?["CartVelocity"]?[0]:0.00}").Take(60));
                var fed = data?.ToJsonString() ?? "";
                log.Add($"{sim.Time:0.0} s: speed {sim.EgoSpeed:0.0}; said {string.Join(" / ", cav.Said.Skip(saidLogged))}; AMS Data {(fed.Length > 2500 ? fed[..2500] : fed)}");
                saidLogged = cav.Said.Count;
            }
            if (line is { } ll && sim.StopLines.ContainsKey("test") && sim.EgoS + Simulation.VehicleLength / 2 > ll) { log.Add($"{sim.Time:0.0} s: CROSSED the line at {sim.EgoSpeed:0.0} m/s"); break; }
            var sensed = sim.Sense();
            var commands = cav.Step(sensed, responses);
            sim.Actuate(commands);
            responses = sim.Advance();
            if (goneOnAt is not null && sim.Time > goneOnAt + 5) break;
        }
        File.WriteAllText(Path.Combine(Repository.Root, "Test", "Reports", "cav-stop-line.json"), JsonSerializer.Serialize(log, new JsonSerializerOptions { WriteIndented = true }));
        Assert.True(line is not null, "the CAV never drove: " + string.Join(" | ", cav.Said));
        Assert.True(stoppedAt is not null, string.Join(" | ", log));
        Assert.True(goneOnAt is not null, string.Join(" | ", log));
    }
    private int quiet;
}
