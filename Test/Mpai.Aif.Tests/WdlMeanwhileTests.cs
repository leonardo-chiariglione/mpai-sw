using System.Diagnostics;
using System.Text.Json.Nodes;
using AIF.Controller;
using Mpai.Aif.Api;
using Mpai.Core;
using Mpai.Providers;
using Xunit.Abstractions;

namespace Mpai.Aif.Tests;

// THE WORKFLOW DESCRIPTION LANGUAGE: 'meanwhile' (night request N-78, 2026-12-06). A rendering written 'meanwhile prompt "..."', 'meanwhile
// display L' or 'meanwhile present L' is begun and the next step begins at once; it completes before the step after the next begins. So a
// workflow says words while the Module works - first case Apps/MMC/NPR/MMC-NPR.orch, "Thank you, wait while the model is uploaded." said
// during the 'ask' of the column instead of before it.
[Trait("Group", "Fast")]
public class WdlMeanwhileTests(ITestOutputHelper output)
{
    private static Mpai.Wdl.Workflow Read(string body) => new Mpai.Wdl.WorkflowReader().Read("workflow T over 1MMC-NPR-V2.5-I01\non Start:\n" + body);

    // A Controller whose Module takes `work` to answer.
    private sealed class SlowController(TimeSpan work, List<string> log, Stopwatch clock) : IAsyncControllerApi
    {
        public Task<(AifError Error, int ModuleId)> StartFlowAsync(string m) => Task.FromResult((AifError.OK, 1));
        public Task StopFlowAsync(int id) => Task.CompletedTask;
        public async Task<ControllerApi.Result> AdvanceAsync(int id, IEnumerable<ControllerApi.Datum> inputs)
        {
            lock (log) log.Add($"advance begins {clock.ElapsedMilliseconds}");
            await Task.Delay(work);
            lock (log) log.Add($"advance ends {clock.ElapsedMilliseconds}");
            return new ControllerApi.Result(AifError.OK, new[] { new ControllerApi.Datum("PAF-PAV-V1.6", 1, "{\"TextObject\":{\"Data\":\"words\"}}") });
        }
        public Task<AifError> InputWriteAsync(int id, string t, int p, string j, int timeoutMs = -1) => Task.FromResult(AifError.OK);
        public Task<ControllerApi.Read> OutputReadAsync(int id, string t, int p, int timeoutMs = -1) => throw new NotSupportedException();
        public Task<AifError> PauseAsync(int id) => Task.FromResult(AifError.OK);
        public Task<AifError> ResumeAsync(int id) => Task.FromResult(AifError.OK);
        public Task<ControllerApi.ModuleStatus> StatusAsync(int id) => throw new NotSupportedException();
        public Task<AifError> StopAimAsync(int id, string a) => Task.FromResult(AifError.OK);
        public Task<AifError> SharedStorageInitAsync(int id, string l) => Task.FromResult(AifError.OK);
    }

    // A screen that takes `speaking` to say a prompt, as a client that speaks it does.
    private static Mpai.Ua.DeviceRegistry Devices(TimeSpan speaking, List<string> log, Stopwatch clock) => new Mpai.Ua.DeviceRegistry()
        .RegisterPresent("screen", async data =>
        {
            if (!data.TryGetValue("Prompt", out var p)) return;
            lock (log) log.Add($"say '{p}' begins {clock.ElapsedMilliseconds}");
            await Task.Delay(speaking);
            lock (log) log.Add($"say '{p}' ends {clock.ElapsedMilliseconds}");
        })
        .RegisterPresent("avatar", data => { if (data.ContainsKey("PAF-PAV-V1.6")) lock (log) log.Add($"avatar {clock.ElapsedMilliseconds}"); return Task.CompletedTask; });

    private static async Task<(long Ms, List<string> Log)> Run(string body, TimeSpan work, TimeSpan speaking)
    {
        var log = new List<string>(); var clock = Stopwatch.StartNew();
        var interpreter = new Mpai.Ua.WorkflowInterpreter(new SlowController(work, log, clock), Devices(speaking, log, clock), _ => { });
        await interpreter.RunAsync(Read(body), CancellationToken.None);
        return (clock.ElapsedMilliseconds, log);
    }

    private static long At(List<string> log, string starts) => long.Parse(log.First(l => l.StartsWith(starts, StringComparison.Ordinal)).Split(' ').Last());

    // ---- reading -----------------------------------------------------------------------------------------------------------------------

