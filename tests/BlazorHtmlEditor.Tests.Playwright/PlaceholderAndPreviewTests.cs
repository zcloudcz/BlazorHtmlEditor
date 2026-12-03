using static Microsoft.Playwright.Assertions;

namespace BlazorHtmlEditor.Tests.Playwright;

public class PlaceholderAndPreviewTests : EditorPageTest
{
    public PlaceholderAndPreviewTests(AppHosts hosts)
        : base(hosts)
    {
    }

    [Theory]
    [MemberData(nameof(Hosts))]
    public async Task F2_1_panel_groups_searches_and_inserts_at_cursor_with_focus_back(string host)
    {
        var page = await OpenAsync(host, Harness("<p></p>", "placeholders=true&panel=true"));

        (await page.Locator(".bhe-panel-group-title").AllTextContentsAsync()).ShouldBe(new[] { "Customer", "Invoice", "Other" });

        await page.Locator(".bhe-panel-search").FillAsync("E-MAIL");
        (await page.Locator(".bhe-panel-item").AllAsync()).Count.ShouldBe(1);
        await page.Locator(".bhe-panel-search").FillAsync(string.Empty);

        await SetCursorAsync(page, 1, 4);
        await page.Locator(".bhe-panel-item[data-key='Customer.Name']").ClickAsync();

        await WaitBoundAsync(page, "<p>{{Customer.Name}}</p>");
        await page.WaitForFunctionAsync("() => !!document.activeElement && !!document.activeElement.closest('.monaco-editor')");
        await page.Keyboard.TypeAsync("!");
        (await ModelAsync(page)).ShouldBe("<p>{{Customer.Name}}!</p>");
    }

    [Theory]
    [MemberData(nameof(Hosts))]
    public async Task F2_2_completion_after_open_replaces_typed_prefix_and_appends_close_once(string host)
    {
        var page = await OpenAsync(host, Harness("<p>", "placeholders=true"));

        await CursorToEndAsync(page);
        await page.Keyboard.TypeAsync("{{Cu");
        var rows = page.Locator(".suggest-widget .monaco-list-row");
        await Expect(rows.First).ToBeVisibleAsync();
        (await rows.AllTextContentsAsync()).ShouldAllBe(t => t.StartsWith("Customer."));
        (await page.Locator(".suggest-widget").TextContentAsync()).ShouldNotBeNull();
        await page.Keyboard.PressAsync("Enter");
        (await ModelAsync(page)).ShouldBe("<p>{{Customer.Name}}");

        await SetJsonAsync(page, "<p>{{}}</p>");
        await ClickOpAsync(page, "#set-value");
        await SetCursorAsync(page, 1, 6);
        await page.Keyboard.TypeAsync("In");
        await page.Keyboard.PressAsync("Control+Space");
        await Expect(rows.First).ToBeVisibleAsync();
        await page.Keyboard.PressAsync("Enter");
        (await ModelAsync(page)).ShouldBe("<p>{{Invoice.Number}}</p>");
    }

    [Theory]
    [MemberData(nameof(Hosts))]
    public async Task F2_2_completion_shows_descriptions(string host)
    {
        var page = await OpenAsync(host, Harness("", "placeholders=true"));

        await CursorToEndAsync(page);
        await page.Keyboard.TypeAsync("{{Invoice.T");
        await Expect(page.Locator(".suggest-widget .monaco-list-row").First).ToBeVisibleAsync();
        await Expect(page.Locator(".suggest-widget")).ToContainTextAsync("Invoice.Total");
        await page.Keyboard.PressAsync("Control+Space");
        await Expect(page.Locator(".suggest-details")).ToContainTextAsync("Invoice total with currency");
    }

    [Theory]
    [MemberData(nameof(Hosts))]
    public async Task F2_3_unknown_placeholders_get_warning_markers_ignored_prefixes_never(string host)
    {
        var page = await OpenAsync(host, Harness("{{Customer.Name}} {{Nope}} {{#if paid}}x{{else}}y{{/if}} {{^empty}}{{/empty}}", "placeholders=true"));

        await page.WaitForFunctionAsync("() => monaco.editor.getModelMarkers({}).length > 0");
        await page.WaitForTimeoutAsync(700);
        var markers = await page.EvaluateAsync<string[]>("() => monaco.editor.getModelMarkers({}).map(m => m.severity + ':' + m.message + ':' + m.startColumn + '-' + m.endColumn)");
        markers.ShouldBe(new[] { "4:Unknown placeholder: Nope:19-27" });

        await CursorToEndAsync(page);
        await page.Keyboard.TypeAsync(" {{Also.Unknown}}");
        await page.WaitForFunctionAsync("() => monaco.editor.getModelMarkers({}).length === 2");
    }

    [Theory]
    [MemberData(nameof(Hosts))]
    public async Task F2_3_empty_close_ends_key_at_first_character_not_matching_pattern(string host)
    {
        var page = await OpenAsync(host, Harness("<p>@Model.Customer.Name</p> <b>@Model.Nope</b>", "placeholders=true&syntax=razor&lang=razor"));

        await page.WaitForFunctionAsync("() => monaco.editor.getModelMarkers({}).length > 0");
        await page.WaitForTimeoutAsync(700);
        var markers = await page.EvaluateAsync<string[]>("() => monaco.editor.getModelMarkers({}).map(m => m.message)");
        markers.ShouldBe(new[] { "Unknown placeholder: Nope" });
    }

