using System.Text.Json.Nodes;
using Mpai.Mmm;
using Mpai.Mmm.Client;
using Mpai.Mmm.Server;

namespace Mpai.Aif.Tests;

// A HOME IS ITS OWNER'S (2026-12-08): the Manager's H-User holds the Rights to the apartment; another User may do there only what the owner gives it a Right for, until withdrawn.
[Trait("Group", "Fast")]
[Collection("MmmMeeting")]
public class MmmHomeRightsTests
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
    public async Task AnotherUserWalksIntoTheApartmentOnlyWhileTheOwnerGivesTheRight()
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
            Assert.Equal("Owner", m.Get("Apt-Hall")!.Holder);
            Assert.Equal("Owner", m.Get("Apt-FrontDoor")!.Holder);
            Assert.Equal("MVS", (string?)m.InfoOf("Owner")!["Location"]);      // its Persona, not one of the doors it now holds
            Assert.Equal(3, (double)m.InfoOf("Owner")!["X"]!);

            Task<MmmClient.Result> Walk() => guest.PerformAsync("MM-Move", Uc2.C("Guest-Persona", to: "Apt-Hall", with: Uc2.SpatialAttitude("SA-G", 0, 0)));
            Assert.Equal(403, (await Walk()).Http);
            Assert.Equal(200, (await owner.PerformAsync("Rights Change", Uc2.C("Guest", with: [World.DoorPA("Guest", "Apt-Hall"), Uc2.Rights("Req-Guest-Walk-Apt-Hall", "May", "Granted", World.DoorID("Guest", "Apt-Hall"))]))).Http);
            Assert.Equal(200, (await Walk()).Http);
            m.WithdrawRequested("Guest");
            Assert.Equal(403, (await Walk()).Http);

            // a door of the home is opened by whoever is at it
            Task<MmmClient.Result> Close() => owner.PerformAsync("Property Change", Uc2.C("Apt-FrontDoor", with: [new JsonObject { ["Header"] = "MMM-IPR-V3.0", ["ItemID"] = "Apt-FrontDoor", ["Properties"] = new JsonArray(new JsonObject { ["Name"] = "OpenState", ["Value"] = "Closed" }) }]));
            Assert.Equal(409, (await Close()).Http);                       // the owner is in the Square
            Assert.Equal(200, (await owner.PerformAsync("MM-Move", Uc2.C("Owner-Persona", to: "Apt-Hall", with: Uc2.SpatialAttitude("SA-O", 0, -4)))).Http);
            Assert.Equal(200, (await Close()).Http);
        }
        finally { http.Dispose(); await app.DisposeAsync(); Meeting.Reset(); }
    }

    // THE RIGHTS OF AN H-USER ARE ITS A-USERS' TOO (2026-12-18): the owner's A-User walks into the owner's home without being given a Right for it, a stranger's A-User does not,
    // and the Right is withdrawn from the A-User by a May Not, which the owner can lift by giving it again.
    [Fact]
    public async Task AnAUserHasTheRightsOfItsHUserUnlessTheyAreWithdrawn()
    {
        var m = new MInstance(Repository.Schemas) { RequireCredentials = true, ManagerEmail = "owner@example.com" };
        World.Setup(m, Repository.Root);
        m.Catalogue = new HashSet<string>(["Female_Adult_01", "Male_Adult_01", "Medical_Male_01", "Medical_Male_02"], StringComparer.Ordinal);
        var app = MmmServer.Build(m, "http://127.0.0.1:0");
        await app.StartAsync();
        var http = new HttpClient { BaseAddress = new Uri(app.Urls.First()) };
        try
        {
            var renewed = new Dictionary<string, string>();
            async Task<MmmClient> Enter(string user, string mail, string model, string? human = null, string? token = null)
            {
                var profile = Profile(user, "Participant", mail, model);
                if (human is not null) { profile["humanID"] = human; profile["PersonalProfileID"] = $"Profile-{human}"; }
                var r = await new MmmClient(http, human ?? $"{user}-human", token).PerformAsync("Register", new Complements { With = [profile] });
                Assert.InRange(r.Http, 200, 201);
                if (human is not null) renewed[human[..^6]] = r.Tokens[human[..^6]];      // registering another Process of the human gives its H-User a new token
                var client = new MmmClient(http, user, r.Tokens[user]);
                Assert.Equal(200, (await client.PerformAsync("MM-Add", Uc2.C($"{user}-Persona", at: "MVS", with: Uc2.SpatialAttitude($"SA-{user}", 3, 0)))).Http);
                return client;
            }
            var owner = await Enter("Owner", "owner@example.com", "Female_Adult_01");
            var mine = await Enter("OwnerA", "owner@example.com", "Medical_Male_01", "Owner-human", m.TokenOf("Owner"));
            owner = new MmmClient(http, "Owner", renewed["Owner"]);
            var guest = await Enter("Guest", "guest@example.com", "Male_Adult_01");
            var theirs = await Enter("GuestA", "guest@example.com", "Medical_Male_02", "Guest-human", m.TokenOf("Guest"));
            guest = new MmmClient(http, "Guest", renewed["Guest"]);
            var services = new MeetingServices(http, m);
            await services.StartAsync();
            await services.PumpAsync();
            Assert.True(m.IsAUser("OwnerA"));
            Assert.True(m.IsAUser("GuestA"));

            Task<MmmClient.Result> Walk(MmmClient who, string persona) => who.PerformAsync("MM-Move", Uc2.C(persona, to: "Apt-Hall", with: Uc2.SpatialAttitude("SA-W", 0, 0)));
            Assert.Equal(403, (await Walk(guest, "Guest-Persona")).Http);               // a stranger has no Right to the home
            Assert.Equal(403, (await Walk(theirs, "GuestA-Persona")).Http);             // nor has its A-User
            Assert.Equal(200, (await Walk(mine, "OwnerA-Persona")).Http);               // the owner's A-User has the owner's, with nothing given to it

            // withdrawn from the A-User by a May Not, it cannot enter; the H-User still can; given again, it can
            Assert.Equal(200, (await mine.PerformAsync("MM-Move", Uc2.C("OwnerA-Persona", to: "MVS", with: Uc2.SpatialAttitude("SA-B", 3, 0)))).Http);
            var nw = (await owner.PerformAsync("Rights Change", Uc2.C("OwnerA", with: [World.DoorPA("OwnerA", "Apt-Hall"), Uc2.Rights("NoWalk-OwnerA", "May Not", "Granted", World.DoorID("OwnerA", "Apt-Hall"))])));
            Assert.True(nw.Http == 200, nw.Response.PaStatus.Detail);
            Assert.Equal(403, (await Walk(mine, "OwnerA-Persona")).Http);
            Assert.Equal(200, (await Walk(owner, "Owner-Persona")).Http);
            Assert.Equal(200, (await owner.PerformAsync("Rights Change", Uc2.C("OwnerA", with: [World.DoorPA("OwnerA", "Apt-Hall"), Uc2.Rights("Walk-OwnerA", "May", "Granted", World.DoorID("OwnerA", "Apt-Hall"))]))).Http);
            Assert.Equal(200, (await Walk(mine, "OwnerA-Persona")).Http);
        }
        finally { http.Dispose(); await app.DisposeAsync(); Meeting.Reset(); }
    }
}
