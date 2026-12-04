using System.Text.Json.Nodes;
using Mpai.Mmm;
using Mpai.Mmm.Client;
using Microsoft.AspNetCore.Builder;
using Mpai.Mmm.Server;

namespace Mpai.Aif.Tests;

// N-71 (night 2026-12-04): A PERSON IS THE EMAIL, NOT THE FIRST AND LAST NAME ("there could well be another leonardo chiariglione in the world"). The clients propose a humanID made
// from the name; with Accounts the M-Instance decides by the email. Judged: two people of one name with two emails are two Accounts - the second with a distinct identifier, its name
// shown as given; the same person again, whatever identifier its client proposes, is its Account; an Account kept from an earlier run enters by its email and by its name as before;
// a Visitor without an email: as before.
[Trait("Group", "Fast")]
[Collection("MmmMeeting")]
public class MmmEmailIdentityTests
{
    private static JsonObject Profile(string user, JsonObject extra, string? choice = null)
    {
        var pp = (JsonObject)extra.DeepClone();
        pp["Processes"] = new JsonArray(new JsonObject
        {
            ["ProcessIDOrProcess"] = new JsonArray(new JsonObject { ["ProcessID"] = user }),
            ["PersonaIDOrPersona"] = new JsonArray(choice is null ? new JsonObject { ["PersonaID"] = $"{user}-Persona" } : new JsonObject { ["PersonaID"] = $"{user}-Persona", ["PersonaChoice"] = choice })
        });
        return new JsonObject { ["Header"] = "MMM-PPR-V3.0", ["MInstanceID"] = "MI1", ["humanID"] = $"{user}-human", ["PersonalProfileID"] = $"Profile-{user}-human", ["PersonalProfile"] = pp };
    }

    private static JsonObject NewAccount(string first, string last, string mail, string password) => new()
    {
        ["AccountLevel"] = "Participant", ["Credential"] = password,
        ["Data"] = new JsonArray(new JsonObject { ["FirstName"] = first, ["LastName"] = last, ["Organisation"] = "MPAI", ["Email"] = mail })
    };

    private static async Task<(MInstance M, WebApplication App, HttpClient Http)> WorldAsync(JsonObject? state = null)
    {
        var m = new MInstance(Repository.Schemas) { RequireCredentials = true };
        World.Setup(m, Repository.Root);
        m.Catalogue = new HashSet<string>(["Female_Adult_01", "Male_Adult_01", "Male_Adult_02", "Sports_Male_01"], StringComparer.Ordinal);
        if (state is not null) m.RestoreState(state);
        var app = MmmServer.Build(m, "http://127.0.0.1:0");
        await app.StartAsync();
        return (m, app, new HttpClient { BaseAddress = new Uri(app.Urls.First()) });
    }

    private static Task<MmmClient.Result> Register(HttpClient http, string user, JsonObject extra, string? choice = null) =>
        new MmmClient(http, $"{user}-human").PerformAsync("Register", new Complements { With = [Profile(user, extra, choice)] });

    private static string? Took(MmmClient.Result r) => r.Response.Complements?.With?.FirstOrDefault()?.GetValue<string>();

    [Fact]
    public async Task TwoPeopleOfOneNameWithTwoEmailsAreTwoAccounts()
    {
        var (m, app, http) = await WorldAsync();
        try
        {
            var first = await Register(http, "LeonardoChiariglione", NewAccount("Leonardo", "Chiariglione", "leonardo@example.org", "first-password"), "Male_Adult_01");
            Assert.Equal(201, first.Http);
            Assert.Equal("Account-LeonardoChiariglione-human", Took(first));

            // another Leonardo Chiariglione, another email: not asked for the first one's password - an Account of its own, with a distinct identifier
            var second = await Register(http, "LeonardoChiariglione", NewAccount("Leonardo", "Chiariglione", "other.leonardo@example.net", "second-password"), "Male_Adult_02");
            Assert.Equal(201, second.Http);
            Assert.Equal("Account-LeonardoChiariglione2-human", Took(second));
            Assert.True(second.Tokens.ContainsKey("LeonardoChiariglione2"));
            Assert.False(second.Tokens.ContainsKey("LeonardoChiariglione"));
            Assert.Equal("LeonardoChiariglione-human", m.HumanOfEmail("Leonardo@Example.org"));
            Assert.Equal("LeonardoChiariglione2-human", m.HumanOfEmail("other.leonardo@example.net"));
            Assert.Equal("Male_Adult_02", NameOf(m.Get("LeonardoChiariglione2-Persona")?.Model));
            // the name shown stays as given
            Assert.Equal("Leonardo", m.Get("Profile-LeonardoChiariglione2-human")!.Body!["PersonalProfile"]!["Data"]![0]!["FirstName"]!.GetValue<string>());

            // each enters with its own email and password, whatever identifier the client proposes
            var back1 = await Register(http, "LeonardoChiariglione", new JsonObject { ["Credential"] = "first-password", ["Data"] = new JsonArray(new JsonObject { ["Email"] = "leonardo@example.org" }) });
            Assert.Equal(200, back1.Http); Assert.Equal("Account-LeonardoChiariglione-human", Took(back1));
            var back2 = await Register(http, "LeonardoChiariglione", new JsonObject { ["Credential"] = "second-password", ["Data"] = new JsonArray(new JsonObject { ["Email"] = "other.leonardo@example.net" }) });
            Assert.Equal(200, back2.Http); Assert.Equal("Account-LeonardoChiariglione2-human", Took(back2));
            Assert.True(back2.Tokens.ContainsKey("LeonardoChiariglione2"));
            // the second person's password does not open the first one's Account
            var wrong = await Register(http, "LeonardoChiariglione", new JsonObject { ["Credential"] = "second-password", ["Data"] = new JsonArray(new JsonObject { ["Email"] = "leonardo@example.org" }) });
            Assert.Equal(403, wrong.Http);
            // a third of the same name: the next number
            var third = await Register(http, "LeonardoChiariglione", NewAccount("Leonardo", "Chiariglione", "third@example.com", "third-password"), "Female_Adult_01");
            Assert.Equal("Account-LeonardoChiariglione3-human", Took(third));
        }
        finally { await app.DisposeAsync(); Meeting.Reset(); }
    }

