using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;

namespace Mpai.Ua;

// ONE INPUT of the Module that describes a company: a Data Type of MPAI-CUI V2.1, its name in the standard, and whether the Module needs it.
public sealed record CompanyInput(string DataType, string Part, string Name, bool Required);

// THE COMPANY OF COMPANY PERFORMANCE PREDICTION (MPAI-CUI CPP V2.1), a device of the User Agent. A company is described by several Data Types, each an input of its own at a Port of the Module:
// Financial Descriptors (CUI-FND), Governance Descriptors (CUI-GVD) and, where there are any, Climate Risk Descriptors (CUI-LRD), Cyber Risk Descriptors (CUI-YRD) and Secondary Risk Statements
// (CUI-SRS). Each is the JSON instance of its published schema and is checked against it; there is no file format of the App. The Prediction Horizon (number, months) is chosen apart from the data.
// WHAT-IF: the figures the device holds moved, and the Descriptors given again. The workflow binds the device to the Ports ("stream ... from device "Company""); the Module computes again on what changes.
public sealed class CompanyDevice : IDevice
{
    // The five figures a person may move, by their code in the Financial Descriptors, and what they are in plain words.
    public static readonly (string Code, string Name)[] KeyFigures =
    [
        ("CEA1", "Revenues"), ("CEBDIFFVAL", "Operating result (EBIT)"), ("SPPDTOT", "Total debts"), ("SPPATOT", "Equity"), ("CEC3", "Interest and other financial expenses")
    ];

    // Part is the name of the schema of the Data Type (CUI1/V2.1/data/<Part>.json).
    public static readonly CompanyInput[] Parts =
    [
        new("CUI-FND-V2.1", "FinancialDescriptors", "Financial Descriptors", true), new("CUI-GVD-V2.1", "GovernanceDescriptors", "Governance Descriptors", true),
        new("CUI-LRD-V2.1", "ClimateRiskDescriptors", "Climate Risk Descriptors", false), new("CUI-YRD-V2.1", "CyberRiskDescriptors", "Cyber Risk Descriptors", false),
        new("CUI-SRS-V2.1", "SecondaryRiskStatements", "Secondary Risk Statements", false)
    ];

    private readonly Channel<(string DataType, string Json)> given = Channel.CreateUnbounded<(string, string)>();
    private JsonObject? financial;
    private readonly Dictionary<string, JsonObject> own = new(StringComparer.Ordinal);       // the data of the person's own company given so far, by Data Type
    private readonly HashSet<string> risksGiven = new(StringComparer.Ordinal);                // the risk Data Types the Module has had in this run

    public string? Name { get; private set; }
    // The data of the company the Module was given, by the name of their schema (kept in memory only; never a file).
    public JsonObject? Company { get; private set; }
    public double Months { get; private set; } = 12;

    // A whole company: the JSON instance of each of its Data Types, by Data Type. Takes the place of the company before. Returns what is wrong with it, or null.
    public string? Give(IReadOnlyDictionary<string, string> data, string name, double? months = null)
    {
        var parsed = new Dictionary<string, JsonObject>(StringComparer.Ordinal);
        foreach (var (type, json) in data)
        {
            if (Check(type, json, out var datum) is { } why) return why;
            parsed[type] = datum!;
        }
        if (StillNeeded(parsed.Keys) is { Count: > 0 } missing) return $"The company has no {string.Join(" and no ", missing)}.";
        own.Clear();
        Set(parsed, name, months);
        return null;
    }

    // ONE DATUM of a company of the person's own, as they choose it. The company goes to the Module when it has the Data Types the Module needs, and again with each datum that follows.
    // Returns what is wrong with the datum (what was given before stays), or null.
    public string? GiveOwn(string dataType, string json, double? months = null)
    {
        if (Check(dataType, json, out var datum) is { } why) return why;
        own[dataType] = datum!;
        if (OwnMissing.Count == 0) Set(own, OwnName, months);
        return null;
    }

