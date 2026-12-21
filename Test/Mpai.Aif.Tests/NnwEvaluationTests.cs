using System.Text.Json.Nodes;
using AIF.Controller;
using AIF.Store;
using Mpai.Aif.Api;
using Mpai.Aih.Hfl;
using Mpai.Nnw.Watermarking;
using Mpai.Ua;
using Mpai.Wdl;
using System.Runtime.CompilerServices;
using Xunit.Abstractions;

namespace Mpai.Aif.Tests;

// THE EVALUATION MODULES OF NNW-NNT V1.2, run by the Controller: No Training Imperceptibility, With Training Imperceptibility, No Inference Robustness. The Sub-AIMs are the Module
// Trainer, the Modules that infer, the embedders, the Modification Module, the decoder and the Comparator; the Topology of each Module's L3 connects them.
[Trait("Group", "Slow")]
public class NnwEvaluationTests(ITestOutputHelper output)
{
    private const string Bits = "1011001011010001";
    private static string Network => Path.Combine(Repository.Root, "Test", "Data", "Fl", "frozen-backbone.onnx");

    private static JsonObject Data(int count, int seed) =>
        NnwJson.DatasetObject("ds", [1, FrontEndTrainer.ImageSide, FrontEndTrainer.ImageSide],
            AihFederatedTrainingTests.Cases(AihFederatedTrainingTests.Neutral, count, seed).Select(c => (FrontEndTrainer.Standardise(c.Image), c.Finding)));

