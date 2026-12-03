using BlazorHtmlEditor.Internal;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace BlazorHtmlEditor.Tests;

public class TemplateEditorTests : EditorContext
{
    private sealed class ControlledRenderer : ITemplatePreviewRenderer
    {
        public List<(string Template, CancellationToken Token, TaskCompletionSource<PreviewResult> Result)> Requests { get; } = new();

        public Task<PreviewResult> RenderAsync(string template, CancellationToken ct)
        {
            var tcs = new TaskCompletionSource<PreviewResult>(TaskCreationOptions.RunContinuationsAsynchronously);
            Requests.Add((template, ct, tcs));
            return tcs.Task;
        }
    }

    private sealed class ThrowingRenderer : ITemplatePreviewRenderer
    {
        public Task<PreviewResult> RenderAsync(string template, CancellationToken ct) => throw new InvalidOperationException("renderer crashed");
    }

    private sealed class EchoRenderer : ITemplatePreviewRenderer
    {
        public Task<PreviewResult> RenderAsync(string template, CancellationToken ct) => Task.FromResult(new PreviewResult("<b>rendered</b>" + template, new[] { "warning one" }));
    }

    [Fact]
    public void F3_1_code_left_preview_right_with_switch_and_placeholder_sidebar()
    {
        var cut = Render<TemplateEditor>(p => p
            .Add(x => x.Value, "<p>{{A}}</p>")
            .Add(x => x.Placeholders, new[] { new PlaceholderInfo("A") })
            .Add(x => x.PreviewRenderer, new EchoRenderer()));

        var body = cut.Find(".bhe-te-body");
        body.Children[0].ClassList.ShouldContain("bhe-te-code");
        body.Children[1].ClassList.ShouldContain("bhe-te-preview");
        cut.Find(".bhe-te-switch").QuerySelectorAll("button").Select(b => b.TextContent).ShouldBe(new[] { "Code", "Preview" });
        cut.Find(".bhe-te-sidebar .bhe-panel");
        cut.Find(".bhe-template-editor").ClassList.ShouldContain("bhe-pane-code");

        cut.Find(".bhe-te-tab-preview").Click();
        cut.Find(".bhe-template-editor").ClassList.ShouldContain("bhe-pane-preview");
    }

    [Fact]
    public void F3_1_placeholder_panel_is_optional()
    {
        var cut = Render<TemplateEditor>(p => p.Add(x => x.Value, "a").Add(x => x.ShowPlaceholderPanel, false));

        cut.FindAll(".bhe-panel").ShouldBeEmpty();
    }

    [Fact]
    public async Task F3_2_only_the_latest_request_is_shown_even_if_an_older_one_answers_later()
    {
        var renderer = new ControlledRenderer();
        var cut = Render<TemplateEditor>(p => p.Add(x => x.Value, "v0").Add(x => x.PreviewRenderer, renderer));
        renderer.Requests.Count.ShouldBe(1);

        await cut.InvokeAsync(() => { _ = cut.Instance.RefreshPreviewAsync(); });
        renderer.Requests.Count.ShouldBe(2);
        renderer.Requests[0].Token.IsCancellationRequested.ShouldBeTrue();
        renderer.Requests[1].Token.IsCancellationRequested.ShouldBeFalse();

        renderer.Requests[1].Result.SetResult(PreviewResult.FromHtml("new"));
        cut.WaitForAssertion(() => cut.Instance.PreviewHtml.ShouldBe("new"));

        renderer.Requests[0].Result.SetResult(PreviewResult.FromHtml("old"));
        await Task.Delay(50);
        cut.Instance.PreviewHtml.ShouldBe("new");
        ModuleCalls("setPreview").Last().Arguments[1].ShouldBe("new");
    }

    [Fact]
    public async Task F3_2_preview_refreshes_after_the_delay_following_an_edit()
    {
        var renderer = new ControlledRenderer();
        var parent = new List<string>();
        var cut = Render<TemplateEditor>(p => p
            .Add(x => x.Value, "v0")
            .Add(x => x.PreviewDelayMs, 100)
            .Add(x => x.ValueChanged, v => parent.Add(v))
            .Add(x => x.PreviewRenderer, renderer));
        renderer.Requests[0].Result.SetResult(PreviewResult.FromHtml("v0"));

        var editor = cut.FindComponent<HtmlCodeEditor>();
        await cut.InvokeAsync(() => editor.Instance.OnChanged(0, 1, "v1", 0));
        await cut.InvokeAsync(() => editor.Instance.OnChanged(0, 2, "v12", 0));
        renderer.Requests.Count.ShouldBe(1);

        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (renderer.Requests.Count < 2 && DateTime.UtcNow < deadline)
        {
            await Task.Delay(20);
        }

        renderer.Requests.Count.ShouldBe(2);
        renderer.Requests[1].Template.ShouldBe("v12");
        parent.ShouldBe(new[] { "v1", "v12" });
    }

    [Fact]
    public void F3_2_default_preview_delay_is_800_ms()
    {
        new TemplateEditor().PreviewDelayMs.ShouldBe(800);
    }

