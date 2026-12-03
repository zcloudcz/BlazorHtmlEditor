using BlazorHtmlEditor;

namespace Microsoft.Extensions.DependencyInjection;

public static class BlazorHtmlEditorServiceCollectionExtensions
{
    public static IServiceCollection AddBlazorHtmlEditor(this IServiceCollection services, Action<BlazorHtmlEditorOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        var existing = services.LastOrDefault(d => d.ServiceType == typeof(BlazorHtmlEditorOptions))?.ImplementationInstance as BlazorHtmlEditorOptions;
        var options = existing ?? new BlazorHtmlEditorOptions();
        configure?.Invoke(options);
        if (existing is null)
        {
            services.Add(new ServiceDescriptor(typeof(BlazorHtmlEditorOptions), options));
        }

        return services;
    }
}
