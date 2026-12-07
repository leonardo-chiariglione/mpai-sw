using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Mpai.Mmm.Server;

// "THALIA, INVITE GÉRARD AND PANOS TO AN MMM MEETING TODAY AT 16 UTC" (2026-12-07). Thalia finds the people in the members' list (first name, last name, company, email - a file of
// this machine, never in the repository) and the time asked, and says what she understood. NOTHING IS SENT AND NO MEETING IS MADE: the step that does it is not connected yet.
public static class ThaliaInvites
{
    public sealed record Member(string First, string Last, string Company, string Email);
    public sealed record Draft(IReadOnlyList<Member> People, IReadOnlyList<string> Unknown, DateTimeOffset? WhenUtc);

    // Letters without their accents, in small: speech recognition and typing write Gerard for Gérard.
    private static string Plain(string s) => new string(s.Normalize(NormalizationForm.FormD).Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark).ToArray()).ToLowerInvariant();

    public static IReadOnlyList<Member> Members(string file) =>
        !File.Exists(file) ? [] : (JsonNode.Parse(File.ReadAllText(file)) as JsonArray ?? []).OfType<JsonObject>()
            .Select(p => new Member((string?)p["FirstName"] ?? (string?)p["Name"] ?? "", (string?)p["LastName"] ?? "", (string?)p["Company"] ?? "", (string?)p["Email"] ?? ""))
            .Where(p => p.First.Length > 0).ToList();

    public static Draft Read(string said, IReadOnlyList<Member> members, DateTimeOffset now)
    {
        var text = Plain(said);
        var asked = Regex.Match(text, @"\binvite\b(.*?)(?:\bto\b|$)").Groups[1].Value;
        var people = new List<Member>(); var unknown = new List<string>();
        foreach (var name in Regex.Split(asked, @",|\band\b|&").Select(n => n.Trim()).Where(n => n.Length > 0))
        {
            var found = members.Where(m => Plain($"{m.First} {m.Last}") == name).ToList();
            if (found.Count == 0) found = members.Where(m => Plain(m.First) == name || Plain(m.Last) == name).ToList();
            if (found.Count == 1) people.Add(found[0]); else unknown.Add(name);
        }
        DateTimeOffset? when = null;
        var time = Regex.Match(text, @"\bat (\d{1,2})(?:[:.h](\d{2}))?\s*(?:utc|gmt)\b");
        if (time.Success && int.Parse(time.Groups[1].Value) < 24)
        {
            var day = now.UtcDateTime.Date.AddDays(Regex.IsMatch(text, @"\btomorrow\b") ? 1 : 0);
            when = new DateTimeOffset(day.AddHours(int.Parse(time.Groups[1].Value)).AddMinutes(time.Groups[2].Success ? int.Parse(time.Groups[2].Value) : 0), TimeSpan.Zero);
        }
        return new Draft(people, unknown, when);
    }

    // What Thalia says back.
    public static string Words(Draft d)
    {
        if (d.People.Count == 0) return "I did not find whom to invite in the members' list" + (d.Unknown.Count > 0 ? $": {string.Join(", ", d.Unknown)}." : ".");
        var who = string.Join(" and ", d.People.Select(p => $"{p.First} {p.Last}".Trim() + (p.Company.Length > 0 ? $" of {p.Company}" : "") + (p.Email.Length == 0 ? " (no email address)" : "")));
        var when = d.WhenUtc is { } w ? w.ToString("dddd d MMMM 'at' HH:mm 'UTC'", CultureInfo.InvariantCulture) : "a time you have not told me (say for example: today at 16 UTC)";
        var missing = d.Unknown.Count > 0 ? $" I do not know who {string.Join(" and ", d.Unknown)} is." : "";
        return $"I would invite {who} to an MMM meeting on {when}.{missing} I cannot send invitations yet: nothing has been sent.";
    }
}
