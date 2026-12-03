using System.Text;
using BlazorHtmlEditor.Internal;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;

namespace BlazorHtmlEditor.Tests;

public class HtmlCodeEditorTests : EditorContext
{
    [Fact]
    public void T1_parameters_have_spec_defaults_and_are_passed_to_js()
    {
        var cut = Render<HtmlCodeEditor>(p => p.Add(x => x.Value, "<p>x</p>"));

        cut.Instance.Language.ShouldBe("html");
        cut.Instance.Height.ShouldBe("400px");
        cut.Instance.Minimap.ShouldBeFalse();
        cut.Instance.WordWrap.ShouldBeTrue();
        cut.Instance.LineNumbers.ShouldBeTrue();
        cut.Instance.FontSize.ShouldBe(14);
        cut.Instance.DebounceMs.ShouldBe(300);
        cut.Instance.ReadOnly.ShouldBeFalse();

        var create = CreateOptions(ModuleCalls("create").Single());
        create.Language.ShouldBe("html");
        create.Minimap.ShouldBeFalse();
        create.WordWrap.ShouldBeTrue();
        create.LineNumbers.ShouldBeTrue();
        create.FontSize.ShouldBe(14);
        create.DebounceMs.ShouldBe(300);
        create.Value.ShouldBe("<p>x</p>");
        create.WriteSeq.ShouldBe(0);
        create.Theme.ShouldBe("vs");
        create.MonacoBaseUrl.ShouldBeNull();
        cut.Find(".bhe-editor").GetAttribute("style")!.ShouldContain("height:400px");
    }

    [Fact]
    public void T1_changed_parameters_are_pushed_with_update()
    {
        var cut = Render<HtmlCodeEditor>(p => p.Add(x => x.Value, "a"));

        cut.Render(p => p.Add(x => x.Value, "a").Add(x => x.Language, "razor").Add(x => x.FontSize, 18).Add(x => x.MinHeight, "100px"));

        var update = (EditorJsOptions)HandleCalls("update").Single().Arguments[0]!;
        update.Language.ShouldBe("razor");
        update.FontSize.ShouldBe(18);
        cut.Find(".bhe-editor").GetAttribute("style")!.ShouldContain("min-height:100px");
    }

    [Fact]
    public void T1_ReadOnly_is_pushed_to_js_and_fallback_textarea()
    {
        var cut = Render<HtmlCodeEditor>(p => p.Add(x => x.Value, "a").Add(x => x.ReadOnly, true));

        CreateOptions(ModuleCalls("create").Single()).ReadOnly.ShouldBeTrue();
        cut.Find("textarea").HasAttribute("readonly").ShouldBeTrue();

        cut.Render(p => p.Add(x => x.Value, "a").Add(x => x.ReadOnly, false));
        ((EditorJsOptions)HandleCalls("update").Single().Arguments[0]!).ReadOnly.ShouldBeFalse();
        cut.Find("textarea").HasAttribute("readonly").ShouldBeFalse();
    }

    [Fact]
    public async Task F1_11_ReadOnly_InsertAtCursorAsync_and_FormatAsync_do_nothing()
    {
        var cut = Render<HtmlCodeEditor>(p => p.Add(x => x.Value, "a").Add(x => x.ReadOnly, true));

        await cut.InvokeAsync(() => cut.Instance.InsertAtCursorAsync("x"));
        await cut.InvokeAsync(() => cut.Instance.FormatAsync());

        HandleCalls("insert").ShouldBeEmpty();
        HandleCalls("format").ShouldBeEmpty();
        HandleCalls("flush").ShouldBeEmpty();
    }

    [Fact]
    public async Task F1_7_parent_rerender_with_reported_value_does_not_touch_editor()
    {
        var parent = new Parent { Value = "<p>a</p>" };
        var cut = RenderBound(parent);

        await cut.InvokeAsync(() => cut.Instance.OnChanged(0, 1, "<p>ab</p>", 0));
        parent.Changes.ShouldBe(new[] { "<p>ab</p>" });

        SetValueParam(cut, parent.Value);
        SetValueParam(cut, parent.Value);

        HandleCalls("setValue").ShouldBeEmpty();
        HandleCalls("setValueStream").ShouldBeEmpty();
    }

