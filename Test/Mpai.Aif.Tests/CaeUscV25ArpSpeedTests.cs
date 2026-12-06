using System.Text.Json;
using System.Text.Json.Nodes;
using AIF.Controller;
using Mpai.Cae.Usc;
using Mpai.Cae.Usc.Arp;
using Mpai.Osd.Speech;

namespace Mpai.Aif.Tests;

// CAE-USC V2.5, Audio Recording Preservation: THE SPEED OF A TAPE (night request N-76, 2026-12-06).
//   - A change of speed and a change back: Tape Irregularity Classification measures each change from the speed the one before left (before: from 7.5 ips each time, so the change
//     back was given "written at 15 ips" and Tape Audio Restoration slowed a section that was right).
//   - A tape wrong from start to end: the spectral speed detector of Audio Analysis for Preservation (TapeSpeedModel, Setting "SpeedModel" of its L3) judges the whole Preservation
//     Audio File; the ssv it gives at 0 s is kept by the classifier and corrected by Tape Audio Restoration.
// The tapes are in Test/App/ARP (made by Test/Tools/TapeSpeed/make_app_tapes.py). The detector was TRAINED ON SIMULATED SPEED ERRORS, not on real tapes.
[Trait("Group", "Fast")]
[Trait("Blocks", "Yes")]
public class CaeUscV25ArpSpeedTests
{
    private const string Paf = "OSD-BAO-V1.5#paf", Av = "OSD-BMO-V1.5#av", VideoIrr = "CAE-IRR-V2.5#v", Files = "OSD-BAO-V1.5#files", AudioIrr = "CAE-IRR-V2.5#a",
                         ImagesIn = "OSD-BVO-V1.5#i", Irr = "CAE-IRR-V2.5#tic", ImagesOut = "OSD-BVO-V1.5#o", Els = "CAE-ELS-V2.5#els", Restored = "OSD-BAO-V1.5#restored";
    private const string AapL3 = "1CAE-AAP-V2.5-I01", TicL3 = "1CAE-TIC-V2.5-I01";

    private static string TapeFile(string name) => Path.Combine(Repository.Root, "Test", "App", "ARP", name);
    private static Audio Tape(string name) => Audio.FromWav(File.ReadAllBytes(TapeFile(name)));
    private static Message Of(params (string Key, string Json)[] ports) => new() { MessageId = "m", Ports = ports.ToDictionary(p => p.Key, p => p.Json) };
    private static string Setting(string l3, string name) => ModelFiles.SettingsOf(Repository.Root, l3, new Dictionary<string, string>())[name];
    private static Audio Cut(Audio a, double from, double to) => new(a.Samples[(int)(from * a.Rate)..(int)(to * a.Rate)], a.Rate);
    private static string Id(int n) => $"00000000-0000-0000-0000-{n:000000000000}";

    private static TapeSpeedModel SpeedModel() => new(Setting(AapL3, "SpeedModel"));
    private static TicAimProcessor Tic(TapeIrregularityModel? model = null) => new("tic", Files, AudioIrr, ImagesIn, VideoIrr, Irr, ImagesOut, null, model, 0.8, true);
    private static TarAimProcessor Tar() => new("tar", Irr, Paf, Els, Restored);

    private static List<Irregularity> Irregularities(string json) => IrregularityFile.Read(json).Irregularities.ToList();

    // The envelope (RMS of 50 ms) of two recordings, correlated over the shorter.
    private static double EnvelopeCorrelation(Audio a, Audio b)
    {
        static double[] Env(Audio x) { var n = x.Rate / 20; return Enumerable.Range(0, x.Samples.Length / n).Select(k => Math.Sqrt(x.Samples.Skip(k * n).Take(n).Average(s => (double)s * s))).ToArray(); }
        var ea = Env(a.Rate == b.Rate ? a : a.At(b.Rate)); var eb = Env(b); var m = Math.Min(ea.Length, eb.Length);
        var xa = ea[..m]; var xb = eb[..m]; var ma = xa.Average(); var mb = xb.Average();
        var cov = xa.Zip(xb).Sum(p => (p.First - ma) * (p.Second - mb));
        return cov / Math.Sqrt(xa.Sum(v => (v - ma) * (v - ma)) * xb.Sum(v => (v - mb) * (v - mb)));
    }

