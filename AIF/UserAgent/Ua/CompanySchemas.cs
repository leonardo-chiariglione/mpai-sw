using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

using Json.Schema;

namespace Mpai.Ua;

// THE PUBLISHED SCHEMAS OF THE DATA TYPES THAT DESCRIBE A COMPANY (MPAI-CUI V2.1) and those they refer to, built into this assembly from Services/schemas (Mpai.Ua.csproj), so that
// what a person gives is checked also in a browser. They have a registry of their own: the process may have the schemas of its folder in the registry of the library.
public static class CompanySchemas
{
    public const string Prefix = "company-schemas/", Authority = "https://services.mpai.community/schemas/";
    private static readonly object Evaluating = new();
    private static readonly Lazy<Dictionary<string, JsonSchema>> Built = new(Build);

    // References to schemas that are not published: CyberRiskDescriptors refers to this one, which TFA V1.5 does not have. What it would say is not checked.
    public static readonly string[] NotPublished = ["TFA/V1.5/types/CommunicationProtocolTypes.json"];

    public static IReadOnlyDictionary<string, string> Texts()
    {
        var assembly = typeof(CompanySchemas).Assembly;
        var texts = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var name in assembly.GetManifestResourceNames().Where(n => n.StartsWith(Prefix, StringComparison.Ordinal)))
        {
            using var reader = new StreamReader(assembly.GetManifestResourceStream(name)!);
            texts[name[Prefix.Length..]] = reader.ReadToEnd();
        }
        return texts;
    }

    private static Dictionary<string, JsonSchema> Build()
    {
        var texts = Texts();
        var options = new BuildOptions { SchemaRegistry = new SchemaRegistry() };
        foreach (var missing in NotPublished) options.SchemaRegistry.Register(JsonSchema.FromText("{}", options, new Uri(Authority + missing)));
        var built = new Dictionary<string, JsonSchema>(StringComparer.Ordinal);
        // In rounds: a schema whose references are not built yet waits for the next one.
        var waiting = texts.Keys.ToList();
        while (waiting.Count > 0)
        {
            var next = new List<string>();
            foreach (var file in waiting)
                try
                {
                    var schema = JsonSchema.FromText(texts[file], options, new Uri(Authority + file));
                    if (options.SchemaRegistry.Get(schema.BaseUri) is null) options.SchemaRegistry.Register(schema);
                    built[file] = schema;
                }
                catch (Exception) { next.Add(file); }
            if (next.Count == waiting.Count) break;
            waiting = next;
        }
        return built;
    }

    // What in the instance the schema of CUI1/V2.1/data does not allow; none when it validates.
    public static IReadOnlyList<string> Violations(string schema, string json)
    {
        lock (Evaluating)
        {
            if (!Built.Value.TryGetValue($"CUI1/V2.1/data/{schema}.json", out var s)) return [$"the schema {schema} could not be read"];
            using var document = JsonDocument.Parse(json);
            var result = s.Evaluate(document.RootElement, new EvaluationOptions { OutputFormat = OutputFormat.List });
            if (result.IsValid) return [];
            var found = (result.Details ?? []).Where(d => d.Errors is { Count: > 0 })
                                              .Select(d => $"{(d.InstanceLocation.ToString() is { Length: > 0 } at ? at : "the object")}: {d.Errors!.First().Value}").Distinct().ToList();
            return found.Count == 0 ? ["not valid"] : found;
        }
    }
}
