using System.Net.WebSockets;
using System.Diagnostics;
using System.Globalization;
using System.Text.Json.Nodes;

namespace Mpai.Mmm.Client;

// A MEETING, AS SERVICES OF THE M-INSTANCE (MMM Phase 3). ABV's meeting - a room, its seats, the Secretary who takes the minutes - rebuilt in MMM terms:
//  - the room is a Location (MeetingRoom, on MeetingParcel) and its seats are Locations inside it: nothing about a meeting in the room itself;
//  - MPAI is a Process. The places of a meeting are those it assigns, where the participating Users place their Personae: a User asks (MM-Send
//    "join"), MPAI gives it the right to move its Persona to a free seat (Rights Change - what the meeting code of ABV was) and tells it which
//    (MM-Send); the User moves its Persona there (MM-Move);
//  - the Secretary is a machine Process with a Persona of its own, that takes a seat like any participant and takes the minutes of what it is told
//    (here as text Messages: Phase 4 gives it Speech Objects and an ASR service). The minutes belong to the room: the Secretary hands them to MPAI.
// The services act on the M-Instance only through its MMM-API, as any Process does; they are not part of the M-Instance.
public static class Meeting
{
    public const string Parcel = "MeetingParcel", Room = "MeetingRoom", BuildingService = "MPAI", BuildingServiceName = "MPAI", Secretary = "Secretary", Asr = "ASR", SecretaryPersona = "Secretary-Persona", Minutes = "Minutes-" + Room;
    public static double ParcelX { get; set; } = 12;
    public static double ParcelY { get; set; } = 0;   // where the parcel is, in metres (east, north); the world sets them
    // In the world of the MMM (World.Setup) the doors of the building are Rights: MPAI gives them to the Users it invites. Doors: the Locations behind them.
    public static bool DoorsNeedRights { get; set; }
    public static string[] Doors { get; set; } = [];
    // Every place of the world that needs a Right (the wings and the rooms): an MPAI Officer's Account is given the Rights to all of them.
    public static string[] AllPlaces { get; set; } = [];
    // The areas of the building and their places (World.Areas): the Rights of an Account Level are given by area.
    public static Dictionary<string, string[]> Areas { get; set; } = [];
    public static ModelRules? Rules { get; set; }      // where the standing Rights come from (World.Setup)
    // The lady at the counter of the atrium: a machine Process of the M-Instance with a Persona of its own, which stands where the world says and answers visitors (the Multimodal Conversation
    // Avatar). Null: there is none.
    public static (string Persona, string Model, string At, double X, double Y, double Yaw)? Reception { get; set; }
    public const string ReceptionService = "Reception";

    // The seats around the table: place within the Room (metres: x east, y north) and the yaw of a Persona looking at the table's centre (0 looks north).
    private static readonly (string ID, double X, double Y, double Yaw)[] DefaultSeats =
    [
        ($"{Room}-S1", 0, 2.5, 180), ($"{Room}-S2", 0, -2.5, 0), ($"{Room}-S3", -2.5, 0, 270), ($"{Room}-S4", 2.5, 0, 90)
    ];
    public static (string ID, double X, double Y, double Yaw)[] Seats { get; set; } = DefaultSeats;

    // THE ROOM HAS THE SEATS THAT WERE PLANNED, no more: the people invited, and the Secretary. null: all the seats the world has (the tests, the demonstrations).
    public static int? PlannedSeats { get; set; }
    // All the seats the world has: a seat is added from them for a User the convener admits during the meeting (2026-12-03).
    public static (string ID, double X, double Y, double Yaw)[] AllSeats { get; set; } = DefaultSeats;
    public static string? AddSeat(MInstance m, IEnumerable<string>? taken = null)
    {
        var occupied = taken?.ToHashSet() ?? [];
        var next = AllSeats.FirstOrDefault(a => Seats.All(s => s.ID != a.ID) && !occupied.Contains(a.ID));
        if (next.ID is null) return null;
        Seats = [.. Seats, next];
        m.AddLocation(next.ID, holder: BuildingService, x: next.X, y: next.Y, size: 0.8, perceptible: false, at: Room);
        return next.ID;
    }

    // The seats are given in the order the world lists them (the Secretary, who takes its seat first, is at the side; the first two people sit across the table and see each other). Nobody is in front of a
    // shared screen in the view of whoever looks at it: the viewer draws aside the Personae between the viewer and the wall it faces (AllApps/MMM/Viewer/index.html, compactSeat).
    public static IEnumerable<(string ID, double X, double Y, double Yaw)> InOrderFor(string user, IEnumerable<(string ID, double X, double Y, double Yaw)> seats) => seats;

    // The seats kept when only n are planned: the first n of the world's, in its order.
    public static (string ID, double X, double Y, double Yaw)[] Plan((string ID, double X, double Y, double Yaw)[] all, int n) => n >= all.Length ? all : all.Take(Math.Max(n, 1)).ToArray();

    // What the world (World.Setup) changes - where the building is, the seats, the doors - is put back as it was: the meeting of the demonstrations and of the tests is the one above.
    public static string[] Home { get; set; } = [];      // the Items of the homes: their Rights are their owner's
    public static void Reset() { ParcelX = 12; ParcelY = 0; Seats = DefaultSeats; AllSeats = DefaultSeats; DoorsNeedRights = false; Doors = []; AllPlaces = []; Areas = []; Home = []; Reception = null; Rules = null; }

    // What the M-Instance starts with: the Services, the Room and its Seats. The Parcel, the Room and the Seats are MPAI's: not public, so that
    // entering needs a Right, which MPAI gives.
    public static void Setup(MInstance m)
    {
        m.AddService(BuildingService);
        m.AddService(Asr);                                  // the speech recognition: a service of its own, that any Process may ask
        m.AddService(Secretary, SecretaryPersona, "catalogue/Female_Adult_05.glb");
        m.AddLocation(Parcel, holder: BuildingService, x: ParcelX, y: ParcelY, size: 12);
        m.AddLocation(Room, holder: BuildingService, x: 0, y: 0, size: 8, at: Parcel);
        foreach (var s in Seats) m.AddLocation(s.ID, holder: BuildingService, x: s.X, y: s.Y, size: 0.8, perceptible: false, at: Room);
    }

    // Where a seat is in the M-Environment, in metres.
    public static (double X, double Y) WorldOf((string ID, double X, double Y, double Yaw) seat) => (ParcelX + seat.X, ParcelY + seat.Y);

    // The PA of the MM-Move of a Persona to a seat, and the Rights over it: the same Process Action in both, as in Use Case 2. A Persona is its User's own:
    // the User brings, for this meeting, the one it chooses of its Personae; the right is for that Persona and that seat.
    // THE RIGHT TO SIT, AND TO SPEAK, IS OF A LOCATION, NOT OF A SEAT (2026-12-23): the Meeting Room, the auditorium, the studio - and covers the seats in it. A seat is named <Location>-S<n>.
    public static string LocationOfSeat(string seat) => System.Text.RegularExpressions.Regex.Replace(seat, @"-S\d+$", "");
    public static string SitID(string persona, string seat) => $"PA-Sit-{persona}-{LocationOfSeat(seat)}";
    public static JsonObject SitPA(string persona, string seat) =>
        Uc2.PA("MMM-2MP-V3.0", "MMMove", SitID(persona, seat), ("RQ1", "Nil", "ItemID", persona), ("RQ3", "To", "PointOfView2", Uc2.PointOfView(LocationOfSeat(seat))));

    // The right to place what it says - a Speech Object - at its seat: the seat is where it is heard from.
    public static string SpeakID(string user, string seat) => $"PA-Speak-{user}-{LocationOfSeat(seat)}";
    public static JsonObject SpeakPA(string user, string seat) =>
        Uc2.PA("MMM-2DP-V3.0", "MMAdd", SpeakID(user, seat), ("RQ1", "Nil", "ItemID", "Speech Object"), ("RQ2", "At", "MLocationID", LocationOfSeat(seat)));

    // The right to share a screen in the room - to place a Visual Object that is a stream there: the convener's, and whoever the convener lets.
    public static string ShareID(string user) => $"PA-Share-{user}";
    public static JsonObject SharePA(string user) => Uc2.PA("MMM-2DP-V3.0", "MMAdd", ShareID(user), ("RQ1", "Nil", "ItemID", "Visual Object"), ("RQ2", "At", "MLocationID", Room));

    // What a User asks: to join, with the Persona it brings (one of its own; if it names none, the one of its name).
    public static string JoinText(string persona) => $"join;persona={persona}";

    // What MPAI tells a User: its seat, and the Persona the right is for.
    public static string SeatText((string ID, double X, double Y, double Yaw) seat, string persona, bool convener = false)
    {
        var w = WorldOf(seat);
        return string.Create(CultureInfo.InvariantCulture, $"seat={seat.ID};x={w.X};y={w.Y};yaw={seat.Yaw};room={Room};persona={persona}") + (convener ? ";convener=1" : "");
    }

    // THE RIGHTS OF A MEETING last as long as the meeting does: they carry its period (RightsTime, a Simple Time from its start to its end) and MPAI withdraws them when it ends.
    public static JsonObject ForTheMeeting(JsonObject rights, DateTimeOffset start, DateTimeOffset? end)
    {
        if (end is null) return rights;
        rights["RightsTime"] = new JsonObject
        {
            ["Header"] = "OSD-STM-V1.5", ["SimpleTimeID"] = rights["RightsID"] + "-T",
            ["SimpleTimeData"] = new JsonArray(new JsonObject { ["FlagsByte"] = 3, ["StartTime"] = start.ToUnixTimeMilliseconds(), ["EndTime"] = end.Value.ToUnixTimeMilliseconds(), ["AccuracyMode"] = "single", ["AccuracyPlusMinus"] = 1 })
        };
        return rights;
    }

    public static Dictionary<string, string> ParseSeat(string text) =>
        text.Split(';').Select(p => p.Split('=', 2)).Where(p => p.Length == 2).ToDictionary(p => p[0], p => p[1]);

    // The text of a Message Item as the M-Instance returns it.
    public static string? TextOf(JsonObject? item) => item?["ItemValueOrRef"]?[0]?["MessageData"]?[0]?["MessageData"]?.GetValue<string>();
}

// The Processes of the meeting, run against the MMM-API at http. Pump them from time to time (the server does, a few times a second).
// recognize: what the ASR Service recognises words with (Whisper); none, it finds no words.
public sealed class MeetingServices(HttpClient http, MInstance m, Recognizer? recognize = null)
{
    private readonly MmmClient asr = new(http, Meeting.Asr, m.TokenOf(Meeting.Asr));
    private readonly Dictionary<string, (string Speaker, long Since, long SpeechMs, long ActualMs)> asked = new();   // forwarded Speech Object -> who spoke, when the Secretary got it, how long it lasts, how much of it there is
    private readonly List<(string Speaker, long SpeechMs, long TotalMs)> latencies = [];
    private readonly MmmClient building = new(http, Meeting.BuildingService, m.TokenOf(Meeting.BuildingService));
    private string secId = Meeting.Secretary, secPersona = Meeting.SecretaryPersona;      // who the Secretary is: the room's own, or an A-User of the convener (UseSecretaryAsync)
    // ITS KEY IS TAKEN AT EACH USE (2026-12-24, "Pete, close the meeting" had no answer): an A-User's token is renewed when its module or its human resumes it, and a Secretary holding the old one heard nothing
    private MmmClient? secretaryClient;
    private MmmClient secretary
    {
        get { var c = secretaryClient ??= new MmmClient(http, secId, null); c.Token = m.TokenOf(secId); return c; }
        set => secretaryClient = value;
    }
    private readonly MmmClient? reception = Meeting.Reception is null ? null : new(http, Meeting.ReceptionService, m.TokenOf(Meeting.ReceptionService));
    private readonly Dictionary<string, string> seatOf = new();               // User -> seat
    private readonly HashSet<string> handled = new();
    private readonly List<string> minutes = [];
    private readonly SemaphoreSlim one = new(1, 1);

