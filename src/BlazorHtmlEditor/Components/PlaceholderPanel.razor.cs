using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace BlazorHtmlEditor.Components;

public partial class PlaceholderPanel
{
    private string _search = string.Empty;
    private IReadOnlyList<PlaceholderInfo> _items = Array.Empty<PlaceholderInfo>();
    private IEnumerable<PlaceholderInfo>? _placeholdersParam;
    private bool _resolved;
    private BlazorHtmlEditorOptions _options = new();
    private ILogger _logger = NullLogger.Instance;

    [Inject]
    private IServiceProvider Services { get; set; } = default!;

    [Parameter]
    public HtmlCodeEditor? Editor { get; set; }

    [Parameter]
    public IEnumerable<PlaceholderInfo>? Placeholders { get; set; }

    [Parameter]
    public PlaceholderSyntax? Syntax { get; set; }

    [Parameter]
    public HtmlEditorTexts? Texts { get; set; }

    [Parameter]
    public EventCallback<PlaceholderInfo> OnInsert { get; set; }

    private HtmlEditorTexts T => Texts ?? _options.Texts ?? HtmlEditorTexts.Default;

    private PlaceholderSyntax EffectiveSyntax => Syntax ?? Editor?.EffectivePlaceholderSyntax ?? PlaceholderSyntax.Mustache;

    protected override void OnInitialized()
    {
        _options = Services.GetService<BlazorHtmlEditorOptions>() ?? new BlazorHtmlEditorOptions();
        _logger = (ILogger?)Services.GetService<ILogger<PlaceholderPanel>>() ?? NullLogger<PlaceholderPanel>.Instance;
    }

    protected override async Task OnParametersSetAsync()
    {
        if (Placeholders is not null)
        {
            if (!ReferenceEquals(Placeholders, _placeholdersParam) || !_resolved)
            {
                _placeholdersParam = Placeholders;
                _items = Placeholders.ToList();
                _resolved = true;
            }

            return;
        }

        if (_resolved && _placeholdersParam is null)
        {
            return;
        }

        _placeholdersParam = null;
        _resolved = true;
        _items = Array.Empty<PlaceholderInfo>();
        var provider = Services.GetService<IPlaceholderProvider>();
        if (provider is null)
        {
            return;
        }

        try
        {
            _items = await provider.GetPlaceholdersAsync(CancellationToken.None);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Loading placeholders from {Provider} failed.", provider.GetType().Name);
        }
    }

    internal IReadOnlyList<PlaceholderGroup> Groups()
    {
        var term = _search.Trim();
        var filtered = string.IsNullOrEmpty(term)
            ? _items
            : _items.Where(p => p.Key.Contains(term, StringComparison.OrdinalIgnoreCase)
                || (p.Description?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false)).ToList();

        var named = filtered
            .Where(p => !string.IsNullOrEmpty(p.Group))
            .GroupBy(p => p.Group!, StringComparer.Ordinal)
            .Select(g => new PlaceholderGroup(g.Key, g.ToList()));
        var other = filtered.Where(p => string.IsNullOrEmpty(p.Group)).ToList();
        var result = named.ToList();
        if (other.Count > 0)
        {
            result.Add(new PlaceholderGroup(T.PlaceholderOtherGroup, other));
        }

        return result;
    }

    private async Task InsertAsync(PlaceholderInfo item)
    {
        if (Editor is not null)
        {
            await Editor.InsertAtCursorAsync(EffectiveSyntax.Format(item.Key));
            await Editor.FocusAsync();
        }

        await OnInsert.InvokeAsync(item);
    }

    internal sealed record PlaceholderGroup(string Label, IReadOnlyList<PlaceholderInfo> Items);
}
