using System.Text;

namespace BlazorHtmlEditor.Internal;

internal readonly record struct DocumentFormat(bool Bom, string Eol, bool Mixed)
{
    public const char ByteOrderMark = '﻿';

    public static DocumentFormat Analyze(string text)
    {
        var bom = text.Length > 0 && text[0] == ByteOrderMark;
        var start = bom ? 1 : 0;
        int crlf = 0, lf = 0, cr = 0;
        for (var i = start; i < text.Length; i++)
        {
            var c = text[i];
            if (c == '\r')
            {
                if (i + 1 < text.Length && text[i + 1] == '\n')
                {
                    crlf++;
                    i++;
                }
                else
                {
                    cr++;
                }
            }
            else if (c == '\n')
            {
                lf++;
            }
        }

        var kinds = (crlf > 0 ? 1 : 0) + (lf > 0 ? 1 : 0) + (cr > 0 ? 1 : 0);
        return new DocumentFormat(bom, crlf > lf ? "\r\n" : "\n", kinds > 1 || cr > 0);
    }

    public string EolName => Eol == "\r\n" ? "CRLF" : "LF";

    public static string ToTextarea(string text)
    {
        var body = text.Length > 0 && text[0] == ByteOrderMark ? text[1..] : text;
        return NormalizeToLf(body);
    }

    public string Restore(string textareaValue)
    {
        var lf = NormalizeToLf(textareaValue);
        var body = Eol == "\r\n" ? lf.Replace("\n", "\r\n", StringComparison.Ordinal) : lf;
        return Bom ? ByteOrderMark + body : body;
    }

    private static string NormalizeToLf(string text)
    {
        if (text.IndexOf('\r') < 0)
        {
            return text;
        }

        var sb = new StringBuilder(text.Length);
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (c == '\r')
            {
                sb.Append('\n');
                if (i + 1 < text.Length && text[i + 1] == '\n')
                {
                    i++;
                }
            }
            else
            {
                sb.Append(c);
            }
        }

        return sb.ToString();
    }
}
