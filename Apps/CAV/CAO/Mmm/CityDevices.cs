using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;
using System.Threading.Channels;

using Mpai.Aif.Api;
using Mpai.Cav.Ess;
using Mpai.Cav.Ua;
using Mpai.Cav.Recordings;
using Mpai.Ua;

namespace Mpai.Cav.Mmm;

// THE DEVICES OF A CAV WITH NO PASSENGER (City.orch): the vehicle without its camera and GNSS; at each of its frames, where it is - a Basic Environment Descriptors with the red lights and vehicles ahead,
// from the position MMM Geometry gave when the drive began and the vehicle's own motion since; and the order of the Taxi Co. service: the Route to the destination, to be driven.
public sealed class CityDevices
{
    private readonly Channel<string> positions = Channel.CreateBounded<string>(new BoundedChannelOptions(16) { FullMode = BoundedChannelFullMode.DropOldest });

    public CityDevices(CavWorld cabin, Simulation sim, string destination, string mapId)
    {
        cabin.Camera = false;
        cabin.RealTime = true;
        Vehicle = new VehicleOnly(cabin.Vehicle, () => positions.Writer.TryWrite(Where(sim)));
        Position = new Source("CAV-BED-V2.0", c => positions.Reader.ReadAllAsync(c));
        TaxiCo = new Source("CAV-AHM-V2.0", c => Order(destination, mapId, c));
        // the simulation waits for the cabin to give the avatar before it moves: here the cabin is read and nothing of it is used
        _ = Task.Run(async () => { try { await foreach (var _ in cabin.Cabin.ReadAsync(CancellationToken.None)) { } } catch { } });
    }

    public IDevice Vehicle { get; }
    public IDevice Position { get; }
    public IDevice TaxiCo { get; }

    private long frames;
    private string Where(Simulation sim)
    {
        double east, north, yaw, speed; long ms;
        IReadOnlyList<(string Id, double Ahead, double Left, double Speed)> seen;
        lock (sim)
        {
            seen = sim.Ahead();
            (east, north, yaw, speed) = (sim.Mechanics!.East, sim.Mechanics!.North, sim.Mechanics!.Heading, sim.EgoSpeed);
            ms = (sim.Start + TimeSpan.FromSeconds(sim.Time)).ToUnixTimeMilliseconds();
        }
        var id = $"BED{++frames:D6}";
        var heading = new JsonObject { ["Header"] = "OSD-OOR-V1.5", ["OrientationID"] = id + "-ego-O", ["Orientation"] = EssJson.YawPitchRoll(yaw * 180 / Math.PI) };
        return new JsonObject
        {
            ["Header"] = "CAV-BED-V2.0", ["BasicEnvironmentDescriptorsID"] = id,
            ["BasicEnvironmentDescriptorsTime"] = EssJson.SimpleTime(id + "-T", ms),
            ["EgoSpatialAttitude"] = EssJson.Attitude(id + "-ego", ms, (east, north, 0), (1, 1, 1), (speed * Math.Cos(yaw), speed * Math.Sin(yaw), 0), heading,
                                                      EssJson.EnuQualifier("the origin of the Offline Map of the CAV")),
            ["BasicEnvironmentObjectCount"] = seen.Count,
            // the red lights (stop lines) and the vehicles ahead, as the Environment Sensing Subsystem would give them: ahead and left of the CAV, the velocity relative to its own
            ["BasicEnvironmentObjects"] = new JsonArray(seen.Select(o => (JsonNode)new JsonObject
            {
                ["BasicEnvironmentObjectID"] = o.Id, ["InstanceIdentifier"] = EssJson.Identifier("car", 1),
                ["SpatialAttitude"] = EssJson.Attitude($"{id}-{o.Id}", ms, (o.Ahead, o.Left, 0), (0.5, 0.5, 0.1), (o.Speed - speed, 0, 0), qualifier: EssJson.EgoQualifier()),
                ["ExistenceConfidence"] = 1.0, ["Motion"] = "Dynamic",
                ["Contributions"] = new JsonArray(new JsonObject { ["Technology"] = "Visual" })
            }).ToArray())
        }.ToJsonString();
    }

    // Asked and ordered in one message (CAV-RSP): the first Route it has to the destination. Given once the CAV has been told where it is.
    private static async IAsyncEnumerable<string> Order(string destination, string mapId, [EnumeratorCancellation] CancellationToken cancel)
    {
        await Task.Delay(TimeSpan.FromSeconds(3), cancel);
        var ms = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        yield return new JsonObject
        {
            ["Header"] = "CAV-AHM-V2.0", ["AMSHCIMessageID"] = $"TaxiCo-{ms}", ["AMSHCIMessageTime"] = EssJson.SimpleTime($"TaxiCo-{ms}-T", ms),
            ["HCIMessage"] = new JsonObject
            {
                ["RequestedRoutes"] = new JsonArray(new JsonObject
                {
                    ["Route"] = new JsonObject
                    {
                        ["Header"] = "CAV-RTE-V2.0", ["RouteID"] = $"TaxiCo-{ms}-R",
                        ["RouteSegments"] = new JsonArray(new JsonObject { ["WayPoint2ID"] = destination })
                    },
                    ["OfflineMapID"] = mapId
                }),
                ["RouteCommand"] = "Execute"
            }
        }.ToJsonString();
        await Task.Delay(-1, cancel);
    }

    private sealed class VehicleOnly(IDevice vehicle, Action frame) : IDevice
    {
        public Task DeliverAsync(string dataType, string json, CancellationToken cancel) => vehicle.DeliverAsync(dataType, json, cancel);
        public async IAsyncEnumerable<(string DataType, string Json)> ReadAsync([EnumeratorCancellation] CancellationToken cancel)
        {
            frame();
            await foreach (var (type, json) in vehicle.ReadAsync(cancel))
            {
                if (type.StartsWith("CAV-NSO", StringComparison.Ordinal)) { frame(); continue; }     // one GNSS fix a step: the step's mark, now that no picture is drawn
                yield return (type, json);
            }
        }
        public Task SafeStopAsync() => vehicle.SafeStopAsync();
    }

    private sealed class Source(string dataType, Func<CancellationToken, IAsyncEnumerable<string>> what) : IDevice
    {
        public Task DeliverAsync(string type, string json, CancellationToken cancel) => Task.CompletedTask;
        public async IAsyncEnumerable<(string DataType, string Json)> ReadAsync([EnumeratorCancellation] CancellationToken cancel)
        {
            await foreach (var json in what(cancel)) yield return (dataType, json);
        }
        public Task SafeStopAsync() => Task.CompletedTask;
    }
}
