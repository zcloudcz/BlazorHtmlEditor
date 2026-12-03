using BlazorHtmlEditor.Internal;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.JSInterop;

namespace BlazorHtmlEditor.Components;

public partial class HtmlCodeEditor : IAsyncDisposable
{
    private static readonly AsyncLocal<HtmlCodeEditor?> Dispatching = new();

    private readonly SemaphoreSlim _applyLock = new(1, 1);
    private readonly CancellationTokenSource _lifetime = new();
    private readonly string _instanceId = Guid.NewGuid().ToString("N");

    private ElementReference _root;
    private ElementReference _host;
    private ElementReference _textarea;
    private IJSObjectReference? _module;
    private IJSObjectReference? _handle;
    private DotNetObjectReference<HtmlCodeEditor>? _selfRef;
    private ILogger _logger = NullLogger.Instance;
    private BlazorHtmlEditorOptions _options = new();
    private IReadOnlyDictionary<string, object>? _fallbackAttributes;
    private Task? _initTask;

    private string _lastKnownValue = string.Empty;
    private string _paramValue = string.Empty;
    private bool _paramSeen;
    private string _fallbackText = string.Empty;
    private DocumentFormat _format = DocumentFormat.Analyze(string.Empty);
    private long _writeSeq;
    private long _reportedRev;

    private bool _ready;
    private bool _jsUnavailable;
    private bool _loadFailed;
    private bool _disposed;

    private EditorJsOptions? _sentOptions;
    private IEnumerable<PlaceholderInfo>? _placeholdersParam;
    private bool _placeholdersResolved;
    private long _placeholderGeneration;
    private CancellationTokenSource? _placeholderCts;
    private IReadOnlyList<PlaceholderInfo>? _effectivePlaceholders;
    private PlaceholderJsConfig? _placeholderConfig;
    private PlaceholderJsConfig? _sentPlaceholderConfig;
    private bool _placeholderConfigSent;

    [Inject]
    private IJSRuntime JS { get; set; } = default!;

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
    public string Height { get; set; } = "400px";

    [Parameter]
    public string? MinHeight { get; set; }

    [Parameter]
    public bool Minimap { get; set; }

    [Parameter]
    public bool WordWrap { get; set; } = true;

    [Parameter]
    public bool LineNumbers { get; set; } = true;

    [Parameter]
    public int FontSize { get; set; } = 14;

    [Parameter]
    public IEnumerable<PlaceholderInfo>? Placeholders { get; set; }

    [Parameter]
    public PlaceholderSyntax? PlaceholderSyntax { get; set; }

    [Parameter]
    public int DebounceMs { get; set; } = 300;

    [Parameter]
    public string? AriaLabel { get; set; }

    [Parameter]
    public EventCallback<EditorError> OnError { get; set; }

    [Parameter]
    public EventCallback<EditorWarning> OnWarning { get; set; }

    [Parameter]
    public HtmlEditorTexts? Texts { get; set; }

    public PlaceholderSyntax EffectivePlaceholderSyntax =>
        PlaceholderSyntax ?? (string.Equals(Language, "razor", StringComparison.OrdinalIgnoreCase) ? BlazorHtmlEditor.PlaceholderSyntax.Razor : BlazorHtmlEditor.PlaceholderSyntax.Mustache);

    public IReadOnlyList<PlaceholderInfo>? EffectivePlaceholders => _effectivePlaceholders;

    public bool IsMonacoReady => _ready;

    internal DateTimeOffset? LastEditUtc { get; private set; }

    internal string InstanceId => _instanceId;

    internal bool UsesFallbackModule { get; private set; }

    private HtmlEditorTexts T => Texts ?? _options.Texts ?? HtmlEditorTexts.Default;

    private string EffectiveAriaLabel => string.IsNullOrEmpty(AriaLabel) ? T.EditorAriaLabel : AriaLabel;

