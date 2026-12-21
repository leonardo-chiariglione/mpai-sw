using Mpai.Wdl;

namespace Mpai.Aif.Tests;

// A LINE THAT BEGINS NO STEP (N-92, 2026-12-21; the AIF V3.0 audit, WDL): it continues the line before only inside an open value or an open text, or as the
// 'or' of an acquisition; anywhere else it is a syntax error, where it was joined to the step above and changed it.
public class WdlContinuationTests
{
    private const string Head = "workflow W over 1TST-RTE-V1.0-I01\n\non Start:\n    ask Controller to start\n";

    [Fact]
    public void ALineThatBeginsNoStepAfterAFinishedLineIsAnError()
    {
        var e = Assert.Throws<WorkflowReader.WorkflowSyntaxError>(() => new WorkflowReader().Read(Head + "    prompt \"Hello.\"\n    promt \"Goodbye.\"\n"));
        Assert.Contains("begins no step", e.Message);
        Assert.Throws<WorkflowReader.WorkflowSyntaxError>(() => new WorkflowReader().Read(Head + "    wait 1s\n    or wait 2s\n"));
    }

    [Fact]
    public void AnOpenTextAnOpenValueAndTheOrOfAnAcquisitionContinue()
    {
        var w = new WorkflowReader().Read(Head + """
                prompt "A long prompt
                    over two lines."
                acquire Words (OSD-BTO-V1.5) = {
                    "BasicTextObjectID": "a" }
                    or Words (OSD-BTO-V1.5) = { "BasicTextObjectID": "b" }
            """);
        Assert.Contains(w.OnStart, s => s.Text is { } text && text.Contains("over two lines."));
    }
}
