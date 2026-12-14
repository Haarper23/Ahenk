# AHENK — Bilinen Sınırlamalar (Phase 7.5)

1. **Canlı Fiziksel Çoklu Monitör ve Canlı Spotify Söz Oturumu (`NOT TESTED`):**
   - Bu fazda karma 3 monitörlü düzen (`1080×1920 + 1920×1080 + 1097×617`, negatif koordinatlar ve farklı DPI ölçekleri) otomatik test fikstürü ve görsel aktarıcı ile doğrulandı.
   - Gerçek fiziksel çoklu monitör üzerinde `-LiveTriple` ve gerçek canlı Spotify hesabı üzerinde `-LiveSpotifyLyrics` akışları kullanıcı açık onayı beklendiği için bu oturumda koşturulmadı (`NOT TESTED`).
2. **Soğuk COM Havuzu Davranışı:**
   - İşlem ömründe **ilk** MMDevAPI/WASAPI COM başlatması işletim sistemi tarafından 2 kalıcı COM çalışma iş parçacığı oluşturabilir (`ColdStart: threads=14->16`). Ardından gelen oluşturma/kapatma döngüleri (`WarmStart`, `StressDispose(x20)`) sıfır kalıcı iş parçacığı (`threadsDelta=0`) ve GC sonrası sıfır kalıcı işletim sistemi tanıtıcısı (`postGcHandlesDelta=0`) üretir.
3. **Yazılım RenderTabanlı Üçlü 1080p Benchmark Sınırı:**
   - `.\test.ps1 -BenchmarkTriple` testi WPF yazılım `RenderTargetBitmap` rasterleştiricisi üzerinde ölçüm yaptığı için (`~100–110 ms` toplam 3×1080p kare) gerçek GPU destekli DWM pencere sunumunu değil CPU rasterleştirme üst sınırını yansıtır.
4. **Kurulum ve Kod İmzalama:**
   - Taşınabilir paket `outputs/Ahenk-Panorama-Phase75-win-x64.zip` imzasız `.exe` içerir; geniş son kullanıcı dağıtımı öncesinde Authenticode kod imzalama gereklidir (bkz. `docs/COMMERCIAL_READINESS.md`).
