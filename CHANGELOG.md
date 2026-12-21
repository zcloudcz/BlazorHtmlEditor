# Changelog

## 2.0.1 (2026-12-21)

First 2.x version published to nuget.org; 2.0.0 was tagged but never published. No library changes since 2.0.0.

- Release workflow publishes through NuGet trusted publishing instead of a stored API key.

## 2.0.0 (2026-12-03)

2.0 is a major version. Implements `docs/spec-2.0.md` (2.0-spec.1); see `docs/dev-notes.md` for the rule-to-test mapping.

### Breaking changes

- Split into two packages. `BlazorHtmlEditor` depends only on `Microsoft.AspNetCore.Components.Web`. RazorLight support moved to the new `BlazorHtmlEditor.RazorLight` package; register it with `AddBlazorHtmlEditorRazorLight()`.
- The generic `TemplateEditor<TModel>` is now `RazorTemplateEditor<TModel>` (in `BlazorHtmlEditor.RazorLight`, same parameters). `TemplateEditor` is the new non-generic editor with a pluggable `ITemplatePreviewRenderer`.
- Removed the GrapesJS visual designer, the design canvas, `monaco-loader.js`, `monaco-interop.js`, `razor-monarch.js`, `ModelPropertiesPanel` and `TemplatePreview` (which inserted rendered HTML into the page DOM).
- No scripts in `index.html` / `App.razor` any more. Monaco 0.58.0 ships inside the package and is loaded lazily.
- `ValueChanged` / `OnCodeChanged` are debounced (300 ms by default). Use `FlushAsync` before saving.
- Target frameworks: `net8.0` and `net10.0`.

### Added

- `HtmlCodeEditor` with `@bind-Value` and byte-exact round trips: BOM, LF/CRLF, whitespace, entities and conditional comments are preserved. No auto closing, auto formatting or auto indentation beyond keeping the previous line's indentation. Mixed line endings are normalized with a `MixedLineEndings` warning.
- A sequence/revision protocol between .NET and JavaScript. Parent re-renders never reset the cursor or undo history. External changes are undoable edits that keep the scroll position. `GetValueAsync` never returns a stale value.
- Values above 16 kB travel as streams, so 100 kB templates work on Blazor Server with the default 32 kB SignalR limit.
- A `<textarea>` fallback while Monaco loads or when it fails to load, with Monaco taking over the typed text once it is ready.
- Placeholders: `PlaceholderInfo`, `PlaceholderSyntax` (Mustache, Razor), `IPlaceholderProvider`, completion, unknown-placeholder markers and `PlaceholderPanel`.
- `PreviewFrame`: a sandboxed `srcdoc` iframe with an injected CSP. Scripts never run and no network requests are made.
- `TemplateEditor`: side-by-side layout, Code/Preview switch below 900 px, Desktop/Phone widths, debounced and ordered preview refresh, errors shown above the preview.
- `AddBlazorHtmlEditor(o => ...)`: `MonacoSource.Local` / `MonacoSource.Cdn(url)`, `EditorTheme` (Light, Dark, Auto), `HtmlEditorTexts` localization, `MaxValueBytes`.
- AMD loader isolation: Monaco's `require`/`define` do not leak, and a pre-existing AMD loader is restored.
- Works under a strict CSP without `unsafe-eval` and without `blob:` workers.
- `--bhe-*` CSS custom properties; no UI framework dependency.
- `RazorLightPreviewRenderer<TModel>`, `ModelPlaceholderProvider<TModel>`, `RazorLightEngines` (templates cached by SHA-256 instead of `string.GetHashCode`).
- Samples: `samples/Demo.Server` (Razor/RazorLight, strict CSP), `samples/Demo.Wasm` (Mustache with a fake renderer), `samples/Demo.Shared`.
- Tests: bUnit/unit tests and Playwright tests against both demo hosts. CI on GitHub Actions (actions pinned by SHA) with a consumer check that verifies a WebAssembly app does not ship RazorLight. Release on `v*` tags.

### Review 1 fixes (included in 2.0.0)

- Preview document rebuilt from a fixed sanitized wrapper; the template cannot override the doctype, CSP or `<base>`, and blocked resources are never requested.
- Synchronization: superseded external writes are dropped, the JS side rejects stale sequence numbers, large values are pulled per acknowledged revision, `FlushAsync` throws on transfer failure and `TemplateEditor` Save aborts with `OnError`.
- `fallback.js` drives the textarea with the same transport (streams) and is used alone if `editor.js` cannot be imported; `GetValueAsync` waits for startup and throws instead of returning a stale value.
- Disposal by instance id cancels a pending `create` (no leaked model or listeners).
- A second leading `U+FEFF` is preserved; Monaco's own format shortcuts are disabled so only `FormatAsync` formats.
- Preview refresh is timed from the keystroke; manual Refresh renders exactly once; `AutoRefreshPreview` / `RazorLightPreviewOptions.AutoRefresh`.
- Placeholder providers are cancelled and late results ignored; `PreviewFrame` releases late module references; `RazorCodeEditor` is `IAsyncDisposable`.
- Monaco reuse checks the loader and version; a failed load can be retried.
- Demo.Server only serves local clients unless `BHE_DEMO_ALLOW_REMOTE=1`; README documents the RazorLight trust boundary.
- CI hardening (no persisted credentials, NuGet key via env, consumer check pinned to the local package by hash).

### Deprecated

- `RazorCodeEditor` (`BHE0001`): a thin wrapper around `HtmlCodeEditor Language="razor"`.

## 1.0.1

- Initial public release (Monaco from CDN, RazorLight preview, GrapesJS designer).
