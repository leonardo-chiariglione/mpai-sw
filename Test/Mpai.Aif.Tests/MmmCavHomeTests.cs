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
