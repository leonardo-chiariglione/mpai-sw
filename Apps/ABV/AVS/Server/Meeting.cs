using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

using AIF.Controller;
using Mpai.Aif.Api;

using Mpai.Paf.Pdx;
using Mpai.Paf.Pmx;
using Mpai.Paf.Vcr;

namespace Mpai.Abv.Server;

// THE MEETING OF THE AVATAR-BASED VIDEOCONFERENCE, as the server of the demo holds it (ABV/PROTOCOL.md). Roles of the standard, by what runs here:
// THIS PROGRAM IS THE USER AGENT of the conference (MPAI-AIF V3.0): it takes what the browsers send - checked here, against the rules of a name, an avatar and a seat, before it
// goes anywhere - and gives data to Modules at their Ports by Data Type and Port Number; it takes what they give out. Each Module is run by a Controller of its own (CTR-1):
//   VCT  - of each participant, a Module of Portable Avatar Multiplexing: the Portable Avatar it sends (ID, the Avatar Model at the introduction, the speech); the speech itself
//          is the microphone's PCM;
//   AVS  - one Module for the conference, a Composite of Portable Avatar Demultiplexing and Multiplexing: it takes the Portable Avatar of a participant and gives it back with
//          the Audio-Visual Scene (the room) and the Spatial Attitude (the seat) it is given; the Portable Avatars go to every participant (the speech goes as audio, relayed,
//          positioned by the client); there is no authentication and no translation today;
//   VCR  - one Module per participant, holding the state of each avatar by its ID, seating it and adding its speech at the mouth; what it gives out is what the participant sees;
//   VMS  - the minutes: Whisper recognises each utterance and a line is added to the Summary (the secretary's language model is not there today).
public sealed class Meeting : IDisposable
{
    private const string AvsAim = "1PAF-AVS-V1.6-I01", PdxAim = "1PAF-PDX-V1.6-I01", PmxAim = "1PAF-PMX-V1.6-I01", VctAim = "1PAF-PMX-V1.6-I02", VcrAim = "1PAF-VCR-V1.6-I02";
    public const int Seats = 5, SecretarySeat = 4;
    public const string SecretaryId = "Secretary", SecretaryAvatar = "Thalia";       // a woman of the same set, not offered to the participants
    private const double TableRadius = 1.05;      // the seats on a circle of 1.05 m: across the table is 2 m away, a neighbour 1.2 m

    public sealed record AvatarInfo(string Id, string File, string Label);

    public sealed class SeatView { public string Id = ""; public string Avatar = ""; public double X, Y, Z, Yaw; public bool Speaking; public int Seat; }

    public sealed class Participant
    {
        public string Id = ""; public string Avatar = ""; public int Seat; public bool Secretary; public string Lang = "auto"; public bool Chair;
        public WebSocket? Ws;
        public bool QualifierOk;                                                                 // its audio Qualifier was accepted: only then are its sound frames taken
        public readonly SemaphoreSlim SendLock = new(1, 1);
        public AimModule? Vct, Vcr;                                                              // its Modules, each under a Controller of its own
        public readonly Dictionary<string, SeatView> View = new(StringComparer.Ordinal);       // what this participant's VCR last gave, by avatar ID
        public JsonObject? Introduced;                                                          // its Portable Avatar as the server sent it on: model, room, seat
        public bool Speaking; public long LastVoiced, LastRelayed; public int SpeechCount; public double Floor = 300;
        public int Frames, Relayed; public double MaxLevel, SumLevel, Smooth;                      // what its microphone has sent since the last line of the log
        public readonly List<byte> Utterance = []; public readonly Queue<byte[]> PreRoll = new(); public long UtteranceStart; public int VoicedFrames; public bool InUtterance;
    }

    private readonly object gate = new();
    private readonly List<Participant> participants = [];
    private readonly List<string> minutes = [];
    private readonly Whisper whisper;
    private readonly Subtitles subtitles;
    private readonly string root;
    private readonly AimModule avs;
    public IReadOnlyList<AvatarInfo> Avatars { get; }
    // THE CONFERENCE (2026-11-30): its organiser chairs it - the Secretary taking the minutes or not, a participant asked to leave, the end. At the end the minutes are a file
    // the organiser keeps, and every participant can take them; nobody joins an ended conference.
    public string Title { get; set; } = Environment.GetEnvironmentVariable("ABV_TITLE") ?? "";
    public bool SecretaryOn { get; private set; } = true;
    public bool Ended { get; private set; }
    public string? MinutesFile { get; private set; }
    public double Fov { get; set; } = double.TryParse(Environment.GetEnvironmentVariable("ABV_FOV"), out var fov) ? fov : 105;      // at a table of five your neighbours are 54 degrees from where you look: a field of 115 shows them at the edges

