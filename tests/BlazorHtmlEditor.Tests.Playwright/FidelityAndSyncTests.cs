using static Microsoft.Playwright.Assertions;

namespace BlazorHtmlEditor.Tests.Playwright;

public class FidelityAndSyncTests : EditorPageTest
{
    public FidelityAndSyncTests(AppHosts hosts)
        : base(hosts)
    {
    }

    public static readonly string[] Documents =
    {
        "<p>Hello</p>\n<table style=\"width:100%\">\n  <tr><td>a&nbsp;b \t</td></tr>\n</table>\n",
        "<p>Hello</p>  \r\n\t<td>x</td>\r\n<!--[if mso]><table><tr><td><![endif]-->\r\n",
        "﻿<p>emoji \U0001F600 čř</p>\n",
        "﻿<div style=\"color:red\">\r\n  trailing   \r\n</div>",
        "<p>a</p>\n<p>b</p>",
        "<!DOCTYPE html>\r\n<html>\r\n<body>\r\n  <!--[if mso]><table><tr><td><![endif]-->\r\n  <p style=\"margin:0\">Total&nbsp;</p>\t\r\n  <!--[if mso]></td></tr></table><![endif]-->\r\n</body>\r\n</html>\r\n",
    };

    [Theory]
    [MemberData(nameof(Hosts))]
    public async Task F1_1_loaded_values_read_back_ordinally_identical(string host)
    {
        var page = await OpenAsync(host, Harness(Documents[0]));
        (await GetValueAsync(page)).ShouldBe(Documents[0]);

        foreach (var doc in Documents.Skip(1))
        {
            await ApplyParamAsync(page, doc);
            (await GetValueAsync(page)).ShouldBe(doc);
        }

        await page.WaitForTimeoutAsync(500);
        (await ChangeCountAsync(page)).ShouldBe(0);
        await AssertNoPageErrorsAsync(page);
    }

    [Theory]
    [MemberData(nameof(Hosts))]
    public async Task F1_2_editing_one_character_changes_exactly_that_character(string host)
    {
        const string doc = "﻿<p>ab</p>\r\n<p>cd</p>  \r\n";
        var page = await OpenAsync(host, Harness(doc));

        await SetCursorAsync(page, 2, 5);
        await page.Keyboard.TypeAsync("X");
        await ClickOpAsync(page, "#flush");
        (await BoundAsync(page)).ShouldBe("﻿<p>ab</p>\r\n<p>cXd</p>  \r\n");

        await FocusEditorAsync(page);
        await page.Keyboard.PressAsync("Backspace");
        await page.Keyboard.PressAsync("Backspace");
        await ClickOpAsync(page, "#flush");
        (await BoundAsync(page)).ShouldBe("﻿<p>ab</p>\r\n<p>d</p>  \r\n");

        await FocusEditorAsync(page);
        await page.Keyboard.PressAsync("End");
        await page.Keyboard.PressAsync("Enter");
        await ClickOpAsync(page, "#flush");
        (await BoundAsync(page)).ShouldBe("﻿<p>ab</p>\r\n<p>d</p>  \r\n\r\n");
    }

    [Theory]
    [MemberData(nameof(Hosts))]
    public async Task F1_3_typing_inserts_only_what_was_typed(string host)
    {
        var page = await OpenAsync(host, Harness("<table>\n  <tr>\n"));

        await CursorToEndAsync(page);
        await page.Keyboard.TypeAsync("    <td>");
        await page.Keyboard.TypeAsync("\"x' ( [ { <!-- ");
        await page.Keyboard.PressAsync("Escape");
        await page.Keyboard.PressAsync("Enter");
        await page.Keyboard.TypeAsync("y");
        await ClickOpAsync(page, "#flush");

        (await BoundAsync(page)).ShouldBe("<table>\n  <tr>\n    <td>\"x' ( [ { <!-- \n    y");
        (await ModelAsync(page)).ShouldNotContain("</td>");
    }

