using System.Text.Json.Nodes;
using Mpai.Mmm.Client;

namespace Mpai.Aif.Tests;

// M3371, the ways of asking the Secretary (2026-12-26): each way of saying a request is read as that request.
[Trait("Group", "Fast")]
public class SecretaryRequestsTests
{
    [Theory]
    [InlineData("Raise my hand", "Hand", "Raise")]
    [InlineData("please put my hand up", "Hand", "Raise")]
    [InlineData("put my hand down", "Hand", "Lower")]
    [InlineData("lower my hand", "Hand", "Lower")]
    [InlineData("take down my hand", "Hand", "Lower")]
    [InlineData("lower Paul's hand", "LowerHandOf", "paul")]
    [InlineData("put Paul's hand down", "LowerHandOf", "paul")]
    [InlineData("mute me", "Microphone", "Off")]
    [InlineData("switch me off", "Microphone", "Off")]
    [InlineData("switch mike off", "Microphone", "Off")]
    [InlineData("turn off my microphone", "Microphone", "Off")]
    [InlineData("close my mike", "Microphone", "Off")]
    [InlineData("unmute me", "Microphone", "On")]
    [InlineData("switch me on", "Microphone", "On")]
    [InlineData("open my microphone", "Microphone", "On")]
    [InlineData("Secretary, mike on.", "Microphone", "On")]
    [InlineData("share my screen", "Screen", "Share")]
    [InlineData("edit the slides", "Screen", "Edit")]
    [InlineData("stop sharing", "Screen", "Stop")]
    [InlineData("answer out loud", "Answers", "Spoken")]
    [InlineData("in voice", "Answers", "Spoken")]
    [InlineData("answer in voice", "Answers", "Spoken")]
    [InlineData("answer in writing", "Answers", "Written")]
    [InlineData("hide the summary", "Display", "Hide")]
    [InlineData("stop reading", "Display", "StopReading")]
    [InlineData("exit", "View", "Exit")]
    [InlineData("leave the room", "View", "Exit")]
    [InlineData("leave my body", "View", "LeaveBody")]
    [InlineData("return to my body", "View", "ReturnBody")]
    [InlineData("go full screen", "View", "FullScreen")]
    [InlineData("leave full screen", "View", "Window")]
    public void AWayOfAskingIsRead(string words, string what, string value) => Assert.Equal(value, (string?)SecretaryRequests.Read(words)?[what]);

    [Theory]
    [InlineData("summarise the meeting", "Summary")]
    [InlineData("make a summary", "Summary")]
    [InlineData("sum up the discussion", "Summary")]
    [InlineData("close the meeting", "CloseMeeting")]
    [InlineData("thank you", "ReturnToMeeting")]
    public void AWayOfAskingIsReadAsItsRequest(string words, string what) => Assert.NotNull(SecretaryRequests.Read(words)?[what]);

    // THE SUMMARY THERE IS, asked for again (2027-01-01)
    [Theory]
    [InlineData("Secretary, read the summary to me in French", "fr", "spoken")]
    [InlineData("voice the summary in German", "de", "spoken")]
    [InlineData("write the summary in Japanese", "ja", "written")]
    [InlineData("please read me the summary", null, "spoken")]
    [InlineData("show me the summary in Italian", "it", "written")]
    [InlineData("could you translate the summary into Spanish?", "es", "written")]
    [InlineData("give me the summary in Greek, out loud", "el", "spoken")]
    [InlineData("the summary in Portuguese", "pt", "written")]
    [InlineData("read the summary in English again", "en", "spoken")]
    [InlineData("read out the summary in Klingon", "klingon", "spoken")]
    public void TheSummaryThereIsIsAskedForAgain(string words, string? language, string form) => Assert.Equal((language, form), SecretaryRequests.Again(words));

    [Theory]
    [InlineData("summarise the meeting")]
    [InlineData("make a summary")]
    [InlineData("stop the summary")]
    [InlineData("hide the summary")]
    [InlineData("give me the summary")]
    [InlineData("stop reading the summary")]
    public void OtherRequestsAboutASummaryAreNotThat(string words) => Assert.Null(SecretaryRequests.Again(words));

    [Theory]
    [InlineData("bring some coffee")]
    [InlineData("we should raise the question tomorrow")]
    public void OtherWordsAreNoRequest(string words) => Assert.Null(SecretaryRequests.Read(words));

    [Theory]
    [InlineData("let Paul share their screen", "paul", true)]
    [InlineData("allow Paul to share the screen", "paul", true)]
    [InlineData("Paul may share his screen", "paul", true)]
    [InlineData("stop Paul sharing", "paul", false)]
    [InlineData("stop Paul from sharing his screen", "paul", false)]
    public void TheChairLetsOrStopsSharing(string words, string name, bool grant) => Assert.Equal((name, grant), SecretaryRequests.Sharing(words));
}
