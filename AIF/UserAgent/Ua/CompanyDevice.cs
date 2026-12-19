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

// THE COMPANY OF COMPANY PERFORMANCE PREDICTION (MPAI-CUI CPP V2.1), a device of the User Agent: what the person chooses, given as it is chosen - a company file
// (PredictionHorizon, FinancialDescriptors CUI-FND, GovernanceDescriptors CUI-GVS and, where it has them, ClimateRiskDescriptors CUI-LRD, CyberRiskDescriptors CUI-CRD,
// SecondaryRiskStatements CUI-SRS) part by part, the Prediction Horizon (number, months), and WHAT-IF: five figures of the Financial Descriptors it holds moved by a
// fraction, the Financial Descriptors given again. The workflow binds it to the Module's Ports ("stream ... from device "Company""); the Module computes again on what changes.
public sealed class CompanyDevice : IDevice
{
    // The five figures a person may move, by their code in the Financial Descriptors, and what they are in plain words.
    public static readonly (string Code, string Name)[] KeyFigures =
    [
        ("CEA1", "Revenues"), ("CEBDIFFVAL", "Operating result (EBIT)"), ("SPPDTOT", "Total debts"), ("SPPATOT", "Equity"), ("CEC3", "Interest and other financial expenses")
    ];

    public static readonly (string DataType, string Part)[] Parts =
    [
        ("CUI-FND-V2.1", "FinancialDescriptors"), ("CUI-GVS-V2.1", "GovernanceDescriptors"), ("CUI-LRD-V2.1", "ClimateRiskDescriptors"),
        ("CUI-CRD-V2.1", "CyberRiskDescriptors"), ("CUI-SRS-V2.1", "SecondaryRiskStatements")
    ];

    private readonly Channel<(string DataType, string Json)> given = Channel.CreateUnbounded<(string, string)>();
    private JsonObject? financial;

    public string? Name { get; private set; }
    public JsonObject? Company { get; private set; }
    public double Months { get; private set; } = 12;

    // A company chosen: each part it has, and the horizon (the file's, unless one was chosen). Returns what is wrong with it, or null.
    public string? Give(JsonObject company, string name, double? months = null)
    {
        if (Problem(company) is { } why) return why;
        Company = (JsonObject)company.DeepClone(); Name = name;
        financial = (JsonObject)company["FinancialDescriptors"]!.DeepClone();
        BuildElements();
        Months = months ?? (company["PredictionHorizon"] is JsonValue h && h.TryGetValue<double>(out var m) && m > 0 ? m : Months);
        given.Writer.TryWrite(("number", Months.ToString("R", CultureInfo.InvariantCulture)));
        foreach (var (type, part) in Parts)
            if (Company[part] is JsonObject datum) given.Writer.TryWrite((type, datum.ToJsonString()));
        return null;
    }

    // THE ELEMENTS OF THE TWO DESCRIPTORS (2026-12-19): each figure of the Financial Descriptors and each item of the Governance Descriptors the company holds, with a slider range,
    // placed at the value the company has (Selected). A person moves Value; Apply gives both Data Types again with the values moved, and BackToCompany puts every Value to Selected again.
    public IReadOnlyList<CompanyElement> Elements { get; private set; } = [];

    public void BackToCompany() { foreach (var e in Elements) e.Value = e.Selected; }

    // Both Data Types again, from the company as it was chosen with each element that was moved set to its Value (an element not moved keeps its text as the file gives it).
    public void Apply()
    {
        if (Company is null) return;
        foreach (var (type, part) in new[] { ("CUI-FND-V2.1", "FinancialDescriptors"), ("CUI-GVS-V2.1", "GovernanceDescriptors") })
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
        for (var i = 0; i < financialItems.Count; i++)
        {
            var code = (string?)financialItems[i]["code"] ?? "?";
            if (Lenient((string?)financialItems[i]["value"]) is not { } v) continue;
            var (name, signed) = FinancialNames.TryGetValue(code, out var n) ? n : (code, v < 0);
            var span = Math.Abs(v) > 0 ? 2 * Math.Abs(v) : scale / 10;
            var (min, max) = signed ? (-span, span) : (0, span);
            if (!signed && v < 0) (min, max) = (v * 2, -v * 2);
            var step = Math.Pow(10, Math.Floor(Math.Log10((max - min) / 400)));
            list.Add(new CompanyElement("FinancialDescriptors", i, code, periods > 1 ? $"{name} (period {i + 1})" : name, ElementKind.Amount, min, max, Math.Max(step, 1), v));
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

    // What is wrong with a company file for the Module, or null.
    public static string? Problem(JsonObject company)
    {
        if (company["FinancialDescriptors"] is not JsonObject f || (string?)f["Header"] != "CUI-FND-V2.1") return "The company file gives no FinancialDescriptors (CUI-FND-V2.1).";
        if (company["GovernanceDescriptors"] is not JsonObject g || (string?)g["Header"] != "CUI-GVS-V2.1") return "The company file gives no GovernanceDescriptors (CUI-GVS-V2.1).";
        return null;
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
    public static CompanyReport Of(IReadOnlyDictionary<string, string> byDataType)
    {
        static double? Num(JsonNode? n) => n is JsonValue v && v.TryGetValue<double>(out var d) ? d : null;
        static JsonNode? Parse(IReadOnlyDictionary<string, string> d, string t) => d.TryGetValue(t, out var j) ? JsonNode.Parse(j) : null;
        var pdd = Parse(byDataType, "CUI-PDD-V2.1")?["PrimaryDefaultDescriptors"]?[0];
        var ord = Parse(byDataType, "CUI-ORD-V2.1")?["OrganisationDescriptors"]?[0];
        var psd = Parse(byDataType, "CUI-PSD-V2.1")?["PrimaryDiscontinuityDescriptors"] as JsonArray;
        return new CompanyReport(
            Num(pdd?["PrimaryDefaultProbability"]),
            ((pdd?["PrimaryDefaultDescriptorImpacts"] as JsonArray) ?? []).Select(i => ((string?)i?["PrimaryDefaultDescriptorID"] ?? "?", Num(i?["PrimaryDefaultDescriptorImpact"]) ?? 0)).OrderByDescending(x => x.Item2).ToList(),
            Num(ord?["ImpactOnDefault"]),
            ((ord?["GovernanceDescriptorsImpact"] as JsonArray) ?? []).Select(i => ((string?)i?["GovernaceDescriptorID"] ?? "?", Num(i?["GovernanceDescriptorImpact"]) ?? 0)).OrderByDescending(x => x.Item2).ToList(),
            (psd ?? []).Select(e => ((string?)e?["PrimaryRiskID"] ?? "?", Num(e?["PrimaryDiscontinuityProbability"]),
                (IReadOnlyList<(string, double)>)((e?["PrimaryDiscontinuityDescriptorImpacts"] as JsonArray) ?? []).Select(i => ((string?)i?["PrimaryRiskID"] ?? "?", Num(i?["PrimaryRiskDescriptorImpact"]) ?? 0)).OrderByDescending(x => x.Item2).ToList())).ToList(),
            byDataType.TryGetValue("number", out var s) ? Num(JsonNode.Parse(s)) : null);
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
