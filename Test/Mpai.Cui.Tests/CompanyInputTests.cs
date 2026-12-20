using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

using AIF.Controller;
using Mpai.Aif.Api;
using Mpai.Cui;
using Mpai.Ua;

namespace Mpai.Cui.Tests;

// THE INPUTS OF COMPANY PERFORMANCE PREDICTION ARE SEVERAL DATA TYPES (N-89, 2026-12-20): each given by itself and checked against its published schema; the Prediction Horizon is no part
// of the data; nothing of a company stays with the company chosen after it.
[Collection("cui")]
public class CompanyInputTests
{
    private static Dictionary<string, string> Data(string folder) => MasCuiAppTests.Data(folder);

    private static async Task<List<(string Type, string Json)>> Given(CompanyDevice device)
    {
        using var stop = new CancellationTokenSource(TimeSpan.FromMilliseconds(500));
        var given = new List<(string, string)>();
        try { await foreach (var d in device.ReadAsync(stop.Token)) given.Add(d); } catch (OperationCanceledException) { }
        return given;
    }

    // The inputs of the device are the Ports of the Module in the published AIM Metadata, as needed or optional as there; the Prediction Horizon is the one that is not a Data Type of MPAI-CUI.
    [Fact]
    public void TheInputsAreThePortsOfThePublishedModule()
    {
        var ports = JsonNode.Parse(File.ReadAllText(Path.Combine(Repo.Root, "Services", "schemas", "CUI1", "V2.1", "AIMs", "CompanyPerformancePrediction.json")))!["ExternalPorts"]!.AsArray()
            .Where(p => (string)p!["Direction"]! == "Input").Select(p => ((string)p!["Name"]!, (string)p["DataType"]!, p["IsOptional"] is null)).ToList();
        Assert.Contains(("PredictionHorizon", "number", true), ports);
        Assert.Equal(ports.Where(p => p.Item2 != "number").OrderBy(p => p.Item1), CompanyDevice.Parts.Select(p => (p.Part, p.DataType, p.Required)).OrderBy(p => p.Part));
    }

    // The schemas built into the User Agent are the published ones, with everything they refer to; the one that is referred to and not published is known.
    [Fact]
    public void TheSchemasBuiltInAreThePublishedOnesAndComplete()
    {
        var built = CompanySchemas.Texts();
        var missing = new HashSet<string>();
        foreach (var (file, text) in built)
        {
            Assert.Equal(File.ReadAllText(Path.Combine(Repo.Root, "Services", "schemas", file)), text);
            foreach (Match m in Regex.Matches(text, "\"\\$ref\"\\s*:\\s*\"" + Regex.Escape(CompanySchemas.Authority) + "([^\"#]+)"))
                if (!built.ContainsKey(m.Groups[1].Value)) missing.Add(m.Groups[1].Value);
        }
        Assert.Equal(CompanySchemas.NotPublished, missing);
    }

    [Theory]
    [InlineData("CUI-FND-V2.1")] [InlineData("CUI-GVD-V2.1")] [InlineData("CUI-LRD-V2.1")] [InlineData("CUI-YRD-V2.1")] [InlineData("CUI-SRS-V2.1")]
    public void EachDataTypeIsAcceptedAndAnythingElseRefused(string type)
    {
        var all = Data("all-risks");
        Assert.Null(CompanyDevice.Check(type, all[type], out _));
        Assert.Contains("not a JSON object", CompanyDevice.Check(type, "[1]", out _));
        Assert.Contains("not a JSON object", CompanyDevice.Check(type, "{ not json", out _));
        Assert.Contains("missing", CompanyDevice.Check(type, "{}", out _));
        Assert.Contains("its Header is", CompanyDevice.Check(type, all.First(d => d.Key != type).Value, out _));
        // the one company file the App had before is none of them
        Assert.NotNull(CompanyDevice.Check(type, """{ "PredictionHorizon": 12, "FinancialDescriptors": {}, "GovernanceDescriptors": {} }""", out _));
    }

