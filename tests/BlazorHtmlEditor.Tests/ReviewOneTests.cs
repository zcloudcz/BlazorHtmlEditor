using System.Diagnostics;
using System.Text;
using BlazorHtmlEditor.Internal;
using BlazorHtmlEditor.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;

namespace BlazorHtmlEditor.Tests;

public class ReviewOneTests : EditorContext
{
    private sealed class PausedProvider : IPlaceholderProvider
    {
        public TaskCompletionSource<IReadOnlyList<PlaceholderInfo>> Result { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public CancellationToken Token { get; private set; }

        public int Calls { get; private set; }

        public Task<IReadOnlyList<PlaceholderInfo>> GetPlaceholdersAsync(CancellationToken ct)
        {
            Calls++;
            Token = ct;
            return Result.Task;
        }
    }

    private sealed class CountingRenderer : ITemplatePreviewRenderer
    {
        public List<(string Template, long At)> Calls { get; } = new();

        public Stopwatch Clock { get; } = Stopwatch.StartNew();

        public Task<PreviewResult> RenderAsync(string template, CancellationToken ct)
        {
            lock (Calls)
            {
                Calls.Add((template, Clock.ElapsedMilliseconds));
            }

            return Task.FromResult(PreviewResult.FromHtml(template));
        }

        public int Count
        {
            get
            {
                lock (Calls)
                {
                    return Calls.Count;
                }
            }
        }
    }

    private static async Task WaitUntilAsync(Func<bool> condition, int timeoutMs = 5000)
    {
        var sw = Stopwatch.StartNew();
        while (!condition())
        {
            if (sw.ElapsedMilliseconds > timeoutMs)
            {
                throw new TimeoutException("Condition was not met.");
            }

            await Task.Delay(10);
        }
    }

    [Fact]
    public async Task F1_8_reentrant_external_writes_keep_sequence_and_payload_together()
    {
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var cut = Render<HtmlCodeEditor>(p => p
            .Add(x => x.Value, "a")
            .Add(x => x.OnWarning, async _ => await gate.Task));

        var first = cut.InvokeAsync(() => cut.Instance.SetValueAsync("m\r\nixed\n"));
        var second = cut.InvokeAsync(() => cut.Instance.SetValueAsync("<p>B</p>"));
        await second;
        gate.SetResult();
        await first;

        var writes = HandleCalls("setValue").Select(c => ((long)c.Arguments[0]!, (string)c.Arguments[1]!)).ToList();
        writes.ShouldBe(new[] { (1L, "m\r\nixed\n"), (2L, "<p>B</p>") });
    }

    [Fact]
    public async Task F1_7_parameter_write_paused_in_OnWarning_is_superseded_by_a_newer_parameter()
    {
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var warnings = 0;
        var cut = Render<HtmlCodeEditor>(p => p
            .Add(x => x.Value, "a")
            .Add(x => x.OnWarning, async _ =>
            {
                warnings++;
                await gate.Task;
            }));

        cut.Render(p => p.Add(x => x.Value, "x\r\ny\nz"));
        cut.Render(p => p.Add(x => x.Value, "<p>newest</p>"));
        gate.SetResult();
        await Task.Delay(50);

        var writes = HandleCalls("setValue").Select(c => ((long)c.Arguments[0]!, (string)c.Arguments[1]!)).ToList();
        writes.ShouldBe(new[] { (1L, "x\r\ny\nz"), (2L, "<p>newest</p>") });
        writes.Max(w => w.Item1).ShouldBe(2L);
        warnings.ShouldBe(1);
    }

    [Fact]
    public async Task F1_12_flush_reads_exactly_the_reported_revision_and_acknowledges_it()
    {
        var large = "﻿" + string.Concat(Enumerable.Repeat("<td>č</td>\r\n", 3000));
        Flush.SetResult(new FlushResult { Seq = 0, Rev = 7, Changed = true, Text = null });
        Handle.Setup<IJSStreamReference>("readStream", _ => true).SetResult(new FakeStreamReference(Encoding.UTF8.GetBytes(large)));
        var parent = new Parent { Value = "a" };
        var cut = RenderBound(parent);

        await cut.InvokeAsync(() => cut.Instance.FlushAsync());

        HandleCalls("readStream").Single().Arguments.ShouldBe(new object?[] { 7L });
        HandleCalls("acknowledge").Single().Arguments.ShouldBe(new object?[] { 7L });
        parent.Changes.ShouldBe(new[] { large });
    }

