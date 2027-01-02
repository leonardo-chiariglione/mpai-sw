using System.Text.Json;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;

using Mpai.Core;
using Mpai.Core.OSD;
using Mpai.Rca;
using AIF.Controller;
using Mpai.Aif.Api;
using Mpai.Mas.Client;
using Mpai.RcaWeb.Media;
using Mpai.Ua;
using Mpai.Wdl;

namespace Mpai.RcaWeb.Npr;

// NEWSPAPER READING, THE USER AGENT, IN A BROWSER (2026-12-05). It runs the Workflow Description MMC-NPR.orch with the interpreter of the User Agent against the Module of Newspaper
// Reading, held by the Controller of MPAI as a Service, and supplies only devices: the page the person chooses among those of Test\Data\Newspapers, the click on a column, the screen
// and the avatar. The page opens on the list of pages: there is nothing to press first, as nothing here is heard by a microphone.
public partial class NprShell : ComponentBase, IAsyncDisposable
{
    [Inject] private HttpClient Http { get; set; } = default!;
    [Inject] private IJSRuntime Js { get; set; } = default!;

    private sealed record Page(string Name, string Path);
    private sealed record About(string Name, string What, List<string> Manual);
    private About? about;

    private const string Top = "Data/Newspapers";
    private const string VoiceModule = "1MAS-APP-V1.1-I01";       // gives this client its voice, as to the other App pages

    private readonly List<Page> pages = [];
    private bool listShown = true, speaking;
    private string answer = "Choose a page.", status = "", pageName = "";
    private string? image;

    private TaskCompletionSource<(string Name, byte[] Data)?> chosen = New<(string, byte[])?>();
    private TaskCompletionSource<(double X, double Y)?>? pointing;
    private CancellationTokenSource? stopping, speakingStop;
    private Task running = Task.CompletedTask;

    private readonly Dictionary<string, AvatarUtterance> prompts = new(StringComparer.Ordinal);      // the speech of the workflow's words, made once

    private static TaskCompletionSource<T> New<T>() => new(TaskCreationOptions.RunContinuationsAsynchronously);

    protected override async Task OnInitializedAsync()
    {
        if (Http.DefaultRequestHeaders.TryGetValues("MPAI-Client", out var ids))
            try { await Js.InvokeVoidAsync("rca.presence", ids.First()); } catch { }
        try
        {
            var d = System.Text.Json.Nodes.JsonNode.Parse(await Http.GetStringAsync("api/appinfo/NPR"))!;
            about = new About((string?)d["name"] ?? "", (string?)d["whatItDoes"] ?? "", [.. d["manual"]!.AsArray().Select(x => (string)x!)]);
        }
        catch { }
        try { await ListAsync(Top); }
        catch (Exception e) { Console.Error.WriteLine(e); }
        if (pages.Count == 0) answer = "The newspaper pages could not be listed.";
        running = RunAsync();
    }

    protected override async Task OnAfterRenderAsync(bool first)
    {
        if (first) await Js.InvokeVoidAsync("rca.paneListen", pane = DotNetObjectReference.Create(this));
        await Js.InvokeVoidAsync("rca.paneWords", "", answer, true, false);
    }
    // MY COMMAND, in Thalia's pane: this App is worked with the mouse, and says so
    private DotNetObjectReference<NprShell>? pane;
    [JSInvokable] public void PaneCommand(string words) { answer = "Newspaper Reading takes no commands: choose a page and click on a column."; StateHasChanged(); }

    // Every picture below Test\Data\Newspapers, each named by its folder (which holds one page).
    private async Task ListAsync(string folder)
    {
        using var doc = JsonDocument.Parse(await Http.GetStringAsync("testdata/list?kind=picture&dir=" + Uri.EscapeDataString(folder)));
        foreach (var file in doc.RootElement.GetProperty("files").EnumerateArray().Select(x => x.GetString()!))
        {
            var parts = file[(Top.Length + 1)..].Split('/');
            pages.Add(new Page(string.Join(": ", parts.Length > 1 ? parts[..^1] : parts), file));
        }
        foreach (var below in doc.RootElement.GetProperty("folders").EnumerateArray().Select(x => x.GetString()!).ToList())
            await ListAsync(below);
    }

