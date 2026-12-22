using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Mpai.Pgm;

namespace Mpai.Aif.Tests;

// AN ORDER THROUGH THE AUTONOMOUS USER: the sentence of the H-User enters at the Module's boundary (Text Descriptors Object 1, with the Source ID), Translation makes the Goal, Planning the
// Workflow from the State State Generation holds, Read-back & Acceptance says it back, the H-User's yes (Text Descriptors Object 2) accepts it and Execution starts, the Harmoniser lets the
// first Process Action through to the boundary. The AIMs run on their L3s with the Topology of the Module's L3; the Data is checked against its schemas at every Port.
public class OrderThroughAtuTests
{
    private const string Mmm = "https://ontologies.mpai.community/MMM4/V3.0/mmm#";

    private sealed class Labeller : ILanguageModel
    {
        public Task<string> AnswerAsync(string system, string user, JsonObject schema)
        {
            var answer = new JsonObject();
            foreach (Match m in Regex.Matches(user, @"^(part\d+): (.*)$", RegexOptions.Multiline))
            {
                var text = m.Groups[2].Value.ToLowerInvariant();
                answer[m.Groups[1].Value] = text.Contains("when") ? "wait_for_bell" : text.Contains("open") ? "open_door" : text.Contains("ring") ? "ring_bell" : text.Contains("out") ? "stand_outside" : "other";
            }
            return Task.FromResult(answer.ToJsonString());
        }
    }

    private static JsonObject Tdo(string text) => new()
    {
        ["Header"] = "MMC-TDO-V2.5", ["TextDescriptorsObjectID"] = "t-" + Guid.NewGuid().ToString("N")[..6], ["MInstanceID"] = "mi", ["UEnvironmentID"] = "ue",
        ["TextDescriptorsData"] = new JsonArray(new JsonObject { ["Data"] = text })
    };

    private static JsonObject Relation(string s, string r, string o) => new() { ["Relation"] = new JsonObject { ["Subject"] = s, ["Relation"] = r, ["Object"] = o } };

    private static JsonObject Home() => new()
    {
        ["Header"] = "MMC-STT-V2.5", ["MInstance"] = "mi", ["UEnvironment"] = "ue", ["SessionID"] = "s1", ["StateID"] = "state0",
        ["Relations"] = new JsonArray(Relation("Leo", Mmm + "at", "Apt-Hall"), Relation("Leo", Mmm + "serves", "Pete"), Relation("Apt-FrontDoor", Mmm + "leadsInto", "Apt-Hall"), Relation("Apt-FrontDoor", Mmm + "leadsOutTo", "Apt-Hall-Doorstep"))
    };

    private static async Task<PgmRig> SaidBack(string order = "step outside and ring the bell")
    {
        var rig = new PgmRig(new Labeller());
        ((StgAim)rig.Aims["1PGM-STG-V1.0-I01"]).Initial = Home();
        rig.Write("PGM-HCM-V1.0", PgmRig.HumanCommand());   // the Context is asked for and State Generation gets it
        await rig.RunAsync();
        rig.Write("string", JsonValue.Create("pete")!);
        rig.Write("MMC-TDO-V2.5", Tdo(order), 1);
        await rig.RunAsync();
        return rig;
    }

    [Fact]
    public async Task TheOrderIsSaidBackToTheHUser()
    {
        var rig = await SaidBack();
        var rba = (Mpai.Mmc.Rba.ReadbackAim)rig.Aims["1MMC-RBA-V2.5-I01"];
        // the Goal carries the read-back in the language of the order (2026-12-17): in English it ends with the question of the vocabulary, "Shall I?"
        Assert.EndsWith("Shall I?", rba.Said.Trim());
        Assert.True(rba.Waiting);
        // the words of the read-back reach A-User Formation, which forms them into a Portable Avatar (speech) at the boundary
        Assert.NotEmpty(rig.At("PAF-PAV-V1.6"));
        Assert.Contains(rig.Seen, s => s.Aim == "1MMC-RBA-V2.5-I01" && s.Direction == "Output" && s.DataType == "MMM-ACT-V3.0" && s.Verdict == "valid");
        Assert.Contains(rig.Seen, s => s.Aim == "1MMC-PLN-V2.5-I01" && s.Direction == "Output" && s.DataType == "MMC-WKF-V2.5" && s.Verdict == "valid");
        Assert.DoesNotContain(rig.Seen, s => s.Verdict != "valid" && s.Direction != "");
    }

    [Fact]
    public async Task AYesAcceptsItAndExecutionRunsEveryStepAsTheMInstanceAnswers()
    {
        var rig = await SaidBack("step outside");
        rig.AnswerProcessActions = true;
        rig.Write("MMC-TDO-V2.5", Tdo("yes"), 1);
        await rig.RunAsync();
        Assert.Contains(rig.Seen, s => s.Aim == "1MMC-RBA-V2.5-I01" && s.Direction == "Output" && s.DataType == "MMC-WKF-V2.5");
        // the door opens, the Persona goes out, the door closes behind it: each step is taken when the M-Instance has answered the one before
        var kinds = rig.At("MMM-PAC-V3.0").OfType<JsonObject>().Select(p => (string?)p["DescrMetadata"]).ToList();
        Assert.Equal(new[] { "Property Change", "MM-Animate", "Property Change" }, kinds);
        var exe = (ExeAim)rig.Aims["1PGM-EXE-V1.0-I01"];
        Assert.True(exe.Ended);
        Assert.False(exe.Failed);
        Assert.Equal(new[] { "MM-Animate" }, rig.At("MMM-ACT-V3.0").OfType<JsonObject>().Select(a => (string?)a["Action"]).ToArray());
        Assert.DoesNotContain(rig.Seen, s => s.Verdict != "valid" && s.Direction != "");
    }

