using System.Text.Json.Nodes;

using Mpai.Cav.Ess;
using Mpai.Cav.Map;
using Mpai.Cav.Mas;
using Mpai.Cav.Recordings;

namespace Mpai.Aif.Tests;

// N-62 (night 2026-12-03): A DIAGNOSTIC, NOT A JUDGEMENT. The scenario of MasEndToEndTests.Step7EndToEnd on ice in freezing snow, alone, with a line per step: the time, the ego's
// place, speed and acceleration, the true gap, the friction the MAS answered, the nearest object ahead in the lane as the ESS describes it. Runs only when MPAI_N62_DIAG=1.
[Trait("Group", "Models")]
[Trait("Blocks", "Yes")]
[Collection(Timing.Name)]
public class N62IceDiagnostic
{
    [SkippableFact]
    [Trait("Duration", "Long")]
    public void IceScenarioStepByStep()
    {
        Skip.IfNot(Environment.GetEnvironmentVariable("MPAI_N62_DIAG") == "1", "a diagnostic of N-62: MPAI_N62_DIAG=1 runs it");
        var map = RoadMap.Grid(3);
        var route = map.FastestRoute("W00", "W21")!;
        var sim = new Simulation(map, route, [new ScenarioVehicle("ahead", 0, 45, [(0, 13.0), (8, 6.0), (14, 0.0)], CameraRenderer.Silver)], seed: 7, egoSpeed: 12)
            { Surface = [(100, 300, 0.15)], Weather = (-3, 2) };
        sim.Mechanical(seed: 9);
        using var ess = new EssInTheLoop();
        ess.Know(sim.Map.ToOfflineMapObject(0));
        using var mas = new MasInTheLoop(sim.Path.At(0).Heading * 180 / Math.PI);
        using var ams = new AmsInTheLoop(sim, "W21");
        var lines = new List<string> { "t s; egoS m; v m/s; a m/s2; true gap m; lead v m/s; mu; ESS ahead X m; ESS ahead Vx m/s; track; misses-like (lastObserved age ms)" };
        IReadOnlyList<(string DataType, string Json)> responses = [];
        JsonNode? answer = null;
        for (var steps = 0; steps < 900 && !sim.Arrived && !sim.Collided; steps++)
        {
            var sensed = sim.Sense();
            var attitude = mas.Sense(sensed, responses);
            var toEss = sensed.Messages.Where(m => m.DataType is not MasTypes.SpatialData).Prepend((MasTypes.Attitude, attitude.ToJsonString())).ToList();
            var (bed, alerts) = ess.Step(new Simulation.Sensed(toEss, sensed.Truth, sensed.FrameMs));
            var message = ams.Step(bed!, alerts, answer, sensed.FrameMs);
            List<(string DataType, string Json)> commands = [];
            if (message is not null) (answer, commands) = mas.Answer(message);

            var mu = (double?)answer?["MASMessage"]?["RoadState"]?["SurfaceCondition"]?["FrictionCoefficientEstimate"];
            var nearest = (bed?["BasicEnvironmentObjects"] as JsonArray ?? []).OfType<JsonObject>()
                .Select(o => (Id: (string?)o["BasicEnvironmentObjectID"], P: EssJson.Vector(o["SpatialAttitude"]?["Position"]?["CartPosition"]), V: EssJson.Vector(o["SpatialAttitude"]?["Position"]?["CartVelocity"]),
                              Age: (long?)(o["LastObserved"]?["SimpleTimeData"]?[0]?["StartTime"])))
                .Where(x => x.P is { } p && p.X > 0 && Math.Abs(p.Y) < 1.75).OrderBy(x => x.P!.Value.X).FirstOrDefault();
            var lead = sim.Around().FirstOrDefault(x => x.Id == "ahead");
            lines.Add(FormattableString.Invariant($"{sim.Time:0.0}; {sim.EgoS:0.0}; {sim.EgoSpeed:0.00}; {sim.EgoAcceleration:0.00}; {sim.GapAhead():0.0}; {lead.Speed:0.0}; {mu:0.00}; {nearest.P?.X:0.0}; {nearest.V?.X:0.00}; {nearest.Id}; {(nearest.Age is { } a ? sensed.FrameMs - a : null)}"));
            sim.Actuate(commands);
            responses = sim.Advance();
        }
        lines.Add(sim.Collided ? "COLLISION" : sim.Arrived ? "ARRIVED" : "END");
        var dir = Path.Combine(Repository.Root, "Test", "Results", "2026-12-03", "n62");
        Directory.CreateDirectory(dir);
        File.WriteAllLines(Path.Combine(dir, "ice-diagnostic.csv"), lines);
    }
}
