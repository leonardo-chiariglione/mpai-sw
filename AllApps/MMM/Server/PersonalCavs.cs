using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json.Nodes;

namespace Mpai.Mmm.Server;

// MY CAV (2026-12-12, Apps\CAV\CAO\Mmm\PERSONAL-CAV.md; the user: "I could ask Leo to call my CAV, I go out of the apartment, I see my CAV in front of it"). A CAV Process of each human's
// own, started when its owner asks Leo to call it - as TaxiDrivers starts the taxi's driver, but the CAV is the owner's: its vehicle (CAV-My<owner>-Vehicle) waits in front of the
// Apartment, there is no fare and no hire, and it opens its door to the owner when its outside camera sees the owner's Persona near it. The taxi CAV is not touched.
public sealed class PersonalCavs(MInstance m, string repo, string mmmUrl, string folder)
{
    private readonly Dictionary<string, Process> running = [];
    private readonly HashSet<int> listening = [];      // the programs that have said they listen: until then the CAV is loading
    private readonly object gate = new();

    public static string Who(string owner) => "My" + new string(owner.Where(char.IsLetterOrDigit).ToArray());
    public static string VehicleOf(string owner) => $"CAV-{Who(owner)}-Vehicle";

    // What the owner is told: the CAV is there ("ready"), it is coming ("coming"), or it cannot come (why).
    public JsonObject Call(string owner)
    {
        lock (gate)
        {
            if (running.TryGetValue(owner, out var p0) && !p0.HasExited && listening.Contains(p0.Id) && m.Get(VehicleOf(owner)) is not null) return Answer("ready", "Your CAV is in front of your home.");
            if (running.TryGetValue(owner, out var p) && !p.HasExited) return Answer("coming", "Model being loaded");
            var project = Path.Combine(repo, "Apps", "CAV", "CAO", "Mmm");
            if (!Directory.Exists(project)) return Answer("none", "This M-Instance has no CAV to call.");
            var who = Who(owner);
            var log = Path.Combine(Path.GetTempPath(), "MMM", $"personal-cav-{who}-{DateTime.Now:yyyyMMdd-HHmmss}.log");
            Directory.CreateDirectory(Path.GetDirectoryName(log)!);
            var info = new ProcessStartInfo("dotnet") { WorkingDirectory = repo, UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
            foreach (var a in CavLaunch.Args(repo, project, new[] { "--mmm", mmmUrl, "--who", who, "--first", owner, "--last", "CAV", "--org", "Personal CAV",
                                      "--email", $"{who.ToLowerInvariant()}@example.invalid", "--credential", Credential(who), "--personal", "--owner", owner, "--home", m.HomeIdOf(owner) ?? "Apartment", "--call-owner", (string?)m.InfoOf(owner)?["HUserName"] is { Length: > 0 } called ? called : owner, "--listen" }))
                info.ArgumentList.Add(a);
            try
            {
                var started = Process.Start(info)!;
                var writer = new StreamWriter(log) { AutoFlush = true };
                started.OutputDataReceived += (_, e) => { if (e.Data == "The CAV listens.") lock (listening) listening.Add(started.Id); if (e.Data is not null) lock (writer) writer.WriteLine(e.Data); };
                started.ErrorDataReceived += (_, e) => { if (e.Data is not null) lock (writer) writer.WriteLine(e.Data); };
                started.BeginOutputReadLine(); started.BeginErrorReadLine();
                running[owner] = started;
                Console.WriteLine($"Personal CAV of {owner} called (its log: {log}).");
                return Answer("coming", "Model being loaded");
            }
            catch (Exception e) { return Answer("none", "Your CAV could not be started: " + e.Message); }
        }
    }

    // EVERY PERSONAL CAV IS IN FRONT OF ITS OWNER'S HOME (2026-12-25): when the world starts no CAV program runs yet, and a vehicle left in front of somebody else's home - as all
    // were in front of the Apartment until now - is put in front of its owner's. A vehicle left anywhere else (where a drive ended) stays. Returns the vehicles moved.
    public static IReadOnlyList<string> SendHome(MInstance m, JsonObject world)
    {
        var fronts = m.Homes.Keys.Select(id => (Id: id, Front: Mpai.Mmm.Client.World.HomeFront(world, id))).Where(h => h.Front is not null).Select(h => (h.Id, At: h.Front!.Value)).ToList();
        var square = world["square"]!; var (sx, sy) = ((double)square["x"]!, (double)square["y"]!);
        var moved = new List<string>();
        foreach (var (homeId, at) in fronts)
        {
            if (m.HomeOwnerOf(homeId) is not { } owner || m.Get(VehicleOf(owner)) is not { } vehicle) continue;
            if (vehicle.SpatialAttitude?["Position"]?["CartPosition"] is not JsonArray p) continue;
            var (x, y) = ((double)p[0]! + sx, (double)p[1]! + sy);
            if (!fronts.Any(o => o.Id != homeId && Math.Abs(o.At.X - x) <= 4 && Math.Abs(o.At.Y - y) <= 4)) continue;
            // the kerb side of a road driven eastwards; further along it where somebody or something stands there (W59)
            var ahead = 0; while (ahead < 40 && !Mpai.Mmm.Client.Spatial.ClearForCar(m, id => id == vehicle.ID, at.X + ahead, at.Y - 1.75, -90)) ahead++;
            if (ahead == 40) ahead = 0;
            var sa = Mpai.Mmm.Client.Uc2.SpatialAttitude($"SA-{vehicle.ID}", at.X + ahead - sx, at.Y - 1.75 - sy);
            sa["Orientation"]!["Orientation"] = new JsonArray(-90.0, 0.0, 0.0);
            vehicle.SpatialAttitude = sa;
            moved.Add(vehicle.ID);
        }
        return moved;
    }

    private static JsonObject Answer(string state, string text) => new() { ["state"] = state, ["text"] = text };

    // The credential of a personal CAV's User: made once, kept beside the state of the M-Instance.
    private string Credential(string who)
    {
        var file = Path.Combine(folder, "personal-cavs.json");
        JsonObject kept = [];
        try { if (File.Exists(file) && JsonNode.Parse(File.ReadAllText(file)) is JsonObject o) kept = o; } catch { }
        if (kept[who]?.GetValue<string>() is { Length: > 0 } c) return c;
        var made = Convert.ToHexString(RandomNumberGenerator.GetBytes(12));
        kept[who] = made;
        Directory.CreateDirectory(folder);
        File.WriteAllText(file, kept.ToJsonString());
        return made;
    }
}
