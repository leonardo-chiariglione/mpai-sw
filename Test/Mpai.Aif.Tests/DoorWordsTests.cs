using System.Text.Json.Nodes;
using Mpai.Pgm;
using Xunit;

namespace Mpai.Aif.Tests;

// "GO TO THE LIBRARY" (2026-12-26): the model labelled it "walk up to the door", and the A-User answered "I do not know how to: be next to the door, inside".
public sealed class DoorWordsTests
{
    private sealed class SaysDoor : ILanguageModel
    {
        public Task<string> AnswerAsync(string system, string user, JsonObject schema) => Task.FromResult("{\"part1\":\"go_to_door\"}");
    }

    [Theory]
    [InlineData("go to the library", false)]
    [InlineData("walk to the door", true)]
    public async Task OnlyAnOrderThatSpeaksOfADoorIsAboutOne(string order, bool taken)
        => Assert.Equal(taken, await OrderGoal.Of(new SaysDoor(), order, new PgmAim.Session("m", "u", "s")) is not null);
}
