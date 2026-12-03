using static Microsoft.Playwright.Assertions;

namespace BlazorHtmlEditor.Tests.Playwright;

public class LifecycleAndLoadingTests : EditorPageTest
{
    public LifecycleAndLoadingTests(AppHosts hosts)
        : base(hosts)
    {
    }

    [Theory]
    [MemberData(nameof(Hosts))]
    public async Task F1_13_textarea_is_editable_when_monaco_fails_to_load(string host)
    {
        var page = await NewPageAsync();
        await page.RouteAsync("**/monaco/**", r => r.AbortAsync());
        await page.GotoAsync(Hosts_.Url(host, Harness("<p>a</p>", "debounce=100")));

        await Expect(page.Locator(".bhe-editor")).ToHaveAttributeAsync("data-bhe-state", "failed");
        await Expect(page.Locator("#errors")).ToContainTextAsync("MonacoLoadFailed");
        var textarea = page.Locator("textarea.bhe-fallback");
        await Expect(textarea).ToBeVisibleAsync();
        await Expect(page.Locator(".bhe-notice")).ToBeVisibleAsync();

        await textarea.ClickAsync();
        await page.Keyboard.PressAsync("Control+End");
        await page.Keyboard.TypeAsync("typed");
        await WaitBoundAsync(page, "<p>a</p>typed");
        (await ChangeCountAsync(page)).ShouldBe(1);
        (await GetValueAsync(page)).ShouldBe("<p>a</p>typed");
    }

    [Theory]
    [MemberData(nameof(Hosts))]
    public async Task F1_13_monaco_takes_over_the_textarea_value_when_ready(string host)
    {
        var page = await NewPageAsync();
        var gate = new TaskCompletionSource();
        await page.RouteAsync("**/vs/loader.js", async r =>
        {
            await gate.Task;
            await r.ContinueAsync();
        });
        await page.GotoAsync(Hosts_.Url(host, Harness("<p>a</p>", "debounce=100")));

        var textarea = page.Locator("textarea.bhe-fallback");
        await Expect(textarea).ToBeVisibleAsync();
        await textarea.ClickAsync();
        await page.Keyboard.PressAsync("Control+End");
        await page.Keyboard.TypeAsync("early");
        gate.SetResult();

        await WaitReadyAsync(page);
        await Expect(page.Locator("textarea.bhe-fallback")).ToHaveCountAsync(0);
        (await ModelAsync(page)).ShouldBe("<p>a</p>early");
        await WaitBoundAsync(page, "<p>a</p>early");
    }

    [Theory]
    [MemberData(nameof(Hosts))]
    public async Task F1_14_fallback_restores_crlf_and_bom_and_mixed_is_read_only(string host)
    {
        var page = await NewPageAsync();
        await page.RouteAsync("**/monaco/**", r => r.AbortAsync());
        await page.GotoAsync(Hosts_.Url(host, Harness("﻿<p>a</p>\r\n<p>b</p>\r\n", "debounce=100")));
        await Expect(page.Locator(".bhe-editor")).ToHaveAttributeAsync("data-bhe-state", "failed");

        (await GetValueAsync(page)).ShouldBe("﻿<p>a</p>\r\n<p>b</p>\r\n");
        await page.Locator("textarea.bhe-fallback").ClickAsync();
        await page.Keyboard.PressAsync("Control+End");
        await page.Keyboard.TypeAsync("<p>c</p>");
        await page.Keyboard.PressAsync("Enter");
        await WaitBoundAsync(page, "﻿<p>a</p>\r\n<p>b</p>\r\n<p>c</p>\r\n");

        await ApplyParamAsync(page, "x\r\ny\nz\n");
        await Expect(page.Locator("textarea.bhe-fallback")).ToHaveAttributeAsync("readonly", string.Empty);
        (await GetValueAsync(page)).ShouldBe("x\r\ny\nz\n");
    }

    [Theory]
    [MemberData(nameof(Hosts))]
    public async Task F1_15_dispose_during_loading_and_after_ready_leaves_nothing_behind(string host)
    {
        var page = await OpenAsync(host, "/dispose", waitReady: false);

        for (var i = 1; i <= 3; i++)
        {
            await page.Locator("#show-hide").ClickAsync();
            await Expect(page.Locator("#cycles")).ToHaveTextAsync(i.ToString());
        }

        await page.WaitForFunctionAsync("() => !!window.monaco");
        await WaitForCleanStatsAsync(page);
        (await page.Locator(".monaco-editor").CountAsync()).ShouldBe(0);
        (await page.EvaluateAsync<int>("() => monaco.editor.getModels().length")).ShouldBe(0);
        (await page.EvaluateAsync<int>("() => monaco.editor.getEditors().length")).ShouldBe(0);

        await page.Locator("#show").ClickAsync();
        await WaitReadyAsync(page);
        (await page.EvaluateAsync<int>("() => monaco.editor.getModels().length")).ShouldBe(1);
        await page.Locator("#hide").ClickAsync();
        await Expect(page.Locator(".bhe-editor")).ToHaveCountAsync(0);
        await page.WaitForFunctionAsync("() => monaco.editor.getModels().length === 0");
        (await page.EvaluateAsync<int>("() => monaco.editor.getEditors().length")).ShouldBe(0);
        (await page.EvaluateAsync<int>("() => monaco.editor.getModelMarkers({}).length")).ShouldBe(0);
        await WaitForCleanStatsAsync(page);
        await AssertNoPageErrorsAsync(page);
    }

