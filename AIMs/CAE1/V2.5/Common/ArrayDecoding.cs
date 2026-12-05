using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;

namespace Mpai.Cae.Usc;

// THE AUDIO OF A MICROPHONE ARRAY IN THE FORMAT ITS QUALIFIER STATES (2026-12-05). A third party's Audio Object comes in the format of whoever made it: what its data is, the Audio
// Qualifier says (TFA: TransportFormat.FileFormats). 16-bit WAV is read here; the other formats, and other kinds of WAV, are decoded by FFmpeg, a dependency of this Implementation:
// the program named by MPAI_FFMPEG, else the one on the PATH, else the one winget installed. Every channel is kept. With no decoder the object is refused with the reason.
// A format that compresses with loss changes the differences between the channels, from which directions are found: the result may be worse than from the same audio without loss.
public static class ArrayDecoding
{
    private const int LongestSeconds = 61;

    private static readonly Dictionary<string, string> Demuxers = new(StringComparer.OrdinalIgnoreCase)
    { ["WAV"] = "wav", ["FLAC"] = "flac", ["MP3"] = "mp3", ["OGG"] = "ogg", ["Opus"] = "ogg", ["MP4"] = "mov", ["ALAC"] = "mov", ["AAC"] = "aac", ["AIFF"] = "aiff" };

    public static MultiAudio Decode(byte[] file, string? format)
    {
        if (format is null || format.Equals("WAV", StringComparison.OrdinalIgnoreCase))
        {
            try { return MultiAudio.FromWav(file); }
            catch (FormatException) when (format is not null && Ffmpeg() is not null) { }      // a WAV that is not 16 bit
        }
        if (!Demuxers.TryGetValue(format ?? "WAV", out var demuxer)) throw new FormatException($"The Audio Object is an audio file of format {format}: there is no decoder of it here.");
        var ffmpeg = Ffmpeg() ?? throw new FormatException($"The Audio Object is an audio file of format {format} and FFmpeg, which decodes it, is not on this machine.");

        var folder = Directory.CreateTempSubdirectory("mpai-array-");
        try
        {
            var given = Path.Combine(folder.FullName, "given"); var decoded = Path.Combine(folder.FullName, "decoded.wav");
            File.WriteAllBytes(given, file);
            var start = new ProcessStartInfo(ffmpeg) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true };
            // only files: what an object holds cannot make FFmpeg open an address
            foreach (var a in new[] { "-v", "error", "-protocol_whitelist", "file", "-f", demuxer, "-i", given, "-vn", "-t", LongestSeconds.ToString(), "-c:a", "pcm_s16le", "-f", "wav", decoded })
                start.ArgumentList.Add(a);
            using var p = Process.Start(start)!;
            var said = p.StandardError.ReadToEndAsync();
            if (!p.WaitForExit(60_000)) { p.Kill(); throw new FormatException($"The audio of format {format} was not decoded in time."); }
            if (p.ExitCode != 0 || !File.Exists(decoded)) throw new FormatException($"The audio was not decoded as {format}: {said.Result.Replace(folder.FullName, "").Trim()}");
            return MultiAudio.FromWav(File.ReadAllBytes(decoded));
        }
        finally { try { folder.Delete(true); } catch (IOException) { } }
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
