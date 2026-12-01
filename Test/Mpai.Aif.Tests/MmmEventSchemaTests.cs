using System.Text.Json.Nodes;

namespace Mpai.Aif.Tests;

// N-57 (2026-12-01): the Event (MMM-EVT) and Basic Event (MMM-BEV) of MMM-TEC V3.0, extended for the conditions of an A-User - APAs, open fields with Labels, negation in a time
// window, recurrence and Persistence, Comparisons, the Event met with its Bindings. Each example of schemas\MMM4\V3.0\examples is valid; what breaks the schema is not.
[Trait("Group", "Fast")]
public class MmmEventSchemaTests
{
    private static string Examples => Path.Combine(Repository.Schemas, "MMM4", "V3.0", "examples");

    [Fact]
    public void EveryExampleOfAnEventIsValid()
    {
        var files = Directory.GetFiles(Examples, "Event-*.json");
        Assert.True(files.Length >= 4);
        foreach (var f in files)
            Assert.True(PgmRig.Check(JsonNode.Parse(File.ReadAllText(f))!) == "valid", $"{Path.GetFileName(f)}: {PgmRig.Check(JsonNode.Parse(File.ReadAllText(f))!)}");
    }

    [Fact]
    public void WhatTheSchemaDoesNotAllowIsNotValid()
    {
        var e = JsonNode.Parse(File.ReadAllText(Path.Combine(Examples, "Event-LoudAtSixInTheRoom.json")))!.AsObject();
        var wrong = (JsonObject)e.DeepClone();
        wrong["BasicEvent"]!["Comparison"]!["Operator"] = "about";
        Assert.NotEqual("valid", PgmRig.Check(wrong));
        wrong = (JsonObject)e.DeepClone();
        wrong["BasicEvent"]!["Comparison"]!["Label"] = "1st level";          // a Label is a name
        Assert.NotEqual("valid", PgmRig.Check(wrong));
        wrong = (JsonObject)e.DeepClone();
        wrong["Condition"]!["Persistence"]!["Kind"] = "Sometimes";
        Assert.NotEqual("valid", PgmRig.Check(wrong));
        var nested = new JsonObject
        {
            ["Header"] = "MMM-EVT-V3.0", ["EventID"] = "EVT-Both",
            ["EventOrBasicEvent"] = new JsonArray(e.DeepClone(), JsonNode.Parse(File.ReadAllText(Path.Combine(Examples, "Event-NobodyAnswersTheBell.json")))!["BasicEvent"]!.DeepClone())
        };
        Assert.Equal("valid", PgmRig.Check(nested));                       // an Event of an Event and a Basic Event: each matches one of the two (Header required)
    }
}
