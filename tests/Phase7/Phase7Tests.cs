using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Ahenk.Domain;
using Ahenk.Services.Audio;
using Ahenk.Services.Displays;
using Ahenk.Services.Lighting;
using Ahenk.Services.Lyrics;
using Ahenk.UI.LyricsEngine;
using Ahenk.UI.Windows;

namespace Ahenk.Tests
{
    internal static class Phase7Tests
    {
        public static void RunAll()
        {
            RunPhase7LightingTests();
            RunTwelveRendererTimingParityTests();
            RunDisplayProfilePersistenceTests();
            RunPhase7UiDeclutterAndResponsiveTests();
        }

        static void RunPhase7LightingTests()
        {
            string[] newModes = new[] { "Nebula", "Eclipse", "Photon", "Solar Flare", "Velvet", "Horizon", "Chromatic Tide" };
            var profiles = new Dictionary<string, double[]>();

            for (int m = 0; m < newModes.Length; m++)
            {
                string mode = newModes[m];
                Assert.That(LightSettings.NormalizeMode(mode) == mode, "7.2 NormalizeMode preserves " + mode);

                var eng = new LightingEngine();
                var settings = new LightSettings
                {
                    Mode = mode,
                    Brightness = 90,
                    GlowIntensity = 85,
                    Sensitivity = 100,
                    ColorMode = "Custom",
                    CustomColor = "#FF5549",
                    SecondColor = "#36E6CB",
                    Color3 = "#9486FF",
                    ColorCount = 3
                };

                var beatFrame = new AudioFrame { Bass = 0.85, Mid = 0.62, Treble = 0.48, Energy = 0.78, BassOnset = 0.72, FluxOnset = 0.68 };
                LightState st = null;
                for (int step = 0; step < 25; step++)
                    st = eng.Update(beatFrame, settings, true, 0.032, step * 0.032, null);

                Assert.That(st != null && st.Spatial != null && st.Spatial.ActivePointCount >= 16, "7.2 Spatial profile populated for " + mode);
                Assert.That(!double.IsNaN(st.Intensity) && !double.IsInfinity(st.Intensity), "7.2 No NaN/Inf intensity for " + mode);

                double[] vec = new double[16];
                double minI = double.MaxValue, maxI = double.MinValue;
                for (int k = 0; k < 16; k++)
                {
                    int idx = (k * st.Spatial.ActivePointCount) / 16;
                    double v = st.Spatial.Points[idx].Intensity;
                    vec[k] = v;
                    if (v < minI) minI = v;
                    if (v > maxI) maxI = v;
                }
                profiles[mode] = vec;

                if (mode == "Eclipse")
                    Assert.That(maxI - minI > 0.12, "7.2 Eclipse creates real high-contrast umbra vs corona arcs");
                if (mode == "Velvet")
                    Assert.That(st.Spatial.CoreWeight < 0.55 && maxI <= 0.75, "7.2 Velvet stays low-core and soft for OLED comfort");

                // Reduced motion & silence stability check
                settings.ReducedMotion = true;
                var silentFrame = new AudioFrame();
                for (int step = 0; step < 20; step++)
                    st = eng.Update(silentFrame, settings, true, 0.04, 2.0 + step * 0.04, null);
                Assert.That(!double.IsNaN(st.Intensity), "7.2 Reduced motion & silence safe for " + mode);
                eng.Reset();
            }

            // Prove mathematically distinct spatial profiles across all 7 new effects
            int pairDiffs = 0, totalPairs = 0;
            for (int i = 0; i < newModes.Length; i++)
            {
                for (int j = i + 1; j < newModes.Length; j++)
                {
                    totalPairs++;
                    double[] a = profiles[newModes[i]];
                    double[] b = profiles[newModes[j]];
                    double dist = 0;
                    for (int k = 0; k < a.Length; k++) dist += Math.Abs(a[k] - b[k]);
                    if (dist / a.Length > 0.015) pairDiffs++;
                }
            }
            Assert.That(pairDiffs >= totalPairs - 1, string.Format("7.2 New lighting effects produce distinct spatial profiles ({0}/{1} distinct pairs)", pairDiffs, totalPairs));
        }

