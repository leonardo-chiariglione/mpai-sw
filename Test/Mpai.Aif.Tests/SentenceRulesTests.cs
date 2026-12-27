using System.Text.Json.Nodes;
using Mpai.Pgm;
using Xunit.Abstractions;

namespace Mpai.Aif.Tests;

// THE SENTENCES OF M3369, table by table, and their variations (m3369-sentences.tsv; the rules with a final v are variations, X368 is M3368): what Interpretation in Context (PGM-IIC) gives for each - the
// dialogue act, the Propositions and the relations between them - before anything is done. In the table: "Leo: go to > library" is an action of Leo on the library, "~bell: rings" a
// state, "@Anna,Pete" only who is spoken to; 1<2 the first before the second, 1?2 the first the condition of the second, 1=2 at the same time.
public sealed class SentenceRulesTests(ITestOutputHelper output)
{
    public sealed record Row(string Rule, string To, string Before, string Sentence, string Act, string Propositions, string Relations);
    private static readonly string Folder = Path.Combine(Repository.Root, "Test", "Mpai.Aif.Tests");
    public static IReadOnlyList<Row> Rows { get; } = File.ReadAllLines(Path.Combine(Folder, "m3369-sentences.tsv")).Skip(1).Where(l => l.Length > 0)
        .Select(l => l.Split('\t')).Select(c => new Row(c[0], c[1], c[2], c[3], c[4], c[5], c[6])).ToList();

    private sealed class NoModel : ILanguageModel
    {
        public int Asked;
        public Task<string> AnswerAsync(string system, string user, JsonObject schema) { Asked++; return Task.FromResult("{}"); }
    }

    internal static string Written(Mpai.Mmm.Server.OrderReader.Reading r, bool only) => r.Propositions.Count == 0 && only ? "@" + string.Join(",", r.To)
        : string.Join("; ", r.Propositions.Select(p => (p.IsAction ? "" : "~") + p.User + ": " + (p.Negative ? "not " : "") + p.Action + (p.Target.Length > 0 ? " > " + p.Target : "")));
    internal static string Related(Mpai.Mmm.Server.OrderReader.Reading r) => string.Join(",", r.Relations
        .Select(l => $"{l.First + 1}{(l.Type == Understanding.Condition ? "?" : l.Type == Understanding.Overlap ? "=" : "<")}{l.Second + 1}").Order(StringComparer.Ordinal));

    // Every sentence, given to the Module through the Controller API as MMM Life gives it. No language model is there: the rules alone read them.
    [Fact]
    public async Task EverySentenceIsReadAsItsRuleSays()
    {
        var model = new NoModel();
        var wrong = new List<string>();
        var lines = new List<string>();
        using var iic = new Mpai.Mmm.Server.OrderReader(Repository.Root, model);
        foreach (var row in Rows)
        {
            var to = row.To == "-" ? "" : row.To;
            string[] users = ["Leo", "Anna", "Pete"];
            foreach (var earlier in row.Before.Split("||", StringSplitOptions.RemoveEmptyEntries)) await iic.ReadAsync(earlier, "Leo", users, to);
            var r = await iic.ReadAsync(row.Sentence, "Leo", users, to);
            var got = r is null ? "nothing" : $"{r.Function} | {Written(r, row.Propositions.StartsWith('@'))} | {Related(r)}";
            var wanted = $"{row.Act} | {row.Propositions} | {string.Join(",", row.Relations.Split(',').Order(StringComparer.Ordinal))}";
            lines.Add($"{row.Rule}\t{(got == wanted ? "right" : "WRONG")}\t{row.Sentence}\t{wanted}\t{got}");
            if (got != wanted) wrong.Add($"{row.Rule} \"{row.Sentence}\"\n    wanted {wanted}\n    got    {got}");
        }
        if (Environment.GetEnvironmentVariable("SENTENCES_REPORT") is { } report) await File.WriteAllLinesAsync(report, lines);
        output.WriteLine($"{Rows.Count - wrong.Count} of {Rows.Count} right; the language model was asked {model.Asked} times");
        Assert.True(wrong.Count == 0, $"{wrong.Count} of {Rows.Count} wrong\n" + string.Join("\n", wrong));
    }

    // What the Module gives for each sentence is valid against the published schemas of the three Data Types.
    [Fact]
    public void TheDataOfEverySentenceAreValidAgainstTheirSchemas()
    {
        var reader = new SentenceReader();
        var wrong = new List<string>();
        var judged = 0;
        foreach (var row in Rows)
        {
            if (reader.Read(row.Sentence, new SentenceReader.Context(["Leo", "Anna", "Pete"], "Leo", row.To == "-" ? "" : row.To)) is not { } r) continue;
            var (act, propositions, relations) = Understanding.DataOf(r, row.Sentence, "Leo", new JsonObject());
            foreach (var data in new JsonNode?[] { act, relations }.Concat(propositions).Where(d => d is not null))
            {
                judged++;
                if (PgmRig.Check(data!) is var verdict && verdict != "valid") wrong.Add($"{row.Sentence}: {verdict}");
            }
        }
        Assert.True(judged > Rows.Count, $"only {judged} Data were judged");
        Assert.True(wrong.Count == 0, $"{wrong.Count} not valid\n" + string.Join("\n", wrong.Take(8)));
    }

    // What Leo's page needs to wait (B2): the condition is the first Proposition of the relation, and it says what is to happen.
    [Theory]
    [InlineData("Leo, when the bell rings, open the door.", "bell")]
    [InlineData("Leo, open the door when the bell rings.", "bell")]
    [InlineData("Leo, if somebody knocks, open the door.", "knock")]
    public void LeosConditionSaysWhatToWaitFor(string sentence, string what)
    {
        var r = new SentenceReader().Read(sentence, new SentenceReader.Context(["Leo", "Anna", "Pete"], "Leo", ""))!;
        var link = Assert.Single(r.Relations, l => l.Type == Understanding.Condition);
        var cause = r.Propositions[link.First - 1]; var effect = r.Propositions[link.Second - 1];
        Assert.False(cause.IsAction);
        Assert.Contains(what, $"{cause.Subject} {cause.Predicate} {cause.Words}".ToLowerInvariant());
        Assert.True(effect.IsAction);
        Assert.Equal("Leo", effect.Subject);
    }
}