    [Fact]
    public void MeanwhileIsReadBeforeARenderingOnly()
    {
        var w = Read("    meanwhile prompt \"Wait.\"\n    meanwhile display Status\n    meanwhile present A, B\n    prompt \"Then.\"\n");
        Assert.Equal([true, true, true, false], w.OnStart.Select(s => s.Meanwhile));
        Assert.Equal(Mpai.Wdl.StepKind.Prompt, w.OnStart[0].Kind);
        Assert.Equal("Wait.", w.OnStart[0].Text);
        Assert.Equal(["A", "B"], w.OnStart[2].Labels);
        foreach (var bad in new[] { "meanwhile ask Answer (OSD-BTO-V1.5)", "meanwhile offer Q (OSD-BTO-V1.5) = \"x\"", "meanwhile acquire Q (OSD-BTO-V1.5)",
                                    "meanwhile ask Controller to start", "meanwhile wait 1s", "meanwhile meanwhile prompt \"x\"" })
        {
            var e = Assert.Throws<Mpai.Wdl.WorkflowReader.WorkflowSyntaxError>(() => Read("    " + bad + "\n"));
            Assert.StartsWith("line 3:", e.Message);
        }
    }

    // ---- running -----------------------------------------------------------------------------------------------------------------------

    [Fact]
    public async Task TheWordsAreSaidWhileTheModuleWorksAndTheStepAfterWaitsForThem()
    {
        var work = TimeSpan.FromMilliseconds(800); var speaking = TimeSpan.FromMilliseconds(500);
        const string before = "    ask Controller to start\n    offer Q (OSD-BTO-V1.5) = \"q\"\n    prompt \"Wait.\"\n    ask A (PAF-PAV-V1.6)\n    present A\n";
        const string during = "    ask Controller to start\n    offer Q (OSD-BTO-V1.5) = \"q\"\n    meanwhile prompt \"Wait.\"\n    ask A (PAF-PAV-V1.6)\n    present A\n";
        var (sequential, _) = await Run(before, work, speaking);
        var (overlapped, log) = await Run(during, work, speaking);
        output.WriteLine($"prompt then ask: {sequential} ms; meanwhile prompt + ask: {overlapped} ms");
        Assert.InRange(sequential, 1250, 3000);                                           // 500 + 800
        Assert.InRange(overlapped, 750, 1250);                                            // the longer of the two
        Assert.True(At(log, "advance begins") < At(log, "say 'Wait.' ends"), string.Join(" / ", log));   // the Module works while the words are said
        Assert.True(At(log, "avatar") >= At(log, "say 'Wait.' ends"), string.Join(" / ", log));
    }

    [Fact]
    public async Task AMeanwhileStepEndsBeforeTheStepAfterTheNextBegins()
    {
        // the long words, a short prompt beside them, then a third: the third begins after the long words have ended
        var (_, log) = await Run("    meanwhile prompt \"long\"\n    prompt \"short\"\n    prompt \"third\"\n", TimeSpan.Zero, TimeSpan.FromMilliseconds(300));
        Assert.True(At(log, "say 'short' begins") < At(log, "say 'long' ends"), string.Join(" / ", log));
        Assert.True(At(log, "say 'third' begins") >= At(log, "say 'long' ends"), string.Join(" / ", log));
        // at the end of a block it is waited for too
        var (ms, end) = await Run("    meanwhile prompt \"last\"\n", TimeSpan.Zero, TimeSpan.FromMilliseconds(300));
        Assert.Contains(end, l => l.StartsWith("say 'last' ends", StringComparison.Ordinal));
        Assert.True(ms >= 290);
    }

