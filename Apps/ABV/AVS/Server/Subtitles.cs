using System.Text.Json.Nodes;
using AIF.Controller;
using Mpai.Aif.Api;
using Mpai.Aims.Ttt;
using Mpai.Core;

namespace Mpai.Abv.Server;

// TRANSLATED SUBTITLES: what a participant says is shown to each of the others in that participant's own language. The translation is made by Text-to-Text Translation
// (MMC-TTT), a Module of the conference under a Controller of its own, which obtains its model from Access as the AIM Metadata declare. It is started only when two
// participants speak different languages; until it is ready, and where it cannot start, the words are shown as they were said, with the language they were said in.
public sealed class Subtitles(string root) : IDisposable
{
    private const string Aim = "1MMC-TTT-V2.5-I01";
    private readonly object gate = new();
    private Task<AimModule?>? module;

    public Task<AimModule?> Start()
    {
        lock (gate)
            return module ??= Task.Run<AimModule?>(() =>
            {
                try
                {
                    var started = new AimModule(root, Aim, new Dictionary<string, string>(),
                        (store, aim, settings) => new TttAimProcessor(aim, TttFactory.Create(settings), AimPortReader.Load(store, aim)));
                    Console.WriteLine("Subtitles: the translation is ready.");
                    return started;
                }
                catch (Exception e) { Console.WriteLine("Subtitles: no translation. " + e.Message); return null; }
            });
    }

    // The text in the listener's language; null where it cannot be translated now.
    public async Task<string?> TranslateAsync(string text, string from, string to)
    {
        var started = Start();
        if (!started.IsCompleted || started.Result is not { } translator) return null;
        try
        {
            var given = await translator.AdvanceAsync(
                new ControllerApi.Datum("OSD-BTO-V1.5", 1, MpaiJson.ToJson(BasicTextObject.FromText(text))),
                new ControllerApi.Datum("OSD-SEL-V1.5", 1, MpaiJson.ToJson(BasicSelectorObject.Languages(from, to))));
            var json = given.FirstOrDefault(d => d.DataType == "OSD-BTO-V1.5").Json;
            var words = json is null ? null : MpaiJson.FromJson<BasicTextObject>(json)?.GetText().Trim();
            // where the model is not there the AIM only marks the text: that is not a translation
            return string.IsNullOrEmpty(words) || words.EndsWith(text, StringComparison.Ordinal) && words != text && words.StartsWith('[') ? null : words;
        }
        catch (Exception e) { Console.WriteLine("Subtitles: " + e.Message); return null; }
    }

    public void Dispose()
    {
        if (module is { IsCompletedSuccessfully: true, Result: { } translator }) translator.Dispose();
    }
}
