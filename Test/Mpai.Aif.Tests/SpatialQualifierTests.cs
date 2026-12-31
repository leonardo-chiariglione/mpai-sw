using System.Text.Json;
using System.Text.Json.Nodes;

namespace Mpai.Aif.Tests;

// THE SENSE OF A POSITIVE ROTATION IN A SPATIAL QUALIFIER (TFA-SAQ): one value for the three axes, as before, or one for each of X, Y and Z. In CARLA and Unreal Engine (X forward, Y right, Z up) a
// positive yaw is clockwise and a positive pitch and a positive roll are anticlockwise, seen looking against the axis: one value cannot say it.
[Trait("Group", "Fast")]
[Trait("Blocks", "Yes")]
public class SpatialQualifierTests
{
    [Theory]
    [InlineData("\"Anticlockwise\"", true)]
    [InlineData("\"Clockwise\"", true)]
    [InlineData("{\"X\":\"Anticlockwise\",\"Y\":\"Anticlockwise\",\"Z\":\"Clockwise\"}", true)]
    [InlineData("{\"X\":\"Anticlockwise\",\"Z\":\"Clockwise\"}", false)]
    [InlineData("{\"X\":\"Anticlockwise\",\"Y\":\"Anticlockwise\",\"Z\":\"Left\"}", false)]
    [InlineData("\"Left\"", false)]
    public void ThePositiveRotationIsOneValueOrOneForEachAxis(string positiveRotation, bool valid)
    {
        var qualifier = Mpai.Cav.Ess.EssJson.EnuQualifier("the origin of the map");
        qualifier["Attributes"]!["PositiveRotation"] = JsonNode.Parse(positiveRotation);
        var schema = AIF.Metadata.PublishedSchemas.At(Repository.Schemas)[Path.GetFullPath(Path.Combine(Repository.Schemas, "TFA/V1.5/data/SpatialQualifier.json"))];
        using var doc = JsonDocument.Parse(qualifier.ToJsonString());
        lock (AIF.Metadata.PublishedSchemas.Lock) Assert.Equal(valid, schema.Evaluate(doc.RootElement).IsValid);
    }
}
