// N-54 (2026-11-29): the measure of Domain Knowledge Retrieval (MMC-DKR-V2.5, BM25 as built) with the old Domain Type knowledge of the CAV (36 items),
// the new one made from the Domain Ontology for Automobiles, and the new one with every sign and rule as an item. For each question of a passenger it
// writes what DKR returns (ItemID, Relevance), so that measure.py computes the recall. It also checks each knowledge file against MMC-DKN-V2.5.
// Usage: Measure <schemas folder> <questions.json> <out.json> <name=file.json>...
using System.Text.Json;
using System.Text.Json.Nodes;
using Json.Schema;
using Mpai.Mmc.Dkr;

var schemasRoot = Path.GetFullPath(args[0]);
var byFile = new Dictionary<string, JsonSchema>(StringComparer.OrdinalIgnoreCase);   // as AIF.Metadata.PublishedSchemas: each schema once, under its $id
foreach (var file in Directory.EnumerateFiles(schemasRoot, "*.json", SearchOption.AllDirectories))
{
    try { byFile[Path.GetFullPath(file)] = JsonSchema.FromFile(file); } catch { }
}
var dknSchema = byFile[Path.GetFullPath(Path.Combine(schemasRoot, "MMC", "V2.5", "data", "DomainKnowledge.json"))];
var questions = JsonNode.Parse(File.ReadAllText(args[1]))!.AsArray();
var result = new JsonObject();
foreach (var spec in args.Skip(3))
{
    var (name, path) = (spec[..spec.IndexOf('=')], spec[(spec.IndexOf('=') + 1)..]);
    var text = File.ReadAllText(path);
    using (var doc = JsonDocument.Parse(text))
    {
        var eval = dknSchema.Evaluate(doc.RootElement, new EvaluationOptions { OutputFormat = OutputFormat.List });
        Console.WriteLine($"{name}: {path} valid against MMC-DKN-V2.5: {eval.IsValid}");
        if (!eval.IsValid) foreach (var d in eval.Details.Where(d => d.Errors is { Count: > 0 }).Take(10)) Console.WriteLine($"  {d.InstanceLocation}: {string.Join("; ", d.Errors!.Values)}");
    }
    var knowledge = (JsonObject)JsonNode.Parse(text)!;
    var answers = new JsonArray();
    foreach (var q in questions)
    {
        var found = DkrAimProcessor.Retrieve(knowledge, (string)q!["Q"]!, 6);
        answers.Add(new JsonArray(found["Items"]!.AsArray().Select(i => (JsonNode)new JsonObject { ["ItemID"] = (string?)i!["ItemID"], ["Relevance"] = (double)i["Relevance"]! }).ToArray()));
    }
    result[name] = new JsonObject { ["Items"] = knowledge["Items"]!.AsArray().Count, ["Answers"] = answers };
}
File.WriteAllText(args[2], result.ToJsonString(new JsonSerializerOptions { WriteIndented = false }));
Console.WriteLine($"{questions.Count} questions, {args.Length - 3} knowledge files -> {args[2]}");
