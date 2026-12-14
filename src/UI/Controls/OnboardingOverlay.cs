using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Ahenk.Domain;
using Ahenk.Services.Displays;
using Ahenk.UI.LyricsEngine;
using Ahenk.UI.Theme;

namespace Ahenk.UI.Controls
{
    // Phase 5.9 — 6-step skippable first-run onboarding overlay.
    // Never modifies Windows startup automatically; never resets existing users' settings.
    internal sealed class OnboardingOverlay : Grid
    {
        readonly TextBlock stepCounter = new TextBlock { FontSize = 11.5, FontWeight = FontWeights.SemiBold, Foreground = AhenkDesignSystem.FrozenBrush(AhenkTokens.DefaultAccent) };
        readonly TextBlock heading = new TextBlock { FontSize = 24, FontWeight = FontWeights.Bold, Foreground = AhenkDesignSystem.FrozenBrush(AhenkTokens.TextPrimary), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 8) };
        readonly TextBlock description = new TextBlock { FontSize = 13.5, Foreground = AhenkDesignSystem.FrozenBrush(AhenkTokens.TextSecondary), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 16) };
        readonly StackPanel interactiveSlot = new StackPanel { Margin = new Thickness(0, 0, 0, 18) };
        readonly Button skipBtn = AhenkDesignSystem.CreateSecondaryButton("Atla");
        readonly Button prevBtn = AhenkDesignSystem.CreateSecondaryButton("Geri");
        readonly Button nextBtn = AhenkDesignSystem.CreatePrimaryButton("Devam", AhenkTokens.DefaultAccent);

        int currentStep;
        LightSettings targetSettings;
        IList<DisplayDescriptor> detectedDisplays = new List<DisplayDescriptor>();

        public event Action CompletedOrSkipped;
        public event Action SettingsAdjusted;

        public int CurrentStep { get { return currentStep; } }

        public OnboardingOverlay()
        {
            Background = AhenkDesignSystem.FrozenBrush(Color.FromRgb(4, 5, 8), 0.78);
            Visibility = Visibility.Collapsed;

            var card = AhenkDesignSystem.CreateGlassPanel(22);
            card.Width = 540;
            card.HorizontalAlignment = HorizontalAlignment.Center;
            card.VerticalAlignment = VerticalAlignment.Center;
            card.Padding = new Thickness(28);
            card.BorderBrush = AhenkDesignSystem.FrozenBrush(AhenkTokens.DefaultAccent, 0.40);

            var content = new StackPanel();
            content.Children.Add(stepCounter);
            content.Children.Add(heading);
            content.Children.Add(description);
            content.Children.Add(interactiveSlot);

            var footer = new Grid();
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            skipBtn.HorizontalAlignment = HorizontalAlignment.Left;
            Grid.SetColumn(skipBtn, 0); footer.Children.Add(skipBtn);
            Grid.SetColumn(prevBtn, 1); footer.Children.Add(prevBtn);
            Grid.SetColumn(nextBtn, 3); footer.Children.Add(nextBtn);
            content.Children.Add(footer);

            card.Child = content;
            Children.Add(card);

            skipBtn.Click += delegate { Finish(); };
            prevBtn.Click += delegate
            {
                if (currentStep > 0) { currentStep--; RenderStep(); }
            };
            nextBtn.Click += delegate
            {
                if (currentStep < 5) { currentStep++; RenderStep(); }
                else Finish();
            };
        }

        public void Open(LightSettings settings, IList<DisplayDescriptor> displays, int startStep = 0)
        {
            targetSettings = settings ?? new LightSettings();
            detectedDisplays = displays ?? new List<DisplayDescriptor>();
            currentStep = Math.Max(0, Math.Min(5, startStep));
            Visibility = Visibility.Visible;
            RenderStep();
        }

        void Finish()
        {
            if (targetSettings != null) targetSettings.OnboardingCompleted = true;
            Visibility = Visibility.Collapsed;
            if (CompletedOrSkipped != null) CompletedOrSkipped();
        }

        void RenderStep()
        {
            interactiveSlot.Children.Clear();
            stepCounter.Text = string.Format("AHENK BAŞLANGIÇ · ADIM {0} / 6", currentStep + 1);
            prevBtn.Visibility = currentStep > 0 ? Visibility.Visible : Visibility.Collapsed;
            nextBtn.Content = currentStep == 5 ? "Deneyimi Başlat" : "Devam";

            switch (currentStep)
            {
                case 0:
                    heading.Text = "AHENK’e Hoş Geldin";
                    description.Text = "Spotify’da müziği başlattığında albüm renklerin ekran çevresine yayılır, şarkı sözleri sahnede müzikle senkron akar.";
                    break;
                case 1:
                    heading.Text = "Spotify Bağlantısı & Otomatik Algılama";
                    description.Text = "Ahenk Windows medya oturumu üzerinden Spotify’ı şifre veya ek giriş olmadan algılar. Çevrimiçi söz aramasını hemen açıp kapatabilirsin.";
                    var onlineChk = new CheckBox
                    {
                        Content = "Spotify parçaları için otomatik şarkı sözü aramasını etkinleştir (Önerilen)",
                        IsChecked = targetSettings == null || targetSettings.OnlineLyricsEnabled,
                        Foreground = AhenkDesignSystem.FrozenBrush(AhenkTokens.TextPrimary)
                    };
                    onlineChk.Click += delegate
                    {
                        if (targetSettings != null) targetSettings.OnlineLyricsEnabled = onlineChk.IsChecked == true;
                        if (SettingsAdjusted != null) SettingsAdjusted();
                    };
                    interactiveSlot.Children.Add(onlineChk);
                    break;
                case 2:
                    heading.Text = "Işıklandırma Tercihi";
                    description.Text = "Kenar ışığını seç. Işık Stüdyosu’nda tüm modları deneyebilir ve renkleri değiştirebilirsin.";
                    var modeWrap = new WrapPanel();
                    string[] modes = new[] { "Music Sync", "Aurora", "Ambient", "Cinematic", "Static" };
                    for (int i = 0; i < modes.Length; i++)
                    {
                        string m = modes[i];
                        var b = AhenkDesignSystem.CreateSecondaryButton(m);
                        b.Margin = new Thickness(0, 0, 8, 8);
                        b.Click += delegate
                        {
                            if (targetSettings != null) targetSettings.Mode = m;
                            if (SettingsAdjusted != null) SettingsAdjusted();
                        };
                        modeWrap.Children.Add(b);
                    }
                    interactiveSlot.Children.Add(modeWrap);
                    break;
                case 3:
                    heading.Text = "Favori Söz Animasyonu";
                    description.Text = "Sahnede nasıl bir tipografi görmek istersin? Golden Constellation yıldız bağlantıları, Signature ise sinematik odaklı akış sunar.";
                    var styleWrap = new WrapPanel();
                    LyricStyleId[] picks = new[] { LyricStyleId.Constellation, LyricStyleId.AhenkSignature, LyricStyleId.Cinematic, LyricStyleId.AlbumCanvas, LyricStyleId.FloatingWords };
                    for (int i = 0; i < picks.Length; i++)
                    {
                        LyricStyleId st = picks[i];
                        var b = AhenkDesignSystem.CreateSecondaryButton(LyricFrameContext.GetStyleDisplayName(st));
                        b.Margin = new Thickness(0, 0, 8, 8);
                        b.Click += delegate
                        {
                            if (targetSettings != null) targetSettings.LyricStyle = LyricFrameContext.StyleKey(st);
                            if (SettingsAdjusted != null) SettingsAdjusted();
                        };
                        styleWrap.Children.Add(b);
                    }
                    interactiveSlot.Children.Add(styleWrap);
                    break;
                case 4:
                    heading.Text = "Monitör Seçimi & Panorama";
                    description.Text = string.Format("{0} ekran algılandı. İstersen tek ekranda çalışabilir, istersen birden fazla ekranı tek bir AHENK Panorama sahnesinde birleştirebilirsin.", Math.Max(1, detectedDisplays.Count));
                    var dispPanel = new StackPanel();
                    if (detectedDisplays.Count > 0)
                    {
                        for (int i = 0; i < detectedDisplays.Count; i++)
                        {
                            var d = detectedDisplays[i];
                            dispPanel.Children.Add(new TextBlock
                            {
                                Text = string.Format("• Ekran {0}{1} — {2:0}×{3:0} ({4:0}% DPI)", d.MonitorNumber, d.IsPrimary ? " (Birincil)" : "", d.PhysicalBounds.Width, d.PhysicalBounds.Height, d.DpiScale * 100),
                                Foreground = AhenkDesignSystem.FrozenBrush(AhenkTokens.TextPrimary),
                                FontSize = 12.5,
                                Margin = new Thickness(0, 2, 0, 2)
                            });
                        }
                    }
                    interactiveSlot.Children.Add(dispPanel);
                    break;
                default:
                    heading.Text = "Her Şey Hazır";
                    description.Text = "İstersen Spotify’da bir parça çal, istersen \"Kıyıda\" demosunu açarak tüm ışık ve söz sahnelerini hemen dene.";
                    break;
            }
        }
    }
}