    // The schema is applied, not only the Header: for each Data Type, an instance with one wrong value.
    [Theory]
    [InlineData("CUI-FND-V2.1", "oType")] [InlineData("CUI-GVD-V2.1", "oType")] [InlineData("CUI-LRD-V2.1", "MInstanceID")] [InlineData("CUI-YRD-V2.1", "CyberRisk")] [InlineData("CUI-SRS-V2.1", "SecondaryRiskStatementsData")]
    public void AnInstanceThatDoesNotFollowItsSchemaIsRefused(string type, string member)
    {
        var datum = JsonNode.Parse(Data("all-risks")[type])!.AsObject();
        datum[member] = new JsonArray("wrong");
        Assert.Contains("do not follow the MPAI-CUI V2.1 schema", CompanyDevice.Check(type, datum.ToJsonString(), out _));
    }

    // A company of one's own, datum by datum: nothing goes to the Module until it has what it needs; a wrong datum changes nothing; an optional one that follows is given too.
    [Fact]
    public async Task ACompanyOfOnesOwnIsGivenDatumByDatum()
    {
        var all = Data("all-risks");
        var device = new CompanyDevice();
        Assert.Null(device.GiveOwn("CUI-GVD-V2.1", all["CUI-GVD-V2.1"], 24));
        Assert.Equal(["Financial Descriptors"], device.OwnMissing);
        Assert.NotNull(device.GiveOwn("CUI-FND-V2.1", all["CUI-GVD-V2.1"], 24));
        Assert.Null(device.Company);
        Assert.Empty(await Given(device));
        Assert.Null(device.GiveOwn("CUI-FND-V2.1", all["CUI-FND-V2.1"], 24));
        var given = await Given(device);
        Assert.Equal(["number", "CUI-FND-V2.1", "CUI-GVD-V2.1"], given.Select(g => g.Type));
        Assert.Equal("24", given[0].Json);
        Assert.False(device.GivesSecondaryRisks);
        Assert.Null(device.GiveOwn("CUI-SRS-V2.1", all["CUI-SRS-V2.1"], 24));
        Assert.Contains("CUI-SRS-V2.1", (await Given(device)).Select(g => g.Type));
        Assert.True(device.GivesSecondaryRisks);

        // a ready-made company takes its place, and a new company of one's own starts from nothing
        Assert.Null(device.Give(Data("average"), "average", 12));
        Assert.Equal(2, device.OwnMissing.Count);
    }

    // The Module keeps the latest datum of each Port: after a company with every risk, the healthy one must give what it gives alone.
    [Fact]
    public async Task TheRisksOfACompanyDoNotStayWithTheNextOne()
    {
        ReferenceModels.AsOf = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var work = Path.Combine(Path.GetTempPath(), "cui-inputs-" + Guid.NewGuid().ToString("N"));
        Environment.SetEnvironmentVariable("MPAI_ACCESS", Path.Combine(work, "access"));
        using var api = new ControllerApi(Repo.AmdsWithModel(work, null), Path.Combine(Repo.Root, "AIMs", "aim-settings.json"), new CuiProvider());
        try
        {
            async Task<CompanyReport> Last(params string[] companies)
            {
                Assert.Equal(AifError.OK, api.StartFlow("1CUI-CPP-V2.1-I01", out var id));
                try
                {
                    var device = new CompanyDevice();
                    var latest = new Dictionary<string, string>();
                    foreach (var company in companies)
                    {
                        Assert.Null(device.Give(Data(company), company, 12));
                        foreach (var (type, json) in await Given(device)) Assert.Equal(AifError.OK, api.InputWrite(id, type, 1, json, 5000));
                        foreach (var type in new[] { "CUI-ORD-V2.1", "CUI-DFD-V2.1", "CUI-DSD-V2.1", "number" })
                            for (var r = api.OutputRead(id, type, 1, 3000); r is { Ok: true, Json: { } j }; r = api.OutputRead(id, type, 1, 800)) latest[type] = j;
                    }
                    return CompanyReport.Of(latest, device.GivesSecondaryRisks);
                }
                finally { api.StopFlow(id); }
            }
            var risks = await Last("all-risks");
            Assert.NotNull(risks.Secondary);
            var alone = await Last("healthy-small");
            var after = await Last("all-risks", "healthy-small");
            Assert.Equal(alone.Default, after.Default);
            Assert.Equal(alone.Discontinuity[0].Probability, after.Discontinuity[0].Probability);
            Assert.Null(after.Secondary);
        }
        finally { ReferenceModels.AsOf = null; Environment.SetEnvironmentVariable("MPAI_ACCESS", null); try { Directory.Delete(work, true); } catch { } }
    }
}
