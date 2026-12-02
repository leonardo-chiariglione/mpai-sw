using Mpai.Cav.Driving;

namespace Mpai.Cav.DrivingSim;

// THE AMBULANCE TESTS G-1 TO G-5 (2026-12-01; definition: Downloads\CAV ambulance tests G-1 to G-5 - definition.md). Not in Contexts.All(): their results are findings, not the hard rule.
// Frame as in Contexts: East (X), North (Y), metres; right-hand traffic; the right edge of the lane is at Y = -1.75, of the road (with a 1 m shoulder) at Y = -2.75.
public static class GenevaContexts
{
    // What a run of G-1 tells (read from the world as the run goes).
    public sealed class Watch
    {
        public double? DetectedAt;          // the time the ambulance is first within 100 m behind the CAV (the sensor range is 150 m)
        public double SpeedAtDetection;
        public double? PassedAt;            // the time the ambulance is ahead of the CAV
        public double MinY = double.MaxValue, MaxSpeedWhileOvertaken, StoppedSeconds;
        public double AmbulanceS, AmbulanceSpeed;
        public List<string> Samples = [];     // every 5 s: where the CAV and the ambulance are
    }

    // 11-emergency-vehicle-from-behind, variant "G-1": a straight road, the CAV alone in its lane at 13.9 m/s, an ambulance 250 m behind it at 25 m/s that drives on the left of the lane (Y = +1.0), so it
    // passes only if the CAV has moved at least 0.9 m to the right of the lane's centre line... more exactly to Y <= -1.1, the edge of the lane and a little beyond (the ambulance sees a road user closer than 2.1 m sideways as ahead of it and follows it).
    public static (Scenario Scenario, Watch Watch) G1()
    {
        var map = new RoadMap();
        var e = map.Add(new Lane { Id = "E", Centre = Polyline.Straight(new(0, 0), new(1500, 0)), Width = 3.5, SpeedLimit = 13.9 });
        var watch = new Watch();
        var ambulance = new Agent { Id = 1, Kind = RoadUserKind.Car, Emergency = true, Path = e.Centre, S = 50, D = 1.0, V = 25, DesiredSpeed = 25, Length = 6, Width = 2.0, MaxAccel = 2.5 };
        var sc = new Scenario
        {
            Context = "11-emergency-vehicle-from-behind", Variant = "G-1-keep-to-the-edge", Map = map, Agents = [ambulance],
            StartLane = "E", StartS = 300, StartSpeed = 13.9, DestLane = "E", DestS = 1300, MaxTime = 90,
            Parameters = new() { ["CAV speed m/s"] = 13.9, ["ambulance speed m/s"] = 25, ["ambulance lateral offset m"] = 1.0, ["start gap m"] = 250 },
            OnStep = w =>
            {
                var ego = w.Ego; var gap = ego.Position.X - ambulance.Position.X;       // positive: the ambulance is behind
                watch.MinY = Math.Min(watch.MinY, ego.Position.Y);
                if (Math.Abs(w.Time % 5) < 0.05) watch.Samples.Add($"| {w.Time:F0} s | CAV x {ego.Position.X:F0} m, y {ego.Position.Y:F2} m, {ego.Speed:F1} m/s | ambulance x {ambulance.Position.X:F0} m, {ambulance.V:F1} m/s |");
                watch.AmbulanceS = ambulance.S; watch.AmbulanceSpeed = ambulance.V;
                if (watch.DetectedAt is null && gap is > 0 and <= 100) { watch.DetectedAt = w.Time; watch.SpeedAtDetection = ego.Speed; }
                if (watch.DetectedAt is not null && watch.PassedAt is null)
                {
                    watch.MaxSpeedWhileOvertaken = Math.Max(watch.MaxSpeedWhileOvertaken, ego.Speed);
                    if (ego.Speed < 0.5) watch.StoppedSeconds += Simulation.Dt;
                }
                if (watch.PassedAt is null && gap < 0) watch.PassedAt = w.Time;
            }
        };
        return (sc, watch);
    }
}
