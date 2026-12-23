using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Ahenk.App;
using Ahenk.Domain;
using Ahenk.Services.Displays;
using Ahenk.Services.Lighting;
using Ahenk.UI.Controls;
using Ahenk.UI.LyricsEngine;
using Ahenk.UI.LyricsEngine.CodeFlow;
using Ahenk.UI.Motion;
using Ahenk.UI.Theme;
using Ahenk.UI.Windows;
using Line = Ahenk.Domain.Line;

namespace Ahenk.Tests
{
    internal static class Phase981Tests
    {
        public static void RunAll()
        {
            TestVersionAndTokens981();
            TestThemeSnapshotCompletenessAndNoLeak();
            TestTrayColorModePreservation();
            TestTrayMonitorSelectionAccuracy();
            TestCodeFlowExactWordAndLargeListCacheInvalidation();
            TestProductionMultiMonitorRoleMatrix();
            TestColorScienceAndGradientNormalization();
            TestGifDurationAccuracy();
            TestUiLifecycleStress();
        }

        static void TestVersionAndTokens981()
        {
            Assert.That(AppVersionInfo.Version == TestVersionExpectations.CurrentProductVersion, "P981.Version: AppVersionInfo is 10.1.0-preview.2");
            Assert.That(AhenkMotion.HoverMs == 110 && AhenkMotion.ButtonPressMs == 80 && AhenkMotion.ToggleMs == 160,
                "P981.Motion: Micro timings match 110/80/160ms");
            Assert.That(AhenkMotion.PanelMs == 220 && AhenkMotion.PageMs == 240 && AhenkMotion.ThemeMs == 450 && AhenkMotion.AlbumMs == 550 && AhenkMotion.AtmosphereMs == 800,
                "P981.Motion: Transition timings match 220/240/450/550/800ms");
        }

        static void TestThemeSnapshotCompletenessAndNoLeak()
        {
            string tmp = Path.Combine(Path.GetTempPath(), "ahenk_p981_scenes_" + Guid.NewGuid().ToString("N") + ".json");
            try
            {
                var store = new SceneStore(tmp);

                // Round-trip across 1, 2, 3, 4, 5 colors
                for (int cc = 1; cc <= 5; cc++)
                {
                    var s = new LightSettings
                    {
                        ColorCount = cc,
                        TwoColors = cc >= 2,
                        ColorMode = "Custom",
                        Album = false,
                        CustomColor = "#112233",
                        SecondColor = "#445566",
                        Color3 = "#778899",
                        Color4 = "#AABBCC",
                        Color5 = "#DDEEFF",
                        Color1Weight = 62,
                        Color2Weight = 38,
                        Color1Brightness = 88,
                        Color2Brightness = 74,
                        Brightness = 67,
                        Thickness = 5,
                        GlowIntensity = 91,
                        MotionIntensity = 83,
                        Sensitivity = 112,
                        GlobalLyricOffsetMs = 310,
                        SelectedDisplayIds = new List<string> { "M1", "M2" },
                        Display = "M2"
                    };
                    store.CapturePreThemeSnapshot(s);
                    SceneStore.ApplyScene(store.FindById("theme-developer"), s, null);
                    Assert.That(s.ColorCount == 3, "P981.Theme: Developer sets ColorCount=3 (from " + cc + ")");
                    bool ok = store.RestorePreviousTheme(s, null);
                    Assert.That(ok && s.ColorCount == cc, "P981.Theme: Restore recovers exact ColorCount=" + cc);
                    Assert.That(s.CustomColor == "#112233" && s.SecondColor == "#445566" && s.Color3 == "#778899" && s.Color4 == "#AABBCC" && s.Color5 == "#DDEEFF",
                        "P981.Theme: Restore recovers all Color1..Color5 for cc=" + cc);
                    Assert.Near(s.Color1Weight, 62, 0.01, "P981.Theme: Restore recovers Color1Weight for cc=" + cc);
                    Assert.Near(s.Brightness, 67, 0.01, "P981.Theme: Restore recovers Brightness for cc=" + cc);
                    Assert.Near(s.GlowIntensity, 91, 0.01, "P981.Theme: Restore recovers GlowIntensity for cc=" + cc);
                    Assert.Near(s.Thickness, 5, 0.01, "P981.Theme: Restore recovers Thickness for cc=" + cc);
                    Assert.That(s.GlobalLyricOffsetMs == 310 && s.Display == "M2" && s.SelectedDisplayIds.Count == 2,
                        "P981.Theme: Restore preserves display selection and GlobalLyricOffsetMs for cc=" + cc);
                }

                // Developer (3 colors) -> Pure (2 colors): must NOT leak 3rd color!
                var s2 = new LightSettings();
                SceneStore.ApplyScene(store.FindById("theme-developer"), s2, null);
                Assert.That(s2.ColorCount == 3, "P981.ThemeLeak: Developer has 3 colors");
                SceneStore.ApplyScene(store.FindById("theme-pure"), s2, null);
                Assert.That(s2.ColorCount == 2, "P981.ThemeLeak: Developer -> Pure resets ColorCount to 2 (no 3rd color leak)");

                // Save custom 4-color scene -> reload store from disk -> verify persistence
                var sCustom = new LightSettings { ColorCount = 4, CustomColor = "#102030", SecondColor = "#405060", Color3 = "#708090", Color4 = "#A0B0C0", ColorMode = "Custom" };
                var saved = store.SaveCustomScene("My 4-Color", "Test", sCustom);
                var reloaded = new SceneStore(tmp);
                var loaded = reloaded.FindById(saved.Id);
                Assert.That(loaded != null && loaded.ColorCount == 4 && loaded.FourthHex == "#A0B0C0",
                    "P981.ThemePersist: 4-color custom scene persists and reloads accurately");
            }
            finally
            {
                try { if (File.Exists(tmp)) File.Delete(tmp); } catch (Exception) { }
            }
        }

