using AIF.Controller;
using Mpai.Aif.Api;

namespace Mpai.Aif.Tests;

// THE 'await "<word>"' STEP (night request N-80, 2026-12-07). Until then no client set DeviceRegistry.Await, so the interpreter skipped the
// step. The browser page (since 2026-12-06) and the desktop client now show a button with the App's word and wait for it; Stop ends the wait.
// This test holds the interpreter to that: the step after an 'await' begins only when the client's Await has completed, and with the word
// the workflow gives.
[Trait("Group", "Fast")]
public class WdlAwaitTests
{
    private sealed class NoModule : IAsyncControllerApi
    {
        public Task<(AifError Error, int ModuleId)> StartFlowAsync(string m) => Task.FromResult((AifError.OK, 1));
        public Task StopFlowAsync(int id) => Task.CompletedTask;
        public Task<ControllerApi.Result> AdvanceAsync(int id, IEnumerable<ControllerApi.Datum> inputs) => throw new NotSupportedException();
        public Task<AifError> InputWriteAsync(int id, string t, int p, string j, int timeoutMs = -1) => Task.FromResult(AifError.OK);
        public Task<ControllerApi.Read> OutputReadAsync(int id, string t, int p, int timeoutMs = -1) => throw new NotSupportedException();
        public Task<AifError> PauseAsync(int id) => Task.FromResult(AifError.OK);
        public Task<AifError> ResumeAsync(int id) => Task.FromResult(AifError.OK);
        public Task<ControllerApi.ModuleStatus> StatusAsync(int id) => throw new NotSupportedException();
        public Task<AifError> StopAimAsync(int id, string a) => Task.FromResult(AifError.OK);
        public Task<AifError> SharedStorageInitAsync(int id, string l) => Task.FromResult(AifError.OK);
    }

    private static Mpai.Wdl.Workflow Workflow() => new Mpai.Wdl.WorkflowReader().Read(
        "workflow T over 1MMC-AMQ-V2.5-I01\non Start:\n    prompt \"Press Register to begin.\"\n    await \"Register\"\n    prompt \"Registered.\"\n");

    private static Mpai.Ua.DeviceRegistry Screen(List<string> log) => new Mpai.Ua.DeviceRegistry()
        .RegisterPresent("screen", data => { if (data.TryGetValue("Prompt", out var p)) lock (log) log.Add("prompt: " + p); return Task.CompletedTask; });

    [Fact]
    public async Task TheStepAfterAwaitWaitsForTheButtonWithTheAppsWord()
    {
        var log = new List<string>();
        var pressed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var shown = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        var devices = Screen(log);
        devices.Await = word => { lock (log) log.Add("button: " + word); shown.TrySetResult(word); return pressed.Task; };

        var run = new Mpai.Ua.WorkflowInterpreter(new NoModule(), devices, _ => { }).RunAsync(Workflow(), CancellationToken.None);
        Assert.Equal("Register", await shown.Task.WaitAsync(TimeSpan.FromSeconds(10)));
        await Task.Delay(300);
        lock (log) Assert.DoesNotContain("prompt: Registered.", log);   // still waiting for the press

        pressed.SetResult();
        await run.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal(new[] { "prompt: Press Register to begin.", "button: Register", "prompt: Registered." }, log);
    }

    [Fact]
    public async Task AClientWithoutAButtonGoesOn()
    {
        var log = new List<string>();
        await new Mpai.Ua.WorkflowInterpreter(new NoModule(), Screen(log), _ => { }).RunAsync(Workflow(), CancellationToken.None)
            .WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal(new[] { "prompt: Press Register to begin.", "prompt: Registered." }, log);
    }
}
