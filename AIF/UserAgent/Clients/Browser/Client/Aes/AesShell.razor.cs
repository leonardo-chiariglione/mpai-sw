using System.Globalization;
using System.Text.Json.Nodes;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.JSInterop;

using Mpai.Core;
using Mpai.Mas.Client;
using Mpai.RcaWeb.Media;
using Mpai.Ua;
using Mpai.Wdl;

namespace Mpai.RcaWeb.Aes;

// ADD EMOTION TO SPEECH, THE USER AGENT, IN A BROWSER (2026-12-30). As the App of this computer (Apps/CAE/AES/App), it runs the Workflow Description AES.orch against ONE Module,
// 1CAE-AES-V2.5-I01, held by the Controller of MPAI as a Service, and supplies only devices: the speech (recorded, or a WAV file), the emotion chosen, and what plays the result. It
// names no AIM. The workflow goes round until it is stopped: the page stops it when it has the speech with the emotion. The speech is the App's sentence or one's own.
public partial class AesShell : ComponentBase
{
    [Inject] private HttpClient Http { get; set; } = default!;
    [Inject] private IJSRuntime Js { get; set; } = default!;

    private static readonly (string Category, string Label)[] Emotions =
        [("HAPPINESS", "Happiness"), ("ANGER", "Anger"), ("SADNESS", "Sadness"), ("FEAR", "Fear"), ("DISGUST", "Disgust"), ("CALMNESS", "Calmness"), ("HURT", "Hurt"),
         ("PRIDE/SHAME", "Pride or shame"), ("RETROSPECTION", "Retrospection")];

    private static readonly TimeSpan Longest = TimeSpan.FromMinutes(5);
    private string said = "Choose our sentence or give yours, choose the emotion and press Add the emotion.";
    private string name = "Add Emotion to Speech", what = "";
    private List<string> manual = [];
    private bool busy, recording, ours;              // ours: the speech is the App's sentence, not the person's
    private string emotion = "HAPPINESS", resultOf = "";
    private double degree = 0.8;
    private string? own, ownListen, result;           // own: the Speech Object given to the Module

    private DotNetObjectReference<AesShell>? pane;
    protected override async Task OnAfterRenderAsync(bool first)
    {
        if (first) await Js.InvokeVoidAsync("rca.paneListen", pane = DotNetObjectReference.Create(this));
        await Js.InvokeVoidAsync("rca.paneWords", "", said, false, false, false);
    }
    [JSInvokable] public void PaneCommand(string words) { said = "This App takes no commands: use the buttons."; StateHasChanged(); }

    protected override async Task OnInitializedAsync()
    {
        try
        {
            var info = JsonNode.Parse(await Http.GetStringAsync("api/appinfo/AES"))!;
            manual = [.. info["manual"]!.AsArray().Select(x => (string)x!)]; what = (string?)info["whatItDoes"] ?? ""; name = (string?)info["name"] ?? name;
        }
        catch { }
        if (Http.DefaultRequestHeaders.TryGetValues("MPAI-Client", out var ids))
            try { await Js.InvokeVoidAsync("rca.presence", ids.First()); } catch { }
    }

    private void SetDegree(ChangeEventArgs e) { if (double.TryParse(e.Value?.ToString(), CultureInfo.InvariantCulture, out var d)) degree = d; }

    // The person's speech, as a WAV file in a Speech Object.
    private void Keep(byte[] pcm16k, bool given = false)
    {
        ours = given;
        own = SpeechWav.AsWav(MpaiJson.ToJson(SpeechPackaging.FromPcm16k(pcm16k, "en")));
        ownListen = SpeechWav.ToWav(own) is { } wav ? "data:audio/wav;base64," + Convert.ToBase64String(wav) : null;
        result = null;
        said = (given ? "Our" : "Your") + " sentence is ready. Choose the emotion and press Add the emotion.";
    }

    // THE APP'S SENTENCE (2027-01-01): its speech without emotion, a file of the App; what is done to it is done now, as to the person's own - nothing of it is ready-made
    private async Task OurSentence()
    {
        try
        {
            if (SpeechWav.Pcm16kMono(await Http.GetByteArrayAsync("api/aes/listen/original")) is { Length: > 0 } pcm) Keep(pcm, true);
            else said = "Our sentence could not be read.";
        }
        catch (HttpRequestException x) { said = "Our sentence could not be fetched: " + x.Message; }
    }

