using System.Net.WebSockets;
using System.Text;
using System.Text.Json.Nodes;

namespace Mpai.Abv.Client;

// WHAT THE HOST OF A CLIENT GIVES IT: translation, and whether another microphone of the same room is hearing the same voice louder.
public sealed record ClientServices(
    Func<string, string, string, Task<string?>> Translate,
    Func<ParticipantClient, bool> LouderElsewhere);

// THE CLIENT OF ONE PARTICIPANT. The browser is its microphone, screen and loudspeaker (link to the page); it has the participant's TX/RX terminal; it speaks to the AVS only in
// Portable Avatars and the meeting's control messages (link to the AVS).
public sealed class ParticipantClient : IDisposable
{
    private readonly Link page, avs;
    private Transmitter transmitter = null!;
    private Receiver receiver = null!;
    private readonly ClientServices services;
    private readonly object gate = new();
    private readonly Dictionary<string, JsonObject> view = new(StringComparer.Ordinal);          // what VRX last gave, by avatar ID
    private readonly Dictionary<string, (int Seat, long Heard)> seats = new(StringComparer.Ordinal);
    private JsonObject? welcome;
    private readonly Dictionary<string, (JsonNode? Face, JsonNode? Body)> pictured = new(StringComparer.Ordinal);   // what the latest camera picture of each showed

    private readonly Dictionary<string, string> names = new(StringComparer.Ordinal);             // what to call each: the AVS says it; the identifier is shown to nobody

    public string Id { get; private set; } = "";                                                 // given by the AVS at the welcome
    public string Language { get; private set; } = "auto";
    public bool AudioAccepted { get; set; }
    public double Level { get; private set; }
    public long LastRelayed { get; private set; }

    private ParticipantClient(Link page, Link avs, ClientServices services)
    { this.page = page; this.avs = avs; this.services = services; }

    // Joins the conference for this participant, or says why not (to the page).
    public static async Task<ParticipantClient?> Join(string root, Uri avsAddress, Link page, ClientServices services, string name, string organisation, string avatar, string language, string? chairKey)
    {
        var link = await Link.Connect(avsAddress);
        var client = new ParticipantClient(page, link, services) { Language = language };
        client.receiver = new Receiver(root, client.Render);
        var answered = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        _ = Task.Run(async () =>
        {
            await link.Receive(async message =>
            {
                try { await client.FromAvs(message, answered); }
                catch (Exception e) { Console.WriteLine("[ABV] client " + name.Trim() + ": " + e.Message); }
            }, sound => { page.SendSound(sound); return Task.CompletedTask; });                 // the speech of the others, as it is spoken
            answered.TrySetResult(false);
        });
        link.Send(new JsonObject { ["t"] = "join", ["role"] = "participant", ["name"] = name.Trim(), ["organisation"] = organisation.Trim(), ["avatar"] = avatar, ["chair"] = chairKey ?? "" });
        if (await Task.WhenAny(answered.Task, Task.Delay(20000)) != answered.Task || !answered.Task.Result) { client.Dispose(); return null; }
        client.transmitter = new Transmitter(root, client.Id);
        client.transmitter.Give(new TransmitterEvent(client.ToServer) { Model = avatar });                      // the introduction
        return client;
    }

    // ---------------------------------------------------------------- from the AVS (receiving)

    private async Task FromAvs(JsonObject message, TaskCompletionSource<bool> answered)
    {
        switch ((string?)message["t"])
        {
            case "welcome":
                welcome = message.DeepClone().AsObject();
                Id = (string?)message["id"] ?? "";
                page.Send(message.DeepClone());
                answered.TrySetResult(true);
                break;
            case "error":
                page.Send(message.DeepClone());
                answered.TrySetResult(false);
                break;
            case "people" when message["people"] is JsonArray people:
                lock (gate) foreach (var p in people.OfType<JsonObject>()) if ((string?)p["id"] is { } who && (string?)p["name"] is { } called) names[who] = called;
                Scene();
                break;
            case "pav" when message["pav"] is JsonObject pav:
                receiver.Receive(pav.DeepClone().AsObject(), (int?)message["seat"] ?? 9);
                break;
            case "left" when (string?)message["id"] is { } gone:
                lock (gate) { view.Remove(gone); seats.Remove(gone); pictured.Remove(gone); }
                Scene();
                break;
            default:                                                                             // minutes, secretary, removed, ended
                page.Send(message.DeepClone());
                break;
        }
    }

