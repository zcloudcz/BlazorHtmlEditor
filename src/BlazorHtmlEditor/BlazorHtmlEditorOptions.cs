namespace BlazorHtmlEditor;

public sealed class BlazorHtmlEditorOptions
{
    public const string BundledMonacoVersion = "0.58.0";

    public MonacoSource MonacoSource { get; set; } = MonacoSource.Local;

    public EditorTheme Theme { get; set; } = EditorTheme.Light;

    public HtmlEditorTexts Texts { get; set; } = new();

    public long MaxValueBytes { get; set; } = 10 * 1024 * 1024;

    public TimeSpan StartupTimeout { get; set; } = TimeSpan.FromSeconds(5);
}

public enum EditorTheme
{
    Light,
    Dark,
    Auto,
}

public abstract record MonacoSource
{
    private protected MonacoSource()
    {
    }

    public static MonacoSource Local { get; } = new LocalMonacoSource();

    public static MonacoSource Cdn(string baseUrl)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(baseUrl);
        return new CdnMonacoSource(baseUrl.TrimEnd('/'));
    }

    public static MonacoSource JsDelivr(string version = BlazorHtmlEditorOptions.BundledMonacoVersion) =>
        Cdn($"https://cdn.jsdelivr.net/npm/monaco-editor@{version}/min");
}

public sealed record LocalMonacoSource : MonacoSource;

public sealed record CdnMonacoSource : MonacoSource
{
    internal CdnMonacoSource(string baseUrl)
    {
        BaseUrl = baseUrl;
    }

    public string BaseUrl { get; }
}
