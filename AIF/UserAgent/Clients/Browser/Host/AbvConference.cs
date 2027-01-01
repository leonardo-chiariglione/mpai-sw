// THE AVATAR CONFERENCE IN THL WEB (2026-12-20, the user: "build the Avatar Apps for the web").
// The Avatar Conference Server (AVS, Apps\ABV\AVS\Server) is a program of its own: this host starts it for the organiser and stops it, and the front passes the browsers' requests for
// /abv/ to it - only to a person signed in (see AllApps\THL\Web\Caddyfile and /api/abv/check). It listens on this machine only. One conference at a time: the organiser is the person
// who pressed Run on the Avatar Conference Server; the Avatar Conference App (VCA) opens the page of that conference for any other person, with the name registered with Thalia.

using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json.Nodes;

static class AbvConference
{
    public const int Port = 5180;
    private static readonly object Lock = new();
    private static Process? server;
    private static string chairKey = "";
    private static readonly HttpClient Http = new() { BaseAddress = new Uri($"http://127.0.0.1:{Port}/"), Timeout = TimeSpan.FromSeconds(3) };

    public static string Organiser { get; private set; } = "";            // the name registered with Thalia
    public static string? OrganiserEmail { get; private set; }            // who the organiser is, as the Service says

    public static bool Running { get { lock (Lock) return server is { HasExited: false }; } }

    // The program: the published one beside this host (Thalia-web\avs), else the one built in the repository.
    private static string? Program(string root) => new[]
    {
        Path.Combine(root, "Thalia-web", "avs", "Mpai.Abv.Server.dll"),
        Path.Combine(root, "Apps", "ABV", "AVS", "Server", "bin", "Release", "net10.0", "Mpai.Abv.Server.dll")
    }.FirstOrDefault(File.Exists);

    // Starts the conference for this organiser; (true, key) or (false, why).
    public static async Task<(bool Ok, string Text)> Organise(string root, string name, string? email)
    {
        lock (Lock)
        {
            if (server is { HasExited: false })
                return email is not null && email == OrganiserEmail ? (true, chairKey) : (false, $"A conference is open already, organised by {Organiser}. Only one at a time: it can be joined with the Avatar Conference App.");
        }
        var dll = Program(root);
        if (dll is null) return (false, "The Avatar Conference Server is not installed on this machine.");
        var site = Path.Combine(root, "Apps", "ABV", "AVS", "Server");
        if (!Directory.Exists(Path.Combine(site, "wwwroot"))) return (false, "The page of the conference is not installed on this machine.");
        var key = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
        var start = new ProcessStartInfo(Environment.ProcessPath ?? "dotnet") { WorkingDirectory = site, UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
        if (!(Environment.ProcessPath ?? "").EndsWith("dotnet.exe", StringComparison.OrdinalIgnoreCase) && !(Environment.ProcessPath ?? "").EndsWith("dotnet", StringComparison.OrdinalIgnoreCase)) start.FileName = "dotnet";
        start.ArgumentList.Add(dll);
        start.Environment["ABV_PORT"] = Port.ToString();          // this machine only: ABV_LAN is not set
        start.Environment["ABV_CHAIR_KEY"] = key;
        start.Environment["ABV_ORGANISER"] = name;
        start.Environment["ABV_ORGANISER_EMAIL"] = email ?? "";      // the replies to the invitations come to the organiser
        foreach (var inherited in new[] { "ASPNETCORE_URLS", "ASPNETCORE_HTTPS_PORT", "ASPNETCORE_HTTPS_PORTS", "ASPNETCORE_HTTP_PORTS", "DOTNET_URLS" }) start.Environment.Remove(inherited);
        Process p;
        try { p = Process.Start(start)!; } catch (Exception e) { return (false, "The Avatar Conference Server did not start: " + e.Message); }
        p.OutputDataReceived += (_, _) => { }; p.ErrorDataReceived += (_, _) => { }; p.BeginOutputReadLine(); p.BeginErrorReadLine();
        lock (Lock) { server = p; chairKey = key; Organiser = name; OrganiserEmail = email; }
        for (var i = 0; i < 60; i++)                                  // up to 30 s: the server makes its certificate and loads its Modules
        {
            if (p.HasExited) { lock (Lock) server = null; return (false, "The Avatar Conference Server stopped as it started."); }
            if (await Info() is not null) return (true, key);
            await Task.Delay(500);
        }
        Stop();
        return (false, "The Avatar Conference Server did not answer in time.");
    }

    // Is a conference open that a person can join: the server runs and the conference has not ended.
    public static async Task<(bool Open, bool Ended, int People)> State()
    {
        if (!Running) return (false, false, 0);
        if (await Info() is not { } j) return (false, false, 0);
        return ((bool?)j["open"] == true, (bool?)j["ended"] == true, (int?)j["participants"] ?? 0);
    }

    private static async Task<JsonObject?> Info()
    {
        try { return JsonNode.Parse(await Http.GetStringAsync("api/info")) as JsonObject; } catch { return null; }
    }

    public static void Stop()
    {
        Process? p;
        lock (Lock) { p = server; server = null; chairKey = ""; Organiser = ""; OrganiserEmail = null; }
        try { if (p is { HasExited: false }) { p.Kill(true); } } catch { }
        try { p?.Dispose(); } catch { }
    }

    // The page of the conference for a person: what the iframe of Thalia shows. The name is the one registered with Thalia; the chair key only for the organiser.
    public static string Page(string name, string organisation, bool chair) =>
        $"/abv/?name={Uri.EscapeDataString(name)}&org={Uri.EscapeDataString(organisation)}" + (chair && chairKey.Length > 0 ? "&chair=" + chairKey : "");
}
