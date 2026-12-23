using System;
using System.Collections.Generic;
using System.Diagnostics;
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
using Ahenk.UI.LyricsEngine;
using Ahenk.UI.LyricsEngine.CodeFlow;
using Ahenk.UI.Motion;
using Ahenk.UI.Theme;
using Ahenk.UI.Windows;
using Line = Ahenk.Domain.Line;

namespace Ahenk.Tests
{
    internal static class Phase98Tests
    {
        public static void RunAll()
        {
            TestVersionAndDesignTokens();
            TestSideDisplayNoSpoilerAndConsistency();
            TestCompilerCacheInvalidation();
            TestOverlappingChorusTimings();
            TestMultiMonitorSimulationConsistency();
            TestThemeCollectionAndRestorePreservesDisplayAndSync();
            TestStudioNavigationAndTrayMiniPlayerParity();
            TestPhase98PerformanceBaseline();
        }

        static void TestVersionAndDesignTokens()
        {
            Assert.That(AppVersionInfo.Version == TestVersionExpectations.CurrentProductVersion, "P98.Version: AppVersionInfo is 10.1.0-preview.2");
            Assert.That(AhenkTokens.BgBase == Color.FromRgb(9, 11, 16), "P98.Tokens: BgBase is #090B10");
            Assert.That(AhenkTokens.SurfacePrimary == Color.FromRgb(16, 19, 26), "P98.Tokens: SurfacePrimary is #10131A");
            Assert.That(AhenkTokens.TextPrimary == Color.FromRgb(244, 246, 250), "P98.Tokens: TextPrimary is #F4F6FA");
            Assert.That(AhenkMotion.HoverMs >= 100 && AhenkMotion.HoverMs <= 150, "P98.Motion: HoverMs in 100-150ms");
            Assert.That(AhenkMotion.PageMs >= 200 && AhenkMotion.PageMs <= 350, "P98.Motion: PageMs in 200-350ms");
            Assert.That(AhenkMotion.AlbumMs >= 450 && AhenkMotion.AlbumMs <= 700, "P98.Motion: AlbumMs in 450-700ms");
            Assert.That(AhenkMotion.EffectiveDurationMs(300, true) <= 40, "P98.Motion: ReducedMotion clamps duration");

            var dummy = new Border();
            AhenkDesignSystem.ApplyDarkThemeResources(dummy, AhenkTokens.DefaultAccent);
            Assert.That(dummy.Resources.Contains(typeof(Slider)), "P98.Theme: Slider dark style applied");
            Assert.That(dummy.Resources.Contains(typeof(CheckBox)), "P98.Theme: CheckBox toggle style applied");
            Assert.That(dummy.Resources.Contains(typeof(ComboBox)), "P98.Theme: ComboBox dark style applied");
            Assert.That(dummy.Resources.Contains(typeof(TextBox)), "P98.Theme: TextBox dark style applied");
            Assert.That(dummy.Resources.Contains(typeof(ToolTip)), "P98.Theme: ToolTip dark style applied");
            Assert.That(dummy.Resources.Contains(typeof(ComboBoxItem)), "P98.Theme: ComboBoxItem dark style applied");
            Assert.That(dummy.Resources.Contains(typeof(System.Windows.Controls.Primitives.ScrollBar)), "P98.Theme: ScrollBar dark style applied");
        }

        static List<Line> BuildTurkishSampleLines()
        {
            return new List<Line>
            {
                new Line
                {
                    At = 0.4, End = 1.9, HasExplicitEnd = true, TimingKind = LyricTimingKind.WordTimed,
                    Text = "Seni arıyorum",
                    Words = new[]
                    {
                        new Word { At = 0.4, End = 1.0, HasExplicitEnd = true, Text = "Seni" },
                        new Word { At = 1.05, End = 1.9, HasExplicitEnd = true, Text = "arıyorum" }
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
                        new Word { At = 3.45, End = 4.2, HasExplicitEnd = true, Text = "bekliyor" }
                    }
                },
                new Line
                {
                    At = 4.5, End = 6.2, HasExplicitEnd = true, TimingKind = LyricTimingKind.WordTimed,
                    Text = "Gece yine yalnızım",
                    Words = new[]
                    {
                        new Word { At = 4.5, End = 5.0, HasExplicitEnd = true, Text = "Gece" },
                        new Word { At = 5.05, End = 5.5, HasExplicitEnd = true, Text = "yine" },
                        new Word { At = 5.55, End = 6.2, HasExplicitEnd = true, Text = "yalnızım" }
                    }
                }
            };
        }

