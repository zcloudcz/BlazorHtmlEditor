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
}
