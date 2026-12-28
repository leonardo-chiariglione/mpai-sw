using System.Text.Json.Nodes;

namespace Mpai.Mmm.Client;

// A STEP IS DONE WHEN THE WORLD SHOWS IT (N-104, 2026-12-27, RULES.md W21): every User, H-User or A-User, asks after each step whether what the step was to bring about is so. The one that holds
// the state is asked, through Domain Access and in the User's own name: where a Persona or a sound is and which way it faces, MMM Item PoV; the state of a door or of a vehicle, the same; whether
// the show is on, Theatre Management. Each check answers null when it is so, else what is wrong, in words; it is asked again until it is so or its time is over.
public sealed class StepCheck(HttpClient http, MInstance m, string user, string persona)
{
    public const int Time = 5;                                              // seconds
    private const double Near = 0.5, Turned = 10;                           // metres, degrees
    private const string Nobody = "nobody answers where things are, so I cannot tell";

    // An M-Instance that has no such Services (the door demo) cannot be asked: its answer to the Process Action is all there is.
    public bool CanAsk => m.TokenOf(Spatial.Access) is not null;

    private async Task<string?> UntilAsync(string question, Func<JsonObject, string?> wrong, int seconds)
    {
        if (!CanAsk) return null;
        var clock = System.Diagnostics.Stopwatch.StartNew();
        while (true)
        {
            var said = await SpatialServices.AskAsync(http, m, user, question, seconds);
            var why = said is null ? Nobody : said.Length == 0 || said[0] != '{' ? "I am not told, or it is not in the world" : wrong((JsonObject)JsonNode.Parse(said)!);
            if (why is null || clock.Elapsed.TotalSeconds >= seconds) return why;
            await Task.Delay(200);
        }
    }

    private static double Cart(JsonObject pov, int i) => (double)pov["PointOfView"]!["CartPosition"]![i]!;
    private static double Off(JsonObject pov, double yaw) => Math.Abs((((double)pov["PointOfView"]!["Orientation"]![0]! - yaw) % 360 + 540) % 360 - 180);

    // The Persona is in the place (an M-Location) - and, when given, at the point and facing that way - and has stopped moving.
    public Task<string?> AtAsync(string? place, double? x = null, double? y = null, double? yaw = null, int seconds = Time) => UntilAsync("pov " + persona, pov =>
        place is not null && (string?)pov["In"] != place ? $"the world has me in {(string?)pov["In"]}, not in {place}"
        : (bool?)pov["Moving"] == true ? "I am still on the way"
        : x is { } px && y is { } py && Math.Sqrt(Math.Pow(Cart(pov, 0) - px, 2) + Math.Pow(Cart(pov, 1) - py, 2)) is var far && far > Near ? string.Create(System.Globalization.CultureInfo.InvariantCulture, $"the world has me {far:0.0} m from there")
        : yaw is { } a && Off(pov, a) > Turned ? "the world has me facing another way" : null, seconds);

    // On board that vehicle; with null, on none.
    public Task<string?> OnAsync(string? vehicle, int seconds = Time) => UntilAsync("pov " + persona, pov =>
        (string?)pov["On"] == vehicle ? null : vehicle is null ? $"the world still has me on {(string?)pov["On"]}" : "the world does not have me on board", seconds);

    // An Item Property has the value (a door: OpenState).
    public Task<string?> PropertyAsync(string item, string name, string value, int seconds = Time) => UntilAsync("state " + item, state =>
        (string?)state["Properties"]?[name] is var now && now == value ? null : $"the world has it {(now ?? "without that state").ToLowerInvariant()}", seconds);

    // An Item made by the step (the sound of a bell, what was said) is in the place; with no place, it is kept by the M-Instance (a Message).
    public Task<string?> PlacedAsync(string item, string? place, int seconds = Time) => UntilAsync((place is null ? "state " : "pov ") + item, pov =>
        place is null || (string?)pov["In"] == place ? null : $"the world has it in {(string?)pov["In"]}, not in {place}", seconds);

    // What a page asks of the step its User has just taken: {"door","open"} - {"show"} - {"on"}: the vehicle, or null for none - {"in","x","y","yaw"}: the place, the point and the way it faces.
    public async Task<string?> AskedAsync(JsonObject step)
    {
        if ((string?)step["door"] is { } door) return await PropertyAsync(door, "OpenState", (bool?)step["open"] == true ? "Open" : "Closed");
        if (step["show"] is { } show) return await ShowAsync((bool)show);
        if (step.ContainsKey("on") && await OnAsync((string?)step["on"], 10) is { } off) return off;
        return (string?)step["in"] is { } place ? await AtAsync(place, (double?)step["x"], (double?)step["y"], (double?)step["yaw"]) : null;
    }

    // The show of the Theatre is on, or is not.
    public async Task<string?> ShowAsync(bool on, int seconds = Time)
    {
        if (!CanAsk) return null;
        var clock = System.Diagnostics.Stopwatch.StartNew();
        while (true)
        {
            var said = await SpatialServices.AskAsync(http, m, user, "events Theatre", seconds);
            if (said is not null && said.Contains("is running at the Theatre", StringComparison.Ordinal) == on) return null;
            if (clock.Elapsed.TotalSeconds >= seconds) return said is null ? "nobody answers about the show" : on ? "the Theatre says that no show is on" : "the Theatre says that the show is still on";
            await Task.Delay(200);
        }
    }
}
