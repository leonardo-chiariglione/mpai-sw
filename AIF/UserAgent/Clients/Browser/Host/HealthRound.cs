// HEALTH BACK END, THE ROUND (MPAI-AIH V1.1 HSP, 2026-12-18). The Manager chooses the time at which the federated learning round starts; the page of the App shows the status and how
// many Health Front Ends have joined. NOBODY IS NAMED: the host keeps no email, no name, not even a pseudonym of a participant - only the time of the round and a count. In this first
// slice nothing can join yet (the Health Front End comes next), so a round whose time comes with nobody joined is closed.
using System.Text.Json.Nodes;

static class HealthRound
{
    public const string Disclaimer = "The health data used in these tests come from public repositories. They are not associated with the people who take part in the test.";
    private static readonly object Hold = new();
    private static string file = "";

    public static void Start(string root)
    {
        var folder = Path.Combine(root, "Support", "THL-Web", "health");
        Directory.CreateDirectory(folder);
        file = Path.Combine(folder, "round.json");
        _ = Task.Run(async () => { while (true) { Tick(); await Task.Delay(TimeSpan.FromSeconds(20)); } });
    }

    private static JsonObject Read()
    {
        try { if (File.Exists(file) && JsonNode.Parse(File.ReadAllText(file)) is JsonObject o) return o; } catch (System.Text.Json.JsonException) { }
        return new JsonObject { ["At"] = null, ["Joined"] = 0, ["Closed"] = false };
    }
    private static void Write(JsonObject o) => File.WriteAllText(file, o.ToJsonString());

    // when the time has come: nobody joined -> the round is closed; else it runs (the learning is the next slice)
    public static void Tick()
    {
        lock (Hold)
        {
            var o = Read();
            if (o["At"] is not null && o["Closed"]?.GetValue<bool>() != true && DateTime.TryParse((string?)o["At"], null, System.Globalization.DateTimeStyles.RoundtripKind, out var at) && at <= DateTime.UtcNow
                && (int?)o["Joined"] is 0 or null)
            { o["Closed"] = true; Write(o); }
        }
    }

    public static JsonObject State(bool manager)
    {
        lock (Hold)
        {
            var o = Read();
            var at = (string?)o["At"];
            var joined = (int?)o["Joined"] ?? 0;
            var closed = o["Closed"]?.GetValue<bool>() == true;
            var due = at is not null && DateTime.TryParse(at, null, System.Globalization.DateTimeStyles.RoundtripKind, out var t) && t <= DateTime.UtcNow;
            var status = at is null ? "waiting" : closed ? "closed" : due ? "running" : "scheduled";
            return new JsonObject { ["status"] = status, ["at"] = at, ["joined"] = joined, ["manager"] = manager, ["disclaimer"] = Disclaimer };
        }
    }

    // the Manager sets the time (UTC, ISO 8601), or clears it with an empty value; a time in the past is refused
    public static (bool Ok, string? Why) Schedule(string? at)
    {
        lock (Hold)
        {
            var o = Read();
            if (string.IsNullOrWhiteSpace(at)) { o["At"] = null; o["Closed"] = false; Write(o); return (true, null); }
            if (!DateTime.TryParse(at, null, System.Globalization.DateTimeStyles.RoundtripKind, out var t)) return (false, "That is not a time.");
            t = t.ToUniversalTime();
            if (t <= DateTime.UtcNow.AddMinutes(1)) return (false, "The time must be in the future.");
            o["At"] = t.ToString("o"); o["Closed"] = false; Write(o);
            return (true, null);
        }
    }
}
