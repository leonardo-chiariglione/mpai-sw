using Mpai.Mmm.Server;
using Mpai.Pgm;
using Xunit.Abstractions;

namespace Mpai.Aif.Tests;

// WHAT THE A-USERS DO with the sentences of M3369 (2026-12-27), in the world and with the real model (llama3.2:3b with Ollama): the order is given as the page gives it, whole; each read-back is answered
// yes; then what was said and where they are is compared with the table. DONE_PART=1/3 runs a third of the rows; DONE_REPORT=<file> keeps the result of each. Skipped when Ollama does not answer.
[Collection("MmmMeeting")]
public sealed class SentencesDoneTests(ITestOutputHelper output)
{
    // Start: where Pete, Anna and Leo are and whether the front door is open. Say: the sentences, one after the other; "yes" is given by the test. Told: the beginnings of what must be said, in this order;
    // with ! before it, what must not be said. End: where the User must be (a prefix), or door=open, door=closed.
    private sealed record Row(string Rule, string User, string Start, string[] Say, string[] Told, string End);
    private const string Inside = "Pete=Apt-Living Anna=Apt-Living door=closed";
    private static readonly Row[] Rows =
    [
        new("A1b C1a F2a", "Pete", Inside, ["Pete, go to the library."], ["I will go to the Library. Shall I?"], "Library"),
        new("A3a", "Pete", "Pete=Apt-Hall-Doorstep Anna=Apt-Living door=closed", ["Leo, turn to the door and Pete, ring the bell."], ["I will ring the bell. Shall I?", "ringing the bell"], "Apt-Hall-Doorstep"),
        new("A3b", "Pete", "Pete=Apt-Hall-Doorstep Anna=Apt-Living door=closed", ["Leo, leave the apartment and Pete rings the bell."], ["I will ring the bell. Shall I?", "ringing the bell"], "Apt-Hall-Doorstep"),
        new("A4a C6a", "Anna", Inside, ["Anna, accompany Pete and Leo to the library."], ["I will walk to the Library. Shall I?", "walking to"], "Library"),
        new("A4b", "Anna", Inside + " Leo=Apt-Living", ["Anna, stand between Leo and Pete."], ["I will stand between Leo and Pete. Shall I?", "I am between Leo and Pete."], "Apt-Living"),
        new("A6a", "Pete", Inside, ["Leo, go to the library and Pete to the studio."], ["I will go to the studio. Shall I?"], "Apt-Studio"),
        new("B1a G1a G2a", "Pete", Inside, ["Pete, go to my studio and sit there."], ["I will go to your studio. Shall I?", "I will sit down", "I am sitting in the studio."], "Apt-Studio-S"),
        new("B1b C8a", "Pete", Inside, ["Pete, leave the apartment and stand in front of the entrance door."], ["I will go out", "!I will turn"], "Apt-Hall-Doorstep"),
        new("B3a C2a", "Anna", Inside, ["Anna, accompany Pete while he walks to the library."], ["I will walk to the Library. Shall I?", "walking to"], "Library"),
        new("B3b", "Anna", Inside, ["Anna, go to the library together with Leo."], ["I will walk to the Library. Shall I?", "walking to"], "Library"),
        new("B4a", "Pete", "Pete=Apt-Hall Anna=Apt-Living door=open", ["Pete, before you ring the bell, close the door."], ["I will close the entrance door. Shall I?", "the front door: closed", "I will ring the bell. Shall I?"], "door=closed"),
        new("B4b", "Pete", Inside, ["Pete, sit down after you enter the studio."], ["I will go to the studio. Shall I?", "I will sit down. Shall I?", "I am sitting in the studio."], "Apt-Studio-S"),
        new("C1b", "Pete", "Pete=Library Anna=Apt-Living door=closed", ["Pete, return to the studio."], ["I will go to the studio. Shall I?"], "Apt-Studio"),
        new("C1s", "Pete", Inside, ["Pete, go to the stadium."], ["I will go to the stadium. Shall I?"], "MVS"),
        new("C2a", "Pete", Inside, ["Pete, walk to the library."], ["I will walk to the Library. Shall I?", "walking to"], "Library"),
        new("C5a G1b", "Anna", Inside + " Leo=Apt-Studio", ["Anna, come here."], ["I will go to you. Shall I?", "I am close to you."], "Apt-Studio"),
        new("C5b I2a", "Anna", Inside, ["Anna, come to mu studio"], ["I will go to your studio. Shall I?"], "Apt-Studio"),
        new("C8a", "Pete", Inside, ["Pete, leave the apartment."], ["I will go out"], "Apt-Hall-Doorstep"),
        new("D1a E1a", "Anna", "Pete=Apt-Living Anna=Apt-Hall door=closed", ["Anna, come close to the door.", "Anna, go to the door."], ["I will go close to the door. Shall I?", "I am at the door.", "I am already at the door."], "Apt-Hall"),
        new("D4a", "Pete", "Pete=Apt-Hall Anna=Apt-Living door=closed", ["Pete, make two steps back.", "Pete, turn around.", "Pete, turn to the door."], ["I will make 2 steps back. Shall I?", "I have made 2 steps back.", "I will turn around. Shall I?", "I have turned around."], "Apt-Hall"),
        new("D4b E1c", "Anna", "Pete=Apt-Living Anna=Apt-Hall door=open", ["Anna, close the door.", "Anna, close the door."], ["I will close the door. Shall I?", "the front door: closed", "The door is already closed."], "door=closed"),
        new("D4c", "Pete", "Pete=Apt-Studio Anna=Apt-Living door=closed", ["Pete, turn to the door.", "Pete, turn to the studio door."], ["I am facing the door.", "I am already facing the studio door."], "Apt-Studio"),
        new("E1b I1b", "Anna", "Pete=Apt-Living Anna=Apt-Studio door=closed", ["Anna please sit down", "Anna, sit down."], ["I will sit down. Shall I?", "I am sitting in the studio.", "I am already sitting."], "Apt-Studio-S"),
        new("F3b", "Pete", Inside, ["Pete, go to the library.", "no, I said the studio"], ["I will go to the Library. Shall I?", "I will go to the studio. Shall I?"], "Apt-Studio"),
        new("F3a", "Pete", Inside, ["Pete, go to the library.", "no"], ["I will go to the Library. Shall I?", "Understood, I will not"], "Apt-Living"),
        new("F4a", "Anna", Inside, ["Anna, stop."], ["I have stopped."], "Apt-Living"),
        new("G1b", "Anna", Inside + " Leo=Apt-Living", ["Anna, come close to me."], ["I a"], "Apt-Living"),
        new("H1a", "Pete", "Pete=Apt-Studio Anna=Apt-Living door=closed", ["Pete, where are you?"], ["!I will"], "Apt-Studio"),
        new("H1b", "Anna", Inside, ["Anna, are you waiting for my response?"], ["!I will"], "Apt-Living"),
        new("H4a", "Pete", Inside, ["Pete, go to the studio and don't sit."], ["I will go to the studio. Shall I?", "!I will sit"], "Apt-Studio"),
        new("H4b", "Pete", "Pete=Apt-Hall Anna=Apt-Living door=closed", ["Pete, leave without closing the door."], ["I will go out and leave the door open. Shall I?"], "door=open"),
        new("H4v", "Pete", "Pete=Apt-Hall Anna=Apt-Living door=closed", ["Pete, do not open the door."], ["All right: I will not open the door."], "door=closed"),
        new("H5a", "Pete", "Pete=Apt-Hall-Doorstep Anna=Apt-Living door=closed", ["Can you ring the bell?"], ["I will ring the bell. Shall I?", "ringing the bell"], "Apt-Hall-Doorstep"),
        new("H5b", "Pete", "Pete=Apt-Hall Anna=Apt-Living door=closed", ["Is the door open?"], ["!I will"], "door=closed"),
        new("H5c", "Pete", "Pete=Apt-Hall Anna=Apt-Living door=closed", ["The bell is rung inside."], ["!ringing", "!I will ring"], "Apt-Hall"),
        new("C8b D2a", "Pete", Inside, ["Pete, stand in front of the entrance door."], ["I will go out"], "Apt-Hall-Doorstep"),
        new("D4d", "Anna", "Pete=Apt-Living Anna=Apt-Studio door=closed", ["Anna, when the bell rings, open the door."], ["When the bell rings, I will open the door. Shall I?"], "door=closed"),
        new("I1a", "Pete", Inside, ["Pete walks to the library"], ["I will walk to the Library. Shall I?", "walking to"], "Library"),
        new("F4b", "Pete", Inside, ["Pete, stop, wait a moment."], ["I have stopped.", "All right: I am waiting."], "Apt-Living"),
        new("A1c", "Pete", Inside, ["Go to the studio, Pete."], ["I will go to the studio. Shall I?"], "Apt-Studio"),
        new("I2b", "Anna", Inside, ["Anna, sit down in the MMM meeting room", "Anna, go to my studio", "Anna, return tom your seat in the MMM room"], ["I will sit down", "I am sitting in the", "I will go to your studio. Shall I?", "I will go to my seat in the mmm room. Shall I?"], "MeetingRoom-S"),
    ];

