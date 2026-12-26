using System.Text.Json.Nodes;
using Mpai.Pgm;
using Xunit;

namespace Mpai.Aif.Tests;

// "LEAVE THE APARTMENT AND STAND IN FRONT OF THE ENTRANCE DOOR" (2026-12-26): one place, outside, whatever the model calls the second part.
public sealed class InFrontOfTheDoorTests
{
    private sealed class Says(params string[] labels) : ILanguageModel
    {
        public Task<string> AnswerAsync(string system, string user, JsonObject schema) =>
            Task.FromResult(new JsonObject((schema["properties"] as JsonObject)!.Select((p, i) => KeyValuePair.Create(p.Key, (JsonNode?)labels[i]))).ToJsonString());
    }

    [Theory]
    [InlineData("stand_outside", "go_to_door")]
    [InlineData("go_to_door", "go_to_door")]
    public async Task ItIsOutsideAndNothingElse(string first, string second)
    {
        var made = await OrderGoal.Of(new Says(first, second), "leave the apartment and stand in front of the entrance door", new PgmAim.Session("MI1", "UE1", "s-1"));
        Assert.Equal(new[] { "stand_outside" }, made!.Asked);
    }
}
