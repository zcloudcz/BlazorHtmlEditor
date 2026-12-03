# Dev notes: BHE-2.0 BlazorHtmlEditor 2.0

Branch `feature/v2`, spec `docs/spec-2.0.md` (2.0-spec.1), brief `docs/dev-brief-2.0.md`. Version `2.0.0-preview.1`. Nothing was pushed, tagged or published.

## Test runs

### Phase 2 round 3 (review 3), 2026-12-03, final code at `5b1e1a3` (later commits change only docs)

All runs were network-isolated: `bwrap --dev-bind / / --unshare-net --die-with-parent dotnet test ... -c Release --no-build`, run consecutively on the same build.

| Run | Suite | Result | Duration | Load at start |
|---|---|---|---|---|
| unit | `tests/BlazorHtmlEditor.Tests` (Release) | **116 passed, 0 failed** | 2 s | |
| 1 | `tests/BlazorHtmlEditor.Tests.Playwright` (Release) | **122 passed, 0 failed** | 2 min 50 s | 3.4 |
| 2 | `tests/BlazorHtmlEditor.Tests.Playwright` (Release) | **122 passed, 0 failed** | 2 min 47 s | 2.1 |
| 3 | `tests/BlazorHtmlEditor.Tests.Playwright` (Release) | **122 passed, 0 failed** | 3 min 25 s | 2.1 |

Measurements (in-page timers, round 3 series):

| Measurement | run 1 | run 2 | run 3 |
|---|---|---|---|
| N3 server: 100 kB `SetValueAsync` → applied / editable | 38 / 49 ms | 42 / 54 ms | 64 / 75 ms |
| N3 wasm: applied / editable | 123 / 134 ms | 127 / 137 ms | 124 / 135 ms |
| F3.2 server: keystroke → preview (`DebounceMs` 300) | 805 ms | 805 ms | 803 ms |
| F3.2 wasm: keystroke → preview (`DebounceMs` 300) | 833 ms | 854 ms | 853 ms |
| F3.2 server: keystroke → preview (`DebounceMs` 1000) | 1003 ms | 1008 ms | 1007 ms |
| F3.2 wasm: keystroke → preview (`DebounceMs` 1000) | 1029 ms | 1049 ms | 1029 ms |
| N3 (review 3) server: undo → preview | 806 ms | 807 ms | 811 ms |
| N3 (review 3) wasm: undo → preview | 828 ms | 829 ms | 826 ms |

### Phase 2 round 2 (review 2), 2026-12-03 (superseded by round 3), final code at `ce0267f`

All runs were network-isolated: `bwrap --dev-bind / / --unshare-net --die-with-parent dotnet test ... -c Release --no-build`, run consecutively.

| Run | Suite | Result | Duration | Load at start |
|---|---|---|---|---|
| unit | `tests/BlazorHtmlEditor.Tests` (Release) | **114 passed, 0 failed** | 3 s | |
| 1 | `tests/BlazorHtmlEditor.Tests.Playwright` (Release) | **112 passed, 0 failed** | 3 min 47 s | 6.1 |
| 2 | `tests/BlazorHtmlEditor.Tests.Playwright` (Release) | **112 passed, 0 failed** | 4 min 35 s | 6.4 |
| 3 | `tests/BlazorHtmlEditor.Tests.Playwright` (Release) | **112 passed, 0 failed** | 4 min 6 s | 8.0 |

A first Release series on `bee5e1c` gave 112/112, 112/112 and 111/112. The one failure was the new R2-1 test on Server: its helper waited for the iframe `load` event after re-assigning `srcdoc`, and that event can be missed when the same frame re-navigates. The product output was correct (the `srcdoc` matched). `ce0267f` makes both preview helpers wait for the new document's `readyState` and content instead; the series above was then run again from scratch.

Measurements (in-page timers, round 2 final series):

| Measurement | run 1 | run 2 | run 3 |
|---|---|---|---|
| N3 server: 100 kB `SetValueAsync` → applied / editable | 128 / 142 ms | 88 / 104 ms | 210 / 263 ms |
| N3 wasm: applied / editable | 207 / 230 ms | 203 / 223 ms | 450 / 480 ms |
| F3.2 server / wasm: last keystroke → preview (`DebounceMs` 300) | 802 / 822 ms | 803 / 821 ms | 802 / 874 ms |
| F3.2 server / wasm: last keystroke → preview (`DebounceMs` 1000) | 1005 / 1033 ms | 1007 / 1030 ms | 1004 / 1025 ms |

### Phase 2 round 1 (review 1), 2026-12-03 (superseded by round 2), final code at `a19b66e` (later commits change only docs)

All runs were network-isolated: `bwrap --dev-bind / / --unshare-net --die-with-parent dotnet test ...`. The machine has docker veth churn and other workloads (load average shown); the Playwright fixture publishes both demos with `--no-restore`, so no network is needed.

| Run | Configuration | Suite | Result | Duration | Load at start |
|---|---|---|---|---|---|
| unit | Release | `tests/BlazorHtmlEditor.Tests` | **114 passed, 0 failed** | 6 s | |
| 1 | Release | `tests/BlazorHtmlEditor.Tests.Playwright` | **96 passed, 0 failed** | 3 min 11 s | 12.3 |
| 2 | Release | `tests/BlazorHtmlEditor.Tests.Playwright` | **96 passed, 0 failed** | 2 min 47 s | 9.5 |
| 3 | Release | `tests/BlazorHtmlEditor.Tests.Playwright` | **96 passed, 0 failed** | 2 min 59 s | 7.9 |
| unit | Debug | `tests/BlazorHtmlEditor.Tests` | **114 passed, 0 failed** | 3 s | 5.4 |
| Debug | Debug | `tests/BlazorHtmlEditor.Tests.Playwright` | **96 passed, 0 failed** | 2 min 20 s | 5.4 |
| T3 | Release packages | `eng/consumer-check.sh net8.0` and `net10.0` | **OK** (local nupkg restored, SHA-256 `3d4100e6…e285` matches, no RazorLight, assets present) | | |