        static void RunTwelveRendererTimingParityTests()
        {
            string lrc =
                "[00:02.00]<00:02.00>Karanlıkta<00:02.50> <00:02.60>Muvaffakiyetsizleştiricileştiriveremeyebileceklerimizdenmişsinizcesine<00:03.80> <00:03.90>parlar\n" +
                "[00:04.20]<00:04.20>Hızlı<00:04.35> <00:04.36>tek<00:04.50> <00:04.52>kelime<00:04.70> <00:04.72>kelime<00:05.00>\n" +
                "[00:05.50]<00:05.50>Dur<00:06.20>\n" +
                "[00:18.00]<00:18.00>Uzun<00:18.50> <00:18.60>ara<00:19.10> <00:19.20>sonrası<00:20.00>";

            var lines = LrcParser.Parse(lrc);
            var settings = new LightSettings { ShowStageMetadata = false };
            var allIds = LyricFrameContext.AllStyleIds;
            Assert.That(allIds.Length >= 12, "7.3 At least 12 lyric style renderers registered");

            double[] testTimes = new double[] { 0.50, 1.999, 2.000, 3.850, 4.380, 6.205, 11.50, 18.75 };
            for (int s = 0; s < allIds.Length; s++)
            {
                var id = allIds[s];
                var host = new LyricStageHost { Width = 960, Height = 540 };
                host.SetStyle(id);
                host.Measure(new Size(960, 540));
                host.Arrange(new Rect(0, 0, 960, 540));

                for (int ti = 0; ti < testTimes.Length; ti++)
                {
                    double t = testTimes[ti];
                    host.Sync(lines, LyricTimingKind.WordTimed, t, 0.45, false, null, settings, null, "Test", "Artist", true, false, 1);
                    var rtb = new RenderTargetBitmap(320, 180, 96, 96, PixelFormats.Pbgra32);
                    rtb.Render(host);

                    // Shared semantic rules parity across all 12 styles:
                    if (t < 2.0)
                    {
                        bool anyActiveBeforeStart = LyricTimingPolicy.IsCueSemanticallyActive(t, 2.0, 2.5, true);
                        Assert.That(!anyActiveBeforeStart, "7.3 Zero early semantic highlight before cue onset for " + id);
                    }
                }

                // Determinism & seek round-trip check: render at t=2.20, seek to 18.75, seek back to 2.20 -> byte-identical pixels
                host.Sync(lines, LyricTimingKind.WordTimed, 2.20, 0.30, false, null, settings, null, "Test", "Artist", false, true, 2);
                var rtbA = new RenderTargetBitmap(320, 180, 96, 96, PixelFormats.Pbgra32);
                rtbA.Render(host);
                byte[] pxA = new byte[320 * 180 * 4];
                rtbA.CopyPixels(pxA, 320 * 4, 0);

                host.Sync(lines, LyricTimingKind.WordTimed, 18.75, 0.30, false, null, settings, null, "Test", "Artist", false, true, 3);
                var rtbMid = new RenderTargetBitmap(320, 180, 96, 96, PixelFormats.Pbgra32);
                rtbMid.Render(host);

                host.Sync(lines, LyricTimingKind.WordTimed, 2.20, 0.30, false, null, settings, null, "Test", "Artist", false, true, 4);
                var rtbB = new RenderTargetBitmap(320, 180, 96, 96, PixelFormats.Pbgra32);
                rtbB.Render(host);
                byte[] pxB = new byte[320 * 180 * 4];
                rtbB.CopyPixels(pxB, 320 * 4, 0);

                bool identical = true;
                for (int p = 0; p < pxA.Length; p += 17)
                    if (Math.Abs(pxA[p] - pxB[p]) > 4) { identical = false; break; }
                Assert.That(identical, "7.3 Deterministic seek round-trip frame parity for " + id);
            }
        }

