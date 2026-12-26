using System.Text.Json.Nodes;
using Mpai.Mmm;
using Mpai.Mmm.Server;
using Xunit;

namespace Mpai.Aif.Tests;

// "ENTERTAIN THE VISITOR WHILE I AM GETTING THERE" (2026-12-26): a Goal can ask for words to be said and for a conversation, until an Event.
public sealed class ConversationGoalTests
{
    [Fact]
    public void AConversationUntilAnEventIsAGoal()
    {
        var goal = (JsonObject)JsonNode.Parse("""
        { "Header": "MMC-GOA-V2.5", "MInstance": "MI1", "UEnvironment": "UE1", "GoalID": "goa-1", "SessionID": "s-1",
          "GoalTime": { "Header": "OSD-STM-V1.5", "SimpleTimeID": "t-1", "SimpleTimeData": [ { "FlagsByte": 1, "StartTime": 1, "EndTime": 1, "AccuracyPlusMinus": 0 } ] }, "Provenance": { "Source": "human_command" },
          "Objectives": [
            { "ObjectiveID": "O1", "Says": { "Words": "Hello.", "To": { "Label": "Visitor" } } },
            { "ObjectiveID": "O2", "After": [ "O1" ], "Converses": { "With": { "Label": "Visitor" } },
              "Until": { "Header": "MMM-BEV-V3.0", "BasicEventID": "arrived",
                         "APA1": { "Kind": "Either", "Action": "MM-Animate", "Item": { "Type": "https://ontologies.mpai.community/MMM4/V3.0/mmm#Persona" } } } } ] }
        """)!;
        var said = new Schemas(Repository.Schemas).Check(goal);
        if (said is not null) throw new Xunit.Sdk.XunitException(said);
    }
}
