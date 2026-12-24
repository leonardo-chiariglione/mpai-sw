using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Mpai.Mmm.Client;

// A PROCESS ON THE MMM-API: it performs Process Actions in its own name, with the
// token the M-Instance gave it, each Request with a new Idempotency-Key unless the
// caller retries one; and it reads the Items it may read.
public sealed class MmmClient(HttpClient http, string processId, string? token = null)
{
    public string ProcessID { get; } = processId;
    public string? Token { get; set; } = token;
    public Uri? Server => http.BaseAddress;

    private static readonly Dictionary<string, string> PathOf =
        Api.Paths.ToDictionary(p => p.Value, p => p.Key);

    public sealed record Result(int Http, ProcessActionResponse Response, IReadOnlyDictionary<string, string> Tokens);

    public async Task<Result> PerformAsync(string action, Complements complements, string? idempotencyKey = null)
    {
        var rq = new ProcessActionRequest { SourceProcessID = ProcessID, Action = action, Complements = NewIdentifiers(complements) };
        using var msg = new HttpRequestMessage(HttpMethod.Post, $"/api/v3.0/{PathOf[action]}")
        {
            Content = JsonContent.Create(rq, options: Wire.Json)
        };
        msg.Headers.Add("Idempotency-Key", idempotencyKey ?? Guid.NewGuid().ToString("N"));
        if (Token is not null) msg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", Token);
        using var rs = await http.SendAsync(msg);
        var body = await rs.Content.ReadFromJsonAsync<ProcessActionResponse>(Wire.Json) ?? new ProcessActionResponse();
        var tokens = rs.Headers.TryGetValues("MMM-Tokens", out var t)
            ? string.Join(",", t).Split(',').Select(p => p.Split('=', 2)).Where(p => p.Length == 2).ToDictionary(p => Uri.UnescapeDataString(p[0]), p => p[1])
            : new Dictionary<string, string>();
        return new Result((int)rs.StatusCode, body, tokens);
    }

    // AN IDENTIFIER IS USED ONCE (2026-12-24): each Right and each Process Action a Request carries is sent with a new one - its name and a UUID - and the Rights of the Request
    // that name those Process Actions name them by it. The caller's Items are not changed.
    private static Complements NewIdentifiers(Complements c)
    {
        if (c.With is not { Count: > 0 }) return c;
        var copy = JsonSerializer.Deserialize<Complements>(JsonSerializer.Serialize(c, Wire.Json), Wire.Json)!;
        var items = copy.With!.OfType<JsonObject>().ToList();
        var renamed = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var i in items)
            foreach (var key in i.Select(p => p.Key).Where(k => k.EndsWith("PAID", StringComparison.Ordinal) || k == "RightsID").ToList())
                if (i[key] is JsonValue v && v.TryGetValue<string>(out var old))
                {
                    var id = $"{old}-{Guid.NewGuid():N}";
                    if (key != "RightsID") renamed[old] = id;
                    i[key] = id;
                }
        foreach (var line in items.SelectMany(i => i["RightsData"] as JsonArray ?? []).SelectMany(e => e?["PAIDOrPA"] as JsonArray ?? []).OfType<JsonObject>())
            if (line["ProcessAction"] is null && line["ProcessActionID"]?.GetValue<string>() is { } named && renamed.TryGetValue(named, out var now))
                line["ProcessActionID"] = now;
        return copy;
    }

    // The Messages that reached this Process, and who sent each (an extension of the MMM-API of this M-Instance, not of MMM-TEC V3.0).
    public async Task<IReadOnlyList<(string ID, string From)>> InboxAsync()
    {
        using var msg = new HttpRequestMessage(HttpMethod.Get, $"/api/v3.0/processes/{Uri.EscapeDataString(ProcessID)}/inbox");
        if (Token is not null) msg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", Token);
        using var rs = await http.SendAsync(msg);
        if (!rs.IsSuccessStatusCode) return [];
        return (JsonNode.Parse(await rs.Content.ReadAsStringAsync()) as JsonArray ?? [])
            .Select(i => (i!["itemID"]!.GetValue<string>(), i["from"]!.GetValue<string>())).ToList();
    }

    // An Item, as the M-Instance lets this Process read it; the HTTP status otherwise.
    public async Task<(int Http, JsonObject? Item)> ReadAsync(string itemId)
    {
        using var msg = new HttpRequestMessage(HttpMethod.Get, $"/api/v3.0/items/{Uri.EscapeDataString(itemId)}");
        if (Token is not null) msg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", Token);
        using var rs = await http.SendAsync(msg);
        return ((int)rs.StatusCode, rs.IsSuccessStatusCode ? JsonNode.Parse(await rs.Content.ReadAsStringAsync()) as JsonObject : null);
    }
}
