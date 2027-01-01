using System.Text.Json.Nodes;

using AIF.Controller;

using Mpai.Cav.Ess;
using Mpai.Cav.Map;

namespace Mpai.Cav.Ams;

// FULL ENVIRONMENT DESCRIPTION, STAGE 1 (CAV-FED; M3233 3.3). The Basic Environment
// Objects of the ESS placed on the Offline Map: the CAV by map matching - its
// position and heading on the map's frame, the segment it is on, how far along it -
// and each object where it is, on a segment and in a lane, 0 the CAV's lane, +1 the
// lane to its left. The Full Environment Descriptors V2.0, at the instant of the
// Basic Environment Descriptors they were made from, one for each of them.
//
// THE REMOTE CAVs (M3241 3.3). A CAV given its identity (the setting CAVID) tells the others, unasked, only what CAV-TEC V2.0 gives it to tell: a Sender Info message - its identifier and
// the Trajectory it intends to adopt - at most one each SendEvery ms. The Trajectory begins where it is: from it the CAV that hears places the sender. It also asks, at most one each
// AskEvery ms, for what the others see where it is going (a Request: its identifier and the U-Location); a CAV that sees something there answers (a Response: its Full Environment
// Descriptors, those objects only), and says nothing where it sees nothing there. (2026-12-30: it had also sent its own
// Full Environment Descriptors unasked, red lights with them; those are the Response to a Request, which no CAV here makes yet.) What another CAV
// sends is placed on the map as this CAV's own are: each object where the other CAV
// says it is - that CAV's Spatial Attitude and the object's place relative to it,
// on the map's frame both share - predicted by its velocity to this instant; marked
// Remote; left out where this CAV perceives it itself, or where it is this CAV; not
// used when older than MaxAge ms. The Controller verified who sent it.
//
// WHAT AN INDICATOR SAYS (the author, 2026/10/14). A vehicle the ESS sees with its indicator lit - Left or Right: TurnIndicator of its Basic
// Environment Object - is going to turn at the next junction of the Offline Map it is heading for, within JunctionReach m. The CAV
// predicts the turn as drivers make it: the vehicle goes on, slows to TurnSpeed m/s (at DecelerationToTurn m/s2), follows an arc of
// TurnRadius m to the road it turns into and leaves it. An indicator blinks, so it is taken for lit for IndicatorMemory ms after it was
// seen so. The roads are two-way, the vehicles keep to the right: half the road's lane width (RoadLaneWidth) to the right of the axis.
//
// WHAT A REMOTE CAV INTENDS (the author, 2026/10/14: the connected attribute). A Sender Info message (M3241: "the Trajectory the Ego
// CAV intends to adopt") carries the Trajectory the Remote CAV is to follow - where it will be in the next seconds, which is what a turn
// at a junction is: the CAV that hears it knows, before the vehicle has turned, where it goes. The entry of the Remote CAV itself then
// carries its PredictedPath: its places (East, North) at times (T seconds after the instant of the Full Environment Descriptors).
public sealed class FullEnvironmentDescription(string instanceId, IReadOnlyDictionary<string, string>? settings = null) : IAimProcessor, IAimRunner
{
    public const string Remote = "CAV-ERA-V2.0";
    private readonly string? cav = settings?.TryGetValue("CAVID", out var id) == true ? id : null;
    private readonly double sendEvery = EssJson.Setting(settings ?? new Dictionary<string, string>(), "SendEvery", 200),
                            maxAge = EssJson.Setting(settings ?? new Dictionary<string, string>(), "MaxAge", 1000);
    private readonly double junctionReach = EssJson.Setting(settings ?? new Dictionary<string, string>(), "JunctionReach", 300),
                            turnRadius = EssJson.Setting(settings ?? new Dictionary<string, string>(), "TurnRadius", 10),
                            turnSpeed = EssJson.Setting(settings ?? new Dictionary<string, string>(), "TurnSpeed", 7),
                            decelerationToTurn = EssJson.Setting(settings ?? new Dictionary<string, string>(), "DecelerationToTurn", 2),
                            askEvery = EssJson.Setting(settings ?? new Dictionary<string, string>(), "AskEvery", 500),
                            askWidth = EssJson.Setting(settings ?? new Dictionary<string, string>(), "AskWidth", 5),
                            indicatorMemory = EssJson.Setting(settings ?? new Dictionary<string, string>(), "IndicatorMemory", 1000),
                            roadLaneWidth = EssJson.Setting(settings ?? new Dictionary<string, string>(), "RoadLaneWidth", RoadMap.LaneWidth);
    private readonly Dictionary<string, (string Turn, long Seen)> signalling = new(StringComparer.Ordinal);    // each vehicle that shows an indicator, and when it last did
    private RoadMap? map;
    private long count, sent, scenes;
    private long? lastSent;
    private JsonObject? lastFed;
    private readonly bool actOnRemote = !(settings?.TryGetValue("ActOnRemote", out var act) == true && act == "false");
    private readonly Dictionary<string, long> saidAhead = new(StringComparer.Ordinal);

