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
        public DateTime LoadingSaid;
        public string? Order;                            // what was asked of a taxi while the model was being loaded
    }

    private readonly ConcurrentDictionary<string, State> states = new(StringComparer.Ordinal);
    private static readonly TimeSpan Short = TimeSpan.FromSeconds(10);
    public bool AnyoneRiding => states.Values.Any(s => s.Aboard);      // the other CAVs of the city drive only then

    private State Of(string user) => states.GetOrAdd(user, _ => new State());
    private MmmClient Me(string user) => new(inside, user, m.TokenOf(user));
    private string? PersonaOf(string user) => (string?)m.InfoOf(user)?["Persona"];
    // WHERE A PERSONA OR A CAR IS, asked of MMM Item PoV in the name of the User whose Process this is (N-105); null when it may not know, or it is nowhere.
    private async Task<Pov?> PovAsync(string user, string? item) =>
        item is null ? null : Pov.Of(await SpatialServices.AskForAsync(inside, m, user, "pov " + item));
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

    // THE VEHICLE ONE IS ON, as MMM Item PoV says it: a taxi or one's own kind of CAV.
    private async Task<string?> CarriedByAsync(string user) =>
        (await PovAsync(user, PersonaOf(user)))?.On is { } on && (IsTaxi(on) || IsOwnKind(on)) ? on : null;

    private string? DriverOf(string vehicle) => IsOwnKind(vehicle) ? vehicle[..^"-Vehicle".Length]
        : m.HoldersOf(vehicle).FirstOrDefault(h => h != Taxis.Service && string.Join(" ", m.RightsOf(h).Select(r => r.ToJsonString())).Contains($"Taxi-Hire-{vehicle}-"));

    // Aboard, the CAV and its driver as the world has them: a page or a server started again during a ride goes on with it.
    private async Task ReconcileAsync(string user, State s)
    {
        // only when no ride is being spoken of, and not more often than every three seconds
        if (s.Driver is not null || DateTime.UtcNow - s.Looked < TimeSpan.FromSeconds(3)) return;
        s.Looked = DateTime.UtcNow;
        if (await CarriedByAsync(user) is not { } car || DriverOf(car) is not { } driver) return;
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
            if (!s.Aboard || PersonaOf(user) is not { } persona || await PovAsync(user, car) is not { In: { } place } t) return;
            double yaw = t.Yaw;
            var seat = Taxis.Beside(t.X, t.Y, yaw, Taxis.FrontSeat); var centre = World.CentreOf(World.Load(repo), place);
            await Me(user).PerformAsync("MM-Move", Uc2.C(persona, from: (await PovAsync(user, persona))?.In ?? place, to: place,
                with: [DoorUseCase.Attitude($"SA-seat-{user}-{Stamp()}", seat.X - centre.X, seat.Y - centre.Y, yaw > 180 ? yaw - 360 : yaw)])).WaitAsync(Short);
            if (await CallOwnAsync(user, s) is { } failed) { Note(s, "CAV", (string?)failed["text"]); return; }
            if (!await CarryAsync(user, driver, true)) { Note(s, "CAV", "The CAV could not be given the Right to carry you."); return; }
            await SendAsync(user, driver, "Aboard", $"aboard {persona} {place}");
        }
        catch (Exception e) { Console.Error.WriteLine($"ride of {user}: {e.Message}"); }
        finally { s.One.Release(); }
    }

    public async Task<JsonObject> GetAsync(string user, long since)
    {
        var s = Of(user); s.Asked = DateTime.UtcNow;
        if (s.One.CurrentCount == 1 && await s.One.WaitAsync(0))
            try { await ReconcileAsync(user, s); }
            finally { s.One.Release(); }
        lock (s.Notes)
            return new JsonObject
            {
                ["n"] = s.Seen, ["taxi"] = s.Taxi, ["driver"] = s.Driver, ["aboard"] = s.Aboard, ["mayBoard"] = s.MayBoard, ["mayAlight"] = s.MayAlight,
                ["pay"] = s.Pay?.DeepClone(), ["moved"] = s.Moved?.DeepClone(),
                ["notes"] = new JsonArray(s.Notes.Where(n => (long)n["n"]! > since).Select(n => n.DeepClone()).ToArray())
            };
    }

    private static JsonObject Answer(bool ok, string? text = null, bool silent = false) => new() { ["ok"] = ok, ["text"] = text, ["silent"] = silent };

    // ONE RULE FOR WHOEVER IS SPOKEN TO (W41; 2026-12-30: "this is a general rule whenever i start talking to a cav"): own CAV or taxi, on board or not, a program that is
    // still loading is announced at once, before anything is understood or waited for; the words are then carried out when it has loaded. Every way of speaking passes here.
    private void SayIfLoading(string user, State s, string what)
    {
        var own = what is "board-mine" or "send-mine" || s.Taxi is { } t && IsOwnKind(t);
        if ((string?)(own ? cavs()?.Call(user) : drivers()?.Call())?["state"] == "coming") Loading(s, own ? "CAV" : "Taxi");
    }
    private void Loading(State s, string who)
    {
        if (DateTime.UtcNow - s.LoadingSaid < TimeSpan.FromSeconds(5)) return;      // said once for one request
        s.LoadingSaid = DateTime.UtcNow;
        Note(s, who, "Model being loaded");
    }

    // What the person did: "say" (words to a taxi or to its own CAV), "board-mine", "touch" (the door), "leave", "pay" (yes or no).
    public async Task<JsonObject> DoAsync(string user, string what, string? words, bool yes)
    {
        var s = Of(user); s.Asked = DateTime.UtcNow;
        if (what is "say" or "board-mine" or "send-mine") SayIfLoading(user, s, what);
        if (!await s.One.WaitAsync(TimeSpan.FromSeconds(90))) return Answer(false, "The ride is still busy with what was asked before.");
        try
        {
            await ReconcileAsync(user, s);
            return what switch
            {
                "say" when words is { Length: > 0 } => await SayAsync(user, s, words),
                "board-mine" => await BoardMineAsync(user, s),
                "send-mine" when words is { Length: > 0 } => await SendMineAsync(user, s, words),
                "touch" => await TouchAsync(user, s, words),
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
        if (PersonaOf(user) is not { } persona || await PovAsync(user, s.Taxi) is not { In: { } place } car) return false;
        double x = car.X, y = car.Y, yaw = car.Yaw;
        var door = Taxis.Beside(x, y, yaw, Taxis.DoorOf(SeatOf(s.Taxi!)));
        var centre = World.CentreOf(World.Load(repo), place);
        var facing = (Math.Atan2(-(x - door.X), y - door.Y) * 180 / Math.PI + 360) % 360;
        var from = (await PovAsync(user, persona))?.In ?? place;
        var r = await Me(user).PerformAsync("MM-Move", Uc2.C(persona, from: from, to: place,
            with: [DoorUseCase.Attitude($"SA-ride-{user}-{Stamp()}", door.X - centre.X, door.Y - centre.Y, facing > 180 ? facing - 360 : facing)])).WaitAsync(Short);
        if (r.Http is < 200 or >= 300) return false;
        lock (s.Notes) s.Moved = new JsonObject { ["n"] = ++s.Seen, ["x"] = door.X, ["y"] = door.Y, ["yaw"] = facing, ["at"] = place };
        return true;
    }

    private async Task<bool> UntilAsync(Func<Task<bool>> done, int seconds)
    {
        for (var i = 0; i < seconds * 4; i++) { if (await done()) return true; await Task.Delay(250); }
        return await done();
    }

    private async Task<JsonObject> BoardAsync(string user, State s)
    {
        s.MayBoard = false;
        if (s.Taxi is not { } taxi || s.Driver is not { } driver || PersonaOf(user) is not { } persona) return Answer(false, "There is no CAV to get on.");
        if (!await ToDoorAsync(user, s)) return Answer(false, "I could not go to its door.");
        await SendAsync(user, driver, "Door", "open the door");
        if (!await UntilAsync(() => Task.FromResult(m.Get(taxi)?.Properties.GetValueOrDefault("OpenState")?.ToString().Contains("Open") == true), 10))
        {
            Note(s, taxi, $"{taxi} did not open its door.");
            return Answer(false, $"{taxi} did not open its door.");
        }
        // the CAV moves the Persona onto its seat, under the Right given it
        await SendAsync(user, driver, "Aboard", $"aboard {persona} {(await PovAsync(user, persona))?.In}");
        if (!await UntilAsync(async () => await CarriedByAsync(user) == taxi, 15)) return Answer(false, "I could not get on board: all its seats may be taken.");
        s.Aboard = true; s.Moved = null;
        Note(s, taxi, $"You are in {taxi}. Say where you want to go.");
        return Answer(true, silent: true);
    }

    // THE DOOR OF ANY CAR ANSWERS A TOUCH (W55): invited, one gets in; one's own CAV is got on board at any time (it is called and loaded if need be); a taxi is asked to open, and asks
    // for its fare first; a car that is somebody else's says so.
    private async Task<JsonObject> TouchAsync(string user, State s, string? car)
    {
        if (s.Aboard) return s.MayAlight ? await LeaveAsync(user, s) : Answer(true, silent: true);
        if (s.MayBoard && (car is null || car == s.Taxi)) return await BoardAsync(user, s);
        if (car is null) return Answer(true, silent: true);
        if (!IsTaxi(car) && car != PersonalCavs.VehicleOf(user)) return Answer(false, "That CAV is not yours.");
        if (await PovAsync(user, PersonaOf(user)) is not { } me || await PovAsync(user, car) is not { } it || it.From(me.X, me.Y) > 6) return Answer(false, "Go closer to touch its door.");
        return IsTaxi(car) ? await SayAsync(user, s, "open the door") : new JsonObject { ["ok"] = true, ["board"] = true };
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
        var told = false;
        for (var i = 0; i < 40; i++)
        {
            var called = cavs()?.Call(user);
            if (called is null || (string?)called["state"] == "none") return Answer(false, (string?)called?["text"] ?? "This M-Instance has no CAV to call.");
            if ((string?)called["state"] == "coming" && !told) { told = true; Loading(s, "CAV"); }
            if ((string?)called["state"] == "ready") return null;      // loaded: carried out at once (W41)
            await Task.Delay(2000);
        }
        return Answer(false, "The CAV did not come.");
    }

    private async Task<JsonObject> BoardMineAsync(string user, State s)
    {
        if (s.Aboard) return Answer(true, "I am already on board.");
        if (await CallOwnAsync(user, s) is { } failed) return failed;
        var vehicle = PersonalCavs.VehicleOf(user); var driver = vehicle[..^"-Vehicle".Length];
        if (!await UntilAsync(async () => await PovAsync(user, vehicle) is not null, 10)) return Answer(false, "I do not see your CAV.");
        Stop(s); (s.Taxi, s.Driver) = (vehicle, driver); Listen(user, s);
        if (!await CarryAsync(user, driver, true)) return Answer(false, "The CAV could not be given the Right to carry you.");
        var boarded = await BoardAsync(user, s);
        return boarded["ok"]!.GetValue<bool>() ? Answer(true, "I am on board your CAV: say where you want to go.") : boarded;
    }

    // THE CAV GOES WITHOUT ITS OWNER ONLY WHEN SO TOLD (2026-12-30): "by yourself", "on your own", "alone", "without me"; any other order given from outside puts its owner on board.
    private static readonly System.Text.RegularExpressions.Regex ByItself =
        new(@"[\s,]*(\b(and|then)\s+)?(\bgo\s+)?\b(by (yourself|itself)|on your own|alone|without me)\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

    private async Task<JsonObject> SendMineAsync(string user, State s, string words)
    {
        if (!ByItself.IsMatch(words)) return new JsonObject { ["ok"] = true, ["board"] = true };
        if (s.Aboard) return Answer(false, "You are on board: get out first, then send the CAV.");
        if (await CallOwnAsync(user, s) is { } failed) return failed;
        var vehicle = PersonalCavs.VehicleOf(user); var driver = vehicle[..^"-Vehicle".Length];
        Stop(s); (s.Taxi, s.Driver) = (vehicle, driver); Listen(user, s);
        return await SendAsync(user, driver, "Say", "alone " + ByItself.Replace(words, "").Trim()) ? Answer(true, silent: true) : Answer(false, "The CAV did not hear you.");
    }

    private async Task<JsonObject> SayAsync(string user, State s, string words)
    {
        if (s.Aboard && s.Driver is { } on)
        {
            if (IsOwnKind(s.Taxi!) && ByItself.IsMatch(words)) return Answer(false, "You are on board: get out first, then send the CAV.");
            return await SendAsync(user, on, "Say", words) ? Answer(true, silent: true) : Answer(false, "The taxi did not hear you.");
        }
        // beside a taxi: the nearest within reach that has a driver; if none has one, its operator is asked for one
        if (s.Driver is null || !IsTaxi(s.Taxi ?? ""))
        {
            if (await PovAsync(user, PersonaOf(user)) is not { } me) return Answer(false, "Taxi: Walk to a taxi.");
            var taxis = (await Task.WhenAll(Taxis.Bays.Select(b => PovAsync(user, b.ID)))).OfType<Pov>();
            var near = taxis.Select(t => (ID: t.Item, D: t.From(me.X, me.Y))).Where(t => t.D <= 10).OrderBy(t => t.D).ToList();
            if (near.Count == 0) return Answer(false, "Taxi: Walk to a taxi.");
            var found = near.Select(t => (t.ID, Driver: DriverOf(t.ID))).FirstOrDefault(t => t.Driver is not null);
            if (found.Driver is null)
            {
                var called = drivers()?.Call();
                if (called is null) return Answer(false, "Taxi: The taxi operator does not answer.");
                if ((string?)called["state"] == "coming")
                {
                    // the order is kept and carried out when the model is loaded (W41): a later one takes its place
                    var waiting = s.Order is not null; s.Order = words;
                    if (waiting) return Answer(true, "Taxi: Model being loaded");
                    _ = Task.Run(() => OrderAsync(user, s));
                    return Answer(true, silent: true);
                }
                // a driver is loaded and waiting: the order goes to it at once, wherever at the rank the person stands (W41)
                if ((string?)called["state"] == "ready" && (string?)called["taxi"] is { } free && DriverOf(free) is { } ready) found = (free, ready);
                else return Answer((string?)called["state"] != "none", "Taxi: " + (string?)called["text"]);
            }
            Stop(s); (s.Taxi, s.Driver) = (found.ID, found.Driver); Listen(user, s);
        }
        return await SendAsync(user, s.Driver!, "Say", words) ? Answer(true, silent: true) : Answer(false, "The taxi did not hear you.");
    }

    // AN ORDER GIVEN WHILE THE MODEL IS BEING LOADED (2026-12-29, W41): the Workflow MMM-TaxiOrder.orch says what is done - the person is told, the order waits, and is carried out
    // as soon as a taxi has its driver. Here are only the things its steps act on.
    private async Task OrderAsync(string user, State s)
    {
        try
        {
            var read = 0;
            static string Text(string t) => Mpai.Core.MpaiJson.ToJson(Mpai.Core.BasicTextObject.FromText(t));
            async Task<string?> DriverAsync()
            {
                if (!await UntilAsync(() => Task.FromResult((string?)drivers()?.Call()["state"] == "ready" && Taxis.Bays.Any(b => DriverOf(b.ID) is not null)), 180)) return null;
                await s.One.WaitAsync();
                try
                {
                    // the taxi beside the person, or the one that has a driver
                    var me = await PovAsync(user, PersonaOf(user));
                    var taxis = (await Task.WhenAll(Taxis.Bays.Select(b => PovAsync(user, b.ID)))).OfType<Pov>();
                    var near = me is null ? null : taxis.Where(t => DriverOf(t.Item) is not null).OrderBy(t => t.From(me.X, me.Y)).Select(t => t.Item).FirstOrDefault();
                    var taxi = near ?? Taxis.Bays.First(b => DriverOf(b.ID) is not null).ID;
                    Stop(s); (s.Taxi, s.Driver) = (taxi, DriverOf(taxi)); Listen(user, s);
                    return Text(taxi);
                }
                finally { s.One.Release(); }
            }
            var devices = new Mpai.Ua.DeviceRegistry()
                // the three things the Workflow acquires, in its order: the order, that the model is being loaded, and the driver
                .RegisterAcquire("OSD-BTO-V1.5", async (bool _, string? _) => ++read switch { 1 => Text(s.Order ?? ""), 2 => Text("loading"), _ => await DriverAsync() })
                .RegisterPresent("taxi", async shown =>
                {
                    if (shown.TryGetValue("Display", out var told)) Note(s, "Taxi", told);
                    else if (s.Order is { } order && s.Driver is { } driver && !await SendAsync(user, driver, "Say", order)) Note(s, "Taxi", "The taxi did not hear you.");
                });
            var workflow = new Mpai.Wdl.WorkflowReader().Read(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "MMM-TaxiOrder.orch")));
            await new Mpai.Ua.WorkflowInterpreter(null!, devices).RunAsync(workflow, CancellationToken.None);      // no step asks a Controller anything
        }
        catch (Exception e) { Console.Error.WriteLine($"ride of {user}: {e.Message}"); Note(s, "Taxi", "The order could not be carried out: " + e.Message); }
        finally { s.Order = null; }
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
                        m.NoteRead(user, id);      // read: it goes 10 minutes later (2026-12-29: never marked, they stayed a day, 19 MB of the state)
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
                if (await CarriedByAsync(user) == taxi) await ToDoorAsync(user, s);      // left in the car: out to the door first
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