    [Theory]
    [MemberData(nameof(Hosts))]
    public async Task F3_3_preview_runs_no_script_and_sends_no_request(string host)
    {
        var page = await OpenAsync(host, "/preview", waitReady: false);
        var title = await page.TitleAsync();
        const string evil = """
            <html><head>
            <link rel="stylesheet" href="/canary-link.css">
            <style>@import url('/canary-import.css'); p { color: red }</style>
            <meta http-equiv="refresh" content="0;url=/canary-refresh">
            </head><body>
            <p id="ok">Visible text</p>
            <img src="/canary-img.png">
            <script>parent.document.title = 'pwned'; fetch('/canary-fetch'); new Image().src = '/canary-script-img';</script>
            <script src="/canary-script.js"></script>
            <img src="x" onerror="parent.document.title='pwned2'">
            </body></html>
            """;

        await page.Locator("#preview-input").FillAsync(evil);
        await page.Locator("#apply-preview").ClickAsync();
        var frame = page.FrameLocator("iframe.bhe-preview-iframe");
        await Expect(frame.Locator("#ok")).ToHaveTextAsync("Visible text");
        await page.WaitForTimeoutAsync(1500);

        FinishedRequests.ShouldNotContain(u => u.Contains("canary"));
        var attempts = Requests.Where(u => u.Contains("canary")).ToList();
        FailedRequests.Where(f => f.Url.Contains("canary")).Select(f => f.Url).OrderBy(u => u).ShouldBe(attempts.OrderBy(u => u));
        FailedRequests.Where(f => f.Url.Contains("canary")).ShouldAllBe(f => f.Error == "csp");
        attempts.ShouldNotContain(u => u.Contains("canary-fetch") || u.Contains("canary-script") || u.Contains("canary-refresh"));
        (await page.TitleAsync()).ShouldBe(title);
        var iframe = page.Locator("iframe.bhe-preview-iframe");
        (await iframe.GetAttributeAsync("sandbox")).ShouldBe(string.Empty);
        (await iframe.GetAttributeAsync("referrerpolicy")).ShouldBe("no-referrer");
        (await iframe.GetAttributeAsync("title")).ShouldBe("Preview of the template");
        var srcdoc = await iframe.EvaluateAsync<string>("f => f.srcdoc");
        srcdoc.ShouldContain("default-src 'none'; img-src https: data:; style-src 'unsafe-inline'; font-src https: data:");
        srcdoc.ShouldContain("<base target=\"_blank\">");
        srcdoc.ShouldNotContain("canary-refresh");
    }

    [Theory]
    [MemberData(nameof(Hosts))]
    public async Task F3_4_preview_width_desktop_600_phone_375(string host)
    {
        var page = await OpenAsync(host, "/preview", waitReady: false);
        var iframe = page.Locator("iframe.bhe-preview-iframe");

        await Expect(iframe).ToHaveAttributeAsync("style", "width:600px");
        (await iframe.BoundingBoxAsync())!.Width.ShouldBe(600, 1);
        await page.Locator("#device-phone").ClickAsync();
        await Expect(iframe).ToHaveAttributeAsync("style", "width:375px");
        (await iframe.BoundingBoxAsync())!.Width.ShouldBe(375, 1);
    }

    [Theory]
    [MemberData(nameof(Hosts))]
    public async Task F3_1_and_F3_2_side_by_side_layout_and_preview_refresh_after_edit(string host)
    {
        var page = await OpenAsync(host, "/mustache");

        await Expect(page.Locator(".bhe-te-switch")).ToBeHiddenAsync();
        var code = await page.Locator(".bhe-te-code").BoundingBoxAsync();
        var preview = await page.Locator(".bhe-te-preview").BoundingBoxAsync();
        preview!.X.ShouldBeGreaterThan(code!.X + code.Width - 2);
        await Expect(page.Locator(".bhe-te-sidebar .bhe-panel")).ToBeVisibleAsync();

        var frame = page.FrameLocator("iframe.bhe-preview-iframe");
        await Expect(frame.Locator("body")).ToContainTextAsync("Dear Jane Doe");
        await CursorToEndAsync(page);
        await page.Keyboard.TypeAsync("<p id=\"late\">{{Invoice.Number}}</p>");
        await Expect(frame.Locator("#late")).ToHaveTextAsync("2026-0042", new() { Timeout = 5000 });

        await page.Locator(".bhe-te-phone").ClickAsync();
        (await page.Locator("iframe.bhe-preview-iframe").BoundingBoxAsync())!.Width.ShouldBe(375, 1);
    }

    [Theory]
    [MemberData(nameof(Hosts))]
    public async Task F3_1_below_900_px_a_code_preview_switch_is_shown(string host)
    {
        var page = await OpenAsync(host, "/mustache", options: new BrowserNewContextOptions { ViewportSize = new ViewportSize { Width = 800, Height = 900 } });

        await Expect(page.Locator(".bhe-te-switch")).ToBeVisibleAsync();
        await Expect(page.Locator(".bhe-te-code")).ToBeVisibleAsync();
        await Expect(page.Locator(".bhe-te-preview")).ToBeHiddenAsync();

        await page.Locator(".bhe-te-tab-preview").ClickAsync();
        await Expect(page.Locator(".bhe-te-preview")).ToBeVisibleAsync();
        await Expect(page.Locator(".bhe-te-code")).ToBeHiddenAsync();
    }

    [Theory]
    [MemberData(nameof(Hosts))]
    public async Task F3_7_template_editor_without_renderer_hides_preview(string host)
    {
        var page = await OpenAsync(host, "/no-preview");

        (await page.Locator(".bhe-te-preview").CountAsync()).ShouldBe(0);
        (await page.Locator("iframe").CountAsync()).ShouldBe(0);
    }
}
