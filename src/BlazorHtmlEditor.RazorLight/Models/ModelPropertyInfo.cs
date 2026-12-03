namespace BlazorHtmlEditor.Models;

public class ModelPropertyInfo
{
    public string Name { get; set; } = string.Empty;

    public string DisplayName { get; set; } = string.Empty;

    public string TypeName { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public string RazorExpression { get; set; } = string.Empty;

    public bool IsCollection { get; set; }

    public bool IsComplex { get; set; }
}
