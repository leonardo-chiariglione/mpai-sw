using System.Text;
using System.Text.Json.Nodes;
using System.Threading.Channels;

using Mpai.Abv.Client;
using Mpai.Aif.Api;
using Mpai.Providers;
using Mpai.Rca;

// THE VIRTUAL MEETING SECRETARY IN A CONFERENCE. It joins the AVS whose address it is given (ABV_AVS), is given in Portable Avatars what the participants say, and gives back
// the Summary and, when it is spoken to, its own Portable Avatar with its voice in it. The Module 1PAF-VMS does the work, under a Controller of its own, driven by the
// workflow PAF-VMS.orch: this program supplies the workflow's three devices (Participant, Minutes, Secretary).

var address = args.FirstOrDefault() ?? Environment.GetEnvironmentVariable("ABV_AVS");
if (address is null) { Console.WriteLine("[VMS] no AVS address (ABV_AVS)"); return 1; }
var folder = new DirectoryInfo(AppContext.BaseDirectory);
while (folder is not null && !Directory.Exists(Path.Combine(folder.FullName, "AIMs", "AMDs"))) folder = folder.Parent;
if (folder is null) { Console.WriteLine("[VMS] the repository (AIMs/AMDs) was not found"); return 1; }
var root = folder.FullName;

const string Me = "Secretary";
var names = new System.Collections.Concurrent.ConcurrentDictionary<string, string>();          // what each participant is called, by the identifier of their Portable Avatars: the AVS says it
var heard = Channel.CreateUnbounded<MeetingUtterance>();
var link = await Link.Connect(new Uri(address));
using var stop = new CancellationTokenSource();
var speaking = new SemaphoreSlim(1, 1);

JsonObject Avatar(params (string Name, JsonNode Value)[] with)
{
    var pav = new JsonObject { ["Header"] = "PAF-PAV-V1.6", ["PortableAvatarID"] = Guid.NewGuid().ToString(), ["AvatarOrAvatarID"] = new JsonArray(Me) };
    foreach (var (name, value) in with) pav[name] = value;
    return pav;
}
void Send(JsonObject pav) => link.Send(new JsonObject { ["t"] = "pav", ["pav"] = pav });

var receiving = Task.Run(async () =>
{
    await link.Receive(message =>
    {
        switch ((string?)message["t"])
        {
            case "welcome":
                var introduction = Avatar();                                      // its Avatar Model, a woman of the set not offered to the participants
                introduction["AvatarOrAvatarID"] = new JsonArray(new JsonObject { ["Header"] = "OSD-B3O-V1.5", ["Basic3DModelObjectID"] = "Thalia" }, Me);
                Send(introduction);
                break;
            case "people" when message["people"] is JsonArray people:
                foreach (var p in people.OfType<JsonObject>()) if ((string?)p["id"] is { } known && (string?)p["name"] is { } called) names[known] = called;
                break;
            case "pav" when message["pav"] is JsonObject pav && Pav.IdOf(pav) is var who && who != Me && Pav.TextOf(pav) is { } said:
                heard.Writer.TryWrite(new MeetingUtterance(names.GetValueOrDefault(who, who), Text: said.Words));
                break;
            case "error": Console.WriteLine("[VMS] " + (string?)message["text"]); stop.Cancel(); break;
            case "ended": stop.Cancel(); break;
        }
        return Task.CompletedTask;
    });
    stop.Cancel();
});
link.Send(new JsonObject { ["t"] = "join", ["role"] = "secretary", ["name"] = Me });

// The Secretary's Portable Avatar. When it carries speech the Secretary is answering: the speech goes inside its Portable Avatars at the pace it is spoken.
async Task Speak(string json)
{
    if (JsonNode.Parse(json)?["SPOOrSPOID"] is not JsonArray { Count: > 0 } speech || speech[0] is not JsonObject first) return;
    var spoken = Mpai.Core.MpaiJson.FromJson<Mpai.Core.BasicSpeechObject>(first.ToJsonString());
    if (spoken is null) return;
    var pcm = Pcm16k(spoken.Data);
    await speaking.WaitAsync();
    try
    {
        if (spoken.DescrMetadata is { Length: > 0 } words) Send(Avatar(("TextObject", Pav.Text(words, "auto", typed: true))));
        Send(Avatar(("SPOOrSPOID", new JsonArray(Pav.SpeechReference($"speech-{Me}-{Guid.NewGuid():N}")))));   // one Portable Avatar, then the speech beside it
        for (var at = 0; at < pcm.Length && !stop.IsCancellationRequested; at += 3200)
        {
            link.SendSound(pcm[at..Math.Min(pcm.Length, at + 3200)]);
            await Task.Delay(100);
        }
        Send(Avatar(("SPOOrSPOID", new JsonArray())));
    }
    finally { speaking.Release(); }
}

