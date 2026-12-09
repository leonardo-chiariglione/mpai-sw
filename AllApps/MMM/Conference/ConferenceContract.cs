using System.Text.Json.Nodes;

namespace Mpai.Mmm.Conference;

// THE CONTRACT OF THE CONFERENCE COMPONENT (2026-12-09). One request, one answer, four calls - the same in every profile of Thalia. The request is described by
// conference-request.schema.json beside this file; the answer keeps the names the desktop Thalia has always given ("State", "Phase", "ChairEmail", "Until", "Address", "Invited", "Mails")
// so that what reads it today (the MAS Service's relay, the launcher) reads it unchanged.

// The kinds of meeting. MMM: the MMM world's meeting room. ABV: the Avatar-Based conference (not built here yet: it will take the same list of members and the same invitation).
public static class ConferenceKinds { public const string Mmm = "mmm", Abv = "abv"; }

public sealed record ConferenceRequest
{
    public string Kind { get; init; } = ConferenceKinds.Mmm;
    // THE CHAIR is the person who calls the meeting: the host puts here the email and name of the person it has signed in - never what the request says.
    public string ChairEmail { get; init; } = "";
    public string ChairName { get; init; } = "";
    public string Title { get; init; } = "";                              // in the invitations
    public IReadOnlyList<string> Guests { get; init; } = [];               // names in the registry (AllApps\MMM\Registry\people.json) or emails
    public double? Hours { get; init; }                                    // how long, from now (0.5 to 24)
    public string Via { get; init; } = "tailscale";                        // how the guests reach it: direct | tailscale | cloudflare
    public string Secretary { get; init; } = "spoken";                     // spoken | written
    public string Mail { get; init; } = "send";                            // the invitations: send (by the machine's Outlook) | file (composed, the host sends them) | none

    public static ConferenceRequest FromJson(JsonObject given)
    {
        string S(string n) => ((string?)given[n] ?? "").Trim();
        var guests = given["Guests"] switch
        {
            JsonArray a => a.Select(x => ((string?)x ?? "").Trim()).Where(x => x.Length > 0).ToList(),
            _ => S("Guests").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList()
        };
        double? hours = double.TryParse(S("Hours"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var h) ? h : null;
        return new ConferenceRequest
        {
            Kind = S("Kind") is { Length: > 0 } k ? k.ToLowerInvariant() : ConferenceKinds.Mmm,
            ChairEmail = S("ChairEmail"), ChairName = S("ChairName"), Title = S("Title"), Guests = guests, Hours = hours,
            Via = S("Via") is { Length: > 0 } v ? v.ToLowerInvariant() : "tailscale",
            Secretary = S("Secretary") is { Length: > 0 } s ? s.ToLowerInvariant() : S("Mode") == "written" ? "written" : "spoken",
            Mail = S("Mail") is { Length: > 0 } m ? m.ToLowerInvariant() : "send"
        };
    }
}

public static class ConferenceStates { public const string None = "none", Starting = "starting", Running = "running", Failed = "failed", Ended = "ended"; }

public sealed record ConferenceInfo
{
    public string Id { get; init; } = "";
    public string State { get; init; } = ConferenceStates.None;
    public string? Phase { get; init; }
    public string Kind { get; init; } = ConferenceKinds.Mmm;
    public string? Title { get; init; }
    public string? ChairName { get; init; }
    public string? ChairEmail { get; init; }
    public string? Until { get; init; }                                   // when it ends, in UTC ("21:30 UTC")
    public string? Address { get; init; }                                 // where the guests go
    public JsonNode? Invited { get; init; }
    public JsonNode? Mails { get; init; }                                 // the invitations composed (to, subject, text), when the host is to send them
    public bool Outside { get; init; }                                    // started outside the component (MMM meeting.bat)

    public bool Open => State is ConferenceStates.Starting or ConferenceStates.Running;

    public JsonObject ToJson(bool withMails)
    {
        var o = new JsonObject { ["Id"] = Id, ["State"] = State, ["Phase"] = Phase, ["Kind"] = Kind };
        if (Open)
        {
            o["Title"] = Title; o["ChairName"] = ChairName; o["ChairEmail"] = ChairEmail; o["Until"] = Until; o["Address"] = Address;
            o["Invited"] = Invited?.DeepClone(); o["Outside"] = Outside;
            if (withMails && State == ConferenceStates.Running && Mails is not null) o["Mails"] = Mails.DeepClone();
        }
        return o;
    }
}

public sealed record StartResult(bool Ok, string Id, string Message, int Status);       // Status: 200 made, 400 the request is wrong, 409 one runs, 500 it could not be started
public sealed record StopResult(bool Ok, string Message, int Status);                   // 200 ended, 403 not its chair, 404 no such conference

public interface IConferenceService
{
    // Create the conference; the answer comes at once (the world takes a while to come up: follow it with StatusAsync).
    Task<StartResult> StartAsync(ConferenceRequest request, CancellationToken stopping = default);
    // The conferences the caller convened (everybody's when chairEmail is null).
    Task<IReadOnlyList<ConferenceInfo>> ListAsync(string? chairEmail = null);
    Task<ConferenceInfo?> StatusAsync(string id);
    // End it; only its chair can.
    Task<StopResult> StopAsync(string id, string chairEmail);
}
