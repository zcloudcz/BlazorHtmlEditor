# Dev notes: BHE-2.0 BlazorHtmlEditor 2.0

Branch `feature/v2`, spec `docs/spec-2.0.md` (2.0-spec.1), brief `docs/dev-brief-2.0.md`. Version `2.0.0-preview.1`. Nothing was pushed, tagged or published.

## Test runs (local, 2026-12-03)

| Suite | Command | Result |
|---|---|---|
| T1 bUnit and unit | `dotnet test tests/BlazorHtmlEditor.Tests` | **85 passed, 0 failed** |
| T2 Playwright (Chromium 1254, Microsoft.Playwright 1.65.0) | `dotnet test tests/BlazorHtmlEditor.Tests.Playwright` | **77 passed, 0 failed** (5 min 15 s). Each `(host)` theory runs on both `wasm` and `server`. |
| T3 consumer check (P2) | `bash eng/consumer-check.sh net8.0 artifacts/packages`, then the same with `net10.0` | **OK** for both: no RazorLight file in the published app, editor assets present |

The Playwright fixture publishes `samples/Demo.Wasm` (Release, about 10 s) and serves it from an in-process Kestrel. It starts `samples/Demo.Server` with `dotnet run --no-build` on a free port. Both use the default SignalR limits. Demo.Server sends a strict CSP header on every response, so every `server` test also runs under that CSP.

## Rule → tests → result

`[u]` = `tests/BlazorHtmlEditor.Tests` (bUnit/unit), `[e2e]` = `tests/BlazorHtmlEditor.Tests.Playwright` (both hosts unless marked). All listed tests pass.