        static void TestSideDisplayNoSpoilerAndConsistency()
        {
            CodeFlowCompiler.ClearCacheForTests();
            var lines = BuildTurkishSampleLines();
            var opt = new CodeFlowCompileOptions
            {
                TrackTitle = "Gece Yarısı",
                TrackArtist = "AHENK",
                CodeLanguage = "TypeScript",
                Experience = "AutomaticDirector",
                TimingKind = LyricTimingKind.WordTimed
            };
            var doc = CodeFlowCompiler.GetOrCompile(lines, opt);
            var engine = new CodeFlowTypingEngine();
            var typo = new LyricTypographyOptions { CodeFlowTypingStyle = "CharacterByCharacter" };

            // At t = 2.30s, "Kalbim" is being typed; "seni" (2.8s) and "bekliyor" (3.45s) are NOT yet sung!
            double t = 2.30;
            var mainFrame = engine.Evaluate(doc, t, true, false, false, typo, 12, t);
            Assert.That(mainFrame.ActiveDocLineIndex >= 0 && mainFrame.ActiveDocLineIndex < doc.Lines.Count, "P98.NoSpoiler: Active line found at 2.30s");
            var activeLine = doc.Lines[mainFrame.ActiveDocLineIndex];

            int companionVis = CodeFlowTypingEngine.ComputeCompanionLineVisibleChars(activeLine, t, typo);
            string companionVisibleText = activeLine.FullText.Substring(0, Math.Min(companionVis, activeLine.FullText.Length));
            Assert.That(companionVis == mainFrame.ActiveCharColumn,
                string.Format("P98.NoSpoiler: Companion visible chars ({0}) match Main ({1})", companionVis, mainFrame.ActiveCharColumn));
            Assert.That(companionVisibleText.IndexOf("bekliyor", StringComparison.OrdinalIgnoreCase) < 0,
                "P98.NoSpoiler: Unsung word 'bekliyor' does NOT leak on History/Showcase at t=2.30s");
            Assert.That(companionVisibleText.IndexOf("seni", StringComparison.OrdinalIgnoreCase) < 0,
                "P98.NoSpoiler: Unsung word 'seni' does NOT leak on History/Showcase at t=2.30s");

            // Seek forward to 4.30s -> line is completed, full text now visible
            int completedVis = CodeFlowTypingEngine.ComputeCompanionLineVisibleChars(activeLine, 4.30, typo);
            Assert.That(completedVis == activeLine.FullText.Length, "P98.NoSpoiler: Completed line shows full text after RevealEndTime");

            // Seek backward to 1.0s -> future line shows 0 chars
            int beforeVis = CodeFlowTypingEngine.ComputeCompanionLineVisibleChars(activeLine, 1.0, typo);
            Assert.That(beforeVis == 0, "P98.NoSpoiler: Backward seek hides future line cleanly");
        }

