using System.Collections;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Reflection;
using BlazorHtmlEditor.Models;

namespace BlazorHtmlEditor.Services;

public class ModelMetadataProvider : IModelMetadataProvider
{
    public IEnumerable<ModelPropertyInfo> GetProperties(Type modelType)
    {
        if (modelType == null)
            yield break;

        var properties = modelType.GetProperties(BindingFlags.Public | BindingFlags.Instance);

        foreach (var prop in properties)
        {
            var displayName = prop.GetCustomAttribute<DisplayNameAttribute>()?.DisplayName
                           ?? prop.GetCustomAttribute<DisplayAttribute>()?.Name
                           ?? prop.Name;

            var description = prop.GetCustomAttribute<DescriptionAttribute>()?.Description
                           ?? prop.GetCustomAttribute<DisplayAttribute>()?.Description
                           ?? string.Empty;

            var isCollection = typeof(IEnumerable).IsAssignableFrom(prop.PropertyType)
                            && prop.PropertyType != typeof(string);

            var isComplex = !prop.PropertyType.IsPrimitive
                         && !prop.PropertyType.IsValueType
                         && prop.PropertyType != typeof(string)
                         && !isCollection;

            yield return new ModelPropertyInfo
            {
                Name = prop.Name,
                DisplayName = displayName,
                TypeName = GetFriendlyTypeName(prop.PropertyType),
                Description = description,
                RazorExpression = GetRazorExpression(prop.Name),
                IsCollection = isCollection,
                IsComplex = isComplex
            };
        }
    }

    public TemplateModelMeta GetModelMetadata(Type modelType, int maxDepth = 3)
    {
        if (modelType == null)
            throw new ArgumentNullException(nameof(modelType));

        var properties = GetModelProps(modelType, "", 0, maxDepth, new HashSet<Type>());

        return new TemplateModelMeta(
            TypeName: modelType.FullName ?? modelType.Name,
            Properties: properties
        );
    }

    public string GetRazorExpression(string propertyName)
    {
        return $"@Model.{propertyName}";
    }

    private List<ModelProp> GetModelProps(Type type, string pathPrefix, int currentDepth, int maxDepth, HashSet<Type> visitedTypes)
    {
        var result = new List<ModelProp>();

        if (currentDepth >= maxDepth || visitedTypes.Contains(type))
            return result;

        visitedTypes.Add(type);

        var properties = type.GetProperties(BindingFlags.Public | BindingFlags.Instance);

        foreach (var prop in properties)
        {
            var displayName = prop.GetCustomAttribute<DisplayNameAttribute>()?.DisplayName
                           ?? prop.GetCustomAttribute<DisplayAttribute>()?.Name
                           ?? prop.Name;

            var isCollection = typeof(IEnumerable).IsAssignableFrom(prop.PropertyType)
                            && prop.PropertyType != typeof(string);

            var isComplex = !prop.PropertyType.IsPrimitive
                         && !prop.PropertyType.IsValueType
                         && prop.PropertyType != typeof(string)
                         && !isCollection;

            var path = string.IsNullOrEmpty(pathPrefix)
                ? prop.Name
                : $"{pathPrefix}.{prop.Name}";

            List<ModelProp>? children = null;
            if (isComplex && currentDepth + 1 < maxDepth)
            {
                var childVisited = new HashSet<Type>(visitedTypes);
                children = GetModelProps(prop.PropertyType, path, currentDepth + 1, maxDepth, childVisited);

                if (children.Count > 0)
                {
                    isComplex = true;
                }
            }

            result.Add(new ModelProp(
                Name: prop.Name,
                ClrType: GetFriendlyTypeName(prop.PropertyType),
                DisplayName: displayName,
                Path: path,
                IsCollection: isCollection,
                IsComplex: isComplex,
                Children: children?.AsReadOnly()
            ));
        }

        return result;
    }

    private static string GetFriendlyTypeName(Type type)
    {
        if (type == typeof(string)) return "string";
        if (type == typeof(int)) return "int";
        if (type == typeof(long)) return "long";
        if (type == typeof(bool)) return "bool";
        if (type == typeof(DateTime)) return "DateTime";
        if (type == typeof(decimal)) return "decimal";
        if (type == typeof(double)) return "double";
        if (type == typeof(float)) return "float";

        if (type.IsGenericType)
        {
            var genericTypeName = type.Name.Split('`')[0];
            var genericArgs = string.Join(", ", type.GetGenericArguments().Select(GetFriendlyTypeName));
            return $"{genericTypeName}<{genericArgs}>";
        }

        return type.Name;
    }
}
