using System.Text;
using System.Text.Json.Nodes;
using Mpai.Mmm;
using Mpai.Mmm.Client;
using Microsoft.AspNetCore.Builder;
using Mpai.Mmm.Server;

namespace Mpai.Aif.Tests;

// THE WORLD OF THE MMM (AllApps/MMM/World/world.json, the glTF buildings): the Metaverse Square, the MPAI building (a public atrium, and wings of rooms: the members', the offices of MPAI, the meeting rooms of the groups), a library and a cafe. A building is a Location,
// its rooms are Locations in it, a door is a Right: MPAI gives it to the Users it invites, for the meeting - the rights carry the period of the meeting and are
// withdrawn when it ends - and the others are refused (403). All through the MMM-API, as the browser client does it.
[Trait("Group", "Fast")]
[Trait("Blocks", "Yes")]
[Collection("MmmMeeting")]                       // they share the static state of the Meeting: one at a time
public class MmmWorldTests
{
    private static JsonObject Profile(string name) => new()
    {
        ["Header"] = "MMM-PPR-V3.0", ["MInstanceID"] = "MI1", ["humanID"] = $"{name}-human", ["PersonalProfileID"] = $"Profile-{name}-human",
        ["PersonalProfile"] = new JsonObject
        {
            ["Data"] = new JsonArray(new JsonObject { ["FirstName"] = name }),
            ["Processes"] = new JsonArray(new JsonObject
            {
                ["ProcessIDOrProcess"] = new JsonArray(new JsonObject { ["ProcessID"] = name }),
                ["PersonaIDOrPersona"] = new JsonArray(new JsonObject { ["PersonaID"] = $"{name}-Persona" })
            })
        }
    };

    // A User of the world: it registers and its Persona arrives at the Square.
    private static async Task<MmmClient> Arrive(HttpClient http, string name)
    {
        var reg = await new MmmClient(http, $"{name}-human").PerformAsync("Register", new Complements { With = [Profile(name)] });
        var user = new MmmClient(http, name, reg.Tokens[name]);
        Assert.Equal(200, (await user.PerformAsync("MM-Add", Uc2.C($"{name}-Persona", at: "MVS", with: Uc2.SpatialAttitude($"SA-{name}", 3, 0)))).Http);
        return user;
    }

    private const string Building = "Atrium", Wing = "MeetingsWing";     // the atrium is public; the wing and the room are MPAI's

    private static Task<MmmClient.Result> Go(MmmClient u, string from, string to, double x = 0, double y = 0) =>
        u.PerformAsync("MM-Move", Uc2.C($"{u.ProcessID}-Persona", from: from, to: to, with: Uc2.SpatialAttitude($"SA-{u.ProcessID}-{to}", x, y)));

    private static async Task<Dictionary<string, string>> AskSeat(MmmClient u, MeetingServices services)
    {
        var id = $"Join-{u.ProcessID}-{Guid.NewGuid():N}";
        await u.PerformAsync("MM-Send", Uc2.C(id, to: Meeting.BuildingService, with: Uc2.Message(id, Meeting.JoinText($"{u.ProcessID}-Persona"))));
        await services.PumpAsync();
        return Meeting.ParseSeat(Meeting.TextOf((await u.ReadAsync($"Seat-{id}")).Item)!.Replace("not invited", "seat=none").Replace("the meeting is over", "over=1"));
    }

    private static Task<MmmClient.Result> Capture(MmmClient u, string at) => u.PerformAsync("MM-Capture", Uc2.C(at: at, with: new JsonObject
    {
        ["Header"] = "OSD-OPV-V1.5", ["PointOfViewID"] = "POV", ["CartPosition"] = new JsonArray(0.0, 0.0, 1.6), ["Orientation"] = new JsonArray(0.0, 0.0, 0.0)
    }));

    private sealed class Running : IAsyncDisposable
    {
        public MInstance M = new(Repository.Schemas);
        public WebApplication? App;
        public HttpClient Http = null!;
        public MeetingServices Services = null!;
        public Func<DateTimeOffset>? Clock;
        public async Task StartAsync(DateTimeOffset? endsAt)
        {
            World.Setup(M, Repository.Root);
            if (Clock is not null) M.Clock = Clock;
            M.DefaultModels = ["Persona1.glb", "Persona2.glb"];
            App = MmmServer.Build(M, "http://127.0.0.1:0");
            await App.StartAsync();
            Http = new HttpClient { BaseAddress = new Uri(App.Urls.First()) };
            Services = new MeetingServices(Http, M) { EndsAt = endsAt };
            if (Clock is not null) Services.Clock = Clock;
            Services.Preinvite(["Anna", "Bruno"]);               // Anna is the convener
            await Services.StartAsync();
            await Services.PumpAsync(); await Services.PumpAsync();
        }
        public async ValueTask DisposeAsync() { Http?.Dispose(); if (App is not null) await App.DisposeAsync(); Meeting.Reset(); }
    }

