using System.Text.Json.Nodes;
using Mpai.Mmm;
using Mpai.Mmm.Client;
using Mpai.Mmm.Server;

namespace Mpai.Aif.Tests;

// VALIDATE (2026-12-29): a Process learns whether a Process holds the Rights claimed.
[Trait("Group", "Fast")]
[Collection("MmmMeeting")]
public class MmmValidateTests
{
    private static JsonObject Profile(string user, string level, string mail, string model)
    {
        var pp = new JsonObject { ["AccountLevel"] = level, ["Credential"] = "secret-1", ["Data"] = new JsonArray(new JsonObject { ["FirstName"] = user, ["LastName"] = "Rossi", ["Organisation"] = "MPAI", ["Email"] = mail }) };
        pp["Processes"] = new JsonArray(new JsonObject
        {
            ["ProcessIDOrProcess"] = new JsonArray(new JsonObject { ["ProcessID"] = user }),
            ["PersonaIDOrPersona"] = new JsonArray(new JsonObject { ["PersonaID"] = $"{user}-Persona", ["PersonaChoice"] = model })
        });
        return new JsonObject { ["Header"] = "MMM-PPR-V3.0", ["MInstanceID"] = "MI1", ["humanID"] = $"{user}-human", ["PersonalProfileID"] = $"Profile-{user}-human", ["PersonalProfile"] = pp };
    }

    [Fact]
    public async Task AProcessLearnsWhoHoldsTheRightsClaimed()
    {
        var m = new MInstance(Repository.Schemas) { RequireCredentials = true, ManagerEmail = "owner@example.com" };
        World.Setup(m, Repository.Root);
        m.Catalogue = new HashSet<string>(["Female_Adult_01", "Male_Adult_01"], StringComparer.Ordinal);
        var app = MmmServer.Build(m, "http://127.0.0.1:0");
        await app.StartAsync();
        var http = new HttpClient { BaseAddress = new Uri(app.Urls.First()) };
        try
        {
            async Task<MmmClient> Enter(string user, string mail, string model)
            {
                var r = await new MmmClient(http, $"{user}-human").PerformAsync("Register", new Complements { With = [Profile(user, "Participant", mail, model)] });
                Assert.Equal(201, r.Http);
                var client = new MmmClient(http, user, r.Tokens[user]);
                Assert.Equal(200, (await client.PerformAsync("MM-Add", Uc2.C($"{user}-Persona", at: "MVS", with: Uc2.SpatialAttitude($"SA-{user}", 3, 0)))).Http);
                return client;
            }
            var owner = await Enter("Owner", "owner@example.com", "Female_Adult_01");
            var guest = await Enter("Guest", "guest@example.com", "Male_Adult_01");
            var services = new MeetingServices(http, m);
            await services.StartAsync();
            await services.PumpAsync();
            static JsonObject Claim(string id) => new()
            {
                ["Header"] = "MMM-RGT-V3.0", ["MInstanceID"] = "MI1", ["RightsID"] = id,
                ["RightsData"] = new JsonArray(new JsonObject
                {
                    ["DeonticVerb"] = "May", ["Level"] = "Granted",
                    ["PAIDOrPA"] = new JsonArray(new JsonObject { ["ProcessAction"] = new JsonObject
                    {
                        ["Header"] = "MMM-PAC-V3.0", ["MInstanceID"] = "MI1", ["ProcessActionID"] = "MM-Move",
                        ["RQ-Complements"] = new JsonArray(new JsonObject { ["To"] = "Apt-Hall" }), ["PAStatus"] = new JsonArray()
                    } })
                })
            };
            JsonObject About(string who) => new() { ["Header"] = "MMM-AUT-V3.0", ["AuthenticationRequest"] = new JsonObject { ["ClaimedIdentity"] = who } };
            Task<MmmClient.Result> Ask(JsonObject about, string id) => guest.PerformAsync("Validate", new Complements { With = [about, Claim(id)] });
            Assert.Equal(403, (await Ask(About("Guest"), "Claim-1")).Http);
            Assert.Equal(200, (await owner.PerformAsync("Rights Change", Uc2.C("Guest", with: [World.DoorPA("Guest", "Apt-Hall"), Uc2.Rights("Req-Guest-Walk-Apt-Hall", "May", "Granted", World.DoorID("Guest", "Apt-Hall"))]))).Http);
            var two = await Ask(About("Guest"), "Claim-2"); Assert.True(two.Http == 200, System.Text.Json.JsonSerializer.Serialize(two));
            Assert.Equal(200, (await owner.PerformAsync("Validate", new Complements { With = [Claim("Claim-4")] })).Http);      // about itself
            Assert.Equal(404, (await Ask(About("Nobody-Here"), "Claim-3")).Http);
        }
        finally { await app.StopAsync(); }
    }
}
