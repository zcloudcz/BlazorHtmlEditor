using Xunit.Abstractions;
using static Microsoft.Playwright.Assertions;

namespace BlazorHtmlEditor.Tests.Playwright;

public class ReviewTwoBrowserTests : EditorPageTest
{
    private readonly ITestOutputHelper _output;

    public ReviewTwoBrowserTests(AppHosts hosts, ITestOutputHelper output)
        : base(hosts)
    {
        _output = output;
    }

    private static async Task<string> ShowPreviewAsync(IPage page, string html, string readySelector)
    {
        await page.Locator("#preview-input").FillAsync(html);
        await page.Locator("#apply-preview").ClickAsync();
        var iframe = page.Locator("iframe.bhe-preview-iframe");
        await page.WaitForFunctionAsync("s => document.querySelector('iframe.bhe-preview-iframe').srcdoc.includes(s)", readySelector);
        await page.WaitForFunctionAsync("s => document.querySelector('iframe.bhe-preview-iframe').srcdoc.includes(s)", readySelector);
        var frame = page.Frames.First(f => f.Url == "about:srcdoc");
        await frame.WaitForFunctionAsync("m => document.readyState === 'complete' && document.documentElement.outerHTML.includes(m)", readySelector);
        return await iframe.EvaluateAsync<string>("f => f.srcdoc");
    }

    [Theory]
    [MemberData(nameof(Hosts))]
    public async Task F3_3_frameset_input_renders_and_escaped_css_urls_issue_no_request(string host)
    {
        var page = await OpenAsync(host, "/preview", waitReady: false);

        var frameset = await ShowPreviewAsync(page, "<frameset><frame src=\"/canary-frame\"></frameset>", "<body></body>");
        frameset.ShouldEndWith("<body></body></html>");

        const string escaped = """
            <p id="ok" style="background: \75 rl(/canary-esc-attr)">Visible text</p>
            <style>.y { background: \75 rl('/canary-esc-style'); } .z { background-image: image-set("/canary-image-set.png" 1x); }</style>
            <img id="srcset" srcset="data:image/gif;base64,R0lGODlhAQABAAAAACw= 1x, /canary-srcset 2x">
            """;
        var srcdoc = await ShowPreviewAsync(page, escaped, "id=\"ok\"");
        await Expect(page.FrameLocator("iframe.bhe-preview-iframe").Locator("#ok")).ToHaveTextAsync("Visible text");

        Requests.ShouldNotContain(u => u.Contains("canary"));
        FailedRequests.ShouldNotContain(f => f.Url.Contains("canary"));
        srcdoc.ShouldContain("srcset=\"data:image/gif;base64,R0lGODlhAQABAAAAACw= 1x\"");
        srcdoc.ShouldNotContain("canary");
        PageErrors.ShouldBeEmpty();
    }

    [Theory]
    [MemberData(nameof(Hosts))]
    public async Task F1_12_failed_deliveries_keep_at_most_one_snapshot_and_the_newer_edit_is_delivered(string host)
    {
        var page = await OpenAsync(host, Harness(null, "debounce=100&failChanges=1"));
        var large = FidelityAndSyncTests.LargeSample(100_000);
        await page.Locator("#load-large").ClickAsync();
        await page.WaitForFunctionAsync("n => monaco.editor.getModels()[0].getValue(0).length === n", large.Length);
        await page.EvaluateAsync(@"() => {
            window.__maxSnapshots = 0;
            window.__snapshotPoll = setInterval(async () => {
                const m = await import('/_content/BlazorHtmlEditor/js/editor.js');
                window.__maxSnapshots = Math.max(window.__maxSnapshots, m.__bheStats().snapshots);
            }, 5);
        }");

        await SetCursorAsync(page, 1, 1);
        await page.Keyboard.TypeAsync("X");
        await Expect(page.Locator("#failing")).ToHaveTextAsync("1");
        await FocusEditorAsync(page);
        await page.Keyboard.TypeAsync("Y");

        await Expect(page.Locator("#bound-sha")).ToHaveTextAsync(Sha("XY" + large));
        (await ChangeCountAsync(page)).ShouldBe(1);
        await page.WaitForFunctionAsync("() => import('/_content/BlazorHtmlEditor/js/editor.js').then(m => m.__bheStats().snapshots === 0)");
        var max = await page.EvaluateAsync<int>("() => { clearInterval(window.__snapshotPoll); return window.__maxSnapshots; }");
        max.ShouldBeLessThanOrEqualTo(1);
        max.ShouldBe(1);
    }

