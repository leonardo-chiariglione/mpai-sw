using System.Text.Json;
using System.Text.Json.Nodes;

namespace Mpai.Aif.Tests;

// THE PORTABLE AVATAR OF MPAI-PAF V1.6 (2026-12-25): with speech, every face and body item carries its Time.
[Trait("Group", "Fast")]
[Trait("Blocks", "Yes")]
public class PortableAvatarTimeTests
{
    [Theory]
    [InlineData(true, true, true)]
    [InlineData(true, false, false)]
    [InlineData(false, false, true)]
    public void TimeIsRequiredWithSpeech(bool speech, bool timed, bool valid)
    {
        var schema = AIF.Metadata.PublishedSchemas.At(Repository.Schemas).Single(s => s.Key.EndsWith(Path.Combine("PAF", "V1.6", "data", "PortableAvatar.json"))).Value;
        var frame = new JsonObject { ["Data"] = "x" };
        if (timed) frame["Time"] = new JsonObject { ["Header"] = "OSD-STM-V1.5", ["SimpleTimeID"] = "t1",
            ["SimpleTimeData"] = new JsonArray(new JsonObject { ["FlagsByte"] = 0, ["StartTime"] = 0, ["EndTime"] = 100, ["AccuracyMode"] = "single", ["AccuracyPlusMinus"] = 1 }) };
        var avatar = new JsonObject { ["Header"] = "PAF-PAV-V1.6", ["PortableAvatarID"] = "p1",
            ["FaceDescriptorsObject"] = new JsonObject { ["Header"] = "PAF-FDO-V1.6", ["FaceDescriptorsObjectID"] = "f1", ["FaceDescriptorsData"] = new JsonArray(frame) } };
        if (speech) avatar["SPOOrSPOID"] = new JsonArray(new JsonObject { ["Header"] = "OSD-BSO-V1.5", ["BasicSpeechObjectID"] = "bso-1" });
        using var doc = JsonDocument.Parse(avatar.ToJsonString());
        lock (AIF.Metadata.PublishedSchemas.Lock)
            {
            var r = schema.Evaluate(doc.RootElement, new Json.Schema.EvaluationOptions { OutputFormat = Json.Schema.OutputFormat.List });
            Assert.True(valid == r.IsValid, string.Join("; ", r.Details.Where(d => d.Errors is { Count: > 0 }).Select(d => $"{d.InstanceLocation} {d.EvaluationPath}: {d.Errors!.First().Value}").Take(8)));
        }
    }
}