    public Meeting(string root, IReadOnlyList<AvatarInfo> avatars, Whisper whisper)
    {
        this.root = root;
        avs = new AimModule(root, AvsAim, new Dictionary<string, string>(), Make, [PdxAim, PmxAim]);
        Avatars = avatars;
        this.whisper = whisper;
        subtitles = new Subtitles(root);
        // The secretary is there from the start: a pure avatar, seated by the server.
        var secretary = new Participant { Id = SecretaryId, Avatar = SecretaryAvatar, Seat = SecretarySeat, Secretary = true };
        secretary.Vct = new AimModule(root, VctAim, new Dictionary<string, string>(), Make);
        participants.Add(secretary);
        Introduce(secretary);
        Deliver(secretary.Introduced!);
    }

    // ---------------------------------------------------------------- the Portable Avatars

    private static JsonObject Time(string id, long ms) => new()
    {
        ["Header"] = "OSD-STM-V1.5", ["SimpleTimeID"] = id,
        ["SimpleTimeData"] = new JsonArray(new JsonObject { ["FlagsByte"] = 3, ["StartTime"] = ms, ["EndTime"] = ms, ["AccuracyMode"] = "single", ["AccuracyPlusMinus"] = 1 })
    };

    private static (double X, double Y, double Yaw) SeatAt(int seat)
    {
        var a = seat * 2 * Math.PI / Seats;
        return (Math.Round(TableRadius * Math.Cos(a), 3), Math.Round(TableRadius * Math.Sin(a), 3), a + Math.PI);          // facing the centre of the table
    }

