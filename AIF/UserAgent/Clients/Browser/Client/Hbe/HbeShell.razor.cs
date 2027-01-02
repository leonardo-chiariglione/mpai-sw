using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace Mpai.RcaWeb.Hbe;

// HEALTH BACK END, THE PAGE IN A BROWSER (2026-12-18). It asks the host for the state of the next round (api/health/state) and, for the Manager, sets its time (api/health/schedule).
// It holds and shows no name of any participant: only the status, the time and how many Front Ends have joined.
public partial class HbeShell : ComponentBase
{
    [Inject] private HttpClient Http { get; set; } = default!;
    [Inject] private IJSRuntime Js { get; set; } = default!;

    private string said = "Here is the status of the next federated learning round.";
    private string status = "waiting", disclaimer = "", atText = "", chosen = "", lastText = "", measureText = "";
    private string? at;
    private int joined;
    private bool manager, busy;
    private List<string> manual = [];

    private string StatusText => status switch
    {
        "scheduled" => "scheduled",
        "running" => "running",
        "closed" => "closed: nobody had joined when the time came",
        _ => "waiting for the Manager to set the time"
    };

    private DotNetObjectReference<HbeShell>? pane;
    protected override async Task OnAfterRenderAsync(bool first)
    {
        if (first) await Js.InvokeVoidAsync("rca.paneListen", pane = DotNetObjectReference.Create(this));
        await Js.InvokeVoidAsync("rca.paneWords", "", said, false, false, false);
    }
    [JSInvokable] public void PaneCommand(string words) { said = "This App takes no commands: it shows the status of the round."; StateHasChanged(); }

    protected override async Task OnInitializedAsync()
    {
        try { manual = [.. JsonNode.Parse(await Http.GetStringAsync("api/appinfo/HBE"))!["manual"]!.AsArray().Select(x => (string)x!)]; } catch { }
        await LoadAsync();
        if (Http.DefaultRequestHeaders.TryGetValues("MPAI-Client", out var ids))
            try { await Js.InvokeVoidAsync("rca.presence", ids.First()); } catch { }
    }

    private async Task LoadAsync()
    {
        try { await ShowAsync(JsonNode.Parse(await Http.GetStringAsync("api/health/state"))!); }
        catch (Exception e) { said = "The status could not be read: " + Trouble.Of(e); }
    }

    private async Task ShowAsync(JsonNode state)
    {
        status = (string?)state["status"] ?? "waiting";
        at = (string?)state["at"];
        joined = (int?)state["joined"] ?? 0;
        manager = (bool?)state["manager"] ?? false;
        disclaimer = (string?)state["disclaimer"] ?? "";
        atText = at is null ? "" : await Js.InvokeAsync<string>("rca.localTime", at);
        chosen = at is null ? "" : await Js.InvokeAsync<string>("rca.localInput", at);
        var last = state["last"];
        lastText = last is null ? "" : (string?)last["error"] is { } why ? $"not completed. {why}"
            : $"{await Js.InvokeAsync<string>("rca.localTime", (string)last["finished"]!)}: the Back End's network learned from {(int)last["frontEnds"]!} Health Front End(s), trained on {(int)last["windows"]!} windows of health data, in {(int)last["seconds"]!} seconds. Rounds so far: {(int)last["rounds"]!}.";
        if (last?["aim"] is { } aim) lastText += $" The new network was uploaded to the MPAI Store as {(string)aim!}.";
        else if ((string?)last?["notUploaded"] is { } notUploaded) lastText += $" The new network was not uploaded to the MPAI Store: {notUploaded}";
        measureText = "";
        if (last?["after"] is { } after && last["before"] is { } before)
        {
            static string Percent(JsonNode m, string part, string whole) => (int)m[whole]! == 0 ? "-" : $"{100.0 * (int)m[part]! / (int)m[whole]!:0}%";
            measureText = $"falls found {Percent(after, "found", "falls")} (before the round {Percent(before, "found", "falls")}), false alarms {Percent(after, "alarms", "others")} (before {Percent(before, "alarms", "others")}). "
                          + $"Measured on {(int)last["testUsers"]!} End Users who did not join, {(int)after["falls"]!} windows with a fall and {(int)after["others"]!} without; their data only measure the network.";
        }
        said = status switch
        {
            "scheduled" => $"The next round starts {atText}. {joined} Health Front End(s) have joined.",
            "running" => "The round is running. Open this page again in a few minutes.",
            "closed" => "The time of the round came and nobody had joined, so no round was run.",
            _ => "No round is scheduled yet."
        };
    }

    private Task SetAsync() => PostAsync(chosen.Length == 0 ? "" : null);
    private Task ClearAsync() => PostAsync("");

    private async Task PostAsync(string? clear)
    {
        busy = true;
        try
        {
            var at = clear ?? await Js.InvokeAsync<string>("rca.toUtc", chosen);
            if (clear is null && at.Length == 0) { said = "Choose the day and the time first."; return; }
            using var answer = await Http.PostAsync("api/health/schedule", new StringContent(JsonSerializer.Serialize(new { at }), Encoding.UTF8, "application/json"));
            var body = JsonNode.Parse(await answer.Content.ReadAsStringAsync());
            if (answer.IsSuccessStatusCode) await ShowAsync(body!);
            else said = (string?)body?["error"] ?? "The time was not set.";
        }
        catch (Exception e) { said = "The time was not set: " + Trouble.Of(e); }
        finally { busy = false; }
    }
}
