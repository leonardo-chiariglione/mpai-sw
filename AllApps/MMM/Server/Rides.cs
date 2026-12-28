using System.Collections.Concurrent;
using System.Net.Http.Headers;
using System.Text.Json.Nodes;
using Mpai.Mmm.Client;

namespace Mpai.Mmm.Server;

// RIDING A TAXI OR A CAV, DECIDED HERE AND NOT IN THE BROWSER (2026-12-28, RULES.md W36). For each human's User this is its User Process: it speaks to the CAV Process, asks its person
// only what is the person's to decide (whether to pay; a touch on the door), gives and takes back the Right to be carried, walks its Persona out of the car, and pays the fare. The CAV
// Process runs the ride; who is on board is what the world says. The page sends what the person did and shows what comes back.
public sealed class Rides(MInstance m, HttpClient inside, string repo, Func<PersonalCavs?> cavs, Func<TaxiDrivers?> drivers)
{
    private sealed class State
    {
        public string? Taxi, Driver;                    // the CAV being spoken to
        public bool Aboard, MayBoard, MayAlight, Paying;
        public JsonObject? Pay, Moved;                  // a payment asked of the person; where this Process last put the Persona
        public long Seen;                               // counts the notes and the moves
        public readonly List<JsonObject> Notes = [];
        public readonly SemaphoreSlim One = new(1, 1);  // one thing at a time for one User
        public CancellationTokenSource? Listening;
        public DateTime Asked = DateTime.UtcNow;        // when the page last asked
        public DateTime Looked;                          // when the world was last looked at for a ride already going on
    }

    private readonly ConcurrentDictionary<string, State> states = new(StringComparer.Ordinal);
    private static readonly TimeSpan Short = TimeSpan.FromSeconds(10);

    private State Of(string user) => states.GetOrAdd(user, _ => new State());
    private MmmClient Me(string user) => new(inside, user, m.TokenOf(user));
    private string? PersonaOf(string user) => (string?)m.InfoOf(user)?["Persona"];
    private JsonObject? Thing(string? id) => m.Snapshot()["Things"]!.AsArray().OfType<JsonObject>().FirstOrDefault(t => (string?)t["ID"] == id);
    private static string Stamp() => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds().ToString();
    private static bool IsTaxi(string id) => System.Text.RegularExpressions.Regex.IsMatch(id, @"^Taxi-\d+$");
    private static bool IsOwnKind(string id) => System.Text.RegularExpressions.Regex.IsMatch(id, "^CAV-My.+-Vehicle$");
    private static (double X, double Y) SeatOf(string vehicle) => IsOwnKind(vehicle) ? Taxis.FrontSeat : Taxis.Seat;

    private void Note(State s, string who, string? text, string? speech = null, bool desk = false)
    {
        lock (s.Notes)
        {
            s.Notes.Add(new JsonObject { ["n"] = ++s.Seen, ["who"] = who, ["text"] = text, ["speech"] = speech, ["desk"] = desk });
            if (s.Notes.Count > 40) s.Notes.RemoveAt(0);
        }
    }

    // WHO IS ON BOARD, AS THE WORLD HAS IT: the car whose Passengers name the Persona and in which it still is, else a car at whose seat it stands (where a CAV puts whom it carries).
    private string? CarriedBy(string user)
    {
        var things = m.Snapshot()["Things"]!.AsArray().OfType<JsonObject>().ToList();
        if (PersonaOf(user) is not { } persona || things.FirstOrDefault(t => (string?)t["ID"] == persona) is not { } me || me["X"] is null) return null;
        double x = (double)me["X"]!, y = (double)me["Y"]!;
        foreach (var t in things)
        {
            if ((string?)t["ID"] is not { } id || !(IsTaxi(id) || IsOwnKind(id)) || t["X"] is null) continue;
            double cx = (double)t["X"]!, cy = (double)t["Y"]!, yaw = (double?)t["Yaw"] ?? 0;
            var listed = m.Get(id)?.Properties.GetValueOrDefault("Passengers")?.ToString().Contains($"\"{persona}\"", StringComparison.Ordinal) == true;
            if (listed && Math.Sqrt(Math.Pow(cx - x, 2) + Math.Pow(cy - y, 2)) <= 1.2) return id;
            var seat = Taxis.Beside(cx, cy, yaw, SeatOf(id));
            if (Math.Sqrt(Math.Pow(seat.X - x, 2) + Math.Pow(seat.Y - y, 2)) <= (IsOwnKind(id) ? 0.9 : 0.35)) return id;
        }
        return null;
    }

