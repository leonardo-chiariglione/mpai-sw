using System.Globalization;
using System.Text.Json.Nodes;

using AIF.Controller;
using Mpai.Aif.Api;
using Mpai.Cav.Ams;
using Mpai.Cav.Ess;
using Mpai.Cav.Hci;
using Mpai.Cav.Map;
using Mpai.Cav.Mmm;
using Mpai.Pgm;
using Mpai.Cav.Mas;
using Mpai.Cav.Recordings;
using Mpai.Cav.Ua;
using Mpai.Core;
using Mpai.Mmm;
using Mpai.Mmm.Client;
using Mpai.Ua;
using Mpai.Wdl;

// THE CAV IN THE MMM (2026-11-27). A human - the test engineer - runs a Process of the M-Instance: the CAV. The human needs no H-User: it registers its Process and controls it.
// The CAV is the MPAI CAV - CAV.orch over the Module 1CAV-CAO-V2.0-I01 - with its User Agent's devices (CavWorld); what it drives is a Vehicle Item of the M-Instance, an Item like any
// other (a 3D Model Object with its glTF), which it MM-Adds at the CAV Proving Ground and moves (MM-Move) as its vehicle moves. Its Offline Map is the Proving Ground's Town, as world.json
// describes it. The conditions of the Proving Ground - the grip of the road, the weather - are read from the M-Instance as the drive goes on. The human says where to go: the
// passenger's words, in the cabin, as in every drive of the CAV.
//
// A TAXI OF THE METAVERSE SQUARE (2026-11-28, M3329): with --taxi the CAV does not place a vehicle of its own: it hires a taxi from the Taxi Service (MM-Send "hire"; the answer names
// the taxi, and the Service gives it the Right to move it), pulls out of the rank and drives through the streets of the city to the Proving Ground, moving the taxi from the
// M-Location of the Square to that of the Proving Ground as it crosses its edge; at the end it gives the taxi back ("release"). Its Offline Map is the city and the Proving Ground's
// Town, in the world's frame.
//
//   dotnet run --project Apps\CAV\CAO\Mmm -- --mmm http://127.0.0.1:7198 --who TessProva --first Tess --last Prova --org Test --email tess@example.com --credential <its password>
//              [--taxi] [--from "Entrance Plaza" | "Taxi Rank"] [--to "Roundabout"] [--listen]
//
// A HUMAN PASSENGER (--listen; 2026-11-28, M3329): no passenger's words are made here. The human is the passenger: their H-User (in their Thalia) MM-Sends the Speech Object of what
// they say to this CAV Process; the CAV hears it in its cabin, and what it answers - its words and its own speech - goes back to that H-User as a Message (MM-Send, "Taxi-<User>-<n>").
static string Arg(string[] args, string name, string? fallback = null)
{
    var i = Array.IndexOf(args, name);
    return i >= 0 && i + 1 < args.Length ? args[i + 1] : fallback ?? throw new ArgumentException($"{name} is needed");
}
var root = Root();
var mmm = new Uri(Arg(args, "--mmm", "http://127.0.0.1:7198"));
var who = Arg(args, "--who");
var asTaxi = args.Contains("--taxi");
// THE PERSONAL CAV (2026-12-12, PERSONAL-CAV.md): --personal --owner <name> - a CAV of its own, called by its owner (Pete: "call my CAV"); its vehicle waits in front of the Apartment, no fare, no taxi hired;
// it opens its door to its owner when its outside camera sees the owner's Persona near it and the owner speaks to it.
var personal = args.Contains("--personal");
var city = args.Contains("--city");      // another CAV of the city, with no passenger: it drives from where it stands to --to (the MMM's CityCavs)
var owner = Arg(args, "--owner", "");
CallName.Owner = owner; CallName.Called = Arg(args, "--call-owner", owner);      // what the owner is called ("Leo"), as the M-Instance has it for its H-User: the CAV says that, not the login name
var listen = args.Contains("--listen");
var ridden = (asTaxi || personal) && listen;            // a passenger rides: the vehicle waits for it, and moves only once it is on board
// A taxi goes to the Proving Ground: its arrival is the Entrance Plaza, where the street from the city comes in (2026-11-29, the author: "make the Entrance Plaza the
// arrival"; the use case: Thalia rides from the taxi rank to the Proving Ground to see CAVs tested there - the Roundabout was a default of this program, not the use case).
var homeId = Arg(args, "--home", "Apartment");      // the owner's home: a personal CAV waits in front of it (2026-12-25)
var (from, to) = (Arg(args, "--from", asTaxi ? "Taxi Rank" : personal ? "Apartment" : "Entrance Plaza"), Arg(args, "--to", asTaxi || personal ? "Entrance Plaza" : "Roundabout"));
// THE CAVS OF THE PROVING GROUND (2026-11-29, Ground.cs): --wait - the CAV waits at its bay on the Entrance Plaza for a User's "test <name>"; for each, a drive of this program
// with --token (the same Process, not registered again), --parked (its Vehicle Item is at its bay), --profile (its Motion Selection Planning), --test and --report (the User told).
var waiting = args.Contains("--wait");
var parked = args.Contains("--parked");
var profileName = Arg(args, "--profile", "");
var report = Arg(args, "--report", "");
var test = Arg(args, "--test", "") is { Length: > 0 } testId ? Ground.TestOf(testId) ?? throw new ArgumentException($"no test {testId}: {string.Join(", ", Ground.Tests.Select(t => t.Id))}") : null;
if (test is not null) (from, to) = ("Entrance Plaza", test.To);
var record = test is not null ? new TestRecord() : null;

// ---- the CAV, a Process of the M-Instance: registered by its human, with no Persona; its Vehicle Item placed at the Proving Ground, or a taxi hired
var cav = $"CAV-{who}";
using var http = new HttpClient { BaseAddress = mmm };
var profile = new JsonObject
{
    ["Header"] = "MMM-PPR-V3.0", ["MInstanceID"] = "MI1", ["humanID"] = $"{who}-human", ["PersonalProfileID"] = $"Profile-{who}-human",
    ["PersonalProfile"] = new JsonObject
    {
        ["Credential"] = Arg(args, "--credential"), ["AccountLevel"] = "Participant",
        ["Data"] = new JsonArray(new JsonObject { ["FirstName"] = Arg(args, "--first"), ["LastName"] = Arg(args, "--last"), ["Organisation"] = Arg(args, "--org"), ["Email"] = Arg(args, "--email") }),
        ["Processes"] = new JsonArray(new JsonObject { ["ProcessIDOrProcess"] = new JsonArray(new JsonObject { ["ProcessID"] = cav }) })
    }
};
string token;
if (Arg(args, "--token", "") is { Length: > 0 } given) token = given;          // a test drive of a waiting CAV: the same Process (entering again would give it a new token)
else
{
    var reg = await new MmmClient(http, $"{who}-human").PerformAsync("Register", new Complements { With = [profile] });
    // THE EMAIL IS THE PERSON (N-71, 2026-12-04): the world may take this human by its email under another identifier; the CAV is then the Process of that human
    if (reg.Response.Complements?.With?.FirstOrDefault()?.GetValue<string>() is { } took && took.StartsWith("Account-", StringComparison.Ordinal) && took.EndsWith("-human", StringComparison.Ordinal)
        && took["Account-".Length..^"-human".Length] is var person && person != who)
        cav = $"CAV-{person}";
    if (!reg.Tokens.TryGetValue(cav, out var registered)) { Console.WriteLine($"Register: {reg.Http} {reg.Response.PaStatus?.Detail}"); return 1; }
    token = registered;
}
var process = new MmmClient(http, cav, token);
var vehicle = $"{cav}-Vehicle";
// ---- the city and the Proving Ground, as the CAV's Offline Map, in the world's frame
// ALL OF IT FROM MMM GEOMETRY (2026-12-29, "any spatial movement MUST BE BASED ON MMM GEOMETRY ... no shortcuts", RULES.md W46): the streets, lights, grounds, buildings and places are asked
// of the Geometry Service; with no answer the CAV does not drive.
if (await AskGeometry("map") is not JsonObject world || await AskGeometry("places") is not JsonArray placesGiven) { Console.WriteLine("MMM Geometry gives no map: the CAV does not drive."); return 1; }
var geometryPlaces = placesGiven.Select(Geometry.Place.From).OfType<Geometry.Place>().ToList();
var env = ProvingGround.Environment(world) ?? throw new InvalidOperationException("MMM Geometry gives no Proving Ground");
var (ex, ey) = ((double)env["x"]!, (double)env["y"]!);
// THE PUBLIC BUILDINGS ARE PLACES (2026-12-18, the user: "the CAV's A-User gets spatial information from Domain Access's MMM Geometry"): the geometry of the world - the Location Object that Domain Access holds - says
// where each public building is entered, and the map names the point of the roads that is nearest to that door by the name of the building (the Theatre), where nothing named it before
var entrances = Space.Entrances(Space.OfWorld(world, "MI1", (_, _) => [], _ => false));
// A PERSONAL CAV'S HOME IS ITS OWNER'S (2026-12-25): the point before the owner's front door is a place of this CAV's map, also called "home", and the drive starts there
var home = personal ? World.HomeFront(world, homeId) : null;
if (home is not null && from == "Apartment") from = home.Value.Name;
IReadOnlyList<Geometry.Place> WithHome(IReadOnlyList<Geometry.Place> known) => home is not { } h ? known : [.. known, new Geometry.Place(h.Name, ["home", "my home"], h.Name, null, h.X, h.Y)];
var map = CityMap.Of(world, env, WithHome(geometryPlaces), entrances);
var sq = world["square"]!; var square = (string)sq["id"]!;
var origins = new Dictionary<string, (double X, double Y)> { [square] = ((double)sq["x"]!, (double)sq["y"]!), [ProvingGround.ID] = (ex, ey) };
var pgBounds = env["bounds"]!.AsArray().Select(v => (double)v!).ToArray();
var inTheRoad = false;
string LocOf((double X, double Y, double Yaw) p) => p.X >= pgBounds[0] && p.X <= pgBounds[2] && p.Y >= pgBounds[1] && p.Y <= pgBounds[3] ? ProvingGround.ID : square;
string Place(string name) => map.WayPoints.FirstOrDefault(w => string.Equals(w.Name, name, StringComparison.OrdinalIgnoreCase))?.Id
                             ?? throw new ArgumentException($"no place {name} on the map: {string.Join(", ", map.WayPoints.Where(w => w.Name is not null).Select(w => w.Name))}");
var route = map.FastestRoute(Place(from), Place(to)) ?? throw new InvalidOperationException($"no Route from {from} to {to}");
var sim = new Simulation(map, route, [], seed: 7);
sim.Mechanical(seed: 9);
Console.WriteLine($"The CAV of {who}: from {from} to {to}, {route.Count} road segments, {sim.Path.Length:0} m.");

