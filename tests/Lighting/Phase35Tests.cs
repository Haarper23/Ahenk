using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Ahenk.Domain;
using Ahenk.Services.Audio;
using Ahenk.Services.Lighting;
using Ahenk.UI.Controls;
using Ahenk.UI.Windows;

namespace Ahenk.Tests
{
    internal static class Phase35Tests
    {
        public static void RunAll()
        {
            TestMultiMonitorAudioDemand();
            TestAutoQualityAndFpsPacing();
            TestCoreContinuityAndResolutions();
            TestStaticCacheInvalidation();
            TestVisualBehaviorsAndDeterminism();
            TestPresetsAndColorStudio();
            TestPerformanceAndLifecycle();
        }

        static void TestMultiMonitorAudioDemand()
        {
            var mon1 = @"\\.\DISPLAY1";
            var mon2 = @"\\.\DISPLAY2";
            var activeKeys = new List<string> { mon1, mon2 };

            // Global Static + Secondary Spectrum -> must require audio
            var s1 = new LightSettings
            {
                Mode = "Static",
                PerMonitorProfilesEnabled = true,
                LyricsAudioReactive = false,
                MonitorProfiles = new List<MonitorLightProfile>
                {
                    new MonitorLightProfile { DeviceKey = mon1, Enabled = true, UseGlobalSettings = true, Mode = "Static" },
                    new MonitorLightProfile { DeviceKey = mon2, Enabled = true, UseGlobalSettings = false, Mode = "Spectrum" }
                }
            };
            Assert.That(AudioDemandEvaluator.Evaluate(s1, true, true, false, false, false, activeKeys),
                "3.5.1 Global Static + Secondary Spectrum requires audio");

            // Global Static + Secondary Bass Pulse -> must require audio
            s1.MonitorProfiles[1].Mode = "Bass Pulse";
            Assert.That(AudioDemandEvaluator.Evaluate(s1, true, true, false, false, false, activeKeys),
                "3.5.1 Global Static + Secondary Bass Pulse requires audio");

            // Global Music Sync + Secondary Static -> requires audio while global visible
            s1.Mode = "Music Sync";
            s1.MonitorProfiles[1].Mode = "Static";
            Assert.That(AudioDemandEvaluator.Evaluate(s1, true, true, false, false, true, activeKeys),
                "3.5.1 Global Music Sync + Secondary Static with preview requires audio");

            // All monitors Static -> must NOT require audio
            s1.Mode = "Static";
            s1.MonitorProfiles[1].Mode = "Static";
            Assert.That(!AudioDemandEvaluator.Evaluate(s1, true, true, false, false, true, activeKeys),
                "3.5.1 All monitors Static stops audio demand");

            // Runtime profile switch Static -> Aurora restores demand immediately
            s1.MonitorProfiles[1].Mode = "Aurora";
            Assert.That(AudioDemandEvaluator.Evaluate(s1, true, true, false, false, false, activeKeys),
                "3.5.1 Runtime monitor profile switch to Aurora enables audio demand");

            // Disabled secondary monitor -> does not demand audio
            s1.MonitorProfiles[1].Enabled = false;
            Assert.That(!AudioDemandEvaluator.Evaluate(s1, true, true, false, false, false, activeKeys),
                "3.5.1 Disabled secondary monitor does not demand audio");

            // Lyrics only (lights off, theater open) -> still demands audio
            s1.LyricsAudioReactive = true;
            Assert.That(AudioDemandEvaluator.Evaluate(s1, true, false, true, false, false, activeKeys),
                "3.5.1 Lyrics-only theater demands audio even when lights disabled");

            // Global brightness = 0 must NOT kill demand if active mode is reactive
            s1.Mode = "Spectrum";
            s1.Brightness = 0;
            s1.PerMonitorProfilesEnabled = false;
            Assert.That(AudioDemandEvaluator.Evaluate(s1, true, true, false, false, true, activeKeys),
                "3.5.1 Audio demand is independent of global brightness=0");

            // Global Ambient non-reactive -> no demand when lights active
            s1.Mode = "Ambient";
            s1.AmbientAudioReactive = false;
            s1.LyricsAudioReactive = false;
            Assert.That(!AudioDemandEvaluator.Evaluate(s1, true, true, false, false, true, activeKeys),
                "3.5.1 Ambient with AmbientAudioReactive=false suppresses demand");
        }