    // Who may be in the meeting is a human decision, the convener's: the first User that convenes it. MPAI seats only the Users it has been told to
    // invite (the Secretary, a machine of the room, is always invited). An invitation is a Message from MPAI; it replaces the meeting code of ABV.
    private string? convener;
    private readonly HashSet<string> invited = [Meeting.Secretary];
    private readonly Dictionary<string, string> personaOf = new();            // User -> the Persona it brought
    private readonly HashSet<string> participants = new();                   // the Secretary's: the Users that have a seat and receive the minutes
    // (N-108, 2026-12-31: it began at 1 at each start of the world, whose Items are kept: "Participant-<User>-3" was in use, an identifier is used once, and the Secretary was not told who had come in -
    // she answered nobody. It begins at the time of the start)
    private int sequence = (int)(DateTimeOffset.UtcNow.ToUnixTimeSeconds() - 1_700_000_000);

    // THE HANDS RAISED. A participant raises a hand to ask for the floor: MPAI keeps who has one up and tells every participant (Hands-for-<User>), and the Secretary
    // notes it in the minutes. A hand comes down when its owner lowers it, when the convener lowers it, or by itself once its owner has spoken for at least HandLowersAfterMs (the
    // Secretary tells MPAI how long its owner's VOICE lasted - the time the level of the speech is above Loud - with no speech recognition: the author, 2026-11-19,
    // "lower the hand when that person speaks but only for how long the voice lasts").
    public const long HandLowersAfterMs = 5000;

    // WHISPER ONLY WHEN IT IS NEEDED (the author, 2026-11-19: "the processing resources I can offer are too scarce to support continuous summary. If somebody asks for the
    // summary, it should be for a brief period of time ... for 1 min. summary is for demo purposes"). What is said in the room goes to the ASR Service only while a summary
    // asked for is open: SummaryWindowMs from the request (what the person speaking then goes on to say is in it). Then the summary is made, once, and nothing more is
    // transcribed until somebody asks again. What is said to the Secretary (the Secretary button) is always recognised: it is a request.
    public const int SummaryWindowMs = 60_000;
    public int SummaryWindow { get; init; } = SummaryWindowMs;
    private readonly Dictionary<string, (long Until, string? ButtonId, string Language, string Mode)> summaryWindow = new();
    private int roomPending;                                                    // speech of the room sent to the ASR Service and not yet recognised
    private bool Transcribing { get { if (TranscribeAlways) return true; lock (summaryStarted) if (summaryStarted.Count > 0) return true; lock (summaryWindow) return summaryWindow.Count > 0; } }
    // Everything said in the room is transcribed, whether or not a summary is open: for a machine that can afford continuous minutes, and for the tests of the way from the
    // voice to the minutes. Off by default (the author, 2026-11-19).
    public bool TranscribeAlways { get; init; }
    private readonly List<string> hands = [];
    private readonly HashSet<string> sharers = [];      // the participants the convener has let show a screen
    private readonly HashSet<string> muted = [];        // who has asked for its microphone off
    private bool Sharer(string user) { lock (sharers) return sharers.Contains(user); }
    private readonly Dictionary<string, long> handSpoken = new();
    public IReadOnlyList<string> HandsUp { get { lock (hands) return hands.ToList(); } }

    // THE SUMMARY IS FOR THE PARTICIPANTS: when one of them asks (summary;lang=el;mode=spoken), the Secretary makes it once and every participant is sent it, in the language each chose (pref;lang=fr tells the Secretary
    // the language of a participant; English if it has not) - written for those that did not ask, spoken or written as the one that asked wanted (an Item of its own for each: Summary-Latest-<User>).
    // The Secretary makes it, in English, from the minutes - in pieces if they are long, then the pieces - and translates it into the language the User chose; if the User wants it
    // spoken, it has it spoken in that language. What condenses, translates and speaks is not the Secretary's: the Processes it asks are given here, and with none there is no summary.
    public Summariser? Summarise { get; set; }
    public Translator? Translate { get; set; }
    public Synthesiser? Synthesise { get; set; }
    public const int PieceChars = 6000;
    private readonly Queue<(string User, string ID, string Language, string Mode)> summaryAsked = new();
    private readonly SemaphoreSlim summaryOne = new(1, 1);
    private readonly Dictionary<string, string> summaryLang = new();            // User -> the language of the summaries it is sent

    // THE DIALOGUE WITH THE SECRETARY. The Secretary is a User: a participant that wants it, and speaks to it, sends its speech to the Secretary (MM-Send of its Speech Object, a stream) instead of placing it
    // in the room, so that nobody else hears it. The Secretary has what it hears recognised (a longer pause ends a piece than in the room: a request has pauses in it), has the Voice Command Interface
    // (here: Interpret) turn the words into a request, carries it out - for the one that asked, and nobody else - and answers in a few spoken words (Message Secretary-<User>-<n>: what it says,
    // whether it is also written, and what the client of the User is to do - show or hide the summary, switch its microphone, go back to the meeting).
    public delegate Task<(JsonObject? Command, string? Hint)> Interpreter(string user, string words);
    public Interpreter? Interpret { get; set; }
    private readonly Queue<(string User, string Words)> dialogueAsked = new();
    private readonly HashSet<string> byName = new();      // who called the Secretary by her name (an A-User's): a request that is none of the meeting's goes back to the page
    private readonly HashSet<string> dialogueIds = new();                      // the pieces sent to the ASR Service that are a dialogue with the Secretary, not the meeting
    private bool RemoveDialogue(string id) { lock (dialogueIds) return dialogueIds.Remove(id); }
    private readonly SemaphoreSlim dialogueOne = new(1, 1);
    private sealed class Preference { public string Language = "en", Form = "written"; public bool Voice; public int Sequence; }      // text is the default; the voice is an option
    private readonly Dictionary<string, Preference> preferences = new();
    private readonly HashSet<string> closing = new();                          // who was asked to be sure that the meeting is to be closed
    public const int DialoguePauseMs = 1200;

    public IReadOnlyList<string> TheMinutes => minutes;

    // When the meeting ends (null: when the convener ends it): the rights it gave last until then. Ended: it is over, and nobody is given a seat or a door any more.
    public DateTimeOffset? EndsAt { get; set; }
    // When the meeting starts (CreateMeeting, 2026-12-16: a meeting is created with the time it starts, which may be now). Before it, an invited guest is told when it starts and is not seated;
    // the convener and the MMM Chair may enter at any time. null: open at once.
    public DateTimeOffset? StartsAt { get; set; }
    // The meeting CreateMeeting made, while it is not over: a second creation then only invites more people to it (title and start time stay).
    public bool Created { get; set; }
    public string? Title { get; set; }
    // WHOSE MEETING IT IS (2026-12-30): the human User it was created for, and whether that is the MMM Chair. The one who creates it convenes it: admits, shares, ends.
    public string? CreatedBy { get; private set; }
    public bool CreatedByChair { get; private set; }
    public void CreatedFor(string user, bool chair) { CreatedBy = user; CreatedByChair = chair; if (!chair) convener = user; }
    public async Task CloseAsync() { await one.WaitAsync(); try { await EndAsync(); } finally { one.Release(); } }
    // The Secretary of the meeting chosen by its convener: one of the convener's A-Users (its User ID). null: the room's own Secretary, as before. (2026-12-17)
    public string? SecretaryUser { get; set; }
    public Func<DateTimeOffset> Clock { get; set; } = () => DateTimeOffset.UtcNow;     // the time the meeting goes by (a test moves it)
    private DateTimeOffset? began;
    private bool ended;
    public bool Ended => ended;
    private JsonObject Meant(JsonObject rights) => Meeting.ForTheMeeting(rights, began ??= Clock(), EndsAt);

    // THE END OF THE MEETING: MPAI withdraws the rights of every participant - the doors, the seat, the speech - and tells the Secretary. What the participants had of the
    // meeting (the minutes) they keep; they get no more, and cannot come in again.
    // A SEAT OF THE APARTMENT (2026-12-01, "MMM Life"): MPAI grants the Right to sit there to the User whose Persona it is - the Manager's, or one of the
    // Manager's A-Users' - as it grants a seat of the meeting room. The caller checks who may ask.
    public async Task<bool> GrantSeatAsync(string user, string persona, string seatId)
    {
        // a seat of a home is given by its owner, for the request in hand; any other by MPAI
        var giver = building; var right = $"Seat-Right-{persona}";
        // THE SEATS OF A MEETING ARE FOR ITS PARTICIPANTS (N-108, 2026-12-31: a guest's A-User sat on the chair kept for another guest, who could not be seated): not one that is somebody's, nor the last ones
        // while people who are invited have not come
        if (seatId.StartsWith(Meeting.Room + "-", StringComparison.Ordinal) && m.Get(seatId) is null) return false;      // a chair the room has not in this meeting
        if (!ended && Created && Meeting.Seats.Any(s => s.ID == seatId) && !(seatOf.TryGetValue(user, out var own) && own == seatId))
        {
            if (seatOf.ContainsValue(seatId)) return false;
            var free = Meeting.Seats.Count(s => !seatOf.ContainsValue(s.ID) && m.PersonaeAt([s.ID]).All(p => p.Holder == user));
            var seated = seatOf.Keys.Select(u => m.EmailOf(u)?.Trim()).OfType<string>().ToHashSet(StringComparer.OrdinalIgnoreCase);
            if (free <= invitedEmails.Count(e => !seated.Contains(e))) return false;
        }
        if (Meeting.Home.Contains(seatId))
        {
            if (m.OwnerOfHomeItem(seatId) is not { } owner || m.HumanOf(owner) != m.HumanOf(user)) return false;      // a seat of a home: its owner's, or its owner's A-User's
            m.GiveHome(owner, m.HomeItemsOf(owner));
            giver = new MmmClient(http, owner, m.TokenOf(owner)); right = $"Req-{user}-Sit";
        }
        var r = await giver.PerformAsync("Rights Change", Uc2.C(user, with: [Meeting.SitPA(persona, seatId), Uc2.Rights(right, "May", "Granted", Meeting.SitID(persona, seatId))]));
        return r.Http is >= 200 and < 300;
    }

