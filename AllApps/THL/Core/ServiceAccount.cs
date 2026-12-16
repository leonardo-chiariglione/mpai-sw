using System.Text.Json.Nodes;

// SIGNING IN TO MPAI AS A SERVICE (2026-12-03; the decisions of 2026-12-02): the distributed Thalia - the Remote Profile, which only runs what the Service serves - is used by a
// registered person. The EMAIL is the identity, ONE password serves every Thalia App. Thalia gives the two to the Service once, over https only, and holds the token of the session;
// the password is not sent again until the session ends. Both are kept in Thalia's profile of the person (the password encrypted by Windows), so that at its next start Thalia
// signs in by itself - once: a password that is refused is not tried again by itself, because each wrong one makes this computer wait longer.
sealed class ServiceAccount(HttpClient http, Func<Uri> service, string thaliaData)
{
    public const int MinimumPassword = 8;                 // the Service's (ThaliaAccounts)
    private string? token;
    private string? email;
    private readonly SemaphoreSlim one = new(1, 1);

    private bool unanswered;                              // the last sign-in did not reach the Service

    public Action? SignedOut { get; set; }
    public bool SignedIn => token is not null;
    public string? Email => email;
    // For what Thalia asks the Service in the person's name (header MPAI-Session).
    public string? Session => token;

    private string ProfileFile => Path.Combine(thaliaData, "profile.json");

    private async Task<(int Status, JsonObject Body)> AskAsync(string route, JsonObject given, string? session = null)
    {
        var at = new Uri(service(), "MPAI/AIFU/Account/" + route);
        if (at.Scheme != Uri.UriSchemeHttps) return (0, new JsonObject { ["Message"] = "The address of the Service is not https: the password is not sent." });
        using var request = new HttpRequestMessage(HttpMethod.Post, at) { Content = new StringContent(given.ToJsonString(), System.Text.Encoding.UTF8, "application/json") };
        if (session is not null) request.Headers.Add("MPAI-Session", session);
        try
        {
            using var answer = await http.SendAsync(request);
            JsonObject? body = null;
            try { body = JsonNode.Parse(await answer.Content.ReadAsStringAsync()) as JsonObject; } catch { }
            return ((int)answer.StatusCode, body ?? new JsonObject { ["Message"] = (int)answer.StatusCode == 401 ? "The Service does not accept this Thalia (its access key)." : "The Service does not answer as expected." });
        }
        catch (Exception e) { return (0, new JsonObject { ["Message"] = "The Service does not answer: " + e.GetBaseException().Message.Split('\n')[0] }); }
    }

    public async Task<(bool Ok, string Text, int? Wait)> SignInAsync(string address, string password)
    {
        await one.WaitAsync();
        try
        {
            var (status, body) = await AskAsync("Login", new JsonObject { ["Email"] = address, ["Password"] = password });
            var got = (string?)body["Token"];
            unanswered = status == 0;
            if (status != 200 || got is null) return (false, (string?)body["Message"] ?? "Not signed in.", (int?)body["WaitSeconds"]);
            token = got; email = address.Trim().ToLowerInvariant();
            Keep(address.Trim(), password);
            KeepSession();
            return (true, "You are signed in.", null);
        }
        finally { one.Release(); }
    }

    // At Thalia's start: with what the profile keeps, if it keeps both.
    public async Task SignInFromProfileAsync()
    {
        var p = UserProfile.Read(thaliaData);
        if ((string?)p["signedOut"] == "yes" || (string?)p["email"] is not { Length: > 0 } address) return;
        string? password = null;
        try { password = UserProfile.Password(p); } catch { }
        if (password is null || password.Length < MinimumPassword) return;
        var r = await SignInAsync(address, password);
        Console.WriteLine(r.Ok ? $"  Signed in to the Service as {email}" : $"  Not signed in to the Service: {r.Text}");
        // A Service that was off (it is not on all the time) is asked again; a password it refused is not.
        while (!r.Ok && unanswered && !SignedIn)
        {
            await Task.Delay(TimeSpan.FromSeconds(30));
            if (SignedIn || (string?)UserProfile.Read(thaliaData)["signedOut"] == "yes") return;
            r = await SignInAsync(address, password);
        }
    }

