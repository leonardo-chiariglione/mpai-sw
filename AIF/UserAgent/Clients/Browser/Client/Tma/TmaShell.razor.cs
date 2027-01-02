using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.JSInterop;

using Mpai.Core;
using Mpai.Mas.Client;
using Mpai.Ua;
using Mpai.Wdl;

namespace Mpai.RcaWeb.Tma;

// TELEVISION MEDIA ANALYSIS, THE USER AGENT, IN A BROWSER (2026-12-19). As the App of this computer (Apps/OSD/TMA/App), it runs the Workflow Description OSD-TMA.orch against ONE Module,
// 1OSD-TMA-V1.5-I01, held by the Controller of MPAI as a Service, and supplies only devices: "Programme", which gives what TV Splitting would (the auxiliary text, the pictures and the
// sound), and "Events", which is handed the Multimodal Event Descriptors as the Module gives them (the last holds them all). It names no AIM. THE PICTURES AND THE SOUND STAY ON THE
// MACHINE OF THE HOST: the host splits the programme (ffmpeg) and the page holds marks in their place (Host\SceneKept.cs); the host puts them back on the way to the Module.
public partial class TmaShell : ComponentBase
{
    [Inject] private HttpClient Http { get; set; } = default!;
    [Inject] private IJSRuntime Js { get; set; } = default!;

    private sealed record Shown(string Heading, List<Row> Rows);

    // WHEN IT IS OVER (2027-01-01: ten seconds of video were analysed in 7 seconds, and the page then waited 150 for nothing): the Module does not say that it has done, and its first result already
    // spans the whole part. The page waits five times the longest pause there has been between two results, at least 10 seconds (the longest pause seen on Thalia is 2.2), at most the 150 of before.
    private static TimeSpan Settled(TimeSpan longestGap) => TimeSpan.FromSeconds(Math.Clamp(5 * longestGap.TotalSeconds, 10, 150));

    private static readonly TimeSpan Longest = TimeSpan.FromMinutes(60);
    private List<string> programmes = [], manual = [];
    private string programme = "", about = "";
    private double seconds = 30;
    private string said = "Choose a programme and press Analyse the programme.";
    private bool busy, canGive, viewing;
    private int version;                        // changes when the person gives another video, so that the player does not show the old one
    private const string Own = "Your video";
    private Shown? result;
    private JsonObject? events;                 // the last Multimodal Event Descriptors, with marks in place of pictures and sound
    private string? eventsUrl;
    private CancellationTokenSource? stop;

    // THALIA'S PANE: what the App says is The Response; My Command is answered, though this App is worked with its buttons
    private DotNetObjectReference<TmaShell>? pane;
    protected override async Task OnAfterRenderAsync(bool first)
    {
        if (first) await Js.InvokeVoidAsync("rca.paneListen", pane = DotNetObjectReference.Create(this));
        await Js.InvokeVoidAsync("rca.paneWords", "", said, false, false, false);
    }
    [JSInvokable] public void PaneCommand(string words) { said = "This App takes no commands: choose a programme and press the buttons."; StateHasChanged(); }

    protected override async Task OnInitializedAsync()
    {
        try { manual = [.. JsonNode.Parse(await Http.GetStringAsync("api/appinfo/TMA"))!["manual"]!.AsArray().Select(x => (string)x!)]; } catch { }
        try
        {
            var listed = JsonNode.Parse(await Http.GetStringAsync("api/tma/programmes"))!;
            programmes = [.. listed["programmes"]!.AsArray().Select(x => (string)x!)];
            canGive = (bool?)listed["canGive"] ?? false;
            if (programmes.Count > 0) programme = programmes[0];
        }
        catch (Exception e) { said = "The programmes could not be listed: " + Trouble.Of(e); }
        if (Http.DefaultRequestHeaders.TryGetValues("MPAI-Client", out var ids))
            try { await Js.InvokeVoidAsync("rca.presence", ids.First()); } catch { }
    }

