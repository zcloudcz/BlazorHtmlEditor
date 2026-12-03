using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace BlazorHtmlEditor.Components;

public partial class TemplateEditor : IDisposable
{
    private HtmlCodeEditor? _editor;
    private string _value = string.Empty;
    private string? _paramValue;
    private bool _paramSeen;
    private TemplateEditorPane _pane;
    private PreviewDevice _device = PreviewDevice.Desktop;
    private string _previewHtml = string.Empty;
    private IReadOnlyList<string> _previewErrors = Array.Empty<string>();
    private long _previewSeq;
    private CancellationTokenSource? _previewCts;
    private CancellationTokenSource? _delayCts;
    private ITemplatePreviewRenderer? _registeredRenderer;
    private BlazorHtmlEditorOptions _options = new();
    private ILogger _logger = NullLogger.Instance;
    private bool _disposed;
    private bool _manualRefresh;
    private bool _previewInterrupted;

    [Inject]
    private IServiceProvider Services { get; set; } = default!;

    [Parameter]
    public string? Value { get; set; }

    [Parameter]
    public EventCallback<string> ValueChanged { get; set; }

    [Parameter]
    public string Language { get; set; } = "html";

    [Parameter]
    public bool ReadOnly { get; set; }

    [Parameter]
    public string? Title { get; set; }

    [Parameter]
    public string Height { get; set; } = "600px";

    [Parameter]
    public IEnumerable<PlaceholderInfo>? Placeholders { get; set; }

    [Parameter]
    public PlaceholderSyntax? PlaceholderSyntax { get; set; }

    [Parameter]
    public bool ShowPlaceholderPanel { get; set; } = true;

    [Parameter]
    public bool ShowSaveButton { get; set; }

    [Parameter]
    public EventCallback<string> OnSave { get; set; }

    [Parameter]
    public ITemplatePreviewRenderer? PreviewRenderer { get; set; }

    [Parameter]
    public int PreviewDelayMs { get; set; } = 800;

    [Parameter]
    public bool AutoRefreshPreview { get; set; } = true;

    [Parameter]
    public TemplateEditorPane InitialPane { get; set; } = TemplateEditorPane.Code;

    [Parameter]
    public int DebounceMs { get; set; } = 300;

    [Parameter]
    public string? AriaLabel { get; set; }

    [Parameter]
    public HtmlEditorTexts? Texts { get; set; }

    [Parameter]
    public EventCallback<EditorError> OnError { get; set; }

    [Parameter]
    public EventCallback<EditorWarning> OnWarning { get; set; }

    public HtmlCodeEditor? Editor => _editor;

    public string PreviewHtml => _previewHtml;

    public IReadOnlyList<string> PreviewErrors => _previewErrors;

    private HtmlEditorTexts T => Texts ?? _options.Texts ?? HtmlEditorTexts.Default;

    private ITemplatePreviewRenderer? Renderer => PreviewRenderer ?? _registeredRenderer;

    private bool HasPreview => Renderer is not null;

    protected override void OnInitialized()
    {
        _options = Services.GetService<BlazorHtmlEditorOptions>() ?? new BlazorHtmlEditorOptions();
        _logger = (ILogger?)Services.GetService<ILogger<TemplateEditor>>() ?? NullLogger<TemplateEditor>.Instance;
        _registeredRenderer = Services.GetService<ITemplatePreviewRenderer>();
        _pane = InitialPane;
    }

    protected override void OnParametersSet()
    {
        var value = Value ?? string.Empty;
        if (!_paramSeen || !string.Equals(value, _paramValue, StringComparison.Ordinal))
        {
            var first = !_paramSeen;
            _paramSeen = true;
            _paramValue = value;
            if (!string.Equals(value, _value, StringComparison.Ordinal) || first)
            {
                _value = value;
                if (!first)
                {
                    SchedulePreview(null);
                }
            }
        }
    }

    protected override void OnAfterRender(bool firstRender)
    {
        if (!firstRender)
        {
            return;
        }

        if (_editor is not null)
        {
            _editor.Edited += OnEditorEdited;
            _editor.ReportedUnchanged += OnEditorReportedUnchanged;
        }

        if (ShowPlaceholderPanel)
        {
            StateHasChanged();
        }

        if (HasPreview)
        {
            _ = RenderPreviewAsync(_value);
        }
    }

    public async Task<string> GetValueAsync() => _editor is null ? _value : await _editor.GetValueAsync();