    private bool FallbackReadOnly => ReadOnly || _format.Mixed;

    private bool FillsParent => Height.EndsWith('%');

    private string WrapClass => FillsParent ? "bhe-editor-wrap bhe-fill" : "bhe-editor-wrap";

    private string RootStyle
    {
        get
        {
            var style = FillsParent ? string.Empty : $"height:{Height};";
            if (!string.IsNullOrEmpty(MinHeight))
            {
                style += $"min-height:{MinHeight};";
            }

            return style;
        }
    }

    protected override void OnInitialized()
    {
        _options = Services.GetService<BlazorHtmlEditorOptions>() ?? new BlazorHtmlEditorOptions();
        _logger = (ILogger?)Services.GetService<ILogger<HtmlCodeEditor>>() ?? NullLogger<HtmlCodeEditor>.Instance;
    }

    protected override async Task OnParametersSetAsync()
    {
        var value = Value ?? string.Empty;
        if (!_paramSeen)
        {
            _paramSeen = true;
            _paramValue = value;
            _lastKnownValue = value;
            _format = DocumentFormat.Analyze(value);
            _fallbackText = DocumentFormat.ToTextarea(value);
            await WarnIfMixedAsync(_format);
        }
        else if (!string.Equals(value, _paramValue, StringComparison.Ordinal))
        {
            _paramValue = value;
            if (!string.Equals(value, _lastKnownValue, StringComparison.Ordinal))
            {
                await WriteExternalAsync(value, rerender: false);
            }
        }

        await ResolvePlaceholdersAsync();

        if (_handle is not null)
        {
            await PushOptionsAsync();
            await PushPlaceholdersAsync();
        }
    }

    protected override Task OnAfterRenderAsync(bool firstRender)
    {
        if (!firstRender || _disposed)
        {
            return Task.CompletedTask;
        }

        _initTask = InitializeJsAsync();
        return _initTask;
    }

    private async Task InitializeJsAsync()
    {
        _selfRef = DotNetObjectReference.Create(this);
        Exception? primaryFailure = null;
        foreach (var (path, fallback) in new[] { (EditorModule.Path, false), (EditorModule.FallbackPath, true) })
        {
            if (_disposed)
            {
                return;
            }

            try
            {
                _module = await JS.InvokeAsync<IJSObjectReference>("import", path);
            }
            catch (Exception ex) when (!_disposed)
            {
                primaryFailure ??= ex;
                _logger.LogError(ex, "Importing {Module} failed.", path);
                continue;
            }

            if (_disposed)
            {
                await DisposeJsAsync();
                return;
            }

            if (await CreateInstanceAsync())
            {
                if (fallback)
                {
                    UsesFallbackModule = true;
                    _loadFailed = true;
                    await OnError.InvokeAsync(new EditorError(EditorErrorCodes.ModuleLoadFailed, primaryFailure?.Message ?? "The editor module could not be loaded.", primaryFailure));
                    StateHasChanged();
                }

                return;
            }

            if (_disposed)
            {
                return;
            }

            await ReleaseModuleAsync();
        }

        if (!_disposed)
        {
            await FailJsAsync(EditorErrorCodes.ModuleLoadFailed, primaryFailure ?? new InvalidOperationException("The editor modules could not be loaded."));
        }
    }

