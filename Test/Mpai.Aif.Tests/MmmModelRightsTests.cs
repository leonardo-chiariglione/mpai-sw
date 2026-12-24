using System.Text.Json.Nodes;
using Mpai.Mmm;
using Mpai.Mmm.Client;
using Xunit;

namespace Mpai.Aif.Tests;

// THE MODEL RULES AND MODEL RIGHTS, AS MMM-TEC V3.0 WRITES THEM (2026-12-24): the files under Services/schemas/MMM4/V3.0/models, given as they are to a Process of an
// M-Instance, allow and refuse what their lines say.
public class MmmModelRightsTests
{
    private static string Repo()
    {
        var d = new DirectoryInfo(AppContext.BaseDirectory);
        while (d is not null && !Directory.Exists(Path.Combine(d.FullName, "Services", "schemas"))) d = d.Parent;
        return d!.FullName;
    }

    private static JsonObject Model(string file) =>
        JsonNode.Parse(File.ReadAllText(Path.Combine(Repo(), "Services", "schemas", "MMM4", "V3.0", "models", "ModelRights", file + ".json")))!.AsObject();

    private static MInstance World()
    {
        var m = new MInstance(Path.Combine(Repo(), "Services", "schemas"));
        m.AddService("Ann", "Ann-Persona"); m.AddService("Bob", "Bob-Persona");
        foreach (var place in new[] { "MembersWing", "OfficesWing", "MeetingRoom", "CAV1" }) m.AddLocation(place, holder: "MPAI");
        m.AddLocation("MemberRoom1", holder: "MPAI"); m.Wings["MembersWing"] = ["MembersWing", "MemberRoom1"];
        m.AddLocation("Square", isPublic: true);
        m.AddItem("Ann-Speech", "OSD-BSO-V1.5", "Ann", "Square", 0, 0);
        return m;
    }

    [Fact]
    public void TheModelRulesGiveAnAccountItsPlacesForItsOwnPersona()
    {
        var m = World();
        var rules = new ModelRules(ModelRules.FolderIn(Repo()));
        m.SetStanding("Ann", ModelRules.FilesFor("Participant", ownsHome: false).SelectMany(f => rules.RightsFor(f, "Ann", null)));
        Assert.True(m.MayDo("Ann", "MM-Move", "Ann-Persona", "MemberRoom1"));       // a Right to a wing is a Right to its rooms
        Assert.True(m.MayDo("Ann", "MM-Move", "Ann-Persona", "Square"));            // any public M-Location
        Assert.False(m.MayDo("Ann", "MM-Move", "Bob-Persona", "MemberRoom1"));      // Rights on one's own Persona only
        Assert.False(m.MayDo("Ann", "MM-Move", "Ann-Persona", "OfficesWing"));
        Assert.False(m.MayDo("Bob", "MM-Move", "Bob-Persona", "MemberRoom1"));
    }

    [Fact]
    public void AModelRightIsGivenAsItIs()
    {
        var m = World();
        foreach (var file in new[] { "HomeOwnerAUser", "MeetingChair", "MeetingParticipant", "MeetingSecretary", "Performer", "RemovedParticipant", "SilencedParticipant", "TaxiPassenger" })
            m.SetStanding("Ann", [Model(file)]);                                     // each passes the Rights schema
        m = World(); m.SetStanding("Ann", [Model("TaxiPassenger")]);
        Assert.True(m.MayDo("Ann", "MM-Move", "Ann-Persona", "CAV1"));
        Assert.True(m.MayDo("Ann", "MM-Add", "Ann-Speech", "CAV1"));
        // a meeting's Right carries its period (RightsTime): not held before it
        var during = DateTimeOffset.FromUnixTimeMilliseconds((long)Model("MeetingParticipant")["RightsTime"]!["SimpleTimeData"]![0]!["StartTime"]! + 1000);
        m = World(); m.Clock = () => during.AddDays(-1); m.SetStanding("Ann", [Model("MeetingParticipant")]);
        Assert.False(m.MayDo("Ann", "MM-Move", "Ann-Persona", "MeetingRoom"));
        m = World(); m.Clock = () => during; m.SetStanding("Ann", [Model("MeetingParticipant"), Model("SilencedParticipant")]);
        Assert.True(m.MayDo("Ann", "MM-Move", "Ann-Persona", "MeetingRoom"));
        Assert.False(m.MayDo("Ann", "MM-Add", "Ann-Speech", "MeetingRoom"));        // May Not prevails
        m = World(); m.Clock = () => during; m.SetStanding("Ann", [Model("MeetingParticipant"), Model("RemovedParticipant")]);
        Assert.False(m.MayDo("Ann", "MM-Move", "Ann-Persona", "MeetingRoom"));
    }