        static void TestAutoQualityAndFpsPacing()
        {
            Assert.Near(AdaptiveQualityController.TargetBudgetMs(30), 33.333, 0.05, "3.5.2 30 FPS budget");
            Assert.Near(AdaptiveQualityController.TargetBudgetMs(60), 16.667, 0.05, "3.5.2 60 FPS budget");
            Assert.Near(AdaptiveQualityController.TargetBudgetMs(90), 11.111, 0.05, "3.5.2 90 FPS budget");
            Assert.Near(AdaptiveQualityController.TargetBudgetMs(120), 8.333, 0.05, "3.5.2 120 FPS budget");
            Assert.Near(AdaptiveQualityController.TargetBudgetMs(144), 6.944, 0.05, "3.5.2 144 FPS budget");

            // 144 Hz monitor scheduling for 60 FPS target must NOT collapse to 48 FPS
            var pacer = new AdaptiveQualityController();
            int renderedOn144Hz = 0;
            double vblank144 = 1000.0 / 144.0;
            for (int i = 0; i < 144; i++)
            {
                if (pacer.ShouldRenderFrame(vblank144, 60))
                    renderedOn144Hz++;
            }
            Assert.That(renderedOn144Hz >= 56 && renderedOn144Hz <= 62,
                string.Format("3.5.2 144Hz->60FPS accumulated pacing avoids 48FPS collapse (rendered={0})", renderedOn144Hz));

            // Manual quality must never be overridden even under severe frame time
            var manual = new AdaptiveQualityController();
            manual.Reset("High");
            string manualTier = "High";
            for (int i = 0; i < 100; i++)
                manualTier = manual.RecordFrame(35.0, 35.0, 60, "High");
            Assert.That(manualTier == "High", "3.5.2 Manual High tier is never overridden");

            // Auto 30 FPS with 12ms CPU cost (well within 33.33ms budget) must NOT downgrade!
            var ctrl = new AdaptiveQualityController();
            ctrl.Reset("High");
            string tier30 = "High";
            for (int i = 0; i < 80; i++)
                tier30 = ctrl.RecordFrame(12.0, 33.33, 30, "Auto");
            Assert.That(tier30 == "High", "3.5.2 30 FPS interval (33.33ms) with 12ms CPU cost stays High");

            // Single spike must NOT downgrade
            string afterSpike = ctrl.RecordFrame(45.0, 45.0, 60, "Auto");
            Assert.That(afterSpike == "High", "3.5.2 Single frame spike does not downgrade Auto quality");

            // Sustained degradation steps High -> Balanced -> Eco
            var downCtrl = new AdaptiveQualityController();
            downCtrl.Reset("High");
            string t = "High";
            for (int i = 0; i < 220; i++)
                t = downCtrl.RecordFrame(16.0, 18.0, 60, "Auto");
            Assert.That(t == "Eco", "3.5.2 Sustained overload steps down High -> Balanced -> Eco (actual=" + t + ")");

            // Sustained headroom recovers Eco -> Balanced -> High
            for (int i = 0; i < 450; i++)
                t = downCtrl.RecordFrame(3.0, 16.6, 60, "Auto");
            Assert.That(t == "High", "3.5.2 Sustained low CPU cost recovers Eco -> Balanced -> High (actual=" + t + ")");
        }

