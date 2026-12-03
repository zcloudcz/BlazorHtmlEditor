using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using static Microsoft.Playwright.Assertions;

namespace BlazorHtmlEditor.Tests.Playwright;

[Collection(HostsCollection.Name)]
public abstract class EditorPageTest : IAsyncLifetime
{
    public static TheoryData<string> Hosts => new() { "wasm", "server" };

    private readonly List<IBrowserContext> _contexts = new();

    protected EditorPageTest(AppHosts hosts)
    {
        Hosts_ = hosts;
    }

    protected AppHosts Hosts_ { get; }

    protected List<string> PageErrors { get; } = new();

    protected List<IConsoleMessage> Console { get; } = new();

    protected List<string> Requests { get; } = new();

    protected List<string> FinishedRequests { get; } = new();

    protected List<(string Url, string? Error)> FailedRequests { get; } = new();

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync()
    {
        foreach (var context in _contexts)
        {
            await context.DisposeAsync();
        }
    }

    protected async Task<IPage> NewPageAsync(BrowserNewContextOptions? options = null)
    {
        var context = await Hosts_.Browser.NewContextAsync(options ?? new BrowserNewContextOptions { ViewportSize = new ViewportSize { Width = 1400, Height = 900 } });
        _contexts.Add(context);
        context.SetDefaultTimeout(20000);
        var page = await context.NewPageAsync();
        page.PageError += (_, e) => PageErrors.Add(e);
        page.Console += (_, m) => Console.Add(m);
        page.Request += (_, r) => Requests.Add(r.Url);
        page.RequestFinished += (_, r) => FinishedRequests.Add(r.Url);
        page.RequestFailed += (_, r) => FailedRequests.Add((r.Url, r.Failure));
        await page.AddInitScriptAsync("window.__csp = []; document.addEventListener('securitypolicyviolation', e => window.__csp.push(e.violatedDirective + ' ' + e.blockedURI));");
        return page;
    }

    protected async Task<IPage> OpenAsync(string host, string path, bool waitReady = true, BrowserNewContextOptions? options = null)
    {
        var page = await NewPageAsync(options);
        await page.GotoAsync(Hosts_.Url(host, path));
        if (waitReady)
        {
            await WaitReadyAsync(page);
        }

        return page;
    }

    protected static async Task<Dictionary<string, int>> StatsAsync(IPage page) =>
        await page.EvaluateAsync<Dictionary<string, int>>("() => import('/_content/BlazorHtmlEditor/js/editor.js').then(m => m.__bheStats())");

