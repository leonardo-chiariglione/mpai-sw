using System;
using System.Collections.Generic;
using System.Linq;
using Mpai.Osd.Speech;

namespace Mpai.Cae.Usc.Arp;

// What Audio Analysis for Preservation measures: where two recordings of the same tape are in step (the offset), and where the audio of the tape is irregular. Plain signal processing.
public static class AudioAnalysis
{
    // THE OFFSET of the audio of the Preservation Audio-Visual File from the Preservation Audio File, in samples (at the rate of the Preservation Audio File): av[i] = paf[i + offset],
    // so a positive offset is an Audio-Visual File that starts that much after the Preservation Audio File. Found by cross-correlation of the first two minutes: coarse, on the
    // signals reduced to about 4 kHz, then fine, at the full rate. The standard tolerates a misalignment of 10 s.
    public static int Offset(Audio paf, Audio av, double toleratedSeconds = 10)
    {
        if (av.Rate != paf.Rate) av = av.At(paf.Rate);
        var factor = Math.Max(1, paf.Rate / 4000); var span = (int)Math.Min(120.0 * paf.Rate, Math.Min(paf.Samples.Length, av.Samples.Length + toleratedSeconds * paf.Rate));
        var a = Reduce(paf.Samples, span, factor); var b = Reduce(av.Samples, (int)Math.Min(av.Samples.Length, span), factor);
        var n = Fft.NextPowerOfTwo(a.Length + b.Length);
        double[] ar = new double[n], ai = new double[n], br = new double[n], bi = new double[n];
        Array.Copy(a, ar, a.Length); Array.Copy(b, br, b.Length);
        Fft.Transform(ar, ai, false); Fft.Transform(br, bi, false);
        for (var k = 0; k < n; k++) { var re = ar[k] * br[k] + ai[k] * bi[k]; var im = ai[k] * br[k] - ar[k] * bi[k]; ar[k] = re; ai[k] = im; }
        Fft.Transform(ar, ai, true);                                                          // ar[k] = sum paf[i + k] * av[i]; the negative lags are at the end
        var limit = (int)(toleratedSeconds * paf.Rate / factor);
        double best = double.NegativeInfinity; var coarse = 0;
        for (var lag = -limit; lag <= limit; lag++)
        {
            var v = ar[lag >= 0 ? lag : n + lag];
            if (v > best) { best = v; coarse = lag; }
        }
        // fine: the lag around the coarse one that makes the full-rate signals most alike over two seconds
        var center = coarse * factor; var window = Math.Min(2 * paf.Rate, av.Samples.Length); double bestFine = double.NegativeInfinity; var result = center;
        for (var lag = center - 2 * factor; lag <= center + 2 * factor; lag++)
        {
            double sum = 0; var from = Math.Max(0, -lag); var to = Math.Min(window, paf.Samples.Length - lag);
            for (var i = from; i < to; i++) sum += (double)av.Samples[i] * paf.Samples[i + lag];
            if (sum > bestFine) { bestFine = sum; result = lag; }
        }
        return result;
    }

    private static double[] Reduce(short[] x, int length, int factor)
    {
        var r = new double[length / factor];
        for (var i = 0; i < r.Length; i++) { double s = 0; for (var k = 0; k < factor; k++) s += x[i * factor + k]; r[i] = s / factor; }
        return r;
    }

