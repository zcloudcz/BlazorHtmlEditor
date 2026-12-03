namespace BlazorHtmlEditor;

public sealed record PlaceholderInfo(string Key, string? Description = null, string? Group = null, string? Example = null);

public sealed record PlaceholderSyntax(string Open, string Close, string KeyPattern = "[A-Za-z_][A-Za-z0-9_.]*", IReadOnlyList<string>? IgnoredPrefixes = null)
{
    public static PlaceholderSyntax Mustache { get; } = new("{{", "}}", IgnoredPrefixes: new[] { "#", "/", "^", "else" });

    public static PlaceholderSyntax Razor { get; } = new("@Model.", "");

    public string Format(string key) => Open + key + Close;
}

public interface IPlaceholderProvider
{
    Task<IReadOnlyList<PlaceholderInfo>> GetPlaceholdersAsync(CancellationToken ct);
}