    [Fact]
    public async Task TheSamePersonAgainIsItsAccountWhateverTheIdentifierProposed()
    {
        var (_, app, http) = await WorldAsync();
        try
        {
            Assert.Equal(201, (await Register(http, "AnnaRossi", NewAccount("Anna", "Rossi", "anna@example.org", "anna-password"), "Female_Adult_01")).Http);
            // the same email, its name written otherwise ("Anna Maria Rossi"): its Account, entered with its password - not a new one
            var again = await Register(http, "AnnaMariaRossi", NewAccount("Anna Maria", "Rossi", "ANNA@example.org", "anna-password"));
            Assert.Equal(200, again.Http);
            Assert.Equal("Account-AnnaRossi-human", Took(again));
            Assert.True(again.Tokens.ContainsKey("AnnaRossi"));
            // the same email with another password: refused, nothing made
            var other = await Register(http, "AnnaMariaRossi", NewAccount("Anna Maria", "Rossi", "anna@example.org", "not-her-password"));
            Assert.Equal(403, other.Http);
        }
        finally { await app.DisposeAsync(); Meeting.Reset(); }
    }

    [Fact]
    public async Task AnAccountOfAnEarlierRunEntersByItsEmailAndByItsNameAndAVisitorAsBefore()
    {
        JsonObject saved;
        {
            var (m, app, http) = await WorldAsync();
            try
            {
                Assert.Equal(201, (await Register(http, "BrunoBianchi", NewAccount("Bruno", "Bianchi", "bruno@example.org", "bruno-password"), "Male_Adult_01")).Http);
                var visitor = new JsonObject { ["AccountLevel"] = "Visitor", ["Credential"] = "visitor-password", ["Data"] = new JsonArray(new JsonObject { ["FirstName"] = "Carla", ["LastName"] = "Neri" }) };
                Assert.Equal(201, (await Register(http, "CarlaNeri", visitor, "Sports_Male_01")).Http);
                saved = m.SaveState();
            }
            finally { await app.DisposeAsync(); Meeting.Reset(); }
        }
        {
            var (_, app, http) = await WorldAsync(saved);
            try
            {
                var byEmail = await Register(http, "Bruno", new JsonObject { ["Credential"] = "bruno-password", ["Data"] = new JsonArray(new JsonObject { ["Email"] = "bruno@example.org" }) });
                Assert.Equal(200, byEmail.Http); Assert.Equal("Account-BrunoBianchi-human", Took(byEmail));
                var byName = await Register(http, "BrunoBianchi", new JsonObject { ["Credential"] = "bruno-password" });
                Assert.Equal(200, byName.Http); Assert.Equal("Account-BrunoBianchi-human", Took(byName));
                // a Visitor without an email: by its name, as before
                var carla = await Register(http, "CarlaNeri", new JsonObject { ["Credential"] = "visitor-password" });
                Assert.Equal(200, carla.Http); Assert.Equal("Account-CarlaNeri-human", Took(carla));
                // an email that has no Account, entering: there is none (nothing is made without the data of a new Account)
                Assert.NotEqual(200, (await Register(http, "Nobody", new JsonObject { ["Credential"] = "whatever-1", ["Data"] = new JsonArray(new JsonObject { ["Email"] = "nobody@example.org" }) })).Http);
            }
            finally { await app.DisposeAsync(); Meeting.Reset(); }
        }
    }

    private static string? NameOf(string? model) => model is null ? null : Path.GetFileNameWithoutExtension(model);
}
