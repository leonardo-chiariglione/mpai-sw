using System.Collections.Concurrent;
using Mpai.Cav.Map;

namespace Mpai.Aif.Tests;

// EVERY LEG OF A CAV'S TRAJECTORY IS REPORTED (2026-12-31, Apps/CAV/CAO/Mmm/Trajectory.cs): passed, held - and by what - or off the leg. A car that is held is made to resume as soon as nothing is in
// its way: the Workflow waits for the leg to be completed.
[Trait("Group", "Fast")]
public class CavTrajectoryTests
{
    private sealed class Road
    {
        public double X, Speed = 20; public bool Blocked, There = true; public string? Stopped; public int Resumed; public readonly ConcurrentQueue<string> Waits = new();
        public static readonly RoadMap Map = new("road", 0, 0, [new WayPoint("A", 0, 0), new WayPoint("B", 30, 0), new WayPoint("C", 60, 0)],
            [new RoadSegment("A-B", "A", "B", 10, 1), new RoadSegment("B-C", "B", "C", 10, 1)]);
        public async Task DriveAsync(double blockedAt, double until, Func<double, Task>? held = null)
        {
            using var end = new CancellationTokenSource(TimeSpan.FromSeconds(40));
            var segments = Map.Segments;
            var work = Trajectory.CarryOutAsync(Trajectory.Workflow(segments), Map, () => (X, 0, 0), () => Speed,
                () => { Resumed++; if (!There) Blocked = false; return Task.FromResult((There ? "a car" : "something its sensing believes to be there", There)); },
                (by, s) => { Waits.Enqueue(by); return Task.CompletedTask; }, why => Stopped = why, end.Token);
            while (!work.IsCompleted && X < until)
            {
                if (Blocked && X >= blockedAt) { Speed = 0; if (held is not null) await held(X); } else { Speed = 20; X += 1; }
                await Task.Delay(50);
            }
            await work;
        }
    }

    [Fact]
    public async Task ACarStandingForNothingIsReportedAndResumes()
    {
        var road = new Road { Blocked = true, There = false };
        await road.DriveAsync(45, 80);
        Assert.InRange(road.Resumed, 1, 2); Assert.Empty(road.Waits);
        Assert.Contains("Workflow says stop", road.Stopped);      // the destination: the last leg was completed
    }

    [Fact]
    public async Task ACarHeldBySomethingThatIsThereWaitsAndGoesOnWhenItIsGone()
    {
        var road = new Road { Blocked = true }; var since = DateTime.UtcNow;
        await road.DriveAsync(15, 80, _ => { if ((DateTime.UtcNow - since).TotalSeconds > 16) road.Blocked = false; return Task.CompletedTask; });
        Assert.True(road.Resumed >= 2); Assert.NotEmpty(road.Waits); Assert.NotNull(road.Stopped);
    }
}