    private async Task<bool> CreateInstanceAsync()
    {
        var module = _module!;
        var seq = _writeSeq;
        var value = _lastKnownValue;
        var options = BuildOptions();
        var large = ValueTransport.IsLarge(value);
        var create = new EditorCreateOptions(
            options.Language,
            options.ReadOnly,
            options.Minimap,
            options.WordWrap,
            options.LineNumbers,
            options.FontSize,
            options.AriaLabel,
            options.DebounceMs,
            options.Theme,
            options.MonacoBaseUrl,
            large ? null : value,
            seq);

        IJSObjectReference? handle;
        try
        {
            using var stream = large ? new DotNetStreamReference(new MemoryStream(ValueTransport.Encode(value)), leaveOpen: false) : null;
            handle = await module.InvokeAsync<IJSObjectReference?>("create", _instanceId, _root, _host, _textarea, _selfRef, create, stream);
        }
        catch (Exception ex) when (!_disposed)
        {
            _logger.LogError(ex, "Creating the editor instance failed.");
            return false;
        }
        catch
        {
            return false;
        }

        if (_disposed || handle is null)
        {
            if (handle is not null)
            {
                await DisposeHandleAsync(handle);
            }

            return !_disposed && handle is not null;
        }

        _handle = handle;
        _sentOptions = options;
        if (seq != _writeSeq)
        {
            await JsWriteAsync(_writeSeq, _lastKnownValue);
        }

        await PushPlaceholdersAsync();
        return true;
    }

    private async Task<IJSObjectReference?> ReadyHandleAsync()
    {
        var init = _initTask;
        if (init is not null && !init.IsCompleted)
        {
            try
            {
                await init;
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "Editor initialization failed.");
            }
        }

        if (_disposed)
        {
            throw new ObjectDisposedException(nameof(HtmlCodeEditor));
        }

