using Xunit.Abstractions;
using static Microsoft.Playwright.Assertions;

namespace BlazorHtmlEditor.Tests.Playwright;

public class ReviewThreeBrowserTests : EditorPageTest
{
    private const string StubEditorModule = """
        export function create() { throw new Error('create failed in stub'); }
        export function disposeInstance() {}
        export function setPreview() {}
        export function __bheStats() { return {}; }
        """;

    private readonly ITestOutputHelper _output;

    public ReviewThreeBrowserTests(AppHosts hosts, ITestOutputHelper output)
        : base(hosts)
    {
        _output = output;
    }

    [Theory]
    [MemberData(nameof(Hosts))]
    public async Task F3_3_serialized_css_cannot_close_the_style_element(string host)
    {
        var page = await OpenAsync(host, "/preview", waitReady: false);
        const string evil = """
            <p id="ok">Visible text</p>
            <style>.a::after { content: "\3c /style><img id=injected-style src=/canary-n1-style>"; }</style>
            <p id="styled" style="font-family: '\3c /style><img id=injected-attr src=/canary-n1-attr>'">x</p>
            """;

        await page.Locator("#preview-input").FillAsync(evil);
        await page.Locator("#apply-preview").ClickAsync();
        var frame = page.FrameLocator("iframe.bhe-preview-iframe");
        await Expect(frame.Locator("#ok")).ToHaveTextAsync("Visible text");
        var srcdocFrame = page.Frames.First(f => f.Url == "about:srcdoc");
        await srcdocFrame.WaitForFunctionAsync("() => document.readyState === 'complete' && !!document.getElementById('ok')");

        (await frame.Locator("img").CountAsync()).ShouldBe(0);
        (await frame.Locator("body > *").CountAsync()).ShouldBe(3);
        Requests.ShouldNotContain(u => u.Contains("canary"));
        FailedRequests.ShouldNotContain(f => f.Url.Contains("canary"));
        var srcdoc = await page.Locator("iframe.bhe-preview-iframe").EvaluateAsync<string>("f => f.srcdoc");
        srcdoc.ShouldContain("\\3c /style>");
        srcdoc.Split("</style>").Length.ShouldBe(2);
    }

    [Theory]
    [MemberData(nameof(Hosts))]
    public async Task F1_12_a_newer_flush_does_not_invalidate_the_read_of_an_older_snapshot(string host)
    {
        var page = await OpenAsync(host, "/", waitReady: false);

        var result = await page.EvaluateAsync<Dictionary<string, object>>(@"async () => {
            const m = await import('/_content/BlazorHtmlEditor/js/fallback.js');
            const ta = document.createElement('textarea');
            document.body.appendChild(ta);
            const big = '<td>row</td>\r\n'.repeat(3000);
            ta.value = big.replace(/\r\n/g, '\n');
            const dotnet = { invokeMethodAsync: () => new Promise(() => {}) };
            const inst = await m.create('n2', null, null, ta, dotnet, { value: big, debounceMs: 100000 }, null);
            const edit = (prefix) => { ta.value = prefix + ta.value; ta.dispatchEvent(new Event('input')); };
            edit('A');
            const first = inst.flush(0);
            edit('B');
            const second = inst.flush(0);
            const decode = (bytes) => new TextDecoder('utf-8', { ignoreBOM: true }).decode(bytes);
            let firstText = null, secondText = null, error = null;
            try {
                firstText = decode(inst.readStream(first.rev));
                secondText = decode(inst.readStream(second.rev));
            } catch (e) { error = String(e); }
            inst.acknowledge(second.rev);
            const remaining = m.__bheStats().snapshots;
            m.disposeInstance('n2');
            ta.remove();
            return {
                firstLarge: first.text === null, secondLarge: second.text === null,
                newer: second.rev > first.rev, error: error ?? '',
                firstOk: firstText === 'A' + big, secondOk: secondText === 'BA' + big,
                remaining, instances: m.__bheStats().instances,
            };
        }");

        result["error"].ToString().ShouldBeEmpty();
        result["firstLarge"].ToString().ShouldBe("True");
        result["secondLarge"].ToString().ShouldBe("True");
        result["newer"].ToString().ShouldBe("True");
        result["firstOk"].ToString().ShouldBe("True");
        result["secondOk"].ToString().ShouldBe("True");
        result["remaining"].ToString().ShouldBe("0");
        result["instances"].ToString().ShouldBe("0");
    }

