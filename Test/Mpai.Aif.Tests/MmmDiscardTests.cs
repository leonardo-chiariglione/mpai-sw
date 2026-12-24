using System.Text.Json.Nodes;
using Mpai.Mmm;
using Mpai.Mmm.Client;

namespace Mpai.Aif.Tests;

// WHAT IS STORED IS DISCARDED IN ITS TIME (2026-12-25): a Message ten minutes after it is read, one day at most; the log of the actions one day.
[Trait("Group", "Fast")]
[Trait("Blocks", "Yes")]
[Collection("MmmMeeting")]
public class MmmDiscardTests
{
    private static (MInstance M, Action<TimeSpan> Later) Start()
    {
        var m = new MInstance(Repository.Schemas);
        var now = DateTimeOffset.UtcNow;
        m.Clock = () => now;
        m.AddUser("Anna", "human-a");
        m.AddUser("Bruno", "human-b");
        return (m, by => now += by);
    }

    private static void Send(MInstance m, string id)
    {
        var rq = Uc2.C(id, to: "Bruno", with: Uc2.Message(id, "hello"));
        var state = m.SaveState();                                    // the Message as the M-Instance keeps it
        ((JsonArray)state["Items"]!).Add(new JsonObject { ["ID"] = id, ["DataType"] = "MMM-MSG-V3.0", ["Holder"] = "Anna", ["Created"] = m.Clock().ToUnixTimeMilliseconds() });
        ((JsonObject)state["Inboxes"]!)["Bruno"] = new JsonArray(m.Inbox("Bruno").Append(id).Select(i => (JsonNode)i).ToArray());
        m.RestoreState(state);
    }

    [Fact]
    public void AMessageGoesTenMinutesAfterItIsRead()
    {
        var (m, later) = Start();
        Send(m, "Msg-1");
        m.NoteRead("Bruno", "Msg-1");
        later(TimeSpan.FromMinutes(9)); m.Discard();
        Assert.NotNull(m.Get("Msg-1"));
        later(TimeSpan.FromMinutes(2)); m.Discard();
        Assert.Null(m.Get("Msg-1"));
        Assert.DoesNotContain("Msg-1", m.Inbox("Bruno"));
    }

    [Fact]
    public void AMessageNeverReadGoesAfterADay_AndOnlyTheRecipientReadingCounts()
    {
        var (m, later) = Start();
        Send(m, "Msg-2");
        m.NoteRead("Anna", "Msg-2");                                   // the sender reading it does not count
        later(TimeSpan.FromHours(23)); m.Discard();
        Assert.NotNull(m.Get("Msg-2"));
        later(TimeSpan.FromHours(2)); m.Discard();
        Assert.Null(m.Get("Msg-2"));
    }
}
