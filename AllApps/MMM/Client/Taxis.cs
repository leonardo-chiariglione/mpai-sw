using System.Text.Json.Nodes;

namespace Mpai.Mmm.Client;

// THE TAXIS OF THE METAVERSE SQUARE (2026-11-28, M3329). The taxis are Items - 3D Model Objects drawn from taxi.glb - waiting at the bays of the taxi rank on Rank Street (World/make_city.py).
// The Taxi Service holds the Rights to them: it is the Process of the taxi operator, the human behind the CAV Processes that drive the taxis. Each taxi has the Item Property Occupancy
// (MMM-IPR-V3.0): Free at the rank, Occupied while a CAV Process has it.
//
// A CAV Process hires a taxi by sending the Taxi Service a Message (MM-Send) that says "hire"; the Service answers with a Message that names the taxi it gives - "Taxi-2" - or "busy", and
// gives the CAV Process the Right to MM-Move that taxi (Rights Change). "release Taxi-2" gives it back: the Service takes the Right away, brings the taxi back to its bay, and it is Free.
//
// THE FARE (2026-11-28, the author: "a taxi ride is 5 MV$"): the passenger pays the Taxi Service before the ride - a Transaction (Transact) whose Sender is the passenger's User and
// whose SToSPValues pay Fare MV$ into the Taxi Service's Wallet. The CAV Process asks the Service "paid <User>" before it takes that User's requests; the Service answers "paid" -
// and the fare is used for that ride - or "not paid".
public static class Taxis
{
    public const string Service = "TaxiService", Rank = "Taxi-Rank";
    public const decimal Fare = 5m;

    // The Transaction by which a User pays the fare to the Taxi Service.
    public static JsonObject FareTransaction(string id, string user) => new()
    {
        ["Header"] = "MMM-TRA-V3.0", ["MInstanceID"] = "MI1", ["MEnvironmentID"] = "ME1", ["TransactionID"] = id,
        ["SenderData"] = new JsonObject
        {
            ["SenderID"] = user, ["SenderWalletID"] = MInstance.WalletOf(user),
            ["SToSPValues"] = new JsonArray(new JsonObject
            {
                ["ServiceID"] = Service, ["WalletID"] = MInstance.WalletOf(Service),
                ["Value"] = new JsonObject { ["Header"] = "MMM-VAL-V3.0", ["MInstanceID"] = "MI1", ["ValueID"] = $"{id}-Value", ["Amount"] = Fare,
                                             ["Currency"] = new JsonObject { ["Header"] = "MMM-CUO-V3.0", ["MInstanceID"] = "MI1", ["CurrencyObjectID"] = "MV", ["CurrencyData"] = MInstance.Currency } }
            })
        },
        ["ReceiverData"] = new JsonObject { ["ReceiverID"] = Service, ["ReceiverWalletID"] = MInstance.WalletOf(Service) },
        ["TransactionStatus"] = "Model", ["DescrMetadata"] = "The fare of a taxi ride"
    };
    public static IReadOnlyList<(string ID, double X, double Y, double Yaw)> Bays { get; private set; } = [];
    public static string Square { get; private set; } = "MVS";
    private static (double X, double Y) origin;                          // the middle of the Square, in metres of the world
    private static (double South, double North) layBy;                   // where along the rank a taxi may stand, on the Square's frame

    // A TAXI COMES BACK TO A PLACE WHERE NOBODY IS (RULES.md W59, 2026-12-31): its bay, or where somebody or something is in it the nearest free place of the rank; null when there is none.
    public static (double X, double Y, double Yaw)? FreeBay(MInstance m, string taxi)
    {
        var bay = Bays.First(b => b.ID == taxi);
        for (var off = 0.0; off <= layBy.North - layBy.South; off += 0.5)
            foreach (var y in off == 0 ? new[] { bay.Y } : [bay.Y + off, bay.Y - off])
                if ((off == 0 || y - Spatial.CarHalfLength >= layBy.South && y + Spatial.CarHalfLength <= layBy.North) && Spatial.ClearForCar(m, id => id == taxi, bay.X + origin.X, y + origin.Y, bay.Yaw)) return (bay.X, y, bay.Yaw);
        return null;
    }