    // A CAV THAT STANDS SAYS WHY IT MIGHT (2026-12-30: a CAV stood still and the log could not say why): after 10 s without moving, then every 10 s, six times at most, everything it
    // believes is within 60 m, ahead and left of it, and who told it - an identifier with "/" is another CAV's: who/what.
    private long? standingSince;
    private long standSaid;
    private int standTimes;
    private void Standing(double speed, long ms, IEnumerable<JsonObject> entries)
    {
        if (speed > 0.3) { standingSince = null; standTimes = 0; return; }
        standingSince ??= ms;
        if (ms - standingSince < 10_000 || standTimes >= 6 || standTimes > 0 && ms - standSaid < 10_000) return;
        standSaid = ms; standTimes++;
        var around = entries.Select(e => (Entry: e, At: EssJson.Vector(e["BasicEnvironmentObject"]?["SpatialAttitude"]?["Position"]?["CartPosition"])))
            .Where(x => x.At is { } p && p.X * p.X + p.Y * p.Y < 60 * 60).OrderBy(x => x.At!.Value.X * x.At.Value.X + x.At.Value.Y * x.At.Value.Y).Take(12)
            .Select(x => $"{(string?)x.Entry["BasicEnvironmentObject"]?["BasicEnvironmentObjectID"]} ({x.At!.Value.X:0.0} ahead, {x.At.Value.Y:0.0} left{(x.Entry["PredictedPath"] is null ? "" : ", says where it goes")})").ToList();
        Console.WriteLine($"{cav} stands for {(ms - standingSince) / 1000} s. Around it: {(around.Count == 0 ? "nothing within 60 m" : string.Join("; ", around))}.");
    }

    // What stands within 30 m ahead in the CAV's way, said in the log at most every 5 s: why a CAV stands can be read there.
    private void Ahead(string how, IEnumerable<JsonObject> entries)
    {
        foreach (var e in entries)
        {
            if (EssJson.Vector(e["BasicEnvironmentObject"]?["SpatialAttitude"]?["Position"]?["CartPosition"]) is not { } p || p.X <= 0 || p.X > 30 || Math.Abs(p.Y) > 3) continue;
            var now = Environment.TickCount64;
            if (saidAhead.TryGetValue(how, out var before) && now - before < 5000) return;
            saidAhead[how] = now;
            Console.WriteLine($"{cav} {how} {(string?)e["BasicEnvironmentObject"]?["BasicEnvironmentObjectID"]} {p.X:0.0} m ahead, {p.Y:0.0} m left.");
            return;
        }
    }
    // CAVs THAT ARE PROGRAMS OF THEIR OWN DO NOT SHARE A CLOCK (2026-12-30, "this must be implemented"): with RemoteClock = Receipt what another CAV sends is aged from when it is heard,
    // and the times of its Trajectory are brought onto this CAV's clock. With KeepRight = true a CAV coming the other way is in the other lane: vehicles keep to the right.
    private readonly bool receipt = settings?.TryGetValue("RemoteClock", out var clock) == true && clock == "Receipt",
                          keepRight = settings?.TryGetValue("KeepRight", out var right) == true && right == "true";
    private readonly Dictionary<string, long> heardAt = new(StringComparer.Ordinal), clockOffset = new(StringComparer.Ordinal);
    private long ownMs;
    private readonly Dictionary<string, JsonNode> reported = new(StringComparer.Ordinal);    // the latest of each Remote CAV
    private readonly Dictionary<string, JsonNode> intended = new(StringComparer.Ordinal);    // the Trajectory each Remote CAV last said it will follow

    public string InstanceId { get; } = instanceId;
    public Task<Message> ProcessAsync(Message message) => throw new NotSupportedException("CAV-FED runs continuously.");

    public async Task RunAsync(IAimPorts ports, AimContext context)
    {
        while (await ports.SelectAsync(-1, (AmsTypes.Map, 1), (Remote, 1), (AmsTypes.Bed, 1), (AmsTypes.Trajectory, 1)) is { } port)
        {
            if (await ports.ReadAsync(port.DataType, 1, 0) is not { } m) continue;
            var json = JsonNode.Parse(m.Json)!;
            if (port.DataType == AmsTypes.Map) { map = RoadMap.FromOfflineMapObject(json); continue; }
            if (port.DataType == Remote)
            {
                if (Heard(json) is { } why) context.Report(why);
                else if (lastFed is not null && Answer(json, lastFed) is { } answer) await ports.WriteAsync(Remote, 1, answer.ToJsonString());
                continue;
            }
            // WHERE THIS CAV INTENDS TO GO, told to the others: a Sender Info message with the Trajectory its Motion Selection Planning gives (M3241)
            if (port.DataType == AmsTypes.Trajectory)
            {
                if (Intention(json) is { } intention) await ports.WriteAsync(Remote, 1, intention.ToJsonString());
                if (Asking(json) is { } ask) await ports.WriteAsync(Remote, 1, ask.ToJsonString());
                continue;
            }
            if (map is null) { context.Report("Basic Environment Descriptors before the Offline Map: not placed."); continue; }
            var fed = Describe(json);
            lastFed = fed;
            await ports.WriteAsync(AmsTypes.Fed, 1, fed.ToJsonString());
            await ports.WriteAsync(AmsTypes.Bms, 1, SceneDescriptors(fed).ToJsonString());
        }
    }

