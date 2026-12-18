using System.Text.Json.Nodes;
using Mpai.Mmm.Client;
using Mpai.Pgm;

namespace Mpai.Mmm.Server;

// THE MEETING ROOM, KNOWN TO AN A-USER (2026-12-17, the user: "Anna knows the meeting room"). The A-User that is the Secretary of a meeting sits in the meeting room, as any
// participant does. Its Domain Knowledge was the home's; here the meeting room joins it: the room it is in, the door out of it, the corridor behind the door. Its State, written
// before each command as the home's is, tells where it is, whom it serves, and what the door connects - in the same terms, so that "walk to the door" is planned as
// "walk to the front door" is: the room is what a hall is, the corridor what the doorstep is.
public sealed partial class AUserAgent
{
    private bool meetingKnown;
    private string? lastSeat;      // the seat of the meeting room the A-User last sat in

    // The meeting room the Persona is in (the room itself or one of its seats), with its door: null when it is elsewhere.
    private JsonObject? MeetingRoomOf()
    {
        if (Where() is not { } at) return null;
        return World.Load(repo)["buildings"]!.AsArray().OfType<JsonObject>().SelectMany(b => b["rooms"]!.AsArray().OfType<JsonObject>())
            .FirstOrDefault(r => (string?)r["kind"] == "meeting" && r["door"] is JsonObject && ((string?)r["id"] is { } id) && (at == id || at.StartsWith(id + "-", StringComparison.Ordinal)));
    }

    // The State of a meeting room, in the terms of the home's: where the A-User is, whom it serves, what the door leads into and out to, and where each place is.
    private JsonObject? MeetingState()
    {
        if (MeetingRoomOf() is not { } room || (string?)room["id"] is not { } roomId || room["door"] is not JsonObject door || (string?)door["id"] is not { } doorId || (string?)door["from"] is not { } corridor) return null;
        var me_ = User.Split('-')[0];
        var relations = new JsonArray();
        void Is(string subject, string relation, string value) => relations.Add(new JsonObject
        {
            ["Relation"] = new JsonObject { ["Subject"] = subject, ["Relation"] = relation, ["Object"] = value }, ["Source"] = "captured"
        });
        Is(me_, PlnAim.At, roomId);
        // the seat the A-User had in this room, kept when it is seated and carried to the planner: "return to your seat" is a walk to it
        if (Where() is { } here && here != roomId && here.StartsWith(roomId + "-", StringComparison.Ordinal)) lastSeat = here;
        // WHERE THE THINGS ARE, by the words a person uses for them: the place of each is a fact of the State, so that "go to the seat" and "go to the door" are one Action of the A-User
        if (lastSeat is not null) Is("seat", PlnAim.PlaceOf, lastSeat);
        Is("door", PlnAim.PlaceOf, roomId + PlnAim.ByDoor);
        Is(me_, PlnAim.Serves, HUserName());
        Is(doorId, PlnAim.OpenState, "Open");          // the doors of the building stand open: who may go through is the Rights of the M-Instance
        Is(doorId, PlnAim.LeadsInto, roomId);
        Is(doorId, PlnAim.LeadsOutTo, corridor);
        foreach (var (id, _) in m.List("MMM-LOC")) Is(id, PlnAim.Within, m.Get(id)?.Location ?? m.ID);
        if ((string?)m.InfoOf(User)?["Persona"] is { } persona && m.Get(persona)?.Location is { } place) Is(persona, PlnAim.Within, place);
        return new JsonObject { ["Header"] = "MMC-STT-V2.5", ["StateID"] = PgmAim.NewId("stt"), ["StateTime"] = PgmAim.Time(), ["Relations"] = relations };
    }

    // What the A-User knows of the meeting room it is in, besides the places of the world it has: the door, and the corridor behind it by the words a person says.
    private void AddMeetingKnowledge(JsonArray items)
    {
        if (MeetingRoomOf() is not { } room || room["door"] is not JsonObject door || (string?)door["from"] is not { } corridor || (string?)door["id"] is not { } doorId) return;
        const string Mmm = "https://ontologies.mpai.community/MMM4/V3.0/mmm#";
        var name = (string?)room["name"] ?? (string?)room["id"] ?? "the meeting room";
        foreach (var item in items.OfType<JsonObject>().Where(i => (string?)i["ItemID"] == corridor))
        {
            var more = item["Synonyms"] as JsonArray ?? new JsonArray();
            foreach (var w in new[] { "the door", "the exit", "the door of the meeting room", "the door of the " + name.ToLowerInvariant(), "outside the meeting room", "out of the meeting room" }) more.Add(w);
            item["Synonyms"] = more;
            item["Text"] = $"{item["Text"]} It is behind the door of the {name}: leaving the meeting room is walking there.";
        }
        items.Add(new JsonObject { ["ItemID"] = doorId, ["Name"] = (string?)door["name"] ?? doorId, ["Synonyms"] = new JsonArray(), ["Reference"] = doorId, ["Type"] = Mmm + "Item",
                                   ["Text"] = $"The door of the {name}, the way out of it: it leads to the corridor." });
    }

    // Before a command in a meeting room: its State, and its Knowledge once, as the home's are.
    private async Task GiveMeetingAsync()
    {
        if (MeetingState() is not { } state) { meetingKnown = false; return; }
        if (!meetingKnown) { meetingKnown = true; await WriteAsync("MMC-DKN-V2.5", KnowledgeOf()); }
        await WriteAsync("MMC-STT-V2.5", state);
    }
}