| Rule | Tests | Result |
|---|---|---|
| P1 | [u] `P1_both_packages_target_net8_and_net10`. Build of both TFMs. Consumer check on net8.0 and net10.0. | pass |
| P2 | [e2e] `P2_published_wasm_app_contains_no_razorlight_assembly`. `eng/consumer-check.sh` (CI job `consumer-check`, net8.0 + net10.0). | pass |
| P3 | [u] `P3_wrapper_is_obsolete_with_BHE0001`, `P3_wrapper_maps_parameters_and_methods_to_HtmlCodeEditor_with_razor_language` | pass |
| P4 | Server and WebAssembly are covered by every [e2e] test. Hybrid (MAUI): manual steps in README; not automated. | gap (manual, verified later in Fakvio) |
| F1.1 | [e2e] `F1_1_loaded_values_read_back_ordinally_identical` (LF, CRLF, BOM, trailing spaces, tabs, `&nbsp;`, emoji, `<!--[if mso]>`, tables, `style`, with/without final newline). [u] `F1_14_textarea_round_trip_is_ordinally_identical`. | pass |
| F1.2 | [e2e] `F1_2_editing_one_character_changes_exactly_that_character` (BOM + CRLF document; insert, delete, Enter) | pass |
| F1.3 | [e2e] `F1_3_typing_inserts_only_what_was_typed` (typing `<td>` adds no `</td>`; quotes and brackets are not closed; Enter keeps indentation), `F1_3_defaults_disable_every_automatic_content_change` | pass |
| F1.4 | [e2e] `F1_4_mixed_line_endings_use_dominant_style_and_warn`. [u] `F1_4_mixed_line_endings_raise_OnWarning`, `F1_4_detects_bom_dominant_eol_and_mixed`. | pass |
| F1.5 | [e2e] `F1_5_and_F1_11_FormatAsync_reformats_only_when_called_and_raises_ValueChanged`; F1.3 tests (no format on type/paste) | pass |
| F1.6 | [e2e] `F1_6_editor_changes_immediately_and_only_the_notification_is_debounced` | pass |
| F1.7 | [e2e] `F1_7_parent_rerender_does_not_touch_editor_and_keeps_undo`. [u] `F1_7_parent_rerender_with_reported_value_does_not_touch_editor`, `F1_7_parent_rerender_with_last_given_value_does_not_touch_editor`, `F1_7_out_of_order_revisions_are_ignored`. | pass |
| F1.8 | [e2e] `F1_8_external_change_replaces_content_cancels_pending_notification_and_keeps_undo`, `F1_8_external_change_keeps_scroll_position`. [u] `F1_8_real_external_change_writes_once_with_next_sequence`, `F1_8_notification_based_on_older_write_is_ignored`. | pass |
| F1.9 | [e2e] `F1_9_GetValueAsync_returns_current_content_while_notification_is_pending`. [u] `F1_9_GetValueAsync_returns_js_content_while_notification_is_pending`, `F1_9_GetValueAsync_throws_on_js_failure_instead_of_returning_stale_value`. | pass |
| F1.10 | [e2e] `F1_10_FlushAsync_sends_pending_notification_immediately`, `F1_10_TemplateEditor_save_flushes_first`. [u] `F1_10_FlushAsync_raises_ValueChanged_before_it_returns`, `F1_10_save_flushes_the_editor_first`. | pass |
| F1.11 | [e2e] `F1_11_SetValueAsync_is_external_and_InsertAtCursorAsync_is_a_user_edit` (incl. ReadOnly). [u] `F1_11_SetValueAsync_is_an_external_write_without_ValueChanged`, `F1_11_InsertAtCursorAsync_and_FormatAsync_are_user_edits_that_raise_ValueChanged`, `F1_11_ReadOnly_InsertAtCursorAsync_and_FormatAsync_do_nothing`. | pass |
| F1.12 | [e2e] `F1_12_100_kB_value_round_trips_with_default_signalr_limit` (load, edit, flush, GetValueAsync, SetValueAsync; SHA-256 compared). [u] `F1_12_large_values_are_sent_to_js_as_a_stream`, `F1_12_large_values_are_pulled_from_js_as_a_stream`, `F1_12_threshold_is_16_kB_of_utf8`. | pass |
| F1.13 | [e2e] `F1_13_textarea_is_editable_when_monaco_fails_to_load`, `F1_13_monaco_takes_over_the_textarea_value_when_ready`. [u] `F1_13_fallback_textarea_when_js_import_fails_and_typing_raises_ValueChanged`, `F1_13_monaco_load_failure_is_reported_and_textarea_stays`, `F1_13_textarea_is_removed_after_monaco_is_ready`. | pass |
| F1.14 | [e2e] `F1_14_fallback_restores_crlf_and_bom_and_mixed_is_read_only`. [u] `F1_14_fallback_reads_restore_crlf_and_bom`, `F1_14_mixed_line_endings_are_read_only_in_fallback`, `F1_14_textarea_round_trip_is_ordinally_identical`. | pass |
| F1.15 | [e2e] `F1_15_dispose_during_loading_and_after_ready_leaves_nothing_behind` (no editor, model or marker left, no page errors). [u] `F1_15_dispose_during_create_disposes_the_late_instance`, `F1_15_dispose_never_throws_even_when_js_is_gone`, `F1_15_dispose_releases_the_js_instance`. | pass (timers and listeners covered by code review; see gaps) |
| F1.16 | [e2e] `F1_16_two_editors_on_one_page_work_independently`. [u] `F1_16_two_editors_get_independent_instances`. | pass |
| F1.17 | [u] `F1_17_no_console_output_in_library` (source scan of C#, Razor, JS), `F1_17_errors_go_to_ILogger_of_HtmlCodeEditor`. [e2e] `F1_17_library_writes_nothing_to_the_console`. | pass |
| F2.1 | [e2e] `F2_1_panel_groups_searches_and_inserts_at_cursor_with_focus_back`. [u] `F2_1_groups_by_group_with_null_group_last_and_localizable_label`, `F2_1_search_matches_key_and_description_case_insensitive`, `F2_1_click_inserts_open_key_close_at_cursor_and_returns_focus`, `F2_1_uses_editor_syntax_when_none_is_given`. | pass |
| F2.2 | [e2e] `F2_2_completion_after_open_replaces_typed_prefix_and_appends_close_once`, `F2_2_completion_shows_descriptions` | pass |
| F2.3 | [e2e] `F2_3_unknown_placeholders_get_warning_markers_ignored_prefixes_never`, `F2_3_empty_close_ends_key_at_first_character_not_matching_pattern`. [u] `F2_3_unknown_placeholder_message_is_localizable`. | pass |
| F2.4 | [u] `F2_4_placeholders_parameter_wins_over_provider`, `F2_4_provider_is_used_without_parameter`, `F2_4_no_parameter_and_no_provider_means_no_completion_and_no_markers`, `F2_4_panel_uses_provider_when_no_parameter`, `F2_4_panel_shows_nothing_without_parameter_and_provider` | pass |
| F3.1 | [e2e] `F3_1_and_F3_2_side_by_side_layout_and_preview_refresh_after_edit`, `F3_1_below_900_px_a_code_preview_switch_is_shown`. [u] `F3_1_code_left_preview_right_with_switch_and_placeholder_sidebar`, `F3_1_placeholder_panel_is_optional`. | pass |
| F3.2 | [u] `F3_2_only_the_latest_request_is_shown_even_if_an_older_one_answers_later` (fake renderer that ignores cancellation and answers out of order), `F3_2_preview_refreshes_after_the_delay_following_an_edit`, `F3_2_default_preview_delay_is_800_ms`. [e2e] `F3_1_and_F3_2_...`. | pass |
| F3.3 | [e2e] `F3_3_preview_runs_no_script_and_sends_no_request` (scripts, `fetch`, `<script src>`, `<link>`, `@import`, meta refresh, `onerror`: nothing runs, nothing completes, every attempt is blocked by the injected CSP). [u] `F3_3_iframe_is_sandboxed_without_referrer_and_has_title_and_srcdoc_is_set_from_js`, `F3_3_unchanged_html_is_not_pushed_again`. | pass |
| F3.4 | [e2e] `F3_4_preview_width_desktop_600_phone_375`. [u] `F3_4_width_switch_desktop_600_phone_375`, `F3_4_device_buttons_switch_preview_width`. | pass |
| F3.5 | [u] `F3_5_errors_are_shown_above_the_preview`, `F3_5_renderer_exception_is_shown_and_editor_keeps_working`, `F3_5_RazorLightPreviewRenderer_reports_compile_errors` | pass |
| F3.6 | [u] `F3_6_preview_output_is_never_written_into_the_editor` | pass |
| F3.7 | [e2e] `F3_7_template_editor_without_renderer_hides_preview`. [u] `F3_7_without_renderer_the_preview_pane_is_hidden`, `F3_7_registered_renderer_is_used`. | pass |
| F4.1 | [e2e] `F4_1_monaco_is_served_locally_from_the_pinned_version`. [u] `F4_1_pinned_monaco_copy_is_shipped_under_content_path`, `F4_1_cdn_source_is_passed_to_js_and_local_is_default`. | pass (CDN mode is only unit-tested, see gaps) |
| F4.2 | [e2e] `F4_2_and_N1_nothing_is_downloaded_until_an_editor_is_rendered`. [u] `F4_2_module_is_imported_lazily_from_content_path`. | pass |
| F4.3 | [e2e] `F4_3_amd_loader_globals_are_restored` (page with another AMD loader; plain page ends with no `require`/`define`). Shared promise by construction (`loadMonaco`); F1.16 test loads two editors with one Monaco. | pass |
| F4.4 | [e2e] `F4_4_auto_theme_follows_prefers_color_scheme` (wasm, Auto; switches live). [u] `F4_4_dark_theme_option_maps_to_vs_dark`. | pass |
| F4.5 | [e2e] `F4_5_works_under_strict_csp_without_unsafe_eval` (server; formatting starts the html worker; zero CSP violations) | pass |
| F5.1 | [u] `F5_1_texts_come_from_options_and_can_be_overridden_per_component`, `F5_1_template_editor_texts_are_overridable`, `N2_iframe_title_is_localizable`, `F2_1_groups_by_group_with_null_group_last_and_localizable_label`, `F2_3_unknown_placeholder_message_is_localizable` | pass |
| N1 | [u] `N1_core_has_no_dependency_besides_components_web`. [e2e] `F4_2_and_N1_nothing_is_downloaded_until_an_editor_is_rendered`. | pass |
| N2 | [e2e] `N2_aria_label_hint_and_ctrl_m_tab_focus_mode`. [u] `N2_editor_has_aria_label_and_visible_tab_focus_hint`, `N2_iframe_title_is_localizable`, `N2_panel_items_are_keyboard_reachable_buttons`. | pass |
| N3 | [e2e] `N3_100_kB_template_is_editable_within_1_second_after_SetValueAsync` (both hosts, < 1 s from click to first typed character) | pass |
| N4 | [u] `N4_styles_use_bhe_custom_properties_and_no_ui_framework` (also checks every `--bhe-*` variable is documented in README) | pass |
| N5 | [u] `N5_no_comments_in_production_code` (C#, Razor, JS, CSS of both packages; the vendored Monaco is excluded). Test names carry rule IDs. | pass |
| T1 | [u] all of the above plus `T1_parameters_have_spec_defaults_and_are_passed_to_js`, `T1_changed_parameters_are_pushed_with_update`, `T1_ReadOnly_is_pushed_to_js_and_fallback_textarea` | pass |
| T2 | `tests/BlazorHtmlEditor.Tests.Playwright`, 77 tests | pass |
| T3 | `.github/workflows/ci.yml` (build, bUnit, Playwright, pack, consumer check net8.0/net10.0; actions pinned by SHA), `.github/workflows/release.yml` (tag `v*` → `NUGET_API_KEY` push). The consumer check was run locally; the workflows have not run on GitHub yet (nothing pushed). | pass locally / CI not yet exercised |
| T4 | `samples/Demo.Server` (`/razor` RazorTemplateEditor with RazorLight, `/html` HtmlCodeEditor), `samples/Demo.Wasm` (`/mustache`, fake renderer). [e2e] `T4_server_demo_renders_razor_template_with_razorlight_preview`, `T4_wasm_demo_renders_mustache_template_with_fake_renderer`. | pass |
| D5 | [u] `D5_AddBlazorHtmlEditorRazorLight_registers_1x_services`, `D5_RazorTemplateEditor_keeps_1x_parameters_and_uses_razor_preview`, `D5_RazorLightPreviewRenderer_renders_model` | pass |

## ROZPOR

None. No spec rule turned out to be impossible or contradictory.

## Monaco

- Version **0.58.0**: the latest 0.5x that still ships the AMD `min/vs` build (AMD is deprecated upstream).
- Vendored by `node eng/update-monaco.mjs 0.58.0`. The script copies only the AMD dependency closure of `vs/editor/editor.main`, plus the preloaded `html`, `htmlMode`, `css`, `javascript` (and `typescript`) chunks, plus the `editor` and `html` worker assets. It regenerates `wwwroot/js/monaco-manifest.js` (version, preload list, hashed worker file names).
- Size: full `min/vs` was 18 MB / 143 files. Shipped: **5.8 MB on disk, 25 files (5.59 MB of `vs`)** under `src/BlazorHtmlEditor/wwwroot/monaco/0.58.0/`. The packed `BlazorHtmlEditor.2.0.0-preview.1.nupkg` is 1.7 MB (6.3 MB unpacked).
- Dropped: all other basic languages, the css/json/typescript language services and workers, `min-maps`, NLS translations (Monaco UI stays English per F5.1) and the ESM-only `editorWebWorkerMain`.

## Design notes (synchronization)

- C# keeps `_lastKnownValue` (the value both sides agree on) and `_paramValue` (the last `Value` parameter). It writes to JS only when `Value` changed *and* differs from `_lastKnownValue`. That covers both clauses of F1.7: the reported value, and the value it was last given.
- **Write sequence:** every .NET→JS external write increments `_writeSeq`. JS stamps every notification with the last applied sequence, and .NET drops notifications from older writes. This closes the in-flight race on Blazor Server where a stale `OnChanged` would undo a newer `Value`. JS ignores out-of-order writes, which can happen when a streamed write completes after a later direct one.
- **Revision:** JS increments `rev` on each user change, and .NET ignores `rev <= lastRev`. `FlushAsync` returns the text directly in its result, so `ValueChanged` has completed when it returns, and a late debounced notification for the same revision is a no-op.
- JS keeps at most one notification in flight. .NET applies notifications under an async lock, so async `ValueChanged` handlers cannot interleave. An `AsyncLocal` reentrancy guard keeps `FlushAsync` called from inside `ValueChanged` deadlock-free.
- External writes are a minimal prefix/suffix edit via `pushEditOperations`, adjusted so it never splits CRLF or surrogate pairs. Change events are suppressed in `try/finally`, the edit is undoable, scroll is restored, and Monaco adjusts the cursor.
- The fallback `<textarea>` is owned by JS once the module is loaded: JS handles input, debouncing and EOL/BOM restore, and on Monaco take-over it reports any text typed meanwhile. A pure C# `@oninput` path is used only when the JS module cannot be imported.

## Deviations and interpretations

1. **Completion provider:** one provider per language id at any time. When a syntax with a new trigger character appears, the provider is re-registered with the union of trigger characters.
2. **F2.3 token matching is strict:** a placeholder is `Open` + text matching `KeyPattern` + `Close`. `{{ Name }}` with inner spaces is not treated as a placeholder (no marker, and no false positive).
3. **F1.12 threshold:** JS→.NET uses the stream when the UTF-8 size of the JSON-encoded string exceeds 16 kB. This keeps the SignalR message under 32 kB even for quote- and newline-heavy text. .NET→JS uses the UTF-8 byte count of the value.
4. **F1.4:** loading a mixed document raises the warning but not `ValueChanged`. The normalized text reaches the parent with the next user edit, `FlushAsync` or `GetValueAsync`. A lone CR counts as mixed.
5. **Theme** is configured via `AddBlazorHtmlEditor` options only (it is page-global in Monaco), not as a component parameter.
6. **Worker loading:** the AMD `editor.main` installs a `blob:` worker factory. `editor.js` replaces it with `getWorker`/`getWorkerUrl` that start the classic worker scripts directly (same origin), or through `_content/BlazorHtmlEditor/js/worker.js` for a CDN. The CSP therefore needs `worker-src 'self'` and no `blob:`.
7. **AMD isolation details:** a foreign `require`/`define` is removed before injecting `loader.js` (Monaco's loader refuses to install over `define.amd`) and restored afterwards. `loader.js` declares a top-level `var define`, so `window.define` stays as a non-configurable property; it is set back to the previous value, or to `undefined`. The `AMDLoader` global also remains. Because later lazy AMD loads would hit the restored globals, the html/css/javascript chunks are preloaded; other Monaco languages are not supported.
8. **Additions beyond the spec:**
   - a `Texts` parameter on all components (F5.1 requires per-component override)
   - `HtmlCodeEditor.EffectivePlaceholderSyntax`, `EffectivePlaceholders` and `IsMonacoReady`
   - `TemplateEditor` parameters (`PreviewRenderer`, `PreviewDelayMs`, `InitialPane`, `ShowSaveButton`/`OnSave`, `Title`, `Height`, ...)
   - `MonacoSource.JsDelivr()`, `BlazorHtmlEditorOptions.MaxValueBytes` (10 MB default stream limit)
   - `RazorLightEngines` (shared engine, `Create(Assembly)` for hosts without an entry-assembly compilation context)
   - `AddBlazorHtmlEditorRazorLight<TModel>(sampleModel)`
9. **Repository layout:** an extra `samples/Demo.Shared` Razor class library holds the pages used by both demos and by the Playwright tests (harness, two editors, dispose, AMD, preview, Mustache). It references only the core package, so P2 holds for Demo.Wasm.
10. **Razor language:** Monaco's built-in `razor` id is not used. The 1.x tokenizer (English, no console output) is registered as `bhe-razor` in `js/razor-language.js`. The 1.x Razor snippet completions (`@if`, `@foreach`, ...) were dropped so that F1.3 holds (no content without a keystroke inserting it); `@Model.` placeholder completion replaces the useful part.
11. **Preview document:** built with `DOMParser`, which is inert and fetches nothing, then serialized. `<meta http-equiv="refresh">` is removed because sandboxed frames may still navigate themselves.
12. **Playwright** uses `Microsoft.Playwright` 1.65.0 because it matches the locally installed Chromium 1254 (1.65.1+ expects 1255). CI installs the browser itself.

## Known gaps

- **P4 Hybrid** is not automated. Manual steps are in the README (offline MAUI run).
- **CDN mode** (`MonacoSource.Cdn`) is covered by unit tests of the option plumbing only. No browser test runs against a real CDN.
- **CSP under WebAssembly** is not exercised by tests (Demo.Wasm sets no CSP). The CSP test runs on Blazor Server.
- **Dispose and pending edits:** disposing the component does not flush a pending debounced notification. Edits made less than `DebounceMs` before navigation are not reported. Hosts that save on navigation should call `FlushAsync` first.
- **F1.15 timers and listeners:** these are verified by code review (`dispose()` clears timers, removes the textarea listener, disposes model listeners, and releases the theme listener and completion providers when the last instance goes). Only editors, models and markers are asserted in the browser.
- **RazorLight memory:** every distinct template text compiles a new, non-collectible assembly, so long editing sessions with live preview grow server memory. This is inherited from 1.x and RazorLight; the cache key is now SHA-256 instead of `string.GetHashCode`.
- **Monaco's AMD build is deprecated upstream.** The next Monaco upgrade will need an ESM-based loader in `editor.js`.
- **GitHub Actions** workflows are written and pinned by SHA but have not run (nothing pushed).