    private static JsonObject Attitude(string id, int seat)
    {
        var (x, y, yaw) = SeatAt(seat);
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

    // The room: the Audio-Visual Scene Descriptors the participants' Portable Avatars do not have and the server adds.
    private static JsonObject Room() => new()
    {
        ["Header"] = "OSD-BMS-V1.5", ["MInstanceID"] = "", ["BasicMultimodalSceneDescriptorsID"] = "meeting-room",
        ["BMSDescriptorsSpaceTime"] = new JsonObject { ["Header"] = "OSD-SPT-V1.5", ["MInstanceID"] = "", ["SpaceTimeID"] = "room-st" }
    };

    // The code of each AIM, as the Controller asks for it by its AIM Instance Identifier.
    private static IAimProcessor Make(AIF.Store.AmdStore store, string aim, IReadOnlyDictionary<string, string> settings) => aim switch
    {
        PdxAim => new PdxAimProcessor(aim, AimPortReader.Load(store, aim)),
        PmxAim or VctAim => new PmxAimProcessor(aim, AimPortReader.Load(store, aim)),
        VcrAim => new VideoconferenceClientReceiver(aim, settings),
        _ => throw new ArgumentException($"{aim} is not an AIM of the conference.")
    };

    // One exchange with a Module: the data given at its Input Ports, the Portable Avatar it gave at its Output Port.
    private static JsonObject Exchange(AimModule module, params ControllerApi.Datum[] inputs) =>
        TryExchange(module, inputs) ?? throw new InvalidOperationException($"{module.Aim} gave no Portable Avatar.");

    private static JsonObject? TryExchange(AimModule module, params ControllerApi.Datum[] inputs)
    {
        var given = module.AdvanceAsync(inputs).GetAwaiter().GetResult();
        return given.FirstOrDefault(d => d.DataType == "PAF-PAV-V1.6") is { Json: { } json } ? JsonNode.Parse(json)!.AsObject() : null;
    }

    public void Dispose()
    {
        avs.Dispose();
        subtitles.Dispose();
        List<Participant> all; lock (gate) all = participants.ToList();
        foreach (var p in all) { p.Vct?.Dispose(); p.Vcr?.Dispose(); }
    }

    // VCT of a participant: the Portable Avatar of its introduction - the ID and the Avatar Model (a Basic 3D Model Object that names the file the receivers hold).
    private JsonObject Vct(Participant p, bool introduction, JsonArray? speech = null)
    {
        var inputs = new List<ControllerApi.Datum> { new("string", 1, JsonValue.Create(p.Id)!.ToJsonString()) };
        if (introduction)
            inputs.Add(new("OSD-B3O-V1.5", 1, new JsonObject { ["Header"] = "OSD-B3O-V1.5", ["Basic3DModelObjectID"] = p.Avatar }.ToJsonString()));
        var pav = Exchange(p.Vct!, inputs.ToArray());
        if (speech is not null) pav["SPOOrSPOID"] = speech;
        return pav;
    }

    // AVS: the Module takes the Portable Avatar of a participant and gives it back with the room and the seat it is given (it finds the ID the Portable Avatar carries by itself;
    // authentication is not run today). The seat is the sender's: this program knows whose Portable Avatar it is giving.
    private JsonObject Avs(Participant from, JsonObject fromParticipant) =>
        Exchange(avs,
            new ControllerApi.Datum("PAF-PAV-V1.6", 1, fromParticipant.ToJsonString()),
            new ControllerApi.Datum("OSD-BMS-V1.5", 1, Room().ToJsonString()),
            new ControllerApi.Datum("OSD-OSA-V1.5", 1, Attitude(from.Id, from.Seat).ToJsonString()));

    private void Introduce(Participant p) => p.Introduced = Avs(p, Vct(p, introduction: true));

    // Every participant's VCR takes the Portable Avatar, and what it gives out is kept as that participant's view.
    private void Deliver(JsonObject pav)
    {
        foreach (var c in participants.Where(x => !x.Secretary)) Take(c, pav);
    }

    private static void Take(Participant c, JsonObject pav)
    {
        // The Portable Avatar goes in at the Module's Input Port; it gives out the Scene and the Portable Avatar as it is shown.
        foreach (var avatar in new[] { TryExchange(c.Vcr!, new ControllerApi.Datum("PAF-PAV-V1.6", 1, pav.ToJsonString())) })
        {
            if (avatar is null) continue;
            var list = avatar["AvatarOrAvatarID"]!.AsArray();
            var id = list.OfType<JsonValue>().Select(v => v.TryGetValue<string>(out var s) ? s : null).First(s => !string.IsNullOrEmpty(s))!;
            var model = list.OfType<JsonObject>().FirstOrDefault()?["Basic3DModelObjectID"]?.GetValue<string>() ?? "";
            var at = avatar["AvatarSpatialAttitude"];
            if (at?["Position"]?["CartPosition"] is not JsonArray { Count: 3 } position) continue;                 // not seated: not seen
            var yaw = (double?)at["Orientation"]?["Orientation"]?[2] ?? 0;
            if (!c.View.TryGetValue(id, out var view)) c.View[id] = view = new SeatView { Id = id };
            view.Avatar = model; view.X = (double)position[0]!; view.Y = (double)position[1]!; view.Z = (double)position[2]!; view.Yaw = yaw * Math.PI / 180;
            view.Speaking = avatar["SPOOrSPOID"] is JsonArray { Count: > 0 };
        }
    }

    // ---------------------------------------------------------------- joining, leaving

    public (Participant? Who, string? Error) Join(string name, string avatar, WebSocket ws, string? lang = null, bool chair = false)
    {
        name = (name ?? "").Trim();
        if (Ended) return (null, "the conference has ended");
        if (name.Length is 0 or > 40 || name.Any(ch => !(char.IsLetterOrDigit(ch) || ch is ' ' or '_' or '-' or '\'' or '.'))) return (null, "the name is 1-40 letters, digits, space, ', ., - or _");
        if (name.Equals(SecretaryId, StringComparison.OrdinalIgnoreCase)) return (null, "that name is the secretary's");
        if (Avatars.All(a => a.Id != avatar)) return (null, "unknown avatar");
        lock (gate)
        {
            if (participants.Any(p => p.Id.Equals(name, StringComparison.OrdinalIgnoreCase))) return (null, "name taken");
            // The seats in the order they are given: at a table of five, the two across the table are at 18 degrees from where you look, your neighbours at 54 - outside a field of
            // view of 90. So the second to come sits across the first, the third beside them: everybody has two others in front of them.
            var free = new[] { 0, 2, 3, 1 }.Where(s => participants.All(p => p.Seat != s)).ToList();
            if (free.Count == 0) return (null, "the meeting is full");
            var who = new Participant { Id = name, Avatar = avatar, Seat = free[0], Ws = ws, Lang = new[] { "it", "en", "fr", "pt", "es", "de" }.Contains(lang ?? "") ? lang! : "auto", Chair = chair && !participants.Any(x => x.Chair) };
            who.Vct = new AimModule(root, VctAim, new Dictionary<string, string>(), Make);
            who.Vcr = new AimModule(root, VcrAim, new Dictionary<string, string>(), Make);
            participants.Add(who);
            if (who.Lang != "auto" && participants.Any(x => !x.Secretary && x.Lang != "auto" && x.Lang != who.Lang)) _ = subtitles.Start();      // two languages at the table
            Introduce(who);
            foreach (var q in participants.Where(p => p != who)) Take(who, q.Introduced!);      // the newcomer's VCR learns who is there
            Deliver(who.Introduced!);                                                           // and everybody's, who has come
            return (who, null);
        }
    }

    public void Leave(Participant who)
    {
        lock (gate)
        {
            participants.Remove(who);
            foreach (var c in participants) c.View.Remove(who.Id);
        }
        who.Vct?.Dispose(); who.Vcr?.Dispose();       // its Modules stop with it
    }

    public IEnumerable<Participant> Humans() { lock (gate) return participants.Where(p => !p.Secretary && p.Ws is { State: WebSocketState.Open }).ToList(); }

    public string MinutesText() { lock (gate) return string.Join("\n", minutes); }

    // ---------------------------------------------------------------- what is sent

    public JsonObject SceneFor(Participant c)
    {
        lock (gate)
        {
            var seats = c.View.Values.OrderBy(v => participants.FirstOrDefault(p => p.Id == v.Id)?.Seat ?? 9)
                .Select(v => new JsonObject { ["id"] = v.Id, ["avatar"] = v.Avatar, ["x"] = v.X, ["y"] = v.Y, ["z"] = v.Z, ["yaw"] = Math.Round(v.Yaw, 4), ["speaking"] = v.Speaking });
            return new JsonObject { ["t"] = "scene", ["you"] = c.Id, ["seats"] = new JsonArray(seats.ToArray<JsonNode?>()) };
        }
    }

    public JsonObject Welcome(Participant c) => new()
    {
        ["t"] = "welcome", ["id"] = c.Id, ["seat"] = c.Seat, ["fov"] = Fov, ["minutes"] = MinutesText(), ["chair"] = c.Chair, ["secretary"] = SecretaryOn, ["title"] = Title,
        ["avatars"] = new JsonArray(Avatars.Select(a => (JsonNode?)new JsonObject { ["id"] = a.Id, ["file"] = a.File, ["label"] = a.Label }).ToArray())
    };

    public static async Task SendText(Participant c, JsonNode message)
    {
        if (c.Ws is not { State: WebSocketState.Open } ws) return;
        var bytes = Encoding.UTF8.GetBytes(message.ToJsonString());
        await c.SendLock.WaitAsync();
        try { await ws.SendAsync(bytes, WebSocketMessageType.Text, true, CancellationToken.None); }
        catch (Exception e) when (e is WebSocketException or ObjectDisposedException or InvalidOperationException) { }
        finally { c.SendLock.Release(); }
    }

    // Audio goes to a participant if it can be taken without waiting: a slow one loses sound, it does not hold the others back.
    private static async Task SendAudio(Participant c, byte[] frame)
    {
        if (c.Ws is not { State: WebSocketState.Open } ws) return;
        if (!await c.SendLock.WaitAsync(0)) return;
        try { await ws.SendAsync(frame, WebSocketMessageType.Binary, true, CancellationToken.None); }
        catch (Exception e) when (e is WebSocketException or ObjectDisposedException or InvalidOperationException) { }
        finally { c.SendLock.Release(); }
    }

    public async Task BroadcastScenes() { foreach (var c in Humans()) await SendText(c, SceneFor(c)); }

    public async Task Broadcast(JsonNode message) { foreach (var c in Humans()) await SendText(c, message); }

    // ---------------------------------------------------------------- what comes in

    // A frame of the microphone: Int16 PCM at 16 kHz. Voiced frames (and a hangover) are relayed; the utterances are cut for the minutes.
    public async Task Audio(Participant who, byte[] pcm)
    {
        var now = Environment.TickCount64;
        var level = Rms(pcm);
        who.Floor = level < who.Floor ? level * 0.5 + who.Floor * 0.5 : who.Floor * 0.995 + level * 0.005;      // the noise the microphone makes by itself: falls at once, rises slowly
        var voiced = level > Math.Max(500, who.Floor * 3);
        // What the others hear is more generous than what the minutes take: a quiet microphone must still be heard.
        var heard = level > Math.Max(220, who.Floor * 2.5);
        // TWO MICROPHONES IN ONE ROOM: the voice of one reaches the other's microphone through the air and the loudspeakers, fainter. The louder microphone is the speaker's: what
        // reaches the quieter one, while the other is clearly louder (3 times), is not its owner's speech, and is neither relayed nor minuted under its name.
        who.Smooth = who.Smooth * 0.7 + level * 0.3;
        if ((voiced || heard) && Humans().Any(p => p != who && now - p.LastRelayed < 300 && p.Smooth > who.Smooth * 3)) { voiced = false; heard = false; }
        if (voiced) who.LastVoiced = now;
        if (heard) who.LastRelayed = now;
        who.Frames++; who.SumLevel += level; who.MaxLevel = Math.Max(who.MaxLevel, level);
        var relay = now - who.LastRelayed < 600;

        if (relay)
        {
            var id = Encoding.UTF8.GetBytes(who.Id);
            var frame = new byte[2 + id.Length + pcm.Length];
            frame[0] = 2; frame[1] = (byte)id.Length; id.CopyTo(frame, 2); pcm.CopyTo(frame, 2 + id.Length);
            foreach (var c in Humans().Where(c => c != who)) _ = SendAudio(c, frame);
        }

        // The utterances for the minutes.
        if (!who.InUtterance)
        {
            who.PreRoll.Enqueue(pcm); while (who.PreRoll.Count > 4) who.PreRoll.Dequeue();
            if (voiced) { who.InUtterance = true; who.UtteranceStart = now; who.VoicedFrames = 0; foreach (var f in who.PreRoll) who.Utterance.AddRange(f); who.PreRoll.Clear(); }
        }
        else
        {
            who.Utterance.AddRange(pcm);
            if (voiced) who.VoicedFrames++;
            var silent = now - who.LastVoiced > 800;
            if (silent || now - who.UtteranceStart > 15000)
            {
                var data = who.Utterance.ToArray(); var voicedFrames = who.VoicedFrames;
                who.Utterance.Clear(); who.InUtterance = false; who.VoicedFrames = 0;
                if (voicedFrames >= 6) _ = Minute(who, data);                      // 0.6 s of voice at the least: a cough or a click is not minuted
            }
        }
        await Task.CompletedTask;
    }

    private static double Rms(byte[] pcm)
    {
        if (pcm.Length < 2) return 0;
        double sum = 0; int n = pcm.Length / 2;
        for (var i = 0; i < n; i++) { var s = BitConverter.ToInt16(pcm, 2 * i); sum += (double)s * s; }
        return Math.Sqrt(sum / n);
    }

    private async Task Minute(Participant who, byte[] pcm)
    {
        var text = await whisper.TranscribeAsync(pcm, who.Lang);
        if (text.Length < 2) return;
        AddMinute($"{who.Id}: {text}");
        _ = Subtitle(who, text);
        await Broadcast(new JsonObject { ["t"] = "minutes", ["text"] = MinutesText() });
    }

    // Each listener who speaks another language is given what was said in its own; one translation for each language.
    private async Task Subtitle(Participant who, string text)
    {
        if (who.Lang == "auto") return;
        foreach (var listeners in Humans().Where(c => c != who && c.Lang != "auto" && c.Lang != who.Lang).GroupBy(c => c.Lang))
        {
            var words = await subtitles.TranslateAsync(text, who.Lang, listeners.Key);
            var message = new JsonObject { ["t"] = "subtitle", ["from"] = who.Id, ["text"] = words ?? text, ["lang"] = words is null ? who.Lang : listeners.Key, ["translated"] = words is not null };
            foreach (var c in listeners) await SendText(c, message.DeepClone());
        }
    }

    public void AddMinute(string line) { lock (gate) { if (SecretaryOn && !Ended) minutes.Add(line); } }

    // The organiser's controls.
    public async Task SetSecretary(bool on)
    {
        lock (gate) { if (SecretaryOn == on) return; SecretaryOn = on; minutes.Add(on ? "(the Secretary takes the minutes again)" : "(the Secretary stops taking the minutes)"); }
        await Broadcast(new JsonObject { ["t"] = "secretary", ["on"] = on });
        await Broadcast(new JsonObject { ["t"] = "minutes", ["text"] = MinutesText() });
    }

    public async Task Remove(string id)
    {
        Participant? p; lock (gate) p = participants.FirstOrDefault(x => !x.Secretary && !x.Chair && x.Id.Equals(id, StringComparison.OrdinalIgnoreCase));
        if (p?.Ws is not { } ws) return;
        await SendText(p, new JsonObject { ["t"] = "removed", ["text"] = "The organiser has asked you to leave the conference." });
        try { await ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "removed", CancellationToken.None); } catch (Exception e) when (e is WebSocketException or ObjectDisposedException or InvalidOperationException) { }
    }

