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

namespace Mpai.RcaWeb.Sme;

// SPEAK MODEL WITH EMOTION, THE USER AGENT, IN A BROWSER (2026-12-30). As the App of this computer (Apps/CAE/SME/App), it runs the Workflow Description SME.orch against ONE Module,
// 1CAE-SME-V2.5-I01, held by the Controller of MPAI as a Service, and supplies only devices: the sentence, then the model (each recorded or a WAV file), the Emotion List with how
// strong, and what plays the result. It names no AIM. The workflow goes round until it is stopped: the page stops it when it has the speech with the emotion.
public partial class SmeShell : ComponentBase
{
    [Inject] private HttpClient Http { get; set; } = default!;
    [Inject] private IJSRuntime Js { get; set; } = default!;

    private static readonly (string Label, string File)[] Models = [("Happiness", "happiness"), ("Anger", "anger"), ("Sadness", "sadness"), ("Fear", "fear")];

    // What the person gave: the Speech Object for the Module, and what the page plays.
    private sealed record Given(string? Object = null, string? Listen = null);

    private static readonly TimeSpan Longest = TimeSpan.FromMinutes(5);
    private string said = "Choose our sentence or give yours, give a model, and press Speak with its emotion.";
    private string name = "Speak Model with Emotion", what = "";
    private List<string> manual = [];
    private bool busy, ours;                         // ours: the sentence is the App's, not the person's
    private string recording = "", picked = "";
    private bool Busy => busy || recording.Length > 0;
    private double degree = 0.8;
    private Given speech = new(), model = new();
    private string? result;

