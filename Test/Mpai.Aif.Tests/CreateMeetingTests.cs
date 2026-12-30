using System.Text.Json.Nodes;
using Mpai.Mmm;
using Mpai.Mmm.Client;
using Mpai.Mmm.Server;

namespace Mpai.Aif.Tests;

// CREATEMEETING (2026-12-10): a Process everybody registered may call (2026-12-30): the MMM Chair without limit, anybody else for at most 15 minutes, one meeting at a time.
[Trait("Group", "Fast")]
[Collection("MmmMeeting")]
public class CreateMeetingTests
{
    [Fact]
    public async Task TheChairCreatesAndAParticipantIsRefusedWhileTheRoomIsTaken()
    {
        var m = new MInstance(Repository.Schemas) { RequireCredentials = true, ManagerEmail = "chair@example.com" };
        World.Setup(m, Repository.Root);
        m.Catalogue = new HashSet<string>(["Female_Adult_01", "Male_Adult_01"], StringComparer.Ordinal);
        var app = MmmServer.Build(m, "http://127.0.0.1:0");
        await app.StartAsync();
        try
        {
            using var http = new HttpClient { BaseAddress = new Uri(app.Urls.First()) };
            var meeting = new MeetingServices(http, m);
            await meeting.StartAsync();
            var sent = new List<(string To, string Body, string? Reply)>();      // no real mail: what would be sent is kept
            var process = new CreateMeetingProcess(http, m, meeting, Path.Combine(Repository.Root, "AllApps", "MMM", "Registry", "people.json"), (to, subject, body, reply) => sent.Add((to, body, reply)), "https://mmm.example");
            process.Start();

            string? chairToken = null;
            async Task<string> Ask2(string what)
            {
                var id = "CreateMeeting-ask-2-" + Guid.NewGuid().ToString("N")[..6];
                Assert.InRange((await new MmmClient(http, "DoraVerdi", chairToken).PerformAsync("MM-Send", Uc2.C(id, to: CreateMeetingProcess.ID, with: [Taxis.Message(id, what)]))).Http, 200, 299);
                await process.PumpAsync();
                return Taxis.TextOf(m.Get(CreateMeetingProcess.ID + "-reply-" + id)?.Body);
            }

            async Task<string> Ask(string user, string email, string what, string model = "Female_Adult_01")
            {
                var profile = new JsonObject
                {
                    ["Header"] = "MMM-PPR-V3.0", ["MInstanceID"] = "MI1", ["humanID"] = user + "-human", ["PersonalProfileID"] = "Profile-" + user,
                    ["PersonalProfile"] = new JsonObject
                    {
                        ["AccountLevel"] = "Participant", ["Credential"] = "secret1",
                        ["Data"] = new JsonArray(new JsonObject { ["FirstName"] = user, ["LastName"] = "Test", ["Organisation"] = "MPAI", ["Email"] = email }),
                        ["Processes"] = new JsonArray(new JsonObject { ["ProcessIDOrProcess"] = new JsonArray(new JsonObject { ["ProcessID"] = user }), ["PersonaIDOrPersona"] = new JsonArray(new JsonObject { ["PersonaID"] = user + "-Persona", ["PersonaChoice"] = model }) })
                    }
                };
                var entered = await new MmmClient(http, user + "-human", null).PerformAsync("Register", new Complements { With = [profile] });
                Assert.True(entered.Http == 201, entered.Http + " " + System.Text.Json.JsonSerializer.Serialize(entered.Response));
                chairToken ??= entered.Tokens[user];
                var client = new MmmClient(http, user, entered.Tokens[user]);
                var id = "CreateMeeting-ask-" + user;
                Assert.InRange((await client.PerformAsync("MM-Send", Uc2.C(id, to: CreateMeetingProcess.ID, with: [Taxis.Message(id, what)]))).Http, 200, 299);
                await process.PumpAsync();
                return Taxis.TextOf(m.Get(CreateMeetingProcess.ID + "-reply-" + id)?.Body);
            }

            Assert.Equal("form", await Ask("DoraVerdi", "chair@example.com", "create;ask"));
            // the words an A-User carries in a Workflow (2026-12-17): the guests, the time it starts, how long it lasts
            var first = await Ask2("create;guests=bruno@example.com;start=2099-01-01T22:00:00Z;hours=1;secretary=me;title=Notice");
            Assert.Contains("is created, starts 2099-01-01 22:00 UTC", first);
            Assert.Equal(DateTimeOffset.Parse("2099-01-01T23:00:00Z"), meeting.EndsAt);
            Assert.Equal("MMM meeting: Notice", "MMM meeting: " + meeting.Title);
            Assert.Equal("bruno@example.com", Assert.Single(sent).To);
            var done = await Ask2("create;{\"Guests\":\"anna@example.com\",\"Mail\":\"send\",\"User\":\"Pete\",\"Message\":\"Please read the draft.\"}");
            Assert.Contains("Pete sent 1 invitation", done);
            var mail = sent[1];
            Assert.Equal(("anna@example.com", "chair@example.com"), (mail.To, mail.Reply));
            Assert.Contains("I am Pete", mail.Body);
            Assert.Contains("Please read the draft.", mail.Body);
            Assert.StartsWith("refused", await Ask("ElioBlu", "bruno@example.com", "create;ask", "Male_Adult_01"));
        }
        finally { await app.StopAsync(); }
    }

