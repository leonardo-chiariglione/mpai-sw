using System.Text.Json.Nodes;

using Mpai.Abv.Server;

namespace Mpai.Aif.Tests;

// THE CONFERENCE SERVER OF THE AVATAR-BASED VIDEOCONFERENCE RUNS ITS AIMs AS MODULES (MPAI-AIF V3.0, audit item 3): the Avatar Videoconference Server is one Module of Portable
// Avatar Demultiplexing and Multiplexing, run by a Controller of its own; each participant has a Module of Portable Avatar Multiplexing (its Transmitter) and a Videoconference Client
// Receiver. The program of the server only gives them data at their Ports and takes what they give out.
public class AbvServerTests
{
    private static Meeting Open() => new(Repository.Root,
        [new Meeting.AvatarInfo("Persona1", "/avatars/Persona1.glb", "one"), new Meeting.AvatarInfo("Persona2", "/avatars/Persona2.glb", "two")],
        new Whisper(Repository.Root));

    [Fact]
    public void ParticipantsSitAtTheTableAndSeeEachOther()
    {
        using var meeting = Open();
        var (anna, e1) = meeting.Join("anna", "Persona1", null!);
        var (bruno, e2) = meeting.Join("bruno", "Persona2", null!);
        Assert.Null(e1); Assert.Null(e2);
        var seen = meeting.SceneFor(bruno!)["seats"]!.AsArray().Select(s => (string)s!["id"]!).ToList();
        Assert.Contains("anna", seen); Assert.Contains("bruno", seen); Assert.Contains(Meeting.SecretaryId, seen);
        var annaSeat = meeting.SceneFor(bruno!)["seats"]!.AsArray().First(s => (string)s!["id"]! == "anna")!;
        Assert.Equal("Persona1", (string)annaSeat["avatar"]!);
        Assert.NotEqual(0.0, Math.Abs((double)annaSeat["x"]!) + Math.Abs((double)annaSeat["y"]!));        // she is seated: she has a place in the room
        meeting.Leave(anna!); meeting.Leave(bruno!);
    }

    [Fact]
    public async Task AParticipantWhoSpeaksIsSeenSpeaking()
    {
        using var meeting = Open();
        var (anna, _) = meeting.Join("anna", "Persona1", null!);
        var (bruno, _) = meeting.Join("bruno", "Persona2", null!);
        anna!.LastRelayed = Environment.TickCount64;
        await meeting.Tick();
        var speaking = meeting.SceneFor(bruno!)["seats"]!.AsArray().First(s => (string)s!["id"]! == "anna")!["speaking"]!.GetValue<bool>();
        Assert.True(speaking);
        meeting.Leave(anna); meeting.Leave(bruno!);
    }

    [Fact]
    public void AnInvalidNameOrAvatarIsRefusedBeforeItReachesAModule()
    {
        using var meeting = Open();
        Assert.NotNull(meeting.Join("", "Persona1", null!).Error);
        Assert.NotNull(meeting.Join("anna<script>", "Persona1", null!).Error);
        Assert.NotNull(meeting.Join("anna", "NoSuchAvatar", null!).Error);
        Assert.NotNull(meeting.Join(Meeting.SecretaryId, "Persona1", null!).Error);
    }
}