    private DotNetObjectReference<SmeShell>? pane;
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
            var info = JsonNode.Parse(await Http.GetStringAsync("api/appinfo/SME"))!;
            manual = [.. info["manual"]!.AsArray().Select(x => (string)x!)]; what = (string?)info["whatItDoes"] ?? ""; name = (string?)info["name"] ?? name;
        }
        catch { }
        if (Http.DefaultRequestHeaders.TryGetValues("MPAI-Client", out var ids))
            try { await Js.InvokeVoidAsync("rca.presence", ids.First()); } catch { }
    }

    private void SetDegree(ChangeEventArgs e) { if (double.TryParse(e.Value?.ToString(), CultureInfo.InvariantCulture, out var d)) degree = d; }

    // A sentence or a model, as a WAV file in a Speech Object.
    private void Keep(byte[] pcm16k, bool isModel, bool given_ = false)
    {
        if (!isModel) ours = given_;
        var made = SpeechWav.AsWav(MpaiJson.ToJson(SpeechPackaging.FromPcm16k(pcm16k, "en")));
        var given = new Given(made, SpeechWav.ToWav(made) is { } wav ? "data:audio/wav;base64," + Convert.ToBase64String(wav) : null);
        if (isModel) model = given; else speech = given;
        result = null;
        said = speech.Object is null ? "The model is ready. Now choose the speech." : model.Object is null ? "The sentence is ready. Now give the model." : "Both are ready. Press Speak with its emotion.";
    }

    // THE APP'S SENTENCE (2027-01-01): spoken without emotion, a file of the App; it is spoken again now, as the person's own would be - nothing of it is ready-made
    private async Task OurSentence()
    {
        try
        {
            if (SpeechWav.Pcm16kMono(await Http.GetByteArrayAsync("api/sme/listen/original")) is { Length: > 0 } pcm) Keep(pcm, false, true);
            else said = "Our sentence could not be read.";
        }
        catch (HttpRequestException x) { said = "Our sentence could not be fetched: " + x.Message; }
    }

    private async Task Record(bool isModel)
    {
        try
        {
            await Js.InvokeVoidAsync("rca.unlock");
            recording = isModel ? "model" : "sentence"; said = isModel ? "Say the model now, with a clear emotion." : "Say your sentence now."; StateHasChanged();
            var heard = await Js.InvokeAsync<string?>("rca.captureSpeech");
            if (heard == "!blocked") said = "The browser does not let this page use the microphone: allow it, or give a WAV file.";
            else if (heard is { Length: > 0 }) { Keep(Convert.FromBase64String(heard), isModel); if (isModel) picked = ""; }
            else said = "Nothing was recorded.";
        }
        catch (Exception e) { said = Trouble.Microphone(e); }
        finally { recording = ""; StateHasChanged(); }
    }

    private async Task StopRecording() => await Js.InvokeVoidAsync("rca.abandonCapture");

    private async Task Chosen(InputFileChangeEventArgs e, bool isModel)
    {
        try
        {
            using var s = e.File.OpenReadStream(1024 * 1024); var all = new MemoryStream(); await s.CopyToAsync(all);
            if (SpeechWav.Pcm16kMono(all.ToArray()) is { Length: > 0 } pcm) { Keep(pcm, isModel); if (isModel) picked = ""; }
            else said = "That file is not a PCM WAV file.";
        }
        catch (IOException) { said = "That recording is too large: at most 1 MB."; }
    }

    private async Task PickModel(ChangeEventArgs e)
    {
        picked = e.Value?.ToString() ?? "";
        if (picked.Length == 0) return;
        try
        {
            if (SpeechWav.Pcm16kMono(await Http.GetByteArrayAsync("api/sme/listen/model-" + picked)) is { Length: > 0 } pcm) Keep(pcm, true);
        }
        catch (HttpRequestException x) { said = "That model could not be fetched: " + x.Message; }
    }

    private async Task SpeakAsync()
    {
        if (busy || speech.Object is null || model.Object is null) return;
        busy = true; result = null; said = $"Speaking {(ours ? "our" : "your")} sentence with the emotion of the model. Please wait..."; StateHasChanged();
        var clock = System.Diagnostics.Stopwatch.StartNew();
        string? given = null, problem = null;
        try
        {
            var workflow = new WorkflowReader().Read(await Http.GetStringAsync("sme/SME.orch"));
            await using var north = new RemoteControllerApiAsync(Http) { NewKey = () => Mas.WebCryptoKey.CreateAsync(Js), KeyFromSpki = spki => Mas.WebCryptoKey.FromSpkiAsync(Js, spki) };
            using var stop = new CancellationTokenSource(Longest);
            var devices = new DeviceRegistry()
                // the sentence first, then the model; asked a third time, the turn gave nothing and the page does not go round
                .RegisterAcquire("OSD-BSO-V1.5", new SpeechTurns(stop.Cancel, speech.Object, model.Object).AcquireAsync)
                // the emotion is the model's own: the Emotion List says only how strong
                .RegisterAcquire("MMC-EEM-V2.5", (_, _) => Task.FromResult<string?>(new JsonObject
                    { ["Header"] = "MMC-EEM-V2.5", ["EmotionCategory"] = new JsonObject(), ["Degree"] = degree }.ToJsonString()))
                // the question after a result ("another sentence?"): this page does not ask it; coming to it with no speech means that the voice engine gave none (2027-01-02: "This client acquires no ...")
                .RegisterAcquire("OSD-BTO-V1.5", (_, _) => { stop.Cancel(); return Task.FromResult<string?>(null); })
                .RegisterPresent("screen", d =>
                {
                    if (d.TryGetValue("OSD-BSO-V1.5", out var made)) { given = made; stop.Cancel(); }
                    return Task.CompletedTask;
                });
            try { await new WorkflowInterpreter(north, devices, line => { Console.WriteLine("[workflow] " + line); if (line.Contains("CAE-", StringComparison.Ordinal)) problem = line; }).RunAsync(workflow, stop.Token); }
            catch (OperationCanceledException) { }
            if (given is not null && SpeechWav.ToWav(given) is { } wav)
            {
                result = "data:audio/wav;base64," + Convert.ToBase64String(wav);
                said = $"Here is {(ours ? "our" : "your")} sentence with the emotion of the model, in {clock.Elapsed.TotalSeconds:0} seconds.";
            }
            else { Console.Error.WriteLine("no speech came: " + problem); said = "The emotion could not be added: the voice engine gave no speech. Try again in a minute, or with a shorter sentence."; }
        }
        catch (Exception e) { Console.Error.WriteLine(e); said = "The emotion could not be added: " + Trouble.Of(e); }
        finally { busy = false; StateHasChanged(); }
    }
}
