using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;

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

        // The audio goes to FFmpeg and comes back through pipes: no file is written or read (AIM-5). "cache:" lets FFmpeg go back in what it was given, which some formats (MP4) need.
        var start = new ProcessStartInfo(ffmpeg) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true };
        // only the pipe: what an object holds cannot make FFmpeg open a file or an address
        foreach (var a in new[] { "-v", "error", "-protocol_whitelist", "pipe,cache", "-f", demuxer, "-i", "cache:pipe:0", "-vn", "-t", LongestSeconds.ToString(), "-c:a", "pcm_s16le", "-f", "wav", "pipe:1" })
            start.ArgumentList.Add(a);
        using var p = Process.Start(start)!;
        var said = p.StandardError.ReadToEndAsync();
        var decoded = new MemoryStream();
        var taken = p.StandardOutput.BaseStream.CopyToAsync(decoded);
        var given = Task.Run(() =>
        {
            try { p.StandardInput.BaseStream.Write(file); p.StandardInput.Close(); }
            catch (IOException) { }                                   // FFmpeg stopped reading: its exit code and what it said tell why
        });
        if (!p.WaitForExit(60_000)) { p.Kill(); throw new FormatException($"The audio of format {format} was not decoded in time."); }
        Task.WaitAll(given, taken);
        if (p.ExitCode != 0 || decoded.Length == 0) throw new FormatException($"The audio was not decoded as {format}: {said.Result.Trim()}");
        return MultiAudio.FromWav(Sized(decoded.ToArray()));
    }

    // A WAV written to a pipe does not say how long it is (FFmpeg cannot go back to its header): the sizes are set to what was received.
    private static byte[] Sized(byte[] wav)
    {
        if (wav.Length < 12) return wav;
        BitConverter.TryWriteBytes(wav.AsSpan(4), wav.Length - 8);
        for (var at = 12; at + 8 <= wav.Length;)
        {
            var size = BitConverter.ToInt32(wav, at + 4);
            if (wav.AsSpan(at, 4).SequenceEqual("data"u8)) { BitConverter.TryWriteBytes(wav.AsSpan(at + 4), wav.Length - at - 8); break; }
            if (size < 0) break;
            at += 8 + size + (size & 1);
        }
        return wav;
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
