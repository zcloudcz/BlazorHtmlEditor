namespace BlazorHtmlEditor;

public sealed record EditorError(string Code, string Message, Exception? Exception = null);

public sealed record EditorWarning(string Code, string Message);

public static class EditorErrorCodes
{
    public const string ModuleLoadFailed = "ModuleLoadFailed";
    public const string EditorCreateFailed = "EditorCreateFailed";
    public const string MonacoLoadFailed = "MonacoLoadFailed";
    public const string ValueSyncFailed = "ValueSyncFailed";
}

public static class EditorWarningCodes
{
    public const string MixedLineEndings = "MixedLineEndings";
}
