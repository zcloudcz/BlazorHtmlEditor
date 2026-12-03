using System.Net;
using Xunit.Abstractions;
using static Microsoft.Playwright.Assertions;

namespace BlazorHtmlEditor.Tests.Playwright;

public class ReviewOneBrowserTests : EditorPageTest
{
    private readonly ITestOutputHelper _output;

    public ReviewOneBrowserTests(AppHosts hosts, ITestOutputHelper output)
        : base(hosts)
    {
        _output = output;
    }

    [Theory]
    [MemberData(nameof(Hosts))]
    public async Task F1_12_and_F1_13_fallback_module_streams_a_100_kB_edit_when_editor_js_cannot_be_imported(string host)
    {
        var page = await NewPageAsync();
        await page.RouteAsync("**/_content/BlazorHtmlEditor/js/editor.js", r => r.AbortAsync());
        await page.GotoAsync(Hosts_.Url(host, Harness("<p>a</p>", "debounce=100")));
        await Expect(page.Locator("#errors")).ToContainTextAsync("ModuleLoadFailed");
        var large = FidelityAndSyncTests.LargeSample(100_000);

        await page.Locator("#load-large").ClickAsync();
        await Expect(page.Locator("#bound-sha")).ToHaveTextAsync(Sha(large));
        var textarea = page.Locator("textarea.bhe-fallback");
        await page.WaitForFunctionAsync("n => document.querySelector('textarea.bhe-fallback').value.length > n", 90_000);
        await textarea.ClickAsync();
        await page.Keyboard.PressAsync("Control+Home");
        await page.Keyboard.TypeAsync("X");
        await ClickOpAsync(page, "#flush");

        (await page.Locator("#bound-sha").TextContentAsync()).ShouldBe(Sha("X" + large));
        await ClickOpAsync(page, "#get-value");
        (await page.Locator("#get-sha").TextContentAsync()).ShouldBe(Sha("X" + large));
        if (host == "server")
        {
            Hosts_.ServerLog.ShouldNotContain("exceeds the maximum");
        }
    }

    [Theory]
    [MemberData(nameof(Hosts))]
    public async Task F1_9_GetValueAsync_during_startup_returns_text_typed_before_the_module_loaded(string host)
    {
        var page = await NewPageAsync();
        var gate = new TaskCompletionSource();
        await page.RouteAsync("**/_content/BlazorHtmlEditor/js/editor.js", async r =>
        {
            await gate.Task;
            await r.ContinueAsync();
        });
        await page.GotoAsync(Hosts_.Url(host, Harness("<p>a</p>", "debounce=5000")));

        var textarea = page.Locator("textarea.bhe-fallback");
        await Expect(textarea).ToBeVisibleAsync();
        await textarea.ClickAsync();
        await page.Keyboard.PressAsync("Control+End");
        await page.Keyboard.TypeAsync("early");
        var before = await page.Locator("#ops").TextContentAsync();
        await page.Locator("#get-value").ClickAsync();
        gate.SetResult();

        await Expect(page.Locator("#ops")).Not.ToHaveTextAsync(before ?? string.Empty);
        (await page.Locator("#get-json").TextContentAsync()).ShouldBe("\"<p>a</p>early\"");
    }

    [Theory]
    [MemberData(nameof(Hosts))]
    public async Task F1_15_dispose_while_create_is_pending_leaves_no_instance_model_listener_or_timer(string host)
    {
        var page = await OpenAsync(host, "/dispose?large=true", waitReady: false);
        await page.EvaluateAsync("() => { window.__bheTestCreateGate = new Promise(r => window.__bheReleaseCreate = r); }");

        await page.Locator("#show").ClickAsync();
        await page.WaitForFunctionAsync("() => import('/_content/BlazorHtmlEditor/js/editor.js').then(m => m.__bheStats().pendingCreates === 1)");
        await page.Locator("#hide").ClickAsync();
        await page.WaitForFunctionAsync("() => import('/_content/BlazorHtmlEditor/js/editor.js').then(m => m.__bheStats().pendingDisposals === 1)");
        await page.EvaluateAsync("() => { window.__bheTestCreateGate = null; window.__bheReleaseCreate(); }");

        await WaitForCleanStatsAsync(page);
        (await page.Locator(".monaco-editor").CountAsync()).ShouldBe(0);
        (await page.EvaluateAsync<int>("() => window.monaco ? monaco.editor.getModels().length : 0")).ShouldBe(0);

        await page.Locator("#show").ClickAsync();
        await WaitReadyAsync(page);
        await page.Locator("#hide").ClickAsync();
        await WaitForCleanStatsAsync(page);
        (await page.EvaluateAsync<int>("() => monaco.editor.getModels().length")).ShouldBe(0);
        await AssertNoPageErrorsAsync(page);
    }