        static void TestCompilerCacheInvalidation()
        {
            CodeFlowCompiler.ClearCacheForTests();
            var lines = BuildTurkishSampleLines();
            var opt = new CodeFlowCompileOptions
            {
                TrackTitle = "Cache Test",
                TrackArtist = "AHENK",
                CodeLanguage = "TypeScript",
                Experience = "AutomaticDirector",
                TimingKind = LyricTimingKind.WordTimed
            };

            // 1. Repeated render -> cache reuse
            var d1 = CodeFlowCompiler.GetOrCompile(lines, opt);
            var d2 = CodeFlowCompiler.GetOrCompile(lines, opt);
            Assert.That(ReferenceEquals(d1, d2), "P98.Cache: Identical list & options reuse cached document");

            // 2. Same ref & same count, mutated text in-place -> MUST invalidate
            lines[1].Text = "Rüzgar beni çağırıyor";
            lines[1].Words[0].Text = "Rüzgar";
            lines[1].Words[1].Text = "beni";
            lines[1].Words[2].Text = "çağırıyor";
            var d3 = CodeFlowCompiler.GetOrCompile(lines, opt);
            Assert.That(!ReferenceEquals(d1, d3), "P98.Cache: In-place text mutation invalidates cache");
            Assert.That(d1.DocumentKey != d3.DocumentKey, "P98.Cache: DocumentKey updates on text mutation");

            // 3. Same text, mutated timing in-place -> MUST invalidate
            lines[1].At = 2.35;
            lines[1].Words[0].At = 2.35;
            var d4 = CodeFlowCompiler.GetOrCompile(lines, opt);
            Assert.That(!ReferenceEquals(d3, d4), "P98.Cache: In-place timing mutation invalidates cache");

            // 4. PlainText replaced with WordTimed -> MUST invalidate
            var plainOpt = new CodeFlowCompileOptions
            {
                TrackTitle = "Cache Test",
                TrackArtist = "AHENK",
                CodeLanguage = "TypeScript",
                Experience = "AutomaticDirector",
                TimingKind = LyricTimingKind.PlainText
            };
            var dPlain = CodeFlowCompiler.GetOrCompile(lines, plainOpt);
            Assert.That(!ReferenceEquals(d4, dPlain), "P98.Cache: TimingKind change (PlainText vs WordTimed) invalidates cache");

            // 5. Same song, different track title (track change) -> new document
            var nextTrackOpt = new CodeFlowCompileOptions
            {
                TrackTitle = "Different Song",
                TrackArtist = "AHENK",
                CodeLanguage = "TypeScript",
                Experience = "AutomaticDirector",
                TimingKind = LyricTimingKind.WordTimed
            };
            var dNext = CodeFlowCompiler.GetOrCompile(lines, nextTrackOpt);
            Assert.That(!ReferenceEquals(d4, dNext), "P98.Cache: Track change produces distinct document");
        }

