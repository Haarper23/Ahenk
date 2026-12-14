# AHENK — Phase 7.5 Doğrulama Raporu

## 1. Otomatik Derleme ve Test Sonuçları

| Kontrol | Komut | Sonuç | Not |
|---|---|---|---|
| Derleme | `.\build.ps1` | `BUILD OK` | `Ahenk.exe` (`1.005.568` bayt, sıfır dış bağımlılık) |
| Tam Test Paketi | `.\test.ps1` | `PASSED=1947 FAILED=0` | `[A]..[N]` tüm test grupları geçti |
| Albüm & Sahne Profili | `.\test.ps1 -ProfileAlbum` | Başarılı | 1080p Constellation avg `6,28 ms`, Album Canvas avg `12,38 ms`, Minimal avg `0,48 ms` |
| Üçlü 1080p Benchmark | `.\test.ps1 -BenchmarkTriple` | Başarılı | Aurora `100,62 ms`, Twin Comets `101,24 ms`, Prism Tide `109,43 ms`, Silk Current `110,69 ms` (median total) |
| Görsel Dışa Aktarım | `.\test.ps1 -ExportPhase75Visuals` + `-ExportPlayer` | Başarılı | 20 görsel/GIF `docs\visuals\phase75\` altında üretildi ve açılıp incelendi |
| ZIP & SHA256 Eşleşmesi | `Compress-Archive` + `Get-FileHash` | `100% EŞLEŞME` | `FD06188D52990E1CBD92D31877F56A301D4BE427589F598535EB7574DFBE379A` |

## 2. Madde Bazlı Phase 7.5 Doğrulaması (`[G]`, `[L]`, `[M]`, `[N]`)

- **7.5.1 Ses İşçileri:** `ColdStart`: `activeWorkers=0, capAlive=False, anaAlive=False, notifierReg=False`; `WarmStart`: `threads=16->16`; 20 döngülü `StressDispose(x20)`: `maxDisposeMs=16,4`, `threadsDelta=0`, `postGcHandlesDelta=0`.
- **7.5.2 12 Renderer Zamanlama:** Her 12 stil için `-200..-1 ms` ön vurgu `false`, `0..+100 ms` aktif kelime `0`, `end-1 ms` (`2.499 s`) aktif, `end+0..100 ms` (`2.500 s+`) kapalı, `15 s` boşlukta sıfır vurgu, `30/60/90/120/144 FPS` tutarlılığı ve tam `960×540` bayt-birebir (`maxDiff=0`) arama determinizmi doğrulandı.
- **7.5.3 19 Işık Efekti:** `MotionIntensity=0` tüm 19 modda konum profilini dondurur (`<= 0.002` değişim) ancak audio-reactive enerji ile ışığı canlı tutar; `MotionIntensity=150` ve `ReducedMotion` sınır içindedir.
- **7.5.4 Etkin Mod & Ses Talebi:** `ResolveEffectiveAudioDemand` ve `DisplaysManager` per-monitor/Spotify etkin modunu okur; kaydedilmiş `Mode` ayarını ezmez.
- **7.5.5 Tür Güvenli Durum:** `NeedsLyricsRecoveryBanner` tür güvenli `LyricsStatusKind` ve `RecoveryAction` üzerinden karar verir.
- **7.5.6 Kontrast & Görsel İnceleme:** Tüm exported PNG'ler incelendi; `1280×800`, `1440×900`, `1920×1080`, `compact_player`, `spotify_error`, `spotify_loading`, `spotify_idle`, `lighting_gallery` ve `display_profiles` ekranlarında başlık okunabilirliği, renk kontrastı ve alt şerit kırpılmaması doğrulandı.
- **7.5.9 Karışık 3 Monitör Fikstürü:** `DISPLAY1 (1080×1920 @144Hz, %125) + DISPLAY2 (1920×1080 @180Hz, %100) + DISPLAY3 (1097×617 @60Hz, %150)` negatif koordinatlar ve kısmi çerçeve maskeleme altında doğrulandı.

## 3. Bu Oturumda Çalıştırılmayan Canlı Akışlar (`NOT TESTED`)

- `.\test.ps1 -LiveSpotifyLyrics`
- `.\test.ps1 -LiveTriple`