    [Theory]
    [MemberData(nameof(Hosts))]
    public async Task F1_1_library_owns_exactly_one_leading_BOM_and_a_second_one_is_content(string host)
    {
        const string doc = "﻿﻿<p>x</p>\r\n";
        var page = await OpenAsync(host, Harness(doc));

        (await GetValueAsync(page)).ShouldBe(doc);
        await SetCursorAsync(page, 2, 1);
        await page.Keyboard.TypeAsync("y");
        await ClickOpAsync(page, "#flush");
        (await BoundAsync(page)).ShouldBe("﻿﻿<p>x</p>\r\ny");

        await ApplyParamAsync(page, "﻿﻿﻿z");
        (await GetValueAsync(page)).ShouldBe("﻿﻿﻿z");
    }

    [Theory]
    [MemberData(nameof(Hosts))]
    public async Task F1_5_native_format_shortcuts_do_nothing_and_FormatAsync_still_formats(string host)
    {
        const string doc = "<div><p>x</p><span>y</span></div>\n";
        var page = await OpenAsync(host, Harness(doc));
        (await page.EvaluateAsync<bool>("() => monaco.editor.getModels()[0].getOptions().trimAutoWhitespace")).ShouldBeFalse();

        await FocusEditorAsync(page);
        await page.Keyboard.PressAsync("Shift+Alt+F");
        await page.Keyboard.PressAsync("Control+Shift+I");
        await page.EvaluateAsync("() => monaco.editor.getEditors()[0].getAction('editor.action.formatDocument').run()");
        await ClickOpAsync(page, "#flush");
        (await ModelAsync(page)).ShouldBe(doc);
        (await ChangeCountAsync(page)).ShouldBe(0);

        await ClickOpAsync(page, "#format");
        (await BoundAsync(page)).ShouldContain("\n    <p>x</p>");
    }

    [Theory]
    [MemberData(nameof(Hosts))]
    public async Task F1_3_paste_preserves_whitespace_and_auto_indent_keeps_blank_line_indentation(string host)
    {
        var options = new BrowserNewContextOptions { ViewportSize = new ViewportSize { Width = 1400, Height = 900 }, Permissions = new[] { "clipboard-read", "clipboard-write" } };
        var page = await OpenAsync(host, Harness("<table>\n", "debounce=100"), options: options);

        await page.EvaluateAsync("() => navigator.clipboard.writeText('  <tr>\\t \\n\\t<td>a</td>   \\n')");
        await CursorToEndAsync(page);
        await page.Keyboard.PressAsync("Control+v");
        await page.WaitForFunctionAsync("() => monaco.editor.getModels()[0].getValue().length > 10");
        (await ModelAsync(page)).ShouldBe("<table>\n  <tr>\t \n\t<td>a</td>   \n");

        await page.Keyboard.TypeAsync("  <td>");
        await page.Keyboard.PressAsync("Enter");
        await page.Keyboard.PressAsync("Enter");
        await page.Keyboard.TypeAsync("x");
        await ClickOpAsync(page, "#flush");
        (await BoundAsync(page)).ShouldBe("<table>\n  <tr>\t \n\t<td>a</td>   \n  <td>\n  \n  x");
    }

    [Theory]
    [MemberData(nameof(Hosts))]
    public async Task F3_2_preview_renders_once_between_800_and_1100_ms_after_the_last_keystroke(string host)
    {
        var page = await OpenAsync(host, "/mustache");
        await Expect(page.Locator("#render-count")).ToHaveTextAsync("1");
        await page.EvaluateAsync(@"() => {
            window.__renders = [];
            new MutationObserver(() => window.__renders.push(performance.now())).observe(document.querySelector('#render-count'), { childList: true, characterData: true, subtree: true });
            document.addEventListener('keydown', () => { window.__lastKey = performance.now(); }, true);
        }");

        await CursorToEndAsync(page);
        await page.Keyboard.TypeAsync("<p>timing</p>", new KeyboardTypeOptions { Delay = 40 });
        await Expect(page.Locator("#render-count")).ToHaveTextAsync("2");
        var delay = await page.EvaluateAsync<double>("() => window.__renders[0] - window.__lastKey");
        _output.WriteLine($"{host}: preview rendered {delay:F0} ms after the last keystroke");
        delay.ShouldBeInRange(800, 1100);

        await page.Locator(".bhe-te-refresh").ClickAsync();
        await Expect(page.Locator("#render-count")).ToHaveTextAsync("3");
        await page.WaitForTimeoutAsync(1500);
        (await page.Locator("#render-count").TextContentAsync()).ShouldBe("3");
    }

