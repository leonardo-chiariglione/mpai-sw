using System.Text.Json.Nodes;
using Mpai.Mmm;
using Mpai.Mmm.Client;
using Xunit;

namespace Mpai.Aif.Tests;

// "YOUR EYES LOOK AT THE PLACE WHERE THE AVATAR GOES" (2026-12-26): a walk whose Request said "face north" was walked facing north, sideways or backwards.
public sealed class WalkFacingTests
{
    [Fact]
    public async Task AWalkerFacesTheWayItWalks()
    {
        var m = new MInstance(Repository.Schemas);
        Mpai.Mmm.Server.DoorUseCase.Setup(m);
        await using var app = Mpai.Mmm.Server.MmmServer.Build(m, "http://127.0.0.1:0");
        await app.StartAsync();
        using var http = new HttpClient { BaseAddress = new Uri(app.Urls.First()) };
        var host = new MmmClient(http, "Host", m.TokenOf("Host"));
        var thing = () => m.Snapshot()["Things"]!.AsArray().OfType<JsonObject>().First(t => (string?)t["ID"] == "HostPersona");
        var from = ((double)thing()["X"]!, (double)thing()["Y"]!);
        var stream = new JsonObject { ["Header"] = "PAF-PAV-V1.6", ["MInstanceID"] = m.ID, ["PortableAvatarID"] = "pav-walk" };
        var r = await host.PerformAsync("MM-Animate", Uc2.C("HostPersona", at: "Doorway", with: [stream, Mpai.Mmm.Server.DoorUseCase.Attitude("SA-t", 0, 0, 0)]));
        Assert.True(r.Http is >= 200 and < 300, $"{r.Http} {r.Response.PaStatus.Detail}");
        await Task.Delay(300);
        var a = thing(); await Task.Delay(200); var b = thing();
        await app.StopAsync();
        double dx = (double)b["X"]! - (double)a["X"]!, dy = (double)b["Y"]! - (double)a["Y"]!;
        Assert.True(dx != 0 || dy != 0, $"not walking from {from}");
        Assert.Equal(0, ((Math.Atan2(-dx, dy) * 180 / Math.PI - (double)b["Yaw"]!) % 360 + 540) % 360 - 180, 0);      // as angles: -180 is 180
    }
}
