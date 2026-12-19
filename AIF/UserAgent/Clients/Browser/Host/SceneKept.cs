// THE SOUNDS OF A SCENE STAY ON THIS MACHINE (THL Web, ASM, 2026-12-05). The Audio Scene Descriptors the Module gives carry the audio of every sound. Sent whole to the browser at
// every change, they did not arrive over this line (8 Mbit/s up): the reads timed out and the page stopped. The page draws names and places only, so what it is sent has each
// long "Data" replaced by a short mark; the audio is kept here, for the person's session, and put back when the page asks to hear the scene. The browser then receives only the
// rendered mix (16-bit, 48 kHz, two channels: 1.5 Mbit/s).

using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

static class SceneKept
{
    private const int Short = 16 * 1024;                          // a "Data" no longer than this is sent as it is
    private const long Most = 150L * 1024 * 1024;                 // characters kept for one session: the oldest go first
    private const int Sessions = 12;
    private static readonly string Mark = "mpai-kept:";

    private sealed class Kept
    {
        public readonly Dictionary<string, string> ByMark = new(StringComparer.Ordinal);
        public readonly Queue<string> Order = new();
        public long Size;
        public DateTime Used = DateTime.UtcNow;
    }

    private static readonly ConcurrentDictionary<string, Kept> BySession = new(StringComparer.Ordinal);

    // The outputs whose audio and pictures the page has no use for: the Audio Scene, the Audio Object, the Multimodal Scene and the Multimodal Event Descriptors (TMA).
    private static readonly Regex SceneOutput = new(@"/Output/(OSD-ASD|OSD-AUO|OSD-MSD|OSD-MEV)-V[\d.]+/\d+$", RegexOptions.CultureInvariant);

    public static bool Carries(string rest) => SceneOutput.IsMatch(rest);

    // The JSON as the page receives it: every long "Data" kept here and replaced by its mark. Anything that is not JSON is passed as it is.
    public static byte[] Slim(string session, byte[] json)
    {
        try
        {
            var root = JsonNode.Parse(json);
            if (root is null) return json;
            var kept = Of(session);
            var changed = false;
            lock (kept)
                Walk(root, data =>
                {
                    if (data.Length <= Short) return null;
                    var mark = Convert.ToBase64String(Encoding.UTF8.GetBytes(Mark + Convert.ToHexString(SHA256.HashData(Encoding.ASCII.GetBytes(data)))));
                    if (kept.ByMark.TryAdd(mark, data))
                    {
                        kept.Order.Enqueue(mark); kept.Size += data.Length;
                        while (kept.Size > Most && kept.Order.Count > 1 && kept.Order.Dequeue() is var old && kept.ByMark.Remove(old, out var gone)) kept.Size -= gone.Length;
                    }
                    changed = true;
                    return mark;
                });
            return changed ? Encoding.UTF8.GetBytes(root.ToJsonString()) : json;
        }
        catch (System.Text.Json.JsonException) { return json; }
    }

    // The scene the page gives back, with the audio put back. Null when a mark is of audio no longer kept here.
    public static string? Restore(string session, string scene)
    {
        try
        {
            var root = JsonNode.Parse(scene);
            if (root is null) return scene;
            var kept = Of(session);
            var prefix = Convert.ToBase64String(Encoding.UTF8.GetBytes(Mark[..9]));      // the first nine bytes of a mark, twelve characters
            var missing = false; var changed = false;
            lock (kept)
                Walk(root, data =>
                {
                    if (data.Length > Short || !data.StartsWith(prefix, StringComparison.Ordinal)) return null;
                    if (!kept.ByMark.TryGetValue(data, out var audio)) { missing = true; return null; }
                    changed = true;
                    return audio;
                });
            return missing ? null : changed ? root.ToJsonString() : scene;
        }
        catch (System.Text.Json.JsonException) { return scene; }
    }

    // THE RECORDINGS AND VOICES OF EAE STAY HERE TOO (2026-12-05): the page holds marks; the audio travels only when the person plays it. A Module that was given a kept capture
    // has its Audio Scene sent to the page the same way.
    private static readonly ConcurrentDictionary<string, bool> GivenKept = new(StringComparer.Ordinal);
    private static readonly Regex CaptureInput = new(@"^(?<module>[^/]+/MODULE/[^/]+)/Input/OSD-(BAO|BVO|BSO)-V[\d.]+/\d+$", RegexOptions.CultureInvariant);
    private static readonly Regex VoicesOutput = new(@"^(?<module>[^/]+/MODULE/[^/]+)/Output/OSD-(BAS|BAO)-V[\d.]+/\d+$", RegexOptions.CultureInvariant);

    public static bool TakesCapture(string rest) => CaptureInput.IsMatch(rest);
    public static void Gave(string session, string rest) => GivenKept[session + "|" + CaptureInput.Match(rest).Groups["module"].Value] = true;
    public static bool CarriesVoices(string session, string rest) => VoicesOutput.Match(rest) is { Success: true } m && GivenKept.ContainsKey(session + "|" + m.Groups["module"].Value);

    // The audio a mark stands for, as base64; null when it is not (or no longer) kept for this session.
    public static string? Take(string session, string mark)
    {
        if (!BySession.TryGetValue(session, out var kept)) return null;
        lock (kept) return kept.ByMark.GetValueOrDefault(mark);
    }

    private static Kept Of(string session)
    {
        var kept = BySession.GetOrAdd(session, _ => new Kept());
        kept.Used = DateTime.UtcNow;
        foreach (var old in BySession.OrderByDescending(p => p.Value.Used).Skip(Sessions).ToList()) BySession.TryRemove(old.Key, out _);
        return kept;
    }

    // Every string named "Data", wherever it is; 'instead' gives what takes its place, or null to leave it.
    private static void Walk(JsonNode node, Func<string, string?> instead)
    {
        if (node is JsonObject o)
            foreach (var (name, value) in o.ToList())
            {
                if (name == "Data" && value is JsonValue v && v.TryGetValue<string>(out var data)) { if (instead(data) is { } other) o[name] = other; }
                else if (value is not null) Walk(value, instead);
            }
        else if (node is JsonArray a)
            foreach (var item in a)
                if (item is not null) Walk(item, instead);
    }
}