    [Fact]
    public async Task F1_10_flush_failure_throws_and_is_not_acknowledged()
    {
        Flush.SetResult(new FlushResult { Seq = 0, Rev = 3, Changed = true, Text = null });
        Handle.Setup<IJSStreamReference>("readStream", _ => true).SetException(new JSException("value exceeds the size limit"));
        var errors = new List<EditorError>();
        var cut = Render<HtmlCodeEditor>(p => p.Add(x => x.Value, "a").Add(x => x.OnError, e => errors.Add(e)));

        await Should.ThrowAsync<JSException>(() => cut.InvokeAsync(() => cut.Instance.FlushAsync()));

        HandleCalls("acknowledge").ShouldBeEmpty();
        errors.ShouldHaveSingleItem().Code.ShouldBe(EditorErrorCodes.ValueSyncFailed);
    }

    [Fact]
    public async Task F1_10_TemplateEditor_save_is_aborted_with_OnError_when_flush_fails()
    {
        Flush.SetResult(new FlushResult { Seq = 0, Rev = 3, Changed = true, Text = null });
        Handle.Setup<IJSStreamReference>("readStream", _ => true).SetException(new JSException("value exceeds the size limit"));
        var saved = new List<string>();
        var errors = new List<EditorError>();
        var cut = Render<TemplateEditor>(p => p
            .Add(x => x.Value, "<p>a</p>")
            .Add(x => x.ShowSaveButton, true)
            .Add(x => x.OnSave, v => saved.Add(v))
            .Add(x => x.OnError, e => errors.Add(e)));

        await cut.Find(".bhe-te-save").ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs());

        saved.ShouldBeEmpty();
        errors.ShouldContain(e => e.Code == EditorErrorCodes.ValueSyncFailed);
    }

    [Fact]
    public async Task F1_12_failed_pull_of_a_notification_is_not_acknowledged()
    {
        Handle.Setup<IJSStreamReference>("readStream", _ => true).SetException(new JSException("gone"));
        var parent = new Parent { Value = "a" };
        var cut = RenderBound(parent);

        await Should.ThrowAsync<JSException>(() => cut.InvokeAsync(() => cut.Instance.OnChanged(0, 1, null, 0)));

        parent.Changes.ShouldBeEmpty();
        HandleCalls("acknowledge").ShouldBeEmpty();
    }

    [Fact]
    public async Task F1_13_fallback_module_takes_over_when_the_editor_module_cannot_be_imported()
    {
        var context = new BunitContext();
        await using var _ = context;
        context.JSInterop.Mode = JSRuntimeMode.Strict;
        var fallback = context.JSInterop.SetupModule(EditorModule.FallbackPath);
        fallback.SetupVoid("disposeInstance", _ => true).SetVoidResult();
        var handle = fallback.SetupModule("create", _ => true);
        handle.SetupVoid(_ => true).SetVoidResult();
        handle.Setup<ReadResult>("getInfo", _ => true).SetResult(new ReadResult { Text = "typed in fallback" });
        var errors = new List<EditorError>();
        var cut = context.Render<HtmlCodeEditor>(p => p.Add(x => x.Value, "a").Add(x => x.OnError, e => errors.Add(e)));

        cut.WaitForAssertion(() => cut.Instance.UsesFallbackModule.ShouldBeTrue());
        errors.ShouldHaveSingleItem().Code.ShouldBe(EditorErrorCodes.ModuleLoadFailed);
        (await cut.InvokeAsync(() => cut.Instance.GetValueAsync())).ShouldBe("typed in fallback");
        cut.Find(".bhe-notice");
    }