    [Theory]
    [MemberData(nameof(Hosts))]
    public async Task F1_3_defaults_disable_every_automatic_content_change(string host)
    {
        var page = await OpenAsync(host, Harness("<p>x</p>"));

        var options = await page.EvaluateAsync<Dictionary<string, object>>(@"() => {
            const e = monaco.editor.getEditors()[0];
            const o = monaco.editor.EditorOption;
            return {
                formatOnPaste: e.getOption(o.formatOnPaste),
                formatOnType: e.getOption(o.formatOnType),
                autoClosingBrackets: e.getOption(o.autoClosingBrackets),
                autoClosingQuotes: e.getOption(o.autoClosingQuotes),
                autoClosingOvertype: e.getOption(o.autoClosingOvertype),
                autoSurround: e.getOption(o.autoSurround),
                linkedEditing: e.getOption(o.linkedEditing),
                autoIndent: e.getOption(o.autoIndent),
                trimAutoWhitespace: e.getModel().getOptions().trimAutoWhitespace
            };
        }");

        options["formatOnPaste"].ToString().ShouldBe("False");
        options["formatOnType"].ToString().ShouldBe("False");
        options["autoClosingBrackets"].ToString().ShouldBe("never");
        options["autoClosingQuotes"].ToString().ShouldBe("never");
        options["autoClosingOvertype"].ToString().ShouldBe("never");
        options["autoSurround"].ToString().ShouldBe("never");
        options["linkedEditing"].ToString().ShouldBe("False");
        options["autoIndent"].ToString().ShouldBe("1");
    }

    [Theory]
    [MemberData(nameof(Hosts))]
    public async Task F1_4_mixed_line_endings_use_dominant_style_and_warn(string host)
    {
        var page = await OpenAsync(host, Harness("a\r\nb\r\nc\nd"));

        await Expect(page.Locator("#warnings")).ToHaveTextAsync("MixedLineEndings");
        (await GetValueAsync(page)).ShouldBe("a\r\nb\r\nc\r\nd");
        (await ChangeCountAsync(page)).ShouldBe(0);
    }

    [Theory]
    [MemberData(nameof(Hosts))]
    public async Task F1_5_and_F1_11_FormatAsync_reformats_only_when_called_and_raises_ValueChanged(string host)
    {
        const string doc = "<div><p>x</p><span>y</span></div>\n";
        var page = await OpenAsync(host, Harness(doc));

        await CursorToEndAsync(page);
        await page.Keyboard.TypeAsync("<b>z</b>");
        await ClickOpAsync(page, "#flush");
        (await BoundAsync(page)).ShouldBe(doc + "<b>z</b>");
        var changes = await ChangeCountAsync(page);

        await ClickOpAsync(page, "#format");
        var formatted = await BoundAsync(page);
        formatted.ShouldNotBe(doc + "<b>z</b>");
        formatted.ShouldContain("\n    <p>x</p>");
        (await ChangeCountAsync(page)).ShouldBe(changes + 1);
    }

    [Theory]
    [MemberData(nameof(Hosts))]
    public async Task F1_6_editor_changes_immediately_and_only_the_notification_is_debounced(string host)
    {
        var page = await OpenAsync(host, Harness("<p>a</p>", "debounce=1500"));

        await CursorToEndAsync(page);
        await page.Keyboard.TypeAsync("Z");
        (await ModelAsync(page)).ShouldBe("<p>a</p>Z");
        await page.WaitForTimeoutAsync(500);
        (await BoundAsync(page)).ShouldBe("<p>a</p>");
        await WaitBoundAsync(page, "<p>a</p>Z");
    }

    [Theory]
    [MemberData(nameof(Hosts))]
    public async Task F1_7_parent_rerender_does_not_touch_editor_and_keeps_undo(string host)
    {
        var page = await OpenAsync(host, Harness("<p>a</p>", "debounce=100"));

        await CursorToEndAsync(page);
        await page.Keyboard.TypeAsync("bc");
        await WaitBoundAsync(page, "<p>a</p>bc");
        var version = await page.EvaluateAsync<int>("() => monaco.editor.getModels()[0].getVersionId()");

        await ClickOpAsync(page, "#rerender");
        await ClickOpAsync(page, "#rerender");

        (await page.EvaluateAsync<int>("() => monaco.editor.getModels()[0].getVersionId()")).ShouldBe(version);
        (await page.EvaluateAsync<int>("() => monaco.editor.getEditors()[0].getPosition().column")).ShouldBe(11);
        await FocusEditorAsync(page);
        await page.Keyboard.PressAsync("Control+z");
        (await ModelAsync(page)).ShouldBe("<p>a</p>");
    }

