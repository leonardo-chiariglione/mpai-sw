using System.Net;
using System.Net.Sockets;
using System.Text.Json.Nodes;
using System.Threading.Channels;

using Mpai.Abv.Client;
using Mpai.Abv.Server;

namespace Mpai.Aif.Tests;

// THE PARTS OF THE AVATAR-BASED VIDEOCONFERENCE: the AVS is a Module under a Controller of its own, joined over a connection by those who take part; each participant has a
// terminal of two Modules (VTX, VRX). Speech travels inside the Portable Avatar.
public class AbvServerTests
{
    // The AVS listening on this machine, and those who join it.
    private sealed class Room : IDisposable
    {
        private readonly HttpListener listener = new();
        private readonly Uri address;
        public Avs Avs { get; } = new(Repository.Root, ["Persona1", "Persona2"], "key");

        public Room()
        {
            var probe = new TcpListener(IPAddress.Loopback, 0); probe.Start();
            var port = ((IPEndPoint)probe.LocalEndpoint).Port; probe.Stop();
            listener.Prefixes.Add($"http://127.0.0.1:{port}/"); listener.Start();
            address = new Uri($"ws://127.0.0.1:{port}/");
            _ = Task.Run(async () =>
            {
                while (listener.IsListening)
                {
                    HttpListenerContext context;
                    try { context = await listener.GetContextAsync(); } catch { return; }
                    var socket = await context.AcceptWebSocketAsync(null);
                    _ = Avs.Serve(new Link(socket.WebSocket));
                }
            });
        }

        public async Task<(Link Link, Channel<JsonObject> Got)> Join(string name, string avatar, string organisation = "")
        {
            var link = await Link.Connect(address);
            var got = Channel.CreateUnbounded<JsonObject>();
            _ = Task.Run(() => link.Receive(m => { got.Writer.TryWrite(m); return Task.CompletedTask; }));
            link.Send(new JsonObject { ["t"] = "join", ["role"] = "participant", ["name"] = name, ["organisation"] = organisation, ["avatar"] = avatar });
            return (link, got);
        }

        public void Dispose() { listener.Close(); Avs.Dispose(); }
    }

    private static async Task<JsonObject> Next(Channel<JsonObject> got, string kind)
    {
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        while (true) { var m = await got.Reader.ReadAsync(limit.Token); if ((string?)m["t"] == kind) return m; }
    }

    [Fact]
    public async Task SpeechTravelsInsideThePortableAvatarAndTheSpeakerIsSeated()
    {
        using var room = new Room();
        var rendered = System.Threading.Channels.Channel.CreateUnbounded<(JsonObject Arrived, JsonObject Avatar)>();
        using var brunos = new Receiver(Repository.Root, (pav, _, avatar) => { rendered.Writer.TryWrite((pav, avatar)); return Task.CompletedTask; });
        var (anna, toAnna) = await room.Join("anna", "Persona1");
        using var annas = new Transmitter(Repository.Root, (string)(await Next(toAnna, "welcome"))["id"]!);
        var (bruno, got) = await room.Join("bruno", "Persona2");
        await Next(got, "welcome");

        void ToServer(JsonObject pav) => anna.Send(new JsonObject { ["t"] = "pav", ["pav"] = pav });
        annas.Give(new TransmitterEvent(ToServer) { Model = "Persona1" });
        annas.Give(new TransmitterEvent(ToServer) { Speech = Pav.SpeechReference("s1"), Starting = true });

        var introduced = (JsonObject)(await Next(got, "pav"))["pav"]!;
        var speaking = (JsonObject)(await Next(got, "pav"))["pav"]!;
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        brunos.Receive(introduced, 0);
        Assert.NotNull((await rendered.Reader.ReadAsync(limit.Token)).Avatar["AvatarSpatialAttitude"]);   // the workflow of the receiver gives her a place in the room
        brunos.Receive(speaking, 0);
        Assert.Equal("stream:s1", (string?)(await rendered.Reader.ReadAsync(limit.Token)).Arrived["SPOOrSPOID"]![0]!["DataURI"]);   // her Portable Avatar carries the reference to her speech
    }

    // THERE ARE MANY JOHN SMITHS (2027-01-01): a name is refused to nobody. Each has an identifier of their own, and the names shown are told apart by the organisation, then by a number.
    [Fact]
    public async Task TwoOfTheSameNameAreToldApartByTheirOrganisation()
    {
        using var room = new Room();
        static string[] Names(JsonObject people) => [.. people["people"]!.AsArray().Select(p => (string)p!["name"]!)];
        var (_, first) = await room.Join("John Smith", "Persona1", "MPAI");
        var id = (string)(await Next(first, "welcome"))["id"]!;
        Assert.Equal(["John Smith"], Names(await Next(first, "people")));                                                   // alone with his name: the name only
        var (_, second) = await room.Join("john smith", "Persona2", "CEDEO");
        Assert.NotEqual(id, (string)(await Next(second, "welcome"))["id"]!);
        Assert.Equal(["John Smith (MPAI)", "john smith (CEDEO)"], Names(await Next(first, "people")));
        var (third, _) = await room.Join("John Smith", "Persona1", "MPAI");
        Assert.Equal(["John Smith (MPAI)", "john smith (CEDEO)", "John Smith (MPAI) 2"], Names(await Next(first, "people")));
        await third.Close("left"); await Next(first, "left");
        await room.Join("John Smith", "Persona1", "MPAI");
        Assert.Equal(["John Smith (MPAI)", "john smith (CEDEO)", "John Smith (MPAI) 2"], Names(await Next(first, "people")));   // who comes back is called as before
    }

    [Fact]
    public async Task AnInvalidNameOrAvatarIsRefused()
    {
        using var room = new Room();
        foreach (var (name, avatar) in new[] { ("", "Persona1"), ("anna<script>", "Persona1"), ("anna", "NoSuchAvatar"), (Avs.SecretaryId, "Persona1") })
        {
            var (_, got) = await room.Join(name, avatar);
            await Next(got, "error");
        }
    }
}
