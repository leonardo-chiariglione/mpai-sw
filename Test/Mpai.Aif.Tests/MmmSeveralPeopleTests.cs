using System.Text.Json.Nodes;
using Mpai.Mmm;
using Mpai.Mmm.Client;
using Mpai.Mmm.Server;

namespace Mpai.Aif.Tests;

// THE MMM WITH SEVERAL PEOPLE (N-108: the faults of the meeting of 2026-12-31): nobody stands in somebody else, the microphone is asked for in any words, the Secretary's answers are found after the old
// ones are gone.
[Trait("Group", "Fast")]
[Trait("Blocks", "Yes")]
[Collection("MmmMeeting")]
public class MmmSeveralPeopleTests : IDisposable
{
    public void Dispose() => Meeting.Reset();      // the world changes where the meeting of the other tests is

    private static (MInstance M, JsonObject World) Open()
    {
        var m = new MInstance(Repository.Schemas);
        World.Setup(m, Repository.Root);
        return (m, World.Load(Repository.Root));
    }
    private static (double X, double Y) Free(MInstance m, JsonObject world, string asker, string place, double x, double y)
    {
        var f = Spatial.Free(m, world, asker, FormattableString.Invariant($"{place} {x} {y}"));
        Assert.NotNull(f); Assert.Null(f["Full"]);
        return ((double)f["X"]!, (double)f["Y"]!);
    }

    // Ten people arrive where the mall puts everybody: each stands at least 0.9 m from all the others.
    [Theory]
    [InlineData("Mall", 0, 2.5)]
    [InlineData("MeetingRoom", 0, 0)]
    [InlineData("Theatre-Foyer", 0, 0)]
    public void TenPeopleArrivingAtOnePlaceStandApart(string place, double dx, double dy)
    {
        var (m, world) = Open();
        var centre = World.CentreOf(world, place);
        var stand = new List<(double X, double Y)>();
        for (var i = 0; i < 10; i++)
        {
            var user = $"P{i}";
            var (x, y) = Free(m, world, user, place, centre.X + dx, centre.Y + dy);
            foreach (var o in stand) Assert.True(Math.Sqrt((o.X - x) * (o.X - x) + (o.Y - y) * (o.Y - y)) >= Spatial.Apart - 0.01, $"{user} at {x:0.00},{y:0.00} stands in the one at {o.X:0.00},{o.Y:0.00}");
            stand.Add((x, y));
            m.AddItem($"{user}-Persona", "OSD-3DO-V1.5", user, place, x - centre.X, y - centre.Y);
        }
    }

    // In a meeting room nobody is given a place at the table or in a chair.
    [Fact]
    public void NobodyStandsInAChairOfTheMeeting()
    {
        var (m, world) = Open();
        var room = world["buildings"]!.AsArray().OfType<JsonObject>().SelectMany(b => b["rooms"]!.AsArray().OfType<JsonObject>().Select(r => (b, r))).Single(p => (string?)p.r["id"] == "MeetingRoom");
        double rx = (double)room.b["x"]! + (double)room.r["x"]!, ry = (double)room.b["y"]! + (double)room.r["y"]!;
        foreach (var s in room.r["seats"]!.AsArray())
        {
            double sx = rx + (double)s!["x"]!, sy = ry + (double)s["y"]!;
            var (x, y) = Free(m, world, "Guest", "MeetingRoom", sx, sy);
            Assert.True(Math.Sqrt((x - sx) * (x - sx) + (y - sy) * (y - sy)) >= 0.5, $"stands in {s["id"]}");
            Assert.InRange(x, rx - 3.61, rx + 3.61); Assert.InRange(y, ry - 3.11, ry + 3.11);
        }
    }