    [Theory]
    [MemberData(nameof(Hosts))]
    public async Task F1_16_two_editors_on_one_page_work_independently(string host)
    {
        var page = await OpenAsync(host, "/two-editors");
        await WaitReadyAsync(page, 1);

        await CursorToEndAsync(page, 0);
        await page.Keyboard.TypeAsync("1");
        await CursorToEndAsync(page, 1);
        await page.Keyboard.TypeAsync("2");

        await Expect(page.Locator("#a-json")).ToHaveTextAsync("\"<p>A</p>1\"");
        await Expect(page.Locator("#b-json")).ToHaveTextAsync("\"plain B2\"");
        (await page.EvaluateAsync<string[]>("() => { " + EditorAt + " return [editorAt(0), editorAt(1)].map(e => e.getModel().getLanguageId()); }")).ShouldBe(new[] { "html", "plaintext" });
    }

    [Theory]
    [MemberData(nameof(Hosts))]
    public async Task F1_17_library_writes_nothing_to_the_console(string host)
    {
        var page = await OpenAsync(host, Harness(null, "placeholders=true&panel=true"));
        await CursorToEndAsync(page);
        await page.Keyboard.TypeAsync("{{Nope}}");
        await ClickOpAsync(page, "#format");
        await page.WaitForFunctionAsync("() => monaco.editor.getModelMarkers({}).length === 1");

        await AssertNoPageErrorsAsync(page);
    }

    [Theory]
    [MemberData(nameof(Hosts))]
    public async Task F4_1_monaco_is_served_locally_from_the_pinned_version(string host)
    {
        var page = await OpenAsync(host, Harness());
        await ClickOpAsync(page, "#format");

        var origin = Hosts_.Url(host, string.Empty);
        Requests.ShouldAllBe(u => u.StartsWith(origin) || u.StartsWith("data:") || u.StartsWith("blob:") || u.StartsWith("ws:"));
        var monaco = Requests.Where(u => u.Contains("/monaco/")).ToList();
        monaco.ShouldNotBeEmpty();
        monaco.ShouldAllBe(u => u.StartsWith(origin + "/_content/BlazorHtmlEditor/monaco/0.58.0/vs/"));
        monaco.ShouldContain(u => u.Contains("/assets/html.worker-"));
    }

    [Theory]
    [MemberData(nameof(Hosts))]
    public async Task F4_2_and_N1_nothing_is_downloaded_until_an_editor_is_rendered(string host)
    {
        var page = await NewPageAsync();
        await page.GotoAsync(Hosts_.Url(host, "/"));
        await Expect(page.Locator("h1")).ToContainTextAsync("BlazorHtmlEditor 2.0");
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        Requests.ShouldNotContain(u => u.Contains("/monaco/") || u.Contains("editor.js"));

        await page.GotoAsync(Hosts_.Url(host, "/harness"));
        await WaitReadyAsync(page);
        Requests.ShouldContain(u => u.EndsWith("/_content/BlazorHtmlEditor/js/editor.js"));
        Requests.ShouldContain(u => u.EndsWith("/vs/loader.js"));
    }

    [Theory]
    [MemberData(nameof(Hosts))]
    public async Task F4_3_amd_loader_globals_are_restored(string host)
    {
        var plain = await OpenAsync(host, Harness());
        (await plain.EvaluateAsync<string>("() => typeof window.require + ',' + typeof window.define")).ShouldBe("undefined,undefined");

        var page = await OpenAsync(host, "/amd");
        (await page.EvaluateAsync<bool>("() => window.require.__bheFake === true && window.define.__bheFake === true && window.define.amd.fake === true")).ShouldBeTrue();
        await CursorToEndAsync(page);
        await page.Keyboard.TypeAsync("!");
        await Expect(page.Locator("#bound-json")).ToHaveTextAsync("\"<p>AMD</p>!\"");
        (await page.Locator(".monaco-editor .mtk1, .monaco-editor [class*='mtk']").CountAsync()).ShouldBeGreaterThan(0);
    }