    // THE TAXIS AND THEIR SERVICE (2026-11-28, M3329): the taxis are Items of the Taxi Service at the bays of the rank, Free. A CAV Process hires one by a Message to the Service
    // (MM-Send "hire"), is answered with the taxi it is given and may then move it (a Right) - and no other; when every taxi is out, "busy". Released, the taxi is back at its bay,
    // Free, and the Process may no longer move it; hired again by the same Process, it may.
    [Fact]
    public async Task ATaxiIsAnItemThatTheTaxiServiceHiresToACavProcessAndTakesBack()
    {
        await using var w = new Running();
        await w.StartAsync(DateTimeOffset.UtcNow.AddHours(2));
        Assert.Equal(3, Taxis.Bays.Count);
        foreach (var (id, x, y, _) in Taxis.Bays)
        {
            var t = w.M.Get(id)!;
            Assert.Equal(("Object", Taxis.Service, "MVS", "Free"), (t.Kind, t.Holder, t.Location, (string?)t.Properties["Occupancy"]));
            Assert.EndsWith("taxi.glb", t.Model);
        }
        var service = new TaxiService(w.Http, w.M);
        var cav = new Dictionary<string, MmmClient>();
        foreach (var n in new[] { "CavA", "CavB", "CavC", "CavD" }) cav[n] = await Arrive(w.Http, n);
        var asked = 0;
        async Task<string> Ask(string who, string text)
        {
            var before = w.M.Inbox(who).Count;
            Assert.Equal(200, (await cav[who].PerformAsync("MM-Send", Uc2.C($"Msg-{who}-{++asked}", to: Taxis.Service, with: [Taxis.Message($"Msg-{who}-{asked}", text)]))).Http);
            await service.PumpAsync();
            var inbox = w.M.Inbox(who); Assert.Equal(before + 1, inbox.Count);
            return Taxis.TextOf(w.M.Get(inbox[^1])!.Body);
        }
        Task<MmmClient.Result> Drive(string who, string taxi, double x, double y) =>
            cav[who].PerformAsync("MM-Move", Uc2.C(taxi, from: "MVS", to: "MVS", with: Taxis.Place($"SA-{who}-{taxi}-{++asked}", x, y, 180)));

        Assert.Equal(403, (await Drive("CavA", "Taxi-3", -9, -50)).Http);            // not hired: not its to move
        Assert.Equal("Taxi-3", await Ask("CavA", "hire"));
        Assert.Equal("Occupied", (string?)w.M.Get("Taxi-3")!.Properties["Occupancy"]);
        Assert.Equal(200, (await Drive("CavA", "Taxi-3", -9, -50)).Http);
        Assert.Equal(403, (await Drive("CavB", "Taxi-3", -9, -52)).Http);            // another CAV Process may not
        Assert.Equal("Taxi-2", await Ask("CavB", "hire"));
        Assert.Equal("Taxi-1", await Ask("CavC", "hire"));
        Assert.Equal("busy", await Ask("CavD", "hire"));
        Assert.Equal("not yours", await Ask("CavD", "release Taxi-3"));
        // nor may a CAV Process give itself the Right to move a taxi: it is given by the Process holding the taxi
        var self = Taxis.DrivePA("Taxi-1");
        Assert.Equal(403, (await cav["CavD"].PerformAsync("Rights Change", Uc2.C("CavD", with: [self, Uc2.Rights("CavD-Self", "May", "Granted", Taxis.DriveID("Taxi-1"))]))).Http);

        Assert.Equal("released", await Ask("CavA", "release Taxi-3"));
        var back = w.M.Get("Taxi-3")!; var bay = Taxis.Bays[2];
        Assert.Equal(("MVS", "Free"), (back.Location, (string?)back.Properties["Occupancy"]));
        Assert.Equal(bay.Y, (double)back.SpatialAttitude!["Position"]!["CartPosition"]![1]!);
        Assert.Equal(403, (await Drive("CavA", "Taxi-3", -9, -50)).Http);            // released: no longer
        Assert.Equal("Taxi-3", await Ask("CavA", "hire"));                             // hired again by the same Process: it may again
        Assert.Equal(200, (await Drive("CavA", "Taxi-3", -9, -50)).Http);
        Assert.Equal(new Dictionary<string, string> { ["Taxi-3"] = "CavA", ["Taxi-2"] = "CavB", ["Taxi-1"] = "CavC" }, service.Hired);

        // NOTHING IS PUT WHERE SOMETHING IS (RULES.md W59, 2026-12-31): the road a taxi pulls out on, and the bay it comes back to
        var sq = World.Load(Repository.Root)["square"]!; var (sx, sy) = ((double)sq["x"]!, (double)sq["y"]!);
        bool Clear(string who, double x, double y, string car) => (bool)Spatial.Clear(w.M, who, FormattableString.Invariant($"{x + sx} {y + sy} 180 {car}"))!["Clear"]!;
        Assert.True(Clear("CavA", -9, -50, "Taxi-3"));             // where it is: not in its own way
        Assert.False(Clear("CavB", -9, -50, "Taxi-2"));            // in the way of another taxi
        Assert.False(Clear("CavB", -9, -50, "Taxi-3"));            // whoever does not drive it cannot say it is its own
        Assert.True(Clear("CavB", -9, -42, "Taxi-2"));
        w.M.AddItem("Persona-InTheBay", "OSD-3DO-V1.5", "CavD", "MVS", bay.X, bay.Y, kind: "Persona");
        Assert.Equal("released", await Ask("CavA", "release Taxi-3"));
        double TaxiAt() => (double)w.M.Get("Taxi-3")!.SpatialAttitude!["Position"]!["CartPosition"]![1]!;
        Assert.Equal(-50, TaxiAt());                                      // the others are at their bays: no room, it stays where its ride ended, and is not hired
        Assert.Equal("Occupied", (string?)w.M.Get("Taxi-3")!.Properties["Occupancy"]);
        w.M.Get("Persona-InTheBay")!.SpatialAttitude = Taxis.Place("SA-away", bay.X + 6, bay.Y, 0);
        await service.PumpAsync();
        Assert.Equal(bay.Y, TaxiAt());
        Assert.Equal("Free", (string?)w.M.Get("Taxi-3")!.Properties["Occupancy"]);
        // with a neighbour out, it stands beside whoever is in its bay
        Assert.Equal("Taxi-3", await Ask("CavA", "hire")); Assert.Equal(200, (await Drive("CavA", "Taxi-3", -9, -50)).Http); Assert.Equal(200, (await Drive("CavB", "Taxi-2", -9, -58)).Http);
        w.M.Get("Persona-InTheBay")!.SpatialAttitude = Taxis.Place("SA-again", bay.X, bay.Y, 0);
        Assert.Equal("released", await Ask("CavA", "release Taxi-3"));
        Assert.InRange(TaxiAt() - bay.Y, 3, 3.5);
    }

    // THE GEOMETRY SERVICE (2026-12-12, the user: "the CAV should check with the MMM Geometry Service to know where the Proving Ground is"): a Process asks it with a Message. "places"
    // gives every place of the world - the Apartment, the Stadium, the Taxi Rank, the Proving Ground's - and "where the proving ground" the one the words name: the Entrance Plaza, where
    // the road from the city enters, with "Proving Ground" among its aliases; words that name nothing are "unknown".
    [Fact]
    public async Task TheGeometryServiceAnswersTheCavWhereThePlacesAre()
    {
        await using var w = new Running();
        await w.StartAsync(DateTimeOffset.UtcNow.AddHours(2));
        var service = new GeometryService(w.Http, w.M, World.Load(Repository.Root));
        var cav = await Arrive(w.Http, "CavG");
        var n = 0;
        async Task<string> Ask(string text)
        {
            Assert.Equal(200, (await cav.PerformAsync("MM-Send", Uc2.C($"Msg-CavG-{++n}", to: Geometry.Service, with: [Taxis.Message($"Msg-CavG-{n}", text)]))).Http);
            await service.PumpAsync();
            return Taxis.TextOf(w.M.Get(w.M.Inbox("CavG")[^1])!.Body);
        }
        var all = System.Text.Json.Nodes.JsonNode.Parse(await Ask("places"))!.AsArray().Select(Geometry.Place.From).OfType<Geometry.Place>().ToList();
        Assert.Contains(all, p => p.Name == "Apartment" && p.LocationObject == "Apartment");
        Assert.Contains(all, p => p.Name == "Stadium" && p.LocationObject is null);
        Assert.Contains(all, p => p.Name == "Taxi Rank");
        var plaza = Assert.Single(all, p => p.Name == "Entrance Plaza");
        Assert.Contains("Proving Ground", plaza.Aliases);
        var told = Geometry.Place.From(System.Text.Json.Nodes.JsonNode.Parse(await Ask("where take me to the proving ground please")));
        Assert.Equal("Entrance Plaza", told!.Name); Assert.Equal(plaza.X, told.X); Assert.Equal(plaza.Y, told.Y);
        Assert.Equal("Stadium", Geometry.Place.From(System.Text.Json.Nodes.JsonNode.Parse(await Ask("where the stadium")))!.Name);
        Assert.Equal("unknown", await Ask("where Atlantis"));
    }