    private string Called(string id) { lock (gate) return names.GetValueOrDefault(id, id); }

    // The rendering of one exchange of the receiver: the Portable Avatar that arrived, and the avatar as the Module now gives it.
    private async Task Render(JsonObject pav, int seat, JsonObject shown)
    {
        var id = Pav.IdOf(pav);
        if (id.Length > 0)
        {
            bool changed;
            // Face and body are those of the latest camera picture: a picture that shows no body cancels the body an earlier one showed.
            if (pav["FaceDescriptorsObject"] is JsonObject) lock (gate) pictured[id] = (pav["FaceDescriptorsObject"]!.DeepClone(), pav["BodyDescriptorsObject"]?.DeepClone());
            (JsonNode? Face, JsonNode? Body) picture; bool known; lock (gate) known = pictured.TryGetValue(id, out picture);
            if (known)
            {
                shown["FaceDescriptorsObject"] = picture.Face?.DeepClone();
                shown["BodyDescriptorsObject"] = picture.Body?.DeepClone();
            }
            var seen = Seen(id, shown);
            lock (gate)
            {
                changed = seen is not null && (!view.TryGetValue(id, out var before) || !JsonNode.DeepEquals(before, seen));
                if (changed) { view[id] = seen!; seats[id] = (seat, 0); }
            }
            if (changed) Scene();
        }
        if (Pav.TextOf(pav) is { } said)
        {
            if (said.Typed) page.Send(new JsonObject { ["t"] = "chat", ["from"] = Called(id), ["text"] = said.Words });
            else if (id != Id && said.Language != "auto" && Language != "auto" && said.Language != Language)
            {
                var words = await services.Translate(said.Words, said.Language, Language);
                page.Send(new JsonObject { ["t"] = "subtitle", ["from"] = Called(id), ["text"] = words ?? said.Words, ["lang"] = words is null ? said.Language : Language, ["translated"] = words is not null });
            }
        }
    }

    // An avatar as the page draws it; null while it is not seated.
    private static JsonObject? Seen(string id, JsonObject avatar)
    {
        var model = avatar["AvatarOrAvatarID"]?.AsArray().OfType<JsonObject>().FirstOrDefault()?["Basic3DModelObjectID"]?.GetValue<string>() ?? "";
        var at = avatar["AvatarSpatialAttitude"];
        if (at?["Position"]?["CartPosition"] is not JsonArray { Count: 3 } p) return null;
        var yaw = (double?)at["Orientation"]?["Orientation"]?[2] ?? 0;
        var drawn = new JsonObject
        {
            ["id"] = id, ["avatar"] = model, ["x"] = (double)p[0]!, ["y"] = (double)p[1]!, ["z"] = (double)p[2]!,
            ["yaw"] = Math.Round(yaw * Math.PI / 180, 4), ["speaking"] = avatar["SPOOrSPOID"] is JsonArray { Count: > 0 }
        };
        // How the face and the body are: the numbers of the Face and Body Descriptors Objects the Portable Avatar carries, for the page to move the avatar with.
        var face = avatar["FaceDescriptorsObject"] is JsonObject f ? Mpai.Core.MpaiJson.FromJson<Mpai.Core.OSD.FaceDescriptorsObject>(f.ToJsonString())?.Embedding() : null;
        if (face is { Length: 10 }) drawn["face"] = new JsonArray(face.Select(v => (JsonNode?)Math.Round(v, 3)).ToArray());
        var body = avatar["BodyDescriptorsObject"] is JsonObject b ? Mpai.Core.MpaiJson.FromJson<Mpai.Core.OSD.BodyDescriptorsObject>(b.ToJsonString())?.Content() : null;
        if (body is not null && Mpai.Core.OSD.EmbeddingCodec.FromBase64(body) is { Length: 132 } k) drawn["body"] = new JsonArray(k.Select(v => (JsonNode?)Math.Round(v, 3)).ToArray());
        return drawn;
    }

