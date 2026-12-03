using BlazorHtmlEditor.Internal;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.JSInterop;

namespace BlazorHtmlEditor.Components;

public partial class PreviewFrame : IAsyncDisposable
{
    public const int DesktopWidthPx = 600;
    public const int PhoneWidthPx = 375;

    private ElementReference _iframe;
    private Task<IJSObjectReference>? _moduleTask;
    private string? _shownHtml;
    private bool _moduleFailed;
    private bool _disposed;
    private BlazorHtmlEditorOptions _options = new();
    private ILogger _logger = NullLogger.Instance;

    [Inject]
    private IJSRuntime JS { get; set; } = default!;

    [Inject]
    private IServiceProvider Services { get; set; } = default!;

    [Parameter]
    public string? Html { get; set; }

    [Parameter]
    public string? Title { get; set; }

    [Parameter]
    public PreviewDevice Device { get; set; } = PreviewDevice.Desktop;

    [Parameter]
    public HtmlEditorTexts? Texts { get; set; }

    private HtmlEditorTexts T => Texts ?? _options.Texts ?? HtmlEditorTexts.Default;

    private int WidthPx => Device == PreviewDevice.Phone ? PhoneWidthPx : DesktopWidthPx;

    protected override void OnInitialized()
    {
        _options = Services.GetService<BlazorHtmlEditorOptions>() ?? new BlazorHtmlEditorOptions();
        _logger = (ILogger?)Services.GetService<ILogger<PreviewFrame>>() ?? NullLogger<PreviewFrame>.Instance;
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (_disposed || _moduleFailed)
        {
            return;
        }

        var html = Html ?? string.Empty;
        if (_moduleTask is { IsCompletedSuccessfully: true } && string.Equals(html, _shownHtml, StringComparison.Ordinal))
        {
            return;
        }

        try
        {
            _moduleTask ??= JS.InvokeAsync<IJSObjectReference>("import", EditorModule.Path).AsTask();
            var module = await _moduleTask;
            if (_disposed)
            {
                return;
            }

            html = Html ?? string.Empty;
            if (string.Equals(html, _shownHtml, StringComparison.Ordinal))
            {
                return;
            }

            _shownHtml = html;
            await module.InvokeVoidAsync("setPreview", _iframe, html);
        }
        catch (JSDisconnectedException)
        {
        }
        catch (Exception ex)
        {
            _moduleFailed = _moduleTask is { IsCompletedSuccessfully: false };
            _shownHtml = null;
            _logger.LogError(ex, "Updating the preview frame failed.");
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        var moduleTask = _moduleTask;
        if (moduleTask is not null)
        {
            try
            {
                var module = await moduleTask;
                await module.DisposeAsync();
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "Releasing the preview module failed.");
            }
        }

        GC.SuppressFinalize(this);
    }
}
