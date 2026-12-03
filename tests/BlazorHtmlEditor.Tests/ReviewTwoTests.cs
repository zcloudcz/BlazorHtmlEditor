using System.Diagnostics;
using BlazorHtmlEditor.Internal;
using Demo.Server;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.JSInterop;

namespace BlazorHtmlEditor.Tests;

public class ReviewTwoTests : EditorContext
{
    private sealed class FakeEnvironment(string name) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = name;

        public string ApplicationName { get; set; } = "Demo.Server";

        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;

        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    private sealed class CountingRenderer : ITemplatePreviewRenderer
    {
        private int _count;

        public List<string> Templates { get; } = new();

        public int Count => Volatile.Read(ref _count);

        public Task<PreviewResult> RenderAsync(string template, CancellationToken ct)
        {
            lock (Templates)
            {
                Templates.Add(template);
            }

            Interlocked.Increment(ref _count);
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
    public async Task F1_9_GetValueAsync_throws_after_the_startup_timeout_while_the_import_hangs()
    {
        var context = new BunitContext();
        await using var _ = context;
        var import = new TaskCompletionSource<IJSObjectReference>(TaskCreationOptions.RunContinuationsAsynchronously);
        context.Services.AddSingleton<IJSRuntime>(new ScriptedJSRuntime((_, _) => import.Task));
        context.Services.AddBlazorHtmlEditor(o => o.StartupTimeout = TimeSpan.FromMilliseconds(200));
        var cut = context.Render<HtmlCodeEditor>(p => p.Add(x => x.Value, "<p>a</p>"));

        var sw = Stopwatch.StartNew();
        await Should.ThrowAsync<TimeoutException>(() => cut.InvokeAsync(() => cut.Instance.GetValueAsync()));
        sw.ElapsedMilliseconds.ShouldBeLessThan(3000);
        await Should.ThrowAsync<TimeoutException>(() => cut.InvokeAsync(() => cut.Instance.FlushAsync()));
        new BlazorHtmlEditorOptions().StartupTimeout.ShouldBe(TimeSpan.FromSeconds(5));
    }

    [Fact]
    public async Task F1_15_dispose_before_create_was_invoked_does_not_call_disposeInstance()
    {
        var context = new BunitContext();
        await using var _ = context;
        var import = new TaskCompletionSource<IJSObjectReference>(TaskCreationOptions.RunContinuationsAsynchronously);
        context.Services.AddSingleton<IJSRuntime>(new ScriptedJSRuntime((_, _) => import.Task));
        var cut = context.Render<HtmlCodeEditor>(p => p.Add(x => x.Value, "a"));

        await cut.Instance.DisposeAsync();
        var module = new ScriptedModule((_, _) => null);
        import.SetResult(module);
        await module.Disposed.Task.WaitAsync(TimeSpan.FromSeconds(5));

        module.Calls.ShouldNotContain("create");
        module.Calls.ShouldNotContain("disposeInstance");
    }

    [Fact]
    public async Task F3_2_a_newer_unreported_edit_cancels_the_pending_preview_of_the_older_value()
    {
        var renderer = new CountingRenderer();
        var cut = Render<TemplateEditor>(p => p.Add(x => x.Value, "v0").Add(x => x.PreviewDelayMs, 300).Add(x => x.PreviewRenderer, renderer));
        await WaitUntilAsync(() => renderer.Count == 1);
        var editor = cut.FindComponent<HtmlCodeEditor>();

        await cut.InvokeAsync(() => editor.Instance.OnChanged(0, 1, "v1", 0));
        await cut.InvokeAsync(() => editor.Instance.OnEdited());
        await Task.Delay(600);
        renderer.Count.ShouldBe(1);

        await cut.InvokeAsync(() => editor.Instance.OnChanged(0, 2, "v12", 0));
        await WaitUntilAsync(() => renderer.Count == 2);
        renderer.Templates.ShouldBe(new[] { "v0", "v12" });
    }

    [Fact]
    public void T4_demo_razor_page_is_disabled_outside_development_without_opt_in()
    {
        var production = new FakeEnvironment(Environments.Production);
        var development = new FakeEnvironment(Environments.Development);
        var none = new ConfigurationBuilder().Build();
        var optIn = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { [DemoAccess.AllowRemoteVariable] = "1" }).Build();

        DemoAccess.RazorEnabled(production, none).ShouldBeFalse();
        DemoAccess.RazorEnabled(development, none).ShouldBeTrue();
        DemoAccess.RazorEnabled(production, optIn).ShouldBeTrue();

        Services.AddSingleton<IHostEnvironment>(production);
        Services.AddSingleton<IConfiguration>(none);
        var cut = Render<Demo.Server.Components.Pages.Editor>();

        cut.Find("#razor-disabled");
        cut.FindComponents<HtmlCodeEditor>().ShouldBeEmpty();
        ModuleCalls("create").ShouldBeEmpty();
    }
}