    [Fact]
    public void F3_5_errors_are_shown_above_the_preview()
    {
        var cut = Render<TemplateEditor>(p => p.Add(x => x.Value, "x").Add(x => x.PreviewRenderer, new EchoRenderer()));

        cut.WaitForAssertion(() => cut.Find(".bhe-te-errors li").TextContent.ShouldBe("warning one"));
        var classes = cut.Find(".bhe-te-preview").Children.Select(c => c.ClassName).Where(c => !string.IsNullOrEmpty(c)).ToList();
        classes.IndexOf("bhe-te-errors").ShouldBeLessThan(classes.IndexOf("bhe-preview-frame"));
        classes.IndexOf("bhe-te-errors").ShouldBe(0);
    }

    [Fact]
    public async Task F3_5_renderer_exception_is_shown_and_editor_keeps_working()
    {
        var changes = new List<string>();
        var cut = Render<TemplateEditor>(p => p
            .Add(x => x.Value, "x")
            .Add(x => x.ValueChanged, v => changes.Add(v))
            .Add(x => x.PreviewRenderer, new ThrowingRenderer()));

        cut.WaitForAssertion(() => cut.Find(".bhe-te-errors li").TextContent.ShouldContain("renderer crashed"));
        var editor = cut.FindComponent<HtmlCodeEditor>();
        await cut.InvokeAsync(() => editor.Instance.OnChanged(0, 1, "xy", 0));
        changes.ShouldBe(new[] { "xy" });
    }

    [Fact]
    public void F3_6_preview_output_is_never_written_into_the_editor()
    {
        var cut = Render<TemplateEditor>(p => p.Add(x => x.Value, "x").Add(x => x.PreviewRenderer, new EchoRenderer()));

        cut.WaitForAssertion(() => cut.Instance.PreviewHtml.ShouldBe("<b>rendered</b>x"));
        HandleCalls("setValue").ShouldBeEmpty();
        HandleCalls("setValueStream").ShouldBeEmpty();
    }

    [Fact]
    public void F3_7_without_renderer_the_preview_pane_is_hidden()
    {
        var cut = Render<TemplateEditor>(p => p.Add(x => x.Value, "x"));

        cut.FindAll(".bhe-te-preview").ShouldBeEmpty();
        cut.FindAll(".bhe-te-switch").ShouldBeEmpty();
        cut.FindAll(".bhe-te-refresh").ShouldBeEmpty();
        cut.FindAll("iframe").ShouldBeEmpty();
    }

    [Fact]
    public void F3_7_registered_renderer_is_used()
    {
        Services.AddSingleton<ITemplatePreviewRenderer>(new EchoRenderer());

        var cut = Render<TemplateEditor>(p => p.Add(x => x.Value, "x"));

        cut.Find(".bhe-te-preview");
    }

    [Fact]
    public void F3_4_device_buttons_switch_preview_width()
    {
        var cut = Render<TemplateEditor>(p => p.Add(x => x.Value, "x").Add(x => x.PreviewRenderer, new EchoRenderer()));

        cut.Find(".bhe-te-phone").Click();
        cut.Find("iframe").GetAttribute("style")!.ShouldContain("width:375px");
        cut.Find(".bhe-te-phone").GetAttribute("aria-pressed").ShouldBe("true");
        cut.Find(".bhe-te-desktop").Click();
        cut.Find("iframe").GetAttribute("style")!.ShouldContain("width:600px");
    }

    [Fact]
    public void F1_10_save_flushes_the_editor_first()
    {
        Flush.SetResult(new FlushResult { Seq = 0, Rev = 1, Changed = true, Text = "<p>typed just now</p>" });
        var saved = new List<string>();
        var cut = Render<TemplateEditor>(p => p
            .Add(x => x.Value, "<p>old</p>")
            .Add(x => x.ShowSaveButton, true)
            .Add(x => x.OnSave, v => saved.Add(v)));

        cut.Find(".bhe-te-save").Click();

        HandleCalls("flush").Count.ShouldBe(1);
        saved.ShouldBe(new[] { "<p>typed just now</p>" });
    }

    [Fact]
    public void F5_1_template_editor_texts_are_overridable()
    {
        var texts = new HtmlEditorTexts { CodeTab = "Kód", PreviewTab = "Náhled", RefreshPreview = "Obnovit", Save = "Uložit" };
        var cut = Render<TemplateEditor>(p => p
            .Add(x => x.Value, "x")
            .Add(x => x.ShowSaveButton, true)
            .Add(x => x.Texts, texts)
            .Add(x => x.PreviewRenderer, new EchoRenderer()));

        cut.Find(".bhe-te-tab-code").TextContent.ShouldBe("Kód");
        cut.Find(".bhe-te-tab-preview").TextContent.ShouldBe("Náhled");
        cut.Find(".bhe-te-refresh").TextContent.ShouldBe("Obnovit");
        cut.Find(".bhe-te-save").TextContent.ShouldBe("Uložit");
    }
}