Console.WriteLine($"MMM Geometry gave the map and {geometryPlaces.Count} places: {string.Join(", ", geometryPlaces.Select(p => p.Name))}.");
// THE VEHICLE STAYS WHERE IT WAS (2026-12-18, the user: "I restarted MMM self-drive and the CAV disappears"): the world is persistent, and so is the Vehicle Item of a personal CAV. Where it
// is already in the world - the program ended when the drive was over, or was started again - the program takes it up where it stands (the nearest point of the map, within 60 m), and does not
// place it again in front of the Apartment.
var kept = false; (double X, double Y, double Yaw)? turnedFrom = null;      // turnedFrom: where it stood, when it is to be turned round
if ((personal || city) && !asTaxi && !waiting && !parked && test is null && await ExistingVehicle() is { } stood
    && map.WayPoints.OrderBy(w => Math.Pow(w.East - stood.X, 2) + Math.Pow(w.North - stood.Y, 2)).First() is var near
    && Math.Sqrt(Math.Pow(near.East - stood.X, 2) + Math.Pow(near.North - stood.Y, 2)) <= 60)
{
    // IT GOES ON THE WAY IT FACES (2027-01-01): from the road it is on, not from the way point nearest to it, which may be behind it
    var away = Math.Sqrt(Math.Pow(near.East - stood.X, 2) + Math.Pow(near.North - stood.Y, 2));
    var target = near.Id == Place(to) && away <= 20 ? Place(home?.Name ?? (city ? from : "Apartment")) : Place(to);
    var road = map.RoadOn(stood.X, stood.Y, (stood.Yaw + 90) * Math.PI / 180);
    if ((road is null ? map.FastestRoute(near.Id, target) : map.RouteFrom(road, target)) is { Count: > 0 } fromHere)
    {
        // WHERE THE STREET AHEAD ENDS, THE CAR TURNS ROUND FIRST (2027-01-01: on Rank Street, facing the Square, the CAV told to go to the Stadium swung out into the Square, lost its Route and went west):
        // no car turns within its street while it drives, so that it is turned where it stands, into the lane that goes back, before any Route is made
        if (road is not null && map.TurnsBack(fromHere) && map.Segments.FirstOrDefault(s => s.From == road.To && s.To == road.From) is { } back
            && (back.To == target ? [back] : map.RouteFrom(back, target)) is { Count: > 0 } outAgain && !map.TurnsBack(outAgain)) (fromHere, road, turnedFrom) = (outAgain, back, stood);
        (route, kept) = (fromHere, true);
        // (a place it is only on the way to can still be asked for)
        from = away <= 20 || road is null ? near.Name ?? near.Id : $"the road from {map.Point(road.From).Name ?? road.From} to {map.Point(road.To).Name ?? road.To}";
        sim = new Simulation(map, route, [], seed: 7);
        sim.Mechanical(seed: 9);
        Console.WriteLine($"{vehicle} is already in the world, at {from}: the CAV takes it up there, {route.Count} road segments to go.");
    }
}
// A CAR THAT COMES WHEN CALLED STANDS WHERE NOBODY IS (RULES.md W59, 2026-12-31): the place before its owner's home may be taken - another car, somebody in the road -, and MMM Geometry is asked, metre
// by metre along the road the drive starts on. One that is already in the world begins from where it stands, not from the corner of the map nearest to it. The drive starts there too: the car does not jump.
var startedAt = 0.0;
if ((personal && !asTaxi || asTaxi && !listen || city) && !waiting && !parked)       // a taxi with a passenger looks when it sets off (the mover below)
{
    var begins = 0.0;
    if (kept && await ExistingVehicle() is { } stands) begins = sim.Path.Project(stands.X, stands.Y, 0).S;
    Simulation From(double s) { var one = new Simulation(map, route, [], seed: 7); if (s > 0) one.StartAt(s); one.Mechanical(seed: 9); return one; }
    var (first, next) = (map.WayPoints.First(w => w.Id == route[0].From), map.WayPoints.First(w => w.Id == route[0].To));
    var last = Math.Max(begins, Math.Min(Math.Sqrt(Math.Pow(next.East - first.East, 2) + Math.Pow(next.North - first.North, 2)), begins + 40) - 3);
    var found = false;
    for (var s = begins; s <= last && !found; s += 1)
    {
        var there = Pose(From(s));
        // no answer: the place is taken as it was before, and it is said
        if (await SpatialServices.AskForAsync(process, FormattableString.Invariant($"clear {there.X:0.##} {there.Y:0.##} {there.Yaw:0.##} {vehicle}")) is not { } said) { Console.WriteLine("MMM Geometry does not say whether the place is free."); break; }
        if ((bool?)said["Clear"] == true) (startedAt, found) = (s, true);
    }
    if (!found) { startedAt = begins; Console.WriteLine("No free place was found along the road: the CAV stands where it is expected."); }
    else if (startedAt > begins) Console.WriteLine($"The place is taken: the CAV stands {startedAt - begins:0} m further along the road.");
    if (startedAt > 0) sim = From(startedAt);
}
// WHERE A CAR OR A PERSONA IS, asked of MMM Item PoV through Domain Access, in the CAV Process's own name (N-105): what it is not told is not there.
async Task<Pov?> PovAsync(string item) => Pov.Of(await SpatialServices.AskForAsync(process, "pov " + item));
// The Personae of a User among the Items the CAV may know: their positions are asked one by one.
async Task<List<(string Persona, Pov At)>> PersonaeOf(string user)
{
    var found = new List<(string, Pov)>();
    foreach (var i in (await SpatialServices.AskForAsync(process, "items"))?["Items"]?.AsArray().OfType<JsonObject>() ?? [])
        if ((string?)i["Kind"] == "Persona" && (string?)i["ID"] is { } id && id.StartsWith(user, StringComparison.OrdinalIgnoreCase) && await PovAsync(id) is { } at) found.Add((id, at));
    return found;
}
async Task<(double X, double Y, double Yaw)?> ExistingVehicle() => await PovAsync(vehicle) is { } v ? (v.X, v.Y, v.Yaw) : null;
async Task<JsonNode?> AskGeometry(string what)
{
    var known = (await process.InboxAsync()).Select(m => m.ID).ToHashSet();
    var name = $"Msg-{cav}-{what}-{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}";
    var asked = await process.PerformAsync("MM-Send", Uc2.C(name, to: Geometry.Service, with: [Taxis.Message(name, what)]));
    if (asked.Http != 200) return null;
    for (var i = 0; i < 150; i++)
    {
        await Task.Delay(200);
        foreach (var (id, sender) in await process.InboxAsync())
            if (sender == Geometry.Service && known.Add(id) && (await process.ReadAsync(id)).Item is { } item
                && JsonNode.Parse(MessageText(item)) is { } answer && (what == "map") == (answer is JsonObject))
                return answer;
    }
    return null;
}
// The Spatial Attitude of the vehicle in the M-Location it is in: on that M-Location's frame.
JsonObject Attitude((double X, double Y, double Yaw) w, string? of = null)
{
    var o = origins[LocOf(w)]; var p = (X: w.X - o.X, Y: w.Y - o.Y, w.Yaw); var id = $"SA-{of ?? vehicle}";
    return new()
{
    ["Header"] = "OSD-OSA-V1.5", ["ObjectSpatialAttitudeID"] = id,
    ["Position"] = new JsonObject { ["Header"] = "OSD-OPS-V1.5", ["PositionID"] = $"{id}-P", ["CartPosition"] = new JsonArray(Math.Round(p.X, 3), Math.Round(p.Y, 3), 0.0) },
    ["Orientation"] = new JsonObject { ["Header"] = "OSD-OOR-V1.5", ["OrientationID"] = $"{id}-O", ["Orientation"] = new JsonArray(Math.Round(p.Yaw, 2), 0.0, 0.0) }
};
}
// Where the Vehicle Item is, in the world's frame: the vehicle keeps to the right, half a lane from the line of its road; yaw 0 looks north, positive turns to the west.
(double X, double Y, double Yaw) Pose(Simulation s)
{
    var v = s.Mechanics!;
    var yaw = Math.Round(v.Heading * 180 / Math.PI - 90, 2); yaw = (yaw + 540) % 360 - 180; if (yaw <= -180) yaw += 360;   // in (-180, 180], as the Orientation of OSD-OSA wants - rounded first, so that rounding cannot make it -180
    return (v.East + Math.Sin(v.Heading) * RoadMap.LaneWidth / 2, v.North - Math.Cos(v.Heading) * RoadMap.LaneWidth / 2, yaw);
}
var model = new JsonObject
{
    ["Header"] = "OSD-3DO-V1.5", ["MInstanceID"] = "MI1", ["3DModelObjectID"] = vehicle,
    ["3DModelObjectSpaceTime"] = new JsonObject { ["Header"] = "OSD-SPT-V1.5", ["Time"] = new JsonObject { ["Header"] = "OSD-STM-V1.5", ["SimpleTimeID"] = $"{vehicle}-T", ["SimpleTimeData"] = new JsonArray(new JsonObject { ["FlagsByte"] = 3, ["StartTime"] = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), ["EndTime"] = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), ["AccuracyMode"] = "single", ["AccuracyPlusMinus"] = 1 }) } },
    ["Basic3DModelObjects"] = new JsonArray(new JsonObject
    {
        ["B3ObjectIDOrB3Object"] = new JsonArray(new JsonObject
        {
            ["Header"] = "OSD-B3O-V1.5", ["MInstanceID"] = "MI1", ["Basic3DModelObjectID"] = $"{vehicle}-Body",
            ["Basic3DModelObjectData"] = new JsonArray(new JsonObject { ["DataURI"] = "world/vehicle.glb" })
        })
    }),
    ["DescrMetadata"] = $"The vehicle the CAV of {who} drives"
};
var loc = LocOf(Pose(sim));
// THE OUTSIDE CAMERA (2026-12-12): one of the eyes of the HCI A-User - what the vehicle sees round it (MM-Capture from the vehicle) shows whether the Persona of a User is within 15 m of it.
(double X, double Y, double Yaw)? latest = null;
async Task<(double X, double Y, double Yaw)?> VehicleNow() => await ExistingVehicle();
// The owner and the owner's A-Users, named <name>-<owner> (2026-12-27: "this is not specific of H-Users").
bool Theirs(string user) => string.Equals(user, owner, StringComparison.OrdinalIgnoreCase) || user.EndsWith("-" + owner, StringComparison.OrdinalIgnoreCase);
async Task<bool> OutsideCameraSees(string user)
{
    var here = latest ?? Pose(sim);
    if (!Theirs(user)) return false;           // it is the CAV of its owner and of the owner's A-Users only
    return (await PersonaeOf(user)).Any(p => p.At.From(here.X, here.Y) <= 15);
}
// ALREADY ABOARD (2026-12-18, the user: "I dont know whether the door is open. I have always been aboard"): the world keeps the owner's Persona in the vehicle when the CAV's program is
// started again, and the new program has no passenger. The owner's Persona within 0.9 m of a seat of the vehicle is on board: its words are the passenger's, no door is opened and no "get in" said.
async Task<(string Persona, string Loc, (double X, double Y) Seat)?> OwnerAboard(string user)
{
    if (personal && !Theirs(user)) return null;
    var here = await VehicleNow() ?? latest ?? Pose(sim);
    var offsets = new[] { Taxis.FrontSeat, Taxis.FrontRightSeat, Taxis.Seat, Taxis.RearLeftSeat };
    var seats = offsets.Select(q => Taxis.Beside(here.X, here.Y, here.Yaw, q)).ToArray();
    foreach (var (persona, at) in await PersonaeOf(user))
    {
        // within 0.9 m of a seat it is on board (narrowed to 0.4 on 2026-12-27, the owner on its seat was asked to get in): the nearest seat is its own
        double Far(int n) => at.From(seats[n].X, seats[n].Y);
        var near = Enumerable.Range(0, seats.Length).MinBy(Far);
        if (Far(near) <= 0.9) return (persona, LocOf(here), offsets[near]);
    }
    return null;
}
if (asTaxi)
{
    // a taxi from the Taxi Service: asked for, and named in its answer
    var known = (await process.InboxAsync()).Select(m => m.ID).ToHashSet();
    var asked = await process.PerformAsync("MM-Send", Uc2.C($"Msg-{cav}-hire-{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}", to: Taxis.Service, with: [Taxis.Message($"Msg-{cav}-hire", "hire")]));
    if (asked.Http != 200) { Console.WriteLine($"MM-Send to the Taxi Service: {asked.Http} {asked.Response.PaStatus?.Detail}"); return 1; }
    string? answer = null;
    for (var i = 0; i < 50 && answer is null; i++)
    {
        await Task.Delay(200);
        foreach (var (id, sender) in await process.InboxAsync())
            if (sender == Taxis.Service && known.Add(id) && (await process.ReadAsync(id)).Item is { } item) answer = MessageText(item);
    }
    if (answer is null or "busy" || !answer.StartsWith("Taxi-", StringComparison.Ordinal)) { Console.WriteLine($"The Taxi Service: {answer ?? "no answer"}."); return 1; }
    vehicle = answer;
    // WITH A HUMAN PASSENGER (2026-11-28, the author: "I pressed Taxi but the taxi moved away"): the taxi waits at its bay until the passenger is on board; only then is it moved
    // to where the drive starts (the mover below). With no passenger (a simulated drive) it pulls out at once.
    var outOf = listen ? null : await process.PerformAsync("MM-Move", Uc2.C(vehicle, from: square, to: loc, with: Attitude(Pose(sim))));
    if (outOf is not null && outOf.Http != 200)
    {
        Console.WriteLine($"MM-Move of {vehicle} out of the rank: {outOf.Http} {outOf.Response.PaStatus?.Detail}");
        await process.PerformAsync("MM-Send", Uc2.C($"Msg-{cav}-release-{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}", to: Taxis.Service, with: [Taxis.Message($"Msg-{cav}-release", $"release {vehicle}")]));
        return 1;
    }
    Console.WriteLine(listen ? $"{cav} hired {vehicle} from the Taxi Service: it waits at its bay for the passenger." : $"{cav} hired {vehicle} from the Taxi Service and pulled out of the rank.");
}
else if (waiting) return await Wait();
else if (parked)
{
    // a waiting CAV's test drive: its vehicle leaves its bay for the start of the test
    var moved = await process.PerformAsync("MM-Move", Uc2.C(vehicle, to: loc, with: Attitude(Pose(sim))));
    if (moved.Http != 200) { Console.WriteLine($"MM-Move of {vehicle} from its bay: {moved.Http} {moved.Response.PaStatus?.Detail}"); return 1; }
    Console.WriteLine($"{cav} drove {vehicle} from its bay to the start of the test.");
}
else if (kept && turnedFrom is not null) Console.WriteLine($"{cav} keeps {vehicle} where it stands: the street ahead ends, and it turns round before it sets off.");
else if (kept) Console.WriteLine($"{cav} keeps {vehicle} where it stands.");
else
{
    var added = await process.PerformAsync("MM-Add", Uc2.C(vehicle, at: loc, with: [model, Attitude(Pose(sim))]));
    if (added.Http != 200) { Console.WriteLine($"MM-Add of the Vehicle Item: {added.Http} {added.Response.PaStatus?.Detail}"); return 1; }
    Console.WriteLine(personal ? $"{cav} placed {vehicle} in front of the {from}." : $"{cav} placed {vehicle} at the {(string)env["name"]!}.");
}