    [Theory]
    [MemberData(nameof(Hosts))]
    public async Task F1_10_two_flushes_back_to_back_on_a_large_document_both_succeed_with_the_newest_text(string host)
    {
        var page = await OpenAsync(host, Harness(null, "debounce=5000"));
        var large = FidelityAndSyncTests.LargeSample(100_000);
        await page.Locator("#load-large").ClickAsync();
        await page.WaitForFunctionAsync("n => monaco.editor.getModels()[0].getValue(0).length === n", large.Length);

        await SetCursorAsync(page, 1, 1);
        await page.Keyboard.TypeAsync("X");
        await SetJsonAsync(page, "Z");
        await SetCursorAsync(page, 1, 2);
        await ClickOpAsync(page, "#flush-insert");

        (await page.Locator("#get-error").TextContentAsync()).ShouldBeNullOrEmpty();
        (await page.Locator("#errors").TextContentAsync()).ShouldBeNullOrEmpty();
        await Expect(page.Locator("#bound-sha")).ToHaveTextAsync(Sha("XZ" + large));
        await ClickOpAsync(page, "#get-value");
        (await page.Locator("#get-sha").TextContentAsync()).ShouldBe(Sha("XZ" + large));
    }

    [Theory]
    [MemberData(nameof(Hosts))]
    public async Task F3_2_undo_back_to_the_reported_value_still_renders_the_preview(string host)
    {
        var page = await OpenAsync(host, "/mustache");
        await Expect(page.Locator("#render-count")).ToHaveTextAsync("1");
        await page.EvaluateAsync(@"() => {
            window.__renders = [];
            new MutationObserver(() => window.__renders.push(performance.now())).observe(document.querySelector('#render-count'), { childList: true, characterData: true, subtree: true });
            document.addEventListener('keydown', () => { window.__lastKey = performance.now(); }, true);
        }");

        await CursorToEndAsync(page);
        await page.Keyboard.TypeAsync("<b>Q1</b>");
        await page.WaitForTimeoutAsync(450);
        await page.Keyboard.PressAsync("ArrowLeft");
        await page.Keyboard.PressAsync("ArrowRight");
        await page.Keyboard.TypeAsync("W");
        await page.Keyboard.PressAsync("Control+z");
        (await ModelAsync(page)).ShouldEndWith("<b>Q1</b>");

        await Expect(page.Locator("#render-count")).ToHaveTextAsync("2");
        var delay = await page.EvaluateAsync<double>("() => window.__renders[0] - window.__lastKey");
        _output.WriteLine($"{host}: preview after undo rendered {delay:F0} ms after the last keystroke");
        delay.ShouldBeInRange(800, 1100);
        await Expect(page.FrameLocator("iframe.bhe-preview-iframe").Locator("body")).ToContainTextAsync("Q1");
    }

    [Theory]
    [MemberData(nameof(Hosts))]
    public async Task F1_15_unmount_during_the_fallback_import_after_a_failed_create_leaves_no_pending_disposal(string host)
    {
        var page = await NewPageAsync();
        var gate = new TaskCompletionSource();
        var fallbackRequested = new TaskCompletionSource();
        await page.RouteAsync("**/_content/BlazorHtmlEditor/js/editor.js", r => r.FulfillAsync(new RouteFulfillOptions { ContentType = "text/javascript", Body = StubEditorModule }));
        await page.RouteAsync("**/_content/BlazorHtmlEditor/js/fallback.js", async r =>
        {
            fallbackRequested.TrySetResult();
            await gate.Task;
            await r.ContinueAsync();
        });
        await page.GotoAsync(Hosts_.Url(host, "/dispose"));

        await page.Locator("#show").ClickAsync();
        await fallbackRequested.Task.WaitAsync(TimeSpan.FromSeconds(20));
        await page.Locator("#hide").ClickAsync();
        await Expect(page.Locator(".bhe-editor")).ToHaveCountAsync(0);
        gate.SetResult();

        await page.WaitForFunctionAsync(@"() => import('/_content/BlazorHtmlEditor/js/fallback.js').then(m => {
            const s = m.__bheStats();
            return s.instances === 0 && s.pendingCreates === 0 && s.pendingDisposals === 0;
        })");
        await page.WaitForTimeoutAsync(500);
        var stats = await page.EvaluateAsync<Dictionary<string, int>>("() => import('/_content/BlazorHtmlEditor/js/fallback.js').then(m => m.__bheStats())");
        stats["pendingDisposals"].ShouldBe(0);
        stats["instances"].ShouldBe(0);
    }
}