        static void TestTrayColorModePreservation()
        {
            var tray = new TrayFlyoutWindow();
            var snap = new PlaybackSnapshot { Key = "t1", Title = "Test", Artist = "AHENK", IsPlaying = true };
            var displays = new List<DisplayDescriptor>
            {
                MakeDisp("D1", 1, true, 0, 1920, 1080, 1.0, false)
            };

            // 1. Hybrid + brightness edit -> Hybrid preserved
            var s = new LightSettings { ColorMode = "Hybrid", Album = false, Brightness = 70 };
            tray.SyncState(snap, s, displays);
            tray.SimulateBrightnessEdit(85);
            Assert.That(s.ColorMode == "Hybrid" && Math.Abs(s.Brightness - 85) < 0.01,
                "P981.Tray: Hybrid + brightness edit preserves Hybrid ColorMode");

            // 2. Adaptive + glow edit -> Adaptive preserved
            s.ColorMode = "Adaptive";
            tray.SyncState(snap, s, displays);
            tray.SimulateGlowEdit(110);
            Assert.That(s.ColorMode == "Adaptive" && Math.Abs(s.GlowIntensity - 110) < 0.01,
                "P981.Tray: Adaptive + glow edit preserves Adaptive ColorMode");

            // 3. Monochrome + thickness edit -> Monochrome preserved
            s.ColorMode = "Monochrome";
            tray.SyncState(snap, s, displays);
            tray.SimulateThicknessEdit(6);
            Assert.That(s.ColorMode == "Monochrome" && Math.Abs(s.Thickness - 6) < 0.01,
                "P981.Tray: Monochrome + thickness edit preserves Monochrome ColorMode");

            // 4. Custom + effect edit -> Custom preserved
            s.ColorMode = "Custom";
            tray.SyncState(snap, s, displays);
            tray.SimulateModeEdit("Aurora");
            Assert.That(s.ColorMode == "Custom" && s.Mode == "Aurora",
                "P981.Tray: Custom + effect edit preserves Custom ColorMode");

            // 5. AlbumAuto -> Custom -> AlbumAuto transition
            tray.SimulateColorModeEdit("AlbumAuto");
            Assert.That(s.ColorMode == "AlbumAuto" && s.Album, "P981.Tray: Switch to AlbumAuto sets Album=true");
            tray.SimulateColorModeEdit("Custom");
            Assert.That(s.ColorMode == "Custom" && !s.Album, "P981.Tray: Switch to Custom sets Album=false (not Manual)");
            tray.SimulateColorModeEdit("AlbumAuto");
            Assert.That(s.ColorMode == "AlbumAuto" && s.Album, "P981.Tray: Switch back to AlbumAuto consistent");

            // 6. Expanded preference persistence
            tray.SetExpanded(true, true);
            Assert.That(tray.IsExpanded && s.TrayExpanded, "P981.Tray: Expanded toggle persists to LightSettings.TrayExpanded");
            tray.SetExpanded(false, true);
            Assert.That(!tray.IsExpanded && !s.TrayExpanded, "P981.Tray: Compact toggle persists to LightSettings.TrayExpanded");

            tray.Close();
        }

