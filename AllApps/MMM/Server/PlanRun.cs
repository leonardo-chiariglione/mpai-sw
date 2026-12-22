using System.Collections.Concurrent;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Threading.Channels;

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
        () => BehindNearestFrontDoor() is { } hall ? (string?)FrontDoorOf(hall)?["id"] : null,
        door => BehindNearestFrontDoor() is { } hall && IsOpen(door, hall))
    {
        Started = () => Interlocked.Increment(ref performing),
        Finished = () => { Active(); Interlocked.Decrement(ref performing); },
        Done = () => { if (OrderFile is not null && File.Exists(OrderFile)) File.Delete(OrderFile); }
    };
    private OrderWorkflow? orderWorkflow;

    // THE ID OF THE H-USER in the M-Instance (the User's Process ID, not the name it is called): the Source ID of what it says to this A-User (2026-12-21).
    private string HUserId() => m.HumanProcessOf(User) ?? "my H-User";

    // THE H-USER AS IT IS CALLED in the M-Instance (the name given at registration: "Leo"); with none given, the User's own ID.
    private string HUserName() =>
        m.HumanProcessOf(User) is { } hUser ? (string?)m.InfoOf(hUser)?["HUserName"] ?? hUser : "my H-User";

    // True when a Workflow is running and takes what was heard.
    private bool Publish(string kind, string words) => Orders.Publish(kind, words);
    private void StopWorkflows() => orderWorkflow?.Stop();
    private void RegisterEvents(DeviceRegistry devices) => Orders.Register(devices);
    private void RunPlan(JsonObject data) => Orders.Run(data);

    // THE STATE OF THE HOME, as Domain Access gives it to Planning: where the A-User is, whether the front door is open, whom it serves, and where the front door leads.
    private JsonObject? DomainState()
    {
        // IN THE DOOR M-INSTANCE (a Persona in no place of the building's world) the State is that of its Door, Room and Porch
        if (Where() is { } here && !InTheBuilding(here) && m.Get(DoorUseCase.Door) is not null) return DoorUseCase.DomainStateOf(m);
        if (BehindNearestFrontDoor() is not { } hall || (string?)FrontDoorOf(hall)?["id"] is not { } door || Where() is not { } at) return null;
        var (me_, doorstep) = (User.Split('-')[0], hall + "-Doorstep");
        var relations = new JsonArray();
        void Is(string subject, string relation, string value) => relations.Add(new JsonObject
        {
            ["Relation"] = new JsonObject { ["Subject"] = subject, ["Relation"] = relation, ["Object"] = value }, ["Source"] = "captured"
        });
        Is(me_, PlnAim.At, at == doorstep ? doorstep : hall);
        Is(me_, PlnAim.Serves, HUserName());
        Is(door, PlnAim.OpenState, IsOpen(door, hall) ? "Open" : "Closed");
        Is(door, PlnAim.LeadsInto, hall);
        Is(door, PlnAim.LeadsOutTo, doorstep);
        Is("door", PlnAim.PlaceOf, hall + PlnAim.ByDoor);
        Is("doorstep", PlnAim.PlaceOf, doorstep);
        // ALL THE M-LOCATIONS, EACH IN ITS CONTEXT: a place within the place that contains it, the outermost within the M-Instance; and the Items that stand in a place.
        foreach (var (id, _) in m.List("MMM-LOC")) Is(id, PlnAim.Within, m.Get(id)?.Location ?? m.ID);
        foreach (var item in new[] { door, (string?)m.InfoOf(User)?["Persona"] }) if (item is not null && m.Get(item)?.Location is { } place) Is(item, PlnAim.Within, place);
        return new JsonObject { ["Header"] = "MMC-STT-V2.5", ["StateID"] = PgmAim.NewId("stt"), ["StateTime"] = PgmAim.Time(), ["Relations"] = relations };
    }

    private bool IsOpen(string door, string hall) => m.ClosedBetween(hall + "-Doorstep", hall).All(d => d != door);
}
