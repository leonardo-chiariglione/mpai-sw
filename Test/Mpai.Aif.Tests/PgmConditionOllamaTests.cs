using System.Text.Json.Nodes;

using Mpai.Pgm;

namespace Mpai.Aif.Tests;

// The door use case of PgmConditionTests with the language model of the reference software (Ollama; PGM_LLM_MODEL, default llama3.2:3b): the command, the bell, the walk, the
// door, the greeting. It records what the model answered at each step.
[Trait("Group", "Models")]
public class PgmConditionOllamaTests
{
    [SkippableFact]
    public async Task TheDoorOpensWhenTheBellRingsWithOllama()
    {
        var model = new OllamaModel(Environment.GetEnvironmentVariable("PGM_LLM_MODEL") is { Length: > 0 } m ? m : "llama3.2:3b");
        try { await model.AnswerAsync("Answer in JSON.", "ping", new JsonObject { ["type"] = "object" }); }
        catch (Exception e) { Skip.If(true, "Ollama is not available: " + e.Message); }
        var rig = new PgmRig(model, settings: new Dictionary<string, string>
        {
            [DacAim.KnowledgeSetting] = Mpai.Mmm.Server.DoorUseCase.DoorKnowledge, [BknAim.PersonaSetting] = "HostPersona"
        });
        rig.AnswerProcessActions = true;
        var auc = (AucAim)rig.Aims["1PGM-AUC-V1.0-I01"];
        rig.Write("PGM-HCM-V1.0", PgmRig.HumanCommand());
        rig.Write("OSD-BTO-V1.5", PgmAim.Text("Open the door if a bell rings and greet whoever is at the door."));
        await rig.RunAsync();
        Assert.True(auc.PendingGoal is not null, "no pending goal; the Final Response was: " + rig.Latest.GetValueOrDefault("PGM-FRS-V1.0"));
        rig.Write("OSD-BAO-V1.5", new JsonObject
        {
            ["Header"] = "OSD-BAO-V1.5", ["BasicAudioObjectID"] = "bell-1",
            ["BasicAudioObjectData"] = new JsonArray(new JsonObject { ["Data"] = Convert.ToBase64String(Mpai.Mmm.Server.DoorUseCase.Bell()) })
        });
        await rig.RunAsync();
        File.WriteAllText(Path.Combine(Path.GetTempPath(), "pgm-door-final.json"), rig.Latest.GetValueOrDefault("PGM-FRS-V1.0") ?? "");
        Assert.Equal(["MM-Animate", "MM-Animate", "Property Change", "MM-Animate"], auc.Requested);
        Assert.NotNull(rig.At("PAF-PAV-V1.6").Last()["SPOOrSPOID"]);
    }

    // N-56: the Process Actions the Rights of the Host allow (DoorRights.json), with the model: a command, then its event; what A-User Control requested of the M-Instance.
    private static async Task<(AucAim Auc, PgmRig Rig)> RunAsync(string command, byte[] sound)
    {
        var model = new OllamaModel(Environment.GetEnvironmentVariable("PGM_LLM_MODEL") is { Length: > 0 } m ? m : "llama3.2:3b");
        try { await model.AnswerAsync("Answer in JSON.", "ping", new JsonObject { ["type"] = "object" }); }
        catch (Exception e) { Skip.If(true, "Ollama is not available: " + e.Message); }
        var rig = new PgmRig(model, settings: new Dictionary<string, string>
        {
            [DacAim.KnowledgeSetting] = Mpai.Mmm.Server.DoorUseCase.DoorKnowledge, [BknAim.PersonaSetting] = "HostPersona", [AucAim.RightsSetting] = Mpai.Mmm.Server.DoorUseCase.DoorRights
        });
        rig.AnswerProcessActions = true;
        var auc = (AucAim)rig.Aims["1PGM-AUC-V1.0-I01"];
        rig.Write("PGM-HCM-V1.0", PgmRig.HumanCommand());
        rig.Write("OSD-BTO-V1.5", PgmAim.Text(command));
        await rig.RunAsync();
        Assert.NotNull(auc.PendingGoal);
        Assert.DoesNotContain(auc.Requested, r => r is "MM-Add" or "MU-Actuate" or "Property Change");
        rig.Write("OSD-BAO-V1.5", new JsonObject
        {
            ["Header"] = "OSD-BAO-V1.5", ["BasicAudioObjectID"] = "sound-1",
            ["BasicAudioObjectData"] = new JsonArray(new JsonObject { ["Data"] = Convert.ToBase64String(sound) })
        });
        await rig.RunAsync();
        File.AppendAllText(Path.Combine(Path.GetTempPath(), "pgm-n56-ollama.txt"), $"{command}\n  requested: {string.Join(", ", auc.Requested)}\n  final: {rig.Latest.GetValueOrDefault("PGM-FRS-V1.0")}\n");
        return (auc, rig);
    }

    [SkippableFact]
    public async Task WhenTheBellRingsPlayMusicAndTellMeWhoItIsWithOllama()
    {
        var (auc, rig) = await RunAsync("When the bell rings, play some music and tell me who it is.", Mpai.Mmm.Server.DoorUseCase.Bell());
        Assert.Contains("MM-Add", auc.Requested);
        Assert.Contains("MU-Actuate", auc.Requested);
        Assert.DoesNotContain("Property Change", auc.Requested);   // only what the command asks
        var add = rig.At("MMM-PAC-V2.2").First(p => (string?)p["DescrMetadata"] == "MM-Add");
        Assert.Contains(add["RQ-Complements"]!.AsArray(), c => (string?)c?["NilItem"] == "Music");
    }

    [SkippableFact]
    public async Task WhenSomebodyKnocksOpenTheDoorAndPlayMusicWithOllama()
    {
        var (auc, _) = await RunAsync("When somebody knocks, open the door and play music.", Mpai.Mmm.Server.DoorUseCase.Knock());
        Assert.Contains("Property Change", auc.Requested);
        Assert.Contains("MM-Add", auc.Requested);
        Assert.DoesNotContain("MU-Actuate", auc.Requested);        // only what the command asks
    }
}