    private string? DriverOf(string vehicle) => IsOwnKind(vehicle) ? vehicle[..^"-Vehicle".Length]
        : m.HoldersOf(vehicle).FirstOrDefault(h => h != Taxis.Service && string.Join(" ", m.RightsOf(h).Select(r => r.ToJsonString())).Contains($"Taxi-Hire-{vehicle}-"));

    // Aboard, the CAV and its driver as the world has them: a page or a server started again during a ride goes on with it.
    private void Reconcile(string user, State s)
    {
        // only when no ride is being spoken of, and not more often than every three seconds
        if (s.Driver is not null || DateTime.UtcNow - s.Looked < TimeSpan.FromSeconds(3)) return;
        s.Looked = DateTime.UtcNow;
        if (CarriedBy(user) is not { } car || DriverOf(car) is not { } driver) return;
        (s.Taxi, s.Driver, s.Aboard) = (car, driver, true);
        Listen(user, s);
        if (IsOwnKind(car) && car == PersonalCavs.VehicleOf(user)) _ = Task.Run(() => ResumeAsync(user, s, car, driver));
    }

    // ITS OWNER STAYS IN THE DRIVER'S SEAT after any start again, with nothing to do: the Persona (the User's own) is put there, the CAV's program is started and told.
    private async Task ResumeAsync(string user, State s, string car, string driver)
    {
        if (!await s.One.WaitAsync(TimeSpan.FromSeconds(90))) return;
        try
        {
            if (!s.Aboard || PersonaOf(user) is not { } persona || Thing(car) is not { } t || (string?)t["At"] is not { } place) return;
            double yaw = (double?)t["Yaw"] ?? 0;
            var seat = Taxis.Beside((double)t["X"]!, (double)t["Y"]!, yaw, Taxis.FrontSeat); var centre = World.CentreOf(World.Load(repo), place);
            await Me(user).PerformAsync("MM-Move", Uc2.C(persona, from: (string?)Thing(persona)?["At"] ?? place, to: place,
                with: [DoorUseCase.Attitude($"SA-seat-{user}-{Stamp()}", seat.X - centre.X, seat.Y - centre.Y, yaw > 180 ? yaw - 360 : yaw)])).WaitAsync(Short);
            if (await CallOwnAsync(user, s) is { } failed) { Note(s, "CAV", (string?)failed["text"]); return; }
            if (!await CarryAsync(user, driver, true)) { Note(s, "CAV", "The CAV could not be given the Right to carry you."); return; }
            await SendAsync(user, driver, "Aboard", $"aboard {persona} {place}");
        }
        catch (Exception e) { Console.Error.WriteLine($"ride of {user}: {e.Message}"); }
        finally { s.One.Release(); }
    }

    public JsonObject Get(string user, long since)
    {
        var s = Of(user); s.Asked = DateTime.UtcNow;
        if (s.One.CurrentCount == 1) Reconcile(user, s);
        lock (s.Notes)
            return new JsonObject
            {
                ["n"] = s.Seen, ["taxi"] = s.Taxi, ["driver"] = s.Driver, ["aboard"] = s.Aboard, ["mayBoard"] = s.MayBoard, ["mayAlight"] = s.MayAlight,
                ["pay"] = s.Pay?.DeepClone(), ["moved"] = s.Moved?.DeepClone(),
                ["notes"] = new JsonArray(s.Notes.Where(n => (long)n["n"]! > since).Select(n => n.DeepClone()).ToArray())
            };
    }

    private static JsonObject Answer(bool ok, string? text = null, bool silent = false) => new() { ["ok"] = ok, ["text"] = text, ["silent"] = silent };

