// NOTICE (third-party models and data). This source file is released under the BSD 3-Clause licence of this repository.
// The model it runs was TRAINED ON SIMULATED SPEED ERRORS (resampling) OF PUBLIC-DOMAIN / CC0 MUSIC AND OF SPEECH, not on real tapes (Test\Tools\TapeSpeed).
using System;
using System.Collections.Generic;
using System.Linq;

using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using Mpai.Onnx;
using Mpai.Osd.Speech;

namespace Mpai.Cae.Usc.Arp;

// THE SPECTRAL SPEED DETECTOR OF CAE-AAP (N-76, 2026-12-06): an ONNX model (TapeSpeedClassifier.onnx) the Controller obtained from Access (the AccessSources of the L3 of the AIM,
// Setting "SpeedModel") and checked against its SHA-256. After the Audio Analyzer of "From Tape to Code" (Bosi, Canazza, Pretto et al.): a CNN on the spectrogram of ONE SECOND
// that says at what speed the tape is played against the speed it was written at - right (x1), twice (x2), half (x0.5), four times (x4), a quarter (x0.25).
// The model takes 1 s of mono 16 kHz audio (-1..1) and gives five logits; the spectrogram is part of its graph. A WHOLE RECORDING is judged by adding the log-probabilities of its
// seconds that have sound in them, not noise and not one tone over noise (Judge): a tape wrong from start to end is a tape whose seconds, together, say so.
public sealed class TapeSpeedModel : IDisposable
{
    public static readonly string[] Classes = ["x1", "x2", "x0.5", "x4", "x0.25"];
    public static readonly double[] Factors = [1.0, 2.0, 0.5, 4.0, 0.25];          // played / written
    public const int Rate = 16000, WindowSamples = Rate;
    public const double MinRms = 0.003;                                             // a second quieter than this is not judged (as train_speed.py)
    // A SECOND OF NOISE SAYS NOTHING OF THE SPEED (N-76): white noise is white at any speed. A second whose spectrum is as flat as noise (spectral flatness, the geometric over
    // the arithmetic mean of its power spectrum, above MaxFlatness: white noise gives about 0.56, music and speech with tape hiss far less) is not judged; a recording with no
    // other second gets no verdict. Found with the white-noise tape of CaeUscV25ArpModuleTests, which the network judged twice too fast with certainty.
    public const double MaxFlatness = 0.4;
    // A SECOND OF ONE TONE OVER NOISE SAYS NOTHING OF THE SPEED EITHER (found with the 220 Hz tone and noise of CaeUscV25AppTests, judged a quarter of the speed with certainty):
    // its flatness is low because of the tone, but without the tone (ToneBins on each side of the strongest bin) what is left is as flat as noise. Such a second is not judged.
    // On the 4,079 held-out seconds of music and speech (Test\Tools\TapeSpeed) no second was left out by this: the highest was 0.354.
    public const int ToneBins = 20;

    public static double Flatness(float[] second) => Flatness(Power(second), -1);

    // The flatness of the second without its strongest tone.
    public static double FlatnessWithoutTone(float[] second)
    {
        var p = Power(second); var k = 0;
        for (var i = 1; i < p.Length; i++) if (p[i] > p[k]) k = i;
        return Flatness(p, k);
    }

    private static double[] Power(float[] second)
    {
        var n = Fft.NextPowerOfTwo(second.Length);
        var re = new double[n]; var im = new double[n];
        for (var i = 0; i < second.Length; i++) re[i] = second[i];
        Fft.Transform(re, im, false);
        var p = new double[n / 2 - 1];                                              // bins 1 .. n/2-1
        for (var k = 1; k < n / 2; k++) p[k - 1] = re[k] * re[k] + im[k] * im[k] + 1e-20;
        return p;
    }

    private static double Flatness(double[] p, int tone)
    {
        double logSum = 0, sum = 0; var count = 0;
        for (var k = 0; k < p.Length; k++)
        {
            if (tone >= 0 && Math.Abs(k - tone) <= ToneBins) continue;
            logSum += Math.Log(p[k]); sum += p[k]; count++;
        }
        return Math.Exp(logSum / count) / (sum / count);
    }

    private readonly InferenceSession _session;
    private readonly string _input, _output;

    public TapeSpeedModel(string modelPath)
    {
        _session = OnnxSessions.Shared(modelPath);
        _input = _session.InputMetadata.Keys.First();
        _output = _session.OutputMetadata.Keys.First();
    }

    public sealed record Verdict(string Class, double Factor, double Probability, int SecondsJudged, IReadOnlyList<double> Probabilities, IReadOnlyList<string> PerSecond);

    // The logits of one or more seconds (each WindowSamples long).
    public double[][] Logits(IReadOnlyList<float[]> seconds)
    {
        var data = new float[seconds.Count * WindowSamples];
        for (var k = 0; k < seconds.Count; k++) Array.Copy(seconds[k], 0, data, k * WindowSamples, WindowSamples);
        using var results = _session.Run([NamedOnnxValue.CreateFromTensor(_input, new DenseTensor<float>(data, [seconds.Count, WindowSamples]))]);
        var flat = results.First(r => r.Name == _output).AsEnumerable<float>().Select(v => (double)v).ToArray();
        return Enumerable.Range(0, seconds.Count).Select(k => flat[(k * Classes.Length)..((k + 1) * Classes.Length)]).ToArray();
    }

    // The speed of the whole recording: its seconds (every second; the last one ends at the end), those with sound that is not noise nor one tone over noise, their log-probabilities added. Null for less
    // than a second, or when every second is silence, noise or a tone over noise.
    public Verdict? Judge(Audio audio)
    {
        var at = TapeIrregularityModel.To16k(audio);
        var x = at.Samples;
        if (x.Length < WindowSamples) return null;
        var starts = new List<int>();
        for (var s = 0; s + WindowSamples <= x.Length; s += WindowSamples) starts.Add(s);
        if ((x.Length - WindowSamples) % WindowSamples != 0) starts.Add(x.Length - WindowSamples);
        var seconds = new List<float[]>();
        var all = new List<float[]>();                                              // kept for a reader; not judged
        foreach (var s in starts)
        {
            var w = new float[WindowSamples]; double sum = 0;
            for (var i = 0; i < WindowSamples; i++) { w[i] = x[s + i] / 32768f; sum += w[i] * (double)w[i]; }
            all.Add(w);
            if (Math.Sqrt(sum / WindowSamples) > MinRms && Flatness(w) <= MaxFlatness && FlatnessWithoutTone(w) <= MaxFlatness) seconds.Add(w);
        }
        if (seconds.Count == 0) return null;                                       // nothing but silence or noise: no verdict
        var total = new double[Classes.Length]; var perSecond = new List<string>();
        for (var b = 0; b < seconds.Count; b += 64)
            foreach (var l in Logits(seconds.Skip(b).Take(64).ToList()))
            {
                var max = l.Max(); var log = Math.Log(l.Sum(v => Math.Exp(v - max))) + max;
                for (var c = 0; c < total.Length; c++) total[c] += l[c] - log;
                perSecond.Add(Classes[Array.IndexOf(l, max)]);
            }
        var top = total.Max(); var e = total.Select(v => Math.Exp(v - top)).ToArray(); var z = e.Sum();
        var p = e.Select(v => v / z).ToArray();
        var best = Array.IndexOf(p, p.Max());
        return new Verdict(Classes[best], Factors[best], p[best], seconds.Count, p, perSecond);
    }

    private int _released;
    public void Dispose() { if (System.Threading.Interlocked.Exchange(ref _released, 1) == 0) OnnxSessions.Release(_session); }
}
