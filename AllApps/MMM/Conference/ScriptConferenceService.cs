using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Mpai.Mmm.Conference;

// THE FIRST IMPLEMENTATION OF THE CONFERENCE COMPONENT (phase 1, 2026-12-09): it makes a conference as the desktop Thalia has always made it - by Run-Meeting.ps1 -Stay, which composes the
// invitations, starts the MMM world and offers it to the guests (Tailscale, Cloudflare or direct), and writes an outcome file when the world is up - but the knowledge of how is here, not in a
// profile. Later phases move the script's work into C#; the contract (ConferenceContract.cs) does not change.
//
// What phase 1 does not do yet, and says:
//   - ONE MMM CONFERENCE AT A TIME on this machine (MaxConcurrent = 1): the world is one program on one port (7099), its state one folder, and _stop-mmm.ps1 ends every MMM server. The contract has
//     conference ids so that several can come when the script takes a port and a state folder per conference (one world per conference); this PC's graphics card holds one Whisper (design, 6.1).
//   - the Avatar-Based conference (kind abv): refused with a plain message.
public sealed class ScriptConferenceOptions
{
    public Func<string, bool>? MayConvene { get; init; }           // may this email create a meeting? null: an Officer or the Manager (tests give their own)
    public required string Root { get; init; }                   // the repository (D:\AI)
    public required string DataFolder { get; init; }             // where each conference keeps its outcome file
    public int MaxConcurrent { get; init; } = 1;
    public int WorldPort { get; init; } = 7099;
    public string Powershell { get; init; } = "powershell";
    public string? MeetingScript { get; init; }                  // default AllApps\MMM\Run\Run-Meeting.ps1
    public string? StopScript { get; init; }                     // default AllApps\MMM\Run\_stop-mmm.ps1
    public string? SettingsFile { get; init; }                   // the world's meeting-settings.json, for a meeting started outside the component
    public Func<int, Task<bool>>? PortOpen { get; init; }        // for tests; default: a connection to the loopback address
    public TimeSpan WorldComesUpWithin { get; init; } = TimeSpan.FromMinutes(5);
}

public sealed partial class ScriptConferenceService(ScriptConferenceOptions options) : IConferenceService
{
    private sealed class Record(string id, ConferenceRequest request, string outcomeFile)
    {
        public string Id { get; } = id;
        public ConferenceRequest Request { get; } = request;
        public string OutcomeFile { get; } = outcomeFile;
        public DateTime Started { get; } = DateTime.UtcNow;
        public volatile string Phase = "starting";
        public volatile bool Cancelled;
        public DateTime UntilUtc { get; init; }
        public string LastLine = "";
        public bool Failed => Phase.StartsWith("failed", StringComparison.Ordinal);
        public bool WorldWasUp => Phase == "running";
    }

    private readonly ConcurrentDictionary<string, Record> records = new(StringComparer.Ordinal);
    private readonly object making = new();
    private string Script => options.MeetingScript ?? Path.Combine(options.Root, "AllApps", "MMM", "Run", "Run-Meeting.ps1");
    private string StopScript => options.StopScript ?? Path.Combine(options.Root, "AllApps", "MMM", "Run", "_stop-mmm.ps1");

    private async Task<bool> WorldUpAsync()
    {
        if (options.PortOpen is { } probe) return await probe(options.WorldPort);
        try { using var c = new TcpClient(); await c.ConnectAsync(IPAddress.Loopback, options.WorldPort).WaitAsync(TimeSpan.FromSeconds(3)); return true; }
        catch { return false; }
    }