    // A SYNTHETIC TAPE: a harmonic sound (a fundamental and nine harmonics, 1/k), the fundamental of each section given. A section written at half the speed it is read at sounds
    // an octave higher. Music is not used here: the measure of the shift (AudioAnalysis.OctaveShift, a stand-in) follows the register of the music as well as the speed (on the
    // Beethoven passage of tape-speed-change it measured the change back as two octaves) - what is tested is how the classifier chains the changes.
    private static Audio Harmonic(params (double Seconds, double F0)[] sections)
    {
        const int rate = 48000; var samples = new List<short>(); double phase = 0;
        foreach (var (seconds, f0) in sections)
            for (var i = 0; i < (int)(seconds * rate); i++)
            {
                phase += 2 * Math.PI * f0 / rate; double v = 0;
                for (var k = 1; k <= 10; k++) v += Math.Sin(k * phase) / k;
                samples.Add((short)Math.Round(v * 6000));
            }
        return new Audio(samples.ToArray(), rate);
    }

    // ---- a change of speed and a change back ----------------------------------------------------------------------------------------------------------------------------

    [Fact]
    public async Task AChangeBackIsMeasuredFromTheSpeedTheChangeBeforeLeft()
    {
        // 4 s written at 7.5 ips, 4 s at 3.75, 2 s at 7.5 again, digitised at 7.5: the changes are at 4.0 s and 6.0 s of the tape. The two are given as ssv (what the trained
        // classifier says of them); what is tested is the measure of their speeds.
        var tape = Harmonic((4, 220), (2, 440), (2, 220));
        var given = IrregularityFile.Make([new Irregularity(Id(1), "a", 4.0, 4.0, "ssv"), new Irregularity(Id(2), "a", 6.0, 6.0, "ssv")]);
        var clips = AudioObject.Make("clips", new AudioObject.Item(Id(1), Cut(tape, 3.0, 5.0)), new AudioObject.Item(Id(2), Cut(tape, 5.0, 7.0)));
        var tic = await Tic().ProcessAsync(Of((AudioIrr, given), (Files, clips)));
        var list = Irregularities(tic.Ports[Irr]).ToDictionary(i => i.Id);
        Assert.Equal(7.5, list[Id(1)].Properties!["ReadingSpeedStandard"]!.GetValue<double>());
        Assert.Equal(3.75, list[Id(1)].Properties!["WritingSpeedStandard"]!.GetValue<double>());
        Assert.Equal(7.5, list[Id(2)].Properties!["WritingSpeedStandard"]!.GetValue<double>());             // before the fix: 15

        // Tape Audio Restoration corrects 4.0-6.0 s only (the section after the change back was right)
        var tar = await Tar().ProcessAsync(Of((Irr, tic.Ports[Irr]), (Paf, AudioObject.Make("paf", new AudioObject.Item("paf", tape)))));
        var restorations = JsonNode.Parse(tar.Ports[Els])!["Restorations"]!.AsArray();
        var one = Assert.Single(restorations)!;
        Assert.Equal("00:00:04.000", one["PreservationAudioFileStart"]!.GetValue<string>());
        Assert.Equal("00:00:06.000", one["PreservationAudioFileEnd"]!.GetValue<string>());
        Assert.Equal(24000, one["AppliedSamplingFrequency"]!.GetValue<int>());
    }

    [Fact]
    public async Task AChangeAfterATapeWrongFromItsStartIsMeasuredFromTheSpeedItWasWrittenAt()
    {
        // an ssv at 0 s says the tape was written at 3.75; at 6.0 s the sound moves an octave DOWN: written at 7.5 from there (the reading speed) - before the fix 15
        var tape = Harmonic((6, 440), (2, 220));
        var atStart = new JsonObject { ["ReadingSpeedStandard"] = 7.5, ["WritingSpeedStandard"] = 3.75 };
        var given = IrregularityFile.Make([new Irregularity(Id(1), "a", 0, 0, "ssv", atStart), new Irregularity(Id(2), "a", 6.0, 6.0, "ssv")]);
        var clips = AudioObject.Make("clips", new AudioObject.Item(Id(2), Cut(tape, 5.0, 7.0)));
        var tic = await Tic().ProcessAsync(Of((AudioIrr, given), (Files, clips)));
        var list = Irregularities(tic.Ports[Irr]).ToDictionary(i => i.Id);
        Assert.Equal(3.75, list[Id(1)].Properties!["WritingSpeedStandard"]!.GetValue<double>());
        Assert.Equal(7.5, list[Id(2)].Properties!["WritingSpeedStandard"]!.GetValue<double>());
    }

    // ---- a tape wrong from start to end -----------------------------------------------------------------------------------------------------------------------------------