    public const string OwnName = "Your company";
    public bool OwnGives(string dataType) => own.ContainsKey(dataType);
    public IReadOnlyList<string> OwnMissing => StillNeeded(own.Keys);
    public bool GivesSecondaryRisks => Company?["SecondaryRiskStatements"] is not null;

    private static List<string> StillNeeded(IEnumerable<string> given) => Parts.Where(p => p.Required && !given.Contains(p.DataType)).Select(p => p.Name).ToList();

    private void Set(IReadOnlyDictionary<string, JsonObject> data, string name, double? months)
    {
        Company = new JsonObject(Parts.Where(p => data.ContainsKey(p.DataType)).Select(p => KeyValuePair.Create<string, JsonNode?>(p.Part, data[p.DataType].DeepClone())));
        Name = name;
        financial = (JsonObject)Company["FinancialDescriptors"]!.DeepClone();
        BuildElements();
        Months = months ?? Months;
        given.Writer.TryWrite(("number", Months.ToString("R", CultureInfo.InvariantCulture)));
        foreach (var part in Parts)
            if (Company[part.Part] is JsonObject datum)
            {
                given.Writer.TryWrite((part.DataType, datum.ToJsonString()));
                if (!part.Required) risksGiven.Add(part.DataType);
            }
            // The Module keeps the latest datum of each Port: the climate and cyber risks of the company before are replaced by Descriptors that describe no risk. Secondary Risk
            // Statements without a risk are nothing the Module computes from: the Report leaves the Secondary Discontinuity Probability out instead (GivesSecondaryRisks).
            else if (part.DataType is "CUI-LRD-V2.1" or "CUI-YRD-V2.1" && risksGiven.Remove(part.DataType))
                given.Writer.TryWrite((part.DataType, new JsonObject { ["Header"] = part.DataType }.ToJsonString()));
    }

    // Is the text an instance of the Data Type? What is wrong, in words, or null and the datum.
    public static string? Check(string dataType, string json, out JsonObject? datum)
    {
        datum = null;
        if (Parts.FirstOrDefault(p => p.DataType == dataType) is not { } part) return $"{dataType} is not a Data Type that describes a company.";
        try { datum = JsonNode.Parse(json) as JsonObject; } catch (System.Text.Json.JsonException) { }
        if (datum is null) return $"This is not {part.Name}: it is not a JSON object.";
        var header = datum["Header"] is JsonValue h && h.TryGetValue<string>(out var s) ? s : null;
        if (header != dataType) return $"This is not {part.Name}: its Header is {(header is null ? "missing" : header)}, not {dataType}.";
        var wrong = CompanySchemas.Violations(part.Part, json);
        return wrong.Count == 0 ? null : $"These {part.Name} do not follow the MPAI-CUI V2.1 schema: {string.Join("; ", wrong.Take(3))}.";
    }

    // THE ELEMENTS OF THE TWO DESCRIPTORS (2026-12-19): each figure of the Financial Descriptors and each item of the Governance Descriptors the company holds, with a slider range,
    // placed at the value the company has (Selected). A person moves Value; Apply gives both Data Types again with the values moved, and BackToCompany puts every Value to Selected again.
    public IReadOnlyList<CompanyElement> Elements { get; private set; } = [];

    // REVENUES MOVE THE RESULTS TOO (2027-01-01): with the revenues alone moved, lower sales left the profit as it was, and the company looked more profitable and less at risk. The costs stay the
    // same, so that the operating result and the net profit of the same period move by the same amount; each of the two can still be moved by itself.
    public const string RevenuesNote = "Moving Revenues moves the operating result and the net profit by the same amount: the costs stay the same. You can then move those two by themselves.";

    public void Move(CompanyElement element, double value)
    {
        var by = value - element.Value;
        element.Value = value;
        foreach (var e in Followers(element)) e.Value += by;
    }

    // The elements that move with this one: for the revenues, the results of the same period.
    private IEnumerable<CompanyElement> Followers(CompanyElement element) =>
        element.Code == "CEA1" ? Elements.Where(e => e.Code is "CEBDIFFVAL" or "CEUTILE" && e.Period == element.Period) : [];

    public void BackToCompany() { foreach (var e in Elements) e.Value = e.Selected; }

