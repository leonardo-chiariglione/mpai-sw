using System.Globalization;
using System.Text.Json.Nodes;

namespace Mpai.Mmm.Client;

// THE WORLD OF THE MMM, AS THE M-INSTANCE HAS IT (AllApps/MMM/World/world.json, written by make_world.py): the Metaverse Square, the buildings on it and the rooms in them.
// A building is a Location of three dimensions - a Location Object with its Sub-Locations, the rooms - rendered by a 3D Model Object (glTF); the Square is a Location of two.
// A door is a Right: a Process that holds the Right to move its Persona to the Location behind the door may enter, and the others are refused (403). The buildings and
// their rooms are MPAI's: not public. The MPAI building's atrium is public: anybody may enter, look, talk and ask. Its wings and rooms are not: the meeting room of a group holds the table and the seats of its meeting.
public static class World
{
    // The Rights MPAI gives a User it invites, and takes back when it takes the User out: to move any of its Personae through the doors of the Town Hall.
    public static string DoorID(string user, string location) => $"PA-Door-{user}-{location}";
    public static JsonObject DoorPA(string user, string location) =>
        Uc2.PA("MMM-2MP-V3.0", "MMMove", DoorID(user, location), ("RQ3", "To", "PointOfView2", Uc2.PointOfView(location)));

    // A WALK INTO A PLACE (2026-11-27): MM-Animate of a Persona At the M-Location, the Persona not named (any of the holder's) - the Right an A-User needs to walk there.
    // THE RIGHT TO PLACE AN ITEM AT A PLACE (2026-12-01, "MMM Life": an A-User of the Manager rings the bell of the apartment - an MM-Add of the bell's sound in its entrance hall).
    public static string AddID(string user, string location) => $"PA-Add-{user}-{location}";
    public static JsonObject AddPA(string user, string location) =>
        Uc2.PA("MMM-2DP-V3.0", "MMAdd", AddID(user, location), ("RQ2", "At", "MLocationID", JsonValue.Create(location)!));
    // THE RIGHT TO SEND A MESSAGE TO A PROCESS (2026-12-17, "Anna, send an MMM meeting notice"): the human gives its A-User the Right to MM-Send to CreateMeeting - which sends the email in the
    // human's name - for that request.
    public static string SendID(string user, string to) => $"PA-Send-{user}-{to}";
    public static JsonObject SendPA(string user, string to) =>
        Uc2.PA("MMM-2SP-V3.0", "MMSend", SendID(user, to), ("RQ2", "To", "ProcessID", JsonValue.Create(to)!));
    public static string WalkID(string user, string location) => $"PA-Walk-{user}-{location}";
    public static JsonObject WalkPA(string user, string location) =>
        Uc2.PA("MMM-2AP-V3.0", "MMAnimate", WalkID(user, location), ("RQ3", "At", "MLocationID", JsonValue.Create(location)!));

    // THE AREAS OF THE MPAI BUILDING (2026-11-27): each place that is not public belongs to the area of its wing - the first place through which it is reached from a public
    // one: the Members' wing (the Member Companies area), the Meeting rooms, the Offices of MPAI.
    public const string MembersArea = "MembersWing", MeetingsArea = "MeetingsWing", OfficesArea = "OfficesWing";
    public static Dictionary<string, string[]> Areas(JsonObject world) =>
        world["buildings"]!.AsArray().OfType<JsonObject>().SelectMany(b => b["rooms"]!.AsArray().OfType<JsonObject>()).Where(r => (bool?)r["public"] != true)
             .Select(r => (Room: (string)r["id"]!, Area: DoorsTo(world, (string)r["id"]!).FirstOrDefault()))
             .Where(x => x.Area is not null).GroupBy(x => x.Area!).ToDictionary(g => g.Key, g => g.Select(x => x.Room).ToArray());

    // The Items of the homes of the world: each building, its rooms, their doors and seats (not the place outside the front door, which is public).
    public static string[] HomeItems(JsonObject world) =>
        world["buildings"]!.AsArray().OfType<JsonObject>().Where(b => (bool?)b["home"] == true)
             .SelectMany(b => b["rooms"]!.AsArray().OfType<JsonObject>()
                 .SelectMany(r => new[] { (string?)r["id"], (string?)r["door"]?["id"] }.Concat((r["seats"] as JsonArray ?? []).OfType<JsonObject>().Select(s => (string?)s["id"])))
                 .Prepend((string?)b["id"])).OfType<string>().ToArray();

