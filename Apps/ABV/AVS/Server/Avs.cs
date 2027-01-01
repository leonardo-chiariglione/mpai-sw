using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using System.Threading.Channels;

using AIF.Controller;
using AIF.Store;
using Mpai.Abv.Client;
using Mpai.Aif.Api;
using Mpai.Paf.Pdx;
using Mpai.Paf.Pmx;

namespace Mpai.Abv.Server;

// THE AVATAR VIDEOCONFERENCE SERVER (AVS): the Module 1PAF-AVS under a Controller of its own, and this program as its User Agent, running the workflow PAF-AVS: it obtains
// what the Module is to be given - the room, the seat and the Portable Avatar of who sent it, the Summary - and renders what the Module gives, to every participant. Those who take part - the clients of the
// participants, the Virtual Meeting Secretary - join it over a connection and speak to it in Portable Avatars: the AVS gives each back with the room and the seat of who sent
// it, and every one gets it. The Summary the Secretary sends goes through the AVS to everybody. It knows nothing of pages, microphones or recognition.
public sealed class Avs : IDisposable
{
    private const string AvsAim = "1PAF-AVS-V1.6-I01", PdxAim = "1PAF-PDX-V1.6-I01", PmxAim = "1PAF-PMX-V1.6-I01";
    public const int Seats = 5, SecretarySeat = 4;
    public const string SecretaryId = "Secretary";
    private const double TableRadius = 1.05;      // the seats on a circle of 1.05 m: across the table is 2 m away, a neighbour 1.2 m

    private sealed class Member
    {
        public required string Id; public required Known Who; public required int Seat; public required Link Link; public bool Secretary, Chair;
        public JsonObject? Introduced;                                    // its Portable Avatar as the AVS gave it: model, room, seat
    }

    // WHO A PARTICIPANT IS AND HOW THEY ARE CALLED ARE TWO THINGS (2027-01-01, the user: "the two must have different names - why? there are many john smiths"). The AVS gives everybody who joins an
    // identifier, which is the Avatar ID of their Portable Avatars and is shown to nobody. The name is only shown. Two of the same name are told apart by the organisation, and where that is the same
    // too, by a number. Everybody who has been in the conference stays in this list, so that a name in the minutes never comes to mean somebody else; who comes back gets their own again.
    private sealed record Known(string Name, string Organisation, int Number);
    private readonly List<Known> everyone = [];

    private string Shown(Known who) => everyone.Count(k => Same(k.Name, who.Name)) < 2 ? who.Name
        : who.Name + (who.Organisation.Length > 0 ? $" ({who.Organisation})" : "") + (who.Number > 1 ? $" {who.Number}" : "");
    private static bool Same(string a, string b) => a.Equals(b, StringComparison.OrdinalIgnoreCase);

    private Known Meet(string name, string organisation)
    {
        var alike = everyone.Where(k => Same(k.Name, name) && Same(k.Organisation, organisation)).ToList();
        if (alike.FirstOrDefault(k => members.All(m => m.Who != k)) is { } back) return back;
        var who = new Known(name, organisation, alike.Count + 1);
        everyone.Add(who);
        return who;
    }

    // The names to show, by identifier: to everybody, whenever somebody joins (a name that was alone may no longer be).
    private JsonObject Names() => new()
    {
        ["t"] = "people", ["people"] = new JsonArray(members.Select(m => (JsonNode?)new JsonObject { ["id"] = m.Id, ["name"] = Shown(m.Who) }).ToArray())
    };

    private readonly object gate = new();
    private readonly List<Member> members = [];
    private readonly Channel<(string DataType, string Json)> given = Channel.CreateUnbounded<(string, string)>();   // for the Module, in the order it is to have them
    private readonly CancellationTokenSource stop = new();
    private readonly Task run;
    private readonly string chairKey;
    private readonly HashSet<string> avatars;
    private string summary = "";
    private readonly List<string> lines = [];                             // the words said, while there is no Secretary
    private long lastText;

    public string Title { get; set; } = Environment.GetEnvironmentVariable("ABV_TITLE") ?? "";
    public double Fov { get; set; } = double.TryParse(Environment.GetEnvironmentVariable("ABV_FOV"), out var f) ? f : 105;
    public bool SecretaryOn { get; private set; } = true;
    public bool Ended { get; private set; }
    public string? MinutesFile { get; private set; }
    public string? MinutesFolder { get; init; }
    public int People { get { lock (gate) return members.Count(m => !m.Secretary); } }

