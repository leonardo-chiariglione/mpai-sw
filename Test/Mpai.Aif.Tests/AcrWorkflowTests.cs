using Mpai.Aif.Api;

namespace Mpai.Aif.Tests;

// THE WORKFLOW OF ACCESS CONTROL REGISTRATION (Apps/MMC/ACR/OSD-ACR.orch) executed by the interpreter of the User Agent, as the standalone
// ACR window does, with simulated devices and a simulated Controller API: the avatar welcomes the person and asks for the name (typed),
// asks to look at the camera (the face), asks for a sentence (the speech), and confirms the registration; the Module is given the face,
// the speech and the name under OSD-BTO #2. The workflow runs once and ends by itself.
public class AcrWorkflowTests
{
    [Fact]
    public async Task TheAcrWorkflowWelcomesAsksTheNameTheFaceAndTheSpeechThenConfirmsTheRegistration()
    {
        var log = new List<string>();
        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var api = new ScriptedController(log, (turn, _) => new[]
        {
            new ControllerApi.Datum("PAF-PAV-V1.6", 1, AppWorkflow.PortableAvatar("line " + turn)),
            new ControllerApi.Datum("boolean", 1, "true"),      // the face is in the database
            new ControllerApi.Datum("boolean", 2, "true")       // and the speech
        });

        var devices = new Mpai.Ua.DeviceRegistry()
            .RegisterAcquire("OSD-B3O-V1.5", (_, _) => { lock (log) log.Add("model"); return Task.FromResult<string?>("{\"Model\":\"avatar\"}"); })
            .RegisterAcquire("OSD-BTO-V1.5", (_, _, _) =>
            {
                lock (log) log.Add("name");
                return Task.FromResult<string?>(Mpai.Core.MpaiJson.ToJson(Mpai.Core.BasicTextObject.FromText("Ada")));
            })
            .RegisterAcquire("OSD-BVO-V1.5", (_, wanted) =>
            {
                lock (log) log.Add("face " + (wanted ?? "").Contains("Face"));
                return Task.FromResult<string?>(Mpai.Core.MpaiJson.ToJson(Mpai.Core.BasicVisualObject.FromFile("webcam.jpg", new byte[] { 1, 2, 3 }, "Face")));
            })
            .RegisterAcquire("OSD-BSO-V1.5", (_, _, _) =>
            {
                lock (log) log.Add("speech");
                return Task.FromResult<string?>("{\"Header\":\"OSD-BSO-V1.5\",\"Data\":\"AQIDBA==\"}");
            })
            .RegisterPresent("avatar", data => { if (data.TryGetValue("PAF-PAV-V1.6", out var pav)) lock (log) { var i = pav.IndexOf("said: "); log.Add(i >= 0 ? "said " + pav.Substring(i + 6, Math.Min(14, pav.Length - i - 6)) : "avatar"); } return Task.CompletedTask; })
            .RegisterPresent("screen", data => { if (data.TryGetValue("Prompt", out var said)) lock (log) log.Add("said " + said[..Math.Min(14, said.Length)]); return Task.CompletedTask; });

        api.SayPort = 1;   // ACR has no other text input at OSD-BTO #2 for words: they go in at its Response (#1)
        var why = await AppWorkflow.RunAsync(AppWorkflow.Load("ACR"), api, devices, stop.Token);

        // What the avatar says is said by the Module (the step `say`, the words at OSD-BTO #1, its Response); the Module is asked once, to register.
        Assert.Equal(new[]
        {
            "start 1OSD-ACR-V1.5-I01",
            "say", "said Welcome to Acc", "name",
            "say", "said Thank you, Ada", "face True",
            "say", "said This is what t", "say", "said Now please say", "speech",
            "model",
            "advance 1OSD-ACR-V1.5-I01",
            "say", "said Ada, you are r",
            "stop 1OSD-ACR-V1.5-I01"
        }, log);

        Assert.Single(api.Turns);
        // The exchange gives the Module the face, the speech and the name (#2), and the words of the confirmation (#1).
        Assert.Contains(api.Turns[0], d => d.DataType == "OSD-BVO-V1.5");
        Assert.Contains(api.Turns[0], d => d.DataType == "OSD-BSO-V1.5");
        Assert.Contains(api.Turns[0], d => d.DataType == "OSD-BTO-V1.5" && d.PortNumber == 2 && d.Json.Contains("Ada"));
        Assert.Contains(api.Turns[0], d => d.DataType == "OSD-BTO-V1.5" && d.PortNumber == 1 && d.Json.Contains("Thank you, Ada."));
        Assert.True(why.Length > 0);
    }
}
