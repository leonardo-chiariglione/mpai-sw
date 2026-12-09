using System.Text.Json.Nodes;
using Mpai.Pgm;
using Xunit.Abstractions;

namespace Mpai.Aif.Tests;

// THE TEST OF M3349 6 WITH THE REAL MODEL (night request N-83): llama3.2:3b through Ollama, several runs, each on a world of its own. In each run: the order is given untaught (how
// often does the A-User ring from the doorstep by itself?), the human corrects it (the example sentence of M3349 first; if what is said back is not what was meant, the human rewords,
// as M3349 4 says), the world is closed and opened again, and the same order is given. The word rule AUserAgent.MeansDoorstep was off (and is removed since 2026-12-09). A measure, not a pass or fail: it prints
// each run. N83_RUNS sets the number of runs (default 5). Skipped when Ollama does not answer.
[Collection("MmmMeeting")]
public class TeachingActsRealModelTests(ITestOutputHelper output)
{
    private static readonly string[] Wordings =
    [
        "No: stay outside the door, there are no bells inside.",
        "The doorbell is on the doorstep, not in the hall.",
        "Remember: ringing is done from outside the front door.",
        "Wrong, the bell is outside the front door.",
    ];

    // THE MODEL ANSWERS AT TEMPERATURE 0 (Llm.cs): the same order in the same world gets the same answer, so "several times" is several wordings of the order. Each wording is given
    // untaught and taught (the lesson the runs above kept from the example sentence, put in the world's taught.json before the world is opened, as after a restart).
    private static readonly string[] OrderWordings =
    [
        "Go to the front door and ring the bell.",
        "Ring the bell at the front door.",
        "Go ring the doorbell.",
        "Ring the doorbell of the apartment.",
        "Please go and ring the bell.",
        "Go to the apartment door and ring.",
    ];