    // THE SCENE FOR THE PASSENGER (the author, 2026/11/01: slides 8 and 9 of the CAV Reference Model). The environment the Full Environment
    // Descriptors describe, as the Basic Multimodal Scene Descriptors Human-CAV Interaction renders from the passenger's Point of View: the
    // CAV itself and each object around it, each placed by the Space-Time of its Spatial Attitude on the frame of the CAV (the Basic
    // Environment Objects' own), named by its Basic Environment Object ID. The Objects are those of the FED, not copies of them.
    public JsonObject SceneDescriptors(JsonObject fed)
    {
        var ms = AmsTypes.Ms(fed["FullEnvironmentDescriptorsTime"]);
        var id = $"BMS{++scenes:D6}";
        var members = new JsonArray(new JsonObject
        {
            ["BXOSpaceTime"] = EssJson.SpaceTime($"{id}-ego-ST", ms, EssJson.Attitude($"{id}-ego", ms, (0, 0, 0), (1, 1, 1), (0, 0, 0), qualifier: EssJson.EgoQualifier())),
            ["BXOOrBXOID"] = cav ?? "ego"
        });
        foreach (var entry in fed["FullEnvironmentObjects"]?.AsArray() ?? [])
        {
            var o = entry?["BasicEnvironmentObject"];
            if ((string?)o?["BasicEnvironmentObjectID"] is not { } objectId) continue;
            members.Add(new JsonObject
            {
                ["BXOSpaceTime"] = EssJson.SpaceTime($"{id}-{objectId}-ST", ms, o!["SpatialAttitude"] as JsonObject is { } a ? (JsonObject)a.DeepClone() : null),
                ["BXOOrBXOID"] = objectId
            });
        }
        return new JsonObject
        {
            ["Header"] = AmsTypes.Bms, ["MInstanceID"] = InstanceId, ["BasicMultimodalSceneDescriptorsID"] = id,
            ["BMSDescriptorsTime"] = EssJson.SimpleTime($"{id}-T", ms),
            ["BMSDescriptorsSpaceTime"] = EssJson.SpaceTime($"{id}-ST", ms, EssJson.Attitude($"{id}-frame", ms, (0, 0, 0), (1, 1, 1), (0, 0, 0), qualifier: EssJson.EgoQualifier())),
            ["MultimodalObjectCount"] = members.Count, ["BasicObjectsData"] = members
        };
    }

    // The Offline Map, as a Basic Offline Map Object.
    public void Know(JsonNode offlineMapObject) => map = RoadMap.FromOfflineMapObject(offlineMapObject);

    // AN EGO-REMOTE AMS MESSAGE: a Response carrying another CAV's Full Environment
    // Descriptors is kept, the latest of each CAV. Null where it is; else why not.
    public string? Heard(JsonNode message)
    {
        if (message["Message"]?["ULocation"] is not null) return null;        // a Request: answered (Answer), nothing to keep
        if (message["Message"]?["Trajectory"] is { } said && (string?)message["Message"]?["EgoCAVID"] is { } sender)        // Sender Info: where it goes
        {
            if (sender != cav)
            {
                if (!intended.ContainsKey(sender)) Console.WriteLine($"CAVs: first report from {sender} - where it is going.");     // the log says that reports arrive, not only that CAVs are linked
                intended[sender] = said.DeepClone();
                clockOffset[sender] = receipt && ownMs != 0 ? ownMs - AmsTypes.Ms(message["EgoRemoteAMSMessageTime"]) : 0;
                // WHERE THE SENDER IS: where its Trajectory begins
                if (WhereBegins(said, AmsTypes.Ms(message["EgoRemoteAMSMessageTime"]), sender) is { } there) { reported[sender] = there; heardAt[sender] = Environment.TickCount64; }
            }
            return null;
        }
        if (message["Message"]?["RemoteFED"] is not JsonObject fed || (string?)message["Message"]?["RemoteCAVID"] is not { } from)
            return $"{(string?)message["EgoRemoteAMSMessageID"]}: not a Response with Full Environment Descriptors - not used in Stage 1.";
        if (from == cav) return null;
        if (!answers.TryGetValue(from, out var known) || AmsTypes.Ms(known["FullEnvironmentDescriptorsTime"]) <= AmsTypes.Ms(fed["FullEnvironmentDescriptorsTime"]))
        {
            answers[from] = fed;
            answeredWhen[from] = Environment.TickCount64;
        }
        return null;
    }