        static void TestTrayMonitorSelectionAccuracy()
        {
            var tray = new TrayFlyoutWindow();
            var snap = new PlaybackSnapshot { Key = "t1", Title = "Test", Artist = "AHENK", IsPlaying = true };
            var displays = new List<DisplayDescriptor>
            {
                MakeDisp("D1", 1, true, 0, 1920, 1080, 1.0, false),
                MakeDisp("D2", 2, false, 1920, 2560, 1440, 1.25, false),
                MakeDisp("D3", 3, false, 4480, 1080, 1920, 1.0, true)
            };
            displays[1].FriendlyName = "LG OLED";

            // Specific display D2 selected -> must select D2 (NOT index 0!)
            var s = new LightSettings { Display = "D2", SelectedDisplayIds = new List<string> { "D1", "D2" } };
            tray.SyncState(snap, s, displays);
            Assert.That(tray.SelectedMonitorTag == "D2" && tray.SelectedMonitorLabel.IndexOf("LG OLED", StringComparison.Ordinal) >= 0,
                "P981.TrayMon: Specific display D2 is selected accurately instead of index 0");

            // Partial selection (2 of 3) with Display="all" -> distinguishes selected vs connected count
            s.Display = "all";
            tray.SyncState(snap, s, displays);
            Assert.That(tray.SelectedMonitorTag == "all" && tray.SelectedMonitorLabel.IndexOf("2 ekran seçili", StringComparison.Ordinal) >= 0,
                "P981.TrayMon: Partial selection shows '2 ekran seçili (/3)'");

            // Disconnected display fallback
            s.Display = "DISCONNECTED_ID";
            tray.SyncState(snap, s, new List<DisplayDescriptor> { displays[0] });
            Assert.That(tray.SelectedMonitorTag == "D1",
                "P981.TrayMon: Disconnected display falls back safely to primary D1");

            tray.Close();
        }