    // ANYBODY ELSE HOLDS 15 MINUTES AT MOST (2026-12-30); the MMM Chair's meeting takes the place of somebody else's
    [Fact]
    public async Task AParticipantsMeetingLasts15MinutesAndGivesWayToTheChairs()
    {
        var m = new MInstance(Repository.Schemas) { RequireCredentials = false, ManagerEmail = "chair@example.com" };
        World.Setup(m, Repository.Root);
        m.AddUser("Elio", "Elio-human"); m.AddUser("Dora", "Dora-human");
        var app = MmmServer.Build(m, "http://127.0.0.1:0");
        await app.StartAsync();
        try
        {
            using var http = new HttpClient { BaseAddress = new Uri(app.Urls.First()) };
            var meeting = new MeetingServices(http, m);
            await meeting.StartAsync();
            var process = new CreateMeetingProcess(http, m, meeting, Path.Combine(Repository.Root, "AllApps", "MMM", "Registry", "people.json"));
            process.Start();
            var n = 0;
            async Task<string> Ask(string user, string what)
            {
                var id = "CreateMeeting-ask-" + user + "-" + ++n;
                Assert.InRange((await new MmmClient(http, user, m.TokenOf(user)).PerformAsync("MM-Send", Uc2.C(id, to: CreateMeetingProcess.ID, with: [Taxis.Message(id, what)]))).Http, 200, 299);
                await process.PumpAsync();
                return Taxis.TextOf(m.Get(CreateMeetingProcess.ID + "-reply-" + id)?.Body);
            }

            Assert.Equal("form;minutes=15", await Ask("Elio", "create;ask"));
            var theirs = await Ask("Elio", "create;guests=bruno@example.com;start=2099-01-01T22:00:00Z;hours=3;title=Short");
            Assert.Contains("it lasts 15 minutes", theirs);
            Assert.Equal(DateTimeOffset.Parse("2099-01-01T22:15:00Z"), meeting.EndsAt);
            m.ManagerEmail = null;
            Assert.StartsWith("refused", await Ask("Dora", "create;ask"));
        }
        finally { await app.StopAsync(); }
    }

