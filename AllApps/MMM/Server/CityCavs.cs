using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json.Nodes;

using Mpai.Mmm.Client;

namespace Mpai.Mmm.Server;

// OTHER CAVS DRIVE IN THE CITY (2026-12-30: "there is something that is missing in mmm city and that is other cav that drive while i am on a taxi or my cav"). A trial with two, to see
// what they cost. Each is the CAV of Apps\CAV\CAO\Mmm with --city: a Process of its own, with no passenger, that drives from where it stands to another place of the city; when it is
// there its program ends and, while somebody is riding, it is sent on. Nobody riding: none is started, so the machine does nothing for them.
public sealed class CityCavs(string repo, string mmmUrl, string folder, Func<bool> anyoneRiding)
{
    private static readonly string[] Names = ["Delta", "Epsilon"];
    private static readonly string[] Places = ["Entrance Plaza", "Stadium", "Roundabout", "Taxi Rank", "Park", "North-West Corner"];
    private readonly Dictionary<string, Process> running = [];
    private readonly Dictionary<string, int> next = new() { ["Delta"] = 0, ["Epsilon"] = 3 };

    public void Pump()
    {
        if (!anyoneRiding()) return;
        var project = Path.Combine(repo, "Apps", "CAV", "CAO", "Mmm");
        if (!Directory.Exists(project)) return;
        foreach (var name in Names)
        {
            if (running.TryGetValue(name, out var p0) && !p0.HasExited) continue;
            var (from, to) = (Places[next[name] % Places.Length], Places[(next[name] + 1) % Places.Length]);
            next[name]++;
            var log = Path.Combine(Path.GetTempPath(), "MMM", $"city-{name}-{DateTime.Now:yyyyMMdd-HHmmss}.log");
            Directory.CreateDirectory(Path.GetDirectoryName(log)!);
            var info = new ProcessStartInfo("dotnet") { WorkingDirectory = repo, UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
            foreach (var a in CavLaunch.Args(repo, project, new[] { "--mmm", mmmUrl, "--who", name, "--first", name, "--last", "CAV", "--org", "City CAV",
                                      "--email", $"{name.ToLowerInvariant()}-cav@example.invalid", "--credential", Credential(name), "--city", "--from", from, "--to", to }))
                info.ArgumentList.Add(a);
            var started = Process.Start(info)!;
            var writer = new StreamWriter(log) { AutoFlush = true };
            started.OutputDataReceived += (_, e) => { if (e.Data is not null) lock (writer) writer.WriteLine(e.Data); };
            started.ErrorDataReceived += (_, e) => { if (e.Data is not null) lock (writer) writer.WriteLine(e.Data); };
            started.BeginOutputReadLine(); started.BeginErrorReadLine();
            running[name] = started;
            Console.WriteLine($"City CAV {name} sent to {to} (its log: {log}).");
        }
    }

    // The credential of a city CAV's User: made once, kept beside the state of the M-Instance.
    private string Credential(string name)
    {
        var file = Path.Combine(folder, "city-cavs.json");
        JsonObject kept = [];
        try { if (File.Exists(file) && JsonNode.Parse(File.ReadAllText(file)) is JsonObject o) kept = o; } catch { }
        if (kept[name]?.GetValue<string>() is { Length: > 0 } c) return c;
        var made = Convert.ToHexString(RandomNumberGenerator.GetBytes(12));
        kept[name] = made;
        Directory.CreateDirectory(folder);
        File.WriteAllText(file, kept.ToJsonString());
        return made;
    }
}
