using System.Net;
using Microsoft.JSInterop;

namespace Mpai.RcaWeb;

// WHAT WENT WRONG, IN THE PERSON'S WORDS (2027-01-02): the pages showed the message of the program as it was - "Permission denied undefined", "net_http_message_not_success_statuscode_reason, 500".
// The whole of it goes to the browser's console; the page says what it means and what to do. One rule for every page.
public static class Trouble
{
    public const string MicrophoneBlocked =
        "This App cannot hear you: your browser has blocked the microphone. Click the padlock to the left of the web address, " +
        "switch Microphone to Allow, then reload the page. Meanwhile, you can type your questions and press Enter.";

    // The browser's own names of a refusal, and the words it gives with them
    public static bool Refused(Exception e) => e.Message.Contains("NotAllowed", StringComparison.Ordinal) || e.Message.Contains("Permission denied", StringComparison.OrdinalIgnoreCase)
                                            || e.Message.Contains("Permission dismissed", StringComparison.OrdinalIgnoreCase);

    public static string Microphone(Exception e) => Refused(e) ? MicrophoneBlocked : "The microphone could not be opened: " + Of(e);

    public static string Of(Exception e)
    {
        Console.Error.WriteLine(e);
        if (Refused(e)) return "your browser has blocked the microphone or the camera. Click the padlock to the left of the web address, allow them, then reload the page.";
        if (e is HttpRequestException web)
            return web.StatusCode switch
            {
                HttpStatusCode.Unauthorized => "you are no longer signed in to Thalia. Sign in again, then start the App again.",
                HttpStatusCode.ServiceUnavailable or HttpStatusCode.BadGateway or HttpStatusCode.GatewayTimeout or null => "Thalia's service does not answer now. Try again in a few minutes.",
                var code => $"Thalia's service could not do it (error {(int)code})."
            };
        if (e is TaskCanceledException) return "it took too long. Try again.";
        var line = e.Message.Split('\n')[0].Trim();          // a JavaScript error has its stack after the first line, or the word "undefined"
        return line.Length == 0 ? "no reason was given." : line;
    }
}

// THALIA IS LOADING (2027-01-02; RULES.md W37, W41). After a restart the Service loads its Models before it answers. The host of this page says so only when it has checked that the Service is loading: the
// request then waits here and is carried out as soon as the Service answers, without being asked again, and the page says "Model being loaded".
public sealed class WhileLoading(Func<IJSRuntime?> page) : DelegatingHandler(new HttpClientHandler())
{
    private static readonly TimeSpan Longest = TimeSpan.FromMinutes(5);
    private int waiting;

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken stop)
    {
        var body = request.Content is null ? null : await request.Content.ReadAsByteArrayAsync(stop);
        var until = DateTime.UtcNow + Longest;
        var told = false;
        try
        {
            while (true)
            {
                var answer = await base.SendAsync(Copy(request, body), stop);
                if (answer.StatusCode != HttpStatusCode.ServiceUnavailable || !answer.Headers.Contains("MPAI-Loading") || DateTime.UtcNow > until) return answer;
                answer.Dispose();
                if (!told) { told = true; if (Interlocked.Increment(ref waiting) == 1) await Say(true); }
                await Task.Delay(2000, stop);
            }
        }
        finally { if (told && Interlocked.Decrement(ref waiting) == 0) await Say(false); }
    }

    private async Task Say(bool loading) { try { if (page() is { } js) await js.InvokeVoidAsync("rca.loading", loading); } catch (JSException) { } }

    // a request is sent once: each try is a copy of it
    private static HttpRequestMessage Copy(HttpRequestMessage from, byte[]? body)
    {
        var copy = new HttpRequestMessage(from.Method, from.RequestUri) { Version = from.Version };
        foreach (var h in from.Headers) copy.Headers.TryAddWithoutValidation(h.Key, h.Value);
        foreach (var o in (IDictionary<string, object?>)from.Options) ((IDictionary<string, object?>)copy.Options)[o.Key] = o.Value;
        if (body is not null)
        {
            copy.Content = new ByteArrayContent(body);
            foreach (var h in from.Content!.Headers) copy.Content.Headers.TryAddWithoutValidation(h.Key, h.Value);
        }
        return copy;
    }
}