    // ---- the first case: Read newspapers, before and after, on a private copy -------------------------------------------------------------
    // The real Module of Newspaper Reading in this process (not the Thalia-web a person uses), the workflow of the App as it is and as it was
    // (the same text with the prompt not written 'meanwhile'), a screen that takes as long to say the prompt as Text-To-Speech takes to speak it.
    // Measured: from the click to the Portable Avatar presented.
    [SkippableFact]
    [Trait("Group", "Models")]
    public async Task ReadNewspapersSaysItsWordsWhileTheColumnIsRead()
    {
        var folder = Path.Combine(AccessTests.Images, "NPR");
        Skip.IfNot(TestModels.Can("ocr-det") && File.Exists(Path.Combine(folder, "npr-page.png")), "Models/OCR or the page in D:\\Images\\NPR is absent.");
        Skip.IfNot(TestModels.Can("tts-program"), "Text-To-Speech cannot be had.");
        const string words = "Thank you, wait while the model is uploaded.";
        var speech = await Mpai.Aims.Tts.TtsFactory.Create(TestModels.Settings("1MMC-TTS-V2.5-I01")).ProcessAsync(BasicTextObject.FromText(words));
        var speaking = TimeSpan.FromSeconds(Mpai.Osd.Speech.Audio.FromWav(speech.Data).Seconds);
        // Since 2026-12-13 the App's workflow has the Module say the words (`say`, one thing at a time); `meanwhile` is measured on the same workflow with the words as a prompt.
        var orch = File.ReadAllText(Path.Combine(Repository.Root, "Apps", "MMC", "NPR", "MMC-NPR.orch"));
        var sayLine = "say (OSD-BTO-V1.5:2) \"" + words + "\" give (PAF-PAV-V1.6)";
        Assert.Contains(sayLine, orch);
        // `meanwhile` lets only the NEXT step run beside it: the words are put right before the Module's work (the ask), as the step that is long, and not before the three quick offers.
        const string askLine = "        ask   MachinePortableAvatar (PAF-PAV-V1.6)";
        Assert.Contains(askLine, orch);
        var now = orch.Replace(sayLine, "").Replace(askLine, "        meanwhile prompt \"" + words + "\"\n" + askLine);
        var was = orch.Replace(sayLine, "prompt \"" + words + "\"");
        var page = MpaiJson.ToJson(BasicVisualObject.FromFile("npr-page.png", File.ReadAllBytes(Path.Combine(folder, "npr-page.png")), "Visual Object"));

        async Task<double> Measure(string text)
        {
            var store = new AIF.Store.AmdStore(Repository.Amds); store.Scan();
            using var api = new ControllerApi(Repository.Amds, Path.Combine(Repository.Root, "AIMs", "aim-settings.json"), _ => new CompositeProvider(new NprProvider(store)));
            using var done = new CancellationTokenSource(TimeSpan.FromMinutes(3));
            var clock = new Stopwatch(); double seconds = -1;
            var devices = new Mpai.Ua.DeviceRegistry()
                .RegisterAcquire("OSD-BVO-V1.5", (_, _) => Task.FromResult<string?>(page))
                .RegisterAcquire("OSD-PNT-V1.5", (_, _) => { clock.Restart(); return Task.FromResult<string?>("{\"Header\":\"OSD-PNT-V1.5\",\"Coordinates\":{\"X\":1995,\"Y\":472}}"); })
                .RegisterPresent("stage", _ => Task.CompletedTask)
                .RegisterPresent("screen", async data => { if (data.TryGetValue("Prompt", out var p) && p == words) await Task.Delay(speaking); })
                .RegisterPresent("avatar", data =>
                {
                    if (data.ContainsKey("PAF-PAV-V1.6") && clock.IsRunning && seconds < 0) { seconds = clock.Elapsed.TotalSeconds; done.Cancel(); }
                    return Task.CompletedTask;
                });
            var interpreter = new Mpai.Ua.WorkflowInterpreter(api.Async(), devices, _ => { });
            try { await interpreter.RunAsync(new Mpai.Wdl.WorkflowReader().Read(text), done.Token); } catch (OperationCanceledException) { }
            return seconds;
        }

        // A model that is not in the Access store is not downloaded by a test (MPAI_ACCESS_OFFLINE): the test is skipped, saying which.
        try { await Measure(now); }                                   // once to warm the models up, not counted
        catch (InvalidOperationException e) when (e.Message.Contains("downloads are not allowed")) { Skip.If(true, e.Message); }
        var before = await Measure(was); var after = await Measure(now);
        var line = $"Read newspapers, click to Portable Avatar: before {before:0.00} s (prompt, then the Module), after {after:0.00} s (meanwhile prompt); the words take {speaking.TotalSeconds:0.00} s";
        output.WriteLine(line);
        Directory.CreateDirectory(Path.Combine(Repository.Root, "Test", "Results", "2026-12-06"));
        File.WriteAllText(Path.Combine(Repository.Root, "Test", "Results", "2026-12-06", "npr-meanwhile-timing.json"),
            new JsonObject { ["before_s"] = Math.Round(before, 2), ["after_s"] = Math.Round(after, 2), ["words_s"] = Math.Round(speaking.TotalSeconds, 2) }.ToJsonString());
        Assert.True(before > 0 && after > 0, line);
        Assert.True(after < before - 0.5 * speaking.TotalSeconds, line);
    }
}