    // The end: the minutes are written to the organiser's folder and offered to every participant; then everybody's connection is closed.
    public async Task End(string? folder)
    {
        string text;
        lock (gate) { if (Ended) return; Ended = true; text = string.Join("\n", minutes); }
        if (!string.IsNullOrWhiteSpace(folder))
        {
            try
            {
                Directory.CreateDirectory(folder);
                var file = Path.Combine(folder, $"Minutes {DateTime.Now:yyyy-MM-dd HH-mm}.txt");
                var head = (Title.Length > 0 ? Title + "\n" : "") + $"Avatar-Based Videoconference, {DateTime.Now:yyyy-MM-dd HH:mm}\n\n";
                await File.WriteAllTextAsync(file, head + text + "\n", new UTF8Encoding(true));
                MinutesFile = file;
            }
            catch (Exception e) { Console.WriteLine("[ABV] the minutes could not be written: " + e.Message); }
        }
        await Broadcast(new JsonObject { ["t"] = "ended", ["minutes"] = text, ["file"] = "/api/minutes" });
        foreach (var c in Humans())
            try { await c.Ws!.CloseAsync(WebSocketCloseStatus.NormalClosure, "ended", CancellationToken.None); } catch (Exception e) when (e is WebSocketException or ObjectDisposedException or InvalidOperationException) { }
    }

