using System.Collections.Concurrent;
using System.Text.Json.Nodes;
using System.Threading.Channels;

using Mpai.Pgm;
using Mpai.Ua;
using Mpai.Wdl;

namespace Mpai.Mmm.Server;

// THE WORKFLOW THE MODULE GIVES FOR AN ORDER, RUN BESIDE THE STANDING ONE (PGM-AUA 4.4) - the part of a User Agent that every A-User App has in common (the MMM A-User, the door App).
// Basic Knowledge translates the order into a Goal, Planning composes the Workflow, the H-User accepts it, and the Module gives it at its Workflow output. The User Agent runs it with the
// interpreter of the Workflow Description Language: each 'perform' step asks the Module, which agrees or refuses; each 'offer' step takes what the devices of this class bring - the bell,
// the front door opening, what somebody says. What differs between Apps is given at construction: which is the front door, whether it is open, what to say when it fails.
internal sealed class OrderWorkflow(string label, string mInstance, Func<WorkflowInterpreter?> interpreter, Func<CancellationToken> stop, Action<string> say,
    Func<Task<string?>> frontDoor, Func<string, bool> isOpen)
{
    // What the A-User hears while a Workflow of an order runs: the bell, a voice.
    private readonly ConcurrentDictionary<string, Channel<string>> events = new();
    private int plans;
    private CancellationTokenSource? orderNow, orderStanding;

    // The User Agent's own bookkeeping around a run: an order done at once is work in hand (Started/Finished); an order that waited for the bell and was done has its file removed (Done).
    public Action? Started { get; init; }
    public Action? Finished { get; init; }
    public Action? Done { get; init; }

    private Channel<string> Events(string kind) => events.GetOrAdd(kind, _ => Channel.CreateUnbounded<string>());

    // True when a Workflow is running and takes what was heard.
    public bool Publish(string kind, string words)
    {
        if (Volatile.Read(ref plans) == 0) return false;
        Events(kind).Writer.TryWrite(words);
        return true;
    }

    public void Stop() { orderNow?.Cancel(); orderStanding?.Cancel(); orderNow = orderStanding = null; }

    // THE DEVICES A WORKFLOW OF AN ORDER OFFERS FROM. Each gives one datum when its thing happens, or nothing when its time is over.
    private sealed class EventDevice(Func<CancellationToken, Task<(string DataType, string Json)?>> next) : IDevice
    {
        public async IAsyncEnumerable<(string DataType, string Json)> ReadAsync([System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancel)
        {
            if (await next(cancel) is { } datum) yield return datum;
        }
        public Task DeliverAsync(string dataType, string json, CancellationToken cancel) => Task.CompletedTask;
        public Task SafeStopAsync() => Task.CompletedTask;
    }

    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(90);

    private async Task<string?> HeardAsync(string kind, TimeSpan time, CancellationToken cancel)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        if (time != Timeout.InfiniteTimeSpan) limit.CancelAfter(time);
        try { return await Events(kind).Reader.ReadAsync(limit.Token); }
        catch (OperationCanceledException) when (!cancel.IsCancellationRequested) { return null; }
    }

    // A Basic Event of MPAI-MMM (MMM-EVT): what happened.
    private JsonObject Happened(string action, JsonObject item, string words) => new()
    {
        ["Header"] = "MMM-EVT-V3.0", ["MInstanceID"] = mInstance, ["EventID"] = PgmAim.NewId("evt"),
        ["BasicEvent"] = new JsonObject
        {
            ["Header"] = "MMM-BEV-V3.0", ["BasicEventID"] = PgmAim.NewId("bev"),
            ["APA1"] = new JsonObject { ["Kind"] = "Either", ["Action"] = action, ["Item"] = item }
        },
        ["DescrMetadata"] = words
    };

    public DeviceRegistry Register(DeviceRegistry devices) => devices
        .RegisterDevice("Bell", new EventDevice(async cancel =>
        {
            await HeardAsync("bell", Timeout.InfiniteTimeSpan, cancel);
            return ("MMM-EVT-V3.0", Happened("MM-Add", new JsonObject { ["Type"] = AucAim.OsdAudioObject }, "the bell rings").ToJsonString());
        }))
        .RegisterDevice("DoorOpened", new EventDevice(async cancel =>
        {
            if (await frontDoor() is not { } door) return null;
            for (var until = DateTime.UtcNow + Patience; !isOpen(door); await Task.Delay(500, cancel))
                if (DateTime.UtcNow > until) return null;
            return ("MMM-EVT-V3.0", Happened("Property Change", new JsonObject { ["ID"] = door }, "the door is open").ToJsonString());
        }))
        .RegisterDevice("Voice", new EventDevice(async cancel =>
            // what was said, without who said it ("Anna: Who are you?"): a voice is not a recognition
            await HeardAsync("voice", Patience, cancel) is { } said ? ("OSD-BTO-V1.5", PgmAim.Text(said[(said.IndexOf(':') + 1)..].Trim()).ToJsonString()) : null));

    // The Workflow (MMC-WKF) the Module gives: one that waits for the bell stands beside what is done at once.
    public void Run(JsonObject data)
    {
        var text = (string?)data["WDL"] ?? "";
        Workflow workflow;
        try { workflow = new WorkflowReader().Read(text); }
        catch (Exception e) { say($"I cannot read the Workflow of the order ({e.Message})."); return; }
        if (interpreter() is not { } run) return;
        Console.WriteLine($"{label}: the Workflow of the order:\n{text}");
        var onBell = text.Contains("from device \"Bell\"", StringComparison.Ordinal);
        var everyTime = onBell && text.Contains("on Start:\n    loop until Stop:", StringComparison.Ordinal);
        var cancel = CancellationTokenSource.CreateLinkedTokenSource(stop());
        if (onBell) { orderStanding?.Cancel(); orderStanding = cancel; }
        else { orderNow = cancel; Started?.Invoke(); }
        // what was heard before the order is not part of it
        foreach (var queue in events.Values) while (queue.Reader.TryRead(out _)) { }
        Interlocked.Increment(ref plans);
        _ = Task.Run(async () =>
        {
            try
            {
                await run.RunBesideAsync(workflow, cancel.Token);
                if (onBell && !everyTime) Done?.Invoke();
            }
            catch (OperationCanceledException) { }
            catch (Exception e)
            {
                Console.WriteLine($"{label}: the order: {e.Message}");
                var gaveNothing = e.Message.Contains("gave nothing", StringComparison.Ordinal);
                say(gaveNothing && e.Message.Contains("\"Voice\"") ? "I heard no answer."
                  : gaveNothing && e.Message.Contains("\"DoorOpened\"") ? "Nobody opened the door."
                  : "I could not finish the order.");
            }
            finally
            {
                Interlocked.Decrement(ref plans);
                if (!onBell) Finished?.Invoke();
            }
        });
    }
}