        static void TestCodeFlowExactWordAndLargeListCacheInvalidation()
        {
            CodeFlowCompiler.ClearCacheForTests();
            var lines = new List<Line>
            {
                new Line
                {
                    At = 1.0, End = 4.0, HasExplicitEnd = true, TimingKind = LyricTimingKind.WordTimed,
                    Text = "Bir iki üç dört",
                    Words = new[]
                    {
                        new Word { At = 1.0, End = 1.6, HasExplicitEnd = true, Text = "Bir" },
                        new Word { At = 1.7, End = 2.3, HasExplicitEnd = true, Text = "iki" },
                        new Word { At = 2.4, End = 3.1, HasExplicitEnd = true, Text = "üç" },
                        new Word { At = 3.2, End = 4.0, HasExplicitEnd = true, Text = "dört" }
                    }
                }
            };
            var opt = new CodeFlowCompileOptions { TrackTitle = "WordIdx", TrackArtist = "AHENK", TimingKind = LyricTimingKind.WordTimed };
            var d1 = CodeFlowCompiler.GetOrCompile(lines, opt);
            var d1Again = CodeFlowCompiler.GetOrCompile(lines, opt);
            Assert.That(ReferenceEquals(d1, d1Again), "P981.Cache: Unchanged lines hit cache");

            // Mutate ONLY index 1 word timing in a 4-word line (previously missed by 0/mid/last sampling!)
            lines[0].Words[1].At = 1.85;
            var d2 = CodeFlowCompiler.GetOrCompile(lines, opt);
            Assert.That(!ReferenceEquals(d1, d2), "P981.Cache: Mutating index-1 word timing in 4-word line invalidates cache");

            // Mutate ONLY middle word text
            lines[0].Words[1].Text = "beş";
            var d3 = CodeFlowCompiler.GetOrCompile(lines, opt);
            Assert.That(!ReferenceEquals(d2, d3), "P981.Cache: Mutating index-1 word text invalidates cache");

            // >512 line list: mutate line 550
            var big = new List<Line>(600);
            for (int i = 0; i < 600; i++)
                big.Add(new Line { At = i * 1.0, End = i * 1.0 + 0.8, Text = "Line " + i, TimingKind = LyricTimingKind.LineTimed });
            var optBig = new CodeFlowCompileOptions { TrackTitle = "Big600", TrackArtist = "AHENK", TimingKind = LyricTimingKind.LineTimed };
            var b1 = CodeFlowCompiler.GetOrCompile(big, optBig);
            big[550].Text = "Mutated 550";
            var b2 = CodeFlowCompiler.GetOrCompile(big, optBig);
            Assert.That(!ReferenceEquals(b1, b2), "P981.Cache: Mutation at line 550 (>512) invalidates cache");
        }

