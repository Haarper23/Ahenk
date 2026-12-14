# AHENK — Phase 7.5.1 Bilinen Sınırlamalar

1. **Canlı Spotify Oturumu ve Canlı Fiziksel Çoklu Monitör (`NOT TESTED — LIVE AUTHORIZATION REQUIRED`):**
   - `.\test.ps1 -LiveSpotifyLyrics` ve `.\test.ps1 -LiveTriple` testleri kullanıcı açık onayı gerektirdiği için bu aşamada çalıştırılmadı.
   - Çoklu monitör Panorama (`1080×1920 + 1920×1080 + 1097×617`, negatif koordinatlar ve farklı DPI ölçekleri) `DisplayTopology`, `MultiDisplayCoordinator`, `LyricStageHost` ve `Rim` bileşenleri üzerinden otomatik test ve görsel aktarım ile doğrulandı; gerçek DWM pencere yerleşimi fiziksel olarak doğrulanmayı beklemektedir.

2. **Fiziksel DWM Sunum Kare Hızı (`UNVERIFIED`):**
   - Otomatik benchmark testleri (`.\test.ps1`, `-ProfileAlbum`, `-BenchmarkTriple`) WPF `RenderTargetBitmap` (CPU yazılım rasterleştirici) kullanır. Bu ölçümler donanım ivmeli (`Tier = 2`) DWM sunum süresinin üst sınırıdır; gerçek fiziksel 60/144/180 Hz sunum FPS/frame-pacing telemetry'si canlı DWM oturumunda ayrıca ölçülmelidir.

3. **WMI Video Belleği Raporlama Sınırı:**
   - WMI `Win32_VideoController.AdapterRAM` 32-bit tamsayı sınırı nedeniyle GPU belleğini `4.293.918.720` bayt (`~4 GiB`) olarak sınırlar; tam DXGI VRAM kapasitesi buradan çıkarılmamıştır.

4. **İmzasız Dağıtım Paketi:**
   - `Ahenk-Panorama-Phase751-win-x64.zip` içindeki `Ahenk.exe` Authenticode ile imzalanmamıştır; ticari son kullanıcı dağıtımı öncesinde kod imzalama ve yükleyici sertifikasyonu gerekir.

5. **Soğuk COM Havuzu Davranışı:**
   - İşlem ömründeki ilk WASAPI/MMDevAPI COM başlatması OS tarafından 2 kalıcı COM iş parçacığı oluşturabilir (`ColdStart threads=14->16`); sonraki döngülerde (`WarmStart`, `StressDispose(x20)`) sıfır kalıcı iş parçacığı (`threadsDelta=0`) ve sıfır kalıcı tanıtıcı (`postGcHandlesDelta=0`) görülür.
