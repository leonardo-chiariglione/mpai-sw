using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;

using Mpai.Cui;

namespace Mpai.Cui.Tests;

// THE APP OF COMPANY PERFORMANCE PREDICTION (Apps/CUI/CPP): a User Agent that is a console program (CuiUa) and a Controller that is a program of its own (CuiController). The User Agent reads the files of a
// company, one for each Data Type, gives each datum to the Module through a device the workflow binds to a Port (by Data Type and Port Number), and prints what the Module gives; it holds no Controller, no Module and no AIM.
[Collection("cui")]
public class CompanyAppTests
{
    private static string Samples => Path.Combine(Repo.Root, "Apps", "CUI", "CPP", "Samples");
    private static string Bin(string project, string dll) => Path.Combine(Repo.Root, "Apps", "CUI", "CPP", project, "bin", "Debug", "net10.0", dll);

    // The data of a company: each Data Type the Module takes at a Port, a file of its own.
    private static JsonObject Company(bool healthy) => new()
    {
        ["FinancialDescriptors"] = Companies.Financial(healthy),
        ["GovernanceDescriptors"] = Companies.Governance(healthy),
        ["ClimateRiskDescriptors"] = Companies.Climate(),
        ["CyberRiskDescriptors"] = Companies.CyberConforming(),
        ["SecondaryRiskStatements"] = Companies.SecondaryRisks()
    };

    // The sample companies of the App are what the tests use: a file that differs is rewritten with MPAI_UPDATE_EXPECTED=1.
    [Theory]
    [InlineData("healthy", true)]
    [InlineData("distressed", false)]
    public void TheSampleCompaniesAreTheOnesTheTestsUse(string folder, bool healthy)
    {
        foreach (var (part, datum) in Company(healthy))
        {
            var path = Path.Combine(Samples, folder, part + ".json");
            var text = datum!.ToJsonString(new JsonSerializerOptions { WriteIndented = true }) + "\n";
            if (!File.Exists(path) || Environment.GetEnvironmentVariable("MPAI_UPDATE_EXPECTED") == "1") { Directory.CreateDirectory(Path.GetDirectoryName(path)!); File.WriteAllText(path, text); }
            Assert.True(JsonNode.DeepEquals(JsonNode.Parse(text), JsonNode.Parse(File.ReadAllText(path))), $"{folder}/{part}.json is not the datum the tests use");
        }
        Assert.Equal(Company(healthy).Count, Directory.GetFiles(Path.Combine(Samples, folder)).Length);
    }

    private static readonly (string Option, string Part)[] Options =
        [("--financial", "FinancialDescriptors"), ("--governance", "GovernanceDescriptors"), ("--climate", "ClimateRiskDescriptors"), ("--cyber", "CyberRiskDescriptors"), ("--secondary", "SecondaryRiskStatements")];

    // The options for the files a folder has.
    private static string FilesOf(string folder) =>
        string.Join(" ", Options.Select(o => (o.Option, File: Path.Combine(folder, o.Part + ".json"))).Where(o => File.Exists(o.File)).Select(o => $"{o.Option} \"{o.File}\""));

    private static (int Exit, string Output, string Error) RunUa(string url, string data, string? jsonOut = null)
    {
        var info = new ProcessStartInfo("dotnet", $"\"{Bin("Ua", "CuiUa.dll")}\" {data} --controller {url}" + (jsonOut is null ? "" : $" --json \"{jsonOut}\"") + " --wait 60")
        { WorkingDirectory = Repo.Root, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true };
        using var ua = Process.Start(info)!;
        var output = ua.StandardOutput.ReadToEndAsync();
        var error = ua.StandardError.ReadToEndAsync();
        Assert.True(ua.WaitForExit(TimeSpan.FromSeconds(120)), "the User Agent did not end");
        return (ua.ExitCode, output.Result, error.Result);
    }