// ---- the vehicle moves the Vehicle Item: after each step of the vehicle, the latest pose goes to the M-Instance
// THE PASSENGER ON BOARD (2026-11-28, the author: "make my persona get in"): its Persona sits in the taxi, and this Process - with the Right its User gave it for the ride - moves the
// Persona with the taxi, at the seat, each time it moves the taxi.
var ride = new Ride();
// An announcement to the passenger on board: its words, and its speech when the TTS gives it. Returns how long the speech lasts, in seconds.
async Task<double> Announce(string text)
{
    if (ride.Riders.IsEmpty) return 0;
    var say = new JsonObject { ["Say"] = text };
    if (await Task.Run(() => Announcement(root, text)) is { } pcm) say["Speech"] = Convert.ToBase64String(pcm);
    foreach (var to in ride.Riders.Keys) Console.WriteLine($"  announced to {to}: '{text}' ({await ride.Tell(process, to, (JsonObject)say.DeepClone())})");
    return say["Speech"] is { } speech ? Convert.FromBase64String((string)speech!).Length / 32000.0 : 0;      // 16 kHz, 16-bit mono
}
(double X, double Y, double Yaw) SeatOf((double X, double Y, double Yaw) taxi, Rider rider) { var s = Taxis.Beside(taxi.X, taxi.Y, taxi.Yaw, rider.Seat); return (s.X, s.Y, taxi.Yaw); }
var moving = new CancellationTokenSource();
// A TAXI PULLS OUT ONLY WHERE THE ROAD IS FREE (RULES.md W59, 2026-12-31): it waits at its bay with its passengers, and is put on the road at the first place of its drive where nobody and nothing is, asked
// of MMM Geometry when it sets off. After 40 m with no free place it is put where the drive is, and it is said.
var takenSaid = false;
async Task<bool> RoadFree((double X, double Y, double Yaw)? at)
{
    if (at is not { } p) return false;
    var said = await SpatialServices.AskForAsync(process, FormattableString.Invariant($"clear {p.X:0.##} {p.Y:0.##} {p.Yaw:0.##} {vehicle}"));
    if ((bool?)said?["Clear"] == true) { if (takenSaid) Console.WriteLine($"{vehicle} pulls out where the road is free."); return true; }
    if (said is null) { Console.WriteLine("MMM Geometry does not say whether the road is free: the taxi pulls out."); return true; }
    if (!takenSaid) { takenSaid = true; Console.WriteLine($"The road before {vehicle} is taken: it waits at its bay."); }
    double gone; lock (sim) gone = sim.EgoS - startedAt;
    if (gone > 40) { Console.WriteLine("No free place along 40 m of road: the taxi pulls out where the drive is."); return true; }
    return false;
}
// A CAV IS NOWHERE BUT ON A ROAD (2027-01-01: one that had lost its Route drove over the stage of the Square and into the Apartment): every place it is to be put in the city is looked at first. Farther than
// RoadSide metres from the middle of every road, or Leap metres from where it was a step before, it is not put there: it stays where it was, and the drive ends.
const double RoadSide = 6, Leap = 15; var lostTheRoad = false;
double FromTheRoad(double x, double y) => map.Segments.Min(g =>
{
    var (a, z) = (map.Point(g.From), map.Point(g.To)); var (dx, dy) = (z.East - a.East, z.North - a.North); var l2 = dx * dx + dy * dy;
    var f = l2 <= 0 ? 0 : Math.Clamp(((x - a.East) * dx + (y - a.North) * dy) / l2, 0, 1);
    return Math.Sqrt(Math.Pow(x - a.East - f * dx, 2) + Math.Pow(y - a.North - f * dy, 2));
});
void KeepToTheRoad((double X, double Y, double Yaw) p)
{
    if (lostTheRoad) return;
    var leap = latest is { } was ? Math.Sqrt(Math.Pow(p.X - was.X, 2) + Math.Pow(p.Y - was.Y, 2)) : 0;
    if (LocOf(p) == square && test is null && (FromTheRoad(p.X, p.Y) is > RoadSide || leap > Leap))
    {
        lostTheRoad = true; ride.HaltNow = true;
        Console.WriteLine($"OFF THE ROAD: {vehicle} would be at {p.X:0.0},{p.Y:0.0}, {FromTheRoad(p.X, p.Y):0.0} m from the nearest road and {leap:0.0} m from where it was: it is not put there, and the drive ends.");
        _ = Announce("I have lost the road, so I have stopped here. Tell me again where to go.");
        return;
    }
    latest = p;
}
// Turned round where it stands, to the left, in about three seconds: to where the simulation has it, which faces the other way.
async Task TurnRound((double X, double Y, double Yaw) was)
{
    const int Steps = 15;
    for (var k = 1; k <= Steps; k++)
    {
        var end = latest ?? Pose(sim); var f = (double)k / Steps; var turn = ((end.Yaw - was.Yaw) % 360 + 360) % 360;
        var step = k == Steps ? end : (X: was.X + (end.X - was.X) * f, Y: was.Y + (end.Y - was.Y) * f, Yaw: (was.Yaw + turn * f + 540) % 360 - 180);
        var r = await process.PerformAsync("MM-Move", Uc2.C(vehicle, from: loc, to: LocOf(step), with: Attitude(step)));
        if (r.Http != 200) { Console.WriteLine($"{vehicle} could not turn round: {r.Http} {r.Response.PaStatus?.Detail}"); return; }
        loc = LocOf(step);
        foreach (var rider in ride.Riders.Values)
        {
            var seat = SeatOf(step, rider); var into = LocOf(seat);
            var m = await process.PerformAsync("MM-Move", Uc2.C(rider.Persona, from: rider.Loc, to: into, with: Attitude(seat, rider.Persona + "-ride")));
            if (m.Http == 200) rider.Loc = into; else Console.WriteLine($"{rider.Persona} could not be turned with the car: {m.Http} {m.Response.PaStatus?.Detail}");
        }
        await Task.Delay(150);
    }
    Console.WriteLine($"The street ahead ends: {vehicle} turned round where it stood{(ride.Riders.IsEmpty ? "" : $", with {string.Join(" and ", ride.Riders.Values.Select(x => x.Persona))}")}.");
}
var mover = Task.Run(async () =>
{
    var departed = false;
    var shut = false;
    (double X, double Y, double Yaw)? sent = null;
    while (!moving.IsCancellationRequested)
    {
        var p = latest;
        // NO CAV DRIVES WITH A DOOR OPEN (2026-12-30: it left by itself with the door its owner had got off by still open): every time it sets off, carrying or not, its door is shut
        double v; lock (sim) v = sim.EgoSpeed;
        if (v < 0.05) shut = false;
        else if (v > 0.3 && !shut) { shut = true; await process.PerformAsync("Property Change", Uc2.C(vehicle, with: [Taxis.OpenState(vehicle, "Closed")])); }
        // a taxi with a human passenger moves once the passenger is on board and the vehicle sets off (2026-11-29, N-52: at "aboard" it jumped from its bay to where the
        // drive starts while the passenger was still saying where to go)
        if (!departed && ridden && ride.Boarded) { lock (sim) departed = sim.EgoSpeed > 0.3; if (departed && asTaxi) departed = await RoadFree(p); }
        // THE TURN WHERE THE STREET ENDS (2027-01-01): with whoever is on board - so once the passengers are, and have let the CAV move them; at the program's start the owner was left beside the car it sat in
        if (turnedFrom is { } was && p is not null)
        {
            if (ridden && !ride.Boarded) { await Task.Delay(100); continue; }
            if (!ride.Riders.IsEmpty) await Task.Delay(1500);      // on its seat first
            turnedFrom = null; await TurnRound(was); sent = null;
            continue;
        }
        if (p is { } pose && pose != sent && !(ridden && (!ride.Boarded || !departed)))
        {
            var there = LocOf(pose);
            var r = await process.PerformAsync("MM-Move", Uc2.C(vehicle, from: loc, to: there, with: Attitude(pose)));
            if (r.Http != 200) Console.WriteLine($"MM-Move: {r.Http} {r.Response.PaStatus?.Detail}");
            else if (there != loc) { Console.WriteLine($"{vehicle}: from the M-Location {loc} to {there}."); loc = there; }
            if (r.Http == 200)
                foreach (var rider in ride.Riders.Values)
                {
                    var seat = SeatOf(pose, rider); var into = LocOf(seat);
                    var c = await process.PerformAsync("MM-Move", Uc2.C(rider.Persona, from: rider.Loc, to: into, with: Attitude(seat, rider.Persona + "-ride")));
                    if (c.Http == 200) rider.Loc = into; else Console.WriteLine($"MM-Move of {rider.Persona} with the taxi: {c.Http} {c.Response.PaStatus?.Detail}");
                }
            sent = pose;
        }
        await Task.Delay(100);
    }
});
// ---- THE TRAFFIC LIGHTS ON THE ROUTE (2026-11-29, the author: "it crossed a street with a red light"): each junction of the Proving Ground with lights (world.json "signals",
// one Item for each direction, Signal Red/Amber/Green, changed by the Proving Ground Service) that the Route goes through; the light the vehicle faces is the one of the direction
// it comes from (north-south or east-west), its stop line StopBack metres before the middle of the junction. While that light is red - or amber with room to stop - the stop line is
// across the vehicle's lane (Simulation.StopLines): the camera sees it and the CAV stops there; green, it goes on.
const double StopBack = 9, Hard = 5, AmberGo = 2.0;          // Hard: the braking (m/s2) a stop at a light may ask for; AmberGo: the seconds of the clock in which it may still cross on amber
List<(string Signal, double S)> StopsOnRoute()
{
var stops = new List<(string Signal, double S)>();
foreach (var sig in env["signals"]!.AsArray().OfType<JsonObject>())
{
    var j = sig["junction"]!.AsArray(); var (jx, jy) = ((double)j[0]!, (double)j[1]!);
    var ns = ((string)sig["id"]!).EndsWith("-NS", StringComparison.Ordinal);
    double? best = null; var bestD = 6.0;
    for (var s = 0.0; s <= sim.Path.Length; s += 0.5)
    {
        var (e, n, h, _) = sim.Path.At(s);
        var d = Math.Sqrt((e - jx) * (e - jx) + (n - jy) * (n - jy));
        if (d < bestD) { bestD = d; best = s; }
        else if (best is { } b && s > b + 20)
        {
            var heading = sim.Path.At(Math.Max(0, b - StopBack)).Heading;                       // the direction it comes from: north-south when it heads mostly along y
            if (Math.Abs(Math.Sin(heading)) > Math.Abs(Math.Cos(heading)) == ns && b - StopBack > 0) stops.Add(((string)sig["id"]!, b - StopBack));
            best = null; bestD = 6.0;
        }
    }
    if (best is { } last && Math.Abs(Math.Sin(sim.Path.At(Math.Max(0, last - StopBack)).Heading)) > Math.Abs(Math.Cos(sim.Path.At(Math.Max(0, last - StopBack)).Heading)) == ns && last - StopBack > 0)
        stops.Add(((string)sig["id"]!, last - StopBack));
}
Console.WriteLine($"Traffic lights on the Route: {(stops.Count == 0 ? "none" : string.Join(", ", stops.OrderBy(x => x.S).Select(x => $"{x.Signal} at {x.S:0} m")))}.");
return stops;
}
var stops = StopsOnRoute();
// SOMEBODY IN THE ROAD (2026-12-31: a taxi drove through a person): twice a second, on the way, the CAV asks MMM Geometry who or what is on the next Look metres of its lane - cars too: one whose program
// has ended tells the others nothing - and is shown it as it is shown a red light: a line it stops at, which goes when they go.
const string InTheRoad = "in-the-road"; const double Look = 50;
// WHERE THERE ARE NO LIGHTS, WHO GOES FIRST (2027-01-01, GiveWay.cs): the junctions of the city on the way, each with the lanes whose cars go before this CAV and a line StopBack metres before its middle.
// On the way to the line the CAV asks MMM Geometry who is in those lanes, and holds at the line while somebody comes. One that has not moved for StandsFor seconds is not coming.
const string GivesWay = "give-way@"; const double StandsFor = 4;
object? junctionsOf = null; List<(double Line, string Place, IReadOnlyList<GiveWay.Lane> Lanes)> junctions = [];
List<(double Line, string Place, IReadOnlyList<GiveWay.Lane> Lanes)> JunctionsOnRoute()
{
    var found = new List<(double, string, IReadOnlyList<GiveWay.Lane>)>();
    var lit = env["signals"]!.AsArray().Select(g => ((double)g!["junction"]![0]!, (double)g["junction"]![1]!)).ToList();
    foreach (var w in map.WayPoints)
    {
        if (LocOf((w.East, w.North, 0)) != square || lit.Any(l => Math.Abs(l.Item1 - w.East) < 1 && Math.Abs(l.Item2 - w.North) < 1)) continue;
        double? best = null; var near = 6.0;
        for (var s = 0.0; s <= sim.Path.Length; s += 0.5) { var (e, n, _, _) = sim.Path.At(s); var d = Math.Sqrt((e - w.East) * (e - w.East) + (n - w.North) * (n - w.North)); if (d < near) (near, best) = (d, s); }
        if (best is not { } at || at - StopBack <= 0 || at + 12 > sim.Path.Length) continue;
        if (GiveWay.Lanes(map, w.Id, sim.Path.At(Math.Max(0, at - 14)).Heading, sim.Path.At(at + 12).Heading) is { Count: > 0 } lanes) found.Add((at - StopBack, w.Name ?? w.Id, lanes));
    }
    return found.OrderBy(f => f.Item1).ToList();
}
var coming = new Dictionary<string, (double At, long Since)>();      // in each lane looked along: where the nearest car was, and since when it is there
async Task LetThemGoFirst()
{
    double front, speed; (double Line, string Place, IReadOnlyList<GiveWay.Lane> Lanes) next;
    lock (sim)
    {
        if (!ReferenceEquals(junctionsOf, sim.Path)) { junctionsOf = sim.Path; junctions = JunctionsOnRoute(); foreach (var k in sim.StopLines.Keys) if (k.StartsWith(GivesWay, StringComparison.Ordinal)) sim.StopLines.TryRemove(k, out _); }
        (front, speed) = (sim.EgoS + Simulation.VehicleLength / 2, sim.EgoSpeed);
        foreach (var passed in junctions.Where(j => j.Line < front - 1)) sim.StopLines.TryRemove($"{GivesWay}{passed.Line:0}", out _);
        next = junctions.FirstOrDefault(j => j.Line >= front - 1);
    }
    if (next.Lanes is null || next.Line - front > 60) return;
    var key = $"{GivesWay}{next.Line:0}"; var held = sim.StopLines.ContainsKey(key);
    if (!held && speed * speed / (2 * Hard) > next.Line - front + 1) return;      // too near to stop: it goes on
    string? who = null;
    foreach (var lane in next.Lanes)
    {
        var said = await SpatialServices.AskForAsync(process, FormattableString.Invariant($"way {vehicle} {lane.Near.East:0.#} {lane.Near.North:0.#} {lane.Far.East:0.#} {lane.Far.North:0.#}"));
        var name = key + lane.Why;
        if ((double?)said?["At"] is not { } at) { coming.Remove(name); continue; }
        if (!coming.TryGetValue(name, out var was) || Math.Abs(was.At - at) > 1) coming[name] = was = (at, Environment.TickCount64);
        if (Environment.TickCount64 - was.Since < StandsFor * 1000) who ??= $"{lane.Why}, {at:0} m";
    }
    if (who is not null) { if (!held) Console.WriteLine($"  {next.Place}: a car comes {who}: it goes first"); sim.StopLines[key] = next.Line; }
    else if (sim.StopLines.TryRemove(key, out _)) Console.WriteLine($"  {next.Place}: nobody comes: go");
}
var watching = Task.Run(async () =>
{
    while (!moving.IsCancellationRequested)
    {
        try
        {
            double front = 0; List<(double X, double Y)>? way = null;
            lock (sim)
                if (sim.EgoSpeed > 0.05 || sim.StopLines.ContainsKey(InTheRoad) || sim.EgoS > startedAt + 0.5)
                {
                    front = sim.EgoS + Simulation.VehicleLength / 2; way = [];
                    for (var s = front; s <= Math.Min(front + Look, sim.Path.Length); s += 5) { var (e, n, h, _) = sim.Path.At(s); way.Add((e + Math.Sin(h) * RoadMap.LaneWidth / 2, n - Math.Cos(h) * RoadMap.LaneWidth / 2)); }
                }
            if (way is { Count: >= 2 } && await SpatialServices.AskForAsync(process, $"way {vehicle} " + string.Join(' ', way.Select(w => FormattableString.Invariant($"{w.X:0.#} {w.Y:0.#}")))) is { } said)
            {
                if ((double?)said["At"] is { } at)
                {
                    lock (sim) sim.StopLines[InTheRoad] = front + at - 1;
                    if (!inTheRoad) Console.WriteLine($"  somebody or something is on the road, {at:0} m ahead: stop"); inTheRoad = true;
                }
                else if (sim.StopLines.TryRemove(InTheRoad, out _) || inTheRoad) { Console.WriteLine("  the road ahead is free again: go"); inTheRoad = false; }
            }
            if (way is not null) await LetThemGoFirst();
        }
        catch (Exception e) when (e is not OperationCanceledException) { Console.WriteLine($"Who is on the road could not be asked: {e.Message}"); await Task.Delay(1000); }
        await Task.Delay(250);
    }
});
// WHAT HOLDS THE CAV ON ITS LEG (2026-12-31, Trajectory.cs): a red light of its Route, an order to stop, or whoever is really within Look metres of the road ahead - asked of MMM Geometry, which says
// whether a car can stand at each point of it. Where there is none of these, what the CAV believes to be there is not: the lines it stopped at are taken away, and for a few seconds its driving leaves
// out the objects on the stretch found empty.
const double LookAhead = 16;
(double East, double North)[] empty = []; var emptyUntil = 0L;
Mpai.Cav.Ams.FullEnvironmentDescription.NotThere = (x, y) => Environment.TickCount64 < Volatile.Read(ref emptyUntil) && empty.Any(e => Math.Sqrt((e.East - x) * (e.East - x) + (e.North - y) * (e.North - y)) < 2.5)
    && !sim.StopLines.Values.Any(s => sim.Path.At(s) is var at && Math.Sqrt((x - at.East) * (x - at.East) + (y - at.North) * (y - at.North)) < 8);      // but not a line that is there: a light turned red meanwhile
async Task<(string What, bool There)> WhatHolds()
{
    double ego; List<(string Key, double Ahead)> lines; (double X, double Y, double Yaw)[] road;
    lock (sim)
    {
        ego = sim.EgoS; lines = sim.StopLines.Select(l => (l.Key, l.Value - ego - Simulation.VehicleLength / 2)).Where(l => l.Item2 is > -3 and < 20).OrderBy(l => l.Item2).ToList();
        road = Enumerable.Range(1, (int)(LookAhead / 2)).Select(k => ego + 2 * k).Where(s => s <= sim.Path.Length).Select(s =>
        {
            var (e, n, h, _) = sim.Path.At(s); var yaw = (h * 180 / Math.PI - 90 + 540) % 360 - 180;
            return (e + Math.Sin(h) * RoadMap.LaneWidth / 2, n - Math.Cos(h) * RoadMap.LaneWidth / 2, yaw);      // the lane on the right, as Pose has it
        }).ToArray();
    }
    if (lines.FirstOrDefault(l => stops.Any(st => $"{st.Signal}@{st.S:0}" == l.Key)) is { Key: not null } light) return ($"the red light {light.Key[..light.Key.IndexOf('@')]}", true);
    if (ride.StopAsked || lines.Any(l => l.Key == "passenger-stop")) return ("an order to stop", true);
    if (lines.Any(l => l.Key.StartsWith(GivesWay, StringComparison.Ordinal))) return ("a car that goes first at the junction", true);
    if (sim.StopLines.ContainsKey(InTheRoad)) return ("somebody or something on its road", true);
    foreach (var (x, y, yaw) in road)
    {
        var said = await SpatialServices.AskForAsync(process, FormattableString.Invariant($"clear {x:0.##} {y:0.##} {yaw:0.##} {vehicle}"));
        if (said is null) return ("something: MMM Geometry does not say what", true);
        if ((bool?)said["Clear"] != true) return ("somebody or something on its road", true);
    }
    foreach (var l in lines) sim.StopLines.TryRemove(l.Key, out _);
    empty = road.Select(p => (p.X, p.Y)).ToArray(); Volatile.Write(ref emptyUntil, Environment.TickCount64 + 6000);
    return (lines.Count > 0 ? $"a line left there ({lines[0].Key})" : "something its sensing believes to be there", false);
}
// THE MMM'S RED LIGHTS STAY IN THE MMM (2026-12-30: CAV-TEC does not support red lights): a red light is a car standing at its line to the CAV's sensing; it is not told to the other CAVs.
var lightsAt = new System.Collections.Concurrent.ConcurrentDictionary<string, long>();      // a line, and when it last held the CAV (the sensing keeps it a little longer)
Mpai.Cav.Ams.FullEnvironmentDescription.NotARoadUser = (x, y) =>
{
    var now = Environment.TickCount64;
    foreach (var key in sim.StopLines.Keys) lightsAt[key] = now;
    // nor is the line it holds at to let another go first
    if (lightsAt.Any(l => now - l.Value < 3000 && l.Key.StartsWith(GivesWay, StringComparison.Ordinal) && sim.Path.At(double.Parse(l.Key[GivesWay.Length..], CultureInfo.InvariantCulture)) is var line
        && Math.Sqrt((x - line.East) * (x - line.East) + (y - line.North) * (y - line.North)) < 8)) return true;
    return lightsAt.Any(l => now - l.Value < 3000 && stops.Any(st => $"{st.Signal}@{st.S:0}" == l.Key
        && sim.Path.At(st.S) is var at && Math.Sqrt((x - at.East) * (x - at.East) + (y - at.North) * (y - at.North)) < 8));
};