    // THE FARE (2026-11-28, the author: 10,000 MV$ at registration, a taxi ride is 5 MV$): a User registers with a Wallet of 10,000 MV$; it pays the fare to the Taxi Service with
    // Transact, and the MV$ pass from its Wallet to the Service's; a payment greater than the Wallet is refused and moves nothing; a User may not pay from another's Wallet. The CAV
    // Process that drives a taxi asks the Service "paid <User>": "paid" once - the fare is then used - and "not paid" for a User that did not pay, or for a fare used already.
    [Fact]
    public async Task AUserHasAWalletOfMvAndPaysTheTaxiFareToTheTaxiService()
    {
        await using var w = new Running();
        await w.StartAsync(DateTimeOffset.UtcNow.AddHours(2));
        var service = new TaxiService(w.Http, w.M);
        var anna = await Arrive(w.Http, "Anna"); var bruno = await Arrive(w.Http, "Bruno"); var cav = await Arrive(w.Http, "CavA");
        Assert.Equal(MInstance.StartingMV, w.M.Balance(MInstance.WalletOf("Anna")));
        Assert.Equal(0m, w.M.Balance(MInstance.WalletOf(Taxis.Service)));
        var n = 0;
        async Task<string> Ask(string text)
        {
            var before = w.M.Inbox("CavA").Count;
            Assert.Equal(200, (await cav.PerformAsync("MM-Send", Uc2.C($"Msg-CavA-{++n}", to: Taxis.Service, with: [Taxis.Message($"Msg-CavA-{n}", text)]))).Http);
            await service.PumpAsync();
            return Taxis.TextOf(w.M.Get(w.M.Inbox("CavA")[^1])!.Body);
        }
        Assert.Equal("Taxi-3", await Ask("hire"));
        Assert.Equal("not paid", await Ask("paid Anna"));

        Assert.Equal(200, (await anna.PerformAsync("Transact", Uc2.C(with: [Taxis.FareTransaction("Fare-Anna-1", "Anna")]))).Http);
        Assert.Equal(MInstance.StartingMV - Taxis.Fare, w.M.Balance(MInstance.WalletOf("Anna")));
        Assert.Equal(Taxis.Fare, w.M.Balance(MInstance.WalletOf(Taxis.Service)));
        Assert.Equal("paid", await Ask("paid Anna"));
        Assert.Equal("not paid", await Ask("paid Anna"));                              // the fare is used: one ride

        var big = Taxis.FareTransaction("Fare-Anna-2", "Anna");
        big["SenderData"]!["SToSPValues"]![0]!["Value"]!["Amount"] = 20000;
        Assert.Equal(409, (await anna.PerformAsync("Transact", Uc2.C(with: [big]))).Http);       // more than the Wallet has: nothing moves
        Assert.Equal(MInstance.StartingMV - Taxis.Fare, w.M.Balance(MInstance.WalletOf("Anna")));
        var other = Taxis.FareTransaction("Fare-Bruno-1", "Bruno");
        other["SenderData"]!["SenderID"] = "Bruno"; other["SenderData"]!["SenderWalletID"] = MInstance.WalletOf("Anna");
        Assert.Equal(403, (await bruno.PerformAsync("Transact", Uc2.C(with: [other]))).Http);    // Bruno may not pay from Anna's Wallet
        Assert.Equal(MInstance.StartingMV, w.M.Balance(MInstance.WalletOf("Bruno")));
        Assert.Equal(200, (await anna.ReadAsync(MInstance.WalletOf("Anna"))).Http);              // a User reads its own Wallet
        Assert.Equal(403, (await bruno.ReadAsync(MInstance.WalletOf("Anna"))).Http);             // and no other's

        // THE SERVICE STARTED AGAIN (2027-01-01, the user: "leo is on the taxi but it was not asked to pay"): the fare used before is not good for another ride; a new one is, once
        service = new TaxiService(w.Http, w.M);
        Assert.Equal("not paid", await Ask("paid Anna"));
        Assert.Equal(200, (await anna.PerformAsync("Transact", Uc2.C(with: [Taxis.FareTransaction("Fare-Anna-3", "Anna")]))).Http);
        Assert.Equal("paid", await Ask("paid Anna"));
        Assert.Equal("not paid", await Ask("paid Anna"));
    }

    // THE CITY ROUND THE SQUARE (2026-11-28, M3329): a grid of streets with buildings on both sides, and the taxi rank. No building stands on a street; Rank Street goes from the
    // south edge of the Square to the first street; the bays of the rank are on its lay-by, free; the campus (the Square and its buildings) is inside the grid; the files are glTF.
    [Fact]
    public void TheCityIsAGridOfStreetsWithTheTaxiRankOnTheSquare()
    {
        var world = World.Load(Repository.Root);
        var city = world["city"]!.AsObject();
        double[] R(JsonNode n) => n.AsArray().Select(v => (double)v!).ToArray();
        var solids = city["solids"]!.AsArray().Select(R).ToList();
        bool Overlaps(double[] a, double[] b) => a[0] < b[2] && b[0] < a[2] && a[1] < b[3] && b[1] < a[3];
        foreach (var road in city["roads"]!.AsArray().OfType<JsonObject>())
        {
            var line = road["centreline"]!.AsArray().Select(R).ToArray(); var half = (double)road["laneWidth"]! * (int)road["lanes"]! / 2;
            for (var i = 1; i < line.Length; i++)
            {
                var box = new[] { Math.Min(line[i - 1][0], line[i][0]) - half, Math.Min(line[i - 1][1], line[i][1]) - half, Math.Max(line[i - 1][0], line[i][0]) + half, Math.Max(line[i - 1][1], line[i][1]) + half };
                Assert.DoesNotContain(solids, s => Overlaps(s, box));
            }
        }
        var square = world["square"]!; var edge = (double)square["y"]! - (double)square["size"]! / 2;
        var rank = city["roads"]!.AsArray().OfType<JsonObject>().Single(r => (string?)r["id"] == "Rank-Street")["centreline"]!.AsArray().Select(R).ToArray();
        Assert.Equal(edge, rank[0][1]);
        Assert.Contains(city["roads"]!.AsArray().OfType<JsonObject>(), r => (string?)r["id"] == $"Street-{(int)rank[^1][1]}");
        var tr = city["taxiRank"]!; var lay = R(tr["layby"]!);
        Assert.Equal(3, tr["bays"]!.AsArray().Count);
        foreach (var b in tr["bays"]!.AsArray())
        {
            var (x, y) = ((double)b!["x"]!, (double)b["y"]!);
            Assert.InRange(x, lay[0], lay[2]); Assert.InRange(y, lay[1], lay[3]);
            Assert.DoesNotContain(solids, s => Overlaps(s, new[] { x - 1, y - 2.3, x + 1, y + 2.3 }));
        }
        var ext = R(city["extent"]!);
        foreach (var b in world["buildings"]!.AsArray()) { Assert.InRange((double)b!["x"]!, ext[0], ext[2]); Assert.InRange((double)b["y"]!, ext[1], ext[3]); }
        foreach (var f in new[] { (string)city["model"]!, (string)tr["taxiModel"]! })
            Assert.Equal("glTF", Encoding.ASCII.GetString(File.ReadAllBytes(Path.Combine(Repository.Root, "AllApps", "MMM", "Viewer", f)), 0, 4));
    }

    // What the viewer reads: the buildings and their doors are where the Locations are, a walker can pass a door, a seat is in its room, the glTF files are glTF.
    [Fact]
    public void TheWorldFileAgreesWithTheLocationsAndTheBuildingsAreGltf()
    {
        var world = World.Load(Repository.Root);
        var m = new MInstance(Repository.Schemas);
        World.Setup(m, Repository.Root);
        try
        {
            bool Blocked(double x, double y, IEnumerable<double[]> solids) => solids.Any(r => x > r[0] - 0.3 && x < r[2] + 0.3 && y > r[1] - 0.3 && y < r[3] + 0.3);
            foreach (var b in world["buildings"]!.AsArray().OfType<JsonObject>())
            {
                var id = (string)b["id"]!;
                Assert.NotNull(m.Get(id));
                var solids = b["solids"]!.AsArray().Select(r => r!.AsArray().Select(v => (double)v!).ToArray()).ToList();
                var doors = b["doors"]!.AsArray().OfType<JsonObject>().Concat(b["rooms"]!.AsArray().OfType<JsonObject>().Select(r => r["door"]).OfType<JsonObject>()).ToList();
                Assert.NotEmpty(doors);
                foreach (var d in doors)
                {
                    Assert.NotNull(m.Get((string)d["from"]!)); Assert.NotNull(m.Get((string)d["to"]!));
                    var (x, y, outside) = ((double)d["x"]!, (double)d["y"]!, (int)d["outside"]!);
                    var along = (string)d["axis"]! == "x" ? (1.0, 0.0) : (0.0, 1.0);
                    foreach (var t in new[] { -0.8, 0, 0.8 })                      // a walker (30 cm) passes the door: nothing of the walls is in the way, outside, in the opening or inside
                        Assert.False(Blocked(x + along.Item1 * t, y + along.Item2 * t, solids), $"{d["id"]}: blocked at {t}");
                }
                var glb = File.ReadAllBytes(Path.Combine(Repository.Root, "AllApps", "MMM", "Viewer", (string)b["model"]!));
                Assert.Equal("glTF", Encoding.ASCII.GetString(glb, 0, 4));
                var jsonLength = BitConverter.ToInt32(glb, 12);
                var gltf = JsonNode.Parse(Encoding.UTF8.GetString(glb, 20, jsonLength))!;
                Assert.Equal("2.0", (string?)gltf["asset"]!["version"]);
                Assert.NotEmpty(gltf["meshes"]!.AsArray());
                foreach (var r in b["rooms"]!.AsArray().OfType<JsonObject>())
                {
                    Assert.NotNull(m.Get((string)r["id"]!));
                    Assert.NotNull(m.Get((string)r["id"]!)!.Body);          // the room is a Location Object whose Attributes carry its Acoustic Profile
                    Assert.Equal("CAE-ACP-V1.0", (string?)m.Get((string)r["id"]!)!.Body!["LocationQualifier"]!["Attributes"]!["AcousticProfile"]!["Header"]);
                    var f = r["footprint"]!.AsArray().Select(v => (double)v!).ToArray();
                    foreach (var s in (r["seats"]?.AsArray() ?? []).OfType<JsonObject>())
                    {
                        Assert.NotNull(m.Get((string)s["id"]!));
                        Assert.InRange((double)s["x"]!, f[0], f[2]); Assert.InRange((double)s["y"]!, f[1], f[3]);
                    }
                }
            }
            Assert.True(Meeting.Seats.Length >= 8);                               // five humans, the Secretary, and room to spare
        }
        finally { Meeting.Reset(); }
    }

