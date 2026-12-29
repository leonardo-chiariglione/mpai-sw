using System.Text.Json;
using System.Text.Json.Nodes;

// "THALIA, BACK TO GUIDE" AND "THALIA, BACK TO APP" (2026-12-29), one file for the two programs that serve Thalia's screen (Thalia and THL Web): what was said or written to
// Thalia goes to the Workflow THL-Guide.orch (beside the program), which says which page is to be on the screen: "guide", "app", or nothing - then the words are the App's.
public static class ThlGuide
{
    public static void Map(WebApplication app) =>
        app.MapPost("/api/command", async Task<IResult> (HttpRequest req) =>
        {
            string words;
            try { words = (string?)(await JsonNode.ParseAsync(req.Body))?["text"] ?? ""; } catch (Exception e) when (e is JsonException or InvalidOperationException) { return Results.BadRequest(); }
            if (words.Length is 0 or > 500) return Results.Json(new JsonObject { ["screen"] = null });
            string? screen = null;
            var devices = new Mpai.Ua.DeviceRegistry()
                .RegisterAcquire("OSD-BTO-V1.5", (bool _, string? _) => Task.FromResult<string?>(Mpai.Core.MpaiJson.ToJson(Mpai.Core.BasicTextObject.FromText(words))))
                .RegisterPresent("screen", shown => { if (shown.TryGetValue("Display", out var s)) screen = s; return Task.CompletedTask; });
            var workflow = new Mpai.Wdl.WorkflowReader().Read(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "THL-Guide.orch")));
            await new Mpai.Ua.WorkflowInterpreter(null!, devices).RunAsync(workflow, req.HttpContext.RequestAborted);      // no step asks a Controller anything
            return Results.Json(new JsonObject { ["screen"] = screen });
        });
}