    // Both Data Types again, from the company as it was chosen with each element that was moved set to its Value (an element not moved keeps its text as the file gives it).
    public void Apply()
    {
        if (Company is null) return;
        foreach (var (type, part) in new[] { ("CUI-FND-V2.1", "FinancialDescriptors"), ("CUI-GVD-V2.1", "GovernanceDescriptors") })
        {
            var copy = (JsonObject)Company[part]!.DeepClone();
            foreach (var e in Elements.Where(x => x.Part == part && x.Kind != ElementKind.Text && Math.Abs(x.Value - x.Selected) > 1e-9))
                if (ItemsOf(copy, part).ElementAtOrDefault(e.Index) is { } item) item["value"] = e.ToText();
            if (part == "FinancialDescriptors") financial = copy;
            given.Writer.TryWrite((type, copy.ToJsonString()));
        }
    }

    private static readonly Dictionary<string, (string Name, bool Signed)> FinancialNames = new()
    {
        ["CEA1"] = ("Revenues", false), ["CEBDIFFVAL"] = ("Operating result (EBIT)", true), ["CEB5abc"] = ("Depreciation and amortisation", false),
        ["CEC3"] = ("Interest and other financial expenses", true), ["CEUTILE"] = ("Net profit or loss", true), ["SPACTOT"] = ("Current assets", false),
        ["SPACITOT"] = ("Inventories", false), ["SPPDTOTENTRO"] = ("Debts due within 12 months", false), ["SPPDTOTOLTRE"] = ("Debts due after 12 months", false),
        ["SPPDTOT"] = ("Total debts", false), ["SPPATOT"] = ("Equity", true), ["SPPTOT"] = ("Total liabilities and equity (total assets)", false)
    };

    // The items of a descriptors part in the order the Module reads them: the Financial Descriptors' items period after period, the Governance Descriptors' items.
    private static IEnumerable<JsonObject> ItemsOf(JsonObject descriptors, string part) =>
        part == "FinancialDescriptors" ? Inputs(descriptors)
        : (descriptors["GovernanceDescriptors"]?["EFQ"]?["input"] as JsonArray ?? []).OfType<JsonObject>();

