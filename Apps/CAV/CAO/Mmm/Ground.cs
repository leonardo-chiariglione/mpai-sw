using System.Text.Json.Nodes;

// THE CAVS OF THE PROVING GROUND AND THEIR TESTS (2026-11-29, the author: "it is sufficient to have 3 CAVs waiting. the CAVs should be marked as Alpha, Beta, Gamma and Thalia's
// Persona will choose one. the selected CAV will start making runs"; "it could choose CAVs with different features and for each of them it should also choose the test").
// The three are the same CAV - the Module 1CAV-CAO-V2.0-I01 - whose Motion Selection Planning (1CAV-MSP-V2.0-I01) is set differently: what makes the choice mean something is the
// way each one plans its motion. Each waits on the Entrance Plaza, at its bay, until a User sends it "test <name>"; it then drives the test and tells that User what happened.
static class Ground
{
    public static readonly string[] Names = ["Alpha", "Beta", "Gamma"];

    // What each one is: its features, said to the User, and the settings of its Motion Selection Planning.
    public static (string Features, JsonObject Msp) Profile(string name) => name switch
    {
        "Alpha" => ("Follows the road and the vehicle ahead (Intelligent Driver Model), braking comfortably. It does not take the grip of the road into account.",
                    new JsonObject()),
        "Beta"  => ("Follows the road and the vehicle ahead as Alpha does, but checks each motion it plans against the grip of the road it measures (Ice Condition Analysis).",
                    new JsonObject { ["Constraints"] = "1" }),
        "Gamma" => ("The general planner: keeps clear of everything around it over the next seconds and, where it cannot, brakes as hard as it can.",
                    new JsonObject { ["Planner"] = "SpaceTime" }),
        _ => throw new ArgumentException($"no CAV {name} on the Proving Ground: {string.Join(", ", Names)}")
    };

    // The tests: where the drive goes, the grip of the road during it (null: as it is), what it is called and what is expected.
    public sealed record Test(string Id, string Title, string To, double? Friction, string Expected);
    public static readonly Test[] Tests =
    [
        new("lights", "Red lights in the Town", "Roundabout", null,
            "at each light it meets red or amber with room to stop, it stops before the stop line; it goes on at green"),
        new("ice", "Red lights on ice", "Roundabout", 0.15,
            "the same on a road whose grip is 0.15 (ice): it still stops before the stop line"),
        new("corners", "Corners", "North-West Corner", null,
            "it takes the corners of the Town with a sideways acceleration a passenger accepts (at most 3 m/s2)"),
    ];
    public static Test? TestOf(string id) => Tests.FirstOrDefault(t => string.Equals(t.Id, id, StringComparison.OrdinalIgnoreCase));

    // Where each one waits: on the north side of the Entrance Plaza, facing the street (Proving Ground's frame; make_proving_ground.py: PLAZA -318..-275, 15).
    public static (double X, double Y, double Yaw) Bay(string name) => (-308 + 8 * Array.IndexOf(Names, name), 10, 180);

    // A Message to a User about a test: its words, and its speech when there is one. Named "Ground-<User>-<CAV>-<ms>" so that the User's page finds it.
    public static string MessageId(string user, string cav) => $"Ground-{user}-{cav}-{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}";
}

// What a test drive found, kept as it goes and told at the end.
sealed class TestRecord
{
    public readonly Dictionary<string, (string Signal, double? StoppedAt, bool Crossed)> Lights = [];
    public double MaxLateral;
    public DateTime Started = DateTime.UtcNow;

    public void Stood(string key, string signal, double toLine)
    {
        var x = Lights.GetValueOrDefault(key, (signal, null, false));
        if (x.StoppedAt is null) Lights[key] = (signal, toLine, x.Crossed);
    }
    public void CrossedOnRed(string key, string signal)
    {
        var x = Lights.GetValueOrDefault(key, (signal, null, false));
        if (x.StoppedAt is null) Lights[key] = (signal, null, true);
    }

    public string Say(string cav, Ground.Test test, bool arrived, bool collided, double left)
    {
        var parts = new List<string> { $"{cav}, {test.Title}:" };
        if (test.Id is "lights" or "ice")
        {
            if (Lights.Count == 0) parts.Add("it met no red or amber light on the way.");
            foreach (var (signal, at, crossed) in Lights.Values)
            {
                var junction = signal.Replace("Signal-", "").Replace("-NS", "").Replace("-EW", "").Replace("J", "junction ");
                parts.Add(crossed ? $"at {junction} it crossed the stop line on red."
                        : at is { } d && d >= 0 ? $"at {junction} it stopped {d:0.0} m before the stop line."
                        : at is { } o ? $"at {junction} it stopped {-o:0.0} m beyond the stop line." : $"at {junction} it did not stop.");
            }
        }
        if (test.Id == "corners") parts.Add($"the highest sideways acceleration was {MaxLateral:0.0} m/s2.");
        parts.Add(collided ? "It collided." : arrived ? $"It reached the {test.To} in {(DateTime.UtcNow - Started).TotalSeconds:0} s." : $"It stopped {left:0} m from the {test.To}.");
        var passed = !collided && arrived && (test.Id == "corners" ? MaxLateral <= 3 : Lights.Values.All(l => !l.Crossed && (l.StoppedAt is null or >= 0)));
        parts.Add($"Expected: {test.Expected}. Result: {(passed ? "passed" : "not passed")}.");
        return string.Join(" ", parts);
    }
}
