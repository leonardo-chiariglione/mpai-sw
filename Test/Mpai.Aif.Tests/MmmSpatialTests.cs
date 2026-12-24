using System.Text.Json.Nodes;
using Mpai.Mmm;
using Mpai.Mmm.Client;

namespace Mpai.Aif.Tests;

// ACCESS TO SPATIAL INFORMATION (2026-12-25): Domain Access finds the keeper; each keeper answers only what the asker may know.
[Trait("Group", "Fast")]
[Trait("Blocks", "Yes")]
[Collection("MmmMeeting")]
public class MmmSpatialTests
{
    private static (MInstance M, JsonObject World, string Room) Start()
    {
        var m = new MInstance(Repository.Schemas);
        var world = World.Setup(m, Repository.Root);
        m.AddUser("Owner", "human-owner");
        m.AddUser("Friend", "human-friend");
        m.AddItem("Owner-Persona", "OSD-3DO-V1.5", "Owner", "MVS", 1, 1);
        m.AddItem("Friend-Persona", "OSD-3DO-V1.5", "Friend", "MVS", 2, 2);
        Assert.NotNull(m.AssignHome("Owner"));
        var home = m.HomeIdOf("Owner")!;
        var room = (string)world["buildings"]!.AsArray().OfType<JsonObject>().Single(b => (string?)b["id"] == home)["rooms"]![0]!["id"]!;
        return (m, world, room);
    }

    private static JsonObject? Ask(MInstance m, JsonObject world, string who, string what) => Spatial.Where(m, world, Geometry.Places(world), who, what);

    [Fact]
    public void YouAreToldWhereYourOwnThingIs_AndAnotherIsNot()
    {
        try
        {
            var (m, world, room) = Start();
            m.AddItem("Friend-Bag", "OSD-3DO-V1.5", "Friend", room, 0, 0, kind: "Object");     // the friend's bag, left in the owner's hall
            Assert.Equal(room, (string?)Ask(m, world, "Friend", "Friend-Bag")!["In"]);
            Assert.Equal(Spatial.Items, (string?)Ask(m, world, "Friend", "Friend-Bag")!["Keeper"]);
            Assert.Null(Ask(m, world, "Friend", room));                                         // and nothing else about the room
            Assert.NotNull(Ask(m, world, "Owner", "Friend-Bag"));                               // the owner of the room knows what is in it
            m.AddUser("Third", "human-third");
            Assert.Null(Ask(m, world, "Third", "Friend-Bag"));
        }
        finally { Meeting.Reset(); }
    }

    [Fact]
    public void TheRoomsOfAHomeAreToldToItsOwnerOnly()
    {
        try
        {
            var (m, world, _) = Start();
            var home = m.HomeIdOf("Owner")!;
            Assert.NotEmpty(Spatial.Rooms(m, world, "Owner", home));
            Assert.Empty(Spatial.Rooms(m, world, "Friend", home));
        }
        finally { Meeting.Reset(); }
    }

    [Fact]
    public void APublicPlaceIsToldToAll_ByTheGeometryService()
    {
        try
        {
            var (m, world, _) = Start();
            Assert.Equal(Geometry.Service, (string?)Ask(m, world, "Friend", "Proving Ground")!["Keeper"]);
        }
        finally { Meeting.Reset(); }
    }
}
