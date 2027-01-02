using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json.Nodes;

using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

using Mpai.Mas.Client;
using Mpai.RcaWeb.Mas;
using Mpai.Ua;
using Mpai.Wdl;

namespace Mpai.RcaWeb.Nnt;

// NEURAL NETWORK WATERMARKING EVALUATION, THE USER AGENT, IN A BROWSER (2026-12-19). A page of the Apps NTI, WTI, NIR and PWI (ComponentOf NNT): it runs the workflow of the Module the person's
// test needs, against the Controller of MPAI as a Service, and supplies only devices - what each Port is given (datasets, Payload, Parameters) and what each Port gives. It names no AIM
// and knows no watermarking method: the Payload is what the person types, the data are the App's files, and what the Modules give is shown as they give it.
public partial class NntShell : ComponentBase
{
    [Inject] private HttpClient Http { get; set; } = default!;
    [Inject] private IJSRuntime Js { get; set; } = default!;

    private static readonly (string Id, string Name)[] Tests =
    [
        ("NTI", "Imperceptibility: watermark inserted after training"),
        ("WTI", "Imperceptibility: watermark inserted during training"),
        ("NIR", "Robustness against a modification")
    ];
    private static readonly TimeSpan Longest = TimeSpan.FromMinutes(10);

    private string test = "NTI", modification = "pruning", payload = "1011001011010001", said = "Choose a test and press Run.", verdict = "";
    private double strength = 0.3;
    private bool busy;
    private List<string> manual = [];
    private string what = "";
    private string[] headings = ["", "", ""];
    private List<string[]> rows = [];
    private CancellationTokenSource? stop;

    private bool PayloadOk => payload.Length is >= 2 and <= 64 && payload.All(c => c is '0' or '1');
    private string StrengthName => modification switch { "pruning" => "Fraction of the weights set to zero (0 to 0.95)", "noise" => "Noise, in standard deviations of the weights", _ => "Bits of each weight (2 to 16)" };
    private string StrengthStep => modification == "quantisation" ? "1" : "0.05";

    private static string Describe(string t) => t switch
    {
        "NTI" => "A network is trained without the watermark; the watermark is inserted in a second trained network without training it again. Both infer from the same testing images.",
        "WTI" => "A network is trained without the watermark and another is trained with the watermark inserted while it trains. Both infer from the same testing images.",
        _ => "A trained network is watermarked, then modified; the Payload is read back from the modified network and the Symbols that differ are counted."
    };

    private void ChooseModification(string m) { modification = m; strength = m switch { "pruning" => 0.3, "noise" => 0.2, _ => 8 }; }

    protected override async Task OnInitializedAsync()
    {
        try { var info = JsonNode.Parse(await Http.GetStringAsync("api/appinfo/NNT"))!; manual = [.. info["manual"]!.AsArray().Select(x => (string)x!)]; what = (string?)info["whatItDoes"] ?? ""; } catch { }
    }

    private void Stop() { stop?.Cancel(); }

    private async Task<string> FileAsync(string name) => await Http.GetStringAsync(new WebAppDirectory(Http).FileUrl("Apps/NNT/Files/" + name));

