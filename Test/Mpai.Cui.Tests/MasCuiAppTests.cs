using System.Text.Json.Nodes;

using AIF.Controller;
using Mpai.Aif.Api;
using Mpai.Aif.PortData;
using Mpai.Cui;
using Mpai.Ua;

namespace Mpai.Cui.Tests;

// COMPANY PERFORMANCE PREDICTION AS AN APP OF THE MAS APP (N-36, night 2026-11-18): one workflow for the console and the MAS App; the company the person chooses given by
// the device "Company" (ready-made companies of the App, or one's own, each Data Type by itself; the horizon; what-if), what the Module gives delivered to the device "Report".
[Collection("cui")]
public class MasCuiAppTests
{
    private static readonly string App = Path.Combine(Repo.Root, "Apps", "CUI", "CPP");

    // A ready-made company of the App: the text of each of its Data Types, as a client reads it through the index.
    internal static Dictionary<string, string> Data(string folder) =>
        ReadyMadeCompany.Index(File.ReadAllText(Path.Combine(App, "Files", "companies", "index.json")))
            .Single(c => c.Data.All(d => d.File.StartsWith($"Apps/CPP/Files/companies/{folder}/")))
            .ReadAsync(f => Task.FromResult(File.ReadAllText(Path.Combine(App, f["Apps/CPP/".Length..])))).Result;
    private static JsonObject Company(string folder) => new(Data(folder).Select(d => KeyValuePair.Create<string, JsonNode?>(CompanyDevice.Parts.Single(p => p.DataType == d.Key).Part, JsonNode.Parse(d.Value))));

    // THE SLIDERS OF EACH ELEMENT (2026-12-19): every figure of the Financial Descriptors and every item of the Governance Descriptors a company holds has an element, placed at the
    // value the company has; Apply gives both Data Types again with the moved value, the rest as the file has it; BackToCompany puts every element back.
    [Fact]
    public async Task EachElementStartsAtTheValueOfTheCompanyAndApplyGivesBothDescriptorsAgain()
    {
        var company = Company("healthy-small");
        var device = new CompanyDevice();
        Assert.Null(device.Give(Data("healthy-small"), "healthy", 12));
        Assert.Contains(device.Elements, e => e.Code == "SPPDTOT" && e.Part == "FinancialDescriptors");
        Assert.Contains(device.Elements, e => e.Code == "QUOTE" && e.Part == "GovernanceDescriptors");
        Assert.Contains(device.Elements, e => e.Code == "ANAGRDATAINIZIO" && e.Kind == ElementKind.Year);
        Assert.All(device.Elements, e => Assert.Equal(e.Selected, e.Value));
        Assert.All(device.Elements.Where(e => e.Kind != ElementKind.Text), e => Assert.InRange(e.Selected, e.Min, e.Max));

        var debts = device.Elements.First(e => e.Code == "SPPDTOT");
        debts.Value = debts.Selected * 2;
        var flag = device.Elements.First(e => e.Kind == ElementKind.Flag);
        flag.Value = 1 - flag.Selected;
        device.Apply();

        using var cancel = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        var given = new List<(string DataType, string Json)>();
        await foreach (var d in device.ReadAsync(cancel.Token)) { given.Add(d); if (given.Count == 1 + CompanyDevice.Parts.Count(p => company[p.Part] is not null) + 2) break; }
        var last = given.TakeLast(2).ToDictionary(g => g.DataType, g => JsonNode.Parse(g.Json)!.AsObject());
        Assert.Equal(CompanyDevice.Figure(company["FinancialDescriptors"]!.AsObject(), "SPPDTOT")!.Value * 2, CompanyDevice.Figure(last["CUI-FND-V2.1"], "SPPDTOT")!.Value, 2);
        var original = company["GovernanceDescriptors"]!["GovernanceDescriptors"]!["EFQ"]!["input"]!.AsArray();
        var now = last["CUI-GVD-V2.1"]["GovernanceDescriptors"]!["EFQ"]!["input"]!.AsArray();
        Assert.Equal(original.Count, now.Count);
        Assert.NotEqual((string?)original[flag.Index]!["value"], (string?)now[flag.Index]!["value"]);
        Assert.Equal(original.Select(i => (string?)i!["value"]).Where((_, i) => i != flag.Index), now.Select(i => (string?)i!["value"]).Where((_, i) => i != flag.Index));

        device.BackToCompany();
        Assert.All(device.Elements, e => Assert.Equal(e.Selected, e.Value));
    }