    public async Task EndAsync()
    {
        if (ended) return;
        ended = true;
        m.StopScreens();                                       // a screen shared in the room is over with the meeting
        lock (hands) hands.Clear(); handSpoken.Clear();
        foreach (var user in seatOf.Keys.Concat(invited).Where(u => u != secId).Distinct().ToList()) await Revoke(user);
        foreach (var user in seatOf.Keys.Where(u => u != secId).ToList()) await Say(building, $"Hands-for-{user}", user, "over");      // the meeting hears nobody any more (2027-01-01)
        await Say(building, $"Ended-{++sequence}", secId, "ended");
        // a summary asked and not stopped is made now, of what was said since it was asked: after the room is closed, as it takes the language model some time (2027-01-01: everybody was still heard meanwhile)
        await EndSummaries();
    }
    private int held;      // how many meetings were held before this one: a summary still being made when a new one is created is not shown in it

    // The Users invited before anybody has registered (--invite A,B,C): the first is the convener. Each is given its seat, and the right to the doors, when it asks to join.
    public void Preinvite(IEnumerable<string> users)
    {
        foreach (var u in users) { convener ??= u; invited.Add(u); preinvited.Add(u); }
    }
    // WHAT AN EARLIER MEETING SHOWED IS NOT SHOWN IN A NEW ONE (2027-01-01: a new meeting opened with the summary and the raised hand of the one before, also after a restart of the world): the Messages
    // that say what is on the display are taken away when a meeting is created. What each participant was given of the minutes stays its own.
    public void ForgetShown()
    {
        foreach (var (id, _) in m.List("MMM-MSG-V3.0")) if (id.StartsWith("Summary-Latest-", StringComparison.Ordinal) || id.StartsWith("Hands-for-", StringComparison.Ordinal)) m.Remove(id);
    }
    private readonly List<string> preinvited = [];      // invited when the server started: invited to every meeting

    // A NEW MEETING AFTER ONE IS CLOSED (2026-12-24: a second meeting could not be held until the server was restarted): what belonged to the closed one is forgotten -
    // who convened it and was invited, the seats, the Secretary, the minutes, the hands, the times. Those invited when the server started stay invited.
    public async Task NewMeetingAsync()
    {
        await one.WaitAsync();
        try
        {
            if (!ended) return;
            if (secretaryJoined && seatOf.ContainsKey(secId)) await Revoke(secId);       // the Secretary of the closed meeting gives up its chair
            if (secretaryJoined && secId == Meeting.Secretary) m.Remove(Meeting.SecretaryPersona);
            secretaryJoined = false; secId = Meeting.Secretary; secPersona = Meeting.SecretaryPersona; secretaryClient = null; SecretaryUser = null;
            convener = preinvited.FirstOrDefault(); invited.Clear(); invited.Add(Meeting.Secretary); invited.UnionWith(preinvited);
            invitedEmails.ExceptWith(later); later.Clear(); admitted.Clear(); waiting.Clear(); answered.Clear();
            seatOf.Clear(); personaOf.Clear(); participants.Clear(); minutes.Clear(); sharers.Clear(); closing.Clear(); byName.Clear();
            lock (hands) hands.Clear(); handSpoken.Clear();
            lock (summaryWindow) summaryWindow.Clear(); lock (summaryStarted) { summaryStarted.Clear(); summaryFrom.Clear(); shownFrom = null; forOneself.Clear(); } summarySent.Clear();
            held++; ended = false; began = null; EndsAt = null; StartsAt = null; Created = false; Title = null; CreatedBy = null; CreatedByChair = false;
        }
        finally { one.Release(); }
    }

    // INVITED BY EMAIL (2026-11-26): with Accounts, the chair invites the email of each person's Account (--invite-emails, the chair's first). The invitation is the Rights the MPAI Building
    // Service gives (Rights Change: the doors, the seat, the screen for the convener) to the User whose Account has that email, when it asks to join; the first email is the convener's.
    private readonly HashSet<string> invitedEmails = new(StringComparer.OrdinalIgnoreCase);
    private string? convenerEmail;
    public void PreinviteEmails(IEnumerable<string> emails)
    {
        foreach (var e in emails.Select(e => e.Trim()).Where(e => e.Length > 0)) { convenerEmail ??= e; invitedEmails.Add(e); }
    }
    // INVITED WHILE THE WORLD RUNS (CreateMeeting, 2026-12-10): when one of these asks for its seat, a seat is added for it, as for who the convener admits.
    private readonly HashSet<string> later = new(StringComparer.OrdinalIgnoreCase);
    public void InviteLater(IEnumerable<string> emails)
    {
        foreach (var e in emails.Select(e => e.Trim()).Where(e => e.Length > 0)) { invitedEmails.Add(e); later.Add(e); }
    }

    private void InvitedByEmail(string user)
    {
        // also for a User invited already: the chair who is the MMM Manager was never made the convener (2026-12-03)
        if (invitedEmails.Count == 0 || m.EmailOf(user) is not { } email || !invitedEmails.Contains(email.Trim())) return;
        if (later.Contains(email.Trim())) admitted.Add(user);
        invited.Add(user);
        if (convener is null && string.Equals(email.Trim(), convenerEmail, StringComparison.OrdinalIgnoreCase)) convener = user;
    }

    private bool IsInvited(string user) =>
        invited.Contains(user) || m.AccountLevelOf(user) == MInstance.Manager || m.EmailOf(user) is { } email && invitedEmails.Contains(email.Trim());

    // WHO ASKS TO JOIN AND IS NOT INVITED (2026-12-03: a guest registered with another address than the invited one and nobody knew why the doors stayed shut): the convener is
    // told who waits and with which address (Message Waiting-for-<convener>), and may admit them (invite;user=).
    private readonly Dictionary<string, string> waiting = new(StringComparer.Ordinal);      // User -> the email of its Account
    private readonly HashSet<string> admitted = new(StringComparer.Ordinal);
    private async Task TellWaiting()
    {
        if (convener is null) return;
        await Say(building, $"Waiting-for-{convener}", convener, "waiting:" + string.Join(",", waiting.Select(w => $"{w.Key}|{w.Value}")));
    }
    // What each User was last answered, written in the server's log when it changes.
    private readonly Dictionary<string, string> answered = new(StringComparer.Ordinal);
    private void Note(string user, string what)
    {
        if (answered.GetValueOrDefault(user) == what) return;
        answered[user] = what;
        Console.WriteLine($"meeting: {user} ({m.EmailOf(user) ?? "no email"}): {what}");
    }

    // For each Speech Object that reached the minutes: who, how long it lasts, and how long from the Secretary getting it to its words being in the minutes.
    public IReadOnlyList<(string Speaker, long SpeechMs, long TotalMs)> Latencies { get { lock (latencies) return latencies.ToList(); } }

    // The Secretary comes to the Metaverse Square, and asks to join the meeting like any participant.
    private bool started;
    public async Task StartAsync()
    {
        if (started) return;          // once: a second MM-Add would put the Secretary's Persona back at the Square
        started = true;
        if (!SecretaryOnCreation) await AddSecretaryPersonaAsync();
        if (reception is not null && Meeting.Reception is { } r)             // the lady at the counter, in the atrium, facing the door
            await reception.PerformAsync("MM-Add", Uc2.C(r.Persona, at: r.At, with: SeatedAt("SA-Reception", r.Yaw, r.X, r.Y)));
        if (!SecretaryOnCreation) await SaySecretaryJoinAsync();
    }

    // THE SECRETARY OF THE MEETING IS AN A-USER OF ITS CONVENER (2026-12-17, the user: "an H- or A-user always represents a registered person; when I convene a meeting I should be asked who the
    // secretary should be"). In a world that creates meetings (SecretaryOnCreation) the room has no Secretary until the meeting is created: then the convener's A-User comes - or, a convener with
    // no A-User, the room's own, as before. The A-User is already in the world: she does not come to the Square, she asks to join like any participant and takes a seat from where she is.
    public bool SecretaryOnCreation { get; set; }
    public string SecretaryId => secId;
    private bool secretaryJoined;
    private async Task AddSecretaryPersonaAsync() => await secretary.PerformAsync("MM-Add", Uc2.C(secPersona, at: "MVS", with: Uc2.SpatialAttitude("SA-Secretary", 0, 3)));
    private async Task SaySecretaryJoinAsync() => await Say(secretary, $"Join-Secretary-{Guid.NewGuid():N}", Meeting.BuildingService, Meeting.JoinText(secPersona));
    public async Task<string?> UseSecretaryAsync(string aUser)         // null: done; else why not
    {
        if (secretaryJoined) return "The meeting has its Secretary already.";
        var persona = m.AUsers().FirstOrDefault(a => a.User == aUser).Persona;
        if (persona is null) return $"{aUser} is not an A-User that has a Persona in the world.";
        secretaryJoined = true;
        m.Remove(Meeting.SecretaryPersona);      // the room's own Secretary, still in a world kept from an earlier meeting, leaves: this meeting has an A-User for its Secretary
        invited.Remove(secId); secId = aUser; secPersona = persona; secretary = new MmmClient(http, aUser, m.TokenOf(aUser)); invited.Add(aUser);
        SecretaryUser = aUser;
        // WHO IS SEATED ALREADY IS A PARTICIPANT (2026-12-24, "Pete, close the meeting" had no answer): the convener is in its chair before the meeting is created, and MPAI
        // had told only the room's own Secretary; the A-User appointed afterwards answered nobody it had not been told of
        participants.UnionWith(seatOf.Keys.Where(u => u != secId));
        // WHAT AN A-USER'S INBOX HOLDS FROM EARLIER MEETINGS IS OVER (same day): it is kept from run to run, and read again it took the convener out ("you have left")
        foreach (var (id, _) in m.InboxWithSenders(aUser)) handled.Add($"{aUser}|{id}");
        await SaySecretaryJoinAsync();
        return null;
    }
    public async Task JoinOwnSecretaryAsync()                            // a meeting made by somebody with no A-User: the room's own Secretary comes
    {
        if (secretaryJoined) return;
        secretaryJoined = true;
        await AddSecretaryPersonaAsync(); await SaySecretaryJoinAsync();
    }

    private static Task<MmmClient.Result> Say(MmmClient from, string id, string to, string text) =>
        from.PerformAsync("MM-Send", Uc2.C(id, to: to, with: Uc2.Message(id, text)));