    private async Task ChooseAsync(Page page)
    {
        listShown = false; status = "Opening the page...";
        try
        {
            var data = await Http.GetByteArrayAsync("testdata/file?path=" + Uri.EscapeDataString(page.Path));
            // the workflow takes one page: for another one it is stopped and started again
            if (chosen.Task.IsCompleted || running.IsCompleted)
            {
                await StopAsync();
                chosen = New<(string, byte[])?>();
                running = RunAsync();
            }
            pageName = page.Name;
            chosen.TrySetResult((page.Path[(page.Path.LastIndexOf('/') + 1)..], data));
        }
        catch (Exception e) { status = "The page could not be opened: " + Trouble.Of(e); listShown = true; }
    }

    private async Task RunAsync()
    {
        var stop = stopping = new CancellationTokenSource();
        try
        {
            var workflow = new WorkflowReader().Read(await Http.GetStringAsync("npr/MMC-NPR.orch"));
            await using var north = new RemoteControllerApiAsync(Http) { NewKey = () => Mas.WebCryptoKey.CreateAsync(Js), KeyFromSpki = spki => Mas.WebCryptoKey.FromSpkiAsync(Js, spki) };
            await new WorkflowInterpreter(north, Devices(stop.Token), line => Console.WriteLine("[workflow] " + line)).RunAsync(workflow, stop.Token);
            if (!stop.IsCancellationRequested) status = "Reading ended. Choose a page.";
        }
        catch (OperationCanceledException) { }
        catch (Exception e) { Console.Error.WriteLine(e); answer = "Newspaper Reading could not run: " + Trouble.Of(e); status = ""; }
        pointing = null;
        StateHasChanged();
    }

    private async Task StopAsync()
    {
        stopping?.Cancel();
        StopReading();
        try { await running; } catch { }
    }

    private void StopReading()
    {
        speakingStop?.Cancel();
        _ = Js.InvokeVoidAsync("rca.silence");
    }

    private async Task Clicked(MouseEventArgs e)
    {
        var waiting = pointing;
        if (waiting is null) return;
        var at = await Js.InvokeAsync<double[]?>("rca.imagePoint", "nprpage", e.ClientX, e.ClientY);
        if (at is { Length: 2 }) { status = "Reading the column..."; waiting.TrySetResult((at[0], at[1])); }
    }

    private DeviceRegistry Devices(CancellationToken stop)
    {
        var devices = new DeviceRegistry();

        devices.RegisterAcquire("OSD-BVO-V1.5", async (_, _) =>
        {
            using var stopped = stop.Register(() => chosen.TrySetResult(null));
            return await chosen.Task is not { } c ? null : MpaiJson.ToJson(BasicVisualObject.FromFile(c.Name, c.Data, "Visual Object"));
        });

        devices.RegisterAcquire("OSD-PNT-V1.5", async (_, _, abandon) =>
        {
            var click = New<(double X, double Y)?>();
            pointing = click; status = "Click on a column."; StateHasChanged();
            using var r1 = stop.Register(() => click.TrySetResult(null));
            using var r2 = abandon.Register(() => click.TrySetResult(null));
            var at = await click.Task;
            pointing = null; StateHasChanged();
            return at is not { } p ? null : string.Create(System.Globalization.CultureInfo.InvariantCulture,
                $"{{\"Header\":\"OSD-PNT-V1.5\",\"Coordinates\":{{\"X\":{p.X:0.#},\"Y\":{p.Y:0.#}}}}}");
        });

        devices.RegisterPresent("stage", data =>
        {
            foreach (var kv in data)
                if (kv.Key.Contains("OSD-BVO", StringComparison.OrdinalIgnoreCase) && MpaiJson.FromJson<BasicVisualObject>(kv.Value) is { Data.Length: > 0 } page)
                { image = "data:image/*;base64," + Convert.ToBase64String(page.Data); status = pageName; StateHasChanged(); }
            return Task.CompletedTask;
        });

        devices.RegisterPresent("screen", async data =>
        {
            if (data.TryGetValue("Prompt", out var words)) await SayAsync(words);
        });

        // The Portable Avatar of the Module carries the column as text AND as speech: that speech is played, none is made again.
        devices.RegisterPresent("avatar", async data =>
        {
            if (!data.TryGetValue("PAF-PAV-V1.6", out var pav)) return;
            var words = AvatarUtterance.TextOfPortableAvatar(pav);
            var utterance = AvatarUtterance.FromPortableAvatar(pav)
                ?? (words is null ? null : await SpeechOfAsync(words, AvatarUtterance.LanguageOfPortableAvatar(pav)));
            if (words is not null) answer = words;
            status = pageName;
            speakingStop = new CancellationTokenSource();
            await PlayAsync(utterance, speakingStop.Token);
        });

        return devices;
    }