        static void TestCoreContinuityAndResolutions()
        {
            var eng = new LightingEngine();
            var s = new LightSettings
            {
                Mode = "Static",
                Brightness = 95,
                Thickness = 3.0,
                Width = 38,
                GlowIntensity = 85,
                Softness = 70,
                CornerRadius = 18,
                QualityTier = "High",
                ColorMode = "Custom",
                ColorCount = 3,
                CustomColor = "#20F0B8",
                SecondColor = "#6F78FF",
                Color3 = "#FF5EA2"
            };
            LightState st = null;
            for (int i = 0; i < 15; i++) st = eng.Update(new AudioFrame(), s, true, 0.05, i * 0.05);

            var bmp = RenderRimOffscreen(s, st, 960, 540, 1.0);
            int stride = bmp.PixelWidth * 4;
            byte[] buf = new byte[bmp.PixelHeight * stride];
            bmp.CopyPixels(buf, stride, 0);

            // Inspect top core strip (y=1, x=60..900) for adjacent jump, flat steps, and alpha gaps
            int maxChannelJump = 0;
            int flatRun = 0, maxFlatRun = 0;
            int holes = 0;
            byte prevR = 0, prevG = 0, prevB = 0;
            for (int x = 60; x < 900; x++)
            {
                int off = (1 * bmp.PixelWidth + x) * 4;
                byte b = buf[off], g = buf[off + 1], r = buf[off + 2];
                if (r + g + b < 25) holes++;
                if (x > 60)
                {
                    int jump = Math.Max(Math.Abs(r - prevR), Math.Max(Math.Abs(g - prevG), Math.Abs(b - prevB)));
                    if (jump > maxChannelJump) maxChannelJump = jump;
                    if (r == prevR && g == prevG && b == prevB) flatRun++;
                    else { if (flatRun > maxFlatRun) maxFlatRun = flatRun; flatRun = 0; }
                }
                prevR = r; prevG = g; prevB = b;
            }
            Assert.That(holes == 0, "3.5.3 Straight top core has zero alpha/luminance gaps (holes=" + holes + ")");
            Assert.That(maxChannelJump <= 8, "3.5.3 Core smooth gradient max adjacent channel jump <= 8 (actual=" + maxChannelJump + ")");
            Assert.That(maxFlatRun < 60, "3.5.3 Core has no long segmented flat-color blocks (maxRun=" + maxFlatRun + ")");

            // Corner continuity check (top-left arc pixel delta)
            int maxCornerJump = 0;
            for (int y = 0; y < 22; y++)
            {
                for (int x = 0; x < 22; x++)
                {
                    int off = (y * bmp.PixelWidth + x) * 4;
                    int luma = buf[off + 2] + buf[off + 1] + buf[off];
                    if (x > 0)
                    {
                        int lPrev = buf[off - 2] + buf[off - 3] + buf[off - 4];
                        int d = Math.Abs(luma - lPrev);
                        if (d > maxCornerJump) maxCornerJump = d;
                    }
                }
            }
            Assert.That(maxCornerJump < 520, "3.5.3 Rounded corner core has no extreme bright vertex spikes (maxJump=" + maxCornerJump + ")");

            // High DPI + 1080p + 1440p + 4K + Ultrawide resolutions
            var bmpHiDpi = RenderRimOffscreen(s, st, 960, 540, 2.0);
            Assert.That(MeanEdgeLuminance(bmpHiDpi, 0) > 40.0, "3.5.3 High DPI 2.0x core renders brightly");

            int[,] resList = new[,] { { 1920, 1080 }, { 2560, 1440 }, { 3840, 2160 }, { 2560, 1080 } };
            for (int i = 0; i < 4; i++)
            {
                int rw = resList[i, 0], rh = resList[i, 1];
                var rBmp = RenderRimOffscreen(s, st, rw, rh, 1.0);
                double topL = MeanEdgeLuminance(rBmp, 0);
                Assert.That(topL > 35.0, string.Format("3.5.3 Core renders cleanly at {0}x{1} (topLuma={2:F1})", rw, rh, topL));
            }
        }

