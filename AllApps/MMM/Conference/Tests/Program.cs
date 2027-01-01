using Mpai.Mmm.Conference;
// Tests of the conference component with a fake meeting script and a fake world: no MMM is started.
var tmp = Path.Combine(Path.GetTempPath(), "conf-test-" + Guid.NewGuid().ToString("N")[..6]); Directory.CreateDirectory(tmp);
var script = Path.Combine(tmp, "fake-meeting.ps1"); var stop = Path.Combine(tmp, "fake-stop.ps1");
File.WriteAllText(script, "param([string]$Outcome,[string]$Title,[string]$Guests,[string]$ChairEmail,[string]$Chair,[string]$ChairName,[string]$Via,[string]$Mail,[double]$Hours,[string]$Join,[switch]$Stay,[switch]$Spoken,[switch]$Written)\n" +
  "'{\"Address\":\"https://x/viewer\",\"Until\":\"21:30 UTC\",\"Chair\":\"'+$ChairName+'\",\"Invited\":[\"'+$Guests+'\"],\"Title\":\"'+$Title+'\",\"Mails\":[]}' | Set-Content -Path $Outcome\nSet-Content -Path (Join-Path (Split-Path $Outcome) 'args.txt') -Value \"$Chair|$ChairEmail|$Via|$Mail|$Hours|$Join|$Spoken|$Written\"\n");
File.WriteAllText(stop, "'stopped' | Set-Content -Path '" + Path.Combine(tmp, "stopped.txt") + "'\n");
bool world = false; int fails = 0;
void Check(bool ok, string what) { Console.WriteLine((ok ? "PASS  " : "FAIL  ") + what); if (!ok) fails++; }
var svc = new ScriptConferenceService(new ScriptConferenceOptions { Root = tmp, DataFolder = tmp, IsChair = e => e != "guest@example.org", MeetingScript = script, StopScript = stop, PortOpen = _ => Task.FromResult(world) });
var req = new ConferenceRequest { ChairEmail = "ann@example.org", ChairName = "Ann Lee", Title = "Plan", Guests = ["Bob", "Cy"], Hours = 2, Via = "cloudflare", Secretary = "written", Mail = "file" };
Check(!(await svc.StartAsync(req with { ChairEmail = "" })).Ok, "no chair is refused");
Check((await svc.StartAsync(req with { Kind = "abv" })).Status == 400, "abv is refused plainly");
Check((await svc.StartAsync(req with { Hours = 99 })).Status == 400, "hours out of range refused");
var r = await svc.StartAsync(req); Check(r.Ok && r.Id.Length == 8, "start answers at once with an id");
var r2 = await svc.StartAsync(req with { ChairEmail = "bo@example.org" }); Check(r2.Status == 409 && r2.Message.Contains("Ann Lee"), "second conference refused, names the chair: " + r2.Message);
await Task.Delay(1500); Check((await svc.StatusAsync(r.Id))!.State == ConferenceStates.Starting, "starting while the world is not up");
world = true; await Task.Delay(1500);
var i = (await svc.StatusAsync(r.Id))!; Check(i.State == ConferenceStates.Running && i.Address == "https://x/viewer" && i.Title == "Plan", "running with address and title");
Check(File.ReadAllText(Path.Combine(tmp, "conferences", r.Id, "args.txt")).Trim() == "Ann|ann@example.org|cloudflare|file|2|none|False|True", "script got the right arguments: " + File.ReadAllText(Path.Combine(tmp, "conferences", r.Id, "args.txt")).Trim());
Check((await svc.ListAsync("bo@example.org")).Count == 0 && (await svc.ListAsync("ann@example.org")).Count == 1, "a chair lists only their own");
Check(!(await svc.StopAsync(r.Id, "bo@example.org")).Ok, "another person cannot stop it");
var st = await svc.StopAsync(r.Id, "ann@example.org"); Check(st.Ok && File.Exists(Path.Combine(tmp, "stopped.txt")), "its chair stops it (stop script ran)");
world = false;
Check((await svc.StartAsync(req)).Ok, "a new conference can start after the first ended");
// W54: everybody creates a meeting of at most 15 minutes, the MMM Chair one of any length
foreach (var (who, hours, got) in new[] { ("guest@example.org", (double?)2, "0.25"), ("guest@example.org", null, "0.25"), ("guest@example.org", 0.1, "0.1"), ("ann@example.org", 5, "5"), ("ann@example.org", null, "3") })
{
    world = false; var one = new ScriptConferenceService(new ScriptConferenceOptions { Root = tmp, DataFolder = tmp, IsChair = e => e != "guest@example.org", MeetingScript = script, StopScript = stop, PortOpen = _ => Task.FromResult(world) });
    var made = await one.StartAsync(req with { ChairEmail = who, Hours = hours }); var args_ = Path.Combine(tmp, "conferences", made.Id, "args.txt");
    for (var k = 0; k < 40 && !File.Exists(args_); k++) await Task.Delay(250);
    await Task.Delay(200); var given = File.ReadAllText(args_).Split('|')[4];
    Check(made.Ok && given == got && made.Message.Contains("minutes") == who.StartsWith("guest"), $"{who} asks for {hours?.ToString() ?? "no"} hours and is given {given}: {made.Message}");
}
// the Service's desk (phase 3): the relay's protocol over the component
{
    world = false;
    var desk = new Mpai.Mas.Server.ComponentConferenceDesk(new ScriptConferenceService(new ScriptConferenceOptions { Root = tmp, DataFolder = tmp, IsChair = e => e != "guest@example.org", MeetingScript = script, StopScript = stop, PortOpen = _ => Task.FromResult(world) }));
    var (st0, n0) = await desk.AskAsync(HttpMethod.Get, null); Check(st0 == 200 && (string?)n0["State"] == "none", "desk: nothing running");
    var (st1, b1) = await desk.AskAsync(HttpMethod.Post, new System.Text.Json.Nodes.JsonObject { ["ChairEmail"] = "ann@example.org", ["ChairName"] = "Ann", ["Guests"] = "Bob", ["Title"] = "T", ["Hours"] = "1", ["Mode"] = "written", ["Via"] = "direct", ["Mail"] = "send" });
    Check(st1 == 200 && (bool?)b1["Ok"] == true, "desk: create answers 200");
    world = true; await Task.Delay(2000);
    var (st2, n2) = await desk.AskAsync(HttpMethod.Get, null); Check((string?)n2["State"] == "running" && n2["Mails"] is not null, "desk: running, with the mails composed");
    Check((await desk.AskAsync(HttpMethod.Post, new System.Text.Json.Nodes.JsonObject { ["ChairEmail"] = "bo@example.org" })).Status == 409, "desk: a second create is 409");
    Check((await desk.AskAsync(HttpMethod.Delete, new System.Text.Json.Nodes.JsonObject { ["ChairEmail"] = "bo@example.org" })).Status == 403, "desk: only the chair ends it");
    Check((await desk.AskAsync(HttpMethod.Delete, new System.Text.Json.Nodes.JsonObject { ["ChairEmail"] = "ann@example.org" })).Status == 200, "desk: the chair ends it");
    world = false;
}
Console.WriteLine(fails == 0 ? "ALL PASSED" : fails + " FAILED"); try { Directory.Delete(tmp, true); } catch { } return fails;
