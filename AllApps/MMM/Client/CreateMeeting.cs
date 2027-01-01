// CREATEMEETING (2026-12-10, the user: "CreateMeeting is a Process, and Officers and Chairs have Right to call that Process"): a Process of the M-Instance that a User calls with a Message
// ("Leo, create an MMM meeting"). It refuses who has no Right - only an Officer and the MMM Chair have it -, answers "form" to who has it, and, given the title, the guests and the hours,
// invites the guests into the meeting of the running world and, if asked, emails them the invitation in the name of the caller's H-User (the name its human gave it at registration: Leo, not an
// A-User's: 2026-12-16, the user), replies going to its human.
using System.Text.Json.Nodes;
using Mpai.Mmm;

namespace Mpai.Mmm.Client;

// send: (to, subject, body, reply to) - the mailbox of the Service; null: there is none, and no email is sent. address: where a guest enters.
// allow: where the invited emails are added to the list of the people Thalia lets in (2026-12-16: an invitation is the Chair's approval, so a guest not on the list enters at once after the
// code sent to the guest's email); null: there is no such list on this machine.
public sealed class CreateMeetingProcess(HttpClient http, MInstance m, MeetingServices meeting, string registry, Action<string, string, string, string?>? send = null, string address = "", Action<IEnumerable<string>>? allow = null)
{
    public const string ID = "CreateMeeting";
    private MmmClient? process;
    private readonly HashSet<string> seen = [];

    public void Start()
    {
        process = new MmmClient(http, ID, m.AddService(ID));
        foreach (var (id, _) in m.InboxWithSenders(ID)) seen.Add(id);          // what was asked of an earlier run is not done again
    }

    // an A-User may create it for the human it serves, when that human may AND has given it the Right to send to CreateMeeting (the request gives it) (2026-12-17: "Anna, send an MMM meeting notice")
    // EVERYBODY REGISTERED MAY CREATE A MEETING (2026-12-30): the MMM Chair's lasts as long as the Chair says, anybody else's at most 15 minutes.
    private bool MayCreate(string user) => !m.IsAUser(user) || m.MayDo(user, "MM-Send", null, ID) && m.HumanProcessOf(user) is not null;
    public const double OthersHours = 0.25;
    private string Owner(string user) => m.IsAUser(user) && m.HumanProcessOf(user) is { } human ? human : user;
    private bool IsChair(string user) => m.AccountLevelOf(Owner(user)) == MInstance.Manager || m.ManagerEmail is { Length: > 0 } chair && string.Equals(m.EmailOf(Owner(user))?.Trim(), chair.Trim(), StringComparison.OrdinalIgnoreCase);
    // the one meeting room: why this User cannot have it now - null: it can. The Chair is never kept out: a meeting of somebody else gives way to the Chair's.
    private string? Taken(string user) => meeting.Created && !meeting.Ended && meeting.CreatedBy != Owner(user) && !IsChair(user)
        ? "refused: the meeting room is taken by another meeting" + (meeting.EndsAt is { } until ? $" until {until.ToUniversalTime():HH:mm} UTC." : ".") : null;

    public async Task PumpAsync()
    {
        foreach (var (id, from) in m.InboxWithSenders(ID))
        {
            if (!seen.Add(id)) continue;
            var text = Taxis.TextOf(m.Get(id)?.Body).Trim();
            if (!text.StartsWith("create;", StringComparison.Ordinal)) continue;
            string answer;
            if (!MayCreate(from)) answer = "refused: your human has not asked for a meeting.";
            else if (Taken(from) is { } taken) answer = taken;
            else if (text == "create;ask") answer = IsChair(from) ? "form" : "form;minutes=" + (int)(OthersHours * 60);
            else answer = await Task.Run(() => Create(from, text[7..]));
            var reply = ID + "-reply-" + id;
            await process!.PerformAsync("MM-Send", Uc2.C(reply, to: from, with: [Taxis.Message(reply, answer)]));
            Console.WriteLine($"CreateMeeting, asked by {from}: {answer}");
        }
    }

