using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Mpai.Mmm.Client;

// THE SCRIPTED SHOW OF THE THEATRE (2026-12-16, the user: "build the scripted show on the stage"; MMM show). The show is the Longer Evening of XRV-LTP, "The Lamplighter": its script is
// Apps/MMM/SHOW/Show/show.json (what the Process Action lists of Test/Data/XRV/LongerEvening say, in the words of the Theatre of MMM city) and its voices are the recordings of its lines.
// The performer is a Process of its own, the show's: the stage and the backstage are its - the Rights to them are its Rights - and the Persona Anna is its Persona. Each line is a Speech Object
// (OSD-BSO-V1.5) that the show's Process places at the stage microphone, an Item of the whole Theatre building: whoever is in the building - the audience in the seats, the people in the foyer -
// hears it, as it goes on (a Speech Object has its own duration). The first slice: Anna walks onto the stage, and her lines, Bot's, the guests' and the applause are heard as Speech Objects.
public sealed class TheatreShow(MInstance m, HttpClient http, string folder)
{
    public const string Service = "TheatreShow", Performer = "Anna-Persona", Stage = "Theatre-Stage", Backstage = "Theatre-Backstage", Mic = "Theatre-Mic", Building = "Theatre";

    // In the world: the show's Process with the Persona Anna, the Rights to the stage and the backstage (they are not public), and the stage microphone. Called when the world is set up.
    public static void Setup(MInstance m, JsonObject world)
    {
        if (world["buildings"]!.AsArray().OfType<JsonObject>().FirstOrDefault(b => (string?)b["id"] == Building) is null) return;
        m.AddService(Service, Performer, "catalogue/Female_Adult_09.glb");
        foreach (var id in new[] { Stage, Backstage }) if (m.Get(id) is { } room) room.Holder = Service;
        m.AddLocation(Mic, holder: Service, isPublic: true, x: 0, y: -6, size: 1, perceptible: false, at: Building);
    }

    private int running;
    public bool Running => Volatile.Read(ref running) == 1;
    private int runs;

    // Starts the show if it is not going on: one at a time. Returns false if one is going on.
    public bool Start()
    {
        if (Interlocked.CompareExchange(ref running, 1, 0) != 0) return false;
        _ = Task.Run(async () => { try { await RunAsync(); } catch (Exception e) { Console.Error.WriteLine("show: " + e); } finally { Volatile.Write(ref running, 0); } });
        return true;
    }

    private async Task RunAsync()
    {
        var script = JsonNode.Parse(await File.ReadAllTextAsync(Path.Combine(folder, "show.json")))!.AsObject();
        var me = new MmmClient(http, Service, m.TokenOf(Service));
        var run = Interlocked.Increment(ref runs);
        var clock = Stopwatch.StartNew();
        var lines = new List<Task>();
        var n = 0;
        foreach (var e in script["events"]!.AsArray().OfType<JsonObject>().OrderBy(e => (double)e["t"]!))
        {
            var wait = TimeSpan.FromSeconds((double)e["t"]!) - clock.Elapsed;
            if (wait > TimeSpan.Zero) await Task.Delay(wait);
            double X() => (double?)e["x"] ?? 0;
            double Y() => (double?)e["y"] ?? 0;
            double Yaw() => (double?)e["yaw"] ?? 0;
            switch ((string)e["kind"]!)
            {
                case "add":
                case "move":
                    {
                        // Anna is brought in at the wing of the stage (a second run begins from where she stands), then she walks
                        var at = m.Get(Performer)?.Location;
                        var sa = MeetingServices.SeatedAt($"SA-Anna-{run}-{++n}", Yaw(), X(), Y());
                        var r = at is null
                            ? await me.PerformAsync("MM-Add", Uc2.C(Performer, at: Stage, with: sa))
                            : await me.PerformAsync("MM-Move", Uc2.C(Performer, from: at, to: Stage, with: sa));
                        if (r.Http != 200) Console.Error.WriteLine($"show: {e["kind"]} Anna at {e["t"]}: {Uc2.Said(r)}");
                        break;
                    }
                case "say":
                    {
                        var wav = Path.Combine(folder, (string)e["wav"]!);
                        if (!File.Exists(wav)) break;
                        var pcm = Speech.PcmOfWav(await File.ReadAllBytesAsync(wav));
                        var id = $"Show{run}-{(string)e["who"]!}-{Path.GetFileNameWithoutExtension(wav)}";
                        // each line goes on by itself: the next one is not waited for - the lines are the script's, and so is the time between them
                        lines.Add(Task.Run(async () =>
                        {
                            var r = await Speech.CaptureAsync(me, id, "ULoc-" + Service, Mic, pcm);
                            if (r.Http != 200) Console.Error.WriteLine($"show: line {id}: {Uc2.Said(r)}");
                        }));
                        break;
                    }
            }
        }
        await Task.WhenAll(lines);
        Console.WriteLine($"show: run {run} ended after {clock.Elapsed.TotalSeconds:0} s.");
    }
}
