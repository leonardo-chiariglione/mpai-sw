using System.Text.Json.Nodes;
using Mpai.Mmm.Client;
using Xunit;
using Xunit.Abstractions;

namespace Mpai.Aif.Tests;

// A RULE OF ORDERS (2026-12-26): the words say the means of a going - none: there at once; walk, on foot: on foot, through the doors; by CAV: a ride.
public sealed class OrderMeansTests(ITestOutputHelper output)
{
    [Theory]
    [InlineData("walk to the library", "library", "Foot")]
    [InlineData("go on foot to the cafe", "cafe", "Foot")]
    [InlineData("go to the library by CAV", "library", "Ride")]
    [InlineData("go to the library", "library", null)]
    [InlineData("come to the studio", "studio", null)]
    [InlineData("walk to the library and then go to the studio", "studio", null)]
    [InlineData("walk to the library and then go to the studio", "library", "Foot")]
    public void TheWordsSayTheMeans(string order, string place, string? means) => Assert.Equal(means switch { "Foot" => "walk to", "Ride" => "ride to", _ => "go to" },
        new Mpai.Pgm.SentenceReader().Read(order, new([], "Leo", "Pete"))!.Propositions.Single(p => p.Object == place).Predicate);

    [Theory]
    [InlineData("Apt-Studio", "Library")]
    [InlineData("Library", "Apt-Studio")]
    [InlineData("Apt-Studio-S3", "Cafe")]
    public void TheWayOnFootGoesThroughTheDoors(string from, string to)
    {
        var world = (JsonObject)JsonNode.Parse(File.ReadAllText(Path.Combine(Repository.Root, "AllApps", "MMM", "Viewer", "world", "world.json")))!;
        var square = (string)world["square"]!["id"]!;
        var way = World.Way(world, from, to);
        foreach (var p in way) output.WriteLine($"{p.Door} {p.Location} {p.X:0.0} {p.Y:0.0}");
        Assert.True(way.Count >= 4 && way.Count % 2 == 0);
        Assert.Contains(way, p => p.Location == square);                                   // seen crossing the Square
        Assert.Equal(to, way[^1].Location);
        for (var k = 0; k < way.Count; k += 2)                                             // each door: from one side to the other, 2.4 m
        {
            Assert.Equal(way[k].Door, way[k + 1].Door);
            Assert.Equal(2.4, Math.Abs(way[k].X - way[k + 1].X) + Math.Abs(way[k].Y - way[k + 1].Y), 3);
        }
    }
}