        static void TestStaticCacheInvalidation()
        {
            var eng = new LightingEngine();
            var s = new LightSettings
            {
                Mode = "Static",
                Brightness = 85,
                Thickness = 3.0,
                Width = 36,
                TransitionDurationMs = 200,
                ColorMode = "Custom",
                ColorCount = 5,
                CustomColor = "#3CF29D",
                SecondColor = "#3B82F6",
                Color3 = "#A855F7",
                Color4 = "#F43F5E",
                Color5 = "#F59E0B",
                QualityTier = "Balanced"
            };

            var root = new Grid { Width = 320, Height = 180, Background = Brushes.Black };
            var rim = new Rim { Width = 320, Height = 180 };
            root.Children.Add(rim);
            root.Measure(new Size(320, 180));
            root.Arrange(new Rect(0, 0, 320, 180));

            Action<LightSettings> renderSettled = cfg =>
            {
                LightState st = null;
                for (int i = 0; i < 35; i++) st = eng.Update(new AudioFrame(), cfg, true, 0.05, i * 0.05);
                rim.ApplyState(st);
                root.UpdateLayout();
                var rtb = new RenderTargetBitmap(320, 180, 96, 96, PixelFormats.Pbgra32);
                rtb.Render(root);
            };

            renderSettled(s);
            int p0 = rim.RenderPassCount;
            // Calling settled identical state 3 more times must produce 0 extra renders
            renderSettled(s);
            renderSettled(s);
            renderSettled(s);
            Assert.That(rim.RenderPassCount == p0, "3.5.7 Settled Static executes zero redundant renders (" + p0 + "==" + rim.RenderPassCount + ")");

            // Mutate Color 3
            s.Color3 = "#00FFAA"; renderSettled(s);
            Assert.That(rim.RenderPassCount > p0, "3.5.7 Changing Color3 invalidates Static cache"); p0 = rim.RenderPassCount;

            // Mutate Color 4
            s.Color4 = "#11CCFF"; renderSettled(s);
            Assert.That(rim.RenderPassCount > p0, "3.5.7 Changing Color4 invalidates Static cache"); p0 = rim.RenderPassCount;

            // Mutate Color 5
            s.Color5 = "#FF2266"; renderSettled(s);
            Assert.That(rim.RenderPassCount > p0, "3.5.7 Changing Color5 invalidates Static cache"); p0 = rim.RenderPassCount;

            // ColorCount, GradientDirection, ColorWeight, ColorPosition, ColorTemperature, Brightness, EdgeMask, DPI
            s.ColorCount = 3; renderSettled(s); Assert.That(rim.RenderPassCount > p0, "3.5.7 ColorCount invalidates"); p0 = rim.RenderPassCount;
            s.GradientDirection = 135; renderSettled(s); Assert.That(rim.RenderPassCount > p0, "3.5.7 GradientDirection invalidates"); p0 = rim.RenderPassCount;
            s.Color2Weight = 35; renderSettled(s); Assert.That(rim.RenderPassCount > p0, "3.5.7 ColorWeight invalidates"); p0 = rim.RenderPassCount;
            s.CustomStopPositions = true; s.Color2Position = 70; renderSettled(s); Assert.That(rim.RenderPassCount > p0, "3.5.7 CustomStopPositions invalidates"); p0 = rim.RenderPassCount;
            s.ColorTemperature = 65; renderSettled(s); Assert.That(rim.RenderPassCount > p0, "3.5.7 ColorTemperature invalidates"); p0 = rim.RenderPassCount;
            s.Brightness = 42; renderSettled(s); Assert.That(rim.RenderPassCount > p0, "3.5.7 Brightness invalidates"); p0 = rim.RenderPassCount;
            s.EdgeTopEnabled = false; renderSettled(s); Assert.That(rim.RenderPassCount > p0, "3.5.7 EdgeTopEnabled invalidates"); p0 = rim.RenderPassCount;
            rim.SetDpiScaleForTest(1.75); renderSettled(s); Assert.That(rim.RenderPassCount > p0, "3.5.7 DPI change invalidates");
        }

