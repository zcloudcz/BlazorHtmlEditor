using BlazorHtmlEditor.Internal;
namespace BlazorHtmlEditor.Tests;

public class RazorCodeEditorTests : EditorContext
{
    [Fact]
    public void P3_wrapper_is_obsolete_with_BHE0001()
    {
        var attribute = typeof(RazorCodeEditor).GetCustomAttributes(typeof(ObsoleteAttribute), false).Cast<ObsoleteAttribute>().Single();

        attribute.DiagnosticId.ShouldBe("BHE0001");
    }

    [Fact]
    public async Task P3_wrapper_maps_parameters_and_methods_to_HtmlCodeEditor_with_razor_language()
    {
        Handle.Setup<ReadResult>("getInfo", _ => true).SetResult(new ReadResult { Text = "@Model.Name!" });
        var changes = new List<string>();
        var cut = Render<RazorCodeEditor>(p => p
            .Add(x => x.Code, "@Model.Name")
            .Add(x => x.EditorId, "my-editor")
            .Add(x => x.OnCodeChanged, v => changes.Add(v)));

        cut.Find("#my-editor");
        var inner = cut.FindComponent<HtmlCodeEditor>().Instance;
        inner.Language.ShouldBe("razor");
        inner.Value.ShouldBe("@Model.Name");

        await cut.InvokeAsync(() => inner.OnChanged(0, 1, "@Model.Name!", 0));
        changes.ShouldBe(new[] { "@Model.Name!" });

        (await cut.InvokeAsync(() => cut.Instance.GetValue())).ShouldBe("@Model.Name!");
        await cut.InvokeAsync(() => cut.Instance.SetValue("@Model.Other"));
        HandleCalls("setValue").Single().Arguments[1].ShouldBe("@Model.Other");
        await cut.InvokeAsync(() => cut.Instance.InsertTextAtCursor("@Model.X"));
        HandleCalls("insert").Single().Arguments[0].ShouldBe("@Model.X");
        await cut.InvokeAsync(() => cut.Instance.FocusEditor());
        HandleCalls("focus").Count.ShouldBe(1);
    }
}