    [Fact]
    public async Task TheDoorIsARightThatTheMeetingGivesAndTheEndOfTheMeetingWithdraws()
    {
        await using var w = new Running();
        await w.StartAsync(DateTimeOffset.UtcNow.AddHours(2));
        var anna = await Arrive(w.Http, "Anna"); var bruno = await Arrive(w.Http, "Bruno"); var zed = await Arrive(w.Http, "Zed");

        // The atrium is public: anybody goes in. The wing of the meeting rooms is MPAI's: before anybody has been given anything, its door is shut to all.
        Assert.Equal(200, (await Go(zed, "MVS", Building, 0, 0)).Http);
        Assert.Equal(200, (await Go(anna, "MVS", Building, 0, 0)).Http);
        Assert.Equal(200, (await Go(bruno, "MVS", Building, 0, 0)).Http);
        Assert.Equal(403, (await Go(anna, Building, Wing, 0, 0)).Http);

        // Invited, a User asks for its seat and is given it, with the right to the doors for the meeting; the one that is not invited is told so, and the doors stay shut to it.
        var a = await AskSeat(anna, w.Services); var b = await AskSeat(bruno, w.Services); var z = await AskSeat(zed, w.Services);
        Assert.Equal("1", a["convener"]); Assert.False(b.ContainsKey("convener"));
        Assert.Equal("none", z["seat"]);
        Assert.Equal(403, (await Go(zed, Building, Wing)).Http);
        Assert.Equal(403, (await Go(zed, Building, Meeting.Room)).Http);

        // The rights carry the period of the meeting.
        var held = w.M.RightsOf("Anna").Where(r => r["RightsTime"] is not null).ToList();
        Assert.NotEmpty(held);
        foreach (var r in held)
        {
            var t = r["RightsTime"]!["SimpleTimeData"]![0]!;
            Assert.True((long)t["EndTime"]! > (long)t["StartTime"]!);
        }

        // Anna walks through the door of the wing, through the meeting room's, and sits: three Process Actions, each a Location behind a door or at the table.
        Assert.Equal(200, (await Go(anna, Building, Wing)).Http);
        Assert.Equal(200, (await Go(anna, Wing, Meeting.Room)).Http);
        Assert.Equal(200, (await anna.PerformAsync("MM-Move", Uc2.C("Anna-Persona", from: Meeting.Room, to: a["seat"],
            with: [MeetingServices.SeatedAt("SA-Anna-Seat", double.Parse(a["yaw"], System.Globalization.CultureInfo.InvariantCulture)), Meeting.SitPA("Anna-Persona", a["seat"]),
                   Uc2.Rights("Seat-Move-Anna-Persona", "May", "Acquired", Meeting.SitID("Anna-Persona", a["seat"]))]))).Http);
        Assert.Equal(200, (await Go(bruno, Building, Wing)).Http);
        Assert.Equal(200, (await Capture(anna, Meeting.Room)).Http);

        // The convener ends the meeting: every right of every participant is withdrawn.
        await anna.PerformAsync("MM-Send", Uc2.C("End-1", to: Meeting.BuildingService, with: Uc2.Message("End-1", "end")));
        await w.Services.PumpAsync();
        Assert.True(w.Services.Ended);
        Assert.Equal(403, (await Capture(anna, Meeting.Room)).Http);                        // the room is not hers to see any more
        Assert.Equal(200, (await Go(anna, a["seat"], "MVS", 13.5, 0)).Http);               // she leaves: the Square is open to all
        Assert.Equal(200, (await Go(bruno, Wing, "MVS", 13.5, 0)).Http);
        Assert.Equal(200, (await Go(anna, "MVS", Building)).Http);                          // the atrium is still open to them
        Assert.Equal(403, (await Go(anna, Building, Wing)).Http);                           // the wing is not: they cannot come in again
        Assert.Equal(200, (await Go(bruno, "MVS", Building)).Http);
        Assert.Equal(403, (await Go(bruno, Building, Wing)).Http);
        Assert.Equal("1", (await AskSeat(anna, w.Services)).GetValueOrDefault("over"));    // nor ask for a seat: the meeting is over
    }

    [Fact]
    public async Task OnlyTheConvenerEndsTheMeetingAndTheRightsEndWithItsTimeToo()
    {
        var now = DateTimeOffset.UtcNow;                                    // the time of this test: it is moved, not waited for
        await using var w = new Running { Clock = () => now };
        await w.StartAsync(now.AddHours(1));                                // a meeting of one hour
        var anna = await Arrive(w.Http, "Anna"); var bruno = await Arrive(w.Http, "Bruno");
        await AskSeat(anna, w.Services); await AskSeat(bruno, w.Services);

        await bruno.PerformAsync("MM-Send", Uc2.C("End-B", to: Meeting.BuildingService, with: Uc2.Message("End-B", "end")));
        await w.Services.PumpAsync();
        Assert.False(w.Services.Ended);                                     // Bruno is not the convener
        Assert.Equal(200, (await Go(bruno, "MVS", Building)).Http);
        Assert.Equal(200, (await Go(bruno, Building, Wing)).Http);
        Assert.Equal(200, (await Go(bruno, Wing, "MVS", 13.5, 0)).Http);

        now = now.AddMinutes(61);                                           // the period is over: the M-Instance no longer holds the rights, even before MPAI withdraws them
        Assert.Equal(200, (await Go(anna, "MVS", Building)).Http);
        Assert.Equal(403, (await Go(anna, Building, Wing)).Http);
        await w.Services.PumpAsync();                                       // and MPAI ends the meeting at its time
        Assert.True(w.Services.Ended);
    }

