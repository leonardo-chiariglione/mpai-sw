using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace Mpai.RcaWeb.Hfe;

// HEALTH FRONT END, THE PAGE IN A BROWSER (2026-12-18). It lists the AIMs and the data of the repository (api/health/repository), and joins the next round with the AIM and the End
// User chosen (api/health/join). It shows only the person's own join; nobody else is named, here or anywhere.
public partial class HfeShell : ComponentBase, IDisposable
{
    [Inject] private HttpClient Http { get; set; } = default!;
    [Inject] private IJSRuntime Js { get; set; } = default!;

    private sealed record User(string Id, int Records);
    private sealed record Set(string Id, string Name, List<User> Users, string Ack = "");
    private sealed record Aim(string Id, string Name, bool InStore, List<Set> Sets, string StoreAim = "", string StoreVersion = "");

    private List<Aim> aims = [];
    private string aim = "", dataset = "", endUser = "", mine = "", disclaimer = "The health data used in these tests come from public repositories. They are not associated with the people who take part in the test.";
    private string said = "Choose an AIM and the data, then join the next round.";
    private bool busy;
    // what the person has joined with, and whether the lists now say something else: Confirm makes it their choice (2027-01-01, a user who had joined found no way to confirm)
    private (string Aim, string Set, string User) joinedWith;
    private int joined;                              // how many have joined, this person included: the End User's number was read as the person's own place (2027-01-01)
    private async Task CountAsync() { try { joined = (int?)JsonNode.Parse(await Http.GetStringAsync("api/health/state"))!["joined"] ?? 0; } catch { joined = 0; } }
    // the End User is the person of the study whose recordings are used, not the person who joins
    private static string Words(string aim, string set, string user) => $"{aim}, using the recordings of End User {user} of the {set} study";
    private bool Changed => mine.Length > 0 && (aim, dataset, endUser) != joinedWith;
    private string Chosen => Words(Current?.Name ?? aim, CurrentSet?.Name ?? dataset, endUser);
    private List<string> manual = [];

    private Aim? Current => aims.FirstOrDefault(a => a.Id == aim);
    private Set? CurrentSet => Current?.Sets.FirstOrDefault(s => s.Id == dataset);

    private DotNetObjectReference<HfeShell>? pane;
    protected override async Task OnAfterRenderAsync(bool first)
    {
        if (first) await Js.InvokeVoidAsync("rca.paneListen", pane = DotNetObjectReference.Create(this));
        await Js.InvokeVoidAsync("rca.paneWords", "", said, false, false, false);
    }
    [JSInvokable] public void PaneCommand(string words) { said = "This App takes no commands: choose and press the buttons."; StateHasChanged(); }

    protected override async Task OnInitializedAsync()
    {
        try { manual = [.. JsonNode.Parse(await Http.GetStringAsync("api/appinfo/HFE"))!["manual"]!.AsArray().Select(x => (string)x!)]; } catch { }
        try
        {
            var root = JsonNode.Parse(await Http.GetStringAsync("api/health/repository"))!;
            aims = [.. root["aims"]!.AsArray().Select(a => new Aim((string)a!["id"]!, (string)a["name"]!, (bool)a["inStore"]!,
                [.. a["datasets"]!.AsArray().Select(s => new Set((string)s!["id"]!, (string)s["name"]!, [.. s["endUsers"]!.AsArray().Select(u => new User((string)u!["id"]!, (int)u["records"]!))], (string?)s["acknowledgement"] ?? ""))], (string?)a["storeAim"] ?? "", (string?)a["storeVersion"] ?? ""))];
            await ShowMineAsync(JsonNode.Parse(await Http.GetStringAsync("api/health/mine")));
            if (aims.Count > 0 && mine.Length == 0) ChooseAim(aims[0].Id);      // who has joined sees in the lists what they joined with
        }
        catch (Exception e) { said = "The repository could not be read: " + Trouble.Of(e); }
        if (Http.DefaultRequestHeaders.TryGetValues("MPAI-Client", out var ids))
            try { await Js.InvokeVoidAsync("rca.presence", ids.First()); } catch { }
        _ = FollowAsync();
    }

