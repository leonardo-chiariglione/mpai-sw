// HEALTH BACK END, THE ROUND (MPAI-AIH V1.1 HSP, 2026-12-18). The Manager chooses the time at which the federated learning round starts; the page of the App shows the status and how
// many Health Front Ends have joined. NOBODY IS NAMED: the host keeps no email, no name, not even a pseudonym of a participant. A round whose time comes with nobody joined
// is closed; else it is run by the Back End's User Agent (Apps\AIH\HBE\Round, built into Support\AIH-Round), which runs the workflows and writes what came out.
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;

static class HealthRound
{
    public const string Disclaimer = "The health data used in these tests come from public repositories. They are not associated with the people who take part in the test.";
    private static readonly object Hold = new();
    private static string file = "", home = "";
    private static bool running;
    private static readonly TimeSpan Longest = TimeSpan.FromMinutes(90);

    public static void Start(string root)
    {
        var folder = Path.Combine(root, "Support", "THL-Web", "health");
        Directory.CreateDirectory(folder);
        home = root;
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

    // when the time has come: nobody joined -> the round is closed; else it runs 
    public static void Tick()
    {
        lock (Hold)
        {
            var o = Read();
            if (running || o["At"] is null || o["Closed"]?.GetValue<bool>() == true
                || !DateTime.TryParse((string?)o["At"], null, System.Globalization.DateTimeStyles.RoundtripKind, out var at) || at > DateTime.UtcNow) return;
            if (Joins(o).Count == 0) { o["Closed"] = true; Write(o); return; }
            running = true;
            // each join is given the time the round it takes part in started: who joined can then be told, now or when they come back, without their name or email being kept (2027-01-01)
            foreach (var j in Joins(o).OfType<JsonObject>()) j["Round"] = DateTime.UtcNow.ToString("o");
            Write(o);
        }
        _ = Task.Run(RunAsync);
    }

    // THE ROUND ITSELF, in a process of its own, ended if it takes longer than Longest. When it is over no time is set any more, and what it did is kept under "Last".
    // Those who joined stay joined for the next round until they withdraw.
    private static async Task RunAsync()
    {
        var folder = Path.GetDirectoryName(file)!;
        var result = Path.Combine(folder, "result.json");
        JsonObject last;
        try
        {
            var program = Path.Combine(home, "Support", "AIH-Round", "Mpai.Aih.Round.dll");
            if (!File.Exists(program)) throw new FileNotFoundException("The program of the round is not installed on this server.");
            var started = DateTime.UtcNow;
            var info = new System.Diagnostics.ProcessStartInfo("dotnet") { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, WorkingDirectory = home };
            // the third: the Back End's registration in the MPAI Store, with which the round uploads the new AIH-FAD (THL_HBE_FOLDER on another machine)
            var backEnd = Environment.GetEnvironmentVariable("THL_HBE_FOLDER") ?? @"C:\Thalia\Store\packages\health-back-end";
            foreach (var a in new[] { program, home, folder, backEnd }) info.ArgumentList.Add(a);
            using var process = System.Diagnostics.Process.Start(info)!;
            var output = process.StandardOutput.ReadToEndAsync(); var errors = process.StandardError.ReadToEndAsync();
            using var limit = new CancellationTokenSource(Longest);
            try { await process.WaitForExitAsync(limit.Token); }
            catch (OperationCanceledException) { process.Kill(true); throw new TimeoutException($"The round did not end in {Longest.TotalMinutes} minutes."); }
            File.WriteAllText(Path.Combine(folder, "round.log"), await output + await errors);
            if (process.ExitCode != 0 || !File.Exists(result) || File.GetLastWriteTimeUtc(result) < started) throw new InvalidOperationException("The round failed; the server's round log says why.");
            last = (JsonObject)JsonNode.Parse(File.ReadAllText(result))!;
        }
        catch (Exception e)
        {
            Console.WriteLine("Health round: " + e);
            last = new JsonObject { ["finished"] = DateTime.UtcNow.ToString("o"), ["error"] = e.Message };
        }
        lock (Hold) { var o = Read(); o["At"] = null; o["Closed"] = false; o["Last"] = last; Write(o); running = false; }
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

    // WHAT WHO JOINED IS TOLD (2027-01-01): the round they took part in has started (running), or is over, with what it gave. Empty for who has not joined, or joined and no round has started since.
    public static JsonObject News(string email)
    {
        lock (Hold)
        {
            var o = Read();
            var mark = Mark(o, email);
            if ((string?)Joins(o).OfType<JsonObject>().FirstOrDefault(j => (string?)j["Mark"] == mark)?["Round"] is not { } round) return new JsonObject();
            var over = o["Last"] is JsonObject last && string.CompareOrdinal((string?)last["finished"], round) > 0;
            return !over && !running ? new JsonObject() : new JsonObject { ["round"] = round, ["over"] = over, ["last"] = over ? o["Last"]!.DeepClone() : null };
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
            string? round = null;
            foreach (var old in joins.OfType<JsonObject>().Where(j => (string?)j["Mark"] == mark).ToList()) { round = (string?)old["Round"]; joins.Remove(old); }   // joining again replaces the choice
            var join = new JsonObject { ["Mark"] = mark, ["Aim"] = aim, ["Dataset"] = dataset, ["EndUser"] = endUser };
            if (round is not null) join["Round"] = round;                                                   // the round they took part in stays theirs
            joins.Add((JsonNode)join);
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
            var status = running || (!closed && due) ? "running" : at is null ? "waiting" : closed ? "closed" : "scheduled";
            return new JsonObject { ["status"] = status, ["at"] = at, ["joined"] = joined, ["manager"] = manager, ["disclaimer"] = Disclaimer, ["last"] = o["Last"]?.DeepClone() };
        }
    }

    // the Manager sets the time (UTC, ISO 8601), or clears it with an empty value; a time in the past is refused
    public static (bool Ok, string? Why) Schedule(string? at)
    {
        lock (Hold)
        {
            var o = Read();
            if (running) return (false, "The round is running: set the next time when it is over.");
            if (string.IsNullOrWhiteSpace(at)) { o["At"] = null; o["Closed"] = false; Write(o); return (true, null); }
            if (!DateTime.TryParse(at, null, System.Globalization.DateTimeStyles.RoundtripKind, out var t)) return (false, "That is not a time.");
            t = t.ToUniversalTime();
            if (t <= DateTime.UtcNow.AddMinutes(1)) return (false, "The time must be in the future.");
            o["At"] = t.ToString("o"); o["Closed"] = false; Write(o);
            return (true, null);
        }
    }
}
