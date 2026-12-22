using System.Text.Json.Nodes;
using Mpai.Pgm;

namespace Mpai.Aif.Tests;

// THE SPATIAL ATTITUDE OF THE A-USER'S OWN PERSONA (2026-12-21): the User Agent acquires it from the M-Instance and offers it at the boundary of the Autonomous User (OSD-OSA-V1.5).
// A-User Control uses it as the Point of View of the Context it asks for and as the Spatial Output of what A-User Formation forms.
public class PersonaAttitudeTests
{
    private sealed class Silent : ILanguageModel
    {
        public Task<string> AnswerAsync(string system, string user, JsonObject schema) => Task.FromResult("{}");
    }

    private static JsonObject Attitude() => new()
    {
        ["Header"] = "OSD-OSA-V1.5", ["MInstanceID"] = "mi", ["ObjectSpatialAttitudeID"] = "osa-1", ["ObjectID"] = "Persona-Pete",
        ["Position"] = new JsonObject { ["Header"] = "OSD-OPS-V1.5", ["PositionID"] = "pos-1", ["CartPosition"] = new JsonArray(2.0, 3.0, 0.0) },
        ["Orientation"] = new JsonObject { ["Header"] = "OSD-OOR-V1.5", ["OrientationID"] = "ori-1", ["Orientation"] = new JsonArray(90.0, 0.0, 0.0) }
    };

    [Fact]
    public async Task TheAttitudeOfThePersonaIsThePointOfViewOfTheContext()
    {
        var rig = new PgmRig(new Silent());
        rig.Write("OSD-OSA-V1.5", Attitude());
        rig.Write("PGM-HCM-V1.0", PgmRig.HumanCommand());
        await rig.RunAsync();
        var request = JsonNode.Parse(rig.Latest["PGM-UCC-V1.0"])!;
        Assert.Equal("osa-1", (string?)request["Visual"]?["Capture"]?["PointOfView"]?["ObjectSpatialAttitudeID"]);
        Assert.DoesNotContain(rig.Seen, s => s.Verdict != "valid" && (s.DataType == "OSD-OSA-V1.5" || s.DataType == "PGM-UCC-V1.0"));
    }

    [Fact]
    public async Task WithNoAttitudeTheContextIsAskedForAsBefore()
    {
        var rig = new PgmRig(new Silent());
        rig.Write("PGM-HCM-V1.0", PgmRig.HumanCommand());
        await rig.RunAsync();
        var request = JsonNode.Parse(rig.Latest["PGM-UCC-V1.0"])!;
        Assert.Null(request["Visual"]);
    }
}
