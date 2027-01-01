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

    // WHO STANDS IN THE ROAD of a CAV (2026-12-31: a taxi drove through a person): how far ahead the first one is, up to its rear if it is a car; not one on the pavement, not a car in the other lane, not who sits in a car.
    [Fact]
    public void ACavIsToldHowFarAheadSomebodyStandsInTheRoad()
    {
        try
        {
            var m = new MInstance(Repository.Schemas);
            World.Setup(m, Repository.Root);
            var sq = World.Load(Repository.Root)["square"]!; var (sx, sy) = ((double)sq["x"]!, (double)sq["y"]!);
            m.AddUser("Chair", "human-c"); m.AddUser("CAV-X", "human-x");
            void Put(string id, double x, double y, string kind = "Persona") => m.AddItem(id, "OSD-3DO-V1.5", "Chair", "MVS", x - sx, y - sy, kind: kind);
            double? Ahead() => (double?)Spatial.Way(m, "CAV-X", "CAV-X-Vehicle -9 -20 -9 -40 11 -40")!["At"];      // south 20 m, then east 20 m
            Assert.Null(Ahead());
            Put("OnThePavement", -6, -30); Put("CAV-Y-Vehicle", -5.5, -25, "Object"); Put("Seated", -5.1, -25.7);
            Assert.Null(Ahead());
            Put("Later", 3, -40.5); Assert.Equal(32, Ahead()!.Value, 0.2);
            Put("Sooner", -10, -32); Assert.Equal(12, Ahead()!.Value, 0.2);
            Put("Taxi-9", -9, -30, "Object"); Assert.Equal(10 - Spatial.CarHalfLength, Ahead()!.Value, 0.2);
            Assert.Null(Spatial.Way(m, "CAV-X", "1 2"));
        }
        finally { Meeting.Reset(); }
    }

    // WHERE A CALLED CAV IS (2027-01-01): "in front of your home" only when it is; elsewhere the place is named.
    [Fact]
    public void AnOwnerIsToldWhereTheCavReallyIs()
    {
        try
        {
            var m = new MInstance(Repository.Schemas);
            World.Setup(m, Repository.Root);
            var world = World.Load(Repository.Root); var sq = world["square"]!; var (sx, sy) = ((double)sq["x"]!, (double)sq["y"]!);
            m.AddUser("Renato", "human-r"); m.AddUser("CAV-MyRenato", "human-r");
            var front = World.HomeFront(world, m.AssignHome("Renato")!)!.Value; var plaza = Geometry.Named(Geometry.Places(world), "Entrance Plaza")!;
            JsonObject At(double x, double y)
            {
                m.Get("CAV-MyRenato-Vehicle")!.SpatialAttitude = Uc2.SpatialAttitude("SA-t", x - sx, y - sy);
                return PersonalCavs.Standing(m, world, "Renato");
            }
            m.AddItem("CAV-MyRenato-Vehicle", "OSD-3DO-V1.5", "CAV-MyRenato", "MVS", front.X - sx, front.Y - sy, kind: "Object");
            Assert.True((bool)At(front.X, front.Y - 1.75)["atHome"]!); Assert.True((bool)At(front.X + 39, front.Y - 1.75)["atHome"]!);
            var away = At(plaza.X + 6, plaza.Y); Assert.False((bool)away["atHome"]!); Assert.Equal("Your CAV is not in front of your home: it is at the Entrance Plaza.", (string?)away["text"]);
            Assert.Contains("where its last drive ended", (string?)At(plaza.X + 2000, plaza.Y)["text"]);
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
