# Dev brief: BHE-2.0 BlazorHtmlEditor 2.0

Goal: Implement BlazorHtmlEditor 2.0 exactly per `docs/spec-2.0.md` on branch `feature/v2`.
Spec: `docs/spec-2.0.md` version 2.0-spec.1 (all sections). The spec is always right; if it is impossible or contradictory, stop that part and write `ROZPOR: <rule id> <why>` into `docs/dev-notes.md`, then continue with other parts.

Acceptance criteria: every rule ID in the spec (P1-P4, F1.1-F1.17, F2.1-F2.4, F3.1-F3.7, F4.1-F4.5, F5.1, N1-N5) and tests T1-T4.

Repo layout target:
```
src/BlazorHtmlEditor/            (move existing project here)
src/BlazorHtmlEditor.RazorLight/
samples/Demo.Server/  samples/Demo.Wasm/
tests/BlazorHtmlEditor.Tests/            xUnit + bUnit + Shouldly
tests/BlazorHtmlEditor.Tests.Playwright/ xUnit + Microsoft.Playwright, hosts the demo apps itself (WebApplicationFactory or Kestrel on a free port)
docs/spec-2.0.md  docs/dev-notes.md  README.md  CHANGELOG.md
.github/workflows/ci.yml (build+test on PR/push, pack, consumer check P2), release.yml (tag v* -> nuget push, secret NUGET_API_KEY)
```

Technical design (from the approved review, follow unless the spec says otherwise):
- JS: one ES module `wwwroot/js/editor.js`, imported via `IJSRuntime.InvokeAsync<IJSObjectReference>("import", "./_content/BlazorHtmlEditor/js/editor.js")`. No `window.*` globals except what Monaco itself needs. Instance handle per element; cancellable init (dispose during load must clean up a late-created editor).
- AMD isolation (F4.3): save `window.require`/`window.define`, inject `loader.js`, capture Monaco's `require`, configure `paths.vs`, load `vs/editor/editor.main`, restore the previous globals. Shared promise.
- Monaco copy (F4.1): download the npm tarball `monaco-editor@<latest 0.5x that still has min/vs AMD build>` and copy only `min/vs` into `src/BlazorHtmlEditor/wwwroot/monaco/<ver>/vs`. Commit it. Note the version and size in dev-notes. Remove `min-maps` to keep size down.
- Fidelity (F1.1-F1.4): on load strip a leading BOM and remember it; detect EOL (only CRLF -> CRLF, only LF -> LF, mixed -> dominant + warning); `model.setEOL`; read = BOM + `model.getValue(monaco.editor.EndOfLinePreference.TextDefined)`. Editor options: formatOnPaste/OnType false, autoIndent 'keep', trimAutoWhitespace false, autoClosingBrackets/Quotes 'never', autoClosingOvertype 'never', autoSurround 'never', linkedEditing false; disable HTML auto closing tags via `monaco.languages.html.htmlDefaults.setOptions({...autoClosingTags:false})` or the equivalent for the shipped version (verify by a Playwright test typing `<td>`).
- Bind (F1.6-F1.11): C# keeps `_lastKnownValue`; `OnParametersSetAsync` writes to JS only when `Value != _lastKnownValue`; `[JSInvokable] OnChanged` sets `_lastKnownValue` before `ValueChanged.InvokeAsync`. JS: debounce only the notification; external set = compare, then `pushEditOperations` full range, suppress own change event in try/finally, restore selection/scroll, cancel pending notification.
- Large values (F1.12): above 16 kB JS notifies .NET with a revision only and .NET pulls the text via a JS call returning `IJSStreamReference` (read with an explicit max size, e.g. 10 MB); .NET->JS for large values via `DotNetStreamReference`.
- Fallback (F1.13-F1.14): the component renders a `<textarea>` initially; JS hides it when Monaco is ready, taking its current value. Fallback input goes through the same EOL/BOM restore.
- Placeholders (F2): completion provider registered once per language id, per-model key lists in a Map; markers via `setModelMarkers` debounced 500 ms.
- Preview (F3): sequence number + CancellationTokenSource; `PreviewFrame` sets `srcdoc` via JS after injecting the CSP meta + base target.
- Logging: `ILogger<T>` only; no console output in library C# or JS.
- No comments in production code (no XML doc either). Tests named with rule IDs, e.g. `F1_7_parent_rerender_with_reported_value_does_not_touch_editor`.
- Remove GrapesJS/design canvas assets, `monaco-loader.js`, `monaco-interop.js` (replaced), Czech strings in razor-monarch (move Razor tokenizer into editor.js module or an imported module, English).

Environment:
- .NET: `export PATH=$HOME/.dotnet:$PATH DOTNET_ROOT=$HOME/.dotnet` (SDK 10.0.403, runtimes 8.0.33 and 10.0.14). net8 targets build with SDK 10.
- Playwright browsers are in `~/.cache/ms-playwright` (chromium-1254). If the .NET Playwright package version needs another build, run its `playwright.ps1 install chromium` via `pwsh` or `node`-based `npx playwright@<matching> install chromium`.
- Node v26 available for fetching the Monaco tarball (`npm pack monaco-editor@x`).
- Docker available, not needed.

Process:
1. Work only on branch `feature/v2` in this repo. Commit in logical steps (restructure, core editor, fidelity+bind, fallback+lifecycle, placeholders, preview, RazorLight package, demos, tests, CI, docs). Conventional commit messages. Do NOT push, do NOT tag, do NOT publish.
2. Tests first per rule where practical; all tests must pass: `dotnet test` for bUnit and Playwright.
3. At the end write `docs/dev-notes.md`: table rule ID -> test(s) -> result, any ROZPOR, deviations, Monaco version/size, known gaps. Update README (usage for WASM/Server/Hybrid, migration from 1.x, CSP, CSS variables) and CHANGELOG. Version 2.0.0-preview.1 in csproj.
4. Final answer: short summary, test counts (passed/failed), open issues.

Out of scope: Fakvio changes, pushing, NuGet publish, MAUI test project (document manual Hybrid check steps instead; P4 is verified later in Fakvio).
Risks: Monaco HTML auto-close option naming differs between versions; worker loading under `_content`; SignalR stream limits on Server; bUnit cannot run Monaco (mock the JS module).
Decisions: Martin 2026-12-01 approved review recommendations (local Monaco, drop GrapesJS, MIT, diff later).