    private void Scene()
    {
        JsonNode?[] list;
        lock (gate) list = view.OrderBy(v => seats.TryGetValue(v.Key, out var s) ? s.Seat : 9).Select(v => { var seen = v.Value.DeepClone(); seen["name"] = names.GetValueOrDefault(v.Key, v.Key); return (JsonNode?)seen; }).ToArray();
        page.Send(new JsonObject { ["t"] = "scene", ["you"] = Id, ["seats"] = new JsonArray(list) });
    }

    // ---------------------------------------------------------------- from the page (transmitting)

    private readonly List<byte> utterance = [];
    private readonly Queue<byte[]> preRoll = new();
    private long lastVoiced, started;
    private int voicedFrames, speeches;
    private bool inUtterance, sending;
    private double floor = 300;

    // A frame of the microphone: Int16 PCM at 16 kHz. Voiced frames (and a hangover) travel inside Portable Avatars; the utterances are recognised.
    public void Audio(byte[] pcm)
    {
        var now = Environment.TickCount64;
        var level = Rms(pcm);
        floor = level < floor ? level * 0.5 + floor * 0.5 : floor * 0.995 + level * 0.005;     // the noise the microphone makes by itself: falls at once, rises slowly
        var voiced = level > Math.Max(500, floor * 3);
        var heard = level > Math.Max(220, floor * 2.5);                                          // what the others hear is more generous than what is recognised
        Level = Level * 0.7 + level * 0.3;
        if ((voiced || heard) && services.LouderElsewhere(this)) { voiced = false; heard = false; }
        if (voiced) lastVoiced = now;
        if (heard) LastRelayed = now;

        if (now - LastRelayed < 600)
        {
            if (!sending)
            {
                sending = true;                                                                  // a speech starts: one Portable Avatar, then its samples beside it
                transmitter.Give(new TransmitterEvent(ToServer) { Speech = Pav.SpeechReference($"speech-{Id}-{++speeches}"), Starting = true });
            }
            avs.SendSound(pcm);
        }
        else if (sending)
        {
            sending = false;                                                                     // the speech is over: an update that says so
            transmitter.Give(new TransmitterEvent(quiet => { quiet["SPOOrSPOID"] = new JsonArray(); ToServer(quiet); }));
        }

        if (!inUtterance)
        {
            preRoll.Enqueue(pcm); while (preRoll.Count > 4) preRoll.Dequeue();
            if (voiced) { inUtterance = true; started = now; voicedFrames = 0; foreach (var f in preRoll) utterance.AddRange(f); preRoll.Clear(); }
        }
        else
        {
            utterance.AddRange(pcm);
            if (voiced) voicedFrames++;
            if (now - lastVoiced > 800 || now - started > 15000)
            {
                var data = utterance.ToArray(); var n = voicedFrames;
                utterance.Clear(); inUtterance = false; voicedFrames = 0;
                if (n >= 6) transmitter.Give(new TransmitterEvent(ToServer) { Speech = Pav.Speech($"said-{Id}-{++speeches}", data, Language) });   // 0.6 s of voice at the least: a cough or a click is not speech
            }
        }
    }

    // A picture of the participant's camera.
    public void Picture(byte[] jpeg) => transmitter.Give(new TransmitterEvent(ToServer) { Picture = jpeg });

    private void ToServer(JsonObject pav) => avs.Send(new JsonObject { ["t"] = "pav", ["pav"] = pav });

    public void Chat(string text)
    {
        text = text.Trim(); if (text.Length == 0) return; if (text.Length > 400) text = text[..400];
        transmitter.Give(new TransmitterEvent(ToServer) { Text = Pav.Text(text, Language, typed: true) });
    }

    // The organiser's controls, which the AVS grants only to the chair.
    public void Control(JsonObject message) => avs.Send(message.DeepClone());

    private static double Rms(byte[] pcm)
    {
        if (pcm.Length < 2) return 0;
        double sum = 0; var n = pcm.Length / 2;
        for (var i = 0; i < n; i++) { var s = BitConverter.ToInt16(pcm, 2 * i); sum += (double)s * s; }
        return Math.Sqrt(sum / n);
    }

    public void Dispose()
    {
        _ = avs.Close("left");
        receiver?.Dispose();
        transmitter?.Dispose();
    }
}