    public static void Setup(MInstance m, JsonObject world)
    {
        if (world["city"]?["taxiRank"] is not JsonObject rank) return;
        var sq = world["square"]!; var (sx, sy) = ((double)sq["x"]!, (double)sq["y"]!);
        Square = (string)rank["at"]!; origin = (sx, sy);
        layBy = rank["layby"] is JsonArray { Count: 4 } l ? ((double)l[1]! - sy, (double)l[3]! - sy) : (0, 0);
        m.AddService(Service);
        m.OpenWallet(Service, 0m);                                      // the operator's Wallet, where the fares are paid
        var model = (string)rank["taxiModel"]!;
        Bays = rank["bays"]!.AsArray().OfType<JsonObject>().Select((b, i) => ($"Taxi-{i + 1}", (double)b["x"]! - sx, (double)b["y"]! - sy, (double)b["yaw"]!)).ToList();   // on the Square's frame
        foreach (var (id, x, y, yaw) in Bays)
        {
            m.AddItem(id, "OSD-3DO-V1.5", Service, Square, x, y, yaw, kind: "Object", properties: [("Occupancy", JsonValue.Create("Free")), ("OpenState", JsonValue.Create("Closed"))]);
            m.Get(id)!.Model = model;
        }
    }

    // The Right to drive a taxi: MM-Move of that Item, wherever to.
    public static string DriveID(string taxi) => $"PA-Drive-{taxi}";
    public static JsonObject DrivePA(string taxi) => Uc2.PA("MMM-2MP-V3.0", "MMMove", DriveID(taxi), ("RQ1", "Nil", "ItemID", JsonValue.Create(taxi)!));
    // THE DOOR (2026-11-28, the author: "the User requests the Process driving the taxi to open the door"): the Item Property OpenState of the taxi - its rear door on the right, the
    // kerb side. The CAV Process that drives it may change it: the Right to Property Change of that Item, given with the Right to drive it.
    public static string DoorID(string taxi) => $"PA-Door-{taxi}";
    public static JsonObject DoorPA(string taxi) => Uc2.PA("MMM-PCP-V3.0", "PropertyChange", DoorID(taxi), ("RQ1", "Nil", "ItemID", JsonValue.Create(taxi)!));
    public static JsonObject OpenState(string taxi, string value) => new()
    {
        ["Header"] = "MMM-IPR-V3.0", ["ItemID"] = taxi, ["Properties"] = new JsonArray(new JsonObject { ["Name"] = "OpenState", ["Value"] = value })
    };
    // THE PASSENGER'S SEAT AND THE DOOR (2026-11-28, the author: "make my persona get in"), metres in the frame of a taxi whose yaw is 0 (it faces north, its right side is east): the
    // seat behind the front passenger's, and the place on the pavement outside its door. Turned by the yaw of the taxi (positive turns to the west) and added to where the taxi is.
    public static readonly (double X, double Y) Seat = (0.42, -0.75), Door = (1.5, -0.8);
    // The seat of the owner of a personal CAV (2026-12-18, the user: "I want to sit at the driver's seat, not in the back seat"): the driver's seat, at the front on the left (the wheel is on the left, as the
    // CAV drives on the right); the taxi's seat is the rear one on the right.
    public static readonly (double X, double Y) FrontSeat = (-0.42, 0.15);
    // The other seats (2026-12-27, the user: one passenger "is gratuitous limit"): beside the driver's, and behind it.
    public static readonly (double X, double Y) FrontRightSeat = (0.42, 0.15), RearLeftSeat = (-0.42, -0.75);
    // THE DOOR OF A SEAT (2026-12-27, the user: "I was sitting on the left-hand side of the front seat, but the representation is me leaving the right-hand side of the back seat"): a passenger
    // gets in and out by the door beside its seat.
    public static (double X, double Y) DoorOf((double X, double Y) seat) => (seat.X < 0 ? -Door.X : Door.X, seat.Y - 0.05);
    public static (double X, double Y) Beside(double x, double y, double yawDegrees, (double X, double Y) offset)
    {
        var a = yawDegrees * Math.PI / 180;
        return (x + offset.X * Math.Cos(a) - offset.Y * Math.Sin(a), y + offset.X * Math.Sin(a) + offset.Y * Math.Cos(a));
    }
    // The Right a passenger gives the CAV Process for the ride: MM-Move of its Persona, wherever to - the CAV carries it with the taxi. The passenger takes it back when it gets out.
    public static string RideID(string persona) => $"PA-Ride-{persona}";
    public static JsonObject RidePA(string persona) => Uc2.PA("MMM-2MP-V3.0", "MMMove", RideID(persona), ("RQ1", "Nil", "ItemID", JsonValue.Create(persona)!));
    public static JsonObject Occupancy(string taxi, string value) => new()
    {
        ["Header"] = "MMM-IPR-V3.0", ["ItemID"] = taxi, ["Properties"] = new JsonArray(new JsonObject { ["Name"] = "Occupancy", ["Value"] = value })
    };
    // WHO SITS WHERE IS THE WORLD'S (2026-12-27, the user: "the Item placement service knows that i am sitting on the cav. this cannot be undone"): a property of the Vehicle Item, written by
    // the CAV that carries them: [{"User","Persona","Seat":[x,y]}]. A CAV program started again, a page loaded again and an A-User read it; none works it out again.
    public static JsonObject Passengers(string vehicle, string value) => new()
    {
        ["Header"] = "MMM-IPR-V3.0", ["ItemID"] = vehicle, ["Properties"] = new JsonArray(new JsonObject { ["Name"] = "Passengers", ["Value"] = value })
    };
    public static JsonObject Message(string id, string text) => new()
    {
        ["Header"] = "MMM-MSG-V3.0", ["MInstanceID"] = "MI1", ["MessageID"] = id, ["MessageData"] = new JsonArray(new JsonObject { ["MessageData"] = text })
    };
    public static string TextOf(JsonObject? message) =>
        (message?["MessageData"] as JsonArray)?.OfType<JsonObject>().Select(d => (string?)d["MessageData"]).FirstOrDefault(t => t is not null) ?? "";
    public static JsonObject Place(string id, double x, double y, double yaw)
    {
        var sa = Uc2.SpatialAttitude(id, x, y); sa["Orientation"]!["Orientation"] = new JsonArray(yaw, 0.0, 0.0); return sa;
    }
}