    [Fact]
    public async Task F1_9_GetValueAsync_during_startup_waits_for_the_js_instance()
    {
        var context = new BunitContext();
        await using var _ = context;
        var import = new TaskCompletionSource<IJSObjectReference>(TaskCreationOptions.RunContinuationsAsynchronously);
        var handle = new FakeJSObjectReference { Handler = (id, _) => id == "getInfo" ? new ReadResult { Text = "typed during startup" } : null };
        var module = new ScriptedModule((id, _) => id == "create" ? Task.FromResult<IJSObjectReference>(handle) : null);
        context.Services.AddSingleton<IJSRuntime>(new ScriptedJSRuntime((_, _) => import.Task));
        var cut = context.Render<HtmlCodeEditor>(p => p.Add(x => x.Value, "a"));

        var read = cut.InvokeAsync(() => cut.Instance.GetValueAsync());
        await Task.Delay(50);
        read.IsCompleted.ShouldBeFalse();

        import.SetResult(module);
        (await read).ShouldBe("typed during startup");
    }

    [Fact]
    public async Task F1_9_GetValueAsync_throws_when_no_editor_module_can_be_loaded()
    {
        var context = new BunitContext();
        await using var _ = context;
        context.Services.AddSingleton<IJSRuntime>(new ScriptedJSRuntime((_, _) => new JSException("blocked")));
        var cut = context.Render<HtmlCodeEditor>(p => p.Add(x => x.Value, "a"));

        await Should.ThrowAsync<InvalidOperationException>(() => cut.InvokeAsync(() => cut.Instance.GetValueAsync()));
    }

    [Fact]
    public async Task F1_15_dispose_uses_the_instance_id_assigned_before_create()
    {
        var cut = Render<HtmlCodeEditor>(p => p.Add(x => x.Value, "a"));
        var id = cut.Instance.InstanceId;

        await cut.Instance.DisposeAsync();

        ModuleCalls("create").Single().Arguments[0].ShouldBe(id);
        ModuleCalls("disposeInstance").Single().Arguments[0].ShouldBe(id);
    }

    [Fact]
    public async Task F3_2_manual_refresh_flushes_without_scheduling_a_second_render()
    {
        Flush.SetResult(new FlushResult { Seq = 0, Rev = 1, Changed = true, Text = "v1" });
        var renderer = new CountingRenderer();
        var cut = Render<TemplateEditor>(p => p.Add(x => x.Value, "v0").Add(x => x.PreviewDelayMs, 100).Add(x => x.PreviewRenderer, renderer));
        await WaitUntilAsync(() => renderer.Count == 1);

        await cut.InvokeAsync(() => cut.Instance.RefreshPreviewAsync());
        renderer.Count.ShouldBe(2);
        renderer.Calls[1].Template.ShouldBe("v1");

        await Task.Delay(400);
        renderer.Count.ShouldBe(2);
    }

    [Fact]
    public async Task F3_2_preview_delay_counts_from_the_edit_time_not_from_the_notification()
    {
        var renderer = new CountingRenderer();
        var cut = Render<TemplateEditor>(p => p.Add(x => x.Value, "v0").Add(x => x.PreviewDelayMs, 800).Add(x => x.PreviewRenderer, renderer));
        await WaitUntilAsync(() => renderer.Count == 1);
        var editor = cut.FindComponent<HtmlCodeEditor>();

        var sent = renderer.Clock.ElapsedMilliseconds;
        await cut.InvokeAsync(() => editor.Instance.OnChanged(0, 1, "v1", 700));
        await WaitUntilAsync(() => renderer.Count == 2);

        (renderer.Calls[1].At - sent).ShouldBeLessThan(500);
        renderer.Calls[1].Template.ShouldBe("v1");
    }

    [Fact]
    public async Task F3_2_auto_refresh_can_be_disabled()
    {
        var renderer = new CountingRenderer();
        var cut = Render<TemplateEditor>(p => p
            .Add(x => x.Value, "v0")
            .Add(x => x.PreviewDelayMs, 50)
            .Add(x => x.AutoRefreshPreview, false)
            .Add(x => x.PreviewRenderer, renderer));
        await WaitUntilAsync(() => renderer.Count == 1);
        var editor = cut.FindComponent<HtmlCodeEditor>();

        await cut.InvokeAsync(() => editor.Instance.OnChanged(0, 1, "v1", 0));
        await Task.Delay(300);

        renderer.Count.ShouldBe(1);
    }

