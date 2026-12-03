using BlazorHtmlEditor.Models;

namespace BlazorHtmlEditor.Services;

public sealed class ModelPlaceholderProvider<TModel> : IPlaceholderProvider
{
    private readonly IModelMetadataProvider _metadata;
    private readonly int _maxDepth;

    public ModelPlaceholderProvider()
        : this(new ModelMetadataProvider())
    {
    }

    public ModelPlaceholderProvider(IModelMetadataProvider metadata, int maxDepth = 3)
    {
        _metadata = metadata ?? throw new ArgumentNullException(nameof(metadata));
        _maxDepth = maxDepth;
    }

    public Task<IReadOnlyList<PlaceholderInfo>> GetPlaceholdersAsync(CancellationToken ct) =>
        Task.FromResult(GetPlaceholders());

    public IReadOnlyList<PlaceholderInfo> GetPlaceholders()
    {
        var meta = _metadata.GetModelMetadata(typeof(TModel), _maxDepth);
        var descriptions = _metadata.GetProperties(typeof(TModel))
            .Where(p => !string.IsNullOrEmpty(p.Description))
            .ToDictionary(p => p.Name, p => p.Description, StringComparer.Ordinal);
        var result = new List<PlaceholderInfo>();
        Flatten(meta.Properties, null, descriptions, result);
        return result;
    }

    private static void Flatten(IReadOnlyList<ModelProp> props, string? group, IReadOnlyDictionary<string, string> descriptions, List<PlaceholderInfo> result)
    {
        foreach (var prop in props)
        {
            var key = prop.Path ?? prop.Name;
            var description = group is null && descriptions.TryGetValue(prop.Name, out var d)
                ? d
                : prop.Display != prop.Name ? prop.Display : prop.ClrType;
            result.Add(new PlaceholderInfo(key, description, group));
            if (prop.Children is { Count: > 0 } children)
            {
                Flatten(children, key, descriptions, result);
            }
        }
    }
}