    public async Task PumpAsync()
    {
        await one.WaitAsync();
        try
        {
            if (EndsAt is { } until && !ended && Clock() >= until) await EndAsync();
            foreach (var user in m.UsersWithLevel()) await LevelRightsAsync(user);     // each User - H-User and A-User - holds the Rights of its Account Level
            foreach (var (id, from) in await building.InboxAsync())
            {
                if (!handled.Add($"{Meeting.BuildingService}|{id}")) continue;
                var text = Meeting.TextOf((await building.ReadAsync(id)).Item);
                if (text is null) continue;
                if (text == "convene")
                {
                    if (convener is null) { convener = from; invited.Add(from); await Say(building, $"Convened-{from}", from, "convened"); }
                    else await Say(building, $"Convened-{from}", from, $"already convened by {convener}");
                }
                else if (text.StartsWith("invite;user=", StringComparison.Ordinal) || text.StartsWith("revoke;user=", StringComparison.Ordinal))
                {
                    var who = text[(text.IndexOf('=') + 1)..];
                    if (from != convener) { await Say(building, $"Refused-{id}", from, "only the convener decides who is in the meeting"); continue; }
                    if (text.StartsWith("invite", StringComparison.Ordinal)) { admitted.Add(who); await Invite(who); Note(who, "admitted by the convener"); if (waiting.Remove(who)) await TellWaiting(); }
                    else { admitted.Remove(who); await Revoke(who); }
                }
                else if (text == "end")
                {
                    if (from == convener) await EndAsync(); else await Say(building, $"Refused-{id}", from, "only the convener ends the meeting");
                }
                else if (text.StartsWith("hand;", StringComparison.Ordinal))
                {
                    var part = text.Split(';');
                    var who = part.Length > 2 && part[2].StartsWith("user=", StringComparison.Ordinal) && from == convener ? part[2][5..] : from;     // only the convener lowers another's hand
                    if (seatOf.ContainsKey(who) && who != secId) await SetHand(who, part.Length > 1 && part[1] == "up", who == from ? "" : " (by the convener)");
                }
                else if (text.StartsWith("share;", StringComparison.Ordinal))
                {
                    // Showing a screen is the convener's to give, one participant at a time (and to take back).
                    var part = text.Split(';'); var who = part.Length > 2 && part[2].StartsWith("user=", StringComparison.Ordinal) ? part[2][5..] : "";
                    if (from != convener) { await Say(building, $"Refused-{id}", from, "only the convener lets a participant share a screen"); continue; }
                    if (seatOf.ContainsKey(who) && who != secId) await SetSharing(who, part.Length > 1 && part[1] == "grant");
                }
                else if (from == secId && text.StartsWith("spoke;", StringComparison.Ordinal))
                {
                    var part = Meeting.ParseSeat(text["spoke;".Length..]);
                    if (part.TryGetValue("user", out var talker) && part.TryGetValue("ms", out var ms) && long.TryParse(ms, out var spent))
                    {
                        bool up; lock (hands) up = hands.Contains(talker);
                        if (up && (handSpoken[talker] = handSpoken.GetValueOrDefault(talker) + spent) >= HandLowersAfterMs) await SetHand(talker, false, " (after speaking)");
                    }
                }
                else if (text.StartsWith("join", StringComparison.Ordinal))
                {
                    var level = m.AccountLevelOf(from);
                    var officer = level is "Officer" or MInstance.Manager;
                    if (level == MInstance.Manager) invited.Add(from);       // the Manager covers every level: a seat in any meeting
                    await LevelRightsAsync(from);                      // the Rights of its Account Level (an Officer's: the meeting rooms and the Offices), whatever the meeting
                    if (ended) { await Say(building, $"Seat-{id}", from, officer ? "officer" : "the meeting is over"); continue; }
                    InvitedByEmail(from);
                    if (!invited.Contains(from))      // the answer is to this request: a User asks again after it is invited
                    {
                        await Say(building, $"Seat-{id}", from, officer ? "officer" : "not invited");
                        Note(from, officer ? "an Officer, not invited" : "not invited");
                        if (!officer && level != "Visitor" && !waiting.ContainsKey(from)) { waiting[from] = m.EmailOf(from) ?? ""; await TellWaiting(); }
                        continue;
                    }
                    if (waiting.Remove(from) || from == convener && (waiting.Count > 0 || m.Get($"Waiting-for-{from}") is not null)) await TellWaiting();      // the chair is always told as things are: not a list left from an earlier run
                    // (2026-12-16, the user: "an invited visitor is admitted to the room"): in a meeting that MMM meeting created (Created), a Visitor Account that is invited is seated like a Participant;
                    // in any other meeting the meeting rooms stay for a Participant (or an Officer) Account, as before. Before this point only the invited get here
                    if (level == "Visitor" && !Created) { await Say(building, $"Seat-{id}", from, "visitor account"); continue; }
                    if (StartsAt is { } opens && Clock() < opens && from != convener && level != MInstance.Manager)
                    { await Say(building, $"Seat-{id}", from, $"not yet;starts={opens:O}"); Note(from, $"early: the meeting starts at {opens:u}"); continue; }
                    var persona = Meeting.ParseSeat(text.Replace("join;", "")).GetValueOrDefault("persona") ?? $"{from}-Persona";
                    await Seat(from, persona, $"Seat-{id}");
                    personaOf[from] = persona;
                    bool mayShare; lock (sharers) mayShare = sharers.Contains(from);
                    if (mayShare) await Say(building, $"Sharing-for-{from}", from, "granted");
                    if (from != secId && HandsUp.Count > 0) await ShowHands(from);                 // a newcomer is told who has a hand up - when somebody has one; with none there is nothing to tell
                    if (from != secId) await Say(building, $"Participant-{from}-{++sequence}", secId, $"participant;user={from}");
                }
            }
            foreach (var (id, from) in await secretary.InboxAsync())
            {
                if (!handled.Add($"{secId}|{id}")) continue;
                var item = (await secretary.ReadAsync(id)).Item;
                if (Speech.Is(item))                                                  // sent to the Secretary directly: a stream is a dialogue with it, listened to as it goes on
                {
                    if (Speech.DurationMs(item) == 0 && Speech.PcmOf(item).Length == 0) { if (handled.Add($"{secId}|tap|{id}")) _ = TapAsync(id, from, true); }
                    else { await CountVoice(from, VoicedMs(Speech.PcmOf(item!))); await Forward(id, from, item!); }
                    continue;
                }
                var text = Meeting.TextOf(item);
                if (text is null) continue;
                if (from == Meeting.BuildingService && text.StartsWith("participant;user=", StringComparison.Ordinal))
                {
                    var user = text[(text.IndexOf('=') + 1)..];
                    participants.Add(user);
                    if (minutes.Count > 0) await Publish(user);          // a participant that comes late is given the minutes so far
                }
                else if (from == Meeting.BuildingService && text.StartsWith("left;user=", StringComparison.Ordinal)) participants.Remove(text[(text.IndexOf('=') + 1)..]);
                else if (from == Meeting.Asr && id.StartsWith("Words-", StringComparison.Ordinal) && RemoveDialogue(id["Words-".Length..]) && asked.Remove(id["Words-".Length..], out var talker))
                {
                    lock (dialogueAsked) dialogueAsked.Enqueue((talker.Speaker, text == NoWords ? "" : text));          // what was said to the Secretary is not the meeting: not in the minutes; no words recognised: it is answered too (2026-11-12)
                }
                else if (from == Meeting.Asr && id.StartsWith("Words-", StringComparison.Ordinal) && asked.Remove(id["Words-".Length..], out var who))
                {
                    Interlocked.Decrement(ref roomPending);
                    if (text != NoWords && OrderSaid(who.Speaker, text) is { } order) { lock (dialogueAsked) dialogueAsked.Enqueue((who.Speaker, order)); }     // an order said aloud in the room: carried out, not minuted
                    else if (text != NoWords) { minutes.Add($"{who.Speaker}: {text}"); await Publish(); }
                    lock (latencies) latencies.Add((who.Speaker, who.SpeechMs, (long)Stopwatch.GetElapsedTime(who.Since).TotalMilliseconds));
                }
                else if (text is "orders;on" or "orders;off") lock (talkOnly) { if (text == "orders;off") talkOnly.Add(from); else talkOnly.Remove(from); }      // whether Voice is pressed in Thalia
                else if (text.StartsWith("pref;", StringComparison.Ordinal))
                    lock (summaryLang) summaryLang[from] = (Meeting.ParseSeat(text["pref;".Length..]).GetValueOrDefault("lang") ?? "en").ToLowerInvariant();
                else if (text.StartsWith("summary;", StringComparison.Ordinal))
                {
                    var asking = Meeting.ParseSeat(text["summary;".Length..]);
                    var (lang, mode) = ((asking.GetValueOrDefault("lang") ?? "en").ToLowerInvariant(), asking.GetValueOrDefault("mode") ?? "written");
                    bool made; lock (summaryStarted) made = summaryFrom.ContainsKey(from);
                    if (made) lock (summaryAsked) summaryAsked.Enqueue((from, id, lang, mode));      // a summary just finished, asked to be read: it is made now
                    else OpenWindow(from, lang, mode, id);             // the button: what is said in the next minute; the answer (Summary-for-<id>) comes when it is over
                }
                else if (text.StartsWith("seat=", StringComparison.Ordinal)) await Sit(Meeting.ParseSeat(text));
                else if (text.StartsWith("ask:", StringComparison.Ordinal))         // A REQUEST WRITTEN TO THE SECRETARY (2026-11-18): the same dialogue as a spoken one, without speech recognition
                {
                    lock (dialogueAsked) dialogueAsked.Enqueue((from, text[4..].Trim()));
                }
                else if (text.StartsWith("askn:", StringComparison.Ordinal))        // A REQUEST TO THE SECRETARY BY HER OWN NAME (2026-12-17, Anna): the requests of the meeting are hers to do; anything else goes back, passed on to her as the person's A-User
                {
                    var asked = text[5..].Trim();
                    if (from != convener) continue;                                          // by its own name only the chair calls it (M3371)
                    if (Plain(asked) is null && Interpret is null) await Reply(from, "", null, null, null, pass: true);
                    else { lock (byName) byName.Add(from); lock (dialogueAsked) dialogueAsked.Enqueue((from, asked)); }      // not of the list: the language model understands it; if it is no request of the meeting, it is passed back
                }
                else if (text.StartsWith("say:", StringComparison.Ordinal))
                {
                    minutes.Add($"{(from == Meeting.BuildingService ? Meeting.BuildingServiceName : from)}: {text[4..].Trim()}");      // the Service by its name
                    await Publish();
                }
            }
            await Hear();
        }
        finally { one.Release(); }
    }

    // What a participant said: the Secretary has it recognised by the ASR Service, which is not its own.
    private async Task Forward(string id, string speaker, JsonObject item, bool dialogue = false)
    {
        var forward = $"Forward-{id}";
        var pcm = Speech.PcmOf(item);
        if (!dialogue && !Transcribing) return;                                  // no summary open: the room is not transcribed
        if (dialogue) lock (dialogueIds) dialogueIds.Add(forward); else Interlocked.Increment(ref roomPending);
        asked[forward] = (speaker, Stopwatch.GetTimestamp(), Speech.DurationMs(item), pcm.Length > 0 ? pcm.Length / 32 : Speech.DurationMs(item));      // 16 kHz, 16 bits: 32 bytes a millisecond
        await secretary.PerformAsync("MM-Send", Uc2.C(forward, to: Meeting.Asr, with: (JsonObject)item["ItemValueOrRef"]![0]!.DeepClone()));
    }

    // The Secretary hears the room like any participant: it captures it, and the Speech Objects placed at the seats are what was said. Not yet seated, it hears nothing.
    private async Task Hear()
    {
        var seen = await secretary.PerformAsync("MM-Capture", Uc2.C(at: Meeting.Room, with: new JsonObject
        {
            ["Header"] = "OSD-OPV-V1.5", ["PointOfViewID"] = "POV-Secretary", ["CartPosition"] = new JsonArray(0.0, 0.0, 1.6), ["Orientation"] = new JsonArray(0.0, 0.0, 0.0)
        }));
        if (seen.Http != 200) return;
        foreach (var thing in (seen.Response.Complements?.With?[0]?["ItemValueOrRef"]?[0]?["Things"]?.AsArray() ?? []).OfType<JsonObject>().Where(t => (string?)t["Kind"] == "Speech"))   // a stream still going on is taken when it is over
        {
            var id = (string)thing["ID"]!;
            if ((bool?)thing["Streaming"] == true)           // a stream is not waited for: the Secretary listens to it as it goes on
            {
                if (handled.Add($"{secId}|tap|{id}")) _ = TapAsync(id, (string?)thing["Holder"] ?? "?");
                continue;
            }
            if (handled.Contains($"{secId}|tap|{id}")) continue;      // it was listened to, in pieces, while it went on
            if (!handled.Add($"{secId}|heard|{id}")) continue;
            var item = (await secretary.ReadAsync(id)).Item;
            if (!Speech.Is(item)) continue;
            await CountVoice((string?)thing["Holder"] ?? "?", VoicedMs(Speech.PcmOf(item!)));
            await Forward(id, (string?)thing["Holder"] ?? "?", item!);
        }
    }