    [Fact]
    public async Task F4_4_auto_theme_follows_prefers_color_scheme()
    {
        var page = await OpenAsync("wasm", Harness(), options: new BrowserNewContextOptions { ColorScheme = ColorScheme.Dark });
        await Expect(page.Locator(".monaco-editor").First).ToHaveClassAsync(new System.Text.RegularExpressions.Regex("\\bvs-dark\\b"));

        await page.EmulateMediaAsync(new PageEmulateMediaOptions { ColorScheme = ColorScheme.Light });
        await Expect(page.Locator(".monaco-editor").First).ToHaveClassAsync(new System.Text.RegularExpressions.Regex("\\bvs\\b(?!-)"));
    }

    [Fact]
    public async Task F4_5_works_under_strict_csp_without_unsafe_eval()
    {
        var page = await NewPageAsync();
        var response = await page.GotoAsync(Hosts_.Url("server", Harness("<div><p>x</p></div>")));
        var csp = response!.Headers["content-security-policy"];
        csp.ShouldContain("script-src 'self'");
        csp.ShouldNotContain("unsafe-eval");
        csp.ShouldContain("worker-src 'self'");
        await WaitReadyAsync(page);

        await ClickOpAsync(page, "#format");
        (await BoundAsync(page)).ShouldContain("\n    <p>x</p>");
        Requests.ShouldContain(u => u.Contains("/assets/html.worker-"));
        await AssertNoPageErrorsAsync(page);
    }

    [Fact]
    public async Task P2_published_wasm_app_contains_no_razorlight_assembly()
    {
        var framework = Path.Combine(Hosts_.WasmPublishDir, "wwwroot", "_framework");
        Directory.Exists(framework).ShouldBeTrue();
        Directory.EnumerateFiles(framework).ShouldContain(f => Path.GetFileName(f).StartsWith("BlazorHtmlEditor."));
        Directory.EnumerateFiles(Hosts_.WasmPublishDir, "*", SearchOption.AllDirectories)
            .ShouldNotContain(f => Path.GetFileName(f).Contains("RazorLight", StringComparison.OrdinalIgnoreCase));
        await Task.CompletedTask;
    }

    [Theory]
    [MemberData(nameof(Hosts))]
    public async Task N2_aria_label_hint_and_ctrl_m_tab_focus_mode(string host)
    {
        var page = await OpenAsync(host, Harness("<p>a</p>", "debounce=100"));

        (await page.EvaluateAsync<string>("() => monaco.editor.getEditors()[0].getOption(monaco.editor.EditorOption.ariaLabel)")).ShouldBe("Template source");
        (await page.Locator(".monaco-editor [aria-label^='Template source']").CountAsync()).ShouldBeGreaterThan(0);
        await Expect(page.Locator(".bhe-hint")).ToBeVisibleAsync();
        await Expect(page.Locator(".bhe-hint")).ToContainTextAsync("Ctrl+M");

        await SetCursorAsync(page, 1, 1);
        await page.Keyboard.PressAsync("Tab");
        await page.WaitForFunctionAsync("() => monaco.editor.getModels()[0].getValue() !== '<p>a</p>'");
        var indented = await ModelAsync(page);
        indented.ShouldNotBe("<p>a</p>");
        indented.TrimStart().ShouldBe("<p>a</p>");

        await page.Keyboard.PressAsync("Control+m");
        await page.Keyboard.PressAsync("Tab");
        (await page.EvaluateAsync<bool>("() => !!document.activeElement.closest('.monaco-editor')")).ShouldBeFalse();
        (await ModelAsync(page)).ShouldBe(indented);
    }

    [Fact]
    public async Task T4_server_demo_renders_razor_template_with_razorlight_preview()
    {
        var page = await OpenAsync("server", "/razor");

        (await page.EvaluateAsync<string>("() => monaco.editor.getModels()[0].getLanguageId()")).ShouldBe("bhe-razor");
        var frame = page.FrameLocator("iframe.bhe-preview-iframe");
        await Expect(frame.Locator("body")).ToContainTextAsync("Demo FirstName", new() { Timeout = 60000 });
        await Expect(page.Locator(".bhe-panel-item[data-key='Email']")).ToBeVisibleAsync();
    }

    [Fact]
    public async Task T4_wasm_demo_renders_mustache_template_with_fake_renderer()
    {
        var page = await OpenAsync("wasm", "/mustache");

        var frame = page.FrameLocator("iframe.bhe-preview-iframe");
        await Expect(frame.Locator("body")).ToContainTextAsync("Dear Jane Doe");
        await Expect(frame.Locator("body")).ToContainTextAsync("1 250,00 CZK");
    }
}
