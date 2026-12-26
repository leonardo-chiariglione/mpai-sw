using System.Text.Json.Nodes;
using Mpai.Mmm;
using Mpai.Mmm.Server;
using Mpai.Pgm;
using Xunit;

namespace Mpai.Aif.Tests;

// "ANNA, ENTERTAIN THE VISITOR WHILE I AM GETTING THERE" (2026-12-26): a Goal of a conversation until the human arrives, said back, and valid.
public sealed class KeepCompanyTests
{
    private sealed class Says(string label) : ILanguageModel
    {
        public Task<string> AnswerAsync(string system, string user, JsonObject schema) =>
            Task.FromResult(new JsonObject((schema["properties"] as JsonObject)!.Select(p => KeyValuePair.Create(p.Key, (JsonNode?)label))).ToJsonString());
    }

    [Theory]
    [InlineData("entertain the visitor while I am getting there")]
    [InlineData("keep the visitor company until I arrive")]
    [InlineData("chat with the visitor")]
    public async Task TheOrderIsAConversationUntilTheHumanArrives(string order)
    {
        var made = await OrderGoal.Of(new Says("other"), order, new PgmAim.Session("MI1", "UE1", "s-1"));
        Assert.NotNull(made);
        Assert.Equal(new[] { "keep_company" }, made!.Asked);
        Assert.Contains("keep the visitor company until you arrive", OrderGoal.ReadBack(made));
        var objective = made.Goal["Objectives"]![0]!;
        Assert.Equal("Visitor", (string?)objective["Converses"]!["With"]!["Label"]);
        Assert.NotNull(objective["Until"]);
        var said = new Schemas(Repository.Schemas).Check(made.Goal);
        if (said is not null) throw new Xunit.Sdk.XunitException(said);
    }
}