    // How long the voice lasts in a speech: the 20 ms frames whose level is above Loud.
    public static long VoicedMs(byte[] pcm)
    {
        long ms = 0; const int frame = 640;                                      // 20 ms of 16 kHz, 16-bit samples
        for (var o = 0; o + frame <= pcm.Length; o += frame)
        {
            double sum = 0;
            for (var i = o; i < o + frame; i += 2) { double v = BitConverter.ToInt16(pcm, i); sum += v * v; }
            if (Math.Sqrt(sum / (frame / 2)) > Loud) ms += 20;
        }
        return ms;
    }

    // A participant with a hand up has spoken for that long: MPAI is told (it lowers the hand at HandLowersAfterMs). No speech recognition.
    private async Task CountVoice(string speaker, long voicedMs)
    {
        if (voicedMs <= 0 || !HandsUp.Contains(speaker)) return;
        await Say(secretary, $"Spoke-{speaker}-{Interlocked.Increment(ref sequence)}", Meeting.BuildingService, $"spoke;user={speaker};ms={voicedMs}");
    }

    // A SPEECH THAT IS A STREAM HAS NO DURATION FIXED BEFOREHAND, so the Secretary does not wait for it to end. It listens to the stream as any participant does (the address of its data)
    // and has what it hears recognised in pieces: at a pause in the speech, or when a piece has become long. The words come while the person is still speaking.
    public const int PauseMs = 600, MaxPieceMs = 12_000, MinPieceMs = 300;
    private const double Loud = 600;                           // RMS of 16-bit samples above which a piece of the stream is speech, not silence

    private async Task TapAsync(string id, string speaker, bool dialogue = false)
    {
        var pause = dialogue ? DialoguePauseMs : PauseMs;
        try
        {
            using var ws = new ClientWebSocket();
            await ws.ConnectAsync(new Uri($"ws://{secretary.Server!.Authority}/ws/v3.0/speech/{id}/listen?token={Uri.EscapeDataString(secretary.Token!)}"), CancellationToken.None);
            var piece = new List<byte>(); int quietMs = 0, n = 0; var spoken = false; var start = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            long voiced = 0;                                                     // ms of voice not yet counted for a raised hand (speech to the Secretary does not count)
            async Task Count() { if (!dialogue && voiced > 0) { var v = voiced; voiced = 0; await CountVoice(speaker, v); } }
            async Task Cut()
            {
                await Count();
                if (spoken && piece.Count / 32 >= MinPieceMs)
                {
                    var pieceId = $"{id}-p{++n}";
                    await Forward(pieceId, speaker, new JsonObject { ["ItemValueOrRef"] = new JsonArray(Speech.Make(pieceId, piece.ToArray(), start)) }, dialogue);
                }
                piece.Clear(); quietMs = 0; spoken = false; start = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            }
            var buffer = new byte[16384];
            while (ws.State == WebSocketState.Open)
            {
                var got = new List<byte>(); WebSocketReceiveResult r;
                do { r = await ws.ReceiveAsync(buffer, CancellationToken.None); got.AddRange(buffer.AsSpan(0, r.Count).ToArray()); } while (!r.EndOfMessage);
                if (r.MessageType == WebSocketMessageType.Close) break;
                if (got.Count < 2) continue;
                double sum = 0; var bytes = got.ToArray(); var samples = bytes.Length / 2;
                for (var i = 0; i < samples; i++) { double v = BitConverter.ToInt16(bytes, i * 2); sum += v * v; }
                var rms = Math.Sqrt(sum / samples);
                if (rms > Loud) { spoken = true; quietMs = 0; voiced += got.Count / 32; } else quietMs += got.Count / 32;
                if (voiced >= 1000) await Count();                               // told each second of voice: the hand comes down while the person speaks
                piece.AddRange(got);
                if ((spoken && quietMs >= pause) || piece.Count / 32 >= MaxPieceMs) await Cut();
            }
            await Cut();
        }
        catch (Exception e) when (e is WebSocketException or HttpRequestException or OperationCanceledException or IOException) { }
    }

    private const string NoWords = "[no words]";

    // THE ORDERS SAID ALOUD IN THE ROOM (2026-12-23, no buttons under the table): only what begins with a name, so that it is not confused with what is said in the meeting.
    // "Secretary, ..." or the name of the A-User that is the Secretary: a request to her. The name of another A-User of the speaker: only an order of the list. Returns what follows the name.
    // WHO SPEAKS TO THE MEETING ONLY (2026-12-31, the user: "of course if i want Secretary to hear, i must press voice"): in Thalia, with Voice not pressed, what a participant says is for the
    // participants, and in the minutes, also when it begins with the Secretary's name. Written, an order is always one.
    private readonly HashSet<string> talkOnly = [];
    private string? OrderSaid(string speaker, string words)
    {
        lock (talkOnly) if (talkOnly.Contains(speaker)) return null;
        var said = System.Text.RegularExpressions.Regex.Match(words, @"^\W*(\w+)\b\W*(.+)$", System.Text.RegularExpressions.RegexOptions.Singleline);
        if (!said.Success) return null;
        static string Heard(string name) => System.Text.RegularExpressions.Regex.Replace(name.ToLowerInvariant(), @"(.)\1+", "$1");     // speech recognition writes Ana for Anna
        var name = Heard(said.Groups[1].Value); var rest = said.Groups[2].Value.Trim();
        if (name == Heard(Meeting.Secretary)) return rest;
        if (name == Heard(secId)) return speaker == convener ? rest : null;          // by its own name only the chair calls it (M3371)
        var human = m.HumanOf(speaker) ?? speaker;
        return m.AUsers().Any(a => Heard(a.User) == name && m.HumanOf(a.User) == human) && Plain(rest) is not null ? rest : null;
    }
    private readonly SemaphoreSlim asrOne = new(1, 1);

    // The ASR Service recognises the words of the Speech Objects it is sent, and answers the Process that sent them. Slow (seconds), so it has its own pump: the
    // seats and the minutes do not wait for it.
    public async Task PumpAsrAsync()
    {
        await asrOne.WaitAsync();
        try
        {
            // What is said to the Secretary is recognised first: Whisper on this PC's processor takes seconds a piece, and behind the room's speech a request waited minutes (2026-11-12).
            // The inbox is read again after each piece, so a request that comes in meanwhile goes ahead of the room's pieces already waiting.
            while (true)
            {
                var waiting = (await asr.InboxAsync()).Where(m => !handled.Contains($"{Meeting.Asr}|{m.Item1}")).ToList();
                if (waiting.Count == 0) break;
                List<string> toSecretary; lock (dialogueIds) toSecretary = dialogueIds.ToList();
                var (id, from) = waiting.OrderBy(m => toSecretary.Contains(m.Item1) ? 0 : 1).First();
                handled.Add($"{Meeting.Asr}|{id}");
                var item = (await asr.ReadAsync(id)).Item;
                if (!Speech.Is(item)) continue;
                var words = recognize is null ? "" : await recognize(Speech.PcmOf(item));
                await Say(asr, $"Words-{id}", from, string.IsNullOrWhiteSpace(words) ? NoWords : words.Trim());
            }
        }
        finally { asrOne.Release(); }
    }

    private async Task SetHand(string user, bool up, string how)
    {
        lock (hands) { if (up == hands.Contains(user)) return; if (up) hands.Add(user); else hands.Remove(user); handSpoken.Remove(user); }
        await ShowHands();
        await Say(building, $"Hand-{user}-{++sequence}", secId, $"say:{user} {(up ? "raised a hand" : "lowered the hand")}{how}");
    }

    // Every participant is told who has a hand up: a Message of its own, replaced at each change.
    private async Task ShowHands(string? only = null)
    {
        string list; lock (hands) list = string.Join(",", hands);
        foreach (var u in only is null ? seatOf.Keys.Where(u => u != secId).ToList() : [only]) await Say(building, $"Hands-for-{u}", u, "hands:" + list);
    }

    // What was said to the Secretary is answered. Slow (the language model, the voice), so it has its own pump.
    public async Task PumpDialogueAsync()
    {
        await dialogueOne.WaitAsync();
        try
        {
            while (true)
            {
                (string User, string Words) r;
                lock (dialogueAsked) { if (dialogueAsked.Count == 0) break; r = dialogueAsked.Dequeue(); }
                try { await Dialogue(r.User, r.Words); }
                catch (Exception e) { await Reply(r.User, "Sorry, something went wrong with that.", null); Console.Error.WriteLine("secretary: " + e.Message); }
            }
        }
        finally { dialogueOne.Release(); }
    }