    private string Create(string from, string json)
    {
        JsonObject? given;
        // An A-User asks in words it can carry in a Workflow: guests=...;start=...;hours=...;secretary=...;title=... (a form of its own, with no quotes), a User's page asks with JSON.
        if (!json.TrimStart().StartsWith('{'))
        {
            given = new JsonObject { ["Mail"] = "send" };
            foreach (var pair in json.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                if (pair.IndexOf('=') is var eq and > 0 && pair[(eq + 1)..].Trim() is { Length: > 0 } value) given[char.ToUpperInvariant(pair[0]) + pair[1..eq]] = value;
        }
        else
        try { given = JsonNode.Parse(json) as JsonObject; } catch (System.Text.Json.JsonException) { given = null; }
        if (given is null) return "The request could not be read.";
        var emails = new List<string>(); var unknown = new List<string>();
        JsonArray people;
        try { people = JsonNode.Parse(File.ReadAllText(registry)) as JsonArray ?? new JsonArray(); } catch (Exception) { people = new JsonArray(); }
        foreach (var guest in ((string?)given["Guests"] ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            if (guest.Contains('@')) emails.Add(guest);
            else if (people.OfType<JsonObject>().FirstOrDefault(p => string.Equals((string?)p["Name"], guest, StringComparison.OrdinalIgnoreCase)) is { } p && (string?)p["Email"] is { Length: > 0 } email) emails.Add(email);
            else unknown.Add(guest);
        if (emails.Count == 0) return "No guest was named: the meeting was not created.";
        // THE SECRETARY (2026-12-17, the user: "an A-User of the Chair"): one of the caller's A-Users, chosen in the form; with none given the room's own Secretary stays
        var secretary = ((string?)given["Secretary"] ?? "").Trim();
        // "me", or a first name, is one of the caller's A-Users: the caller itself when it is an A-User ("you will serve as secretary" is said to Anna)
        var mine = m.AUsersOf(m.HumanOf(from) ?? from);
        if (secretary.Length > 0 && !mine.Contains(secretary))
            secretary = secretary.ToLowerInvariant() is "me" or "myself" or "i" ? (m.IsAUser(from) ? from : "") : mine.FirstOrDefault(a => a.StartsWith(secretary + "-", StringComparison.OrdinalIgnoreCase)) ?? secretary;
        if (secretary.Length > 0 && !m.AUsersOf(m.HumanOf(from) ?? from).Contains(secretary)) return $"{secretary} is not one of your A-Users: the meeting was not created.";
        var chair = IsChair(from);
        if (chair && meeting.Created && !meeting.Ended && !meeting.CreatedByChair) meeting.CloseAsync().GetAwaiter().GetResult();     // somebody else's gives way
        if (meeting.Ended) meeting.NewMeetingAsync().GetAwaiter().GetResult();      // the last one was closed: this is a new one
        if (!meeting.Created) meeting.ForgetShown();
        // who creates it is in it, invited like the guests (no email to oneself)
        meeting.InviteLater(m.EmailOf(Owner(from)) is { Length: > 0 } own ? emails.Append(own) : emails);
        try { allow?.Invoke(emails); } catch (Exception e) { Console.WriteLine($"CreateMeeting: the invited emails could not be added to the list of Thalia ({e.Message})"); }
        // THE TIME IT STARTS (2026-12-16): given in UTC (the form sends it so); none, or already past: now. Before it an invited guest waits to be seated.
        // MORE PEOPLE FOR A MEETING THAT IS OPEN (2026-12-16, the user: "after the meeting starts I could invite more people"): while the meeting this Process made is not over, a second call only invites
        // the new guests to it; its title and its start time stay.
        var now = DateTimeOffset.UtcNow;
        var running = meeting.Created && !meeting.Ended;
        var title = ((string?)given["Title"] ?? "").Trim();
        DateTimeOffset start;
        if (running) { start = meeting.StartsAt ?? now; title = meeting.Title ?? ""; }          // its title stays, whatever the form says
        else
        {
            start = DateTimeOffset.TryParse((string?)given["Start"], System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.AssumeUniversal, out var asked) && asked > now.AddMinutes(1) ? asked.ToUniversalTime() : now;
            meeting.StartsAt = start > now ? start : null; meeting.Created = true; meeting.Title = title;
            meeting.CreatedFor(Owner(from), chair);
            // HOW LONG IT LASTS (2026-12-17, "for one hour"): from its start; its Rights end with it
            var said0 = double.TryParse((string?)given["Hours"], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var hours) && hours > 0;
            if (!chair) meeting.EndsAt = start.AddHours(said0 ? Math.Min(hours, OthersHours) : OthersHours);
            else if (said0 && hours <= 12) meeting.EndsAt = start.AddHours(hours);
            // the Secretary comes now: the convener's A-User - or, with none chosen, the room's own
            if (secretary.Length > 0 && meeting.UseSecretaryAsync(secretary).GetAwaiter().GetResult() is { } why) { Console.WriteLine($"CreateMeeting: {why}"); secretary = ""; }
            if (secretary.Length == 0 && meeting.SecretaryOnCreation) meeting.JoinOwnSecretaryAsync().GetAwaiter().GetResult();
        }
        var when = start > now ? $"starts {start:yyyy-MM-dd HH:mm} UTC" : "open now";
        if (!chair && !running) when += $"; it lasts {(int)Math.Round((meeting.EndsAt!.Value - start).TotalMinutes)} minutes";
        if (secretary.Length > 0 && !running) when += $"; {secretary} is the Secretary";
        var made = running
            ? $"The meeting{(title.Length > 0 ? $" \"{title}\"" : "")} is under way, {when}: {emails.Count} more invited{(unknown.Count > 0 ? $"; not known: {string.Join(", ", unknown)}" : "")}."
            : $"The meeting{(title.Length > 0 ? $" \"{title}\"" : "")} is created, {when}: {emails.Count} invited{(unknown.Count > 0 ? $"; not known: {string.Join(", ", unknown)}" : "")}.";
        if ((string?)given["Mail"] != "send") return made + " No email was asked for.";
        if (send is null) return made + " No email is sent: there is no mailbox on this machine.";
        var user = ((string?)given["User"] ?? "") is { Length: > 0 } u ? u : m.HumanProcessOf(from) is { } hu ? (string?)m.InfoOf(hu)?["HUserName"] ?? from : from;
        var subject = title.Length > 0 ? $"MMM meeting: {title}" : "Invitation to an MMM meeting";
        var message = ((string?)given["Message"] ?? "").Trim() is { Length: > 0 } said ? said.ReplaceLineEndings("\r\n") + "\r\n\r\n" : "";
        var failed = new List<string>();
        foreach (var to in emails)
        {
            var body = $"Hello,\r\n\r\nI am {user}, the H-User of {from} in the MPAI Metaverse Model, and I invite you to a meeting{(title.Length > 0 ? $" on \"{title}\"" : "")} in the MPAI building, {(start > now ? $"starting at {start:yyyy-MM-dd HH:mm} UTC" : "open now")}.\r\n\r\n" + message +
                       // HOW TO COME IN, step by step (2026-12-29: "register or sign in" told somebody new nothing)
                       $"HOW TO COME IN\r\n\r\n" +
                       $"1. Open {address}\r\n" +
                       $"2. If you have a Thalia account with this email address ({to}), sign in. If you do not, press \"I have no account\", give this email address and a password of at least 8 characters, and press Register. " +
                       "A six-digit code is sent to you: type it within 15 minutes and press \"Make my account\".\r\n" +
                       "3. Choose Metaverse, then \"MMM meeting\", and press Start.\r\n" +
                       "4. The first time, give your first name, last name and organisation.\r\n" +
                       "5. In the MMM, the first time, choose your role and your avatar. Visitor is the quickest. A Participant is also offered two A-Users (assistants), which can be left for later. Both roles sit in the meeting.\r\n\r\n" +
                       $"You are invited, so no further approval is needed.\r\n\r\nA reply to this email reaches {from}.\r\n";
            try { send(to, subject, body, m.EmailOf(from)); } catch (Exception e) { failed.Add($"{to} ({e.Message})"); }
        }
        return made + $" {user} sent {emails.Count - failed.Count} invitation{(emails.Count - failed.Count == 1 ? "" : "s")}{(failed.Count > 0 ? $"; not sent to {string.Join(", ", failed)}" : "")}.";
    }
}