        static void TestProductionMultiMonitorRoleMatrix()
        {
            var lines = new List<Line>
            {
                new Line
                {
                    At = 0.5, End = 1.8, HasExplicitEnd = true, TimingKind = LyricTimingKind.WordTimed,
                    Text = "Seni arıyorum",
                    Words = new[]
                    {
                        new Word { At = 0.5, End = 1.0, HasExplicitEnd = true, Text = "Seni" },
                        new Word { At = 1.1, End = 1.8, HasExplicitEnd = true, Text = "arıyorum" }
                    }
                },
                new Line
                {
                    At = 2.0, End = 4.2, HasExplicitEnd = true, TimingKind = LyricTimingKind.WordTimed,
                    Text = "Kalbim seni bekliyor",
                    Words = new[]
                    {
                        new Word { At = 2.0, End = 2.7, HasExplicitEnd = true, Text = "Kalbim" },
                        new Word { At = 2.8, End = 3.4, HasExplicitEnd = true, Text = "seni" },
                        new Word { At = 3.5, End = 4.2, HasExplicitEnd = true, Text = "bekliyor" }
                    }
                }
            };

            var scenarios = new List<KeyValuePair<string, List<DisplayDescriptor>>>
            {
                new KeyValuePair<string, List<DisplayDescriptor>>("Single1080p", new List<DisplayDescriptor> { MakeDisp("S1", 1, true, 0, 1920, 1080, 1.0, false) }),
                new KeyValuePair<string, List<DisplayDescriptor>>("Single4K150", new List<DisplayDescriptor> { MakeDisp("S1", 1, true, 0, 2560, 1440, 1.5, false) }),
                new KeyValuePair<string, List<DisplayDescriptor>>("DualMixed", new List<DisplayDescriptor> { MakeDisp("D1", 1, true, 0, 1920, 1080, 1.0, false), MakeDisp("D2", 2, false, 1920, 2560, 1440, 1.25, false) }),
                new KeyValuePair<string, List<DisplayDescriptor>>("TriplePortraitNegXY", new List<DisplayDescriptor> {
                    MakeDisp("L", 1, false, -1920, 1920, 1080, 1.0, false),
                    MakeDisp("C", 2, true, 0, 2560, 1440, 1.25, false),
                    MakeDisp("R", 3, false, 3200, 1080, 1920, 1.0, true)
                }),
                new KeyValuePair<string, List<DisplayDescriptor>>("TriplePrimaryRight", new List<DisplayDescriptor> {
                    MakeDisp("L", 1, false, -3840, 2560, 1440, 1.5, false),
                    MakeDisp("C", 2, false, -1920, 1920, 1080, 1.0, false),
                    MakeDisp("R", 3, true, 0, 1920, 1080, 1.0, false)
                })
            };

            var doc = CodeFlowCompiler.GetOrCompile(lines, new CodeFlowCompileOptions
            {
                TrackTitle = "Matrix", TrackArtist = "AHENK", CodeLanguage = "TypeScript",
                Experience = "AutomaticDirector", TimingKind = LyricTimingKind.WordTimed
            });
            var renderer = new CodeFlowEditorRenderer();
            var typo = new LyricTypographyOptions { CodeFlowExperience = "AutomaticDirector", CodeFlowTypingStyle = "CharacterByCharacter" };
            var eng = new CodeFlowTypingEngine();
            double t = 2.30;
            var mainFrame = eng.Evaluate(doc, t, true, false, false, typo, 12, t);
            var activeLn = doc.Lines[mainFrame.ActiveDocLineIndex];

            for (int si = 0; si < scenarios.Count; si++)
            {
                var sc = scenarios[si];
                var ids = new List<string>();
                for (int i = 0; i < sc.Value.Count; i++) ids.Add(sc.Value[i].DeviceId);
                var settings = new LightSettings { MultiDisplayMode = "DualPerspective", DualChoreographyMode = "CompanionDisplay", LyricStyle = "CodeFlow", SelectedDisplayIds = ids };
                var topo = DisplayTopology.BuildLayout(sc.Value, ids, "Compact", "Center", 0, "HideBehindBezel", "OuterPerimeter");
                MultiDisplayCoordinator.AssignViewportRoles(topo, settings);
                Assert.That(topo.ActiveViewports.Count == sc.Value.Count, "P981.MultiRole: " + sc.Key + " active viewport count matches");

                int compCounter = 0;
                for (int v = 0; v < topo.ActiveViewports.Count; v++)
                {
                    var vp = topo.ActiveViewports[v];
                    bool isPrimary = vp.Display.IsPrimary;
                    int compIdx = isPrimary ? -1 : compCounter++;
                    var ctx = new LyricFrameContext
                    {
                        Lines = lines, TimingKind = LyricTimingKind.WordTimed, TrackTitle = "Matrix", TrackArtist = "AHENK",
                        EffectiveLyricTime = t, IsPlaying = true, ActiveLineIndex = 1,
                        Choreography = new CrossDisplayChoreographyState
                        {
                            Mode = "CompanionDisplay", IsPrimaryStage = isPrimary,
                            TotalDisplays = topo.ActiveViewports.Count, DisplayIndex = v, CompanionIndex = compIdx
                        },
                        Typography = typo
                    };
                    var dv = new DrawingVisual();
                    using (var dc = dv.RenderOpen())
                        renderer.Render(dc, Math.Min(960, vp.Display.LogicalBounds.Width), Math.Min(540, vp.Display.LogicalBounds.Height), ctx, AhenkTokens.DefaultAccent, Colors.MediumPurple, Colors.HotPink);
                    Assert.That(ctx.Diagnostics.DrawOperationExecuted, "P981.MultiRole: " + sc.Key + " vp[" + v + "] rendered");
                    int vis = CodeFlowTypingEngine.ComputeCompanionLineVisibleChars(activeLn, t, typo);
                    Assert.That(vis == mainFrame.ActiveCharColumn, "P981.MultiRole: " + sc.Key + " vp[" + v + "] visible char boundary matches main (no spoiler)");
                }
            }
        }