    private static readonly string[] Yes = ["yes", "yeah", "yep", "sure", "confirm", "do it", "go ahead", "please do", "ok", "okay"], No = ["no", "nope", "don't", "do not", "cancel", "stop", "never mind"];
    private static bool Says(string words, string[] any) => any.Any(a => System.Text.RegularExpressions.Regex.IsMatch(words, @"\b" + System.Text.RegularExpressions.Regex.Escape(a) + @"\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase));

    // THE RUNNING SUMMARY (the author, 2026-11-12). "Summarise the meeting" starts it: from then on, as the meeting goes on, the Secretary makes the summary of what has
    // been said since the request and sends it again whenever something new has been said - to the one that asked, in its language, and to the other participants,
    // each in its own, written (Summary-Latest-<User>: the display of each shows it). "Stop the summary", or the end of the meeting, stops it, after a last update.
    public const int RunningSummaryEveryMs = 15_000;
    private readonly Dictionary<string, (int Lines, long At)> summarySent = new();      // a running summary: how many lines of the minutes its last version had, and when
    private readonly SemaphoreSlim runningOne = new(1, 1);

    public async Task PumpRunningSummariesAsync()
    {
        if (!await runningOne.WaitAsync(0)) return;
        try
        {
            // a window that is over - and whose speech has been recognised (or 30 s more have passed) - is closed: its summary is made once
            var now = Environment.TickCount64;
            List<string> over; lock (summaryWindow) over = summaryWindow.Where(w => now >= w.Value.Until && (Volatile.Read(ref roomPending) <= 0 || now >= w.Value.Until + 30_000)).Select(w => w.Key).ToList();
            foreach (var user in over) await FinishSummary(user, $"The {SummaryWindow / 1000} seconds are over: here is the summary.");
            List<KeyValuePair<string, (int From, string Language, string Form)>> running;
            lock (summaryStarted) running = summaryStarted.ToList();
            foreach (var (user, s) in running) await UpdateSummary(user, s, force: false);
        }
        finally { runningOne.Release(); }
    }

    // A summary asked for: from now (the line of the minutes reached), for SummaryWindow ms; the room is transcribed while one is open. ButtonId: asked with the button (its
    // answer is Summary-for-<ButtonId>); null: asked by voice (the display shows it as it grows, and it is read if asked spoken).
    private void OpenWindow(string user, string language, string mode, string? buttonId)
    {
        if (TranscribeAlways)                                                     // the whole meeting is in the minutes: the button gives the summary of it at once, the voice a running one
        {
            if (buttonId is not null) { lock (summaryAsked) summaryAsked.Enqueue((user, buttonId, language, mode)); return; }
            lock (summaryStarted) { summaryStarted[user] = (minutes.Count, language, mode == "spoken" ? "spoken" : "written"); summarySent.Remove(user); }
            return;
        }
        lock (summaryStarted) { summaryStarted[user] = (minutes.Count, language, mode == "spoken" ? "spoken" : "written"); summarySent.Remove(user); summaryFrom.Remove(user); }
        if (buttonId is null) return;                                              // asked in words: it goes on until stopped or until the meeting ends (M3371)
        lock (summaryWindow) summaryWindow[user] = (Environment.TickCount64 + SummaryWindow, buttonId, language, mode);
    }

    // The end of a summary (at the end of its window, or when its owner stops it): the last version is made and, asked with the button or spoken, sent as an answer.
    private async Task<bool> FinishSummary(string user, string said)
    {
        (int From, string Language, string Form) started; bool had;
        (long Until, string? ButtonId, string Language, string Mode) window = default; bool windowed;
        lock (summaryStarted) had = summaryStarted.Remove(user, out started);
        lock (summaryWindow) windowed = summaryWindow.Remove(user, out window);
        if (!had) return false;
        if (windowed && window.ButtonId is string button)                     // the button waits for Summary-for-<its id>: the summary of the window, made now
        {
            lock (summaryStarted) summaryFrom[user] = started.From;
            lock (summaryAsked) summaryAsked.Enqueue((user, button, window.Language, window.Mode));
            lock (summaryStarted) summarySent.Remove(user);
            return true;
        }
        await Reply(user, said, null);
        await UpdateSummary(user, started, force: true, final: true);         // the last of what was said goes in
        if (started.Form == "spoken")                                           // asked spoken: it is read once, now that it is complete
        {
            lock (summaryStarted) summaryFrom[user] = started.From;
            await Reply(user, "Here it is.", new JsonObject { ["Summary"] = new JsonObject { ["Language"] = started.Language, ["Form"] = "spoken" } });
        }
        lock (summaryStarted) summarySent.Remove(user);
        return true;
    }

    private async Task UpdateSummary(string user, (int From, string Language, string Form) s, bool force, bool final = false)
    {
        try
        {
            var lines = minutes.Count; var now = Environment.TickCount64;
            (int Lines, long At) last; lock (summaryStarted) last = summarySent.GetValueOrDefault(user, (s.From, 0));
            if ((lines <= last.Lines && !final) || (!force && now - last.At < RunningSummaryEveryMs)) return;        // nothing new, or too soon after the last one (the last version is marked final)
            var of = held;
            var said = minutes.Skip(s.From).Take(lines - s.From).Where(line => !line.StartsWith(Meeting.BuildingServiceName + ": ", StringComparison.Ordinal)).ToList();
            lock (summaryStarted) summarySent[user] = (lines, now);
            if (said.Count == 0 || Summarise is null) return;
            var english = await Condensed(said);
            if (of != held) return;
            lock (summaryStarted) shownFrom = s.From;
            var done = new Dictionary<string, string> { ["en"] = english };
            async Task<string> In(string lang) { if (done.TryGetValue(lang, out var had)) return had; var t = Translate is null ? english : await Translate(english, lang); done[lang] = t; return t; }
            var id = $"Running-{user}-{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}";
            foreach (var to in participants.Where(u => u != secId).Append(user).Distinct().ToList())
            {
                string lang; if (to == user) lang = s.Language; else lock (summaryLang) lang = summaryLang.GetValueOrDefault(to, "en");
                var t = await In(lang);
                if (of != held) return;
                var push = new JsonObject { ["Version"] = id, ["AskedBy"] = user, ["Language"] = t == english ? "en" : lang, ["Mode"] = "written", ["Summary"] = SummaryOf($"{id}-en", english),
                                            ["Note"] = to == user ? "" : $"{user}'s summary of the meeting, as it goes on.",
                                            ["Stamp"] = (final ? "final, " : "so far, ") + $"{said.Count} sentences to {DateTime.Now:HH:mm}" };      // the display says how far it goes
                if (t != english) push["TranslatedSummary"] = SummaryOf($"{id}-{lang}", t);
                await Say(secretary, $"Summary-Latest-{to}", to, push.ToJsonString());
            }
        }
        catch (Exception e) { Console.Error.WriteLine("running summary: " + e.Message); }
    }

    // The summaries still running when the meeting ends: a last update each, then they stop.
    private async Task EndSummaries()
    {
        List<KeyValuePair<string, (int From, string Language, string Form)>> pending;
        lock (summaryStarted) { pending = summaryStarted.ToList(); summaryStarted.Clear(); }
        lock (summaryWindow) summaryWindow.Clear();
        foreach (var (user, s) in pending) await UpdateSummary(user, s, force: true, final: true);
    }

    private static bool StopSummary(string words) =>
        System.Text.RegularExpressions.Regex.IsMatch(Normal(words), @"^(stop the summary|stop summary|stop summarising|stop summarizing|end the summary|the summary|summary|give me the summary)$");
    private static string Normal(string words)
    {
        var w = System.Text.RegularExpressions.Regex.Replace(words.ToLowerInvariant(), @"[^\p{L}\p{N}' ]+", " ");
        w = System.Text.RegularExpressions.Regex.Replace(w, @"\b(please|secretary|now|can you|could you)\b", " ");
        return System.Text.RegularExpressions.Regex.Replace(w, @"\s+", " ").Trim();
    }
    private readonly Dictionary<string, (int From, string Language, string Form)> summaryStarted = new();   // a summary asked by voice and not yet stopped: from which line of the minutes
    private int? shownFrom;                                                                                // from which line the last summary shown to the participants was made; null: none yet
    private readonly HashSet<string> forOneself = [];                                                      // who asked that summary again, for itself: the others are not sent it
    private readonly Dictionary<string, int> summaryFrom = new();                                          // stopped: the summary being made starts at that line

    private static JsonObject? Plain(string words) => SecretaryRequests.Read(words);

    // The convener lets a participant show a screen, or takes it back: MPAI gives or withdraws the Right, and tells the participant.
    private async Task SetSharing(string who, bool grant)
    {
        var right = Uc2.Rights($"Share-{(grant ? "Right" : "Revoke")}-{who}", grant ? "May" : "May Not", "Granted", Meeting.ShareID(who));
        await building.PerformAsync("Rights Change", Uc2.C(who, with: [Meeting.SharePA(who), grant ? Meant(right) : right]));
        lock (sharers) { if (grant) sharers.Add(who); else sharers.Remove(who); }
        await Say(building, $"Sharing-for-{who}", who, grant ? "granted" : "revoked");
    }

    // THE SUMMARY THERE IS, ASKED FOR AGAIN (2027-01-01: "read the summary to me in French" only started another): the one being made for the person, else the last one shown; read aloud or written, in the
    // language said, for who asks only. The page asks for it and gives it back as it does for any summary.
    private async Task SummaryAgain(string user, string? language, string form, Preference pref)
    {
        if (Summarise is null) { await Reply(user, "There is no summary in this meeting.", null, pref); return; }
        var lang = language ?? pref.Language;
        if (!SecretaryRequests.Languages.Values.Contains(lang)) { await Reply(user, $"Sorry, I do not know {char.ToUpperInvariant(lang[0]) + lang[1..]}. I know {string.Join(", ", SecretaryRequests.Languages.Keys.Select(k => char.ToUpperInvariant(k[0]) + k[1..]))}.", null, pref); return; }
        int? from;
        lock (summaryStarted)
        {
            from = summaryStarted.TryGetValue(user, out var running) ? running.From : shownFrom;
            if (from is not null && summaryStarted.ContainsKey(user)) summaryStarted[user] = (running.From, lang, running.Form);      // the one that goes on is in that language from now
        }
        if (from is null || !minutes.Skip(from.Value).Any(line => !line.StartsWith(Meeting.BuildingServiceName + ": ", StringComparison.Ordinal)))
        { await Reply(user, from is null ? "There is no summary yet: say \"summarise the meeting\" to start one." : "Nothing has been said yet since the summary was asked for.", null, pref); return; }
        var unspoken = form == "spoken" && lang is "ja" or "zh";
        if (unspoken) form = "written";
        lock (summaryStarted) { summaryFrom[user] = from.Value; forOneself.Add(user); }
        pref.Language = lang;
        var name = SecretaryRequests.Languages.First(l => l.Value == lang).Key; name = char.ToUpperInvariant(name[0]) + name[1..];
        await Reply(user, "OK. " + (unspoken ? "No voice speaks that language, so I am writing the summary in " : form == "spoken" ? "I am reading the summary in " : "I am writing the summary in ") + name + ".",
                    new JsonObject { ["Summary"] = new JsonObject { ["Language"] = lang, ["Form"] = form } }, pref);
    }

    private async Task Dialogue(string user, string words)
    {
        if (ended)                                                             // THE MEETING IS OVER: nothing of it is done any more (2027-01-01: a hand was raised after the closing)
        {
            bool named; lock (byName) named = byName.Remove(user);
            await Reply(user, named ? "" : "The meeting is over.", null, null, null, pass: named);
            return;
        }
        if (!participants.Contains(user) && !seatOf.ContainsKey(user))         // the Secretary speaks with the participants of the meeting
        {
            // CALLED BY ITS NAME AFTER THE MEETING (2026-12-24, "Pete, return to my studio and sit" had no answer): the words are for it as the person's A-User
            bool named; lock (byName) named = byName.Remove(user);
            if (named) await Reply(user, "", null, null, null, pass: true);
            return;
        }
        var pref = preferences.TryGetValue(user, out var p0) ? p0 : preferences[user] = new Preference();
        if (string.IsNullOrWhiteSpace(words))                                  // the request was not heard (Whisper gave no words): the participant is told, never left without an answer
        {
            await Reply(user, "Sorry, I did not hear you. Please say it again, a little louder.", null, pref);
            return;
        }
        if (closing.Remove(user))                                              // it asked to be sure: a plain yes or no is the answer
        {
            if (Says(words, Yes) && !Says(words, No)) { await Reply(user, "Closing the meeting.", null, pref); await EndAsync(); return; }
            if (Says(words, No)) { await Reply(user, "The meeting stays open.", null, pref); return; }
        }
        if (StopSummary(words))                                                // the end of a summary asked before: it is made now, of what was said since
        {
            if (!await FinishSummary(user, "OK. The summary is stopped; it stays on your display.")) await Reply(user, "OK. No summary is running: say \"summarise the meeting\" to start one.", null, pref);
            return;
        }
        if (SecretaryRequests.Sharing(words) is { } asked)                                 // the convener lets a participant show a screen, by name
        {
            if (user != convener) { await Reply(user, "Only the convener lets a participant share a screen.", null, pref); return; }
            var named = SeatedNamed(asked.Name);
            if (named is null) { await Reply(user, $"Sorry, nobody called {asked.Name} is seated in the meeting.", null, pref); return; }
            await SetSharing(named, asked.Grant);
            await Reply(user, asked.Grant ? $"OK. {named} may share a screen." : $"OK. {named} may no longer share a screen.", null, pref);
            return;
        }
        if (SecretaryRequests.Again(words) is { } again) { lock (byName) byName.Remove(user); await SummaryAgain(user, again.Language, again.Form, pref); return; }
        // The requests of the list are carried out without the language model; with none (--no-summary), they are the only ones understood.
        var plain = Plain(words);
        bool calledByName; lock (byName) calledByName = byName.Remove(user);
        if (plain is null && Interpret is null)
        {
            await Reply(user, "Sorry, I understand only the requests of the list. Please write one of them as it is written there.", null, pref);
            return;
        }
        var command = plain is not null ? new JsonObject { ["UserCommandRQ"] = plain } : (await Interpret!(user, words)).Command;
        if (command?["UserCommandRQ"] is not JsonObject rq)
        {
            if (calledByName) { await Reply(user, "", null, pref, null, pass: true); return; }      // called by her name and no request of the meeting: the words are for her as the person's A-User
            await Reply(user, "Sorry, I did not catch a request. I can summarise the meeting, raise or lower your hand, switch your microphone, or close the meeting.", null, pref);
            return;
        }
        // read by the language model: "the summary" is the one there is, unless the words ask to make one
        if (plain is null && rq["Summary"] is JsonObject thatOne && SecretaryRequests.SpeaksOfTheSummary(words))
        {
            await SummaryAgain(user, ((string?)thatOne["Language"])?.ToLowerInvariant(), ((string?)thatOne["Form"] ?? "written").ToLowerInvariant(), pref);
            return;
        }
        var say = new List<string>(); var ui = new JsonObject();
        if (rq["Answers"] is JsonValue a) { pref.Voice = a.GetValue<string>() == "Spoken"; say.Add(pref.Voice ? "I will answer by voice as well as in writing." : "I will answer in writing only."); }
        if (rq["Summary"] is JsonObject && Summarise is null) say.Add("There is no summary in this meeting.");
        else if (rq["Summary"] is JsonObject s)
        {
            var language = ((string?)s["Language"] ?? pref.Language).ToLowerInvariant(); var form = ((string?)s["Form"] ?? pref.Form).ToLowerInvariant();
            if (language is "ja" or "zh" && form == "spoken") { form = "written"; say.Add("No voice speaks that language, so I will write it."); }
            pref.Language = language; pref.Form = form;
            // THE SUMMARY IS OF WHAT IS SAID FROM NOW (the author, 2026-11-12): until the participant says "stop the summary", or the meeting ends.
            OpenWindow(user, language, form, null);
            say.Add("I am summarising what is said from now on: the summary appears on your display. Say \"stop the summary\" to end it.");
        }
        if (rq["Display"] is JsonValue d) { ui["Display"] = d.GetValue<string>(); say.Add("Done."); }
        if (rq["Hand"] is JsonValue h)
        {
            var up = h.GetValue<string>() == "Raise"; bool is_; lock (hands) is_ = hands.Contains(user);
            if (is_ == up) say.Add(up ? "Your hand is already up." : "Your hand is already down.");          // nothing would change (M3371)
            else { await SetHand(user, up, ""); say.Add(up ? "Your hand is up." : "Your hand is down."); }
        }
        if (rq["LowerHandOf"] is JsonValue other)
        {
            static string Said(string n) => System.Text.RegularExpressions.Regex.Replace(n.ToLowerInvariant(), @"(.)\1+", "$1");
            var name = other.GetValue<string>(); var shown = char.ToUpperInvariant(name[0]) + name[1..];
            var who = seatOf.Keys.FirstOrDefault(u => u != secId && Said(u.Split('-')[0]) == Said(name)) ?? SeatedNamed(name);
            bool is_ = false; if (who is not null) lock (hands) is_ = hands.Contains(who);
            if (user != convener) say.Add("Only the convener lowers another participant's hand.");
            else if (who is null) say.Add($"I see no {shown} at the table.");
            else if (!is_) say.Add($"{shown}'s hand is already down.");
            else { await SetHand(who, false, " (by the convener)"); say.Add($"{shown}'s hand is down."); }
        }
        if (rq["Microphone"] is JsonValue mic)
        {
            var off = mic.GetValue<string>() == "Off"; if (off) muted.Add(user); else muted.Remove(user);
            ui["Microphone"] = mic.GetValue<string>();      // whether it is so is the page's to say: the Secretary does not see the device (N-108: "already on" was answered with it closed)
            say.Add(off ? "I am closing your microphone." : "I am opening your microphone.");
        }
        if (rq["View"] is JsonValue view) { ui["View"] = view.GetValue<string>(); say.Add("Done."); }
        if (rq["Screen"] is JsonValue sc)
        {
            if (sc.GetValue<string>() == "Stop") { ui["Screen"] = "Stop"; say.Add("Screen sharing stopped."); }
            else if (user != convener && !Sharer(user)) say.Add("You can share a screen when the convener lets you.");
            else { ui["Screen"] = sc.GetValue<string>() == "Edit" ? "Edit" : "Share"; say.Add("Choose what to share."); }      // the browser starts it
        }
        if (rq["CloseMeeting"] is JsonValue cm && cm.GetValue<bool>())
        {
            if (user != convener) say.Add("Only the convener can close the meeting.");
            else { closing.Add(user); say.Add("Do you want to close the meeting for everybody? Say \"Secretary, yes\" or \"Secretary, no\"."); }
        }
        if (rq["Confirm"] is not null && !say.Any())          // a yes or a no with no question before it: the request was not understood - no OK, so the participant says it again
        {
            if (calledByName) { await Reply(user, "", null, pref, null, pass: true); return; }      // 2026-12-17 "Anna, yes": a yes called by her name with no question of the meeting before it is for her, as the person's A-User
            await Reply(user, "Sorry, I did not catch a request. Please say it again.", null, pref); return;
        }
        if (rq["ReturnToMeeting"] is JsonValue back && back.GetValue<bool>()) { ui["Mode"] = "meeting"; say.Add("Back to the meeting."); }
        if (say.Count == 0) say.Add("Done.");
        await Reply(user, "OK. " + string.Join(" ", say), ui, pref);      // understood: the written answer begins with OK (not said aloud: the author, 2026-11-12); no OK, not understood
    }

    // The answer of the Secretary to one participant: a Message of its own, in a few words, spoken (and written too if the participant asked for it).
    // aloud: what she says by voice when the participant has her answers in writing only (the OK of a request she understood, 2026-11-12: the participant hears that it went through).
    // WHO IS MEANT BY A NAME AT THE TABLE (N-108, 2026-12-31: "let Mario share their screen" was answered "nobody called mario is seated in the meeting", MarioGuest sitting there): its User, the name its
    // person gave the User, or the beginning of its name when it is that of one participant only.
    private string? SeatedNamed(string name)
    {
        var bare = name.Trim().Replace(" ", "");
        var at = seatOf.Keys.Where(u => u != secId).ToList();
        bool Is(string? n) => string.Equals(n, bare, StringComparison.OrdinalIgnoreCase);
        if (at.FirstOrDefault(Is) is { } exact) return exact;
        if (at.Where(u => Is((string?)m.InfoOf(u)?["HUserName"])).ToList() is [var called]) return called;
        return bare.Length >= 3 && at.Where(u => u.StartsWith(bare, StringComparison.OrdinalIgnoreCase)).ToList() is [var one] ? one : null;
    }

    private async Task Reply(string user, string text, JsonObject? ui, Preference? pref = null, string? aloud = null, bool pass = false)
    {
        pref ??= preferences.TryGetValue(user, out var p0) ? p0 : preferences[user] = new Preference();
        var reply = new JsonObject { ["Say"] = text, ["Written"] = !pass, ["Do"] = ui ?? new JsonObject() };
        if (pass) reply["Pass"] = true;                                        // not a request of the meeting: the page gives the words to the A-User
        var spoken = pref.Voice ? text : aloud;
        if (spoken is not null && Synthesise is not null) { try { reply["Speech"] = Convert.ToBase64String(await Synthesise(spoken, "en")); } catch (Exception) { } }          // 16 kHz, 16 bits, mono
        // A WORLD KEPT FROM EARLIER MEETINGS HAS THEIR REPLIES (2026-12-17: after a restart the numbering began again at 1 and the new replies were refused: nobody answered). The first reply
        // is the first number still free - where a page loaded again starts to read.
        // (N-108: the first after the last there is, not the first that is missing: the old replies are discarded in their time)
        if (pref.Sequence == 0) pref.Sequence = m.Numbered($"Secretary-{user}-", 0).Last;
        await Say(secretary, $"Secretary-{user}-{++pref.Sequence}", user, reply.ToJsonString());
    }

    // The Secretary makes the summaries that were asked for. Slow (the language model, the voice), so it has its own pump: the seats and the minutes do not wait for it.
    public async Task PumpSummaryAsync()
    {
        await summaryOne.WaitAsync();
        try
        {
            while (true)
            {
                (string User, string ID, string Language, string Mode) r;
                lock (summaryAsked) { if (summaryAsked.Count == 0) break; r = summaryAsked.Dequeue(); }
                var answer = $"Summary-for-{r.ID}";
                if (!participants.Contains(r.User)) { await Say(secretary, answer, r.User, "refused: the summary is for the participants of the meeting"); continue; }
                int from; bool again; lock (summaryStarted) { from = summaryFrom.Remove(r.User, out var f) ? f : 0; again = forOneself.Remove(r.User); }                // asked by voice: from the moment of the request
                var said = minutes.Skip(from).Where(line => !line.StartsWith(Meeting.BuildingServiceName + ": ", StringComparison.Ordinal)).ToList();         // the hands are not what was said
                if (Summarise is null) { await Say(secretary, answer, r.User, "refused: this meeting has no summary service"); continue; }
                if (said.Count == 0) { await Say(secretary, answer, r.User, "nothing has been said yet"); continue; }
                try
                {
                    var english = await Condensed(said);
                    var language = r.Language.ToLowerInvariant();
                    lock (summaryLang) summaryLang[r.User] = language;
                    var done = new Dictionary<string, string> { ["en"] = english };
                    async Task<string> In(string lang) { if (done.TryGetValue(lang, out var had)) return had; var t = Translate is null ? english : await Translate(english, lang); done[lang] = t; return t; }
                    var text = await In(language);
                    var reply = new JsonObject { ["Language"] = text == english ? "en" : language, ["Mode"] = r.Mode, ["Summary"] = SummaryOf($"{r.ID}-en", english) };
                    if (text != english) reply["TranslatedSummary"] = SummaryOf($"{r.ID}-{language}", text);
                    if (r.Mode == "spoken" && Synthesise is not null) reply["Speech"] = Convert.ToBase64String(await Synthesise(text, language));          // 16 kHz, 16 bits, mono
                    await Say(secretary, answer, r.User, reply.ToJsonString());
                    if (again) continue;                                            // the summary they have been shown already, for who asked
                    lock (summaryStarted) shownFrom = from;
                    // and the others: the participants are all sent it, written, in the language of each
                    foreach (var other in participants.Where(u => u != r.User && u != secId).ToList())
                    {
                        string lang; lock (summaryLang) lang = summaryLang.GetValueOrDefault(other, "en");
                        var t = await In(lang);
                        var push = new JsonObject { ["Version"] = r.ID, ["AskedBy"] = r.User, ["Language"] = t == english ? "en" : lang, ["Mode"] = "written", ["Summary"] = SummaryOf($"{r.ID}-en", english) };
                        if (t != english) push["TranslatedSummary"] = SummaryOf($"{r.ID}-{lang}", t);
                        await Say(secretary, $"Summary-Latest-{other}", other, push.ToJsonString());
                    }
                }
                catch (Exception e) { await Say(secretary, answer, r.User, "failed: " + e.Message); }
            }
        }
        finally { summaryOne.Release(); }
    }

    // A Summary (MMC-SUM-V2.5): its text in SummaryData.
    private static JsonObject SummaryOf(string id, string text) => new()
    {
        ["Header"] = "MMC-SUM-V2.5", ["MInstanceID"] = "MI1", ["SummaryID"] = id,
        ["SummaryData"] = new JsonArray(new JsonObject { ["Data"] = text })
    };

    // The minutes in pieces of a size the language model takes, each summarised, then the pieces summarised, until one is left.
    // The same lines are summarised once: the summary read again is the one that was shown.
    private (string Lines, string Summary)? condensed;
    private async Task<string> Condensed(List<string> lines)
    {
        var all = string.Join("\n", lines);
        if (condensed is { } had && had.Lines == all) return had.Summary;
        var summary = await CondensedNow(lines);
        condensed = (all, summary);
        return summary;
    }
    private async Task<string> CondensedNow(List<string> lines)
    {
        var pieces = Pieces(lines);
        while (true)
        {
            var summaries = new List<string>();
            foreach (var piece in pieces) summaries.Add((await Summarise!(piece)).Trim());
            if (summaries.Count == 1) return summaries[0];
            var next = Pieces(summaries);
            if (next.Count >= summaries.Count) { var all = string.Join("\n", summaries); next = [all[..Math.Min(PieceChars, all.Length)] + "\n"]; }      // it does not get shorter: what fits is taken
            pieces = next;
        }
    }

    private static List<string> Pieces(List<string> lines)
    {
        var pieces = new List<string>(); var current = new System.Text.StringBuilder();
        foreach (var line in lines)
        {
            if (current.Length > 0 && current.Length + line.Length > PieceChars) { pieces.Add(current.ToString()); current.Clear(); }
            current.Append(line).Append('\n');
        }
        if (current.Length > 0) pieces.Add(current.ToString());
        return pieces;
    }

    // The minutes belong to the room: the Secretary hands them to MPAI, and gives a copy to each participant - an Item of its own for each, so that a
    // participant who is taken out of the meeting keeps what it had and is given no more.
    private async Task Publish(string? only = null)
    {
        var text = string.Join("\n", minutes);
        if (only is null) await Say(secretary, Meeting.Minutes, Meeting.BuildingService, text);
        foreach (var u in only is null ? participants.ToList() : [only]) await Say(secretary, $"{Meeting.Minutes}-for-{u}", u, text);
    }

    // The doors of the building are Rights MPAI gives a User when it invites it, and takes back when it takes the User out (the world of the MMM).
    private async Task Doors(string user, bool grant)
    {
        if (!Meeting.DoorsNeedRights) return;
        var with = new List<JsonNode>();
        foreach (var door in Meeting.Doors)
        {
            with.Add(World.DoorPA(user, door));
            var right = Uc2.Rights($"Door-{(grant ? "Right" : "Revoke")}-{user}-{door}", grant ? "May" : "May Not", "Granted", World.DoorID(user, door));
            with.Add(grant ? Meant(right) : right);
        }
        await building.PerformAsync("Rights Change", Uc2.C(user, with: with.ToArray()));
    }

    // THE RIGHTS A USER HOLDS BY STANDING come from the Model Rules (ModelRules.cs): those of the public places, of the Level of its Account - the H-User and the A-User
    // alike, each its own - and of its home. They do not end with a meeting; they are the Account's.
    private readonly Dictionary<string, string> levelGiven = new(StringComparer.Ordinal);
    private Task LevelRightsAsync(string user)
    {
        if (!Meeting.DoorsNeedRights || Meeting.Rules is not { } rules || m.AccountLevelOf(user) is not { } level) return Task.CompletedTask;
        if (!m.IsAUser(user) && Meeting.Home.Length > 0) m.AssignHome(user);      // every H-User is given its home: the Chair the Apartment, everybody else a Villa (2026-12-16)
        var home = m.IsAUser(user) ? null : m.HomeIdOf(user);                     // an A-User holds what its H-User holds: the home's Rights are the H-User's
        var key = $"{level}|{home}";
        if (levelGiven.TryGetValue(user, out var had) && had == key) return Task.CompletedTask;
        levelGiven[user] = key;
        m.SetStanding(user, ModelRules.FilesFor(level, home is not null).SelectMany(f => rules.RightsFor(f, user, home)));
        return Task.CompletedTask;
    }

    private async Task Invite(string user)
    {
        invited.Add(user);
        await Say(building, $"Invitation-{user}", user, $"invitation;room={Meeting.Room};from={convener}");
    }

    // The convener takes a User out of the meeting: MPAI withdraws its right to a seat (the Rights of Use Case 2: May Not prevails) and tells the Secretary.
    private async Task Revoke(string user)
    {
        invited.Remove(user);
        await Doors(user, false);
        // THE RIGHT TO SHARE A SCREEN ENDS FOR WHOEVER HAS IT (2027-01-01: withdrawn from the convener only, a guest who had been let share went on seeing the room, and stayed in it after the meeting was
        // closed, heard). Withdrawn from everybody: who had it is not known after a restart.
        lock (sharers) sharers.Remove(user);
        await building.PerformAsync("Rights Change", Uc2.C(user, with: [Meeting.SharePA(user), Uc2.Rights($"Share-Revoke-{user}", "May Not", "Granted", Meeting.ShareID(user))]));
        if (personaOf.TryGetValue(user, out var persona) && seatOf.TryGetValue(user, out var seatId))
            await building.PerformAsync("Rights Change", Uc2.C(user, with: [Meeting.SitPA(persona, seatId), Uc2.Rights($"Seat-Revoke-{persona}", "May Not", "Granted", Meeting.SitID(persona, seatId)),
                                                                       Meeting.SpeakPA(user, seatId), Uc2.Rights($"Speak-Revoke-{user}", "May Not", "Granted", Meeting.SpeakID(user, seatId))]));
        await Say(building, $"Left-{user}-{++sequence}", secId, $"left;user={user}");
    }

    // MPAI gives a User the right to move its Persona to a free seat, and tells it which. A User that has a seat is told it again.
    private async Task Seat(string user, string persona, string replyId)
    {
        if (!seatOf.TryGetValue(user, out var seatId))
        {
            // A PERSONA LEFT IN A CHAIR (2026-12-03: after a restart two Personae were put on one chair): the M-Instance goes on with the Personae where they were. The User's own
            // chair is its again; a chair somebody sits on is not given away; one kept by somebody not invited to this meeting is freed, the Persona going out to the atrium.
            var sitting = m.PersonaeAt(Meeting.Seats.Select(s => s.ID));
            seatId = sitting.FirstOrDefault(p => p.Holder == user && !seatOf.ContainsValue(p.At)).At;
            seatId ??= Meeting.InOrderFor(user, Meeting.Seats.Where(s => !seatOf.ContainsValue(s.ID) && sitting.All(p => p.At != s.ID))).FirstOrDefault().ID;
            if (seatId is null)
            {
                var left = sitting.FirstOrDefault(p => !seatOf.ContainsValue(p.At) && p.Holder != secId && !IsInvited(p.Holder));
                if (left.At is not null) { foreach (var p in sitting.Where(p => p.At == left.At)) m.MoveOut(p.Persona, "Atrium"); seatId = left.At; }
            }
            if (seatId is null && admitted.Contains(user)) seatId = Meeting.AddSeat(m, m.PersonaeAt(Meeting.AllSeats.Select(s => s.ID)).Where(p => p.Holder != user).Select(p => p.At));      // one nobody else sits on (also one added before a restart)
            if (seatId is null) { await Say(building, replyId, user, "full"); Note(user, "no free seat"); return; }
            seatOf[user] = seatId;
        }
        Note(user, $"seat {seatId}");
        var pa = Meeting.SitPA(persona, seatId);   // the Persona the User brings: the right is for it (a User moves only Personae it owns, whatever it is told)
        // ...and the right to place what it says at that seat.
        await building.PerformAsync("Rights Change", Uc2.C(user, with: [pa, Meant(Uc2.Rights($"Seat-Right-{persona}", "May", "Granted", Meeting.SitID(persona, seatId))),
                                                                   Meeting.SpeakPA(user, seatId), Meant(Uc2.Rights($"Speak-Right-{user}", "May", "Granted", Meeting.SpeakID(user, seatId)))]));
        if (user == convener)            // the convener's: to share a screen in the room (the others see it)
            await building.PerformAsync("Rights Change", Uc2.C(user, with: [Meeting.SharePA(user), Meant(Uc2.Rights($"Share-Right-{user}", "May", "Granted", Meeting.ShareID(user)))]));
        await Doors(user, true);         // in the world of the MMM: and the right to go through the doors of the building to it
        await Say(building, replyId, user, Meeting.SeatText(Meeting.Seats.First(s => s.ID == seatId), persona, user == convener) + (recognize is null ? ";speech=0" : "") + (secId == Meeting.Secretary ? "" : ";secretary=" + secId));      // no speech recognition: the page writes to the Secretary
    }

    // The Secretary moves its Persona to the seat it was given.
    private async Task Sit(Dictionary<string, string> seat)
    {
        var yaw = double.Parse(seat["yaw"], CultureInfo.InvariantCulture);
        var pa = Meeting.SitPA(secPersona, seat["seat"]);
        // where an A-User that is the Secretary stands is asked of MMM Item PoV, in its own name (N-105); where nobody keeps places it starts from the Square
        var standing = secId == Meeting.Secretary || m.TokenOf(Spatial.Access) is null ? null : (string?)(await SpatialServices.AskForAsync(secretary, "pov " + secPersona))?["In"];
        await secretary.PerformAsync("MM-Move", Uc2.C(secPersona, from: standing ?? "MVS", to: seat["seat"],
            with: [SeatedAt($"SA-Secretary-Seat", yaw), pa, Uc2.Rights($"Seat-Move-{secPersona}", "May", "Acquired", Meeting.SitID(secPersona, seat["seat"]))]));
    }

    // The Spatial Attitude of a Persona at its seat: at the seat's centre, looking at the table's.
    public static JsonObject SeatedAt(string id, double yaw, double x = 0, double y = 0)
    {
        var sa = Uc2.SpatialAttitude(id, x, y);
        var a = Math.IEEERemainder(yaw, 360);                 // the range of OSD Orientation V1.5: (-180, 180]
        sa["Orientation"]!["Orientation"] = new JsonArray(a <= -180 ? a + 360 : a, 0.0, 0.0);
        return sa;
    }
}