    // THE IRREGULARITIES OF THE AUDIO: a dropout (a stretch much quieter than its surroundings), a click (a sample far from its neighbours), a step in level (the level after is much higher
    // or lower than the level before). Found by the energy of 10 ms frames and by the differences of the samples; the ones close to one another are one.
    public static IReadOnlyList<(double Start, double End, string Kind)> Detect(Audio audio)
    {
        var found = new List<(double Start, double End, string Kind)>();
        var rate = audio.Rate; var x = audio.Samples; var frame = Math.Max(1, rate / 100);
        var frames = x.Length / frame; if (frames < 10) return found;
        var rms = new double[frames];
        for (var f = 0; f < frames; f++) { double s = 0; for (var i = 0; i < frame; i++) { var v = x[f * frame + i] / 32768.0; s += v * v; } rms[f] = Math.Sqrt(s / frame); }

        // dropouts: frames below 5 % of the median of their two seconds, for at least two frames
        var block = 200;
        for (var b = 0; b * block < frames; b++)
        {
            var from = b * block; var to = Math.Min(frames, from + block);
            var median = rms[from..to].OrderBy(v => v).ElementAt((to - from) / 2);
            if (median < 0.003) continue;                                                      // the tape is silent here: not a dropout
            var run = -1;
            for (var f = from; f <= to; f++)
            {
                var low = f < to && rms[f] < 0.05 * median;
                if (low && run < 0) run = f;
                else if (!low && run >= 0) { if (f - run >= 2) found.Add((run * frame / (double)rate, f * frame / (double)rate, "dropout")); run = -1; }
            }
        }

        // clicks: a difference of samples far above the typical one of its neighbourhood
        var window = Math.Max(1, rate / 20);
        for (var start = 0; start + window <= x.Length; start += window)
        {
            var diffs = new int[window - 1];
            for (var i = 1; i < window; i++) diffs[i - 1] = Math.Abs(x[start + i] - x[start + i - 1]);
            var median = diffs.OrderBy(v => v).ElementAt(diffs.Length / 2);
            var threshold = Math.Max(12.0 * Math.Max(median, 1), 4000);
            for (var i = 1; i < window; i++)
                if (diffs[i - 1] > threshold) { var t = (start + i) / (double)rate; found.Add((t - 0.002, t + 0.002, "click")); i += rate / 100; }
        }

        // steps in level: the mean energy of the second after a frame against that of the second before, more than 6 dB apart, taken where the difference is greatest
        var second = 100;
        if (frames > 2 * second)
        {
            var cumulative = new double[frames + 1];
            for (var f = 0; f < frames; f++) cumulative[f + 1] = cumulative[f] + rms[f] * rms[f];
            var delta = new double[frames];
            for (var f = second; f + second <= frames; f++)
            {
                var before = (cumulative[f] - cumulative[f - second]) / second; var after = (cumulative[f + second] - cumulative[f]) / second;
                if (before > 1e-8 && after > 1e-8) delta[f] = 10 * Math.Log10(after / before);
            }
            for (var f = second; f + second <= frames; f++)
            {
                if (Math.Abs(delta[f]) < 6) continue;
                var peak = f; while (f + 1 + second <= frames && Math.Abs(delta[f + 1]) >= 6) { f++; if (Math.Abs(delta[f]) > Math.Abs(delta[peak])) peak = f; }
                found.Add(((peak - 10) * frame / (double)rate, (peak + 10) * frame / (double)rate, "step"));
            }
        }

        // CHANGES OF THE SOUND (2026-11-30): where the sound of the 1.5 s after an instant is, on average, ten semitones or more higher or lower than that of the 1.5 s before (the centroid of
        // its spectrum, in semitones), taken where the jump is greatest. It says only WHERE the sound changes - music does it too: what the change is (a change of the speed of the
        // tape, ssv, or nothing) Tape Irregularity Classification decides from the Audio File of the instant.
        var bands = Bands(audio, out var hop); var span = (int)Math.Round(1.5 * rate / hop);
        if (bands.Length > 2 * span)
        {
            var jump = new double[bands.Length];
            for (var f = span; f + span <= bands.Length; f++) jump[f] = Centroid(bands, f, f + span) - Centroid(bands, f - span, f);
            for (var f = span; f + span <= bands.Length; f++)
            {
                if (Math.Abs(jump[f]) < 10) continue;
                var peak = f; while (f + 1 + span <= bands.Length && Math.Abs(jump[f + 1]) >= 10) { f++; if (Math.Abs(jump[f]) > Math.Abs(jump[peak])) peak = f; }
                var t = peak * hop / (double)rate; found.Add((t - 0.01, t + 0.01, "change"));
            }
        }

        // a dropout (or a click) changes the level of the second around it: the steps it makes at its edges are not steps of the tape
        var causes = found.Where(d => d.Kind != "step").ToList();
        found.RemoveAll(d => d.Kind == "step" && causes.Any(c => d.Start < c.End + 1.0 && d.End > c.Start - 1.0));

        // those that are one: within 50 ms of one another
        var merged = new List<(double Start, double End, string Kind)>();
        foreach (var d in found.OrderBy(d => d.Start))
        {
            if (merged.Count > 0 && d.Start <= merged[^1].End + 0.05) merged[^1] = (merged[^1].Start, Math.Max(merged[^1].End, d.End), merged[^1].Kind);
            else merged.Add(d);
        }
        return merged;
    }

    // THE POWER OF THE SOUND IN SEMITONES, 55 Hz to 7 kHz (84 bands), for frames of 4096 samples (Hann window) every 50 ms.
    private const int SemitoneBands = 84;
    private static double[][] Bands(Audio audio, out int hop)
    {
        const int n = 4096; hop = Math.Max(1, audio.Rate / 20); var x = audio.Samples;
        var band = new int[n / 2 + 1];
        for (var k = 0; k <= n / 2; k++) { var hz = k * (double)audio.Rate / n; band[k] = hz < 55 ? -1 : (int)Math.Floor(12 * Math.Log2(hz / 55)); if (band[k] >= SemitoneBands) band[k] = -1; }
        var frames = new List<double[]>(); var re = new double[n]; var im = new double[n];
        for (var s = 0; s + n <= x.Length; s += hop)
        {
            for (var i = 0; i < n; i++) { re[i] = x[s + i] * (0.5 - 0.5 * Math.Cos(2 * Math.PI * i / (n - 1))); im[i] = 0; }
            Fft.Transform(re, im, false);
            var b = new double[SemitoneBands];
            for (var k = 0; k <= n / 2; k++) if (band[k] >= 0) b[band[k]] += re[k] * re[k] + im[k] * im[k];
            frames.Add(b);
        }
        return frames.ToArray();
    }

    // The centroid, in semitones above 55 Hz, of the power of frames [from, to).
    private static double Centroid(double[][] bands, int from, int to)
    {
        double sum = 0, weighted = 0;
        for (var f = from; f < to; f++) for (var k = 0; k < SemitoneBands; k++) { sum += bands[f][k]; weighted += k * bands[f][k]; }
        return sum > 0 ? weighted / sum : 0;
    }

    // HOW MANY OCTAVES THE SOUND MOVES at an instant of a clip: the jump of the centroid of the second after over that of the second before, in whole octaves (-2 to 2; 0 when it is under
    // half an octave). A tape whose recording speed changes plays, after the instant, 2^octaves times faster: an octave higher for each doubling. A STAND-IN for a measure of the speed.
    public static int OctaveShift(Audio clip, double at)
    {
        var bands = Bands(clip, out var hop); var f = (int)Math.Round(at * clip.Rate / hop); var span = Math.Max(1, clip.Rate / hop);
        var from = Math.Max(0, f - span); var to = Math.Min(bands.Length, f + span);
        if (f - from < span / 2 || to - f < span / 2) return 0;
        return Math.Clamp((int)Math.Round((Centroid(bands, f, to) - Centroid(bands, from, f)) / 12), -2, 2);
    }
}
