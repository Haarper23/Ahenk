# AHENK — Phase 9.7.5 Camera Director

## 1. Kapsam (`CodeFlowCameraDirector`)
- Kamera dönüşümü (`ScaleTransform` + `TranslateTransform`) yalnızca `codeViewport` içindeki belge üzerine uygulanır; sekmeler, breadcrumb, pencere çerçevesi ve albüm kartı sabit kalır.

## 2. Hareket ve Odak Kuralları
- **Dead Zone:** Görünüm alanının ortasında `±%14` yatay, `±%12` dikey ölü bölge tanımlıdır; her harf yazımında gereksiz sarsıntı oluşmaz.
- **Sınırlı Zoom:** Normal odak `1.04–1.10`, nakarat vurgusu `1.08–1.18`, en yüksek sınır `1.25` olarak kilitlidir.
- **Gutter Koruması:** `ScaleTransform` yatay pivotu sol satır numarası boşluğu (`gutterW * 0.35`) yakınına sabitlendiğinden yakınlaştırma sırasında satır numaraları sol kenardan taşmaz.
- **Enstrümantal ve Duraklatma:** Şarkı arası ve bekleme bölümlerinde kamera geniş çerçeveye (`1.00–1.03`) döner.
- **Seek Determinizmi:** `isSeeking` veya `|deltaT| > 0.25s` durumunda tüm kamera momentumu sıfırlanır ve hedef kareye temiz geçiş yapılır.
- **Reduced Motion:** `ReducedMotion` veya `!CodeFlowCameraEnabled` etkinse `Zoom = 1.0`, `OffsetX = 0`, `OffsetY = 0` sabitlenir.