        return _handle;
    }

    public async Task<string> GetValueAsync()
    {
        if (_initTask is null && !_disposed)
        {
            return _lastKnownValue;
        }

        var handle = await ReadyHandleAsync();
        if (handle is null)
        {
            throw new InvalidOperationException("The editor JavaScript module is not available, so the current editor content cannot be read.");
        }

        var info = await handle.InvokeAsync<ReadResult>("getInfo");
        return info.Text ?? await PullAsync(handle, "readCurrentStream");
    }

    public Task SetValueAsync(string value) => WriteExternalAsync(value ?? string.Empty, rerender: true);

    public async Task InsertAtCursorAsync(string text)
    {
        if (ReadOnly || string.IsNullOrEmpty(text) || _disposed)
        {
            return;
        }

        var handle = _initTask is null ? null : await ReadyHandleAsync();
        if (handle is not null)
        {
            if (await handle.InvokeAsync<bool>("insert", text))
            {
                await FlushAsync();
            }

            return;
        }

        if (_jsUnavailable && !_format.Mixed)
        {
            _fallbackText += DocumentFormat.ToTextarea(text);
            await ApplyFallbackInputAsync(_fallbackText);
            StateHasChanged();
        }
    }

    public async Task FocusAsync()
    {
        var handle = _initTask is null ? null : await ReadyHandleAsync();
        if (handle is not null)
        {
            await handle.InvokeVoidAsync("focus");
        }
        else if (_jsUnavailable)
        {
            try
            {
                await _textarea.FocusAsync();
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "Focusing the fallback text area failed.");
            }
        }
    }

    public async Task FormatAsync()
    {
        if (ReadOnly || _disposed)
        {
            return;
        }

        var handle = _initTask is null ? null : await ReadyHandleAsync();
        if (handle is null)
        {
            return;
        }

        if (await handle.InvokeAsync<bool>("format"))
        {
            await FlushAsync();
        }
    }

    public async Task FlushAsync()
    {
        if (_disposed)
        {
            return;
        }

        var handle = _initTask is null ? null : await ReadyHandleAsync();
        if (handle is null)
        {
            return;
        }

        var result = await handle.InvokeAsync<FlushResult>("flush", _reportedRev);
        if (!result.Changed)
        {
            return;
        }

        if (await ApplyReportedAsync(handle, result.Seq, result.Rev, result.Text, result.SinceEditMs, throwOnFailure: true))
        {
            await handle.InvokeVoidAsync("acknowledge", result.Rev);
        }
    }

    [JSInvokable]
    public async Task OnChanged(long seq, long rev, string? text, long sinceEditMs)
    {
        var handle = _handle;
        if (_disposed || handle is null)
        {
            return;
        }

        await ApplyReportedAsync(handle, seq, rev, text, sinceEditMs, throwOnFailure: true);
    }

    [JSInvokable]
    public Task OnReady()
    {
        if (_disposed)
        {
            return Task.CompletedTask;
        }

        _ready = true;
        _loadFailed = false;
        return InvokeAsync(StateHasChanged);
    }

    [JSInvokable]
    public async Task OnLoadFailed(string message)
    {
        if (_disposed)
        {
            return;
        }

        _loadFailed = true;
        _logger.LogError("Monaco editor failed to load: {Message}", message);
        await OnError.InvokeAsync(new EditorError(EditorErrorCodes.MonacoLoadFailed, message));
        await InvokeAsync(StateHasChanged);
    }

    private async Task<bool> ApplyReportedAsync(IJSObjectReference handle, long seq, long rev, string? text, long sinceEditMs, bool throwOnFailure)
    {
        var reentrant = ReferenceEquals(Dispatching.Value, this);
        if (!reentrant)
        {
            await _applyLock.WaitAsync();
        }

        try
        {
            if (_disposed || seq != _writeSeq || rev <= _reportedRev)
            {
                return true;
            }

            if (text is null)
            {
                try
                {
                    text = await PullAsync(handle, "readStream", rev);
                }
                catch (Exception ex) when (!_disposed)
                {
                    _logger.LogError(ex, "Reading revision {Rev} of the editor value failed.", rev);
                    await OnError.InvokeAsync(new EditorError(EditorErrorCodes.ValueSyncFailed, ex.Message, ex));
                    if (throwOnFailure)
                    {
                        throw;
                    }

                    return false;
                }

                if (_disposed || seq != _writeSeq || rev <= _reportedRev)
                {
                    return true;
                }
            }

            _reportedRev = rev;
            LastEditUtc = DateTimeOffset.UtcNow - TimeSpan.FromMilliseconds(Math.Max(0, sinceEditMs));
            if (string.Equals(text, _lastKnownValue, StringComparison.Ordinal))
            {
                return true;
            }

            _lastKnownValue = text;
            var previous = Dispatching.Value;
            Dispatching.Value = this;
            try
            {
                await ValueChanged.InvokeAsync(text);
            }
            finally
            {
                Dispatching.Value = previous;
            }

            return true;
        }
        finally
        {
            if (!reentrant)
            {
                _applyLock.Release();
            }
        }
    }

    private async Task<string> PullAsync(IJSObjectReference handle, string method, params object?[] args)
    {
        var streamRef = await handle.InvokeAsync<IJSStreamReference>(method, args);
        await using (streamRef.ConfigureAwait(true))
        {
            await using var stream = await streamRef.OpenReadStreamAsync(_options.MaxValueBytes);
            using var buffer = new MemoryStream();
            await stream.CopyToAsync(buffer);
            return ValueTransport.Decode(buffer.GetBuffer(), (int)buffer.Length);
        }
    }

    private async Task WriteExternalAsync(string value, bool rerender)
    {
        if (_disposed)
        {
            return;
        }

        var seq = ++_writeSeq;
        var format = DocumentFormat.Analyze(value);
        _lastKnownValue = value;
        _format = format;

        if (_handle is null)
        {
            _fallbackText = DocumentFormat.ToTextarea(value);
            if (rerender)
            {
                StateHasChanged();
            }
        }
        else
        {
            await JsWriteAsync(seq, value);
        }

        if (seq == _writeSeq)
        {
            await WarnIfMixedAsync(format);
        }
    }

    private async Task JsWriteAsync(long seq, string value)
    {
        var handle = _handle;
        if (handle is null || seq != _writeSeq)
        {
            return;
        }

        if (ValueTransport.IsLarge(value))
        {
            using var stream = new DotNetStreamReference(new MemoryStream(ValueTransport.Encode(value)), leaveOpen: false);
            await handle.InvokeVoidAsync("setValueStream", seq, stream);
        }
        else
        {
            await handle.InvokeVoidAsync("setValue", seq, value);
        }
    }

    private async Task WarnIfMixedAsync(DocumentFormat format)
    {
        if (!format.Mixed)
        {
            return;
        }

        var message = string.Format(System.Globalization.CultureInfo.InvariantCulture, T.MixedLineEndingsWarning, format.EolName);
        _logger.LogWarning("Mixed line endings detected; the editor uses {Eol}.", format.EolName);
        await OnWarning.InvokeAsync(new EditorWarning(EditorWarningCodes.MixedLineEndings, message));
    }

    private async Task FailJsAsync(string code, Exception ex)
    {
        _jsUnavailable = true;
        _loadFailed = true;
        _handle = null;
        _fallbackAttributes = new Dictionary<string, object>
        {
            ["oninput"] = EventCallback.Factory.Create<ChangeEventArgs>(this, OnFallbackInputAsync),
        };
        _logger.LogError(ex, "The editor JavaScript module could not be initialized ({Code}).", code);
        await OnError.InvokeAsync(new EditorError(code, ex.Message, ex));
        StateHasChanged();
    }

    private Task OnFallbackInputAsync(ChangeEventArgs e)
    {
        _fallbackText = e.Value as string ?? string.Empty;
        return ApplyFallbackInputAsync(_fallbackText);
    }

    private async Task ApplyFallbackInputAsync(string textareaValue)
    {
        if (_format.Mixed)
        {
            return;
        }

        var restored = _format.Restore(textareaValue);
        if (string.Equals(restored, _lastKnownValue, StringComparison.Ordinal))
        {
            return;
        }

        _lastKnownValue = restored;
        LastEditUtc = DateTimeOffset.UtcNow;
        await ValueChanged.InvokeAsync(restored);
    }

    private EditorJsOptions BuildOptions()
    {
        var theme = _options.Theme switch
        {
            EditorTheme.Dark => "vs-dark",
            EditorTheme.Auto => "auto",
            _ => "vs",
        };
        var baseUrl = _options.MonacoSource is CdnMonacoSource cdn ? cdn.BaseUrl : null;
        return new EditorJsOptions(
            NormalizeLanguage(Language),
            ReadOnly,
            Minimap,
            WordWrap,
            LineNumbers,
            FontSize,
            EffectiveAriaLabel,
            Math.Max(0, DebounceMs),
            theme,
            baseUrl);
    }

    internal static string NormalizeLanguage(string? language) => (language ?? "html").Trim().ToLowerInvariant() switch
    {
        "razor" => "razor",
        "plaintext" => "plaintext",
        _ => "html",
    };

    private async Task PushOptionsAsync()
    {
        var options = BuildOptions();
        if (_handle is null || options == _sentOptions)
        {
            return;
        }

        _sentOptions = options;
        await _handle.InvokeVoidAsync("update", options);
    }

    private async Task ResolvePlaceholdersAsync()
    {
        if (Placeholders is not null)
        {
            if (!ReferenceEquals(Placeholders, _placeholdersParam) || !_placeholdersResolved)
            {
                _placeholderGeneration++;
                CancelPlaceholderLoad();
                _placeholdersParam = Placeholders;
                _effectivePlaceholders = Placeholders.ToList();
                _placeholdersResolved = true;
                _placeholderConfig = BuildPlaceholderConfig();
            }

            return;
        }

        if (_placeholdersResolved && _placeholdersParam is null)
        {
            return;
        }

        var generation = ++_placeholderGeneration;
        CancelPlaceholderLoad();
        _placeholdersParam = null;
        _placeholdersResolved = true;
        _effectivePlaceholders = null;
        _placeholderConfig = null;
        var provider = Services.GetService<IPlaceholderProvider>();
        if (provider is null)
        {
            return;
        }

        var cts = CancellationTokenSource.CreateLinkedTokenSource(_lifetime.Token);
        _placeholderCts = cts;
        IReadOnlyList<PlaceholderInfo>? loaded = null;
        try
        {
            loaded = await provider.GetPlaceholdersAsync(cts.Token);
        }
        catch (OperationCanceledException) when (cts.IsCancellationRequested)
        {
            return;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Loading placeholders from {Provider} failed.", provider.GetType().Name);
        }
        finally
        {
            if (ReferenceEquals(_placeholderCts, cts))
            {
                _placeholderCts = null;
            }

            cts.Dispose();
        }

        if (generation != _placeholderGeneration || _disposed)
        {
            return;
        }

        _effectivePlaceholders = loaded;
        _placeholderConfig = BuildPlaceholderConfig();
        if (_handle is not null)
        {
            await PushPlaceholdersAsync();
        }
    }

    private void CancelPlaceholderLoad()
    {
        var cts = _placeholderCts;
        _placeholderCts = null;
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

    private PlaceholderJsConfig? BuildPlaceholderConfig()
    {
        if (_effectivePlaceholders is null)
        {
            return null;
        }

        var syntax = EffectivePlaceholderSyntax;
        var items = _effectivePlaceholders.Select(p => new PlaceholderJsItem(p.Key, p.Description, p.Group, p.Example)).ToList();
        return new PlaceholderJsConfig(
            new PlaceholderJsSyntax(syntax.Open, syntax.Close, syntax.KeyPattern, syntax.IgnoredPrefixes ?? Array.Empty<string>()),
            items,
            T.UnknownPlaceholder);
    }

    private async Task PushPlaceholdersAsync()
    {
        if (_handle is null)
        {
            return;
        }

        var config = _placeholderConfig;
        if (_placeholderConfigSent && PlaceholderConfigEquals(config, _sentPlaceholderConfig))
        {
            return;
        }

        _placeholderConfigSent = true;
        _sentPlaceholderConfig = config;
        await _handle.InvokeVoidAsync("setPlaceholders", config);
    }

    private static bool PlaceholderConfigEquals(PlaceholderJsConfig? a, PlaceholderJsConfig? b)
    {
        if (a is null || b is null)
        {
            return a is null && b is null;
        }

        return a.Syntax.Open == b.Syntax.Open
            && a.Syntax.Close == b.Syntax.Close
            && a.Syntax.KeyPattern == b.Syntax.KeyPattern
            && a.Syntax.IgnoredPrefixes.SequenceEqual(b.Syntax.IgnoredPrefixes)
            && a.Message == b.Message
            && a.Items.SequenceEqual(b.Items);
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        CancelPlaceholderLoad();
        try
        {
            _lifetime.Cancel();
        }
        catch (ObjectDisposedException)
        {
        }

        await DisposeJsAsync();
        _selfRef?.Dispose();
        _selfRef = null;
        _lifetime.Dispose();
        GC.SuppressFinalize(this);
    }

    private async Task DisposeJsAsync()
    {
        var handle = _handle;
        var module = _module;
        _handle = null;
        if (module is not null)
        {
            try
            {
                await module.InvokeVoidAsync("disposeInstance", _instanceId);
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "Disposing the editor instance by id failed.");
            }
        }

        if (handle is not null)
        {
            await DisposeHandleAsync(handle);
        }

        await ReleaseModuleAsync();
    }

    private async Task DisposeHandleAsync(IJSObjectReference handle)
    {
        try
        {
            await handle.InvokeVoidAsync("dispose");
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Disposing the editor instance failed.");
        }

        try
        {
            await handle.DisposeAsync();
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Releasing the editor instance reference failed.");
        }
    }

    private async Task ReleaseModuleAsync()
    {
        var module = _module;
        _module = null;
        if (module is null)
        {
            return;
        }

        try
        {
            await module.DisposeAsync();
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Releasing the editor module reference failed.");
        }
    }
}