    // A SHARED SCREEN: the convener alone has the Right to place one in the meeting room; whoever has an Item in the room sees it, as its frames come; whoever is not in the room does not;
    // and it is over with the meeting.
    [Fact]
    public async Task OnlyTheConvenerSharesAScreenAndWhoIsInTheRoomSeesIt()
    {
        await using var w = new Running();
        await w.StartAsync(DateTimeOffset.UtcNow.AddHours(2));
        var anna = await Arrive(w.Http, "Anna"); var bruno = await Arrive(w.Http, "Bruno"); var zed = await Arrive(w.Http, "Zed");
        await AskSeat(anna, w.Services); await AskSeat(bruno, w.Services);
        foreach (var u in new[] { anna, bruno, zed }) Assert.Equal(200, (await Go(u, "MVS", Building)).Http);
        foreach (var u in new[] { anna, bruno }) { Assert.Equal(200, (await Go(u, Building, Wing)).Http); Assert.Equal(200, (await Go(u, Wing, Meeting.Room)).Http); }

        JsonObject Screen(string id) => new()
        {
            ["Header"] = "OSD-BVO-V1.5", ["MInstanceID"] = "MI1", ["BasicVisualObjectID"] = id,
            ["BasicVisualObjectData"] = new JsonArray(new JsonObject { ["DataURI"] = "ws://x/watch" })
        };
        Task<MmmClient.Result> Share(MmmClient u, string id) => u.PerformAsync("MM-Add", Uc2.C(id, at: Meeting.Room, with: Screen(id)));
        Assert.Equal(403, (await Share(bruno, "Screen-Bruno")).Http);                  // not the convener: no Right
        Assert.Equal(200, (await Share(anna, "Screen-Anna")).Http);                    // the convener's
        Assert.Equal(409, (await Share(bruno, "Screen-Bruno-2")).Http);              // one at a time in a room

        var ws = w.App!.Urls.First().Replace("http", "ws");
        using var feed = new System.Net.WebSockets.ClientWebSocket();
        await feed.ConnectAsync(new Uri($"{ws}/ws/v3.0/screen/Screen-Anna?token={w.M.TokenOf("Anna")}"), CancellationToken.None);
        using var watch = new System.Net.WebSockets.ClientWebSocket();
        await watch.ConnectAsync(new Uri($"{ws}/ws/v3.0/screen/Screen-Anna/watch?token={w.M.TokenOf("Bruno")}"), CancellationToken.None);
        using var outside = new System.Net.WebSockets.ClientWebSocket();
        await Assert.ThrowsAnyAsync<Exception>(() => outside.ConnectAsync(new Uri($"{ws}/ws/v3.0/screen/Screen-Anna/watch?token={w.M.TokenOf("Zed")}"), CancellationToken.None));   // not in the room

        // A message is one byte, which says what it is (1: a frame, 2: sound), and the data. The sound reaches whoever watches, in order, and so does the latest frame.
        var frame = new byte[] { 1, 0xFF, 0xD8, 1, 2, 3, 0xFF, 0xD9 };
        var sound1 = new byte[] { 2, 10, 0, 20, 0 }; var sound2 = new byte[] { 2, 30, 0, 40, 0 };
        foreach (var m in new[] { sound1, sound2, frame }) await feed.SendAsync(m, System.Net.WebSockets.WebSocketMessageType.Binary, true, CancellationToken.None);
        var received = new List<byte[]>();
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        while (received.Count < 3)
        {
            var got = new byte[64];
            var r = await watch.ReceiveAsync(got, limit.Token);
            received.Add(got.Take(r.Count).ToArray());
        }
        Assert.Equal([sound1, sound2, frame], received);                              // the sound as it was said, and the frame

        // In what MM-Capture returns, the screen is a Thing of Kind Screen, owned by Anna, streaming.
        var scene = (await Capture(bruno, Meeting.Room)).Response.Complements?.With?[0]?["ItemValueOrRef"]?[0]?["Things"]?.AsArray() ?? [];
        Assert.Contains(scene.OfType<JsonObject>(), t => (string?)t["Kind"] == "Screen" && (string?)t["Holder"] == "Anna" && (bool?)t["Streaming"] == true);

        // The convener ends the meeting: the screen is over.
        await anna.PerformAsync("MM-Send", Uc2.C("End-S", to: Meeting.BuildingService, with: Uc2.Message("End-S", "end")));
        await w.Services.PumpAsync();
        Assert.False(w.M.ScreenLive("Screen-Anna"));
    }

    // A SHARED SCREEN AS COMPRESSED VIDEO AND SOUND: the messages are the configuration of the video (3), its chunks (4: the second byte's bit 0 says a key frame), the configuration of the sound (5)
    // and its chunks (6). The server decodes nothing: it keeps the configurations and the video since the last key frame, so that a watcher that comes late starts from a key frame, not from
    // a picture that cannot be decoded; one that was there all the time has everything, in order.
    [Fact]
    public async Task CompressedVideoReachesWhoWatchesFromAKeyFrame()
    {
        await using var w = new Running();
        await w.StartAsync(DateTimeOffset.UtcNow.AddHours(2));
        var anna = await Arrive(w.Http, "Anna"); var bruno = await Arrive(w.Http, "Bruno");
        await AskSeat(anna, w.Services); await AskSeat(bruno, w.Services);
        foreach (var u in new[] { anna, bruno }) { Assert.Equal(200, (await Go(u, "MVS", Building)).Http); Assert.Equal(200, (await Go(u, Building, Wing)).Http); Assert.Equal(200, (await Go(u, Wing, Meeting.Room)).Http); }
        var screen = new JsonObject
        {
            ["Header"] = "OSD-BVO-V1.5", ["MInstanceID"] = "MI1", ["BasicVisualObjectID"] = "Screen-V",
            ["BasicVisualObjectData"] = new JsonArray(new JsonObject { ["DataURI"] = "ws://x/watch" })
        };
        Assert.Equal(200, (await anna.PerformAsync("MM-Add", Uc2.C("Screen-V", at: Meeting.Room, with: screen))).Http);
        var ws = w.App!.Urls.First().Replace("http", "ws");
        using var feed = new System.Net.WebSockets.ClientWebSocket();
        await feed.ConnectAsync(new Uri($"{ws}/ws/v3.0/screen/Screen-V?token={w.M.TokenOf("Anna")}"), CancellationToken.None);
        using var early = new System.Net.WebSockets.ClientWebSocket();
        await early.ConnectAsync(new Uri($"{ws}/ws/v3.0/screen/Screen-V/watch?token={w.M.TokenOf("Bruno")}"), CancellationToken.None);

        byte[] Chunk(byte kind, bool key, byte tag) => [kind, (byte)(key ? 1 : 0), 0, 0, 0, 0, 0, 0, 0, 0, tag, tag];
        byte[] cfgV = [3, (byte)'{', (byte)'}'], cfgS = [5, (byte)'{', (byte)'}'];
        var key1 = Chunk(4, true, 1); var delta1 = Chunk(4, false, 2); var key2 = Chunk(4, true, 3); var delta2 = Chunk(4, false, 4);
        byte[] sound = [6, 0, 0, 0, 0, 0, 0, 0, 0, 9, 9];
        async Task<List<byte[]>> Read(System.Net.WebSockets.ClientWebSocket s, int count)
        {
            var list = new List<byte[]>(); using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            while (list.Count < count) { var got = new byte[64]; var r = await s.ReceiveAsync(got, limit.Token); list.Add(got.Take(r.Count).ToArray()); }
            return list;
        }
        // A watcher that is there from the start and keeps up has everything, in order (one that falls behind is given the video from the last key frame, as the late one below).
        var all = new List<byte[]>();
        foreach (var m in new[] { cfgV, key1, delta1, cfgS, key2, delta2, sound })
        {
            await feed.SendAsync(m, System.Net.WebSockets.WebSocketMessageType.Binary, true, CancellationToken.None);
            all.AddRange(await Read(early, 1));
        }
        Assert.Equal(7, all.Count);
        int At(byte[] m) => all.FindIndex(x => x.SequenceEqual(m));
        Assert.True(At(cfgV) < At(key1) && At(key1) < At(delta1) && At(delta1) < At(key2) && At(key2) < At(delta2));   // the video, in order, after its configuration
        Assert.True(At(cfgS) >= 0 && At(sound) >= 0);

        // A watcher that comes now has the configurations, and the video from the last key frame: not the first key frame and the delta after it.
        using var late = new System.Net.WebSockets.ClientWebSocket();
        await late.ConnectAsync(new Uri($"{ws}/ws/v3.0/screen/Screen-V/watch?token={w.M.TokenOf("Bruno")}"), CancellationToken.None);
        var seen = await Read(late, 4);
        Assert.Equal([cfgV, cfgS, key2, delta2], seen);
    }