        static void TestOverlappingChorusTimings()
        {
            CodeFlowCompiler.ClearCacheForTests();
            // Line 0 ends at 3.80s, OVERLAPPING line 1 (Chorus A) which starts at 3.10s!
            // Also A-B-A-B overlapping pattern with very short lines.
            var lines = new List<Line>
            {
                new Line
                {
                    At = 1.0, End = 3.80, HasExplicitEnd = true, TimingKind = LyricTimingKind.WordTimed,
                    Text = "Gecenin sessizliği",
                    Words = new[]
                    {
                        new Word { At = 1.0, End = 2.2, HasExplicitEnd = true, Text = "Gecenin" },
                        new Word { At = 2.3, End = 3.80, HasExplicitEnd = true, Text = "sessizliği" }
                    }
                },
                new Line
                {
                    At = 3.10, End = 4.90, HasExplicitEnd = true, TimingKind = LyricTimingKind.WordTimed,
                    Text = "Seni arıyorum",
                    Words = new[]
                    {
                        new Word { At = 3.10, End = 3.9, HasExplicitEnd = true, Text = "Seni" },
                        new Word { At = 4.0, End = 4.90, HasExplicitEnd = true, Text = "arıyorum" }
                    }
                },
                new Line
                {
                    At = 4.60, End = 6.20, HasExplicitEnd = true, TimingKind = LyricTimingKind.WordTimed,
                    Text = "Yıldızlar düşer",
                    Words = new[]
                    {
                        new Word { At = 4.60, End = 5.3, HasExplicitEnd = true, Text = "Yıldızlar" },
                        new Word { At = 5.4, End = 6.20, HasExplicitEnd = true, Text = "düşer" }
                    }
                },
                new Line
                {
                    At = 5.90, End = 7.40, HasExplicitEnd = true, TimingKind = LyricTimingKind.WordTimed,
                    Text = "Seni arıyorum",
                    Words = new[]
                    {
                        new Word { At = 5.90, End = 6.6, HasExplicitEnd = true, Text = "Seni" },
                        new Word { At = 6.7, End = 7.40, HasExplicitEnd = true, Text = "arıyorum" }
                    }
                },
                new Line
                {
                    At = 7.10, End = 8.40, HasExplicitEnd = true, TimingKind = LyricTimingKind.WordTimed,
                    Text = "Yıldızlar düşer",
                    Words = new[]
                    {
                        new Word { At = 7.10, End = 7.7, HasExplicitEnd = true, Text = "Yıldızlar" },
                        new Word { At = 7.8, End = 8.40, HasExplicitEnd = true, Text = "düşer" }
                    }
                }
            };

            var opt = new CodeFlowCompileOptions
            {
                TrackTitle = "Overlap Chorus",
                TrackArtist = "AHENK",
                CodeLanguage = "TypeScript",
                Experience = "AutomaticDirector",
                ChorusIntelligence = true,
                TimingKind = LyricTimingKind.WordTimed
            };
            var doc = CodeFlowCompiler.GetOrCompile(lines, opt);

            bool allRangeValid = true;
            bool allMonotonic = true;
            bool chorusADef = false, chorusBDef = false, chorusACall = false, chorusBCall = false;
            bool chorusVocalNotDelayed = false;

            for (int i = 0; i < doc.Lines.Count; i++)
            {
                var ln = doc.Lines[i];
                if (ln.RevealStartTime > ln.RevealEndTime + 1e-9) allRangeValid = false;
                if (i > 0 && ln.RevealStartTime + 1e-9 < doc.Lines[i - 1].RevealStartTime) allMonotonic = false;
                string full = ln.FullText ?? "";
                if (ln.IsChorusHeader && full.IndexOf("chorusA", StringComparison.Ordinal) >= 0) chorusADef = true;
                if (ln.IsChorusHeader && full.IndexOf("chorusB", StringComparison.Ordinal) >= 0) chorusBDef = true;
                if (ln.IsChorusCall && full.IndexOf("chorusA()", StringComparison.Ordinal) >= 0) chorusACall = true;
                if (ln.IsChorusCall && full.IndexOf("chorusB()", StringComparison.Ordinal) >= 0) chorusBCall = true;
                if (!ln.IsDecorative && ln.SourceLineIndex == 1 && Math.Abs(ln.RevealStartTime - 3.10) <= 0.001)
                    chorusVocalNotDelayed = true;
            }

            Assert.That(allRangeValid, "P98.OverlapChorus: Every line has RevealStartTime <= RevealEndTime");
            Assert.That(allMonotonic, "P98.OverlapChorus: Document RevealStartTime is monotonically non-decreasing");
            Assert.That(chorusVocalNotDelayed, "P98.OverlapChorus: Overlapping chorus vocal onset (3.10s) is not artificially delayed");
            Assert.That(chorusADef && chorusBDef && chorusACall && chorusBCall, "P98.OverlapChorus: A-B-A-B produces distinct chorusA/chorusB defs and calls");

            // Seek check during overlapping chorus A repeat (t = 6.20s)
            var eng = new CodeFlowTypingEngine();
            var seekFrame = eng.Evaluate(doc, 6.20, true, true, false, new LyricTypographyOptions(), 12, 6.20);
            Assert.That(seekFrame.ActiveDocLineIndex >= 0 && doc.Lines[seekFrame.ActiveDocLineIndex].SourceLineIndex == 3,
                "P98.OverlapChorus: Binary search seek at 6.20s lands on overlapping chorus A repeat (SourceLineIndex=3)");
        }

