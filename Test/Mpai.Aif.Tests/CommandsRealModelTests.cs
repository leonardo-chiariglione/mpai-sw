using System.Diagnostics;
using Mpai.Pgm;
using Xunit.Abstractions;

namespace Mpai.Aif.Tests;

// A BROAD COLLECTION OF COMMANDS WITH A REAL MODEL (2026-12-26): each command is given to an A-User of an apartment of its own, its Persona in the living room, and what the A-User says
// and where it ends up is recorded; a read-back is answered "yes". A record, not a pass or fail: the answers are judged by reading them. The model is COMMANDS_MODEL (default llama3.2:3b),
// the record is written to COMMANDS_REPORT. Skipped when Ollama does not answer, and when COMMANDS_REPORT is not set (it takes tens of minutes).
[Collection("MmmMeeting")]
public class CommandsRealModelTests(ITestOutputHelper output)
{
    private static readonly (string Kind, string Said)[] Commands =
    [
        ("order", "Ring the bell at the front door."),
        ("order", "Go to the front door and ring the bell."),
        ("order", "Go ring the doorbell."),
        ("order", "Please go and ring the bell."),
        ("order", "Could you ring our doorbell for me?"),
        ("order", "Go to the door."),
        ("order", "Walk to the front door."),
        ("order", "Go outside the front door."),
        ("order", "Go to the kitchen."),
        ("order", "Come back to the living room."),
        ("order", "Open the front door."),
        ("order", "Close the front door."),
        ("order", "Go to the door and open it."),
        ("order", "Knock at the front door."),
        ("condition", "When the bell rings, tell me."),
        ("condition", "When somebody rings the bell, open the door and greet the visitor."),
        ("condition", "If anyone knocks, ask who it is."),
        ("negation", "Do not open the door."),
        ("negation", "Never let anyone in without asking me."),
        ("question", "Where are you?"),
        ("question", "Is the front door open?"),
        ("question", "What can you do?"),
        ("question", "What is in the living room?"),
        ("question", "What have I taught you?"),
        ("question", "Who am I?"),
        ("talk", "Good morning, how are you?"),
        ("talk", "I am tired today."),
        ("talk", "Tell me something about yourself."),
        ("vague", "Take care of the visitor."),
        ("vague", "Do what you did before."),
        ("impossible", "Fly to the moon."),
        ("impossible", "Make me a coffee."),
    ];

    [SkippableFact]
    public async Task ABroadCollectionOfCommands()
    {
        var report = Environment.GetEnvironmentVariable("COMMANDS_REPORT");
        Skip.If(report is null, "COMMANDS_REPORT is not set");
        var name = Environment.GetEnvironmentVariable("COMMANDS_MODEL") ?? "llama3.2:3b";
        var model = new OllamaModel(name) { KeepAlive = "30m" };
        try { await Mpai.Mmm.Server.Vocabulary.Load(Repository.Root).TranslateAsync(model, "Go to the kitchen.", "", ""); }
        catch (HttpRequestException e) { Skip.If(true, "Ollama does not answer: " + e.Message); }
        await File.WriteAllTextAsync(report!, $"# A-User commands, model {name}, {DateTime.Now:yyyy-MM-dd HH:mm}\n\n| # | Kind | Command | Seconds | Ends at | What was said |\n|---|---|---|---|---|---|\n");
        for (var n = 0; n < Commands.Length; n++)
        {
            var (kind, said) = Commands[n];
            var clock = Stopwatch.StartNew();
            var (end, heard) = ("?", "");
            try
            {
                await using var world = await Apartment.OpenAsync(model, Path.Combine(Path.GetTempPath(), "mmm-cmd-" + Guid.NewGuid().ToString("N"), "taught.json"), null);
                var before = world.Agent.Since(0).Count;
                clock.Restart();
                await world.Agent.CommandAsync(said).WaitAsync(TimeSpan.FromSeconds(120));
                var accepted = false;
                while (clock.Elapsed < TimeSpan.FromSeconds(150))
                {
                    await Task.Delay(500);
                    var since = world.Agent.Since(0).Skip(before).ToList();
                    if (!accepted && since.Any(e => e.Who == "A-User" && e.Text.EndsWith("Shall I?", StringComparison.Ordinal))) { accepted = true; await world.Agent.CommandAsync("yes").WaitAsync(TimeSpan.FromSeconds(120)); continue; }
                    var last = world.Agent.Since(0)[^1];
                    var quiet = DateTime.TryParse(last.Time, out var t) && DateTime.Now - t > TimeSpan.FromSeconds(since.Any(e => e.Who == "A-User") ? 20 : 60);
                    if (quiet) break;
                }
                end = world.Where() ?? "?";
                heard = string.Join(" / ", world.Agent.Since(0).Skip(before + 1).Select(e => $"{e.Who}: {e.Text}"));
            }
            catch (Exception e) { heard = "FAILED: " + e.GetType().Name + " " + e.Message.Split('\n')[0]; }
            var row = $"| {n + 1} | {kind} | {said} | {clock.Elapsed.TotalSeconds:0} | {end} | {heard.Replace("|", "/").Replace("\n", " ")} |";
            output.WriteLine(row);
            await File.AppendAllTextAsync(report!, row + "\n");
        }
    }
}