    // REVENUES MOVE THE RESULTS TOO (2027-01-01): in every ready-made company lower revenues with the same costs never lower the risk of default, each result can still be moved by itself, and
    // putting the revenues back puts the results back.
    [Theory]
    [InlineData("all-risks"), InlineData("average"), InlineData("blue-chip"), InlineData("climate-exposed"), InlineData("cyber-attacked"), InlineData("distressed"), InlineData("family-owned"),
     InlineData("healthy-small"), InlineData("leveraged"), InlineData("loss-making"), InlineData("startup")]
    public void LowerRevenuesLowerTheResultsAndNeverTheRisk(string folder)
    {
        var device = new CompanyDevice();
        Assert.Null(device.Give(Data(folder), folder, 12));
        var model = PdModel.Load(Path.Combine(Repo.Root, "AIMs", "CUI", "V2.1", "Models", "FinancialDefault-Polish5y.json"));
        CompanyElement Of(string code) => device.Elements.First(e => e.Code == code);
        var (revenues, operating, profit) = (Of("CEA1"), Of("CEBDIFFVAL"), Of("CEUTILE"));
        double Risk()
        {
            var figures = (JsonObject)Company(folder)["FinancialDescriptors"]!.DeepClone();
            foreach (var item in figures["FinancialDescriptors"]!["AQ"]![0]!["input"]!.AsArray())
                if (device.Elements.FirstOrDefault(e => e.Part == "FinancialDescriptors" && e.Period == 0 && e.Code == (string?)item!["code"]) is { } e) item!["value"] = e.ToText();
            return model.Probability(ReferenceModels.FinancialTerms(figures, model), 12);
        }
        var before = Risk();
        foreach (var part in new[] { 0.9, 0.8, 0.5, 0.2 })
        {
            device.Move(revenues, revenues.Selected * part);
            Assert.Equal(revenues.Selected * (1 - part), operating.Selected - operating.Value, 3);
            Assert.Equal(revenues.Selected * (1 - part), profit.Selected - profit.Value, 3);
            Assert.InRange(operating.Value, operating.Min, operating.Max);
            Assert.InRange(profit.Value, profit.Min, profit.Max);
            Assert.True(Risk() >= before, $"{folder}: {before} at {part}: {Risk()}");
            before = Risk();
        }
        var kept = profit.Value;
        device.Move(operating, operating.Value + 1000);
        Assert.Equal(kept, profit.Value, 3);
        device.Move(operating, operating.Value - 1000);
        device.Move(revenues, revenues.Selected);
        Assert.Equal(operating.Selected, operating.Value, 3);
        Assert.Equal(profit.Selected, profit.Value, 3);
    }

    // The workflow reads; it binds every input of the Module to the device "Company" and every output to the device "Report".
    [Fact]
    public void TheWorkflowBindsTheCompanyAndTheReport()
    {
        var workflow = new Mpai.Wdl.WorkflowReader().Read(File.ReadAllText(Path.Combine(App, "CUI-CPP.orch")));
        var steps = workflow.OnStart.ToList();
        Assert.Equal(["number", "CUI-FND-V2.1", "CUI-GVD-V2.1", "CUI-LRD-V2.1", "CUI-YRD-V2.1", "CUI-SRS-V2.1"],
                     steps.Where(s => s.Kind == Mpai.Wdl.StepKind.Stream && s.Text == "Company").Select(s => s.Port!.DataType));
        Assert.Equal(["CUI-ORD-V2.1", "CUI-DFD-V2.1", "CUI-DSD-V2.1", "number"],
                     steps.Where(s => s.Kind == Mpai.Wdl.StepKind.Deliver && s.Text == "Report").Select(s => s.Port!.DataType));
    }

    // The ready-made companies are files of the App, named in plain words, each a company the Module can take, each part valid against its schema.
    [Fact]
    public void TheReadyMadeCompaniesAreValidCompaniesOfTheApp()
    {
        var index = JsonNode.Parse(File.ReadAllText(Path.Combine(App, "Files", "companies", "index.json")))!["companies"]!.AsArray();
        Assert.Equal(11, index.Count);
        foreach (var c in index)
        {
            var data = c!["data"]!.AsArray();
            foreach (var d in data) Assert.StartsWith("Apps/CPP/Files/companies/", (string)d!["file"]!);
            var folder = ((string)data[0]!["file"]!).Split('/')[4];
            Assert.Equal(data.Count, Directory.GetFiles(Path.Combine(App, "Files", "companies", folder)).Length);
            Assert.Null(new CompanyDevice().Give(Data(folder), (string)c["name"]!));
            foreach (var (type, json) in Data(folder)) Assert.Empty(PortDataSchema.Violations(type, json) ?? []);
        }
    }

