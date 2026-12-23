// NOTICE (third-party models and data). This source file is released under the BSD 3-Clause licence of this repository.
// The models and the databases it uses, and the data derived from them, are not part of it: each has its own licence, and some
// restrict use (for example to non-commercial research). Read THIRD-PARTY-NOTICES.md and the Terms of the AccessSources of the AIM.
using System;
using System.Collections.Generic;
using System.IO;

using Mmc.Tts;
using Mmc.Tts.Piper;

namespace Mpai.Aims.Tts;

// Builds the Piper-backed TTS AIM from deployment settings.
//
// Settings:
//   PiperExecutable            piper(.exe)
//   VoiceModel, VoiceConfig    the DEFAULT voice
//   Voice:<lang>               a voice for that language, e.g.
//                              "Voice:it" : "D:\...\it_IT-riccardo-x_low.onnx"
//   VoiceConfig:<lang>         optional; defaults to "<Voice:lang>.json",
//                              which is Piper's own naming convention
//
// Piper is one voice per model file, so a multilingual pipeline needs one entry
// per language. With no Voice:<lang> settings the AIM behaves exactly as before:
// a single voice, whatever the language of the text.
public static class TtsFactory
{
    private const string VoicePrefix  = "Voice:";
    private const string ConfigPrefix = "VoiceConfig:";

    public static PiperTtsAim Create(
        IReadOnlyDictionary<string, string> settings)
    {
        var runner =
            new PiperProcessRunner(
                new PiperConfiguration
                {
                    ExecutablePath = Setting(settings, "PiperExecutable"),
                    // "PiperResident": "false" starts piper for every text, as before.
                    Resident = !(settings.TryGetValue("PiperResident", out var resident) &&
                                 resident.Equals("false", StringComparison.OrdinalIgnoreCase))
                });

        var defaultVoice =
            BuildVoice(
                runner,
                Setting(settings, "VoiceModel"),
                Setting(settings, "VoiceConfig"));

        var voices =
            BuildVoices(runner, settings, defaultVoice);

        return new PiperTtsAim(
            defaultVoice.Engine,
            defaultVoice.Profile,
            voices)
        {
            // A NETWORK GIVEN AS THE SPEECH MODEL (a Piper/VITS voice made from the
            // speech of a speaker), named by its ID: <SpeechNetworks>\<id>\<id>.onnx, the
            // folder of networks of this deployment (Models/SRS-LJ by default), spoken
            // with the same piper program.
            NetworkVoice = id => BuildVoice(runner, NetworkFile(settings, id), NetworkFile(settings, id) + ".json")
        };
    }

    // One voice per "Voice:<lang>" setting, plus the default voice registered
    // under its own language so that naming it explicitly also works.
    private static Dictionary<string, PiperVoice> BuildVoices(
        IPiperProcessRunner runner,
        IReadOnlyDictionary<string, string> settings,
        PiperVoice defaultVoice)
    {
        var voices = new Dictionary<string, PiperVoice>();

        var defaultLanguage = Primary(defaultVoice.Profile.LanguageCode);
        if (defaultLanguage.Length > 0)
        {
            voices[defaultLanguage] = defaultVoice;
        }

        foreach (var setting in settings)
        {
            if (!setting.Key.StartsWith(VoicePrefix, StringComparison.OrdinalIgnoreCase))
                continue;

            var language = Primary(setting.Key.Substring(VoicePrefix.Length));
            if (language.Length == 0 || string.IsNullOrWhiteSpace(setting.Value))
                continue;

            // RESOLVED, LIKE EVERY OTHER PATH. These are read from the dictionary
            // directly rather than through Setting(), so they were used exactly as
            // written - and a relative path then depended on the working directory
            // rather than on where the application lives. The applications happened
            // to run from a directory where it held; a Service started elsewhere
            // found no voice at all and said nothing but 'not found'.
            var modelPath = Mpai.Core.MpaiPaths.Resolve(setting.Value);

            // Piper ships "x.onnx" beside "x.onnx.json"; allow an override.
            var configKey  = ConfigPrefix + setting.Key.Substring(VoicePrefix.Length);
            var configPath =
                settings.TryGetValue(configKey, out var explicitConfig) &&
                !string.IsNullOrWhiteSpace(explicitConfig)
                    ? Mpai.Core.MpaiPaths.Resolve(explicitConfig)
                    : modelPath + ".json";

            if (!File.Exists(modelPath))
            {
                Console.WriteLine(
                    $"[MMC-TTS-V2.5] voice for '{language}' not found at {modelPath}; ignored. " +
                    $"(root: {Mpai.Core.MpaiPaths.Root})");
                continue;
            }

            var made = BuildVoice(runner, modelPath, configPath);
            voices[language] = made;
            // ALSO UNDER ITS OWN REGION (2026-12-23: en-GB is a male voice, en-US a female one; both are "en"): text in en-GB is said by the en-GB voice
            var region = setting.Key.Substring(VoicePrefix.Length).Trim().ToLowerInvariant().Replace('_', '-');
            if (region != language) voices[region] = made;
        }

        if (voices.Count > 1)
        {
            Console.WriteLine(
                $"[MMC-TTS-V2.5] voices configured: {string.Join(", ", voices.Keys)}");
        }

        return voices;
    }

    // The network of a Speech Model by its ID, in the folder of networks the setting SpeechNetworks names. An ID that is not a plain name, or names no network, is refused.
    public static string NetworkFile(IReadOnlyDictionary<string, string> settings, string id)
    {
        if (string.IsNullOrWhiteSpace(id) || id.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || id.Contains("..", StringComparison.Ordinal))
            throw new InvalidOperationException($"'{id}' is not the name of a network.");
        var folder = Mpai.Core.MpaiPaths.Resolve(settings.TryGetValue("SpeechNetworks", out var f) && !string.IsNullOrWhiteSpace(f) ? f : "Models/SRS-LJ");
        var file = Path.Combine(folder, id, id + ".onnx");
        if (!File.Exists(file) || !File.Exists(file + ".json")) throw new InvalidOperationException($"This deployment has no network {id} (in {folder}).");
        return file;
    }

    private static PiperVoice BuildVoice(
        IPiperProcessRunner runner,
        string modelPath,
        string configPath)
    {
        var configuration =
            new MpaiTtsV1Configuration
            {
                ModelPath  = modelPath,
                ConfigPath = configPath
            };

        var engine =
            new MpaiTtsV1(
                runner,
                new SpeechObjectBuilder(),
                configuration);

        return new PiperVoice(
            engine,
            PiperVoiceProfile.Load(configPath));
    }

    // "it" / "it-IT" / "it_IT" -> "it".
    private static string Primary(string? languageCode)
    {
        if (string.IsNullOrWhiteSpace(languageCode)) return string.Empty;

        var head = languageCode.Trim().ToLowerInvariant().Split('-', '_')[0];

        return head.Length <= 2 ? head : head.Substring(0, 2);
    }

    private static string Setting(
        IReadOnlyDictionary<string, string> settings,
        string key)
    {
        if (!settings.TryGetValue(key, out var value) ||
            string.IsNullOrWhiteSpace(value))
        {
            throw new InvalidOperationException(
                $"MMC-TTS-V2.5 setting '{key}' is missing.");
        }

        // A RELATIVE SETTING IS RESOLVED AGAINST THE APPLICATION'S OWN ROOT.
        // Every setting here names a file - a model, or the program that reads
        // one - and naming it absolutely binds the installation to one machine.
        // A user must be able to put the folder where they like and run it.
        return Mpai.Core.MpaiPaths.Resolve(value);
    }
}