    [Theory]
    [MemberData(nameof(Hosts))]
    public async Task F1_8_external_change_replaces_content_cancels_pending_notification_and_keeps_undo(string host)
    {
        var page = await OpenAsync(host, Harness("<p>a</p>", "debounce=2000"));

        await CursorToEndAsync(page);
        await page.Keyboard.TypeAsync("Q");
        await ApplyParamAsync(page, "<p>external</p>");
        (await ModelAsync(page)).ShouldBe("<p>external</p>");

        await page.WaitForTimeoutAsync(2600);
        (await BoundAsync(page)).ShouldBe("<p>external</p>");

        await FocusEditorAsync(page);
        await page.Keyboard.PressAsync("Control+z");
        (await ModelAsync(page)).ShouldBe("<p>a</p>Q");
    }

    [Theory]
    [MemberData(nameof(Hosts))]
    public async Task F1_8_external_change_keeps_scroll_position(string host)
    {
        var lines = string.Concat(Enumerable.Range(0, 300).Select(i => $"<p>line {i}</p>\n"));
        var page = await OpenAsync(host, Harness());
        await ApplyParamAsync(page, lines);

        await page.EvaluateAsync("() => monaco.editor.getEditors()[0].setScrollTop(2000)");
        await page.WaitForTimeoutAsync(100);
        var before = await page.EvaluateAsync<double>("() => monaco.editor.getEditors()[0].getScrollTop()");
        before.ShouldBeGreaterThan(1000);

        await ApplyParamAsync(page, "<h1>new first line</h1>\n" + lines);

        (await page.EvaluateAsync<double>("() => monaco.editor.getEditors()[0].getScrollTop()")).ShouldBe(before);
        (await ModelAsync(page)).ShouldStartWith("<h1>new first line</h1>\n<p>line 0</p>");
    }

    [Theory]
    [MemberData(nameof(Hosts))]
    public async Task F1_9_GetValueAsync_returns_current_content_while_notification_is_pending(string host)
    {
        var page = await OpenAsync(host, Harness("<p>a</p>", "debounce=5000"));

        await CursorToEndAsync(page);
        await page.Keyboard.TypeAsync("W");

        (await GetValueAsync(page)).ShouldBe("<p>a</p>W");
        (await BoundAsync(page)).ShouldBe("<p>a</p>");
    }

    [Theory]
    [MemberData(nameof(Hosts))]
    public async Task F1_10_FlushAsync_sends_pending_notification_immediately(string host)
    {
        var page = await OpenAsync(host, Harness("<p>a</p>", "debounce=5000"));

        await CursorToEndAsync(page);
        await page.Keyboard.TypeAsync("F");
        await ClickOpAsync(page, "#flush");

        (await BoundAsync(page)).ShouldBe("<p>a</p>F");
        (await ChangeCountAsync(page)).ShouldBe(1);
    }

    [Theory]
    [MemberData(nameof(Hosts))]
    public async Task F1_10_TemplateEditor_save_flushes_first(string host)
    {
        var page = await OpenAsync(host, "/mustache");

        await CursorToEndAsync(page);
        await page.Keyboard.TypeAsync("<p>saved right away</p>");
        await page.Locator(".bhe-te-save").ClickAsync();

        await Expect(page.Locator("#saved-count")).ToHaveTextAsync("1");
        var model = await ModelAsync(page);
        model.ShouldEndWith("<p>saved right away</p>");
        (await page.Locator("#saved-sha").TextContentAsync()).ShouldBe(Sha(model));
    }

