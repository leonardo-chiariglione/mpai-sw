using System.Net;
using System.Text;

using Mpai.Mas.Server;

namespace Mpai.Aif.Tests;

// N-66 (night 2026-12-03): THALIA'S ACCOUNTS AND THE PERSON'S PRIVATE STORAGE on MPAI as a Service (Apps\MAS\Server\ThaliaAccounts.cs, PrivateStorage.cs). No mail is sent: the codes
// are read from the outbox the Service writes them to. A clock of the test moves time. Judged: registration only with the code sent to the email; the password kept as a salted hash;
// a wrong password makes its guesser wait longer each time, then 6 hours - and the right password is refused meanwhile; the account's own session is not touched; a code by email
// lets the guesser in earlier; a forgotten password replaced through the email; the private storage: one person's area unreadable by another, 250 KB in all, a scene arrangement
// kept from one session to the next, an ACR registration read by HCI for the same person and not for another; the routes refuse http.
[Trait("Group", "Fast")]
[Trait("Blocks", "Yes")]
public class ThaliaAccountsTests : IDisposable
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), "mpai-n66-" + Guid.NewGuid().ToString("N"));
    private DateTimeOffset clock = new(2026, 12, 3, 3, 0, 0, TimeSpan.Zero);
    private readonly OutboxMailSender mail = new();

    private ThaliaAccounts New() => new(Path.Combine(folder, "accounts.json"), mail, () => clock);

    private (ThaliaAccounts Accounts, string Email, string Password) Registered(string email = "anna@example.org", string password = "correct horse")
    {
        var a = New();
        Assert.True(a.Register(email, password).Ok);
        Assert.True(a.Confirm(email, mail.LastCodeTo(email)!).Ok);
        return (a, email, password);
    }

    public void Dispose() { try { Directory.Delete(folder, true); } catch { } }

    [Fact]
    public void TheAccountExistsOnlyWhenTheCodeSentToTheEmailComesBack()
    {
        var a = New();
        Assert.False(a.Register("not an email", "correct horse").Ok);
        Assert.False(a.Register("anna@example.org", "short").Ok);
        Assert.True(a.Register("Anna@Example.org ", "correct horse").Ok);
        Assert.False(a.Exists("anna@example.org"));                                              // not before the code
        Assert.Single(mail.Sent);
        Assert.Equal("anna@example.org", mail.Sent[0].To);
        Assert.False(a.Confirm("anna@example.org", "000000" == mail.LastCodeTo("anna@example.org") ? "111111" : "000000").Ok);
        Assert.True(a.Confirm("anna@example.org", mail.LastCodeTo("anna@example.org")!).Ok);
        Assert.True(a.Exists("anna@example.org"));
        Assert.False(a.Register("anna@example.org", "another one").Ok);                          // the email is taken
        // kept as a salted hash, never as given
        var kept = File.ReadAllText(Path.Combine(folder, "accounts.json"));
        Assert.DoesNotContain("correct horse", kept);
        var hash = (string)System.Text.Json.Nodes.JsonNode.Parse(kept)![0]!["Hash"]!;
        Assert.Equal([16, 32], hash.Split(':').Select(p => Convert.FromBase64String(p).Length));           // salt : PBKDF2-SHA256
        // and found again by a new Service
        Assert.NotNull(New().Login("anna@example.org", "correct horse", "pc").Token);
    }

    [Fact]
    public void ACodeTooLateMakesNoAccount()
    {
        var a = New();
        a.Register("bob@example.org", "correct horse");
        clock += TimeSpan.FromMinutes(16);
        Assert.False(a.Confirm("bob@example.org", mail.LastCodeTo("bob@example.org")!).Ok);
        Assert.False(a.Exists("bob@example.org"));
    }

    [Fact]
    public void WrongPasswordsMakeTheGuesserWaitLongerThenSixHoursAndTheRightOneIsRefusedMeanwhile()
    {
        var (a, email, password) = Registered();
        var (mine, _, _) = a.Login(email, password, "anna's pc");                     // the person's own session
        Assert.NotNull(mine);
        var waits = new List<TimeSpan>();
        for (var i = 0; i < ThaliaAccounts.MaxWrong; i++)
        {
            var (token, _, wait) = a.Login(email, "guess " + i, "guesser");
            Assert.Null(token);
            waits.Add(wait!.Value);
            // trying again before the wait is over is refused without looking at the password
            if (i < ThaliaAccounts.MaxWrong - 1) Assert.Null(a.Login(email, password, "guesser").Token);
            clock += wait.Value;
        }
        Assert.Equal([1, 2, 4, 8], waits.Take(4).Select(w => w.TotalSeconds));
        Assert.Equal(ThaliaAccounts.LockFor, waits[^1]);
        clock -= waits[^1];                                                          // back to the moment of the lock
        clock += TimeSpan.FromHours(5);
        Assert.Null(a.Login(email, password, "guesser").Token);                      // the right password, refused while the guesser is locked
        Assert.NotNull(a.SessionOf(mine));                                           // the person's own session goes on
        Assert.NotNull(a.Login(email, password, "anna's phone").Token);              // and the person enters from elsewhere: nobody is locked out of the account
        clock += TimeSpan.FromHours(1) + TimeSpan.FromSeconds(1);
        Assert.NotNull(a.Login(email, password, "guesser").Token);                   // 6 hours later
    }

    [Fact]
    public void ACodeByEmailLetsTheLockedGuesserTryAgainEarlier()
    {
        var (a, email, password) = Registered();
        for (var i = 0; i < ThaliaAccounts.MaxWrong; i++) { var (_, _, w) = a.Login(email, "x" + i, "pc"); clock += i < ThaliaAccounts.MaxWrong - 1 ? w!.Value : TimeSpan.Zero; }
        Assert.Null(a.Login(email, password, "pc").Token);
        Assert.True(a.AskUnlock(email, "pc").Ok);
        Assert.False(a.Unlock("pc", "999999" == mail.LastCodeTo(email) ? "888888" : "999999").Ok);
        Assert.True(a.Unlock("pc", mail.LastCodeTo(email)!).Ok);
        Assert.NotNull(a.Login(email, password, "pc").Token);
    }

    [Fact]
    public void AForgottenPasswordIsReplacedThroughTheEmailAndEndsTheOldSessions()
    {
        var (a, email, password) = Registered();
        var old = a.Login(email, password, "pc").Token;
        var sent = mail.Sent.Count;
        Assert.True(a.Recover("nobody@example.org").Ok);                            // says nothing of who has an account
        Assert.Equal(sent, mail.Sent.Count);                                       // and sends nothing
        Assert.True(a.Recover(email).Ok);
        Assert.True(a.Reset(email, mail.LastCodeTo(email)!, "a new password").Ok);
        Assert.Null(a.SessionOf(old));
        Assert.Null(a.Login(email, password, "pc").Token);
        Assert.NotNull(a.Login(email, "a new password", "pc2").Token);
    }

    [Fact]
    public void APersonsAreaIsOfThatPersonAndThatAppAnd250KbInAll()
    {
        var store = new PrivateStorage(Path.Combine(folder, "private"));
        Assert.True(store.Put("ASM", "anna@example.org", "scene-Music-Speech.json", Encoding.UTF8.GetBytes("{\"Room\":\"Hall\"}")).Ok);
        Assert.Null(store.Get("ASM", "ASM", "bob@example.org", "scene-Music-Speech.json"));               // another person: nothing
        Assert.Throws<UnauthorizedAccessException>(() => store.Get("MCA", "ASM", "anna@example.org", "scene-Music-Speech.json"));   // another App: refused
        Assert.False(store.Put("MCA", "anna@example.org", "memory.json", [1]).Ok);                        // an App that keeps nothing
        Assert.Throws<ArgumentException>(() => store.Put("ASM", "anna@example.org", "..\\..\\x", [1]));    // no way out of the area
        // 250 KB in all, every App together: refused whole, nothing cut
        Assert.True(store.Put("ACR", "anna@example.org", "descriptors.json", new byte[200 * 1024]).Ok);
        var (ok, message) = store.Put("ASM", "anna@example.org", "big.json", new byte[60 * 1024]);
        Assert.False(ok);
        Assert.Contains("250 KB", message);
        Assert.Null(store.Get("ASM", "ASM", "anna@example.org", "big.json"));
        Assert.True(store.Used("anna@example.org") <= PrivateStorage.Quota);
        // the person sees what is kept, and deletes it
        Assert.Equal(["ACR/descriptors.json", "ASM/scene-Music-Speech.json"], store.List("anna@example.org").Select(k => k.App + "/" + k.Key));
        Assert.True(store.Delete("ACR", "anna@example.org", null));
        Assert.True(store.Put("ASM", "anna@example.org", "big.json", new byte[60 * 1024]).Ok);
    }

    [Fact]
    public void ASceneArrangementSavedInOneSessionIsFoundInTheNextAndHciRecognisesOnlyThePersonWhoRegisteredWithAcr()
    {
        var (a, email, password) = Registered();
        var root = Path.Combine(folder, "private");
        var first = a.Login(email, password, "pc").Token!;
        new PrivateStorage(root).Put("ASM", a.SessionOf(first)!.Email, "scene-Hall.json", Encoding.UTF8.GetBytes("{\"Sounds\":[\"music1\"],\"Room\":\"Hall\"}"));
        new PrivateStorage(root).Put("ACR", a.SessionOf(first)!.Email, "face-voice.json", Encoding.UTF8.GetBytes("{\"Face\":[0.1,0.2]}"));
        a.Logout(first);
        // another session, another Service process: what was kept is there
        var second = New().Login(email, password, "pc").Token;
        Assert.NotNull(second);
        var store = new PrivateStorage(root);
        Assert.Equal("{\"Sounds\":[\"music1\"],\"Room\":\"Hall\"}", Encoding.UTF8.GetString(store.Get("ASM", "ASM", email, "scene-Hall.json")!));
        // HCI reads the descriptors the SAME person registered with ACR - and no other person's
        Assert.NotNull(store.Get("HCI", "ACR", email, "face-voice.json"));
        Assert.Null(store.Get("HCI", "ACR", "bob@example.org", "face-voice.json"));
        Assert.Throws<UnauthorizedAccessException>(() => store.Get("ACR", "HCI", email, "face-voice.json"));
    }

    [Fact]
    public void WithoutMailJsonThereIsNoMailboxAndAnIncompleteOneIsSaid()
    {
        Directory.CreateDirectory(folder);
        var file = Path.Combine(folder, "mail.json");
        Assert.Null(SmtpMailSender.Load(file));
        File.WriteAllText(file, "{\"Host\":\"smtp.example.org\",\"User\":\"a@example.org\"}");
        Assert.Contains("Password", Assert.Throws<InvalidOperationException>(() => SmtpMailSender.Load(file)).Message);
    }

    [Fact]
    public async Task TheRoutesOfTheAccountsRefuseHttp()
    {
        var port = 46100 + Environment.ProcessId % 500;
        var server = new MasServer(new NoModules(), Mpai.Aif.PortData.PortDataCodecs.Default(), $"http://127.0.0.1:{port}")
        { Accounts = New(), Private = new PrivateStorage(Path.Combine(folder, "private")) };
        _ = Task.Run(() => server.RunAsync());                 // as MasBoutTests do: the server ends with the test host
        using var http = new HttpClient();
        HttpResponseMessage? r = null;
        for (var i = 0; i < 50 && r is null; i++)
            try { r = await http.PostAsync($"http://127.0.0.1:{port}/MPAI/AIFU/Account/Login", new StringContent("{\"Email\":\"anna@example.org\",\"Password\":\"correct horse\"}")); }
            catch (HttpRequestException) { await Task.Delay(100); }
        Assert.NotNull(r);
        Assert.Equal(HttpStatusCode.Forbidden, r!.StatusCode);
        Assert.Contains("https only", await r.Content.ReadAsStringAsync());
    }

    private sealed class NoModules : IModuleRunner
    {
        public IReadOnlyList<BoundaryPort> PortsOf(string moduleName) => [];
        public string? Start(string moduleName) => "no Module here";
        public RunResult Run(string moduleName, IReadOnlyDictionary<string, string> inputs) => new();
        public void Stop(string moduleName) { }
    }
}