        static void TestVisualBehaviorsAndDeterminism()
        {
            var rich = MakeAudio(0.75, 0.58, 0.62, 0.85, 0.70);

            // 1. Aurora temporal variation across t=0..3s via rendered pixels
            var aurEng = new LightingEngine();
            var aurSet = MakeModeSettings("Aurora");
            var aurFrames = new BitmapSource[4];
            for (int t = 0; t < 4; t++)
            {
                LightState st = null;
                int steps = t == 0 ? 1 : 20;
                for (int k = 0; k < steps; k++)
                    st = aurEng.Update(rich, aurSet, true, 0.05, t + k * 0.05);
                aurFrames[t] = RenderRimOffscreen(aurSet, st, 320, 180, 1.0);
            }
            double delta01 = MeanAbsPixelDiff(aurFrames[0], aurFrames[1]);
            double delta12 = MeanAbsPixelDiff(aurFrames[1], aurFrames[2]);
            double delta23 = MeanAbsPixelDiff(aurFrames[2], aurFrames[3]);
            Assert.That(delta01 > 2.0 && delta12 > 1.5 && delta23 > 1.5,
                string.Format("3.5.6 Aurora temporal pixel delta across t=0..3s ({0:F2}, {1:F2}, {2:F2})", delta01, delta12, delta23));

            // 2. Bass Pulse outward wavefront propagation from BottomCenter
            var bpEng = new LightingEngine();
            var bpSet = MakeModeSettings("Bass Pulse");
            bpSet.BassOrigin = "BottomCenter";
            bpSet.TransitionDurationMs = 200;
            var hitAudio = MakeAudio(0.98, 0.25, 0.15, 1.0, 0.3);
            var lowAudio = MakeAudio(0.15, 0.15, 0.10, 0.0, 0.0);
            LightState bpEarly = null, bpLater = null;
            for (int i = 0; i < 3; i++) bpEarly = bpEng.Update(hitAudio, bpSet, true, 0.02, i * 0.02);
            for (int i = 0; i < 16; i++) bpLater = bpEng.Update(lowAudio, bpSet, true, 0.02, 0.06 + i * 0.02);
            var bmpBpEarly = RenderRimOffscreen(bpSet, bpEarly, 320, 180, 1.0);
            var bmpBpLater = RenderRimOffscreen(bpSet, bpLater, 320, 180, 1.0);
            double earlyBot = MeanEdgeLuminance(bmpBpEarly, 1);
            double laterSide = (MeanEdgeLuminance(bmpBpLater, 2) + MeanEdgeLuminance(bmpBpLater, 3)) * 0.5;
            Assert.That(earlyBot > laterSide * 0.45 && MeanEdgeLuminance(bmpBpEarly, 0) < earlyBot * 0.65,
                string.Format("3.5.6 Bass Pulse originates bottom (bot={0:F1}, top={1:F1}) and propagates outward (side={2:F1})",
                    earlyBot, MeanEdgeLuminance(bmpBpEarly, 0), laterSide));

            // 3. Spectrum Regional Response (Bass-only -> Bottom >> Top; Treble-only -> Top >> Bottom)
            var specBassAudio = new AudioFrame { HasSpectrum = true, Bass = 0.95, Energy = 0.45 };
            for (int b = 0; b <= 2; b++) specBassAudio.Bands[b] = 0.95;
            var specTrebleAudio = new AudioFrame { HasSpectrum = true, Treble = 0.95, Energy = 0.45 };
            for (int b = 13; b < 16; b++) specTrebleAudio.Bands[b] = 0.95;

            var spSet = MakeModeSettings("Spectrum");
            var spBassEng = new LightingEngine();
            LightState spBassSt = null;
            for (int i = 0; i < 25; i++) spBassSt = spBassEng.Update(specBassAudio, spSet, true, 0.03, i * 0.03);
            var bmpSpBass = RenderRimOffscreen(spSet, spBassSt, 320, 180, 1.0);
            double spBassBot = MeanEdgeLuminance(bmpSpBass, 1);
            double spBassTop = MeanEdgeLuminance(bmpSpBass, 0);
            Assert.That(spBassBot > spBassTop * 3.0,
                string.Format("3.5.6 Spectrum Bass-only lights bottom >> top ({0:F1} vs {1:F1})", spBassBot, spBassTop));

            var spTrebEng = new LightingEngine();
            LightState spTrebSt = null;
            for (int i = 0; i < 25; i++) spTrebSt = spTrebEng.Update(specTrebleAudio, spSet, true, 0.03, i * 0.03);
            var bmpSpTreb = RenderRimOffscreen(spSet, spTrebSt, 320, 180, 1.0);
            const double bgLuma = 11.15; // #0A0B10 background luminance
            double spTrebTop = Math.Max(0, MeanEdgeLuminance(bmpSpTreb, 0) - bgLuma);
            double spTrebBot = Math.Max(0.1, MeanEdgeLuminance(bmpSpTreb, 1) - bgLuma);
            Assert.That(spTrebTop > spTrebBot * 4.0,
                string.Format("3.5.6 Spectrum Treble-only lights top >> bottom (net {0:F1} vs {1:F1})", spTrebTop, spTrebBot));

            // 4. Cinematic regional dark-vs-bright contrast (not uniform border)
            var cinEng = new LightingEngine();
            var cinSet = MakeModeSettings("Cinematic");
            LightState cinSt = null;
            for (int i = 0; i < 35; i++) cinSt = cinEng.Update(rich, cinSet, true, 0.04, i * 0.04);
            double cinMin = 10, cinMax = 0;
            for (int i = 0; i < cinSt.Spatial.ActivePointCount; i++)
            {
                if (cinSt.Spatial.Points[i].Intensity < cinMin) cinMin = cinSt.Spatial.Points[i].Intensity;
                if (cinSt.Spatial.Points[i].Intensity > cinMax) cinMax = cinSt.Spatial.Points[i].Intensity;
            }
            Assert.That(cinMax >= cinMin * 2.5, string.Format("3.5.6 Cinematic strong bright-vs-dark regional contrast ({0:F2} vs {1:F2})", cinMax, cinMin));

            // 5. Breathing inhale -> crest -> longer exhale (snapshot scalars because LightState is reused by engine)
            var brEng = new LightingEngine();
            var brSet = MakeModeSettings("Breathing");
            brSet.BreathingCycleSec = 6.0;
            double glowInhale = 0, glowCrest = 0, glowExhale = 0, intCrest = 0, intExhale = 0;
            for (int k = 0; k < 18; k++) glowInhale = brEng.Update(lowAudio, brSet, true, 0.05, k * 0.05).GlowFactor;
            for (int k = 0; k < 34; k++)
            {
                var st = brEng.Update(lowAudio, brSet, true, 0.05, 0.90 + k * 0.05);
                glowCrest = st.GlowFactor;
                intCrest = st.Intensity;
            }
            for (int k = 0; k < 56; k++)
            {
                var st = brEng.Update(lowAudio, brSet, true, 0.05, 2.60 + k * 0.05);
                glowExhale = st.GlowFactor;
                intExhale = st.Intensity;
            }
            Assert.That(glowCrest > glowInhale && glowCrest > glowExhale && intCrest > intExhale,
                string.Format("3.5.6 Breathing crest exceeds inhale & late exhale (inhale={0:F2}, crest={1:F2}, exhale={2:F2})",
                    glowInhale, glowCrest, glowExhale));

            // 6. FPS independence (30 FPS vs 120 FPS over 1.0s reaches consistent phase/level)
            var fps30 = new LightingEngine();
            var fps120 = new LightingEngine();
            var lfSet = MakeModeSettings("Liquid Flow");
            LightState s30 = null, s120 = null;
            for (int i = 0; i < 30; i++) s30 = fps30.Update(rich, lfSet, true, 1.0 / 30.0, (i + 1) / 30.0);
            for (int i = 0; i < 120; i++) s120 = fps120.Update(rich, lfSet, true, 1.0 / 120.0, (i + 1) / 120.0);
            Assert.Near(s30.Intensity, s120.Intensity, 0.06, "3.5.6 Liquid Flow 30 FPS vs 120 FPS consistency");

            // 7. Reduced motion & Music Sync silence decay
            var rmSet = MakeModeSettings("Music Sync");
            rmSet.ReducedMotion = true;
            var msEng = new LightingEngine();
            for (int i = 0; i < 10; i++) msEng.Update(hitAudio, rmSet, true, 0.05, i * 0.05);
            LightState dec = null;
            for (int i = 0; i < 30; i++) dec = msEng.Update(new AudioFrame { HasSpectrum = true }, rmSet, true, 0.05, 0.5 + i * 0.05);
            Assert.That(dec.Intensity < 0.25, "3.5.6 Music Sync decays cleanly in silence (" + dec.Intensity.ToString("F2") + ")");
        }