    // THE SCREEN HELPER SENDS COMPRESSED VIDEO. Run by hand, on a desktop: start the helper with a window to share (dotnet Mpai.Mmm.ScreenHelper.dll --auto "part of a window title"), then set
    // MPAI_SCREEN_HELPER_TEST=1 (and MPAI_SCREEN_HELPER_OUT to a file, to keep the messages: each as 4 bytes of length, then the message). Without them the test does nothing.
    [Fact]
    public async Task TheScreenHelperSendsCompressedVideo()
    {
        if (Environment.GetEnvironmentVariable("MPAI_SCREEN_HELPER_TEST") != "1") return;
        await using var w = new Running();
        await w.StartAsync(DateTimeOffset.UtcNow.AddHours(2));
        var anna = await Arrive(w.Http, "Anna"); await AskSeat(anna, w.Services);
        Assert.Equal(200, (await Go(anna, "MVS", Building)).Http); Assert.Equal(200, (await Go(anna, Building, Wing)).Http); Assert.Equal(200, (await Go(anna, Wing, Meeting.Room)).Http);
        var screen = new JsonObject
        {
            ["Header"] = "OSD-BVO-V1.5", ["MInstanceID"] = "MI1", ["BasicVisualObjectID"] = "Screen-H",
            ["BasicVisualObjectData"] = new JsonArray(new JsonObject { ["DataURI"] = "ws://x/watch" })
        };
        Assert.Equal(200, (await anna.PerformAsync("MM-Add", Uc2.C("Screen-H", at: Meeting.Room, with: screen))).Http);
        var origin = w.App!.Urls.First().TrimEnd('/');
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
        async Task<string> Call(string path, string json)
        {
            var rq = new HttpRequestMessage(HttpMethod.Post, "http://127.0.0.1:7391" + path) { Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json") };
            rq.Headers.TryAddWithoutValidation("Origin", origin);
            return await (await http.SendAsync(rq)).Content.ReadAsStringAsync();
        }
        Assert.Contains("\"ok\":true", await Call("/pick", $"{{\"server\":\"{origin}\",\"edit\":false}}"));
        Assert.Contains("\"ok\":true", await Call("/share", $"{{\"server\":\"{origin}\",\"token\":\"{w.M.TokenOf("Anna")}\",\"id\":\"Screen-H\"}}"));
        var ws = origin.Replace("http", "ws");
        using var watch = new System.Net.WebSockets.ClientWebSocket();
        await watch.ConnectAsync(new Uri($"{ws}/ws/v3.0/screen/Screen-H/watch?token={w.M.TokenOf("Anna")}"), CancellationToken.None);
        var messages = new List<byte[]>(); using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(6));
        try
        {
            while (true)
            {
                var all = new List<byte>(); var buf = new byte[64 * 1024]; System.Net.WebSockets.WebSocketReceiveResult r;
                do { r = await watch.ReceiveAsync(buf, limit.Token); all.AddRange(buf.AsSpan(0, r.Count).ToArray()); } while (!r.EndOfMessage);
                messages.Add(all.ToArray());
            }
        }
        catch (OperationCanceledException) { }
        await Call("/stop", "{}");
        Assert.Equal(3, messages[0][0]);                                                                   // the configuration comes first
        Assert.Contains("\"codec\":\"vp8\"", System.Text.Encoding.UTF8.GetString(messages[0], 1, messages[0].Length - 1));
        var chunks = messages.Where(m => m[0] == 4).ToList();
        Assert.True(chunks.Count >= 10, "video chunks: " + chunks.Count);
        Assert.Equal(1, chunks[0][1] & 1);                                                                 // the first is a key frame
        if (Environment.GetEnvironmentVariable("MPAI_SCREEN_HELPER_OUT") is { Length: > 0 } outFile)
        {
            using var f = File.Create(outFile);
            foreach (var m in messages) { f.Write(BitConverter.GetBytes(m.Length)); f.Write(m); }
        }
    }

    // REGISTER, with an Account Level: one of those the M-Instance offers (no other is accepted); a Visitor Account has no seat in a meeting - only a Participant Account is given the rights
    // to the wing and the room, if the chair invited it - and the Account says its level and its Items (the Personae).
    [Fact]
    public async Task AnAccountLevelIsOneOfTheOfferedAndAVisitorAccountHasNoSeat()
    {
        await using var w = new Running();
        await w.StartAsync(DateTimeOffset.UtcNow.AddHours(2));
        Assert.Equal(["Visitor", "Participant", "Officer"], w.M.AccountLevels.Select(l => l.Id).ToArray());
        async Task<MmmClient.Result> Register(string name, string level)
        {
            var p = Profile(name); p["PersonalProfile"]!["AccountLevel"] = level;
            p["PersonalProfile"]!["Data"] = new JsonArray(new JsonObject { ["FirstName"] = name, ["LastName"] = "Test", ["Email"] = $"{name.ToLowerInvariant()}@example.org" });
            return await new MmmClient(w.Http, $"{name}-human").PerformAsync("Register", new Complements { With = [p] });
        }
        Assert.Equal(422, (await Register("Zed", "Platinum")).Http);                         // not one of the offered
        Assert.Equal(201, (await Register("Zed", "Visitor")).Http);                          // a refusal did not register it
        var bruno = await Register("Bruno", "Visitor"); var anna = await Register("Anna", "Participant");
        Assert.Equal("Visitor", (string?)w.M.Get("Account-Bruno-human")!.Body!["AccountLevel"]);
        Assert.Equal("Anna-Persona", (string?)w.M.Get("Account-Anna-human")!.Body!["Items"]![0]!["ItemID"]);
        var b = new MmmClient(w.Http, "Bruno", bruno.Tokens["Bruno"]); var a = new MmmClient(w.Http, "Anna", anna.Tokens["Anna"]);
        Assert.False((await AskSeat(b, w.Services)).ContainsKey("seat"));                    // invited by the chair, but its Account is a Visitor Account (only in a meeting MMM meeting created is it seated)
        Assert.True((await AskSeat(a, w.Services)).ContainsKey("seat"));
    }

