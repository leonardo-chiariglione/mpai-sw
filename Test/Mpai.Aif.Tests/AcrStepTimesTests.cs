using System.Diagnostics;
using AIF.Controller;
using Mpai.Aif.Api;
using Mpai.Providers;
using Xunit.Abstractions;

namespace Mpai.Aif.Tests;

// THE TIME OF EACH STEP OF A REGISTRATION (2026-12-12): the Module started, the first registration (the models are loaded in it), the second (they are not), with the real models.
[Trait("Group", "Models")]
public class AcrStepTimesTests(ITestOutputHelper output)
{
    [SkippableFact]
    public void TheStepsOfARegistration()
    {
        Skip.IfNot(File.Exists(Path.Combine(AccessTests.Images, "Leonardo Speaking.jpg")), "The photographs of the tests are not there.");
        var gallery = Path.Combine(Path.GetTempPath(), "mpai-acr-times-" + Guid.NewGuid().ToString("N"));
        var clock = Stopwatch.StartNew();
        double Lap() { var t = clock.Elapsed.TotalSeconds; clock.Restart(); return t; }
        var voice = AccessTests.Voice("My name is Leonardo, and I want to register.", "en_GB-alan-medium"); output.WriteLine($"voice made (the test's, not the App's): {Lap():0.0} s");
        var face = AccessTests.Face("Leonardo Speaking.jpg"); Lap();
        using var api = new ControllerApi(Repository.Amds, Path.Combine(Repository.Root, "AIMs", "aim-settings.json"), store => new AcrProvider(store));
        Lap();
        Assert.Equal(AifError.OK, api.StartFlow("1OSD-ACR-V1.5-I01", out var id)); output.WriteLine($"Module started: {Lap():0.0} s");
        api.SharedStorageInit(id, gallery); output.WriteLine($"Shared Storage: {Lap():0.0} s");
        try
        {
            for (var run = 1; run <= 2; run++)
            {
                var r = api.Advance(id, [new("OSD-BVO-V1.5", 1, face), new("OSD-BSO-V1.5", 1, voice), new("OSD-BTO-V1.5", 2, AccessTests.Text("Leonardo" + run)), TestAvatar.Datum]);
                output.WriteLine($"registration {run} (Advance, all AIMs): {Lap():0.0} s, {r.Error}");
            }
            foreach (var a in api.Status(id).Aims) output.WriteLine($"  {System.Text.Json.JsonSerializer.Serialize(a)}".Substring(0, Math.Min(200, System.Text.Json.JsonSerializer.Serialize(a).Length + 2)));
        }
        finally { try { api.StopFlow(id); } catch { } try { Directory.Delete(gallery, true); } catch { } }
    }
}