    // What the person did: "say" (words to a taxi or to its own CAV), "board-mine", "touch" (the door), "leave", "pay" (yes or no).
    public async Task<JsonObject> DoAsync(string user, string what, string? words, bool yes)
    {
        var s = Of(user); s.Asked = DateTime.UtcNow;
        if (!await s.One.WaitAsync(TimeSpan.FromSeconds(90))) return Answer(false, "The ride is still busy with what was asked before.");
        try
        {
            Reconcile(user, s);
            return what switch
            {
                "say" when words is { Length: > 0 } => await SayAsync(user, s, words),
                "board-mine" => await BoardMineAsync(user, s),
                "touch" => await TouchAsync(user, s),
                "leave" => await LeaveAsync(user, s),
                "pay" => await PayAsync(user, s, yes),
                _ => Answer(false, "Nothing was asked.")
            };
        }
        catch (Exception e) { Console.Error.WriteLine($"ride of {user}: {e.Message}"); return Answer(false, "The ride could not be done: " + e.Message); }
        finally { s.One.Release(); }
    }

    private async Task<bool> SendAsync(string user, string to, string what, string words)
    {
        var id = $"Taxi-{what}-{user}-{Stamp()}";
        var r = await Me(user).PerformAsync("MM-Send", Uc2.C(id, to: to, with: [Taxis.Message(id, words)])).WaitAsync(Short);
        return r.Http is >= 200 and < 300;
    }

    // THE RIGHT TO CARRY: given to the CAV Process when it is time to get on, taken back on getting out.
    private async Task<bool> CarryAsync(string user, string driver, bool may)
    {
        if (PersonaOf(user) is not { } persona) return false;
        var r = await Me(user).PerformAsync("Rights Change", Uc2.C(driver, with: [Taxis.RidePA(persona),
            Uc2.Rights($"Ride-{(may ? "Give" : "Take")}-{persona}-{driver}-{Stamp()}", may ? "May" : "May Not", "Granted", Taxis.RideID(persona))])).WaitAsync(Short);
        return r.Http is >= 200 and < 300;
    }

    // The Persona is put outside the door beside its seat (its own MM-Move), facing the car.
    private async Task<bool> ToDoorAsync(string user, State s)
    {
        if (PersonaOf(user) is not { } persona || Thing(s.Taxi) is not { } car || (string?)car["At"] is not { } place) return false;
        double x = (double)car["X"]!, y = (double)car["Y"]!, yaw = (double?)car["Yaw"] ?? 0;
        var door = Taxis.Beside(x, y, yaw, Taxis.DoorOf(SeatOf(s.Taxi!)));
        var centre = World.CentreOf(World.Load(repo), place);
        var facing = (Math.Atan2(-(x - door.X), y - door.Y) * 180 / Math.PI + 360) % 360;
        var from = (string?)Thing(persona)?["At"] ?? place;
        var r = await Me(user).PerformAsync("MM-Move", Uc2.C(persona, from: from, to: place,
            with: [DoorUseCase.Attitude($"SA-ride-{user}-{Stamp()}", door.X - centre.X, door.Y - centre.Y, facing > 180 ? facing - 360 : facing)])).WaitAsync(Short);
        if (r.Http is < 200 or >= 300) return false;
        lock (s.Notes) s.Moved = new JsonObject { ["n"] = ++s.Seen, ["x"] = door.X, ["y"] = door.Y, ["yaw"] = facing, ["at"] = place };
        return true;
    }

    private async Task<bool> UntilAsync(Func<bool> done, int seconds)
    {
        for (var i = 0; i < seconds * 4; i++) { if (done()) return true; await Task.Delay(250); }
        return done();
    }

