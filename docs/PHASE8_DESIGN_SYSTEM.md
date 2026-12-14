# AHENK — Phase 8 Tasarım Sistemi (`AhenkDesignSystem`)

## 1. Renk ve Yüzey Tokenları (`AhenkTokens`)

- **Obsidian Derinliği:** `BgObsidian = #040508`, `BgDeep = #060709`, `BgBase = #090B10`
- **Cam ve Katmanlı Yüzeyler:** `SurfacePrimary = #101319`, `SurfaceSecondary = #171B22`, `SurfaceElevated = #20252E`, `SurfaceGlass = rgba(15,18,25, 0.80)`
- **Kenarlık ve Parıltı:** `BorderSubtle = rgba(255,255,255, 0.17)`, `BorderGlow = rgba(255,255,255, 0.35)`
- **Metin Hiyerarşisi:** `TextPrimary = #F5F5F7`, `TextSecondary = #A2A8B3`, `TextMuted = #858C99`
- **Semantik Durumlar:** `Success = #72D6A1`, `Warning = #EAB667`, `Error = #ED7777`

## 2. Uyarlanabilir Albüm Kontrast Tokenları (`ComputeAdaptivePaletteTokens`)

`ComputeAdaptivePaletteTokens(AlbumPalette palette, bool useAlbum)` Oklab renk uzayında parlaklık (`L`) ve kromayı (`Chroma`) düzenler:
- Tam siyah, tam beyaz, soluk monokrom, aşırı doygun ve `null` kapaklar üzerinde otomatik düzeltme uygular.
- `Phase8Tests.RunPhase8FullscreenAndDesignSystemTests()` kapsamında 5 kapak senaryosunun tamamında `ReadableOnDark` ile `BgObsidian` arası kontrast oranı `>= 4.5:1` (`WCAG AA`) olarak doğrulandı.

## 3. Hareket, Ölçek ve İkon Tokenları

- **Süreler:** `DurationMicroMs = 140`, `DurationFocusMs = 240`, `DurationLineMs = 420`, `DurationAlbumMs = 620`, `DurationAmbientMs = 1100`
- **Tipografi Ölçeği:** `FontHero = 36`, `FontH1 = 22`, `FontH2 = 16`, `FontBody = 13`, `FontCaption = 11`
- **Simge Seti (`AhenkIcons`):** Yalnızca vektörel 24×24 Path geometrisi (sıfır emoji arayüz ikonu).