// ---- the conditions of the Proving Ground, read from the M-Instance every half second: the grip of the road and the weather the vehicle's sensors report, and its traffic lights
var reading = Task.Run(async () =>
{
    string? told = null;
    var shown = new Dictionary<string, string>();
    var halted = new HashSet<string>(); var stood = new HashSet<string>(); var greenTold = new HashSet<string>();   // the lights it said it stops at, stood still at, and set off from
    var holding = new HashSet<string>(); var committed = new HashSet<string>();      // the lights it stops for until green; those it goes through on amber or red
    var pace = 0.0; var clock = System.Diagnostics.Stopwatch.StartNew(); double? lastS = null; var lastT = 0.0;   // metres of the Route per second of the clock
    double? lastHeading = null; var lastSimT = 0.0;
    while (!moving.IsCancellationRequested)
    {
        { double egoNow; lock (sim) egoNow = sim.EgoS; var t = clock.Elapsed.TotalSeconds;
          if (lastS is { } ls && t - lastT > 0.2) pace = 0.6 * pace + 0.4 * Math.Max(0, egoNow - ls) / (t - lastT);
          lastS = egoNow; lastT = t; }
        var r = await process.PerformAsync("MM-Capture", Uc2.C(at: ProvingGround.ID, with: new JsonObject
        {
            ["Header"] = "OSD-OPV-V1.5", ["PointOfViewID"] = $"POV-{cav}", ["CartPosition"] = new JsonArray(0.0, 0.0, 1.2), ["Orientation"] = new JsonArray(0.0, 0.0, 0.0)
        }));
        var place = (r.Response.Complements?.With?[0]?["ItemValueOrRef"]?[0]?["Things"] as JsonArray)?.OfType<JsonObject>().FirstOrDefault(t => (string?)t["ID"] == ProvingGround.ID)?["Properties"];
        if (place is not null)
        {
            var friction = place["Friction"]?.GetValue<double>() ?? Simulation.DryFriction;
            var weather = (string?)place["Weather"] ?? "Clear";
            lock (sim)
            {
                sim.Surface = [(0, double.MaxValue, friction)];
                sim.Weather = weather switch { "Snow" => (-3, 4), "Rain" => (7, 0), "Fog" => (9, 0), _ => (15, 0) };
            }
            var now = $"{weather}, grip {friction:0.00}";
            if (now != told) Console.WriteLine($"The Proving Ground: {now}."); told = now;
        }
        var things = (r.Response.Complements?.With?[0]?["ItemValueOrRef"]?[0]?["Things"] as JsonArray)?.OfType<JsonObject>().ToList() ?? [];
        // THE LIGHTS OF A ROUTE NOT TAKEN HOLD NOBODY (2026-12-31): when the Route changed while a light of the old one was red, its stop line stayed, at the same distance along the new Route, and
        // nothing took it away: the CAV stood before it for good (to the Park, since 2026-11-29: "stands 14-15 m before J3").
        var lights = stops;
        foreach (var key in sim.StopLines.Keys)
            if (key.StartsWith("Signal-", StringComparison.Ordinal) && !lights.Any(l => $"{l.Signal}@{l.S:0}" == key) && sim.StopLines.TryRemove(key, out _)) { Console.WriteLine($"  {key}: not on this Route, its line is taken away"); holding.Remove(key); committed.Remove(key); }
        foreach (var (signal, s) in lights)
        {
            var key = $"{signal}@{s:0}";
            var colour = (string?)things.FirstOrDefault(x => (string?)x["ID"] == signal)?["Properties"]?["Signal"] ?? "Green";
            double ego, speed; lock (sim) { ego = sim.EgoS; speed = sim.EgoSpeed; }
            var toLine = s - ego - Simulation.VehicleLength / 2;
            // THE LIGHTS CHANGE ON THE CLOCK, THE VEHICLE MOVES IN SIMULATED TIME (2026-11-29, N-52: amber at 30 m, 13.4 m/s - "room to stop" said go on - but the simulation ran at
            // about 0.4 of the clock: 6 s of the clock to the line, and the amber of 3 s was red 6 m before it). On amber it goes on only if the line is less than AmberGo seconds of
            // the clock away at the pace the vehicle has on the clock; otherwise it stops if it can (braking Hard). A red or amber it cannot stop for any more it goes through
            // (committed, no stop line, no "we stop"); a stop once decided is kept until green.
            if (colour == "Green") { holding.Remove(key); committed.Remove(key); }
            var canStop = toLine > speed * speed / (2 * Hard) + 1;
            var clockToLine = toLine / Math.Max(pace, 0.1);
            var stop = toLine > -1 && !committed.Contains(key) && colour is "Red" or "Amber" &&
                       (holding.Contains(key) || canStop && (colour == "Red" || clockToLine > AmberGo));
            if (!stop && toLine > -1 && colour is "Red" or "Amber") committed.Add(key);
            if (stop) { holding.Add(key); sim.StopLines[key] = s; } else sim.StopLines.TryRemove(key, out _);
            var state = toLine < -1 ? "passed" : stop ? "stop" : "go";
            // WHAT IS SAID IS WHAT THE VEHICLE DOES (2026-11-29, N-52: at a light it waited at, the CAV said "Green light: off we go." at each green and "The light is turning red"
            // at each amber while it stood still at the line): "we stop" is said once while it is moving towards the line, "off we go" once it moves again after a stop
            if (shown.GetValueOrDefault(key) != state && toLine < 120)
            {
                Console.WriteLine($"  {signal} {colour}, {toLine:0} m ahead: {state} ({speed:0.0} m/s, {pace:0.0} m/s of the clock)");
                shown[key] = state;
            }
            if (state == "stop" && toLine < 60 && halted.Add(key)) _ = Announce(colour == "Red" ? "Red light ahead: we stop at the line." : "The light is turning red: we stop at the line.");
            if (halted.Contains(key) && speed < 0.3 && toLine > -1 && toLine < 15) stood.Add(key);      // stood at this light's line, not at another one further on
            // what the test finds at this light: where the vehicle stood still once it had to stop (before the line: positive), or that it crossed the line on red
            if (record is not null && holding.Contains(key))
            {
                if (speed < 0.3 && toLine > -10 && toLine < 40) record.Stood(key, signal, toLine);      // a CAV that keeps its distance on ice stops further back (Beta: 18 m)
                else if (toLine < -1 && colour == "Red") record.CrossedOnRed(key, signal);
            }
            if (stood.Contains(key) && state != "stop" && speed > 1.0 && greenTold.Add(key)) _ = Announce("Green light: off we go.");
        }
        // the sideways acceleration (speed times the rate of turn), from the vehicle's heading on the simulation's clock
        if (record is not null)
        {
            double h, st, v; lock (sim) { h = sim.Mechanics!.Heading; st = sim.Time; v = sim.EgoSpeed; }
            if (lastHeading is { } lh && st - lastSimT > 0.05)
                record.MaxLateral = Math.Max(record.MaxLateral, Math.Abs(v * Math.IEEERemainder(h - lh, 2 * Math.PI) / (st - lastSimT)));
            lastHeading = h; lastSimT = st;
        }
        await Task.Delay(500);
    }
});

// ---- the moment the taxi sets off with the passenger on board: said by the CAV itself (N-70, 2026-12-04). Its Route Selection Planning gives its Domain Knowledge again at each
// change - the Route Executing, Arrived - and Entity Dialogue Processing says what is new, unasked. This program no longer says "We are on our way" or "We have arrived".

