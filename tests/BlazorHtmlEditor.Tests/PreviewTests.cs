using Microsoft.Extensions.DependencyInjection;

namespace BlazorHtmlEditor.Tests;

public class PreviewTests : EditorContext
{
    [Fact]
    public void F3_3_iframe_is_sandboxed_without_referrer_and_has_title_and_srcdoc_is_set_from_js()
    {
        var cut = Render<PreviewFrame>(p => p.Add(x => x.Html, "<p>x</p>"));

        var iframe = cut.Find("iframe");
        iframe.GetAttribute("sandbox").ShouldBe(string.Empty);
        iframe.GetAttribute("referrerpolicy").ShouldBe("no-referrer");
        iframe.GetAttribute("title").ShouldBe(HtmlEditorTexts.Default.PreviewTitle);
        iframe.HasAttribute("srcdoc").ShouldBeFalse();
        iframe.HasAttribute("src").ShouldBeFalse();
        ModuleCalls("setPreview").Single().Arguments[1].ShouldBe("<p>x</p>");
    }

    [Fact]
    public void F3_3_unchanged_html_is_not_pushed_again()
    {
        var cut = Render<PreviewFrame>(p => p.Add(x => x.Html, "<p>x</p>"));

        cut.Render(p => p.Add(x => x.Html, "<p>x</p>"));
        cut.Render(p => p.Add(x => x.Html, "<p>y</p>"));

        ModuleCalls("setPreview").Select(c => c.Arguments[1]).ShouldBe(new object?[] { "<p>x</p>", "<p>y</p>" });
    }

    [Fact]
    public void F3_4_width_switch_desktop_600_phone_375()
    {
        var cut = Render<PreviewFrame>(p => p.Add(x => x.Html, "x"));
        cut.Find("iframe").GetAttribute("style")!.ShouldContain("width:600px");

        cut.Render(p => p.Add(x => x.Html, "x").Add(x => x.Device, PreviewDevice.Phone));
        cut.Find("iframe").GetAttribute("style")!.ShouldContain("width:375px");
    }

    [Fact]
    public void N2_iframe_title_is_localizable()
    {
        var cut = Render<PreviewFrame>(p => p.Add(x => x.Html, "x").Add(x => x.Texts, new HtmlEditorTexts { PreviewTitle = "Náhled" }));

        cut.Find("iframe").GetAttribute("title").ShouldBe("Náhled");
    }
}