    private long? lastIntention;
    // The sender of a Trajectory as a thing that is there: at its first point, heading where it moves - or, standing, where the Trajectory goes next - and with no object of its own.
    private readonly Dictionary<string, JsonNode> answers = new(StringComparer.Ordinal);       // the latest Response of each Remote CAV
    private readonly Dictionary<string, long> answeredWhen = new(StringComparer.Ordinal);
    private static JsonNode? WhereBegins(JsonNode trajectory, long ms, string sender)
    {
        var attitudes = (trajectory["Trajectory"]?.AsArray() ?? []).Select(q => q?["ExpectedSpaceTime"]?["SpatialAttitude1"]).Where(q => q is not null && EssJson.Vector(q["Position"]?["CartPosition"]) is not null).ToList();
        if (attitudes.Count == 0) return null;
        var points = attitudes.Select(q => q!["Position"]).ToList();
        var at = EssJson.Vector(points[0]!["CartPosition"])!.Value;
        var v = EssJson.Vector(points[0]!["CartVelocity"]) ?? (0, 0, 0);
        var (dx, dy) = (v.X, v.Y);
        if (Math.Sqrt(dx * dx + dy * dy) < 0.1) { var next = EssJson.Vector(points[^1]!["CartPosition"])!.Value; (dx, dy) = (next.X - at.X, next.Y - at.Y); }
        var id = $"{sender}-{ms}";
        // the way it says it faces; where it does not say, the way it moves or will
        var orientation = attitudes[0]!["Orientation"] is JsonObject said ? (JsonObject)said.DeepClone() : new JsonObject { ["Header"] = "OSD-OOR-V1.5", ["OrientationID"] = id + "-O", ["Orientation"] = EssJson.YawPitchRoll(Math.Atan2(dy, dx) * 180 / Math.PI) };
        return new JsonObject
        {
            ["FullEnvironmentDescriptorsTime"] = EssJson.SimpleTime(id + "-T", ms),
            ["EgoSpatialAttitude"] = EssJson.Attitude(id, ms, (at.X, at.Y, 0), (1, 1, 1), (v.X, v.Y, 0), orientation, EssJson.EnuQualifier("the origin of the Offline Map of the CAV")),
            ["FullEnvironmentObjects"] = new JsonArray()
        };
    }

    // WHAT DO YOU SEE WHERE I AM GOING: a Request - this CAV and the U-Location, the stretch from where its Trajectory begins to where it ends.
    private long? lastAsk;
    public JsonObject? Asking(JsonNode trajectory)
    {
        var ms = AmsTypes.Ms(trajectory["TrajectoryTime"]);
        var attitudes = (trajectory["Trajectory"]?.AsArray() ?? []).Select(q => q?["ExpectedSpaceTime"]?["SpatialAttitude1"]).Where(a => EssJson.Vector(a?["Position"]?["CartPosition"]) is not null).ToList();
        if (cav is null || attitudes.Count < 2 || lastAsk is { } before && ms - before < askEvery) return null;
        lastAsk = ms;
        var id = $"ERQ{++sent:D6}";
        var spaceTime = EssJson.SpaceTime($"{cav}-{id}-ST", ms, attitudes[0]!.DeepClone().AsObject());
        spaceTime["SpatialAttitude2"] = attitudes[^1]!.DeepClone();
        return Message(id, ms, new JsonObject
        {
            ["EgoCAVID"] = cav,
            ["ULocation"] = new JsonObject { ["Header"] = "OSD-LOC-V1.5", ["LocationObjectID"] = $"{cav}-{id}-L", ["LocationObjectSpaceTime"] = spaceTime }
        });
    }