    // AN MPAI OFFICER's Account holds the Rights to every place of the building - the offices, the members' rooms, all the meeting rooms - and does not need to be on the meeting's list;
    // a Participant has the meeting's rights only, and the others stay locked (403) to it.
    [Fact]
    public async Task AnOfficerAccountHoldsTheRightsToEveryPlace()
    {
        await using var w = new Running();
        await w.StartAsync(DateTimeOffset.UtcNow.AddHours(2));
        Assert.Contains("Office-President", Meeting.AllPlaces); Assert.Contains("MemberRoom1", Meeting.AllPlaces); Assert.Contains("OfficesWing", Meeting.AllPlaces); Assert.DoesNotContain("Atrium", Meeting.AllPlaces);
        async Task<MmmClient> Arrive(string name, string level)
        {
            var p = Profile(name); p["PersonalProfile"]!["AccountLevel"] = level;
            var reg = await new MmmClient(w.Http, $"{name}-human").PerformAsync("Register", new Complements { With = [p] });
            Assert.Equal(201, reg.Http);
            var u = new MmmClient(w.Http, name, reg.Tokens[name]);
            Assert.Equal(200, (await u.PerformAsync("MM-Add", Uc2.C($"{name}-Persona", at: "MVS", with: Uc2.SpatialAttitude($"SA-{name}", 3, 0)))).Http);
            Assert.Equal(200, (await Go(u, "MVS", Building)).Http);
            return u;
        }
        var anna = await Arrive("Anna", "Participant"); var zed = await Arrive("Zed", "Officer");        // Zed is not on the meeting's list; Anna is
        await AskSeat(anna, w.Services);
        var zedAnswer = await AskSeat(zed, w.Services);
        Assert.False(zedAnswer.ContainsKey("seat"));                                                      // no seat: it is not in the meeting
        Assert.Equal(200, (await Go(zed, Building, "MeetingsWing")).Http);                                // the meeting rooms' wing, though it is not in the meeting
        Assert.Equal(200, (await Go(zed, "MeetingsWing", Building)).Http);
        Assert.Equal(200, (await Go(zed, Building, "OfficesWing")).Http);
        Assert.Equal(200, (await Go(zed, "OfficesWing", "Office-President")).Http);                       // the President's office
        Assert.Equal(200, (await Go(zed, "Office-President", "OfficesWing")).Http);
        Assert.Equal(200, (await Go(zed, "OfficesWing", Building)).Http);
        Assert.Equal(200, (await Go(zed, Building, "MembersWing")).Http);
        Assert.Equal(200, (await Go(zed, "MembersWing", "MemberRoom1")).Http);

        Assert.Equal(200, (await Go(anna, Building, Wing)).Http);                                         // the meeting's: yes
        Assert.Equal(200, (await Go(anna, Wing, Building)).Http);
        Assert.Equal(403, (await Go(anna, Building, "OfficesWing")).Http);                                // the offices: no, for a Participant
        // THE RIGHTS OF AN ACCOUNT LEVEL (2026-11-27): a Participant holds those of the Member Companies area
        Assert.Equal(200, (await Go(anna, Building, "MembersWing")).Http);
        Assert.Equal(200, (await Go(anna, "MembersWing", "MemberRoom2")).Http);
        // and may walk there (MM-Animate At the place: how an A-User goes), not to the Offices
        var walk = new System.Text.Json.Nodes.JsonObject { ["Header"] = "PAF-PAV-V1.6", ["MInstanceID"] = "MI1", ["PortableAvatarID"] = "pav-anna-walk" };
        Assert.Equal(200, (await anna.PerformAsync("MM-Animate", Uc2.C("Anna-Persona", at: "MemberRoom3", with: [walk]))).Http);
        Assert.Equal(403, (await anna.PerformAsync("MM-Animate", Uc2.C("Anna-Persona", at: "Office-President", with: [walk.DeepClone()]))).Http);
        // a Visitor: the public places only (the square, the Atrium, the Library, the Cafe)
        var vito = await Arrive("Vito", "Visitor");
        await w.Services.PumpAsync();
        Assert.Equal(403, (await Go(vito, Building, "MembersWing")).Http);
        Assert.Equal(200, (await Go(vito, Building, "MVS")).Http);
        Assert.Equal(200, (await Go(vito, "MVS", "Library")).Http);

        // THE DOORS ARE ITEMS (2026-11-27): the President's office door, open; Zed (an Officer, who may enter the office) closes it; closed, it stops him; he opens it; Anna (a
        // Participant, who may not enter the office) may not open it, nor close it.
        static System.Text.Json.Nodes.JsonObject State(string door, string value) => new()
        {
            ["Header"] = "MMM-IPR-V3.0", ["ItemID"] = door,
            ["Properties"] = new System.Text.Json.Nodes.JsonArray(new System.Text.Json.Nodes.JsonObject { ["Name"] = "OpenState", ["Value"] = value })
        };
        const string Door = "Office-President-door";
        Assert.Equal("Open", (string?)w.M.Get(Door)!.Properties["OpenState"]);
        Assert.Equal("Office-President", w.M.Get(Door)!.Leads);
        Assert.Equal(200, (await Go(zed, "MemberRoom1", "MembersWing")).Http);                           // Zed is in Members' room 1: back to the Atrium, then to the Offices
        Assert.Equal(200, (await Go(zed, "MembersWing", Building)).Http);
        Assert.Equal(200, (await Go(zed, Building, "OfficesWing")).Http);
        Assert.Equal(200, (await zed.PerformAsync("Property Change", Uc2.C(Door, with: [State(Door, "Closed")]))).Http);
        var stopped = await Go(zed, "OfficesWing", "Office-President");
        Assert.Equal(409, stopped.Http);
        Assert.Contains("is closed", stopped.Response.PaStatus.Detail);
        Assert.Equal(403, (await anna.PerformAsync("Property Change", Uc2.C(Door, with: [State(Door, "Open")]))).Http);
        Assert.Equal(200, (await zed.PerformAsync("Property Change", Uc2.C(Door, with: [State(Door, "Open")]))).Http);
        Assert.Equal(200, (await Go(zed, "OfficesWing", "Office-President")).Http);
    }