// ---- the CAV: the workflow over its Module, the devices of its User Agent
var all = JsonNode.Parse(File.ReadAllText(Path.Combine(root, "AIMs", "aim-settings.json")))!.AsObject();
all[MasProvider.Msa] = new JsonObject { ["InitialHeading"] = (sim.Path.At(0).Heading * 180 / Math.PI).ToString(CultureInfo.InvariantCulture) };
// THE STOP LINE OF A RED LIGHT, ONCE GREEN (2026-11-29): the CAV's perception keeps an object it can no longer see close ahead in its lane (a detector loses a vehicle a few
// metres ahead), by default until the CAV reaches it - so the line of a light that turned green stayed "ahead" about 200 s. In this world the line is drawn so that it is seen
// up to the line (CameraRenderer.StopLine) and there are no other vehicles: an unseen object close ahead is kept 2 s.
all[EssProvider.Bed] = all[EssProvider.Bed] is JsonObject bed ? bed : new JsonObject();
all[EssProvider.Bed]!["KeepFor"] = "2000";
// EVERY CAV TELLS THE OTHERS WHERE IT IS AND WHERE IT IS GOING (2026-12-30; W55: the personal, the taxi, the test and the city CAVs alike)
all["1CAV-FED-V2.0-I01"] = new JsonObject { ["CAVID"] = cav, ["RemoteClock"] = "Receipt", ["KeepRight"] = "true", ["MaxAge"] = "3000" };
if (profileName.Length > 0) { all[AmsProvider.Msp] = Ground.Profile(profileName).Msp.DeepClone(); Console.WriteLine($"{cav}: Motion Selection Planning {all[AmsProvider.Msp]!.ToJsonString()}"); }
// the grip of the test (ice): set on the Proving Ground for the drive (the CAV's User has the Right to change its conditions), and set back after it
double? gripBefore = null;
if (test?.Friction is { } grip)
{
    gripBefore = await GroundFriction();
    var set = await process.PerformAsync("Property Change", Uc2.C(ProvingGround.ID, with: [Property(ProvingGround.ID, "Friction", grip)]));
    Console.WriteLine($"The grip of the Proving Ground set to {grip} for the test: {set.Http}.");
}
// WHAT CAVs THAT WERE ENDED BY FORCE LEFT BEHIND (2027-01-02: 44 GB on Thalia): a CAV deletes its own files when it ends, but not when its program is stopped with the MMM. Each CAV that starts deletes
// those nobody has written for a day; a day, so that a ride can still be looked into.
_ = Task.Run(() =>
{
    try
    {
        foreach (var old in new DirectoryInfo(Path.GetTempPath()).EnumerateFileSystemInfos("mpai-cav-mmm-*").Where(f => f.LastWriteTimeUtc < DateTime.UtcNow.AddDays(-1)).ToList())
            try { if (old is DirectoryInfo folder) folder.Delete(true); else old.Delete(); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }
    catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
});
var settings = Path.Combine(Path.GetTempPath(), "mpai-cav-mmm-" + Guid.NewGuid().ToString("N") + ".json");
var storage = Path.Combine(Path.GetTempPath(), "mpai-cav-mmm-" + Guid.NewGuid().ToString("N"));
File.WriteAllText(settings, all.ToJsonString());
const string voice = "en_GB-alan-medium";
try
{
    // The passenger asks, and agrees to whatever the CAV answers first; the drive ends on arrival.
    PassengerLine[] lines = listen || city ? [] : [new(null, $"Please take me to the {to}.", After: 3), new("", "Yes, let's go.")];
    using var cabin = new CavWorld(sim, lines, text => Passenger(root, text, voice),
                                   AvatarUtterance.AvatarDatum("cav-avatar.glb"), maxSteps: listen ? 1_000_000 : 3000, endCue: null, decisionTimeout: listen ? TimeSpan.FromMinutes(30) : null) { Stepped = s => KeepToTheRoad(Pose(s)), AtRest = listen ? s => ride.StopAsked || s.Path.Length - s.EgoS <= 15 || s.EgoS < 0.5 && s.StopLines.Keys.All(k => k == "passenger-stop") : null };
    using var api = new ControllerApi(Path.Combine(root, "AIMs", "AMDs"), settings, store => city ? new CompositeProvider(new AmsProvider(), new MasProvider())
                                                                                       : new CompositeProvider(new EssProvider(root), new AmsProvider(), new MasProvider(), new HciProvider(store, root)));
    var devices = new DeviceRegistry()
        .RegisterDevice("Vehicle", cabin.Vehicle).RegisterDevice("Cabin", cabin.Cabin).RegisterDevice("Hearing", cabin.Hearing)
        .RegisterDevice("Map", cabin.Map).RegisterDevice("PointOfView", cabin.PointOfView).RegisterDevice("Journal", cabin.Journal)
        .RegisterAcquire("OSD-BTO-V1.5", (bool _, string? _) => Task.FromResult<string?>(MpaiJson.ToJson(BasicTextObject.FromText(storage))));
    // A CAV OF THE CITY, WITH NO PASSENGER, IS ITS AMS AND MAS ONLY (2026-12-30): City.orch and its devices
    if (city)
    {
        var own = new Mpai.Cav.Mmm.CityDevices(cabin, sim, Place(to), map.Id);
        devices.RegisterDevice("Vehicle", own.Vehicle).RegisterDevice("Position", own.Position).RegisterDevice("TaxiCo", own.TaxiCo);
    }
    var moduleStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);      // the Module's start loads the models
    var interpreter = new WorkflowInterpreter(api.Async(), devices, line => { Console.WriteLine("  " + line); if (line.StartsWith("[C] started ", StringComparison.Ordinal)) moduleStarted.TrySetResult(); });
    // THE HCI AS AN A-USER (2026-12-18): what the passenger on board writes that the ontology (AUTO) knows as an order - "I want to get out" - is the A-User's; it says it back and, on the yes, the CAV
    // stops (a stop line ahead, which its perception obeys: as at a red light) and opens the door. Anything else is answered by the dialogue of the CAV, as before.
    // What the passenger writes to halt the drive or to go on: what the CAV answers, or null when the words are not that. "stop" ends the trip where the car stands; "pause" waits.
    string? Obey(string words)
    {
        cabin.Wake();
        if (ThereAlready(words) is { } there) return $"We are already at the {there}.";
        var m = System.Text.RegularExpressions.Regex.Match(words.Trim().TrimEnd('.', '!'), @"^(?:(?:cav|taxi)\s*[,:]?\s+)?(?:please\s+)?(?:(stop(?: the ride| the car| here)?)|(pause(?: the ride)?|wait)|(carry on|go on|continue|resume))$", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        if (!m.Success) return null;
        lock (sim)
        {
            if (m.Groups[3].Success) { ride.StopAsked = false; sim.StopLines.Remove("passenger-stop", out _); return "We go on."; }
            if (m.Groups[1].Success) ride.StopAsked = true;      // the door opens where the car stands
            sim.StopLines["passenger-stop"] = sim.EgoS + sim.EgoSpeed * sim.EgoSpeed / (2 * Hard) + 3;
        }
        return m.Groups[1].Success ? "I am stopping, and the trip ends there." : "I am stopping. Say carry on to go on.";
    }
    async Task<bool> StopTheCav()
    {
        double s0, v0; lock (sim) { s0 = sim.EgoS; v0 = sim.EgoSpeed; }
        if (v0 < 0.2) return true;
        ride.StopAsked = true;
        sim.StopLines["passenger-stop"] = s0 + v0 * v0 / (2 * Hard) + 3;
        for (var i = 0; i < 50; i++) { await Task.Delay(200); lock (sim) v0 = sim.EgoSpeed; if (v0 < 0.2) return true; }
        // A PASSENGER'S STOP ALWAYS STOPS (2026-12-29, "get me out - let off" twice and the car went on): not stopped in 10 s, the drive is ended where the car is
        Console.WriteLine("The CAV did not stop at the stop line: the drive is ended where it is.");
        ride.HaltNow = true;
        return true;
    }
    CavHciAUser? hci = null;
    // OFF UNLESS ASKED (2026-12-18): started inside this program it kept ~20 threads at full speed on the server (the load of the whole machine); set CAV_HCI_AUSER=1 to start it, until the cause is found
    if (listen && Environment.GetEnvironmentVariable("CAV_HCI_AUSER") == "1")
    {
        try
        {
            hci = new CavHciAUser(root, world, process, vehicle, new OllamaModel(Environment.GetEnvironmentVariable("PGM_LLM_MODEL") is { Length: > 0 } llm ? llm : "llama3.2:3b"), StopTheCav,
                () => { lock (sim) return sim.EgoSpeed >= 0.2; }, async words => { foreach (var to in ride.Riders.Keys) await ride.Tell(process, to, new JsonObject { ["Say"] = words }); });
            hci.Start();
        }
        catch (Exception e) { Console.WriteLine($"The HCI A-User did not start ({e.Message}): the dialogue of the CAV answers alone."); hci = null; }
    }
// Who the world says is on board when this program starts: taken as it is. One recorded that has since got out stands away from the car, and is not taken.
async Task TakeWhoIsOnBoard()
{
    var here = await VehicleNow() ?? latest ?? Pose(sim);
    if ((string?)(await SpatialServices.AskForAsync(process, "state " + vehicle))?["Properties"]?["Passengers"] is not { Length: > 0 } kept) return;
    foreach (var one in (JsonNode.Parse(kept) as JsonArray ?? []).OfType<JsonObject>())
    {
        var (user, persona) = ((string?)one["User"], (string?)one["Persona"]);
        if (user is null || persona is null || one["Seat"] is not JsonArray { Count: 2 } s) continue;
        if (await PovAsync(persona) is not { } at || at.From(here.X, here.Y) > 1.2) continue;
        ride.Board(user, new Rider(persona, at.In ?? LocOf(here), ((double)s[0]!, (double)s[1]!)));
        Console.WriteLine($"  {persona} is on board, as the world has it");
    }
}
    if (listen) await TakeWhoIsOnBoard();
    // LET ME OFF IS AN ORDER (2026-12-27, the user: "I said let me off. i assume that i should be out of the cav"): the car stops, the door opens, the passenger is set down beside it
    async Task LetOff(string user)
    {
        if (!ride.Riders.TryGetValue(user, out var rider)) return;
        if (!await StopTheCav()) { await ride.Tell(process, user, new JsonObject { ["Say"] = "I cannot stop here." }); return; }
        await process.PerformAsync("Property Change", Uc2.C(vehicle, with: [Taxis.OpenState(vehicle, "Open")]));
        var here = await VehicleNow() ?? latest ?? Pose(sim); var door = Taxis.Beside(here.X, here.Y, here.Yaw, Taxis.DoorOf(rider.Seat)); var spot = (door.X, door.Y, here.Yaw);
        ride.Riders.TryRemove(user, out _);            // no longer carried: the mover leaves it where it is put
        var r = await process.PerformAsync("MM-Move", Uc2.C(rider.Persona, from: rider.Loc, to: LocOf(spot), with: Attitude(spot, rider.Persona + "-off")));
        Console.WriteLine($"  {user} is let off: {rider.Persona} set down beside the door ({r.Http})");
        await ride.Keep(process, vehicle);
        await ride.Tell(process, user, new JsonObject { ["Say"] = "You are out of the car.", ["LetOff"] = true });
    }
    ride.PlaceIn = SaidPlace; ride.ThereAlready = ThereAlready;
    var talking = listen ? Task.Run(() => Dialogue(moduleStarted.Task, process, http, mmm, token, cabin, vehicle, ride, personal ? (async user => await OutsideCameraSees(user)) : null, async rider =>
    {   // the passenger on board is moved onto its seat by the CAV, under the Right its User gave it (2026-12-10)
        // where the vehicle IS (2026-12-12: from the start of the route it put Philip at the north end of Rank Street, behind the taxis): its Item, as the M-Instance has it
        var here = await VehicleNow() ?? latest ?? Pose(sim); var spot = SeatOf(here, rider);
        var r = await process.PerformAsync("MM-Move", Uc2.C(rider.Persona, from: rider.Loc, to: LocOf(spot), with: Attitude(spot, rider.Persona + "-seat")));
        if (r.Http == 200) rider.Loc = LocOf(spot);
        Console.WriteLine($"  {rider.Persona} moved onto its seat ({r.Http})");
    }, moving.Token, hci, async user => await OwnerAboard(user), LetOff, Obey)) : Task.CompletedTask;
    using var stop = new CancellationTokenSource();
    Console.CancelKeyPress += (_, e) => { e.Cancel = true; stop.Cancel(); };
    var run = Task.Run(() => interpreter.RunAsync(new WorkflowReader().Read(File.ReadAllText(Path.Combine(root, "Apps", "CAV", "CAO", city ? "City.orch" : "CAV.orch"))), stop.Token));
    _ = Task.Run(async () => { await moduleStarted.Task; await Mpai.Cav.Mmm.CavLinks.KeepAsync(api, interpreter.ModuleId, cav, stop.Token); });
    IReadOnlyList<RoadSegment>? followed = null; CancellationTokenSource? following = null;
    var carsSeen = DateTime.MinValue; DateTime? stopSince = null;
    var said = 0; var agreed = false; DateTime? standing = null; const double ArrivedWithin = 15;    // as CAV-RSP (AIMs\CAV\V2.0\Ams\RouteSelectionPlanning.cs)
    while (!cabin.Finished.IsCompleted && !run.IsCompleted && !stop.IsCancellationRequested)
    {
        // WHERE THE PASSENGER SAID TO GO (2026-11-29, N-52: "Please take me to the Park." - the CAV drove to the Park, but its simulation measured the drive along the Route to
        // the Roundabout, made from --to before anybody spoke: the lights were those of that Route and the taxi never "arrived"). A place of the map in what the passenger said,
        // other than where the simulation goes, while the taxi has not left: the Route from where it stands to that place, its lights, and the place in what is said.
        if (listen && cabin.Recognised.LastOrDefault(u => SaidPlace(u) is not null) is { } heard && SaidPlace(heard) is { } place && !string.Equals(place, to, StringComparison.OrdinalIgnoreCase))
        {
            double ego, speed; lock (sim) { ego = sim.EgoS; speed = sim.EgoSpeed; }
            // the Route as the CAV's Route Selection Planning makes it (Candidates): the segment the vehicle is on, then the fastest from its end - not the fastest from the
            // start, which may break a tie the other way (to the Park: via J2 and y=80, or via J5 and x=441, both 150 m; the simulation measured one, the CAV drove the other)
            var here = route[0];
            var other = map.RouteFrom(here, Place(place));      // never straight back along the road it is on, which no car can drive (2027-01-01)
            if (ego < startedAt + 1 && speed < 0.3 && other is not null)
            {
                lock (sim) sim.Reroute(other);
                route = other;
                to = place; stops = StopsOnRoute();
                Console.WriteLine($"The passenger said \"{heard}\": the Route is now from {from} to {to}, {other.Count} road segments, {sim.Path.Length:0} m.");
            }
        }
        // NOBODY ON BOARD TO SAY YES: once the CAV has proposed its Routes to the place it was sent to, the order to go is the yes
        if (ride.Alone is { } sender && !agreed && ride.Riders.IsEmpty && cabin.Said.Count > ride.SaidAtOrder) { agreed = true; cabin.Hear(sender, Passenger(Root(), "yes", "en_GB-alan-medium")); }
        // THE ROUTE THE CAV SELECTED (2026-11-29, N-52: to the Park there are two Routes of 150 m from the rank; the passenger's "yes" may select either): the Path of its Path
        // Selection Planning, in the AMS Data its Journal gives, goes through the way points of that Route - the simulation is measured along those, while the vehicle is near its start.
        if (listen && cabin.Decision?["Path"]?["Path"] is JsonArray along && along.Count >= 2 && !ride.StopAsked)
        {
            double ego; lock (sim) ego = sim.EgoS;
            var driven = ego < startedAt + 20 ? RouteAlong(along) : null;
            // NEVER A ROAD OTHER THAN THE ONE ANNOUNCED (2026-12-29, the taxi said MMM mall and drove to the Entrance Plaza): no match, no drive, and it says so
            if (ego < startedAt + 20 && driven is null)
            {
                Console.WriteLine("The Route the CAV selected is not joined by the road segments of the map: the CAV does not drive it.");
                // THE ROUTE REFUSED IS KEPT IN THE LOG (2026-12-30: "I cannot drive that route on my map" on the second Route, and nothing left to say why: the CAV's store goes with the drive)
                double speedThen; lock (sim) speedThen = sim.EgoSpeed;
                Console.WriteLine($"  from {route[0].From}, at {ego:0.0} m and {speedThen:0.0} m/s; its Path: {string.Join(" ", along.OfType<JsonObject>().Select(p => p["PointOfView"]?["CartPosition"] is JsonArray { Count: >= 2 } c ? $"{(double)c[0]!:0.#},{(double)c[1]!:0.#}" : "?"))}");
                ride.StopAsked = true;
                // a line the car can stop at, as for a passenger's order (2026-12-30: one 1 m ahead was driven past, and the car went all the way)
                lock (sim) sim.StopLines["passenger-stop"] = sim.EgoS + sim.EgoSpeed * sim.EgoSpeed / (2 * Hard) + 3;
                await Announce("I cannot drive that route on my map, so I am stopping here.");
            }
            if (driven is not null && !driven.SequenceEqual(route))
            {
                lock (sim) sim.Reroute(driven);
                route = driven; stops = StopsOnRoute();
                if (map.WayPoints.FirstOrDefault(w => w.Id == driven[^1].To)?.Name is { } named) to = named;
                Console.WriteLine($"The Route the CAV selected: {string.Join(" ", driven.Select(g => g.To))}; {sim.Path.Length:0} m to {to}.");
            }
        }
        // A CAR STANDING WHERE THE CAV IS ABOUT TO STOP (2026-12-30: "the arrival was not. it did not see that there was a taxi there"): a parked car runs no program and reports nothing,
        // and this world's sensors are not shown it. MMM Geometry is asked where the cars are; the CAV stops short of one at its destination, at most 14 m before the end (it has
        // arrived within 15 m), as it stops at a line. Looked at from 60 m away, every 3 s.
        double before; lock (sim) before = sim.Path.Length - sim.EgoS;
        if (before is < 60 and > 8 && DateTime.UtcNow - carsSeen > TimeSpan.FromSeconds(3))
        {
            carsSeen = DateTime.UtcNow;
            try
            {
                var cars = new List<Pov>();
                foreach (var i in (await SpatialServices.AskForAsync(process, "items"))?["Items"]?.AsArray().OfType<JsonObject>() ?? [])
                    if ((string?)i["ID"] is { } id && id != vehicle && (id.EndsWith("-Vehicle", StringComparison.Ordinal) || id.StartsWith("Taxi-", StringComparison.Ordinal)) && await PovAsync(id) is { } car) cars.Add(car);
                lock (sim)
                {
                    var length = sim.Path.Length; var stopAt = length;
                    bool Taken(double s) { var (east, north, _, _) = sim.Path.At(s); return cars.Any(c => c.From(east, north) < 5); }
                    while (stopAt > length - 14 && Taken(stopAt)) stopAt -= 2;
                    if (stopAt < length && stopAt > sim.EgoS + sim.EgoSpeed * sim.EgoSpeed / (2 * Hard)) { if (!sim.StopLines.ContainsKey("parked")) Console.WriteLine($"A car stands at the destination: stopping {length - stopAt:0} m short of it."); sim.StopLines["parked"] = stopAt; }
                }
            }
            catch (Exception e) { Console.WriteLine($"Where the other cars are could not be asked: {e.Message}"); }
        }
        foreach (var (at, text) in cabin.Said.Skip(said)) Console.WriteLine($"{at,6:0.0} s  the CAV: {text}");
        said = cabin.Said.Count;
        await Task.WhenAny(cabin.Finished, run, Task.Delay(500));
        // ARRIVED AS THE CAV SAYS IT (2026-11-29, N-52): its Route Selection Planning declares the Route Arrived when the vehicle stands within 15 m of its end (ArrivedWithin);
        // the simulation counts an arrival only within 2 m. To the Park - the junction J6, whose light stops the vehicle 13-15 m before it - the CAV had arrived and stood still
        // through every green while the drive went on. Standing 3 s within those 15 m ends the drive here as well.
        if (listen && ride.Boarded)
        {
            double left, speed; lock (sim) { left = sim.Path.Length - sim.EgoS; speed = sim.EgoSpeed; }
            // ...and standing behind the car that takes its destination is arriving too (2026-12-30: it stood there and the drive never ended): the car stays, there is nothing to wait for
            var behindCar = sim.StopLines.TryGetValue("parked", out var parkedAt) && parkedAt - sim.EgoS - Simulation.VehicleLength / 2 < 8;
            if ((left <= ArrivedWithin || behindCar) && speed < 0.3 && sim.EgoS > 1) { standing ??= DateTime.UtcNow; if (DateTime.UtcNow - standing > TimeSpan.FromSeconds(3)) { Console.WriteLine($"Standing {left:0} m from the end of the Route: arrived."); break; } }
            else standing = null;
        }
        // THE TRAJECTORY AS A WORKFLOW (Trajectory.cs): once the vehicle sets off with its passenger, the Route is written as a Workflow, checked, and carried out leg by leg.
        if (listen && ride.Boarded && !ride.StopAsked && !ReferenceEquals(followed, route))
        {
            double speed; lock (sim) speed = sim.EgoSpeed;
            if (speed > 0.3)
            {
                followed = route; following?.Cancel(); following = new CancellationTokenSource();
                // THE TAXI SAYS IT WHEN THE DRIVE IS LONG (2026-12-29: 520 m to a place 14 m away, and nothing said): the distance across and the distance by road, from the map
                var (end, byRoad) = (map.WayPoints.First(w => w.Id == Place(to)), 0.0);
                (double East, double North) here; lock (sim) { byRoad = sim.Path.Length - sim.EgoS; here = (sim.Mechanics!.East, sim.Mechanics!.North); }
                var across = Math.Sqrt(Math.Pow(end.East - here.East, 2) + Math.Pow(end.North - here.North, 2));
                if (byRoad > 100 && byRoad > 3 * across) await Announce($"{to} is {across:0} m from here, but by road it is {byRoad:0} m.");
                // what really holds the car is said once it has lasted: a light needs no words, it was said already
                var saidWaiting = false;
                async Task Waits(string by, int seconds)
                {
                    if (saidWaiting || seconds < 30 || by.StartsWith("the red light", StringComparison.Ordinal) || by == "an order to stop") return;
                    saidWaiting = true; const string words = "Somebody or something is on the road in front of me. I am waiting for it to go.";
                    if (ride.Riders.IsEmpty) { if (ride.Alone is { } sentBy) await ride.Tell(process, sentBy, new JsonObject { ["Say"] = words }); } else await Announce(words);
                }
                void Halt(string why) { Console.WriteLine($"The CAV stops: {why}."); ride.StopAsked = true; lock (sim) sim.StopLines["passenger-stop"] = sim.EgoS + sim.EgoSpeed * sim.EgoSpeed / (2 * Hard) + 3; }
                if (Trajectory.Fault(map, route, Place(to)) is { } fault) { Halt($"the trajectory to {to} is not good: {fault}"); await Announce("I cannot drive that route on my map, so I am stopping here."); }
                else
                {
                    var workflow = Trajectory.Workflow(route);
                    Console.WriteLine($"The trajectory to {to} as a Workflow, checked:\n{workflow}");
                    var until = following.Token;
                    _ = Task.Run(async () => { try { await Trajectory.CarryOutAsync(workflow, map, () => latest, () => { lock (sim) return sim.EgoSpeed; }, WhatHolds, Waits, Halt, until); } catch (OperationCanceledException) { } catch (Exception e) { Halt($"its trajectory Workflow failed: {e.Message}"); } });
                }
            }
        }
        // "TAXI, LET ME GET OUT" (2026-12-12): the passenger's words reached the HCI, which gave the AMS the Route Command Stop; Route Selection Planning halted the vehicle and told it
        // Stopped. Where it stands, the door opens as at an arrival: the passenger is told and gets out.
        if (listen && cabin.Decisions.Any(d => d.What.EndsWith(": Stopped", StringComparison.Ordinal)))
        {
            double speedNow; lock (sim) speedNow = sim.EgoSpeed;
            if (speedNow < 0.2) { standing ??= DateTime.UtcNow; if (DateTime.UtcNow - standing > TimeSpan.FromSeconds(2)) { Console.WriteLine("The CAV stopped the Route at the passenger's word: the door opens."); break; } }
        }
        // A STOP ALWAYS STOPS, whoever gave it (2027-01-01: told by its own trajectory to stop, a CAV went creeping on): not at rest 10 s later, the drive is ended where the car is
        if (!ride.StopAsked) stopSince = null;
        else if ((DateTime.UtcNow - (stopSince ??= DateTime.UtcNow)).TotalSeconds > 10 && !ride.HaltNow) { Console.WriteLine("The CAV did not come to rest at the stop line: the drive is ended where it is."); ride.HaltNow = true; }
        if (ride.HaltNow) break;
        // THE HCI A-USER'S STOP (2026-12-18): the passenger's order, said back and accepted, made the CAV stop; where it stands, the door opens as at an arrival.
        if (listen && ride.StopAsked)
        {
            double speedNow; lock (sim) speedNow = sim.EgoSpeed;
            if (speedNow < 0.2) { standing ??= DateTime.UtcNow; if (DateTime.UtcNow - standing > TimeSpan.FromSeconds(2)) { Console.WriteLine("The CAV stopped (ordered to, or past its destination): the door opens."); break; } }
        }
    }
    if (cabin.Failure is not null)       // which AIM did not do its part
        foreach (var x in api.Status(interpreter.ModuleId).Aims.Where(x => x.Status.ToString() is not ("Alive" or "Running") || x.Reports.Count > 0))
            Console.WriteLine($"  AIM {x.Aim}: {x.Status} {x.Reason} {string.Join("; ", x.Reports.TakeLast(3))}");
    if (run.IsFaulted) Console.WriteLine($"The CAV's workflow failed: {run.Exception!.GetBaseException().Message}");      // 2026-12-30: a city CAV ended at once and said nothing
    following?.Cancel();
    hci?.Stop();
    stop.Cancel();
    try { await run.WaitAsync(TimeSpan.FromSeconds(60)); } catch (Exception) { }
    foreach (var (at, text) in cabin.Said.Skip(said)) Console.WriteLine($"{at,6:0.0} s  the CAV: {text}");
    Console.WriteLine(cabin.Failure is { } f ? $"Stopped: {f}" : $"The drive: {(sim.Collided ? "a collision" : "no collision")}; {sim.Path.Length - sim.EgoS:0} m from {to}; {cabin.Steps} steps.");
}
finally
{
    await Task.Delay(300); moving.Cancel();
    try { await Task.WhenAll(mover, reading); } catch { }
    if (listen) Console.WriteLine("The dialogue with the passenger is over.");
    if ((asTaxi || personal) && ride.Boarded)
    {
        // ARRIVED: the door opens and every passenger is told; its User takes its Persona out and says "out". One that says nothing in two minutes is set down on the pavement
        // beside the door by this Process - which still has the Right for its ride.
        // THE CAV SAYS WHERE IT HAS COME BEFORE ANYBODY IS PUT OUT (2026-12-30: its own owner was set down at once, without a word). The door opens when it has said it.
        double toGo; lock (sim) toGo = sim.Path.Length - sim.EgoS;
        var lasts = await Announce(toGo <= 15 ? $"We have arrived at {to}." : "We have stopped here.");
        await Task.Delay(TimeSpan.FromSeconds(lasts > 0 ? lasts + 1 : 0));
        await process.PerformAsync("Property Change", Uc2.C(vehicle, with: [Taxis.OpenState(vehicle, "Open")]));
        var here = latest ?? Pose(sim);
        if (ride.Alone is { } away) await ride.Tell(process, away, new JsonObject { ["Say"] = toGo <= 15 ? $"I am at {to}." : "I have stopped on the way." });
        // the arrival is said above; here only the door
        foreach (var user in ride.Riders.Keys)
        {
            await ride.Tell(process, user, new JsonObject { ["Say"] = "The door is open: you may get out.", ["Arrived"] = true });
            Console.WriteLine($"  arrived: the door is open for {user}");
        }
        for (var i = 0; i < 600 && !ride.Riders.IsEmpty; i++) { await ride.Read(process); await Task.Delay(200); }
        foreach (var (user, rider) in ride.Riders)
        {
            var door = Taxis.Beside(here.X, here.Y, here.Yaw, Taxis.DoorOf(rider.Seat)); var spot = (door.X, door.Y, here.Yaw);
            var r = await process.PerformAsync("MM-Move", Uc2.C(rider.Persona, from: rider.Loc, to: LocOf(spot), with: Attitude(spot, rider.Persona + "-out")));
            Console.WriteLine($"  {user} did not get out: {rider.Persona} set down beside the door ({r.Http})");
        }
        foreach (var user in ride.Riders.Keys) ride.Leave(user);
        await ride.Keep(process, vehicle);
        await process.PerformAsync("Property Change", Uc2.C(vehicle, with: [Taxis.OpenState(vehicle, "Closed")]));
    }
    if (asTaxi)
    {
        var back = await process.PerformAsync("MM-Send", Uc2.C($"Msg-{cav}-release-{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}", to: Taxis.Service, with: [Taxis.Message($"Msg-{cav}-release", $"release {vehicle}")]));
        Console.WriteLine($"{vehicle} given back to the Taxi Service: {back.Http}.");
    }
    if (gripBefore is { } before)
    {
        var back = await process.PerformAsync("Property Change", Uc2.C(ProvingGround.ID, with: [Property(ProvingGround.ID, "Friction", before)]));
        Console.WriteLine($"The grip of the Proving Ground set back to {before}: {back.Http}.");
    }
    if (test is not null && record is not null)
    {
        double left; bool collided; lock (sim) { left = sim.Path.Length - sim.EgoS; collided = sim.Collided; }
        var say = record.Say(who, test, left <= 15, collided, left);
        Console.WriteLine(say);
        if (report.Length > 0)
        {
            var told = new JsonObject { ["Say"] = say, ["CAV"] = who, ["Test"] = test.Id, ["Done"] = true };
            if (Announcement(root, say) is { } pcm) told["Speech"] = Convert.ToBase64String(pcm);
            var id = Ground.MessageId(report, who);
            Console.WriteLine($"Told {report}: {(await process.PerformAsync("MM-Send", Uc2.C(id, to: report, with: [Taxis.Message(id, told.ToJsonString())]))).Http}.");
        }
    }
    if (parked)
    {
        var bay = Ground.Bay(who);
        var r = await process.PerformAsync("MM-Move", Uc2.C(vehicle, to: ProvingGround.ID, with: Attitude((bay.X + ex, bay.Y + ey, bay.Yaw))));
        Console.WriteLine($"{vehicle} back at its bay: {r.Http}.");
    }
    try { File.Delete(settings); Directory.Delete(storage, recursive: true); } catch { }
}
return 0;

// The grip of the Proving Ground's road as its M-Location says it now.
async Task<double> GroundFriction()
{
    var r = await process.PerformAsync("MM-Capture", Uc2.C(at: ProvingGround.ID, with: new JsonObject
    {
        ["Header"] = "OSD-OPV-V1.5", ["PointOfViewID"] = $"POV-{cav}", ["CartPosition"] = new JsonArray(0.0, 0.0, 1.2), ["Orientation"] = new JsonArray(0.0, 0.0, 0.0)
    }));
    var place = (r.Response.Complements?.With?[0]?["ItemValueOrRef"]?[0]?["Things"] as JsonArray)?.OfType<JsonObject>().FirstOrDefault(t => (string?)t["ID"] == ProvingGround.ID)?["Properties"];
    return place?["Friction"]?.GetValue<double>() ?? Simulation.DryFriction;
}

// WAITING AT ITS BAY (--wait): the CAV's vehicle on the Entrance Plaza with its name and features (in the Item's description, which the User's page shows); a User's "test <name>" starts a test
// drive - this program again, as the same Process - and is answered at once with what will be done; a request while a test runs is answered "busy". One test at a time.
async Task<int> Wait()
{
    var bay = Ground.Bay(who); var at = (bay.X + ex, bay.Y + ey, bay.Yaw);
    var (features, _) = Ground.Profile(who);
    // its name and features in the description of its Vehicle Item (the vocabulary of Item Properties, MMM-IPR-V3.0, has no Name for them): the User's page reads it
    model["DescrMetadata"] = $"{who}: {features}";
    var put = await process.PerformAsync("MM-Add", Uc2.C(vehicle, at: ProvingGround.ID, with: [model, Attitude(at)]));
    if (put.Http != 200) put = await process.PerformAsync("MM-Move", Uc2.C(vehicle, to: ProvingGround.ID, with: Attitude(at)));     // there from before (a kept world)
    if (put.Http != 200) { Console.WriteLine($"{vehicle} could not be put at its bay: {put.Http} {put.Response.PaStatus?.Detail}"); return 1; }
    Console.WriteLine($"{cav} waits at its bay on the Entrance Plaza ({put.Http}): {features}");
    var seen = (await process.InboxAsync()).Select(m => m.ID).ToHashSet();
    System.Diagnostics.Process? drive = null; string? driveFor = null;
    async Task Tell(string user, string text)
    {
        var id = Ground.MessageId(user, who);
        var told = new JsonObject { ["Say"] = text, ["CAV"] = who };
        await process.PerformAsync("MM-Send", Uc2.C(id, to: user, with: [Taxis.Message(id, told.ToJsonString())]));
    }
    while (true)
    {
        if (drive is { HasExited: true }) { drive = null; driveFor = null; }
        foreach (var (id, sender) in await process.InboxAsync())
        {
            if (!seen.Add(id) || (await process.ReadAsync(id)).Item is not { } item) continue;
            var words = (MessageText(item) ?? "").Trim();
            if (!words.StartsWith("test ", StringComparison.OrdinalIgnoreCase)) continue;
            var asked = words[5..].Trim();
            if (drive is not null) { await Tell(sender, $"{who} is running a test for {driveFor}: ask again when it is back at its bay."); continue; }
            if (Ground.TestOf(asked) is not { } t) { await Tell(sender, $"{who} has no test called {asked}: {string.Join(", ", Ground.Tests.Select(x => x.Id))}."); continue; }
            await Tell(sender, $"{who} starts the test {t.Title} from the Entrance Plaza to the {t.To}. Expected: {t.Expected}.");
            drive = StartDrive(t.Id, sender); driveFor = sender;
        }
        await Task.Delay(500);
    }
}

// A test drive: this program again, with the arguments it was given (but --wait) and the test's.
System.Diagnostics.Process StartDrive(string testName, string user)
{
    var self = Environment.ProcessPath!;
    var info = new System.Diagnostics.ProcessStartInfo(self) { WorkingDirectory = root, UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
    if (Path.GetFileNameWithoutExtension(self).Equals("dotnet", StringComparison.OrdinalIgnoreCase)) info.ArgumentList.Add(typeof(Ground).Assembly.Location);
    foreach (var a in args.Where(a => a != "--wait")) info.ArgumentList.Add(a);
    foreach (var a in new[] { "--token", token, "--parked", "--profile", who, "--test", testName, "--report", user }) info.ArgumentList.Add(a);
    var log = Path.Combine(Path.GetTempPath(), "MMM", $"ground-{who}-{testName}-{DateTime.Now:yyyyMMdd-HHmmss}.log");
    Directory.CreateDirectory(Path.GetDirectoryName(log)!);
    var p = System.Diagnostics.Process.Start(info)!;
    var writer = new StreamWriter(log) { AutoFlush = true };
    p.OutputDataReceived += (_, e) => { if (e.Data is not null) lock (writer) writer.WriteLine(e.Data); };
    p.ErrorDataReceived += (_, e) => { if (e.Data is not null) lock (writer) writer.WriteLine(e.Data); };
    p.BeginOutputReadLine(); p.BeginErrorReadLine();
    Console.WriteLine($"{cav}: the test {testName} for {user} (its log: {log}).");
    return p;
}

static JsonObject Property(string item, string name, JsonNode? value) => new()
{
    ["Header"] = "MMM-IPR-V3.0", ["ItemID"] = item, ["Properties"] = new JsonArray(new JsonObject { ["Name"] = name, ["Value"] = value })
};

// The road segments a Path runs along, followed IN ITS ORDER from where the simulation's Route starts: each next segment must be where the Path is after that segment's length. Not the shortest
// way between its two ends: the Route to MMM mall goes 520 m round the block to come back 7 m from where it began (2026-12-29, the shortest way was taken and the taxi would not drive). A point
// of the map near the Path but not on it leads nowhere. Null if the Path cannot be followed to its end.
IReadOnlyList<RoadSegment>? RouteAlong(JsonArray points)
{
    var xy = points.OfType<JsonObject>().Select(p => p["PointOfView"]?["CartPosition"] as JsonArray).Where(c => c is { Count: >= 2 }).Select(c => (E: (double)c![0]!, N: (double)c[1]!)).ToList();
    if (xy.Count < 2) return null;
    // THE PATH NEED NOT BEGIN WHERE THE VEHICLE STANDS (2026-12-30: "I cannot drive that route on my map": standing at J-35_20 the CAV took itself to be on the street behind it, and its Path
    // began at 13,20 and went past the vehicle). It is followed from where it passes the vehicle; where it does not pass it, from the vehicle straight to where it begins.
    var start = map.WayPoints.First(w => w.Id == route[0].From);
    var passes = xy.Zip(xy.Skip(1)).Any(p =>
    {
        var (a, b) = p; var (dx, dy) = (b.E - a.E, b.N - a.N); var l2 = dx * dx + dy * dy;
        var t = l2 <= 0 ? 0 : Math.Clamp(((start.East - a.E) * dx + (start.North - a.N) * dy) / l2, 0, 1);
        return Math.Sqrt(Math.Pow(a.E + t * dx - start.East, 2) + Math.Pow(a.N + t * dy - start.North, 2)) <= 6;
    });
    if (!passes) xy.Insert(0, (start.East, start.North));
    var arc = new double[xy.Count];
    for (var i = 1; i < xy.Count; i++) arc[i] = arc[i - 1] + Math.Sqrt(Math.Pow(xy[i].E - xy[i - 1].E, 2) + Math.Pow(xy[i].N - xy[i - 1].N, 2));
    var total = arc[^1];
    // where along the Path, between the two distances, it passes nearest to a point, and how far from it
    (double S, double Off) Near(double x, double y, double lo, double hi)
    {
        var best = (S: 0.0, Off: double.MaxValue);
        for (var i = 0; i + 1 < xy.Count; i++)
        {
            var len = arc[i + 1] - arc[i];
            if (len < 1e-9 || arc[i + 1] < lo || arc[i] > hi) continue;
            var (dx, dy) = (xy[i + 1].E - xy[i].E, xy[i + 1].N - xy[i].N);
            var t = Math.Clamp(((x - xy[i].E) * dx + (y - xy[i].N) * dy) / (len * len), Math.Max(0, (lo - arc[i]) / len), Math.Min(1, (hi - arc[i]) / len));
            var d = Math.Sqrt(Math.Pow(xy[i].E + t * dx - x, 2) + Math.Pow(xy[i].N + t * dy - y, 2));
            if (d < best.Off) best = (arc[i] + t * len, d);
        }
        return best;
    }
    var at = map.WayPoints.ToDictionary(w => w.Id);
    var way = new List<RoadSegment>(); var tried = 0;
    bool Follow(string here, double s)
    {
        if (way.Count > 0 && s >= total - 6) return true;
        if (way.Count > 60 || ++tried > 4000) return false;
        foreach (var g in map.Segments.Where(g => g.From == here))
        {
            var (a, b) = (at[g.From], at[g.To]);
            var len = Math.Sqrt(Math.Pow(b.East - a.East, 2) + Math.Pow(b.North - a.North, 2));
            var end = Near(b.East, b.North, s + len - 12, s + len + 12);
            if (end.Off > 6 || end.S < s + Math.Min(len, 1) * 0.5 || Near((a.East + b.East) / 2, (a.North + b.North) / 2, s, end.S).Off > 6) continue;
            way.Add(g);
            if (Follow(g.To, end.S)) return true;
            way.RemoveAt(way.Count - 1);
        }
        return false;
    }
    return Follow(route[0].From, Near(start.East, start.North, 0, total).S) ? way : null;
}

// A place of the map named in what the passenger said (the longest name that fits, so that "North-West Corner" is not taken for something shorter), not where the taxi stands.
// "the Proving Ground" is said for its Entrance Plaza, where a taxi arrives.
// ALREADY THERE (2027-01-01: standing at the Stadium and told "Take me to the Stadium", the CAV proposed two Routes that led out and back, and drove 691 m): the place a CAV at rest is told to go to, when it
// stands within Here metres of it. A question about the place is not an order to go.
const double Here = 20;
string? ThereAlready(string words)
{
    double speed; (double X, double Y, double Yaw) at; lock (sim) { speed = sim.EgoSpeed; at = Pose(sim); }
    if (speed > 0.2 || words.Contains('?') || !System.Text.RegularExpressions.Regex.IsMatch(words, @"\b(?:take|bring|drive|go|going|get|carry|return|come)\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase)) return null;
    var said = map.WayPoints.Where(w => w.Name is { } n && (words.Contains(n, StringComparison.OrdinalIgnoreCase) || (w.Aliases ?? []).Any(a => words.Contains(a, StringComparison.OrdinalIgnoreCase)))).OrderByDescending(w => w.Name!.Length).FirstOrDefault();
    return said is not null && Math.Sqrt(Math.Pow(said.East - at.X, 2) + Math.Pow(said.North - at.Y, 2)) <= Here ? said.Name : null;
}
string? SaidPlace(string words) => words.Contains("Proving Ground", StringComparison.OrdinalIgnoreCase) && !words.Contains("Entrance Plaza", StringComparison.OrdinalIgnoreCase)
                                   && new[] { "Roundabout", "Park", "North-West Corner", "South-East Corner" }.All(n => !words.Contains(n, StringComparison.OrdinalIgnoreCase)) && !string.Equals(from, "Entrance Plaza", StringComparison.OrdinalIgnoreCase)
                                   ? "Entrance Plaza" : SaidPlaceNamed(words);
string? SaidPlaceNamed(string words) => map.WayPoints.Where(w => w.Name is { } n && !string.Equals(n, from, StringComparison.OrdinalIgnoreCase)
                                                                 && (words.Contains(n, StringComparison.OrdinalIgnoreCase) || (w.Aliases ?? []).Any(a => words.Contains(a, StringComparison.OrdinalIgnoreCase))))
                                       .Select(w => w.Name!).OrderByDescending(n => n.Length).FirstOrDefault();

// The repository: the folder with AIMs\AMDs and schemas, from where this program runs.
static string Root()
{
    for (var dir = AppContext.BaseDirectory; dir is not null; dir = Path.GetDirectoryName(dir.TrimEnd(Path.DirectorySeparatorChar)))
        if (Directory.Exists(Path.Combine(dir, "AIMs", "AMDs")) && Directory.Exists(Path.Combine(dir, "Services", "schemas"))) return dir;
    throw new DirectoryNotFoundException("the repository (AIMs\\AMDs, schemas) is not above this program");
}

// THE CAV'S OWN WORDS FOR WHAT THE VEHICLE DOES (2026-11-29, the author: "there was no synchronism between what the taxi did and what the lady's voice meant"): said at the
// moment it happens, in the voice of the CAV's speech (the en-US voice of the TTS the L3 declares), as 16 kHz, 16-bit mono PCM.
static byte[]? Announcement(string root, string text)
{
    try
    {
        var all = JsonNode.Parse(File.ReadAllText(Path.Combine(root, "AIMs", "aim-settings.json")))!;
        var plain = (all["1MMC-TTS-V2.5-I01"] as JsonObject ?? new JsonObject()).ToDictionary(p => p.Key, p => (string)p.Value!);
        var settings = new Dictionary<string, string>(ModelFiles.SettingsOf(root, "1MMC-TTS-V2.5-I01", plain));
        settings["VoiceModel"] = settings["Voice:en-US"]; settings["VoiceConfig"] = settings["VoiceConfig:en-US"];
        foreach (var k in settings.Keys.Where(k => k.StartsWith("Voice:") || k.StartsWith("VoiceConfig:")).ToList()) settings.Remove(k);
        // The voice is the Module 1MMC-TTS-V2.5-I01, run by a Controller of its own (AIF V3.0 CTR-1), started once and kept for the next announcement.
        var voice = VoiceHolder.Announcer ??= new Mpai.Aif.Api.AimModule(root, "1MMC-TTS-V2.5-I01", settings,
            (store, name, s) => new Mpai.Aims.Tts.TtsAimProcessor(name, Mpai.Aims.Tts.TtsFactory.Create(new Dictionary<string, string>(s)), AimPortReader.Load(store, name)));
        var given = voice.AdvanceAsync(new ControllerApi.Datum("OSD-BTO-V1.5", 1, MpaiJson.ToJson(BasicTextObject.FromText(text)))).GetAwaiter().GetResult();
        var speech = given.FirstOrDefault(d => d.DataType == "OSD-BSO-V1.5" && d.PortNumber == 1);
        return Pcm16k(Mpai.Aif.PortData.PortObjects.ReadSpeech(speech.Json ?? throw new InvalidOperationException("the voice gave no speech")).Data);
    }
    catch (Exception e) { Console.WriteLine($"  announcement '{text}': no speech ({e.Message})"); return null; }
}

// What the human says in the cabin, as its microphone gives it: the words spoken by a Piper voice the L3 of TTS declares, as a Basic Audio Object of PCM samples.
static string Passenger(string root, string text, string voice)
{
    var all = JsonNode.Parse(File.ReadAllText(Path.Combine(root, "AIMs", "aim-settings.json")))!;
    var plain = (all["1MMC-TTS-V2.5-I01"] as JsonObject ?? new JsonObject()).ToDictionary(p => p.Key, p => (string)p.Value!);
    var settings = new Dictionary<string, string>(ModelFiles.SettingsOf(root, "1MMC-TTS-V2.5-I01", plain));
    var language = voice == "en_GB-alan-medium" ? "en-GB" : "en-US";
    settings["VoiceModel"] = settings["Voice:" + language]; settings["VoiceConfig"] = settings["VoiceConfig:" + language];
    foreach (var k in settings.Keys.Where(k => k.StartsWith("Voice:") || k.StartsWith("VoiceConfig:")).ToList()) settings.Remove(k);
    var wav = Mpai.Aims.Tts.TtsFactory.Create(settings).ProcessAsync(BasicTextObject.FromText(text)).GetAwaiter().GetResult().Data;
    var rate = BitConverter.ToInt32(wav, 24);
    byte[] pcm = wav[44..];
    for (var pos = 12; pos + 8 <= wav.Length;)
    {
        var id = System.Text.Encoding.ASCII.GetString(wav, pos, 4); var length = BitConverter.ToInt32(wav, pos + 4);
        if (id == "data") { pcm = wav[(pos + 8)..Math.Min(wav.Length, pos + 8 + length)]; break; }
        pos += 8 + length + (length & 1);
    }
    var qualifier = new AudioQualifier
    {
        AudioQualifierID = Guid.NewGuid().ToString(),
        Formats = new AudioFormats { ContentFormat = new AudioContentFormat { RawData = new AudioRawData { SampleSpace = new Pcm { SamplingFrequency = rate, Precision = 16 } } } },
        Attributes = new AudioAttributes { Source = "Real", Device = new AudioDevice { DeviceRole = "Capture", DeviceType = "Microphone", CaptureConfiguration = new CaptureConfiguration { ChannelCount = 1, SamplingMode = "Mono" } } }
    };
    return MpaiJson.ToJson(BasicAudioObject.FromData(pcm, qualifier));
}

// THE DIALOGUE WITH A HUMAN PASSENGER: what reaches this Process from a User other than the Taxi Service is the Speech Object of what its human said - listened to on its stream and
// given to the cabin; what the CAV says - its words and its speech - goes to the User that spoke last, as a Message "Taxi-<User>-<run>-<n>" whose data are { Say, Speech } (16 kHz PCM, base64).
// GETTING IN (2026-11-28, the author: "the User requests the Process driving the taxi to open the door"): the passenger's User also sends Messages in words - "open the door", then
// "aboard <its Persona> <the M-Location it is in>" once its Persona sits in the taxi and it has given this Process the Right to move it for the ride, and "out" when it has got out.
// The door is the taxi's Item Property OpenState. What the passenger says is heard only once it is on board: the taxi does not drive off without it.
static async Task Dialogue(Task ready, MmmClient process, HttpClient http, Uri mmm, string token, CavWorld cabin, string vehicle, Ride ride, Func<string, Task<bool>>? recognise, Func<Rider, Task> seat, CancellationToken stop, CavHciAUser? hci = null, Func<string, Task<(string Persona, string Loc, (double X, double Y) Seat)?>>? aboardNow = null, Func<string, Task>? letOff = null, Func<string, string?>? obey = null)
{
    // WHAT IS SAID WHILE THE CAV STARTS IS HEARD (2026-12-27, "cav does not understand": "let me off", given to a program that was still loading, was taken as already heard): an order
    // (Taxi-Say-<user>-<when>) no older than a minute before this program started is not marked as heard
    var since = new DateTimeOffset(System.Diagnostics.Process.GetCurrentProcess().StartTime).ToUnixTimeMilliseconds() - 60_000;
    var seen = (await process.InboxAsync()).Select(m => m.ID)
        .Where(id => !(id.StartsWith("Taxi-Say-", StringComparison.Ordinal) && long.TryParse(id[(id.LastIndexOf('-') + 1)..], out var at) && at >= since)).ToHashSet();
    ride.Seen = seen;
    var told = 0; var heardSpeech = 0; DateTime? waitingSince = null;
    // IT LISTENS ONLY WHEN IT HAS LOADED (2026-12-28: "it should load period"): the Modules load their models as the CAV's Module is started; until then this program has not said it listens, so whoever
    // started it says it is loading - and that is so (RULES.md W37). What is written meanwhile waits and is read then.
    await Task.WhenAny(ready, Task.Delay(Timeout.Infinite, stop));
    Console.WriteLine("The CAV listens.");      // the program that started this one reads it: until then it says the CAV is loading
    Task<bool> TakeAboard(string who, (string Persona, string Loc, (double X, double Y) Seat) inside)
    {   // the owner was on board when this program started: it is the passenger, with no word about a door
        if (!ride.Riders.ContainsKey(who)) { ride.Board(who, new Rider(inside.Persona, inside.Loc, inside.Seat)); _ = ride.Keep(process, vehicle); Console.WriteLine($"  {inside.Persona} was on board when the CAV started: its words are the passenger's"); }
        return Task.FromResult(true);
    }
    while (!stop.IsCancellationRequested && !cabin.Finished.IsCompleted)
    {
        foreach (var (id, from) in await process.InboxAsync())
        {
            if (!seen.Add(id) || from == Taxis.Service || from == Spatial.Access) continue;
            var (http1, item) = await process.ReadAsync(id);
            if (item is null) continue;
            var speech = item.ToJsonString().Contains("OSD-BSO-V1.5");
            // THE FARE (2026-11-28): a passenger is taken only once it has paid the Taxi Service; asked the first time it speaks or asks for the door
            if (recognise is null && !ride.Paid.Contains(from))
            {
                var answer = await AskTaxiService(process, seen, $"paid {from}");
                if (answer != "paid")
                {
                    // what the passenger asked is kept for when they are on board (2026-12-10: it is said once); Fare says what is asked for
                    if (!speech && Asked(MessageText(item)) is { } first) ride.Wanted[from] = first;
                    await ride.Tell(process, from, new JsonObject { ["Say"] = $"The ride costs {Taxis.Fare} MV$: please pay the fare to the Taxi Service.", ["Fare"] = Taxis.Fare });
                    Console.WriteLine($"  {from} has not paid the fare ({answer ?? "no answer"}): told so");
                    continue;
                }
                ride.Paid.Add(from);
                Console.WriteLine($"  {from} paid the fare ({Taxis.Fare} MV$)");
            }
            if (!speech)
            {
                var words = (MessageText(item) ?? "").Trim();
                // WHICH EVENT (2026-12-25): a question about a show is no order to drive there: the CAV asks Domain Access and says what it is told
                if (Spatial.EventsQuestion(words) is { } building)
                {
                    var answer = await AskService(process, seen, Spatial.Access, "events " + building) ?? "Nobody answers about the events now.";
                    await ride.Tell(process, from, new JsonObject { ["Say"] = answer });
                    Console.WriteLine($"  {from}: {words} - Domain Access: {answer}");
                    continue;
                }
                // ALREADY ON A SEAT OF THE TAXI (2026-12-28, "MMM Item PoV must say that i am in the taxi": one left on its seat was asked to get on): it is a passenger, and is told so
                if (recognise is null && !ride.Riders.ContainsKey(from) && !words.StartsWith("aboard ", StringComparison.OrdinalIgnoreCase) && !words.Equals("out", StringComparison.OrdinalIgnoreCase)
                    && aboardNow is not null && await aboardNow(from) is { } seated && await TakeAboard(from, seated))
                {
                    await process.PerformAsync("Property Change", Uc2.C(vehicle, with: [Taxis.OpenState(vehicle, "Closed")]));
                    await ride.Tell(process, from, new JsonObject { ["Say"] = "You are on board.", ["Aboard"] = true });
                }
                // SENT BY ITSELF ("... go by yourself"): no door and no passenger; it drives where the owner says
                if (recognise is not null && words.StartsWith("alone ", StringComparison.OrdinalIgnoreCase)
                    && (string.Equals(from, CallName.Owner, StringComparison.OrdinalIgnoreCase) || from.EndsWith("-" + CallName.Owner, StringComparison.OrdinalIgnoreCase)))
                {
                    var order = words[6..].Trim();
                    if (ride.ThereAlready?.Invoke(order) is { } there) await ride.Tell(process, from, new JsonObject { ["Say"] = $"I am already at the {there}." });
                    else if (!ride.Riders.IsEmpty) await ride.Tell(process, from, new JsonObject { ["Say"] = "Somebody is on board: I do not drive off by myself." });
                    else if (ride.PlaceIn?.Invoke(order) is null) await ride.Tell(process, from, new JsonObject { ["Say"] = "Tell me where to go: for example, return to the apartment by yourself." });
                    else
                    {
                        (ride.Alone, ride.SaidAtOrder, ride.Boarded) = (from, cabin.Said.Count, true);
                        await process.PerformAsync("Property Change", Uc2.C(vehicle, with: [Taxis.OpenState(vehicle, "Closed")]));      // sent by itself: the door is shut at once
                        cabin.Hear(from, Passenger(Root(), order, "en_GB-alan-medium"));
                        await ride.Tell(process, from, new JsonObject { ["Say"] = "I am going by myself." });
                        Console.WriteLine($"  {from}: {order} - by itself");
                    }
                    continue;
                }
                // THE PERSONAL CAV (2026-12-12): its owner speaks to it from outside; its outside camera must see the owner's Persona near it before the door opens
                if (recognise is not null && !ride.Riders.ContainsKey(from) && words.Length > 0 && !words.Equals("open the door", StringComparison.OrdinalIgnoreCase)
                    && !words.StartsWith("aboard ", StringComparison.OrdinalIgnoreCase) && !words.Equals("out", StringComparison.OrdinalIgnoreCase)
                    && !(aboardNow is not null && await aboardNow(from) is { } inside && await TakeAboard(from, inside)))
                {
                    if (await recognise(from))
                    {
                        if (Asked(words) is { } wishes) ride.Wanted[from] = wishes;
                        var opened = await process.PerformAsync("Property Change", Uc2.C(vehicle, with: [Taxis.OpenState(vehicle, "Open")]));
                        Console.WriteLine($"  {from} seen by the outside camera: the door is open ({opened.Http})");
                        await ride.Tell(process, from, new JsonObject { ["Say"] = $"I see you, {CallName.Of(from)}. The door is open: please get in.", ["GetIn"] = true });
                    }
                    else await ride.Tell(process, from, new JsonObject { ["Say"] = "I do not see you: please come in front of me." });
                    continue;
                }
                if (letOff is not null && ride.Riders.ContainsKey(from) && System.Text.RegularExpressions.Regex.IsMatch(words, @"\b(let|get|drop) me (off|out)\b|\bdrop me here\b|\bget (off|out)\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase)
                    && !System.Text.RegularExpressions.Regex.IsMatch(words, @"\b(at|when|after|near|not|don't)\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase))
                {
                    Console.WriteLine($"  {from}: {words} - let off");
                    await letOff(from);
                    continue;
                }
                if (words.Equals("open the door", StringComparison.OrdinalIgnoreCase))
                {
                    var r = await process.PerformAsync("Property Change", Uc2.C(vehicle, with: [Taxis.OpenState(vehicle, "Open")]));
                    Console.WriteLine($"  {from}: open the door ({r.Http})");
                    await ride.Tell(process, from, new JsonObject { ["Say"] = r.Http == 200 ? "The door is open: please get in." : "I cannot open the door." });
                }
                else if (words.StartsWith("aboard ", StringComparison.OrdinalIgnoreCase) && words.Split(' ', StringSplitOptions.RemoveEmptyEntries) is [_, var persona, var at])
                {
                    // ALL ITS SEATS (2026-12-27, the user: one passenger "is gratuitous limit"): the driver's seat of a personal CAV is its owner's
                    if (ride.SeatFor(from, recognise is not null, string.Equals(from, CallName.Owner, StringComparison.OrdinalIgnoreCase)) is not { } place)
                    {
                        await ride.Tell(process, from, new JsonObject { ["Say"] = "All my seats are taken." });
                        continue;
                    }
                    var rider = new Rider(persona, at, place); ride.Board(from, rider);
                    await ride.Keep(process, vehicle);
                    await seat(rider);
                    var r = await process.PerformAsync("Property Change", Uc2.C(vehicle, with: [Taxis.OpenState(vehicle, "Closed")]));
                    Console.WriteLine($"  {from}: {persona} is on board; the door is closed ({r.Http})");
                    var wanted = ride.Wanted.Remove(from, out var said0) ? said0 : null;
                    await ride.Tell(process, from, new JsonObject { ["Say"] = wanted is null ? "Welcome aboard. Where would you like to go?" : "Welcome aboard." });
                    if (wanted is not null && ride.ThereAlready?.Invoke(wanted) is { } there) await ride.Tell(process, from, new JsonObject { ["Say"] = $"We are already at the {there}." });
                    else if (wanted is not null) { cabin.Hear(from, Passenger(Root(), wanted, "en_GB-alan-medium")); }
                }
                else if (words.Equals("out", StringComparison.OrdinalIgnoreCase)) { if (ride.Leave(from)) await ride.Keep(process, vehicle); }
                // WHAT THE PASSENGER ON BOARD SAYS TO THE CAV IN WRITING (2026-12-10, "Taxi, ..."; 2026-12-07 it took only a destination): the CAV hears it as the passenger's words
                else if (words.Length > 0 && ride.Riders.ContainsKey(from))
                {
                    // STOP, PAUSE AND CARRY ON ARE OBEYED AS WRITTEN (2026-12-29: written words are made into speech and heard again - "stop" was heard "talk" - and the car answered with other talk)
                    if (obey?.Invoke(words) is { } obeyed)
                    {
                        Console.WriteLine($"  {from}: {words} (written, obeyed by the drive)");
                        await ride.Tell(process, from, new JsonObject { ["Say"] = obeyed });
                    }
                    else if (hci is not null && await hci.TakesAsync(words, from)) Console.WriteLine($"  {from}: {words} (written, for the HCI A-User)");
                    else
                    {
                        // A ROUTE NAMED BY ITS NUMBER IS CHOSEN (2026-12-30: "coose the second route" was only said back and waited for a yes): however the verb is typed, or with none,
                        // the CAV hears the words that choose it - unless a question is asked or the Route is refused.
                        // "Route" need not be said: "i choose the first", or "second" alone, chooses it too (2026-12-30: said three times, and the CAV stood).
                        var heardAs = Mpai.Pgm.Ordinals.Chosen(words, "route") is { } chosen ? $"Take the {chosen} route." : words;
                        cabin.Hear(from, Passenger(Root(), heardAs, "en_GB-alan-medium"));
                        Console.WriteLine($"  {from}: {words} (written{(heardAs != words ? $", heard as \"{heardAs}\"" : "")})");
                    }
                }
                // NOT YET ON BOARD, THE FARE PAID (2026-12-10, "Taxi, take me to ..." said beside the taxi): kept, and the passenger is asked to get on - it touches the door
                else if (words.Length > 0)
                {
                    if (Asked(words) is { } asked) ride.Wanted[from] = asked;
                    await ride.Tell(process, from, new JsonObject { ["Say"] = "Please get on: touch my door.", ["GetIn"] = true });
                }
                continue;
            }
            if (!ride.Riders.ContainsKey(from))
            {
                await ride.Tell(process, from, new JsonObject { ["Say"] = "Please get in first: walk to the door and I will open it." });
                continue;
            }
            var pcm = await Listen(mmm, token, id, stop);
            if (pcm.Length < 3200) continue;                                       // less than 0.1 s: nothing said
            cabin.Hear(from, Bao(pcm, 16000));
            Console.WriteLine($"  heard {from}: {pcm.Length / 32000.0:0.0} s of speech");
        }
        var said = cabin.Said; var spoken = cabin.Spoken;
        if (spoken.Count > heardSpeech) { Console.WriteLine($"  the CAV's speech: {spoken.Count - heardSpeech} more ({spoken[^1].Length} bytes)"); heardSpeech = spoken.Count; }
        while (!ride.Riders.IsEmpty && told < said.Count)
        {
            var text = said[told].Text;
            // its speech follows its words: the avatar that says them (PAF-PAV) comes after the text; it is waited for, 20 s at most
            waitingSince ??= DateTime.UtcNow;
            if (spoken.Count <= told && DateTime.UtcNow - waitingSince < TimeSpan.FromSeconds(20)) break;
            waitingSince = null;
            var reply = new JsonObject { ["Say"] = text };
            if (spoken.Count > told && Pcm16k(spoken[told]) is { } voice) reply["Speech"] = Convert.ToBase64String(voice);
            foreach (var passenger in ride.Riders.Keys)
                Console.WriteLine($"  to {passenger}: '{text}' ({await ride.Tell(process, passenger, (JsonObject)reply.DeepClone())}{(reply["Speech"] is null ? ", no speech" : "")})");
            told++;
        }
        await Task.Delay(300, CancellationToken.None);
    }
}

// What a passenger's written Message asks of the CAV: null for the words of getting in and out.
static string? Asked(string? text) => text?.Trim() is { Length: > 0 } t && t is not ("paid" or "hello" or "out" or "open the door") && !t.StartsWith("aboard ", StringComparison.OrdinalIgnoreCase) ? t : null;

// A question to the Taxi Service (MM-Send) and its answer, the text of the Message it sends back; null when it says nothing within 10 s.
static Task<string?> AskTaxiService(MmmClient process, HashSet<string> seen, string question) => AskService(process, seen, Taxis.Service, question);

// A question to a Service of the world (MM-Send) and its answer; null when it says nothing within 10 s.
static async Task<string?> AskService(MmmClient process, HashSet<string> seen, string service, string question)
{
    var r = await process.PerformAsync("MM-Send", Uc2.C($"Msg-{process.ProcessID}-ask-{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}", to: service, with: [Taxis.Message($"Msg-{process.ProcessID}-ask", question)]));
    if (r.Http != 200) return null;
    for (var i = 0; i < 50; i++)
    {
        await Task.Delay(200);
        foreach (var (id, sender) in await process.InboxAsync())
            if (sender == service && seen.Add(id) && (await process.ReadAsync(id)).Item is { } item) return MessageText(item);
    }
    return null;
}

// The data of a Speech Object, as its stream gives them to who may listen: 16 kHz, 16-bit, mono PCM.
static async Task<byte[]> Listen(Uri mmm, string token, string itemId, CancellationToken stop)
{
    using var ws = new System.Net.WebSockets.ClientWebSocket();
    var uri = new UriBuilder(mmm) { Scheme = mmm.Scheme == "https" ? "wss" : "ws", Path = $"/ws/v3.0/speech/{Uri.EscapeDataString(itemId)}/listen", Query = "token=" + Uri.EscapeDataString(token) }.Uri;
    using var all = new MemoryStream();
    try
    {
        await ws.ConnectAsync(uri, stop);
        var buf = new byte[16384];
        while (ws.State == System.Net.WebSockets.WebSocketState.Open)
        {
            var r = await ws.ReceiveAsync(buf, stop);
            if (r.MessageType == System.Net.WebSockets.WebSocketMessageType.Close) break;
            all.Write(buf, 0, r.Count);
        }
    }
    catch (Exception e) { Console.WriteLine($"  listening to {itemId}: {e.Message}"); }
    return all.ToArray();
}

// The speech of the CAV (a WAV file, or raw PCM at 16 kHz) as 16 kHz, 16-bit mono PCM.
static byte[]? Pcm16k(byte[] data)
{
    if (data.Length < 44 || System.Text.Encoding.ASCII.GetString(data, 0, 4) != "RIFF") return data;
    var rate = BitConverter.ToInt32(data, 24); var channels = BitConverter.ToInt16(data, 22);
    byte[] pcm = [];
    for (var pos = 12; pos + 8 <= data.Length;)
    {
        var id = System.Text.Encoding.ASCII.GetString(data, pos, 4); var length = BitConverter.ToInt32(data, pos + 4);
        if (id == "data") { pcm = data[(pos + 8)..Math.Min(data.Length, pos + 8 + length)]; break; }
        pos += 8 + length + (length & 1);
    }
    var n = pcm.Length / 2 / Math.Max(1, (int)channels);
    var src = new short[n]; for (var i = 0; i < n; i++) src[i] = BitConverter.ToInt16(pcm, i * 2 * channels);
    if (rate == 16000) { var o = new byte[n * 2]; Buffer.BlockCopy(src, 0, o, 0, o.Length); return o; }
    var m = (int)((long)n * 16000 / rate); var outp = new byte[m * 2];
    for (var i = 0; i < m; i++)
    {
        var x = (double)i * rate / 16000; var k = (int)x; var f = x - k;
        var v = k + 1 < n ? src[k] * (1 - f) + src[k + 1] * f : src[Math.Min(k, n - 1)];
        BitConverter.TryWriteBytes(outp.AsSpan(i * 2), (short)Math.Round(v));
    }
    return outp;
}

// PCM samples as the Basic Audio Object a microphone gives.
static string Bao(byte[] pcm, int rate)
{
    var qualifier = new AudioQualifier
    {
        AudioQualifierID = Guid.NewGuid().ToString(),
        Formats = new AudioFormats { ContentFormat = new AudioContentFormat { RawData = new AudioRawData { SampleSpace = new Pcm { SamplingFrequency = rate, Precision = 16 } } } },
        Attributes = new AudioAttributes { Source = "Real", Device = new AudioDevice { DeviceRole = "Capture", DeviceType = "Microphone", CaptureConfiguration = new CaptureConfiguration { ChannelCount = 1, SamplingMode = "Mono" } } }
    };
    return MpaiJson.ToJson(BasicAudioObject.FromData(pcm, qualifier));
}

// The text of a Message (MMM-MSG-V3.0) wherever the Item read holds it.
static string? MessageText(JsonNode? n) => n switch
{
    JsonObject o when (string?)o["Header"] == "MMM-MSG-V3.0" => Taxis.TextOf(o),
    JsonObject o => o.Select(kv => MessageText(kv.Value)).FirstOrDefault(t => !string.IsNullOrEmpty(t)),
    JsonArray a => a.Select(MessageText).FirstOrDefault(t => !string.IsNullOrEmpty(t)),
    _ => null
};

// THE CITY AND THE PROVING GROUND AS AN OFFLINE MAP OF THE CAV: way points at the junctions of the streets and at their ends, a road segment each way between neighbours (one lane each
// way, 50 km/h), in the world's frame (east and north metres from the centre of the Metaverse Square): the streets of the city round the Square (world.json "city") and those of the
// Proving Ground's Town, which Street y=-66 joins. The places a passenger may ask for are named: those of the Proving Ground (on its frame here, moved to the world's) and the Taxi Rank.
static class CityMap
{
    // The places are the Geometry Service's: asked of it by a Message (Program: AskPlaces); with none to answer, what world.json records of them, which is what the Service itself reads.
    public static RoadMap Of(JsonObject world, JsonObject env, IReadOnlyList<Geometry.Place>? places = null, IReadOnlyList<(string Name, double X, double Y)>? entrances = null)
    {
        places ??= Geometry.Places(world);
        var Names = places.GroupBy(p => (p.X, p.Y)).ToDictionary(g => g.Key, g => g.Last());
        var roads = env["roads"]!.AsArray().OfType<JsonObject>().Where(r => (string?)r["kind"] == "urban").ToList();
        if (world["city"]?["roads"] is JsonArray city) roads.AddRange(city.OfType<JsonObject>());
        var streets = roads.Select(r => r["centreline"]!.AsArray().Select(p => (X: (double)p![0]!, Y: (double)p[1]!)).ToArray()).ToList();
        bool On((double X, double Y) p, (double X, double Y)[] s) =>
            Math.Abs(s[0].X - s[1].X) < 1e-6 ? Math.Abs(p.X - s[0].X) < 1e-6 && p.Y >= Math.Min(s[0].Y, s[1].Y) - 1e-6 && p.Y <= Math.Max(s[0].Y, s[1].Y) + 1e-6
                                             : Math.Abs(p.Y - s[0].Y) < 1e-6 && p.X >= Math.Min(s[0].X, s[1].X) - 1e-6 && p.X <= Math.Max(s[0].X, s[1].X) + 1e-6;
        var corners = streets.SelectMany(s => s).Distinct().ToList();
        var crossings = (from a in streets from b in streets where Math.Abs(a[0].X - a[1].X) < 1e-6 && Math.Abs(b[0].Y - b[1].Y) < 1e-6
                         let p = (X: a[0].X, Y: b[0].Y) where On(p, a) && On(p, b) select p).ToList();
        var fronts = places.Select(p => (p.X, p.Y)).Where(p => streets.Any(s => On(p, s)));      // a place on a road is a point of it (the front of a home)
        var points = corners.Concat(crossings).Concat(fronts).Distinct().ToList();
        // A PUBLIC DOOR FAR FROM EVERY CORNER has a point of its own on the street beside it (2026-12-28: MMM mall, 9 m from Rank Street, was not on the map, and the taxi only talked)
        foreach (var e in entrances ?? [])
        {
            double From((double X, double Y) p) => Math.Sqrt(Math.Pow(p.X - e.X, 2) + Math.Pow(p.Y - e.Y, 2));
            var corner = points.OrderBy(From).First();      // a corner that already has a name (the Taxi Rank) cannot take the building's too
            if ((From(corner) <= 15 && !Names.ContainsKey(corner)) || places.Any(q => string.Equals(q.Name, e.Name, StringComparison.OrdinalIgnoreCase))) continue;
            var beside = streets.SelectMany(s => s.Zip(s.Skip(1), (a, b) => (X: Math.Clamp(e.X, Math.Min(a.X, b.X), Math.Max(a.X, b.X)), Y: Math.Clamp(e.Y, Math.Min(a.Y, b.Y), Math.Max(a.Y, b.Y)))))
                                .OrderBy(From).First();
            if (From(beside) <= 15) points.Add(beside);
        }
        string Id((double X, double Y) p) => $"J{p.X.ToString(CultureInfo.InvariantCulture)}_{p.Y.ToString(CultureInfo.InvariantCulture)}";
        // the point of the roads nearest to the entrance of a public building (within 15 m) is the building's, if the places did not name it already
        var entered = new Dictionary<(double X, double Y), string>();
        foreach (var e in entrances ?? [])
            if (points.OrderBy(p => Math.Sqrt(Math.Pow(p.X - e.X, 2) + Math.Pow(p.Y - e.Y, 2))).First() is var near && Math.Sqrt(Math.Pow(near.X - e.X, 2) + Math.Pow(near.Y - e.Y, 2)) <= 15
                && !Names.ContainsKey(near) && !places.Any(q => string.Equals(q.Name, e.Name, StringComparison.OrdinalIgnoreCase))) entered[near] = e.Name;
        var wayPoints = points.Select(p => new WayPoint(Id(p), p.X, p.Y, Names.GetValueOrDefault(p)?.Name ?? entered.GetValueOrDefault(p), Names.GetValueOrDefault(p)?.Aliases)).ToList();
        // WHAT THE MAP KNOWS OF EACH ROAD BEYOND LENGTH AND LIMIT (2026-12-18, the Routes by criterion): the traffic lights at its end (the junctions of the world's signals) and the buildings along it
        // (those of the world within 30 m of it). Of greenery the world has no data: the map states none, and the CAV says so when asked for the Route with more green.
        var lit = (env["signals"] as JsonArray ?? []).OfType<JsonObject>().Select(g => (X: (double)g["junction"]![0]!, Y: (double)g["junction"]![1]!)).Distinct().ToList();
        var built = (world["buildings"] as JsonArray ?? []).OfType<JsonObject>().Select(b => (X: (double)b["x"]!, Y: (double)b["y"]!)).ToList();
        double Near((double X, double Y) q, (double X, double Y) a, (double X, double Y) b)
        {
            var (dx, dy) = (b.X - a.X, b.Y - a.Y); var l2 = dx * dx + dy * dy;
            var t = l2 <= 0 ? 0 : Math.Clamp(((q.X - a.X) * dx + (q.Y - a.Y) * dy) / l2, 0, 1);
            return Math.Sqrt(Math.Pow(q.X - (a.X + t * dx), 2) + Math.Pow(q.Y - (a.Y + t * dy), 2));
        }
        Dictionary<string, double> Features((double X, double Y) from, (double X, double Y) to) => new()
        {
            ["Lights"] = lit.Any(g => Math.Abs(g.X - to.X) < 1 && Math.Abs(g.Y - to.Y) < 1) ? 1 : 0,
            ["Buildings"] = built.Count(b => Near(b, from, to) <= 30)
        };
        var segments = new List<RoadSegment>();
        foreach (var s in streets)
        {
            var along = points.Where(p => On(p, s)).OrderBy(p => Math.Abs(s[0].X - s[1].X) < 1e-6 ? p.Y : p.X).ToList();
            foreach (var (a, b) in along.Zip(along.Skip(1)))
            {
                segments.Add(new RoadSegment($"S{Id(a)}-{Id(b)}", Id(a), Id(b), Math.Round(50 / 3.6, 3), 1, Features(a, b)));
                segments.Add(new RoadSegment($"S{Id(b)}-{Id(a)}", Id(b), Id(a), Math.Round(50 / 3.6, 3), 1, Features(b, a)));
            }
        }
        return new RoadMap("City-and-ProvingGround", 45.0703, 7.6869, wayPoints, segments);
    }
}

// THE RIDE: who is on board - the passenger's User, its Persona and the M-Location the Persona is in - and the Messages said to each passenger, numbered "Taxi-<User>-<n>".
sealed class Rider(string persona, string loc, (double X, double Y) seat)
{
    public readonly string Persona = persona;
    public volatile string Loc = loc;
    public readonly (double X, double Y) Seat = seat;
}

sealed class Ride
{
    // THE CAV GOES BY ITSELF (2026-12-30: "i wanted the cav to go back. i did not say with me"): the owner who sent it, with nobody on board
    public volatile string? Alone;
    public int SaidAtOrder;                            // what the CAV had said when it was sent: its next words are the Routes it proposes
    public Func<string, string?>? PlaceIn;             // the place of the map that some words name
    public Func<string, string?>? ThereAlready;        // the place asked for, when the CAV already stands at it
    public readonly System.Collections.Concurrent.ConcurrentDictionary<string, Rider> Riders = new(StringComparer.OrdinalIgnoreCase);     // the passengers on board, by User
    public volatile bool Boarded;                      // somebody has got on: the drive may start
    public void Board(string user, Rider rider) { Riders[user] = rider; Boarded = true; }
    // ONE FARE, ONE RIDE (2026-12-30: "i should pay every time a get onboard a taxi"): who has paid and not yet got out; getting out ends what was paid for.
    public readonly HashSet<string> Paid = [];
    public bool Leave(string user) { Paid.Remove(user); return Riders.TryRemove(user, out _); }
    // who sits where, written on the Vehicle Item at every change
    public async Task Keep(MmmClient process, string vehicle)
    {
        var list = new JsonArray(Riders.Select(r => (JsonNode)new JsonObject { ["User"] = r.Key, ["Persona"] = r.Value.Persona, ["Seat"] = new JsonArray(r.Value.Seat.X, r.Value.Seat.Y) }).ToArray());
        var r0 = await process.PerformAsync("Property Change", Uc2.C(vehicle, with: [Taxis.Passengers(vehicle, list.ToJsonString())]));
        if (r0.Http != 200) Console.WriteLine($"  who is on board could not be written on {vehicle}: {r0.Http} {r0.Response.PaStatus?.Detail}");
    }
    // the seat a User has, else the first free one; none when all are taken
    public (double X, double Y)? SeatFor(string user, bool personal, bool owner)
    {
        if (Riders.TryGetValue(user, out var has)) return has.Seat;
        (double X, double Y)[] seats = personal ? [Taxis.FrontRightSeat, Taxis.Seat, Taxis.RearLeftSeat] : [Taxis.Seat, Taxis.RearLeftSeat, Taxis.FrontRightSeat];
        if (personal && owner) seats = [Taxis.FrontSeat, .. seats];
        foreach (var s in seats) if (!Riders.Values.Any(r => r.Seat == s)) return s;
        return null;
    }
    public volatile bool HaltNow;                      // a passenger's stop the car did not obey: the drive ends where it is
    public volatile bool StopAsked;                    // the HCI A-User made the CAV stop at the passenger's order
    public HashSet<string> Seen = [];
    public Dictionary<string, string> Wanted = [];      // what a passenger asked before being on board
    private readonly Dictionary<string, int> replies = [];
    public readonly long Run = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
    public async Task<int> Tell(MmmClient process, string to, JsonObject what)
    {
        int n; lock (replies) n = replies[to] = replies.GetValueOrDefault(to) + 1;
        // named for this run of the CAV (2026-11-29: a new driver numbered from 1 again over the Messages of the one before, which the passenger's page had already counted)
        var msg = $"Taxi-{to}-{Run}-{n}";
        return (await process.PerformAsync("MM-Send", Uc2.C(msg, to: to, with: [Taxis.Message(msg, what.ToJsonString())]))).Http;
    }
    // after the drive: only the passenger's "out" is waited for
    public async Task Read(MmmClient process)
    {
        foreach (var (id, from) in await process.InboxAsync())
            if (Seen.Add(id) && Riders.ContainsKey(from) && (await process.ReadAsync(id)).Item is { } item && item.ToJsonString().Contains("\"out\"", StringComparison.OrdinalIgnoreCase)) Leave(from);
    }
}

// THE NAME THE CAV SAYS (2026-12-18, the user: "in the CAV I am not LeonardoChiariglione, I am Leo"): the owner is called by the name its H-User has in the M-Instance, which the world gives with --call-owner.
file static class CallName
{
    public static string Owner = "", Called = "";
    public static string Of(string user) => string.Equals(user, Owner, StringComparison.OrdinalIgnoreCase) && Called.Length > 0 ? Called : user;
}

// The Module that speaks the CAV's announcements: kept, so that the voice is loaded once.
file static class VoiceHolder { public static Mpai.Aif.Api.AimModule? Announcer; }
