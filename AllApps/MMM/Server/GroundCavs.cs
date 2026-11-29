using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json.Nodes;

using Mpai.Mmm.Client;

namespace Mpai.Mmm.Server;

// THE CAVS OF THE PROVING GROUND (2026-11-29, the author: "it is sufficient to have 3 CAVs waiting. the CAVs should be marked as Alpha, Beta, Gamma and Thalia's Persona will choose
// one"). Who brings them: the Proving Ground's operator - as the taxi operator starts a taxi's driver (TaxiDrivers) - when a human at the Proving Ground asks for them and they are not
// there. Each is the CAV of Apps\CAV\CAO\Mmm with --wait: a Process of its own (CAV-Alpha, CAV-Beta, CAV-Gamma), registered the first time and entering afterwards with a credential
// made here once and kept beside the M-Instance's state. Its vehicle waits at its bay on the Entrance Plaza; the human asks it for a test with a Message, and it answers with Messages.
public sealed class GroundCavs(MInstance m, string repo, string mmmUrl, string folder)
{
    private readonly Dictionary<string, Process> running = [];
    private readonly object gate = new();

    // What a human asking for the CAVs is told: they are there ("ready"), they are coming ("coming"), or none can come (why).
    public JsonObject Call()
    {
        lock (gate)
        {
            var project = Path.Combine(repo, "Apps", "CAV", "CAO", "Mmm");
            if (!Directory.Exists(project)) return Answer("none", "This M-Instance has no CAVs for its Proving Ground.");
            var missing = new[] { "Alpha", "Beta", "Gamma" }.Where(n => !(running.TryGetValue(n, out var p) && !p.HasExited)).ToList();
            if (missing.Count == 0) return Answer(AllThere() ? "ready" : "coming", AllThere() ? "Alpha, Beta and Gamma are waiting on the Entrance Plaza." : "The CAVs are on their way: it takes about a minute.");
            var credentials = Credentials();
            foreach (var name in missing)
            {
                var log = Path.Combine(Path.GetTempPath(), "MMM", $"ground-{name}-{DateTime.Now:yyyyMMdd-HHmmss}.log");
                Directory.CreateDirectory(Path.GetDirectoryName(log)!);
                var info = new ProcessStartInfo("dotnet") { WorkingDirectory = repo, UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
                foreach (var a in new[] { "run", "--no-build", "--project", project, "--", "--mmm", mmmUrl, "--who", name, "--first", name, "--last", "CAV", "--org", "Proving Ground",
                                          "--email", $"{name.ToLowerInvariant()}-cav@example.invalid", "--credential", credentials[name], "--wait" })
                    info.ArgumentList.Add(a);
                try
                {
                    var p = Process.Start(info)!;
                    var writer = new StreamWriter(log) { AutoFlush = true };
                    p.OutputDataReceived += (_, e) => { if (e.Data is not null) lock (writer) writer.WriteLine(e.Data); };
                    p.ErrorDataReceived += (_, e) => { if (e.Data is not null) lock (writer) writer.WriteLine(e.Data); };
                    p.BeginOutputReadLine(); p.BeginErrorReadLine();
                    running[name] = p;
                    Console.WriteLine($"Proving Ground: CAV {name} called (its log: {log}).");
                }
                catch (Exception e) { return Answer("none", $"CAV {name} could not be started: " + e.Message); }
            }
            return Answer("coming", "The CAVs are on their way: it takes about a minute.");
        }
    }

    // Their vehicles are at the Proving Ground.
    private bool AllThere() => new[] { "Alpha", "Beta", "Gamma" }.All(n => m.Get($"CAV-{n}-Vehicle") is { } v && v.Location == ProvingGround.ID);

    private static JsonObject Answer(string state, string text) => new() { ["state"] = state, ["text"] = text };

    // The credentials of the three CAV Users: made once, kept beside the state of the M-Instance (only this machine's operator reads them).
    private Dictionary<string, string> Credentials()
    {
        var file = Path.Combine(folder, "ground-cavs.json");
        var kept = new Dictionary<string, string>();
        try { if (File.Exists(file) && JsonNode.Parse(File.ReadAllText(file)) is JsonObject o) foreach (var (k, v) in o) if (v?.GetValue<string>() is { Length: > 0 } c) kept[k] = c; } catch { }
        var made = false;
        foreach (var name in new[] { "Alpha", "Beta", "Gamma" })
            if (!kept.ContainsKey(name)) { kept[name] = Convert.ToHexString(RandomNumberGenerator.GetBytes(12)); made = true; }
        if (made)
        {
            Directory.CreateDirectory(folder);
            var o = new JsonObject(); foreach (var (k, v) in kept) o[k] = v;
            File.WriteAllText(file, o.ToJsonString());
        }
        return kept;
    }
}
