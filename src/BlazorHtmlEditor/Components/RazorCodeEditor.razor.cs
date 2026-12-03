using Microsoft.AspNetCore.Components;

namespace BlazorHtmlEditor.Components;

[Obsolete("RazorCodeEditor is replaced by HtmlCodeEditor with Language=\"razor\".", DiagnosticId = "BHE0001")]
public partial class RazorCodeEditor : IAsyncDisposable
{
    private HtmlCodeEditor? _inner;
    private bool _disposed;

    [Parameter]
    public string Code { get; set; } = string.Empty;

    [Parameter]
    public EventCallback<string> OnCodeChanged { get; set; }

    [Parameter]
    public string EditorId { get; set; } = $"monaco-editor-{Guid.NewGuid():N}";

    internal HtmlCodeEditor? Inner => _inner;

    public Task InsertTextAtCursor(string text) => _inner is null ? Task.CompletedTask : _inner.InsertAtCursorAsync(text);

    public Task<string> GetValue() => _inner is null ? Task.FromResult(Code) : _inner.GetValueAsync();

    public Task SetValue(string value) => _inner is null ? Task.CompletedTask : _inner.SetValueAsync(value);

    public Task FocusEditor() => _inner is null ? Task.CompletedTask : _inner.FocusAsync();

    private Task OnInnerChangedAsync(string value) => OnCodeChanged.InvokeAsync(value);

    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        if (_inner is not null)
        {
            await _inner.DisposeAsync();
        }

        GC.SuppressFinalize(this);
    }
}