        static void TestPresetsAndColorStudio()
        {
            string tmpDir = Path.Combine(Path.GetTempPath(), "AhenkP35PresetTest_" + Guid.NewGuid().ToString("N"));
            try
            {
                var store = new PresetStore(tmpDir);
                var neon = store.FindById("neon-pulse");
                var focus = store.FindById("focus");
                var thumbNeon = PresetGalleryControl.RenderPresetThumbnail(neon, 134, 64);
                var thumbFocus = PresetGalleryControl.RenderPresetThumbnail(focus, 134, 64);
                Assert.That(thumbNeon.PixelWidth == 134 && thumbFocus.PixelWidth == 134, "3.5.9 Preset thumbnails render at expected size");
                Assert.That(MeanEdgeLuminance(thumbNeon, 1) > MeanEdgeLuminance(thumbFocus, 1) * 1.4,
                    "3.5.9 Real thumbnail luminance reflects Neon Pulse vs dim Focus");

                // Favorite persistence + Duplicate + Rename + Export/Import + Undo
                Assert.That(store.ToggleFavorite("cinema"), "3.5.9 Favorite toggle sets true");
                var storeReloaded = new PresetStore(tmpDir);
                Assert.That(storeReloaded.FindById("cinema").IsFavorite, "3.5.9 Favorite persists across reload");

                var dup = store.Duplicate("sunset", "Sunset Copy");
                Assert.That(dup != null && !dup.IsBuiltIn, "3.5.9 Duplicate creates user preset");
                Assert.That(store.Rename(dup.Id, "Sunset Custom"), "3.5.9 Rename updates user preset");
                string expJson = PresetStore.ExportJson(store.FindById(dup.Id));
                LightingPreset imp;
                string err;
                Assert.That(store.TryImportJson(expJson, out imp, out err) && imp.Name == "Sunset Custom", "3.5.9 Export/Import roundtrip");

                // Pre-3.5 migration preserves defaults
                var migrated = LightSettings.DeserializeAndMigrate("{\"Mode\":\"Aurora\",\"FpsLimit\":144}");
                Assert.That(migrated.CoreIntensity == 100 && migrated.InnerGlow == 100 && migrated.Diffusion == 100 && migrated.FpsLimit == 144,
                    "3.5.9 LightSettings migration defaults optical layers and preserves 144 FPS");

                // HSV wheel roundtrip conversion
                Color cIn = Color.FromRgb(84, 212, 178);
                double h, s, v;
                ColorScience.RgbToHsv(cIn, out h, out s, out v);
                Color cOut = ColorScience.HsvToRgb(h, s, v);
                Assert.That(Math.Abs(cIn.R - cOut.R) <= 2 && Math.Abs(cIn.G - cOut.G) <= 2 && Math.Abs(cIn.B - cOut.B) <= 2,
                    "3.5.8 ColorScience RgbToHsv / HsvToRgb roundtrip accuracy");
            }
            finally
            {
                if (Directory.Exists(tmpDir)) Directory.Delete(tmpDir, true);
            }
        }

