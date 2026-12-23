using System.Text;
using AIF.Controller;
using Mpai.Aif.PortData;
using Mpai.Aif.Api;
using Mpai.Aims.Tts;
using Mpai.Core;
using Mpai.Core.OSD;
using Mpai.Mmc.Edp;

namespace Mpai.Mmm.Server;

// WHAT THE SECRETARY ASKS FOR A SUMMARY (M3283, MC-4 and MC-5): a language model that condenses the minutes and translates the summary (Ollama, as Entity Dialogue Processing
// uses it), and the Text-to-Speech Module that speaks it in the language chosen (Piper, the voices the L3 of MTS declares in Access: Greek among them). Nothing here starts
// until somebody asks for a summary: no model is loaded and no voice is obtained for a meeting in which nobody does.
public sealed class SummaryServices(string root, string model = "llama3.1") : IDisposable
{
    private readonly Lazy<OllamaClient> llm = new(() => new OllamaClient(model, context: 8192));
    // The voice is the Module 1MMC-TTS-V2.5-I01, started by a Controller of its own (AIF V3.0 CTR-1); the text is given at its Input Port and the speech taken at its Output Port.
    private const string TtsAim = "1MMC-TTS-V2.5-I01";
    private static AimModule TtsModule(string root, IReadOnlyDictionary<string, string> settings) =>
        new(root, TtsAim, settings, (store, name, s) => new TtsAimProcessor(name, TtsFactory.Create(new Dictionary<string, string>(s)), AimPortReader.Load(store, name)));
    private readonly Lazy<AimModule> tts = new(() => TtsModule(root, ModelFiles.SettingsOf(root, TtsAim, new Dictionary<string, string>())));

    private static readonly Dictionary<string, string> Names = new()
    {
        ["en"] = "English", ["el"] = "Greek", ["fr"] = "French", ["de"] = "German", ["es"] = "Spanish", ["pt"] = "Portuguese", ["it"] = "Italian", ["ja"] = "Japanese", ["zh"] = "Chinese"
    };

    // English summary of a piece of the minutes (or of the summaries of pieces).
    // 2026-11-12: asked for "the decisions taken and the actions agreed", at Ollama's default temperature, the model made them up (an approved project, actions for
    // the speaker) where nobody had decided anything. Now it reports what was said, a decision or an action only when stated, and runs at temperature 0.
    // 2026-11-19: with llama3.2:3b, "write what was said, naming who said it" gave the minutes back nearly line by line. Now a fixed form: what was discussed, condensed, then
    // the decisions, the actions and the open points apart.
    public Task<string> SummariseAsync(string minutes) => llm.Value.ChatAsync(
        "You summarise the minutes of a meeting, in English. Each line of the minutes is one thing a person said, with the speaker's name at the start. " +
        "Some lines may be noise that the speech recognition turned into words; leave out a line that makes no sense. " +
        "Do NOT repeat the lines one by one: condense them. Write exactly these four parts, as plain text:\n" +
        "Discussed: two to four short sentences, in your own words, on what the meeting talked about and who raised what.\n" +
        "Decisions: one line for each thing somebody clearly stated was decided, or \"none\".\n" +
        "Actions: one line for each thing somebody clearly agreed to do, as \"who - what - by when\" (leave out \"by when\" if no time was said), or \"none\". " +
        "Every \"I will ...\" said by a person is an action of that person: list each one.\n" +
        "Open: one line for each question that was not answered, not known yet, or put off to another time, or \"none\".\n" +
        "Never invent topics, projects, decisions, actions or names; do not guess what was meant. Answer with the four parts only, with no introduction.",
        minutes, temperature: 0);

    public Task<string> TranslateAsync(string english, string language) => llm.Value.ChatAsync(
        $"You translate into {Names.GetValueOrDefault(language, language)}. Translate every line, leave nothing out and add nothing: a text in parts (Discussed, Decisions, " +
        "Actions, Open) keeps all its parts, in the same order, each heading translated. Answer with the translation only, as plain text. Keep names and numbers as they are.",
        english, temperature: 0);

    // The text spoken in the language, as 16 kHz, 16 bit, mono PCM (what the clients play).
    // A MALE ENGLISH VOICE (2026-12-07: "Leo is male"): the Piper voice "alan" of Text-To-Speech, which the settings hold for en-GB.
    private readonly Lazy<AimModule> male = new(() =>
    {
        var s = new Dictionary<string, string>(ModelFiles.SettingsOf(root, TtsAim, new Dictionary<string, string>()));
        var voice = (s["Voice:en-GB"], s["VoiceConfig:en-GB"]);
        foreach (var key in s.Keys.Where(k => k.StartsWith("Voice:", StringComparison.OrdinalIgnoreCase) || k.StartsWith("VoiceConfig:", StringComparison.OrdinalIgnoreCase)).ToList()) s.Remove(key);
        (s["VoiceModel"], s["VoiceConfig"]) = voice;
        return TtsModule(root, s);
    });

    public Task<byte[]> SynthesiseMaleAsync(string text) => SpeakAsync(male.Value, text, "en");
    public Task<byte[]> SynthesiseAsync(string text, string language) => SpeakAsync(tts.Value, text, language);

    private static async Task<byte[]> SpeakAsync(AimModule speaker, string text, string language)
    {
        var qualifier = new TextQualifier
        {
            TextQualifierID = Guid.NewGuid().ToString(),
            Attributes = new TextAttributes { Language = new Language { LanguageCode = language, LanguageFormat = LanguageFormat.Iso639_1 } }
        };
        // TRIED TWICE (2026-12-23: a voice failed on the server and a Persona said nothing at all)
        var wav = Array.Empty<byte>();
        for (var attempt = 1; attempt <= 2 && wav.Length < 44; attempt++)
        {
            var given = await speaker.AdvanceAsync(new ControllerApi.Datum("OSD-BTO-V1.5", 1, MpaiJson.ToJson(BasicTextObject.FromText(text, qualifier))));
            var speech = given.FirstOrDefault(d => d.DataType == "OSD-BSO-V1.5" && d.PortNumber == 1);
            wav = speech.Json is null ? Array.Empty<byte>() : PortObjects.ReadSpeech(speech.Json).Data;
            if (wav.Length < 44) Console.WriteLine($"Voice: nothing was spoken at attempt {attempt} of \"{text}\"");
        }
        if (wav.Length < 44) throw new InvalidOperationException($"no voice spoke the summary in '{language}'");
        var rate = BitConverter.ToInt32(wav, 24);
        var pcm = Mpai.Mmm.Client.Speech.PcmOfWav(wav);
        return rate == Mpai.Mmm.Client.Speech.Rate ? pcm : Resample(pcm, rate, Mpai.Mmm.Client.Speech.Rate);
    }

    // Linear interpolation: enough for speech.
    private static byte[] Resample(byte[] pcm, int from, int to)
    {
        var n = pcm.Length / 2;
        var m = (int)((long)n * to / from);
        var result = new byte[m * 2];
        for (var i = 0; i < m; i++)
        {
            var at = (double)i * from / to; var k = (int)at; var f = at - k;
            double a = BitConverter.ToInt16(pcm, Math.Min(k, n - 1) * 2), b = BitConverter.ToInt16(pcm, Math.Min(k + 1, n - 1) * 2);
            BitConverter.GetBytes((short)Math.Round(a + (b - a) * f)).CopyTo(result, i * 2);
        }
        return result;
    }

    public void Dispose()
    {
        if (llm.IsValueCreated) llm.Value.Dispose();
        if (tts.IsValueCreated) tts.Value.Dispose();
        if (male.IsValueCreated) male.Value.Dispose();
    }
}
