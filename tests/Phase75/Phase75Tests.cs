using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Ahenk.App;
using Ahenk.Domain;
using Ahenk.Services.Audio;
using Ahenk.Services.Displays;
using Ahenk.Services.Lighting;
using Ahenk.Services.Lyrics;
using Ahenk.UI.Controls;
using Ahenk.UI.LyricsEngine;
using Ahenk.UI.Motion;
using Ahenk.UI.Windows;

namespace Ahenk.Tests
{
    internal static class Phase75Tests
    {
        public static void RunAll()
        {
            RunRealTwelveRendererTimingDiagnosticsTests();
            RunAllNineteenLightingControlMatrixTests();
            RunEffectiveModeAndAudioDemandTests();
            RunTypeSafeStatusAndNotificationTests();
            RunContrastAccessibilityAndResponsiveLayoutTests();
            RunMotionTransitionTokenTests();
            RunMixedThreeDisplayPanoramaTests();
        }

        // 7.5.2 — Real 12-renderer timing validation using actual RenderedLyricDiagnostics and full 960x540 seek parity.
        static void RunRealTwelveRendererTimingDiagnosticsTests()
        {
            // Explicit [At, End) boundaries + rapid tokens + silence gaps + Turkish long words + repeated words
            string wordLrc =
                "[00:02.00]<00:02.00>Karanlıkta<00:02.50> <00:03.00>yıldızlar<00:03.60> <00:04.20>Muvaffakiyetsizleştiricileştiriveremeyebileceklerimizdenmişsinizcesine<00:05.40>\n" +
                "[00:05.80]<00:05.80>Bir<00:05.98> <00:06.10>iki<00:06.28> <00:06.40>üç<00:06.58> <00:06.70>dört<00:06.90>\n" +
                "[00:07.20]<00:07.20>Tek<00:08.00>\n" +
                "[00:23.00]<00:23.00>Yirmi<00:23.50> <00:23.60>üç<00:24.10> <00:24.20>kelime<00:25.00>";

            var lines = LrcParser.Parse(wordLrc);
            var settings = new LightSettings { ShowStageMetadata = false, ReducedMotion = false };
            var allIds = LyricFrameContext.AllStyleIds;
            Assert.That(allIds.Length >= 12, "7.5.2 All lyric renderers registered");

            double[] preStartOffsets = new[] { -0.200, -0.100, -0.050, -0.016, -0.001 };
            double[] postStartOffsets = new[] { 0.000, 0.001, 0.016, 0.050, 0.100 };

            for (int s = 0; s < allIds.Length; s++)
            {
                var id = allIds[s];
                var host = new LyricStageHost { Width = 960, Height = 540 };
                host.SetStyle(id);
                host.Measure(new Size(960, 540));
                host.Arrange(new Rect(0, 0, 960, 540));

                // 1. Strict pre-onset boundary checks around t = 2.000s (cue 0 start)
                for (int k = 0; k < preStartOffsets.Length; k++)
                {
                    double t = 2.000 + preStartOffsets[k];
                    RenderHostAt(host, lines, LyricTimingKind.WordTimed, t, settings, 1);
                    var diag = host.LastDiagnostics;
                    Assert.That(!diag.HasVisualActiveHighlight,
                        string.Format("7.5.2 {0} has NO active visual highlight before word onset at t={1:F3}", id, t));
                }

                // 2. Prompt onset boundary checks at t = 2.000 + [0, +1, +16, +50, +100]ms
                for (int k = 0; k < postStartOffsets.Length; k++)
                {
                    double t = 2.000 + postStartOffsets[k];
                    RenderHostAt(host, lines, LyricTimingKind.WordTimed, t, settings, 2 + k);
                    var diag = host.LastDiagnostics;
                    Assert.That(diag.HasVisualActiveHighlight && diag.ActiveVisualWordIndex == 0,
                        string.Format("7.5.2 {0} activates word 0 visually on time at t={1:F3}", id, t));
                }

                // 3. Explicit end release checks around cue 0 end = 2.500s (inter-word gap [2.500, 3.000))
                RenderHostAt(host, lines, LyricTimingKind.WordTimed, 2.499, settings, 20);
                Assert.That(host.LastDiagnostics.HasVisualActiveHighlight && host.LastDiagnostics.ActiveVisualWordIndex == 0,
                    string.Format("7.5.2 {0} keeps cue 0 highlighted at end - 1ms (2.499s)", id));

                double[] postEndOffsets = new[] { 0.000, 0.001, 0.016, 0.050, 0.100 };
                for (int k = 0; k < postEndOffsets.Length; k++)
                {
                    double t = 2.500 + postEndOffsets[k];
                    RenderHostAt(host, lines, LyricTimingKind.WordTimed, t, settings, 30 + k);
                    Assert.That(!host.LastDiagnostics.HasVisualActiveHighlight,
                        string.Format("7.5.2 {0} clears active highlight cleanly during silence gap at t={1:F3}", id, t));
                }

                // 4. Long 15-second instrumental/vocal gap (t = 15.0s between 8.00s and 23.00s) -> zero stale highlight
                RenderHostAt(host, lines, LyricTimingKind.WordTimed, 15.0, settings, 40);
                Assert.That(!host.LastDiagnostics.HasVisualActiveHighlight,
                    string.Format("7.5.2 {0} shows no active highlight during 15s vocal break", id));

                // 5. FPS invariance at fixed media time across 30, 60, 90, 120, 144 FPS steps
                double[] fpsRates = new[] { 30.0, 60.0, 90.0, 120.0, 144.0 };
                int baselineWord = -99;
                for (int f = 0; f < fpsRates.Length; f++)
                {
                    host.FixedStepDtSeconds = 1.0 / fpsRates[f];
                    RenderHostAt(host, lines, LyricTimingKind.WordTimed, 3.150, settings, 50 + f);
                    var diag = host.LastDiagnostics;
                    Assert.That(diag.HasVisualActiveHighlight, "7.5.2 Active highlight valid at " + fpsRates[f] + " FPS for " + id);
                    if (f == 0) baselineWord = diag.ActiveVisualWordIndex;
                    else Assert.That(diag.ActiveVisualWordIndex == baselineWord, "7.5.2 Semantic/visual word invariant across FPS for " + id);
                }
                host.FixedStepDtSeconds = null;

                // 6. Full 960x540 exact bitmap determinism on seek round-trip (NO stride-17 sampling!)
                byte[] pxBefore = CaptureExactHostPixels960x540(host, lines, LyricTimingKind.WordTimed, 2.25, settings, 60);
                CaptureExactHostPixels960x540(host, lines, LyricTimingKind.WordTimed, 23.80, settings, 61);
                byte[] pxAfter = CaptureExactHostPixels960x540(host, lines, LyricTimingKind.WordTimed, 2.25, settings, 62);
                int maxDiff = 0;
                for (int p = 0; p < pxBefore.Length; p++)
                {
                    int d = Math.Abs(pxBefore[p] - pxAfter[p]);
                    if (d > maxDiff) maxDiff = d;
                }
                Assert.That(maxDiff == 0, string.Format("7.5.2 Full 960x540 exact pixel seek round-trip parity for {0} (maxDiff={1})", id, maxDiff));
            }

            // 7. Scenario matrix: 160-190 BPM rapid rap, slow vocal, single-word lines, EstimatedWord vs WordTimed preservation
            string rapLrc = "[00:01.00]<00:01.00>Bir <00:01.15>hız <00:01.30>daha <00:01.45>dur <00:01.60>yok";
            var rapParsed = LrcParser.Parse(rapLrc);
            var rapPreserved = WordTimingEstimator.Estimate(rapParsed, 180, 0.95);
            Assert.That(rapPreserved[0].TimingKind == LyricTimingKind.WordTimed && Math.Abs(rapPreserved[0].Words[1].At - 1.15) < 1e-6,
                "7.5.2 WordTimingEstimator NEVER overwrites real 180 BPM WordTimed timestamps");

            var lineOnly = LrcParser.Parse("[00:01.00]Yalnız satır zamanlı\n[00:06.00]İkinci yavaş satır");
            var est = WordTimingEstimator.Estimate(lineOnly, 65, 0.85);
            Assert.That(est[0].TimingKind == LyricTimingKind.EstimatedWord && est[0].Words[0].IsEstimated,
                "7.5.2 EstimatedWord flag preserved distinctly from real WordTimed");
        }

