# AHENK — Phase 9.7.5 Semantic Mapping (Türkçe, İngilizce & Evrensel)

## 1. Dil Algılama (`RuleBasedSemanticProvider.DetectHumanLanguage`)
- Türkçe karakterler (`ç, Ç, ğ, Ğ, ı, İ, ö, Ö, ş, Ş, ü, Ü`) ve Türkçe kök/zamir işaretleri (`ben, sen, seni, kalbim, gece, arıyorum, bekliyor, yine...`) üzerinden Türkçe algılanır.
- ASCII `'I' -> 'i'` ve Türkçe `'I' -> 'ı'` ayrımı satır bazlı `useTurkishCulture` ile korunur (`MakeCamelCase`): İngilizce `"I remember you"` -> `i.remember(you);`, Türkçe `"Kalbim seni bekliyor"` -> `kalbim.seniBekliyor();`.
- Arapça/İbranice gibi RTL veya Latin olmayan Unicode dillerinde kelimeler değiştirilmeden `lyrics.write("...")` içerisine alınarak anlam ve okunabilirlik korunur.

## 2. Anlamsal Dönüşüm Kuralları
- **Zamirler → Nesneler:** `I`, `you`, `we`, `sen`, `seni`, `kalbim` → `Object` token'ı.
- **Fiiller → Metotlar / Fonksiyonlar:** İngilizce (`remember`, `wait`, `keeps`, `calling`) ve Türkçe fiil ekleri (`-yorum`, `-dum`, `-dım`, `-madım`) tanınır.
- **Bekleme İfadeleri:** `wait`, `waiting`, `bekle`, `bekliyorum` → `await obj.method(...);`.
- **Arama ve Soru Cümleleri:** `arıyorum`, `search`, `find`, `nerede`, `?` → arama çağrısı + otomatik `SearchPanel` olayı.
- **Olumsuzluk:** `unutamadım`, `never`, `not` → `unutamadım(seni);` / olumsuz çağrı.
- **Koşullar:** `if ...`, `eğer ...` → `if (obj.method())`.
- **Ardışık Kelime Tekrarları:** `"Yine yine yine"` → `for (let i = 0; i < 3; i++) { yine() yine() yine(); }`.
- **Çok Kelimeli Akışlar:** 4+ kelimeli satırlarda zincirli çağrılar (`.method()`), `const` tanım/string ifadeleri, `return` ve `class/property` çeşitliliği deterministik tohum (`seed + sIdx * 31`) ile seçilir.

## 3. Doğrulanan Örnekler
- `"I remember you"` → `i.remember(you);`
- `"I wait for you"` → `await i.wait(forYou);`
- `"Seni arıyorum"` → `seni.arıyorum();`
- `"Kalbim seni bekliyor"` → `kalbim.seniBekliyor();`
- `"Sokaklarda kayboldum"` → `sokaklarda.kayboldum();`
- `"Yine yine yine"` → `for (let i = 0; i < 3; i++) { yine() yine() yine(); }`
- `"في الليل نغني معا"` → `lyrics.write("في الليل نغني معا");`