    private async Task OwnChosenAsync(InputFileChangeEventArgs e)
    {
        busy = true; said = $"Sending your video ({e.File.Name}); it takes as long as your line allows..."; StateHasChanged();
        try
        {
            using var stream = e.File.OpenReadStream(150L * 1024 * 1024);
            using var content = new StreamContent(stream);
            content.Headers.ContentType = new("application/octet-stream");
            using var answer = await Http.PostAsync("api/tma/own?name=" + Uri.EscapeDataString(e.File.Name), content);
            if (!answer.IsSuccessStatusCode) { said = await answer.Content.ReadAsStringAsync(); return; }
            if (!programmes.Contains(Own)) programmes.Add(Own);
            programme = Own; version++; result = null; events = null; eventsUrl = null;
            said = "Your video is on the server. Say how many seconds of it to analyse, and press Analyse the programme.";
        }
        catch (IOException) { said = "That video is too large: at most 150 MB."; }
        catch (Exception x) { said = "Your video could not be sent: " + x.Message; }
        finally { busy = false; }
    }

    private async Task RemoveOwnAsync()
    {
        try
        {
            using var answer = await Http.PostAsync("api/tma/own/remove", new StringContent("{}", Encoding.UTF8, "application/json"));
            programmes.Remove(Own);
            if (programme == Own) programme = programmes.FirstOrDefault() ?? "";
            said = "Your video is removed from the server.";
        }
        catch (Exception x) { said = "Your video could not be removed: " + x.Message; }
    }

    private void Stop() { stop?.Cancel(); said = "Stopping..."; }

    private async Task AnalyseAsync()
    {
        if (busy || programme.Length == 0) return;
        busy = true; result = null; events = null; eventsUrl = null;
        var count = 0; var longestGap = TimeSpan.Zero;
        var changed = System.Diagnostics.Stopwatch.StartNew();
        var clock = System.Diagnostics.Stopwatch.StartNew();
        said = $"{programme}: splitting the programme into its pictures and sound..."; StateHasChanged();
        try
        {
            var span = Math.Clamp(seconds, 5, 120);
            using var prepared = await Http.PostAsync("api/tma/prepare", new StringContent(JsonSerializer.Serialize(new { name = programme, seconds = span }), Encoding.UTF8, "application/json"));
            if (!prepared.IsSuccessStatusCode) { said = await prepared.Content.ReadAsStringAsync(); return; }
            var split = JsonNode.Parse(await prepared.Content.ReadAsStringAsync())!;
            string visual = (string)split["visual"]!, speech = (string)split["speech"]!;
            string? text = string.IsNullOrWhiteSpace(about) ? null : new JsonObject
            {
                ["Header"] = "OSD-TXO-V1.5", ["TextObjectID"] = "auxiliary",
                ["BasicTextObjects"] = new JsonArray(JsonNode.Parse(MpaiJson.ToJson(BasicTextObject.FromText(about.Trim())))!)
            }.ToJsonString();
            said = $"{programme}: {(int)split["pictures"]!} pictures and {(double)split["played"]!:0.#} seconds of sound given to the Module. Analysing (it takes a while)..."; StateHasChanged();

            var workflow = new WorkflowReader().Read(await Http.GetStringAsync("tma/OSD-TMA.orch"));
            await using var north = new RemoteControllerApiAsync(Http) { NewKey = () => Mas.WebCryptoKey.CreateAsync(Js), KeyFromSpki = spki => Mas.WebCryptoKey.FromSpkiAsync(Js, spki) };
            var devices = new DeviceRegistry();
            devices.RegisterDevice("Programme", new Programme(text, visual, speech));
            devices.RegisterDevice("Events", new Sink(json =>
            {
                if (JsonNode.Parse(json) is not JsonObject mev) return;
                if (count > 0 && changed.Elapsed > longestGap) longestGap = changed.Elapsed;
                events = mev; count++; changed.Restart();
                said = $"{programme}: {(mev["MultimodalSceneDescriptors"] as JsonArray)?.Count ?? 0} scenes so far, after {clock.Elapsed.TotalSeconds:0} seconds.";
                InvokeAsync(StateHasChanged);
            }));
            stop = new CancellationTokenSource(Longest);
            var run = new WorkflowInterpreter(north, devices, line => Console.WriteLine("[workflow] " + line)).RunAsync(workflow, stop.Token);
            while (!run.IsCompleted && !stop.IsCancellationRequested)
            {
                await Task.WhenAny(run, Task.Delay(1000));
                if (count > 0 && changed.Elapsed > Settled(longestGap))      // nothing new has come: it has settled
                {
                    Console.WriteLine($"[tma] over after {clock.Elapsed.TotalSeconds:0.0} s: {count} results, longest gap {longestGap.TotalSeconds:0.0} s, waited {changed.Elapsed.TotalSeconds:0.0} s");
                    stop.Cancel();
                }
            }
            try { await run; } catch (OperationCanceledException) { }
            if (events is null) { said = "The Module gave no Event Descriptors."; return; }
            result = Read(events);
            said = $"{programme}: {result.Heading} In {clock.Elapsed.TotalSeconds:0} seconds.";
        }
        catch (Exception e) { Console.Error.WriteLine(e); said = "The programme could not be analysed: " + Trouble.Of(e); }
        finally { busy = false; stop = null; StateHasChanged(); }
    }