    // WHAT IS SEEN THERE: a Response with the Full Environment Descriptors, of their objects those this CAV sees itself within AskWidth m of the stretch asked about - not the asker,
    // and not what stands in the M-Instance without being a road user (NotARoadUser: the MMM's red lights, which CAV-TEC has no part in). Null where there is none.
    private readonly Dictionary<string, long> answeredAt = new(StringComparer.Ordinal);
    public static Func<double, double, bool>? NotARoadUser { get; set; }
    // NOTHING IS THERE (2026-12-31): where whoever runs the CAV has made sure, by another source than this CAV's sensing (in the MMM, MMM Geometry), that a place is empty, an object this CAV believes
    // to be there is left out of what it drives by. Null: nobody says so, and everything sensed is kept.
    public static Func<double, double, bool>? NotThere { get; set; }
    public JsonObject? Answer(JsonNode request, JsonObject fed)
    {
        var st = request["Message"]?["ULocation"]?["LocationObjectSpaceTime"];
        var from = EssJson.Vector(st?["SpatialAttitude1"]?["Position"]?["CartPosition"]);
        var to = EssJson.Vector(st?["SpatialAttitude2"]?["Position"]?["CartPosition"]);
        if (cav is null || (string?)request["Message"]?["EgoCAVID"] is not { } asker || asker == cav || from is null || to is null) return null;
        var now = Environment.TickCount64;
        if (answeredAt.TryGetValue(asker, out var before) && now - before < askEvery) return null;
        var (east, north, heading, _) = AmsTypes.Ego(fed["EgoSpatialAttitude"]!);
        var (ax, ay, bx, by) = (from.Value.X, from.Value.Y, to.Value.X, to.Value.Y);
        var length2 = (bx - ax) * (bx - ax) + (by - ay) * (by - ay);
        bool There(JsonNode? entry)
        {
            if ((string?)entry?["Source"] != "Ego" || EssJson.Vector(entry["BasicEnvironmentObject"]?["SpatialAttitude"]?["Position"]?["CartPosition"]) is not { } p) return false;
            var (x, y) = (east + p.X * Math.Cos(heading) - p.Y * Math.Sin(heading), north + p.X * Math.Sin(heading) + p.Y * Math.Cos(heading));
            if (NotARoadUser?.Invoke(x, y) == true || Math.Sqrt((x - ax) * (x - ax) + (y - ay) * (y - ay)) < 6) return false;
            var t = length2 > 0 ? Math.Clamp(((x - ax) * (bx - ax) + (y - ay) * (by - ay)) / length2, 0, 1) : 0;
            var (dx, dy) = (x - (ax + t * (bx - ax)), y - (ay + t * (by - ay)));
            return Math.Sqrt(dx * dx + dy * dy) <= askWidth;
        }
        var objects = new JsonArray((fed["FullEnvironmentObjects"]?.AsArray() ?? []).Where(There).Select(o => o!.DeepClone()).ToArray());
        if (objects.Count == 0) return null;
        answeredAt[asker] = now;
        var own = fed.DeepClone().AsObject();
        own["FullEnvironmentObjects"] = objects;
        own["FullEnvironmentObjectCount"] = objects.Count;
        return Message($"ERA{++sent:D6}", AmsTypes.Ms(fed["FullEnvironmentDescriptorsTime"]), new JsonObject { ["RemoteCAVID"] = cav, ["RemoteFED"] = own });
    }

    private JsonObject Message(string id, long ms, JsonObject message) => new()
    {
        ["Header"] = Remote, ["EgoRemoteAMSMessageID"] = $"{cav}-{id}",
        ["EgoRemoteAMSMessageTime"] = EssJson.SimpleTime($"{cav}-{id}-T", ms), ["CAVIdentifier"] = cav, ["Message"] = message
    };

    public JsonObject? Intention(JsonNode trajectory)
    {
        var ms = AmsTypes.Ms(trajectory["TrajectoryTime"]);
        if (cav is null || lastIntention is { } before && ms - before < sendEvery) return null;
        lastIntention = ms;
        var id = $"ERT{++sent:D6}";
        return new JsonObject
        {
            ["Header"] = Remote, ["EgoRemoteAMSMessageID"] = $"{cav}-{id}",
            ["EgoRemoteAMSMessageTime"] = EssJson.SimpleTime($"{cav}-{id}-T", ms), ["CAVIdentifier"] = cav,
            ["Message"] = new JsonObject { ["EgoCAVID"] = cav, ["Trajectory"] = trajectory.DeepClone() }
        };
    }

    // What this CAV sends, where it has an identity and it is time: its own perception.
    public JsonObject? ToSend(JsonObject fed)
    {
        var ms = AmsTypes.Ms(fed["FullEnvironmentDescriptorsTime"]);
        if (cav is null || ms - lastSent < sendEvery) return null;          // lastSent null: not yet
        lastSent = ms;
        var own = fed.DeepClone().AsObject();
        var objects = new JsonArray(own["FullEnvironmentObjects"]!.AsArray().Where(o => (string?)o?["Source"] == "Ego").Select(o => o!.DeepClone()).ToArray());
        own["FullEnvironmentObjects"] = objects;
        own["FullEnvironmentObjectCount"] = objects.Count;
        var id = $"ERA{++sent:D6}";
        return new JsonObject
        {
            ["Header"] = Remote, ["EgoRemoteAMSMessageID"] = $"{cav}-{id}",
            ["EgoRemoteAMSMessageTime"] = EssJson.SimpleTime($"{cav}-{id}-T", ms), ["CAVIdentifier"] = cav,
            ["Message"] = new JsonObject { ["RemoteCAVID"] = cav, ["RemoteFED"] = own }
        };
    }