        static void TestMultiMonitorSimulationConsistency()
        {
            // Simulated topology (NOT physical mixed-DPI hardware): negative left coord, portrait + landscape + 4K, mixed DPI
            var displays = new List<DisplayDescriptor>
            {
                new DisplayDescriptor { DeviceId = "SIM-L", MonitorNumber = 1, FriendlyName = "Portrait Left", IsConnected = true, IsPortrait = true, PhysicalBounds = new Rect(-1350, 0, 1350, 2400), LogicalBounds = new Rect(-1080, 0, 1080, 1920), WorkingArea = new Rect(-1080, 0, 1080, 1880), DpiScale = 1.25, IsPrimary = false },
                new DisplayDescriptor { DeviceId = "SIM-C", MonitorNumber = 2, FriendlyName = "Primary 1440p", IsConnected = true, IsPortrait = false, PhysicalBounds = new Rect(0, 0, 2560, 1440), LogicalBounds = new Rect(0, 0, 2560, 1440), WorkingArea = new Rect(0, 0, 2560, 1400), DpiScale = 1.0, IsPrimary = true },
                new DisplayDescriptor { DeviceId = "SIM-R", MonitorNumber = 3, FriendlyName = "Showcase 4K", IsConnected = true, IsPortrait = false, PhysicalBounds = new Rect(2560, 0, 3840, 2160), LogicalBounds = new Rect(2560, 0, 2560, 1440), WorkingArea = new Rect(2560, 0, 2560, 1400), DpiScale = 1.5, IsPrimary = false }
            };

            var settings = new LightSettings
            {
                MultiDisplayMode = "DualPerspective",
                DualChoreographyMode = "CompanionDisplay",
                LyricStyle = "CodeFlow"
            };
            var topo3 = DisplayTopology.BuildLayout(displays, new[] { "SIM-L", "SIM-C", "SIM-R" }, "Compact", "Center", 0, "HideBehindBezel", "OuterPerimeter");
            Assert.That(topo3.ActiveViewports.Count == 3, "P98.MultiMon: 3-monitor mixed topology builds 3 active viewports");

            // Disconnect fallback 3 -> 1 (only primary remains)
            var topo1 = DisplayTopology.BuildLayout(new List<DisplayDescriptor> { displays[1] }, new[] { "SIM-C" }, "Compact", "Center", 0, "HideBehindBezel", "OuterPerimeter");
            Assert.That(topo1.ActiveViewports.Count == 1 && topo1.ActiveViewports[0].Display.IsPrimary,
                "P98.MultiMon: Disconnect fallback to single primary display preserves valid viewport");

            // Render Main, History, Showcase at t=2.30s sharing ONE compiled doc via real CompanionDisplay choreography
            var lines = BuildTurkishSampleLines();
            var mainCtx = new LyricFrameContext
            {
                Lines = lines, TimingKind = LyricTimingKind.WordTimed, TrackTitle = "Multi", TrackArtist = "AHENK",
                EffectiveLyricTime = 2.30, IsPlaying = true, ActiveLineIndex = 1,
                Choreography = new CrossDisplayChoreographyState { Mode = "CompanionDisplay", IsPrimaryStage = true, TotalDisplays = 3, DisplayIndex = 1, CompanionIndex = -1 },
                Typography = new LyricTypographyOptions()
            };
            var histCtx = new LyricFrameContext
            {
                Lines = lines, TimingKind = LyricTimingKind.WordTimed, TrackTitle = "Multi", TrackArtist = "AHENK",
                EffectiveLyricTime = 2.30, IsPlaying = true, ActiveLineIndex = 1,
                Choreography = new CrossDisplayChoreographyState { Mode = "CompanionDisplay", IsPrimaryStage = false, TotalDisplays = 3, DisplayIndex = 0, CompanionIndex = 0 },
                Typography = new LyricTypographyOptions()
            };
            var showCtx = new LyricFrameContext
            {
                Lines = lines, TimingKind = LyricTimingKind.WordTimed, TrackTitle = "Multi", TrackArtist = "AHENK",
                EffectiveLyricTime = 2.30, IsPlaying = true, ActiveLineIndex = 1,
                Choreography = new CrossDisplayChoreographyState { Mode = "CompanionDisplay", IsPrimaryStage = false, TotalDisplays = 3, DisplayIndex = 2, CompanionIndex = 1 },
                Typography = new LyricTypographyOptions()
            };

            var renderer = new CodeFlowEditorRenderer();
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen()) renderer.Render(dc, 960, 540, mainCtx, AhenkTokens.DefaultAccent, Colors.MediumPurple, Colors.HotPink);
            using (var dc = dv.RenderOpen()) renderer.Render(dc, 540, 960, histCtx, AhenkTokens.DefaultAccent, Colors.MediumPurple, Colors.HotPink);
            using (var dc = dv.RenderOpen()) renderer.Render(dc, 960, 540, showCtx, AhenkTokens.DefaultAccent, Colors.MediumPurple, Colors.HotPink);