public sealed class TaxiService(HttpClient http, MInstance m)
{
    private readonly MmmClient svc = new(http, Taxis.Service, m.TokenOf(Taxis.Service));
    private readonly HashSet<string> seen = [];
    private readonly Dictionary<string, string> hiredBy = [];          // taxi -> the CAV Process that has it
    private long sent;
    private bool restored;
    private readonly long run = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();      // this run of the Service: its Messages are named apart from those of an earlier run, still in the inboxes

    public IReadOnlyDictionary<string, string> Hired => hiredBy;

    public async Task PumpAsync()
    {
        // AFTER A RESTART (2026-11-28): the hires are what the M-Instance kept - a CAV Process holding the Right "Taxi-Hire-<taxi>-<Process>" - not what this Service remembered.
        if (!restored)
        {
            restored = true;
            // ONE FARE, ONE RIDE, ALSO AFTER A RESTART (2027-01-01: a fare of four days before paid the first ride after every restart): what was paid in an earlier run was for a ride of that run
            foreach (var (id, _) in m.List("MMM-TRA-V3.0")) fares.Add(id);
            foreach (var (taxi, _, _, _) in Taxis.Bays)
                if ((string?)m.Get(taxi)?.Properties["Occupancy"] == "Occupied" && m.HoldersOf(taxi).FirstOrDefault(h => h != Taxis.Service && string.Join(" ", m.RightsOf(h).Select(r => r.ToJsonString())).Contains($"Taxi-Hire-{taxi}-")) is { } holder)
                    hiredBy[taxi] = holder;
            // the taxi operator's own driver (CAV-TaxiDriver, started by this server: TaxiDrivers) stopped with the server - its taxi is taken back to its bay, Free (2026-11-28,
            // the author: "I don't see any taxi" - Taxi-1 had stayed where its driver left it); a CAV Process of someone else may still be running and keeps its taxi
            foreach (var (taxi, process) in hiredBy.Where(h => h.Value == "CAV-TaxiDriver").ToList()) await ReleaseAsync(taxi, process);
            foreach (var (taxi, _, _, _) in Taxis.Bays) if (!hiredBy.ContainsKey(taxi) && (string?)m.Get(taxi)?.Properties["Occupancy"] == "Occupied") returning.Add(taxi);      // it was waiting for a place at the rank
        }
        foreach (var taxi in returning.ToList()) await BringBackAsync(taxi);
        foreach (var (id, from) in m.InboxWithSenders(Taxis.Service))
        {
            if (!seen.Add(id)) continue;
            var text = Taxis.TextOf(m.Get(id)?.Body).Trim();
            if (text.Equals("hire", StringComparison.OrdinalIgnoreCase)) await Reply(from, await HireAsync(from) ?? "busy");
            else if (text.StartsWith("release ", StringComparison.OrdinalIgnoreCase)) await Reply(from, await ReleaseAsync(text[8..].Trim(), from) ? "released" : "not yours");
            else if (text.StartsWith("paid ", StringComparison.OrdinalIgnoreCase)) await Reply(from, Paid(text[5..].Trim(), from) ? "paid" : "not paid");
        }
    }

