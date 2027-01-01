using Mpai.Pgm;

namespace Mpai.Aif.Tests;

// AN ORDER OF TWO PARTS, ANSWERED LATE (2027-01-01, the user: "I said that people should walk to the studio, not to go there"): "walk to the studio and sit there" is said back a part at a time; the second part
// is not asked before the first is answered and done, and Pete walks.
[Trait("Group", "Fast")]
[Collection("MmmMeeting")]
public class WalkAndSitTests(Xunit.Abstractions.ITestOutputHelper output)
{
    [SkippableFact]
    public async Task PeteWaitsForTheAnswerWalksAndThenSits()
    {
        using (var probe = new HttpClient { Timeout = TimeSpan.FromSeconds(3) })
            try { await probe.GetStringAsync("http://127.0.0.1:11434/api/tags"); } catch { Skip.If(true, "Ollama does not answer"); }
        await using var home = await ThreeOrdersTests.Home.OpenAsync(new OllamaModel("llama3.2:3b") { KeepAlive = "30m" }, true, false, false);
        List<string> Said() => home.PeteAgent.Since(0).Where(e => e.Who == "A-User").Select(e => e.Text).ToList();
        int Asked() => Said().Count(t => t.EndsWith("Shall I?", StringComparison.Ordinal));
        async Task UntilAsync(Func<bool> so, int seconds) { for (var clock = System.Diagnostics.Stopwatch.StartNew(); !so() && clock.Elapsed < TimeSpan.FromSeconds(seconds);) await Task.Delay(100); }

        await home.PeteAgent.CommandAsync("Pete, walk to the studio and sit there");
        await UntilAsync(() => Asked() > 0, 30);
        await Task.Delay(12000);                                         // the human takes its time
        output.WriteLine(string.Join(" / ", Said()));
        Assert.Equal(1, Asked());
        Assert.StartsWith("Apt-Living", home.Where("Pete-Leo"));

        await home.PeteAgent.CommandAsync("yes");
        await UntilAsync(() => Asked() > 1, 45);
        output.WriteLine(string.Join(" / ", Said()));
        Assert.Contains(Said(), t => t.StartsWith("walking to", StringComparison.Ordinal));
        Assert.Equal(2, Asked());
        Assert.Equal("Apt-Studio", home.Where("Pete-Leo"));

        await home.PeteAgent.CommandAsync("yes");
        await UntilAsync(() => (home.Where("Pete-Leo") ?? "").StartsWith("Apt-Studio-S", StringComparison.Ordinal), 20);
        output.WriteLine(string.Join(" / ", Said()));
        Assert.StartsWith("Apt-Studio-S", home.Where("Pete-Leo"));
    }
}