        static void RenderHostAt(LyricStageHost host, List<Line> lines, LyricTimingKind kind, double mediaTime, LightSettings settings, long seekGen)
        {
            host.Sync(lines, kind, mediaTime, 0.40, false, null, settings, null, "Parça", "Sanatçı", true, seekGen > 0, seekGen);
            host.InvalidateArrange();
            host.Measure(new Size(960, 540));
            host.Arrange(new Rect(0, 0, 960, 540));
            host.UpdateLayout();
            var rtb = new RenderTargetBitmap(960, 540, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(host);
        }

        static byte[] CaptureExactHostPixels960x540(LyricStageHost host, List<Line> lines, LyricTimingKind kind, double mediaTime, LightSettings settings, long seekGen)
        {
            host.Sync(lines, kind, mediaTime, 0.35, false, null, settings, null, "Parça", "Sanatçı", false, true, seekGen);
            host.InvalidateArrange();
            host.Measure(new Size(960, 540));
            host.Arrange(new Rect(0, 0, 960, 540));
            host.UpdateLayout();
            var rtb = new RenderTargetBitmap(960, 540, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(host);
            byte[] px = new byte[960 * 540 * 4];
            rtb.CopyPixels(px, 960 * 4, 0);
            return px;
        }

        // 7.5.3 — Control consistency across ALL 19 lighting effects
        static void RunAllNineteenLightingControlMatrixTests()
        {
            string[] modes = LightingEngine.AllModes;
            Assert.That(modes.Length >= 19, "7.5.3 LightingEngine.AllModes registers all effects");

            var beatAudio = new AudioFrame
            {
                HasSpectrum = true,
                Energy = 0.80,
                Bass = 0.85,
                Mid = 0.65,
                Treble = 0.55,
                BassOnset = 0.78,
                FluxOnset = 0.72,
                IsBeatLocked = true,
                BeatStrength = 0.85,
                EstimatedBpm = 128,
                BpmConfidence = 0.90
            };
            for (int b = 0; b < 16; b++) beatAudio.Bands[b] = 0.35 + (b % 4) * 0.15;

            for (int m = 0; m < modes.Length; m++)
            {
                string mode = modes[m];

                var steadyAudio = new AudioFrame { HasSpectrum = true, Energy = 0.65, Bass = 0.65, Mid = 0.55, Treble = 0.45 };
                for (int b = 0; b < 16; b++) steadyAudio.Bands[b] = 0.45;

                // A. MotionIntensity = 0: immutable deep spatial snapshot must show zero spatial travel across advancing clock time, while light remains visible!
                var engFreeze = new LightingEngine();
                var sZero = new LightSettings
                {
                    Mode = mode,
                    MotionIntensity = 0,
                    Brightness = 90,
                    GlowIntensity = 90,
                    Thickness = 4,
                    TransitionDurationMs = 200,
                    ColorMode = "Custom",
                    CustomColor = "#FF6040",
                    SecondColor = "#3AE2C6",
                    ColorCount = 3
                };
                for (int w = 0; w < 400; w++)
                    engFreeze.Update(steadyAudio, sZero, true, 0.10, w * 0.10, null);
                var snap0a = LightingSpatialSnapshot.Capture(engFreeze.Update(steadyAudio, sZero, true, 0.05, 40.0, null));
                LightState st0b = null;
                for (int step = 0; step < 40; step++)
                    st0b = engFreeze.Update(steadyAudio, sZero, true, 0.05, 40.05 + step * 0.05, null);
                var snap0b = LightingSpatialSnapshot.Capture(st0b);

                Assert.That(snap0b.Intensity > 0.10, string.Format("7.5.3 {0} remains visibly lit when MotionIntensity=0 (I={1:F3})", mode, snap0b.Intensity));
                Assert.That(snap0a.ActivePointCount > 0 && !LightingSpatialSnapshot.HasSpatialTravel(snap0a, snap0b, 1e-4),
                    "7.5.3 " + mode + " preserves spatial distribution cleanly at MotionIntensity=0 (" + LightingSpatialSnapshot.DescribeShift(snap0a, snap0b) + ")");

                // Also verify beatAudio spikes do not advance spatial Phase or Perimeter positions when MotionIntensity=0
                var snapOnsetA = LightingSpatialSnapshot.Capture(engFreeze.Update(beatAudio, sZero, true, 0.032, 7.0, null));
                var snapOnsetB = LightingSpatialSnapshot.Capture(engFreeze.Update(beatAudio, sZero, true, 0.032, 7.2, null));
                Assert.That(Math.Abs(snapOnsetA.Phase - snapOnsetB.Phase) < 1e-6,
                    "7.5.3 " + mode + " keeps orbital Phase frozen during beat onset at MotionIntensity=0");

                // B. MotionIntensity = 150: bounded intensity/thickness without overflow or NaN
                var engHigh = new LightingEngine();
                var sHigh = new LightSettings { Mode = mode, MotionIntensity = 150, AnimationSpeed = 140, Brightness = 100, GlowIntensity = 120, ColorCount = 4 };
                LightState stHigh = null;
                for (int step = 0; step < 25; step++)
                    stHigh = engHigh.Update(beatAudio, sHigh, true, 0.032, step * 0.032, null);
                Assert.That(!double.IsNaN(stHigh.Intensity) && stHigh.Intensity <= 1.01,
                    "7.5.3 " + mode + " stays bounded and finite at MotionIntensity=150");

                // C. ReducedMotion check
                sHigh.ReducedMotion = true;
                var stRed = engHigh.Update(beatAudio, sHigh, true, 0.032, 1.0, null);
                Assert.That(!double.IsNaN(stRed.Intensity) && stRed.Intensity >= 0 && stRed.Intensity <= 1.01,
                    "7.5.3 " + mode + " remains safe under ReducedMotion");
            }
        }

        // 7.5.4 — Effective Mode & Audio Demand consistency matrix
        static void RunEffectiveModeAndAudioDemandTests()
        {
            // 1. Static saved + SpotifyAutoScene assigns Music Sync at runtime -> MUST demand audio!
            var s1 = new LightSettings { Mode = "Static", SpotifyAutoScene = true, WordsEnabled = false, LyricsAudioReactive = false };
            s1.SpotifyMode = "Music Sync";
            Assert.That(s1.ResolveEffectiveLightingMode() == "Music Sync", "7.5.4 Runtime effective mode returns SpotifyMode Music Sync");
            Assert.That(AudioDemandEvaluator.ResolveEffectiveAudioDemand(s1, true, true, false, false, true, null),
                "7.5.4 Static saved + Auto Music Sync triggers active audio demand");
            Assert.That(s1.Mode == "Static", "7.5.4 Saved user Mode=Static stays preserved untouched");

            // 2. Static -> Auto Silk Current
            s1.SpotifyMode = "Silk Current";
            Assert.That(AudioDemandEvaluator.ResolveEffectiveAudioDemand(s1, true, true, false, false, true, null),
                "7.5.4 Static + Auto Silk Current triggers active audio demand");

            // 3. Ambient (non-reactive) -> Auto Photon
            var s2 = new LightSettings { Mode = "Ambient", AmbientAudioReactive = false, SpotifyAutoScene = true, WordsEnabled = false, LyricsAudioReactive = false };
            Assert.That(!AudioDemandEvaluator.ResolveEffectiveAudioDemand(s2, true, true, false, false, true, null),
                "7.5.4 Non-reactive Ambient does not require audio");
            s2.SpotifyMode = "Photon";
            Assert.That(AudioDemandEvaluator.ResolveEffectiveAudioDemand(s2, true, true, false, false, true, null),
                "7.5.4 Non-reactive Ambient + Auto Photon DOES require audio");

            // 4. Auto mode cleared -> manual Static -> audio demand false
            s2.SpotifyMode = null;
            s2.Mode = "Static";
            Assert.That(!AudioDemandEvaluator.ResolveEffectiveAudioDemand(s2, true, true, false, false, true, null),
                "7.5.4 Reverting to manual Static drops audio demand cleanly");

            // 5. Spotify close / playback inactive -> false
            Assert.That(!AudioDemandEvaluator.ResolveEffectiveAudioDemand(s1, false, true, false, false, true, null),
                "7.5.4 Playback inactive/Spotify closed drops audio demand");

            // 6. Per-monitor profile override (global Static, secondary monitor Spectrum) -> demands audio!
            var s3 = new LightSettings { Mode = "Static", PerMonitorProfilesEnabled = true, WordsEnabled = false, LyricsAudioReactive = false };
            s3.MonitorProfiles.Add(new MonitorLightProfile { DeviceKey = "MON1", Enabled = true, UseGlobalSettings = true });
            s3.MonitorProfiles.Add(new MonitorLightProfile { DeviceKey = "MON2", Enabled = true, UseGlobalSettings = false, Mode = "Spectrum" });
            Assert.That(s3.ResolveEffectiveLightingMode(s3.MonitorProfiles[1]) == "Spectrum", "7.5.4 Per-monitor non-global mode resolves independently");
            Assert.That(AudioDemandEvaluator.ResolveEffectiveAudioDemand(s3, true, true, false, false, false, new[] { "MON1", "MON2" }),
                "7.5.4 Per-monitor Spectrum triggers audio demand even while global is Static");

            // 7. SpotifyAutoScene off & PinSpotifyStyle on/off preserve saved LyricStyle
            var s4 = new LightSettings { Mode = "Nebula", LyricStyle = "AhenkSignature", SpotifyAutoScene = false };
            s4.SelectSpotifyScene("spotify:track:test1");
            Assert.That(s4.SpotifyMode == null && s4.ResolveEffectiveLyricStyle() == "AhenkSignature",
                "7.5.4 SpotifyAutoScene=false preserves saved Mode and LyricStyle");
            s4.SpotifyAutoScene = true;
            s4.PinSpotifyStyle = true;
            s4.SelectSpotifyScene("spotify:track:test2");
            Assert.That(s4.ResolveEffectiveLyricStyle() == "AhenkSignature" && s4.SpotifyMode != null,
                "7.5.4 PinSpotifyStyle=true keeps LyricStyle while allowing auto lighting mode");
        }

        // 7.5.5 — Type-safe Status & Error notification routing
        static void RunTypeSafeStatusAndNotificationTests()
        {
            Assert.That(!StudioWindow.NeedsLyricsRecoveryBanner(LyricsStatusKind.Idle, RecoveryAction.None), "7.5.5 Idle hides recovery banner");
            Assert.That(!StudioWindow.NeedsLyricsRecoveryBanner(LyricsStatusKind.Loading, RecoveryAction.None), "7.5.5 Loading hides recovery banner");
            Assert.That(!StudioWindow.NeedsLyricsRecoveryBanner(LyricsStatusKind.Ready, RecoveryAction.None), "7.5.5 Ready hides recovery banner");
            Assert.That(!StudioWindow.NeedsLyricsRecoveryBanner(LyricsStatusKind.Estimated, RecoveryAction.None), "7.5.5 Estimated hides recovery banner");
            Assert.That(!StudioWindow.NeedsLyricsRecoveryBanner(LyricsStatusKind.Instrumental, RecoveryAction.None), "7.5.5 Instrumental hides recovery banner");

            LyricsStatusKind[] errKinds = new[]
            {
                LyricsStatusKind.PlainText,
                LyricsStatusKind.Missing,
                LyricsStatusKind.NetworkError,
                LyricsStatusKind.InvalidFile,
                LyricsStatusKind.PermissionDenied,
                LyricsStatusKind.SaveError
            };
            for (int i = 0; i < errKinds.Length; i++)
                Assert.That(StudioWindow.NeedsLyricsRecoveryBanner(errKinds[i], RecoveryAction.SelectLrc), "7.5.5 " + errKinds[i] + " surfaces recovery banner");

            var win = new StudioWindow(new LightSettings());
            try
            {
                win.Show();
                win.SetLyricsStatus(LyricsStatusKind.Loading, "Şarkı sözleri aranıyor…", RecoveryAction.None);
                Assert.That(win.CurrentLyricsStatusKindForTest == LyricsStatusKind.Loading, "7.5.5 Typed Loading state set");

                win.SetLyricsStatus(LyricsStatusKind.InvalidFile, "Söz dosyası okunamadı.", RecoveryAction.SelectLrc, "Test detay");
                Assert.That(win.CurrentLyricsStatusKindForTest == LyricsStatusKind.InvalidFile, "7.5.5 Typed InvalidFile error state preserved");

                win.ShowNotification(new AppNotification { Severity = NotificationSeverity.Error, Category = NotificationCategory.Theme, Message = "Tema dışa aktarılamadı.", Detail = "Disk koruma" });
                Assert.That(win.LatestNotificationForTest != null && win.LatestNotificationForTest.Category == NotificationCategory.Theme,
                    "7.5.5 Theme error routes to non-swallowing notification bar without erasing lyrics state");
            }
            finally
            {
                win.ForceClose();
            }
        }

        // 7.5.6 — WCAG contrast math + actual rendered Expander header luminance + multi-resolution stability
        static void RunContrastAccessibilityAndResponsiveLayoutTests()
        {
            Color bgBase = Color.FromRgb(9, 11, 16);
            Color expanderFg = Color.FromRgb(212, 223, 238); // #D4DFEE
            Color primaryFg = Color.FromRgb(245, 245, 247);  // #F5F5F7
            Color secondaryFg = Color.FromRgb(162, 168, 179); // #A2A8B3
            Color comboFg = Color.FromRgb(238, 242, 247);    // #EEF2F7
            Color comboBg = Color.FromRgb(20, 24, 32);       // #141820

            Assert.That(ColorScience.ContrastRatio(expanderFg, bgBase) >= 4.5, "7.5.6 Expander header contrast exceeds WCAG AA 4.5:1");
            Assert.That(ColorScience.ContrastRatio(primaryFg, bgBase) >= 4.5, "7.5.6 Primary text contrast exceeds WCAG AA 4.5:1");
            Assert.That(ColorScience.ContrastRatio(secondaryFg, bgBase) >= 4.5, "7.5.6 Secondary text contrast exceeds WCAG AA 4.5:1");
            Assert.That(ColorScience.ContrastRatio(comboFg, comboBg) >= 4.5, "7.5.6 ComboBox contrast exceeds WCAG AA 4.5:1");

            // Render actual WPF Expander and verify rendered glyph pixels actually achieve high luminance!
            var hostWin = new StudioWindow(new LightSettings { RightPanelOpen = true });
            try
            {
                hostWin.Width = 1280;
                hostWin.Height = 800;
                hostWin.Show();
                var exp = new Expander
                {
                    Header = "Otomasyon ve Hassasiyet",
                    Resources = hostWin.Resources,
                    Width = 260,
                    Height = 36,
                    Foreground = new SolidColorBrush(expanderFg)
                };
                var box = new Border { Width = 280, Height = 50, Background = new SolidColorBrush(bgBase), Child = exp };
                box.Measure(new Size(280, 50));
                box.Arrange(new Rect(0, 0, 280, 50));
                box.UpdateLayout();

                var rtb = new RenderTargetBitmap(280, 50, 96, 96, PixelFormats.Pbgra32);
                rtb.Render(box);
                byte[] px = new byte[280 * 50 * 4];
                rtb.CopyPixels(px, 280 * 4, 0);
                int brightTextPixels = 0;
                for (int i = 0; i < px.Length; i += 4)
                {
                    if (px[i] > 140 && px[i + 1] > 140 && px[i + 2] > 140)
                        brightTextPixels++;
                }
                Assert.That(brightTextPixels > 80, string.Format("7.5.6 Expander header actually renders bright legible text pixels ({0} bright px)", brightTextPixels));

                // Check multiple viewport sizes cleanly
                int[][] viewports = new[] { new[] { 820, 640 }, new[] { 1024, 768 }, new[] { 1280, 800 }, new[] { 1440, 900 }, new[] { 1920, 1080 } };
                for (int v = 0; v < viewports.Length; v++)
                {
                    hostWin.Width = viewports[v][0];
                    hostWin.Height = viewports[v][1];
                    hostWin.UpdateLayout();
                    Assert.That(hostWin.IsVisible, string.Format("7.5.6 Viewport {0}x{1} renders cleanly without crash", viewports[v][0], viewports[v][1]));
                }
            }
            finally
            {
                hostWin.ForceClose();
            }
        }

        // 7.5.8 — Motion timing & rapid-skip generation token
        static void RunMotionTransitionTokenTests()
        {
            var token = new CancelableTransitionToken();
            long g1 = token.NextGeneration();
            Assert.That(token.IsValid(g1), "7.5.8 Initial transition generation valid");
            long g2 = token.NextGeneration();
            Assert.That(!token.IsValid(g1) && token.IsValid(g2), "7.5.8 Rapid track skip invalidates prior transition callback");
            Assert.That(AhenkMotion.EffectiveDurationMs(480, false) == 480, "7.5.8 Normal motion keeps nominal album duration");
            Assert.That(AhenkMotion.EffectiveDurationMs(480, true) <= 40, "7.5.8 ReducedMotion collapses transition duration");
        }

        // 7.5.9 — Real mixed 3-monitor fixture (1920x1080@180 + 1080x1920@144 portrait + 1097x617@60, negative coords, DPI)
        static void RunMixedThreeDisplayPanoramaTests()
        {
            var mixed3 = new List<DisplayDescriptor>
            {
                new DisplayDescriptor { DeviceId = "DISPLAY2", FriendlyName = "Main 180Hz", MonitorNumber = 2, IsPrimary = true, IsConnected = true, PhysicalBounds = new Rect(0, 0, 1920, 1080), LogicalBounds = new Rect(0, 0, 1920, 1080), WorkingArea = new Rect(0, 0, 1920, 1040), DpiScale = 1.0, RefreshRateHz = 180 },
                new DisplayDescriptor { DeviceId = "DISPLAY1", FriendlyName = "Vertical 144Hz", MonitorNumber = 1, IsPrimary = false, IsConnected = true, PhysicalBounds = new Rect(-1350, -420, 1350, 2400), LogicalBounds = new Rect(-1080, -336, 1080, 1920), WorkingArea = new Rect(-1080, -336, 1080, 1880), DpiScale = 1.25, RefreshRateHz = 144 },
                new DisplayDescriptor { DeviceId = "DISPLAY3", FriendlyName = "Side Small 60Hz", MonitorNumber = 3, IsPrimary = false, IsConnected = true, PhysicalBounds = new Rect(1920, 220, 1645, 926), LogicalBounds = new Rect(1920, 146, 1097, 617), WorkingArea = new Rect(1920, 146, 1097, 580), DpiScale = 1.50, RefreshRateHz = 60 }
            };

            // A. Full 3 mixed displays (horizontal + vertical + small horizontal with negative coords & 3 DPIs)
            var topoCompact = DisplayTopology.BuildLayout(mixed3, new List<string> { "DISPLAY1", "DISPLAY2", "DISPLAY3" }, "Compact", "Center", 32, "HideBehindBezel", "OuterPerimeter");
            Assert.That(topoCompact.ActiveViewports.Count == 3 && topoCompact.VirtualSceneSize.Width > 3500,
                "7.5.9 Mixed 3-display layout builds valid unified virtual canvas across portrait + two landscape monitors");

            // Inner perimeter masks on middle monitor suppress inner abutting intervals under OuterPerimeter
            var vpMid = topoCompact.ActiveViewports.Find(v => v.Display.DeviceId == "DISPLAY2");
            Assert.That(vpMid != null && !vpMid.EdgeLeft && !vpMid.Right.Contains(0.5) && vpMid.EdgeTop && vpMid.EdgeBottom,
                "7.5.9 Middle display suppresses inner Left and abutting Right center edge glow under OuterPerimeter");

            // B. Subset selection (monitors 1 and 3 only), vertical-only, unplug/replug recovery
            var topo13 = DisplayTopology.BuildLayout(mixed3, new List<string> { "DISPLAY1", "DISPLAY3" }, "Compact", "Center", 0, "Continuous", "OuterPerimeter");
            Assert.That(topo13.ActiveViewports.Count == 2, "7.5.9 Selecting Display 1 + Display 3 keeps Display 2 free");

            var topoVertical = DisplayTopology.BuildLayout(mixed3, new List<string> { "DISPLAY1" }, "Compact", "Center", 0, "Continuous", "OuterPerimeter");
            Assert.That(topoVertical.ActiveViewports.Count == 1 && topoVertical.ActiveViewports[0].ViewportRect.Height > topoVertical.ActiveViewports[0].ViewportRect.Width,
                "7.5.9 Vertical-only portrait monitor preserves portrait aspect ratio");

            // C. Unplugging DISPLAY1 gracefully adapts without crashing or losing saved profile
            var unplugList = new List<DisplayDescriptor> { mixed3[0], mixed3[2] };
            var coord = new MultiDisplayCoordinator();
            var settings = new LightSettings { MultiDisplayMode = "Panorama", PanoramaLayoutMode = "Physical", SelectedDisplayIds = new List<string> { "DISPLAY1", "DISPLAY2", "DISPLAY3" } };
            settings.SaveCurrentDisplayProfile("Üçlü Karma");
            coord.RebuildWithDisplays(unplugList, settings);
            Assert.That(coord.CurrentTopology.ActiveViewports.Count == 2 && settings.SavedDisplayProfiles.Count == 1,
                "7.5.9 Unplugging vertical monitor leaves connected 2 displays clean while preserving saved profile");

            // D. Shared clock & ComputePanoramaLight consistency across all 3 monitors
            var eng = new LightingEngine();
            var ls = eng.Update(new AudioFrame { Energy = 0.7, Bass = 0.75, Mid = 0.6 }, settings, true, 0.016, 2.5, null);
            var panLight = MultiDisplayCoordinator.ComputePanoramaLight(ls, topoCompact.VirtualSceneSize, "MovingGradient", 2.5, false);
            Assert.That(panLight != null && panLight.Spatial.ActivePointCount == ls.Spatial.ActivePointCount,
                "7.5.9 Unified Panorama light state computes consistently across 3 mixed displays");
        }
    }
}
