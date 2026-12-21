# AHENK — Phase 9.7.5 Automatic Story Director

## 1. Sıfır Manuel Dosya Gereksinimi (`CodeFlowStoryDirector`)
- `CodeFlowCompiler` derleme aşamasında `CodeFlowStoryDirector.BuildEvents` çağrısını otomatik çalıştırır; kullanıcının özel `.json` hikâye dosyası hazırlamasına gerek yoktur.
- İsteğe bağlı içe aktarılan `CustomStoryDocument` olayları derleme sırasında güvenli biçimde aynı zaman çizelgesine birleştirilir.

## 2. Desteklenen Etkileşimli Widget'lar (`CodeFlowWidgetRenderer`)
- **SearchPanel (`memory.search`):** Arama/özlem kelimelerinde (`search`, `find`, `arıyorum`, `bulamadım`, `nerede`) karakter karakter arama sorgusu ve ilerleme çubuğu açar.
- **InlineDiagnostic:** Kırılma/kayıp kelimelerinde (`broken`, `lost`, `kayboldum`, `error`, `kırıldı`) aktif satır altına kıvrımlı diagnostic çizgisi ve kompakt uyarı etiketi çizer; ayrı bekleme süresi (`lastDiagEnd`) kullandığı için arama paneli sonrasında engellenmez.
- **MemoryInspector:** Hatırlama ifadelerinde (`remember`, `memory`, `hatırlıyorum`, `unutamadım`) parça adı, zaman ve durum kartı gösterir.
- **Autocomplete (`ƒ remember()`, ...):** Uygun metot çağrılarında sonraki satırların sözünü sızdırmadan açılır tamamlama önerileri sunar.
- **FindAndReplace / Loop:** Tek kelime değişimi veya `for` döngü tekrarlarında kompakt rozet gösterir.
- **TerminalOutput:** `await` / nakarat çağrılarında alt durum terminal şeridi (`> chorus.replay()`) çıkarır.

## 3. Çakışma ve Sıklık Kontrolü
- Bütün widget'lar `AnchorBelowLineOrCorner` ile aktif kod satırının altına/üstüne veya boş köşeye konumlanır; aktif kodu örtmez ve `editorRect` dışına taşmaz.
- `CodeFlowStoryFrequency` (`Low: 12s`, `Balanced: 6s`, `High: 3.8s`) bekleme süresiyle ekranda yığılma önlenir.
- Bütün olaylar salt medya zamanına (`mediaTime`) bağlı olduğundan geri sarma (`seek`) ve duraklatma (`pause`) anında widget durumu birebir yeniden kurulur.