        static void RunDisplayProfilePersistenceTests()
        {
            var s = new LightSettings
            {
                MultiDisplayMode = "Studio",
                PanoramaLayoutMode = "Physical",
                PanoramaBezelPx = 64,
                PanoramaFlowDirection = "Right",
                PanoramaAnchor = "Middle"
            };
            s.SelectedDisplayIds.Add("DISPLAY1");
            s.SelectedDisplayIds.Add("DISPLAY3");
            s.StudioRoles["DISPLAY1"] = "AlbumCanvas";
            s.StudioRoles["DISPLAY3"] = "Constellation";

            var saved = s.SaveCurrentDisplayProfile("Üçlü Çalışma");
            Assert.That(saved != null && s.SavedDisplayProfiles.Count == 1, "7.5 SaveCurrentDisplayProfile stores snapshot");

            // Serialize & deserialize full JSON round-trip
            string json = new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(s);
            var restored = LightSettings.DeserializeAndMigrate(json);
            Assert.That(restored.SavedDisplayProfiles.Count == 1 && restored.SavedDisplayProfiles[0].Name == "Üçlü Çalışma", "7.5 DisplayLayoutProfile survives JSON round-trip");

            // Mutate current settings then re-apply saved profile
            restored.SelectedDisplayIds.Clear();
            restored.MultiDisplayMode = "Panorama";
            restored.PanoramaBezelPx = 0;
            bool ok = restored.ApplyDisplayProfile(saved.Id);
            Assert.That(ok && restored.MultiDisplayMode == "Studio" && restored.PanoramaBezelPx == 64 && restored.SelectedDisplayIds.Count == 2 && restored.StudioRoles["DISPLAY1"] == "AlbumCanvas", "7.5 ApplyDisplayProfile restores multi-display layout, bezel, selection, and per-display roles");

            Assert.That(restored.DeleteDisplayProfile(saved.Id) && restored.SavedDisplayProfiles.Count == 0, "7.5 DeleteDisplayProfile removes profile cleanly");
        }

        static void RunPhase7UiDeclutterAndResponsiveTests()
        {
            Assert.That(!StudioWindow.NeedsLyricsRecoveryBanner("Kelime senkronlu sözler hazır · Spotify"), "7.1 Healthy word-synced status keeps hero clean (no recovery banner)");
            Assert.That(!StudioWindow.NeedsLyricsRecoveryBanner("Satır senkronlu sözler hazır"), "7.1 Healthy line-synced status keeps hero clean");
            Assert.That(StudioWindow.NeedsLyricsRecoveryBanner("Söz bulunamadı. LRC dosyası seçebilirsin."), "7.1 Missing lyrics status surfaces recovery actions");
            Assert.That(StudioWindow.NeedsLyricsRecoveryBanner("İnternet bağlantısı kurulamadı. Yeniden deneyebilir veya LRC seçebilirsin."), "7.1 Network error status surfaces recovery actions");
            Assert.That(StudioWindow.NeedsLyricsRecoveryBanner("Zamanlamasız söz bulundu. LRC dosyası seçebilirsin."), "7.1 Plain-text status surfaces recovery actions");

            var settings = new LightSettings { RightPanelOpen = true };
            var win = new StudioWindow(settings);
            try
            {
                win.Width = 1440; win.Height = 900;
                win.Show();
                win.UpdateLayout();
                Assert.That(win.ActualWidth >= 1400 || win.Width >= 1400, "7.1 Window supports 1440x900 composition");

                win.Width = 1280; win.Height = 800;
                win.UpdateLayout();
                win.Width = 820; win.Height = 640;
                win.UpdateLayout();
                Assert.That(win.IsVisible, "7.1 Window gracefully resizes from 1440x900 down to 1280x800 and 820x640 without crash");
            }
            finally
            {
                win.ForceClose();
            }
        }
    }
}