    [Theory]
    [MemberData(nameof(Hosts))]
    public async Task F4_3_monaco_load_is_retried_after_a_failed_load(string host)
    {
        var page = await NewPageAsync();
        await page.RouteAsync("**/vs/editor/editor.main.js", r => r.AbortAsync());
        await page.GotoAsync(Hosts_.Url(host, "/dispose"));
        await page.Locator("#show").ClickAsync();
        await Expect(page.Locator(".bhe-editor")).ToHaveAttributeAsync("data-bhe-state", "failed");
        await page.Locator("#hide").ClickAsync();
        await page.UnrouteAsync("**/vs/editor/editor.main.js");

        await page.Locator("#show").ClickAsync();
        await WaitReadyAsync(page);
        (await page.EvaluateAsync<string>("() => typeof window.require + ',' + typeof window.define")).ShouldBe("undefined,undefined");
        (await page.EvaluateAsync<string>("() => MonacoEnvironment.monacoVersion")).ShouldBe("0.58.0");
        var compatibility = await page.EvaluateAsync<bool[]>(@"() => import('/_content/BlazorHtmlEditor/js/editor.js').then(m => {
            const api = { editor: monaco.editor, languages: monaco.languages };
            return [
                m.isCompatibleMonaco({ ...api, version: '0.58.2' }),
                m.isCompatibleMonaco({ ...api, version: '0.45.0' }),
                m.isCompatibleMonaco({ ...api, version: '1.0.0' }),
                m.isCompatibleMonaco({ editor: {} }),
            ];
        })");
        compatibility.ShouldBe(new[] { true, false, false, false });
    }

    [Fact]
    public async Task T3_published_server_serves_precompressed_assets_with_content_type()
    {
        using var handler = new HttpClientHandler { AutomaticDecompression = DecompressionMethods.None };
        using var http = new HttpClient(handler);
        foreach (var encoding in new[] { "gzip", "br", "identity" })
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, Hosts_.ServerUrl + "/_content/BlazorHtmlEditor/js/editor.js");
            request.Headers.TryAddWithoutValidation("Accept-Encoding", encoding);
            using var response = await http.SendAsync(request);
            var body = await response.Content.ReadAsByteArrayAsync();

            response.StatusCode.ShouldBe(HttpStatusCode.OK);
            response.Content.Headers.ContentType?.MediaType.ShouldBe("text/javascript");
            body.Length.ShouldBeGreaterThan(100, encoding);
        }
    }

    [Theory]
    [MemberData(nameof(Hosts))]
    public async Task N3_100_kB_template_is_editable_within_1_second_after_SetValueAsync(string host)
    {
        var page = await OpenAsync(host, Harness());
        var large = FidelityAndSyncTests.LargeSample(100_000);

        var timings = await page.EvaluateAsync<double[]>(@"n => new Promise((resolve, reject) => {
            const editor = monaco.editor.getEditors()[0];
            const model = editor.getModel();
            const start = performance.now();
            document.querySelector('#set-large').click();
            const poll = () => {
                if (model.getValue(0).length === n) {
                    const loaded = performance.now();
                    editor.focus();
                    editor.setPosition({ lineNumber: 1, column: 1 });
                    editor.trigger('keyboard', 'type', { text: 'Y' });
                    const editable = model.getValue(0).startsWith('Y') ? performance.now() : NaN;
                    resolve([loaded - start, editable - start]);
                } else if (performance.now() - start > 10000) {
                    reject(new Error('timeout'));
                } else {
                    requestAnimationFrame(poll);
                }
            };
            poll();
        })", large.Length);

        _output.WriteLine($"{host}: 100 kB SetValueAsync applied after {timings[0]:F0} ms, editable after {timings[1]:F0} ms");
        timings[1].ShouldBeLessThan(1000);
    }
}
