using System.Text.Json.Nodes;

namespace Mpai.Aif.Tests;

// N-57 item 9 (a), 2026-12-01: the optional generic field Attributes ({ Attribute: the IRI of the ontology term, Value, Unit }) of the Basic Audio Object and the Basic Visual
// Object of MPAI-OSD V1.5. The examples of schemas\OSD\V1.5\examples are valid; an Attribute without Value, or with a field the schema does not have, is not.
[Trait("Group", "Fast")]
public class OsdAttributesTests
{
    private static JsonObject Example(string name) => JsonNode.Parse(File.ReadAllText(Path.Combine(Repository.Schemas, "OSD", "V1.5", "examples", name)))!.AsObject();

    [Theory]
    [InlineData("BasicAudioObject-Attributes.json", "BasicAudioObjectProperties")]
    [InlineData("BasicVisualObject-Attributes.json", "BasicVisualObjectProperties")]
    public void TheGenericAttributesFieldIsValidAndChecked(string file, string properties)
    {
        var e = Example(file);
        Assert.Equal("valid", PgmRig.Check(e));
        var noValue = (JsonObject)e.DeepClone();
        noValue[properties]!["Attributes"]![0]!.AsObject().Remove("Value");
        Assert.NotEqual("valid", PgmRig.Check(noValue));
        var extra = (JsonObject)e.DeepClone();
        extra[properties]!["Attributes"]![0]!["Quantity"] = "loudness";       // the quantity is the ontology's, not the Data's
        Assert.NotEqual("valid", PgmRig.Check(extra));
        var withoutField = (JsonObject)e.DeepClone();
        withoutField[properties]!.AsObject().Remove("Attributes");              // optional
        Assert.Equal("valid", PgmRig.Check(withoutField));
    }
}
