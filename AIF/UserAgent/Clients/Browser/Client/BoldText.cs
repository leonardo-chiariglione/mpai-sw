using Microsoft.AspNetCore.Components;

namespace Mpai.RcaWeb;

/// <summary>A line of an App's descriptor (app.json), in which **these** words are shown in bold and nothing else is markup (2026-12-19).
/// One place for every page that shows such a line: Register for access, Qualify for access, Audio Scene Management.</summary>
public static class BoldText
{
    public static RenderFragment Of(string text) => builder =>
    {
        var parts = text.Split("**");
        for (var k = 0; k < parts.Length; k++)
        {
            if (parts[k].Length == 0) continue;
            if (k % 2 == 1) { builder.OpenElement(0, "b"); builder.AddContent(1, parts[k]); builder.CloseElement(); }
            else builder.AddContent(2, parts[k]);
        }
    };
}
