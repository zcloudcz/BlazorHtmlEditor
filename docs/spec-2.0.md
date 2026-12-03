# BlazorHtmlEditor 2.0: specification

Version 2.0-spec.1, 2026-12-01. Approved by Martin (Discord #develop-blazorhtmleditor, 2026-12-01, "ok pusť se do toho").
Source: `blazorhtmleditor-2.0-requirements.md` + review `blazorhtmleditor-2.0-review.md` (Hydra/Codex).
Rule IDs (e.g. `F1.3`) are referenced from test names.

## 0. Decisions

- D1 Monaco ships inside the package (local copy is the default), CDN is optional (`MonacoSource`).
- D2 GrapesJS / design canvas is removed from 2.0 (js, css, demo wiring).
- D3 Package stays public on NuGet under MIT.
- D4 Diff mode is out of scope (2.1).
- D5 2.0 is a major version. Migration from 1.x = add package `BlazorHtmlEditor.RazorLight` + one registration line. Source compatibility only for `RazorCodeEditor` (obsolete wrapper) and the RazorLight services.
- D6 Mixed line endings are normalized to the dominant style with a warning (not preserved).

## 1. Packages

| Package | Content | Dependencies |
|---|---|---|
| `BlazorHtmlEditor` | `HtmlCodeEditor`, `PlaceholderPanel`, `TemplateEditor`, `PreviewFrame`, `RazorCodeEditor` (obsolete), models, abstractions, JS module, Monaco copy | `Microsoft.AspNetCore.Components.Web` only |
| `BlazorHtmlEditor.RazorLight` | `RazorLightPreviewRenderer<TModel>`, `ModelPlaceholderProvider<TModel>`, `RazorTemplateEditor<TModel>` (1.x behavior), `IRazorRenderService`, `IModelMetadataProvider`, `AddBlazorHtmlEditorRazorLight()` | `BlazorHtmlEditor`, `RazorLight` |

- P1 Target frameworks `net8.0;net10.0` for both packages.
- P2 A published Blazor WebAssembly app referencing only `BlazorHtmlEditor` contains no RazorLight assembly.
- P3 `RazorCodeEditor` is `[Obsolete(DiagnosticId = "BHE0001")]`, keeps parameters `Code`, `OnCodeChanged`, `EditorId` and methods `InsertTextAtCursor`, `GetValue`, `SetValue`, `FocusEditor`, and delegates to `HtmlCodeEditor` with `Language="razor"`.
- P4 Supported hosts: Blazor Server, Blazor WebAssembly, Blazor Hybrid (MAUI WebView). Hybrid must work offline with the local Monaco copy.

## 2. F1 HtmlCodeEditor

Parameters: `Value`, `ValueChanged` (`@bind-Value`), `Language` (`html` default, `razor`, `plaintext`), `ReadOnly`, `Height` (default `400px`), `MinHeight`, `Minimap` (false), `WordWrap` (true), `LineNumbers` (true), `FontSize` (14), `Placeholders` (`IEnumerable<PlaceholderInfo>?`), `PlaceholderSyntax`, `DebounceMs` (300), `AriaLabel`, `OnError` (`EventCallback<EditorError>`), `OnWarning` (`EventCallback<EditorWarning>`).
Methods: `GetValueAsync`, `SetValueAsync(string)`, `InsertAtCursorAsync(string)`, `FocusAsync`, `FormatAsync`, `FlushAsync`.

Fidelity (the core promise):
- F1.1 Loading a value and reading it back with `GetValueAsync` without edits returns an ordinally identical string, for documents with only LF or only CRLF line endings, with or without a leading BOM (`U+FEFF`), with trailing spaces, tabs, `&nbsp;`, emoji, `<!--[if mso]>` comments, tables, `style` attributes, and with or without a final newline.
- F1.2 Editing one character changes exactly that character in the result; the rest of the string stays identical (incl. line ending style and BOM).
- F1.3 Defaults never change content without a user keystroke that inserts it: no format on paste/type, no auto closing tags, brackets or quotes, no auto surround, no linked editing, no trimming of auto whitespace. New line keeps the indentation of the previous line (`autoIndent: keep`).
- F1.4 Mixed line endings: the editor uses the dominant style for the whole document and raises `OnWarning` with code `MixedLineEndings`. It never changes them silently.
- F1.5 `FormatAsync` is the only operation that reformats, and only when called.

Synchronization:
- F1.6 Text in the editor changes immediately; only the notification to .NET (`ValueChanged`) is debounced by `DebounceMs`.
- F1.7 A parent re-render that passes the value the editor last reported (or the value it was last given) does not touch the editor (no JS write, no cursor move, undo history kept).
- F1.8 A real external change of `Value` replaces the editor content, cancels a pending debounced notification, keeps the undo stack usable (edit operation, not a model reset) and keeps the scroll position.
- F1.9 `GetValueAsync` returns the current editor content even while a notification is pending. On a JS failure it throws; it never returns a stale value.
- F1.10 `FlushAsync` sends a pending notification immediately. `TemplateEditor` save calls it first.
- F1.11 `SetValueAsync` is an external write (does not raise `ValueChanged`). `InsertAtCursorAsync` and `FormatAsync` are user edits (raise `ValueChanged`) and do nothing when `ReadOnly`.
- F1.12 Blazor Server: a value of 100 kB round-trips (load, edit, save) with the default SignalR receive limit (32 kB). Values above 16 kB travel from JS to .NET as a stream (`IJSStreamReference` / `DotNetStreamReference`), below directly.

Lifecycle and errors:
- F1.13 Until Monaco is ready, or if it fails to load, a plain `<textarea>` with the same value is shown and is editable; typing there raises `ValueChanged`. When Monaco becomes ready, it takes over the current textarea value and the textarea disappears. Amendment 2026-12-03 (review 2, R2-3, approved in docs/review-2.md): if no JavaScript module of the library can be loaded at all, the fallback textarea is read-only and shows a localized error, `OnError` is raised, and `GetValueAsync`/`FlushAsync` throw (no full-text transfer through Blazor events).
- F1.14 Fallback textarea reads restore the document line ending style and BOM (F1.1 holds in fallback). A document with mixed line endings is read-only in fallback.
- F1.15 Disposing the component at any time (incl. during Monaco loading) throws nothing and leaves no editor, model, listener or timer behind.
- F1.16 Two editors on one page work independently.
- F1.17 No `Console.WriteLine` and no `console.log` in the library. Errors go to `ILogger<HtmlCodeEditor>` and `OnError`.

## 3. F2 Placeholders

```csharp
public sealed record PlaceholderInfo(string Key, string? Description = null, string? Group = null, string? Example = null);
public sealed record PlaceholderSyntax(string Open, string Close, string KeyPattern = "[A-Za-z_][A-Za-z0-9_.]*", IReadOnlyList<string>? IgnoredPrefixes = null);
public interface IPlaceholderProvider { Task<IReadOnlyList<PlaceholderInfo>> GetPlaceholdersAsync(CancellationToken ct); }
```
Built-ins: `PlaceholderSyntax.Mustache` (`{{`, `}}`, ignored prefixes `#`, `/`, `^`, `else`), `PlaceholderSyntax.Razor` (`@Model.`, ``).

- F2.1 `PlaceholderPanel`: grouped by `Group` (null group last, labelled by a localizable text), search by key and description (case-insensitive), click inserts `Open + Key + Close` at the cursor of the bound editor and returns focus to it.
- F2.2 Completion: typing `Open` opens a list of keys with descriptions. Accepting replaces the already typed key prefix and appends `Close` only when it is not already right after the cursor.
- F2.3 Unknown placeholder (matches `Open KeyPattern Close` but key not in the list) gets a Warning marker. Tokens whose content starts with an ignored prefix are never marked. With an empty `Close` the key ends at the first character not matching `KeyPattern`.
- F2.4 Source priority: `Placeholders` parameter, else `IPlaceholderProvider` from DI, else none (no completion, no markers).

## 4. F3 Preview

```csharp
public interface ITemplatePreviewRenderer { Task<PreviewResult> RenderAsync(string template, CancellationToken ct); }
public sealed record PreviewResult(string Html, IReadOnlyList<string> Errors);
```
- F3.1 `TemplateEditor` (non-generic): code left, preview right; below 900 px wide a Code / Preview switch. Optional `PlaceholderPanel` sidebar.
- F3.2 Preview refreshes 800 ms after the last edit and on the Refresh button. Each request gets a sequence number and cancels the previous one; only the result of the latest request is shown, even if an older renderer ignores cancellation and answers later.
- F3.3 `PreviewFrame` renders in `<iframe sandbox="" referrerpolicy="no-referrer" title=...>` via `srcdoc` set from JS. The document gets an injected CSP `default-src 'none'; img-src https: data:; style-src 'unsafe-inline'; font-src https: data:` and `<base target="_blank">`. Scripts never run, no fetch/XHR/CSS import is sent.
- F3.4 Width switch: desktop 600 px / phone 375 px.
- F3.5 `PreviewResult.Errors` are shown above the preview. A renderer exception is shown as an error, the editor keeps working.
- F3.6 Preview output is never written into the editor.
- F3.7 Without a registered renderer the preview pane is hidden.

## 5. F4 Monaco loading

- F4.1 Pinned Monaco version (latest 0.5x with the AMD `min/vs` build), shipped under `_content/BlazorHtmlEditor/monaco/<version>/`. Option `MonacoSource` = `Local` (default) or `Cdn(baseUrl)` via `services.AddBlazorHtmlEditor(o => ...)`.
- F4.2 The app adds nothing to `index.html`; the component imports its ES module (`_content/BlazorHtmlEditor/js/editor.js`) lazily on first render.
- F4.3 Monaco is loaded once per page (shared promise). The AMD loader is loaded without leaving its `require`/`define` in the global scope if another AMD loader was there before; a pre-existing `window.monaco` of a compatible version is reused.
- F4.4 Theme is per page: `vs`, `vs-dark`, `auto` (follows `prefers-color-scheme`, reacts to changes).
- F4.5 Workers load from the same source as Monaco (explicit `getWorkerUrl`), works under a strict CSP without `unsafe-eval` except `worker-src blob:` if Monaco needs it (document the exact CSP in README).

## 6. F5 Localization

- F5.1 All component texts (panel, buttons, errors, labels) come from an `HtmlEditorTexts` options object (English defaults), overridable per component parameter `Texts`. Monaco internal UI stays English.

## 7. Non-functional

- N1 Core has no .NET dependency besides `Microsoft.AspNetCore.Components.Web`. Monaco is downloaded only when an editor is rendered.
- N2 Accessibility: editor has `aria-label`; `tabFocusMode` toggled by Ctrl+M (Monaco built-in) and a visible hint under the editor; iframe has `title`; panel items are buttons reachable by keyboard.
- N3 Performance: 100 kB template is editable within 1 s after `SetValueAsync` in desktop Chromium with Monaco already loaded.
- N4 No UI framework dependency; styles via CSS custom properties (`--bhe-*`) with a documented list.
- N5 No comments in production code (ZCLOUD dev-guide), tests reference rule IDs.

## 8. Out of scope 2.0

Visual editor (GrapesJS), simple email form mode, template content validation, diff mode, Fakvio integration (separate PR).

## 9. Acceptance tests

- T1 bUnit: parameters, bind echo rules (F1.7, F1.8), `ReadOnly`, fallback when JS import fails, F2.4, F3.2 ordering with a fake renderer, F3.7, P3 wrapper mapping.
- T2 Playwright on demo WASM + demo Server: F1.1, F1.2, F1.3 (typing `<td>` adds no `</td>`), F1.4, F1.6-F1.10, F1.12 (Server, 100 kB), F1.13-F1.16, F2.1-F2.3, F3.3 (script does not run, no network request), F4.3 (page with another AMD loader).
- T3 CI (GitHub Actions, actions pinned by SHA): build + test on PR and push; pack both packages; install packed packages into a fresh WASM app for net8.0 and net10.0 and verify P2; publish to NuGet on tag `v*`.
- T4 Demo apps: `samples/Demo.Server` (Razor + RazorLight, `RazorTemplateEditor<TModel>` and `HtmlCodeEditor`), `samples/Demo.Wasm` (`{{...}}` Mustache syntax, fake renderer replacing placeholders with examples).
