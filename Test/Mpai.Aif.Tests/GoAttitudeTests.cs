using Mpai.Mmm;
using Mpai.Mmm.Server;
using Xunit;

namespace Mpai.Aif.Tests;

// "GO TO THE STUDIO" (2026-12-26): refused because the position of the move had no Orientation, which OSD-OSA requires; the message spoke of SpherPosition.
public sealed class GoAttitudeTests
{
    [Fact]
    public void TheAttitudeOfAMoveNeedsItsOrientation()
    {
        var schemas = new Schemas(Repository.Schemas);
        var attitude = DoorUseCase.Attitude("SA-go-1", 0, 0, 0);
        Assert.Null(schemas.Check(attitude));
        attitude.Remove("Orientation");
        Assert.NotNull(schemas.Check(attitude));
    }
}
