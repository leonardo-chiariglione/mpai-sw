using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;
using Mpai.Cav.Map;

// THE TRAJECTORY AS A WORKFLOW (2026-12-29, the user: "when taxi/cav computes the trajectory, it should produce a workflow. the WF should be validated and implemented").
// DESIGN: the way points of the Route the CAV selected, written in WDL, and checked against the map before they are used. IMPLEMENTATION: the Workflow is carried out leg by leg;
// on a straight leg the distance to the next point only shrinks, so when it grows the point has been passed - or, far from it, the vehicle is off the leg and is stopped.
// EVERY LEG IS REPORTED (2026-12-31, the user: a CAV that stops for an obstacle "is obliged to resume because the module is expecting a report on the current leg"): passed, off the leg, or held - standing
// for HeldAfter seconds, and by what. A leg that is held is not over: the Workflow orders the car to resume, which it is made to do as soon as nothing is in its way, and the report is waited for again.
static class Trajectory
{
    // The design is good only if every leg is a road of the map in its direction, each leg joins the next and the last one ends at the destination. Null when it is good.
    public static string? Fault(RoadMap map, IReadOnlyList<RoadSegment> route, string destination)
    {
        if (route.Count == 0) return "it has no legs";
        for (var i = 0; i < route.Count; i++)
        {
            if (!map.Segments.Any(s => s.From == route[i].From && s.To == route[i].To)) return $"leg {i + 1} is not a road of the map in that direction";
            if (i > 0 && route[i - 1].To != route[i].From) return $"leg {i} does not join leg {i + 1}";
        }
        return route[^1].To == destination ? null : "it does not end at the destination";
    }

    public static string Workflow(IReadOnlyList<RoadSegment> route)
    {
        var text = new StringBuilder("workflow CAV-Trajectory over 1CAV-CAO-V2.0-I01\n\non Start:\n");
        for (var i = 0; i < route.Count; i++)
            text.Append($"\n    # leg {i + 1} of {route.Count}\n    set Point = \"{route[i].To}\"\n    display Point\n    acquire Report (OSD-BTO-V1.5)\n")
                .Append("    branch on Report contains \"held\" {\n        set Point = \"resume\"\n        display Point\n        acquire Report (OSD-BTO-V1.5)\n    }\n")
                .Append("    branch on Report contains \"off the leg\" {\n        set Point = \"stop\"\n        display Point\n    }\n");
        return text.Append("\n    # the destination: stop\n    set Point = \"stop\"\n    display Point\n\non Stop:\n").ToString();
    }

    // What the steps act on: "display Point" gives the next point, "resume" (the leg is held: go on as soon as the way is free) or "stop"; "acquire Report" says how the leg went.
    // resume: looks at what holds the car, once; takes away what is not there; returns what it is, and whether it is really there.
    public static async Task CarryOutAsync(string workflow, RoadMap map, Func<(double X, double Y, double Yaw)?> vehicle, Func<double> speed, Func<Task<(string What, bool There)>> resume,
                                           Func<string, int, Task> waits, Action<string> stop, CancellationToken until)
    {
        const double Near = 10, Grown = 2, Reached = 2, HeldAfter = 10, LookEvery = 2;
        WayPoint? point = null; var stopped = false; var resuming = false;
        var devices = new Mpai.Ua.DeviceRegistry()
            .RegisterAcquire("OSD-BTO-V1.5", async (bool _, string? _) =>
            {
                var nearest = double.MaxValue; DateTime? standing = null; var looked = DateTime.MinValue; string? told = null;
                while (!stopped && point is { } p)
                {
                    until.ThrowIfCancellationRequested();
                    if (vehicle() is { } at)
                    {
                        var far = Math.Sqrt(Math.Pow(at.X - p.East, 2) + Math.Pow(at.Y - p.North, 2));
                        nearest = Math.Min(nearest, far);
                        if (far <= Reached || far > nearest + Grown)
                        {
                            var passed = nearest <= Near;
                            var said = string.Create(CultureInfo.InvariantCulture, $"{p.Id} {(passed ? "passed" : "off the leg")}: nearest {nearest:0} m, now {far:0} m");
                            Console.WriteLine($"  trajectory: {said}");
                            return Text(said);
                        }
                    }
                    if (speed() > 0.3)
                    {
                        if (told is not null) { Console.WriteLine($"  trajectory: on the way to {p.Id} again"); told = null; }
                        standing = null;
                    }
                    else
                    {
                        standing ??= DateTime.UtcNow; var held = (DateTime.UtcNow - standing.Value).TotalSeconds;
                        if (held >= HeldAfter && !resuming)
                        {
                            var (by, there) = await resume(); var said = $"{p.Id} held for {held:0} s by {by}{(there ? "" : ": it is not there")}";
                            Console.WriteLine($"  trajectory: {said}"); return Text(said);
                        }
                        // the order to resume stands until the leg is over: what holds the car is looked at again and again, and what is not there is taken away
                        if (resuming && (DateTime.UtcNow - looked).TotalSeconds > LookEvery)
                        {
                            looked = DateTime.UtcNow; var (by, there) = await resume(); var now = $"{by}{(there ? "" : ": it is not there, the car goes on")}";
                            if (now != told) { Console.WriteLine($"  trajectory: {p.Id} held by {now}"); told = now; }
                            if (there) await waits(by, (int)held);
                        }
                    }
                    await Task.Delay(100, until);
                }
                return Text("stopped");
            })
            .RegisterPresent("leg", shown =>
            {
                if (shown.TryGetValue("Display", out var next) && !stopped)
                {
                    if (next == "stop") { stopped = true; stop("the trajectory's Workflow says stop"); }
                    else if (next == "resume") resuming = true;
                    else { point = map.WayPoints.First(w => w.Id == next); resuming = false; }
                }
                return Task.CompletedTask;
            });
        await new Mpai.Ua.WorkflowInterpreter(null!, devices).RunAsync(new Mpai.Wdl.WorkflowReader().Read(workflow), until);      // no step asks a Controller anything
    }

    private static string Text(string said) => Mpai.Core.MpaiJson.ToJson(Mpai.Core.BasicTextObject.FromText(said));
}