    // EVERY SENTENCE GOES TO TRANSLATION (2026-12-21): the yes to a read-back is given to Translation like any sentence; it knows that a read-back is waiting and gives the yes to Read-back & Acceptance
    // as the Answer. With nothing waiting a yes is no Answer: Read-back & Acceptance does not see it.
    [Fact]
    public async Task TranslationGivesTheYesToReadbackOnlyWhileAReadbackWaits()
    {
        var rig = new PgmRig(new Labeller());
        ((StgAim)rig.Aims["1PGM-STG-V1.0-I01"]).Initial = Home();
        rig.Write("PGM-HCM-V1.0", PgmRig.HumanCommand());
        await rig.RunAsync();
        var trl = (Mpai.Mmc.Trl.TranslationAim)rig.Aims["1MMC-TRL-V2.5-I01"];
        var rba = (Mpai.Mmc.Rba.ReadbackAim)rig.Aims["1MMC-RBA-V2.5-I01"];
        Assert.False(trl.ReadbackWaiting);
        rig.Write("MMC-TDO-V2.5", Tdo("yes"), 1);                // nothing was said back: no Answer
        await rig.RunAsync();
        Assert.True(!rig.Seen.Any(s => s.Aim == "1MMC-RBA-V2.5-I01" && s.Direction == "Input" && s.DataType == "MMC-TDO-V2.5"), string.Join(" ; ", rig.Seen.Where(s => s.Aim == "1MMC-RBA-V2.5-I01" || s.DataType == "MMC-TDO-V2.5").Select(s => $"{s.Aim} {s.Direction} {s.DataType} {s.Verdict}")));

        var said = await SaidBack();
        trl = (Mpai.Mmc.Trl.TranslationAim)said.Aims["1MMC-TRL-V2.5-I01"];
        rba = (Mpai.Mmc.Rba.ReadbackAim)said.Aims["1MMC-RBA-V2.5-I01"];
        Assert.True(trl.ReadbackWaiting);                        // the words of Read-back & Acceptance reached Translation
        Assert.True(rba.Waiting);
        said.Write("MMC-TDO-V2.5", Tdo("yes"), 1);
        await said.RunAsync();
        Assert.False(rba.Waiting);                               // Translation gave the yes to Read-back & Acceptance
        Assert.False(trl.ReadbackWaiting);
    }

    // "When the bell rings, open the door": Execution waits for the Event of the bell, and only then opens the door.
    [Fact]
    public async Task AnOrderWithAConditionWaitsForItsEvent()
    {
        var rig = await SaidBack("when the bell rings, open the door");
        rig.AnswerProcessActions = true;
        rig.Write("MMC-TDO-V2.5", Tdo("yes"), 1);
        await rig.RunAsync();
        Assert.Empty(rig.At("MMM-PAC-V3.0"));
        rig.Write("MMM-EVT-V3.0", new JsonObject { ["Header"] = "MMM-EVT-V3.0", ["MInstanceID"] = "mi", ["EventID"] = "e1", ["DescrMetadata"] = "The Doorbell rang" });
        await rig.RunAsync();
        Assert.Equal(new[] { "Property Change" }, rig.At("MMM-PAC-V3.0").OfType<JsonObject>().Select(p => (string?)p["DescrMetadata"]).ToArray());
    }

    // The same order, the bell heard as a sound: Context Description gives the Context Descriptors that name it, and Execution's wait ends.
    [Fact]
    public async Task TheSoundOfTheBellEndsTheWait()
    {
        var rig = await SaidBack("when the bell rings, open the door");
        rig.AnswerProcessActions = true;
        rig.Write("MMC-TDO-V2.5", Tdo("yes"), 1);
        await rig.RunAsync();
        Assert.Empty(rig.At("MMM-PAC-V3.0"));
        rig.Write("OSD-BAO-V1.5", new JsonObject { ["Header"] = "OSD-BAO-V1.5", ["BasicAudioObjectID"] = "bell-1",
            ["BasicAudioObjectData"] = new JsonArray(new JsonObject { ["Data"] = Convert.ToBase64String(Mpai.Mmm.Server.DoorUseCase.Bell()) }) });
        await rig.RunAsync();
        Assert.Equal(new[] { "Property Change" }, rig.At("MMM-PAC-V3.0").OfType<JsonObject>().Select(p => (string?)p["DescrMetadata"]).ToArray());
        // a knock is not the bell: another order, the same wait, the knock heard
        var other = await SaidBack("when the bell rings, open the door");
        other.AnswerProcessActions = true;
        other.Write("MMC-TDO-V2.5", Tdo("yes"), 1);
        await other.RunAsync();
        other.Write("OSD-BAO-V1.5", new JsonObject { ["Header"] = "OSD-BAO-V1.5", ["BasicAudioObjectID"] = "knock-1",
            ["BasicAudioObjectData"] = new JsonArray(new JsonObject { ["Data"] = Convert.ToBase64String(Mpai.Mmm.Server.DoorUseCase.Knock()) }) });
        await other.RunAsync();
        Assert.Empty(other.At("MMM-PAC-V3.0"));
    }
}