    // Every 150 ms: who speaks. A change is a Portable Avatar update - the ID and the speech, or the speech gone - which every participant's VCR takes.
    private long lastLog;

    public async Task Tick()
    {
        var now = Environment.TickCount64;
        if (now - lastLog > 5000)
        {
            lastLog = now;
            lock (gate)
                foreach (var p in participants.Where(p => !p.Secretary && p.Frames > 0))
                {
                    Console.WriteLine($"[ABV] {p.Id}: {p.Frames} frames, level avg {p.SumLevel / p.Frames:F0} max {p.MaxLevel:F0}, noise floor {p.Floor:F0}, heard by others {(now - p.LastRelayed < 5000 ? "yes" : "no")}");
                    p.Frames = 0; p.SumLevel = 0; p.MaxLevel = 0;
                }
        }
        var changed = false;
        List<(Participant, bool)> changes = [];
        lock (gate)
        {
            foreach (var p in participants.Where(p => !p.Secretary))
            {
                var speaking = now - p.LastRelayed < 400 && p.LastRelayed > 0;
                if (speaking == p.Speaking) continue;
                p.Speaking = speaking; changes.Add((p, speaking));
            }
            foreach (var (p, speaking) in changes)
            {
                var speech = speaking
                    ? new JsonArray(new JsonObject { ["Header"] = "OSD-BSO-V1.5", ["BasicSpeechObjectID"] = $"speech-{p.Id}-{++p.SpeechCount}" })
                    : new JsonArray();
                Deliver(Avs(p, Vct(p, introduction: false, speech)));
                changed = true;
            }
        }
        if (changed) await BroadcastScenes();
    }

    public async Task Chat(Participant who, string text)
    {
        text = (text ?? "").Trim(); if (text.Length == 0) return; if (text.Length > 400) text = text[..400];
        AddMinute($"{who.Id}: {text}");
        await Broadcast(new JsonObject { ["t"] = "chat", ["from"] = who.Id, ["text"] = text });
        await Broadcast(new JsonObject { ["t"] = "minutes", ["text"] = MinutesText() });
    }
}