    [Theory]
    [MemberData(nameof(Hosts))]
    public async Task F1_15_unmount_while_the_module_response_is_held_leaves_nothing_behind(string host)
    {
        var page = await NewPageAsync();
        var gate = new TaskCompletionSource();
        var requested = new TaskCompletionSource();
        await page.RouteAsync("**/_content/BlazorHtmlEditor/js/editor.js", async r =>
        {
            requested.TrySetResult();
            await gate.Task;
            await r.ContinueAsync();
        });
        await page.GotoAsync(Hosts_.Url(host, "/dispose?large=true"));

        await page.Locator("#show").ClickAsync();
        await requested.Task.WaitAsync(TimeSpan.FromSeconds(20));
        await page.Locator("#hide").ClickAsync();
        await Expect(page.Locator(".bhe-editor")).ToHaveCountAsync(0);
        gate.SetResult();

        await WaitForCleanStatsAsync(page);
        (await page.Locator(".monaco-editor").CountAsync()).ShouldBe(0);
        await page.Locator("#show").ClickAsync();
        await WaitReadyAsync(page);
        await page.Locator("#hide").ClickAsync();
        await WaitForCleanStatsAsync(page);
        await AssertNoPageErrorsAsync(page);
    }

    [Theory]
    [MemberData(nameof(Hosts))]
    public async Task F1_15_dispose_before_or_while_the_create_stream_is_held_creates_nothing(string host)
    {
        var page = await OpenAsync(host, "/", waitReady: false);

        var result = await page.EvaluateAsync<Dictionary<string, object>>(@"async () => {
            const m = await import('/_content/BlazorHtmlEditor/js/fallback.js');
            let release;
            const body = new Promise(r => { release = r; });
            const held = m.create('held', null, null, null, null, { value: '' }, { arrayBuffer: () => body });
            const pendingWhileHeld = m.__bheStats().pendingCreates;
            m.disposeInstance('held');
            const disposalsWhileHeld = m.__bheStats().pendingDisposals;
            release(new TextEncoder().encode('late body').buffer);
            const heldResult = await held;

            m.disposeInstance('early');
            const early = await m.create('early', null, null, null, null, { value: '' }, null);

            const failing = m.create('failing', null, null, null, null, { value: '' }, { arrayBuffer: () => Promise.reject(new Error('stream failed')) });
            m.disposeInstance('failing');
            let failed = false;
            try { await failing; } catch { failed = true; }

            const s = m.__bheStats();
            return {
                pendingWhileHeld, disposalsWhileHeld,
                heldIsNull: heldResult === null, earlyIsNull: early === null, failed,
                instances: s.instances, pendingCreates: s.pendingCreates, pendingDisposals: s.pendingDisposals,
            };
        }");

        result["pendingWhileHeld"].ToString().ShouldBe("1");
        result["disposalsWhileHeld"].ToString().ShouldBe("1");
        result["heldIsNull"].ToString().ShouldBe("True");
        result["earlyIsNull"].ToString().ShouldBe("True");
        result["failed"].ToString().ShouldBe("True");
        result["instances"].ToString().ShouldBe("0");
        result["pendingCreates"].ToString().ShouldBe("0");
        result["pendingDisposals"].ToString().ShouldBe("0");
    }

    [Theory]
    [MemberData(nameof(Hosts))]
    public async Task F1_5_host_monaco_editor_can_still_format_while_the_library_editor_cannot(string host)
    {
        const string doc = "<div><p>x</p><span>y</span></div>\n";
        var page = await OpenAsync(host, Harness(doc));

        await FocusEditorAsync(page);
        await page.Keyboard.PressAsync("Shift+Alt+F");
        await page.Keyboard.PressAsync("Control+Shift+I");

        await page.EvaluateAsync(@"d => {
            const div = document.createElement('div');
            div.id = 'host-editor';
            div.style.height = '200px';
            div.style.width = '600px';
            document.body.prepend(div);
            window.__hostEditor = monaco.editor.create(div, { value: d, language: 'html' });
            window.__hostEditor.focus();
        }", doc);
        await page.Keyboard.PressAsync(OperatingSystem.IsLinux() ? "Control+Shift+I" : "Shift+Alt+F");
        await page.WaitForFunctionAsync("() => window.__hostEditor.getModel().getValue().includes('\\n    <p>x</p>')");
        await page.EvaluateAsync("() => window.__hostEditor.getModel().setValue('<div><p>z</p></div>')");
        await page.EvaluateAsync("() => window.__hostEditor.getAction('editor.action.formatDocument').run()");
        await page.WaitForFunctionAsync("() => window.__hostEditor.getModel().getValue().includes('\\n    <p>z</p>')");

        await FocusEditorAsync(page);
        await page.Keyboard.PressAsync("Shift+Alt+F");
        await page.Keyboard.PressAsync("Control+Shift+I");
        await page.EvaluateAsync("() => monaco.editor.getEditors().find(e => e !== window.__hostEditor).getAction('editor.action.formatDocument').run()");
        await ClickOpAsync(page, "#flush");
        (await ModelAsync(page)).ShouldBe(doc);
        (await ChangeCountAsync(page)).ShouldBe(0);

        await ClickOpAsync(page, "#format");
        (await BoundAsync(page)).ShouldContain("\n    <p>x</p>");
        await page.EvaluateAsync("() => { const m = window.__hostEditor.getModel(); window.__hostEditor.dispose(); m.dispose(); }");
    }

