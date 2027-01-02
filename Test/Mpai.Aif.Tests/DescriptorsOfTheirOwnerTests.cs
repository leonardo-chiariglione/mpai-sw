using System.Diagnostics;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json.Nodes;

using AIF.Controller;
using Mpai.Aif.Api;
using Mpai.Core;
using Mpai.Mas.Client;

namespace Mpai.Aif.Tests;

// THE DESCRIPTORS OF A PERSON (2027-01-02): Register for access marks them with the account that registered them; that person, and nobody else, sees that they are kept and deletes them. The MAS Service of
// this repository (MPAI_SERVICE_EXE, else its Release build) on port 5112, with two accounts of its own.
[Trait("Group", "Service")]
[Trait("Blocks", "No")]
public class DescriptorsOfTheirOwnerTests
{
    private const string Url = "https://localhost:5112/", Password = "a-password-of-this-test";

    [SkippableFact]
    public async Task OnlyWhoRegisteredThemDeletesThem()
    {
        var root = Repository.Root;
        var exe = Environment.GetEnvironmentVariable("MPAI_SERVICE_EXE") ?? Path.Combine(root, "Apps", "MAS", "Service", "src", "bin", "Release", "net10.0", "MasService.exe");
        Skip.IfNot(File.Exists(exe), "The Service is not built: " + exe);
        Skip.IfNot(File.Exists(Path.Combine(AccessTests.Images, "R.Reagan1.jpg")), $"The photographs of the tests are not in {AccessTests.Images}.");
        var work = Path.Combine(Path.GetTempPath(), "mpai-descriptors-" + Guid.NewGuid().ToString("N"));
        var gallery = Path.Combine(work, "gallery"); var accounts = Path.Combine(work, "accounts");
        Directory.CreateDirectory(gallery); Directory.CreateDirectory(accounts);
        string[] people = ["one@example.com", "two@example.com"];
        File.WriteAllText(Path.Combine(accounts, "accounts.json"), new JsonArray([.. people.Select(p => (JsonNode)new JsonObject { ["Email"] = p, ["Hash"] = Hash(Password), ["Created"] = "2027-01-02T00:00:00+00:00", ["Verified"] = true })]).ToJsonString());
        File.WriteAllLines(Path.Combine(work, "allowed.txt"), people);
        var config = Path.Combine(work, "mas.json");
        File.WriteAllText(config, new JsonObject
        {
            ["ListenUrl"] = Url, ["AppDirectory"] = Path.Combine(root, "Apps"), ["Apps"] = new JsonArray("ACR"), ["AmdDirectory"] = Repository.Amds, ["SettingsPath"] = Path.Combine(root, "AIMs", "aim-settings.json"),
            ["SchemaDirectory"] = Repository.Schemas, ["Gallery"] = gallery, ["ForgetOnClose"] = true, ["RequireSession"] = true, ["AccountsDirectory"] = accounts, ["AllowedEmailsFile"] = Path.Combine(work, "allowed.txt")
        }.ToJsonString());
        var log = new StringBuilder(); var ready = new ManualResetEventSlim();
        using var service = new Process { StartInfo = new ProcessStartInfo(exe, $"\"{config}\"") { WorkingDirectory = root, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true } };
        service.OutputDataReceived += (_, e) => { if (e.Data is null) return; lock (log) log.AppendLine(e.Data); if (e.Data.Contains("[MAS] Listening")) ready.Set(); };
        service.ErrorDataReceived += (_, e) => { if (e.Data is not null) lock (log) log.AppendLine(e.Data); };
        service.Start(); service.BeginOutputReadLine(); service.BeginErrorReadLine();
        try
        {
            Assert.True(ready.Wait(TimeSpan.FromMinutes(3)), "The Service did not start:\n" + log);
            using var http = new HttpClient(new HttpClientHandler { ServerCertificateCustomValidationCallback = HttpClientHandler.DangerousAcceptAnyServerCertificateValidator });
            async Task<string> Enter(string email)
            {
                using var r = await http.PostAsJsonAsync(Url + "MPAI/AIFU/Account/Login", new JsonObject { ["Email"] = email, ["Password"] = Password });
                return (string?)JsonNode.Parse(await r.Content.ReadAsStringAsync())?["Token"] ?? throw new InvalidOperationException(await r.Content.ReadAsStringAsync());
            }
            async Task<(int Count, int Deleted)> Ask(HttpMethod how, string session)
            {
                using var q = new HttpRequestMessage(how, Url + "MPAI/AIFU/Descriptors"); q.Headers.Add("MPAI-Session", session);
                using var r = await http.SendAsync(q); r.EnsureSuccessStatusCode();
                var j = JsonNode.Parse(await r.Content.ReadAsStringAsync())!;
                return ((int)j["Count"]!, (int)j["Deleted"]!);
            }
            var one = await Enter(people[0]); var two = await Enter(people[1]);
            Assert.Equal((0, 0), await Ask(HttpMethod.Get, one));

            using var client = new RemoteControllerApi(Url) { Session = one };
            Assert.Equal(AifError.OK, client.StartFlow("1OSD-ACR-V1.5-I01", out var acr));
            var registered = client.Advance(acr,
                [new("OSD-BVO-V1.5", 1, AccessTests.Face("Leonardo Speaking.jpg")), new("OSD-BSO-V1.5", 1, AccessTests.Voice("My name is Leonardo, and I want to register.", "en_GB-alan-medium")),
                 new("OSD-BTO-V1.5", 2, AccessTests.Text("Leonardo")), new("OSD-BTO-V1.5", 1, AccessTests.Text("You are registered.")), TestAvatar.Datum]);
            Assert.Equal(AifError.OK, registered.Error);
            bool Kept() => Directory.EnumerateFiles(gallery, "*.data").Any();

            Assert.True(Kept());
            Assert.Equal((1, 0), await Ask(HttpMethod.Get, one));
            Assert.Equal((0, 0), await Ask(HttpMethod.Get, two));
            Assert.Equal((0, 0), await Ask(HttpMethod.Delete, two));      // another person deletes nothing of it
            Assert.True(Kept());
            Assert.Equal((0, 1), await Ask(HttpMethod.Delete, one));
            Assert.False(Kept());
            Assert.Equal((0, 0), await Ask(HttpMethod.Get, one));
        }
        finally
        {
            try { service.Kill(entireProcessTree: true); service.WaitForExit(10000); Directory.Delete(work, true); } catch { }
        }
    }

    // as AccountList keeps a password
    private static string Hash(string secret)
    {
        var salt = System.Security.Cryptography.RandomNumberGenerator.GetBytes(16);
        return Convert.ToBase64String(salt) + ":" + Convert.ToBase64String(System.Security.Cryptography.Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(secret), salt, 100_000, System.Security.Cryptography.HashAlgorithmName.SHA256, 32));
    }
}
