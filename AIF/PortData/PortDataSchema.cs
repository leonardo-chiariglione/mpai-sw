using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

using Json.Schema;

namespace Mpai.Aif.PortData;

// IS WHAT CROSSES THE WIRE WHAT THE SCHEMA SAYS IT IS?
//
// The Port-data serialisers convert between the internal representation and the
// published schema instance, and until now nothing checked the second half of
// that claim. The schemas are the standard; the serialisers are one reading of
// them; and a schema revised without the code following would produce data that
// looks right and is not.
//
// THE INTERNAL FORM IS NOT THE SCHEMA FORM, which is why this validates the wire
// and not the Objects. A Speech Qualifier is Format in the code and Formats on
// the wire; the time is a SpaceTime in the code and a SimpleTime on the wire.
// Validating the in-process representation would fail everywhere and prove
// nothing. The wire is where a schema instance genuinely exists, and it is also
// where the standard's claim about interoperability applies - data passing
// between Implementations rather than within one.
//
// IT REPORTS AND DOES NOT REFUSE. A Module stopped because a schema was revised
// would be worse than one that says so.
public static class PortDataSchema
{
    // Where the published schemas live. Their $refs are absolute
    // https://services.mpai.community/schemas/... URLs, mapped here to the local copy.
    private const string Authority = "https://services.mpai.community/schemas/";

    private static string? root;
    private static bool    searched;

    // Data Type -> schema file, relative to the schemas root.
    private static readonly ConcurrentDictionary<string, string> Files = new()
    {
        ["OSD-BSO-V1.5"] = "OSD/V1.5/data/BasicSpeechObject.json",
        ["OSD-BTO-V1.5"] = "OSD/V1.5/data/BasicTextObject.json",
        ["OSD-BVO-V1.5"] = "OSD/V1.5/data/BasicVisualObject.json",
        ["OSD-STM-V1.5"] = "OSD/V1.5/data/SimpleTime.json",
        ["OSD-SEL-V1.5"] = "OSD/V1.5/data/Selector.json",
        ["OSD-PNT-V1.5"] = "OSD/V1.5/data/Point.json",
        ["MMC-SUM-V2.5"] = "MMC/V2.5/data/Summary.json",
        ["MMC-EEM-V2.5"] = "MMC/V2.5/data/Emotion.json",
        ["CAE-DLS-V2.5"] = "CAE1/V2.5/data/DamagedList.json",
        ["OSD-BMO-V1.5"] = "OSD/V1.5/data/BasicMultimodalObject.json",
        ["PAF-FDO-V1.6"] = "PAF/V1.6/data/FaceDescriptorsObject.json",

        // The Data Types of the Environment Sensing Subsystem (M3219 3.6).
        ["OSD-OSA-V1.5"] = "OSD/V1.5/data/SpatialAttitude.json",
        ["CAV-NSO-V2.0"] = "CAV2/V2.0/data/GNSSObject.json",
        ["CAV-WDT-V2.0"] = "CAV2/V2.0/data/WeatherData.json",
        ["CAV-FED-V2.0"] = "CAV2/V2.0/data/FullEnvironmentDescriptors.json",
        ["CAV-BED-V2.0"] = "CAV2/V2.0/data/BasicEnvironmentDescriptors.json",
        ["CAV-ALT-V2.0"] = "CAV2/V2.0/data/Alert.json",

        // The Data Types of Audio Scene Management.
        ["OSD-BAO-V1.5"] = "OSD/V1.5/data/BasicAudioObject.json",
        ["OSD-BAS-V1.5"] = "OSD/V1.5/data/BasicAudioSceneDescriptors.json",
        ["OSD-BSS-V1.5"] = "OSD/V1.5/data/BasicSpeechSceneDescriptors.json",
        ["OSD-AUO-V1.5"] = "OSD/V1.5/data/AudioObject.json",
        ["OSD-ASD-V1.5"] = "OSD/V1.5/data/AudioSceneDescriptors.json",
        ["OSD-SPO-V1.5"] = "OSD/V1.5/data/SpeechObject.json",
        ["OSD-SSD-V1.5"] = "OSD/V1.5/data/SpeechSceneDescriptors.json",
        ["OSD-MSD-V1.5"] = "OSD/V1.5/data/MultimodalSceneDescriptors.json",
        ["OSD-OPV-V1.5"] = "OSD/V1.5/data/PointOfView.json",
        ["CAE-UCM-V1.0"] = "CAE3/V1.0/data/UserCommand.json",

        // The Data Types of Company Performance Prediction (the Governance Descriptors carry the Header of the Governance Statements).
        ["NNW-DST-V1.2"] = "NNW1/V1.2/data/Dataset.json",
        ["NNW-PLD-V1.2"] = "NNW1/V1.2/data/Payload.json",
        ["NNW-PRM-V1.2"] = "NNW1/V1.2/data/Parameters.json",
        ["NNW-INF-V1.2"] = "NNW1/V1.2/data/Inference.json",
        ["NNW-CER-V1.2"] = "NNW1/V1.2/data/CountError.json",
        ["NNW-WLC-V1.2"] = "NNW1/V1.2/data/Locator.json",
        ["AIP-MLO-V1.0"] = "AIP/V1.0/data/MLModelObject.json",
        ["CUI-FND-V2.1"] = "CUI1/V2.1/data/FinancialDescriptors.json",
        ["CUI-GVD-V2.1"] = "CUI1/V2.1/data/GovernanceDescriptors.json",
        ["CUI-GVS-V2.1"] = "CUI1/V2.1/data/GovernanceStatements.json",
        ["CUI-LRD-V2.1"] = "CUI1/V2.1/data/ClimateRiskDescriptors.json",
        ["CUI-YRD-V2.1"] = "CUI1/V2.1/data/CyberRiskDescriptors.json",
        ["CUI-SRS-V2.1"] = "CUI1/V2.1/data/SecondaryRiskStatements.json",
        ["CUI-ORD-V2.1"] = "CUI1/V2.1/data/OrganisationDescriptors.json",
        ["CUI-DFD-V2.1"] = "CUI1/V2.1/data/PrimaryDefaultDescriptors.json",
        ["CUI-DSD-V2.1"] = "CUI1/V2.1/data/PrimaryDiscontinuityDescriptors.json",
        ["CUI-SRM-V2.1"] = "CUI1/V2.1/data/SecondaryRiskMatrix.json"
    };