    // Each home of the world, with its Items (the building, its rooms, their doors and seats): what an owner is given (MInstance.AssignHome).
    public static Dictionary<string, string[]> HomesOf(JsonObject world) =>
        world["buildings"]!.AsArray().OfType<JsonObject>().Where(b => (bool?)b["home"] == true)
             .ToDictionary(b => (string)b["id"]!, b => b["rooms"]!.AsArray().OfType<JsonObject>()
                 .SelectMany(r => new[] { (string?)r["id"], (string?)r["door"]?["id"] }.Concat((r["seats"] as JsonArray ?? []).OfType<JsonObject>().Select(s => (string?)s["id"])))
                 .Prepend((string?)b["id"]).OfType<string>().ToArray());

    // IN FRONT OF A HOME (2026-12-25, the user: "Every personal CAV should be in front of the relevant villa"): the point of the road or lane before the front door of a home, where its
    // owner's CAV waits. The Apartment's is the one the city records; a villa faces south, onto a street or a lane. Null when the home is not known.
    public static (string Name, double X, double Y)? HomeFront(JsonObject world, string homeId)
    {
        if ((world["city"]?["places"] as JsonArray)?.OfType<JsonObject>().FirstOrDefault(p => (string?)p["id"] == homeId) is { } named)
            return ((string)named["name"]!, (double)named["x"]!, (double)named["y"]!);
        if (world["buildings"]!.AsArray().OfType<JsonObject>().FirstOrDefault(b => (string?)b["id"] == homeId && (bool?)b["home"] == true) is not { } home) return null;
        if (home["rooms"]!.AsArray().OfType<JsonObject>().Select(r => r["door"] as JsonObject).FirstOrDefault(d => (string?)d?["id"] == homeId + "-FrontDoor") is not { } door) return null;
        var (x, y) = ((double)door["x"]!, (double)door["y"]!);
        var before = (world["city"]?["roads"] as JsonArray ?? []).OfType<JsonObject>().Select(r => r["centreline"]!.AsArray())
            .Where(c => (double)c[0]![1]! == (double)c[1]![1]! && (double)c[0]![1]! < y && x >= Math.Min((double)c[0]![0]!, (double)c[1]![0]!) && x <= Math.Max((double)c[0]![0]!, (double)c[1]![0]!))
            .Select(c => (double)c[0]![1]!).DefaultIfEmpty(double.NaN).Max();
        return double.IsNaN(before) ? null : ((string)home["name"]!, x, before);
    }

    public static JsonObject Load(string repo) =>
        JsonNode.Parse(File.ReadAllText(Path.Combine(repo, "AllApps", "MMM", "Viewer", "world", "world.json")))!.AsObject();