    private void ChooseAim(string id)
    {
        aim = id;
        var set = Current?.Sets.FirstOrDefault(s => s.Users.Count > 0) ?? Current?.Sets.FirstOrDefault();
        ChooseSet(set?.Id ?? "");
    }

    private void ChooseSet(string id)
    {
        dataset = id;
        endUser = CurrentSet?.Users.FirstOrDefault()?.Id ?? "";
    }

    private async Task ShowMineAsync(JsonNode? m)
    {
        if (m?["aim"] is { } a)
        {
            aim = (string)a!; dataset = (string?)m["dataset"] ?? ""; endUser = (string?)m["endUser"] ?? "";
            var shown = aims.FirstOrDefault(x => x.Id == aim);
            joinedWith = (aim, dataset, endUser);
            mine = Words(shown?.Name ?? aim, shown?.Sets.FirstOrDefault(s => s.Id == dataset)?.Name ?? dataset, endUser);
            said = "You have joined the next round. You can change your choice or withdraw until it starts.";
        }
        else mine = "";
        if (mine.Length > 0) await CountAsync();
    }

    private async Task JoinAsync()
    {
        busy = true;
        try
        {
            using var answer = await Http.PostAsync("api/health/join", new StringContent(JsonSerializer.Serialize(new { aim, dataset, endUser }), Encoding.UTF8, "application/json"));
            var body = JsonNode.Parse(await answer.Content.ReadAsStringAsync());
            if (answer.IsSuccessStatusCode) { await ShowMineAsync(body); said = $"Confirmed: you take part in the next round with {mine}. You can change your choice or withdraw until it starts."; } else said = (string?)body?["error"] ?? "You could not join.";
        }
        catch (Exception e) { said = "You could not join: " + Trouble.Of(e); }
        finally { busy = false; }
    }

    // THE ROUND THE PERSON TAKES PART IN (2027-01-01): asked every ten seconds while the page is open; its start is said in The Response, and when it is over what it gave is shown
    private List<string> results = [];
    private string told = "";
    private readonly CancellationTokenSource gone = new();
    public void Dispose() => gone.Cancel();

    private async Task FollowAsync()
    {
        while (!gone.IsCancellationRequested)
        {
            if (mine.Length > 0)
                try { if (await NewsAsync()) StateHasChanged(); } catch { }        // the next time will do
            try { await Task.Delay(TimeSpan.FromSeconds(10), gone.Token); } catch (OperationCanceledException) { return; }
        }
    }

    private async Task<bool> NewsAsync()
    {
        var news = JsonNode.Parse(await Http.GetStringAsync("api/health/news"))!;
        if ((string?)news["round"] is not { } round) return false;
        var over = (bool?)news["over"] ?? false;
        var now = $"{round} {over}";
        if (now == told) return false;
        told = now;
        if (!over)
        {
            results = [];
            said = "The Manager has started the new round. The results will be shown here when it is over: it takes some minutes.";
            return true;
        }
        var last = news["last"]!;
        if ((string?)last["error"] is { } why) { results = [$"The round was not completed. {why}"]; said = "The round was not completed."; return true; }
        static string Percent(JsonNode? m, string part, string whole) => m is null || (int)m[whole]! == 0 ? "-" : $"{100.0 * (int)m[part]! / (int)m[whole]!:0.0} %";
        var (before, after) = (last["before"], last["after"]);
        results =
        [
            $"Round of {await Js.InvokeAsync<string>("rca.localTime", (string)last["finished"]!)}, {(int)last["frontEnds"]!} Health Front End(s).",
            $"Falls found: {Percent(before, "found", "falls")} before the round, {Percent(after, "found", "falls")} after it.",
            $"False alarms: {Percent(before, "alarms", "others")} before the round, {Percent(after, "alarms", "others")} after it.",
            $"Measured on {(int)last["testUsers"]!} End Users whose data were not used in the round."
        ];
        said = "The round is over. You see its results under The results of Federated Learning.";
        return true;
    }

    private async Task LeaveAsync()
    {
        busy = true;
        try { using var answer = await Http.PostAsync("api/health/leave", new StringContent("{}", Encoding.UTF8, "application/json")); mine = ""; said = "You have withdrawn from the next round."; }
        catch (Exception e) { said = "You could not withdraw: " + Trouble.Of(e); }
        finally { busy = false; }
    }
}