    // ONE EVALUATION AT A TIME, under the lock of the published schemas: the
    // library resolves references into a registry the process shares.
    private static object Evaluating => AIF.Metadata.PublishedSchemas.Lock;

    // What is wrong with an instance of a Data Type against its schema; none
    // when it validates. Null where no schema is known for the Data Type.
    public static IReadOnlyList<string>? Violations(string dataType, string json)
    {
        lock (Evaluating)
        {
            var schema = SchemaFor(dataType);
            if (schema is null) return null;
            using var document = JsonDocument.Parse(json);
            var result = schema.Evaluate(document.RootElement, new EvaluationOptions { OutputFormat = OutputFormat.List });
            if (result.IsValid) return [];
            var said = new StringBuilder();
            Describe(result, said, 0);
            return said.ToString().Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        }
    }

    // THE ELEMENTS OF A PART OF AN INSTANCE that its schema does not have (AIF V3.0, Workflow Description, 3: an acquired datum may be given only some of the
    // elements of its instance - its Qualifier, for example). Each element the part names is looked for among the properties its schema allows at that place, following
    // $ref, allOf, anyOf and oneOf; a place whose schema says nothing of its properties, or allows others, accepts any. Values are not checked: a part is not an
    // instance. Null where no schema is known for the Data Type.
    public static IReadOnlyList<string>? ElementsNotIn(string dataType, string json)
    {
        if (Root is null || !Files.TryGetValue(dataType, out var relative)) return null;
        var file = Path.GetFullPath(Path.Combine(Root, relative.Replace('/', Path.DirectorySeparatorChar)));
        if (!File.Exists(file)) return null;
        var missing = new List<string>();
        Walk(JsonNode.Parse(json), (JsonNode.Parse(File.ReadAllText(file)), file), "", missing, 0);
        return missing;
    }

    private static readonly ConcurrentDictionary<string, JsonNode?> RawSchemas = new(StringComparer.OrdinalIgnoreCase);

    // The schema node a $ref names: a published URL (mapped to the local copy) or a fragment of the same file.
    private static (JsonNode? Node, string File) Resolve(JsonNode? node, string file)
    {
        for (var depth = 0; depth < 16 && node is JsonObject o && o["$ref"]?.GetValue<string>() is { } reference; depth++)
        {
            var hash = reference.IndexOf('#');
            var target = hash < 0 ? reference : reference[..hash];
            var fragment = hash < 0 ? "" : reference[(hash + 1)..];
            if (target.Length > 0)
                file = target.StartsWith(Authority, StringComparison.OrdinalIgnoreCase)
                    ? Path.GetFullPath(Path.Combine(Root!, target[Authority.Length..].Replace('/', Path.DirectorySeparatorChar)))
                    : Path.GetFullPath(Path.Combine(Path.GetDirectoryName(file)!, target.Replace('/', Path.DirectorySeparatorChar)));
            node = RawSchemas.GetOrAdd(file, f => File.Exists(f) ? JsonNode.Parse(File.ReadAllText(f)) : null);
            foreach (var step in fragment.Split('/', StringSplitOptions.RemoveEmptyEntries))
                node = node?[step.Replace("~1", "/").Replace("~0", "~")];
        }
        return (node, file);
    }