    // NOTHING IS PUT WHERE SOMETHING IS (W59), by whichever way it comes: MM-Add and MM-Move of Personae, things with no position, a service that moves somebody out. Who walks is left where it walks.
    [Fact]
    public async Task WhateverArrivesIsPutInAFreePlace()
    {
        var m = new MInstance(Repository.Schemas);
        World.Setup(m, Repository.Root);
        var world = World.Load(Repository.Root);
        await using var app = MmmServer.Build(m, "http://127.0.0.1:0");
        await app.StartAsync();
        using var http = new HttpClient { BaseAddress = new Uri(app.Urls.First()) };
        _ = new SpatialServices(http, m, world);
        var people = new List<(MmmClient Who, string Persona)>();
        for (var i = 0; i < 8; i++)
        {
            var name = $"Person{i}"; var persona = $"{name}-Persona";
            var reg = await new MmmClient(http, $"{name}-human").PerformAsync("Register", new Complements { With = [new JsonObject
            {
                ["Header"] = "MMM-PPR-V3.0", ["MInstanceID"] = "MI1", ["humanID"] = $"{name}-human", ["PersonalProfileID"] = $"Profile-{name}",
                ["PersonalProfile"] = new JsonObject { ["Processes"] = new JsonArray(new JsonObject
                {
                    ["ProcessIDOrProcess"] = new JsonArray(new JsonObject { ["ProcessID"] = name }), ["PersonaIDOrPersona"] = new JsonArray(new JsonObject { ["PersonaID"] = persona })
                }) }
            }] });
            Assert.True(reg.Http is 200 or 201, reg.Response.PaStatus.Detail);
            people.Add((new MmmClient(http, name, reg.Tokens[name]), persona));
        }
        (double X, double Y) Where(string id) { var t = m.Snapshot()["Things"]!.AsArray().OfType<JsonObject>().Single(x => (string?)x["ID"] == id); return ((double)t["X"]!, (double)t["Y"]!); }
        static double Far((double X, double Y) a, (double X, double Y) b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));
        void Apart(string what)
        {
            var at = people.Select(p => (p.Persona, P: Where(p.Persona))).ToList();
            foreach (var a in at) foreach (var b in at)
                if (string.CompareOrdinal(a.Persona, b.Persona) < 0) Assert.True(Far(a.P, b.P) >= Spatial.Apart - 0.02, $"{what}: {a.Persona} at {a.P} and {b.Persona} at {b.P}");
        }

