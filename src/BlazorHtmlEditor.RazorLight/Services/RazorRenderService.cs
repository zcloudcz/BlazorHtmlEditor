using RazorLight;

namespace BlazorHtmlEditor.Services;

public class RazorRenderService : IRazorRenderService
{
    private readonly IRazorLightEngine _engine;

    public RazorRenderService()
        : this(RazorLightEngines.Shared)
    {
    }

    public RazorRenderService(IRazorLightEngine engine)
    {
        _engine = engine ?? throw new ArgumentNullException(nameof(engine));
    }

    public async Task<string> RenderAsync<TModel>(string razorTemplate, TModel model)
    {
        if (string.IsNullOrWhiteSpace(razorTemplate))
        {
            return string.Empty;
        }

        try
        {
            return await _engine.CompileRenderStringAsync(RazorLightEngines.TemplateKey(razorTemplate), razorTemplate, model);
        }
        catch (Exception ex)
        {
            return $@"
<div style='padding: 20px; background: #fff5f5; border: 2px solid #fc8181; border-radius: 8px; font-family: monospace;'>
    <h3 style='color: #c53030; margin-top: 0;'>Razor Compilation Error</h3>
    <pre style='white-space: pre-wrap; color: #333;'>{System.Net.WebUtility.HtmlEncode(ex.Message)}</pre>
</div>";
        }
    }
}