An earlier 3× series on the code before the last test fix (commit `ba3a9cf`) gave 96/96, 96/96 and 93/96. The 3 failures in that third run happened at load average 21:

- `F2_1(server)`: a test race. The filtered panel was counted before the Server re-render; fixed with `ToHaveCountAsync`.
- `N3(wasm)`: measured 1259 ms until editable (see N3 below).
- `F1_15(server)`: `WaitForCleanStatsAsync` timed out. This did not reproduce in 4 isolated reruns or in the 4 later full runs. The wait now names the counter that did not return to zero, so a recurrence is diagnosable. It is listed under open issues.

### Measurements (Playwright, in-page timers)

| Measurement | Release run 1 | run 2 | run 3 | Earlier run under load 21 |
|---|---|---|---|---|
| N3 server: 100 kB `SetValueAsync` → applied / editable | 109 / 124 ms | 78 / 93 ms | 112 / 128 ms | 201 / 234 ms |
| N3 wasm: applied / editable | 561 / 590 ms | 185 / 200 ms | 185 / 201 ms | **1137 / 1259 ms (fails N3)** |
| F3.2 server: last keystroke → preview rendered | 808 ms | 807 ms | 808 ms | 810 ms |
| F3.2 wasm: last keystroke → preview rendered | 870 ms | 817 ms | 818 ms | 876 ms |

N3 is met on both hosts under normal load. On WebAssembly under heavy host load (load average around 21) it was missed once (1.26 s). The test keeps the 1 s threshold and reports the measured numbers; it was not loosened.

### Phase 1, 2026-12-03 (superseded)

Phase 1 reported 77/77 Playwright tests. That was a Debug run only. In Release the suite failed on the server host (38/77, review item 15); see the root cause below.

## Rule → tests → result

`[u]` = `tests/BlazorHtmlEditor.Tests` (bUnit/unit), `[e2e]` = `tests/BlazorHtmlEditor.Tests.Playwright` (both hosts unless marked). All listed tests pass.