    [SkippableFact]
    public async Task EachSentenceIsDoneAsItsRuleSays()
    {
        using (var probe = new HttpClient { Timeout = TimeSpan.FromSeconds(3) })
            try { await probe.GetStringAsync("http://127.0.0.1:11434/api/tags"); } catch { Skip.If(true, "Ollama does not answer"); }
        var part = (Environment.GetEnvironmentVariable("DONE_PART") ?? "1/1").Split('/').Select(int.Parse).ToArray();
        var only = Environment.GetEnvironmentVariable("DONE_ONLY")?.Split(',');
        var wrong = new List<string>();
        foreach (var row in Rows.Where((r, i) => only is null ? i % part[1] == part[0] - 1 : only.Any(o => r.Rule.Split(' ').Contains(o))))
        {
            var (ok, said, end) = (false, "", "");
            try { (ok, said, end) = await RunAsync(row); } catch (Exception e) { said = e.GetType().Name + ": " + e.Message.Split('\n')[0]; }
            var line = $"{row.Rule}\t{(ok ? "right" : "WRONG")}\t{string.Join(" // ", row.Say)}\t{string.Join(" / ", row.Told)}{(row.End.Length > 0 ? " -> " + row.End : "")}\t{said} -> {end}";
            output.WriteLine(line);
            if (Environment.GetEnvironmentVariable("DONE_REPORT") is { } report) await File.AppendAllTextAsync(report, line + "\n");
            if (!ok) wrong.Add(line);
        }
        Assert.True(wrong.Count == 0, string.Join("\n", wrong));
    }

