# Review 3 (Codex via Hydra, round-2 fixes) – triage

Resolved: R2-3, R2-4, R2-7, R2-9, R2-10. Partially, accepted as is: R2-1 test scope, R2-6 test scope, R2-8 (except N3).

## Accepted (last fix round before merge)

- N1 (major->fix) CSSOM serialization may produce a literal `</style` inside the rebuilt `<style>`. After CSS sanitization, escape every `<` in serialized CSS text as `\3c ` (and in style attributes as well). Test: CSS string containing escaped `\3c /style>` followed by markup yields no extra elements in the preview body and no requests.
- N2 (major) A newer flush/notification must not invalidate an in-flight `readStream(rev)`. Keep a snapshot until its in-flight read completes (pin while reading), still at most one unpinned snapshot. A flush that finds a newer snapshot reads the newer one and reports its rev. Test: two flushes back to back on a >16 kB document, both succeed, save gets the newest text.
- N3 (minor, cheap) After an edit signal cancelled a pending preview, the next notification (or, if none comes because the value returned to the reported one, the debounce expiry) must schedule a preview render. Test: type, undo back to the reported value, preview shows that value within 800-1100 ms.
- N4 (minor, cheap) `_createInvoked` is per module attempt; reset it when switching to the fallback module so a dispose during the second import does not leave a `pendingDisposals` entry. Test via `__bheStats` after first-create failure + unmount during second import.

## Not accepted (recorded)

- R2-5 remainder: a host formatting provider registered before the library loads can still format a library model via the native action. Host-specific setup, documented as known limitation in README/dev-notes; no change.
