using System.Diagnostics;
using BlazorHtmlEditor.Internal;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;

namespace BlazorHtmlEditor.Tests;

public class ReviewThreeTests : EditorContext
{
    private sealed class CountingRenderer : ITemplatePreviewRenderer
    {
        private readonly List<string> _templates = new();

        public IReadOnlyList<string> Templates
        {
            get
            {
                lock (_templates)
                {
                    return _templates.ToList();
                }
            }
        }

        public Task<PreviewResult> RenderAsync(string template, CancellationToken ct)
        {
            lock (_templates)
            {
                _templates.Add(template);
            }

            return Task.FromResult(PreviewResult.FromHtml(template));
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
    public async Task F3_2_preview_cancelled_by_an_edit_is_rescheduled_when_the_value_returns_to_the_reported_one()
    {
        var renderer = new CountingRenderer();
        var cut = Render<TemplateEditor>(p => p.Add(x => x.Value, "v0").Add(x => x.PreviewDelayMs, 300).Add(x => x.PreviewRenderer, renderer));
        await WaitUntilAsync(() => renderer.Templates.Count == 1);
        var editor = cut.FindComponent<HtmlCodeEditor>();

        await cut.InvokeAsync(() => editor.Instance.OnChanged(0, 1, "v1", 0));
        await cut.InvokeAsync(() => editor.Instance.OnEdited());
        await cut.InvokeAsync(() => editor.Instance.OnChanged(0, 3, "v1", 0));

        await WaitUntilAsync(() => renderer.Templates.Count == 2);
        renderer.Templates.ShouldBe(new[] { "v0", "v1" });
        await Task.Delay(500);
        renderer.Templates.Count.ShouldBe(2);
    }

    [Fact]
    public async Task F1_15_dispose_during_the_fallback_import_after_a_failed_create_sends_no_disposeInstance()
    {
        var context = new BunitContext();
        await using var _ = context;
        var editorModule = new ScriptedModule((id, _) => id == "create" ? Task.FromException<IJSObjectReference>(new JSException("create failed")) : null);
        var fallbackImport = new TaskCompletionSource<IJSObjectReference>(TaskCreationOptions.RunContinuationsAsynchronously);
        var fallbackRequested = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        context.Services.AddSingleton<IJSRuntime>(new ScriptedJSRuntime((_, args) =>
        {
            var path = args?[0] as string;
            if (path == EditorModule.Path)
            {
                return editorModule;
            }

            fallbackRequested.TrySetResult();
            return fallbackImport.Task;
        }));
        var cut = context.Render<HtmlCodeEditor>(p => p.Add(x => x.Value, "a"));

        await fallbackRequested.Task.WaitAsync(TimeSpan.FromSeconds(5));
        editorModule.Calls.ShouldContain("create");
        await cut.Instance.DisposeAsync();
        var fallbackModule = new ScriptedModule((_, _) => null);
        fallbackImport.SetResult(fallbackModule);

        await fallbackModule.Disposed.Task.WaitAsync(TimeSpan.FromSeconds(5));
        fallbackModule.Calls.ShouldNotContain("disposeInstance");
        fallbackModule.Calls.ShouldNotContain("create");
    }
}
