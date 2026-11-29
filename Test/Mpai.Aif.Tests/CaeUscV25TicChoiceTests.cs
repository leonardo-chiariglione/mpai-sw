using System.Text.Json;
using AIF.Controller;
using Mpai.Cae.Usc;
using Mpai.Cae.Usc.Arp;
using Mpai.Osd.Speech;

namespace Mpai.Aif.Tests;

// CAE-USC V2.5, CAE-TIC: THE CHOICE OF N-12 (2026-11-29, the author: "do line 139 now"). The two trained models - v1 (deployed) and v2 (harder wow, flutter and vibrato) - each with the
// ways the AIM can decide: the rules under 0.8 (as deployed), the model's answer when the rules find nothing, and the model alone. Every eighth clip of the held-out pieces of both
// simulated datasets (Test\Data\Music\dataset and dataset-v2; when built). Numbers in Test\Data\Music\tic-choice.json. SIMULATED impairments of music, not real tapes.
[Trait("Group", "Fast")]
public class CaeUscV25TicChoiceTests
{
    private const string L3 = "1CAE-TIC-V2.5-I01", Clips = "OSD-BAO-V1.5#1", AudioIrr = "CAE-IRR-V2.5#1", ImagesIn = "OSD-BVO-V1.5#1", VideoIrr = "CAE-IRR-V2.5#2", Irr = "CAE-IRR-V2.5#9", ImagesOut = "OSD-BVO-V1.5#9";
    private static readonly string Music = Path.Combine(Repository.Root, "Test", "Data", "Music");
    private const string Id = "00000000-0000-0000-0000-000000000001";

    private static async Task<string> TypeGiven(TicAimProcessor aim, short[] samples)
    {
        var irregularity = new Irregularity(Id, "a", 10.0, 12.0);
        var clip = new AudioObject.Item(Id, new Audio(samples, 16000));
        var message = new Message { MessageId = "m", Ports = new Dictionary<string, string> { [AudioIrr] = IrregularityFile.Make([irregularity]), [Clips] = AudioObject.Make("clips", clip) } };
        var reply = await aim.ProcessAsync(message);
        return reply.Ports.TryGetValue(Irr, out var irr) ? IrregularityFile.Read(irr).Irregularities.Single().Type ?? "none" : "none";
    }

    [Fact]
    public async Task TheModelsAndTheWaysOfDecidingOnTheSameClips()
    {
        var v2Path = Path.Combine(Music, "dataset-v2", "TapeIrregularityClassifier.onnx");
        if (!File.Exists(Path.Combine(Music, "dataset", "test_seen.npy")) || !File.Exists(v2Path)) return;
        using var v1 = new TapeIrregularityModel(ModelFiles.SettingsOf(Repository.Root, L3, new Dictionary<string, string>())["TicModel"]);
        using var v2 = new TapeIrregularityModel(v2Path);
        var ways = new Dictionary<string, Func<TicAimProcessor>>
        {
            ["rules"] = () => new TicAimProcessor("tic", Clips, AudioIrr, ImagesIn, VideoIrr, Irr, ImagesOut),
        };
        foreach (var (name, m) in new[] { ("v1", v1), ("v2", v2) })
        {
            ways[$"{name} rules under 0.8"] = () => new TicAimProcessor("tic", Clips, AudioIrr, ImagesIn, VideoIrr, Irr, ImagesOut, null, m);
            ways[$"{name} model when rules silent"] = () => new TicAimProcessor("tic", Clips, AudioIrr, ImagesIn, VideoIrr, Irr, ImagesOut, null, m, 0.8, true);
            ways[$"{name} model alone"] = () => new TicAimProcessor("tic", Clips, AudioIrr, ImagesIn, VideoIrr, Irr, ImagesOut, null, m, 0.0);
        }
        var report = new Dictionary<string, object>();
        foreach (var dataset in new[] { "dataset", "dataset-v2" })
            foreach (var set in new[] { "test_seen", "test_unseen" })
            {
                var folder = Path.Combine(Music, dataset);
                if (!File.Exists(Path.Combine(folder, set + ".npy"))) continue;
                var truth = JsonDocument.Parse(File.ReadAllText(Path.Combine(folder, set + ".json"))).RootElement.EnumerateArray().Select(e => e.GetProperty("class").GetString()!).ToArray();
                using var stream = File.OpenRead(Path.Combine(folder, set + ".npy"));
                var header = new byte[10]; stream.ReadExactly(header);
                var start = 10 + (header[8] | header[9] << 8); const int length = 64000;
                var buffer = new byte[length * 2];
                var right = ways.Keys.ToDictionary(k => k, _ => 0);
                var perClass = ways.Keys.ToDictionary(k => k, _ => new Dictionary<string, int[]>());
                var total = 0;
                for (var k = 0; k < truth.Length; k += 8)
                {
                    stream.Seek(start + (long)k * length * 2, SeekOrigin.Begin); stream.ReadExactly(buffer);
                    var samples = new short[length]; Buffer.BlockCopy(buffer, 0, samples, 0, buffer.Length);
                    total++;
                    foreach (var (name, make) in ways)
                    {
                        var given = await TypeGiven(make(), samples);
                        var c = perClass[name].TryGetValue(truth[k], out var v) ? v : perClass[name][truth[k]] = new int[2];
                        c[1]++; if (given == truth[k]) { c[0]++; right[name]++; }
                    }
                }
                report[$"{dataset}/{set}"] = new
                {
                    clips = total,
                    accuracy = ways.Keys.ToDictionary(k => k, k => Math.Round(right[k] / (double)total, 3)),
                    recall = ways.Keys.ToDictionary(k => k, k => perClass[k].OrderBy(p => Array.IndexOf(TapeIrregularityModel.Classes, p.Key)).ToDictionary(p => p.Key, p => Math.Round(p.Value[0] / (double)p.Value[1], 3))),
                };
            }
        File.WriteAllText(Path.Combine(Music, "tic-choice.json"), JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }));
    }
}