    // A SESSION THE SERVICE NO LONGER KNOWS (N-74: its 12 hours are over, or the Service was restarted): Thalia signs in again by itself with what the profile keeps - once per
    // ended session; a password the Service refuses is not tried again by itself. The new token, or null (the person signs in on the page).
    public async Task<string?> RenewAsync()
    {
        var ended = token;
        await one.WaitAsync();
        try { if (token != ended) return token; }                     // another request has signed in again meanwhile
        finally { one.Release(); }
        var p = UserProfile.Read(thaliaData);
        if ((string?)p["signedOut"] == "yes" || (string?)p["email"] is not { Length: > 0 } address) { Lost(); return null; }
        string? password = null;
        try { password = UserProfile.Password(p); } catch { }
        if (password is null || password.Length < MinimumPassword) { Lost(); return null; }
        var r = await SignInAsync(address, password);
        if (r.Ok) { Console.WriteLine($"  Signed in again to the Service as {email} (the session had ended)"); return token; }
        Lost();
        return null;
        // the session is over and could not be renewed: the page asks the person to sign in (the password is kept: Sign in fills it)
        void Lost() { if (token == ended) { token = null; KeepSession(); } }
    }

    // THE SESSION FOR THE APPS' CLIENTS (N-74): the App client of a run on the Service passes it on (MPAI-Session), read from this file, which follows every sign-in, renewal and
    // sign-out - a client started before a renewal sends the new session. Only the session (12 hours), never the password.
    public string SessionFile => Path.Combine(thaliaData, "service-session.txt");
    private void KeepSession()
    {
        try { Directory.CreateDirectory(thaliaData); if (token is null) File.Delete(SessionFile); else File.WriteAllText(SessionFile, token); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    // A SESSION THAT ENDED WITHOUT BEING USED (N-74): every 10 minutes Thalia asks the Service what it keeps for the person (GET /Private, which needs the session); refused, the session is
    // over (12 hours, or the Service restarted) and Thalia signs in again by itself. A Service that does not answer is left alone.
    public async Task WatchAsync(CancellationToken stop)
    {
        while (!stop.IsCancellationRequested)
        {
            try { await Task.Delay(TimeSpan.FromMinutes(10), stop); } catch (OperationCanceledException) { return; }
            if (token is null) continue;
            var (status, _) = await PrivateAsync(HttpMethod.Get, "");
            if (status == 401) await RenewAsync();
        }
    }

    // WHAT THE SERVICE KEEPS FOR THE PERSON (N-74): GET /Private lists it, DELETE /Private/{App}[/{Key}] deletes it - asked with the session; a session that ended is renewed once.
    public async Task<(int Status, JsonObject Body)> PrivateAsync(HttpMethod method, string path, bool again = true)
    {
        if (token is not { } t) return (401, new JsonObject { ["Message"] = "Sign in first." });
        var at = new Uri(service(), "MPAI/AIFU/Private" + (path.Length > 0 ? "/" + path : ""));
        if (at.Scheme != Uri.UriSchemeHttps) return (0, new JsonObject { ["Message"] = "The address of the Service is not https." });
        using var request = new HttpRequestMessage(method, at);
        request.Headers.Add("MPAI-Session", t);
        try
        {
            using var answer = await http.SendAsync(request);
            JsonObject? body = null;
            try { body = JsonNode.Parse(await answer.Content.ReadAsStringAsync()) as JsonObject; } catch { }
            if ((int)answer.StatusCode == 401 && again && await RenewAsync() is not null) return await PrivateAsync(method, path, false);
            return ((int)answer.StatusCode, body ?? new JsonObject { ["Message"] = "The Service does not answer as expected." });
        }
        catch (Exception e) { return (0, new JsonObject { ["Message"] = "The Service does not answer: " + e.GetBaseException().Message.Split('\n')[0] }); }
    }

    public async Task SignOutAsync()
    {
        if (token is { } t) await AskAsync("Logout", new JsonObject(), t);
        token = null; email = null;
        KeepSession();
        var p = UserProfile.Read(thaliaData);
        p.Remove("password"); p["signedOut"] = "yes";
        Write(p);
        SignedOut?.Invoke();                              // the Apps that were running are stopped
    }

    // The steps that need no session: Register, Confirm, Recover, Reset, AskUnlock, Unlock.
    public async Task<(bool Ok, string Text)> StepAsync(string route, JsonObject given)
    {
        var (status, body) = await AskAsync(route, given);
        return (status == 200, (string?)body["Message"] ?? (status == 200 ? "Done." : "Not done."));
    }

    private void Keep(string address, string password)
    {
        var p = UserProfile.Read(thaliaData);
        p["email"] = address;
        p["password"] = Convert.ToBase64String(MmmAccount.Protect(System.Text.Encoding.UTF8.GetBytes(password)));
        p.Remove("signedOut");
        Write(p);
    }

    private void Write(JsonObject p)
    {
        Directory.CreateDirectory(thaliaData);
        File.WriteAllText(ProfileFile, p.ToJsonString());
    }

    public JsonObject Json() => new() { ["required"] = true, ["signedIn"] = SignedIn, ["email"] = email ?? (string?)UserProfile.Read(thaliaData)["email"] };

    public void Map(WebApplication app)
    {
        // WHAT THE SERVICE KEEPS FOR THE PERSON (N-74), shown in Settings
        app.MapGet("/api/account/private", async () =>
        {
            var (s, b) = await PrivateAsync(HttpMethod.Get, "");
            if (s != 200) return Results.Json(new { ok = false, text = (string?)b["Message"] ?? "The Service did not say." });
            return Results.Json(new { ok = true, used = (long?)b["UsedBytes"], quota = (long?)b["QuotaBytes"], kept = b["Kept"]?.DeepClone() });
        });
        app.MapPost("/api/account/{step}", async (string step, HttpRequest req) =>
        {
            // Only Thalia's own page may ask: a page of another site, open in the same browser, is refused.
            if (req.Headers.Origin.ToString() is { Length: > 0 } origin && !string.Equals(origin, $"{req.Scheme}://{req.Host}", StringComparison.OrdinalIgnoreCase)) return Results.StatusCode(403);
            if (!req.HasJsonContentType()) return Results.BadRequest(new { ok = false, text = "Not a request of Thalia." });
            JsonObject given = new();
            try { given = await JsonNode.ParseAsync(req.Body) as JsonObject ?? new JsonObject(); } catch { }
            string F(string n) => ((string?)given[n] ?? "").Trim();
            string P() => (string?)given["Password"] ?? "";
            switch (step)
            {
                case "signin":
                    var r = await SignInAsync(F("Email"), P());
                    return Results.Json(new { ok = r.Ok, text = r.Text, wait = r.Wait });
                case "signout":
                    await SignOutAsync();
                    return Results.Json(new { ok = true, text = "You are signed out." });
                case "forget":
                {
                    // N-74: the person deletes what the Service keeps for one App, or one thing of it
                    var appName = F("App"); var key = F("Key");
                    if (appName.Length == 0 || appName.Contains('/') || key.Contains('/')) return Results.Json(new { ok = false, text = "Say what to delete." });
                    var (fs, fb) = await PrivateAsync(HttpMethod.Delete, Uri.EscapeDataString(appName) + (key.Length > 0 ? "/" + Uri.EscapeDataString(key) : ""));
                    return Results.Json(new { ok = fs == 200, text = (string?)fb["Message"] ?? (fs == 200 ? "Deleted." : "Not deleted.") });
                }
                case "register" or "confirm" or "recover" or "reset" or "askunlock" or "unlock":
                    var route = step switch { "register" => "Register", "confirm" => "Confirm", "recover" => "Recover", "reset" => "Reset", "askunlock" => "AskUnlock", _ => "Unlock" };
                    var sent = new JsonObject { ["Email"] = F("Email"), ["Code"] = F("Code"), ["Password"] = P() };
                    (bool Ok, string Text) s; var pending = false;
                    if (step is "register" or "confirm")
                    {
                        // an email not yet on the list of invited people: after its code the registration is kept and the person is thanked, not signed in (a message will confirm it)
                        var (rs, rb) = await AskAsync(route, sent);
                        pending = rs == 200 && (bool?)rb["Pending"] == true;
                        s = (rs == 200, (string?)rb["Message"] ?? (rs == 200 ? "Done." : "Not done."));
                    }
                    else s = await StepAsync(route, sent);
                    // A registration confirmed, or a new password set: the person is signed in with it at once.
                    if (s.Ok && !pending && step is "confirm" or "reset" && P().Length > 0)
                    {
                        var after = await SignInAsync(F("Email"), P());
                        return Results.Json(new { ok = after.Ok, text = after.Ok ? s.Text : s.Text + " " + after.Text, wait = after.Wait });
                    }
                    return Results.Json(new { ok = s.Ok, text = s.Text, wait = (int?)null, pending });
                default:
                    return Results.NotFound();
            }
        });
    }
}
