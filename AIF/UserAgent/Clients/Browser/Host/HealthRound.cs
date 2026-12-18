// HEALTH BACK END, THE ROUND (MPAI-AIH V1.1 HSP, 2026-12-18). The Manager chooses the time at which the federated learning round starts; the page of the App shows the status and how
// many Health Front Ends have joined. NOBODY IS NAMED: the host keeps no email, no name, not even a pseudonym of a participant - only the time of the round and a count. In this first
// slice nothing can join yet (the Health Front End comes next), so a round whose time comes with nobody joined is closed.
using System.Security.Cryptography;
using System.Text;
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
        JsonObject o;
        try { o = File.Exists(file) && JsonNode.Parse(File.ReadAllText(file)) is JsonObject f ? f : new JsonObject(); } catch (System.Text.Json.JsonException) { o = new JsonObject(); }
        var changed = false;
        if (!o.ContainsKey("At")) { o["At"] = null; changed = true; }
        if (o["Joins"] is not JsonArray) { o["Joins"] = new JsonArray(); changed = true; }
        if (o["Closed"] is null) { o["Closed"] = false; changed = true; }
        if ((string?)o["Salt"] is not { Length: > 0 }) { o["Salt"] = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)); changed = true; }
        if (changed) Write(o);
        return o;
    }
    private static void Write(JsonObject o) => File.WriteAllText(file, o.ToJsonString());

    // when the time has come: nobody joined -> the round is closed; else it runs (the learning is the next slice)
    public static void Tick()
    {
        lock (Hold)
        {
            var o = Read();
            if (o["At"] is not null && o["Closed"]?.GetValue<bool>() != true && DateTime.TryParse((string?)o["At"], null, System.Globalization.DateTimeStyles.RoundtripKind, out var at) && at <= DateTime.UtcNow
                && Joins(o).Count == 0)
            { o["Closed"] = true; Write(o); }
        }
    }

    private static JsonArray Joins(JsonObject o) => o["Joins"] as JsonArray ?? new JsonArray();

    // WHO JOINED IS NOT KEPT: a join holds only the AIM and the data chosen and a mark made of the person's email and a secret of this file (HMAC-SHA256), which lets a person withdraw
    // their own join and stops a second one. The mark is never sent to a page, and the host cannot be asked who joined.
    private static string Mark(JsonObject o, string email)
    {
        var salt = (string)o["Salt"]!;
        return Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes(salt), Encoding.UTF8.GetBytes(email.Trim().ToLowerInvariant())));
    }

    // what the person who asks has chosen, if they joined: only their own join is ever given back
    public static JsonObject? Mine(string email)
    {
        lock (Hold)
        {
            var o = Read();
            var mark = Mark(o, email);
            return Joins(o).OfType<JsonObject>().FirstOrDefault(j => (string?)j["Mark"] == mark) is { } mine
                ? new JsonObject { ["aim"] = (string?)mine["Aim"], ["dataset"] = (string?)mine["Dataset"], ["endUser"] = (string?)mine["EndUser"] } : null;
        }
    }

    public static (bool Ok, string? Why) Join(string email, string aim, string dataset, string endUser)
    {
        lock (Hold)
        {
            var o = Read();
            var at = (string?)o["At"];
            if (at is not null && DateTime.TryParse(at, null, System.Globalization.DateTimeStyles.RoundtripKind, out var t) && t <= DateTime.UtcNow) return (false, "The time of the round has come: it is too late to join.");
            var mark = Mark(o, email);
            var joins = Joins(o);
            foreach (var old in joins.OfType<JsonObject>().Where(j => (string?)j["Mark"] == mark).ToList()) joins.Remove(old);   // joining again replaces the choice
            joins.Add((JsonNode)new JsonObject { ["Mark"] = mark, ["Aim"] = aim, ["Dataset"] = dataset, ["EndUser"] = endUser });
            o["Joins"] = joins; o["Closed"] = false; Write(o);
            return (true, null);
        }
    }

    public static bool Leave(string email)
    {
        lock (Hold)
        {
            var o = Read();
            var mark = Mark(o, email);
            var joins = Joins(o);
            var mine = joins.OfType<JsonObject>().Where(j => (string?)j["Mark"] == mark).ToList();
            foreach (var j in mine) joins.Remove(j);
            Write(o);
            return mine.Count > 0;
        }
    }

    public static JsonObject State(bool manager)
    {
        lock (Hold)
        {
            var o = Read();
            var at = (string?)o["At"];
            var joined = Joins(o).Count;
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