    [Theory]
    [MemberData(nameof(Hosts))]
    public async Task F1_11_SetValueAsync_is_external_and_InsertAtCursorAsync_is_a_user_edit(string host)
    {
        var page = await OpenAsync(host, Harness("<p>a</p>"));

        await SetJsonAsync(page, "<p>set</p>");
        await ClickOpAsync(page, "#set-value");
        (await ModelAsync(page)).ShouldBe("<p>set</p>");
        await page.WaitForTimeoutAsync(600);
        (await ChangeCountAsync(page)).ShouldBe(0);
        (await BoundAsync(page)).ShouldBe("<p>a</p>");

        await SetCursorAsync(page, 1, 4);
        await SetJsonAsync(page, "{{X}}");
        await ClickOpAsync(page, "#insert");
        (await BoundAsync(page)).ShouldBe("<p>{{X}}set</p>");
        (await ChangeCountAsync(page)).ShouldBe(1);

        await page.Locator("#toggle-readonly").ClickAsync();
        await Expect(page.Locator("#toggle-readonly")).ToHaveTextAsync("ReadOnly: True");
        await ClickOpAsync(page, "#insert");
        await ClickOpAsync(page, "#format");
        (await ModelAsync(page)).ShouldBe("<p>{{X}}set</p>");
        (await ChangeCountAsync(page)).ShouldBe(1);
    }

    [Theory]
    [MemberData(nameof(Hosts))]
    public async Task F1_12_100_kB_value_round_trips_with_default_signalr_limit(string host)
    {
        var page = await OpenAsync(host, Harness());
        var large = LargeSample(100_000);

        await page.Locator("#load-large").ClickAsync();
        await Expect(page.Locator("#bound-sha")).ToHaveTextAsync(Sha(large));
        await page.WaitForFunctionAsync("n => monaco.editor.getModels()[0].getValue(0).length === n", large.Length);

        await SetCursorAsync(page, 1, 1);
        await page.Keyboard.TypeAsync("X");
        await ClickOpAsync(page, "#flush");
        (await page.Locator("#bound-sha").TextContentAsync()).ShouldBe(Sha("X" + large));

        await ClickOpAsync(page, "#get-value");
        (await page.Locator("#get-sha").TextContentAsync()).ShouldBe(Sha("X" + large));

        await ClickOpAsync(page, "#set-large");
        await ClickOpAsync(page, "#get-value");
        (await page.Locator("#get-sha").TextContentAsync()).ShouldBe(Sha(large));
        (await page.Locator("#errors").TextContentAsync()).ShouldBeNullOrEmpty();
        if (host == "server")
        {
            Hosts_.ServerLog.ShouldNotContain("exceeds the maximum");
        }
    }

    [Theory]
    [MemberData(nameof(Hosts))]
    public async Task N3_100_kB_template_is_editable_within_1_second_after_SetValueAsync(string host)
    {
        var page = await OpenAsync(host, Harness());
        var large = LargeSample(100_000);

        var started = DateTime.UtcNow;
        await page.Locator("#set-large").ClickAsync();
        await page.WaitForFunctionAsync("n => monaco.editor.getModels()[0].getValue(0).length === n", large.Length, new PageWaitForFunctionOptions { PollingInterval = 10 });
        await SetCursorAsync(page, 1, 1);
        await page.Keyboard.TypeAsync("Y");
        await page.WaitForFunctionAsync("() => monaco.editor.getModels()[0].getValue(0).startsWith('Y')", null, new PageWaitForFunctionOptions { PollingInterval = 10 });
        var elapsed = DateTime.UtcNow - started;

        elapsed.ShouldBeLessThan(TimeSpan.FromSeconds(1));
    }

    public static string LargeSample(int minChars)
    {
        var sb = new System.Text.StringBuilder(minChars + 200);
        sb.Append("<table>\r\n");
        var i = 0;
        while (sb.Length < minChars)
        {
            sb.Append("  <tr><td style=\"padding: 2px\">Row ").Append(i).Append("</td><td>Value ").Append(i * 7).Append(" áčš \U0001F600</td></tr>\r\n");
            i++;
        }

        sb.Append("</table>\r\n");
        return sb.ToString();
    }
}
