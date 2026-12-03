using BlazorHtmlEditor.Services;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using RazorLight;

namespace BlazorHtmlEditor.Components;

public partial class RazorTemplateEditor<TModel> where TModel : class, new()
{
    private TemplateEditor? _editor;
    private string _content = string.Empty;
    private IReadOnlyList<PlaceholderInfo> _placeholders = Array.Empty<PlaceholderInfo>();
    private ITemplatePreviewRenderer? _renderer;
    private TModel? _demoData;
    private bool _autoRefresh = true;

    [Inject]
    private IServiceProvider Services { get; set; } = default!;

    [Parameter]
    public string Title { get; set; } = "Razor Template Editor";

    [Parameter]
    public string InitialContent { get; set; } = string.Empty;

    [Parameter]
    public EventCallback<string> OnContentChanged { get; set; }

    [Parameter]
    public EventCallback<string> OnSave { get; set; }

    [Parameter]
    public bool ShowSaveButton { get; set; } = true;

    [Parameter]
    public bool ShowPropertiesPanel { get; set; } = true;

    [Parameter]
    public EditorTab DefaultTab { get; set; } = EditorTab.Code;

    [Parameter]
    public string Height { get; set; } = "100%";

    [Parameter]
    public HtmlEditorTexts? Texts { get; set; }

    [Parameter]
    public TModel? DemoData { get; set; }

    [Parameter]
    public bool? AutoRefreshPreview { get; set; }

    protected override void OnInitialized()
    {
        _content = InitialContent;
        var metadata = Services.GetService<IModelMetadataProvider>() ?? new ModelMetadataProvider();
        _placeholders = new ModelPlaceholderProvider<TModel>(metadata).GetPlaceholders();
        _demoData = DemoData ?? CreateDemoData();
        var engine = Services.GetService<IRazorLightEngine>() ?? RazorLightEngines.Shared;
        _renderer = new RazorLightPreviewRenderer<TModel>(engine, () => _demoData);
    }

    protected override void OnParametersSet()
    {
        _autoRefresh = AutoRefreshPreview ?? Services.GetService<RazorLightPreviewOptions>()?.AutoRefresh ?? true;
    }

    public async Task<string> GetContent() => _editor is null ? _content : await _editor.GetValueAsync();

    public async Task SetContent(string content)
    {
        _content = content ?? string.Empty;
        if (_editor?.Editor is not null)
        {
            await _editor.Editor.SetValueAsync(_content);
        }

        StateHasChanged();
    }

    private async Task OnChangedAsync(string value)
    {
        _content = value;
        await OnContentChanged.InvokeAsync(value);
    }

    private Task OnSaveAsync(string value)
    {
        _content = value;
        return OnSave.InvokeAsync(value);
    }

    internal static TModel CreateDemoData()
    {
        var instance = new TModel();
        foreach (var prop in typeof(TModel).GetProperties())
        {
            if (!prop.CanWrite)
            {
                continue;
            }

            try
            {
                if (prop.PropertyType == typeof(string))
                {
                    prop.SetValue(instance, $"Demo {prop.Name}");
                }
                else if (prop.PropertyType == typeof(int))
                {
                    prop.SetValue(instance, 42);
                }
                else if (prop.PropertyType == typeof(decimal))
                {
                    prop.SetValue(instance, 99.99m);
                }
                else if (prop.PropertyType == typeof(DateTime))
                {
                    prop.SetValue(instance, DateTime.Now);
                }
                else if (prop.PropertyType == typeof(bool))
                {
                    prop.SetValue(instance, true);
                }
            }
            catch (ArgumentException)
            {
            }
            catch (System.Reflection.TargetInvocationException)
            {
            }
        }

        return instance;
    }
}
