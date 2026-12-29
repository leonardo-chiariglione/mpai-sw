using System.Collections.Concurrent;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Threading.Channels;

using Mpai.Mmm.Client;
using Mpai.Pgm;
using Mpai.Ua;
using Mpai.Wdl;

namespace Mpai.Mmm.Server;

// THE WORKFLOW THE MODULE GIVES IS RUN BESIDE THE STANDING ONE (PGM-AUA 4.4). Basic Knowledge translates the order into a Goal, Planning composes the Workflow, the H-User accepts it,
// and the Module gives it at its Workflow output. The User Agent runs it with the interpreter of the Workflow Description Language: each 'perform' step asks the Module, which agrees
// or refuses; each 'offer' step takes what this class's devices bring - the bell, the front door opening, what somebody says.
public sealed partial class AUserAgent
{
    // The order workflow every A-User App shares (OrderWorkflow): this User Agent says which door is the front door, whether it is open, and what to do around a run.
    private OrderWorkflow Orders => orderWorkflow ??= new OrderWorkflow($"A-User {User}", m.ID, () => interpreter, () => stop.Token, words => Say("A-User", words),
        async () => await BehindNearestFrontDoorAsync() is { } hall ? (string?)FrontDoorOf(hall)?["id"] : null,
        door => RoomBehind(door) is { } hall && IsOpen(door, hall))
    {
        Started = () => Interlocked.Increment(ref performing),
        Finished = () => { Active(); Interlocked.Decrement(ref performing); },
        Done = () => { if (OrderFile is not null && File.Exists(OrderFile)) File.Delete(OrderFile); }
    };
    private OrderWorkflow? orderWorkflow;

    // THE VISITOR IS KEPT COMPANY UNTIL THE H-USER ARRIVES (2026-12-26, "entertain the visitor while I am getting there"): while the accepted Workflow waits for it, what others say is
    // marked for the Module, which answers it all; when the H-User's Persona is with the visitor, the Event the Workflow waits for is given.
    private CancellationTokenSource? company;
    private bool InCompany => company is { IsCancellationRequested: false };
    private void KeepCompany(JsonObject workflow)
    {
        if (((string?)workflow["WDL"])?.Contains("offer HumanArrived", StringComparison.Ordinal) != true) return;
        company?.Cancel(); left = false;
        var mine = company = CancellationTokenSource.CreateLinkedTokenSource(stop.Token);
        _ = Task.Run(async () =>
        {
            try
            {
                while (!await HumanIsWithVisitorAsync()) await Task.Delay(1500, mine.Token);
                mine.Token.ThrowIfCancellationRequested();
                left = true;
                mine.Cancel();
                await WriteAsync("MMM-EVT-V3.0", new JsonObject { ["Header"] = "MMM-EVT-V3.0", ["MInstanceID"] = m.ID, ["EventID"] = $"evt-{User}-{++made}", ["Offer"] = "HumanArrived", ["DescrMetadata"] = "my human is here" });
                Say("A-User", "You are here: I leave you with your visitor.");
            }
            catch (OperationCanceledException) { }
        });
    }

    // ONCE IT HAS LEFT THE H-USER WITH THE VISITOR IT SAYS NOTHING MORE TO THE VISITOR (N-103): what the Module still had to say to the visitor is dropped, and what the visitor says is the
    // H-User's to answer, until the A-User is given another order or somebody else speaks to it.
    private volatile bool left;
    private const double With = 2.0;      // metres: the H-User has arrived when it is in the visitor's room and this close (RULES.md W26)

    // WHETHER THE H-USER HAS ARRIVED (N-103, RULES.md W1): its Persona is in the home this A-User is in, in the same room as the visitor and within 2 m. The Points of View are asked of MMM Item
    // PoV and the rooms of Building Management, both through Domain Access and in the name of this A-User; what is not answered is not so.
    private async Task<bool> HumanIsWithVisitorAsync()
    {
        if (m.HumanProcessOf(User) is not { } human || (string?)m.InfoOf(human)?["Persona"] is not { } persona || await SpatialServices.PoVAsync(inside, m, User, persona) is not { } there) return false;
        if (await IsAtTheDoorWithTheVisitorAsync(human)) return true;
        if (await SpatialServices.InsideAsync(inside, m, User, there) is not { } room || (bool?)room["Home"] != true) return false;
        if (await SpatialServices.PoVAsync(inside, m, User, Persona) is not { } own || await SpatialServices.InsideAsync(inside, m, User, own) is not { } mine || (string?)mine["Building"] != (string?)room["Building"]) return false;
        foreach (var visitor in await VisitorsAsync((string)room["Building"]!))
            if (await SpatialServices.PoVAsync(inside, m, User, visitor) is { } at && await SpatialServices.InsideAsync(inside, m, User, at) is { } its
                && (string?)its["Room"] == (string?)room["Room"] && Apart(there, at) <= With) return true;
        return false;
    }
    // A VISITOR WHO HAS NOT COME IN IS AT THE DOOR (2026-12-29: the H-User reached the entrance hall, the visitor stood on the doorstep and nothing was said): the H-User is with it when the
    // front door is open and the H-User is in the entrance hall or on the doorstep (RULES.md W26).
    private async Task<bool> IsAtTheDoorWithTheVisitorAsync(string human)
    {
        if (await HomeEntranceAsync() is not { } hall || (string?)FrontDoorOf(hall)?["id"] is not { } door || !IsOpen(door, hall)) return false;
        var doorstep = hall + "-Doorstep";
        if ((string?)m.InfoOf(human)?["Location"] is not { } at || at != hall && at != doorstep) return false;
        if (keptCompany.Count == 0) await VisitorsAsync(HomeOf(hall) ?? hall);
        return keptCompany.Any(v => (string?)m.InfoOf(v)?["Location"] == doorstep);
    }
    private static double Apart(JsonObject a, JsonObject b)
    {
        double Of(JsonObject p, int i) => (double)p["PointOfView"]!["CartPosition"]![i]!;
        return Math.Sqrt(Math.Pow(Of(a, 0) - Of(b, 0), 2) + Math.Pow(Of(a, 1) - Of(b, 1), 2));
    }

