using Mpai.Aif.Api;
using Mpai.Core;

namespace Mpai.Aif.Tests;

// THE WORKFLOW OF HUMAN-CAV INTERACTION (Apps/CAV/HCI/CAV-HCI.orch), executed by the interpreter of the User Agent as the HCI window does
// since 2026-12-07 (night request N-80: until then the window drove the Controller itself and the .orch was never run). Simulated devices
// (cabin audio, face, LiDAR, the Start/Continue button, the screen, the identity and the avatar) and a Controller API that answers from a
// script. Three paths: yes, recognised, a conversation with a pause; no; yes, but nobody recognised (the coarse "person" identifier).
[Trait("Group", "Fast")]
public class HciWorkflowTests
{
    private static Mpai.Wdl.Workflow Load() =>
        new Mpai.Wdl.WorkflowReader().Read(File.ReadAllText(Path.Combine(Repository.Root, "Apps", "CAV", "HCI", "CAV-HCI.orch")));

    private static string Text(string words) => MpaiJson.ToJson(BasicTextObject.FromText(words));
    private static string Id(string label) => "{\"InstanceIdentifierData\":[{\"InstanceLabel\":\"" + label + "\",\"LabelConfidenceLevel\":0.9}]}";

    // What the Module gives in each turn: the passenger's identity, the words recognised and the machine's Portable Avatar.
    private static IEnumerable<ControllerApi.Datum> Turn(string label, string said, string reply) => new[]
    {
        new ControllerApi.Datum("OSD-IID-V1.5", 1, Id(label)),
        new ControllerApi.Datum("OSD-BTO-V1.5", 2, Text(said)),
        new ControllerApi.Datum("PAF-PAV-V1.6", 1, AppWorkflow.PortableAvatar(reply))
    };

    private static (Mpai.Ua.DeviceRegistry Devices, CancellationTokenSource Stop) Devices(List<string> log, int stopAtAudio)
    {
        var stop = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        int audio = 0;
        var devices = new Mpai.Ua.DeviceRegistry()
            .RegisterAcquire("OSD-BAO-V1.5", (viaVad, _) =>
            {
                lock (log) { audio++; log.Add("audio" + (viaVad ? " via VAD" : "")); }
                if (audio == stopAtAudio) stop.Cancel();   // the person closes the window while she listens
                return Task.FromResult<string?>("{\"Header\":\"OSD-BAO-V1.5\"}");
            })
            .RegisterAcquire("OSD-BVO-V1.5", (_, _) => { lock (log) log.Add("face"); return Task.FromResult<string?>("{\"Header\":\"OSD-BVO-V1.5\"}"); })
            .RegisterAcquire("OSD-BLO-V1.5", (_, _) => Task.FromResult<string?>("{\"Header\":\"OSD-BLO-V1.5\"}"))
            .RegisterAcquire("OSD-B3O-V1.5", (_, _) => Task.FromResult<string?>(AvatarUtterance.AvatarDatum("cav-avatar.glb")))
            .RegisterPresent("screen", data => { if (data.TryGetValue("Prompt", out var p)) lock (log) log.Add("prompt: " + p); return Task.CompletedTask; })
            .RegisterPresent("identity", data => { if (data.ContainsKey("OSD-IID-V1.5")) lock (log) log.Add("identity"); return Task.CompletedTask; })
            .RegisterPresent("avatar", data => { if (data.TryGetValue("PAF-PAV-V1.6", out var pav)) lock (log) { var words = System.Text.Json.Nodes.JsonNode.Parse(pav)?["TextObject"]?["Data"]?.GetValue<string>() ?? ""; log.Add(words.StartsWith("said: ") ? "prompt: " + words[6..] : "avatar: " + words); } return Task.CompletedTask; });
        devices.Await = word => { lock (log) log.Add("button: " + word); return Task.CompletedTask; };
        return (devices, stop);
    }

    // What she says herself is said by the Module (the step `say`): one exchange, logged as "say", before it is presented.
    private static IEnumerable<string> Says(IEnumerable<string> expected) => expected.SelectMany(x => x.StartsWith("prompt:") ? new[] { "say", x } : new[] { x });