    // A Process Action that carries a Right its Process does not hold is not performed; one it holds is made Final.
    [Fact]
    public void ARightAProcessDoesNotHoldIsNotGranted()
    {
        var m = World();
        m.AddLocation("Hall", holder: "Ann");                                       // Ann's own place
        static JsonObject Claim(string id, string place) => new()
        {
            ["Header"] = "MMM-RGT-V3.0", ["MInstanceID"] = "MI1", ["RightsID"] = id,
            ["RightsData"] = new JsonArray(new JsonObject { ["DeonticVerb"] = "May", ["Level"] = "Acquired", ["PAIDOrPA"] = new JsonArray(new JsonObject { ["ProcessAction"] = new JsonObject
            {
                ["Header"] = "MMM-PAC-V3.0", ["MInstanceID"] = "MI1", ["ProcessActionID"] = "MM-Move",
                ["RQ-Complements"] = new JsonArray(new JsonObject { ["NilItem"] = "Persona-1" }, new JsonObject { ["ToItem"] = place }), ["PAStatus"] = new JsonArray()
            } }) })
        };
        int Move(JsonObject claim, string to) => m.Perform("Ann", new ProcessActionRequest { SourceProcessID = "Ann", Action = "MM-Move", Complements = Uc2.C("Ann-Persona", to: to, with: [claim]) }).Http;
        string? Where() => m.Get("Ann-Persona")?.Location;
        Assert.Equal(200, Move(Claim("Mine", "Hall"), "Square"));
        Assert.Equal(403, Move(Claim("Not-Mine", "OfficesWing"), "Hall"));          // Ann may go to the Hall, but not with that Right
        Assert.Equal("Square", Where());
        var held = m.RightsOf("Ann").Select(r => (string)r["RightsID"]!).ToList();
        Assert.Contains("Mine", held);
        Assert.DoesNotContain("Not-Mine", held);
        Assert.False(m.MayDo("Ann", "MM-Move", "Ann-Persona", "OfficesWing"));
    }

    private static JsonObject Line(string id, string action, string nil, string? place = null)
    {
        var complements = new JsonArray(new JsonObject { ["NilItem"] = nil });
        if (place is not null) complements.Add((JsonNode)new JsonObject { ["AtItem"] = place });
        return new JsonObject
        {
            ["Header"] = "MMM-RGT-V3.0", ["MInstanceID"] = "MI1", ["RightsID"] = id,
            ["RightsData"] = new JsonArray(new JsonObject { ["DeonticVerb"] = "May", ["Level"] = "Granted", ["PAIDOrPA"] = new JsonArray(new JsonObject { ["ProcessAction"] = new JsonObject
            { ["Header"] = "MMM-PAC-V3.0", ["MInstanceID"] = "MI1", ["ProcessActionID"] = action, ["RQ-Complements"] = complements, ["PAStatus"] = new JsonArray() } }) })
        };
    }

    private static int Change(MInstance m, string by, string to, JsonObject right) =>
        m.Perform(by, new ProcessActionRequest { SourceProcessID = by, Action = "Rights Change", Complements = Uc2.C(to, with: [right]) }).Http;

    // Rights Change gives only what the giver holds, whether or not the line names a place.
    [Fact]
    public void RightsChangeGivesOnlyWhatTheGiverHolds()
    {
        var m = World();
        m.AddItem("Bob-Speech", "OSD-BSO-V1.5", "Bob", "Square", 0, 0);
        Assert.Equal(403, Change(m, "Ann", "Ann", Line("A", "MM-Add", "Bob-Speech")));             // another's Item, no place
        Assert.Equal(403, Change(m, "Ann", "Ann", Line("B", "MM-Add", "Bob-Speech", "Square")));   // another's Item, at a public place
        Assert.Equal(403, Change(m, "Ann", "Ann", Line("C", "MM-Animate", "Bob-Persona")));
        Assert.Equal(200, Change(m, "Ann", "Bob", Line("D", "MM-Add", "Ann-Speech")));             // Ann's own Item
    }

    // An identifier is used once: not even the Process that gave a Right sends it again, and a Right never takes the identifier of another Item.
    [Fact]
    public void ARightIsNotOverwrittenByAnother()
    {
        var m = World();
        m.AddLocation("Hall", holder: "Ann"); m.AddLocation("Den", holder: "Bob");
        Assert.Equal(200, Change(m, "Ann", "Bob", Line("R", "MM-Add", "Speech Object", "Hall")));
        Assert.Equal(409, Change(m, "Bob", "Bob", Line("R", "MM-Add", "Speech Object", "Den")));
        Assert.Equal(409, Change(m, "Ann", "Bob", Line("R", "MM-Add", "Speech Object", "Hall")));  // the giver again
        Assert.Equal(409, Change(m, "Ann", "Bob", Line("MeetingRoom", "MM-Add", "Speech Object", "Hall")));
    }

    // A Process Action the M-Instance keeps is its creator's: no other reads it, names it in a Right, or sends its identifier.
    [Fact]
    public void AKeptProcessActionIsItsCreatorsAlone()
    {
        var m = World();
        m.AddLocation("Hall", holder: "Ann"); m.AddLocation("Den", holder: "Bob");
        int Send(string by, string to, params JsonNode[] with) => m.Perform(by, new ProcessActionRequest { SourceProcessID = by, Action = "Rights Change", Complements = Uc2.C(to, with: with) }).Http;
        Assert.Equal(200, Send("Ann", "Bob", Uc2.PA("MMM-2DP-V3.0", "MMAdd", "PA-1", ("RQ2", "At", "MLocationID", "Hall")), Uc2.Rights("R-1", "May", "Granted", "PA-1")));
        Assert.True(m.MayRead("Ann", "PA-1"));
        Assert.False(m.MayRead("Bob", "PA-1"));
        Assert.Equal(403, Send("Bob", "Bob", Uc2.Rights("R-2", "May", "Granted", "PA-1")));
        Assert.Equal(409, Send("Bob", "Bob", Uc2.PA("MMM-2DP-V3.0", "MMAdd", "PA-1", ("RQ2", "At", "MLocationID", "Den")), Uc2.Rights("R-3", "May", "Granted", "PA-1")));
    }
}
