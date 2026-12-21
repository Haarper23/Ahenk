# AHENK — Phase 9.7 Lyrics Matching, Retry & Cache (`0.9.7`)

## 1. Matching & Normalization (`LyricsMatchScorer.cs`)
- **Turkish Unicode & Typography Normalization:** Converts `FormC`, normalizes smart quotes/dashes (`‘’“”–—`), and lowercases using `tr-TR` culture (`İ → i`, `I → ı`, preserving `ş, ğ, ç, ö, ü`).
- **Version Tag Isolation:** Extracts `live`, `acoustic`, `remix`, `instrumental`, `extended`, `cover`, `sped up`, `slowed`, `reverb`, `soundtrack`, `remastered`, `radio edit`; rejects mismatched version tags and rejects vocal candidates when query explicitly requests `instrumental`.
- **Ambiguity Detection (`SelectBestWithAmbiguity`):** Flags `LyricMatchConfidence.Ambiguous` when the top two distinct candidates fall below `High`, match on sync type, and differ by `< 0.04` points.

## 2. Lookup Chain & Bounded Backoff (`LyricsService.cs`)
1. Exact `/api/get` -> 2. Normalized primary `/api/get` -> 3. Artist+title `/api/search` -> 4. Primary-artist `/api/search` -> 5. Query fallback `/api/search?q=` -> 6. Verified title fallback (duration `<= 2s`, primary artist + `High` confidence required).
- **Retry Policy:** Up to 2 retries on HTTP `429` or `>= 500` with exponential backoff (`250ms, 500ms`) or clamped `Retry-After` (`100..3000ms`), honoring `CancellationToken` and using `.ConfigureAwait(false)` throughout so caller threads never deadlock.

## 3. Two-Tier L1/L2 Cache (`LyricsCacheStore.cs`)
- **L1 (Memory LRU, max 64 entries):** Caches parsed `LyricDocument` keyed with exact file path, `LastWriteTimeUtc.Ticks`, and `Length`, plus read-share probe so external file corruption, locks, or edits bypass stale L1 entries immediately.
- **L2 (Disk Atomic Write):** Validates parsed LRC before temp-write + `File.Replace`/`Move`. Corrupt L2 files fail safely (`TryReadValidDocument -> false`).
- **Negative Caching:** Verified no-match tracks cache for `15 minutes` (`RecordVerifiedNoMatch`); transient network errors are never negatively cached. `ClearAllCache()` purges L1 + L2.
