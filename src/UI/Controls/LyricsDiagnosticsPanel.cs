using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Ahenk.Domain;
using Ahenk.Services.Lyrics;

namespace Ahenk.UI.Controls
{
    internal sealed class LyricsDiagnosticsInfo
    {
        public bool IsLocalDemo { get; set; }
        public bool SpotifyRunning { get; set; }
        public bool ActiveMediaSession { get; set; }
        public string TrackName { get; set; }
        public double TrackDurationSec { get; set; }
        public bool MediaClockUpdating { get; set; }
        public bool LyricsFound { get; set; }
        public string ProviderName { get; set; }
        public string CacheKindLabel { get; set; }
        public string MatchConfidenceLabel { get; set; }
        public string TimingKindLabel { get; set; }
        public bool EstimatedActive { get; set; }
        public string ManualStatusLabel { get; set; }
        public int GlobalOffsetMs { get; set; }
        public int DeviceOffsetMs { get; set; }
        public int TrackOffsetMs { get; set; }
        public long TrackGeneration { get; set; }
        public double ReportedMediaPositionSec { get; set; }
        public double EstimatedMediaPositionSec { get; set; }
        public double ObservationAgeMs { get; set; }
        public double ClockDriftMs { get; set; }
        public double AppliedCorrectionMs { get; set; }
        public double EffectiveLyricTimeSec { get; set; }
        public double WordProgress { get; set; }
        public string DisplayRole { get; set; }
        public string TechnicalErrorDetail { get; set; }
        public int HttpStatusCode { get; set; }
        public string LookupStatus { get; set; }
        public bool CacheHit { get; set; }
        public int CandidatesChecked { get; set; }
        public int ActiveLineIndex { get; set; }
        public int ActiveWordIndex { get; set; }
        public string RendererState { get; set; }
        public string ExecutablePath { get; set; }
        public string VersionLabel { get; set; }
        public List<LyricMatchResult> Alternatives { get; set; }
    }

