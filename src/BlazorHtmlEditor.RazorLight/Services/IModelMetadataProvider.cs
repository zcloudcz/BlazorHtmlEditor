using BlazorHtmlEditor.Models;

namespace BlazorHtmlEditor.Services;

public interface IModelMetadataProvider
{
    IEnumerable<ModelPropertyInfo> GetProperties(Type modelType);

    TemplateModelMeta GetModelMetadata(Type modelType, int maxDepth = 3);

    string GetRazorExpression(string propertyName);
}