    private static string Settings()
    {
        var folder = Path.Combine(Path.GetTempPath(), "nnw-eval-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(folder);
        var one = () => new JsonObject { ["Network"] = Network, ["Shape"] = "1,64,64", ["NetworkEpochs"] = "5", ["HeadEpochs"] = "300" };
        var all = new JsonObject { ["1NNW-MTR-V1.2-I01"] = one(), ["1NNW-MTR-V1.2-I02"] = one(), ["1NNW-WWE-V1.2-I01"] = one() };
        var file = Path.Combine(folder, "aim-settings.json"); File.WriteAllText(file, all.ToJsonString()); return file;
    }

    private static ControllerApi Api()
    {
        Environment.SetEnvironmentVariable("MPAI_ACCESS", Path.Combine(Path.GetTempPath(), "nnw-eval-access-" + Guid.NewGuid().ToString("N")));
        return new ControllerApi(Repository.Amds, Settings(), store => new NnwProvider(store));
    }

    private static JsonObject Read(ControllerApi api, int id, string type, int port, int ms = 120000)
    {
        var r = api.OutputRead(id, type, port, ms);
        Assert.True(r.Ok, $"{type}#{port}: {r.Error} {r.Json}");
        return JsonNode.Parse(r.Json!)!.AsObject();
    }

    private static void Write(ControllerApi api, int id, string type, int port, JsonObject o) =>
        Assert.Equal(AifError.OK, api.InputWrite(id, type, port, o.ToJsonString(), 20000));

    [Fact]
    public void NoTrainingImperceptibilityGivesTheInferencesWithAndWithoutTheWatermark()
    {
        using var api = Api();
        Assert.Equal(AifError.OK, api.StartFlow("1NNW-NTI-V1.2-I01", out var id));
        Write(api, id, "NNW-DST-V1.2", 1, Data(80, 1)); Write(api, id, "NNW-DST-V1.2", 2, Data(40, 2));
        Write(api, id, "NNW-DST-V1.2", 3, Data(80, 1)); Write(api, id, "NNW-DST-V1.2", 4, Data(40, 2));
        Write(api, id, "NNW-PLD-V1.2", 1, NnwJson.PayloadObject("p", Bits));
        var plain = NnwEvaluation.InferenceOf(Read(api, id, "NNW-INF-V1.2", 1));
        var marked = NnwEvaluation.InferenceOf(Read(api, id, "NNW-INF-V1.2", 2));
        output.WriteLine($"accuracy without {plain["Accuracy"]}, with {marked["Accuracy"]}");
        Assert.Equal(40, plain["Cases"]!.GetValue<int>());
        Assert.True(plain["Accuracy"]!.GetValue<double>() > 0.6);
        Assert.Equal(40, marked["Cases"]!.GetValue<int>());
    }

    [Fact]
    public void WithTrainingImperceptibilityGivesTheTwoInferences()
    {
        using var api = Api();
        Assert.Equal(AifError.OK, api.StartFlow("1NNW-WTI-V1.2-I01", out var id));
        Write(api, id, "NNW-DST-V1.2", 1, Data(80, 1)); Write(api, id, "NNW-DST-V1.2", 2, Data(40, 2));
        Write(api, id, "NNW-DST-V1.2", 3, Data(80, 1)); Write(api, id, "NNW-DST-V1.2", 4, Data(40, 2));
        Write(api, id, "NNW-PLD-V1.2", 1, NnwJson.PayloadObject("p", Bits));
        var plain = NnwEvaluation.InferenceOf(Read(api, id, "NNW-INF-V1.2", 1));
        var marked = NnwEvaluation.InferenceOf(Read(api, id, "NNW-INF-V1.2", 2));
        output.WriteLine($"accuracy without {plain["Accuracy"]}, with {marked["Accuracy"]}");
        Assert.Equal(40, plain["Cases"]!.GetValue<int>());
        Assert.True(marked["Accuracy"]!.GetValue<double>() > 0.6);
    }


    // The ready-made data of the App (Apps\NNW\NNT\Files), made when the variable NNT_MAKE is set: the synthetic chest-like images of the AIH-HSP demo (training set, testing set) and the
    // network trained on the training set by the Module Trainer.
    [Fact]
    public async Task MakeTheFilesOfTheApp()
    {
        if (Environment.GetEnvironmentVariable("NNT_MAKE") is not "1") return;
        var files = Path.Combine(Repository.Root, "Apps", "NNW", "NNT", "Files"); Directory.CreateDirectory(files);
        var train = Data(80, 1); var test = Data(40, 2);
        File.WriteAllText(Path.Combine(files, "training.json"), train.ToJsonString());
        File.WriteAllText(Path.Combine(files, "testing.json"), test.ToJsonString());
        var store = new AmdStore(Repository.Amds); store.Scan();
        var trainer = new ModuleTrainerAim("1NNW-MTR-V1.2-I01", AimPortReader.Load(store, "1NNW-MTR-V1.2-I01"),
            new Dictionary<string, string> { ["Network"] = Network, ["Shape"] = "1,64,64", ["NetworkEpochs"] = "5", ["HeadEpochs"] = "300" });
        var ports = AimPortReader.Load(store, "1NNW-MTR-V1.2-I01");
        var r = await trainer.ProcessAsync(new Message { MessageId = "m", Ports = new() { [ports.Input("NNW-DST-V1.2")] = train.ToJsonString() } });
        Assert.False(r.IsError, r.Payload);
        File.WriteAllText(Path.Combine(files, "trained-network.json"), NnwEvaluation.ModelOf(JsonNode.Parse(r.Payload)!.AsObject()).ToJsonString());
    }

    // Robustness through the Controller: the Post-Training Module marks the trained network (AIP-MLO), the Robustness Module is given it as Parameters, modified, and says how many
    // Symbols of the Payload survive. The key is the one in Storage.
    [Theory]
    [InlineData("pruning", 0.1)]
    [InlineData("noise", 0.2)]
    [InlineData("quantisation", 8)]
    public void NoInferenceRobustnessCountsTheSymbolsThatDoNotSurviveTheModification(string modification, double strength)
    {
        var model = JsonNode.Parse(File.ReadAllText(Path.Combine(Repository.Root, "Apps", "NNW", "NNT", "Files", "trained-network.json")))!.AsObject();
        using var api = Api();
        Assert.Equal(AifError.OK, api.StartFlow("1NNW-PWI-V1.2-I01", out var pwi));
        Write(api, pwi, "AIP-MLO-V1.0", 1, model); Write(api, pwi, "NNW-PLD-V1.2", 1, NnwJson.PayloadObject("p", Bits));
        var marked = Read(api, pwi, "AIP-MLO-V1.0", 1);
        Assert.Equal(AifError.OK, api.StartFlow("1NNW-NIR-V1.2-I01", out var nir));
        Write(api, nir, "NNW-PLD-V1.2", 1, NnwJson.PayloadObject("p", Bits));
        Write(api, nir, "NNW-PRM-V1.2", 1, NnwEvaluation.Asking(NnwEvaluation.ParametersOf("marked", marked), modification, strength));
        var retrieved = Read(api, nir, "NNW-PLD-V1.2", 1);
        var count = Read(api, nir, "NNW-CER-V1.2", 1);
        output.WriteLine($"{modification} {strength}: {NnwJson.BitsOf(retrieved)} errors {count["CountErrorData"]} {count["DescrMetadata"]}");
        Assert.NotNull(count["CountErrorData"]);
    }

    // THE APP'S OWN WORKFLOWS (Apps\NNW\*\*.orch) run by the interpreter with the devices its page gives: what each Port is given and what it gives.
    private sealed class Giver(string type, string json) : IDevice
    {
        public Task DeliverAsync(string t, string j, CancellationToken c) => Task.CompletedTask;
        public async IAsyncEnumerable<(string DataType, string Json)> ReadAsync([EnumeratorCancellation] CancellationToken c) { yield return (type, json); await Task.Delay(Timeout.Infinite, c); }
        public Task SafeStopAsync() => Task.CompletedTask;
    }
    private sealed class Taker(Action<string> take) : IDevice
    {
        public Task DeliverAsync(string t, string j, CancellationToken c) { take(j); return Task.CompletedTask; }
        public async IAsyncEnumerable<(string DataType, string Json)> ReadAsync([EnumeratorCancellation] CancellationToken c) { await Task.Delay(Timeout.Infinite, c); yield break; }
        public Task SafeStopAsync() => Task.CompletedTask;
    }

    private async Task Run(ControllerApi api, string orch, Dictionary<string, IDevice> given, Func<bool> done)
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        void Say(string s) { try { output.WriteLine($"{clock.Elapsed.TotalSeconds,7:0.00} {orch}: {s}"); } catch (InvalidOperationException) { } }
        var workflow = new WorkflowReader().Read(File.ReadAllText(Path.Combine(Repository.Root, "Apps", "NNW", orch, orch + ".orch")));
        var devices = new DeviceRegistry();
        foreach (var (n, d) in given) devices.RegisterDevice(n, d);
        using var stop = new CancellationTokenSource(TimeSpan.FromMinutes(3));
        var run = new WorkflowInterpreter(api.Async(), devices, Say).RunAsync(workflow, stop.Token);
        while (!run.IsCompleted && !done() && !stop.IsCancellationRequested) await Task.WhenAny(run, Task.Delay(300));
        stop.Cancel();
        try { await run; } catch (OperationCanceledException) { }
        Assert.True(done(), orch + " gave no result");
    }

