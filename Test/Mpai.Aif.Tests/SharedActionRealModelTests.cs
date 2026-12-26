using System.Text.Json.Nodes;

using AIF.Controller;
using Mpai.Pgm;
using Mpai.Pgm;
using Xunit.Abstractions;

namespace Mpai.Aif.Tests;

// What the language model makes of sentences when the Actions every domain shares (the MMM ontology) are offered beside those of the automobile (N-88; llama3.2:3b with Ollama, skipped when
// it is not there): getting out of the taxi is still LetThePassengerOut, and going to a thing is GoToAThing.
[Trait("Group", "Ollama")]
public class SharedActionRealModelTests(ITestOutputHelper log)
{
    [SkippableFact]
    public async Task Aboard_a_CAV_getting_out_is_not_taken_for_going_to_a_thing()
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
        try { await http.GetStringAsync("http://127.0.0.1:11434/api/tags"); } catch (Exception e) { Skip.If(true, "Ollama is not available: " + e.Message); }
        var folder = Path.Combine(Path.GetTempPath(), "n88-real-" + Guid.NewGuid().ToString("N"));
        try
        {
            foreach (var (domain, version, file) in new[] { ("AUTO", "V0.1", "automobile.vocabulary.json"), ("MMM4", "V3.0", "mmm.vocabulary.json") })
                File.Copy(Path.Combine(Repository.Root, "Services", "ontologies", domain, version, file), Path.Combine(Directory.CreateDirectory(Path.Combine(folder, domain, version)).FullName, file));
            var index = OntologyIndex.Load(folder);
            var rig = new PgmRig(new OllamaModel("llama3.2:3b"), null, new Dictionary<string, string>
                { [DacAim.OntologiesSetting] = folder, [InterpretationAim.AsksDomainAccessSetting] = "1", [InterpretationAim.FixedOrdersSetting] = "0" });
            var (trl, dac) = ((InterpretationAim)rig.Aims["1PGM-IIC-V1.0-I01"], (DacAim)rig.Aims["1PGM-DAC-V1.0-I01"]);
            var wrong = new List<string>();
            foreach (var (said, wanted) in new[] { ("I want to get out", "LetThePassengerOut"), ("let me out", "LetThePassengerOut"), ("drop me here", "LetThePassengerOut"), ("go to the taxi", "GoToAThing"), ("go to the coffee machine", "GoToAThing") })
            {
                if (wanted == "LetThePassengerOut") Assert.True(index.AsksForAnAction(said), said);
                var tdo = new JsonObject { ["Header"] = "MMC-TDO-V2.5", ["TextDescriptorsObjectID"] = "t1", ["MInstanceID"] = "mi", ["UEnvironmentID"] = "ue", ["TextDescriptorsData"] = new JsonArray(new JsonObject { ["Data"] = said }) };
                var asked = await trl.ProcessAsync(new Message { Ports = new Dictionary<string, string> { [trl.InputKey("MMC-TDO-V2.5")] = tdo.ToJsonString() } });
                var answered = await dac.ProcessAsync(new Message { Ports = new Dictionary<string, string> { [dac.InputKey("MMC-ONQ-V2.5", 1)] = asked.Ports[trl.OutputKey("MMC-ONQ-V2.5")] } });
                var made = await trl.ProcessAsync(new Message { Ports = new Dictionary<string, string> { [trl.InputKey("MMC-ONQ-V2.5")] = answered.Ports[dac.OutputKey("MMC-ONQ-V2.5", 1)] } });
                var goal = made.Ports.TryGetValue(trl.OutputKey("MMC-EST-V2.5"), out var g) ? (string?)JsonNode.Parse(g)?["Goals"]?[0]?["Objectives"]?[0]?["IntentPayload"] : null;
                log.WriteLine($"{said} -> {goal ?? "no Goal"}");
                if (goal?.Contains(wanted) != true) wrong.Add($"{said}: {goal ?? "no Goal"}");
            }
            Assert.True(wrong.Count == 0, string.Join("; ", wrong));
        }
        finally { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
    }
}
