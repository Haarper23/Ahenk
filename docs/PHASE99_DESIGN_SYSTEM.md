# AHENK — PHASE 9.9 DESIGN SYSTEM

## 1. Visual Direction & North Star
- **Identity:** Dark luxury, cinematic, album-driven, music-first Windows desktop studio.
- **Reference Comparison (Verified against accessible product positioning; live Instagram/web video playback not assumed where unviewed):**
  - **Lumn (`trylumn.xyz`):** Strong compact menu-bar lighting & dual color wheel workflow → AHENK matches and extends this with both an integrated right Quick Control rail and an independent DPI-aware System Tray flyout sharing one live `LightSettings` state, plus 12 real lighting effects and 19 synchronized lyric styles.
  - **Verci (`verci.xyz`):** Strong typography-led full-screen lyric aesthetics → AHENK extends this with real-time Code Flow Studio, semantic multi-line wrapping, Constellation, Editorial, Kinetic Type, Messenger, and multi-monitor Dual Perspective.
  - **Apple Music / Spotify / Linear / Raycast / Windows 11 Fluent:** Calm dark surface hierarchy, restrained accent usage, crisp vector iconography, responsive window framing, and zero generic dashboard clutter.

## 2. Color & Surface System (`src/UI/Theme/AhenkDesignSystem.cs`)
- **Base Background:** `#090B10`
- **Primary Surface:** `#10131A`
- **Elevated Surface:** `#171B23`
- **Hover Surface:** `#222832`
- **Subtle Border:** `#2A303A`
- **Primary Text:** `#F4F6FA`
- **Secondary Text:** `#ABB3C2`
- **Muted Text:** `#737E90`
- **Signature Accent:** `#5BE4C3` / `#78EBD5` (mint-teal identity preserved across tracks; album palette drives subtle atmospheric glow rather than overwhelming text contrast).

## 3. Typography & Turkish Character Coverage
- Primary UI: `Segoe UI Variable` / `Segoe UI` with crisp fallback.
- Code Flow Studio: `Cascadia Code` / `Cascadia Mono` / `Consolas`.
- Verified Turkish glyph rendering (`İ ı Ş ş Ğ ğ Ç ç Ö ö Ü ü`) across Now Playing, Quick Controls, Lyrics Studio, Tray, and Code Flow.

## 4. Responsive Breakpoints (`StudioWindow.ResolveResponsiveBreakpoint`)
| Breakpoint | Width (DIP) | Left Nav | Right Quick Panel | Layout Behavior |
|---|---:|---:|---:|---|
| `Wide` | `>= 1280` | `212 DIP` (full) | `304 DIP` | Full 3-column desktop studio |
| `Medium` | `1000–1279` | `168 DIP` (compact) | `264 DIP` | Fits 1080×1920 portrait monitors with zero horizontal overflow |
| `Narrow` | `760–999` | `64 DIP` (icons) | Collapsed (`0`) | Full-width main content, adaptive single-column Light Studio |
| `Compact` | `< 760` | `54 DIP` (icons) | Collapsed (`0`) | Compact player & studio view |

## 5. Now Playing Artwork Modes (`LightSettings.ArtworkPresentationMode`)
- `ClassicVinyl` (default, backward compatible): Album artwork with animated vinyl platter.
- `CleanArtwork`: Pure album artwork without vinyl platter.
- `CinematicArtwork`: Focused artwork framing with ambient aura.

## 6. Motion & Accessibility (`AhenkMotion`)
- Micro-interactions: Hover `110ms`, Button press `80ms`, Toggle `160ms`.
- Transitions: Panel `220ms`, Page `240ms`, Theme `450ms`, Album `550ms`, Atmosphere `800ms`.
- **Reduced Motion:** Preserved unconditionally across theme/scene switches and restarts; disables unnecessary zoom/parallax and uses calm opacity transitions.