            Assert.That(mainCtx.Diagnostics.DrawOperationExecuted && histCtx.Diagnostics.DrawOperationExecuted && showCtx.Diagnostics.DrawOperationExecuted,
                "P98.MultiMon: Main, History (portrait) and Showcase all execute draw operations cleanly");
        }

        static void TestThemeCollectionAndRestorePreservesDisplayAndSync()
        {
            string tmpPath = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "ahenk_p98_scenes_" + Guid.NewGuid().ToString("N") + ".json");
            try
            {
                var store = new SceneStore(tmpPath);
                string[] requiredIds = new[]
                {
                    "theme-midnight", "theme-aurora", "theme-neon-pulse", "theme-cinema",
                    "theme-developer", "theme-pure", "theme-afterglow", "theme-immersive"
                };
                for (int i = 0; i < requiredIds.Length; i++)
                    Assert.That(store.FindById(requiredIds[i]) != null, "P98.Themes: Built-in theme exists -> " + requiredIds[i]);

                var settings = new LightSettings
                {
                    Mode = "Aurora",
                    LyricStyle = "Constellation",
                    GlobalLyricOffsetMs = 420,
                    SelectedDisplayIds = new List<string> { "DISP-1", "DISP-2" },
                    DualRoles = new Dictionary<string, string> { { "DISP-1", "CodeFlow" } }
                };

                store.CapturePreThemeSnapshot(settings);
                Assert.That(store.CanRestorePreviousTheme, "P98.Themes: Pre-theme snapshot captured");

                var devTheme = store.FindById("theme-developer");
                SceneStore.ApplyScene(devTheme, settings, null);
                Assert.That(settings.LyricStyle == "CodeFlow", "P98.Themes: Developer theme applies CodeFlow lyric style");
                Assert.That(settings.GlobalLyricOffsetMs == 420, "P98.Themes: Applying theme preserves GlobalLyricOffsetMs");
                Assert.That(settings.SelectedDisplayIds.Count == 2 && settings.SelectedDisplayIds[0] == "DISP-1",
                    "P98.Themes: Applying theme preserves user SelectedDisplayIds");
                Assert.That(settings.DualRoles.ContainsKey("DISP-1") && settings.DualRoles["DISP-1"] == "CodeFlow",
                    "P98.Themes: Applying theme preserves user DualRoles");

                bool restored = store.RestorePreviousTheme(settings, null);
                Assert.That(restored && settings.LyricStyle == "Constellation", "P98.Themes: RestorePreviousTheme reverts lyric style");
                Assert.That(settings.GlobalLyricOffsetMs == 420, "P98.Themes: RestorePreviousTheme keeps GlobalLyricOffsetMs");
            }
            finally
            {
                try { if (System.IO.File.Exists(tmpPath)) System.IO.File.Delete(tmpPath); } catch (Exception) { }
            }
        }

        static void TestStudioNavigationAndTrayMiniPlayerParity()
        {
            var settings = new LightSettings();
            var studio = new StudioWindow(settings);
            for (int page = 0; page < 7; page++)
                studio.SelectNavPageForVisualTest(page);
            Assert.That(true, "P98.UI: StudioWindow navigates all 7 pages without exception");

            var tray = new TrayFlyoutWindow();
            var snap = new PlaybackSnapshot
            {
                Key = "test-track",
                Title = "Kıyıda",
                Artist = "AHENK",
                IsPlaying = true,
                CanSkipNext = true,
                CanSkipPrevious = true
            };
            tray.SyncState(snap, settings, new List<DisplayDescriptor>());
            settings.LightsEnabled = false;
            settings.WordsEnabled = false;
            tray.SyncState(snap, settings, new List<DisplayDescriptor>());
            var outSettings = new LightSettings();
            tray.ReadEditedValues(outSettings);
            Assert.That(!outSettings.LightsEnabled && !outSettings.WordsEnabled,
                "P98.Tray: TrayFlyout syncs and reads back LightsEnabled + WordsEnabled accurately");

            var mini = new MiniPlayerWindow();
            mini.UpdateState(snap, settings, AhenkTokens.DefaultAccent);
            mini.CycleLayout();
            Assert.That(mini.CurrentLayout == "Horizontal", "P98.MiniPlayer: Layout cycles Compact -> Horizontal");
            mini.Close();
            tray.Close();
            studio.ForceClose();
        }

        static void TestPhase98PerformanceBaseline()
        {
            AppDomain.MonitoringIsEnabled = true;
            var lines = BuildTurkishSampleLines();
            var renderer = new CodeFlowEditorRenderer();
            var ctx = new LyricFrameContext
            {
                Lines = lines, TimingKind = LyricTimingKind.WordTimed, TrackTitle = "Perf98", TrackArtist = "AHENK",
                EffectiveLyricTime = 2.30, IsPlaying = true, ActiveLineIndex = 1,
                Typography = new LyricTypographyOptions()
            };
            var dv = new DrawingVisual();
            // Warmup
            for (int i = 0; i < 6; i++)
                using (var dc = dv.RenderOpen()) renderer.Render(dc, 1920, 1080, ctx, AhenkTokens.DefaultAccent, Colors.MediumPurple, Colors.HotPink);

            long allocBefore = AppDomain.CurrentDomain.MonitoringTotalAllocatedMemorySize;
            long heapBefore = GC.GetTotalMemory(false);
            int g0Before = GC.CollectionCount(0);
            var samples = new List<double>(40);
            var sw = new Stopwatch();
            for (int f = 0; f < 40; f++)
            {
                ctx.EffectiveLyricTime = 0.5 + f * 0.12;
                sw.Restart();
                using (var dc = dv.RenderOpen()) renderer.Render(dc, 1920, 1080, ctx, AhenkTokens.DefaultAccent, Colors.MediumPurple, Colors.HotPink);
                sw.Stop();
                samples.Add(sw.Elapsed.TotalMilliseconds);
            }
            long allocAfter = AppDomain.CurrentDomain.MonitoringTotalAllocatedMemorySize;
            long heapAfter = GC.GetTotalMemory(false);
            int g0Delta = GC.CollectionCount(0) - g0Before;
            samples.Sort();
            double p50 = samples[samples.Count / 2];
            double p95 = samples[(int)(samples.Count * 0.95)];
            double p99 = samples[samples.Count - 1];

            Console.WriteLine(string.Format(
                "  [P98 PERF CPU Draw 1080p] P50={0:F2}ms P95={1:F2}ms P99={2:F2}ms | Alloc={3:F1}KB | NetHeapDelta={4:+0.0;-0.0;0.0}KB | Gen0={5}",
                p50, p95, p99, (allocAfter - allocBefore) / 1024.0, (heapAfter - heapBefore) / 1024.0, g0Delta));
            Assert.That(p95 < 16.67, string.Format("P98.Perf: 1080p CPU Draw P95 ({0:F2}ms) < 16.67ms", p95));
        }
    }
}