| Rule | Tests | Result |
|---|---|---|
| P1 | [u] `P1_both_packages_target_net8_and_net10`. Build of both TFMs. Consumer check on net8.0 and net10.0. | pass |
| P2 | [e2e] `P2_published_wasm_app_contains_no_razorlight_assembly`. `eng/consumer-check.sh` (CI job `consumer-check`, net8.0 + net10.0). | pass |
| P3 | [u] `P3_wrapper_is_obsolete_with_BHE0001`, `P3_wrapper_maps_parameters_and_methods_to_HtmlCodeEditor_with_razor_language` Review 1: [u] `P3_RazorCodeEditor_DisposeAsync_is_public_and_idempotent`. | pass |
| P4 | Server and WebAssembly are covered by every [e2e] test. Hybrid (MAUI): manual steps in README; not automated. | gap (manual, verified later in Fakvio) |
| F1.1 | [e2e] `F1_1_loaded_values_read_back_ordinally_identical` (LF, CRLF, BOM, trailing spaces, tabs, `&nbsp;`, emoji, `<!--[if mso]>`, tables, `style`, with/without final newline). [u] `F1_14_textarea_round_trip_is_ordinally_identical`. Review 1: [e2e] `F1_1_library_owns_exactly_one_leading_BOM_and_a_second_one_is_content`. | pass |
| F1.2 | [e2e] `F1_2_editing_one_character_changes_exactly_that_character` (BOM + CRLF document; insert, delete, Enter) | pass |
| F1.3 | [e2e] `F1_3_typing_inserts_only_what_was_typed` (typing `<td>` adds no `</td>`; quotes and brackets are not closed; Enter keeps indentation), `F1_3_defaults_disable_every_automatic_content_change` Review 1: [e2e] `F1_3_paste_preserves_whitespace_and_auto_indent_keeps_blank_line_indentation`; the defaults test now asserts the model `trimAutoWhitespace=false`. | pass |
| F1.4 | [e2e] `F1_4_mixed_line_endings_use_dominant_style_and_warn`. [u] `F1_4_mixed_line_endings_raise_OnWarning`, `F1_4_detects_bom_dominant_eol_and_mixed`. | pass |
| F1.5 | [e2e] `F1_5_and_F1_11_FormatAsync_reformats_only_when_called_and_raises_ValueChanged`; F1.3 tests (no format on type/paste) Review 1: [e2e] `F1_5_native_format_shortcuts_do_nothing_and_FormatAsync_still_formats`. | pass |
| F1.6 | [e2e] `F1_6_editor_changes_immediately_and_only_the_notification_is_debounced` | pass |
| F1.7 | [e2e] `F1_7_parent_rerender_does_not_touch_editor_and_keeps_undo`. [u] `F1_7_parent_rerender_with_reported_value_does_not_touch_editor`, `F1_7_parent_rerender_with_last_given_value_does_not_touch_editor`, `F1_7_out_of_order_revisions_are_ignored`. Review 1: [u] `F1_7_parameter_write_paused_in_OnWarning_is_superseded_by_a_newer_parameter`. | pass |
| F1.8 | [e2e] `F1_8_external_change_replaces_content_cancels_pending_notification_and_keeps_undo`, `F1_8_external_change_keeps_scroll_position`. [u] `F1_8_real_external_change_writes_once_with_next_sequence`, `F1_8_notification_based_on_older_write_is_ignored`. Review 1: [u] `F1_8_reentrant_external_writes_keep_sequence_and_payload_together`. | pass |
| F1.9 | [e2e] `F1_9_GetValueAsync_returns_current_content_while_notification_is_pending`. [u] `F1_9_GetValueAsync_returns_js_content_while_notification_is_pending`, `F1_9_GetValueAsync_throws_on_js_failure_instead_of_returning_stale_value`. Review 1: [u] `F1_9_GetValueAsync_during_startup_waits_for_the_js_instance`, `F1_9_GetValueAsync_throws_when_no_editor_module_can_be_loaded`. [e2e] `F1_9_GetValueAsync_during_startup_returns_text_typed_before_the_module_loaded`. | pass |
| F1.10 | [e2e] `F1_10_FlushAsync_sends_pending_notification_immediately`, `F1_10_TemplateEditor_save_flushes_first`. [u] `F1_10_FlushAsync_raises_ValueChanged_before_it_returns`, `F1_10_save_flushes_the_editor_first`. Review 1: [u] `F1_10_flush_failure_throws_and_is_not_acknowledged`, `F1_10_TemplateEditor_save_is_aborted_with_OnError_when_flush_fails`. | pass |
| F1.11 | [e2e] `F1_11_SetValueAsync_is_external_and_InsertAtCursorAsync_is_a_user_edit` (incl. ReadOnly). [u] `F1_11_SetValueAsync_is_an_external_write_without_ValueChanged`, `F1_11_InsertAtCursorAsync_and_FormatAsync_are_user_edits_that_raise_ValueChanged`, `F1_11_ReadOnly_InsertAtCursorAsync_and_FormatAsync_do_nothing`. | pass |
| F1.12 | [e2e] `F1_12_100_kB_value_round_trips_with_default_signalr_limit` (load, edit, flush, GetValueAsync, SetValueAsync; SHA-256 compared). [u] `F1_12_large_values_are_sent_to_js_as_a_stream`, `F1_12_large_values_are_pulled_from_js_as_a_stream`, `F1_12_threshold_is_16_kB_of_utf8`. Review 1: [u] `F1_12_flush_reads_exactly_the_reported_revision_and_acknowledges_it`, `F1_12_failed_pull_of_a_notification_is_not_acknowledged`. [e2e] `F1_12_and_F1_13_fallback_module_streams_a_100_kB_edit_when_editor_js_cannot_be_imported`. | pass |
| F1.13 | [e2e] `F1_13_textarea_is_editable_when_monaco_fails_to_load`, `F1_13_monaco_takes_over_the_textarea_value_when_ready`. [u] `F1_13_fallback_textarea_when_js_import_fails_and_typing_raises_ValueChanged`, `F1_13_monaco_load_failure_is_reported_and_textarea_stays`, `F1_13_textarea_is_removed_after_monaco_is_ready`. Review 1: [u] `F1_13_fallback_module_takes_over_when_the_editor_module_cannot_be_imported`. [e2e] `F1_12_and_F1_13_fallback_module_streams_a_100_kB_edit_when_editor_js_cannot_be_imported`. | pass |
| F1.14 | [e2e] `F1_14_fallback_restores_crlf_and_bom_and_mixed_is_read_only`. [u] `F1_14_fallback_reads_restore_crlf_and_bom`, `F1_14_mixed_line_endings_are_read_only_in_fallback`, `F1_14_textarea_round_trip_is_ordinally_identical`. | pass |
| F1.15 | [e2e] `F1_15_dispose_during_loading_and_after_ready_leaves_nothing_behind` (no editor, model or marker left, no page errors). [u] `F1_15_dispose_during_create_disposes_the_late_instance`, `F1_15_dispose_never_throws_even_when_js_is_gone`, `F1_15_dispose_releases_the_js_instance`. Review 1: [u] `F1_15_dispose_uses_the_instance_id_assigned_before_create`. [e2e] `F1_15_dispose_while_create_is_pending_leaves_no_instance_model_listener_or_timer`; both e2e dispose tests now assert `__bheStats()` (instances, pending creates/disposals, editors, models, timers, textarea listeners, snapshots, placeholder models, completion providers, theme listeners) returns to zero. | pass (timers and listeners covered by code review; see gaps) |
| F1.16 | [e2e] `F1_16_two_editors_on_one_page_work_independently`. [u] `F1_16_two_editors_get_independent_instances`. | pass |
| F1.17 | [u] `F1_17_no_console_output_in_library` (source scan of C#, Razor, JS), `F1_17_errors_go_to_ILogger_of_HtmlCodeEditor`. [e2e] `F1_17_library_writes_nothing_to_the_console`. | pass |
| F2.1 | [e2e] `F2_1_panel_groups_searches_and_inserts_at_cursor_with_focus_back`. [u] `F2_1_groups_by_group_with_null_group_last_and_localizable_label`, `F2_1_search_matches_key_and_description_case_insensitive`, `F2_1_click_inserts_open_key_close_at_cursor_and_returns_focus`, `F2_1_uses_editor_syntax_when_none_is_given`. | pass |
| F2.2 | [e2e] `F2_2_completion_after_open_replaces_typed_prefix_and_appends_close_once`, `F2_2_completion_shows_descriptions` | pass |
| F2.3 | [e2e] `F2_3_unknown_placeholders_get_warning_markers_ignored_prefixes_never`, `F2_3_empty_close_ends_key_at_first_character_not_matching_pattern`. [u] `F2_3_unknown_placeholder_message_is_localizable`. | pass |
| F2.4 | [u] `F2_4_placeholders_parameter_wins_over_provider`, `F2_4_provider_is_used_without_parameter`, `F2_4_no_parameter_and_no_provider_means_no_completion_and_no_markers`, `F2_4_panel_uses_provider_when_no_parameter`, `F2_4_panel_shows_nothing_without_parameter_and_provider` Review 1: [u] `F2_4_late_provider_result_is_ignored_after_an_explicit_empty_list_arrives`, `F2_4_panel_ignores_a_late_provider_result_and_cancels_it_on_dispose`. | pass |
| F3.1 | [e2e] `F3_1_and_F3_2_side_by_side_layout_and_preview_refresh_after_edit`, `F3_1_below_900_px_a_code_preview_switch_is_shown`. [u] `F3_1_code_left_preview_right_with_switch_and_placeholder_sidebar`, `F3_1_placeholder_panel_is_optional`. | pass |
| F3.2 | [u] `F3_2_only_the_latest_request_is_shown_even_if_an_older_one_answers_later` (fake renderer that ignores cancellation and answers out of order), `F3_2_preview_refreshes_after_the_delay_following_an_edit`, `F3_2_default_preview_delay_is_800_ms`. [e2e] `F3_1_and_F3_2_...`. Review 1: [u] `F3_2_manual_refresh_flushes_without_scheduling_a_second_render`, `F3_2_preview_delay_counts_from_the_edit_time_not_from_the_notification`, `F3_2_auto_refresh_can_be_disabled`. [e2e] `F3_2_preview_renders_once_between_800_and_1100_ms_after_the_last_keystroke`. | pass |
| F3.3 | [e2e] `F3_3_preview_runs_no_script_and_sends_no_request` (scripts, `fetch`, `<script src>`, `<link>`, `@import`, meta refresh, `onerror`: nothing runs, nothing completes, every attempt is blocked by the injected CSP). [u] `F3_3_iframe_is_sandboxed_without_referrer_and_has_title_and_srcdoc_is_set_from_js`, `F3_3_unchanged_html_is_not_pushed_again`. Review 1: [e2e] `F3_3_preview_wrapper_cannot_be_escaped_and_issues_no_request` (zero request events including failed/blocked, no navigation); the earlier test now also requires zero attempts. [u] `F3_3_PreviewFrame_disposes_a_module_reference_that_arrives_after_disposal`. | pass |
| F3.4 | [e2e] `F3_4_preview_width_desktop_600_phone_375`. [u] `F3_4_width_switch_desktop_600_phone_375`, `F3_4_device_buttons_switch_preview_width`. | pass |
| F3.5 | [u] `F3_5_errors_are_shown_above_the_preview`, `F3_5_renderer_exception_is_shown_and_editor_keeps_working`, `F3_5_RazorLightPreviewRenderer_reports_compile_errors` | pass |
| F3.6 | [u] `F3_6_preview_output_is_never_written_into_the_editor` | pass |
| F3.7 | [e2e] `F3_7_template_editor_without_renderer_hides_preview`. [u] `F3_7_without_renderer_the_preview_pane_is_hidden`, `F3_7_registered_renderer_is_used`. | pass |
| F4.1 | [e2e] `F4_1_monaco_is_served_locally_from_the_pinned_version`. [u] `F4_1_pinned_monaco_copy_is_shipped_under_content_path`, `F4_1_cdn_source_is_passed_to_js_and_local_is_default`. | pass (CDN mode is only unit-tested, see gaps) |
| F4.2 | [e2e] `F4_2_and_N1_nothing_is_downloaded_until_an_editor_is_rendered`. [u] `F4_2_module_is_imported_lazily_from_content_path`. | pass |
| F4.3 | [e2e] `F4_3_amd_loader_globals_are_restored` (page with another AMD loader; plain page ends with no `require`/`define`). Shared promise by construction (`loadMonaco`); F1.16 test loads two editors with one Monaco. Review 1: [e2e] `F4_3_monaco_load_is_retried_after_a_failed_load` (also checks the major.minor gate). | pass |
| F4.4 | [e2e] `F4_4_auto_theme_follows_prefers_color_scheme` (wasm, Auto; switches live). [u] `F4_4_dark_theme_option_maps_to_vs_dark`. | pass |
| F4.5 | [e2e] `F4_5_works_under_strict_csp_without_unsafe_eval` (server; formatting starts the html worker; zero CSP violations) | pass |
| F5.1 | [u] `F5_1_texts_come_from_options_and_can_be_overridden_per_component`, `F5_1_template_editor_texts_are_overridable`, `N2_iframe_title_is_localizable`, `F2_1_groups_by_group_with_null_group_last_and_localizable_label`, `F2_3_unknown_placeholder_message_is_localizable` | pass |
| N1 | [u] `N1_core_has_no_dependency_besides_components_web`. [e2e] `F4_2_and_N1_nothing_is_downloaded_until_an_editor_is_rendered`. | pass |
| N2 | [e2e] `N2_aria_label_hint_and_ctrl_m_tab_focus_mode`. [u] `N2_editor_has_aria_label_and_visible_tab_focus_hint`, `N2_iframe_title_is_localizable`, `N2_panel_items_are_keyboard_reachable_buttons`. | pass |
| N3 | [e2e] `N3_100_kB_template_is_editable_within_1_second_after_SetValueAsync` (both hosts, < 1 s from click to first typed character) Review 1: measured inside the page; see the measurements table. | pass |
| N4 | [u] `N4_styles_use_bhe_custom_properties_and_no_ui_framework` (also checks every `--bhe-*` variable is documented in README) | pass |
| N5 | [u] `N5_no_comments_in_production_code` (C#, Razor, JS, CSS of both packages; the vendored Monaco is excluded). Test names carry rule IDs. Review 1: scope widened to `.csproj/.props/.targets/.mjs/.sh` under `src/` and `eng/`; `N5_comment_scanner_detects_comments_in_every_language`. | pass |
| T1 | [u] all of the above plus `T1_parameters_have_spec_defaults_and_are_passed_to_js`, `T1_changed_parameters_are_pushed_with_update`, `T1_ReadOnly_is_pushed_to_js_and_fallback_textarea` | pass |
| T2 | `tests/BlazorHtmlEditor.Tests.Playwright`, 122 tests (112 after review 2, 96 after review 1, 77 in phase 1) | pass (3× Release isolated, round 3) |
| T3 | `.github/workflows/ci.yml` (build, bUnit, Playwright, pack, consumer check net8.0/net10.0; actions pinned by SHA), `.github/workflows/release.yml` (tag `v*` → `NUGET_API_KEY` push). The consumer check was run locally; the workflows have not run on GitHub yet (nothing pushed). Review 1: [u] `T3_workflows_do_not_persist_credentials_and_pass_the_nuget_key_via_env`. [e2e] `T3_published_server_serves_precompressed_assets_with_content_type`. The consumer check now pins the local package by hash. | pass locally / CI not yet exercised |
| T4 | `samples/Demo.Server` (`/razor` RazorTemplateEditor with RazorLight, `/html` HtmlCodeEditor), `samples/Demo.Wasm` (`/mustache`, fake renderer). [e2e] `T4_server_demo_renders_razor_template_with_razorlight_preview`, `T4_wasm_demo_renders_mustache_template_with_fake_renderer`. Review 1: [u] `T4_demo_server_only_serves_loopback_clients_by_default`, `T4_demo_server_refuses_remote_requests`, `T4_demo_server_binds_to_localhost_by_default`. | pass |
| D5 | [u] `D5_AddBlazorHtmlEditorRazorLight_registers_1x_services`, `D5_RazorTemplateEditor_keeps_1x_parameters_and_uses_razor_preview`, `D5_RazorLightPreviewRenderer_renders_model` Review 1: `D5_RazorLightPreviewOptions_AutoRefresh_switches_RazorTemplateEditor_to_manual_refresh`. | pass |

## Review 3 status (`docs/review-3.md`)

| # | Item | Status | Commit | Tests |
|---|---|---|---|---|
| N1 | serialized CSS could contain a literal `</style` | **fixed**: every `<` in sanitized stylesheet and style-attribute text is emitted as `\3c ` | `d03b646` | [e2e] `F3_3_serialized_css_cannot_close_the_style_element` (escaped `\3c /style>` in a `<style>` string and in a style attribute: no extra elements, no `<img>`, no requests, a single `</style>`) |
| N2 | a newer flush/notification invalidated an in-flight `readStream(rev)` | **fixed**: a snapshot handed to .NET is pinned until `readStream` reads it; eviction removes only unpinned snapshots (still at most one unpinned); acknowledgement removes all up to the acknowledged revision | `3ecd869` | [e2e] `F1_12_a_newer_flush_does_not_invalidate_the_read_of_an_older_snapshot` (module level, deterministic), `F1_10_two_flushes_back_to_back_on_a_large_document_both_succeed_with_the_newest_text` (100 kB, `FlushAsync` + `InsertAtCursorAsync` back to back, bound value = newest text) |
| N3 | preview cancelled by an edit was never rescheduled when the value returned to the reported one | **fixed**: an unchanged-value notification raises `ReportedUnchanged`; `TemplateEditor` reschedules an interrupted preview from the edit timestamp | `3ab4f42` | [u] `F3_2_preview_cancelled_by_an_edit_is_rescheduled_when_the_value_returns_to_the_reported_one`. [e2e] `F3_2_undo_back_to_the_reported_value_still_renders_the_preview` (undo, one render, measured delay in the 800-1100 ms window) |
| N4 | stale `_createInvoked` after switching to the fallback module | **fixed**: reset whenever a module reference is released | `3ab4f42` | [u] `F1_15_dispose_during_the_fallback_import_after_a_failed_create_sends_no_disposeInstance`. [e2e] `F1_15_unmount_during_the_fallback_import_after_a_failed_create_leaves_no_pending_disposal` (stub `editor.js` whose `create` throws, held `fallback.js`, unmount, `pendingDisposals` 0) |
| R2-5 remainder | host formatting provider registered before the library loads | **not changed** (accepted as known limitation): documented in README and below | `5b1e1a3` | |

Regression check: the review-3 tests were also run against the code before the N1-N4 fixes (only `src/` stashed). Without the fixes, both bUnit tests and 8 of the 10 Playwright runs failed. The exceptions were the two runs (WASM and Server) of `F1_10_two_flushes_back_to_back...`: the end-to-end race does not trigger reliably, so the module-level N2 test is the one that proves the fix.

## Review 2 status (`docs/review-2.md`)

| # | Item | Status | Commit | Tests |
|---|---|---|---|---|
| R2-1 | preview sanitizer: frameset, srcset, escaped CSS | **fixed** | `e5ea6f6`, `ce0267f` | [e2e] `F3_3_frameset_input_renders_and_escaped_css_urls_issue_no_request` (frameset renders an empty body; `\75 rl(` relative URLs in attribute and `<style>`, `image-set` strings: zero requests; `data:` srcset candidate kept); `F3_3_preview_wrapper_cannot_be_escaped_and_issues_no_request` updated (data candidate kept) |
| R2-2 | snapshot retention | **fixed** | `75d9b07` | [e2e] `F1_12_failed_deliveries_keep_at_most_one_snapshot_and_the_newer_edit_is_delivered` (100 kB, injected `ValueChanged` failure, max `__bheStats().snapshots` = 1, newer edit delivered, 0 snapshots afterwards) |
| R2-3 | total JS failure is read-only (spec F1.13 amended) | **fixed** | `c507ac2` | [u] `F1_13_amended_without_any_js_module_the_textarea_is_read_only_with_an_error`, `F1_13_amended_template_editor_save_stops_when_no_js_module_loads`, `F1_9_GetValueAsync_throws_when_no_editor_module_can_be_loaded`. [e2e] `F1_13_amended_textarea_is_read_only_with_an_error_when_no_module_loads` |
| R2-4 | test gate removed from production | **fixed** | `75d9b07` | gate-free tests below (R2-6); `__bheStats()` remains read-only |
| R2-5 | format gate must not affect host Monaco | **fixed** | `22b9c37` | [e2e] `F1_5_host_monaco_editor_can_still_format_while_the_library_editor_cannot` (host editor formats via its shortcut and the action; library editor ignores Shift+Alt+F, Ctrl+Shift+I and the action; `FormatAsync` still formats), `F1_5_native_format_shortcuts_do_nothing_and_FormatAsync_still_formats` |
| R2-6 | dispose before registration remembered | **fixed** | `75d9b07`, `c507ac2` | [e2e] `F1_15_dispose_before_or_while_the_create_stream_is_held_creates_nothing` (held stream, dispose before registration, failing stream; all counters back to 0), `F1_15_unmount_while_the_module_response_is_held_leaves_nothing_behind` (route-held `editor.js`). [u] `F1_15_dispose_before_create_was_invoked_does_not_call_disposeInstance`. Test approach: deviation 18 |
| R2-7 | `GetValueAsync` while the first import hangs | **fixed** (timeout and throw) | `c507ac2` | [u] `F1_9_GetValueAsync_throws_after_the_startup_timeout_while_the_import_hangs`. [e2e] `F1_9_GetValueAsync_throws_after_the_startup_timeout_while_editor_js_hangs`, `F1_9_GetValueAsync_during_startup_returns_text_typed_before_the_module_loaded` |
| R2-8 | preview due time from the edit, newer edit cancels | **fixed** | `c507ac2` | [u] `F3_2_a_newer_unreported_edit_cancels_the_pending_preview_of_the_older_value`. [e2e] `F3_2_preview_time_follows_the_edit_for_a_1000_ms_debounce` (1003-1049 ms), `F3_2_an_edit_after_the_notification_cancels_the_preview_of_the_older_value` (one render, newest text) |
| R2-9 | demo Razor page enabled only in Development or with opt-in | **fixed** | `bee5e1c` | [u] `T4_demo_razor_page_is_disabled_outside_development_without_opt_in`. README: never behind a reverse proxy |
| R2-10 | README: one initial render with `AutoRefresh=false` | **fixed** | `bee5e1c` | docs |

Not accepted in review 2 (unchanged, recorded): item 9 remainder (AMD binding to a concrete `AMDLoader`, unknown-version reuse), item 14 remainder (comment-test regex, `env` binding assertion), item 15 `Content-Encoding` assertion, item 16 N3 WASM 1259 ms under load 21.

## Review 1 status (`docs/review-1.md`)

| # | Item | Status | Commit | Tests |
|---|---|---|---|---|
| 1 | F3.3 preview escape | **fixed** | `c0969b4` | [e2e] `F3_3_preview_wrapper_cannot_be_escaped_and_issues_no_request`, `F3_3_preview_runs_no_script_and_sends_no_request` (both require zero request events incl. blocked, and no navigation) |
| 2 | T4 Demo.Server compiles visitor C# | **fixed** | `4c284cb`, README in `a19b66e` | [u] `T4_demo_server_only_serves_loopback_clients_by_default`, `T4_demo_server_refuses_remote_requests`, `T4_demo_server_binds_to_localhost_by_default` |
| 3 | F1.7/F1.8 reentrant external writes | **fixed** | `44c70f8` | [u] `F1_8_reentrant_external_writes_keep_sequence_and_payload_together`, `F1_7_parameter_write_paused_in_OnWarning_is_superseded_by_a_newer_parameter` |
| 4 | stream revision vs content | **fixed** (dev-notes claim corrected) | `44c70f8`, `13e8ddb` | [u] `F1_12_flush_reads_exactly_the_reported_revision_and_acknowledges_it`, `F1_12_failed_pull_of_a_notification_is_not_acknowledged`, `F1_10_flush_failure_throws_and_is_not_acknowledged`, `F1_10_TemplateEditor_save_is_aborted_with_OnError_when_flush_fails` |
| 5 | fallback transport | **fixed** | `44c70f8` | [u] `F1_13_fallback_module_takes_over_when_the_editor_module_cannot_be_imported`, `F1_9_GetValueAsync_during_startup_waits_for_the_js_instance`, `F1_9_GetValueAsync_throws_when_no_editor_module_can_be_loaded`. [e2e] `F1_12_and_F1_13_fallback_module_streams_a_100_kB_edit_when_editor_js_cannot_be_imported` (Server and WASM, editor.js aborted, 100 kB edit + flush + read), `F1_9_GetValueAsync_during_startup_returns_text_typed_before_the_module_loaded` |
| 6 | late `create` | **fixed** | `44c70f8` | [u] `F1_15_dispose_uses_the_instance_id_assigned_before_create`, `F1_15_dispose_during_create_disposes_the_late_instance`. [e2e] `F1_15_dispose_while_create_is_pending_leaves_no_instance_model_listener_or_timer` (held via `__bheTestCreateGate`, asserts `__bheStats()`; replaced in review 2 by gate-free tests, see R2-4/R2-6) |
| 7 | BOM, trimAutoWhitespace, native format | **fixed** | `44c70f8` | [e2e] `F1_1_library_owns_exactly_one_leading_BOM_and_a_second_one_is_content`, `F1_5_native_format_shortcuts_do_nothing_and_FormatAsync_still_formats` (Shift+Alt+F, Ctrl+Shift+I and the action itself), `F1_3_paste_preserves_whitespace_and_auto_indent_keeps_blank_line_indentation`, model `trimAutoWhitespace` asserted |
| 8 | preview timing | **fixed** | `13e8ddb` | [u] `F3_2_preview_delay_counts_from_the_edit_time_not_from_the_notification`, `F3_2_manual_refresh_flushes_without_scheduling_a_second_render`. [e2e] `F3_2_preview_renders_once_between_800_and_1100_ms_after_the_last_keystroke` (one render per edit and per Refresh; measured 807-870 ms) |
| 9 | F4.3 loader/version/retry (partially accepted) | **fixed as accepted**; parallel-host-module test **not added**, window recorded as known limitation | `44c70f8` | [e2e] `F4_3_monaco_load_is_retried_after_a_failed_load` (retry + major.minor gate), `F4_3_amd_loader_globals_are_restored` |
| 10 | placeholder source races | **fixed** | `13e8ddb` | [u] `F2_4_late_provider_result_is_ignored_after_an_explicit_empty_list_arrives`, `F2_4_panel_ignores_a_late_provider_result_and_cancels_it_on_dispose` |
| 11 | PreviewFrame import/CTS, RazorLight AutoRefresh | **fixed** | `13e8ddb`, README in `a19b66e` | [u] `F3_3_PreviewFrame_disposes_a_module_reference_that_arrives_after_disposal`, `F3_2_auto_refresh_can_be_disabled`, `D5_RazorLightPreviewOptions_AutoRefresh_switches_RazorTemplateEditor_to_manual_refresh` |
| 12 | RazorCodeEditor IAsyncDisposable | **fixed** | `13e8ddb` | [u] `P3_RazorCodeEditor_DisposeAsync_is_public_and_idempotent` |
| 13 | consumer check isolation | **fixed** | `dd0fb45` | `eng/consumer-check.sh` net8.0 + net10.0 run locally (hash verified) |
| 14 | comment rule scope, workflow hardening | **fixed** | `dd0fb45` | [u] `N5_no_comments_in_production_code`, `N5_comment_scanner_detects_comments_in_every_language`, `T3_workflows_do_not_persist_credentials_and_pass_the_nuget_key_via_env` |
| 15 | Release-only server failures | **fixed** (root cause below) | `3117f1f` | 3× Release + 1× Debug full runs green; [e2e] `T3_published_server_serves_precompressed_assets_with_content_type` |
| 16 | flakiness | **fixed** (sleeps replaced by conditions; F1_15 leak = item 6) | `ba3a9cf`, `a19b66e` | see runs; one unexplained F1_15 timeout under load 21 before the final series (diagnostics added) |
| 17 | 3× isolated Release runs | **done** | | 3 × 96/96, table above |

Root cause of item 15: the Playwright fixture published Demo.Wasm in Release while Demo.Server ran from its Release build (`dotnet run --no-build`). Both builds share `src/BlazorHtmlEditor/obj/Release/net10.0`, and the publish's incremental clean deleted the build-time compressed `.gz` assets that Demo.Server's static asset endpoint manifest pointed to. `MapStaticAssets` then answered gzip-accepting browsers with an empty `200` without `Content-Type`, so `import(editor.js)` failed with a MIME error and the editor never became ready. Debug was unaffected because the WASM publish always used Release. The fixture now publishes both demos sequentially with `--no-restore` in the test configuration and runs the server from its publish output (Production environment, compression enabled). The new HTTP test covers gzip, br and identity responses.

Remaining stray sleeps (negative assertions that need elapsed time):

- `F3_2_preview_renders_once...` waits 1.5 s after Refresh to prove no second render.
- `F3_2_manual_refresh...` and `F3_2_auto_refresh...` (bUnit) wait 300-400 ms for the same reason.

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
- **Revision:** JS increments `rev` on each user change, and .NET ignores `rev <= lastRev`. A revision counts as reported only after .NET acknowledges it: when the `OnChanged` invocation completes successfully, or when .NET calls `acknowledge(rev)` after applying a `FlushAsync` result. For values above 16 kB, JS keeps an immutable snapshot per reported revision until it is acknowledged, and `readStream(rev)` returns exactly that snapshot (never newer text). If the pull fails (including the `MaxValueBytes` limit), nothing is acknowledged: `OnChanged` and `FlushAsync` throw, `OnError` is raised, and `TemplateEditor` aborts Save. (Review 1 item 4 corrected the earlier claim here: the old version marked revisions reported on send and pulled the current text, not the reported one.)
- **Write sequence capture:** `WriteExternalAsync` takes its sequence number and payload before any `await` and writes before raising `OnWarning`. A write whose sequence is no longer current is dropped, and JS rejects `seq <= lastApplied` (strict), also in the fallback.
- JS keeps at most one notification in flight. .NET applies notifications under an async lock, so async `ValueChanged` handlers cannot interleave. An `AsyncLocal` reentrancy guard keeps `FlushAsync` called from inside `ValueChanged` deadlock-free.
- External writes are a minimal prefix/suffix edit via `pushEditOperations`, adjusted so it never splits CRLF or surrogate pairs. Change events are suppressed in `try/finally`, the edit is undoable, scroll is restored, and Monaco adjusts the cursor.
- The fallback `<textarea>` is owned by `fallback.js` (the transport core that `editor.js` extends): input, debouncing, EOL/BOM restore and streams. If `editor.js` cannot be imported, `fallback.js` is imported alone with the same protocol. API calls wait for the shared initialization task, so `GetValueAsync` during startup includes text typed before the module loaded. Since review 2 (R2-3, spec F1.13 amendment) there is no Blazor `@oninput` path. If neither module can be imported, the textarea is read-only with a localized error and `GetValueAsync`/`FlushAsync` throw. The startup wait is bounded by `BlazorHtmlEditorOptions.StartupTimeout` (5 s, R2-7); after that the call throws `TimeoutException` instead of returning a possibly stale value.
- **Snapshots (review 2 R2-2, review 3 N2):** JS keeps at most one unpinned large-value snapshot. A snapshot handed to .NET (by a notification or a flush) is pinned until `readStream(rev)` reads it, so a newer flush or notification cannot evict a snapshot .NET is about to read. A failed delivery drops its snapshot, and if a newer edit arrived during the failed call, its notification is rescheduled. Acknowledgement removes every snapshot up to the acknowledged revision.
- **Edit signal (review 2, R2-8):** the first edit after each notification sends a text-less `OnEdited`. `TemplateEditor` uses it to cancel the pending preview of the older value, and schedules the next preview from the edit timestamp carried with the notification. This works for any `DebounceMs`; with `DebounceMs` ≥ 800 the preview renders as soon as the value arrives.
- **Lifecycle:** .NET assigns the instance id before `create`. JS registers instances by id, and `disposeInstance(id)` disposes a live instance or marks a pending `create` as cancelled, so it returns `null` and creates nothing.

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
11. **Preview document (review 1):** the template is parsed with an inert `DOMParser`, sanitized and re-emitted in a fixed `<!DOCTYPE html>` wrapper whose head starts with our CSP and `<base target=_blank>`. Beyond the spec's CSP, the sanitizer also removes resources the CSP would block anyway (scripts, frames, objects, links, non-`https:`/`data:` URLs, `@import`). Blocked loads are then never attempted (zero request events), and `<meta http-equiv>`/`<base>` from the template cannot weaken the policy or redirect.
12. **Playwright** uses `Microsoft.Playwright` 1.65.0 because it matches the locally installed Chromium 1254 (1.65.1+ expects 1255). CI installs the browser itself.
13. **Test hooks in production JS:** only the read-only `__bheStats()` counters remain. `globalThis.__bheTestCreateGate` was removed in review 2 (R2-4).
14. **Monaco version check (review 1, item 9):** Monaco 0.58 exposes no runtime version, and `window.monaco` is a frozen namespace object. The editor records the version it loaded as `MonacoEnvironment.monacoVersion`. A pre-existing `window.monaco` is reused if its version (`monaco.version` or `MonacoEnvironment.monacoVersion`) matches the pinned major.minor, or if no version is detectable (assumed compatible after the API feature check). A different version is not reused. An existing `AMDLoader` is reused only if `require` still looks like Monaco's loader (`getConfig`/`getBuildInfo`/`getStats`).
15. **Formatting gate (review 1 item 7, scoped in review 2 R2-5):** `htmlMode` registers its formatters once and does not react to `setModeConfiguration`. The editor therefore wraps `monaco.languages.register(Range)DocumentFormattingEditProvider` before the html mode is set up. The wrapper passes through for every model the library does not own, and for library models it returns no edits unless `FormatAsync` holds the gate. Keybindings are no longer removed globally. Each library editor overrides Shift+Alt+F, Ctrl+Shift+I (the Linux binding) and Ctrl+K Ctrl+F with `editor.addCommand` under the context key `blazorHtmlEditorInstance`, which is set only in library editors. Without that context, `addCommand` registers in Monaco's shared keybinding service and also captured host editors' shortcuts; the R2-5 test found this. The context-menu and palette entries remain visible in library editors but do nothing. Limitation: if the host's Monaco had already set up the html mode before the library loaded, the provider wrapper cannot be installed; only the shortcuts are then blocked for library editors.
16. **Demo.Server access (review 1, item 2):** the guard applies to every request, not only `/razor`, because inside an interactive circuit client-side navigation reaches `/razor` without an HTTP GET.
17. **Spec change F1.13 (review 2, R2-3):** amended in `docs/spec-2.0.md`: if no JavaScript module of the library can be loaded, the fallback textarea is read-only with a localized error, `OnError` is raised, and `GetValueAsync`/`FlushAsync` throw. Previously the textarea stayed editable through Blazor `@oninput`, which on Blazor Server sends the full text in each event and breaks the 32 kB SignalR limit for large documents.
18. **R2-4/R2-6 test approach:** the review suggested holding the creation stream with `page.RouteAsync`. Blazor's .NET→JS stream (`DotNetStreamReference`) travels inside the SignalR/WebSocket connection on Server and in memory on WebAssembly, so it is not an HTTP request that `RouteAsync` can hold. Holding WebSocket frames would also hold the render-batch acknowledgement that triggers `OnAfterRender`, so `create` would never start. Two tests cover it instead:
    - component level: `F1_15_unmount_while_the_module_response_is_held_leaves_nothing_behind` holds the `editor.js` response with `RouteAsync`;
    - module level: `F1_15_dispose_before_or_while_the_create_stream_is_held_creates_nothing` calls `create`/`disposeInstance` with a test-controlled stream object (held body, dispose before registration, failing stream) and asserts `__bheStats()`.

## Known gaps

- **P4 Hybrid** is not automated. Manual steps are in the README (offline MAUI run).
- **CDN mode** (`MonacoSource.Cdn`) is covered by unit tests of the option plumbing only. No browser test runs against a real CDN.
- **CSP under WebAssembly** is not exercised by tests (Demo.Wasm sets no CSP). The CSP test runs on Blazor Server.
- **Dispose and pending edits:** disposing the component does not flush a pending debounced notification. Edits made less than `DebounceMs` before navigation are not reported. Hosts that save on navigation should call `FlushAsync` first.
- **F1.15 timers and listeners:** since review 1, asserted in the browser through `__bheStats()`; Monaco-internal model listeners are covered only by the `models === 0` and `editors === 0` checks.
- **RazorLight memory:** every distinct template text compiles a new, non-collectible assembly, so long editing sessions with live preview grow server memory. This is inherited from 1.x and RazorLight; the cache key is now SHA-256 instead of `string.GetHashCode`. Mitigation (review 1): `RazorLightPreviewOptions.AutoRefresh=false` / `AutoRefreshPreview="false"` (refresh on button only), documented in README together with the trust boundary. Process isolation is out of scope.
- **AMD window (review 1, item 9, accepted limitation):** while Monaco's AMD modules load (from injecting `loader.js` until `editor.main` and the preloads resolve, typically a few hundred ms on first use), Monaco's `define`/`require` are the page globals. A host script that calls `define` in exactly that window registers into Monaco's loader instead of its own. Separating Monaco's AMD registration from the host loader is rejected for 2.0 (review decision) and should be revisited with the ESM migration; no parallel-host-module test was added.
- **Dev loop and shared `obj/`:** building Demo.Server and publishing another app in the same configuration in parallel can delete the RCL's build-time `.gz` assets (SDK incremental clean). A running dev server then serves empty `text/javascript`-less responses until it is rebuilt. This was the root cause of review item 15. The test fixture avoids it by publishing both demos sequentially and running from the publish output; developers who run the Playwright tests next to a running dev server of the same configuration need to rebuild that server.
- **Retry after a failed Monaco load** resets Monaco's AMD module manager, so chunks that had loaded before the failure are loaded and executed again (their CSS may be injected twice).
- **Formatting gate vs. pre-registered host providers (review 2 R2-5 remainder, accepted in review 3):** the gate wraps only formatting providers registered after the library loaded Monaco. A host page that loaded Monaco itself and registered an `html` document formatting provider (or set up Monaco's html mode) before the first library editor can still format a library model through Monaco's native "Format Document" action (context menu or palette). Library shortcuts stay blocked and `FormatAsync` is unaffected. This is documented in the README.
- **Monaco's AMD build is deprecated upstream.** The next Monaco upgrade will need an ESM-based loader in `editor.js`.
- **GitHub Actions** workflows are written and pinned by SHA but have not run (nothing pushed).
