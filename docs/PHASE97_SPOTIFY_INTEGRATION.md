# AHENK — Phase 9.7 Spotify Integration Architecture

## 1. Non-Invasive Official Session Architecture
AHENK integrates with Spotify exclusively via Windows `GlobalSystemMediaTransportControlsSessionManager` (GSMTC / SMTC). It collects **zero** Spotify usernames, passwords, OAuth tokens, or cookies and never reads private Spotify storage or bypasses DRM.

## 2. Session Selection & Lifecycle (`SpotifySessionService.cs`)
- **Lifecycle States (`SpotifySessionState`):** `Disconnected` → `Discovering` → `Connected` → `Playing` / `Paused` → `Recovering` → `Disconnected`.
- **Priority Ranking (`SelectBestSessionIndex`):**
  1. User-preferred Spotify AUMID (`PreferredSessionSourceId`, `+1000`).
  2. Actively playing Spotify session (`IsPlaying`, `+200`).
  3. Previously verified paused Spotify session (`LastVerifiedSessionSourceId`, `+80`).
  4. Other Spotify session carrying title (`+20`).
  - Explicitly skips non-Spotify sessions (`msedge.exe`, `chrome.exe`, YouTube, etc.) and non-music sessions (`IsLikelyNonMusic`).
- **Idempotent Subscription & Recovery:** `Watch(next)` checks reference equality before unhooking/hooking `TimelinePropertiesChanged`, `PlaybackInfoChanged`, and `MediaPropertiesChanged`; session loss clears state safely (`Reset()`) and enters controlled backoff (`350–4000 ms`) instead of busy polling.

## 3. Verification Status
- `SelectBestSessionIndex`, lifecycle guards, metadata normalization (`Artist — Album`), and `TrackTransitionController` isolation are **VERIFIED BY AUTOMATED TEST** (`[S]`, `PASSED=86 FAILED=0`).
- Live physical desktop Spotify playback detection (`-ProbeSpotify`, `-LiveSpotifyLyrics`) was **NOT VERIFIED** in this session.
