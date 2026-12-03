namespace BlazorHtmlEditor;

public interface ITemplatePreviewRenderer
{
    Task<PreviewResult> RenderAsync(string template, CancellationToken ct);
}

public sealed record PreviewResult(string Html, IReadOnlyList<string> Errors)
{
    public static PreviewResult FromHtml(string html) => new(html, Array.Empty<string>());
}

public enum PreviewDevice
{
    Desktop,
    Phone,
}

public enum TemplateEditorPane
{
    Code,
    Preview,
}