    public JsonObject Describe(JsonNode bed)
    {
        var id = $"FED{++count:D6}";
        var attitude = bed["EgoSpatialAttitude"]!;
        var (east, north, heading, _) = AmsTypes.Ego(attitude);
        var ego = AmsTypes.Match(map!, east, north, heading);
        var ms = AmsTypes.Ms(bed["BasicEnvironmentDescriptorsTime"]);
        ownMs = ms;

        var objects = new JsonArray();
        var seen = new List<(double X, double Y, JsonObject Entry)>();
        foreach (var o in bed["BasicEnvironmentObjects"]?.AsArray() ?? [])
        {
            var p = EssJson.Vector(o?["SpatialAttitude"]?["Position"]?["CartPosition"]);
            if (p is null) continue;
            // Ahead X and left Y of the CAV, turned to the map's frame.
            var (x, y) = (east + p.Value.X * Math.Cos(heading) - p.Value.Y * Math.Sin(heading), north + p.Value.X * Math.Sin(heading) + p.Value.Y * Math.Cos(heading));
            if (NotThere?.Invoke(x, y) == true) continue;
            var placed = AmsTypes.Match(map!, x, y, heading);
            var entry = new JsonObject { ["BasicEnvironmentObject"] = o!.DeepClone(), ["Source"] = "Ego" };
            if (placed is { } q) entry["Placement"] = AmsTypes.Placement(q.Segment, q.Along, AmsTypes.LaneOf(q.Left - (ego?.Left ?? 0)));
            if (SignalledPath(o, (x, y), attitude, heading, ms) is { } predicted) entry["PredictedPath"] = predicted;
            seen.Add((p.Value.X, p.Value.Y, entry));
            objects.Add(entry);
        }
        Ahead("sees", objects.OfType<JsonObject>());
        var others = FromRemote(ms, east, north, heading, attitude, ego?.Left ?? 0, seen).ToList();
        Ahead("is told of", others);
        if (actOnRemote) foreach (var entry in others) objects.Add(entry);      // ActOnRemote = false: what the others say is received and logged, not driven by
        Standing(AmsTypes.Ego(attitude).Speed, ms, objects.OfType<JsonObject>());

        var fed = new JsonObject
        {
            ["Header"] = AmsTypes.Fed, ["FullEnvironmentDescriptorsID"] = id,
            ["FullEnvironmentDescriptorsTime"] = bed["BasicEnvironmentDescriptorsTime"]!.DeepClone(),
            ["OfflineMapID"] = map!.Id,
            ["EgoSpatialAttitude"] = attitude.DeepClone()
        };
        if (ego is { } e)
        {
            fed["EgoPlacement"] = AmsTypes.Placement(e.Segment, e.Along, 0);
            fed["RoadAhead"] = new JsonArray(new JsonObject
            {
                ["SegmentID"] = e.Segment.Id, ["Length"] = Math.Round(map.Length(e.Segment), 3), ["SpeedLimit"] = e.Segment.SpeedLimit, ["Lanes"] = e.Segment.Lanes
            });
        }
        fed["FullEnvironmentObjectCount"] = objects.Count;
        fed["FullEnvironmentObjects"] = objects;
        if (bed["WeatherData"] is { } w) fed["WeatherData"] = w.DeepClone();
        return fed;
    }

    // Where a vehicle that signals is going to be, if its indicator was seen lit lately: null where it was not, or no junction is ahead of it.
    private JsonArray? SignalledPath(JsonNode? o, (double East, double North) at, JsonNode egoAttitude, double egoHeading, long ms)
    {
        var id = (string?)o?["BasicEnvironmentObjectID"];
        if (id is null || map is null) return null;
        if ((string?)o?["TurnIndicator"] is { } turn) signalling[id] = (turn, ms);
        if (!signalling.TryGetValue(id, out var said) || ms - said.Seen > indicatorMemory) return null;
        var own = EssJson.Vector(egoAttitude["Position"]?["CartVelocity"]) ?? (0, 0, 0);
        var rel = EssJson.Vector(o?["SpatialAttitude"]?["Position"]?["CartVelocity"]) ?? (0, 0, 0);
        var (vx, vy) = (own.X + rel.X * Math.Cos(egoHeading) - rel.Y * Math.Sin(egoHeading), own.Y + rel.X * Math.Sin(egoHeading) + rel.Y * Math.Cos(egoHeading));
        var speed = Math.Sqrt(vx * vx + vy * vy);
        if (speed < 1) return null;
        return TurnPath(at, Math.Atan2(vy, vx), speed, said.Turn == "Left");
    }