    private async Task<JsonObject> BoardAsync(string user, State s)
    {
        s.MayBoard = false;
        if (s.Taxi is not { } taxi || s.Driver is not { } driver || PersonaOf(user) is not { } persona) return Answer(false, "There is no CAV to get on.");
        if (!await ToDoorAsync(user, s)) return Answer(false, "I could not go to its door.");
        await SendAsync(user, driver, "Door", "open the door");
        if (!await UntilAsync(() => m.Get(taxi)?.Properties.GetValueOrDefault("OpenState")?.ToString().Contains("Open") == true, 10))
        {
            Note(s, taxi, $"{taxi} did not open its door.");
            return Answer(false, $"{taxi} did not open its door.");
        }
        // the CAV moves the Persona onto its seat, under the Right given it
        await SendAsync(user, driver, "Aboard", $"aboard {persona} {(string?)Thing(persona)?["At"]}");
        if (!await UntilAsync(() => CarriedBy(user) == taxi, 15)) return Answer(false, "I could not get on board: all its seats may be taken.");
        s.Aboard = true; s.Moved = null;
        Note(s, taxi, $"You are in {taxi}. Say where you want to go.");
        return Answer(true, silent: true);
    }

    private async Task<JsonObject> TouchAsync(string user, State s)
    {
        if (s.Aboard) return s.MayAlight ? await LeaveAsync(user, s) : Answer(true, silent: true);
        return s.MayBoard ? await BoardAsync(user, s) : Answer(true, silent: true);
    }

    private async Task<JsonObject> LeaveAsync(string user, State s)
    {
        s.MayAlight = false;
        if (!s.Aboard || s.Driver is not { } driver || s.Taxi is not { } taxi) return Answer(true, silent: true);
        await CarryAsync(user, driver, false);
        // out to the door first: the page is told where the Persona is put together with its being out
        if (!await ToDoorAsync(user, s)) return Answer(false, "I could not get out.");
        s.Aboard = false;
        await SendAsync(user, driver, "Out", "out");
        var text = IsOwnKind(taxi) ? "You are out of your CAV." : "You are out of the taxi.";
        if (IsTaxi(taxi)) Stop(s);
        return Answer(true, text);
    }

    // THE CAV OF THE USER: its program is started if need be; it takes about a minute to listen.
    private async Task<JsonObject?> CallOwnAsync(string user, State s)
    {
        var started = DateTime.MinValue;
        for (var i = 0; i < 40; i++)
        {
            var called = cavs()?.Call(user);
            if (called is null || (string?)called["state"] == "none") return Answer(false, (string?)called?["text"] ?? "This M-Instance has no CAV to call.");
            if ((string?)called["state"] == "coming" && started == DateTime.MinValue) { started = DateTime.UtcNow; Note(s, "CAV", "Calling your CAV."); }
            if ((string?)called["state"] == "ready" && (started == DateTime.MinValue || DateTime.UtcNow - started > TimeSpan.FromSeconds(50))) return null;
            await Task.Delay(2000);
        }
        return Answer(false, "The CAV did not come.");
    }

    private async Task<JsonObject> BoardMineAsync(string user, State s)
    {
        if (s.Aboard) return Answer(true, "I am already on board.");
        if (await CallOwnAsync(user, s) is { } failed) return failed;
        var vehicle = PersonalCavs.VehicleOf(user); var driver = vehicle[..^"-Vehicle".Length];
        if (!await UntilAsync(() => Thing(vehicle) is not null, 10)) return Answer(false, "I do not see your CAV.");
        Stop(s); (s.Taxi, s.Driver) = (vehicle, driver); Listen(user, s);
        if (!await CarryAsync(user, driver, true)) return Answer(false, "The CAV could not be given the Right to carry you.");
        var boarded = await BoardAsync(user, s);
        return boarded["ok"]!.GetValue<bool>() ? Answer(true, "I am on board your CAV: say where you want to go.") : boarded;
    }

