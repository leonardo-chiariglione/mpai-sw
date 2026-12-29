using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json.Nodes;

using Mpai.Mmm.Client;

namespace Mpai.Mmm.Server;

// WHO STARTS A CAV PROCESS (2026-11-28, M3329; the author: "Yes, build it" - Thalia's CAV entry to the taxi rank). The taxi operator: when a human at the rank asks for a taxi
// and no CAV Process drives one, the operator's Service starts one - the CAV of Apps\CAV\CAO\Mmm with --taxi --listen, which hires a taxi from the Taxi Service, waits for its
// passenger, drives, gives the taxi back and ends. One at a time (the models of a CAV - speech recognition, the language model, the voices - share this machine's GPU).
// The CAV Process is a User of the operator's Account: it registers the first time and enters afterwards, with a credential made here once and kept beside the M-Instance's state.
public sealed class TaxiDrivers(MInstance m, string repo, string mmmUrl, string folder)
{
    public const string Driver = "TaxiDriver";
    private Process? running;
    private int listening;                 // the program of the driver that has said it listens: until then it is loading
    private readonly object gate = new();

    // What a human asking for a taxi is told: a taxi is there ("ready"), one is coming ("coming"), or none can come (why).
    public JsonObject Call()
    {
        lock (gate)
        {
            // a taxi with a driver: one of another CAV Process, or the operator's own while its program runs (a driver whose program ended still holds the hire: it does not count,
            // and the next driver takes that taxi over - the Taxi Service gives the same CAV User the taxi it has)
            var alive = running is { HasExited: false };
            if (alive && listening != running!.Id) return Answer("coming", "Model being loaded");
            if (DriverOfATaxi() is { } taxi && (alive || DriverHolding(taxi) != $"CAV-{Driver}")) return Answer("ready", $"{taxi} has a driver: walk to it and press Taxi.", taxi);
            if (alive) return Answer("coming", "Model being loaded");
            var project = Path.Combine(repo, "Apps", "CAV", "CAO", "Mmm");
            if (!Directory.Exists(project)) return Answer("none", "This M-Instance has no CAV to drive its taxis.");
            var log = Path.Combine(Path.GetTempPath(), "MMM", $"taxi-driver-{DateTime.Now:yyyyMMdd-HHmmss}.log");
            Directory.CreateDirectory(Path.GetDirectoryName(log)!);
            var info = new ProcessStartInfo("dotnet") { WorkingDirectory = repo, UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
            foreach (var a in CavLaunch.Args(repo, project, new[] { "--mmm", mmmUrl, "--who", Driver, "--first", "Taxi", "--last", "Driver", "--org", "Taxi operator",
                                      "--email", "taxi-driver@example.invalid", "--credential", Credential(), "--taxi", "--listen" }))
                info.ArgumentList.Add(a);
            try
            {
                running = Process.Start(info);
                var writer = new StreamWriter(log) { AutoFlush = true };
                running!.OutputDataReceived += (_, e) => { if (e.Data == "The CAV listens.") listening = ((Process)_).Id; if (e.Data is not null) lock (writer) writer.WriteLine(e.Data); };
                running.ErrorDataReceived += (_, e) => { if (e.Data is not null) lock (writer) writer.WriteLine(e.Data); };
                running.BeginOutputReadLine(); running.BeginErrorReadLine();
                Console.WriteLine($"Taxis: a driver was called (its log: {log}).");
                return Answer("coming", "Model being loaded");
            }
            catch (Exception e) { return Answer("none", "The driver could not be started: " + e.Message); }
        }
    }

    // THE MODEL IS LOADED BEFORE IT IS ASKED FOR (2026-12-29, RULES.md W41): while the world runs a driver is kept ready - from the start, and again after each ride, at whose end
    // its program ends. A program that ends within half a minute is not started again for a minute.
    public async Task KeepAsync(CancellationToken stop)
    {
        var started = DateTime.MinValue;
        var last = 0;
        while (!stop.IsCancellationRequested)
        {
            try
            {
                if (running is not { HasExited: false } && !(DateTime.UtcNow - started < TimeSpan.FromMinutes(1) && ExitedSoon())) Call();
                if (running is { } p && p.Id != last) { last = p.Id; started = DateTime.UtcNow; }
                await Task.Delay(3000, stop);
            }
            catch (OperationCanceledException) { }
            catch (Exception e) { Console.Error.WriteLine("taxi driver: " + e.Message); await Task.Delay(TimeSpan.FromSeconds(60), CancellationToken.None); }
        }
    }

    private bool ExitedSoon() { try { return running is { HasExited: true } p && p.ExitTime - p.StartTime < TimeSpan.FromSeconds(30); } catch (InvalidOperationException) { return false; } }

    // The driver ends with the world.
    public void End() { try { if (running is { HasExited: false } p) p.Kill(entireProcessTree: true); } catch (Exception e) { Console.Error.WriteLine("taxi driver: " + e.Message); } }

    private static JsonObject Answer(string state, string text, string? taxi = null) => new() { ["state"] = state, ["text"] = text, ["taxi"] = taxi };

    // A taxi a CAV Process has hired: one holding the Right to move it, other than the Taxi Service.
    private string? DriverOfATaxi()
    {
        foreach (var (taxi, _, _, _) in Taxis.Bays)
            if (m.HoldersOf(taxi).Any(h => h != Taxis.Service && string.Join(" ", m.RightsOf(h).Select(r => r.ToJsonString())).Contains($"Taxi-Hire-{taxi}-"))) return taxi;
        return null;
    }

    private string? DriverHolding(string taxi) =>
        m.HoldersOf(taxi).FirstOrDefault(h => h != Taxis.Service && string.Join(" ", m.RightsOf(h).Select(r => r.ToJsonString())).Contains($"Taxi-Hire-{taxi}-"));

    // The credential of the operator's CAV User: made once, kept beside the state of the M-Instance (only this machine's operator Service reads it).
    private string Credential()
    {
        var file = Path.Combine(folder, "taxi-driver.json");
        try { if (File.Exists(file) && JsonNode.Parse(File.ReadAllText(file))?["credential"]?.GetValue<string>() is { Length: > 0 } c) return c; } catch { }
        var made = Convert.ToHexString(RandomNumberGenerator.GetBytes(12));
        Directory.CreateDirectory(folder);
        File.WriteAllText(file, new JsonObject { ["who"] = Driver, ["credential"] = made }.ToJsonString());
        return made;
    }
}
