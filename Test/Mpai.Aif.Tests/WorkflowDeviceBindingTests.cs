using System.Runtime.CompilerServices;
using AIF.Controller;
using Mpai.Aif.Api;
using Mpai.Ua;

namespace Mpai.Aif.Tests;

// THE DEVICES OF A WORKFLOW, BOUND (N-90): what the devices hold when they are bound is written before any Port of the binding is read. A Module
// run by exchange runs on what was written when it is first read, so a read that came between the writes of the PWI workflow ran it on part of
// its inputs, and the workflow got nothing. The order is judged with a Controller API that logs its calls and writes slowly, as a large network does.
public class WorkflowDeviceBindingTests
{
    private sealed class SlowWrites(List<string> log) : IAsyncControllerApi
    {
        public Task<(AifError Error, int ModuleId)> StartFlowAsync(string m) => Task.FromResult((AifError.OK, 1));
        public Task StopFlowAsync(int id) => Task.CompletedTask;
        public Task<ControllerApi.Result> AdvanceAsync(int id, IEnumerable<ControllerApi.Datum> inputs) => throw new NotSupportedException();
        public async Task<AifError> InputWriteAsync(int id, string t, int p, string j, int timeoutMs = -1)
        {
            await Task.Delay(150);
            lock (log) log.Add($"write {t}:{p}");
            return AifError.OK;
        }
        public Task<ControllerApi.Read> OutputReadAsync(int id, string t, int p, int timeoutMs = -1)
        {
            lock (log) log.Add($"read {t}:{p}");
            return Task.FromResult(new ControllerApi.Read(AifError.NotProduced, null));
        }
        public Task<AifError> PauseAsync(int id) => Task.FromResult(AifError.OK);
        public Task<AifError> ResumeAsync(int id) => Task.FromResult(AifError.OK);
        public Task<ControllerApi.ModuleStatus> StatusAsync(int id) => throw new NotSupportedException();
        public Task<AifError> StopAimAsync(int id, string a) => Task.FromResult(AifError.OK);
        public Task<AifError> SharedStorageInitAsync(int id, string l) => Task.FromResult(AifError.OK);
    }

    // A device that has its datum after a while, or never: a microphone, a keyboard.
    private sealed class Later(string type, TimeSpan after) : IDevice
    {
        public Task DeliverAsync(string t, string j, CancellationToken c) => Task.CompletedTask;
        public async IAsyncEnumerable<(string DataType, string Json)> ReadAsync([EnumeratorCancellation] CancellationToken c)
        {
            await Task.Delay(after, c);
            yield return (type, "{}");
            await Task.Delay(Timeout.Infinite, c);
        }
        public Task SafeStopAsync() => Task.CompletedTask;
    }

    // The workflow runs until the log has what the test judges, or 20 s: a busy machine (the whole suite) makes the first read late.
    private static async Task<List<string>> Run(IDevice network, Func<List<string>, bool> enough)
    {
        var log = new List<string>();
        var devices = new DeviceRegistry();
        devices.RegisterDevice("Network", network);
        devices.RegisterDevice("Payload", new GivenDevice("NNW-PLD-V1.2", "{}"));
        devices.RegisterDevice("Marked", new GivenDevice("AIP-MLO-V1.0", "{}"));
        var workflow = new Mpai.Wdl.WorkflowReader().Read(File.ReadAllText(Path.Combine(Repository.Root, "Apps", "NNW", "PWI", "PWI.orch")));
        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        var run = new WorkflowInterpreter(new SlowWrites(log), devices).RunAsync(workflow, stop.Token);
        while (!run.IsCompleted && !stop.IsCancellationRequested) { lock (log) if (enough(log)) break; await Task.Delay(50); }
        stop.Cancel();
        try { await run; } catch (OperationCanceledException) { }
        lock (log) return log.ToList();
    }

    [Fact]
    public async Task WhatTheDevicesHoldIsWrittenBeforeAnyPortIsRead()
    {
        var log = await Run(new GivenDevice("AIP-MLO-V1.0", "{}"), l => l.Any(e => e.StartsWith("read ", StringComparison.Ordinal)));
        var firstRead = log.FindIndex(l => l.StartsWith("read ", StringComparison.Ordinal));
        Assert.True(firstRead >= 0, string.Join(" / ", log));
        Assert.Equal(new[] { "write AIP-MLO-V1.0:1", "write NNW-PLD-V1.2:1" }, log.Take(firstRead).OrderBy(l => l, StringComparer.Ordinal));
    }

    [Fact]
    public async Task ADeviceWithNothingYetIsNotWaitedFor()
    {
        var log = await Run(new Later("AIP-MLO-V1.0", TimeSpan.FromSeconds(3)), l => l.Contains("write AIP-MLO-V1.0:1"));
        var firstRead = log.FindIndex(l => l.StartsWith("read ", StringComparison.Ordinal));
        var network = log.IndexOf("write AIP-MLO-V1.0:1");
        Assert.True(firstRead >= 0 && network > firstRead, string.Join(" / ", log));
        Assert.Equal("write NNW-PLD-V1.2:1", log[firstRead - 1]);
    }
}
