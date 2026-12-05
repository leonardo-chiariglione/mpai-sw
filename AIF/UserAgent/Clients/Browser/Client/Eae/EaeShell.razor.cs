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
public partial class EaeShell : ComponentBase
{
    [Inject] private HttpClient Http { get; set; } = default!;
    [Inject] private IJSRuntime Js { get; set; } = default!;

    private sealed record Speaker(int Number, string From, string Wav);

    private List<string> recordings = [];
    private string? chosen;                               // the name of the recording the page holds
    private string? capture, listen;                      // the Audio Object for the Module; what the person hears of the recording (first microphone)
    private string said = "Choose a recording, listen to it, then press Separate the voices.";
    private List<Speaker> speakers = [];
    private bool busy;
    private string? ownWavName, ownArrayName, ownArray;
    private byte[]? ownWav;

    protected override async Task OnInitializedAsync()
    {
        try { recordings = JsonSerializer.Deserialize<List<string>>(await Http.GetStringAsync("api/eae/recordings")) ?? []; }
        catch (Exception e) { said = "The recordings could not be listed: " + e.Message; }
        if (Http.DefaultRequestHeaders.TryGetValues("MPAI-Client", out var ids))
            try { await Js.InvokeVoidAsync("rca.presence", ids.First()); } catch { }
    }

    private async Task ChooseAsync(string name)
    {
        if (busy) return;
        chosen = name; capture = listen = null; speakers = []; said = "Reading the recording...";
        try { await Take(await Http.GetAsync("api/eae/recordings/" + Uri.EscapeDataString(name)), name); }
        catch (Exception e) { said = "The recording could not be read: " + e.Message; }
    }

    private async Task Take(HttpResponseMessage answer, string name)
    {
        using (answer)
        {
            if (!answer.IsSuccessStatusCode) { chosen = null; said = await answer.Content.ReadAsStringAsync(); return; }
            var o = JsonNode.Parse(await answer.Content.ReadAsStringAsync())!;
            chosen = name; capture = (string?)o["capture"]; listen = (string?)o["listen"];
            said = $"{name}: {(int)o["microphones"]!} microphones, {(double)o["seconds"]!:0.0} seconds. Listen to it, then press Separate the voices.";
        }
    }

    private async Task OwnWavChosen(InputFileChangeEventArgs e)
    {
        try { using var s = e.File.OpenReadStream(10 * 1024 * 1024); var all = new MemoryStream(); await s.CopyToAsync(all); ownWav = all.ToArray(); ownWavName = e.File.Name; await OwnAsync(); }
        catch (IOException) { said = "That recording is too large: at most 10 MB."; }
    }

    private async Task OwnArrayChosen(InputFileChangeEventArgs e)
    {
        try { using var s = e.File.OpenReadStream(100 * 1024); ownArray = await new StreamReader(s).ReadToEndAsync(); ownArrayName = e.File.Name; await OwnAsync(); }
        catch (IOException) { said = "That file is too large to be a description of an array."; }
    }

    // A person's own recording needs both files: the sound, a channel for each microphone, and where the microphones are.
    private async Task OwnAsync()
    {
        speakers = []; capture = listen = chosen = null;
        if (ownWav is null || ownArray is null) { said = ownWav is null ? "Now choose the recording (WAV)." : "Now choose the file that says where the microphones are (JSON)."; return; }
        said = "Reading your recording..."; StateHasChanged();
        try { await Take(await Http.PostAsync("api/eae/own", new StringContent(JsonSerializer.Serialize(new { wav = Convert.ToBase64String(ownWav), array = ownArray }), System.Text.Encoding.UTF8, "application/json")), "Your recording"); }
        catch (Exception e) { said = "Your recording could not be read: " + e.Message; }
    }

    private async Task SeparateAsync()
    {
        if (busy || capture is null) return;
        busy = true; speakers = []; said = "Separating the voices..."; StateHasChanged();
        var clock = System.Diagnostics.Stopwatch.StartNew();
        string? scene = null;
        try
        {
            var workflow = new WorkflowReader().Read(await Http.GetStringAsync("eae/EAE.orch"));
            var north = new RemoteControllerApiAsync(Http) { NewKey = () => Mas.WebCryptoKey.CreateAsync(Js), KeyFromSpki = spki => Mas.WebCryptoKey.FromSpkiAsync(Js, spki) };
            var devices = new DeviceRegistry();
            devices.RegisterDevice("Capture", new Once("OSD-BAO-V1.5", capture));
            devices.RegisterPresent("screen", d => { if (d.TryGetValue("OSD-BAS-V1.5", out var s)) scene = s; return Task.CompletedTask; });
            using var limit = new CancellationTokenSource(TimeSpan.FromMinutes(3));
            await new WorkflowInterpreter(north, devices, line => Console.WriteLine("[workflow] " + line)).RunAsync(workflow, limit.Token);
            if (scene is null) { said = "The voices could not be separated: the Module gave no result."; return; }
            speakers = Read(scene);
            said = speakers.Count switch { 0 => "No voice was found in this recording.", 1 => "One voice was found", _ => $"{speakers.Count} voices were found" };
            if (speakers.Count > 0) said += $", in {clock.Elapsed.TotalSeconds:0.0} seconds.";
        }
        catch (OperationCanceledException) { said = "It took too long and was stopped."; }
        catch (Exception e) { Console.Error.WriteLine(e); said = "The voices could not be separated: " + e.Message; }
        finally { busy = false; StateHasChanged(); }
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
            found.Add(new Speaker(found.Count + 1, Direction(azimuth), wav));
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
