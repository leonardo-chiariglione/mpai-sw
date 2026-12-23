using System.Diagnostics;
using System.Text.Json.Nodes;

namespace Mpai.Mmm.Client;

// THE SCRIPTED SHOW OF THE THEATRE AND THE SQUARE (2026-12-16, the user: "build the scripted show on the stage" and "the two places are shown on the stage and on the screen (the MV square)").
// The show is the Longer Evening of XRV-LTP, "The Lamplighter": Anna performs on the stage of the Theatre (the Real Environment of XRV-LTP) while Bot and three guests perform in the Metaverse Square
// (its Virtual Environment); each place has a screen that shows the other one (drawn by the page). The script is Apps/MMM/SHOW/Show/show.json - the movements and the lines of the Process Action
// lists of Test/Data/XRV/LongerEvening, in the words of the world - and its voices are the recordings of the lines.
// Each performer is a Process of its own, with its own Persona. The stage and the backstage are Anna's (her Rights); the Square is public. A line is a Speech Object (OSD-BSO-V1.5) that the performer
// places at the microphone of each place: whoever is in the Theatre (the Theatre's microphone is an Item of the whole building) or in the Square hears it, as it goes on (a Speech Object has its own
// duration) - the two places hear one another, as they see one another on the screens.
public sealed class TheatreShow(MInstance m, HttpClient http, string folder)
{
    public const string Stage = "Theatre-Stage", Backstage = "Theatre-Backstage", TheatreMic = "Theatre-Mic", SquareMic = "MVS-Mic", Building = "Theatre", Square = "MVS";

    // who -> (Process, Persona, model, the M-Location its Persona is at). A performer's Persona is named after its Process: a person's name is one word of letters, so a person who
    // registers as Anna or Bot has Anna-Persona or Bot-Persona and takes nothing of the show's.
    private static readonly Dictionary<string, (string Service, string Persona, string Model, string Place)> Cast = new(StringComparer.Ordinal)
    {
        ["Anna"] = ("Anna-Show", "Anna-Show-Persona", "catalogue/Female_Adult_09.glb", Stage),
        ["Bot"] = ("Bot-Show", "Bot-Show-Persona", "catalogue/Male_Adult_20.glb", Square),
        ["Guest1"] = ("Guest1-Show", "Guest1-Show-Persona", "catalogue/Female_Adult_10.glb", Square),
        ["Guest2"] = ("Guest2-Show", "Guest2-Show-Persona", "catalogue/Male_Adult_19.glb", Square),
        ["Guest3"] = ("Guest3-Show", "Guest3-Show-Persona", "catalogue/Female_Adult_11.glb", Square),
    };

    // In the world: each performer's Process with its Persona, the Rights to the stage and the backstage (they are not public) for Anna, and the microphones of the two places.
    public static void Setup(MInstance m, JsonObject world)
    {
        if (world["buildings"]!.AsArray().OfType<JsonObject>().FirstOrDefault(b => (string?)b["id"] == Building) is null) return;
        foreach (var c in Cast.Values) m.AddService(c.Service, c.Persona, c.Model);
        foreach (var id in new[] { Stage, Backstage }) if (m.Get(id) is { } room) room.Holder = Cast["Anna"].Service;
        m.AddLocation(TheatreMic, holder: Cast["Anna"].Service, isPublic: true, x: 0, y: -6, size: 1, perceptible: false, at: Building);
        m.AddLocation(SquareMic, holder: Cast["Anna"].Service, isPublic: true, x: -9, y: 0, size: 1, perceptible: false, at: Square);
    }

    private int running;
    public bool Running => Volatile.Read(ref running) == 1;
    private int runs;
    private CancellationTokenSource? stop;
    private volatile Stopwatch? show;      // the show's clock, while it goes on
    // NO WAITING AT THE START (2026-12-23: "save waiting 12s" - Anna stood in the wing for 12 s after the show was asked for): the clock begins at this second of the script, so she sets off at once.
    // The script's times stay as they are: the server and the pages both read them on this clock.
    private const double Lead = 11;

    // What the pages need to follow the show: whether it goes on, the seconds since it began, how long it lasts, and the lines (when, who, in which place, what is said) for the captions.
    public JsonObject Status()
    {
        var t = show is { } c && Running ? c.Elapsed.TotalSeconds + Lead : -1.0;
        var script = JsonNode.Parse(File.ReadAllText(Path.Combine(folder, "show.json")))!.AsObject();
        var lines = new JsonArray(script["events"]!.AsArray().OfType<JsonObject>().Where(e => (string?)e["kind"] == "say")
            .Select(e => (JsonNode)new JsonObject { ["t"] = (double)e["t"]!, ["who"] = (string)e["who"]!, ["place"] = (string)e["who"]! is "Anna" or "Audience" ? "theatre" : "square", ["text"] = (string?)e["text"] ?? "" }).ToArray());
        return new JsonObject { ["running"] = Running, ["t"] = t, ["end"] = (double?)script["end"] ?? 112.0, ["lines"] = lines };
    }