    // The turn of a vehicle at (East, North) heading as given, at its speed, at the next junction ahead of it: its places each 0.5 s for 14 s.
    public JsonArray? TurnPath((double East, double North) at, double heading, double speed, bool left)
    {
        var (ux, uy) = (Math.Cos(heading), Math.Sin(heading));
        var (nx, ny) = (-uy, ux);                                                  // to the left of the vehicle
        var half = roadLaneWidth / 2;
        // The junction ahead: a way point where three or more segments meet, within reach, in front, near the road the vehicle is on. Its
        // centre is where the axis of that road - half a lane to the vehicle's left - meets the road across.
        (double East, double North)? centre = null; var best = double.MaxValue;
        foreach (var w in map!.WayPoints)
        {
            if (map.Segments.Count(s => s.From == w.Id || s.To == w.Id) < 3) continue;
            var (dx, dy) = (w.East - at.East, w.North - at.North);
            var (along, across) = (dx * ux + dy * uy, dx * nx + dy * ny);
            if (along <= 0 || along > junctionReach || Math.Abs(across) > 2 * roadLaneWidth + 2 || along >= best) continue;
            best = along;
            centre = (w.East + nx * (half - across), w.North + ny * (half - across));
        }
        if (centre is not { } c) return null;
        // Where the arc begins, half a lane to the right of the axis: a left turn begins the radius less half a lane before the centre, a right
        // turn the radius more.
        var before = left ? turnRadius - half : turnRadius + half;
        var begin = (East: c.East - before * ux - half * nx, North: c.North - before * uy - half * ny);
        var toArc = (begin.East - at.East) * ux + (begin.North - at.North) * uy;
        var arc = Math.PI / 2 * turnRadius;
        var side = left ? 1 : -1;
        var (cx, cy) = (begin.East + side * turnRadius * nx, begin.North + side * turnRadius * ny);

        (double East, double North) At(double along)
        {
            if (along <= toArc) return (at.East + along * ux, at.North + along * uy);
            var turned = Math.Min(along - toArc, arc) / turnRadius * side;
            var (px, py) = (begin.East - cx, begin.North - cy);
            var (e, n) = (cx + px * Math.Cos(turned) - py * Math.Sin(turned), cy + px * Math.Sin(turned) + py * Math.Cos(turned));
            var leaving = Math.Max(0, along - toArc - arc);
            return (e + leaving * (ux * Math.Cos(turned) - uy * Math.Sin(turned)), n + leaving * (ux * Math.Sin(turned) + uy * Math.Cos(turned)));
        }

        var points = new JsonArray();
        double s = 0, v = speed, nextAt = 0;
        for (double time = 0; time <= 14 + 1e-9; time += 0.1)
        {
            if (time >= nextAt - 1e-9)
            {
                var (e, n) = At(s);
                points.Add(new JsonObject { ["T"] = Math.Round(time, 2), ["East"] = Math.Round(e, 3), ["North"] = Math.Round(n, 3) });
                nextAt += 0.5;
            }
            // Its speed: down to the speed of the turn by the time it gets there, the turn at that speed, then away.
            var remaining = toArc - s;
            if (remaining > 0 && v > turnSpeed && remaining < (v * v - turnSpeed * turnSpeed) / (2 * decelerationToTurn)) v = Math.Max(turnSpeed, v - decelerationToTurn * 0.1);
            else if (s > toArc + arc) v = Math.Min(speed, v + 1.5 * 0.1);
            s += v * 0.1;
        }
        return points;
    }

    // The places a Trajectory says a vehicle will be at, at 0.5 s from one another, from the instant given on.
    public static JsonArray? PredictedPath(JsonNode trajectory, long ms)
    {
        var points = trajectory["Trajectory"]?.AsArray();
        if (points is null || points.Count == 0) return null;
        var path = new JsonArray(); double next = 0;
        foreach (var point in points)
        {
            var st = point?["ExpectedSpaceTime"];
            var p = EssJson.Vector(st?["SpatialAttitude1"]?["Position"]?["CartPosition"]);
            if (p is null) continue;
            var time = (AmsTypes.Ms(st?["Time"]) - ms) / 1000.0;
            if (time < next) continue;
            path.Add(new JsonObject { ["T"] = Math.Round(time, 2), ["East"] = Math.Round(p.Value.X, 3), ["North"] = Math.Round(p.Value.Y, 3) });
            next = time + 0.5;
        }
        return path.Count > 0 ? path : null;
    }