    // The Square, the buildings and the rooms as Locations, and the seats of the meeting room; the Services of the meeting. Returns the world as read.
    public static JsonObject Setup(MInstance m, string repo)
    {
        var world = Load(repo);
        var sq = world["square"]!;
        m.AddLocation((string)sq["id"]!, isPublic: true, x: (double)sq["x"]!, y: (double)sq["y"]!, size: (double)sq["size"]!);
        m.AddUser("Seller", "human0");
        foreach (var b in world["buildings"]!.AsArray().OfType<JsonObject>())
        {
            var fp = b["footprint"]!.AsArray().Select(v => (double)v!).ToArray();
            // A building the world says is public (the MPAI building: its atrium is a public space) is entered by anybody; its wings and rooms are MPAI's, entered with a Right.
            m.AddLocation((string)b["id"]!, holder: Meeting.BuildingService, isPublic: (bool?)b["public"] == true, x: (double)b["x"]!, y: (double)b["y"]!, size: Math.Max(fp[2] - fp[0], fp[3] - fp[1]));
            m.Get((string)b["id"]!)!.Model = (string)b["model"]!;
            foreach (var r in b["rooms"]!.AsArray().OfType<JsonObject>())
            {
                var rf = r["footprint"]!.AsArray().Select(v => (double)v!).ToArray();
                m.AddLocation((string)r["id"]!, holder: Meeting.BuildingService, isPublic: (bool?)r["public"] == true, x: (double)r["x"]!, y: (double)r["y"]!, size: Math.Max(rf[2] - rf[0], rf[3] - rf[1]), at: (string)b["id"]!);
                m.Get((string)r["id"]!)!.Body = RoomLocationObject(r);
                // THE SEATS OF ANY ROOM (2026-12-01, the apartment of "MMM Life": the sofa and the armchair of the living room, the chairs of the studio): each a Location in its room,
                // as the meeting room's - a Persona there is seated. The meeting room's are planned below, as before.
                if ((string)r["id"]! != Meeting.Room)
                {
                    foreach (var s in (r["seats"] as JsonArray ?? []).OfType<JsonObject>())
                        m.AddLocation((string)s["id"]!, holder: Meeting.BuildingService, isPublic: (bool?)r["public"] == true, x: (double)s["x"]!, y: (double)s["y"]!, size: 0.8, perceptible: false, at: (string)r["id"]!);      // a seat of a public room (the atrium) is public: anybody there may sit
                    continue;
                }
                Meeting.ParcelX = (double)b["x"]! + (double)r["x"]!; Meeting.ParcelY = (double)b["y"]! + (double)r["y"]!;      // where the centre of the meeting room is in the world
                Meeting.Seats = r["seats"]!.AsArray().OfType<JsonObject>().Select(s => ((string)s["id"]!, (double)s["x"]!, (double)s["y"]!, (double)s["yaw"]!)).ToArray();
                Meeting.AllSeats = Meeting.Seats;
                if (Meeting.PlannedSeats is int planned) Meeting.Seats = Meeting.Plan(Meeting.Seats, planned);      // the room has the seats that were planned, and no more
                foreach (var s in Meeting.Seats) m.AddLocation(s.ID, holder: Meeting.BuildingService, x: s.X, y: s.Y, size: 0.8, perceptible: false, at: Meeting.Room);
            }
        }
        // THE DOORS ARE ITEMS (2026-11-27): each door of the world is an Item (a 3D Model Object, Kind Door) at the place it is entered from, that gives access to the place beyond
        // (Leads); MPAI holds the Rights to it, as to the places. Its Item Properties: OpenState (it starts open) and LockState. Who may enter the place
        // beyond may open and close it; closed, it stops a Persona.
        var at = new Dictionary<string, (double X, double Y)> { [(string)sq["id"]!] = ((double)sq["x"]!, (double)sq["y"]!) };
        foreach (var b in world["buildings"]!.AsArray().OfType<JsonObject>())
        {
            at[(string)b["id"]!] = ((double)b["x"]!, (double)b["y"]!);
            foreach (var r in b["rooms"]!.AsArray().OfType<JsonObject>()) at[(string)r["id"]!] = ((double)b["x"]! + (double)r["x"]!, (double)b["y"]! + (double)r["y"]!);
        }
        foreach (var b in world["buildings"]!.AsArray().OfType<JsonObject>())
            foreach (var d in (b["doors"] as JsonArray ?? []).Concat(b["rooms"]!.AsArray().Select(r => r?["door"])).OfType<JsonObject>())
            {
                var (id, from, to) = ((string)d["id"]!, (string)d["from"]!, (string)d["to"]!);
                var o = at.GetValueOrDefault(from);
                m.AddItem(id, "OSD-3DO-V1.5", Meeting.BuildingService, from, (double)d["x"]! - o.X, (double)d["y"]! - o.Y, kind: "Door",
                          properties: [("OpenState", JsonValue.Create("Open")), ("LockState", JsonValue.Create("Unlocked"))]);
                m.SetLeads(id, to);
                // THE DOORSTEP (2026-12-07): outside the front door of a home there is a place to stand and ring - there are no bells inside. A public M-Location of the Square, a step out of the door.
                if (from == (string)sq["id"]! && b["rooms"]!.AsArray().OfType<JsonObject>().Any(r => (string?)r["id"] == to && (bool?)r["public"] != true))
                {
                    var step = 0.9 * ((double?)d["outside"] ?? -1);
                    var alongX = (string?)d["axis"] == "x";
                    m.AddLocation(to + "-Doorstep", isPublic: true, x: (double)d["x"]! - o.X + (alongX ? step : 0), y: (double)d["y"]! - o.Y + (alongX ? 0 : step), size: 1, perceptible: false, at: from);
                }
            }
        Meeting.DoorsNeedRights = true;
        Meeting.Doors = DoorsTo(world, Meeting.Room);
        Meeting.Areas = Areas(world);
        m.Wings = Meeting.Areas;
        Meeting.Rules = new ModelRules(ModelRules.FolderIn(repo));
        Meeting.AllPlaces = world["buildings"]!.AsArray().OfType<JsonObject>().SelectMany(b => b["rooms"]!.AsArray().OfType<JsonObject>()).Where(r => (bool?)r["public"] != true).Select(r => (string)r["id"]!).Where(id => !id.StartsWith("Theatre-", StringComparison.Ordinal)).Except(HomeItems(world)).ToArray();      // the stage and the backstage are the show's, not MPAI's to give      // a home is its owner's: MPAI gives no Rights there
        Meeting.Home = HomeItems(world);
        m.Homes = HomesOf(world);
        m.AddService(Meeting.BuildingService);
        TheatreShow.Setup(m, world);                                      // the Theatre's show: its Process, its Persona, the Rights to the stage, the stage microphone (2026-12-16)
        ProvingGround.Setup(m, world);                                   // the CAV Proving Ground, at the east end of Street y=-66
        Taxis.Setup(m, world);                                            // the taxis at the rank on Rank Street, the Taxi Service's (M3329)
        GeometryService.Setup(m);                                         // the Geometry Service: the places, answered to whoever asks (2026-12-12)
        SpatialServices.Setup(m);                                         // the Item and Building Management Services, and Domain Access (2026-12-25)
        m.AddService(Meeting.Asr);
        m.AddService(Meeting.Secretary, Meeting.SecretaryPersona, "catalogue/Female_Adult_05.glb");
        foreach (var b in world["buildings"]!.AsArray().OfType<JsonObject>())
            if (b["reception"] is JsonObject rc)
            {
                Meeting.Reception = ((string)rc["persona"]!, (string)rc["model"]!, "Atrium", (double)rc["x"]!, (double)rc["y"]!, (double)rc["yaw"]!);
                m.AddService(Meeting.ReceptionService, Meeting.Reception.Value.Persona, Meeting.Reception.Value.Model);
            }
        return world;
    }

