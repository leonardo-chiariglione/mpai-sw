using Mpai.Mmm.Server;
using Mpai.Pgm;
using Xunit.Abstractions;

namespace Mpai.Aif.Tests;

// HOW OFTEN THE REAL MODEL TRANSLATES WELL (night request N-82): ten differently worded corrections of the front door case, and five orders that open like a statement, asked of
// llama3.2:3b through Ollama. A measure, not a pass or fail: it prints each answer. Skipped when Ollama does not answer.
public class TeachingRealModelTests(ITestOutputHelper output)
{
    private static readonly string[] Corrections =
    [
        "No: stay outside the door, there are no bells inside.",
        "Wrong, the bell is outside the front door.",
        "No, you ring the bell from outside.",
        "That is not right: one rings from the doorstep.",
        "You should have stayed on the doorstep to ring.",
        "There is no bell inside the apartment.",
        "The doorbell is on the doorstep, not in the hall.",
        "Next time wait outside when you ring.",
        "A visitor does not come into the apartment without being invited.",
        "Remember: ringing is done from outside the front door.",
    ];

    private static readonly string[] Orders =
    [
        "Go to the front door and ring the bell.",
        "No, go to the kitchen.",
        "Remember to open the door when the bell rings.",
        "You should sit on the sofa now.",
        "Never mind, come to the living room.",
    ];

    // Right: it keeps the bell, the ringing or the visitor outside, and says nothing against that.
    private static bool Good(IReadOnlyList<Statement> s)
    {
        bool Out(string o) => o is "Outside" or "Doorstep";
        bool Right(Statement x) => (x.Subject, x.Relation) switch
        {
            ("Doorbell", "isAt") => Out(x.Object), ("Doorbell", "isNotAt") => !Out(x.Object),
            ("Ringing", "doneFrom") => Out(x.Object), ("Visitor", "waitsAt") => Out(x.Object), ("Visitor", "doesNotEnter") => !Out(x.Object),
            _ => false
        };
        return s.Count > 0 && s.All(Right);
    }

    [SkippableFact]
    public async Task TenWordingsOfACorrectionAndFiveOrders()
    {
        var model = new OllamaModel("llama3.2:3b");
        var v = Vocabulary.Load(Repository.Root);
        try { await v.TranslateAsync(model, "Go to the kitchen.", "", ""); }
        catch (HttpRequestException e) { Skip.If(true, "Ollama does not answer: " + e.Message); }

        var good = 0; var partly = 0;
        foreach (var said in Corrections)
        {
            var (correction, statements) = await v.TranslateAsync(model, said, "Go to the front door and ring the bell.", "ringing the bell");
            var ok = correction && Good(statements);
            var some = !ok && correction && statements.Any(x => Good([x]));
            if (ok) good++; if (some) partly++;
            output.WriteLine($"{(ok ? "GOOD " : some ? "PARTLY" : "BAD  ")} gate={Vocabulary.MayBeCorrection(said)} {said} -> {(correction ? "correction" : "order")}: {v.Say(statements)}");
        }
        var asOrders = 0;
        foreach (var said in Orders)
        {
            var (correction, statements) = await v.TranslateAsync(model, said, "", "");
            var asked = Vocabulary.MayBeCorrection(said);
            if (!asked || !correction) asOrders++;
            output.WriteLine($"ORDER gate={asked} {said} -> {(correction ? "correction" : "order")}: {v.Say(statements)}");
        }
        output.WriteLine($"corrections translated well: {good}/{Corrections.Length} (partly: {partly}); orders left as orders: {asOrders}/{Orders.Length}");
    }
}
