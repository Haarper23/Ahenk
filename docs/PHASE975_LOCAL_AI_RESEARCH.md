# AHENK — Opsiyonel Yerel Yapay Zekâ Mimari Araştırma Raporu (Phase 9.7.5)

## 1. Kapsam ve İlkeler
- Phase 9.7.5 varsayılan deneyimi **sıfır harici bağımlılık, sıfır ağ çağrısı ve deterministik kural tabanlı derleyici** (`RuleBasedSemanticProvider`) üzerine kurulmuştur.
- Bu belgede model indirme, LM Studio/Ollama yapılandırması veya harici API çağrısı yapılmadan gelecekte isteğe bağlı `LocalModelSemanticProvider` entegrasyonu için uygulanabilirlik değerlendirilmektedir.

## 2. Mevcut Sözleşme (`ICodeFlowSemanticProvider`)
`src/UI/LyricsEngine/CodeFlow/CodeFlowModels.cs` içinde tanımlı arayüz:
```csharp
internal interface ICodeFlowSemanticProvider
{
    string ProviderName { get; }
    bool IsLocalModel { get; }
    CodeFlowLineCompilationResult CompileLines(
        IList<Line> sourceLines,
        CodeFlowCompileOptions options,
        int seed,
        ref int nextLineNumber,
        ref int nextTokenId);
}
```

## 3. Gelecek Entegrasyon Seçenekleri ve Uygulanabilirlik
- **Çalışma Modeli:** Şarkı değişiminde arka planda asenkron ön derleme + doğrulanmış `MappedSourceWords == TotalSourceWords` sözleşme kontrolü.
- **Güvenli Geri Dönüş (Mandatory Fallback):** Yerel model zaman aşımına uğrarsa (`> 1.5s`), geçersiz parantez üretirse veya şarkı sözü kelimesi düşürürse anında `RuleBasedSemanticProvider` devreye girer; oynatma ve ilk vokal yazımı kesinlikle geciktirilmez.
- **Gizlilik:** Şarkı sözleri hiçbir bulut/harici API'ye gönderilmez; yalnızca kullanıcının açıkça etkinleştirdiği yerel çıkarım sürecinde işlenir ve sonuç önbelleğe yazılmadan önce kullanıcı kelimeleriyle birebir zaman haritasına eşlenir.
