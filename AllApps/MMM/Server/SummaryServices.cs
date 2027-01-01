using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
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
    // 2027-01-01: the whole form in one answer said "Decisions: none" when 9,000 euros had been proposed and agreed; told what a decision is, llama3.2:3b made up a page of tasks. Now it is asked one thing at a
    // time, each answer in a form it can only fill in and no longer than it may be, and what it answers is kept only when it was said (WasSaid).
    private const string Reads = "You read the minutes of a meeting and answer a question about them, in English. Each line of the minutes is one thing a person said, after the name of the speaker; \"I\" in a line is that speaker. " +
        "Use only what the minutes say: no invented topic, task or name. Leave out a line that makes no sense.";

    public Task<string> SummariseAsync(string minutes) => SummaryOfAsync(minutes,
        question => llm.Value.ChatAsync(Reads, question, temperature: 0, maxTokens: 220),
        (question, form) => llm.Value.ChatSchemaAsync(Reads, [("user", question)], form, maxTokens: 400));

    public static async Task<string> SummaryOfAsync(string minutes, Func<string, Task<string>> tell, Func<string, JsonObject, Task<string>> fill)
    {
        const string Talked = "What did the meeting talk about, and who raised what? Answer with two to four short sentences of your own, in the third person, with no introduction and no list.";
        static string About(string minutes, string question) => $"Minutes:\n{minutes.Trim()}\n\nQuestion: {question}";
        static string Lines(IEnumerable<string> each) => string.Join("; ", each.Select(e => e.Trim().TrimEnd('.', ';')).Where(e => e.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase)) is { Length: > 0 } all ? all + "." : "None.";
        static string Form(string discussed, IEnumerable<string> decisions, IEnumerable<string> actions, IEnumerable<string> open) =>
            $"Discussed: {discussed.ReplaceLineEndings(" ").Trim()}\n\nDecisions: {Lines(decisions)}\n\nActions: {Lines(actions)}\n\nOpen: {Lines(open)}";

        // the summaries of the pieces of a long meeting: what each found is put together, and only what was talked about is told again
        var found = Regex.Matches(minutes.ReplaceLineEndings("\n"), @"^(Discussed|Decisions|Actions|Open): *(.*)$", RegexOptions.Multiline);
        if (found.Count > 0)
        {
            IEnumerable<string> Of(string part) => found.Where(f => f.Groups[1].Value == part).SelectMany(f => f.Groups[2].Value.Split("; ")).Where(x => x.Trim().TrimEnd('.').ToLowerInvariant() is not ("none" or ""));
            return Form(await tell(About(string.Join("\n", Of("Discussed")), Talked)), Of("Decisions"), Of("Actions"), Of("Open"));
        }

        var speakers = Regex.Matches(minutes, @"^([^:\n]{1,40}):", RegexOptions.Multiline).Select(x => x.Groups[1].Value.Trim()).Distinct().ToArray();
        if (speakers.Length == 0) speakers = ["somebody"];
        static JsonObject Text(int most) => new() { ["type"] = "string", ["maxLength"] = most };
        static JsonObject One(IEnumerable<string> of) => new() { ["type"] = "string", ["enum"] = new JsonArray(of.Select(x => (JsonNode)x!).ToArray()) };
        static JsonObject Object(params (string Name, JsonObject Of)[] has) => new()
        {
            ["type"] = "object", ["required"] = new JsonArray(has.Select(h => (JsonNode)h.Name!).ToArray()), ["properties"] = new JsonObject(has.Select(h => KeyValuePair.Create(h.Name, (JsonNode?)h.Of)))
        };
        async Task<List<JsonNode>> Each(string question, JsonObject item)
        {
            var answer = await fill(About(minutes, question), Object(("list", new JsonObject { ["type"] = "array", ["maxItems"] = 6, ["items"] = item })));
            try { return (JsonNode.Parse(answer)?["list"] as JsonArray ?? []).OfType<JsonNode>().ToList(); } catch (System.Text.Json.JsonException) { return []; }      // cut at its limit
        }
        var discussed = await tell(About(minutes, Talked));
        var tasks = await Each("Which tasks did the speakers take on, with words like \"I will\" or \"I can do it\"? who: the speaker; what: the task in a few words; when: the time said for it, or empty. Proposing something or agreeing to it " +
            "is not a task. Give an empty list when nobody took on a task.", Object(("who", One(speakers)), ("what", Text(120)), ("when", Text(40))));
        var settled = speakers.Length < 2 && !minutes.Contains("decide", StringComparison.OrdinalIgnoreCase) ? [] : await Each("What did they settle? List each thing that one speaker proposed or said and another speaker then agreed to, and each thing a speaker says was decided. what: the thing that was settled, as a short full " +
            "sentence; proposedBy: who proposed it; agreedBy: who agreed to it. Leave out what somebody refused or put off. Give an empty list when nothing was settled.",
            Object(("proposedBy", One(speakers)), ("agreedBy", One(speakers.Append("nobody"))), ("what", Text(160))));
        var unanswered = await Each("Which questions were asked and got no answer, and which things were put off to another time? Each in a few words. Give an empty list when there are none.", Text(160));

        string Word(JsonNode n, string key) => ((string?)n[key] ?? "").Trim().TrimEnd('.');
        var actions = tasks.Where(t => WasSaid(Word(t, "what"), minutes, asked: true)).ToList();      // (also what answers a question: "Who books the rooms?" "I can do it")
        // a task is said once, among the actions
        var decisions = settled.Select(d => Word(d, "what")).Where(d => WasSaid(d, minutes, asked: false) && !actions.Any(a => Shared(Word(a, "what"), d) >= 0.6));
        return Form(discussed, decisions, actions.Select(a => Word(a, "who") + " - " + Word(a, "what") + (Word(a, "when") is { Length: > 0 } by && WasSaid(by, minutes, asked: true) && !Word(a, "what").Contains(by, StringComparison.OrdinalIgnoreCase) ? " - " + by : "")),
                    unanswered.Select(o => (string?)o ?? "").Where(o => WasSaid(o, minutes, asked: true)));
    }

    // WHETHER IT WAS SAID: the numbers and the names of the line are in the minutes, and most of its other words; and, unless a question is what is looked for, they were not only asked.
    public static bool WasSaid(string line, string minutes, bool asked)
    {
        if (line.Length == 0) return false;
        string Plain(string t) => Regex.Replace(t, @"(?<=\d)[,.](?=\d)", "").ToLowerInvariant();
        var all = Plain(minutes);
        if (Regex.Matches(Plain(line), @"\d+").Any(n => !Regex.IsMatch(all, $@"(?<!\d){n.Value}(?!\d)"))) return false;
        if (Regex.Matches(line, @"(?<=\s)\p{Lu}\p{Ll}+").Any(n => !all.Contains(n.Value.ToLowerInvariant()))) return false;
        if (Shared(line, minutes) < 0.6) return false;
        if (asked) return true;
        var nearest = Regex.Split(minutes, @"(?<=[.!?])\s+|\n").Where(x => x.Length > 0).Select(x => (Sentence: x, Share: Shared(line, x))).OrderByDescending(x => x.Share).ThenBy(x => x.Sentence.TrimEnd().EndsWith('?')).FirstOrDefault();
        return nearest.Sentence?.TrimEnd().EndsWith('?') != true;
    }
    // The share of the words of a line that are in a text (by their first four letters; the small words do not count).
    private static double Shared(string line, string text)
    {
        static List<string> Words(string t) => Regex.Matches(t.ToLowerInvariant(), @"\p{L}{4,}").Select(w => w.Value).Where(w => w is not ("that" or "this" or "with" or "from" or "have" or "will" or "they" or "them" or "their" or "there" or "then"
            or "when" or "what" or "which" or "were" or "been" or "about" or "decided" or "agreed" or "next" or "should" or "would" or "could" or "meeting")).Select(w => w[..4]).ToList();
        var (mine, its) = (Words(line), Words(text).ToHashSet());
        return mine.Count == 0 ? 1 : mine.Count(its.Contains) / (double)mine.Count;
    }

    // TRANSLATED PART BY PART (2027-01-01: given the whole summary, llama3.2:3b wrote "-" for ever in Japanese, and for five minutes nobody else was answered). The headings and "none" are those of this form, in
    // each language; the model is given only what was said, one sentence or one action at a time, and no more room than it needs.
    private static readonly Dictionary<string, string[]> Headings = new()
    {
        ["el"] = ["Συζητήθηκαν", "Αποφάσεις", "Ενέργειες", "Ανοικτά", "Κανένα"], ["fr"] = ["Discuté", "Décisions", "Actions", "En suspens", "Aucun"],
        ["de"] = ["Besprochen", "Entscheidungen", "Aufgaben", "Offen", "Keine"], ["es"] = ["Tratado", "Decisiones", "Acciones", "Pendiente", "Ninguno"],
        ["pt"] = ["Discutido", "Decisões", "Ações", "Em aberto", "Nenhum"], ["it"] = ["Discusso", "Decisioni", "Azioni", "In sospeso", "Nessuno"],
        ["ja"] = ["議論", "決定事項", "アクション", "未解決", "なし"], ["zh"] = ["讨论", "决定", "行动", "未决", "无"]
    };
    private static readonly string[] Parts = ["Discussed", "Decisions", "Actions", "Open"];

    public Task<string> TranslateAsync(string english, string language) => TranslateByPartsAsync(english, language, text => llm.Value.ChatAsync(
        $"You translate from English into {Names.GetValueOrDefault(language, language)}. Translate all of it and add nothing. Answer with the translation only, as plain text on one line. Keep names and numbers as they are.",
        text, temperature: 0, maxTokens: 60 + text.Length));

    public static async Task<string> TranslateByPartsAsync(string english, string language, Func<string, Task<string>> translate)
    {
        var heads = Headings.GetValueOrDefault(language);
        async Task<string> One(string text) => (await translate(text)).ReplaceLineEndings(" ").Trim();
        async Task<string> Body(string body, bool actions)
        {
            if (body.Length == 0) return "";
            if (heads is not null && body.TrimEnd('.').Trim().Equals("none", StringComparison.OrdinalIgnoreCase)) return heads[4] + (language is "ja" or "zh" ? "。" : ".");
            if (!actions) return await One(body);
            var each = new List<string>();      // "who - what - by when": the name stays, the rest is translated
            foreach (var item in body.Split("; "))
            {
                var cut = item.IndexOf(" - ", StringComparison.Ordinal);
                each.Add(cut < 0 ? await One(item) : item[..(cut + 3)] + (await One(item[(cut + 3)..].Replace(" - ", ", "))).TrimEnd('.', '。'));
            }
            return string.Join("; ", each) + (language is "ja" or "zh" ? "。" : ".");
        }
        var lines = new List<string>(); var part = "";
        foreach (var line in english.ReplaceLineEndings("\n").Split('\n'))
        {
            var said = line.Trim();
            var head = System.Text.RegularExpressions.Regex.Match(said, @"^[*# ]*(Discussed|Decisions|Actions|Open):[* ]*(.*)$");
            if (said.Length == 0) lines.Add("");
            else if (head.Success)
            {
                part = head.Groups[1].Value;
                lines.Add(((heads?[Array.IndexOf(Parts, part)] ?? part) + ": " + await Body(head.Groups[2].Value.Trim(), part == "Actions")).TrimEnd());
            }
            else lines.Add(await Body(said, part == "Actions"));
        }
        return string.Join("\n", lines);
    }

    // The text spoken in the language, as 16 kHz, 16 bit, mono PCM (what the clients play).
    // A MALE ENGLISH VOICE (2026-12-07: "Leo is male"): the Piper voice "alan" of Text-To-Speech, which the settings hold for en-GB.
    // Asked for by the language of the text (2026-12-23: a second TTS with other settings spoke as a woman, the Controller giving it back the default voice).
    public Task<byte[]> SynthesiseMaleAsync(string text) => SpeakAsync(tts.Value, text, "en-GB");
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
    }
}
