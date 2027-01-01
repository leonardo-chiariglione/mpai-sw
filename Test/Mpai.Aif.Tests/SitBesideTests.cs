using System.Text.Json.Nodes;
using Mpai.Mmm.Client;
using Mpai.Mmm.Server;
using Xunit;

namespace Mpai.Aif.Tests;

// "SIT DOWN NEXT TO ME" (2027-01-01): of the free seats of the room, the one at the side; a whole row taken, the next.
[Trait("Group", "Fast")]
public sealed class SitBesideTests
{
    private static List<JsonObject> SeatsOf(string room) => World.Load(Repository.Root)["buildings"]!.AsArray().SelectMany(b => b!["rooms"]!.AsArray()).OfType<JsonObject>()
        .First(r => (string?)r["id"] == room)["seats"]!.AsArray().OfType<JsonObject>().ToList();
    private static string Chosen(string room, string human, params string[] taken)
    {
        var seats = SeatsOf(room); var h = seats.First(q => ((string)q["id"]!).EndsWith("-" + human));
        return ((string)AUserAgent.FromBeside(seats.Where(q => q != h && !taken.Any(t => ((string)q["id"]!).EndsWith("-" + t))), (double)h["x"]!, (double)h["y"]!, (double)h["yaw"]!).First()["id"]!).Split('-')[^1];
    }

    [Theory]
    [InlineData("Theatre-Auditorium", "S41", "", "S42")]                  // at the aisle: the only one beside
    [InlineData("Theatre-Auditorium", "S38", "S37", "S39")]
    [InlineData("Theatre-Auditorium", "S38", "S39", "S37")]
    [InlineData("Theatre-Auditorium", "S38", "S37 S39", "S36 S40")]       // both taken: the next of the same row, not the one in front
    [InlineData("Apt-Living", "S1", "", "S2")]
    [InlineData("Apt-Living", "S3", "", "S2")]
    public void TheSeatAtTheSide(string room, string human, string taken, string one) => Assert.Contains(Chosen(room, human, taken.Split(' ', StringSplitOptions.RemoveEmptyEntries)), one.Split(' '));
}
