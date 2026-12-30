// NOTICE (third-party models and data). This source file is released under the BSD 3-Clause licence of this repository.
// The models it uses (IndexTTS 2.5 of bilibili, Whisper) are not part of it: each has its own licence.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using Mpai.Osd.Speech;

namespace Mpai.Cae.Usc.Ees;

// EMOTION BY A NEURAL NETWORK (2026-12-30: the rules that change pitch, speed and level did not sound happy or angry). The words of the Emotionless Speech are recognised (Whisper) and
// spoken anew by IndexTTS 2.5 in the voice of that speech, with the emotion and its degree. Settings of Neural Emotion Insertion: "EmotionModel": "indextts"; "IndexTtsHome", the folder
// with code\ (its checkpoints and its .venv); "WhisperExecutable" and "WhisperModel".
public sealed class IndexTts(string home, string whisper, string whisperModel)
{
    // the eight of IndexTTS: happy, angry, sad, afraid, disgusted, melancholic, surprised, calm. Hurt and Retrospection are nearest to melancholic; Pride or shame has none: calm.
    private static readonly Dictionary<string, int> Index = new(StringComparer.OrdinalIgnoreCase)
    {
        ["HAPPINESS"] = 0, ["ANGER"] = 1, ["SADNESS"] = 2, ["FEAR"] = 3, ["DISGUST"] = 4, ["HURT"] = 5, ["RETROSPECTION"] = 5, ["CALMNESS"] = 7, ["PRIDE/SHAME"] = 7
    };

    // one engine for the machine: the graphics card holds one model
    private static readonly object One = new();
    private static Process? engine;

    public Audio Speak(Audio speech, string category, double degree)
    {
        var emotion = new double[8];
        emotion[Index.GetValueOrDefault(category, 7)] = Math.Clamp(degree, 0.1, 1.0);
        return Say(speech, (request, _) => request["emotion"] = new JsonArray(emotion.Select(v => (JsonNode)JsonValue.Create(v)!).ToArray()));
    }

    // The emotion taken from a model recording (Speak Model with Emotion). Medium (0.5) is 0.8 of the model's emotion, 1 is all of it.
    public Audio SpeakAs(Audio speech, Audio model, double degree)
    {
        var alpha = degree < 0.5 ? degree * 1.6 : 0.8 + (degree - 0.5) * 0.4;
        return Say(speech, (request, work) =>
        {
            var path = Path.Combine(work, "model.wav");
            File.WriteAllBytes(path, model.ToWav());
            request["model"] = path; request["alpha"] = Math.Clamp(alpha, 0.1, 1.0);
        });
    }

    private Audio Say(Audio speech, Action<JsonObject, string> how)
    {
        var work = Path.Combine(Path.GetTempPath(), "indextts-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(work);
        try
        {
            var input = Path.Combine(work, "in.wav"); var output = Path.Combine(work, "out.wav");
            File.WriteAllBytes(input, speech.ToWav());
            var words = Words(input);
            if (words.Length == 0) throw new InvalidOperationException("No words were recognised in the speech.");
            var request = new JsonObject { ["wav"] = input, ["text"] = words, ["out"] = output };
            how(request, work);
            Ask(request);
            return Audio.FromWav(File.ReadAllBytes(output));
        }
        finally { try { Directory.Delete(work, true); } catch { } }
    }

    private string Words(string wav)
    {
        var info = new ProcessStartInfo(whisper) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true, StandardOutputEncoding = Encoding.UTF8 };
        foreach (var a in new[] { "-m", whisperModel, "-l", "en", "-nt", "-f", wav }) info.ArgumentList.Add(a);
        using var process = Process.Start(info) ?? throw new InvalidOperationException("The speech recogniser did not start.");
        var error = process.StandardError.ReadToEndAsync(); var said = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        if (process.ExitCode != 0) throw new InvalidOperationException("The speech recogniser failed: " + string.Join(" ", error.Result.Split('\n').TakeLast(3)).Trim());
        return System.Text.RegularExpressions.Regex.Replace(said, @"\[[^\]]*\]|\([^)]*\)|\s+", " ").Trim();
    }

    private void Ask(JsonObject request)
    {
        lock (One)
        {
            if (engine is null || engine.HasExited) engine = Start();
            engine.StandardInput.WriteLine(request.ToJsonString()); engine.StandardInput.Flush();
            var read = engine.StandardOutput.ReadLineAsync();
            if (!read.Wait(TimeSpan.FromMinutes(5)) || read.Result is not { } line)
            {
                try { engine.Kill(true); } catch { }
                engine = null;
                throw new InvalidOperationException("The voice engine did not answer.");
            }
            var answer = JsonNode.Parse(line);
            if (answer?["ok"]?.GetValue<bool>() != true) throw new InvalidOperationException("The voice engine failed: " + answer?["error"]);
        }
    }

    private Process Start()
    {
        var code = Path.Combine(home, "code");
        var python = Path.Combine(code, ".venv", "Scripts", "python.exe");
        var script = Path.Combine(Path.GetDirectoryName(typeof(IndexTts).Assembly.Location) ?? AppContext.BaseDirectory, "indextts_worker.py");
        if (!File.Exists(python)) throw new InvalidOperationException($"The Python of the voice engine is not at {python} (setting IndexTtsHome).");
        var info = new ProcessStartInfo(python) { RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true };
        foreach (var a in new[] { "-W", "ignore", script, code, "120" }) info.ArgumentList.Add(a);
        info.Environment["HF_HOME"] = Path.Combine(home, "hf"); info.Environment["PYTHONIOENCODING"] = "utf-8";
        var process = Process.Start(info) ?? throw new InvalidOperationException("The voice engine did not start.");
        process.ErrorDataReceived += (_, _) => { };                 // read, or the engine stops when the pipe is full
        process.BeginErrorReadLine();
        return process;
    }
}
