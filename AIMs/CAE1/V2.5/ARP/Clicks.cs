using System;

namespace Mpai.Cae.Usc.Arp;

// THE REPAIR OF A CLICK (2026-11-30, AN IMPLEMENTATION EXTRA: CAE-USC V2.5 gives Tape Audio Restoration speed, equalisation and reading backwards only; a click, da, is documented in the
// Preservation Master and here also repaired in the Access Copy). The samples of the click are replaced by what the sound around it predicts: a linear prediction (order 32) fitted on the
// 20 ms before the click carries the sound forward over it, one fitted on the 20 ms after carries it backward, and the two are cross-faded. Plain signal processing.
public static class Clicks
{
    public const double MaxSeconds = 0.02;        // a da longer than this is a dropout, not a click: it is not repaired
    private const int Order = 32;

    // Repairs the click found in x[from, to) in place: only the samples the click damaged (Locate), not the whole window of the irregularity.
    public static void Repair(short[] x, int rate, int from, int to)
    {
        from = Math.Max(0, from); to = Math.Min(x.Length, to); if (to <= from) return;
        (from, to) = Locate(x, rate, from, to);
        var gap = to - from; if (gap <= 0) return;
        var context = Math.Max(4 * Order, rate / 50);
        if (from < context || to + context > x.Length) { Linear(x, from, to); return; }

        var before = new double[context]; for (var i = 0; i < context; i++) before[i] = x[from - context + i];
        var after = new double[context]; for (var i = 0; i < context; i++) after[i] = x[to + context - 1 - i];      // reversed: predicting backward is predicting forward on it
        var forward = Extrapolate(before, gap); var backward = Extrapolate(after, gap);
        for (var i = 0; i < gap; i++)
        {
            var w = (i + 1.0) / (gap + 1.0);
            var v = (1 - w) * forward[i] + w * backward[gap - 1 - i];
            x[from + i] = (short)Math.Clamp(Math.Round(v), short.MinValue, short.MaxValue);
        }
    }

    // THE DAMAGED SAMPLES of a window: those whose difference from the previous sample is far above the typical one of the 50 ms around (twelve times its median, as the Audio Analysis
    // finds clicks), from the first to the last, with two samples more on each side. The window itself when none stands out.
    private static (int From, int To) Locate(short[] x, int rate, int from, int to)
    {
        var lo = Math.Max(1, from - rate / 40); var hi = Math.Min(x.Length, to + rate / 40);
        var diffs = new int[hi - lo]; for (var i = lo; i < hi; i++) diffs[i - lo] = Math.Abs(x[i] - x[i - 1]);
        var sorted = (int[])diffs.Clone(); Array.Sort(sorted); var threshold = 12.0 * Math.Max(sorted[sorted.Length / 2], 1);
        int first = -1, last = -1;
        for (var i = Math.Max(1, from); i < to; i++) if (Math.Abs(x[i] - x[i - 1]) > threshold) { if (first < 0) first = i - 1; last = i; }
        return first < 0 ? (from, to) : (Math.Max(0, first - 2), Math.Min(x.Length, last + 3));
    }

    // The next n samples of a signal, by the linear prediction fitted on it (autocorrelation, Levinson-Durbin).
    private static double[] Extrapolate(double[] s, int n)
    {
        var r = new double[Order + 1];
        for (var k = 0; k <= Order; k++) { double sum = 0; for (var i = k; i < s.Length; i++) sum += s[i] * s[i - k]; r[k] = sum; }
        r[0] *= 1.0001;                                                                    // a little white noise: a stable predictor for any signal
        var a = new double[Order + 1]; a[0] = 1; var e = r[0];
        if (e <= 0) return new double[n];
        for (var m = 1; m <= Order; m++)
        {
            double acc = r[m]; for (var j = 1; j < m; j++) acc += a[j] * r[m - j];
            var k = -acc / e; var prev = (double[])a.Clone();
            for (var j = 1; j < m; j++) a[j] = prev[j] + k * prev[m - j];
            a[m] = k; e *= 1 - k * k; if (e <= 0) break;
        }
        var buffer = new double[s.Length + n]; Array.Copy(s, buffer, s.Length);
        for (var i = s.Length; i < buffer.Length; i++) { double v = 0; for (var j = 1; j <= Order; j++) v -= a[j] * buffer[i - j]; buffer[i] = v; }
        var result = new double[n]; Array.Copy(buffer, s.Length, result, 0, n); return result;
    }

    private static void Linear(short[] x, int from, int to)
    {
        double a = from > 0 ? x[from - 1] : 0, b = to < x.Length ? x[to] : 0;
        for (var i = from; i < to; i++) x[i] = (short)Math.Round(a + (b - a) * (i - from + 1) / (to - from + 1));
    }
}
