using System.Text.Json.Nodes;
using System.Threading.Channels;

using AIF.Controller;
using AIF.Store;
using Mpai.Aif.Api;
using Mpai.Paf.Pmx;
using Mpai.Providers;

namespace Mpai.Abv.Client;

// One thing the participant's devices give: the Avatar Model (at the start), a speech (starting, or a sentence said), a camera picture, a typed text. And what to do with the
// Portable Avatar the Module makes of it.
public sealed record TransmitterEvent(Action<JsonObject> Send)
{
    public string? Model { get; init; }
    public JsonObject? Speech { get; init; }
    public bool Starting { get; init; }
    public byte[]? Picture { get; init; }
    public JsonObject? Text { get; init; }
}

// THE USER AGENT OF THE TRANSMITTER. It runs the workflow PAF-VTX over the Videoconference Client Transmitter, which has a Controller of its own. What the workflow acquires comes
// from the events of the participant's devices, one at a time; what it presents is the Portable Avatar, which goes to the server. What to do with each, and in what order, is the
// workflow's.
public sealed class Transmitter : IDisposable
{
    private readonly Channel<TransmitterEvent> events = Channel.CreateUnbounded<TransmitterEvent>();
    private readonly CancellationTokenSource stop = new();
    private readonly Task run;
    private TransmitterEvent current = new(_ => { });
    private int pictures;                                              // camera pictures waiting: one is enough, the newer ones are not taken

    public Transmitter(string root, string participantId)
    {
        var workflow = new Mpai.Wdl.WorkflowReader().Read(File.ReadAllText(Path.Combine(root, "Apps", "ABV", "VTX", "PAF-VTX.orch")));
        var api = new ControllerApi(Path.Combine(root, "AIMs", "AMDs"), Path.Combine(root, "AIMs", "aim-settings.json"), store => new VtxProvider(store));
        Mpai.Ua.DeviceRegistry.Acquire Of(Func<TransmitterEvent, string?> what) => new((_, _) => Task.FromResult(what(current)));
        var devices = new Mpai.Ua.DeviceRegistry()
            .RegisterAcquire("string", new Mpai.Ua.DeviceRegistry.Acquire(async (_, _) =>        // the participant's ID: it is given when there is something to send
            {
                try { current = await events.Reader.ReadAsync(); }          // no token: Dispose stops the workflow first, then ends the channel
                catch (ChannelClosedException) { return null; }
                if (current.Picture is not null) Interlocked.Decrement(ref pictures);
                return JsonValue.Create(participantId)!.ToJsonString();
            }))
            .RegisterAcquire("OSD-B3O-V1.5", Of(e => e.Model is null ? null : new JsonObject { ["Header"] = "OSD-B3O-V1.5", ["Basic3DModelObjectID"] = e.Model }.ToJsonString()))
            .RegisterAcquire("OSD-BSO-V1.5", Of(e => e.Speech?.ToJsonString()))
            .RegisterAcquire("OSD-SEL-V1.5", Of(e => e.Starting ? new JsonObject { ["Header"] = "OSD-SEL-V1.5" }.ToJsonString() : null))
            .RegisterAcquire("OSD-BVO-V1.5", Of(e => e.Picture is null ? null : Mpai.Core.MpaiJson.ToJson(Mpai.Core.BasicVisualObject.FromFile("camera.jpg", e.Picture, "Visual"))))
            .RegisterAcquire("OSD-BTO-V1.5", Of(e => e.Text?.ToJsonString()))
            .RegisterPresent("Server", byType =>
            {
                if (byType.TryGetValue("PAF-PAV-V1.6", out var pav))
                    try { current.Send(JsonNode.Parse(pav)!.AsObject()); }
                    catch (Exception e) { Console.WriteLine("[VTX] sending: " + e.Message); }
                return Task.CompletedTask;
            });
        run = Task.Run(async () =>
        {
            try { await new Mpai.Ua.WorkflowInterpreter(api.Async(), devices, Say).RunAsync(workflow, stop.Token); }
            catch (OperationCanceledException) { }
            catch (Exception e) { Console.WriteLine("[VTX] " + e.Message); }
            finally { api.Dispose(); }
        });
    }

    private static void Say(string line)
    {
        if (!(line.StartsWith("[C] ") || line.StartsWith("acquire ") || line.StartsWith("offer ") || line.StartsWith("present ") || line.StartsWith("      text")) || line.Contains("fail"))
            Console.WriteLine("[VTX] " + line);
    }

    public void Give(TransmitterEvent happened)
    {
        if (happened.Picture is not null)
        {
            if (Interlocked.Increment(ref pictures) > 1) { Interlocked.Decrement(ref pictures); return; }
        }
        events.Writer.TryWrite(happened);
    }

    public void Dispose()
    {
        stop.Cancel();
        events.Writer.TryComplete();
        if (!run.Wait(TimeSpan.FromSeconds(5))) Console.WriteLine("[VTX] the workflow did not end in 5 s");
    }

    // The leaf AIMs of the Transmitter: recognition, the parts of Personal Status Extraction, face and body come from the common provider; the multiplexer is the one of this Module.
    private sealed class VtxProvider(AmdStore store) : IAimProvider
    {
        private const string Pmx = "1PAF-PMX-V1.6-I02";
        private readonly LeafAimsProvider leaves = new(store);
        public bool CanCreate(string aimName) => aimName == Pmx || leaves.CanCreate(aimName);
        public IAimProcessor Create(string aimName, IReadOnlyDictionary<string, string> settings, AIF.SharedStorage.ISharedStorage? storage) =>
            aimName == Pmx ? new PmxAimProcessor(aimName, AimPortReader.Load(store, aimName)) : leaves.Create(aimName, settings, storage);
        public IAimProcessor Create(string aimName, IReadOnlyDictionary<string, string> settings, AIF.SharedStorage.ISharedStorage? storage,
            AIF.SharedStorage.ISharedStorage? privateStorage, AIF.SharedStorage.IRuledStorage? moduleStorage, IAccessReader? access) =>
            aimName == Pmx ? new PmxAimProcessor(aimName, AimPortReader.Load(store, aimName)) : leaves.Create(aimName, settings, storage, privateStorage, moduleStorage, access);
    }
}
