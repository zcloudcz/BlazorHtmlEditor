using BlazorHtmlEditor.Internal;

namespace BlazorHtmlEditor.Tests;

public class DocumentFormatTests
{
    [Theory]
    [InlineData("a\nb\n", false, "\n", false)]
    [InlineData("a\r\nb\r\n", false, "\r\n", false)]
    [InlineData("﻿a\r\nb", true, "\r\n", false)]
    [InlineData("", false, "\n", false)]
    [InlineData("a\r\nb\r\nc\n", false, "\r\n", true)]
    [InlineData("a\nb\nc\r\n", false, "\n", true)]
    [InlineData("a\rb", false, "\n", true)]
    public void F1_4_detects_bom_dominant_eol_and_mixed(string text, bool bom, string eol, bool mixed)
    {
        var f = DocumentFormat.Analyze(text);

        f.Bom.ShouldBe(bom);
        f.Eol.ShouldBe(eol);
        f.Mixed.ShouldBe(mixed);
    }

    [Theory]
    [InlineData("<p>\n  a \t</p>\n")]
    [InlineData("<p>\r\n  a&nbsp;😀</p>\r\n")]
    [InlineData("﻿<!--[if mso]><table style=\"x\"><tr><td>\r\n</td></tr></table><![endif]-->")]
    [InlineData("﻿no newline")]
    public void F1_14_textarea_round_trip_is_ordinally_identical(string text)
    {
        var f = DocumentFormat.Analyze(text);

        f.Restore(DocumentFormat.ToTextarea(text)).ShouldBe(text);
    }
}
