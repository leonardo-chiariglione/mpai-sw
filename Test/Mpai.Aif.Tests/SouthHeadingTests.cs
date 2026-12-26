using System.Text.Json.Nodes;
using Mpai.Mmm;
using Mpai.Mmm.Server;
using Xunit;

namespace Mpai.Aif.Tests;

// WALKING DUE SOUTH (2026-12-26): the direction came out as -180 and the walk was refused: OSD-OOR allows above -180, at most 180.
public sealed class SouthHeadingTests
{
    [Theory]
    [InlineData(0.0, -5.0, 180)]
    [InlineData(-0.0, -5.0, 180)]
    [InlineData(1e-15, -5.0, 180)]
    [InlineData(0.0, 5.0, 0)]
    [InlineData(-3.0, 0.0, 90)]
    [InlineData(3.0, 0.0, -90)]
    public void EveryDirectionOfAWalkIsAllowed(double dx, double dy, double yaw)
    {
        Assert.Equal(yaw, MInstance.Heading(dx, dy), 6);
        var attitude = DoorUseCase.Attitude("SA-s", 0, 0, 0);
        attitude["Orientation"]!["Orientation"] = new JsonArray(MInstance.Heading(dx, dy), 0.0, 0.0);
        Assert.Null(new Schemas(Repository.Schemas).Check(attitude));
    }
}