    private static readonly string[] Ride =
    {
        "button: Start", "start 1CAV-HCI-V2.0-I01",
        "prompt: Welcome to the M P A I Human C A V Interaction service.",
        "prompt: Do you want a ride on the M P A I Connected Autonomous Vehicle? Look at the camera and answer yes or no.",
        "audio via VAD", "face", "advance 1CAV-HCI-V2.0-I01"
    };
    private static readonly string[] Identify =
        { "prompt: Look at the camera and speak your passphrase.", "audio via VAD", "face", "advance 1CAV-HCI-V2.0-I01" };
    private static readonly string[] Listen = { "audio via VAD", "face", "advance 1CAV-HCI-V2.0-I01" };

    [Fact]
    public async Task YesRecognisedConversationPauseAndContinue()
    {
        var log = new List<string>();
        var api = new ScriptedController(log, (turn, _) => turn switch
        {
            1 => Turn("person", "Yes, please.", "-"),
            2 => Turn("Leonardo", "my passphrase", "-"),
            3 => Turn("Leonardo", "How long is the trip?", "About ten minutes."),
            4 => Turn("Leonardo", "Stop for now.", "-"),
            _ => Turn("Leonardo", "Is it raining?", "No, it is sunny.")
        });
        api.SayPort = 1; var (devices, stop) = Devices(log, stopAtAudio: 6);
        var why = await AppWorkflow.RunAsync(Load(), api, devices, stop.Token);

        var expected = Ride.Concat(Identify).Concat(new[]
        {
            "identity",
            "prompt: Welcome Leonardo. While we have a comfortable travel, let us have a conversation. Say stop when you want to pause it."
        }).Concat(Listen).Concat(new[] { "avatar: About ten minutes." })
          .Concat(Listen).Concat(new[]
        {
            "prompt: Conversation paused. Press Continue when you want to go on.", "button: Continue",
            "prompt: Let us continue our conversation."
        }).Concat(Listen).Concat(new[] { "avatar: No, it is sunny." })
          .Concat(new[] { "audio via VAD", "stop 1CAV-HCI-V2.0-I01" });
        Assert.True(Says(expected).SequenceEqual(log), "got: " + string.Join(" | ", log) + "\ninterpreter: " + why);

        // Each turn offers the audio scene, the face, the LiDAR and the Avatar Model, in ONE exchange (three 'ask' lines were three).
        Assert.Equal(5, api.Turns.Count);
        foreach (var offered in api.Turns)
            Assert.Equal(new[] { "OSD-B3O-V1.5", "OSD-BAO-V1.5", "OSD-BLO-V1.5", "OSD-BVO-V1.5" }, offered.Select(d => d.DataType).OrderBy(t => t, StringComparer.Ordinal));
    }

    [Fact]
    public async Task NoEndsTheRide()
    {
        var log = new List<string>();
        var api = new ScriptedController(log, (_, _) => Turn("person", "No, thank you.", "-"));
        api.SayPort = 1; var (devices, stop) = Devices(log, stopAtAudio: 99);
        var why = await AppWorkflow.RunAsync(Load(), api, devices, stop.Token);
        var expected = Ride.Concat(new[] { "prompt: Maybe on another occasion.", "stop 1CAV-HCI-V2.0-I01" });
        Assert.True(Says(expected).SequenceEqual(log), "got: " + string.Join(" | ", log) + "\ninterpreter: " + why);
    }

    [Fact]
    public async Task NobodyRecognisedIsNotEligible()
    {
        var log = new List<string>();
        var api = new ScriptedController(log, (turn, _) => Turn("person", turn == 1 ? "yes" : "my passphrase", "-"));
        api.SayPort = 1; var (devices, stop) = Devices(log, stopAtAudio: 99);
        var why = await AppWorkflow.RunAsync(Load(), api, devices, stop.Token);
        var expected = Ride.Concat(Identify).Concat(new[] { "prompt: I am sorry, you are not eligible to run the M P A I C A V.", "stop 1CAV-HCI-V2.0-I01" });
        Assert.True(Says(expected).SequenceEqual(log), "got: " + string.Join(" | ", log) + "\ninterpreter: " + why);
    }
}
