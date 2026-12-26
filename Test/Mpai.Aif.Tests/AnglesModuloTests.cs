using System.Text.Json.Nodes;
using Mpai.Mmm;
using Mpai.Mmm.Server;
using Xunit;

namespace Mpai.Aif.Tests;

// "CHANGE THE SCHEMA, ALL THREE MODULO 360" (2026-12-26): any number of degrees is a yaw, a pitch or a roll.
public sealed class AnglesModuloTests
{
    [Theory]
    [InlineData(560, 100, -180)]
    [InlineData(-540, -270, 720)]
    public void AnyAngleIsAccepted(double yaw, double pitch, double roll)
    {
        var attitude = DoorUseCase.Attitude("SA-m", 0, 0, 0);
        attitude["Orientation"]!["Orientation"] = new JsonArray(yaw, pitch, roll);
        var schemas = new Schemas(Repository.Schemas);
        Assert.Equal("", schemas.Check(attitude) ?? "");
        Assert.Null(schemas.Check((JsonObject)attitude["Orientation"]!.DeepClone()));
    }
}