    internal sealed class LyricsDiagnosticsPanel : Border
    {
        readonly TextBlock spotifyLine = new TextBlock { FontSize = 11.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 1, 0, 2) };
        readonly TextBlock trackLine = new TextBlock { FontSize = 11.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 1, 0, 2) };
        readonly TextBlock sourceLine = new TextBlock { FontSize = 11.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 1, 0, 2) };
        readonly TextBlock timingLine = new TextBlock { FontSize = 11.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 1, 0, 2) };
        readonly TextBlock manualLine = new TextBlock { FontSize = 11.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 1, 0, 2) };
        readonly TextBlock offsetLine = new TextBlock { FontSize = 11.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 1, 0, 6) };
        readonly ComboBox altCombo = new ComboBox { MinWidth = 190, Margin = new Thickness(0, 0, 6, 4) };
        readonly Button applyAltBtn = new Button { Content = "Seçileni uygula", FontSize = 11, Padding = new Thickness(8, 4, 8, 4), Margin = new Thickness(0, 0, 6, 4) };
        readonly WrapPanel altRow = new WrapPanel { Margin = new Thickness(0, 2, 0, 4), Visibility = Visibility.Collapsed };
        readonly Button retrySaveBtn = new Button { Content = "Tekrar kaydet", FontSize = 11, Padding = new Thickness(8, 4, 8, 4), Margin = new Thickness(0, 0, 6, 4), Visibility = Visibility.Collapsed };
        readonly TextBlock techDetailTxt = new TextBlock { FontSize = 11, FontFamily = new FontFamily("Consolas"), TextWrapping = TextWrapping.Wrap };
        readonly Expander techExpander = new Expander { Header = "Teknik detaylar", FontSize = 11.5, Margin = new Thickness(0, 4, 0, 0) };

        List<LyricMatchResult> currentAlternatives = new List<LyricMatchResult>();

        public event Action ReSearchRequested;
        public event Action ImportManualRequested;
        public event Action RetrySaveManualRequested;
        public event Action ResetToAutoMatchRequested;
        public event Action<LyricMatchResult> AlternativeSelected;

        public LyricsDiagnosticsPanel()
        {
            Background = BrushHex("#15141C");
            BorderBrush = BrushHex("#34323D");
            BorderThickness = new Thickness(1);
            CornerRadius = new CornerRadius(10);
            Padding = new Thickness(12);
            Margin = new Thickness(0, 8, 0, 6);

            var root = new StackPanel();
            var hdr = new TextBlock
            {
                Text = "Spotify ve Şarkı Sözü Teşhis Paneli",
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                Foreground = BrushHex("#F2E8DF"),
                Margin = new Thickness(0, 0, 0, 6)
            };
            root.Children.Add(hdr);

            var inkMain = BrushHex("#DDD6E6");
            spotifyLine.Foreground = inkMain;
            trackLine.Foreground = inkMain;
            sourceLine.Foreground = inkMain;
            timingLine.Foreground = BrushHex("#F4C97A");
            manualLine.Foreground = inkMain;
            offsetLine.Foreground = BrushHex("#C8C1D1");

            root.Children.Add(spotifyLine);
            root.Children.Add(trackLine);
            root.Children.Add(sourceLine);
            root.Children.Add(timingLine);
            root.Children.Add(manualLine);
            root.Children.Add(offsetLine);

            var actions = new WrapPanel { Margin = new Thickness(0, 2, 0, 4) };
            var refreshBtn = new Button { Content = "Yeniden söz ara", FontSize = 11, Padding = new Thickness(9, 4, 9, 4), Margin = new Thickness(0, 0, 6, 4) };
            refreshBtn.Click += delegate { if (ReSearchRequested != null) ReSearchRequested(); };
            actions.Children.Add(refreshBtn);

            var importBtn = new Button { Content = "Manuel LRC yükle", FontSize = 11, Padding = new Thickness(9, 4, 9, 4), Margin = new Thickness(0, 0, 6, 4) };
            importBtn.Click += delegate { if (ImportManualRequested != null) ImportManualRequested(); };
            actions.Children.Add(importBtn);

            var resetAutoBtn = new Button { Content = "Otomatik eşleşmeye dön", FontSize = 11, Padding = new Thickness(9, 4, 9, 4), Margin = new Thickness(0, 0, 6, 4) };
            resetAutoBtn.Click += delegate { if (ResetToAutoMatchRequested != null) ResetToAutoMatchRequested(); };
            actions.Children.Add(resetAutoBtn);

            retrySaveBtn.Click += delegate { if (RetrySaveManualRequested != null) RetrySaveManualRequested(); };
            actions.Children.Add(retrySaveBtn);
            root.Children.Add(actions);

            altRow.Children.Add(new TextBlock
            {
                Text = "Alternatif:",
                FontSize = 11.5,
                Foreground = BrushHex("#C8C1D1"),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 6, 4)
            });
            altRow.Children.Add(altCombo);
            applyAltBtn.Click += delegate
            {
                int idx = altCombo.SelectedIndex;
                if (idx >= 0 && idx < currentAlternatives.Count && AlternativeSelected != null)
                    AlternativeSelected(currentAlternatives[idx]);
            };
            altRow.Children.Add(applyAltBtn);
            root.Children.Add(altRow);

            techDetailTxt.Foreground = BrushHex("#A9A2B4");
            techExpander.Foreground = BrushHex("#BDB6C8");
            techExpander.Content = techDetailTxt;
            root.Children.Add(techExpander);

            Child = root;
            UpdateDiagnostics(new LyricsDiagnosticsInfo());
        }

        public void SetRetrySaveVisible(bool visible)
        {
            retrySaveBtn.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        }

        public void UpdateDiagnostics(LyricsDiagnosticsInfo info)
        {
            if (info == null) return;

            if (info.IsLocalDemo)
                spotifyLine.Text = "Medya kaynağı: Yerel ses / Ahenk Demo (Spotify dışı)";
            else
                spotifyLine.Text = "Spotify: " + (info.SpotifyRunning ? "Çalışıyor" : "Algılanmadı")
                    + "  ·  Oturum: " + (info.ActiveMediaSession ? "Aktif" : "Yok")
                    + "  ·  Saat: " + (info.MediaClockUpdating ? "Akıyor" : "Duraklatılmış/Beklemede");

            string durTxt = info.TrackDurationSec > 0
                ? string.Format("{0:0}:{1:00}", (int)(info.TrackDurationSec / 60), (int)(info.TrackDurationSec % 60))
                : "Bilinmiyor";
            trackLine.Text = "Parça: " + (string.IsNullOrWhiteSpace(info.TrackName) ? "—" : info.TrackName) + "  (" + durTxt + ")";

            sourceLine.Text = "Söz durumu: " + (info.LyricsFound ? "Bulundu" : "Bulunamadı")
                + "  ·  Kaynak: " + (string.IsNullOrWhiteSpace(info.ProviderName) ? "—" : info.ProviderName)
                + (string.IsNullOrWhiteSpace(info.CacheKindLabel) ? "" : " (" + info.CacheKindLabel + ")")
                + (string.IsNullOrWhiteSpace(info.MatchConfidenceLabel) ? "" : "  ·  Güven: " + info.MatchConfidenceLabel);

            timingLine.Text = "Zamanlama türü: " + (string.IsNullOrWhiteSpace(info.TimingKindLabel) ? "—" : info.TimingKindLabel)
                + (info.EstimatedActive ? "  (Satır zamanlı kaynaktan tahmini)" : "");

            manualLine.Text = "Manuel LRC: " + (string.IsNullOrWhiteSpace(info.ManualStatusLabel) ? "Yok" : info.ManualStatusLabel)
                + (string.IsNullOrWhiteSpace(info.LookupStatus) ? "" : "  ·  Arama: " + info.LookupStatus);

            int total = info.GlobalOffsetMs + info.DeviceOffsetMs + info.TrackOffsetMs;
            offsetLine.Text = string.Format("Zamanlama → Genel: {0:+#;-#;0} ms · Cihaz: {1:+#;-#;0} ms · Şarkı: {2:+#;-#;0} ms · Toplam: {3:+#;-#;0} ms · Satır: {4} · Kelime: {5} ({6:P0}) · HTTP: {7}",
                info.GlobalOffsetMs,
                info.DeviceOffsetMs,
                info.TrackOffsetMs,
                total,
                info.ActiveLineIndex >= 0 ? info.ActiveLineIndex.ToString() : "—",
                info.ActiveWordIndex >= 0 ? info.ActiveWordIndex.ToString() : "—",
                Math.Max(0, Math.Min(1, info.WordProgress)),
                info.HttpStatusCode > 0 ? info.HttpStatusCode.ToString() : "—");

            currentAlternatives = info.Alternatives ?? new List<LyricMatchResult>();
            altCombo.Items.Clear();
            if (currentAlternatives.Count > 0)
            {
                for (int i = 0; i < currentAlternatives.Count; i++)
                {
                    var alt = currentAlternatives[i];
                    if (alt == null || alt.Candidate == null) continue;
                    string tag = !string.IsNullOrWhiteSpace(alt.Candidate.SyncedLyrics) ? "[Senkronlu]" : "[Düz metin]";
                    altCombo.Items.Add(new ComboBoxItem
                    {
                        Content = string.Format("{0} {1} — {2} ({3:0}s, {4:0}p)",
                            tag, alt.Candidate.ArtistName, alt.Candidate.TrackName, alt.Candidate.Duration, alt.Score)
                    });
                }
                if (altCombo.Items.Count > 0)
                {
                    altCombo.SelectedIndex = 0;
                    altRow.Visibility = Visibility.Visible;
                }
                else altRow.Visibility = Visibility.Collapsed;
            }
            else
            {
                altRow.Visibility = Visibility.Collapsed;
            }

            string diagMeta = string.Format("Sürüm: {0} | Gen: #{1} | Rol: {2} | Renderer: {3} | Önbellek: {4} | Aday: {5}\nSaat → Rap: {6:F2}s · Tahmin: {7:F2}s · Efektif: {8:F2}s · Yaş: {9:F0} ms · Kayma: {10:+0;-0;0} ms · Düz: {11:+0;-0;0} ms",
                string.IsNullOrWhiteSpace(info.VersionLabel) ? Ahenk.App.AppVersionInfo.Version : info.VersionLabel,
                info.TrackGeneration,
                string.IsNullOrWhiteSpace(info.DisplayRole) ? "Primary" : info.DisplayRole,
                string.IsNullOrWhiteSpace(info.RendererState) ? "—" : info.RendererState,
                info.CacheHit ? "HIT" : "MISS",
                info.CandidatesChecked,
                info.ReportedMediaPositionSec,
                info.EstimatedMediaPositionSec,
                info.EffectiveLyricTimeSec,
                info.ObservationAgeMs,
                info.ClockDriftMs,
                info.AppliedCorrectionMs);
            if (!string.IsNullOrWhiteSpace(info.ExecutablePath))
                diagMeta += "\nEXE: " + info.ExecutablePath;
            string errTxt = string.IsNullOrWhiteSpace(info.TechnicalErrorDetail)
                ? "Hata kaydı yok."
                : info.TechnicalErrorDetail;
            techDetailTxt.Text = diagMeta + "\n" + errTxt;
        }

        static SolidColorBrush BrushHex(string hex)
        {
            var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            b.Freeze();
            return b;
        }
    }
}