    // WHAT OTHER CAVs PERCEIVE, placed as this CAV's own: the objects each reports -
    // and itself - where this CAV does not perceive something already, nor is.
    private IEnumerable<JsonObject> FromRemote(long ms, double east, double north, double heading, JsonNode attitude, double egoLeft, List<(double X, double Y, JsonObject Entry)> seen)
    {
        var own = EssJson.Vector(attitude["Position"]?["CartVelocity"]) ?? (0, 0, 0);
        // where each is, by its Trajectory, then what each answered it sees (the sender itself only once)
        bool Fresh(long when, JsonNode f) { var a = receipt ? Environment.TickCount64 - when : ms - AmsTypes.Ms(f["FullEnvironmentDescriptorsTime"]); return a <= maxAge && a >= -maxAge; }
        var senders = reported.Select(r => (From: r.Key, Fed: r.Value, When: heardAt[r.Key], Itself: true))
            .Concat(answers.Select(r => (From: r.Key, Fed: r.Value, When: answeredWhen[r.Key], Itself: !(reported.TryGetValue(r.Key, out var at) && Fresh(heardAt[r.Key], at))))).ToList();
        foreach (var (from, fed, when, itself) in senders)
        {
            var age = receipt ? Environment.TickCount64 - when : ms - AmsTypes.Ms(fed["FullEnvironmentDescriptorsTime"]);
            if (age > maxAge || age < -maxAge) continue;
            var dt = age / 1000.0;
            var remote = fed["EgoSpatialAttitude"]!;
            var (re, rn, rh, _) = AmsTypes.Ego(remote);
            var rv = EssJson.Vector(remote["Position"]?["CartVelocity"]) ?? (0, 0, 0);
            var reports = new List<(string Id, JsonNode Object, (double X, double Y) World, (double X, double Y) Velocity)>();
            if (itself) reports.Add((from, remote, (re, rn), (rv.X, rv.Y)));                    // the Remote CAV itself
            foreach (var o in fed["FullEnvironmentObjects"]?.AsArray() ?? [])
            {
                var b = o?["BasicEnvironmentObject"];
                var p = EssJson.Vector(b?["SpatialAttitude"]?["Position"]?["CartPosition"]);
                if (b is null || p is null || (string?)o!["Source"] != "Ego") continue;
                var v = EssJson.Vector(b["SpatialAttitude"]?["Position"]?["CartVelocity"]) ?? (0, 0, 0);
                reports.Add(((string?)b["BasicEnvironmentObjectID"] ?? "object", b,
                    (re + p.Value.X * Math.Cos(rh) - p.Value.Y * Math.Sin(rh), rn + p.Value.X * Math.Sin(rh) + p.Value.Y * Math.Cos(rh)),
                    (rv.X + v.X * Math.Cos(rh) - v.Y * Math.Sin(rh), rv.Y + v.X * Math.Sin(rh) + v.Y * Math.Cos(rh))));
            }
            foreach (var (objectId, source, world, velocity) in reports)
            {
                // Predicted to this instant; relative to this CAV.
                var (wx, wy) = (world.X + velocity.X * dt, world.Y + velocity.Y * dt);
                var (dx, dy) = (wx - east, wy - north);
                var (x, y) = (dx * Math.Cos(heading) + dy * Math.Sin(heading), -dx * Math.Sin(heading) + dy * Math.Cos(heading));
                if (Math.Abs(x) < 3 && Math.Abs(y) < 2) continue;                                // this CAV
                var here = seen.FirstOrDefault(s => Math.Abs(s.X - x) < 3 && Math.Abs(s.Y - y) < 2);
                if (here.Entry is not null)                                                      // perceived here too: what it says of where it goes is its
                {
                    if (objectId == from && intended.TryGetValue(from, out var told) && PredictedPath(told, ms - clockOffset.GetValueOrDefault(from)) is { } said) here.Entry["PredictedPath"] = said;
                    continue;
                }
                var (rvx, rvy) = (velocity.X - own.X, velocity.Y - own.Y);
                var relative = (rvx * Math.Cos(heading) + rvy * Math.Sin(heading), -rvx * Math.Sin(heading) + rvy * Math.Cos(heading), 0.0);
                var reportedId = $"{from}/{objectId}";
                var path = objectId == from && intended.TryGetValue(from, out var trajectory) ? PredictedPath(trajectory, ms - clockOffset.GetValueOrDefault(from)) : null;
                var entry = new JsonObject
                {
                    ["BasicEnvironmentObject"] = new JsonObject
                    {
                        ["BasicEnvironmentObjectID"] = reportedId,
                        ["InstanceIdentifier"] = source["InstanceIdentifier"]?.DeepClone() ?? EssJson.Identifier("car", 1),
                        ["SpatialAttitude"] = EssJson.Attitude($"{reportedId}-{ms}", ms, (x, y, 0), (1, 1, 1), relative, qualifier: EssJson.EgoQualifier()),
                        ["ExistenceConfidence"] = (double?)source["ExistenceConfidence"] ?? 1.0, ["Motion"] = "Dynamic",
                        ["Contributions"] = new JsonArray(new JsonObject { ["Technology"] = "Visual" })
                    },
                    ["Source"] = "Remote"
                };
                if (path is not null) entry["PredictedPath"] = path;
                if (AmsTypes.Match(map!, wx, wy, heading) is { } q) entry["Placement"] = AmsTypes.Placement(q.Segment, q.Along, keepRight && objectId == from && Math.Cos(rh - heading) < -0.7 ? 1 : AmsTypes.LaneOf(q.Left - egoLeft));
                yield return entry;
            }
        }
    }
}