    public Avs(string root, IEnumerable<string> avatarIds, string chairKey)
    {
        this.chairKey = chairKey;
        avatars = [.. avatarIds];
        var workflow = new Mpai.Wdl.WorkflowReader().Read(File.ReadAllText(Path.Combine(root, "Apps", "ABV", "AVS", "PAF-AVS.orch")));
        var api = new ControllerApi(Path.Combine(root, "AIMs", "AMDs"), Path.Combine(root, "AIMs", "aim-settings.json"), store => new AvsProvider(store));
        var devices = new Mpai.Ua.DeviceRegistry()
            .RegisterDevice("Participants", new ParticipantsDevice(this))
            .RegisterDevice("Minutes", new Mpai.Rca.MinutesDevice(text => { Summary(text); return Task.CompletedTask; }));
        run = Task.Run(async () =>
        {
            try { await new Mpai.Ua.WorkflowInterpreter(api.Async(), devices, Say).RunAsync(workflow, stop.Token); }
            catch (OperationCanceledException) { }
            catch (Exception e) { Console.WriteLine("[AVS] " + e.Message); }
            finally { api.Dispose(); }
        });
    }

    // The data of every message is not written to the log; what is unusual is.
    private static void Say(string line)
    {
        if (!(line.StartsWith("[C] ") || line.StartsWith("stream ") || line.StartsWith("deliver ")) || line.Contains("fail")) Console.WriteLine("[AVS] " + line);
    }

    private sealed class AvsProvider(AmdStore store) : IAimProvider
    {
        public bool CanCreate(string aimName) => aimName is PdxAim or PmxAim;
        public IAimProcessor Create(string aimName, IReadOnlyDictionary<string, string> settings, AIF.SharedStorage.ISharedStorage? storage) => aimName switch
        {
            PdxAim => new PdxAimProcessor(aimName, AimPortReader.Load(store, aimName)),
            PmxAim => new PmxAimProcessor(aimName, AimPortReader.Load(store, aimName)),
            _ => throw new ArgumentException($"{aimName} is not an AIM of the AVS.")
        };
    }

    // THE PARTICIPANTS, as the workflow sees them: one device, which gives what came from them in order, and takes the Portable Avatars for them.
    private sealed class ParticipantsDevice(Avs avs) : Mpai.Ua.IDevice
    {
        public Task DeliverAsync(string dataType, string json, CancellationToken cancel)
        {
            if (JsonNode.Parse(json) is JsonObject pav) avs.ToParticipants(pav);
            return Task.CompletedTask;
        }

        public async IAsyncEnumerable<(string DataType, string Json)> ReadAsync([EnumeratorCancellation] CancellationToken cancel)
        {
            while (await avs.given.Reader.WaitToReadAsync(cancel))
                while (avs.given.Reader.TryRead(out var datum)) yield return datum;
        }

        public Task SafeStopAsync() => Task.CompletedTask;
    }

    public string MinutesText() { lock (gate) return summary.Length > 0 ? summary : string.Join("\n", lines); }

    // One connection, from a join to its end.
    public async Task Serve(Link link)
    {
        Member? me = null;
        await link.Receive(async message =>
        {
            try
            {
                switch ((string?)message["t"])
                {
                    case "join" when me is null: me = Join(message, link); break;
                    case "pav" when me is not null && message["pav"] is JsonObject pav: Take(me, pav); break;
                    case "summary" when me is { Secretary: true } && message["summary"] is JsonObject sum: given.Writer.TryWrite(("MMC-SUM-V2.5", sum.ToJsonString())); break;
                    case "secretary" when me is { Chair: true }:
                        lock (gate) SecretaryOn = (bool?)message["on"] ?? true;
                        ToAll(new JsonObject { ["t"] = "secretary", ["on"] = SecretaryOn });
                        break;
                    case "remove" when me is { Chair: true }: await Remove((string?)message["id"] ?? ""); break;
                    case "end" when me is { Chair: true }: await End(); break;
                }
            }
            catch (Exception e) { Console.WriteLine("[ABV] AVS: " + e.Message); }
        }, sound => { if (me is not null) Relay(me, sound); return Task.CompletedTask; });
        if (me is not null) Leave(me);
    }