    [Theory]
    [MemberData(nameof(Hosts))]
    public async Task F1_9_GetValueAsync_throws_after_the_startup_timeout_while_editor_js_hangs(string host)
    {
        var page = await NewPageAsync();
        var gate = new TaskCompletionSource();
        await page.RouteAsync("**/_content/BlazorHtmlEditor/js/editor.js", async r =>
        {
            await gate.Task;
            await r.ContinueAsync();
        });
        await page.GotoAsync(Hosts_.Url(host, Harness("<p>a</p>")));
        await Expect(page.Locator("textarea.bhe-fallback")).ToBeVisibleAsync();

        await page.Locator("#get-value").ClickAsync();
        await Expect(page.Locator("#get-error")).ToHaveTextAsync("TimeoutException", new() { Timeout = 15000 });
        gate.SetResult();

        await WaitReadyAsync(page);
        (await GetValueAsync(page)).ShouldBe("<p>a</p>");
    }

    [Theory]
    [MemberData(nameof(Hosts))]
    public async Task F1_13_amended_textarea_is_read_only_with_an_error_when_no_module_loads(string host)
    {
        var page = await NewPageAsync();
        await page.RouteAsync("**/_content/BlazorHtmlEditor/js/*.js", r => r.AbortAsync());
        await page.GotoAsync(Hosts_.Url(host, Harness("<p>a</p>")));

        await Expect(page.Locator(".bhe-notice.bhe-error")).ToBeVisibleAsync();
        await Expect(page.Locator("textarea.bhe-fallback")).ToHaveAttributeAsync("readonly", string.Empty);
        await Expect(page.Locator("#errors")).ToContainTextAsync("ModuleLoadFailed");
        await page.Locator("#get-value").ClickAsync();
        await Expect(page.Locator("#get-error")).ToHaveTextAsync("InvalidOperationException");
        (await BoundAsync(page)).ShouldBe("<p>a</p>");
    }

    [Theory]
    [MemberData(nameof(Hosts))]
    public async Task F3_2_preview_time_follows_the_edit_for_a_1000_ms_debounce(string host)
    {
        var page = await OpenAsync(host, "/mustache?debounce=1000");
        await Expect(page.Locator("#render-count")).ToHaveTextAsync("1");
        await page.EvaluateAsync(@"() => {
            window.__renders = [];
            new MutationObserver(() => window.__renders.push(performance.now())).observe(document.querySelector('#render-count'), { childList: true, characterData: true, subtree: true });
            document.addEventListener('keydown', () => { window.__lastKey = performance.now(); }, true);
        }");

        await CursorToEndAsync(page);
        await page.Keyboard.TypeAsync("<p>slow</p>", new KeyboardTypeOptions { Delay = 30 });
        await Expect(page.Locator("#render-count")).ToHaveTextAsync("2");
        var delay = await page.EvaluateAsync<double>("() => window.__renders[0] - window.__lastKey");
        _output.WriteLine($"{host}: DebounceMs=1000, preview rendered {delay:F0} ms after the last keystroke");
        delay.ShouldBeInRange(1000, 1400);
    }

    [Theory]
    [MemberData(nameof(Hosts))]
    public async Task F3_2_an_edit_after_the_notification_cancels_the_preview_of_the_older_value(string host)
    {
        var page = await OpenAsync(host, "/mustache");
        await Expect(page.Locator("#render-count")).ToHaveTextAsync("1");

        await CursorToEndAsync(page);
        await page.Keyboard.TypeAsync("Z1");
        await page.WaitForTimeoutAsync(500);
        await page.Keyboard.TypeAsync("Z2");

        await Expect(page.FrameLocator("iframe.bhe-preview-iframe").Locator("body")).ToContainTextAsync("Z1Z2");
        await page.WaitForTimeoutAsync(1200);
        (await page.Locator("#render-count").TextContentAsync()).ShouldBe("2");
    }
}
