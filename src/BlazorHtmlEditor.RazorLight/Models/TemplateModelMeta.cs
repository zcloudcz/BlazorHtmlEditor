namespace BlazorHtmlEditor.Models;

public record TemplateModelMeta(
    string TypeName,
    IReadOnlyList<ModelProp> Properties
);

public record ModelProp(
    string Name,
    string ClrType,
    string? DisplayName = null,
    string? Path = null,
    bool IsCollection = false,
    bool IsComplex = false,
    IReadOnlyList<ModelProp>? Children = null
)
{
    public string RazorExpression => $"@Model.{Path ?? Name}";

    public string Display => DisplayName ?? Name;
}