        static void TestPerformanceAndLifecycle()
        {
            // Benchmark 120 frames @1280x720 Spectrum Balanced (software RenderTargetBitmap)
            var eng = new LightingEngine();
            var s = MakeModeSettings("Spectrum");
            var af = MakeAudio(0.75, 0.58, 0.55, 0.65, 0.50);

            foreach (string tier in new[] { "Eco", "Balanced", "High" })
            {
                s.QualityTier = tier;
                var root = new Grid { Width = 1280, Height = 720, Background = Brushes.Black };
                var rim = new Rim { Width = 1280, Height = 720 };
                root.Children.Add(rim);
                root.Measure(new Size(1280, 720));
                root.Arrange(new Rect(0, 0, 1280, 720));
                rim.Shape(s.Thickness, s.Width);
                rim.SetQualityTier(tier);

                // Warmup + reusable RenderTargetBitmap so benchmark measures Rim + LightingEngine allocations cleanly
                var rtb = new RenderTargetBitmap(1280, 720, 96, 96, PixelFormats.Pbgra32);
                for (int i = 0; i < 8; i++)
                {
                    rim.ApplyState(eng.Update(af, s, true, 0.016, i * 0.016));
                    rtb.Render(root);
                }

                GC.Collect();
                GC.WaitForPendingFinalizers();
                GC.Collect();
                int g0Before = GC.CollectionCount(0), g1Before = GC.CollectionCount(1), g2Before = GC.CollectionCount(2);

                double[] times = new double[120];
                var sw = new Stopwatch();
                for (int f = 0; f < 120; f++)
                {
                    sw.Restart();
                    rim.ApplyState(eng.Update(af, s, true, 0.016, 0.5 + f * 0.016));
                    rtb.Render(root);
                    sw.Stop();
                    times[f] = sw.Elapsed.TotalMilliseconds;
                }
                int g0 = GC.CollectionCount(0) - g0Before;
                int g1 = GC.CollectionCount(1) - g1Before;
                int g2 = GC.CollectionCount(2) - g2Before;

                Array.Sort(times);
                double sum = 0;
                for (int i = 0; i < 120; i++) sum += times[i];
                double avg = sum / 120.0;
                double p95 = times[113];
                Console.WriteLine(string.Format("  RIM_P35_{0}_720P: avg={1:F2} ms, p95={2:F2} ms, GC={3}/{4}/{5}",
                    tier.ToUpperInvariant(), avg, p95, g0, g1, g2));

                Assert.That(g1 == 0 && g2 == 0, string.Format("3.5.11 Rim {0} 120 frames has zero Gen1/Gen2 GC", tier));
                if (tier == "Balanced")
                    Assert.That(avg < 16.67, string.Format("3.5.11 Rim Spectrum Balanced @720p software avg < 16.67 ms (actual={0:F2})", avg));
            }

            // Hidden window preview skips expensive updates
            var win = new StudioWindow(new LightSettings());
            try
            {
                Assert.That(!win.IsVisible && !win.IsLyricsPreviewVisible, "3.5.11 Hidden StudioWindow disables preview activity");
            }
            finally
            {
                win.ForceClose();
            }

            // 500-frame steady state memory stability
            long memBefore = GC.GetTotalMemory(true);
            for (int i = 0; i < 500; i++)
                eng.Update(af, s, true, 0.016, i * 0.016);
            long memAfter = GC.GetTotalMemory(false);
            long deltaKb = (memAfter - memBefore) / 1024;
            Assert.That(deltaKb < 2048, "3.5.11 500 lighting frames memory growth bounded (delta=" + deltaKb + " KB)");
        }

