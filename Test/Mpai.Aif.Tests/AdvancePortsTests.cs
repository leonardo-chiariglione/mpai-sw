using System.Text.Json.Nodes;
using AIF.Controller;
using Mpai.Aif.Api;

namespace Mpai.Aif.Tests;

// THE PORTS OF AN EXCHANGE (N-92, 2026-12-21; the AIF V3.0 audit, section 3). Advance answers NO_SUCH_PORT for a datum at an Input Port the Module does not
// declare, and TYPE_NOT_ACCEPTED for one whose Header is of another Data Type, as InputWrite does, and writes nothing; the MAS client asks for the Output Ports the Module's L3 declares, by Data Type and Port Number.
public class AdvancePortsTests
{
    private static ControllerApi Api() => new(ControllerTests.Amds, Path.Combine(ControllerTests.Amds, "no-settings.json"), new TestAims());

    [Fact]
    public void ADatumForAnInputPortTheModuleDoesNotDeclareIsRefused()
    {
        using var api = Api();
        Assert.Equal(AifError.OK, api.StartFlow("1TST-RTE-V1.0-I01", out var rte));
        Assert.Equal(AifError.NoSuchPort, api.Advance(rte, [new ControllerApi.Datum(ControllerTests.Text, "x"), new ControllerApi.Datum(ControllerTests.Text, 9, "y")]).Error);
        Assert.Equal(AifError.NoSuchPort, api.Advance(rte, [new ControllerApi.Datum("TST-NON-V1.0", "y")]).Error);
        Assert.Equal(AifError.TypeNotAccepted, api.Advance(rte, [new ControllerApi.Datum(ControllerTests.Text, "{\"Header\":\"TST-NON-V1.0\"}")]).Error);
        var right = api.Advance(rte, [new ControllerApi.Datum(ControllerTests.Text, "x")]);
        Assert.Equal(AifError.OK, right.Error);
        Assert.NotNull(right.ByType(ControllerTests.Text, 1));
        api.StopFlow(rte);
    }

    [Fact]
    public void TheOutputPortsAreReadFromTheL3()
    {
        Assert.Equal([("TST-TXT-V1.0", 1), ("TST-TXT-V1.0", 2)], Mpai.Mas.Client.RemoteControllerApi.DeclaredOutputs(ControllerTests.Amds, "1TST-RTE-V1.0-I01"));

        // a Port with no number is the n-th of its Data Type; a Port of a list of Data Types counts once for each; Inputs are not asked for
        var folder = Path.Combine(Path.GetTempPath(), "declared-outputs-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(folder);
        var l3 = new JsonObject
        {
            ["ExternalPorts"] = new JsonArray(
                new JsonObject { ["Direction"] = "Input",  ["DataType"] = "OSD-BTO-V1.5" },
                new JsonObject { ["Direction"] = "Output", ["DataType"] = "OSD-BTO-V1.5" },
                new JsonObject { ["Direction"] = "Output", ["DataType"] = "OSD-BTO-V1.5" },
                new JsonObject { ["Direction"] = "Output", ["DataType"] = new JsonArray("OSD-BSO-V1.5", "OSD-BTO-V1.5") },
                new JsonObject { ["Direction"] = "Output", ["DataType"] = "PAF-PAV-V1.6", ["PortNumber"] = 3 })
        };
        File.WriteAllText(Path.Combine(folder, "1XXX-YYY-V1.0-I01.json"), l3.ToJsonString());
        Assert.Equal([("OSD-BTO-V1.5", 1), ("OSD-BTO-V1.5", 2), ("OSD-BSO-V1.5", 1), ("OSD-BTO-V1.5", 3), ("PAF-PAV-V1.6", 3)],
                     Mpai.Mas.Client.RemoteControllerApi.DeclaredOutputs(folder, "1XXX-YYY-V1.0-I01"));
        Assert.Null(Mpai.Mas.Client.RemoteControllerApi.DeclaredOutputs(folder, "1XXX-ZZZ-V1.0-I01"));      // no L3: the client probes
        Directory.Delete(folder, true);
    }
}
