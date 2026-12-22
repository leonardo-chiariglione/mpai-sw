using System.Text.Json.Nodes;
using AIF.Controller;
using Mpai.Core;
using Xunit;

namespace Mpai.Aif.Tests;

// The Acoustic Profile states the early and the late reflection time together: one said alone is kept and the other is asked for (2026-12-22).
public class AsmReflectionTimeTests
{
    private static readonly AimPortReader Ports = JsiRig.Ports(JsiRig.Jsi);

    private static async Task<(JsonNode? Reflectivity, string? Said, string Raw)> Say(Mpai.Mmc.Jsi.JsiAimProcessor jsi, string words)
    {
        var answer = await jsi.ProcessAsync(JsiRig.Say(Ports, words, JsiRig.Context(JsiRig.Scene())));
        return (JsiRig.CommandOf(answer, Ports)?["UserCommandRQ"]?["ModifiedScene"]?["AcousticProfile"]?["Reflectivity"]?[0], JsiRig.FactsOf(answer, Ports), "answer: " + string.Join(" || ", answer.Ports.Values));
    }

    [Theory]
    [InlineData("set the early reflection time to 0.02 s", "late", "0.3 s")]
    [InlineData("set the early reflection time to 0.02 s", "late", "0.3")]
    [InlineData("set the early reflection time to 0.02", "late", "set the late reflection time to 0.3 seconds")]
    [InlineData("set the late reflection time to 0.3 s", "early", "0.02 seconds")]
    [InlineData("Late reflection time 0.3s.", "early", "it is 0.02")]
    public async Task TheOtherTimeIsAskedForAndTheAnswerCompletesTheCommand(string first, string asked, string then)
    {
        var jsi = JsiRig.Processor((_, _, _) => Task.FromResult("{\"Problem\":\"the model was asked\"}"), JsiRig.Jsi, false, true);
        var question = await Say(jsi, first);
        Assert.Null(question.Reflectivity);
        Assert.Contains($"What is the {asked} reflection time?", question.Said);
        var done = await Say(jsi, then);
        Assert.True(done.Reflectivity is not null, done.Said ?? done.Raw);
        Assert.Equal(0.02, (double)done.Reflectivity!["EarlyReflectionTime"]!);
        Assert.Equal(0.3, (double)done.Reflectivity!["LateReflectionTime"]!);
    }

    [Fact]
    public async Task AnotherCommandEndsTheQuestion()
    {
        var jsi = JsiRig.Processor((_, _, _) => Task.FromResult("{\"Problem\":\"the model was asked\"}"), JsiRig.Jsi, false, true);
        await Say(jsi, "set the early reflection time to 0.02 s");
        await Say(jsi, "set the diffusion to 0.6");
        Assert.Null((await Say(jsi, "0.3")).Reflectivity);
    }
}