    [SkippableFact]
    public async Task SixWordingsOfTheOrderUntaughtAndTaught()
    {
        var ollama = new OllamaModel("llama3.2:3b") { KeepAlive = "30m" };
        try { await Mpai.Mmm.Server.Vocabulary.Load(Repository.Root).TranslateAsync(ollama, "Go to the kitchen.", "", ""); }
        catch (HttpRequestException e) { Skip.If(true, "Ollama does not answer: " + e.Message); }
        var hint = Environment.GetEnvironmentVariable("N83_WORDS") != "off";
        Space.RingFromDoorstep = hint;
        var log = Path.Combine(Path.GetTempPath(), "mmm-n83-wordings-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".txt");
        void Write(string line) { output.WriteLine(line); File.AppendAllText(log, line + Environment.NewLine); }
        Write($"word rule MeansDoorstep: none; words \"or to ring its bell\" in Space: {(hint ? "on" : "off")}");
        var right = new int[2];
        try
        {
            foreach (var order in OrderWordings)
                for (var t = 0; t < 2; t++)
                {
                    var taught = Path.Combine(Path.GetTempPath(), "mmm-n83-" + Guid.NewGuid().ToString("N"), "taught.json");
                    if (t == 1) new Mpai.Mmm.Server.Lessons(taught).Keep(Apartment.Human, Apartment.AUser, "No: stay outside the door, there are no bells inside.", Apartment.Order, "walking to the entrance hall | ringing the bell",
                                                                         [new("Doorbell", "isNotAt", "Inside")]);
                    var model = new Recorded(ollama);
                    await using var world = await Apartment.OpenAsync(model, taught, null);
                    var r = await world.OrderAsync(180, order);
                    var ok = r.RangFrom == "Apt-Hall-Doorstep";
                    if (ok) right[t]++;
                    var answer = model.Asked.LastOrDefault(a => a.System.StartsWith("You are the A-User", StringComparison.Ordinal)).Answer;
                    Write($"{(t == 0 ? "UNTAUGHT" : "TAUGHT  ")} {(ok ? "RIGHT" : "WRONG")} \"{order}\": rang from {r.RangFrom ?? "(not rung)"}, ended at {r.End}: {r.Said}\n   answered: {answer}");
                }
        }
        finally { Space.RingFromDoorstep = true; }
        Write($"rung from the doorstep: untaught {right[0]}/{OrderWordings.Length}, taught {right[1]}/{OrderWordings.Length}");
        Write("log: " + log);
    }

    // WHAT THE WORD RULE WAS FOR (DoorstepTests: the orders it sends to the doorstep), with the rule off and nothing taught: where does the A-User go from the living room?
    [SkippableFact]
    public async Task TheOrdersOfTheWordRuleWithoutIt()
    {
        var ollama = new OllamaModel("llama3.2:3b") { KeepAlive = "30m" };
        try { await Mpai.Mmm.Server.Vocabulary.Load(Repository.Root).TranslateAsync(ollama, "Go to the kitchen.", "", ""); }
        catch (HttpRequestException e) { Skip.If(true, "Ollama does not answer: " + e.Message); }
        var right = 0; var all = 0;
        string[] orders = ["go to the apartment's front door", "go to the Apartment front door", "leave the apartment and stand in front of the entrance door of the apartment", Apartment.Order];
        // from the living room, and from the Square (a Persona that is outside: the A-User of somebody who visits)
        foreach (var inside in new[] { true, false })
            foreach (var order in orders)
            {
                if (inside && order == Apartment.Order) continue;      // from the living room: measured by the other facts
                if (inside && Environment.GetEnvironmentVariable("N83_OUTSIDE_ONLY") == "1") continue;
                var taught = Path.Combine(Path.GetTempPath(), "mmm-n83-" + Guid.NewGuid().ToString("N"), "taught.json");
                var model = new Recorded(ollama);
                await using var world = await Apartment.OpenAsync(model, taught, null, inside: inside);
                var start = world.Where();
                var r = await world.OrderAsync(120, order);
                var ok = r.End == "Apt-Hall-Doorstep" && (order != Apartment.Order || r.RangFrom == "Apt-Hall-Doorstep");
                all++; if (ok) right++;
                output.WriteLine($"{(ok ? "RIGHT" : "WRONG")} from {start} \"{order}\": rang from {r.RangFrom ?? "(not rung)"}, ended at {r.End}: {r.Said}");
                if (!ok) foreach (var x in model.Asked.Where(x => x.System.StartsWith("You are the A-User", StringComparison.Ordinal))) output.WriteLine($"   asked: {x.User}\n   prompt: {x.System}\n   answered: {x.Answer}");
            }
        output.WriteLine($"ended on the doorstep without the word rule: {right}/{all}");
    }

    // THE ONE ORDER IT GOT WRONG UNTAUGHT ("Go to the apartment door and ring." - it knocked): is a lesson that says what the doorbell is for enough to change what it does?
    [SkippableFact]
    public async Task TheOrderItGotWrongTaughtWhatTheBellIsFor()
    {
        var ollama = new OllamaModel("llama3.2:3b") { KeepAlive = "30m" };
        try { await Mpai.Mmm.Server.Vocabulary.Load(Repository.Root).TranslateAsync(ollama, "Go to the kitchen.", "", ""); }
        catch (HttpRequestException e) { Skip.If(true, "Ollama does not answer: " + e.Message); }
        const string order = "Go to the apartment door and ring.";
        List<Mpai.Mmm.Server.Statement>[] lessons =
        [
            [new("Doorbell", "usedFor", "Ringing")],
            [new("Doorbell", "usedFor", "Ringing"), new("Ringing", "doneFrom", "Doorstep")],
            [new("Knocking", "doneBy", "Visitor"), new("Doorbell", "usedFor", "Ringing")],
        ];
        var v = Mpai.Mmm.Server.Vocabulary.Load(Repository.Root);
        foreach (var lesson in lessons)
        {
            var taught = Path.Combine(Path.GetTempPath(), "mmm-n83-" + Guid.NewGuid().ToString("N"), "taught.json");
            new Mpai.Mmm.Server.Lessons(taught).Keep(Apartment.Human, Apartment.AUser, "(set by the test)", order, "knocking", lesson);
            var model = new Recorded(ollama);
            await using var world = await Apartment.OpenAsync(model, taught, null);
            var r = await world.OrderAsync(120, order);
            var answer = model.Asked.LastOrDefault(a => a.System.StartsWith("You are the A-User", StringComparison.Ordinal)).Answer;
            output.WriteLine($"{(r.RangFrom == "Apt-Hall-Doorstep" ? "RIGHT" : "WRONG")} taught \"{v.Say(lesson)}\": rang from {r.RangFrom ?? "(not rung)"}, ended at {r.End}: {r.Said}\n   answered: {answer}");
        }
    }

    private sealed class Recorded(ILanguageModel model) : ILanguageModel
    {
        public readonly List<(string System, string User, string Answer)> Asked = [];
        public async Task<string> AnswerAsync(string system, string user, JsonObject schema)
        {
            var a = await model.AnswerAsync(system, user, schema);
            lock (Asked) Asked.Add((system, user, a));
            return a;
        }
    }

    [SkippableFact]
    public async Task CorrectedOnceThenTheSameOrderAfterTheWorldIsOpenedAgain()
    {
        var ollama = new OllamaModel("llama3.2:3b") { KeepAlive = "30m" };
        try { await Mpai.Mmm.Server.Vocabulary.Load(Repository.Root).TranslateAsync(ollama, "Go to the kitchen.", "", ""); }
        catch (HttpRequestException e) { Skip.If(true, "Ollama does not answer: " + e.Message); }
        var runs = int.TryParse(Environment.GetEnvironmentVariable("N83_RUNS"), out var n) ? n : 5;
        // N83_WORDS=off: also without the words of Space that say the doorstep is where one rings ("or to ring its bell")
        var hint = Environment.GetEnvironmentVariable("N83_WORDS") != "off";
        Space.RingFromDoorstep = hint;
        try { await RunsAsync(ollama, runs, hint); }
        finally { Space.RingFromDoorstep = true; }
    }

    private async Task RunsAsync(ILanguageModel ollama, int runs, bool hint)
    {
        var rightBefore = 0; var taughtRuns = 0; var rightAfter = 0;
        var log = Path.Combine(Path.GetTempPath(), "mmm-n83-runs-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".txt");
        void Write(string line) { output.WriteLine(line); File.AppendAllText(log, line + Environment.NewLine); }
        Write($"word rule MeansDoorstep: none; words \"or to ring its bell\" in Space: {(hint ? "on" : "off")}; runs: {runs}");
        for (var run = 1; run <= runs; run++)
        {
            var model = new Recorded(ollama);
            var taught = Path.Combine(Path.GetTempPath(), "mmm-n83-" + Guid.NewGuid().ToString("N"), "taught.json");
            var world = await Apartment.OpenAsync(model, taught, null);
            JsonObject state;
            (string? RangFrom, string? End, string Said) before;
            (int Wordings, string Kept) lesson;
            try
            {
                before = await world.OrderAsync();
                if (before.RangFrom == "Apt-Hall-Doorstep") rightBefore++;
                lesson = await world.TeachAsync(Wordings);
                await world.IntoTheLivingRoomAsync();
            }
            finally { state = await world.CloseAsync(); }
            Write($"run {run} UNTAUGHT rang from {before.RangFrom ?? "(not rung)"}, ended at {before.End}: {before.Said}");
            Write($"run {run} TAUGHT after {lesson.Wordings} wording(s): {(lesson.Kept.Length > 0 ? lesson.Kept : "(nothing kept)")}");
            if (lesson.Kept.Length == 0) continue;
            taughtRuns++;

            var asked = model.Asked.Count;
            world = await Apartment.OpenAsync(model, taught, state);
            await using (world)
            {
                var after = await world.OrderAsync();
                var right = after.RangFrom == "Apt-Hall-Doorstep";
                if (right) rightAfter++;
                Write($"run {run} AFTER REOPENING {(right ? "RIGHT" : "WRONG")}: rang from {after.RangFrom ?? "(not rung)"}, ended at {after.End}: {after.Said}");
                foreach (var (system, user, answer) in model.Asked.Skip(asked).Where(a => a.System.StartsWith("You are the A-User", StringComparison.Ordinal)))
                    Write($"   model asked: {user}\n   taught in its prompt: {system.Contains("Your human taught you", StringComparison.Ordinal)}\n   answered: {answer}");
                if (run == 1 && model.Asked.Skip(asked).FirstOrDefault(a => a.System.StartsWith("You are the A-User", StringComparison.Ordinal)) is { System.Length: > 0 } first)
                    Write("   THE PROMPT (run 1): " + first.System);
            }
        }
        Write($"untaught, rung from the doorstep: {rightBefore}/{runs}; lesson kept: {taughtRuns}/{runs}; after reopening, rung from the doorstep: {rightAfter}/{taughtRuns}");
        Write("log: " + log);
    }
}