    private async Task RunAsync()
    {
        if (busy || !PayloadOk) return;
        busy = true; rows = []; verdict = "";
        var clock = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            var symbols = new JsonObject { ["Header"] = "NNW-PLD-V1.2", ["PayloadID"] = "payload", ["PayloadData"] = new JsonArray(payload.Select(c => (JsonNode)(c - '0')).ToArray()) }.ToJsonString();
            if (test == "NIR") await RobustnessAsync(symbols, clock);
            else await ImperceptibilityAsync(symbols, clock);
        }
        catch (OperationCanceledException) { said = "Stopped."; }
        catch (Exception e) { Console.Error.WriteLine(e); said = "The test could not be run: " + Trouble.Of(e); }
        finally { busy = false; stop = null; StateHasChanged(); }
    }

    private async Task ImperceptibilityAsync(string symbols, System.Diagnostics.Stopwatch clock)
    {
        said = "Reading the images..."; StateHasChanged();
        var train = await FileAsync("training.json"); var testing = await FileAsync("testing.json");
        string? plain = null, marked = null;
        said = $"{Name(test)}: training the networks (it takes a few seconds to a minute)..."; StateHasChanged();
        await RunWorkflowAsync(test, new Dictionary<string, IDevice>
        {
            ["TrainingOne"] = new Giver("NNW-DST-V1.2", train), ["TestingOne"] = new Giver("NNW-DST-V1.2", testing),
            ["TrainingTwo"] = new Giver("NNW-DST-V1.2", train), ["TestingTwo"] = new Giver("NNW-DST-V1.2", testing),
            ["Payload"] = new Giver("NNW-PLD-V1.2", symbols),
            ["Plain"] = new Taker(j => plain = j), ["Marked"] = new Taker(j => marked = j)
        }, () => plain is not null && marked is not null);
        if (plain is null || marked is null) { said = "The Module gave no inference."; return; }
        var a = Inferred(plain); var b = Inferred(marked);
        headings = ["", "Without the watermark", "With the watermark"];
        rows = [["Accuracy on the testing images", Percent(a.Accuracy), Percent(b.Accuracy)],
                ["Testing images", a.Cases.ToString(CultureInfo.InvariantCulture), b.Cases.ToString(CultureInfo.InvariantCulture)],
                ["Time of the inference", Seconds(a.Seconds), Seconds(b.Seconds)]];
        var change = (b.Accuracy - a.Accuracy) * 100;
        verdict = $"The watermark changes the accuracy by {change:+0.0;-0.0;0.0} percentage points. The whole test took {clock.Elapsed.TotalSeconds:0} seconds.";
        said = $"{Name(test)}: done.";
    }

    private async Task RobustnessAsync(string symbols, System.Diagnostics.Stopwatch clock)
    {
        said = "Watermarking the trained network..."; StateHasChanged();
        var network = await FileAsync("trained-network.json");
        string? watermarked = null;
        await RunWorkflowAsync("PWI", new Dictionary<string, IDevice>
        {
            ["Network"] = new Giver("AIP-MLO-V1.0", network), ["Payload"] = new Giver("NNW-PLD-V1.2", symbols), ["Marked"] = new Taker(j => watermarked = j)
        }, () => watermarked is not null);
        if (watermarked is null) { said = "The Module gave no watermarked network."; return; }
        var parameters = new JsonObject
        {
            ["Header"] = "NNW-PRM-V1.2", ["ParametersID"] = "watermarked",
            ["ParametersData"] = Convert.ToBase64String(Encoding.UTF8.GetBytes(watermarked)),
            ["DescrMetadata"] = new JsonObject { ["Modification"] = modification, ["Strength"] = strength }.ToJsonString()
        }.ToJsonString();
        string? retrieved = null, errors = null;
        said = $"Modifying the network ({modification}) and reading the Payload back..."; StateHasChanged();
        await RunWorkflowAsync("NIR", new Dictionary<string, IDevice>
        {
            ["Payload"] = new Giver("NNW-PLD-V1.2", symbols), ["Parameters"] = new Giver("NNW-PRM-V1.2", parameters),
            ["Retrieved"] = new Taker(j => retrieved = j), ["Errors"] = new Taker(j => errors = j)
        }, () => retrieved is not null && errors is not null);
        if (retrieved is null || errors is null) { said = "The Module gave no result."; return; }
        var back = string.Concat((JsonNode.Parse(retrieved)!["PayloadData"] as JsonArray ?? []).Select(n => n?.ToString()));
        var counted = JsonNode.Parse(errors)!; var said2 = JsonNode.Parse((string?)counted["DescrMetadata"] ?? "{}")!;
        var wrong = (int)counted["CountErrorData"]!;
        headings = ["", "Payload", "Symbols that differ"];
        rows = [["Inserted", payload, ""], ["Read back after the modification", back, wrong.ToString(CultureInfo.InvariantCulture)]];
        verdict = $"After {modification} ({strength.ToString(CultureInfo.InvariantCulture)}): {wrong} of {payload.Length} Symbols differ. {(string?)said2["Detection"]} The whole test took {clock.Elapsed.TotalSeconds:0} seconds.";
        said = "Robustness: done.";
    }

    private static string Name(string id) => Tests.First(t => t.Id == id).Name;

    private async Task RunWorkflowAsync(string app, Dictionary<string, IDevice> given, Func<bool> done)
    {
        var workflow = new WorkflowReader().Read(await new WebAppDirectory(Http).WorkflowAsync(app));
        await using var north = new RemoteControllerApiAsync(Http) { NewKey = () => Mas.WebCryptoKey.CreateAsync(Js), KeyFromSpki = spki => Mas.WebCryptoKey.FromSpkiAsync(Js, spki) };
        var devices = new DeviceRegistry();
        foreach (var (name, device) in given) devices.RegisterDevice(name, device);
        stop = new CancellationTokenSource(Longest);
        var run = new WorkflowInterpreter(north, devices, line => Console.WriteLine("[workflow] " + line)).RunAsync(workflow, stop.Token);
        while (!run.IsCompleted && !done() && !stop.IsCancellationRequested) await Task.WhenAny(run, Task.Delay(500));
        var cancelled = stop.IsCancellationRequested;
        stop.Cancel();
        try { await run; } catch (OperationCanceledException) { }
        if (cancelled && !done()) throw new OperationCanceledException();
    }

    private static (int Cases, double Accuracy, double Seconds) Inferred(string inference)
    {
        var o = JsonNode.Parse(inference)!;
        var data = JsonNode.Parse(Encoding.UTF8.GetString(Convert.FromBase64String((string)o["InferenceData"]!)))!;
        var said = JsonNode.Parse((string?)o["DescrMetadata"] ?? "{}")!;
        return ((int)data["Cases"]!, (double)data["Accuracy"]!, (double?)said["Seconds"] ?? 0);
    }

    private static string Percent(double v) => (v * 100).ToString("0.0", CultureInfo.InvariantCulture) + " %";
    private static string Seconds(double v) => v.ToString("0.00", CultureInfo.InvariantCulture) + " s";

    // What a Port is given: one datum, then nothing more.
    private sealed class Giver(string type, string json) : IDevice
    {
        public Task DeliverAsync(string t, string j, CancellationToken cancel) => Task.CompletedTask;
        public async IAsyncEnumerable<(string DataType, string Json)> ReadAsync([EnumeratorCancellation] CancellationToken cancel)
        {
            yield return (type, json);
            await Task.Delay(Timeout.Infinite, cancel);
        }
        public Task SafeStopAsync() => Task.CompletedTask;
    }

    // What a Port gives.
    private sealed class Taker(Action<string> take) : IDevice
    {
        public Task DeliverAsync(string type, string json, CancellationToken cancel) { take(json); return Task.CompletedTask; }
        public async IAsyncEnumerable<(string DataType, string Json)> ReadAsync([EnumeratorCancellation] CancellationToken cancel) { await Task.Delay(Timeout.Infinite, cancel); yield break; }
        public Task SafeStopAsync() => Task.CompletedTask;
    }
}
