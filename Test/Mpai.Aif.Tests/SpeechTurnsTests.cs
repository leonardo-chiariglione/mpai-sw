using System;
using System.Text.Json.Nodes;
using Mpai.Core;
using Mpai.Ua;
using Mpai.Rca;
using AIF.Controller;
using Mpai.Aif.Api;
using Mpai.Providers;
using Xunit;
using System.Text.RegularExpressions;

namespace Mpai.Aif.Tests;

// The pages of Add Emotion to Speech and Speak Model with Emotion have their speech before the workflow starts. The workflow asks for each speech in several ways at once: the page must
// give it once, for that turn, and stop only when a further turn is asked for (2026-12-30: the second way asked was taken for a second turn, and both Apps gave up at once).
public class SpeechTurnsTests
{
    [Theory]
    [InlineData("AES", "Speech")]
    [InlineData("SME", "Speech", "Model")]
    public async Task EachSpeechTheWorkflowAsksForIsGivenOnceAndAFurtherTurnEndsIt(string app, params string[] labels)
    {
        // the App's own requests for speech, word for word, asked in two rounds
        var orch = File.ReadAllText(Path.Combine(Repository.Root, "Apps", "CAE", app, app + ".orch")).Replace("\r\n", "\n");
        var round = "";
        foreach (var label in labels)
        {
            var asks = Regex.Match(orch, $@"^ +acquire {label} \(OSD-BSO-V1\.5\).*\n(?: +or {label} .*\n)*", RegexOptions.Multiline).Value;
            Assert.Contains(" or ", asks);
            round += asks + $"        present {label}\n";
        }
        var workflow = new Mpai.Wdl.WorkflowReader().Read($"workflow Turns over 1MAS-APP-V1.1-I01\n\non Start:\n\n    loop until Stop:\n\n{round}\non Stop:\n");

        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var over = 0;
        var given = labels.Select(l => "{\"BasicSpeechObjectID\":\"" + l + "\"}").ToArray();
        var presented = new List<string>();
        var devices = new DeviceRegistry()
            .RegisterAcquire("OSD-BSO-V1.5", new SpeechTurns(() => { over++; stop.Cancel(); }, given).AcquireAsync)
            .RegisterPresent("screen", d => { if (d.TryGetValue("OSD-BSO-V1.5", out var s)) presented.Add(s); return Task.CompletedTask; });
        using var api = new Mpai.Aif.Api.ControllerApi(Repository.Amds, Path.Combine(Repository.Root, "AIMs", "aim-settings.json"), _ => new CompositeProvider());
        try { await new WorkflowInterpreter(api.Async(), devices, _ => { }).RunAsync(workflow, stop.Token); } catch (OperationCanceledException) { }

        Assert.Equal(given, presented);
        Assert.Equal(1, over);
    }
}