var workflow = new Mpai.Wdl.WorkflowReader().Read(File.ReadAllText(Path.Combine(root, "Apps", "ABV", "VMS", "PAF-VMS.orch")));
using var api = new ControllerApi(Path.Combine(root, "AIMs", "AMDs"), Path.Combine(root, "AIMs", "aim-settings.json"), store => new VmsProvider(store));
// ONE THING SAID AT A TIME (2027-01-01: what was said while the Secretary was answering wiped the minutes). The Summary goes round inside the Module, and Summary Creation begins a new one where the
// last has not come back; so what is said next waits here until the Summary with what was said before is out. The time limit is for a language model that does not answer.
var written = new SemaphoreSlim(1, 1);
async Task<MeetingUtterance?> Next(CancellationToken cancel)
{
    if (!await written.WaitAsync(TimeSpan.FromSeconds(60), cancel)) Console.WriteLine("[VMS] no Summary in 60 s: going on");
    return await heard.Reader.ReadAsync(cancel);
}
void Written(string summary)
{
    link.Send(new JsonObject { ["t"] = "summary", ["summary"] = JsonNode.Parse(summary) });
    if (written.CurrentCount == 0) written.Release();
}
var devices = new Mpai.Ua.DeviceRegistry()
    .RegisterDevice("Participant", new ParticipantDevice(Next))
    .RegisterDevice("Minutes", new SummaryDevice(Written))
    .RegisterDevice("Secretary", new SecretaryDevice(pav => { _ = Speak(pav); return Task.CompletedTask; }));
try { await new Mpai.Ua.WorkflowInterpreter(api.Async(), devices, line => Console.WriteLine("[VMS] " + line)).RunAsync(workflow, stop.Token); }
catch (OperationCanceledException) { }
await link.Close("done");
return 0;

// The samples of a WAV file (16 bit), at 16 kHz.
static byte[] Pcm16k(byte[] wav)
{
    if (wav.Length < 44 || Encoding.ASCII.GetString(wav, 0, 4) != "RIFF") return [];
    int rate = 0, channels = 1, at = 12;
    while (at + 8 <= wav.Length)
    {
        var name = Encoding.ASCII.GetString(wav, at, 4);
        var size = BitConverter.ToInt32(wav, at + 4);
        if (name == "fmt ") { channels = BitConverter.ToInt16(wav, at + 10); rate = BitConverter.ToInt32(wav, at + 12); }
        if (name == "data")
        {
            if (rate <= 0) return [];
            var bytes = size <= 0 || at + 8 + size > wav.Length ? wav.Length - at - 8 : size;
            var frames = bytes / (2 * channels);
            var n = (int)((long)frames * 16000 / rate);
            var result = new byte[n * 2];
            for (var i = 0; i < n; i++)
            {
                var x = (double)i * rate / 16000; var j = (int)x; var k = Math.Min(j + 1, frames - 1);
                var a = BitConverter.ToInt16(wav, at + 8 + j * 2 * channels); var b = BitConverter.ToInt16(wav, at + 8 + k * 2 * channels);
                BitConverter.GetBytes((short)(a + (b - a) * (x - j))).CopyTo(result, i * 2);
            }
            return result;
        }
        at += 8 + size + (size & 1);
    }
    return [];
}

// THE MINUTES go to the server as the Summary the Module gave (MMC-SUM-V2.5), for the AVS to pass on.
sealed class SummaryDevice(Action<string> send) : Mpai.Ua.IDevice
{
    public Task DeliverAsync(string dataType, string json, CancellationToken cancel) { send(json); return Task.CompletedTask; }
    public async IAsyncEnumerable<(string DataType, string Json)> ReadAsync([System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancel)
    {
        await Task.Delay(Timeout.Infinite, cancel).ContinueWith(_ => { });
        yield break;
    }
    public Task SafeStopAsync() => Task.CompletedTask;
}