    private static void Walk(JsonNode? part, (JsonNode? Node, string File) schema, string at, List<string> missing, int depth)
    {
        if (depth > 32 || part is null) return;
        var (node, file) = Resolve(schema.Node, schema.File);
        if (node is not JsonObject s) return;
        if (part is JsonArray array)
        {
            if (s["items"] is { } items) foreach (var element in array) Walk(element, (items, file), at + "[]", missing, depth + 1);
            return;
        }
        if (part is not JsonObject o) return;

        // the properties this place allows: its own and those of the schemas it combines
        var allowed = new Dictionary<string, (JsonNode?, string)>(StringComparer.Ordinal);
        var closed = false;
        void Collect(JsonObject x, string f, int d)
        {
            if (d > 8) return;
            if (x["properties"] is JsonObject p)
            {
                foreach (var (k, v) in p) allowed.TryAdd(k, (v, f));
                if (x["additionalProperties"] is JsonValue a && a.GetValueKind() == JsonValueKind.False) closed = true;
            }
            foreach (var combiner in new[] { "allOf", "anyOf", "oneOf" })
                foreach (var sub in (x[combiner] as JsonArray) ?? [])
                    if (Resolve(sub, f) is { Node: JsonObject r } resolved) Collect(r, resolved.File, d + 1);
        }
        Collect(s, file, 0);
        if (allowed.Count == 0) return;
        foreach (var (key, value) in o)
        {
            if (allowed.TryGetValue(key, out var sub)) Walk(value, sub, at + "/" + key, missing, depth + 1);
            else missing.Add(at + "/" + key);                // a part names only elements the schema defines, even where it allows others
        }
    }

    private static readonly ConcurrentDictionary<string, JsonSchema?> Loaded = new();

    // (Data Type, direction, complaint) - installed by a host that wants to hear.
    public static Action<string, string, string>? Sink { get; set; }

    // Where the schemas are. Found beside the application root if not set.
    public static string? Root
    {
        get
        {
            if (!searched)
            {
                searched = true;
                root ??= FindSchemas();
            }
            return root;
        }
        set { root = value; searched = true; }
    }

    private static string? FindSchemas()
    {
        var dir = AppContext.BaseDirectory;
        for (int up = 0; up < 8 && dir is not null; up++)
        {
            var candidate = Path.Combine(dir, "Services", "schemas");
            if (Directory.Exists(candidate)) return candidate;
            dir = Path.GetDirectoryName(dir.TrimEnd(Path.DirectorySeparatorChar));
        }
        return null;
    }

    // ONCE FOR EACH DATA TYPE AND DIRECTION: what does not validate is said the
    // first time; the Objects of that Data Type are not checked again in that
    // direction. A face drawn many times a second would otherwise fill the log,
    // and cost its checking on every one.
    private static readonly ConcurrentDictionary<(string, string), byte> Reported = new();

    public static void Check(
        string dataType,
        string direction,
        byte[] wire)
    {
        if (Sink is null || Reported.ContainsKey((dataType, direction))) return;

        var schema = SchemaFor(dataType);
        if (schema is null) return;

        try
        {
            using var document = JsonDocument.Parse(wire);
            EvaluationResults result;
            lock (Evaluating)
                result = schema.Evaluate(document.RootElement, new EvaluationOptions
                {
                    OutputFormat = OutputFormat.List
                });

            if (result.IsValid) return;

            var said = new StringBuilder();
            said.Append("does not validate against ").Append(Files[dataType]).Append(':');
            Describe(result, said, 0);
            var text = said.Length > 1200 ? said.ToString(0, 1200) + " ..." : said.ToString();
            if (Reported.TryAdd((dataType, direction), 0))
                Sink.Invoke(dataType, direction, text + " (said once: the Objects of this Data Type are not checked again this way)");
        }
        catch (Exception ex)
        {
            Sink.Invoke(dataType, direction, "could not be validated: " + ex.Message);
        }
    }

    private static void Describe(EvaluationResults r, StringBuilder into, int depth)
    {
        if (depth > 3) return;
        if (r.Errors is not null)
            foreach (var e in r.Errors)
                into.Append(' ').Append(r.InstanceLocation).Append(' ').Append(e.Value).Append(';');
        if (r.Details is null) return;
        foreach (var child in r.Details)
            if (!child.IsValid) Describe(child, into, depth + 1);
    }

    private static JsonSchema? SchemaFor(string dataType) =>
        Loaded.GetOrAdd(dataType, dt =>
        {
            if (Root is null || !Files.TryGetValue(dt, out var relative)) return null;
            var path = Path.GetFullPath(Path.Combine(Root, relative.Replace('/', Path.DirectorySeparatorChar)));
            return AIF.Metadata.PublishedSchemas.At(Root).GetValueOrDefault(path);
        });
}