    private static double? Lenient(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var t = text.Trim();
        if (System.Text.RegularExpressions.Regex.IsMatch(t, @"^-?\d{1,3}(\.\d{3})+$")) t = t.Replace(".", "");       // "1.200.000"
        return double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out var d) ? d : null;
    }

    private void BuildElements()
    {
        var list = new List<CompanyElement>();
        var periods = (Company?["FinancialDescriptors"]?["FinancialDescriptors"]?["AQ"] as JsonArray)?.Count ?? 1;
        var financialItems = Company?["FinancialDescriptors"] is JsonObject fd ? ItemsOf(fd, "FinancialDescriptors").ToList() : [];
        var scale = financialItems.Select(i => Math.Abs(Lenient((string?)i["value"]) ?? 0)).DefaultIfEmpty(0).Max();
        if (scale <= 0) scale = 1000;
        var periodOf = (Company?["FinancialDescriptors"]?["FinancialDescriptors"]?["AQ"] as JsonArray ?? []).OfType<JsonObject>()
            .SelectMany((q, n) => (q["input"] as JsonArray ?? []).OfType<JsonObject>().Select(_ => n)).ToList();
        for (var i = 0; i < financialItems.Count; i++)
        {
            var code = (string?)financialItems[i]["code"] ?? "?";
            if (Lenient((string?)financialItems[i]["value"]) is not { } v) continue;
            var (name, signed) = FinancialNames.TryGetValue(code, out var n) ? n : (code, v < 0);
            var span = Math.Abs(v) > 0 ? 2 * Math.Abs(v) : scale / 10;
            // the results follow the revenues: their sliders reach as far as the revenues can move them
            if (code is "CEBDIFFVAL" or "CEUTILE")
                span += financialItems.Where((x, k) => periodOf[k] == periodOf[i] && (string?)x["code"] == "CEA1").Select(x => Math.Abs(Lenient((string?)x["value"]) ?? 0)).FirstOrDefault();
            var (min, max) = signed ? (-span, span) : (0, span);
            if (!signed && v < 0) (min, max) = (v * 2, -v * 2);
            var step = Math.Pow(10, Math.Floor(Math.Log10((max - min) / 400)));
            list.Add(new CompanyElement("FinancialDescriptors", i, code, periods > 1 ? $"{name} (period {i + 1})" : name, ElementKind.Amount, min, max, Math.Max(step, 1), v) { Period = periodOf[i] });
        }
        var governanceItems = Company?["GovernanceDescriptors"] is JsonObject gd ? ItemsOf(gd, "GovernanceDescriptors").ToList() : [];
        var shareNumber = 0;
        for (var i = 0; i < governanceItems.Count; i++)
        {
            var code = (string?)governanceItems[i]["code"] ?? "?";
            var text = governanceItems[i]["value"] is JsonValue jv && jv.TryGetValue<string>(out var s) ? s : null;
            switch (code)
            {
                case "SINDACO": list.Add(Flag(i, code, "Statutory auditor (board of auditors)", text)); break;
                case "REVOBBLIGATORIA": list.Add(Flag(i, code, "Audit is mandatory", text)); break;
                case "CAPMINIMILEGGE": list.Add(Flag(i, code, "Capital below the legal limit", text)); break;
                case "QUOTE":
                    if (Lenient(text) is { } share) list.Add(new CompanyElement("GovernanceDescriptors", i, code, $"Share held by shareholder {++shareNumber} (%)", ElementKind.Share, 0, 100, 1, share));
                    break;
                case "ANAGRDATAINIZIO":
                    if (DateTime.TryParseExact(text, "d/M/yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var started))
                        list.Add(new CompanyElement("GovernanceDescriptors", i, code, "Activity started (year)", ElementKind.Year, 1900, Math.Max(DateTime.Now.Year, started.Year), 1, started.Year) { Date = started });
                    break;
                default:
                    if (!string.IsNullOrWhiteSpace(text))
                        list.Add(new CompanyElement("GovernanceDescriptors", i, code, code == "SOCREV" ? "Audit firm" : code, ElementKind.Text, 0, 0, 1, 0) { Words = text });
                    break;
            }
        }
        Elements = list;
    }

    private static CompanyElement Flag(int index, string code, string name, string? text) =>
        new("GovernanceDescriptors", index, code, name, ElementKind.Flag, 0, 1, 1, Lenient(text) is { } v && v != 0 ? 1 : 0);

    public void GiveHorizon(double months)
    {
        Months = months;
        if (Company is not null) given.Writer.TryWrite(("number", months.ToString("R", CultureInfo.InvariantCulture)));
    }

    // WHAT IF: each figure moved by its fraction (-0.5 is half, +1 is double) from the company as it was chosen; the Financial Descriptors given again.
    public void WhatIf(IReadOnlyDictionary<string, double> changes)
    {
        if (Company?["FinancialDescriptors"] is not JsonObject original) return;
        financial = Changed(original, changes);
        given.Writer.TryWrite(("CUI-FND-V2.1", financial.ToJsonString()));
    }

    // The value of a figure in the Financial Descriptors (the first period that gives it), or null.
    public static double? Figure(JsonObject financialDescriptors, string code) =>
        Inputs(financialDescriptors).Where(i => (string?)i["code"] == code).Select(i => Number(i["value"])).FirstOrDefault(v => v is not null);

    // The Financial Descriptors with each figure moved by its fraction, in every period that gives it; nothing else changes.
    public static JsonObject Changed(JsonObject financialDescriptors, IReadOnlyDictionary<string, double> changes)
    {
        var copy = (JsonObject)financialDescriptors.DeepClone();
        foreach (var input in Inputs(copy))
            if ((string?)input["code"] is { } code && changes.TryGetValue(code, out var fraction) && Number(input["value"]) is { } v)
                input["value"] = Math.Round(v * (1 + fraction), 2).ToString("R", CultureInfo.InvariantCulture);
        return copy;
    }

    private static IEnumerable<JsonObject> Inputs(JsonObject financialDescriptors) =>
        (financialDescriptors["FinancialDescriptors"]?["AQ"] as JsonArray ?? [])
            .OfType<JsonObject>().SelectMany(q => (q["input"] as JsonArray ?? []).OfType<JsonObject>());

    private static double? Number(JsonNode? value) => value switch
    {
        JsonValue v when v.TryGetValue<double>(out var d) => d,
        JsonValue v when v.TryGetValue<string>(out var s) && double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var d) => d,
        _ => null
    };

    public Task DeliverAsync(string dataType, string json, CancellationToken cancel) => Task.CompletedTask;

    // Called when a workflow binds the device (a client shows its panel then).
    public event Action? Opened;

    public async IAsyncEnumerable<(string DataType, string Json)> ReadAsync([EnumeratorCancellation] CancellationToken cancel)
    {
        Opened?.Invoke();
        while (await given.Reader.WaitToReadAsync(cancel))
            while (given.Reader.TryRead(out var datum)) yield return datum;
    }

    public Task SafeStopAsync() => Task.CompletedTask;
}

