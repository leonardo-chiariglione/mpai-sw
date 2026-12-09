using System;
using System.Linq;
using System.Net.Http;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using Mpai.Mmm.Conference;

namespace Mpai.Mas.Server;

// THE MMM CONFERENCE MADE BY THE SHARED COMPONENT (phase 3, 2026-12-09). The Service calls the conference component of this machine itself: the desktop's Thalia need not run, and neither
// profile relays to the other. The relay's protocol is kept - GET the conference now, POST to create, DELETE to end - so ConferenceRelay (the session check, the invitations sent from the
// Service's mailbox) is unchanged. The invitations are composed by the component (Mail "file") and sent by the relay; "none" sends nothing.
public sealed class ComponentConferenceDesk(IConferenceService conference) : IConferenceDesk
{
    public async Task<(int Status, JsonObject Body)> AskAsync(HttpMethod method, JsonObject? given)
    {
        try
        {
            if (method == HttpMethod.Get)
            {
                var all = await conference.ListAsync();
                var now = all.FirstOrDefault(i => i.Open) ?? all.LastOrDefault();
                return (200, now is null ? new JsonObject { ["State"] = "none" } : now.ToJson(withMails: true));
            }
            if (method == HttpMethod.Delete)
            {
                var open = (await conference.ListAsync()).FirstOrDefault(i => i.Open);
                if (open is null) return (404, new JsonObject { ["Message"] = "No conference is running." });
                var stopped = await conference.StopAsync(open.Id, (string?)given?["ChairEmail"] ?? "");
                return (stopped.Status, new JsonObject { ["Ok"] = stopped.Ok, ["Message"] = stopped.Message });
            }
            var request = new JsonObject();
            foreach (var (k, v) in given ?? new JsonObject()) request[k] = v?.DeepClone();
            request["Mail"] = (string?)given?["Mail"] == "none" ? "none" : "file";
            var made = await conference.StartAsync(ConferenceRequest.FromJson(request));
            return (made.Status, new JsonObject { ["Ok"] = made.Ok, ["Message"] = made.Message });
        }
        catch (Exception e) { return (0, new JsonObject { ["Message"] = "The conference component failed: " + e.GetBaseException().Message }); }
    }
}