    // A free taxi for the CAV Process: the Right to drive it, and it is Occupied. Null when every taxi is out.
    public async Task<string?> HireAsync(string process)
    {
        if (hiredBy.FirstOrDefault(h => h.Value == process).Key is { } already) return already;
        foreach (var (taxi, _, _, _) in Taxis.Bays.Reverse())      // the first of the rank is the southernmost: the taxis face south
        {
            if (hiredBy.ContainsKey(taxi) || (string?)m.Get(taxi)?.Properties["Occupancy"] == "Occupied") continue;
            var r = await svc.PerformAsync("Rights Change", Uc2.C(process, with: [Taxis.DrivePA(taxi), Uc2.Rights($"Taxi-Hire-{taxi}-{process}", "May", "Granted", Taxis.DriveID(taxi))]));
            if (r.Http != 200) return null;
            await svc.PerformAsync("Rights Change", Uc2.C(process, with: [Taxis.DoorPA(taxi), Uc2.Rights($"Taxi-Door-{taxi}-{process}", "May", "Granted", Taxis.DoorID(taxi))]));
            await svc.PerformAsync("Property Change", Uc2.C(taxi, with: [Taxis.Occupancy(taxi, "Occupied")]));
            hiredBy[taxi] = process;
            return taxi;
        }
        return null;
    }

    // The taxi back: the Right taken away, the taxi at its bay, Free.
    public async Task<bool> ReleaseAsync(string taxi, string process)
    {
        if (!hiredBy.TryGetValue(taxi, out var who) || who != process) return false;
        await svc.PerformAsync("Rights Change", Uc2.C(process, with: [Taxis.DrivePA(taxi), Uc2.Rights($"Taxi-Release-{taxi}-{process}", "May Not", "Granted", Taxis.DriveID(taxi))]));
        await svc.PerformAsync("Rights Change", Uc2.C(process, with: [Taxis.DoorPA(taxi), Uc2.Rights($"Taxi-Door-Release-{taxi}-{process}", "May Not", "Granted", Taxis.DoorID(taxi))]));
        hiredBy.Remove(taxi); returning.Add(taxi);
        await BringBackAsync(taxi);
        return true;
    }

    // THE TAXIS THAT HAVE NO PLACE AT THE RANK YET (RULES.md W59, 2026-12-31): each stays where its ride ended, not to be hired, until there is one.
    private readonly HashSet<string> returning = [];
    private async Task BringBackAsync(string taxi)
    {
        if (Taxis.FreeBay(m, taxi) is not { } bay) return;
        var at = m.Get(taxi)!.Location ?? Taxis.Square;
        await svc.PerformAsync("MM-Move", Uc2.C(taxi, from: at, to: Taxis.Square, with: Taxis.Place($"SA-{taxi}-bay", bay.X, bay.Y, bay.Yaw)));
        await svc.PerformAsync("Property Change", Uc2.C(taxi, with: [Taxis.Occupancy(taxi, "Free"), Taxis.OpenState(taxi, "Closed")]));
        returning.Remove(taxi);
    }

    // Has the User paid a fare not yet used? Asked by a CAV Process that has a taxi; the fare is then used for its ride.
    private readonly HashSet<string> fares = [];                        // the Transactions of fares already used
    public bool Paid(string user, string process)
    {
        if (!hiredBy.ContainsValue(process)) return false;
        foreach (var (id, _) in m.List("MMM-TRA-V3.0"))
        {
            if (fares.Contains(id) || m.Get(id)?.Body is not { } t || (string?)t["TransactionStatus"] != "Final") continue;
            if ((string?)t["SenderData"]?["SenderID"] != user || (string?)t["ReceiverData"]?["ReceiverID"] != Taxis.Service) continue;
            var paid = (t["SenderData"]?["SToSPValues"] as JsonArray ?? []).OfType<JsonObject>()
                       .Where(v => (string?)v["WalletID"] == MInstance.WalletOf(Taxis.Service)).Sum(v => v["Value"]?["Amount"]?.GetValue<decimal>() ?? 0m);
            if (paid < Taxis.Fare) continue;
            fares.Add(id);
            return true;
        }
        return false;
    }

    private Task Reply(string to, string text) =>
        svc.PerformAsync("MM-Send", Uc2.C($"Msg-TaxiService-{run}-{++sent}-{to}", to: to, with: [Taxis.Message($"Msg-TaxiService-{run}-{sent}", text)]));
}