    [Fact]
    public async Task F1_7_parent_rerender_with_last_given_value_does_not_touch_editor()
    {
        var cut = Render<HtmlCodeEditor>(p => p.Add(x => x.Value, "<p>given</p>"));

        await cut.InvokeAsync(() => cut.Instance.OnChanged(0, 1, "<p>given and typed</p>", 0));
        SetValueParam(cut, "<p>given</p>");

        HandleCalls("setValue").ShouldBeEmpty();
    }

    [Fact]
    public void F1_8_real_external_change_writes_once_with_next_sequence()
    {
        var parent = new Parent { Value = "<p>a</p>" };
        var cut = RenderBound(parent);

        SetValueParam(cut, "<p>external</p>");
        SetValueParam(cut, "<p>external</p>");

        var write = HandleCalls("setValue").ShouldHaveSingleItem();
        write.Arguments[0].ShouldBe(1L);
        write.Arguments[1].ShouldBe("<p>external</p>");
        parent.Changes.ShouldBeEmpty();
    }

    [Fact]
    public async Task F1_8_notification_based_on_older_write_is_ignored()
    {
        var parent = new Parent { Value = "<p>a</p>" };
        var cut = RenderBound(parent);

        SetValueParam(cut, "<p>external</p>");
        await cut.InvokeAsync(() => cut.Instance.OnChanged(0, 1, "<p>a typed before the write</p>", 0));

        parent.Changes.ShouldBeEmpty();
        await cut.InvokeAsync(() => cut.Instance.OnChanged(1, 2, "<p>external!</p>", 0));
        parent.Changes.ShouldBe(new[] { "<p>external!</p>" });
    }

    [Fact]
    public async Task F1_7_out_of_order_revisions_are_ignored()
    {
        var parent = new Parent { Value = "a" };
        var cut = RenderBound(parent);

        await cut.InvokeAsync(() => cut.Instance.OnChanged(0, 3, "abc", 0));
        await cut.InvokeAsync(() => cut.Instance.OnChanged(0, 2, "ab", 0));

        parent.Changes.ShouldBe(new[] { "abc" });
    }

    [Fact]
    public async Task F1_9_GetValueAsync_returns_js_content_while_notification_is_pending()
    {
        Handle.Setup<ReadResult>("getInfo", _ => true).SetResult(new ReadResult { Text = "<p>typed</p>" });
        var parent = new Parent { Value = "<p>old</p>" };
        var cut = RenderBound(parent);

        var value = await cut.InvokeAsync(() => cut.Instance.GetValueAsync());

        value.ShouldBe("<p>typed</p>");
        parent.Changes.ShouldBeEmpty();
    }

    [Fact]
    public async Task F1_9_GetValueAsync_throws_on_js_failure_instead_of_returning_stale_value()
    {
        Handle.Setup<ReadResult>("getInfo", _ => true).SetException(new JSException("boom"));
        var cut = Render<HtmlCodeEditor>(p => p.Add(x => x.Value, "<p>old</p>"));

        await Should.ThrowAsync<JSException>(() => cut.InvokeAsync(() => cut.Instance.GetValueAsync()));
    }

    [Fact]
    public async Task F1_10_FlushAsync_raises_ValueChanged_before_it_returns()
    {
        Flush.SetResult(new FlushResult { Seq = 0, Rev = 4, Changed = true, Text = "<p>flushed</p>" });
        var parent = new Parent { Value = "<p>a</p>" };
        var cut = RenderBound(parent);

        await cut.InvokeAsync(() => cut.Instance.FlushAsync());

        parent.Changes.ShouldBe(new[] { "<p>flushed</p>" });
        HandleCalls("flush").Single().Arguments[0].ShouldBe(0L);

        await cut.InvokeAsync(() => cut.Instance.OnChanged(0, 4, "<p>flushed</p>", 0));
        parent.Changes.Count.ShouldBe(1);
    }

