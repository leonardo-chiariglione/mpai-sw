using System.Text.Json.Nodes;
using Mpai.Mmm;
using Mpai.Mmm.Client;

namespace Mpai.Aif.Tests;

// WHAT MAY BE KNOWN OF THE WORLD (2026-12-24): what is inside a private place is known to whoever owns it, may enter it or is in it; a public place is known to all.
[Trait("Group", "Fast")]
[Trait("Blocks", "Yes")]
[Collection("MmmMeeting")]                       // the world sets the static state of the Meeting: one at a time
public class MmmKnowingTests
{
    private static MInstance World_()
    {
        var m = new MInstance(Repository.Schemas);
        World.Setup(m, Repository.Root);
        m.AddUser("Owner", "human-owner");
        m.AddUser("Stranger", "human-stranger");
        m.AddItem("Owner-Persona", "OSD-3DO-V1.5", "Owner", "MVS", 1, 1);
        m.AddItem("Stranger-Persona", "OSD-3DO-V1.5", "Stranger", "MVS", 2, 2);
        Assert.NotNull(m.AssignHome("Owner"));
        return m;
    }

    private static string[] Ids(MInstance m, string? who) => m.SnapshotFor(who)["Things"]!.AsArray().Select(t => (string)t!["ID"]!).ToArray();

    // An Item of the owner's in the first room of its home.
    private static string Vase(MInstance m)
    {
        var room = m.HomeItemsOf("Owner").First(i => m.Get(i)?.DataType == "MMM-LOC" && i != m.HomeIdOf("Owner"));
        m.AddItem("Owner-Vase", "OSD-3DO-V1.5", "Owner", room, 0, 0, kind: "Object");
        return room;
    }

    [Fact]
    public void AStrangerIsNotToldWhatIsInAHome()
    {
        try
        {
            var m = World_(); var room = Vase(m);
            Assert.Contains("Owner-Vase", Ids(m, "Owner"));
            Assert.DoesNotContain("Owner-Vase", Ids(m, "Stranger"));
            Assert.DoesNotContain("Owner-Vase", Ids(m, null));
            Assert.Contains(room, Ids(m, "Stranger"));                 // the room is on the map...
            var there = m.SnapshotFor("Stranger")["Things"]!.AsArray().OfType<JsonObject>().Single(t => (string?)t["ID"] == room);
            Assert.False(there.ContainsKey("Holder"));                 // ...and whose it is, is not told
        }
        finally { Meeting.Reset(); }
    }

    [Fact]
    public void WhatIsInPublicIsKnownToAll()
    {
        try
        {
            var m = World_();
            Assert.Contains("Owner-Persona", Ids(m, "Stranger"));
            Assert.Contains("Owner-Persona", Ids(m, null));
        }
        finally { Meeting.Reset(); }
    }

    [Fact]
    public void AGuestInTheRoomKnowsWhatIsInIt_AndNoLongerAfterLeaving()
    {
        try
        {
            var m = World_(); var room = Vase(m);
            m.MoveOut("Stranger-Persona", room);
            Assert.Contains("Owner-Vase", Ids(m, "Stranger"));
            m.MoveOut("Stranger-Persona", "MVS");
            Assert.DoesNotContain("Owner-Vase", Ids(m, "Stranger"));
        }
        finally { Meeting.Reset(); }
    }

    [Fact]
    public void APersonAtAnOpenFrontDoorSeesTheRoomBehindIt_AndAnAUserDoesNot()
    {
        try
        {
            var m = World_();
            var home = m.HomeIdOf("Owner")!;
            var hall = m.HomeItemsOf("Owner").First(i => m.Get(i + "-Doorstep") is not null);
            m.AddItem("Owner-Vase", "OSD-3DO-V1.5", "Owner", hall, 0, 0, kind: "Object");
            Assert.DoesNotContain("Owner-Vase", Ids(m, "Stranger"));
            m.MoveOut("Stranger-Persona", hall + "-Doorstep");
            Assert.Contains("Owner-Vase", Ids(m, "Stranger"));
            var door = m.Snapshot()["Things"]!.AsArray().Select(t => m.Get((string)t!["ID"]!)!).First(i => i.Kind == "Door" && i.Leads == hall);
            door.Properties["OpenState"] = JsonValue.Create("Closed");
            Assert.DoesNotContain("Owner-Vase", Ids(m, "Stranger"));
        }
        finally { Meeting.Reset(); }
    }

    [Fact]
    public void TheAudienceSeesTheStage_AndTheSquareDoesNot()
    {
        try
        {
            var m = World_();
            m.AddItem("Actor", "OSD-3DO-V1.5", "Owner", "Theatre-Stage", 0, 0, kind: "Object");
            Assert.DoesNotContain("Actor", Ids(m, "Stranger"));             // from the Square
            m.MoveOut("Stranger-Persona", "Theatre-Auditorium");
            Assert.Contains("Actor", Ids(m, "Stranger"));
        }
        finally { Meeting.Reset(); }
    }

    [Fact]
    public void TheRightsOfAnotherAreNotTold()
    {
        try
        {
            var m = World_(); var room = Vase(m);
            Assert.False(m.MayReadRightsOf("Stranger", "Owner"));
            Assert.True(m.MayReadRightsOf("Owner", "Owner"));
            Assert.Empty(m.RightsOn("Stranger", "Owner-Vase"));
        }
        finally { Meeting.Reset(); }
    }
}
