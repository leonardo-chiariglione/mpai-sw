using Mpai.Mmm.Server;
using Mpai.Pgm;
using Xunit;
using Xunit.Abstractions;

namespace Mpai.Aif.Tests;

// What the language model makes of sentences said to Pete (llama3.2:3b with Ollama; nothing is asserted when Ollama is not there).
public class PeteUnderstandsRealModelTests(ITestOutputHelper log)
{
    [Fact]
    public async Task SentencesBecomeSteps()
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
        try { await http.GetStringAsync("http://127.0.0.1:11434/api/tags"); } catch { log.WriteLine("Ollama is not running: nothing measured."); return; }
        var model = new OllamaModel("llama3.2:3b");
        string[] places = ["Metaverse Square", "taxi rank", "Proving Ground", "entrance hall", "living room", "studio", "Atrium", "MMM meeting room"];
        string[] others = ["Anna", "Leo"];
        (string Said, string Wanted)[] cases =
        [
            ("leave the building and go where Leo is", "go_outside, go_to_someone Leo"),
            ("go to Anna", "go_to_someone Anna"),
            ("reach Leo wherever he may be", "go_to_someone Leo"),
            ("get out of here", "go_outside"),
            ("go to my studio and sit there", "go_to_place studio, sit"),
            ("could you please walk to the meeting room of MPAI", "go_to_place MMM meeting room"),
            ("stand up and join Anna", "stand_up, go_to_someone Anna"),
            ("I would like a meeting to be set up", "create_meeting"),
            ("go to the taxi rank", "go_to_place taxi rank"),
            // not used while the instructions were written
            ("find your way to the Atrium", "go_to_place Atrium"),
            ("go and keep Leo company", "go_to_someone Leo"),
            ("make your way to the living room, then take a seat", "go_to_place living room, sit"),
            ("I want you out of the apartment", "go_outside"),
            ("head to the Proving Ground", "go_to_place Proving Ground"),
            // RETURNING TO A PLACE IS NOT RETURNING TO THE BODY (2026-12-22: "Leo, return to my desk" was answered "I am in my body")
            ("return to my desk", "go_to_place desk"),
            ("go back to my desk", "go_to_place desk"),
            ("return to the studio", "go_to_place studio"),
            ("come back to your body", "return_body"),
            ("get back into your body", "return_body"),
        ];
        var right = 0;
        foreach (var (said, wanted) in cases)
        {
            var steps = (await Pete.UnderstandAsync(model, said, places, others))["steps"]!.AsArray();
            var got = string.Join(", ", steps.Select(s => ((string)s!["do"]! + (((string)s["do"]!).StartsWith("go_to") ? " " + (string)s["target"]! : "")).Trim()));
            var ok = got.Replace("MPAI meeting room", "MMM meeting room").Equals(wanted, StringComparison.OrdinalIgnoreCase);   // either name finds the room
            if (ok) right++;
            log.WriteLine($"{(ok ? "right" : "WRONG")}  \"{said}\" -> {got}");
        }
        log.WriteLine($"{right} of {cases.Length}");
    }
}
