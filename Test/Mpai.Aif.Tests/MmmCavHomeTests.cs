using System.Text.Json.Nodes;
using Mpai.Mmm;
using Mpai.Mmm.Client;
using Mpai.Mmm.Server;

namespace Mpai.Aif.Tests;

// EVERY PERSONAL CAV IS IN FRONT OF ITS OWNER'S HOME (2026-12-25).
[Collection("MmmMeeting")]
public class MmmCavHomeTests
{
    [Fact]
    public void EveryHomeHasARoadBeforeItsDoor()
    {
        var world = World.Load(Repository.Root);
        var homes = World.HomesOf(world).Keys.ToList();
        Assert.True(homes.Count > 30);
        foreach (var id in homes)
        {
            var front = World.HomeFront(world, id);
            Assert.NotNull(front);
            var door = world["buildings"]!.AsArray().OfType<JsonObject>().First(b => (string?)b["id"] == id);
            if (id != "Apartment") Assert.InRange((double)door["y"]! - 6 - front!.Value.Y, 3, 12);      // the road or lane just before the villa
        }
    }

    // A CAR STANDS ONLY WHERE NOBODY IS (RULES.md W59, 2026-12-31): what MMM Geometry answers a car, for a car facing east.
    [Fact]
    public void ACarStandsOnlyWhereNobodyIs()
    {
        try
        {
            var m = new MInstance(Repository.Schemas);
            World.Setup(m, Repository.Root);
            var world = World.Load(Repository.Root);
            m.AddUser("Chair", "human-c"); m.AddUser("Renato", "human-r"); m.AddUser("CAV-MyRenato", "human-r"); m.AddUser("CAV-MyChair", "human-c");
            m.AssignHome("Chair"); var villa = m.AssignHome("Renato")!;
            var (x, y) = (World.HomeFront(world, villa)!.Value.X, World.HomeFront(world, villa)!.Value.Y - 1.75);
            var sq = world["square"]!; var (sx, sy) = ((double)sq["x"]!, (double)sq["y"]!);
            bool Clear(string asker, double dx, double dy = 0) => (bool)Spatial.Clear(m, asker, FormattableString.Invariant($"{x + dx} {y + dy} -90"))!["Clear"]!;
            Assert.True(Clear("CAV-MyRenato", 0));
            m.AddItem("CAV-MyOther-Vehicle", "OSD-3DO-V1.5", "CAV-MyChair", "MVS", x - sx, y - sy, kind: "Object");
            Assert.False(Clear("CAV-MyRenato", 0)); Assert.False(Clear("CAV-MyRenato", 5)); Assert.True(Clear("CAV-MyRenato", 6));
            Assert.True(Clear("CAV-MyRenato", 0, 3.5));      // the other lane
            Assert.True(Clear("CAV-MyChair", 0));             // it is not in its own way
            m.AddItem("Persona-X", "OSD-3DO-V1.5", "Chair", "MVS", x + 8 - sx, y - sy, kind: "Persona");
            Assert.False(Clear("CAV-MyRenato", 6)); Assert.True(Clear("CAV-MyRenato", 11.5));
            // sent home when the world starts, a car stands past both
            var other = World.HomeFront(world, m.HomeIdOf("Chair")!)!.Value;
            m.AddItem("CAV-MyRenato-Vehicle", "OSD-3DO-V1.5", "CAV-MyRenato", "MVS", other.X - sx, other.Y - sy, kind: "Object");
            if (PersonalCavs.SendHome(m, world).Contains("CAV-MyRenato-Vehicle"))
                Assert.InRange((double)m.Get("CAV-MyRenato-Vehicle")!.SpatialAttitude!["Position"]!["CartPosition"]![0]! + sx - x, 10, 13);
        }
        finally { Meeting.Reset(); }
    }

    [Fact]
    public void AStrangersCavIsSentToItsOwnersHome_AndACavIsGivenNoHome()
    {
        try
        {
            var m = new MInstance(Repository.Schemas);
            World.Setup(m, Repository.Root);
            var world = World.Load(Repository.Root);
            m.AddUser("Chair", "human-c"); m.AddUser("Renato", "human-r"); m.AddUser("CAV-MyRenato", "human-r");
            m.AssignHome("Chair"); var villa = m.AssignHome("Renato")!;
            Assert.Null(m.AssignHome("CAV-MyRenato"));
            var apartment = World.HomeFront(world, m.HomeIdOf("Chair")!)!.Value;
            m.AddItem("CAV-MyRenato-Vehicle", "OSD-3DO-V1.5", "CAV-MyRenato", "MVS", apartment.X, apartment.Y, kind: "Object");
            var moved = PersonalCavs.SendHome(m, world);
            if (m.HomeIdOf("Chair") == villa) return;
            Assert.Equal(["CAV-MyRenato-Vehicle"], moved);
            var at = m.Get("CAV-MyRenato-Vehicle")!.SpatialAttitude!["Position"]!["CartPosition"]!;
            Assert.Equal(World.HomeFront(world, villa)!.Value.X, (double)at[0]!, 1);
            Assert.Empty(PersonalCavs.SendHome(m, world));
        }
        finally { Meeting.Reset(); }
    }
}