    private static async Task<(bool, string, string)> RunAsync(Row row)
    {
        var start = row.Start.Split(' ').Select(s => s.Split('=')).ToDictionary(s => s[0], s => s[1]);
        await using var home = await ThreeOrdersTests.Home.OpenAsync(new OllamaModel("llama3.2:3b") { KeepAlive = "30m" }, true, false, false);
        foreach (var (user, id) in new[] { ("Pete", "Pete-Leo"), ("Anna", "Anna-Leo") }) if (start[user] != "Apt-Living") await home.PlaceAsync(id, start[user]);
        if (start.TryGetValue("Leo", out var leo)) { await home.PlaceAsync("Leo", leo); }
        home.M.Get("Apt-FrontDoor")!.Properties["OpenState"] = start["door"] == "open" ? "Open" : "Closed";
        var agent = row.User == "Pete" ? home.PeteAgent : home.AnnaAgent;
        var id2 = row.User + "-Leo";
        var from = agent.Since(0).LastOrDefault()?.N ?? 0;
        List<string> Said() => agent.Since(from).Where(e => e.Who == "A-User").Select(e => e.Text).ToList();
        var answered = 0;
        for (var k = 0; k < row.Say.Length; k++)
        {
            await agent.CommandAsync(row.Say[k]);
            var corrects = k + 1 < row.Say.Length && row.Say[k + 1].StartsWith("no", StringComparison.Ordinal);
            var (quiet, seen) = (DateTime.UtcNow, Said().Count);
            for (var clock = System.Diagnostics.Stopwatch.StartNew(); clock.Elapsed < TimeSpan.FromSeconds(75);)
            {
                await Task.Delay(200);
                var now = Said();
                if (now.Count != seen) { seen = now.Count; quiet = DateTime.UtcNow; }
                var asks = now.Count(t => t.EndsWith("Shall I?", StringComparison.Ordinal));
                if (asks > answered) { answered = asks; if (corrects) break; await agent.CommandAsync("yes"); quiet = DateTime.UtcNow; continue; }
                // what was expected has been said, or nothing has been said for a while
                var all = now.Count > 0 && Reached(row.Told, now) && k == row.Say.Length - 1;
                if (DateTime.UtcNow - quiet > TimeSpan.FromSeconds(all && Ended(home, id2, row.End) ? 3 : now.Count == 0 || now.Any(t => t.StartsWith("walking to", StringComparison.Ordinal)) ? 45 : row.Say[k].StartsWith("no,", StringComparison.Ordinal) ? 30 : 14)) break;
            }
        }
        var said = Said();
        return (Reached(row.Told, said) && row.Told.Where(t => t[0] == '!').All(t => !said.Any(s => s.StartsWith(t[1..], StringComparison.Ordinal))) && said.Count > 0 && Ended(home, id2, row.End),
            string.Join(" / ", said), $"{home.Where(id2)}, door {(home.DoorIsOpen ? "open" : "closed")}");
    }
    private static bool Reached(string[] told, List<string> said)
    {
        var at = 0;
        foreach (var t in told.Where(t => t[0] != '!')) { at = said.FindIndex(at, s => s.StartsWith(t, StringComparison.OrdinalIgnoreCase)); if (at < 0) return false; at++; }
        return true;
    }
    private static bool Ended(ThreeOrdersTests.Home home, string user, string end) =>
        end.StartsWith("door=", StringComparison.Ordinal) ? home.DoorIsOpen == (end == "door=open") : (home.Where(user) ?? "").StartsWith(end, StringComparison.Ordinal);
}
