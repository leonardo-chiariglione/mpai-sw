using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;

using Mpai.Core;

namespace Mpai.SpatialAudio;

// THE SAMPLES OF A SOUND THAT IS NOT WAV (2026-12-04): what the data is, the Audio Qualifier of the Object says (TFA: TransportFormat.FileFormats) - not a file name and not a
// guess. FLAC, MP3 and OGG are decoded by FFmpeg, a dependency of this code on the machine that renders: the program named by MPAI_FFMPEG, else the one on the PATH, else the
// one winget installed. With none, the sound is refused with the reason: it is never given as silence.
public static class AudioDecoding
{
    public static float[] Mono(BasicAudioObject bao, int rate)
    {
        var format = bao.AudioQualifier?.Formats?.TransportFormat?.FileFormats;
        if (format is null || format == AudioFileFormat.Wav) return SceneAudio.Mono(bao.Data, rate);      // an Object that states no format is WAV, as every one was before
        var demuxer = format == AudioFileFormat.Flac ? "flac" : format == AudioFileFormat.Mp3 ? "mp3" : format == AudioFileFormat.Ogg ? "ogg"
            : throw new InvalidOperationException($"the sound {bao.BasicAudioObjectID} is {format}: there is no decoder of it here.");
        var ffmpeg = Ffmpeg() ?? throw new InvalidOperationException($"the sound {bao.BasicAudioObjectID} is {format} and FFmpeg, which decodes it, is not on this machine.");

        var start = new ProcessStartInfo(ffmpeg) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true };
        // only its own pipes: what a sound holds cannot make FFmpeg open a file or an address
        foreach (var a in new[] { "-v", "error", "-protocol_whitelist", "pipe", "-f", demuxer, "-i", "pipe:0", "-vn", "-ac", "1", "-ar", rate.ToString(System.Globalization.CultureInfo.InvariantCulture), "-t", ((int)SceneAudio.LongestSound + 1).ToString(System.Globalization.CultureInfo.InvariantCulture), "-f", "f32le", "pipe:1" })
            start.ArgumentList.Add(a);
        using var p = Process.Start(start)!;
        var data = bao.Data;
        var feeding = Task.Run(() => { try { p.StandardInput.BaseStream.Write(data); p.StandardInput.Close(); } catch (IOException) { } });
        var said = p.StandardError.ReadToEndAsync();
        var decoded = new MemoryStream();
        p.StandardOutput.BaseStream.CopyTo(decoded);
        p.WaitForExit(); feeding.Wait();
        if (decoded.Length / 4 > SceneAudio.LongestSound * rate) throw SceneAudio.TooLong($"the sound {bao.BasicAudioObjectID} is too long");
        var samples = new float[decoded.Length / 4];
        Buffer.BlockCopy(decoded.GetBuffer(), 0, samples, 0, samples.Length * 4);
        if (samples.Length == 0) throw new InvalidOperationException($"the sound {bao.BasicAudioObjectID} was not decoded as {format}: {said.Result.Trim()}");
        return samples;
    }

    private static string? Ffmpeg()
    {
        if (Environment.GetEnvironmentVariable("MPAI_FFMPEG") is { Length: > 0 } given && File.Exists(given)) return given;
        var name = OperatingSystem.IsWindows() ? "ffmpeg.exe" : "ffmpeg";
        foreach (var dir in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
            try { var f = Path.Combine(dir.Trim('"'), name); if (File.Exists(f)) return f; } catch (ArgumentException) { }
        var winget = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft", "WinGet", "Packages");
        if (Directory.Exists(winget))
            foreach (var package in Directory.EnumerateDirectories(winget, "*FFmpeg*"))
                foreach (var f in Directory.EnumerateFiles(package, name, SearchOption.AllDirectories)) return f;
        return null;
    }
}