    [Fact]
    public void TheUserAgentGivesACompanyToTheModuleOfAControllerThatIsAProgramOfItsOwnAndPrintsWhatItGives()
    {
        Assert.True(File.Exists(Bin("Controller", "CuiController.dll")) && File.Exists(Bin("Ua", "CuiUa.dll")), "the App is not built (Apps/CUI/CPP)");
        var url = "http://127.0.0.1:" + (5300 + Environment.ProcessId % 500);
        var model = Path.Combine(Repo.Root, "AIMs", "CUI", "V2.1", "Models", "FinancialDefault-Polish5y.json");
        var info = new ProcessStartInfo("dotnet", $"\"{Bin("Controller", "CuiController.dll")}\" --listen {url} --model \"{model}\"")
        { WorkingDirectory = Repo.Root, UseShellExecute = false, RedirectStandardOutput = true, CreateNoWindow = true };
        info.Environment["MPAI_ACCESS"] = Path.Combine(Path.GetTempPath(), "cui-app-access-" + Guid.NewGuid().ToString("N")[..8]);
        using var controller = Process.Start(info)!;
        try
        {
            var ready = new ManualResetEventSlim();
            controller.OutputDataReceived += (_, e) => { if (e.Data?.Contains("[MAS] Listening") == true) ready.Set(); };
            controller.BeginOutputReadLine();
            Assert.True(ready.Wait(TimeSpan.FromSeconds(60)), "the Controller did not come up");

            var work = Path.Combine(Path.GetTempPath(), "cui-app-" + Guid.NewGuid().ToString("N")[..8]);
            Directory.CreateDirectory(work);
            try
            {
                var distressed = RunUa(url, FilesOf(Path.Combine(Samples, "distressed")), Path.Combine(work, "distressed-out.json"));
                Assert.True(distressed.Exit == 0, $"exit {distressed.Exit}: {distressed.Error}\n{distressed.Output}");
                Assert.Contains("Primary Default probability", distressed.Output);
                Assert.Contains("Primary Discontinuity probability", distressed.Output);
                Assert.Contains("Secondary Discontinuity probability", distressed.Output);

                // What it printed is what the AIM computes with the model the Controller obtained as Access data.
                var out1 = JsonNode.Parse(File.ReadAllText(Path.Combine(work, "distressed-out.json")))!;
                var p1 = (double)out1["CUI-DFD-V2.1"]!["PrimaryDefaultDescriptors"]![0]!["PrimaryDefaultProbability"]!;
                var expected = (double)new PrimaryDefaultPrediction("direct", fixedModel: PdModel.Load(model)).Compute(new Dictionary<string, JsonNode>
                {
                    [CuiTypes.PredictionHorizon] = JsonValue.Create(12)!, [CuiTypes.FinancialDescriptors] = Companies.Financial(false)
                }).Single().Item2["PrimaryDefaultDescriptors"]![0]!["PrimaryDefaultProbability"]!;
                Assert.Equal(expected, p1, 4);

                var healthy = RunUa(url, FilesOf(Path.Combine(Samples, "healthy")), Path.Combine(work, "healthy-out.json"));
                Assert.True(healthy.Exit == 0, $"exit {healthy.Exit}: {healthy.Error}\n{healthy.Output}");
                var p2 = (double)JsonNode.Parse(File.ReadAllText(Path.Combine(work, "healthy-out.json")))!["CUI-DFD-V2.1"]!["PrimaryDefaultDescriptors"]![0]!["PrimaryDefaultProbability"]!;
                Assert.True(p2 < p1, $"the healthy company {p2:F3} is less likely to default than the distressed one {p1:F3}");
            }
            finally { try { Directory.Delete(work, true); } catch { } }
        }
        finally { try { controller.Kill(entireProcessTree: true); } catch { } }
    }

    // What the Module needs and a datum that is not of its Data Type are found before the Module is asked (no Controller is there).
    [Fact]
    public void ACompanyThatLacksADataTypeOrHasAWrongOneIsRefusedBeforeTheModuleIsAsked()
    {
        Assert.True(File.Exists(Bin("Ua", "CuiUa.dll")), "the App is not built (Apps/CUI/CPP)");
        string Of(string part) => Path.Combine(Samples, "healthy", part + ".json");
        var (exit, _, error) = RunUa("http://127.0.0.1:1", $"--governance \"{Of("GovernanceDescriptors")}\"");
        Assert.Equal(2, exit);
        Assert.Contains("no Financial Descriptors", error);
        (exit, _, error) = RunUa("http://127.0.0.1:1", $"--financial \"{Of("GovernanceDescriptors")}\" --governance \"{Of("GovernanceDescriptors")}\"");
        Assert.Equal(2, exit);
        Assert.Contains("This is not Financial Descriptors", error);
    }
}
