using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Components;

namespace Mpai.RcaWeb;

/// <summary>A line of an App's descriptor (app.json), in which **these** words are shown in bold, a web address is a link (2026-12-29) and nothing else is markup (2026-12-19).
/// One place for every page that shows such a line: Register for access, Qualify for access, Audio Scene Management.</summary>
public static class BoldText
{
    public static RenderFragment Of(string text) => builder =>
    {
        var parts = text.Split("**");
        for (var k = 0; k < parts.Length; k++)
        {
            if (parts[k].Length == 0) continue;
            if (k % 2 == 1) { builder.OpenElement(0, "b"); builder.AddContent(1, parts[k]); builder.CloseElement(); continue; }
            var pieces = Regex.Split(parts[k], @"(https?://[^\s)]*[^\s).,])");
            for (var j = 0; j < pieces.Length; j++)
            {
                if (pieces[j].Length == 0) continue;
                if (j % 2 == 0) { builder.AddContent(2, pieces[j]); continue; }
                builder.OpenElement(3, "a");
                builder.AddAttribute(4, "href", pieces[j]);
                builder.AddAttribute(5, "target", "_blank");
                builder.AddAttribute(6, "rel", "noopener");
                builder.AddContent(7, pieces[j]);
                builder.CloseElement();
            }
        }
    };
}
