using Mpai.Ua;   // IDevice

namespace Mpai.Mmm.Server;

// A DEVICE OF THE PHYSICAL LAYER OF AN A-USER'S USER AGENT (N-80, 2026-12-07): the door demo's Host (DoorUseCase) and the A-Users of the world (AUserAgent) run the workflow
// of their App with the interpreter of the User Agent, and these are the devices its 'stream ... from device' and 'deliver ... to device' name. What the User Agent produces
// (the Human Command, a sound heard, the Response of the M-Instance) is read by the workflow and written to the Module, in the order it was produced; what the workflow delivers
// (a Process Action Request, a Portable Avatar, a Human Command Response, an Action) is acted on by OnDeliver.
public sealed class HostDevice : IDevice
{
    private readonly System.Threading.Channels.Channel<(string, string)> produced = System.Threading.Channels.Channel.CreateUnbounded<(string, string)>();
    public Func<string, string, Task>? OnDeliver { get; set; }
    public void Produce(string dataType, string json) => produced.Writer.TryWrite((dataType, json));
    public int Pending => produced.Reader.Count;   // produced and not yet read by the workflow
    public async IAsyncEnumerable<(string DataType, string Json)> ReadAsync([System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancel)
    {
        var from = produced.Reader;
        while (await from.WaitToReadAsync(cancel))
            while (from.TryRead(out var item)) yield return item;
    }
    public Task DeliverAsync(string dataType, string json, CancellationToken cancel) => OnDeliver?.Invoke(dataType, json) ?? Task.CompletedTask;
    public Task SafeStopAsync() => Task.CompletedTask;
}