    private async Task<JsonObject> SayAsync(string user, State s, string words)
    {
        if (s.Aboard && s.Driver is { } on)
        {
            if (IsOwnKind(s.Taxi!) && (string?)cavs()?.Call(user)["state"] == "coming")
                Note(s, "CAV", "I am loading my speech and language models: your order is heard, and answered in about a minute.");
            return await SendAsync(user, on, "Say", words) ? Answer(true, silent: true) : Answer(false, "The taxi did not hear you.");
        }
        // beside a taxi: the nearest within reach that has a driver; if none has one, its operator is asked for one
        if (s.Driver is null || !IsTaxi(s.Taxi ?? ""))
        {
            if (PersonaOf(user) is not { } persona || Thing(persona) is not { } me || me["X"] is null) return Answer(false, "Taxi: Walk to a taxi.");
            double x = (double)me["X"]!, y = (double)me["Y"]!;
            var near = m.Snapshot()["Things"]!.AsArray().OfType<JsonObject>().Where(t => IsTaxi((string?)t["ID"] ?? "") && t["X"] is not null)
                .Select(t => (ID: (string)t["ID"]!, D: Math.Sqrt(Math.Pow((double)t["X"]! - x, 2) + Math.Pow((double)t["Y"]! - y, 2))))
                .Where(t => t.D <= 10).OrderBy(t => t.D).ToList();
            if (near.Count == 0) return Answer(false, "Taxi: Walk to a taxi.");
            var found = near.Select(t => (t.ID, Driver: DriverOf(t.ID))).FirstOrDefault(t => t.Driver is not null);
            if (found.Driver is null)
            {
                var called = drivers()?.Call();
                if (called is null) return Answer(false, "Taxi: The taxi operator does not answer.");
                if ((string?)called["state"] == "coming") _ = Task.Run(() => AwaitDriverAsync(s));
                return Answer((string?)called["state"] != "none", "Taxi: " + (string?)called["text"]);
            }
            Stop(s); (s.Taxi, s.Driver) = (found.ID, found.Driver); Listen(user, s);
        }
        return await SendAsync(user, s.Driver!, "Say", words) ? Answer(true, silent: true) : Answer(false, "The taxi did not hear you.");
    }

    // A driver that was called: the person is told when a taxi has one (three minutes at most).
    private async Task AwaitDriverAsync(State s)
    {
        if (await UntilAsync(() => Taxis.Bays.Any(b => DriverOf(b.ID) is not null) && (string?)drivers()?.Call()["state"] == "ready", 180))
            Note(s, "Taxi", $"{Taxis.Bays.First(b => DriverOf(b.ID) is not null).ID} has its driver now: say \"Taxi, take me to ...\".");
        else Note(s, "Taxi", "No driver came: say \"Taxi, take me to ...\" to ask again.");
    }

    // THE FARE: asked of the person, who says yes or no; paid from the User's Wallet to the Taxi Service (Transact).
    private async Task<JsonObject> PayAsync(string user, State s, bool yes)
    {
        if (s.Pay is null || s.Driver is not { } driver) return Answer(true, silent: true);
        s.Pay = null; s.Paying = false;
        if (!yes) { Stop(s); return Answer(false, "You did not pay: the taxi does not take you."); }
        var r = await Me(user).PerformAsync("Transact", Uc2.C(with: [Taxis.FareTransaction($"Fare-{user}-{s.Taxi}-{Stamp()}", user)])).WaitAsync(Short);
        if (r.Http is < 200 or >= 300) return Answer(false, $"The fare was not paid: {r.Response.PaStatus?.Detail ?? r.Http.ToString()}");
        Note(s, "Taxi", $"Your {Taxis.Fare} MV$ are received.", desk: true);
        await SendAsync(user, driver, "Say", "paid");
        return Answer(true, silent: true);
    }

    private async Task<string?> BalanceAsync(string user)
    {
        using var rq = new HttpRequestMessage(HttpMethod.Get, $"/api/v3.0/items/{Uri.EscapeDataString(MInstance.WalletOf(user))}");
        rq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", m.TokenOf(user));
        using var cts = new CancellationTokenSource(Short);
        using var rs = await inside.SendAsync(rq, cts.Token);
        if (!rs.IsSuccessStatusCode) return null;
        var value = JsonNode.Parse(await rs.Content.ReadAsStringAsync(cts.Token))?["ItemValueOrRef"]?[0]?["Value"];
        return (value is JsonArray a ? a.FirstOrDefault() : value)?["Amount"]?.ToString();
    }

