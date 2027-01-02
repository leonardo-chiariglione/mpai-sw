using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Nodes;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.JSInterop;

using Mpai.Mas.Client;
using Mpai.Ua;
using Mpai.Wdl;

namespace Mpai.RcaWeb.Eae;

// ENHANCED AUDIOCONFERENCE EXPERIENCE, THE USER AGENT, IN A BROWSER (2026-12-05). As the App of this computer (Apps/CAE/EAE/App), it runs the Workflow Description EAE.orch against
// ONE Module, 1CAE-EAE-V2.5-I01, held by the Controller of MPAI as a Service, and supplies only devices: "Capture", the recording of a microphone array with its geometry, and the
// screen that presents the Audio Scene. The recording is one of those this host offers (Test\Data\Capture) or the person's own two files. It names no AIM.
// THE AUDIO STAYS ON THE MACHINE OF THE HOST: what the page holds of a recording and of a voice is a mark in the place of its audio (Host\SceneKept.cs), and what is played is asked then.
public partial class EaeShell : ComponentBase
{
    [Inject] private HttpClient Http { get; set; } = default!;
    [Inject] private IJSRuntime Js { get; set; } = default!;

    private sealed record Speaker(int Number, string From, string Audio);

    private sealed class Mix
    {
        public required string Name; public required string Listen;
        public string? Capture;                            // the Audio Object for the Module, its audio kept at the host
        public bool Working;
        public List<Speaker> Voices = [];
    }

    private const string Own = "Your recording";
    private List<Mix> mixes = [];
    private string said = "Listen to a recording, then press Separate the voices.";
    private bool busy;
    private string selected = "", name = "Enhanced Audioconference Experience", what = "";
    private List<string> manual = [];
    private Mix? Current => mixes.FirstOrDefault(m => m.Name == selected) ?? mixes.FirstOrDefault();

    // THALIA'S PANE (2026-12-07): what the App says is The Response; My Command is answered, though this App is worked with its buttons
    private DotNetObjectReference<EaeShell>? pane;
    protected override async Task OnAfterRenderAsync(bool first)
    {
        if (first) await Js.InvokeVoidAsync("rca.paneListen", pane = DotNetObjectReference.Create(this));
        await Js.InvokeVoidAsync("rca.paneWords", "", said, false, false, false);
    }
    [JSInvokable] public void PaneCommand(string words) { said = "This App takes no commands: listen to a recording and press the buttons."; StateHasChanged(); }
    private string? ownFileName, ownArrayName, ownArray;
    private byte[]? ownFile;

    protected override async Task OnInitializedAsync()
    {
        try
        {
            var info = JsonNode.Parse(await Http.GetStringAsync("api/appinfo/EAE"))!;
            manual = [.. info["manual"]!.AsArray().Select(x => (string)x!)]; what = (string?)info["whatItDoes"] ?? ""; name = (string?)info["name"] ?? name;
        }
        catch { }
        try
        {
            var names = JsonSerializer.Deserialize<List<string>>(await Http.GetStringAsync("api/eae/recordings")) ?? [];
            mixes = [.. names.Select(n => new Mix { Name = n, Listen = "api/eae/listen/" + Uri.EscapeDataString(n) })];
        }
        catch (Exception e) { said = "The recordings could not be listed: " + Trouble.Of(e); }
        if (Http.DefaultRequestHeaders.TryGetValues("MPAI-Client", out var ids))
            try { await Js.InvokeVoidAsync("rca.presence", ids.First()); } catch { }
    }

    // What the host says of a recording: the Audio Object for the Module and what a person hears of it, both with a mark where the audio is.
    private async Task<(string Capture, string Listen)?> Take(HttpResponseMessage answer)
    {
        using (answer)
        {
            if (!answer.IsSuccessStatusCode) { said = await answer.Content.ReadAsStringAsync(); return null; }
            var o = JsonNode.Parse(await answer.Content.ReadAsStringAsync())!;
            return ((string)o["capture"]!, Playable((string)o["listen"]!));
        }
    }

    // A mark is asked for at the host when played; a very short audio comes as it is.
    private static string Playable(string data)
    {
        var kept = data.Length < 200 && data.StartsWith(Convert.ToBase64String("mpai-kept"u8.ToArray()), StringComparison.Ordinal);
        return kept ? "api/eae/audio?m=" + Uri.EscapeDataString(data) : "data:audio/wav;base64," + data;
    }

    private async Task OwnFileChosen(InputFileChangeEventArgs e)
    {
        try { using var s = e.File.OpenReadStream(10 * 1024 * 1024); var all = new MemoryStream(); await s.CopyToAsync(all); ownFile = all.ToArray(); ownFileName = e.File.Name; await OwnAsync(); }
        catch (IOException) { said = "That recording is too large: at most 10 MB."; }
    }

    private async Task OwnArrayChosen(InputFileChangeEventArgs e)
    {
        try { using var s = e.File.OpenReadStream(100 * 1024); ownArray = await new StreamReader(s).ReadToEndAsync(); ownArrayName = e.File.Name; await OwnAsync(); }
        catch (IOException) { said = "That file is too large to be a Microphone Array Geometry."; }
    }

