using System.Text.Json.Nodes;
using Mpai.Mmm.Client;
using Mpai.Pgm;

namespace Mpai.Aif.Tests;

// WHO STANDS IN FRONT OF AN OPEN ENTRANCE DOOR SEES WHO COMES OUT (2027-01-01, the user: "I am in front of the entrance door but did not see pete walking out"): Leo is on the Square before the
// door of the apartment; Pete walks from the living room to the library. Leo sees Pete in the hall, and Pete does not walk through Leo.
[Trait("Group", "Fast")]
[Collection("MmmMeeting")]
public class SeenFromOutsideTests(Xunit.Abstractions.ITestOutputHelper output)
{
    [SkippableFact]
    public async Task LeoInFrontOfTheDoorSeesPeteComeThroughTheHallAndIsNotWalkedThrough()
    {
        using (var probe = new HttpClient { Timeout = TimeSpan.FromSeconds(3) })
            try { await probe.GetStringAsync("http://127.0.0.1:11434/api/tags"); } catch { Skip.If(true, "Ollama does not answer"); }
        await using var home = await ThreeOrdersTests.Home.OpenAsync(new OllamaModel("llama3.2:3b") { KeepAlive = "30m" }, true, false, false);
        async Task StandAsync(double x, double y) => Assert.Equal(200, (await home.LeoClient.PerformAsync("MM-Move", Uc2.C("Leo-Persona", to: "MVS", with: Uc2.SpatialAttitude("SA-Leo-stands", x, y)))).Http);
        async Task<List<JsonObject>> SeenAsync() =>
            ((await home.LeoClient.PerformAsync("MM-Capture", Uc2.C(at: "MVS", with: Uc2.PointOfView("PoV-Leo")))).Response.Complements?.With?.OfType<JsonObject>().FirstOrDefault()?["ItemValueOrRef"]?[0]?["Things"] as JsonArray ?? []).OfType<JsonObject>().ToList();

        // who is in the hall is seen from before the door when it is open, not from far away, nor when it is shut; who is in the room beyond is not
        await home.PlaceAsync("Anna-Leo", "Apt-Hall");
        bool Anna(List<JsonObject> seen) => seen.Any(t => (string?)t["ID"] == "Anna-Leo-Persona");
        await StandAsync(-35, 23.5);
        Assert.True(Anna(await SeenAsync()));
        Assert.DoesNotContain(await SeenAsync(), t => (string?)t["ID"] == "Pete-Leo-Persona");
        home.M.Get("Apt-FrontDoor")!.Properties["OpenState"] = "Closed";
        Assert.False(Anna(await SeenAsync()));
        home.M.Get("Apt-FrontDoor")!.Properties["OpenState"] = "Open";
        await StandAsync(0, 0);
        Assert.False(Anna(await SeenAsync()));
        await home.PlaceAsync("Anna-Leo", "Apt-Living");

        await StandAsync(-35, 23.5);
        await home.PeteAgent.CommandAsync("Pete, walk to the library.");
        for (var i = 0; i < 150 && !home.PeteAgent.Since(0).Any(e => e.Who == "A-User" && e.Text.EndsWith("Shall I?", StringComparison.Ordinal)); i++) await Task.Delay(200);
        await home.PeteAgent.CommandAsync("yes");
        var (inHall, nearest, outside) = (0, 99.0, 0);
        for (var clock = System.Diagnostics.Stopwatch.StartNew(); clock.Elapsed < TimeSpan.FromSeconds(75) && home.Where("Pete-Leo") != "Library";)
        {
            await Task.Delay(100);
            if ((await SeenAsync()).FirstOrDefault(t => (string?)t["ID"] == "Pete-Leo-Persona") is not { } pete) continue;
            if ((string?)pete["At"] == "Apt-Hall") inHall++;
            if ((string?)pete["At"] == "MVS") outside++;
            nearest = Math.Min(nearest, Math.Sqrt(Math.Pow((double)pete["X"]! + 35, 2) + Math.Pow((double)pete["Y"]! - 23.5, 2)));
        }
        output.WriteLine($"seen in the hall {inHall} times, outside {outside} times, nearest {nearest:0.00} m");
        Assert.Equal("Library", home.Where("Pete-Leo"));
        Assert.True(inHall > 5, $"seen in the hall {inHall} times");
        Assert.True(outside > 5, $"seen outside {outside} times");
        Assert.True(nearest > 0.6, $"Pete passed at {nearest:0.00} m from Leo");
    }
}