    [Fact]
    public async Task TheWorkflowsOfTheAppRunWithTheDevicesOfItsPage()
    {
        var files = Path.Combine(Repository.Root, "Apps", "NNW", "NNT", "Files");
        string train = File.ReadAllText(Path.Combine(files, "training.json")), testing = File.ReadAllText(Path.Combine(files, "testing.json")), network = File.ReadAllText(Path.Combine(files, "trained-network.json"));
        var payload = NnwJson.PayloadObject("p", Bits).ToJsonString();
        using var api = Api();
        string? plain = null, marked = null, watermarked = null, retrieved = null, errors = null;
        await Run(api, "NTI", new()
        {
            ["TrainingOne"] = new Giver("NNW-DST-V1.2", train), ["TestingOne"] = new Giver("NNW-DST-V1.2", testing), ["TrainingTwo"] = new Giver("NNW-DST-V1.2", train),
            ["TestingTwo"] = new Giver("NNW-DST-V1.2", testing), ["Payload"] = new Giver("NNW-PLD-V1.2", payload), ["Plain"] = new Taker(j => plain = j), ["Marked"] = new Taker(j => marked = j)
        }, () => plain is not null && marked is not null);
        Assert.Equal("unwatermarked", JsonNode.Parse(plain!)!["InferenceID"]!.GetValue<string>());
        Assert.Equal("watermarked", JsonNode.Parse(marked!)!["InferenceID"]!.GetValue<string>());
        marked = plain = null;
        await Run(api, "WTI", new()
        {
            ["TrainingOne"] = new Giver("NNW-DST-V1.2", train), ["TestingOne"] = new Giver("NNW-DST-V1.2", testing), ["TrainingTwo"] = new Giver("NNW-DST-V1.2", train),
            ["TestingTwo"] = new Giver("NNW-DST-V1.2", testing), ["Payload"] = new Giver("NNW-PLD-V1.2", payload), ["Plain"] = new Taker(j => plain = j), ["Marked"] = new Taker(j => marked = j)
        }, () => plain is not null && marked is not null);
        await Run(api, "PWI", new() { ["Network"] = new Giver("AIP-MLO-V1.0", network), ["Payload"] = new Giver("NNW-PLD-V1.2", payload), ["Marked"] = new Taker(j => watermarked = j) }, () => watermarked is not null);
        var parameters = NnwEvaluation.Asking(NnwEvaluation.ParametersOf("watermarked", JsonNode.Parse(watermarked!)!.AsObject()), "pruning", 0.3).ToJsonString();
        await Run(api, "NIR", new() { ["Payload"] = new Giver("NNW-PLD-V1.2", payload), ["Parameters"] = new Giver("NNW-PRM-V1.2", parameters), ["Retrieved"] = new Taker(j => retrieved = j), ["Errors"] = new Taker(j => errors = j) },
            () => retrieved is not null && errors is not null);
        Assert.Equal(0, JsonNode.Parse(errors!)!["CountErrorData"]!.GetValue<int>());
    }

    // The Service and the page refuse a Data Type they do not know: the Data Types of these Modules cross the wire as the JSON instance of their schema.
    [Fact]
    public void TheDataTypesOfTheModulesCrossTheWire()
    {
        var codecs = Mpai.Aif.PortData.PortDataCodecs.Default();
        var files = Path.Combine(Repository.Root, "Apps", "NNW", "NNT", "Files");
        var wrapped = NnwEvaluation.ParametersOf("p", JsonNode.Parse(File.ReadAllText(Path.Combine(files, "trained-network.json")))!.AsObject()).ToJsonString();
        foreach (var (type, json) in new[] { ("NNW-DST-V1.2", File.ReadAllText(Path.Combine(files, "testing.json"))), ("NNW-PLD-V1.2", NnwJson.PayloadObject("p", Bits).ToJsonString()),
                                             ("NNW-PRM-V1.2", wrapped), ("AIP-MLO-V1.0", File.ReadAllText(Path.Combine(files, "trained-network.json"))) })
        {
            Assert.True(codecs.Knows(type), type);
            Assert.Equal(json, codecs.ToInternal(type, codecs.ToWire(type, json)));
        }
        foreach (var type in new[] { "NNW-INF-V1.2", "NNW-CER-V1.2", "NNW-WLC-V1.2" }) Assert.True(codecs.Knows(type), type);
    }
}