    // A what-if moves the figures asked, in every period that gives them, and nothing else; the device gives the Financial Descriptors again.
    [Fact]
    public async Task AWhatIfMovesOnlyTheFiguresAsked()
    {
        var company = Company("average");
        var fnd = company["FinancialDescriptors"]!.AsObject();
        var debts = CompanyDevice.Figure(fnd, "SPPDTOT")!.Value; var revenues = CompanyDevice.Figure(fnd, "CEA1")!.Value;
        var changed = CompanyDevice.Changed(fnd, new Dictionary<string, double> { ["SPPDTOT"] = 0.5 });
        Assert.Equal(debts * 1.5, CompanyDevice.Figure(changed, "SPPDTOT")!.Value, 2);
        Assert.Equal(revenues, CompanyDevice.Figure(changed, "CEA1")!.Value, 2);
        Assert.Empty(PortDataSchema.Violations("CUI-FND-V2.1", changed.ToJsonString()) ?? []);

        var device = new CompanyDevice();
        Assert.Null(device.Give(Data("average"), "average", 24));
        device.WhatIf(new Dictionary<string, double> { ["SPPDTOT"] = 1.0 });
        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(2));
        var given = new List<(string Type, string Json)>();
        try { await foreach (var d in device.ReadAsync(stop.Token)) given.Add(d); } catch (OperationCanceledException) { }
        Assert.Equal("24", given[0].Json);                                                          // the horizon chosen
        Assert.Equal("CUI-FND-V2.1", given[^1].Type);                                               // the what-if, last
        Assert.Equal(debts * 2, CompanyDevice.Figure(JsonNode.Parse(given[^1].Json)!.AsObject(), "SPPDTOT")!.Value, 2);
    }

    // A ready-made company crosses the Service (the codecs) as the device gives it; the Module gives the three results, which the Report reads as the descriptors say; more
    // debts (what-if) raise the probability of default.
    [Fact]
    public async Task TheModuleGivesTheThreeResultsAndMoreDebtsRaiseTheDefault()
    {
        ReferenceModels.AsOf = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var work = Path.Combine(Path.GetTempPath(), "cui-mas-" + Guid.NewGuid().ToString("N"));
        Environment.SetEnvironmentVariable("MPAI_ACCESS", Path.Combine(work, "access"));
        using var api = new ControllerApi(Repo.AmdsWithModel(work, null), Path.Combine(Repo.Root, "AIMs", "aim-settings.json"), new CuiProvider());
        Assert.Equal(AifError.OK, api.StartFlow("1CUI-CPP-V2.1-I01", out var id));
        var codecs = PortDataCodecs.Default();
        try
        {
            var device = new CompanyDevice();
            async Task Pass()
            {
                using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(1));
                try
                {
                    await foreach (var (type, json) in device.ReadAsync(stop.Token))
                    {
                        Assert.True(codecs.Knows(type), type);
                        Assert.Equal(AifError.OK, api.InputWrite(id, type, 1, json, 5000));
                    }
                }
                catch (OperationCanceledException) { }
            }
            Dictionary<string, string> Latest()
            {
                var latest = new Dictionary<string, string>();
                foreach (var type in new[] { "CUI-ORD-V2.1", "CUI-DFD-V2.1", "CUI-DSD-V2.1" })
                    for (var r = api.OutputRead(id, type, 1, 4000); r is { Ok: true, Json: { } j }; r = api.OutputRead(id, type, 1, 800)) latest[type] = j;
                return latest;
            }
            Assert.Null(device.Give(Data("leveraged"), "leveraged", 12));
            await Pass();
            var first = Latest();
            Assert.Equal(3, first.Count);
            var report = CompanyReport.Of(first);
            var pdd = (double)JsonNode.Parse(first["CUI-DFD-V2.1"])!["PrimaryDefaultDescriptors"]![0]!["PrimaryDefaultProbability"]!;
            Assert.Equal(pdd, report.Default!.Value, 9);                                                 // the Report says what the descriptors say
            Assert.NotEmpty(report.DefaultWeights);
            Assert.NotEmpty(report.Discontinuity);

            device.WhatIf(new Dictionary<string, double> { ["SPPDTOT"] = 1.0 });                      // twice the debts
            await Pass();
            var after = CompanyReport.Of(Latest());
            Assert.True(after.Default > report.Default, $"twice the debts: default {report.Default:F4} -> {after.Default:F4}");
        }
        finally { api.StopFlow(id); Environment.SetEnvironmentVariable("MPAI_ACCESS", null); try { Directory.Delete(work, true); } catch { } }
    }
}