    // The words of the workflow, shown and said by the avatar; the step ends when she has finished, or at Stop reading.
    private async Task SayAsync(string words)
    {
        answer = words; speaking = true; speakingStop = new CancellationTokenSource(); StateHasChanged();
        var stop = speakingStop.Token;
        if (!prompts.TryGetValue(words, out var said) && await SpeechOfAsync(words, "en") is { } made) prompts[words] = said = made;
        await PlayAsync(said, stop);
    }

    private async Task PlayAsync(AvatarUtterance? utterance, CancellationToken stop)
    {
        if (utterance is null || stop.IsCancellationRequested) { speaking = false; StateHasChanged(); return; }
        speaking = true; StateHasChanged();
        try
        {
            await Js.InvokeVoidAsync("rca.present",
                utterance.FaceDescriptors is null ? null : MpaiJson.ToJson(utterance.FaceDescriptors),
                Convert.ToBase64String(utterance.MachineSpeechWav),
                utterance.BodyDescriptors is null ? null : MpaiJson.ToJson(utterance.BodyDescriptors));
            await Task.Delay(TimeSpan.FromSeconds(SpeechPackaging.WavSeconds(utterance.MachineSpeechWav) + 0.5), stop);
        }
        catch (OperationCanceledException) { }
        catch (Exception e) { Console.Error.WriteLine(e); }
        finally { speaking = false; StateHasChanged(); }
    }

    // The speech of some words, made by the voice Module; null when it cannot be made.
    private async Task<AvatarUtterance?> SpeechOfAsync(string words, string? language)
    {
        try
        {
            await using var north = new RemoteControllerApiAsync(Http) { NewKey = () => Mas.WebCryptoKey.CreateAsync(Js), KeyFromSpki = spki => Mas.WebCryptoKey.FromSpkiAsync(Js, spki) };
            var (started, moduleId) = await north.StartFlowAsync(VoiceModule);
            if (started != AifError.OK) return null;
            var text = BasicTextObject.FromText(words, language is not ("en" or "fr" or "de" or "es" or "pt" or "it" or "el") ? null : new TextQualifier
            {
                TextQualifierID = Guid.NewGuid().ToString(),
                Attributes = new TextAttributes { Language = new Language { LanguageCode = language, LanguageFormat = LanguageFormat.Iso639_1 } }
            });
            var said = await north.AdvanceAsync(moduleId, new List<ControllerApi.Datum>
            {
                new("OSD-BTO-V1.5", 1, MpaiJson.ToJson(text)),
                new("OSD-B3O-V1.5", 1, AvatarUtterance.AvatarDatum("cav-avatar.glb"))
            });
            await north.StopFlowAsync(moduleId);
            return said.Ok ? AvatarUtterance.FromPortableAvatar(said.ByType("PAF-PAV-V1.6")) : null;
        }
        catch (Exception e) { Console.Error.WriteLine(e); return null; }
    }

    public async ValueTask DisposeAsync()
    {
        stopping?.Cancel();
        try { await Js.InvokeVoidAsync("rca.silence"); } catch { }
    }
}
