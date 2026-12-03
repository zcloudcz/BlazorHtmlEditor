using BlazorHtmlEditor.Models;
using BlazorHtmlEditor.Services;
using Microsoft.Extensions.DependencyInjection;

namespace BlazorHtmlEditor.Tests;

public class Customer
{
    public string Name { get; set; } = string.Empty;

    [System.ComponentModel.DataAnnotations.Display(Name = "E-mail", Description = "Customer e-mail")]
    public string Email { get; set; } = string.Empty;

    public Address Address { get; set; } = new();
}

public class Address
{
    public string City { get; set; } = string.Empty;
}

public class RazorLightTests : EditorContext
{
    private static readonly RazorLight.IRazorLightEngine Engine = RazorLightEngines.Create(typeof(RazorLightTests).Assembly);

    [Fact]
    public async Task D5_RazorLightPreviewRenderer_renders_model()
    {
        var renderer = new RazorLightPreviewRenderer<Customer>(Engine, () => new Customer { Name = "Jane" });

        var result = await renderer.RenderAsync("<p>@Model.Name</p>", CancellationToken.None);

        result.Errors.ShouldBeEmpty();
        result.Html.ShouldBe("<p>Jane</p>");
    }

    [Fact]
    public async Task F3_5_RazorLightPreviewRenderer_reports_compile_errors()
    {
        var renderer = new RazorLightPreviewRenderer<Customer>(Engine, () => new Customer());

        var result = await renderer.RenderAsync("<p>@Model.DoesNotExist</p>", CancellationToken.None);

        result.Html.ShouldBeEmpty();
        result.Errors.ShouldNotBeEmpty();
    }

    [Fact]
    public void F2_ModelPlaceholderProvider_flattens_nested_properties()
    {
        var items = new ModelPlaceholderProvider<Customer>().GetPlaceholders();

        items.Select(i => i.Key).ShouldBe(new[] { "Name", "Email", "Address", "Address.City" });
        items.Single(i => i.Key == "Email").Description.ShouldBe("Customer e-mail");
        items.Single(i => i.Key == "Address.City").Group.ShouldBe("Address");
        items.Single(i => i.Key == "Name").Group.ShouldBeNull();
    }

    [Fact]
    public void D5_AddBlazorHtmlEditorRazorLight_registers_1x_services()
    {
        var services = new ServiceCollection();
        services.AddBlazorHtmlEditorRazorLight();
        using var provider = services.BuildServiceProvider();

        provider.GetRequiredService<IRazorRenderService>().ShouldBeOfType<RazorRenderService>();
        provider.GetRequiredService<IModelMetadataProvider>().ShouldBeOfType<ModelMetadataProvider>();
        provider.GetRequiredService<BlazorHtmlEditorOptions>().ShouldNotBeNull();
    }

    [Fact]
    public void D5_RazorTemplateEditor_keeps_1x_parameters_and_uses_razor_preview()
    {
        Services.AddSingleton(Engine);
        Services.AddBlazorHtmlEditorRazorLight();

        var cut = Render<RazorTemplateEditor<Customer>>(p => p
            .Add(x => x.Title, "Customer")
            .Add(x => x.InitialContent, "<p>@Model.Name</p>")
            .Add(x => x.ShowSaveButton, true)
            .Add(x => x.ShowPropertiesPanel, true)
            .Add(x => x.DefaultTab, EditorTab.Preview));

        var editor = cut.FindComponent<HtmlCodeEditor>().Instance;
        editor.Language.ShouldBe("razor");
        editor.EffectivePlaceholderSyntax.ShouldBe(PlaceholderSyntax.Razor);
        cut.Find(".bhe-template-editor").ClassList.ShouldContain("bhe-pane-preview");
        cut.Find("button[data-key='Address.City']").TextContent.ShouldContain("@Model.Address.City");
        cut.WaitForAssertion(() => cut.FindComponent<TemplateEditor>().Instance.PreviewHtml.ShouldBe("<p>Demo Name</p>"), TimeSpan.FromSeconds(30));
    }
}
