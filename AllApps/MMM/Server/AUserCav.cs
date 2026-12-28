using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Mpai.Mmm.Client;

namespace Mpai.Mmm.Server;

// AN A-USER BOARDS THE CAV AS ITS HUMAN DOES (2026-12-27, the user: "why not. this is not specific of H-Users"): the CAV of its human is called, the A-User goes to its door, gives the CAV
// Process the Right to carry its Persona, asks for the door and says it is aboard; the CAV moves the Persona onto a free seat.
public sealed partial class AUserAgent
{
    private string? aboard;      // the CAV Process carrying this A-User

    // the CAV this A-User is on, as the world has it: a world or an A-User started again remembers nothing of it
    private string? CarriedBy()
    {
        var owner = (m.HumanOf(User) ?? "").Replace("-human", "");
        return m.Get(PersonalCavs.VehicleOf(owner))?.Properties.GetValueOrDefault("Passengers") is { } kept && kept.ToString().Contains($"\"{Persona}\"", StringComparison.Ordinal) ? "CAV-" + PersonalCavs.Who(owner) : null;
    }

    private static bool BoardingSaid(string words) =>
        Regex.IsMatch(words, @"\b(board|aboard)\b|\b(get|hop|climb|step|sit)\b[^,.;]*\b(in|into|inside|on)\b[^,.;]*\b(cav|car)\b", RegexOptions.IgnoreCase)
        && Regex.IsMatch(words, @"\b(cav|car)\b", RegexOptions.IgnoreCase)
        && !Regex.IsMatch(words, @"\b(taxi|cab|back|rear|beside|near|behind|next|not|don't|proving)\b|in front of|\bget out\b", RegexOptions.IgnoreCase);

    private async Task BoardAsync()
    {
        var owner = (m.HumanOf(User) ?? "").Replace("-human", "");
        var vehicle = PersonalCavs.VehicleOf(owner); var driver = "CAV-" + PersonalCavs.Who(owner);
        // its Process takes about a minute to listen once started, and what is sent to it before is not heard: it is asked until it says it is ready, as the page asks
        var started = DateTime.MinValue;
        for (var i = 0; ; i++)
        {
            var called = CallCav?.Invoke(owner);
            if (called is null || (string?)called["state"] == "none") { NotDone((string?)called?["text"] ?? "There is no CAV to call here."); return; }
            if ((string?)called["state"] == "coming" && started == DateTime.MinValue) { started = DateTime.UtcNow; Say("A-User", "I am calling the CAV."); }
            if ((string?)called["state"] == "ready" && (started == DateTime.MinValue || DateTime.UtcNow - started > TimeSpan.FromSeconds(50))) break;
            if (i >= 60) { NotDone("The CAV did not come."); return; }
            await Task.Delay(3000);
        }
        JsonObject? Car() => m.Snapshot()["Things"]!.AsArray().OfType<JsonObject>().FirstOrDefault(t => (string?)t["ID"] == vehicle);
        if (Car() is not { } car || (string?)car["At"] is not { } place) { NotDone("I do not see the CAV."); return; }
        double x = (double)car["X"]!, y = (double)car["Y"]!, yaw = (double?)car["Yaw"] ?? 0;
        bool Seated()
        {
            if (Placed(m, User) is not { } me0 || me0["X"] is null) return false;
            return new[] { Taxis.FrontRightSeat, Taxis.Seat, Taxis.RearLeftSeat }.Select(q => Taxis.Beside(x, y, yaw, q))
                .Any(s => Math.Sqrt(Math.Pow((double)me0["X"]! - s.X, 2) + Math.Pow((double)me0["Y"]! - s.Y, 2)) <= 0.35);
        }
        if (Seated()) { aboard = driver; Say("A-User", "I am already on board."); return; }
        if (!await ToPlaceAsync(place, false)) return;
        var door = Taxis.Beside(x, y, yaw, Taxis.Door); var centre = World.CentreOf(World.Load(repo), place);
        await MayWalkAsync(place);
        await me.PerformAsync("MM-Move", Uc2.C(Persona, to: place, with: [DoorUseCase.Attitude($"SA-own-{User}-{++made}", door.X - centre.X, door.Y - centre.Y, yaw > 180 ? yaw - 360 : yaw)]));
        if (!await ShownAsync("go to the door of the CAV", Check.AtAsync(place, door.X, door.Y))) return;
        var stamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var given = await me.PerformAsync("Rights Change", Uc2.C(driver, with: [Taxis.RidePA(Persona), Uc2.Rights($"Ride-Give-{Persona}-{driver}-{stamp}", "May", "Granted", Taxis.RideID(Persona))]));
        if (given.Http is < 200 or >= 300) { NotDone("The CAV could not be given the Right to carry me."); return; }
        async Task Tell(string what, string words) { var id = $"Taxi-{what}-{User}-{stamp}"; await me.PerformAsync("MM-Send", Uc2.C(id, to: driver, with: [Taxis.Message(id, words)])); }
        await Tell("Door", "open the door");
        if (await Check.PropertyAsync(vehicle, "OpenState", "Open", 10) is not null) { NotDone("The CAV did not open its door."); return; }
        await Tell("Aboard", $"aboard {Persona} {Where()}");
        if (await Check.OnAsync(vehicle, 10) is not null) { NotDone("I could not get on board: all its seats may be taken."); return; }
        aboard = driver;
        Did("I am on board the CAV.");
    }

    // Before going anywhere else: the CAV is told, and the Right to carry the Persona is taken back. Told only to get out, it steps out beside the car, and the world is asked whether it is out;
    // told to go somewhere, the going itself is checked. False when it is not out.
    private async Task<bool> LeaveCavAsync(bool beside)
    {
        if (aboard is not { } driver) return true;
        aboard = null;
        var stamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        await me.PerformAsync("Rights Change", Uc2.C(driver, with: [Taxis.RidePA(Persona), Uc2.Rights($"Ride-Take-{Persona}-{driver}-{stamp}", "May Not", "Granted", Taxis.RideID(Persona))]));
        var id = $"Taxi-Out-{User}-{stamp}";
        await me.PerformAsync("MM-Send", Uc2.C(id, to: driver, with: [Taxis.Message(id, "out")]));
        if (!beside) return true;
        if (m.Snapshot()["Things"]!.AsArray().OfType<JsonObject>().FirstOrDefault(t => (string?)t["ID"] == driver + "-Vehicle") is { } car && (string?)car["At"] is { } place)
        {
            var yaw = (double?)car["Yaw"] ?? 0;
            var spot = Taxis.Beside((double)car["X"]!, (double)car["Y"]!, yaw, Taxis.Door); var centre = World.CentreOf(World.Load(repo), place);
            await MayWalkAsync(place);
            await me.PerformAsync("MM-Move", Uc2.C(Persona, to: place, with: [DoorUseCase.Attitude($"SA-out-{User}-{++made}", spot.X - centre.X, spot.Y - centre.Y, yaw > 180 ? yaw - 360 : yaw)]));
            if (!await ShownAsync("get out of the CAV", Check.AtAsync(place, spot.X, spot.Y))) return false;
        }
        return await ShownAsync("get out of the CAV", Check.OnAsync(null, 10));
    }
}