    private Member? Join(JsonObject message, Link link)
    {
        Member? Refuse(string why) { link.Send(new JsonObject { ["t"] = "error", ["text"] = why }); return null; }
        var secretary = (string?)message["role"] == "secretary";
        var name = secretary ? SecretaryId : ((string?)message["name"] ?? "").Trim();
        if (Ended) return Refuse("the conference has ended");
        if (name.Length is 0 or > 40 || name.Any(ch => !(char.IsLetterOrDigit(ch) || ch is ' ' or '_' or '-' or '\'' or '.'))) return Refuse("the name is 1-40 letters, digits, space, ', ., - or _");
        if (!secretary && name.Equals(SecretaryId, StringComparison.OrdinalIgnoreCase)) return Refuse("that name is the secretary's");
        if (!secretary && !avatars.Contains((string?)message["avatar"] ?? "")) return Refuse("unknown avatar");
        var organisation = new string([.. ((string?)message["organisation"] ?? "").Where(ch => char.IsLetterOrDigit(ch) || " _-'.&,/+".Contains(ch))]).Trim();
        if (organisation.Length > 60) organisation = organisation[..60].Trim();
        lock (gate)
        {
            // At a table of five, the second to come sits across the first, the third beside them: everybody has two others in front of them.
            var free = secretary ? [SecretarySeat] : new[] { 0, 2, 3, 1 }.Where(s => members.All(m => m.Seat != s)).ToList();
            if (free.Count == 0) return Refuse("the meeting is full");
            var key = (string?)message["chair"] ?? "";
            var chair = !secretary && chairKey.Length > 0 && CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(key), Encoding.UTF8.GetBytes(chairKey)) && !members.Any(m => m.Chair);
            var me = new Member { Id = secretary ? SecretaryId : "P-" + Guid.NewGuid().ToString("N")[..12], Who = secretary ? new Known(SecretaryId, "", 1) : Meet(name, organisation), Seat = free[0], Link = link, Secretary = secretary, Chair = chair };
            members.Add(me);
            link.Send(new JsonObject
            {
                ["t"] = "welcome", ["id"] = me.Id, ["seat"] = me.Seat, ["fov"] = Fov, ["minutes"] = MinutesText(), ["chair"] = me.Chair, ["secretary"] = SecretaryOn, ["title"] = Title
            });
            ToAll(Names());
            foreach (var other in members.Where(m => m != me && m.Introduced is not null))             // the newcomer learns who is there
                link.Send(new JsonObject { ["t"] = "pav", ["seat"] = other.Seat, ["pav"] = other.Introduced!.DeepClone() });
            Console.WriteLine($"[ABV] {Shown(me.Who)} joins at seat {me.Seat}");
            return me;
        }
    }

    // A Portable Avatar of a member, for the AVS Module: with it the room and the seat the Module is to give it.
    private void Take(Member from, JsonObject pav)
    {
        if (Pav.IdOf(pav) != from.Id) return;                             // nobody speaks under another's ID
        lock (gate)
        {
            if (Ended) return;
            given.Writer.TryWrite(("OSD-BMS-V1.5", Room().ToJsonString()));
            given.Writer.TryWrite(("OSD-OSA-V1.5", Attitude(from.Id, from.Seat).ToJsonString()));
            given.Writer.TryWrite(("PAF-PAV-V1.6", pav.ToJsonString()));
        }
    }

    // THE SPEECH travels beside its Portable Avatar, which carries the reference to it: passed on as it comes, to every participant but who speaks.
    private void Relay(Member from, byte[] pcm)
    {
        var name = Encoding.UTF8.GetBytes(from.Id);
        var frame = new byte[2 + name.Length + pcm.Length];
        frame[0] = 2; frame[1] = (byte)name.Length; name.CopyTo(frame, 2); pcm.CopyTo(frame, 2 + name.Length);
        lock (gate) { if (Ended) return; foreach (var to in members) if (to != from && !to.Secretary) to.Link.SendSound(frame); }
    }

    // What the Module gives: the Portable Avatar with its room and seat, to everybody.
    private void ToParticipants(JsonObject pav)
    {
        lock (gate)
        {
            var from = members.FirstOrDefault(m => m.Id == Pav.IdOf(pav));
            if (Ended || from is null) return;                            // who sent it has left
            if (from.Introduced is null)
            {
                from.Introduced = pav.DeepClone().AsObject();
                from.Introduced.Remove("SPOOrSPOID"); from.Introduced.Remove("TextObject");
            }
            if (Pav.TextOf(pav) is { } said && !from.Secretary && SecretaryOn)
            {
                lastText = Environment.TickCount64;
                if (!members.Any(m => m.Secretary)) { lines.Add($"{Shown(from.Who)}: {said.Words}"); ToAll(new JsonObject { ["t"] = "minutes", ["text"] = MinutesText() }); }
            }
            foreach (var to in members)
            {
                if (to.Secretary && (!SecretaryOn || Pav.TextOf(pav) is null)) continue;               // the Secretary is given what was said, not the sound
                to.Link.Send(new JsonObject { ["t"] = "pav", ["seat"] = from.Seat, ["pav"] = pav.DeepClone() });
            }
        }
    }

    private void Summary(string text)
    {
        lock (gate) { if (Ended || text.Length == 0) return; summary = text; lastText = 0; }
        ToAll(new JsonObject { ["t"] = "minutes", ["text"] = text });
    }

    private void ToAll(JsonObject message) { lock (gate) foreach (var m in members) m.Link.Send(message.DeepClone()); }

    private void Leave(Member who)
    {
        lock (gate) members.Remove(who);
        Console.WriteLine($"[ABV] {Shown(who.Who)} leaves");
        ToAll(new JsonObject { ["t"] = "left", ["id"] = who.Id });
    }

    private async Task Remove(string id)
    {
        Member? m; lock (gate) m = members.FirstOrDefault(x => !x.Secretary && !x.Chair && x.Id.Equals(id, StringComparison.OrdinalIgnoreCase));
        if (m is null) return;
        m.Link.Send(new JsonObject { ["t"] = "removed", ["text"] = "The organiser has asked you to leave the conference." });
        await m.Link.Close("removed");
    }

    // The end: the minutes are written to the organiser's folder and offered to every participant; then everybody's connection is closed.
    private async Task End()
    {
        for (var i = 0; i < 40 && lastText > 0 && Environment.TickCount64 - lastText < 10000; i++) await Task.Delay(250);      // the last words reach the minutes
        string text;
        lock (gate) { if (Ended) return; Ended = true; text = MinutesText(); }
        if (!string.IsNullOrWhiteSpace(MinutesFolder))
        {
            try
            {
                Directory.CreateDirectory(MinutesFolder);
                var file = Path.Combine(MinutesFolder, $"Minutes {DateTime.Now:yyyy-MM-dd HH-mm}.txt");
                var head = (Title.Length > 0 ? Title + "\n" : "") + $"Avatar-Based Videoconference, {DateTime.Now:yyyy-MM-dd HH:mm}\n\n";
                await File.WriteAllTextAsync(file, head + text + "\n", new UTF8Encoding(true));
                MinutesFile = file;
                Console.WriteLine("[ABV] minutes: " + file);
            }
            catch (Exception e) { Console.WriteLine("[ABV] the minutes could not be written: " + e.Message); }
        }
        ToAll(new JsonObject { ["t"] = "ended", ["minutes"] = text, ["file"] = "/api/minutes" });
        List<Member> all; lock (gate) all = members.ToList();
        foreach (var m in all) await m.Link.Close("ended");
    }

    // The room: the Audio-Visual Scene Descriptors the participants' Portable Avatars do not have and the AVS adds.
    private static JsonObject Room() => new()
    {
        ["Header"] = "OSD-BMS-V1.5", ["MInstanceID"] = "", ["BasicMultimodalSceneDescriptorsID"] = "meeting-room",
        ["BMSDescriptorsSpaceTime"] = new JsonObject { ["Header"] = "OSD-SPT-V1.5", ["MInstanceID"] = "", ["SpaceTimeID"] = "room-st" }
    };

    private static JsonObject Time(string id, long ms) => new()
    {
        ["Header"] = "OSD-STM-V1.5", ["SimpleTimeID"] = id,
        ["SimpleTimeData"] = new JsonArray(new JsonObject { ["FlagsByte"] = 3, ["StartTime"] = ms, ["EndTime"] = ms, ["AccuracyMode"] = "single", ["AccuracyPlusMinus"] = 1 })
    };

    private static JsonObject Attitude(string id, int seat)
    {
        var a = seat * 2 * Math.PI / Seats;
        var x = Math.Round(TableRadius * Math.Cos(a), 3); var y = Math.Round(TableRadius * Math.Sin(a), 3); var yaw = a + Math.PI;          // facing the centre of the table
        var ms = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        return new JsonObject
        {
            ["Header"] = "OSD-OSA-V1.5", ["ObjectSpatialAttitudeID"] = "osa-" + id, ["SpatialAttitudeTime"] = Time("osa-" + id + "-T", ms),
            ["General"] = new JsonObject { ["CoordType"] = "Cartesian" },
            ["Position"] = new JsonObject
            {
                ["Header"] = "OSD-OPS-V1.5", ["PositionID"] = "osa-" + id + "-P", ["General"] = new JsonObject { ["CoordType"] = "Cartesian" },
                ["CartPosition"] = new JsonArray(x, y, 0.0), ["CartPositionAccuracy"] = new JsonArray(0.05, 0.05, 0.05), ["CartVelocity"] = new JsonArray(0.0, 0.0, 0.0)
            },
            ["Orientation"] = new JsonObject { ["Header"] = "OSD-OOR-V1.5", ["OrientationID"] = "osa-" + id + "-O", ["Orientation"] = new JsonArray(0.0, 0.0, Math.Round(yaw * 180 / Math.PI, 3)) }
        };
    }

    public void Dispose()
    {
        stop.Cancel();
        given.Writer.TryComplete();
        if (!run.Wait(TimeSpan.FromSeconds(5))) Console.WriteLine("[AVS] the workflow did not end in 5 s");
    }
}
