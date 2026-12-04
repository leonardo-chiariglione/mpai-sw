using System.Text.Json;

namespace Mpai.Aih.FlFall;

// WHAT THE MODELS REVEAL (2026-12-03, tests for the paper M3306): attacks on the models that Program.cs saved with --save. Nothing is trained here, except the Back End's
// student when the defence is measured. The attacker has a model and some windows, and uses only the model's loss on them.
//   membership (window)  was this window among those a model was trained on? Members: an End User's training windows (trials 1 and 2); non-members: the same End User's
//                        held-out trial. The score is minus the loss; the AUC is computed for falls and for non-falls apart and averaged, so that the share of falls
//                        cannot make it. Control: the same on the start model, which was trained on nothing (an AUC away from 0.5 there would be the trials, not memory).
//   re-identification    which of the 13 End Users sent this model? The attacker holds everyday (non-fall) windows of each candidate, windows the models never saw,
//                        standardised with their own mean and deviation, and picks the candidate on whose windows the model's loss is lowest. Chance: 1 in 13.
//   membership (person)  did this person take part in the federation? On the Back End's model: the loss on held-out everyday windows of the 13 End Users (members)
//                        against that of the 4 subjects who never trained.
// DEFENCE, on the models of the last round: the update (sent minus downloaded) is clipped to the median length of the round's updates and Gaussian noise of standard
// deviation z x that length / sqrt(number of weights) is added to every weight, so that the noise as a whole is about z times as long as a clipped update. This is
// NOT differential privacy: it is applied once, to one round, and no privacy budget is claimed.
public static class Privacy
{
    public static void Save(string file, float[] model)
    {
        var bytes = new byte[model.Length * 4]; Buffer.BlockCopy(model, 0, bytes, 0, bytes.Length); File.WriteAllBytes(file, bytes);
    }

    public static float[] Load(string file)
    {
        var bytes = File.ReadAllBytes(file); var model = new float[bytes.Length / 4]; Buffer.BlockCopy(bytes, 0, model, 0, bytes.Length); return model;
    }

    // An End User's windows: what it trained on, what it held out (both as the model saw them), and the held-out everyday windows as an attacker would standardise them.
    public sealed record Person(List<float[]> TrainX, List<float> TrainY, List<float[]> HoldX, List<float> HoldY, List<float[]> Everyday);

    private static double[] Losses(float[] model, IReadOnlyList<float[]> xs, IReadOnlyList<float> ys)
    {
        var p = Mlp.Probabilities(model, xs);
        return p.Select((v, i) => -Math.Log(Math.Clamp(ys[i] > 0.5 ? v : 1 - v, 1e-12, 1))).ToArray();
    }

    // The probability that a member has a lower loss than a non-member (ties count half).
    public static double Auc(IReadOnlyList<double> memberLoss, IReadOnlyList<double> otherLoss)
    {
        if (memberLoss.Count == 0 || otherLoss.Count == 0) return double.NaN;
        var all = memberLoss.Select(l => (L: l, M: true)).Concat(otherLoss.Select(l => (L: l, M: false))).OrderBy(t => t.L).ToArray();
        double sum = 0; var i = 0;
        while (i < all.Length)
        {
            var j = i; while (j + 1 < all.Length && all[j + 1].L == all[i].L) j++;
            var rank = (i + j) / 2.0 + 1;
            for (var k = i; k <= j; k++) if (all[k].M) sum += rank;
            i = j + 1;
        }
        double m = memberLoss.Count, n = otherLoss.Count;
        return 1 - (sum - m * (m + 1) / 2) / (m * n);
    }

    private static double Mean(IEnumerable<double> v) => v.Where(x => !double.IsNaN(x)).DefaultIfEmpty(double.NaN).Average();

    public static double WindowMembership(float[] model, Person u)
    {
        var members = Losses(model, u.TrainX, u.TrainY); var others = Losses(model, u.HoldX, u.HoldY);
        return Mean(new[] { false, true }.Select(fall => Auc(members.Where((_, i) => u.TrainY[i] > 0.5 == fall).ToList(), others.Where((_, i) => u.HoldY[i] > 0.5 == fall).ToList())));
    }

    private static double EverydayLoss(float[] model, Person u) => Losses(model, u.Everyday, Enumerable.Repeat(0f, u.Everyday.Count).ToList()).Average();

    // For every sent model: whether the lowest loss is its sender's (top 1) or the sender is among the three lowest (top 3).
    public static (double Top1, double Top3) Reidentify(IReadOnlyList<float[]> sent, IReadOnlyList<Person> users)
    {
        double one = 0, three = 0;
        for (var i = 0; i < sent.Count; i++)
        {
            var scores = users.Select(u => EverydayLoss(sent[i], u)).ToArray();
            var better = scores.Count(s => s < scores[i]); var equal = scores.Count(s => s == scores[i]);      // ties are shared
            one += better == 0 ? 1.0 / equal : 0; three += Math.Max(0, Math.Min(1, (3.0 - better) / equal));
        }
        return (one / sent.Count, three / sent.Count);
    }

    public static double PersonMembership(float[] model, IReadOnlyList<Person> users, IReadOnlyList<Person> others)
        => Auc(users.Select(u => EverydayLoss(model, u)).ToList(), others.Select(u => EverydayLoss(model, u)).ToList());

    public static float[][] Noisy(float[][] sent, float[] downloaded, double z, Random r)
    {
        var updates = sent.Select(s => s.Select((v, i) => v - downloaded[i]).ToArray()).ToArray();
        var lengths = updates.Select(u => Math.Sqrt(u.Sum(v => (double)v * v))).ToArray();
        var clip = lengths.OrderBy(v => v).ElementAt(lengths.Length / 2);
        var sigma = z * clip / Math.Sqrt(downloaded.Length);
        return updates.Select((u, k) =>
        {
            var scale = Math.Min(1, clip / Math.Max(lengths[k], 1e-12));
            return u.Select((v, i) => (float)(downloaded[i] + scale * v + (z > 0 ? sigma * Math.Sqrt(-2 * Math.Log(1 - r.NextDouble())) * Math.Cos(2 * Math.PI * r.NextDouble()) : 0))).ToArray();
        }).ToArray();
    }

    public static void Write(string file, object line)
    {
        var json = JsonSerializer.Serialize(line, new JsonSerializerOptions { Converters = { new NoValueForNaN() } });
        File.AppendAllText(file, json + Environment.NewLine);
    }
}
