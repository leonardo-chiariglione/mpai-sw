using System.Text.Json.Nodes;

using Mpai.Pgm;

namespace Mpai.Aif.Tests;

// "OPEN THE DOOR IF A BELL RINGS AND GREET WHOEVER IS AT THE DOOR" (M3313) in the A-User Module, with a language model of the test's. Basic Knowledge finds the Condition and
// does nothing; A-User Control keeps the goal pending and asks Context Description to report the Audio Event; a knock is not reported, a bell is; Basic Knowledge is asked again,
// the Condition held; the Process Actions leave one at a time - MM-Animate of the Persona At the Doorway With the Portable Avatar of the walk, then, when it is answered,
// the Property Change of the Door, then MM-Animate With the Portable Avatar that says "Welcome". The Persona is never moved with MM-Move. All within the schemas of
// PGM-AUA V1.0 (the Condition is in the Constraints of the Goal).
[Trait("Group", "Fast")]
public class PgmConditionTests
{
    private const string Command = "Open the door if a bell rings and greet whoever is at the door.";

    // Answers as a good model should: the Condition while it does not hold; the walk, the door and the greeting when it holds.
    private sealed class ConditionalModel : ILanguageModel
    {
        public List<string> Systems { get; } = new();
        public Task<string> AnswerAsync(string system, string user, JsonObject schema)
        {
            Systems.Add(system);
            // Basic Knowledge's first question: is the command conditional?
            if (schema["properties"]?["condition"] is not null && schema["properties"]?["reply"] is null)
                return Task.FromResult(new JsonObject { ["condition"] = "if a bell rings", ["sound"] = "Bell" }.ToJsonString());
            var held = system.Contains("it has happened now");
            var answer = held
                ? new JsonObject
                {
                    ["reply"] = "Welcome!",
                    ["worldActions"] = new JsonArray(new JsonObject { ["verb"] = "Property Change", ["target"] = "door", ["property"] = "OpenState", ["value"] = "Open" }),
                    ["personaMoves"] = new JsonArray("Doorway")
                }
                : new JsonObject
                {
                    ["reply"] = "I will open the door when the bell rings.",
                    ["worldActions"] = new JsonArray(), ["personaMoves"] = new JsonArray(),
                    ["condition"] = new JsonObject { ["conditional"] = true, ["event"] = "a bell rings", ["sound"] = "Bell" }
                };
            if (schema["properties"]?["functions"] is not null) answer["functions"] = new JsonArray();
            return Task.FromResult(answer.ToJsonString());
        }
    }

    private static JsonObject Sound(string id, byte[] pcm) => new()
    {
        ["Header"] = "OSD-BAO-V1.5", ["BasicAudioObjectID"] = id,
        ["BasicAudioObjectData"] = new JsonArray(new JsonObject { ["Data"] = Convert.ToBase64String(pcm) })
    };

    private static void AssertAnimates(JsonNode pac, string stream, string? at)
    {
        Assert.Equal("MM-Animate", (string?)pac["DescrMetadata"]);
        var c = pac["RQ-Complements"]!.AsArray().OfType<JsonObject>().ToList();
        Assert.Contains(c, x => (string?)x["NilItem"] == "HostPersona");
        Assert.Contains(c, x => (string?)x["WithItem"] == stream);
        if (at is null) Assert.DoesNotContain(c, x => x.ContainsKey("AtItem"));
        else Assert.Contains(c, x => (string?)x["AtItem"] == at);
    }

    private static JsonObject Answer(JsonNode request)
    {
        var rs = (JsonObject)request.DeepClone();
        rs["PAStatus"] = new JsonArray(new JsonObject { ["Ack"] = "Ack" });
        return rs;
    }

}
