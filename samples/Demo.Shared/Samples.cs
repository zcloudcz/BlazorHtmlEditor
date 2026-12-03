using BlazorHtmlEditor;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Demo.Shared;

public static class Samples
{
    public static readonly JsonSerializerOptions Json = new() { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public static IReadOnlyList<PlaceholderInfo> Placeholders { get; } = new[]
    {
        new PlaceholderInfo("Customer.Name", "Customer full name", "Customer", "Jane Doe"),
        new PlaceholderInfo("Customer.Email", "Customer e-mail address", "Customer", "jane@example.com"),
        new PlaceholderInfo("Invoice.Number", "Invoice number", "Invoice", "2026-0042"),
        new PlaceholderInfo("Invoice.Total", "Invoice total with currency", "Invoice", "1 250,00 CZK"),
        new PlaceholderInfo("CompanyName", "Issuing company", null, "ZCLOUD s.r.o."),
    };

    public const string Email = "<!DOCTYPE html>\r\n<html>\r\n<head>\r\n  <meta charset=\"utf-8\">\r\n  <style>\r\n    body { font-family: Arial, sans-serif; }\r\n    .total { font-weight: bold; }\r\n  </style>\r\n</head>\r\n<body>\r\n  <!--[if mso]><table><tr><td><![endif]-->\r\n  <p>Dear {{Customer.Name}},</p>\r\n  <p>invoice <b>{{Invoice.Number}}</b> from {{CompanyName}} is ready.</p>\r\n  <table style=\"border-collapse: collapse;\">\r\n    <tr><td>Total&nbsp;</td><td class=\"total\">{{Invoice.Total}}</td></tr>\r\n  </table>\r\n  {{#if paid}}<p>Thank you for your payment.</p>{{/if}}\r\n  <!--[if mso]></td></tr></table><![endif]-->\r\n</body>\r\n</html>\r\n";

    public static string Large(int minChars)
    {
        var sb = new StringBuilder(minChars + 200);
        sb.Append("<table>\r\n");
        var i = 0;
        while (sb.Length < minChars)
        {
            sb.Append("  <tr><td style=\"padding: 2px\">Row ").Append(i).Append("</td><td>Value ").Append(i * 7).Append(" áčš \U0001F600</td></tr>\r\n");
            i++;
        }

        sb.Append("</table>\r\n");
        return sb.ToString();
    }

    public static string Sha256(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));

    public static string ToJson(string? value) => JsonSerializer.Serialize(value, Json);

    public static string FromJson(string json) => JsonSerializer.Deserialize<string>(json, Json) ?? string.Empty;
}