    // A SECOND MEETING WITHOUT RESTARTING THE SERVER (2026-12-24): after a meeting is closed, a new one is created with its Secretary, and people are seated again
    [Fact]
    public async Task AfterAMeetingIsClosedANewOneCanBeHeld()
    {
        var m = new MInstance(Repository.Schemas) { RequireCredentials = true, ManagerEmail = "chair@example.com" };
        World.Setup(m, Repository.Root);
        m.Catalogue = new HashSet<string>(["Female_Adult_01", "Medical_Male_01"], StringComparer.Ordinal);
        var app = MmmServer.Build(m, "http://127.0.0.1:0");
        await app.StartAsync();
        try
        {
            using var http = new HttpClient { BaseAddress = new Uri(app.Urls.First()) };
            var meeting = new MeetingServices(http, m) { SecretaryOnCreation = true };
            meeting.PreinviteEmails(["chair@example.com"]);          // the chair convenes, as on Thalia
            await meeting.StartAsync();
            var process = new CreateMeetingProcess(http, m, meeting, Path.Combine(Repository.Root, "AllApps", "MMM", "Registry", "people.json"));
            process.Start();

            JsonObject Profile(string user, string model, bool account) => new()
            {
                ["Header"] = "MMM-PPR-V3.0", ["MInstanceID"] = "MI1", ["humanID"] = "Dora-human", ["PersonalProfileID"] = "Profile-" + user,
                ["PersonalProfile"] = new JsonObject
                {
                    ["AccountLevel"] = "Participant", ["Credential"] = "secret1",
                    ["Data"] = new JsonArray(new JsonObject { ["FirstName"] = "Dora", ["LastName"] = "Test", ["Organisation"] = "MPAI", ["Email"] = "chair@example.com" }),
                    ["Processes"] = new JsonArray(new JsonObject { ["ProcessIDOrProcess"] = new JsonArray(new JsonObject { ["ProcessID"] = user }), ["PersonaIDOrPersona"] = new JsonArray(new JsonObject { ["PersonaID"] = user + "-Persona", ["PersonaChoice"] = model }) })
                }
            };
            var entered = await new MmmClient(http, "Dora-human", null).PerformAsync("Register", new Complements { With = [Profile("Dora", "Female_Adult_01", true)] });
            Assert.Equal(201, entered.Http);
            var made = await new MmmClient(http, "Dora-human", entered.Tokens["Dora"]).PerformAsync("Register", new Complements { With = [Profile("Pete", "Medical_Male_01", false)] });
            Assert.True(made.Http is 200 or 201, made.Response.PaStatus.Detail);
            var token = made.Tokens.GetValueOrDefault("Dora") ?? entered.Tokens["Dora"];
            var dora = new MmmClient(http, "Dora", token);
            Assert.Equal(200, (await new MmmClient(http, "Pete", made.Tokens["Pete"]).PerformAsync("MM-Add", Uc2.C("Pete-Persona", at: "MVS", with: Uc2.SpatialAttitude("SA-Pete", 2, 0)))).Http);

            var n = 0;
            async Task<string> HoldAMeeting()
            {
                var ask = "CreateMeeting-ask-" + ++n;
                Assert.InRange((await dora.PerformAsync("MM-Send", Uc2.C(ask, to: CreateMeetingProcess.ID, with: [Taxis.Message(ask, "create;guests=bruno@example.com;secretary=Pete")]))).Http, 200, 299);
                await process.PumpAsync();
                var answer = Taxis.TextOf(m.Get(CreateMeetingProcess.ID + "-reply-" + ask)?.Body);
                await meeting.PumpAsync(); await meeting.PumpAsync();
                var join = "Join-Dora-" + n;
                Assert.InRange((await dora.PerformAsync("MM-Send", Uc2.C(join, to: Meeting.BuildingService, with: Uc2.Message(join, Meeting.JoinText("Dora-Persona"))))).Http, 200, 299);
                await meeting.PumpAsync(); await meeting.PumpAsync();
                return answer + " | " + Meeting.TextOf((await dora.ReadAsync("Seat-" + join)).Item);
            }

            // the chair is in its chair BEFORE the meeting is created, as on Thalia: the Secretary appointed afterwards answers it
            Assert.InRange((await dora.PerformAsync("MM-Send", Uc2.C("Join-Dora-0", to: Meeting.BuildingService, with: Uc2.Message("Join-Dora-0", Meeting.JoinText("Dora-Persona"))))).Http, 200, 299);
            await meeting.PumpAsync(); await meeting.PumpAsync();
            // and Pete's inbox holds what an earlier meeting left there: not read again
            const string old = "Left-Dora-old";
            Assert.InRange((await new MmmClient(http, Meeting.BuildingService, m.TokenOf(Meeting.BuildingService)).PerformAsync("MM-Send", Uc2.C(old, to: "Pete", with: Uc2.Message(old, "left;user=Dora")))).Http, 200, 299);
            var first = await HoldAMeeting();
            Assert.InRange((await dora.PerformAsync("MM-Send", Uc2.C("Ask-Dora-1", to: "Pete", with: Uc2.Message("Ask-Dora-1", "askn:close the meeting")))).Http, 200, 299);
            await meeting.PumpAsync(); await meeting.PumpDialogueAsync();
            Assert.Contains("close the meeting for everybody", Meeting.TextOf((await dora.ReadAsync("Secretary-Dora-1")).Item) ?? "");
            Assert.Contains("Pete is the Secretary", first);
            Assert.Contains("| seat=", first);
            await meeting.EndAsync();
            await meeting.PumpAsync();
            // the meeting is over: what is said to Pete by name goes back to the page, which gives it to the A-User
            Assert.InRange((await dora.PerformAsync("MM-Send", Uc2.C("Ask-Dora-2", to: "Pete", with: Uc2.Message("Ask-Dora-2", "askn:return to my studio and sit")))).Http, 200, 299);
            await meeting.PumpAsync(); await meeting.PumpDialogueAsync();
            Assert.Contains("\"Pass\":true", Meeting.TextOf((await dora.ReadAsync("Secretary-Dora-2")).Item) ?? "");
            var second = await HoldAMeeting();
            Assert.Contains("Pete is the Secretary", second);
            Assert.Contains("| seat=", second);
        }
        finally { await app.StopAsync(); }
    }