    // The visitors: the Personae this A-User sees in the home that are of another human. With nobody else there, another A-User of its human is the visitor.
    private async Task<IReadOnlyList<string>> VisitorsAsync(string home)
    {
        var seen = await me.PerformAsync("MM-Capture", Uc2.C(at: home, with: Uc2.PointOfView("PoV-" + User)));
        var others = (seen.Response.Complements?.With?.OfType<JsonObject>().FirstOrDefault()?["ItemValueOrRef"]?[0]?["Things"]?.AsArray().OfType<JsonObject>() ?? [])
            .Where(t => (string?)t["Kind"] == "Persona" && (string?)t["Holder"] is { } h && h != User && h != m.HumanProcessOf(User)).ToList();
        var strangers = others.Where(t => m.HumanOf((string)t["Holder"]!) != m.HumanOf(User)).ToList();
        var visitors = strangers.Count > 0 ? strangers : others;
        keptCompany = visitors.Select(t => (string)t["Holder"]!).ToHashSet(StringComparer.Ordinal);
        return visitors.Select(t => (string)t["ID"]!).ToList();
    }
    private HashSet<string> keptCompany = [];      // the Users of those visitors

    // THE ID OF THE H-USER in the M-Instance (the User's Process ID, not the name it is called): the Source ID of what it says to this A-User (2026-12-21).
    private string HUserId() => m.HumanProcessOf(User) ?? "my H-User";

    // THE H-USER AS IT IS CALLED in the M-Instance (the name given at registration: "Leo"); with none given, the User's own ID.
    private string HUserName() =>
        m.HumanProcessOf(User) is { } hUser ? (string?)m.InfoOf(hUser)?["HUserName"] ?? hUser : "my H-User";

    // True when a Workflow is running and takes what was heard.
    private bool Publish(string kind, string words) => Orders.Publish(kind, words);
    private void StopWorkflows() { orderWorkflow?.Stop(); company?.Cancel(); company = null; left = false; }
    private void RegisterEvents(DeviceRegistry devices) => Orders.Register(devices);
    private void RunPlan(JsonObject data) => Orders.Run(data);

    // THE STATE OF THE HOME, as Domain Access gives it to Planning: where the A-User is, whether the front door is open, whom it serves, and where the front door leads.
    private async Task<JsonObject?> DomainStateAsync()
    {
        // IN THE DOOR M-INSTANCE (a Persona in no place of the building's world) the State is that of its Door, Room and Porch
        var at = await WhereAsync();
        if (at is { } here && !InTheBuilding(here) && m.Get(DoorUseCase.Door) is not null) return DoorUseCase.DomainStateOf(m);
        if (at is null || await HomeEntranceAsync() is not { } hall || (string?)FrontDoorOf(hall)?["id"] is not { } door) return null;
        var (me_, doorstep) = (User.Split('-')[0], hall + "-Doorstep");
        var relations = new JsonArray();
        void Is(string subject, string relation, string value) => relations.Add(new JsonObject
        {
            ["Relation"] = new JsonObject { ["Subject"] = subject, ["Relation"] = relation, ["Object"] = value }, ["Source"] = "captured"
        });
        Is(me_, PlnAim.At, at == doorstep ? doorstep : hall);
        // away from the home, what sounds in it is not heard: said, so that a plan that waits for the bell goes in first
        if (at != doorstep && HomeOf(RoomOf(at)) != HomeOf(hall)) Is(me_, PlnAim.AwayFrom, HomeOf(hall) ?? hall);
        Is(me_, PlnAim.Serves, HUserName());
        Is(door, PlnAim.OpenState, IsOpen(door, hall) ? "Open" : "Closed");
        Is(door, PlnAim.LeadsInto, hall);
        Is(door, PlnAim.LeadsOutTo, doorstep);
        Is("door", PlnAim.PlaceOf, hall + PlnAim.ByDoor);
        Is("doorstep", PlnAim.PlaceOf, doorstep);
        // ALL THE M-LOCATIONS, EACH IN ITS CONTEXT: a place within the place that contains it, the outermost within the M-Instance; and the Items that stand in a place.
        foreach (var (id, _) in m.List("MMM-LOC")) Is(id, PlnAim.Within, m.Get(id)?.Location ?? m.ID);
        if (m.Get(door)?.Location is { } place) Is(door, PlnAim.Within, place);
        Is(Persona, PlnAim.Within, at);
        return new JsonObject { ["Header"] = "MMC-STT-V2.5", ["StateID"] = PgmAim.NewId("stt"), ["StateTime"] = PgmAim.Time(), ["Relations"] = relations };
    }

    private string? RoomBehind(string door) => World.Load(repo)["buildings"]!.AsArray().OfType<JsonObject>().SelectMany(b => b["rooms"]!.AsArray().OfType<JsonObject>())
        .FirstOrDefault(r => (string?)r["door"]?["id"] == door)?["id"] is { } id ? (string)id! : null;

    private bool IsOpen(string door, string hall) => m.ClosedBetween(hall + "-Doorstep", hall).All(d => d != door);
}