    // THE MEANS IS IN THE ORDER (2026-12-26, the user: "Go to the library does not express the means to move, then it is teleporting, walk is very clear using the legs"; "if i say go on
    // foot, i am expressing the means, or go by cav"): "Foot", "Ride", or null - no means said: the Persona is there at once. With more goings in one order, the one that names the place.
    public static string? Means(string order, string place)
    {
        order = BaseVerbs(order);
        const System.Text.RegularExpressions.RegexOptions i = System.Text.RegularExpressions.RegexOptions.IgnoreCase;
        var goings = System.Text.RegularExpressions.Regex.Split(order, @"\b(?:and|then)\b|[,;.]", i).Where(IsGoing).ToList();
        var said = goings.LastOrDefault(c => place.Length > 0 && c.Contains(place, StringComparison.OrdinalIgnoreCase)) ?? goings.LastOrDefault() ?? "";
        return System.Text.RegularExpressions.Regex.IsMatch(said, @"\bby\s+(?:(?:a|the|my|our|your)\s+)?(?:cav|car|taxi|cab)\b|\bdrive\b|\bride\b", i) ? "Ride"
             : System.Text.RegularExpressions.Regex.IsMatch(said, @"\b(?:walk|stroll)\b|\bon foot\b", i) ? "Foot" : null;
    }
    // THE FORMS OF AN ENGLISH VERB (2026-12-26, the user: "you do not record verb conjugation in english ... the rules to derive the other three forms are trivial for regular verbs"):
    // from the base form, the third person (-s), the past and past participle (-ed) and the -ing form by rule; the exceptions are listed. An order is read with each form made the base one.
    public static readonly string[] OrderVerbs = ["walk", "stroll", "go", "head", "return", "come", "move", "take", "teleport", "drive", "ride", "accompany", "escort", "follow", "sit", "stand"];
    private static readonly Dictionary<string, string[]> Irregular = new()
    {
        ["go"] = ["went", "gone"], ["come"] = ["came"], ["take"] = ["took", "taken"], ["drive"] = ["drove", "driven"], ["ride"] = ["rode", "ridden"], ["sit"] = ["sat"], ["stand"] = ["stood"], ["begin"] = ["began", "begun"], ["forget"] = ["forgot", "forgotten"], ["forbid"] = ["forbade", "forbidden"],
        ["upset"] = ["upset"], ["quit"] = ["quit"]
    };
    // SPELLING DOES NOT SHOW THE STRESS (the user: "do it now. if we happen to use it we will spend hours chasing it"): the longer verbs stressed at the end, which double their last consonant
    // (prefer - preferred), and those British English doubles whatever the stress (travel - travelled; the American form is read too), are listed.
    private static readonly HashSet<string> Stressed = [.. "abet abhor acquit admit allot befit begin commit compel concur confer control deter defer emit enrol equip excel expel forbid forget incur infer occur omit patrol permit prefer propel rebel recur refer regret remit repel submit transfer transmit unplug unzip upset outfit".Split(' ')];
    private static readonly HashSet<string> BritishDouble = [.. "travel cancel label signal model level dial fuel quarrel marvel counsel tunnel".Split(' ')];
    public static IEnumerable<string> FormsOf(string verb)
    {
        static bool Vowel(char c) => "aeiou".Contains(c);
        var (last, before) = (verb[^1], verb[^2]);
        var consonantY = last == 'y' && !Vowel(before);
        // a last consonant after one vowel is doubled (sit - sitting), in a word of one syllable
        // (the u of qu is no vowel: quit - quitting); a final c takes a k (panic - panicked)
        var doubled = Stressed.Contains(verb) || !Vowel(last) && !"wxy".Contains(last) && Vowel(before) && verb.Replace("qu", "q").Count(Vowel) == 1 ? verb + last
                    : verb.EndsWith("ic") ? verb + "k" : verb;
        yield return consonantY ? verb[..^1] + "ies" : "sxzo".Contains(last) || verb.EndsWith("ch") || verb.EndsWith("sh") ? verb + "es" : verb + "s";
        yield return verb.EndsWith("ie") ? verb[..^2] + "ying" : last == 'e' && before != 'e' ? verb[..^1] + "ing" : doubled + "ing";
        if (Irregular.TryGetValue(verb, out var own)) foreach (var f in own) yield return f;
        else yield return last == 'e' ? verb + "d" : consonantY ? verb[..^1] + "ied" : doubled + "ed";
        if (BritishDouble.Contains(verb)) { yield return verb + last + "ing"; yield return verb + last + "ed"; }
    }
    private static readonly Dictionary<string, string> BaseOf = OrderVerbs.SelectMany(v => FormsOf(v).Select(f => (f, v))).GroupBy(x => x.f).ToDictionary(g => g.Key, g => g.First().v, StringComparer.OrdinalIgnoreCase);
    public static string BaseVerbs(string order) => System.Text.RegularExpressions.Regex.Replace(order, @"\b[A-Za-z]+\b", w => BaseOf.GetValueOrDefault(w.Value) ?? w.Value);

