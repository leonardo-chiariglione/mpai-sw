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

    // A Right a Process attaches to a Request and does not hold stays at Status=Model; one it holds is made Final.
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
        void Move(JsonObject claim) => Assert.Equal(200, m.Perform("Ann", new ProcessActionRequest { SourceProcessID = "Ann", Action = "MM-Move", Complements = Uc2.C("Ann-Persona", to: "Square", with: [claim]) }).Http);
        Move(Claim("Mine", "Hall"));
        Move(Claim("Not-Mine", "OfficesWing"));
        var held = m.RightsOf("Ann").Select(r => (string)r["RightsID"]!).ToList();
        Assert.Contains("Mine", held);
        Assert.DoesNotContain("Not-Mine", held);
        Assert.False(m.MayDo("Ann", "MM-Move", "Ann-Persona", "OfficesWing"));
    }
}
