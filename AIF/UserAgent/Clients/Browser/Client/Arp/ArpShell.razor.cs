using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.JSInterop;

using Mpai.Mas.Client;
using Mpai.Ua;
using Mpai.Wdl;

namespace Mpai.RcaWeb.Arp;

// AUDIO RECORDING PRESERVATION, THE USER AGENT, IN A BROWSER (2026-12-05). As the App of this computer (Apps/CAE/ARP/App), it runs the Workflow Description ARP.orch against ONE Module,
// 1CAE-ARP-V2.5-I01, held by the Controller of MPAI as a Service, and supplies only devices: the digitised tape, and what takes the Access Copy and the Preservation Master. It names no
// AIM. The Module executes continuously: the page stops it when what it gives has not changed for a while. THE AUDIO STAYS ON THE MACHINE OF THE HOST: what the page holds of a tape and
// of a result is a mark in the place of its audio (Host\SceneKept.cs), and what is played or taken is asked then.
public partial class ArpShell : ComponentBase
{
    [Inject] private HttpClient Http { get; set; } = default!;
    [Inject] private IJSRuntime Js { get; set; } = default!;

    private sealed record Found(string When, string What, string Done);
    private sealed record Given(string Name, string Url);
    private sealed record Preserved(List<Found> Found, List<Given> Access, List<Given> Master, int Restorations);

    private sealed class Tape
    {
        public required string Name; public required string Listen;
        public string? Object;                      // the Audio Object for the Module, its audio kept at the host
        public bool Working;
        public Preserved? Result;
    }

    private const string Own = "Your tape";
    private static readonly TimeSpan Quiet = TimeSpan.FromSeconds(10), Longest = TimeSpan.FromMinutes(3);
    private List<Tape> tapes = [];
    private string said = "Listen to a tape, then press Preserve the tape. It takes about half a minute.";
    private bool busy;
    private string selected = "", name = "Audio Recording Preservation", what = "";
    private List<string> manual = [];
    private Tape? Current => tapes.FirstOrDefault(t => t.Name == selected) ?? tapes.FirstOrDefault();

    // THALIA'S PANE (2026-12-07): what the App says is The Response; My Command is answered, though this App is worked with its buttons
    private DotNetObjectReference<ArpShell>? pane;
    protected override async Task OnAfterRenderAsync(bool first)
    {
        if (first) await Js.InvokeVoidAsync("rca.paneListen", pane = DotNetObjectReference.Create(this));
        await Js.InvokeVoidAsync("rca.paneWords", "", said, false, false, false);
    }
    [JSInvokable] public void PaneCommand(string words) { said = "This App takes no commands: listen to a tape and press the buttons."; StateHasChanged(); }

    protected override async Task OnInitializedAsync()
    {
        try
        {
            var info = JsonNode.Parse(await Http.GetStringAsync("api/appinfo/ARP"))!;
            manual = [.. info["manual"]!.AsArray().Select(x => (string)x!)]; what = (string?)info["whatItDoes"] ?? ""; name = (string?)info["name"] ?? name;
        }
        catch { }
        try
        {
            var names = JsonSerializer.Deserialize<List<string>>(await Http.GetStringAsync("api/arp/tapes")) ?? [];
            tapes = [.. names.Select(n => new Tape { Name = n, Listen = "api/arp/listen/" + Uri.EscapeDataString(n) })];
        }
        catch (Exception e) { said = "The tapes could not be listed: " + Trouble.Of(e); }
        if (Http.DefaultRequestHeaders.TryGetValues("MPAI-Client", out var ids))
            try { await Js.InvokeVoidAsync("rca.presence", ids.First()); } catch { }
    }

    // A mark is asked for at the host when played or taken; what is short comes as it is.
    private static string Url(string data, string type)
    {
        var kept = data.Length < 200 && data.StartsWith(Convert.ToBase64String("mpai-kept"u8.ToArray()), StringComparison.Ordinal);
        return kept ? "api/eae/audio?m=" + Uri.EscapeDataString(data) : $"data:{type};base64,{data}";
    }

    private async Task<(string Object, string Listen)?> Take(HttpResponseMessage answer)
    {
        using (answer)
        {
            if (!answer.IsSuccessStatusCode) { said = await answer.Content.ReadAsStringAsync(); return null; }
            var o = JsonNode.Parse(await answer.Content.ReadAsStringAsync())!;
            return ((string)o["object"]!, Url((string)o["listen"]!, "audio/wav"));
        }
    }