    // Starts the show if it is not going on: one at a time. Returns false if one is going on.
    public bool Start()
    {
        if (Interlocked.CompareExchange(ref running, 1, 0) != 0) return false;
        var stopping = stop = new CancellationTokenSource();
        _ = Task.Run(async () => { try { await RunAsync(stopping.Token); } catch (Exception e) { Console.Error.WriteLine("show: " + e); } finally { Volatile.Write(ref running, 0); } });
        return true;
    }

    // Stops the show that is going on: what is still to come is not done, and Anna goes back to the side of the stage. Returns false if none is going on.
    public bool Stop()
    {
        if (!Running || stop is not { IsCancellationRequested: false } s) return false;
        s.Cancel();
        return true;
    }

    private async Task RunAsync(CancellationToken stopped)
    {
        var script = JsonNode.Parse(await File.ReadAllTextAsync(Path.Combine(folder, "show.json")))!.AsObject();
        var clients = Cast.ToDictionary(c => c.Key, c => new MmmClient(http, c.Value.Service, m.TokenOf(c.Value.Service)), StringComparer.Ordinal);
        var run = Interlocked.Increment(ref runs);
        Console.WriteLine($"show: run {run} started.");
        var clock = Stopwatch.StartNew(); show = clock;
        var lines = new List<Task>();
        var n = 0;
        foreach (var e in script["events"]!.AsArray().OfType<JsonObject>().OrderBy(e => (double)e["t"]!))
        {
            var wait = TimeSpan.FromSeconds((double)e["t"]! - Lead) - clock.Elapsed;
            if (wait > TimeSpan.Zero) { try { await Task.Delay(wait, stopped); } catch (OperationCanceledException) { } }
            if (stopped.IsCancellationRequested) break;
            var who = (string)e["who"]!;
            double X() => (double?)e["x"] ?? 0;
            double Y() => (double?)e["y"] ?? 0;
            double Yaw() => (double?)e["yaw"] ?? 0;
            switch ((string)e["kind"]!)
            {
                case "add":
                case "move":
                    {
                        // a performer is brought in where the script says (a second run begins from where it stands), then it walks
                        var cast = Cast[who];
                        var at = m.Get(cast.Persona)?.Location;
                        var sa = MeetingServices.SeatedAt($"SA-{who}-{run}-{++n}", Yaw(), X(), Y());
                        var r = at is null
                            ? await clients[who].PerformAsync("MM-Add", Uc2.C(cast.Persona, at: cast.Place, with: sa))
                            : await clients[who].PerformAsync("MM-Move", Uc2.C(cast.Persona, from: at, to: cast.Place, with: sa));
                        if (r.Http != 200) Console.Error.WriteLine($"show: {e["kind"]} {who} at {e["t"]}: {Uc2.Said(r)}");
                        break;
                    }
                case "say":
                    {
                        var wav = Path.Combine(folder, (string)e["wav"]!);
                        if (!File.Exists(wav)) break;
                        var pcm = Speech.PcmOfWav(await File.ReadAllBytesAsync(wav));
                        var speaker = clients.GetValueOrDefault(who) ?? clients["Anna"];             // the applause is the audience's: the show's first Process puts it
                        var service = Cast.TryGetValue(who, out var c) ? c.Service : Cast["Anna"].Service;
                        var id = $"Show{run}-{who}-{Path.GetFileNameWithoutExtension(wav)}";
                        // each line goes on by itself, in both places: the next one is not waited for - the lines are the script's, and so is the time between them
                        foreach (var (mic, suffix) in new[] { (TheatreMic, ""), (SquareMic, "-S") })
                            lines.Add(Task.Run(async () =>
                            {
                                var r = await Speech.CaptureAsync(speaker, id + suffix, "ULoc-" + service, mic, pcm);
                                if (r.Http != 200) Console.Error.WriteLine($"show: line {id}{suffix}: {Uc2.Said(r)}");
                            }));
                        break;
                    }
            }
        }
        if (stopped.IsCancellationRequested && m.Get(Cast["Anna"].Persona)?.Location is { } from)
        {
            // the last move of the script is the one that takes Anna to the side
            var last = script["events"]!.AsArray().OfType<JsonObject>().Where(e => (string?)e["who"] == "Anna" && (string?)e["kind"] == "move").MaxBy(e => (double)e["t"]!)!;
            var sa = MeetingServices.SeatedAt($"SA-Anna-{run}-{++n}", (double?)last["yaw"] ?? 0, (double?)last["x"] ?? 0, (double?)last["y"] ?? 0);
            var r = await clients["Anna"].PerformAsync("MM-Move", Uc2.C(Cast["Anna"].Persona, from: from, to: Cast["Anna"].Place, with: sa));
            if (r.Http != 200) Console.Error.WriteLine($"show: stop, Anna to the side: {Uc2.Said(r)}");
        }
        await Task.WhenAll(lines);
        Console.WriteLine($"show: run {run} ended after {clock.Elapsed.TotalSeconds:0} s.");
    }
}