    [Fact]
    public async Task F1_11_SetValueAsync_is_an_external_write_without_ValueChanged()
    {
        var parent = new Parent { Value = "<p>a</p>" };
        var cut = RenderBound(parent);

        await cut.InvokeAsync(() => cut.Instance.SetValueAsync("<p>set</p>"));

        HandleCalls("setValue").Single().Arguments[1].ShouldBe("<p>set</p>");
        parent.Changes.ShouldBeEmpty();
        SetValueParam(cut, "<p>a</p>");
        HandleCalls("setValue").Count.ShouldBe(1);
    }

    [Fact]
    public async Task F1_11_InsertAtCursorAsync_and_FormatAsync_are_user_edits_that_raise_ValueChanged()
    {
        Flush.SetResult(new FlushResult { Seq = 0, Rev = 1, Changed = true, Text = "<p>a</p>{{X}}" });
        var parent = new Parent { Value = "<p>a</p>" };
        var cut = RenderBound(parent);

        await cut.InvokeAsync(() => cut.Instance.InsertAtCursorAsync("{{X}}"));
        HandleCalls("insert").Single().Arguments[0].ShouldBe("{{X}}");
        parent.Changes.ShouldBe(new[] { "<p>a</p>{{X}}" });

        Flush.SetResult(new FlushResult { Seq = 0, Rev = 2, Changed = true, Text = "<p>\n  a\n</p>{{X}}" });
        await cut.InvokeAsync(() => cut.Instance.FormatAsync());
        parent.Changes.Last().ShouldBe("<p>\n  a\n</p>{{X}}");
    }

    [Fact]
    public void F1_12_large_values_are_sent_to_js_as_a_stream()
    {
        var large = new string('x', ValueTransport.LargeValueBytes + 1);
        var cut = Render<HtmlCodeEditor>(p => p.Add(x => x.Value, large));

        var create = ModuleCalls("create").Single();
        CreateOptions(create).Value.ShouldBeNull();
        create.Arguments[6].ShouldBeOfType<DotNetStreamReference>();

        SetValueParam(cut, large + "y");
        HandleCalls("setValueStream").Single().Arguments[1].ShouldBeOfType<DotNetStreamReference>();
        HandleCalls("setValue").ShouldBeEmpty();
    }

    [Fact]
    public async Task F1_12_large_values_are_pulled_from_js_as_a_stream()
    {
        var large = "﻿" + string.Concat(Enumerable.Repeat("<td>č 😀</td>\r\n", 3000));
        Handle.Setup<IJSStreamReference>("readStream", _ => true).SetResult(new FakeStreamReference(Encoding.UTF8.GetBytes(large)));
        var parent = new Parent { Value = "a" };
        var cut = RenderBound(parent);

        await cut.InvokeAsync(() => cut.Instance.OnChanged(0, 1, null, 0));

        parent.Changes.ShouldHaveSingleItem().ShouldBe(large);
    }

    [Fact]
    public void F1_12_threshold_is_16_kB_of_utf8()
    {
        ValueTransport.IsLarge(new string('a', 16 * 1024)).ShouldBeFalse();
        ValueTransport.IsLarge(new string('a', 16 * 1024 + 1)).ShouldBeTrue();
        ValueTransport.IsLarge(new string('č', 8 * 1024 + 1)).ShouldBeTrue();
    }

    [Fact]
    public async Task F1_13_amended_without_any_js_module_the_textarea_is_read_only_with_an_error()
    {
        var context = new BunitContext();
        await using var _ = context;
        context.Services.AddSingleton<IJSRuntime>(new ScriptedJSRuntime((_, _) => new JSException("import failed")));
        var errors = new List<EditorError>();
        var changes = new List<string>();
        var cut = context.Render<HtmlCodeEditor>(p => p
            .Add(x => x.Value, "<p>a</p>")
            .Add(x => x.ValueChanged, v => changes.Add(v))
            .Add(x => x.OnError, e => errors.Add(e)));

        cut.WaitForAssertion(() => cut.Instance.IsJsUnavailable.ShouldBeTrue());
        var textarea = cut.Find("textarea.bhe-fallback");
        textarea.GetAttribute("value").ShouldBe("<p>a</p>");
        textarea.HasAttribute("readonly").ShouldBeTrue();
        textarea.HasAttribute("oninput").ShouldBeFalse();
        cut.Find(".bhe-notice.bhe-error").TextContent.ShouldBe(HtmlEditorTexts.Default.EditorUnavailable);
        cut.Find(".bhe-notice.bhe-error").GetAttribute("role").ShouldBe("alert");
        errors.ShouldHaveSingleItem().Code.ShouldBe(EditorErrorCodes.ModuleLoadFailed);

        await Should.ThrowAsync<InvalidOperationException>(() => cut.InvokeAsync(() => cut.Instance.GetValueAsync()));
        await Should.ThrowAsync<InvalidOperationException>(() => cut.InvokeAsync(() => cut.Instance.FlushAsync()));
        await cut.InvokeAsync(() => cut.Instance.InsertAtCursorAsync("x"));
        changes.ShouldBeEmpty();
    }

