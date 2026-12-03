# Changelog

## 2.0.0-preview.1 (unreleased)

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

### Deprecated

- `RazorCodeEditor` (`BHE0001`): a thin wrapper around `HtmlCodeEditor Language="razor"`.

## 1.0.1

- Initial public release (Monaco from CDN, RazorLight preview, GrapesJS designer).