    private async Task OwnChosen(InputFileChangeEventArgs e)
    {
        try
        {
            using var s = e.File.OpenReadStream(10 * 1024 * 1024); var all = new MemoryStream(); await s.CopyToAsync(all);
            tapes.RemoveAll(t => t.Name == Own);
            said = "Reading your tape..."; StateHasChanged();
            if (await Take(await Http.PostAsync("api/arp/own", new StringContent(JsonSerializer.Serialize(new { file = Convert.ToBase64String(all.ToArray()) }), Encoding.UTF8, "application/json"))) is not { } got) return;
            tapes.Add(new Tape { Name = Own, Listen = got.Listen, Object = got.Object });
            selected = Own;
            said = "Your tape is chosen. Press Preserve the tape.";
        }
        catch (IOException) { said = "That recording is too large: at most 10 MB."; }
        catch (Exception x) { said = "Your tape could not be read: " + x.Message; }
    }

    private async Task PreserveAsync(Tape tape)
    {
        if (busy) return;
        busy = tape.Working = true; tape.Result = null; said = $"{tape.Name}: preserving the tape..."; StateHasChanged();
        var clock = System.Diagnostics.Stopwatch.StartNew();
        string? master = null, access = null;
        var changed = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            if (tape.Name != Own)
            {
                // asked each time: the host keeps the audio only for a while
                if (await Take(await Http.GetAsync("api/arp/tapes/" + Uri.EscapeDataString(tape.Name))) is not { } got) return;
                tape.Object = got.Object;
            }
            var workflow = new WorkflowReader().Read(await Http.GetStringAsync("arp/ARP.orch"));
            await using var north = new RemoteControllerApiAsync(Http) { NewKey = () => Mas.WebCryptoKey.CreateAsync(Js), KeyFromSpki = spki => Mas.WebCryptoKey.FromSpkiAsync(Js, spki) };
            var devices = new DeviceRegistry();
            devices.RegisterDevice("TapeIn", new Source("OSD-BAO-V1.5", tape.Object));
            devices.RegisterDevice("FilmIn", new Source("OSD-BMO-V1.5", null));                              // no film of the playback head
            devices.RegisterDevice("MasterOut", new Sink(json => { if (json != master) { master = json; changed.Restart(); } }));
            devices.RegisterDevice("AccessCopyOut", new Sink(json => { if (json != access) { access = json; changed.Restart(); } }));
            using var stop = new CancellationTokenSource(Longest);
            var run = new WorkflowInterpreter(north, devices, line => Console.WriteLine("[workflow] " + line)).RunAsync(workflow, stop.Token);
            while (!run.IsCompleted && !stop.IsCancellationRequested)
            {
                await Task.WhenAny(run, Task.Delay(1000));
                if (master is not null && access is not null && changed.Elapsed > Quiet) stop.Cancel();       // it has settled
            }
            try { await run; } catch (OperationCanceledException) { }
            if (master is null) { said = "The tape could not be preserved: the Module gave no Preservation Master."; return; }
            tape.Result = Read(master, access);
            said = $"{tape.Name}: {tape.Result.Found.Count switch { 0 => "no irregularity found", 1 => "one irregularity found", var n => $"{n} irregularities found" }}, {tape.Result.Restorations} restoration{(tape.Result.Restorations == 1 ? "" : "s")}, in {clock.Elapsed.TotalSeconds:0} seconds.";
        }
        catch (Exception e) { Console.Error.WriteLine(e); said = "The tape could not be preserved: " + Trouble.Of(e); }
        finally { busy = tape.Working = false; StateHasChanged(); }
    }

    private static IEnumerable<(string Name, string Data)> Files(string? json) =>
        ((json is null ? null : JsonNode.Parse(json)?["BasicAudioObjectData"]) as JsonArray ?? []).OfType<JsonObject>()
            .Select((o, i) => ((string?)o["ID"] ?? $"file-{i + 1}.wav", (string?)o["Data"] ?? ""));

    private static string TypeOf(string name) => Path.GetExtension(name).ToLowerInvariant() switch { ".wav" => "audio/wav", ".json" => "application/json", ".png" => "image/png", _ => "application/octet-stream" };

    // A JSON file of the Master (short: it comes as it is).
    private static JsonNode? Json(IReadOnlyList<(string Name, string Data)> files, string part)
    {
        var data = files.FirstOrDefault(f => f.Name.Contains(part, StringComparison.OrdinalIgnoreCase) && f.Name.EndsWith(".json", StringComparison.OrdinalIgnoreCase)).Data;
        try { return string.IsNullOrEmpty(data) ? null : JsonNode.Parse(Encoding.UTF8.GetString(Convert.FromBase64String(data))); }
        catch (Exception) { return null; }
    }

    private static readonly Dictionary<string, string> Meanings = new(StringComparer.Ordinal)
    {
        ["sp"] = "splice", ["b"] = "brand on the tape", ["sot"] = "start of tape", ["eot"] = "end of tape", ["da"] = "damaged tape", ["di"] = "dirt", ["m"] = "marks", ["s"] = "shadows",
        ["wf"] = "wow and flutter", ["pps"] = "play, pause, stop", ["ssv"] = "change of speed", ["esv"] = "change of equalisation", ["sb"] = "signal backwards"
    };

    private static double Seconds(string clock) => TimeSpan.TryParse(clock, CultureInfo.InvariantCulture, out var t) ? t.TotalSeconds : 0;

    private static Preserved Read(string master, string? access)
    {
        var files = Files(master).ToList();
        var restorations = (Json(files, "editing")?["Restorations"] as JsonArray ?? []).OfType<JsonObject>()
            .Select(r => (Start: Seconds((string?)r["PreservationAudioFileStart"] ?? ""), End: Seconds((string?)r["PreservationAudioFileEnd"] ?? ""))).ToList();
        var found = new List<Found>();
        foreach (var i in (Json(files, "irregularit")?["Irregularities"] as JsonArray ?? []).OfType<JsonObject>())
        {
            var time = i["TimeLabel"];
            var simple = (time?["SimpleTimeData"] ?? time?["Qualifier"]?["Formats"]?["MPAIFormat"]?["SimpleTimeData"]) as JsonArray;
            var t = simple?.FirstOrDefault();
            var unit = (string?)t?["TimeUnit"] switch { "01" => 1e-3, "10" => 1e-6, "11" => 1e-9, _ => 1.0 };
            double start = (double?)t?["StartTime"] * unit ?? 0, end = (double?)t?["EndTime"] * unit ?? 0;
            var type = (string?)i["IrregularityType"] ?? "";
            var done = restorations.Any(r => start < r.End && end > r.Start) ? "restored" : "documented";
            found.Add(new Found(end - start < 0.1 ? $"{start:0.00}" : $"{start:0.0} to {end:0.0}", Meanings.GetValueOrDefault(type, type), done));
        }
        List<Given> Offer(IEnumerable<(string Name, string Data)> list) => [.. list.Select(f => new Given(f.Name, Url(f.Data, TypeOf(f.Name))))];
        return new Preserved(found.OrderBy(f => double.Parse(f.When.Split(' ')[0], CultureInfo.CurrentCulture)).ToList(),
                             Offer(Files(access)), Offer(files), restorations.Count);
    }

    // A device that gives what it has once (or nothing), and then waits for the workflow to end.
    private sealed class Source(string dataType, string? json) : IDevice
    {
        public Task DeliverAsync(string type, string value, CancellationToken cancel) => Task.CompletedTask;
        public async IAsyncEnumerable<(string DataType, string Json)> ReadAsync([EnumeratorCancellation] CancellationToken cancel)
        {
            if (json is not null) yield return (dataType, json);
            await Task.Delay(Timeout.Infinite, cancel);
        }
        public Task SafeStopAsync() => Task.CompletedTask;
    }

    private sealed class Sink(Action<string> take) : IDevice
    {
        public Task DeliverAsync(string type, string json, CancellationToken cancel) { take(json); return Task.CompletedTask; }
        public async IAsyncEnumerable<(string DataType, string Json)> ReadAsync([EnumeratorCancellation] CancellationToken cancel) { await Task.Delay(Timeout.Infinite, cancel); yield break; }
        public Task SafeStopAsync() => Task.CompletedTask;
    }
}