        static void TestColorScienceAndGradientNormalization()
        {
            Color src = Color.FromRgb(137, 232, 210);
            double h, s, v;
            ColorScience.RgbToHsv(src, out h, out s, out v);
            Color round = ColorScience.HsvToRgb(h, s, v);
            Assert.That(Math.Abs(src.R - round.R) <= 2 && Math.Abs(src.G - round.G) <= 2 && Math.Abs(src.B - round.B) <= 2,
                "P981.Color: RGB -> HSV -> RGB round-trip accurate");

            string hex = ColorScience.ToHex(src);
            Color parsed;
            Assert.That(ColorScience.TryParseHex(hex, out parsed) && parsed == src, "P981.Color: ToHex/TryParseHex round-trip exact");
            Color bad;
            Assert.That(!ColorScience.TryParseHex("NOT_A_HEX", out bad), "P981.Color: Invalid HEX safely rejected");

            var ls = new LightSettings { ColorCount = 2, Color1Weight = 0, Color2Weight = 0, CustomStopPositions = false };
            var stops = new double[5];
            ColorScience.ComputeEffectiveStopPositions(ls, stops);
            Assert.That(!double.IsNaN(stops[0]) && !double.IsNaN(stops[1]) && stops[0] >= 0 && stops[1] <= 100,
                "P981.Gradient: Zero-weight edge case produces valid non-NaN normalized stops");
        }

        static void TestGifDurationAccuracy()
        {
            string tmpDir = Path.Combine(Path.GetTempPath(), "ahenk_p981_gif_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tmpDir);
            try
            {
                var frame = new RenderTargetBitmap(32, 32, 96, 96, PixelFormats.Pbgra32);
                frame.Freeze();

                // 150 frames @ 30 FPS -> 5.00s (500 cs)
                var f150 = new List<BitmapSource>(150);
                for (int i = 0; i < 150; i++) f150.Add(frame);
                string g5 = Path.Combine(tmpDir, "test_5s_30fps.gif");
                GifAnimationWriter.WriteAnimatedGif(g5, f150, 30.0);
                int cs5 = GifAnimationWriter.SumFrameDelaysCs(File.ReadAllBytes(g5));
                Assert.Near(cs5 / 100.0, 5.0, 0.08, string.Format("P981.GIF: 150 frames @30fps duration={0:F2}s (expected 5.00s)", cs5 / 100.0));

                // 300 frames @ 30 FPS -> 10.00s (1000 cs)
                var f300 = new List<BitmapSource>(300);
                for (int i = 0; i < 300; i++) f300.Add(frame);
                string g10 = Path.Combine(tmpDir, "test_10s_30fps.gif");
                GifAnimationWriter.WriteAnimatedGif(g10, f300, 30.0);
                int cs10 = GifAnimationWriter.SumFrameDelaysCs(File.ReadAllBytes(g10));
                Assert.Near(cs10 / 100.0, 10.0, 0.12, string.Format("P981.GIF: 300 frames @30fps duration={0:F2}s (expected 10.00s)", cs10 / 100.0));
            }
            finally
            {
                try { Directory.Delete(tmpDir, true); } catch (Exception) { }
            }
        }

        static void TestUiLifecycleStress()
        {
            var settings = new LightSettings();
            var snap = new PlaybackSnapshot { Key = "s", Title = "Stress", Artist = "AHENK", IsPlaying = true };
            var displays = new List<DisplayDescriptor> { MakeDisp("D1", 1, true, 0, 1920, 1080, 1.0, false) };
            var sw = Stopwatch.StartNew();
            for (int i = 0; i < 20; i++)
            {
                var tray = new TrayFlyoutWindow();
                tray.SyncState(snap, settings, displays);
                tray.SetExpanded((i & 1) == 0, false);
                tray.Close();
            }
            sw.Stop();
            Assert.That(sw.ElapsedMilliseconds < 15000, string.Format("P981.Lifecycle: 20x Tray create/sync/close completed cleanly in {0}ms", sw.ElapsedMilliseconds));
        }

        static DisplayDescriptor MakeDisp(string id, int num, bool primary, double physX, double w, double h, double dpi, bool portrait)
        {
            return new DisplayDescriptor
            {
                DeviceId = id,
                MonitorNumber = num,
                FriendlyName = "Monitor " + num,
                IsPrimary = primary,
                IsConnected = true,
                PhysicalBounds = new Rect(physX, 0, w * dpi, h * dpi),
                LogicalBounds = new Rect(physX / dpi, 0, w, h),
                WorkingArea = new Rect(physX / dpi, 0, w, h - 40),
                DpiScale = dpi,
                IsPortrait = portrait || h > w
            };
        }
    }
}
