using AIF.Controller;
using AIF.SharedStorage;
using Mpai.Aif.Api;

namespace Mpai.Aif.Tests;

// MPAI_AIFM_Port_Reset and MPAI_AIFM_Port_Probe on the Ports of an AIM the Controller runs (N-96, night 2026-12-22): the continuous test Module 1TST-RST, whose one AIM (1TST-THS) is
// here a runner that probes its Input Port, lets the User Agent fill it, resets it, and says what it saw; then reads one more Message, to show the Port still works after the reset.
public class PortResetProbeTests
{
    private const string Text = ContinuousTests.Text;

    private sealed class Prober : IAimProcessor, IAimRunner
    {
        public string InstanceId => "1TST-THS-V1.0-I01";
        public Task<Message> ProcessAsync(Message message) => throw new NotSupportedException("the prober runs continuously");

        public async Task RunAsync(IAimPorts ports, AimContext context)
        {
            var emptyAtStart = await ports.ProbeAsync(Text, 1, 0);            // nothing written yet, do not wait
            var probed = await ports.ProbeAsync(Text, 1, 10_000);             // waits for the first Message, which stays pending
            var pendingAfterProbe = ports.Pending(Text, 1);
            for (var i = 0; i < 200 && ports.Pending(Text, 1) < 3; i++) await Task.Delay(25);
            var pendingBeforeReset = ports.Pending(Text, 1);
            var discarded = ports.Reset(Text, 1);
            var pendingAfterReset = ports.Pending(Text, 1);
            var emptyAfterReset = await ports.ProbeAsync(Text, 1, 0);
            await ports.WriteAsync(Text, 1, $"start {emptyAtStart}; probe {probed}; pending after probe {pendingAfterProbe}; before reset {pendingBeforeReset}; reset {discarded}; after reset {pendingAfterReset}; probe after reset {emptyAfterReset}");
            if (await ports.ReadAsync(Text, 1, 10_000) is { } next) await ports.WriteAsync(Text, 1, "read after reset: " + next.Json);
            while (await ports.ReadAsync(Text, 1) is not null) { }           // until Stop
        }
    }

    private sealed class Provider : IAimProvider
    {
        public bool CanCreate(string aimName) => aimName == "1TST-THS-V1.0-I01";
        public IAimProcessor Create(string aimName, IReadOnlyDictionary<string, string> settings, ISharedStorage? storage) =>
            aimName == "1TST-THS-V1.0-I01" ? new Prober() : throw new InvalidOperationException(aimName);
    }

    [Fact]
    public void AnAimProbesAndResetsItsInputPort()
    {
        using var api = new ControllerApi(ContinuousTests.Amds, Path.Combine(ContinuousTests.Amds, "no-settings.json"), new Provider());
        Assert.Equal(AifError.OK, api.StartFlow("1TST-RST-V1.0-I01", out var module));
        try
        {
            foreach (var word in new[] { "one", "two", "three" }) Assert.Equal(AifError.OK, api.InputWrite(module, Text, 1, word, 5000));
            var said = api.OutputRead(module, Text, 1, 15_000);
            Assert.Equal(AifError.OK, said.Error);
            Assert.Equal("start False; probe True; pending after probe 1; before reset 3; reset 3; after reset 0; probe after reset False", said.Json?.Trim('"'));
            Assert.Equal(AifError.OK, api.InputWrite(module, Text, 1, "four", 5000));
            var next = api.OutputRead(module, Text, 1, 15_000);
            Assert.Equal(AifError.OK, next.Error);
            Assert.Equal("read after reset: four", next.Json?.Trim('"'));
        }
        finally { api.StopFlow(module); }
    }
}