    // THE CAV PROVING GROUND (2026-11-27): an M-Location reached through the Gate on the Square, public; its conditions (TimeOfDay, Weather, Friction: Item Properties of its
    // M-Location) are changed by a User the Proving Ground Service gives the Right to - a Participant, not a Visitor; its traffic lights change in turn, by the Service.
    [Fact]
    public async Task TheProvingGroundIsAtTheEndOfAStreetOfTheCityAndItsConditionsChangeWithTheRight()
    {
        await using var w = new Running();
        await w.StartAsync(DateTimeOffset.UtcNow.AddHours(2));
        var world = World.Load(Repository.Root);
        var env = ProvingGround.Environment(world)!;
        Assert.NotNull(env);
        Assert.True(File.Exists(Path.Combine(Repository.Root, "AllApps", "MMM", "Viewer", (string)env["model"]!)));
        // part of the street grid (M3329): no Gate; Street y=-66 of the city goes on to its west edge, where its own street begins
        Assert.Empty(world["gates"]!.AsArray());
        var link = world["city"]!["roads"]!.AsArray().OfType<JsonObject>().Single(r => (string?)r["leads"] == ProvingGround.ID)["centreline"]!.AsArray();
        var edge = (double)env["bounds"]![0]!;
        Assert.Equal(edge, (double)link[^1]![0]!); Assert.Equal((double)env["y"]!, (double)link[^1]![1]!);
        Assert.Contains(env["roads"]!.AsArray(), r => (double)r!["centreline"]![0]![0]! <= edge + 0.1 && (double)r["centreline"]![0]![1]! == (double)env["y"]!);
        Assert.Equal(12, ProvingGround.Signals.Length);
        Assert.Contains(env["roads"]!.AsArray(), r => (string?)r!["kind"] == "motorway");

        async Task<MmmClient> Arrive(string name, string level)
        {
            var p = Profile(name); p["PersonalProfile"]!["AccountLevel"] = level;
            var reg = await new MmmClient(w.Http, $"{name}-human").PerformAsync("Register", new Complements { With = [p] });
            var u = new MmmClient(w.Http, name, reg.Tokens[name]);
            Assert.Equal(200, (await u.PerformAsync("MM-Add", Uc2.C($"{name}-Persona", at: "MVS", with: Uc2.SpatialAttitude($"SA-{name}", 3, 0)))).Http);
            return u;
        }
        var anna = await Arrive("Anna", "Participant"); var vito = await Arrive("Vito", "Visitor");
        var service = new ProvingGroundService(w.Http, w.M) { Clock = () => DateTimeOffset.FromUnixTimeSeconds(1_000_000_000) };    // 1e9 % 50 = 0: north-south green
        await service.PumpAsync();
        Assert.Equal(200, (await Go(anna, "MVS", ProvingGround.ID, -290, 0)).Http);                       // across its edge: anybody
        Assert.Equal(200, (await Go(vito, "MVS", ProvingGround.ID, -290, 2)).Http);

        static JsonObject Set(string name, JsonNode value) => new()
        {
            ["Header"] = "MMM-IPR-V3.0", ["ItemID"] = ProvingGround.ID, ["Properties"] = new JsonArray(new JsonObject { ["Name"] = name, ["Value"] = value })
        };
        Assert.Equal(200, (await anna.PerformAsync("Property Change", Uc2.C(ProvingGround.ID, with: [Set("Weather", "Fog")]))).Http);
        Assert.Equal(200, (await anna.PerformAsync("Property Change", Uc2.C(ProvingGround.ID, with: [Set("TimeOfDay", 21.5)]))).Http);
        Assert.Equal(200, (await anna.PerformAsync("Property Change", Uc2.C(ProvingGround.ID, with: [Set("Friction", 0.3)]))).Http);
        Assert.Equal(403, (await vito.PerformAsync("Property Change", Uc2.C(ProvingGround.ID, with: [Set("Weather", "Clear")]))).Http);   // a Visitor looks
        Assert.Equal(422, (await anna.PerformAsync("Property Change", Uc2.C(ProvingGround.ID, with: [Set("Weather", "Hail")]))).Http);   // not in the vocabulary
        Assert.Equal("Fog", (string?)w.M.Get(ProvingGround.ID)!.Properties["Weather"]);
        Assert.Equal(21.5, (double)w.M.Get(ProvingGround.ID)!.Properties["TimeOfDay"]!);

        // what a User there sees: the M-Location with its conditions, the traffic lights with their Signal
        var scene = (await Capture(vito, ProvingGround.ID)).Response.Complements.With![0]!["ItemValueOrRef"]![0]!["Things"]!.AsArray().OfType<JsonObject>().ToList();
        Assert.Equal("Fog", (string?)scene.First(t => (string?)t["ID"] == ProvingGround.ID)["Properties"]!["Weather"]);
        Assert.Equal("Green", (string?)scene.First(t => (string?)t["ID"] == "Signal-J1-NS")["Properties"]!["Signal"]);
        Assert.Equal("Red", (string?)scene.First(t => (string?)t["ID"] == "Signal-J1-EW")["Properties"]!["Signal"]);
        Assert.Equal(("Red", "Green"), ProvingGround.Phase(30));
        Assert.Equal(403, (await anna.PerformAsync("Property Change", Uc2.C("Signal-J1-NS", with: [ProvingGround.Signal("Signal-J1-NS", "Red")]))).Http);   // the lights are the Service's
        // nor may Anna give herself the Right to change them: the Right to change an Item is given by the Process holding the Rights to it
        var self = Uc2.PA("MMM-PCP-V3.0", "PropertyChange", "PA-Anna-Signal", ("RQ1", "Nil", "ItemID", JsonValue.Create("Signal-J1-NS")!));
        Assert.Equal(403, (await anna.PerformAsync("Rights Change", Uc2.C("Anna", with: [self, Uc2.Rights("Anna-Signal-Right", "May", "Granted", "PA-Anna-Signal")]))).Http);
        Assert.Equal(200, (await Go(anna, ProvingGround.ID, "MVS", 229, -66)).Http);                     // and back into the city

        // RANDOM RED (2026-12-12): held red 10 to 25 s after 30 to 90 s of the cycle, whatever the phase; then the cycle goes on
        var now = DateTimeOffset.FromUnixTimeSeconds(1_000_000_000);
        var red = new ProvingGroundService(w.Http, w.M) { RandomRed = true, Rng = new Random(5), Clock = () => now };
        await red.PumpAsync();
        Assert.Equal("Green", (string?)w.M.Get("Signal-J1-NS")!.Properties["Signal"]);                    // not yet: the first red is 30 s or more away
        now = now.AddSeconds(91); await red.PumpAsync();                                                   // 91 s on: the red has begun
        Assert.Equal("Red", (string?)w.M.Get("Signal-J1-NS")!.Properties["Signal"]);
        Assert.Equal("Red", (string?)w.M.Get("Signal-J1-EW")!.Properties["Signal"]);
        now = now.AddSeconds(26); await red.PumpAsync();                                                   // 26 s later it is over: the cycle's own lights again
        var cycle = ProvingGround.Phase(now.ToUnixTimeMilliseconds() / 1000.0);
        Assert.Equal(cycle.NS, (string?)w.M.Get("Signal-J1-NS")!.Properties["Signal"]);
    }

    // THE ARMCHAIRS OF THE ATRIUM (2026-12-12): the atrium is public, so are its seats: a Visitor in it sits down and stands up again, with no Right given.
    [Fact]
    public async Task AnybodyInTheAtriumSitsOnItsArmchairs()
    {
        await using var w = new Running();
        await w.StartAsync(DateTimeOffset.UtcNow.AddHours(2));
        var reg = await new MmmClient(w.Http, "Zoe-human").PerformAsync("Register", new Complements { With = [Profile("Zoe")] });
        var zoe = new MmmClient(w.Http, "Zoe", reg.Tokens["Zoe"]);
        Assert.Equal(200, (await zoe.PerformAsync("MM-Add", Uc2.C("Zoe-Persona", at: "MVS", with: Uc2.SpatialAttitude("SA-Zoe", 3, 0)))).Http);
        Assert.Equal(200, (await Go(zoe, "MVS", "Atrium", -9, 0)).Http);
        Assert.Equal(200, (await Go(zoe, "Atrium", "Atrium-S1", 0, 0)).Http);                              // sits
        Assert.Equal("Atrium-S1", w.M.Get("Zoe-Persona")!.Location);
        Assert.Equal(200, (await Go(zoe, "Atrium-S1", "Atrium", -7, -3)).Http);                           // stands up
    }

    [Fact]
    public void TheApartmentAndTheStadiumAreOnTheRoads()
    {
        var world = World.Load(Repository.Root);
        var city = world["city"]!.AsObject();
        var roads = city["roads"]!.AsArray().OfType<JsonObject>().ToList();
        var places = city["places"]!.AsArray().OfType<JsonObject>().ToDictionary(p => (string)p["name"]!);
        double[] End(JsonObject r, int i) => [(double)r["centreline"]![i]![0]!, (double)r["centreline"]![i]![1]!];
        foreach (var name in new[] { "Apartment", "Stadium" })
        {
            var at = new[] { (double)places[name]["x"]!, (double)places[name]["y"]! };
            Assert.Contains(roads, r => End(r, 1).SequenceEqual(at));                                      // a road ends where the place is
        }
        // the Apartment's front door is on the north side of that road: 5 m from its centre line
        Assert.InRange(25.0 - (double)places["Apartment"]["y"]!, 4.0, 6.0);
        // the city joins the Proving Ground (its Town's own street starts where the city's ends)
        var env = ProvingGround.Environment(world)!;
        var cityEnd = roads.First(r => (string?)r["leads"] == "ProvingGround");
        Assert.Contains(env["roads"]!.AsArray().OfType<JsonObject>(), r => End(r, 0).SequenceEqual(End(cityEnd, 1)));
        // the Stadium is a block with no buildings in it
        var b = places["Stadium"]["bounds"]!.AsArray().Select(v => (double)v!).ToArray();
        Assert.DoesNotContain(city["solids"]!.AsArray().OfType<JsonArray>(), s => (double)s[0]! >= b[0] && (double)s[2]! <= b[2] && (double)s[1]! >= b[1] && (double)s[3]! <= b[3]);
    }
}
