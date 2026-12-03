# BlazorHtmlEditor

HTML and template code editor for Blazor Server, Blazor WebAssembly and Blazor Hybrid (MAUI), built on a bundled copy of the [Monaco Editor](https://microsoft.github.io/monaco-editor/).

[![NuGet](https://img.shields.io/nuget/v/BlazorHtmlEditor.svg)](https://www.nuget.org/packages/BlazorHtmlEditor/)
[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](LICENSE)

The core promise is **fidelity**: a template you load and save without editing comes back byte-for-byte identical. Line endings (LF or CRLF), a leading BOM, trailing whitespace, tabs, `&nbsp;`, emoji and `<!--[if mso]>` comments are all preserved. The editor never inserts closing tags, brackets or quotes, and it never reformats anything unless you call `FormatAsync`.

## Packages

| Package | Use it for | Dependencies |
|---|---|---|
| `BlazorHtmlEditor` | `HtmlCodeEditor`, `PlaceholderPanel`, `TemplateEditor`, `PreviewFrame`, the bundled Monaco 0.58.0 | `Microsoft.AspNetCore.Components.Web` only |
| `BlazorHtmlEditor.RazorLight` | Razor templates rendered with RazorLight (preview, `@Model.` placeholders, the 1.x `RazorTemplateEditor<TModel>`) | `BlazorHtmlEditor`, `RazorLight` |

Both packages target `net8.0` and `net10.0`. A Blazor WebAssembly app that references only `BlazorHtmlEditor` does not ship RazorLight; CI verifies this on every build.

## Quick start

```bash
dotnet add package BlazorHtmlEditor --prerelease
```

```razor
@using BlazorHtmlEditor
@using BlazorHtmlEditor.Components

<HtmlCodeEditor @bind-Value="_html" Height="500px" />

@code {
    private string _html = "<p>Hello {{Customer.Name}}</p>";
}
```

There is nothing to add to `index.html` or `App.razor`: the component lazily imports its JavaScript module (`_content/BlazorHtmlEditor/js/editor.js`) on first render, and Monaco is downloaded only when an editor is actually rendered. The component stylesheet is linked by the components themselves.

Registering services is optional. Use it to change defaults:

```csharp
builder.Services.AddBlazorHtmlEditor(o =>
{
    o.Theme = EditorTheme.Auto;
    o.MonacoSource = MonacoSource.Local;
    o.Texts = new HtmlEditorTexts { PlaceholdersTitle = "Proměnné" };
});
```

### Blazor WebAssembly

Reference `BlazorHtmlEditor` only. Use any `ITemplatePreviewRenderer` that runs in the browser (for example a Mustache/Handlebars renderer) for previews. See `samples/Demo.Wasm`.

### Blazor Server

Works with the default SignalR receive limit (32 kB). Values above 16 kB travel between JavaScript and .NET as streams (`IJSStreamReference` / `DotNetStreamReference`), so 100 kB templates round-trip without raising `MaximumReceiveMessageSize`. See `samples/Demo.Server`.

### Blazor Hybrid (MAUI)

Works offline because Monaco ships inside the package (`MonacoSource.Local`, the default). Manual check, as there is no automated MAUI test:

1. Create a MAUI Blazor Hybrid app, add `BlazorHtmlEditor`, render `<HtmlCodeEditor @bind-Value="..." />`.
2. Run it on Windows or Android with the network disabled.
3. Verify the editor loads (syntax highlighting is visible), typing updates the bound value, and `FormatAsync` works (this exercises the html worker).

## Components

### `HtmlCodeEditor`

| Parameter | Default | Notes |
|---|---|---|
| `Value` / `ValueChanged` | | Use `@bind-Value`. |
| `Language` | `html` | `html`, `razor`, `plaintext` |
| `ReadOnly` | `false` | |
| `Height` / `MinHeight` | `400px` / none | A percentage height fills the parent. |
| `Minimap` | `false` | |
| `WordWrap` | `true` | |
| `LineNumbers` | `true` | |
| `FontSize` | `14` | |
| `Placeholders` | `null` | `IEnumerable<PlaceholderInfo>`; see placeholders below. |
| `PlaceholderSyntax` | Mustache (Razor for `razor`) | |
| `DebounceMs` | `300` | Delay of `ValueChanged` only; the editor text changes immediately. |
| `AriaLabel` | `HtmlEditorTexts.EditorAriaLabel` | |
| `OnError` / `OnWarning` | | `EditorError` / `EditorWarning` (code `MixedLineEndings`). |
| `Texts` | options | Per-component text overrides. |

Methods:

- `GetValueAsync()` returns the current editor content, even while a `ValueChanged` notification is still pending. Called during startup, it waits for the JavaScript instance (at most `StartupTimeout`, default 5 s, then it throws `TimeoutException`), so text typed into the plain text area before the module loaded is included. It throws if JavaScript fails, or if no editor module could be loaded at all; it never returns a stale value.
- `SetValueAsync(string)` replaces the content as an external write. It does not raise `ValueChanged`.
- `InsertAtCursorAsync(string)` and `FormatAsync()` are user edits: they raise `ValueChanged`, and do nothing when `ReadOnly`.
- `FlushAsync()` sends a pending `ValueChanged` immediately and throws if the value cannot be transferred (for example when it exceeds `MaxValueBytes`). Call it before saving; `TemplateEditor` aborts Save and raises `OnError` in that case.
- `FocusAsync()`.

Binding rules: a parent re-render that passes back the value the editor reported (or the value it was last given) never touches the editor, so the cursor and undo history are kept. A real change of `Value` replaces the content as an undoable edit, keeps the scroll position and cancels a pending notification.

If a document has mixed line endings, the editor uses the dominant style for the whole document and raises `OnWarning` with code `MixedLineEndings`.

Until Monaco is ready, or if it fails to load, a plain `<textarea>` with the same value is shown and is editable. It is driven by the small `fallback.js` module with the same transport as Monaco (debounced notifications, streams above 16 kB), which is also used on its own if `editor.js` cannot be imported. When Monaco becomes ready it takes over the textarea's current value. Documents with mixed line endings are read-only in the textarea. If neither `editor.js` nor `fallback.js` can be loaded, the textarea is read-only with a visible error (`HtmlEditorTexts.EditorUnavailable`), `OnError` is raised and `GetValueAsync`/`FlushAsync` throw, so a host cannot save a value the editor could not synchronize.

Formatting of the library's editors happens only through `FormatAsync`: each library editor overrides the format shortcuts (Shift+Alt+F, Ctrl+Shift+I, Ctrl+K Ctrl+F) on its own instance, and format providers produce edits for library-owned models only while `FormatAsync` runs. Monaco editors created by the host application on the same page are not affected.

Known limitation: the formatting gate wraps formatting providers registered *after* the library loaded Monaco. If the host page loaded Monaco itself and registered its own document formatting provider for `html` (or set up Monaco's html mode) *before* the first library editor appeared, that provider is not wrapped, and Monaco's native "Format Document" action (context menu or command palette) can still format a library editor's content. The library's keyboard shortcuts stay blocked and `FormatAsync` is unaffected. Avoid by letting the library load Monaco first, or by not registering host formatters for `html`.

Accessibility: Ctrl+M toggles whether Tab moves focus out of the editor (Monaco's tab focus mode). A hint below the editor says so.

### Placeholders

```csharp
public sealed record PlaceholderInfo(string Key, string? Description = null, string? Group = null, string? Example = null);
public sealed record PlaceholderSyntax(string Open, string Close, string KeyPattern = "[A-Za-z_][A-Za-z0-9_.]*", IReadOnlyList<string>? IgnoredPrefixes = null);
```

Built-in syntaxes are `PlaceholderSyntax.Mustache` (`{{Key}}`; ignores `#`, `/`, `^`, `else`) and `PlaceholderSyntax.Razor` (`@Model.Key`).

- Typing the opening sequence opens a completion list of keys with their descriptions. Accepting a key replaces the typed prefix and adds the closing sequence only if it is not already there.
- An unknown placeholder gets a warning marker 500 ms after the last edit.
- Source priority: the `Placeholders` parameter, then an `IPlaceholderProvider` registered in DI, then none (no completion and no markers).

`PlaceholderPanel` lists placeholders grouped by `Group` (ungrouped last, under "Other"), with search by key and description. Clicking an item inserts it at the cursor of the bound `Editor` and returns focus to it.

```razor
<HtmlCodeEditor @ref="_editor" @bind-Value="_html" Placeholders="_placeholders" />
<PlaceholderPanel Editor="_editor" Placeholders="_placeholders" />
```

### `TemplateEditor` and `PreviewFrame`

`TemplateEditor` shows the code on the left and the preview on the right. Below 900 px of width it shows a Code / Preview switch instead. It also has an optional placeholder sidebar, a Desktop (600 px) / Phone (375 px) width switch, Refresh and (optionally) Save buttons. Save calls `FlushAsync` first.

```csharp
public interface ITemplatePreviewRenderer { Task<PreviewResult> RenderAsync(string template, CancellationToken ct); }
public sealed record PreviewResult(string Html, IReadOnlyList<string> Errors);
```

Register a renderer in DI or pass `PreviewRenderer`. Without one, the preview pane is hidden. The preview refreshes 800 ms after the last keystroke (measured from the edit in the browser, not from the debounced notification) and on Refresh; set `AutoRefreshPreview="false"` to refresh only on the button (the initial render still happens once). A new keystroke cancels a pending refresh of an older value. Only the latest request is ever shown, even if an older renderer ignores cancellation. Renderer errors and exceptions are listed above the preview, and the editor keeps working.

`PreviewFrame` renders HTML in `<iframe sandbox="" referrerpolicy="no-referrer">` via `srcdoc`. The document is rebuilt from a fixed `<!DOCTYPE html>` wrapper whose `<head>` starts with an injected CSP `default-src 'none'; img-src https: data:; style-src 'unsafe-inline'; font-src https: data:` and `<base target="_blank">`. The template's own doctype, `<base>` and `meta[http-equiv]` (CSP, refresh, ...) are dropped, as are scripts, frames, objects, links, event handlers and every URL (attribute, `srcset`, CSS `url()`, `@import`) that is not `https:` or `data:`. Scripts never run and no fetch, XHR or CSS import is even attempted.

## Monaco source, theme and CSP

- `MonacoSource.Local` (default) serves Monaco 0.58.0 from `_content/BlazorHtmlEditor/monaco/0.58.0/`. Only the modules the editor needs are shipped (5.8 MB uncompressed).
- `MonacoSource.Cdn("https://cdn.jsdelivr.net/npm/monaco-editor@0.58.0/min")` (or `MonacoSource.JsDelivr()`) loads the same version from a CDN.
- Monaco is loaded once per page. Its AMD `require`/`define` are removed from the global scope afterwards, and a previously present AMD loader (RequireJS, etc.) is restored. A `window.monaco` already on the page is reused when it is compatible.
- Theme (`EditorTheme.Light` → `vs`, `Dark` → `vs-dark`, `Auto` → follows `prefers-color-scheme` and reacts to changes) applies to the whole page, because Monaco themes are global.

Strict Content-Security-Policy that works with the local copy (no `unsafe-eval`, no `blob:` workers):

```
default-src 'self';
script-src 'self';
style-src 'self' 'unsafe-inline';
img-src 'self' data: https:;
font-src 'self' data:;
worker-src 'self';
connect-src 'self' ws: wss:;
frame-src 'self';
object-src 'none';
base-uri 'self'
```

Notes:

- `style-src 'unsafe-inline'` is required by Monaco, which sets inline styles. The preview iframe also inherits the page policy, so inline styles in previews need it as well.
- Blazor WebAssembly additionally needs `script-src 'self' 'wasm-unsafe-eval'`.
- With `MonacoSource.Cdn(...)`, add the CDN origin to `script-src`, `style-src` and `font-src`. Workers are then started through the same-origin `_content/BlazorHtmlEditor/js/worker.js`, which calls `importScripts` on the CDN URL, so `worker-src 'self'` is still enough.

## Styling

The components use no UI framework. Override these CSS custom properties (defaults in `_content/BlazorHtmlEditor/css/blazorhtmleditor.css`), for example:

```css
:root { --bhe-color-accent: #8250df; --bhe-panel-width: 320px; }
```

| Variable | Default |
|---|---|
| `--bhe-font-family` | `system-ui, -apple-system, "Segoe UI", Roboto, sans-serif` |
| `--bhe-font-size` | `14px` |
| `--bhe-mono-font-family` | `ui-monospace, SFMono-Regular, Menlo, Consolas, monospace` |
| `--bhe-color-text` | `#1f2328` |
| `--bhe-color-muted` | `#59636e` |
| `--bhe-color-bg` | `#ffffff` |
| `--bhe-color-surface` | `#f6f8fa` |
| `--bhe-color-border` | `#d1d9e0` |
| `--bhe-color-accent` | `#0969da` |
| `--bhe-color-accent-text` | `#ffffff` |
| `--bhe-color-hover` | `#eef1f4` |
| `--bhe-color-error-bg` | `#ffebe9` |
| `--bhe-color-error-text` | `#82071e` |
| `--bhe-color-error-border` | `#ff818266` |
| `--bhe-color-warning-bg` | `#fff8c5` |
| `--bhe-color-warning-text` | `#7d4e00` |
| `--bhe-radius` | `6px` |
| `--bhe-gap` | `8px` |
| `--bhe-panel-width` | `280px` |
| `--bhe-preview-bg` | `#eaeef2` |
| `--bhe-focus-ring` | `0 0 0 2px #0969da66` |

## Localization

All component texts (panel, buttons, errors, labels, hints, marker messages) come from `HtmlEditorTexts`, which has English defaults. Set them globally with `AddBlazorHtmlEditor(o => o.Texts = ...)` or per component with the `Texts` parameter. Monaco's own UI stays English.

## Migration from 1.x

1. Add the RazorLight package and register it (this replaces the two `AddScoped` lines from 1.x):

   ```bash
   dotnet add package BlazorHtmlEditor.RazorLight --prerelease
   ```

   ```csharp
   builder.Services.AddBlazorHtmlEditorRazorLight();
   ```

2. Remove the Monaco CDN `<script>` tags, `monaco-interop.js`, `design-canvas-interop.js` and `grapesjs-loader.js` from `App.razor` / `index.html`. Nothing is needed there any more.
3. Rename `<TemplateEditor TModel="X" ...>` to `<RazorTemplateEditor TModel="X" ...>`. Its parameters (`Title`, `InitialContent`, `OnContentChanged`, `OnSave`, `ShowSaveButton`, `ShowPropertiesPanel`, `DefaultTab`) and methods (`GetContent`, `SetContent`) are unchanged. The new non-generic `TemplateEditor` is the 2.0 component.
4. `RazorCodeEditor` still works but is obsolete (`BHE0001`). Replace it with `<HtmlCodeEditor Language="razor" @bind-Value="..." />`. Its old parameters and methods map as follows: `Code` → `Value`, `OnCodeChanged` → `ValueChanged`, `InsertTextAtCursor` → `InsertAtCursorAsync`, `GetValue` → `GetValueAsync`, `SetValue` → `SetValueAsync`, `FocusEditor` → `FocusAsync`.
5. `IRazorRenderService`, `RazorRenderService`, `IModelMetadataProvider`, `ModelMetadataProvider` and the models keep their namespaces (`BlazorHtmlEditor.Services`, `BlazorHtmlEditor.Models`) and now live in `BlazorHtmlEditor.RazorLight`.
6. The GrapesJS visual designer was removed. `OnCodeChanged` / `ValueChanged` are now debounced (300 ms by default); call `FlushAsync` before saving if you save outside `TemplateEditor`.

RazorLight compiles templates at runtime, so the host app needs `PreserveCompilationContext` (the package sets it through `buildTransitive`). In hosts whose entry assembly has no compilation context, create the engine with `RazorLightEngines.Create(typeof(SomeAppType).Assembly)` and register it as `IRazorLightEngine`.

## RazorLight trust boundary

A Razor template is C# code. `BlazorHtmlEditor.RazorLight` compiles and runs every template it previews, with the full permissions of the server process (file system, network, environment, database connections). Only let **trusted authors** (developers or administrators of the application) edit Razor templates. Never expose the Razor editor or the RazorLight preview to end users, tenants or anonymous visitors; for user-editable templates use a logic-less syntax such as Mustache with a renderer that cannot execute code, as `samples/Demo.Wasm` shows.

`samples/Demo.Server` follows this rule: it binds to `http://localhost:5000`, refuses every non-loopback request with 403 unless `BHE_DEMO_ALLOW_REMOTE=1` is set, and enables the Razor page only when `ASPNETCORE_ENVIRONMENT=Development` or `BHE_DEMO_ALLOW_REMOTE=1`. Never put the demo behind a reverse proxy: the proxy connects from loopback, so every visitor would pass the local-only check.

Memory: RazorLight loads every distinct compiled template into a new assembly that cannot be unloaded, so a long editing session with live preview grows the server's memory with every refresh. Mitigations: `AddBlazorHtmlEditorRazorLight(preview: o => o.AutoRefresh = false)` (or `RazorTemplateEditor AutoRefreshPreview="false"`) renders only on the Refresh button (one initial render still happens when the editor opens), and long-running hosts should recycle periodically. Rendering in a separate process is out of scope for 2.0.

## Development

```bash
dotnet build BlazorHtmlEditor.sln
dotnet test tests/BlazorHtmlEditor.Tests              # bUnit + unit tests
dotnet restore BlazorHtmlEditor.sln                   # the browser test fixture publishes the demos with --no-restore
dotnet test tests/BlazorHtmlEditor.Tests.Playwright   # browser tests (publishes and hosts Demo.Wasm and Demo.Server itself)
node eng/update-monaco.mjs 0.58.0                     # re-vendor Monaco and regenerate js/monaco-manifest.js
bash eng/consumer-check.sh net8.0 artifacts/packages  # P2 check against packed packages
```

The specification is in `docs/spec-2.0.md`. Rule IDs (for example `F1.7`) appear in test names, and `docs/dev-notes.md` maps every rule to its tests.

## License

MIT. Monaco Editor is © Microsoft, MIT licensed (see `wwwroot/monaco/0.58.0/LICENSE` and `ThirdPartyNotices.txt`).
