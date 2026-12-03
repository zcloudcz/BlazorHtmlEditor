# Review 2 (Codex via Hydra, fixes only) – triage

Codex verdict: not ready. Items resolved in round 2: 3, 10, 11, 12, 13, 15, 17. Fix list below, keep all tests green, same process as review-1 (commit `fix(review-2): ...`, update dev-notes status table, 3x isolated Release runs).

## Accepted

- R2-1 (new 19, major) Preview sanitizer: input with `frameset` must not crash (`doc.body` null -> create empty body). `srcset`: parse candidates properly (do not split inside `data:` URLs). CSS: decode CSS escapes before the `url()`/`image-set()` check, or parse via CSSOM in the inert document; drop any non-https/non-data URL (incl. relative). Tests: frameset input renders without error; escaped `\75 rl(` relative URL produces no request; `data:` srcset candidate kept.
- R2-2 (new 20, major) Snapshot retention: keep at most the latest unacknowledged snapshot (drop older on new rev and on failure); on delivery failure, if a newer edit arrived meanwhile, reschedule its notification. Test: repeated failed deliveries keep snapshot count <= 1 (`__bheStats`), and the newer edit is delivered after the failure.
- R2-3 (new 21, major) Total JS failure (both modules fail): textarea becomes read-only with a visible localized error, `OnError` raised, `FlushAsync`/`GetValueAsync` throw, `TemplateEditor` save stops. No Blazor `@oninput` full-text path. Spec F1.13 amended: "if no JS module can load, the fallback is read-only" (record as spec change in dev-notes). bUnit test without any handle.
- R2-4 (new 22, major) Remove `__bheTestCreateGate` from production code. Tests delay creation via Playwright `page.RouteAsync` (hold the stream/module response) instead. `__bheStats` counters may stay (read-only, no behavior effect).
- R2-5 (new 23 + item 7, major) Format gate must not affect host Monaco: no global provider wrapping, no global keybinding removal. Block formatting per library editor instance only (`editor.addCommand`/action override on our instances, or provider wrapper that passes through for models not owned by the library). Test: host-created editor on the same page can still format with Shift+Alt+F while library editor cannot.
- R2-6 (item 6, major) dispose before `pendingCreates` registration must be remembered (register id synchronously at the start of `create`, before any await); `finally` clears `pendingDisposals` too. Test via route-held stream: unmount before the stream body arrives.
- R2-7 (item 5, minor) Immediate `GetValueAsync` while the first import hangs: return the textarea's current value via a tiny inline read (or wait with a timeout and then throw), never `_lastKnownValue` when the textarea differs. Test with route-held `editor.js`.
- R2-8 (item 8, minor) Preview due time computed from the edit timestamp sent with the notification (works for any `DebounceMs`); a newer unreported edit cancels the timer of the older value. Test with `DebounceMs=1000`.
- R2-9 (new 18, downgraded to minor: it is a sample app) Demo.Server: Razor page and its circuit enabled only when `ASPNETCORE_ENVIRONMENT=Development` or `BHE_DEMO_ALLOW_REMOTE=1`; README: never expose behind a reverse proxy. No forwarded-headers logic.
- R2-10 (item 11 doc, minor) README: with `AutoRefresh=false` one initial render still happens.

## Not accepted (recorded)

- Item 9 remaining (AMD binding to concrete `AMDLoader`, unknown-version reuse): accepted limitation for 2.0, revisit with ESM migration. Already in dev-notes.
- Item 14 remaining (single regex across languages in comment test, `env` binding assertion): test-quality nit, no product risk.
- Item 15 `Content-Encoding` assertion: not needed, status/MIME/body cover the failure.
- Item 16 N3 WASM 1259 ms once under load avg 21: keep threshold, record measurements; not a product defect.