    [Fact]
    public void TheL3OfTheAudioAnalysisNamesTheSpeedDetectorWithItsHash()
    {
        using var l3 = JsonDocument.Parse(File.ReadAllText(Path.Combine(Repository.Amds, AapL3 + ".json")));
        var entry = l3.RootElement.GetProperty("AccessSources").EnumerateArray().Single(e => e.GetProperty("Setting").GetString() == "SpeedModel");
        var path = Setting(AapL3, "SpeedModel");
        Assert.True(File.Exists(path));
        Assert.Equal(entry.GetProperty("Sha256").GetString(), Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(path))));
    }

    [Fact]
    public void TheOnnxModelGivesWhatPyTorchGave()
    {
        using var model = SpeedModel();
        var golden = JsonNode.Parse(File.ReadAllText(Path.Combine(Repository.Root, "Test", "Data", "Music", "speed-golden", "speed-golden.json")))!.AsArray();
        Assert.Equal(TapeSpeedModel.Classes.Length, golden.Count);
        foreach (var g in golden)
        {
            var samples = g!["samples"]!.AsArray().Select(v => v!.GetValue<int>() / 32768f).ToArray();
            var logits = model.Logits([samples])[0];
            var expected = g["logits"]!.AsArray().Select(v => v!.GetValue<double>()).ToArray();
            for (var c = 0; c < expected.Length; c++) Assert.InRange(logits[c], expected[c] - 0.02, expected[c] + 0.02);
        }
    }

    [Fact]
    public void TheDetectorJudgesTheTapesOfTheApp()
    {
        using var model = SpeedModel();
        Assert.Equal("x2", model.Judge(Tape("tape-wrong-speed.wav"))!.Class);                         // Haydn, a piece never heard in training, twice too fast
        Assert.Equal("x1", model.Judge(Tape("tape-wrong-speed.expected-access-copy.wav"))!.Class);   // the same music right
        Assert.Equal("x1", model.Judge(Tape("tape-beethoven-op101.wav"))!.Class);                    // a tape at one speed with clicks and a dropout
    }

    [Fact]
    public async Task ATapeWrongFromStartToEndIsFoundClassifiedAndRestored()
    {
        var tape = Tape("tape-wrong-speed.wav");
        using var speed = SpeedModel();
        using var ticModel = new TapeIrregularityModel(Setting(TicL3, "TicModel"));
        var aap = new AapAimProcessor("aap", Paf, Av, VideoIrr, Files, AudioIrr, speed);
        var paf = AudioObject.Make("paf", new AudioObject.Item("paf", tape));
        var found = await aap.ProcessAsync(Of((Paf, paf)));
        Assert.Equal("x2", aap.LastSpeedVerdict!.Class);
        var atStart = Assert.Single(Irregularities(found.Ports[AudioIrr]), i => i.Type == "ssv");
        Assert.Equal(0, atStart.Start);
        Assert.Equal(3.75, atStart.Properties!["WritingSpeedStandard"]!.GetValue<double>());

        var tic = await Tic(ticModel).ProcessAsync(Of((AudioIrr, found.Ports[AudioIrr]), (Files, found.Ports[Files])));
        var kept = Assert.Single(Irregularities(tic.Ports[Irr]), i => i.Type == "ssv");
        Assert.Equal(atStart.Id, kept.Id);

        var tar = await Tar().ProcessAsync(Of((Irr, tic.Ports[Irr]), (Paf, paf)));
        var restoration = JsonNode.Parse(tar.Ports[Els])!["Restorations"]!.AsArray().Single(r => r!["PreservationAudioFileStart"]!.GetValue<string>() == "00:00:00.000")!;
        Assert.Equal(24000, restoration["AppliedSamplingFrequency"]!.GetValue<int>());
        var restored = AudioObject.Read(tar.Ports[Restored]).Single(i => i.Id == restoration["RestorationID"]!.GetValue<string>()).Audio;
        Assert.InRange(restored.Seconds, 53.8, 54.0);                                                      // 27 s of tape, 54 s of music
        var original = Tape("tape-wrong-speed.expected-access-copy.wav");
        Assert.True(EnvelopeCorrelation(new Audio(restored.Samples, restored.Rate), original) > 0.9);
    }

    [Fact]
    public async Task ATapeAtTheRightSpeedIsNotGivenASpeedChangeAtItsStart()
    {
        using var speed = SpeedModel();
        foreach (var name in new[] { "tape-wrong-speed.expected-access-copy.wav", "tape-beethoven-op101.wav" })
        {
            var aap = new AapAimProcessor("aap", Paf, Av, VideoIrr, Files, AudioIrr, speed);
            var found = await aap.ProcessAsync(Of((Paf, AudioObject.Make("paf", new AudioObject.Item("paf", Tape(name))))));
            Assert.DoesNotContain(found.Ports.TryGetValue(AudioIrr, out var irr) ? Irregularities(irr) : [], i => i.Type == "ssv" && i.Start == 0);
        }
    }
}