    [Fact]
    public void D5_RazorLightPreviewOptions_AutoRefresh_switches_RazorTemplateEditor_to_manual_refresh()
    {
        Services.AddSingleton(RazorLightEngines.Create(typeof(ReviewOneTests).Assembly));
        Services.AddBlazorHtmlEditorRazorLight(preview: o => o.AutoRefresh = false);

        var cut = Render<RazorTemplateEditor<Customer>>(p => p.Add(x => x.InitialContent, "<p>@Model.Name</p>"));

        cut.FindComponent<TemplateEditor>().Instance.AutoRefreshPreview.ShouldBeFalse();
        new RazorLightPreviewOptions().AutoRefresh.ShouldBeTrue();
    }

    [Fact]
    public async Task F2_4_late_provider_result_is_ignored_after_an_explicit_empty_list_arrives()
    {
        var provider = new PausedProvider();
        Services.AddSingleton<IPlaceholderProvider>(provider);
        var cut = Render<HtmlCodeEditor>(p => p.Add(x => x.Value, "a"));
        provider.Calls.ShouldBe(1);

        cut.Render(p => p.Add(x => x.Value, "a").Add(x => x.Placeholders, Array.Empty<PlaceholderInfo>()));
        provider.Token.IsCancellationRequested.ShouldBeTrue();
        provider.Result.SetResult(new[] { new PlaceholderInfo("Late") });
        await Task.Delay(50);

        cut.Instance.EffectivePlaceholders!.ShouldBeEmpty();
        var last = (PlaceholderJsConfig?)HandleCalls("setPlaceholders").Last().Arguments[0];
        last.ShouldNotBeNull().Items.ShouldBeEmpty();
    }

    [Fact]
    public async Task F2_4_panel_ignores_a_late_provider_result_and_cancels_it_on_dispose()
    {
        var provider = new PausedProvider();
        Services.AddSingleton<IPlaceholderProvider>(provider);
        var cut = Render<PlaceholderPanel>();

        cut.Render(p => p.Add(x => x.Placeholders, new[] { new PlaceholderInfo("Explicit") }));
        provider.Token.IsCancellationRequested.ShouldBeTrue();
        provider.Result.SetResult(new[] { new PlaceholderInfo("Late") });
        await Task.Delay(50);
        cut.Render(p => p.Add(x => x.Placeholders, new[] { new PlaceholderInfo("Explicit") }));
        cut.FindAll("button.bhe-panel-item").Select(b => b.GetAttribute("data-key")).ShouldBe(new[] { "Explicit" });

        var second = new PausedProvider();
        var context = new BunitContext();
        await using var __ = context;
        context.Services.AddSingleton<IPlaceholderProvider>(second);
        var panel = context.Render<PlaceholderPanel>();
        panel.Instance.Dispose();
        second.Token.IsCancellationRequested.ShouldBeTrue();
    }

    [Fact]
    public async Task F3_3_PreviewFrame_disposes_a_module_reference_that_arrives_after_disposal()
    {
        var context = new BunitContext();
        await using var _ = context;
        var import = new TaskCompletionSource<IJSObjectReference>(TaskCreationOptions.RunContinuationsAsynchronously);
        var runtime = new ScriptedJSRuntime((_, _) => import.Task);
        context.Services.AddSingleton<IJSRuntime>(runtime);
        var cut = context.Render<PreviewFrame>(p => p.Add(x => x.Html, "<p>x</p>"));
        cut.Render(p => p.Add(x => x.Html, "<p>y</p>"));

        var dispose = cut.Instance.DisposeAsync().AsTask();
        var module = new ScriptedModule((_, _) => null);
        import.SetResult(module);
        await dispose;

        await module.Disposed.Task.WaitAsync(TimeSpan.FromSeconds(5));
        runtime.Calls.Count(c => c == "import").ShouldBe(1);
        module.Calls.ShouldNotContain("setPreview");
    }

    [Fact]
    public async Task P3_RazorCodeEditor_DisposeAsync_is_public_and_idempotent()
    {
        var cut = Render<RazorCodeEditor>(p => p.Add(x => x.Code, "@Model.Name"));

        IAsyncDisposable disposable = cut.Instance;
        await disposable.DisposeAsync();
        await cut.Instance.DisposeAsync();

        HandleCalls("dispose").Count.ShouldBe(1);
    }
}
