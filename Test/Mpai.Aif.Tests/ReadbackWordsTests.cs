namespace Mpai.Aif.Tests;

// THE READ-BACK IS IN WORDS (2026-12-17): the steps of a Workflow are said as what the A-User will do, not as lines of the Workflow Description Language.
public class ReadbackWordsTests
{
    [Theory]
    [InlineData("perform (MMM-PAT-V3.0) Property Change Nil \"Apt-FrontDoor\" With \"OpenState=Open\"", "open the front door")]
    [InlineData("perform (MMM-PAT-V3.0) Property Change Nil \"Apt-FrontDoor\" With \"OpenState=Closed\"", "close the front door")]
    [InlineData("perform (MMM-PAT-V3.0) MM-Animate At \"Apt-Hall-Doorstep\"", "go to the doorstep of the hall")]
    [InlineData("perform (MMM-PAT-V3.0) MM-Add Nil \"Bell\" At \"Apt-Hall\"", "ring the bell")]
    [InlineData("perform (MMM-PAT-V3.0) MM-Send Nil \"Hello.\" To \"Pete\"", "say \"Hello.\" to Pete")]
    [InlineData("offer Bell", "wait for the bell")]
    [InlineData("offer Opened", "wait for the door to open")]
    public void AStepIsSaidInWords(string line, string words) => Assert.Equal(words, Mpai.Mmc.Rba.ReadbackAim.Describe(line));
}
