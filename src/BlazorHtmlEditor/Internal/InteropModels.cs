namespace BlazorHtmlEditor.Internal;

internal static class EditorModule
{
    public const string Path = "./_content/BlazorHtmlEditor/js/editor.js";
    public const string FallbackPath = "./_content/BlazorHtmlEditor/js/fallback.js";
    public const string StylesheetPath = "_content/BlazorHtmlEditor/css/blazorhtmleditor.css";
}

internal sealed record EditorJsOptions(
    string Language,
    bool ReadOnly,
    bool Minimap,
    bool WordWrap,
    bool LineNumbers,
    int FontSize,
    string AriaLabel,
    int DebounceMs,
    string Theme,
    string? MonacoBaseUrl);

internal sealed record EditorCreateOptions(
    string Language,
    bool ReadOnly,
    bool Minimap,
    bool WordWrap,
    bool LineNumbers,
    int FontSize,
    string AriaLabel,
    int DebounceMs,
    string Theme,
    string? MonacoBaseUrl,
    string? Value,
    long WriteSeq);

internal sealed record PlaceholderJsSyntax(string Open, string Close, string KeyPattern, IReadOnlyList<string> IgnoredPrefixes);

internal sealed record PlaceholderJsItem(string Key, string? Description, string? Group, string? Example);

internal sealed record PlaceholderJsConfig(PlaceholderJsSyntax Syntax, IReadOnlyList<PlaceholderJsItem> Items, string Message);

internal sealed class ReadResult
{
    public string? Text { get; set; }

    public long SinceEditMs { get; set; }
}

internal sealed class FlushResult
{
    public long Seq { get; set; }

    public long Rev { get; set; }

    public bool Changed { get; set; }

    public string? Text { get; set; }

    public long SinceEditMs { get; set; }
}