    [Fact]
    public async Task F1_13_amended_template_editor_save_stops_when_no_js_module_loads()
    {
        var context = new BunitContext();
        await using var _ = context;
        context.Services.AddSingleton<IJSRuntime>(new ScriptedJSRuntime((_, _) => new JSException("import failed")));
        var saved = new List<string>();
        var errors = new List<EditorError>();
        var cut = context.Render<TemplateEditor>(p => p
            .Add(x => x.Value, "<p>a</p>")
            .Add(x => x.ShowSaveButton, true)
            .Add(x => x.OnSave, v => saved.Add(v))
            .Add(x => x.OnError, e => errors.Add(e)));
        cut.WaitForAssertion(() => cut.FindComponent<HtmlCodeEditor>().Instance.IsJsUnavailable.ShouldBeTrue());

        await cut.Find(".bhe-te-save").ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs());

        saved.ShouldBeEmpty();
        errors.ShouldContain(e => e.Code == EditorErrorCodes.ValueSyncFailed);
    }

    [Fact]
    public void F1_14_mixed_line_endings_are_read_only_in_fallback()
    {
        var cut = Render<HtmlCodeEditor>(p => p.Add(x => x.Value, "a\r\nb\nc\n"));

        cut.Find("textarea").HasAttribute("readonly").ShouldBeTrue();
        cut.Markup.ShouldContain(HtmlEditorTexts.Default.MixedLineEndingsReadOnly);
        CreateOptions(ModuleCalls("create").Single()).Value.ShouldBe("a\r\nb\nc\n");
    }

    [Fact]
    public void F1_4_mixed_line_endings_raise_OnWarning()
    {
        var warnings = new List<EditorWarning>();
        var cut = Render<HtmlCodeEditor>(p => p.Add(x => x.Value, "a\r\nb\nc\n").Add(x => x.OnWarning, w => warnings.Add(w)));

        warnings.ShouldHaveSingleItem().Code.ShouldBe(EditorWarningCodes.MixedLineEndings);
        warnings[0].Message.ShouldContain("LF");

        SetValueParam(cut, "x\r\ny\r\nz\n");
        warnings.Count.ShouldBe(2);
        warnings[1].Message.ShouldContain("CRLF");

        SetValueParam(cut, "only\nlf\n");
        warnings.Count.ShouldBe(2);
    }

    [Fact]
    public async Task F1_13_monaco_load_failure_is_reported_and_textarea_stays()
    {
        var errors = new List<EditorError>();
        var cut = Render<HtmlCodeEditor>(p => p.Add(x => x.Value, "a").Add(x => x.OnError, e => errors.Add(e)));

        await cut.InvokeAsync(() => cut.Instance.OnLoadFailed("network"));

        errors.ShouldHaveSingleItem().Code.ShouldBe(EditorErrorCodes.MonacoLoadFailed);
        cut.Find("textarea.bhe-fallback");
        cut.Find(".bhe-notice");
    }

    [Fact]
    public async Task F1_13_textarea_is_removed_after_monaco_is_ready()
    {
        var cut = Render<HtmlCodeEditor>(p => p.Add(x => x.Value, "a"));
        cut.FindAll("textarea").Count.ShouldBe(1);

        await cut.InvokeAsync(() => cut.Instance.OnReady());

        cut.FindAll("textarea").ShouldBeEmpty();
        cut.Instance.IsMonacoReady.ShouldBeTrue();
    }

    [Fact]
    public async Task F1_15_dispose_never_throws_even_when_js_is_gone()
    {
        Handle.SetupVoid("dispose", _ => true).SetException(new JSDisconnectedException("gone"));
        var cut = Render<HtmlCodeEditor>(p => p.Add(x => x.Value, "a"));

        await Should.NotThrowAsync(async () => await cut.Instance.DisposeAsync());
        await Should.NotThrowAsync(async () => await cut.Instance.DisposeAsync());
    }

    [Fact]
    public async Task F1_15_dispose_releases_the_js_instance()
    {
        var cut = Render<HtmlCodeEditor>(p => p.Add(x => x.Value, "a"));

        await cut.Instance.DisposeAsync();

        HandleCalls("dispose").Count.ShouldBe(1);
        await cut.InvokeAsync(() => cut.Instance.OnChanged(0, 1, "late", 0));
    }

    [Fact]
    public async Task F1_15_dispose_during_create_disposes_the_late_instance()
    {
        var context = new BunitContext();
        await using var _ = context;
        var pendingCreate = new TaskCompletionSource<IJSObjectReference>();
        var module = new ScriptedModule((id, _) => id == "create" ? pendingCreate.Task : null);
        context.Services.AddSingleton<IJSRuntime>(new ScriptedJSRuntime((_, _) => module));
        var cut = context.Render<HtmlCodeEditor>(p => p.Add(x => x.Value, "a"));

        await cut.Instance.DisposeAsync();
        var late = new FakeJSObjectReference();
        pendingCreate.SetResult(late);

        await late.Disposed.Task.WaitAsync(TimeSpan.FromSeconds(5));
        late.Calls.ShouldContain("dispose");
        module.Calls.ShouldContain("disposeInstance");
    }

    [Fact]
    public void F1_16_two_editors_get_independent_instances()
    {
        Render<HtmlCodeEditor>(p => p.Add(x => x.Value, "a"));
        Render<HtmlCodeEditor>(p => p.Add(x => x.Value, "b"));

        var creates = ModuleCalls("create");
        creates.Count.ShouldBe(2);
        CreateOptions(creates[0]).Value.ShouldBe("a");
        CreateOptions(creates[1]).Value.ShouldBe("b");
    }

    [Fact]
    public void F4_2_module_is_imported_lazily_from_content_path()
    {
        EditorModule.Path.ShouldBe("./_content/BlazorHtmlEditor/js/editor.js");
        JSInterop.Invocations.ShouldBeEmpty();

        Render<HtmlCodeEditor>(p => p.Add(x => x.Value, "a"));

        JSInterop.Invocations["import"].Single().Arguments[0].ShouldBe(EditorModule.Path);
    }

    [Fact]
    public void F4_1_cdn_source_is_passed_to_js_and_local_is_default()
    {
        Services.AddBlazorHtmlEditor(o =>
        {
            o.MonacoSource = MonacoSource.Cdn("https://cdn.example.com/monaco-editor@0.58.0/min/");
            o.Theme = EditorTheme.Auto;
        });

        Render<HtmlCodeEditor>(p => p.Add(x => x.Value, "a"));

        var create = CreateOptions(ModuleCalls("create").Single());
        create.MonacoBaseUrl.ShouldBe("https://cdn.example.com/monaco-editor@0.58.0/min");
        create.Theme.ShouldBe("auto");
        new BlazorHtmlEditorOptions().MonacoSource.ShouldBe(MonacoSource.Local);
    }

    [Fact]
    public void F4_4_dark_theme_option_maps_to_vs_dark()
    {
        Services.AddBlazorHtmlEditor(o => o.Theme = EditorTheme.Dark);

        Render<HtmlCodeEditor>(p => p.Add(x => x.Value, "a"));

        CreateOptions(ModuleCalls("create").Single()).Theme.ShouldBe("vs-dark");
    }

    [Fact]
    public void F2_4_placeholders_parameter_wins_over_provider()
    {
        Services.AddSingleton<IPlaceholderProvider>(new FakePlaceholderProvider(new PlaceholderInfo("FromProvider")));

        Render<HtmlCodeEditor>(p => p.Add(x => x.Value, "a").Add(x => x.Placeholders, new[] { new PlaceholderInfo("FromParameter") }));

        var config = (PlaceholderJsConfig)HandleCalls("setPlaceholders").Single().Arguments[0]!;
        config.Items.Select(i => i.Key).ShouldBe(new[] { "FromParameter" });
        config.Syntax.Open.ShouldBe("{{");
        config.Syntax.IgnoredPrefixes.ShouldBe(new[] { "#", "/", "^", "else" });
    }

    [Fact]
    public void F2_4_provider_is_used_without_parameter()
    {
        Services.AddSingleton<IPlaceholderProvider>(new FakePlaceholderProvider(new PlaceholderInfo("FromProvider")));

        var cut = Render<HtmlCodeEditor>(p => p.Add(x => x.Value, "a").Add(x => x.Language, "razor"));

        var config = (PlaceholderJsConfig)HandleCalls("setPlaceholders").Single().Arguments[0]!;
        config.Items.Select(i => i.Key).ShouldBe(new[] { "FromProvider" });
        config.Syntax.Open.ShouldBe("@Model.");
        config.Syntax.Close.ShouldBe(string.Empty);
        cut.Instance.EffectivePlaceholders!.Single().Key.ShouldBe("FromProvider");
    }

    [Fact]
    public void F2_4_no_parameter_and_no_provider_means_no_completion_and_no_markers()
    {
        var cut = Render<HtmlCodeEditor>(p => p.Add(x => x.Value, "a"));

        HandleCalls("setPlaceholders").Single().Arguments[0].ShouldBeNull();
        cut.Instance.EffectivePlaceholders.ShouldBeNull();
    }

    [Fact]
    public void F2_3_unknown_placeholder_message_is_localizable()
    {
        Render<HtmlCodeEditor>(p => p
            .Add(x => x.Value, "a")
            .Add(x => x.Placeholders, new[] { new PlaceholderInfo("A") })
            .Add(x => x.Texts, new HtmlEditorTexts { UnknownPlaceholder = "Neznámý: {0}" }));

        ((PlaceholderJsConfig)HandleCalls("setPlaceholders").Single().Arguments[0]!).Message.ShouldBe("Neznámý: {0}");
    }

    [Fact]
    public void N2_editor_has_aria_label_and_visible_tab_focus_hint()
    {
        var cut = Render<HtmlCodeEditor>(p => p.Add(x => x.Value, "a").Add(x => x.AriaLabel, "Invoice template"));

        CreateOptions(ModuleCalls("create").Single()).AriaLabel.ShouldBe("Invoice template");
        cut.Find("textarea").GetAttribute("aria-label").ShouldBe("Invoice template");
        cut.Find(".bhe-hint").TextContent.ShouldContain("Ctrl+M");
    }

    [Fact]
    public void F5_1_texts_come_from_options_and_can_be_overridden_per_component()
    {
        Services.AddBlazorHtmlEditor(o => o.Texts = new HtmlEditorTexts { TabFocusHint = "Ctrl+M přepíná Tab", EditorAriaLabel = "Editor šablony" });

        var fromOptions = Render<HtmlCodeEditor>(p => p.Add(x => x.Value, "a"));
        fromOptions.Find(".bhe-hint").TextContent.ShouldBe("Ctrl+M přepíná Tab");
        fromOptions.Find("textarea").GetAttribute("aria-label").ShouldBe("Editor šablony");

        var perComponent = Render<HtmlCodeEditor>(p => p.Add(x => x.Value, "a").Add(x => x.Texts, new HtmlEditorTexts { TabFocusHint = "Own hint" }));
        perComponent.Find(".bhe-hint").TextContent.ShouldBe("Own hint");
    }

    [Fact]
    public async Task F1_17_errors_go_to_ILogger_of_HtmlCodeEditor()
    {
        var logger = new ListLoggerProvider();
        Services.AddLogging(b => b.AddProvider(logger));
        var cut = Render<HtmlCodeEditor>(p => p.Add(x => x.Value, "a"));

        await cut.InvokeAsync(() => cut.Instance.OnLoadFailed("blocked"));

        logger.Entries.ShouldContain(e => e.Category == typeof(HtmlCodeEditor).FullName && e.Level == LogLevel.Error && e.Message.Contains("blocked"));
    }
}
