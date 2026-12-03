using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace BlazorHtmlEditor.Tests;

public partial class RepositoryRulesTests
{
    private static readonly string Root = FindRoot();

    private static string FindRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "BlazorHtmlEditor.sln")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("Repository root not found.");
    }

    private static IEnumerable<string> LibraryFiles(params string[] extensions) =>
        new[] { "src/BlazorHtmlEditor", "src/BlazorHtmlEditor.RazorLight" }
            .SelectMany(p => Directory.EnumerateFiles(Path.Combine(Root, p), "*", SearchOption.AllDirectories))
            .Where(f => extensions.Contains(Path.GetExtension(f)))
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}") && !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}"))
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}monaco{Path.DirectorySeparatorChar}"));

    [Fact]
    public void P1_both_packages_target_net8_and_net10()
    {
        foreach (var project in new[] { "src/BlazorHtmlEditor/BlazorHtmlEditor.csproj", "src/BlazorHtmlEditor.RazorLight/BlazorHtmlEditor.RazorLight.csproj" })
        {
            var tfms = XDocument.Load(Path.Combine(Root, project)).Descendants("TargetFrameworks").Single().Value;
            tfms.Split(';').ShouldBe(new[] { "net8.0", "net10.0" }, ignoreOrder: true);
        }
    }

    [Fact]
    public void N1_core_has_no_dependency_besides_components_web()
    {
        var doc = XDocument.Load(Path.Combine(Root, "src/BlazorHtmlEditor/BlazorHtmlEditor.csproj"));
        doc.Descendants("PackageReference").Select(r => r.Attribute("Include")!.Value).Distinct().ShouldBe(new[] { "Microsoft.AspNetCore.Components.Web" });
        doc.Descendants("ProjectReference").ShouldBeEmpty();

        var references = typeof(HtmlCodeEditor).Assembly.GetReferencedAssemblies().Select(a => a.Name!).ToList();
        references.ShouldNotContain(n => n.Contains("RazorLight", StringComparison.OrdinalIgnoreCase));
        references.ShouldAllBe(n => n.StartsWith("System") || n.StartsWith("Microsoft.AspNetCore.Components") || n.StartsWith("Microsoft.JSInterop") || n.StartsWith("Microsoft.Extensions.") || n == "netstandard");
    }

    [Fact]
    public void F1_17_no_console_output_in_library()
    {
        foreach (var file in LibraryFiles(".cs", ".razor", ".js"))
        {
            var text = File.ReadAllText(file);
            text.ShouldNotContain("Console.", customMessage: file);
            ConsoleCall().IsMatch(text).ShouldBeFalse(file);
        }
    }

    private static IEnumerable<string> ProductionFiles() =>
        new[] { "src", "eng" }
            .SelectMany(p => Directory.EnumerateFiles(Path.Combine(Root, p), "*", SearchOption.AllDirectories))
            .Where(f => new[] { ".cs", ".razor", ".js", ".mjs", ".css", ".csproj", ".props", ".targets", ".sh" }.Contains(Path.GetExtension(f)))
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}") && !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}"))
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}monaco{Path.DirectorySeparatorChar}"));

    [Fact]
    public void N5_no_comments_in_production_code()
    {
        var files = ProductionFiles().ToList();
        files.Select(Path.GetExtension).Distinct().ShouldBe(new[] { ".cs", ".razor", ".js", ".mjs", ".css", ".csproj", ".props", ".sh" }, ignoreOrder: true);
        foreach (var file in files)
        {
            var raw = File.ReadAllText(file);
            switch (Path.GetExtension(file))
            {
                case ".csproj":
                case ".props":
                case ".targets":
                    raw.ShouldNotContain("<!--", customMessage: file);
                    break;
                case ".sh":
                    var lines = raw.Split('\n');
                    lines[0].ShouldStartWith("#!", customMessage: file);
                    foreach (var line in lines.Skip(1))
                    {
                        ShellComment().IsMatch(StripStrings(line)).ShouldBeFalse(file + ": " + line);
                    }

                    break;
                case ".css":
                    StripStrings(raw).ShouldNotContain("/*", customMessage: file);
                    break;
                default:
                    var text = StripStrings(raw);
                    text.ShouldNotContain("/*", customMessage: file);
                    LineComment().IsMatch(text).ShouldBeFalse(file);
                    if (Path.GetExtension(file) == ".razor")
                    {
                        text.ShouldNotContain("@*", customMessage: file);
                        text.ShouldNotContain("<!--", customMessage: file);
                    }

                    break;
            }
        }
    }

    [Fact]
    public void N5_comment_scanner_detects_comments_in_every_language()
    {
        LineComment().IsMatch(StripStrings("var x = 1; // note")).ShouldBeTrue();
        LineComment().IsMatch(StripStrings("const u = 'https://example.com';")).ShouldBeFalse();
        ShellComment().IsMatch(StripStrings("echo hi # note")).ShouldBeTrue();
        ShellComment().IsMatch(StripStrings("version=\"${package#BlazorHtmlEditor.}\"")).ShouldBeFalse();
        ShellComment().IsMatch(StripStrings("# whole line")).ShouldBeTrue();
    }

    [Fact]
    public void T3_workflows_do_not_persist_credentials_and_pass_the_nuget_key_via_env()
    {
        foreach (var workflow in Directory.EnumerateFiles(Path.Combine(Root, ".github", "workflows"), "*.yml"))
        {
            var text = File.ReadAllText(workflow);
            var checkouts = Regex.Matches(text, "uses: actions/checkout@").Count;
            Regex.Matches(text, "persist-credentials: false").Count.ShouldBe(checkouts, workflow);
            Regex.Matches(text, @"uses: [\w-]+/[\w-]+@(?![0-9a-f]{40}\b)").Count.ShouldBe(0, workflow);
            text.ShouldNotContain("--api-key \"${{", customMessage: workflow);
        }
    }

    [Fact]
    public void N4_styles_use_bhe_custom_properties_and_no_ui_framework()
    {
        var css = File.ReadAllText(Path.Combine(Root, "src/BlazorHtmlEditor/wwwroot/css/blazorhtmleditor.css"));
        BheVariable().Matches(css).Select(m => m.Value).Distinct().Count().ShouldBeGreaterThan(10);
        foreach (var framework in new[] { "bootstrap", "mudblazor", "radzen", "tailwind", "fluentui" })
        {
            css.ShouldNotContain(framework, Case.Insensitive);
        }

        var readme = File.ReadAllText(Path.Combine(Root, "README.md"));
        foreach (var variable in BheVariable().Matches(css).Select(m => m.Value).Distinct())
        {
            readme.ShouldContain(variable, customMessage: "README documents " + variable);
        }
    }

    [Fact]
    public void F4_1_pinned_monaco_copy_is_shipped_under_content_path()
    {
        var version = BlazorHtmlEditorOptions.BundledMonacoVersion;
        version.ShouldStartWith("0.5");
        var vs = Path.Combine(Root, "src/BlazorHtmlEditor/wwwroot/monaco", version, "vs");
        File.Exists(Path.Combine(vs, "loader.js")).ShouldBeTrue();
        File.Exists(Path.Combine(vs, "editor/editor.main.js")).ShouldBeTrue();
        var manifest = File.ReadAllText(Path.Combine(Root, "src/BlazorHtmlEditor/wwwroot/js/monaco-manifest.js"));
        manifest.ShouldContain($"\"version\": \"{version}\"");
        foreach (Match m in AssetPath().Matches(manifest))
        {
            File.Exists(Path.Combine(vs, m.Groups[1].Value)).ShouldBeTrue(m.Value);
        }

        Directory.EnumerateFiles(vs, "*.map", SearchOption.AllDirectories).ShouldBeEmpty();
    }

    private static string StripStrings(string text) => StringLiteral().Replace(text, "\"\"");

    [GeneratedRegex(@"\bconsole\s*\.")]
    private static partial Regex ConsoleCall();

    [GeneratedRegex(@"(^|[^:])//")]
    private static partial Regex LineComment();

    [GeneratedRegex(@"(^|\s)#(?!!)")]
    private static partial Regex ShellComment();

    [GeneratedRegex(@"--bhe-[a-z0-9-]+")]
    private static partial Regex BheVariable();

    [GeneratedRegex(@"""(assets/[^""]+)""")]
    private static partial Regex AssetPath();

    [GeneratedRegex(@"@""(?:[^""]|"""")*""|""(?:\\.|[^""\\\n])*""|'(?:\\.|[^'\\\n])*'|`(?:\\.|[^`\\])*`|/(?![/*])(?:\\.|\[(?:\\.|[^\]\\\n])*\]|[^/\\\n\[])+/[gimsuy]*(?=[\s,;.)\]]|$)")]
    private static partial Regex StringLiteral();
}