    // A person's own: an Audio Object, which may say itself where the microphones are, or an audio file with the Microphone Array Geometry. The host says what is missing.
    private async Task OwnAsync()
    {
        mixes.RemoveAll(m => m.Name == Own);
        if (ownFile is null) { said = "Now choose your Audio Object or audio file."; return; }
        said = "Reading your recording..."; StateHasChanged();
        try
        {
            if (await Take(await Http.PostAsync("api/eae/own", new StringContent(JsonSerializer.Serialize(new { file = Convert.ToBase64String(ownFile), array = ownArray }), System.Text.Encoding.UTF8, "application/json"))) is not { } got) return;
            mixes.Add(new Mix { Name = Own, Listen = got.Listen, Capture = got.Capture });
            selected = Own;
            said = "Your recording is chosen. Press Separate the voices.";
        }
        catch (Exception e) { said = "Your recording could not be read: " + Trouble.Of(e); }
    }

    private async Task SeparateAsync(Mix mix)
    {
        if (busy) return;
        busy = mix.Working = true; mix.Voices = []; said = $"{mix.Name}: separating the audio objects..."; StateHasChanged();
        var clock = System.Diagnostics.Stopwatch.StartNew();
        string? scene = null;
        try
        {
            if (mix.Name != Own)
            {
                // asked each time: the host keeps the audio only for a while
                if (await Take(await Http.GetAsync("api/eae/recordings/" + Uri.EscapeDataString(mix.Name))) is not { } got) return;
                mix.Capture = got.Capture;
            }
            var workflow = new WorkflowReader().Read(await Http.GetStringAsync("eae/EAE.orch"));
            await using var north = new RemoteControllerApiAsync(Http) { NewKey = () => Mas.WebCryptoKey.CreateAsync(Js), KeyFromSpki = spki => Mas.WebCryptoKey.FromSpkiAsync(Js, spki) };
            var devices = new DeviceRegistry();
            devices.RegisterDevice("Capture", new Once("OSD-BAO-V1.5", mix.Capture!));
            devices.RegisterPresent("screen", d => { if (d.TryGetValue("OSD-BAS-V1.5", out var s)) scene = s; return Task.CompletedTask; });
            using var limit = new CancellationTokenSource(TimeSpan.FromMinutes(3));
            await new WorkflowInterpreter(north, devices, line => Console.WriteLine("[workflow] " + line)).RunAsync(workflow, limit.Token);
            if (scene is null) { said = "The audio objects could not be separated: the Module gave no result."; return; }
            mix.Voices = Read(scene);
            said = $"{mix.Name}: " + mix.Voices.Count switch { 0 => "no voice was found", 1 => "one voice", var n => $"{n} voices" }
                 + (mix.Voices.Count > 0 ? $", in {clock.Elapsed.TotalSeconds:0.0} seconds. Press play on each." : ".");
        }
        catch (OperationCanceledException) { said = "It took too long and was stopped."; }
        catch (Exception e) { Console.Error.WriteLine(e); said = "The audio objects could not be separated: " + Trouble.Of(e); }
        finally { busy = mix.Working = false; StateHasChanged(); }
    }

    // The members of the Audio Scene Descriptors: each an Audio Object (a voice) and the direction it comes from (azimuth anticlockwise from the front, in degrees).
    private static List<Speaker> Read(string scene)
    {
        var found = new List<Speaker>();
        foreach (var member in JsonNode.Parse(scene)?["BasicAudioSceneDescriptorsData"] as JsonArray ?? [])
        {
            var wav = (string?)((member?["AObjectIDOrAObject"] as JsonArray)?.FirstOrDefault()?["BasicAudioObjectData"] as JsonArray)?.FirstOrDefault()?["Data"];
            if (wav is null) continue;
            var place = member!["AudioObjectSpaceTime"]?["SpatialAttitude1"]?["Position"]?["SpherPosition"] as JsonArray;
            var azimuth = place is { Count: > 1 } ? (double)place[1]! : double.NaN;
            found.Add(new Speaker(found.Count + 1, Direction(azimuth), Playable(wav)));
        }
        return found;
    }

    private static string Direction(double azimuth)
    {
        if (double.IsNaN(azimuth)) return "direction not given";
        var a = Math.IEEERemainder(azimuth, 360);
        var side = Math.Abs(a) <= 22.5 ? "in front" : Math.Abs(a) >= 157.5 ? "behind" : (Math.Abs(a) < 67.5 ? "front " : Math.Abs(a) > 112.5 ? "behind, " : "") + (a > 0 ? "left" : "right");
        return $"from {(side is "in front" or "behind" ? side : "the " + side)} ({Math.Round(a):0} degrees)";
    }

    // A device that has one thing to give, once.
    private sealed class Once(string dataType, string json) : IDevice
    {
        public Task DeliverAsync(string type, string value, CancellationToken cancel) => Task.CompletedTask;
        public async IAsyncEnumerable<(string DataType, string Json)> ReadAsync([EnumeratorCancellation] CancellationToken cancel) { await Task.CompletedTask; yield return (dataType, json); }
        public Task SafeStopAsync() => Task.CompletedTask;
    }
}
