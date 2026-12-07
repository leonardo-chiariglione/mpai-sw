using Mpai.Mmm.Server;

namespace Mpai.Aif.Tests;

// "Thalia, invite ... to an MMM meeting today at 16 UTC" (2026-12-07): whom and when she understands. Made-up people; nothing is sent.
[Trait("Group", "Fast")]
public class ThaliaInviteTests
{
    private static readonly ThaliaInvites.Member[] People =
    [
        new("Zoé", "Martin", "Acme", "zoe@example.org"),
        new("Nikos", "Pappas", "Initech", "nikos@example.org"),
        new("Nikos", "Roussos", "Globex", "")
    ];

    [Fact]
    public void ThePeopleAndTheTimeAreRead()
    {
        var d = ThaliaInvites.Read("invite Zoe and Nikos Pappas to an MMM meeting today at 16 UTC", People, new DateTimeOffset(2026, 12, 7, 9, 0, 0, TimeSpan.Zero));
        Assert.Equal(["zoe@example.org", "nikos@example.org"], d.People.Select(p => p.Email));
        Assert.Empty(d.Unknown);
        Assert.Equal(new DateTimeOffset(2026, 12, 7, 16, 0, 0, TimeSpan.Zero), d.WhenUtc);
        Assert.Contains("nothing has been sent", ThaliaInvites.Words(d));
    }

    [Fact]
    public void ANameThatFitsTwoOrNobodyIsAsked()
    {
        var d = ThaliaInvites.Read("invite Nikos and Bruno to a meeting tomorrow at 9:30 UTC", People, new DateTimeOffset(2026, 12, 7, 9, 0, 0, TimeSpan.Zero));
        Assert.Empty(d.People);
        Assert.Equal(["nikos", "bruno"], d.Unknown);
        Assert.Equal(new DateTimeOffset(2026, 12, 8, 9, 30, 0, TimeSpan.Zero), d.WhenUtc);
    }
}