    // The whole file of Event Descriptors, asked of the host, which puts the pictures and sound back where the page holds marks
    private async Task TakeAsync()
    {
        if (events is null) return;
        try
        {
            using var answer = await Http.PostAsync("api/tma/events", new StringContent(events.ToJsonString(), Encoding.UTF8, "application/json"));
            var body = await answer.Content.ReadAsStringAsync();
            if (!answer.IsSuccessStatusCode) { said = body; return; }
            var whole = JsonNode.Parse(body)!.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
            eventsUrl = "data:application/json;base64," + Convert.ToBase64String(Encoding.UTF8.GetBytes(whole));
        }
        catch (Exception e) { said = "The file could not be prepared: " + Trouble.Of(e); }
    }

    // WHAT THE EVENT DESCRIPTORS SAY: the scenes, the utterances with their speaker and words
    private static string Words(JsonNode? n)
    {
        if (n is JsonObject o)
        {
            if (o["Data"] is JsonValue v && v.TryGetValue<string>(out var s)) return s;
            foreach (var (_, child) in o) { var found = Words(child); if (found.Length > 0) return found; }
        }
        else if (n is JsonArray a) foreach (var child in a) { var found = Words(child); if (found.Length > 0) return found; }
        return "";
    }

    // THE SCENES AS A TIMELINE (2026-12-19): one row for each thing that happens, in the order of time - when, what is heard, what is said, what is seen. A speech scene gives a row with
    // its voice and words; a scene of pictures gives a row for its start and, for each face label, a row where it appears and one where it is no longer seen.
    private sealed record Row(double Time, string Audio, string Text, string Visual);

    private static string Clock(double s) => $"{(int)(s / 60)}:{(s % 60).ToString("00.0", CultureInfo.InvariantCulture)}";

    private static double? Num(JsonNode? n) => n is JsonValue v && v.TryGetValue<double>(out var d) ? d : null;

    private static (double From, double To)? SpanOf(JsonNode? time) =>
        time?["SimpleTimeData"]?[0] is JsonObject d && Num(d["StartTime"]) is { } f && Num(d["EndTime"]) is { } t ? (f, t) : null;

    private static string Place(JsonNode? attitude) =>
        attitude?["Position"]?["CartPosition"] is JsonArray p && p.Count >= 2 && Num(p[0]) is { } x && Num(p[1]) is { } y ? $"({x:0}, {y:0})" : "";