    public async Task RefreshPreviewAsync()
    {
        CancelDelay();
        if (_editor is not null)
        {
            _manualRefresh = true;
            try
            {
                await _editor.FlushAsync();
            }
            catch (Exception ex)
            {
                await ReportFlushFailureAsync(ex);
                return;
            }
            finally
            {
                _manualRefresh = false;
            }
        }

        CancelDelay();
        await RenderPreviewAsync(_value);
    }

    public async Task SaveAsync()
    {
        if (_editor is not null)
        {
            try
            {
                await _editor.FlushAsync();
            }
            catch (Exception ex)
            {
                await ReportFlushFailureAsync(ex);
                return;
            }
        }

        await OnSave.InvokeAsync(_value);
    }

    private async Task ReportFlushFailureAsync(Exception ex)
    {
        _logger.LogError(ex, "Flushing the editor before save or refresh failed.");
        await OnError.InvokeAsync(new EditorError(EditorErrorCodes.ValueSyncFailed, ex.Message, ex));
    }

    private async Task OnEditorChangedAsync(string value)
    {
        _value = value;
        if (!_manualRefresh)
        {
            SchedulePreview(_editor?.LastEditUtc);
        }

        await ValueChanged.InvokeAsync(value);
    }

    private void OnEditorEdited()
    {
        if (_delayCts is not null)
        {
            _previewInterrupted = true;
        }

        CancelDelay();
    }

    private void OnEditorReportedUnchanged()
    {
        if (_previewInterrupted)
        {
            SchedulePreview(_editor?.LastEditUtc);
        }
    }

    private void SelectPane(TemplateEditorPane pane) => _pane = pane;

    private void SelectDevice(PreviewDevice device) => _device = device;

    private void SchedulePreview(DateTimeOffset? editedAt)
    {
        if (!HasPreview || _disposed || !AutoRefreshPreview)
        {
            return;
        }

        CancelDelay();
        _previewInterrupted = false;
        var delay = TimeSpan.FromMilliseconds(Math.Max(0, PreviewDelayMs));
        if (editedAt is { } at)
        {
            delay -= DateTimeOffset.UtcNow - at;
        }

        var cts = new CancellationTokenSource();
        _delayCts = cts;
        _ = DelayedPreviewAsync(delay < TimeSpan.Zero ? TimeSpan.Zero : delay, cts.Token);
    }

    private void CancelDelay()
    {
        var cts = _delayCts;
        _delayCts = null;
        if (cts is not null)
        {
            cts.Cancel();
            cts.Dispose();
        }
    }

    private async Task DelayedPreviewAsync(TimeSpan delay, CancellationToken token)
    {
        try
        {
            await Task.Delay(delay, token);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        if (token.IsCancellationRequested || _disposed)
        {
            return;
        }

        await InvokeAsync(() => RenderPreviewAsync(_value));
    }

    private async Task RenderPreviewAsync(string template)
    {
        var renderer = Renderer;
        if (renderer is null || _disposed)
        {
            return;
        }

        var seq = ++_previewSeq;
        CancelPreview();
        using var cts = new CancellationTokenSource();
        _previewCts = cts;

        PreviewResult? result = null;
        string? failure = null;
        try
        {
            result = await renderer.RenderAsync(template, cts.Token);
        }
        catch (OperationCanceledException) when (cts.IsCancellationRequested)
        {
            return;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Preview rendering failed.");
            failure = string.Format(System.Globalization.CultureInfo.InvariantCulture, T.PreviewFailed, ex.Message);
        }
        finally
        {
            if (ReferenceEquals(_previewCts, cts))
            {
                _previewCts = null;
            }
        }

        if (seq != _previewSeq || _disposed)
        {
            return;
        }

        if (failure is not null)
        {
            _previewErrors = new[] { failure };
        }
        else if (result is not null)
        {
            _previewHtml = result.Html ?? string.Empty;
            _previewErrors = result.Errors ?? Array.Empty<string>();
        }

        StateHasChanged();
    }

    private void CancelPreview()
    {
        var cts = _previewCts;
        _previewCts = null;
        if (cts is null)
        {
            return;
        }

        try
        {
            cts.Cancel();
        }
        catch (ObjectDisposedException)
        {
        }
    }

    public void Dispose()
    {
        _disposed = true;
        if (_editor is not null)
        {
            _editor.Edited -= OnEditorEdited;
            _editor.ReportedUnchanged -= OnEditorReportedUnchanged;
        }

        CancelDelay();
        CancelPreview();
        GC.SuppressFinalize(this);
    }
}