public enum ElementKind { Amount, Flag, Share, Year, Text }

// ONE ELEMENT of the Financial or Governance Descriptors with its slider: the range, and the value the company has (Selected) beside the one the person has set (Value).
public sealed class CompanyElement(string part, int index, string code, string name, ElementKind kind, double min, double max, double step, double selected)
{
    public string Part { get; } = part;
    public int Index { get; } = index;               // its place among the items of its part
    public string Code { get; } = code;
    public string Name { get; } = name;
    public ElementKind Kind { get; } = kind;
    public double Min { get; } = min;
    public double Max { get; } = max;
    public double Step { get; } = step;
    public double Selected { get; } = selected;
    public double Value { get; set; } = selected;
    public int Period { get; init; }                 // of the Financial Descriptors: which period the figure is of
    public DateTime Date { get; init; }              // Year: the day and month the activity started on, kept
    public string? Words { get; init; }              // Text: shown, not moved
    // A slider is as long as its positions need: a yes/no two, a share a hundred, an amount several hundred (about 0.6 px a position, at least 48 and at most 240).
    public int SliderPixels => (int)Math.Clamp(24 + (Max - Min) / Math.Max(Step, 1e-9) * 0.6, 48, 240);

    public string Show(double v) => Kind switch
    {
        ElementKind.Flag => v >= 0.5 ? "Yes" : "No",
        ElementKind.Share => v.ToString("0", CultureInfo.InvariantCulture) + " %",
        ElementKind.Year => v.ToString("0", CultureInfo.InvariantCulture),
        ElementKind.Text => Words ?? "",
        _ => v.ToString("N0", CultureInfo.InvariantCulture)
    };

    // As the Descriptors carry it.
    public string ToText() => Kind switch
    {
        ElementKind.Flag => Value >= 0.5 ? "1" : "0",
        ElementKind.Year => new DateTime((int)Value, Date.Month, Math.Min(Date.Day, DateTime.DaysInMonth((int)Value, Date.Month))).ToString("dd/MM/yyyy", CultureInfo.InvariantCulture),
        ElementKind.Share => Math.Round(Value).ToString("0", CultureInfo.InvariantCulture),
        _ => Math.Round(Value, 2).ToString("R", CultureInfo.InvariantCulture)
    };
}

