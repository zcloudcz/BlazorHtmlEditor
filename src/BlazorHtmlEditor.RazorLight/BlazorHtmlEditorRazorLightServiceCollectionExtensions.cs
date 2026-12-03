using BlazorHtmlEditor;
using BlazorHtmlEditor.Services;
using Microsoft.Extensions.DependencyInjection.Extensions;
using RazorLight;

namespace Microsoft.Extensions.DependencyInjection;

public static class BlazorHtmlEditorRazorLightServiceCollectionExtensions
{
    public static IServiceCollection AddBlazorHtmlEditorRazorLight(this IServiceCollection services, Action<BlazorHtmlEditorOptions>? configure = null, Action<RazorLightPreviewOptions>? preview = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddBlazorHtmlEditor(configure);
        var existing = services.LastOrDefault(d => d.ServiceType == typeof(RazorLightPreviewOptions))?.ImplementationInstance as RazorLightPreviewOptions;
        var previewOptions = existing ?? new RazorLightPreviewOptions();
        preview?.Invoke(previewOptions);
        if (existing is null)
        {
            services.AddSingleton(previewOptions);
        }

        services.TryAddSingleton<IRazorLightEngine>(_ => RazorLightEngines.Shared);
        services.TryAddSingleton<IRazorRenderService>(sp => new RazorRenderService(sp.GetRequiredService<IRazorLightEngine>()));
        services.TryAddSingleton<IModelMetadataProvider, ModelMetadataProvider>();
        return services;
    }

    public static IServiceCollection AddBlazorHtmlEditorRazorLight<TModel>(this IServiceCollection services, Func<IServiceProvider, TModel> sampleModel, Action<BlazorHtmlEditorOptions>? configure = null, Action<RazorLightPreviewOptions>? preview = null)
    {
        ArgumentNullException.ThrowIfNull(sampleModel);
        services.AddBlazorHtmlEditorRazorLight(configure, preview);
        services.TryAddScoped<ITemplatePreviewRenderer>(sp => new RazorLightPreviewRenderer<TModel>(sp.GetRequiredService<IRazorLightEngine>(), () => sampleModel(sp)));
        services.TryAddScoped<IPlaceholderProvider>(sp => new ModelPlaceholderProvider<TModel>(sp.GetRequiredService<IModelMetadataProvider>()));
        return services;
    }
}