        foreach (var (who, persona) in people) Assert.Equal(200, (await who.PerformAsync("MM-Add", Uc2.C(persona, at: "MVS", with: Uc2.SpatialAttitude($"SA-{persona}", 3, 3)))).Http);
        Apart("added at one point of the Square");
        foreach (var (who, persona) in people) Assert.Equal(200, (await who.PerformAsync("MM-Move", Uc2.C(persona, from: "MVS", to: "Mall", with: Uc2.SpatialAttitude($"SB-{persona}", 0, 2.5)))).Http);
        Apart("moved to the mall");
        // who moved is told where it was put
        var last = await people[7].Who.PerformAsync("MM-Move", Uc2.C(people[7].Persona, from: "Mall", to: "MVS", with: Uc2.SpatialAttitude("SC", 30, 60)));
        Assert.DoesNotContain(last.Response.Complements?.With ?? [], w => (string?)w?["Header"] == "OSD-OSA-V1.5");
        last = await people[7].Who.PerformAsync("MM-Move", Uc2.C(people[7].Persona, from: "MVS", to: "Mall", with: Uc2.SpatialAttitude("SD", 0, 2.5)));
        Assert.Contains(last.Response.Complements?.With ?? [], w => (string?)w?["Header"] == "OSD-OSA-V1.5");
        // with no position at all; and put out by a service
        foreach (var (_, persona) in people) m.MoveOut(persona, "Atrium");
        Apart("moved out to the atrium");
        // a thing with no position, among them
        var vase = new JsonObject
        {
            ["Header"] = "OSD-3DO-V1.5", ["MInstanceID"] = "MI1", ["3DModelObjectID"] = "Vase",
            ["3DModelObjectSpaceTime"] = new JsonObject { ["Header"] = "OSD-SPT-V1.5", ["Time"] = new JsonObject { ["Header"] = "OSD-STM-V1.5", ["SimpleTimeID"] = "Vase-T", ["SimpleTimeData"] = new JsonArray(new JsonObject { ["FlagsByte"] = 3, ["StartTime"] = 0, ["EndTime"] = 0, ["AccuracyMode"] = "single", ["AccuracyPlusMinus"] = 1 }) } },
            ["Basic3DModelObjects"] = new JsonArray(new JsonObject { ["B3ObjectIDOrB3Object"] = new JsonArray(new JsonObject
            {
                ["Header"] = "OSD-B3O-V1.5", ["MInstanceID"] = "MI1", ["Basic3DModelObjectID"] = "Vase-Body", ["Basic3DModelObjectData"] = new JsonArray(new JsonObject { ["DataURI"] = "world/vase.glb" })
            }) })
        };
        var put = await people[0].Who.PerformAsync("MM-Add", Uc2.C("Vase", at: "Atrium", with: vase));
        Assert.True(put.Http == 200, put.Response.PaStatus.Detail);
        foreach (var p in people) Assert.True(Far(Where("Vase"), Where(p.Persona)) >= Spatial.Apart - 0.02, $"the vase stands in {p.Persona}");
        // one who walks is not pushed: a step of half a metre is where it was asked
        var from = Where(people[1].Persona); var centre = World.CentreOf(world, "Atrium");
        await people[1].Who.PerformAsync("MM-Move", Uc2.C(people[1].Persona, from: "Atrium", to: "Atrium", with: Uc2.SpatialAttitude("SE", from.X - centre.X + 0.3, from.Y - centre.Y + 0.3)));
        Assert.True(Far(Where(people[1].Persona), (from.X + 0.3, from.Y + 0.3)) < 0.02);
        await app.StopAsync();
    }

    // Not in a car, a wall, a counter or a chair.
    [Fact]
    public void ThePlaceOfAThingIsNotFree()
    {
        var (m, world) = Open();
        m.AddItem("Taxi-9", "OSD-3DO-V1.5", "Company", "MVS", 10, 60, kind: "Object");
        var origin = World.CentreOf(world, "MVS");
        var (x, y) = Free(m, world, "Guest", "MVS", origin.X + 10, origin.Y + 60);
        Assert.True(Math.Sqrt(Math.Pow(x - origin.X - 10, 2) + Math.Pow(y - origin.Y - 60, 2)) >= 1.3, "stands in the taxi");
        var mall = world["buildings"]!.AsArray().OfType<JsonObject>().Single(b => (string?)b["id"] == "Mall");
        foreach (var s in mall["solids"]!.AsArray())
        {
            double x0 = (double)s![0]!, y0 = (double)s[1]!, x1 = (double)s[2]!, y1 = (double)s[3]!;
            (x, y) = Free(m, world, "Guest", "Mall", (x0 + x1) / 2, (y0 + y1) / 2);
            Assert.False(x > x0 && x < x1 && y > y0 && y < y1, $"{x:0.00},{y:0.00} is in the solid {s.ToJsonString()}");
        }
    }

    [Theory]
    [InlineData("turn my mike on", "On")]
    [InlineData("pete, turn my microphone on", "On")]
    [InlineData("pete switch my mike on", "On")]
    [InlineData("Paul, switch the microphone on", "On")]
    [InlineData("Pete, open my microphone", "On")]
    [InlineData("turn on panos mic", "On")]
    [InlineData("turn on panos mic in the meeting room", "On")]
    [InlineData("Pete turn on panos mic in the meeting room", "On")]
    [InlineData("Pete, open the mic", "On")]
    [InlineData("Secretary, unmute me", "On")]
    [InlineData("mute me", "Off")]
    [InlineData("Thalia, turn the microphone off", "Off")]
    [InlineData("Pete, close my mic", "Off")]
    [InlineData("Pete, go to the microphone", null)]
    [InlineData("where is the microphone?", null)]
    public void TheMicrophoneIsAskedForInAnyWords(string words, string? asked) => Assert.Equal(asked, SecretaryRequests.Microphone(words));

    // The answers 1 to 6 were discarded: the next after none is 7, and the last is 9.
    [Fact]
    public void TheAnswersOfTheSecretaryAreFoundAfterTheOldOnesAreGone()
    {
        var (m, _) = Open();
        foreach (var n in new[] { 7, 8, 9 }) m.AddLocation($"Secretary-Leo-{n}", holder: Meeting.BuildingService);      // any Item: the name is what is read
        Assert.Equal((7, 9), m.Numbered("Secretary-Leo-", 0));
        Assert.Equal((9, 9), m.Numbered("Secretary-Leo-", 8));
        Assert.Equal((null, 9), m.Numbered("Secretary-Leo-", 9));
        Assert.Equal((null, 0), m.Numbered("Secretary-Anna-", 0));
    }
}