    // TO TURN IS NOT TO GO (2026-12-26): what "turn to", "face", "look at" name, or "left", "right", "around"; null when the words are something else.
    public static string? Turning(string order)
    {
        var m = System.Text.RegularExpressions.Regex.Match(order.Trim().TrimEnd('.', '!', '?').ToLowerInvariant(),
            @"^(?:please )?(?:(?:turn|look)(?: and look)?(?: to(?:wards?)?| at)\s+(?:face\s+)?|turn(?=\s+(?:left|right|a?round)\b)\s+|face\s+)(?<t>.+?)(?:\s+please)?$");
        return !m.Success || System.Text.RegularExpressions.Regex.IsMatch(m.Groups["t"].Value, @",|;|\b(and|then)\b") ? null : System.Text.RegularExpressions.Regex.Replace(m.Groups["t"].Value, @"^(the|my)\s+", "");
    }
    // STEPS (2026-12-26): "make two steps back", "step to the left": how many, and which way; null when the words are something else.
    public static (int Count, string Way)? Paces(string order)
    {
        var words = order.Trim().TrimEnd('.', '!', '?').ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries).Where(w => w != "please").ToArray();
        if (words.Length == 0 || words[0] is not ("make" or "take" or "do" or "go" or "move" or "walk" or "step")) return null;
        string[] counts = ["one", "two", "three", "four", "five", "six", "seven", "eight", "nine", "ten"];
        var (count, way, paces) = (1, (string?)null, words[0] == "step");
        foreach (var w in words.Skip(1))
        {
            if (Array.IndexOf(counts, w) is var i && i >= 0) count = i + 1;
            else if (w is "a" or "an") count = 1;
            else if (int.TryParse(w, out var n)) count = n;
            else if (w is "step" or "steps" or "pace" or "paces") paces = true;
            else if (w is "back" or "backward" or "backwards") way = "back";
            else if (w is "forward" or "forwards" or "ahead") way = "forward";
            else if (w is "left" or "right") way = w;
            else if (w is not ("to" or "the" or "my" or "more" or "little" or "bit")) return null;
        }
        return way is not null && paces ? (Math.Clamp(count, 1, 20), way) : null;
    }
    // A DOOR TO OPEN OR CLOSE, said alone (2026-12-26): which door, and whether it is to be open; null when the words are something else or say more.
    public static (string Door, bool Open)? DoorChange(string order)
    {
        var m = System.Text.RegularExpressions.Regex.Match(order.Trim().TrimEnd('.', '!', '?').ToLowerInvariant(), @"^(?:please )?(?<verb>open|close|shut) (?:the |my )?(?<door>(?:[a-z]+ ){0,2}door)(?: please)?$");
        return m.Success ? (m.Groups["door"].Value, m.Groups["verb"].Value == "open") : null;
    }
    // TO GO TO SOMETHING, said alone (2026-12-26, the user: "it should not be just for the door but any object"): what, whether the words say close to it (and not only "to"),
    // and whether on foot; null when the words are something else or say more ("go out", "go to the door and open it", "go by car").
    public static (string What, bool Near, bool OnFoot)? ToThing(string order)
    {
        var m = System.Text.RegularExpressions.Regex.Match(order.Trim().TrimEnd('.', '!', '?').ToLowerInvariant(), @"^(?:please )?(?:(?<verb>go|walk|come|move|step|get|stand|stay) (?:(?<near>(?:close|closer|near|nearer|next|up|over|right) to|near|beside|close by)|(?<to>to|towards?))|(?<verb>approach)|(?<verb>stand|stay) (?<near>by)) (?:the |my )?(?<what>[a-z][a-z0-9' -]*?)(?: please)?$");
        return !m.Success || System.Text.RegularExpressions.Regex.IsMatch(m.Groups["what"].Value, @"\b(and|then|to|by)\b") ? null
             : (m.Groups["what"].Value, !m.Groups["to"].Success, m.Groups["verb"].Value is "walk" or "step");
    }
    // ORDERS JOINED IN ONE SENTENCE (2026-12-26, the user: "Leo did not turn to the door"): the orders of "leave the apartment and turn to the door", one by one. A sentence that speaks
    // of a time or a condition is one order, whole.
    public static List<string> Parts(string order) =>
        System.Text.RegularExpressions.Regex.IsMatch(order, @"\b(when|whenever|if|once|as soon|every time|while|after|before|until)\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase) ? [order]
        : System.Text.RegularExpressions.Regex.Split(order.Trim().TrimEnd('.', '!', '?'), @"\s*(?:[,;.]\s*(?:and then |and |then )?|\s(?:and then|then|and)\s)\s*", System.Text.RegularExpressions.RegexOptions.IgnoreCase)
            .Where(p => p.Length > 0).ToList();

    public static bool IsGoing(string order) => System.Text.RegularExpressions.Regex.IsMatch(BaseVerbs(order), @"\b(?:walk|stroll|go|head|return|come|move|take|teleport|drive|ride)\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

    // THE WAY ON FOOT from one place to another: through the doors. For each door, the point before it and the point after it (metres of the world), each with the M-Location it is in.
    public static List<(string Door, string Location, double X, double Y)> Way(JsonObject world, string from, string to)
    {
        var doors = new Dictionary<string, JsonObject>(StringComparer.Ordinal);      // by the place it leads into
        var centres = new Dictionary<string, (double X, double Y)>(StringComparer.Ordinal);
        foreach (var b in world["buildings"]!.AsArray().OfType<JsonObject>())
        {
            var (bx, by) = ((double)b["x"]!, (double)b["y"]!);
            centres[(string)b["id"]!] = (bx, by);
            foreach (var r in b["rooms"]!.AsArray().OfType<JsonObject>())
            {
                centres[(string)r["id"]!] = (bx + (double)r["x"]!, by + (double)r["y"]!);
                if (r["door"] is JsonObject d) doors[(string)d["to"]!] = d;
            }
            foreach (var d in (b["doors"] as JsonArray ?? []).OfType<JsonObject>()) doors[(string)d["to"]!] = d;
        }
        static string Plain(string at) => System.Text.RegularExpressions.Regex.Replace(at, @"(-S\d+|-ByDoor)$", "");
        List<string> Up(string at)      // the place, the place its door is from, and so on, to the Square
        {
            var chain = new List<string> { at.EndsWith("-Doorstep", StringComparison.Ordinal) ? (string)world["square"]!["id"]! : Plain(at) };
            while (chain.Count < 12 && doors.TryGetValue(chain[^1], out var d)) chain.Add((string)d["from"]!);
            return chain;
        }
        var a = Up(from); var z = Up(to);
        var crossings = a.TakeWhile(l => !z.Contains(l)).Select(l => (Door: doors[l], A: l, B: (string)doors[l]["from"]!))
                         .Concat(z.TakeWhile(l => !a.Contains(l)).Reverse().Select(l => (Door: doors[l], A: (string)doors[l]["from"]!, B: l)));
        var way = new List<(string, string, double, double)>();
        foreach (var (d, one, two) in crossings)
        {
            double x = (double)d["x"]!, y = (double)d["y"]!;
            var alongX = (string?)d["axis"] == "x";
            var into = (string)d["to"]!;
            var sign = Math.Sign(alongX ? centres[into].X - x : centres[into].Y - y) is var s && s != 0 ? s : 1;      // across the door, towards the place it leads into
            var toTwo = two == into ? sign : -sign;
            way.Add(((string)d["id"]!, one, alongX ? x - toTwo * 1.2 : x, alongX ? y : y - toTwo * 1.2));
            way.Add(((string)d["id"]!, two, alongX ? x + toTwo * 1.2 : x, alongX ? y : y + toTwo * 1.2));
        }
        return way;
    }
    // Where the middle of a place is (metres of the world): a room, a building that is one room, the Square.
    public static (double X, double Y) CentreOf(JsonObject world, string place)
    {
        foreach (var b in world["buildings"]!.AsArray().OfType<JsonObject>())
        {
            if ((string?)b["id"] == place) return ((double)b["x"]!, (double)b["y"]!);
            foreach (var r in b["rooms"]!.AsArray().OfType<JsonObject>())
                if ((string?)r["id"] == place) return ((double)b["x"]! + (double)r["x"]!, (double)b["y"]! + (double)r["y"]!);
        }
        return world["square"] is JsonObject q && (string?)q["id"] == place ? ((double)q["x"]!, (double)q["y"]!) : (0, 0);
    }

    // The Locations a Persona goes through to reach a room, that need a Right: from the public atrium, the wing, the room.
    public static string[] DoorsTo(JsonObject world, string room)
    {
        var chain = new List<string>();
        foreach (var b in world["buildings"]!.AsArray().OfType<JsonObject>())
        {
            var rooms = b["rooms"]!.AsArray().OfType<JsonObject>().ToDictionary(r => (string)r["id"]!);
            for (var at = room; rooms.TryGetValue(at, out var r) && (bool?)r["public"] != true; at = (string)r["door"]!["from"]!) chain.Insert(0, at);
        }
        return chain.ToArray();
    }

    // The meeting room as an OSD Location Object: a Location of the M-Instance, Virtual (Location Qualifier), whose Attributes carry its Acoustic Profile (CAE3: the Scene's
    // reflectivity, reverberation, diffusion and absorption), which a client renders the speech of the room with.
    public static JsonObject RoomLocationObject(JsonObject room)
    {
        var f = room["footprint"]!.AsArray().Select(v => (double)v!).ToArray();
        var id = (string)room["id"]!;
        return new JsonObject
        {
            ["Header"] = "OSD-BLC-V1.5", ["MInstanceID"] = "MI1", ["BasicLocationObjectID"] = id,
            ["BasicLocationObjectSpaceTime"] = new JsonObject { ["Extent"] = new JsonArray(f[2] - f[0], f[3] - f[1], (double)room["height"]!) },
            ["LocationQualifier"] = new JsonObject
            {
                ["Header"] = "TFA-LCQ-V1.5", ["LocationQualifierID"] = id + "-Q", ["SubTypes"] = new JsonObject { ["Categories"] = new JsonArray("Virtual") },
                ["Attributes"] = new JsonObject { ["AcousticProfile"] = room["acoustics"]!.DeepClone() }
            }
        };
    }

    public static string Invariant(double v) => v.ToString(CultureInfo.InvariantCulture);
}
