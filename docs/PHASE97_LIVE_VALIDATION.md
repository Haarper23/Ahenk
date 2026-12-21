# AHENK — Phase 9.7 Live Hardware & Live Spotify Validation Record

## 1. Executed Physical / Real-Executable Checks (`VERIFIED ON REAL DEVICE`)
- **`.\build.ps1`:** `BUILD OK`, compiled `Ahenk.exe` (`1,206,784 bytes`, version `0.9.7`).
- **5-Second Live Executable Launch Smoke Test (`Ahenk.exe`):** `SMOKE_EXE_97|alive5s=True|pid=34004|wsMB=288.5` — clean startup, 5s survival without crash, clean process teardown.

## 2. Live Interactive Multi-Monitor / Live Spotify Commands (`NOT VERIFIED`)
Per execution constraints (never launch live multi-monitor fullscreen overlays or control user Spotify playback automatically without explicit interactive authorization), all live SMTC / multi-monitor hardware runs remain **NOT VERIFIED** in this automated handoff:
- `.\test.ps1 -ProbeSpotify` (**NOT VERIFIED**)
- `.\test.ps1 -LiveSpotifyLyrics` (**NOT VERIFIED**)
- `.\test.ps1 -LiveCurrent` (**NOT VERIFIED**)
- `.\test.ps1 -LiveDual` (**NOT VERIFIED**)
- `.\test.ps1 -LiveTriple` (**NOT VERIFIED**)
- `.\test.ps1 -LiveAmbient` (**NOT VERIFIED**)
- `.\test.ps1 -BenchmarkTriple` (**NOT VERIFIED**)

## 3. Required Live Acceptance Checklist Before Commercial Release
When the user runs interactive live validation across Turkish pop, Turkish rap, English pop, electronic, slow ballad, instrumental, live recording, and remix tracks:
1. Verify GSMTC `ActiveSessionSourceId` selection while YouTube/Edge plays simultaneously.
2. Verify L1/L2 LRCLIB cache hit/miss & latency, zero stale track lyrics on rapid skips, and `PerAudioDeviceOffsetsMs` calibration on Bluetooth vs wired outputs.
3. Verify physical triple-display frame pacing (`180 Hz + 144 Hz + 60 Hz`) under `WordJourney`, `FocusTransfer`, and `AdaptiveArrangement`.
