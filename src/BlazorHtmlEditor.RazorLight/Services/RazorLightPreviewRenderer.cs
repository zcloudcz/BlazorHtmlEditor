using RazorLight;
using RazorLight.Compilation;

namespace BlazorHtmlEditor.Services;

public sealed class RazorLightPreviewRenderer<TModel> : ITemplatePreviewRenderer
{
    private readonly IRazorLightEngine _engine;
    private readonly Func<TModel> _modelFactory;

    public RazorLightPreviewRenderer(Func<TModel> modelFactory)
        : this(RazorLightEngines.Shared, modelFactory)
    {
    }

    public RazorLightPreviewRenderer(IRazorLightEngine engine, Func<TModel> modelFactory)
    {
        _engine = engine ?? throw new ArgumentNullException(nameof(engine));
        _modelFactory = modelFactory ?? throw new ArgumentNullException(nameof(modelFactory));
    }

    public async Task<PreviewResult> RenderAsync(string template, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (string.IsNullOrWhiteSpace(template))
        {
            return PreviewResult.FromHtml(string.Empty);
        }

        try
        {
            var model = _modelFactory();
            var html = await Task.Run(() => _engine.CompileRenderStringAsync(RazorLightEngines.TemplateKey(template), template, model), ct);
            ct.ThrowIfCancellationRequested();
            return PreviewResult.FromHtml(html);
        }
        catch (TemplateCompilationException ex)
        {
            var errors = ex.CompilationErrors is { Count: > 0 } list ? list.ToList() : new List<string> { ex.Message };
            return new PreviewResult(string.Empty, errors);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return new PreviewResult(string.Empty, new[] { ex.Message });
        }
    }
}
