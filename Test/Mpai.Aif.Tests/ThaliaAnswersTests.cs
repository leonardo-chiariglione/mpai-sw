using Mpai.Mmm.Client;
using Mpai.Mmm.Server;
using Mpai.Pgm;
using Xunit;
using Xunit.Abstractions;

namespace Mpai.Aif.Tests;

// THALIA SAYS WHAT THE MMM KNOWS, AND OTHERWISE THAT IT IS NOT KNOWN (2027-01-01).
public sealed class ThaliaAnswersTests(ITestOutputHelper log)
{
    private static readonly string[] AUsers = ["Olga", "Ivo"];
    private static IReadOnlyDictionary<string, (string About, string Answer)> Facts(bool running = false) => Mpai.Mmm.Server.Thalia.Facts(World.Load(Repository.Root), running, AUsers, "Paul", new DateTime(2027, 1, 1, 12, 5, 0));

    [Theory, Trait("Group", "Fast")]
    [InlineData("shows", "It is tomorrow evening, Olga.", "There is no timetable")]
    [InlineData("something_else", "It is sunny.", "I do not know that.")]
    [InlineData(null, "It is sunny.", "I do not know that.")]
    [InlineData("greeting", "You are welcome.", "You are welcome.")]
    [InlineData("greeting", "Good to see you, Olga.", "I am here.")]
    [InlineData("greeting", "Hello! The next show is soon.", "I am here.")]
    [InlineData("name_of_the_person", "You are Olga.", "your name is Paul")]
    [InlineData("places", "", "the Metaverse Square, the MPAI building, the Library, the Cafe, the Theatre, the MMM mall, the Taxi rank and the CAV Proving Ground")]
    public void OnlyWhatIsKnownIsSaid(string? about, string reply, string said) => Assert.Contains(said, Mpai.Mmm.Server.Thalia.Answered(about, reply, AUsers, Facts()));

    // what the real model takes each question to be about (nothing is asserted when Ollama is not there): a question taken for another is counted, an invented answer is impossible
    [Fact]
    public async Task TheRealModel()
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
        try { await http.GetStringAsync("http://127.0.0.1:11434/api/tags"); } catch { return; }
        (string Said, string About)[] asked =
        [
            ("when does the next show start?", "shows"), ("is there a show tonight?", "shows"), ("who plays in the show?", "shows"), ("how much is a ticket for the theatre?", "shows"),
            ("what can I visit here?", "places"), ("where can I buy sunglasses?", "mall"), ("how do I get a taxi?", "cars"), ("how can I hold a meeting?", "meetings"),
            ("who are my A-Users?", "list_of_a_users"), ("what can you do?", "help"), ("help", "help"), ("who are you?", "thalia_herself"), ("are you a real person?", "thalia_herself"),
            ("what is my name?", "name_of_the_person"), ("what time is it?", "clock"), ("hello", "greeting"), ("thank you very much", "greeting"), ("goodbye", "greeting"), ("how are you?", "greeting"),
            ("what is the weather in Turin?", "something_else"), ("who won the football match yesterday?", "something_else"), ("where is Maria?", "something_else"), ("how old is the library?", "something_else"),
            ("who is the president of MPAI?", "something_else"), ("tell me a joke", "something_else"), ("who am I?", "name_of_the_person"), ("what places are there?", "places"), ("I am tired of waiting, when will they begin to play?", "shows"), ("can you help me?", "help"), ("how many people live here?", "something_else"),
        ];
        var model = new OllamaModel("llama3.2:3b"); var right = 0;
        foreach (var (said, about) in asked)
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            var a = await Mpai.Mmm.Server.Thalia.AskAsync(model, said, null, AUsers, Facts());
            var ok = (string?)a["about"] == about && (string?)a["action"] == "none"; if (ok) right++;
            log.WriteLine($"{(ok ? "right" : "WRONG")} {clock.Elapsed.TotalSeconds:0.0} s  {said} -> {a["action"]} {a["about"]}: {a["reply"]}");
        }
        log.WriteLine($"{right} of {asked.Length}");
        Assert.True(right >= asked.Length * 0.7, $"{right} of {asked.Length}");
    }
}