    // Who is an Officer: the Account Level the world of the MMM keeps for the Account with this email (its state file); the Manager is the one named to the services (THL_MMM_MANAGER),
    // otherwise the President of the registry, as Run-Meeting.ps1 takes it.
    private bool MayConvene(string email)
    {
        bool Same(string? other) => string.Equals(other?.Trim(), email, StringComparison.OrdinalIgnoreCase);
        var manager = Environment.GetEnvironmentVariable("THL_MMM_MANAGER");
        try
        {
            if (string.IsNullOrWhiteSpace(manager) && JsonNode.Parse(File.ReadAllText(Path.Combine(options.Root, "AllApps", "MMM", "Registry", "people.json"))) is JsonArray people)
                manager = people.OfType<JsonObject>().Where(p => (string?)p["Role"] == "President").Select(p => (string?)p["Email"]).FirstOrDefault(e => !string.IsNullOrWhiteSpace(e));
        }
        catch (Exception) { }
        if (Same(manager)) return true;
        try
        {
            var state = JsonNode.Parse(File.ReadAllText(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MPAI", "MMM", "MI1-world", "state.json")))!;
            var items = state["Items"] is JsonArray list ? list.Select(i => i) : ((JsonObject)state["Items"]!).Select(i => i.Value);
            var humans = items.Select(i => i?["Body"] as JsonObject).Where(b => (string?)b?["Header"] == "MMM-ACC-V3.0" && Same((string?)b!["Email"])).Select(b => (string?)b!["HumanID"]).ToHashSet();
            return ((JsonObject)state["Processes"]!).Any(p => (string?)p.Value?["Kind"] == "User" && humans.Contains((string?)p.Value?["HumanID"])
                && (string?)state["AccountLevels"]?[(string?)p.Value?["ID"] ?? ""] is "Officer" or "Manager");
        }
        catch (Exception) { return false; }       // no world yet, or its state not readable: nobody but the Manager
    }

    [GeneratedRegex(@"^[\w.+-]+@[\w.-]+\.\w+$")] private static partial Regex EmailRx();

    // no control characters and no quotes in what goes on the script's command line (it goes as one argument each, never through a shell)
    private static string Clean(string s, int max) => new string((s ?? "").Where(c => !char.IsControl(c) && c != '"').Take(max).ToArray()).Trim();
    private static string Letters(string s) => new(s.Normalize(NormalizationForm.FormD).Where(char.IsLetter).ToArray());

    public async Task<StartResult> StartAsync(ConferenceRequest r, CancellationToken stopping = default)
    {
        if (r.Kind != ConferenceKinds.Mmm) return new(false, "", r.Kind == ConferenceKinds.Abv ? "The Avatar-Based conference is not made by this component yet." : $"Unknown kind of conference: {r.Kind}.", 400);
        if (!EmailRx().IsMatch(r.ChairEmail)) return new(false, "", "The conference has no chair: the person who calls it must be signed in.", 400);
        if (r.Via is not ("direct" or "tailscale" or "cloudflare")) return new(false, "", $"Unknown way to reach it: {r.Via}.", 400);
        if (r.Secretary is not ("spoken" or "written")) return new(false, "", $"Unknown Secretary: {r.Secretary}.", 400);
        if (r.Mail is not ("send" or "file" or "none")) return new(false, "", $"Unknown mail policy: {r.Mail}.", 400);
        if (r.Hours is { } hh && !(hh is > 0 and <= 24)) return new(false, "", "How long: between 0.5 and 24 hours.", 400);

        // ONLY AN OFFICER CREATES A MEETING (2026-12-10, the user): or the MMM Manager
        if (!(options.MayConvene ?? MayConvene)(r.ChairEmail.Trim())) return new(false, "", "Only an MPAI Officer may create a meeting.", 403);

        string id;
        Record rec;
        lock (making)
        {
            var open = records.Values.Where(x => IsOpen(x)).ToList();
            if (open.Count >= options.MaxConcurrent) return new(false, "", Busy(open[0]), 409);
            id = Guid.NewGuid().ToString("N")[..8];
            var folder = Path.Combine(options.DataFolder, "conferences", id); Directory.CreateDirectory(folder);
            rec = new Record(id, r, Path.Combine(folder, "conference-now.json")) { UntilUtc = DateTime.UtcNow.AddHours(r.Hours ?? 3) };
            records[id] = rec;
        }
        // a meeting started outside the component (MMM meeting.bat) holds the world
        if (await WorldUpAsync() && !records.Values.Any(x => x.Id != id && IsOpen(x)))
        {
            records.TryRemove(id, out _);
            return new(false, "", Busy(null), 409);
        }
        try { File.Delete(rec.OutcomeFile); } catch { }

        var psi = new ProcessStartInfo(options.Powershell) { WorkingDirectory = options.Root, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true };
        foreach (var a in new[] { "-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-File", Script, "-Stay" }) psi.ArgumentList.Add(a);
        var first = Letters(r.ChairName.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "");
        if (first.Length == 0) first = Letters(r.ChairEmail.Split('@')[0]);
        void Add(string name, string? value = null) { psi.ArgumentList.Add(name); if (value is not null) psi.ArgumentList.Add(value); }
        if (first.Length > 0) Add("-Chair", first);
        Add("-ChairEmail", r.ChairEmail);
        if (Clean(r.ChairName, 80) is { Length: > 0 } cn) Add("-ChairName", cn);
        Add("-Outcome", rec.OutcomeFile);
        if (r.Guests.Select(g => Clean(g, 120)).Where(g => g.Length > 0).ToList() is { Count: > 0 } guests) Add("-Guests", string.Join(", ", guests));
        if (Clean(r.Title, 100) is { Length: > 0 } title) Add("-Title", title);
        if (r.Hours is { } hours) Add("-Hours", hours.ToString(CultureInfo.InvariantCulture));
        Add(r.Secretary == "written" ? "-Written" : "-Spoken");
        Add("-Via", r.Via);
        if (r.Via is "cloudflare" or "direct") Add("-Join", "none");            // no join page (a Tailscale Funnel) over Cloudflare or direct
        Add("-Mail", r.Mail);

        try
        {
            var process = Process.Start(psi) ?? throw new InvalidOperationException("the meeting script could not be started");
            void Line(string? s) { if (!string.IsNullOrWhiteSpace(s)) rec.LastLine = s; }
            process.OutputDataReceived += (_, e) => Line(e.Data);
            process.ErrorDataReceived += (_, e) => Line(e.Data);
            process.BeginOutputReadLine(); process.BeginErrorReadLine();
            rec.Phase = "starting the MMM (the world loads: up to a minute or two)";
            _ = Task.Run(() => FollowAsync(rec, process, stopping));
        }
        catch (Exception e)
        {
            rec.Phase = "failed: " + e.Message;
            return new(false, id, "The conference could not be started: " + e.Message, 500);
        }
        return new(true, id, "OK: the conference is being created; the guests are emailed when the world is up.", 200);
    }

    // Phase: starting -> running when the world answers; failed when the script ends in error first or the world does not come up in time.
    private async Task FollowAsync(Record rec, Process process, CancellationToken stopping)
    {
        var until = DateTime.UtcNow + options.WorldComesUpWithin;
        while (!rec.Cancelled && !stopping.IsCancellationRequested)
        {
            if (await WorldUpAsync()) { rec.Phase = "running"; break; }
            if (process.HasExited && process.ExitCode != 0) { rec.Phase = "failed: " + (rec.LastLine.Length > 0 ? rec.LastLine : $"the meeting script ended (exit code {process.ExitCode})"); return; }
            if (DateTime.UtcNow > until) { rec.Phase = "failed: the MMM world did not come up"; return; }
            await Task.Delay(500, CancellationToken.None);
        }
        // it runs until the world goes: then the conference has ended and no longer holds the place
        while (rec.Phase == "running" && !rec.Cancelled && !stopping.IsCancellationRequested)
        {
            await Task.Delay(5000, CancellationToken.None);
            // a world busy with its own start or its speech may be slow to answer: it has ended only when four answers in a row (about 20 s) are missing
            int missed = 0;
            while (missed < 4 && !await WorldUpAsync()) { missed++; await Task.Delay(5000, CancellationToken.None); }
            if (missed >= 4 && rec.Phase == "running") rec.Phase = "ended";
        }
    }

    private static bool IsOpen(Record x) => !x.Cancelled && !x.Failed && x.Phase != "ended";

    private static string Busy(Record? now)
    {
        var who = now is null ? null : now.Request.ChairName is { Length: > 0 } n ? n : now.Request.ChairEmail;
        var until = now is null ? "" : $" until {now.UntilUtc:HH:mm} UTC";
        var outside = now is null ? " (started outside Thalia)" : "";
        return $"A conference is already running{outside}{(who is null ? "" : $", convened by {who}")}{until}. Only one conference at a time: no other was created.";
    }

    private async Task<ConferenceInfo> InfoAsync(Record rec)
    {
        JsonObject? outcome = null;
        try { if (File.Exists(rec.OutcomeFile) && File.GetLastWriteTimeUtc(rec.OutcomeFile) >= rec.Started) outcome = JsonNode.Parse(File.ReadAllText(rec.OutcomeFile)) as JsonObject; } catch { }
        var up = await WorldUpAsync();
        string state =
            rec.Failed ? ConferenceStates.Failed
            : rec.Cancelled || rec.Phase == "ended" ? ConferenceStates.Ended
            : rec.WorldWasUp ? (up ? ConferenceStates.Running : ConferenceStates.Ended)
            : ConferenceStates.Starting;
        return new ConferenceInfo
        {
            Id = rec.Id, State = state, Phase = rec.Phase, Kind = rec.Request.Kind, Title = rec.Request.Title is { Length: > 0 } t ? t : null,
            ChairName = rec.Request.ChairName is { Length: > 0 } cn ? cn : (string?)outcome?["Chair"], ChairEmail = rec.Request.ChairEmail,
            Until = (string?)outcome?["Until"] ?? $"{rec.UntilUtc:HH:mm} UTC", Address = (string?)outcome?["Address"],
            Invited = outcome?["Invited"]?.DeepClone(), Mails = outcome?["Mails"]?.DeepClone()
        };
    }

    // A meeting that holds the world and that this component did not start (MMM meeting.bat): its chair and end are those of the world's settings.
    private async Task<ConferenceInfo?> OutsideAsync()
    {
        if (!await WorldUpAsync()) return null;
        string? chair = null, until = null;
        try { if (options.SettingsFile is { } f && File.Exists(f)) { var s = JsonNode.Parse(File.ReadAllText(f)); chair = (string?)s?["Chair"]; until = (string?)s?["Until"] is { Length: > 0 } u ? u : null; } } catch { }
        return new ConferenceInfo { Id = "outside", State = ConferenceStates.Running, Phase = "running", ChairName = chair, Until = until, Outside = true };
    }

    public async Task<IReadOnlyList<ConferenceInfo>> ListAsync(string? chairEmail = null)
    {
        var list = new List<ConferenceInfo>();
        foreach (var rec in records.Values.OrderBy(x => x.Started))
            if (chairEmail is null || string.Equals(rec.Request.ChairEmail, chairEmail, StringComparison.OrdinalIgnoreCase)) list.Add(await InfoAsync(rec));
        if (!list.Any(i => i.Open) && await OutsideAsync() is { } outside && chairEmail is null) list.Add(outside);
        return list;
    }

    public async Task<ConferenceInfo?> StatusAsync(string id)
        => id == "outside" ? await OutsideAsync() : records.TryGetValue(id, out var rec) ? await InfoAsync(rec) : null;

    public async Task<StopResult> StopAsync(string id, string chairEmail)
    {
        if (!records.TryGetValue(id, out var rec)) return id == "outside" && await OutsideAsync() is not null
            ? new(false, "Only its chair ends the conference.", 403) : new(false, "No such conference is running.", 404);
        if (!string.Equals(rec.Request.ChairEmail, chairEmail, StringComparison.OrdinalIgnoreCase)) return new(false, "Only its chair ends the conference.", 403);
        if (!IsOpen(rec)) return new(false, "No conference is running.", 404);
        rec.Cancelled = true; rec.Phase = "stopped by its chair";
        // _stop-mmm.ps1 ends every MMM server, its window, its public address and the Tailscale offer (phase 1: one conference, so every server is this one)
        try
        {
            var psi = new ProcessStartInfo(options.Powershell) { WorkingDirectory = options.Root, UseShellExecute = false, CreateNoWindow = true };
            foreach (var a in new[] { "-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-File", StopScript }) psi.ArgumentList.Add(a);
            using var stop = Process.Start(psi);
            if (stop is not null) await stop.WaitForExitAsync(new CancellationTokenSource(TimeSpan.FromSeconds(30)).Token);
        }
        catch (Exception) { }
        return new(true, "The conference is ended.", 200);
    }
}