    private static void Stop(State s)
    {
        s.Listening?.Cancel(); s.Listening = null;
        if (!s.Aboard) (s.Taxi, s.Driver, s.MayBoard, s.MayAlight, s.Pay, s.Paying) = (null, null, false, false, null, false);
    }

    // WHAT THE CAV SAYS: the Messages its Process sends this User, as they arrive in its inbox. Those already there are not taken again. It ends with the dialogue, or ten minutes after
    // the page last asked when nobody is on board.
    private void Listen(string user, State s)
    {
        s.Listening?.Cancel();
        var stop = s.Listening = new CancellationTokenSource();
        var driver = s.Driver!;
        var heard = m.InboxWithSenders(user).Select(i => i.ID).ToHashSet(StringComparer.Ordinal);
        _ = Task.Run(async () =>
        {
            while (!stop.IsCancellationRequested && (s.Aboard || DateTime.UtcNow - s.Asked < TimeSpan.FromMinutes(10)))
            {
                try
                {
                    foreach (var (id, from) in m.InboxWithSenders(user))
                    {
                        if (from != driver || !id.StartsWith($"Taxi-{user}-", StringComparison.Ordinal) || !heard.Add(id)) continue;
                        var told = m.Get(id)?.Body?["MessageData"]?[0]?["MessageData"]?.GetValue<string>();
                        if (told is null || JsonNode.Parse(told) is not JsonObject reply || !await s.One.WaitAsync(TimeSpan.FromSeconds(90))) continue;
                        try { await HeardAsync(user, s, reply, stop.Token); } finally { s.One.Release(); }
                    }
                    await Task.Delay(600, stop.Token);
                }
                catch (OperationCanceledException) { }
                catch (Exception e) { Console.Error.WriteLine($"ride of {user}: {e.Message}"); try { await Task.Delay(2000, stop.Token); } catch (OperationCanceledException) { } }
            }
            if (!stop.IsCancellationRequested) Stop(s);      // the person has gone away: the dialogue ends
        });
    }

    private async Task HeardAsync(string user, State s, JsonObject reply, CancellationToken stop)
    {
        var (taxi, driver) = (s.Taxi!, s.Driver!);
        var say = reply["Say"]?.GetValue<string>(); var speech = reply["Speech"]?.GetValue<string>();
        if (say is not null || speech is not null) Note(s, taxi, say, speech, true);
        if (reply["Fare"] is not null && !s.Aboard && !s.Paying)
        {
            s.Paying = true;
            var has = await BalanceAsync(user);
            if (has is null) { s.Paying = false; Note(s, "MMM", "You have no Wallet in this M-Instance: enter again to be given one."); }
            else s.Pay = new JsonObject { ["taxi"] = taxi, ["amount"] = Taxis.Fare, ["has"] = has };
        }
        // please get on: the Right is given, and the person touches the door
        if (reply["GetIn"] is not null && !s.Aboard && !s.MayBoard)
        {
            if (!await CarryAsync(user, driver, true)) Note(s, "MMM", "The taxi could not be given the Right to carry you.");
            else
            {
                if (CarriedBy(user) == taxi) await ToDoorAsync(user, s);      // left in the car: out to the door first
                s.MayBoard = true; Note(s, taxi, $"Touch the door of {taxi} to get in.");
            }
        }
        // the CAV finds its passenger already on board: it is given the Right to carry it
        if (reply["Aboard"] is not null) { s.Aboard = true; s.MayBoard = false; await CarryAsync(user, driver, true); }
        var arrived = reply["Arrived"] is not null;
        if (reply["LetOff"] is not null || (arrived && IsOwnKind(taxi))) { s.Aboard = true; await LeaveAsync(user, s); }
        else if (arrived)
        {
            await CarryAsync(user, driver, false);
            s.MayAlight = true; Note(s, taxi, $"Touch the door of {taxi} to get out.");
            // the CAV sets down whoever stays two minutes
            _ = Task.Run(async () =>
            {
                try { await Task.Delay(TimeSpan.FromSeconds(110), stop); } catch (OperationCanceledException) { return; }
                if (s.MayAlight) await DoAsync(user, "leave", null, true);
            });
        }
    }
}
