using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Channels;

namespace Mpai.Abv.Client;

// ONE END OF A CONNECTION that carries JSON messages (and, towards a browser, sound): what is sent goes out in the order it was given, without holding the sender back.
public sealed class Link
{
    private readonly WebSocket ws;
    private readonly Channel<(byte[] Data, bool Binary)> outgoing = Channel.CreateUnbounded<(byte[], bool)>();
    private readonly Task pump;
    private int soundWaiting;

    public Link(WebSocket ws)
    {
        this.ws = ws;
        pump = Task.Run(async () =>
        {
            await foreach (var (data, binary) in outgoing.Reader.ReadAllAsync())
            {
                if (binary) Interlocked.Decrement(ref soundWaiting);
                if (ws.State != WebSocketState.Open) continue;
                try { await ws.SendAsync(data, binary ? WebSocketMessageType.Binary : WebSocketMessageType.Text, true, CancellationToken.None); }
                catch (Exception e) when (e is WebSocketException or ObjectDisposedException or InvalidOperationException or OperationCanceledException) { }
            }
        });
    }

    public static async Task<Link> Connect(Uri address)
    {
        var client = new ClientWebSocket();
        await client.ConnectAsync(address, CancellationToken.None);
        return new Link(client);
    }

    public void Send(JsonNode message) => outgoing.Writer.TryWrite((Encoding.UTF8.GetBytes(message.ToJsonString()), false));

    // A slow listener loses sound, it does not pile it up.
    public void SendSound(byte[] frame)
    {
        if (soundWaiting > 30) return;
        Interlocked.Increment(ref soundWaiting);
        outgoing.Writer.TryWrite((frame, true));
    }

    // Every message that comes in, until the other end closes.
    public async Task Receive(Func<JsonObject, Task> json, Func<byte[], Task>? binary = null)
    {
        var buffer = new byte[64 * 1024];
        try
        {
            while (ws.State == WebSocketState.Open)
            {
                using var message = new MemoryStream();
                WebSocketReceiveResult received;
                do
                {
                    received = await ws.ReceiveAsync(buffer, CancellationToken.None);
                    if (received.MessageType == WebSocketMessageType.Close) return;
                    message.Write(buffer, 0, received.Count);
                    if (message.Length > 4_000_000) return;
                } while (!received.EndOfMessage);
                if (received.MessageType == WebSocketMessageType.Binary) { if (binary is not null) await binary(message.ToArray()); continue; }
                JsonNode? node; try { node = JsonNode.Parse(Encoding.UTF8.GetString(message.ToArray())); } catch (JsonException) { continue; }
                if (node is JsonObject o) await json(o);
            }
        }
        catch (Exception e) when (e is WebSocketException or OperationCanceledException or IOException or ObjectDisposedException) { }
    }

    public async Task Close(string why)
    {
        outgoing.Writer.TryComplete();
        await Task.WhenAny(pump, Task.Delay(2000));
        try { if (ws.State == WebSocketState.Open) await ws.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, why, CancellationToken.None); }
        catch (Exception e) when (e is WebSocketException or ObjectDisposedException or InvalidOperationException) { }
    }
}