    // THE RIGHT TO SEND THE NOTICE (2026-12-17, the user: "an example of the Right granted to Anna to send an email"): an A-User may call CreateMeeting only when its human has given it the Right
    // to send to it; the human's request gives it.
    [Fact]
    public async Task AnAUserSendsToCreateMeetingOnlyWithTheRightItsHumanGaveIt()
    {
        var m = new MInstance(Repository.Schemas) { RequireCredentials = false };
        World.Setup(m, Repository.Root);
        m.AddUser("Leo", "Leo-human"); m.AddUser("Anna-Leo", "Leo-human");
        var app = MmmServer.Build(m, "http://127.0.0.1:0");
        await app.StartAsync();
        try
        {
            using var http = new HttpClient { BaseAddress = new Uri(app.Urls.First()) };
            Assert.False(m.MayDo("Anna-Leo", "MM-Send", null, CreateMeetingProcess.ID));
            var leo = new MmmClient(http, "Leo", m.TokenOf("Leo"));
            var given = await leo.PerformAsync("Rights Change", Uc2.C("Anna-Leo", with: [World.SendPA("Anna-Leo", CreateMeetingProcess.ID), Uc2.Rights("Req-Anna-Leo-Send-CreateMeeting", "May", "Granted", World.SendID("Anna-Leo", CreateMeetingProcess.ID))]));
            Assert.True(given.Http == 200, $"{given.Http} {given.Response.PaStatus.Code} {given.Response.PaStatus.Detail}");
            Assert.True(m.MayDo("Anna-Leo", "MM-Send", null, CreateMeetingProcess.ID));
            Assert.False(m.MayDo("Anna-Leo", "MM-Send", null, "Pete"));
            m.WithdrawRequested("Anna-Leo");
            Assert.False(m.MayDo("Anna-Leo", "MM-Send", null, CreateMeetingProcess.ID));
        }
        finally { await app.StopAsync(); }
    }
}
