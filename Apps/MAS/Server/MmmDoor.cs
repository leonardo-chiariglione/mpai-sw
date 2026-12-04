using System;
using System.IO;
using System.Net.Http;
using System.Threading.Tasks;
using System.Text;
using System.Text.Json.Nodes;

namespace Mpai.Mas.Server;

// THE DOOR OF THE MMM (THL Web, 2026-12-04). The world of the MMM on this machine writes service-link.json (its address on this machine and a key) when it starts. A person signed
// in to this Service is entered by its email - the identity of both - and given the address that opens the world, entered: the token travels after '#', which is never sent to a
// server in the address. Implementation of this Service, not of MPAI-MAS.
public sealed class MmmDoor(string linkFile, string? publicAddress = null)
{
    public static string DefaultLinkFile =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MPAI", "MMM", "service-link.json");

    private static JsonObject Said(string message) => new() { ["Ok"] = false, ["Message"] = message };

    public async Task<(int Status, JsonObject Body)> EnterAsync(string email, JsonObject given, string? conferenceAddress)
    {
        const string closed = "The MMM is not open now: it is open while a conference runs.";
        JsonObject? link = null;
        try { if (File.Exists(linkFile)) link = JsonNode.Parse(File.ReadAllText(linkFile)) as JsonObject; } catch (Exception) { }
        if (link is null || !Uri.TryCreate((string?)link["Url"], UriKind.Absolute, out var world) || !world.IsLoopback) return (503, Said(closed));
        var ask = new JsonObject { ["Email"] = email };
        foreach (var k in new[] { "FirstName", "LastName", "Organisation" }) if ((string?)given[k] is { Length: > 0 } v) ask[k] = v.Trim();
        try
        {
            using var http = new HttpClient { BaseAddress = world, Timeout = TimeSpan.FromSeconds(30) };
            using var request = new HttpRequestMessage(HttpMethod.Post, "api/service/enter") { Content = new StringContent(ask.ToJsonString(), Encoding.UTF8, "application/json") };
            request.Headers.Add("MMM-Service-Key", (string?)link["Key"] ?? "");
            using var answer = await http.SendAsync(request);
            var body = JsonNode.Parse(await answer.Content.ReadAsStringAsync()) as JsonObject;
            if ((int)answer.StatusCode != 200 || (string?)body?["Token"] is not { } token || (string?)body["User"] is not { } user)
            {
                var refused = Said((string?)body?["Message"] ?? "The MMM did not let you in.");
                if ((bool?)body?["NeedsName"] == true) refused["NeedsName"] = true;
                return ((int)answer.StatusCode == 422 ? 422 : 409, refused);
            }
            var at = publicAddress is { Length: > 0 } ? publicAddress : conferenceAddress is { Length: > 0 } ? conferenceAddress : world.ToString();
            var origin = new Uri(at).GetLeftPart(UriPartial.Authority);
            return (200, new JsonObject { ["Ok"] = true, ["User"] = user, ["Url"] = $"{origin}/viewer/?world=1&mic=1#mmm-token={token}&mmm-user={Uri.EscapeDataString(user)}" });
        }
        catch (Exception) { return (503, Said(closed)); }
    }
}