    private async Task Record()
    {
        try
        {
            await Js.InvokeVoidAsync("rca.unlock");
            recording = true; said = "Say your sentence now."; StateHasChanged();
            var heard = await Js.InvokeAsync<string?>("rca.captureSpeech");
            if (heard == "!blocked") said = "The browser does not let this page use the microphone: allow it, or give a WAV file.";
            else if (heard is { Length: > 0 }) Keep(Convert.FromBase64String(heard));
            else said = "Nothing was recorded.";
        }
        catch (Exception e) { said = Trouble.Microphone(e); }
        finally { recording = false; StateHasChanged(); }
    }

    private async Task StopRecording() => await Js.InvokeVoidAsync("rca.abandonCapture");

    private async Task OwnChosen(InputFileChangeEventArgs e)
    {
        try
        {
            using var s = e.File.OpenReadStream(1024 * 1024); var all = new MemoryStream(); await s.CopyToAsync(all);
            if (SpeechWav.Pcm16kMono(all.ToArray()) is { Length: > 0 } pcm) Keep(pcm);
            else said = "That file is not a PCM WAV file.";
        }
        catch (IOException) { said = "That recording is too large: at most 1 MB."; }
    }

    private async Task AddEmotionAsync()
    {
        if (busy || own is null) return;
        var label = Emotions.First(e => e.Category == emotion).Label;
        busy = true; result = null; said = $"Adding {label.ToLowerInvariant()}. Please wait..."; StateHasChanged();
        var clock = System.Diagnostics.Stopwatch.StartNew();
        string? given = null, problem = null;
        try
        {
            var workflow = new WorkflowReader().Read(await Http.GetStringAsync("aes/AES.orch"));
            await using var north = new RemoteControllerApiAsync(Http) { NewKey = () => Mas.WebCryptoKey.CreateAsync(Js), KeyFromSpki = spki => Mas.WebCryptoKey.FromSpkiAsync(Js, spki) };
            using var stop = new CancellationTokenSource(Longest);
            var devices = new DeviceRegistry()
                // asked for speech a second time: the first turn gave no result; the page does not go round
                .RegisterAcquire("OSD-BSO-V1.5", new SpeechTurns(stop.Cancel, own).AcquireAsync)
                .RegisterAcquire("MMC-EEM-V2.5", (_, _) => Task.FromResult<string?>(new JsonObject
                    { ["Header"] = "MMC-EEM-V2.5", ["EmotionCategory"] = new JsonObject { [emotion] = new JsonObject() }, ["Degree"] = degree }.ToJsonString()))
                // the question after a result ("another sentence?"): this page does not ask it; coming to it with no speech means that the voice engine gave none (2027-01-02: "This client acquires no ...")
                .RegisterAcquire("OSD-BTO-V1.5", (_, _) => { stop.Cancel(); return Task.FromResult<string?>(null); })
                .RegisterPresent("screen", d =>
                {
                    if (d.TryGetValue("OSD-BSO-V1.5", out var speech)) { given = speech; stop.Cancel(); }
                    return Task.CompletedTask;
                });
            try { await new WorkflowInterpreter(north, devices, line => { Console.WriteLine("[workflow] " + line); if (line.Contains("CAE-", StringComparison.Ordinal)) problem = line; }).RunAsync(workflow, stop.Token); }
            catch (OperationCanceledException) { }
            if (given is not null && SpeechWav.ToWav(given) is { } wav)
            {
                result = "data:audio/wav;base64," + Convert.ToBase64String(wav); resultOf = label.ToLowerInvariant();
                said = $"Here is {(ours ? "our" : "your")} sentence with {resultOf}, in {clock.Elapsed.TotalSeconds:0} seconds.";
            }
            else { Console.Error.WriteLine("no speech came: " + problem); said = "The emotion could not be added: the voice engine gave no speech. Try again in a minute, or with a shorter sentence."; }
        }
        catch (Exception e) { Console.Error.WriteLine(e); said = "The emotion could not be added: " + Trouble.Of(e); }
        finally { busy = false; StateHasChanged(); }
    }
}
