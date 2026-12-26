using Mpai.Pgm;
using Xunit;

namespace Mpai.Aif.Tests;

// "ALREADY THERE" (2026-12-26): told to walk to the Library while in it, an A-User asked "Shall I?" instead of saying that it was there.
public sealed class AlreadyThereTests
{
    private static System.Text.Json.Nodes.JsonObject Goal => new() { ["Objectives"] = new System.Text.Json.Nodes.JsonArray(new System.Text.Json.Nodes.JsonObject()) };
    private static string? Said(string at, string target) => PlnAim.AlreadyThere(Goal, [$"perform (x) MM-Animate At \"{target}\""],
        [["within", "Apt-Studio-S3", "Apt-Studio"], ["within", "Library", "MI"], ["within", "Pete-Leo-Persona", at]], "Pete");

    [Theory]
    [InlineData("Library", "Library", "I am already in the library.")]
    [InlineData("Apt-Studio-S3", "Apt-Studio", "I am already in the studio.")]
    [InlineData("Library", "Apt-Studio", null)]
    public void AnAUserInThePlaceSaysSo(string at, string target, string? said) => Assert.Equal(said, Said(at, target));
}
