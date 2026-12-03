namespace BlazorHtmlEditor;

public sealed record HtmlEditorTexts
{
    public static HtmlEditorTexts Default { get; } = new();

    public string EditorAriaLabel { get; init; } = "HTML code editor";

    public string TabFocusHint { get; init; } = "Press Ctrl+M to toggle whether the Tab key moves focus out of the editor.";

    public string EditorLoadFailed { get; init; } = "The code editor could not be loaded. A plain text field is used instead.";

    public string EditorUnavailable { get; init; } = "The editor could not be loaded. The content is shown read-only and changes cannot be saved.";

    public string MixedLineEndingsReadOnly { get; init; } = "This document has mixed line endings and is read-only until the code editor is loaded.";

    public string MixedLineEndingsWarning { get; init; } = "The document has mixed line endings. The editor uses {0} for the whole document.";

    public string PlaceholdersTitle { get; init; } = "Placeholders";

    public string PlaceholderSearch { get; init; } = "Search placeholders";

    public string PlaceholderOtherGroup { get; init; } = "Other";

    public string NoPlaceholders { get; init; } = "No placeholders found.";

    public string UnknownPlaceholder { get; init; } = "Unknown placeholder: {0}";

    public string CodeTab { get; init; } = "Code";

    public string PreviewTab { get; init; } = "Preview";

    public string RefreshPreview { get; init; } = "Refresh";

    public string Save { get; init; } = "Save";

    public string DesktopWidth { get; init; } = "Desktop";

    public string PhoneWidth { get; init; } = "Phone";

    public string PreviewTitle { get; init; } = "Template preview";

    public string PreviewErrors { get; init; } = "Preview errors";

    public string PreviewFailed { get; init; } = "Preview rendering failed: {0}";

    public string ViewSwitch { get; init; } = "View";

    public string PreviewWidth { get; init; } = "Preview width";
}