        static LightSettings MakeModeSettings(string mode)
        {
            return new LightSettings
            {
                Mode = mode,
                Brightness = 88,
                Thickness = 2.6,
                Width = 42,
                GlowIntensity = 90,
                Softness = 68,
                AmbientBleed = 24,
                CornerRadius = 18,
                QualityTier = "Balanced",
                ColorMode = "Custom",
                ColorCount = 3,
                CustomColor = "#3EF0C2",
                SecondColor = "#9D7BFF",
                Color3 = "#FF6FA8"
            };
        }

        static AudioFrame MakeAudio(double bass, double mid, double treble, double bassOnset, double fluxOnset)
        {
            var f = new AudioFrame
            {
                HasSpectrum = true,
                Bass = bass,
                Mid = mid,
                Treble = treble,
                Energy = bass * 0.44 + mid * 0.36 + treble * 0.20,
                BassOnset = bassOnset,
                FluxOnset = fluxOnset,
                IsOnset = bassOnset > 0.6,
                EstimatedBpm = 122,
                BpmConfidence = 0.9,
                BeatPhase = 0.04,
                BeatStrength = 0.85,
                IsBeatLocked = true
            };
            for (int i = 0; i < 16; i++)
                f.Bands[i] = i < 5 ? bass : (i < 11 ? mid : treble);
            return f;
        }

        static BitmapSource RenderRimOffscreen(LightSettings s, LightState st, int w, int h, double dpiScale)
        {
            var root = new Grid { Width = w, Height = h, Background = new SolidColorBrush(Color.FromRgb(10, 11, 16)) };
            var rim = new Rim { Width = w, Height = h };
            rim.SetDpiScaleForTest(dpiScale);
            root.Children.Add(rim);
            root.Measure(new Size(w, h));
            root.Arrange(new Rect(0, 0, w, h));
            rim.Shape(s.Thickness, s.Width);
            rim.SetQualityTier(s.QualityTier);
            rim.ApplyState(st);
            root.UpdateLayout();

            var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(root);
            rtb.Freeze();
            return rtb;
        }

        // edgeIdx: 0=Top, 1=Bottom, 2=Left, 3=Right
        static double MeanEdgeLuminance(BitmapSource bmp, int edgeIdx)
        {
            int w = bmp.PixelWidth, h = bmp.PixelHeight;
            int stride = w * 4;
            byte[] buf = new byte[h * stride];
            bmp.CopyPixels(buf, stride, 0);

            int x0 = 0, x1 = w, y0 = 0, y1 = h;
            int band = Math.Max(4, Math.Min(16, Math.Min(w, h) / 6));
            if (edgeIdx == 0) { y0 = 0; y1 = band; x0 = band; x1 = w - band; }
            else if (edgeIdx == 1) { y0 = h - band; y1 = h; x0 = band; x1 = w - band; }
            else if (edgeIdx == 2) { x0 = 0; x1 = band; y0 = band; y1 = h - band; }
            else { x0 = w - band; x1 = w; y0 = band; y1 = h - band; }

            double sum = 0;
            int cnt = 0;
            for (int y = y0; y < y1; y++)
            {
                for (int x = x0; x < x1; x++)
                {
                    int off = (y * w + x) * 4;
                    sum += 0.2126 * buf[off + 2] + 0.7152 * buf[off + 1] + 0.0722 * buf[off];
                    cnt++;
                }
            }
            return cnt > 0 ? sum / cnt : 0;
        }

        static double MeanAbsPixelDiff(BitmapSource a, BitmapSource b)
        {
            int w = Math.Min(a.PixelWidth, b.PixelWidth), h = Math.Min(a.PixelHeight, b.PixelHeight);
            int strideA = a.PixelWidth * 4, strideB = b.PixelWidth * 4;
            byte[] bufA = new byte[a.PixelHeight * strideA];
            byte[] bufB = new byte[b.PixelHeight * strideB];
            a.CopyPixels(bufA, strideA, 0);
            b.CopyPixels(bufB, strideB, 0);

            double sum = 0;
            int cnt = 0;
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    int oa = (y * a.PixelWidth + x) * 4;
                    int ob = (y * b.PixelWidth + x) * 4;
                    sum += Math.Abs(bufA[oa] - bufB[ob]) + Math.Abs(bufA[oa + 1] - bufB[ob + 1]) + Math.Abs(bufA[oa + 2] - bufB[ob + 2]);
                    cnt++;
                }
            }
            return cnt > 0 ? sum / (cnt * 3.0) : 0;
        }
    }
}
