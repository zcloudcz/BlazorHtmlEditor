using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace BlazorHtmlEditor.Tests;

public class PlaceholderPanelTests : EditorContext
{
    private static readonly PlaceholderInfo[] Items =
    {
        new("CompanyName", "Issuing company"),
        new("Customer.Name", "Customer full name", "Customer"),
        new("Invoice.Total", "Total amount", "Invoice"),
        new("Customer.Email", "E-mail", "Customer"),
    };

    [Fact]
    public void F2_1_groups_by_group_with_null_group_last_and_localizable_label()
    {
        var cut = Render<PlaceholderPanel>(p => p.Add(x => x.Placeholders, Items).Add(x => x.Texts, new HtmlEditorTexts { PlaceholderOtherGroup = "Ostatní" }));

        cut.FindAll(".bhe-panel-group-title").Select(e => e.TextContent).ShouldBe(new[] { "Customer", "Invoice", "Ostatní" });
        cut.FindAll(".bhe-panel-group")[0].QuerySelectorAll("button").Select(b => b.GetAttribute("data-key")).ShouldBe(new[] { "Customer.Name", "Customer.Email" });
    }

    [Fact]
    public void F2_1_search_matches_key_and_description_case_insensitive()
    {
        var cut = Render<PlaceholderPanel>(p => p.Add(x => x.Placeholders, Items));

        cut.Find("input").Input("CUSTOMER.n");
        cut.FindAll("button.bhe-panel-item").Select(b => b.GetAttribute("data-key")).ShouldBe(new[] { "Customer.Name" });

        cut.Find("input").Input("total AMOUNT");
        cut.FindAll("button.bhe-panel-item").Select(b => b.GetAttribute("data-key")).ShouldBe(new[] { "Invoice.Total" });

        cut.Find("input").Input("nothing here");
        cut.Find(".bhe-panel-empty").TextContent.ShouldBe(HtmlEditorTexts.Default.NoPlaceholders);
    }

    [Fact]
    public void F2_1_click_inserts_open_key_close_at_cursor_and_returns_focus()
    {
        var host = Render<HtmlCodeEditor>(p => p.Add(x => x.Value, "a"));
        var cut = Render<PlaceholderPanel>(p => p.Add(x => x.Placeholders, Items).Add(x => x.Editor, host.Instance));

        cut.Find("button[data-key='Customer.Name']").Click();

        HandleCalls("insert").Single().Arguments[0].ShouldBe("{{Customer.Name}}");
        HandleCalls("focus").Count.ShouldBe(1);
    }

    [Fact]
    public void F2_1_uses_editor_syntax_when_none_is_given()
    {
        var host = Render<HtmlCodeEditor>(p => p.Add(x => x.Value, "a").Add(x => x.Language, "razor"));
        var cut = Render<PlaceholderPanel>(p => p.Add(x => x.Placeholders, Items).Add(x => x.Editor, host.Instance));

        cut.Find("button[data-key='CompanyName']").Click();

        HandleCalls("insert").Single().Arguments[0].ShouldBe("@Model.CompanyName");
    }

    [Fact]
    public void F2_4_panel_shows_nothing_without_parameter_and_provider()
    {
        var empty = Render<PlaceholderPanel>();
        empty.FindAll("button.bhe-panel-item").ShouldBeEmpty();
    }

    [Fact]
    public void F2_4_panel_uses_provider_when_no_parameter()
    {
        Services.AddSingleton<IPlaceholderProvider>(new FakePlaceholderProvider(new PlaceholderInfo("FromProvider")));
        var cut = Render<PlaceholderPanel>();
        cut.Find("button.bhe-panel-item").GetAttribute("data-key").ShouldBe("FromProvider");
    }

    [Fact]
    public void N2_panel_items_are_keyboard_reachable_buttons()
    {
        var cut = Render<PlaceholderPanel>(p => p.Add(x => x.Placeholders, Items));

        foreach (var item in cut.FindAll(".bhe-panel-item"))
        {
            item.TagName.ShouldBe("BUTTON");
            item.GetAttribute("type").ShouldBe("button");
            item.HasAttribute("tabindex").ShouldBeFalse();
        }

        cut.Find("input").GetAttribute("aria-label").ShouldBe(HtmlEditorTexts.Default.PlaceholderSearch);
    }
}
