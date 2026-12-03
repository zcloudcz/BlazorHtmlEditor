using BlazorHtmlEditor;
using System.Net;
using System.Text.RegularExpressions;

namespace Demo.Shared;

public sealed partial class MustachePreviewRenderer : ITemplatePreviewRenderer
{
    private readonly IReadOnlyDictionary<string, string> _values;

    public MustachePreviewRenderer(IEnumerable<PlaceholderInfo> placeholders)
    {
        _values = placeholders.ToDictionary(p => p.Key, p => p.Example ?? p.Key, StringComparer.Ordinal);
    }

    public int DelayMs { get; set; }

    public int RenderCount { get; private set; }

    public event Action? Rendered;

    public async Task<PreviewResult> RenderAsync(string template, CancellationToken ct)
    {
        if (DelayMs > 0)
        {
            await Task.Delay(DelayMs, ct);
        }

        var errors = new List<string>();
        var html = Block().Replace(template, string.Empty);
        html = Token().Replace(html, m =>
        {
            var key = m.Groups[1].Value;
            if (_values.TryGetValue(key, out var value))
            {
                return WebUtility.HtmlEncode(value);
            }

            errors.Add($"Unknown placeholder {key}");
            return m.Value;
        });
        RenderCount++;
        Rendered?.Invoke();
        return new PreviewResult(html, errors);
    }

    [GeneratedRegex(@"\{\{[#/^][^}]*\}\}|\{\{else\}\}")]
    private static partial Regex Block();

    [GeneratedRegex(@"\{\{([A-Za-z_][A-Za-z0-9_.]*)\}\}")]
    private static partial Regex Token();
}
