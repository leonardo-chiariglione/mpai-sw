using System.Text.Json.Nodes;
using Mpai.Mmm.Client;
using Mpai.Mmm.Server;

namespace Mpai.Aif.Tests;

// EVERY PLACE WHERE A USER TAKES A POSITION TO ACT ASKS THE SERVICE THAT HOLDS IT (N-105, RULES.md W1, W28): what it may be told, one test for each kind of thing asked, and what it may not.
[Collection("MmmMeeting")]
public class ActingAsksTests
{
    private static Task<JsonObject?> Ask(MmmItemPoVTests.Town t, string who, string what) => SpatialServices.AskForAsync(t.Http, t.M, who, what);
    private static List<string> Ids(JsonObject? answer, string list, string key) => answer![list]!.AsArray().Select(x => (string)x![key]!).ToList();
    private static List<JsonObject> Seats(JsonObject? plan) => plan!["Rooms"]!.AsArray().SelectMany(r => r!["Seats"]!.AsArray()).Select(s => s!.AsObject()).ToList();

    // persons, cars and things by name: which there are (the User then asks each one's Point of View)
    [Fact]
    public async Task ThingsAreListedToWhoMayKnowThemWithoutTheirPositions()
    {
        await using var t = await MmmItemPoVTests.Town.OpenAsync();
        t.Put("Owner-Persona", t.Living, 0, 0);
        var own = await Ask(t, "Owner", "items");
        Assert.Contains("Owner-Persona", Ids(own, "Items", "ID"));
        Assert.Contains("Friend-Persona", Ids(own, "Items", "ID"));                                  // in the Square, which is public
        Assert.All(own!["Items"]!.AsArray(), i => Assert.False(i!.AsObject().ContainsKey("X")));
    }

    // doors: where a User walks to, turns to or rings
    [Fact]
    public async Task TheDoorsAreToldWithTheirKeeper()
    {
        await using var t = await MmmItemPoVTests.Town.OpenAsync();
        var doors = (await Ask(t, "Owner", "doors"))!["Doors"]!.AsArray().Select(d => d!.AsObject()).ToList();
        var square = (string)t.World_["square"]!["id"]!;
        var mine = Spatial.Rooms(t.M, t.World_, "Owner", t.Home).Select(r => (string)r!["Door"]!).ToList();
        Assert.All(mine, id => Assert.Contains(doors, d => (string?)d["id"] == id));
        Assert.All(doors, d => Assert.True(d["x"] is not null && d["y"] is not null));
        Assert.All(doors, d => Assert.Equal((string?)d["from"] == square ? Geometry.Service : Spatial.Buildings, (string?)d["Keeper"]));
    }

    // seats: where a User sits, and whether another sits there (the A-Users, the desk, the show, the meeting, "sit" nearby)
    [Fact]
    public async Task ASeatSaysWhetherAnotherSitsThereAndNotOneself()
    {
        await using var t = await MmmItemPoVTests.Town.OpenAsync();
        var two = Seats(await Ask(t, "Owner", "plan")).Where(s => ((string)s["id"]!).StartsWith(t.Home, StringComparison.Ordinal)).Select(s => (string)s["id"]!).Take(2).ToList();
        Assert.Equal(2, two.Count);
        t.M.MoveOut("Owner-Persona", two[0]); t.M.MoveOut("Friend-Persona", two[1]);
        var seats = Seats(await Ask(t, "Owner", "plan")).ToDictionary(s => (string)s["id"]!, s => (bool)s["Taken"]!);
        Assert.False(seats[two[0]]);
        Assert.True(seats[two[1]]);
    }

    // somebody elsewhere in the MMM, where the asker has no Right: nothing is told, by any question
    [Fact]
    public async Task TheWhereaboutsOfAUserElsewhereAreRefused()
    {
        await using var t = await MmmItemPoVTests.Town.OpenAsync();
        t.Put("Owner-Persona", t.Living, 0, 0);
        Assert.Equal(Spatial.Refused, await t.Ask("Friend", "pov Owner-Persona"));
        Assert.Null(await Ask(t, "Friend", "pov Owner-Persona"));
        Assert.DoesNotContain("Owner-Persona", Ids(await Ask(t, "Friend", "items"), "Items", "ID"));
        Assert.DoesNotContain(t.Living, Ids(await Ask(t, "Friend", "plan"), "Rooms", "Room"));
    }

    // a program that only speaks to the M-Instance over the network (the CAV's, the taxi's, the meeting's Secretary) asks as its own Process, and nothing of the asking is left behind
    [Fact]
    public async Task AProgramOutsideAsksAsItsOwnProcess()
    {
        await using var t = await MmmItemPoVTests.Town.OpenAsync();
        var me = new MmmClient(t.Http, "Owner", t.M.TokenOf("Owner"));
        var answer = await SpatialServices.AskForAsync(me, "pov Friend-Persona");
        Assert.Equal((2.0, 2.0), (Pov.Of(answer)!.X, Pov.Of(answer)!.Y));
        await Task.Delay(500);
        Assert.Empty(t.M.InboxWithSenders("Owner"));
        Assert.Empty(t.M.InboxWithSenders(Spatial.Access));
    }

    // the taxi ride: whether its User is on a car is asked, and a ride going on is taken up from the answer
    [Fact]
    public async Task ARideGoingOnIsFoundFromTheUsersPointOfView()
    {
        await using var t = await MmmItemPoVTests.Town.OpenAsync();
        var vehicle = PersonalCavs.VehicleOf("Owner");
        t.M.AddItem(vehicle, "OSD-3DO-V1.5", "Owner", "MVS", 8, 8);
        var rides = new Rides(t.M, t.Http, Repository.Root, () => null, () => null);
        Assert.False((bool)(await rides.GetAsync("Friend", 0))["aboard"]!);
        t.M.MoveOut("Owner-Persona", vehicle);
        var state = await rides.GetAsync("Owner", 0);
        Assert.True((bool)state["aboard"]!, state.ToJsonString());
        Assert.Equal(vehicle, (string?)state["taxi"]);
    }
}