    private static Shown Read(JsonObject mev)
    {
        var scenes = mev["MultimodalSceneDescriptors"] as JsonArray ?? [];
        JsonNode? Part(JsonNode? x, string name) => x?["BasicMultimodalSceneDescriptorsData"]?[0]?["BXSOrBXSID"]?[name];
        var speech = scenes.Count(x => Part(x, "BasicSpeechSceneDescriptors") is not null);
        var pictures = scenes.Count(x => Part(x, "BasicVisualSceneDescriptors") is not null);
        var rows = new List<Row>();
        var faces = new List<(string Label, double Time, string Place)>();
        var picturesEnd = 0.0;
        foreach (var scene in scenes)
        {
            var span = SpanOf(scene?["BMSDescriptorsSpaceTime"]?["Time"]);
            if (Part(scene, "BasicSpeechSceneDescriptors")?[0]?["ObjectIDOrObject"]?[0] is JsonObject u)
            {
                var meta = u["BasicSpeechDataQualifier"]?["Attributes"]?["Metadata"];
                var label = meta?["SpeakerIdentity"]?["InstanceIdentifierData"]?[0]?["InstanceLabel"] is JsonValue l && l.TryGetValue<string>(out var s) ? s : "";
                var who = label.Length == 0 || label is "speech" or "person" ? "voice not named" : label;
                var words = Words(meta?["ContentDescription"]?["TextObject"]);
                var from = span?.From ?? SpanOf(u["BasicSpeechObjectTime"])?.From ?? 0;
                var to = span?.To ?? from;
                var at = Place(u["BasicSpeechObjectSpaceTime"]?["SpatialAttitude1"]);
                rows.Add(new Row(from, $"Speech {Clock(from)} to {Clock(to)}, {who}", words.Length > 0 ? words : "(no words)", at.Length > 0 ? $"the speaker is seen at {at}" : ""));
            }
            if (Part(scene, "BasicVisualSceneDescriptors") is not null)
            {
                var from = span?.From ?? 0; var to = span?.To ?? from;
                rows.Add(new Row(from, "", "", $"Pictures from {Clock(from)} to {Clock(to)}"));
                picturesEnd = Math.Max(picturesEnd, to);
                foreach (var o in scene!["BasicObjectsData"] as JsonArray ?? [])
                {
                    var attitude = o?["BXOSpaceTime"]?["SpatialAttitude1"];
                    var name = o?["BXOOrBXOID"]?["VisualQualifier"]?["Attributes"]?["ObjectID"]?["InstanceIdentifierData"]?[0]?["InstanceLabel"] is JsonValue lv && lv.TryGetValue<string>(out var ls) ? ls
                             : attitude?["ObjectID"] is JsonValue ov && ov.TryGetValue<string>(out var os) ? os : "a face";
                    if (SpanOf(o?["BXOSpaceTime"]?["Time"]) is { } moment) faces.Add((name, moment.From, Place(attitude)));
                }
            }
        }
        // each face label: where it is first seen, and where it is seen no more (a gap of more than two seconds ends a stay)
        var lastSeen = faces.Count > 0 ? faces.Max(f => f.Time) : 0;
        foreach (var group in faces.GroupBy(f => f.Label))
        {
            var times = group.Select(f => f.Time).Distinct().Order().ToList();
            var most = group.GroupBy(f => Math.Round(f.Time, 2)).Max(g => g.Count());
            var stayFrom = times[0]; var previous = times[0];
            void Stay(double from, double to)
            {
                var first = group.Where(f => Math.Abs(f.Time - from) < 1e-6).Select(f => f.Place).FirstOrDefault() ?? "";
                rows.Add(new Row(from, "", "", $"{group.Key} appears{(first.Length > 0 ? " at " + first : "")}{(most > 1 ? $" (up to {most} at once)" : "")}"));
                if (to < lastSeen - 0.5) rows.Add(new Row(to, "", "", $"{group.Key} is no longer seen"));
            }
            foreach (var t in times.Skip(1))
            {
                if (t - previous > 2) { Stay(stayFrom, previous); stayFrom = t; }
                previous = t;
            }
            Stay(stayFrom, previous);
        }
        return new Shown($"{scenes.Count} scenes: {speech} of speech, {pictures} of pictures.", [.. rows.OrderBy(r => r.Time).ThenBy(r => r.Audio.Length == 0)]);
    }

    // The device named "Programme": TV Splitting's stand-in. It gives the auxiliary text (if there is one), the pictures and the sound, each once, and then waits for the workflow to end.
    private sealed class Programme(string? auxiliary, string visual, string speech) : IDevice
    {
        public Task DeliverAsync(string type, string value, CancellationToken cancel) => Task.CompletedTask;
        public async IAsyncEnumerable<(string DataType, string Json)> ReadAsync([EnumeratorCancellation] CancellationToken cancel)
        {
            if (auxiliary is not null) yield return ("OSD-TXO-V1.5", auxiliary);
            yield return ("OSD-BVO-V1.5", visual);
            yield return ("OSD-BSO-V1.5", speech);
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