    protected static async Task WaitForCleanStatsAsync(IPage page)
    {
        try
        {
            await page.WaitForFunctionAsync(@"() => import('/_content/BlazorHtmlEditor/js/editor.js').then(m => {
                const s = m.__bheStats();
                return s.instances === 0 && s.pendingCreates === 0 && s.pendingDisposals === 0 && s.timers === 0
                    && s.textareaListeners === 0 && s.snapshots === 0 && s.editors === 0 && s.models === 0
                    && s.placeholderModels === 0 && s.ownedModels === 0 && s.completionProviders === 0 && s.themeListeners === 0;
            })", null, new PageWaitForFunctionOptions { PollingInterval = 50 });
        }
        catch (TimeoutException)
        {
            var stats = await page.EvaluateAsync<string>("() => import('/_content/BlazorHtmlEditor/js/editor.js').then(m => JSON.stringify(m.__bheStats()))");
            var dom = await page.EvaluateAsync<string>("() => JSON.stringify({ editors: document.querySelectorAll('.bhe-editor').length, models: window.monaco ? monaco.editor.getModels().length : -1 })");
            throw new TimeoutException($"Editor resources were not released. stats={stats} dom={dom}");
        }
    }

    protected static Task WaitReadyAsync(IPage page, int index = 0) =>
        Expect(page.Locator(".bhe-editor").Nth(index)).ToHaveAttributeAsync("data-bhe-state", "ready");

    protected static string Harness(string? value = null, string query = "")
    {
        var q = query;
        if (value is not null)
        {
            q += (q.Length > 0 ? "&" : string.Empty) + "value=" + Uri.EscapeDataString(Json(value));
        }

        return "/harness" + (q.Length > 0 ? "?" + q : string.Empty);
    }

    protected static string Json(string value) => JsonSerializer.Serialize(value);

    protected static string Sha(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));

    protected const string EditorAt = "const editorAt = i => monaco.editor.getEditors().find(e => e.getContainerDomNode().closest('.bhe-editor') === document.querySelectorAll('.bhe-editor')[i]);";

    protected static async Task<string> ModelAsync(IPage page, int index = 0) =>
        await page.EvaluateAsync<string>("i => { " + EditorAt + " return editorAt(i).getModel().getValue(0); }", index);

    protected static async Task<string> BoundAsync(IPage page) =>
        JsonSerializer.Deserialize<string>(await page.Locator("#bound-json").TextContentAsync() ?? "\"\"")!;

    protected static async Task<int> ChangeCountAsync(IPage page) =>
        int.Parse(await page.Locator("#change-count").TextContentAsync() ?? "0");

    protected static async Task ClickOpAsync(IPage page, string button)
    {
        var before = await page.Locator("#ops").TextContentAsync();
        await page.Locator(button).ClickAsync();
        await Expect(page.Locator("#ops")).Not.ToHaveTextAsync(before ?? string.Empty);
    }

    protected static async Task<string> GetValueAsync(IPage page)
    {
        await ClickOpAsync(page, "#get-value");
        (await page.Locator("#get-error").TextContentAsync()).ShouldBeNullOrEmpty();
        return JsonSerializer.Deserialize<string>(await page.Locator("#get-json").TextContentAsync() ?? "\"\"")!;
    }

    protected static async Task ApplyParamAsync(IPage page, string value)
    {
        await page.Locator("#json-input").FillAsync(Json(value));
        await page.Locator("#apply-param").ClickAsync();
        await Expect(page.Locator("#bound-json")).ToHaveTextAsync(JsonSerializer.Serialize(value, DemoJson));
    }

    protected static async Task SetJsonAsync(IPage page, string value) => await page.Locator("#json-input").FillAsync(Json(value));

    protected static readonly JsonSerializerOptions DemoJson = new() { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    protected static async Task WaitBoundAsync(IPage page, string expected) =>
        await Expect(page.Locator("#bound-json")).ToHaveTextAsync(JsonSerializer.Serialize(expected, DemoJson));

    protected static async Task FocusEditorAsync(IPage page, int index = 0)
    {
        await page.EvaluateAsync("i => { " + EditorAt + " editorAt(i).focus(); }", index);
    }

    protected static async Task SetCursorAsync(IPage page, int line, int column, int index = 0)
    {
        await page.EvaluateAsync("([i, l, c]) => { " + EditorAt + " const e = editorAt(i); e.focus(); e.setPosition({ lineNumber: l, column: c }); }", new object[] { index, line, column });
    }

    protected static async Task CursorToEndAsync(IPage page, int index = 0)
    {
        await page.EvaluateAsync("i => { " + EditorAt + " const e = editorAt(i); const m = e.getModel(); e.focus(); e.setPosition(m.getPositionAt(m.getValueLength())); }", index);
    }

    protected async Task AssertNoPageErrorsAsync(IPage page)
    {
        PageErrors.ShouldBeEmpty();
        var library = Console.Where(m => (m.Location ?? string.Empty).Contains("_content/BlazorHtmlEditor", StringComparison.Ordinal)).Select(m => m.Text).ToList();
        library.ShouldBeEmpty();
        (await page.EvaluateAsync<string[]>("() => window.__csp")).ShouldBeEmpty();
    }
}