// WHAT COMPANY PERFORMANCE PREDICTION GAVE, as a person reads it: the probabilities and what weighs most in each (the explanation the descriptors carry).
public sealed record CompanyReport(double? Default, IReadOnlyList<(string What, double Weight)> DefaultWeights,
                                   double? Organisation, IReadOnlyList<(string What, double Weight)> OrganisationWeights,
                                   IReadOnlyList<(string Risk, double? Probability, IReadOnlyList<(string What, double Weight)> Weights)> Discontinuity,
                                   double? Secondary)
{
    // secondary: whether the company gives Secondary Risk Statements; without them a probability computed for the company before is not this company's.
    public static CompanyReport Of(IReadOnlyDictionary<string, string> byDataType, bool secondary = true)
    {
        static double? Num(JsonNode? n) => n is JsonValue v && v.TryGetValue<double>(out var d) ? d : null;
        static JsonNode? Parse(IReadOnlyDictionary<string, string> d, string t) => d.TryGetValue(t, out var j) ? JsonNode.Parse(j) : null;
        var pdd = Parse(byDataType, "CUI-DFD-V2.1")?["PrimaryDefaultDescriptors"]?[0];
        var ord = Parse(byDataType, "CUI-ORD-V2.1")?["OrganisationDescriptors"]?[0];
        var psd = Parse(byDataType, "CUI-DSD-V2.1")?["PrimaryDiscontinuityDescriptors"] as JsonArray;
        return new CompanyReport(
            Num(pdd?["PrimaryDefaultProbability"]),
            ((pdd?["PrimaryDefaultDescriptorImpacts"] as JsonArray) ?? []).Select(i => ((string?)i?["PrimaryDefaultDescriptorID"] ?? "?", Num(i?["PrimaryDefaultDescriptorImpact"]) ?? 0)).OrderByDescending(x => x.Item2).ToList(),
            Num(ord?["ImpactOnDefault"]),
            ((ord?["GovernanceDescriptorsImpact"] as JsonArray) ?? []).Select(i => ((string?)i?["GovernaceDescriptorID"] ?? "?", Num(i?["GovernanceDescriptorImpact"]) ?? 0)).OrderByDescending(x => x.Item2).ToList(),
            (psd ?? []).Select(e => ((string?)e?["PrimaryRiskID"] ?? "?", Num(e?["PrimaryDiscontinuityProbability"]),
                (IReadOnlyList<(string, double)>)((e?["PrimaryDiscontinuityDescriptorImpacts"] as JsonArray) ?? []).Select(i => ((string?)i?["PrimaryRiskID"] ?? "?", Num(i?["PrimaryRiskDescriptorImpact"]) ?? 0)).OrderByDescending(x => x.Item2).ToList())).ToList(),
            secondary && byDataType.TryGetValue("number", out var s) ? Num(JsonNode.Parse(s)) : null);
    }
}

// THE REPORT OF COMPANY PERFORMANCE PREDICTION, a device of the User Agent: what the Module delivers, the latest of each Data Type, and a call when it changes.
public sealed class CompanyReportDevice(Action<IReadOnlyDictionary<string, string>> changed) : IDevice
{
    private readonly Dictionary<string, string> latest = new(StringComparer.Ordinal);
    public IReadOnlyDictionary<string, string> Latest { get { lock (latest) return new Dictionary<string, string>(latest); } }
    public void Clear() { lock (latest) latest.Clear(); }

    public Task DeliverAsync(string dataType, string json, CancellationToken cancel)
    {
        lock (latest) latest[dataType] = json;
        changed(Latest);
        return Task.CompletedTask;
    }

    public async IAsyncEnumerable<(string DataType, string Json)> ReadAsync([EnumeratorCancellation] CancellationToken cancel)
    {
        await Task.Delay(Timeout.Infinite, cancel).ContinueWith(_ => { });
        yield break;
    }

    public Task SafeStopAsync() => Task.CompletedTask;
}

// THE READY-MADE COMPANIES OF THE APP: its index names each in plain words and says which file holds each of its Data Types.
public sealed record ReadyMadeCompany(string Name, IReadOnlyList<(string DataType, string File)> Data)
{
    public static List<ReadyMadeCompany> Index(string json)
    {
        using var doc = System.Text.Json.JsonDocument.Parse(json);
        return doc.RootElement.GetProperty("companies").EnumerateArray().Select(c => new ReadyMadeCompany(c.GetProperty("name").GetString() ?? "",
            c.GetProperty("data").EnumerateArray().Select(d => (d.GetProperty("DataType").GetString() ?? "", d.GetProperty("file").GetString() ?? "")).ToList())).ToList();
    }

    public async Task<Dictionary<string, string>> ReadAsync(Func<string, Task<string>> read)
    {
        var data = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (type, file) in Data) data[type] = await read(file);
        return data;
    }
}
