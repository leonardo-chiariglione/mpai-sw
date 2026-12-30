using System.Text.Json.Nodes;
using System.Threading.Channels;

using AIF.Controller;
using AIF.Store;
using Mpai.Aif.Api;
using Mpai.Paf.Vcr;

namespace Mpai.Abv.Client;

// THE USER AGENT OF THE RECEIVER. It runs the workflow PAF-VRX over the Videoconference Client Receiver, which has a Controller of its own. What it obtains is each Portable Avatar
// the server sends; what it renders is what the Module returns, given to it together with what arrived (the sound and the words are of what arrived, the avatar as it now stands is
// of what the Module returned). What to do, and in what order, is the workflow's.
public sealed class Receiver : IDisposable
{
    private readonly Channel<(JsonObject Pav, int Seat)> arrived = Channel.CreateUnbounded<(JsonObject, int)>();
    private readonly CancellationTokenSource stop = new();
    private readonly Task run;
    private (JsonObject Pav, int Seat) current;

    public Receiver(string root, Func<JsonObject, int, JsonObject, Task> render)
    {
        var workflow = new Mpai.Wdl.WorkflowReader().Read(File.ReadAllText(Path.Combine(root, "Apps", "ABV", "VRX", "PAF-VRX.orch")));
        var api = new ControllerApi(Path.Combine(root, "AIMs", "AMDs"), Path.Combine(root, "AIMs", "aim-settings.json"), store => new VcrProvider(store));
        var devices = new Mpai.Ua.DeviceRegistry()
            .RegisterAcquire("PAF-PAV-V1.6", new Mpai.Ua.DeviceRegistry.Acquire(async (_, _) =>
            {
                try { current = await arrived.Reader.ReadAsync(); }          // no token: Dispose stops the workflow first, then ends the channel
                catch (ChannelClosedException) { return null; }
                return current.Pav.ToJsonString();
            }))
            .RegisterPresent("Screen", async byType =>
            {
                if (!byType.TryGetValue("PAF-PAV-V1.6", out var shown)) return;
                try { await render(current.Pav, current.Seat, JsonNode.Parse(shown)!.AsObject()); }
                catch (Exception e) { Console.WriteLine("[VRX] rendering: " + e.Message); }
            });
        run = Task.Run(async () =>
        {
            try { await new Mpai.Ua.WorkflowInterpreter(api.Async(), devices, Say).RunAsync(workflow, stop.Token); }
            catch (OperationCanceledException) { }
            catch (Exception e) { Console.WriteLine("[VRX] " + e.Message); }
            finally { api.Dispose(); }
        });
    }

    // The steps of every exchange are not written to the log; what is unusual is.
    private static void Say(string line)
    {
        if (!(line.StartsWith("[C] ") || line.StartsWith("acquire ") || line.StartsWith("offer ") || line.StartsWith("ask ") || line.StartsWith("present "))) Console.WriteLine("[VRX] " + line);
    }

    public void Receive(JsonObject pav, int seat) => arrived.Writer.TryWrite((pav, seat));

    public void Dispose()
    {
        stop.Cancel();
        arrived.Writer.TryComplete();
        if (!run.Wait(TimeSpan.FromSeconds(5))) Console.WriteLine("[VRX] the workflow did not end in 5 s");
    }

    private sealed class VcrProvider(AmdStore store) : IAimProvider
    {
        public bool CanCreate(string aimName) => aimName == "1PAF-VCR-V1.6-I02";
        public IAimProcessor Create(string aimName, IReadOnlyDictionary<string, string> settings, AIF.SharedStorage.ISharedStorage? storage) => new VideoconferenceClientReceiver(aimName, settings);
    }
}
