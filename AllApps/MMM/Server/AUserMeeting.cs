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
    private JsonObject? inMeetingRoom;      // as last asked: what the Domain Knowledge says of it
    private async Task<JsonObject?> MeetingRoomOfAsync()
    {
        if (await WhereAsync() is not { } at) return inMeetingRoom = null;
        return inMeetingRoom = World.Load(repo)["buildings"]!.AsArray().OfType<JsonObject>().SelectMany(b => b["rooms"]!.AsArray().OfType<JsonObject>())
            .FirstOrDefault(r => (string?)r["kind"] == "meeting" && r["door"] is JsonObject && ((string?)r["id"] is { } id) && (at == id || at.StartsWith(id + "-", StringComparison.Ordinal)));
    }

    private string? SeatFile => OrderFile is null ? null : Path.Combine(Path.GetDirectoryName(OrderFile)!, "seat.txt");

    // The meeting room of the world and the seat the A-User has in it: the seat it last sat in (kept in a file, so that it is still its seat after a restart), else the first seat nobody has.
    private async Task<(JsonObject Room, string Seat)?> SeatOfTheAUserAsync()
    {
        var rooms = World.Load(repo)["buildings"]!.AsArray().OfType<JsonObject>().SelectMany(b => b["rooms"]!.AsArray().OfType<JsonObject>())
            .Where(r => (string?)r["kind"] == "meeting" && r["door"] is JsonObject && r["seats"] is JsonArray).ToList();
        if (lastSeat is null && SeatFile is { } f && File.Exists(f)) lastSeat = File.ReadAllText(f).Trim();
        if (lastSeat is not null && rooms.FirstOrDefault(r => r["seats"]!.AsArray().Any(q => (string?)q?["id"] == lastSeat)) is { } mine) return (mine, lastSeat);
        var taken = (await PlanAsync()).SelectMany(r => (r["Seats"] as JsonArray ?? []).OfType<JsonObject>()).Where(q => (bool)q["Taken"]!).Select(q => (string)q["id"]!).ToHashSet();
        foreach (var r in rooms)
            if (r["seats"]!.AsArray().OfType<JsonObject>().Where(q => (bool?)q["own"] != true).Select(q => (string)q["id"]!).FirstOrDefault(id => !taken.Contains(id)) is { } free) return (r, free);
        return null;
    }

    // Whether the place is one of the building's world (the square, a building, a room, or a seat of one): the places of the world file.
    private bool InTheBuilding(string place)
    {
        // (every room, also those whose name another has: the rooms of a villa are called as those of the Apartment)
        var known = (buildingPlaces ??= AUserAgents.PlacesOf(repo).Values.Concat(Named.Keys).ToHashSet(StringComparer.OrdinalIgnoreCase));
        return known.Contains(place) || known.Any(k => place.StartsWith(k + "-", StringComparison.OrdinalIgnoreCase));
    }
    private HashSet<string>? buildingPlaces;

    // The State of a meeting room, in the terms of the home's: where the A-User is, whom it serves, what the door leads into and out to, and where each place is. From outside the room it
    // says where the A-User's seat and the door are, so that "return to your seat" is a walk to it.
    private async Task<JsonObject?> MeetingStateAsync()
    {
        var inside = await MeetingRoomOfAsync();
        var at = await WhereAsync();
        // in a home (its rooms and the doorstep in front of its door) the State is the home's; in a world that is not the building's (the door's M-Instance: Room, Doorway, Hall) there is no meeting room to know
        if (inside is null && at is { } now && (HomeOf(now) is not null || now.EndsWith("-Doorstep", StringComparison.Ordinal) || !InTheBuilding(now))) return null;
        // OUTSIDE THE ROOM IT SPEAKS ONLY WHEN THE ORDER IS ABOUT A SEAT OR A MEETING (2026-12-29: an A-User on the Square, told to open the door, was given a meeting room's door and
        // answered "I do not know how to: open the door"): else the State is that of the home
        if (inside is null && !System.Text.RegularExpressions.Regex.IsMatch($"{lastOrder} {lastCommand}", @"\b(seat|sit|meeting|posto|siège|sitz|asiento|lugar)\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase)) return null;
        var outside = inside is null ? await SeatOfTheAUserAsync() : null;
        if ((inside ?? outside?.Room) is not { } room || (string?)room["id"] is not { } roomId || room["door"] is not JsonObject door || (string?)door["id"] is not { } doorId || (string?)door["from"] is not { } corridor) return null;
        var me_ = User.Split('-')[0];
        var relations = new JsonArray();
        void Is(string subject, string relation, string value) => relations.Add(new JsonObject
        {
            ["Relation"] = new JsonObject { ["Subject"] = subject, ["Relation"] = relation, ["Object"] = value }, ["Source"] = "captured"
        });
        Is(me_, PlnAim.At, inside is not null ? roomId : at ?? corridor);
        // the seat the A-User had in this room, kept when it is seated and carried to the planner: "return to your seat" is a walk to it
        if (inside is not null && at is { } here && here != roomId && here.StartsWith(roomId + "-", StringComparison.Ordinal) && here != lastSeat)
        {
            lastSeat = here;
            if (SeatFile is { } sf) File.WriteAllText(sf, here);
        }
        // WHERE THE THINGS ARE, by the words a person uses for them: the place of each is a fact of the State, so that "go to the seat" and "go to the door" are one Action of the A-User
        if ((lastSeat ?? outside?.Seat) is { } seat) Is("seat", PlnAim.PlaceOf, seat);
        Is("door", PlnAim.PlaceOf, roomId + PlnAim.ByDoor);
        // "THE MEETING ROOM" IS THAT OF THE MEETING IT SITS IN, OR SAT IN (N-108, 2026-12-31: there are eleven, and an A-User sent back to the one it came from answered that it knew no such place)
        Is("meeting room", PlnAim.PlaceOf, roomId);
        // WHERE HOME IS: the home of the person served, whose rooms the geometry then gives ("return to the studio in my apartment", said in a meeting)
        if (m.HumanProcessOf(User) is { } h && m.HomeIdOf(h) is { } homeId
            && World.Load(repo)["buildings"]!.AsArray().OfType<JsonObject>().FirstOrDefault(b => (string?)b["id"] == homeId)?["rooms"]?[0]?["id"] is { } entrance)
            Is("home", PlnAim.PlaceOf, (string)entrance!);
        Is(me_, PlnAim.Serves, HUserName());
        if (inside is not null && HomeNamed() is null && !EntranceDoorSaid())
        {
            Is(doorId, PlnAim.OpenState, "Open");          // the doors of the building stand open: who may go through is the Rights of the M-Instance
            Is(doorId, PlnAim.LeadsInto, roomId);
            Is(doorId, PlnAim.LeadsOutTo, corridor);
        }
        // FROM OUTSIDE THE ROOM, OR WHEN THE ORDER NAMES A HOME, the front door meant is that of the home (2026-12-29: "stand in front of the entrance door ... of the apartment", said to Pete on the Square, was refused)
        else if (await HomeEntranceAsync() is { } hall && (string?)FrontDoorOf(hall)?["id"] is { } front)
        {
            Is(front, PlnAim.LeadsInto, hall);
            Is(front, PlnAim.LeadsOutTo, hall + "-Doorstep");
            Is("doorstep", PlnAim.PlaceOf, hall + "-Doorstep");
        }
        foreach (var (id, _) in m.List("MMM-LOC")) Is(id, PlnAim.Within, m.Get(id)?.Location ?? m.ID);
        if (at is not null) Is(Persona, PlnAim.Within, at);
        return new JsonObject { ["Header"] = "MMC-STT-V2.5", ["StateID"] = PgmAim.NewId("stt"), ["StateTime"] = PgmAim.Time(), ["Relations"] = relations };
    }

    // What the A-User knows of the meeting room it is in, besides the places of the world it has: the door, and the corridor behind it by the words a person says.
    private void AddMeetingKnowledge(JsonArray items)
    {
        if (inMeetingRoom is not { } room || room["door"] is not JsonObject door || (string?)door["from"] is not { } corridor || (string?)door["id"] is not { } doorId) return;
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
        if (await MeetingStateAsync() is not { } state) { meetingKnown = false; return; }
        if (!meetingKnown) { meetingKnown = true; await WriteAsync("MMC-DKN-V2.5", KnowledgeOf()); }
        await WriteAsync("MMC-STT-V2.5", state);
    }
}
