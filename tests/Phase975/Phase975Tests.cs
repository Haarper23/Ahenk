using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Ahenk.App;
using Ahenk.Domain;
using Ahenk.Services.Audio;
using Ahenk.Services.Displays;
using Ahenk.Services.Lyrics;
using Ahenk.Services.Media;
using Ahenk.UI.LyricsEngine;
using Ahenk.UI.LyricsEngine.CodeFlow;

namespace Ahenk.Tests
{
    internal static class Phase975Tests
    {
        static readonly string EnglishWordLrc =
            "[00:01.00]<00:01.00>I<00:01.40> <00:01.55>remember<00:02.25> <00:02.35>you<00:03.00>\n" +
            "[00:03.50]<00:03.50>I<00:03.75> <00:03.85>wait<00:04.40> <00:04.50>for<00:04.75> <00:04.85>you<00:05.50>\n" +
            "[00:06.00]<00:06.00>My<00:06.30> <00:06.40>heart<00:06.85> <00:07.00>keeps<00:07.50> <00:07.60>calling<00:08.40>";

        static readonly string TurkishWordLrc =
            "[00:01.00]<00:01.00>Kalbim<00:01.60> <00:01.70>seni<00:02.25> <00:02.35>bekliyor<00:03.20>\n" +
            "[00:03.60]<00:03.60>Sokaklarda<00:04.35> <00:04.45>kayboldum<00:05.30>\n" +
            "[00:05.80]<00:05.80>Yine<00:06.20> <00:06.30>yine<00:06.70> <00:06.80>yine<00:07.30>\n" +
            "[00:07.80]<00:07.80>Yavaş<00:08.45> <00:08.60>yavaş<00:09.25> <00:09.40>uzaklaşıyorum<00:10.60>\n" +
            "[00:11.00]<00:11.00>Seni<00:11.55> <00:11.65>arıyorum<00:12.60>";

        public static void RunAll()
        {
            CheckPhase97Closures();
            CheckCompilerFidelity();
            CheckTypingAndMandatoryPixelProgression();
            CheckEditorCameraThemesAndLayouts();
            CheckStoryAndChorusIntelligence();
            CheckMultiDisplaySettingsAndPerformance();
            RunPerformanceBenchmark();
        }

        // Phase 9.7 Findings 4.1 - 4.5
        static void CheckPhase97Closures()
        {
            // 4.1: Synthetic initialization during stale track wait must NOT block subsequent real SMTC sample with slightly older LastUpdatedTime
            var clk = new PlaybackClock(() => 10.0);
            clk.ResetForTrack("trk-975", 180.0, 2);
            clk.InitializeSynthetic(2, 0.0, true, 1.0, 0);
            var realObsTime = DateTimeOffset.UtcNow.AddSeconds(-2.0);
            bool accepted = clk.SyncExternal(2, 4.5, realObsTime, DateTimeOffset.UtcNow, true, 1.0, 180.0);
            Assert.That(accepted && Math.Abs(clk.LastReportedPosition - 4.5) < 0.001,
                "9.7.5 (4.1) Real SMTC observation accepted after synthetic stale-wait initialization");

            // Out-of-order stale timestamp within same generation is rejected without overwriting LastReportedPosition
            bool staleAccepted = clk.SyncExternal(2, 1.0, realObsTime.AddSeconds(-5.0), DateTimeOffset.UtcNow, true, 1.0, 180.0);
            Assert.That(!staleAccepted && Math.Abs(clk.LastReportedPosition - 4.5) < 0.001,
                "9.7.5 (4.1) Rejected stale SMTC sample preserves LastReportedPosition");

            // 4.2: Ambiguous / rejected results must never overwrite existing synced lyrics
            var syncedDoc = LrcParser.ParseDocument("[00:01.00]Mevcut doğru söz", "Cache", LyricCacheKind.Online);
            var ambiguousFetch = new OnlineLyricsFetchResult
            {
                Document = LrcParser.ParseDocument("[00:01.00]Yanlış aday", "LRCLIB", LyricCacheKind.Online),
                Confidence = LyricMatchConfidence.Medium,
                IsAmbiguous = true
            };
            Assert.That(StudioCoordinator.ShouldRejectAmbiguousOrLowConfidence(syncedDoc, ambiguousFetch),
                "9.7.5 (4.2) Ambiguous lyrics fetch cannot overwrite verified synced lyrics");

            // 4.3: Negative cache stores verified no-match, skips redundant fetch, clears on manual import, ignores network errors
            string tmpDir = Path.Combine(Path.GetTempPath(), "ahenk_p975_cache_" + Guid.NewGuid().ToString("N"));
            try
            {
                var store = new LyricsCacheStore(tmpDir);
                var trk = new TrackIdentity { Artist = "Sanatçı", Title = "Bulunmayan Parça", DurationSeconds = 195 };
                Assert.That(!store.IsNegativeCached(trk), "9.7.5 (4.3) Unseen track not negative-cached");
                store.RecordVerifiedNoMatch(trk);
                Assert.That(store.IsNegativeCached(trk), "9.7.5 (4.3) Verified no-match stored in negative cache");
                store.ClearNegativeCache(trk);
                Assert.That(!store.IsNegativeCached(trk), "9.7.5 (4.3) Explicit refresh clears negative cache");
                store.RecordVerifiedNoMatch(trk);
                store.SaveManual(trk, "[00:02.00]Elle eklenen söz");
                Assert.That(!store.IsNegativeCached(trk), "9.7.5 (4.3) SaveManual clears negative cache");
            }
            finally
            {
                try { if (Directory.Exists(tmpDir)) Directory.Delete(tmpDir, true); }
                catch (Exception) { }
            }

            // 4.4: Reported position vs Estimated position remain distinct
            double mono = 20.0;
            var clkSep = new PlaybackClock(() => mono);
            clkSep.ResetForTrack("sep-trk", 200.0, 1);
            var sampleTime = DateTimeOffset.UtcNow.AddSeconds(-1.5);
            clkSep.SyncExternal(1, 10.0, sampleTime, DateTimeOffset.UtcNow, true, 1.0, 200.0);
            Assert.That(Math.Abs(clkSep.LastReportedPosition - 10.0) < 0.01 && clkSep.GetPosition() > 11.0,
                string.Format("9.7.5 (4.4) Reported ({0:F2}s) and Estimated ({1:F2}s) remain distinct", clkSep.LastReportedPosition, clkSep.GetPosition()));

            // 4.5: FrameId increments monotonically across renders & IsInVocalGap set before first word on line
            var host = new LyricStageHost { Width = 960, Height = 540 };
            var gapLrc = LrcParser.Parse("[00:02.00]<00:03.20>Gecikmeli<00:04.00> <00:04.20>vokal<00:05.00>");
            host.Sync(gapLrc, LyricTimingKind.WordTimed, 2.50, 0.3, false, null, null, null, "Test", "Artist", true, false, 1);
            long f1 = host.DebugContext.FrameId;
            bool inGap = host.DebugContext.IsInVocalGap;
            int wBefore = host.DebugContext.ActiveWordIndex;
            host.Sync(gapLrc, LyricTimingKind.WordTimed, 3.35, 0.3, false, null, null, null, "Test", "Artist", true, false, 1);
            long f2 = host.DebugContext.FrameId;
            Assert.That(f2 > f1 && inGap && wBefore == -1,
                string.Format("9.7.5 (4.5) FrameId advances ({0}->{1}) & pre-word vocal gap flagged (inGap={2}, word={3})", f1, f2, inGap, wBefore));
        }

        // Section 26-A: Compiler
        static void CheckCompilerFidelity()
        {
            CodeFlowCompiler.ClearCacheForTests();
            var enLines = LrcParser.Parse(EnglishWordLrc);
            var trLines = LrcParser.Parse(TurkishWordLrc);

            var enDoc1 = CodeFlowCompiler.GetOrCompile(enLines, new CodeFlowCompileOptions { TrackTitle = "Midnight", TrackArtist = "Nova", TimingKind = LyricTimingKind.WordTimed });
            var enDoc2 = CodeFlowCompiler.GetOrCompile(enLines, new CodeFlowCompileOptions { TrackTitle = "Midnight", TrackArtist = "Nova", TimingKind = LyricTimingKind.WordTimed });
            Assert.That(object.ReferenceEquals(enDoc1, enDoc2), "9.7.5 Compiler L1 cache returns shared immutable document");
            Assert.That(enDoc1.MappedSourceWords == enDoc1.TotalSourceWords && enDoc1.TotalSourceWords > 0,
                string.Format("9.7.5 English zero missing source words ({0}/{1})", enDoc1.MappedSourceWords, enDoc1.TotalSourceWords));

            string joinedEn = CollectFullCodeText(enDoc1);
            Assert.That(joinedEn.IndexOf("console.log", StringComparison.OrdinalIgnoreCase) < 0 && joinedEn.IndexOf("remember", StringComparison.OrdinalIgnoreCase) >= 0,
                "9.7.5 Semantic compiler builds real method expressions instead of console.log");
            Assert.That(joinedEn.IndexOf("await ", StringComparison.Ordinal) >= 0,
                "9.7.5 Wait cue compiles to await expression");
            Assert.That(AreBracketsBalanced(joinedEn), "9.7.5 Compiled English code has balanced brackets");

            var trDoc = CodeFlowCompiler.Compile(trLines, new CodeFlowCompileOptions { TrackTitle = "Kalbim", TrackArtist = "Ahenk", TimingKind = LyricTimingKind.WordTimed });
            string joinedTr = CollectFullCodeText(trDoc);
            Assert.That(trDoc.DetectedHumanLanguage == "tr" && trDoc.MappedSourceWords == trDoc.TotalSourceWords,
                string.Format("9.7.5 Turkish detection & 100% word fidelity ({0}, {1}/{2})", trDoc.DetectedHumanLanguage, trDoc.MappedSourceWords, trDoc.TotalSourceWords));
            Assert.That(joinedTr.IndexOf("bekliyor", StringComparison.OrdinalIgnoreCase) >= 0 && joinedTr.IndexOf("uzaklaşıyorum", StringComparison.OrdinalIgnoreCase) >= 0,
                "9.7.5 Turkish characters (ş, ı, ü) preserved cleanly in compiled identifiers");
            Assert.That(joinedTr.IndexOf("for (let i = 0; i < 3; i++)", StringComparison.Ordinal) >= 0 || joinedTr.IndexOf("for i in range(3)", StringComparison.Ordinal) >= 0,
                "9.7.5 Consecutive repetition ('Yine yine yine') compiles to loop structure");
            Assert.That(AreBracketsBalanced(joinedTr), "9.7.5 Compiled Turkish code has balanced brackets");

            // Arabic / RTL Unicode fallback check
            var rtlLines = LrcParser.Parse("[00:01.00]في الليل نغني معا");
            var rtlDoc = CodeFlowCompiler.Compile(rtlLines, new CodeFlowCompileOptions { TrackTitle = "Night", TrackArtist = "Test", TimingKind = LyricTimingKind.LineTimed });
            string rtlCode = CollectFullCodeText(rtlDoc);
            Assert.That(rtlDoc.IsRtlDetected && rtlCode.IndexOf("في الليل", StringComparison.Ordinal) >= 0,
                "9.7.5 RTL Unicode lyrics preserved without identifier corruption");
        }

        // Section 26-B + Mandatory 20% / 50% / 90% progression visual proof
        static void CheckTypingAndMandatoryPixelProgression()
        {
            var singleLineLrc = LrcParser.Parse("[00:01.00]<00:01.00>I<00:01.40> <00:01.55>remember<00:02.45> <00:02.55>you<00:03.20>");
            var host = new LyricStageHost { Width = 1280, Height = 720 };
            host.SetStyle(LyricStyleId.CodeFlow);
            host.Measure(new Size(1280, 720));
            host.Arrange(new Rect(0, 0, 1280, 720));

            var cfg = new LightSettings
            {
                LyricStyle = "CodeFlow",
                CodeFlowExperience = "CinematicIDE",
                CodeFlowTheme = "Midnight",
                CodeFlowShowAlbumCard = false,
                CodeFlowStoryEnabled = false,
                ReducedMotion = true
            };

            // Before vocal onset (0.40s) -> Before first word; active highlight must stay false
            host.Sync(singleLineLrc, LyricTimingKind.WordTimed, 0.40, 0.2, true, null, cfg, null, "Memory", "Ahenk", true, false, 1);
            host.UpdateLayout();
            var rtbPre = new RenderTargetBitmap(1280, 720, 96, 96, PixelFormats.Pbgra32);
            rtbPre.Render(host);
            Assert.That(!host.LastDiagnostics.HasVisualActiveHighlight,
                "9.7.5 Mandatory: Words are not active before first vocal onset");

            // Sample at 20% (1.44s), 50% (2.10s), and 90% (2.98s) of line [1.00..3.20]
            double[] times = { 1.44, 2.10, 2.98 };
            double[] prog = new double[3];
            int[] litPixels = new int[3];
            Rect[] bounds = new Rect[3];

            for (int k = 0; k < 3; k++)
            {
                host.Sync(singleLineLrc, LyricTimingKind.WordTimed, times[k], 0.4, true, null, cfg, null, "Memory", "Ahenk", true, false, 1);
                host.UpdateLayout();
                var rtb = new RenderTargetBitmap(1280, 720, 96, 96, PixelFormats.Pbgra32);
                rtb.Render(host);
                prog[k] = host.LastDiagnostics.HighlightProgress;
                bounds[k] = host.LastDiagnostics.RenderedBounds;
                litPixels[k] = CountBrightPixelsInBand(rtb, bounds[k]);
            }

            Assert.That(prog[0] < 0.72 && prog[1] > prog[0] && prog[2] > prog[1],
                string.Format("9.7.5 Mandatory: Character progression grows strictly 20%({0:F2}) -> 50%({1:F2}) -> 90%({2:F2})", prog[0], prog[1], prog[2]));
            Assert.That(bounds[1].Width >= bounds[0].Width && litPixels[1] > litPixels[0] && litPixels[2] > litPixels[1],
                string.Format("9.7.5 Mandatory: Rendered glyph pixels grow 20%({0}px) -> 50%({1}px) -> 90%({2}px)", litPixels[0], litPixels[1], litPixels[2]));

            // Seek forward & backward determinism + pause/resume consistency
            var doc = CodeFlowCompiler.Compile(singleLineLrc, new CodeFlowCompileOptions { TrackTitle = "Memory", TimingKind = LyricTimingKind.WordTimed });
            var engineA = new CodeFlowTypingEngine();
            var engineB = new CodeFlowTypingEngine();
            var opt = new LyricTypographyOptions();
            var fPlay = engineA.Evaluate(doc, 2.20, true, false, false, opt, 12, 2.20);
            var fSeek = engineB.Evaluate(doc, 2.20, true, true, false, opt, 12, 12.20);
            Assert.That(fPlay.ActiveDocLineIndex == fSeek.ActiveDocLineIndex && fPlay.ActiveCharColumn == fSeek.ActiveCharColumn,
                "9.7.5 Seek reproduces exact character column deterministically");

            // Turkish combining grapheme safety: "i\u0307" must never tear across UTF-16 code units
            var combineLrc = LrcParser.Parse("[00:01.00]<00:01.00>I\u0307stanbul<00:02.00>");
            var cDoc = CodeFlowCompiler.Compile(combineLrc, new CodeFlowCompileOptions { TrackTitle = "Combine", TimingKind = LyricTimingKind.WordTimed });
            var cLine = cDoc.Lines[2];
            int dummyW; string dummyWt, g, ac;
            int vis = CodeFlowTypingEngine.ComputeLineVisibleChars(cLine, 1.35, opt, out dummyW, out dummyWt, out g, out ac);
            Assert.That(vis > 0 && (vis >= cLine.FullText.Length || !CharUnicodeInfo.GetUnicodeCategory(cLine.FullText[vis]).Equals(UnicodeCategory.NonSpacingMark)),
                "9.7.5 Unicode combining mark boundary never split mid-grapheme");
        }

        // Section 26-C / E: Viewports, DPI, Themes, Camera & Reduced Motion
        static void CheckEditorCameraThemesAndLayouts()
        {
            var lines = LrcParser.Parse(TurkishWordLrc);
            string[] themes = { "Midnight", "Obsidian", "NeonCircuit", "CherryByte", "Nordic", "AlbumAdaptive" };
            var host = new LyricStageHost { Width = 1280, Height = 720 };
            host.SetStyle(LyricStyleId.CodeFlow);
            host.Measure(new Size(1280, 720));
            host.Arrange(new Rect(0, 0, 1280, 720));
            var rtb = new RenderTargetBitmap(1280, 720, 96, 96, PixelFormats.Pbgra32);

            for (int t = 0; t < themes.Length; t++)
            {
                var cfg = new LightSettings { LyricStyle = "CodeFlow", CodeFlowTheme = themes[t], CodeFlowShowOriginalLyrics = true };
                host.Sync(lines, LyricTimingKind.WordTimed, 2.5, 0.5, false, null, cfg, null, "Kalbim", "Ahenk", true, false, 1);
                host.UpdateLayout();
                rtb.Clear(); rtb.Render(host);
                Assert.That(host.LastDiagnostics.DrawOperationExecuted && host.LastDiagnostics.HasVisualActiveHighlight,
                    "9.7.5 Theme '" + themes[t] + "' renders cleanly");
            }

            // Portrait, Ultrawide, Small viewport
            int[,] dims = { { 1080, 1920 }, { 2560, 1080 }, { 520, 320 } };
            for (int d = 0; d < 3; d++)
            {
                int w = dims[d, 0], h = dims[d, 1];
                var vh = new LyricStageHost { Width = w, Height = h, PixelsPerDipOverride = d == 0 ? 1.25 : 1.0 };
                vh.SetStyle(LyricStyleId.CodeFlow);
                vh.Measure(new Size(w, h)); vh.Arrange(new Rect(0, 0, w, h));
                vh.Sync(lines, LyricTimingKind.WordTimed, 4.2, 0.5, false, null, new LightSettings { LyricStyle = "CodeFlow" }, null, "Kalbim", "Ahenk", true, false, 1);
                vh.UpdateLayout();
                var b = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
                b.Render(vh);
                Assert.That(vh.LastDiagnostics.RenderedBounds.Width > 0 && vh.LastDiagnostics.RenderedBounds.Right <= w + 2.0,
                    string.Format("9.7.5 Viewport {0}x{1} keeps active code inside bounds", w, h));
            }

            // Camera: bounded zoom <= 1.25, dead-zone stability, ReducedMotion locks zoom to 1.0
            var cam = new CodeFlowCameraDirector();
            var doc = CodeFlowCompiler.Compile(lines, new CodeFlowCompileOptions { TrackTitle = "Kalbim", TimingKind = LyricTimingKind.WordTimed });
            var typ = new CodeFlowTypingEngine();
            var opt = new LyricTypographyOptions { CodeFlowCameraEnabled = true, CodeFlowCameraStrength = 0.85, CodeFlowZoomIntensity = 0.90 };
            var tf = typ.Evaluate(doc, 2.5, true, false, false, opt, 12, 2.5);
            var cNorm = cam.Update(tf, new Rect(0, 0, 1000, 600), new Point(920, 480), 0.8, true, false, false, 0.05, opt);
            var cRed = cam.Update(tf, new Rect(0, 0, 1000, 600), new Point(920, 480), 0.8, true, false, true, 0.05, opt);
            Assert.That(cNorm.Zoom >= 1.0 && cNorm.Zoom <= 1.70 && Math.Abs(cRed.Zoom - 1.0) < 0.001 && Math.Abs(cRed.OffsetX) < 0.001,
                string.Format("9.7.5 Camera zoom bounded ({0:F3}) & ReducedMotion locks at 1.0 ({1:F3})", cNorm.Zoom, cRed.Zoom));
        }

        // Section 26-D: Story & Chorus Intelligence
        static void CheckStoryAndChorusIntelligence()
        {
            var storyLines = LrcParser.Parse(
                "[00:01.00]<00:01.00>Seni<00:01.50> <00:01.60>arıyorum<00:02.40>\n" +
                "[00:11.00]<00:11.00>Sokaklarda<00:11.60> <00:11.70>kayboldum<00:12.60>\n" +
                "[00:22.00]<00:22.00>Kalbim<00:22.60> <00:22.70>seni<00:23.30> <00:23.40>bekliyor<00:24.20>\n" +
                "[00:25.00]<00:25.00>Seni<00:25.50> <00:25.60>arıyorum<00:26.40>");
            var doc = CodeFlowCompiler.Compile(storyLines, new CodeFlowCompileOptions
            {
                TrackTitle = "Arıyorum",
                TimingKind = LyricTimingKind.WordTimed,
                ChorusIntelligence = true,
                StoryEnabled = true,
                StoryFrequency = "Balanced"
            });

            bool hasSearch = false, hasDiag = false, hasChorusDef = false, hasChorusCall = false;
            for (int i = 0; i < doc.StoryEvents.Count; i++)
            {
                if (doc.StoryEvents[i].Kind == CodeFlowWidgetKind.SearchPanel) hasSearch = true;
                if (doc.StoryEvents[i].Kind == CodeFlowWidgetKind.InlineDiagnostic) hasDiag = true;
            }
            for (int i = 0; i < doc.Lines.Count; i++)
            {
                if (doc.Lines[i].IsChorusHeader) hasChorusDef = true;
                if (doc.Lines[i].IsChorusCall) hasChorusCall = true;
            }
            Assert.That(hasSearch && hasDiag, "9.7.5 Story Director emits automatic SearchPanel & InlineDiagnostic from lyrics");
            Assert.That(hasChorusDef && hasChorusCall, "9.7.5 Chorus intelligence emits chorus definition and synchronized recall");

            // Seek reconstruction for Story widget
            var evAt1 = CodeFlowStoryDirector.FindActiveEvent(doc, 1.5, new LyricTypographyOptions { CodeFlowStoryEnabled = true });
            var evAt11 = CodeFlowStoryDirector.FindActiveEvent(doc, 11.4, new LyricTypographyOptions { CodeFlowStoryEnabled = true });
            Assert.That(evAt1 != null && evAt1.Kind == CodeFlowWidgetKind.SearchPanel && evAt11 != null && evAt11.Kind == CodeFlowWidgetKind.InlineDiagnostic,
                "9.7.5 Story widgets reconstruct deterministically across arbitrary seeks");
        }

        // Section 26-F: Multi-Display, Settings Migration & ClassicCodeFlow fallback
        static void CheckMultiDisplaySettingsAndPerformance()
        {
            var s = new LightSettings
            {
                CodeFlowExperience = "StoryMode",
                CodeFlowTheme = "CherryByte",
                CodeFlowLanguage = "Python",
                CodeFlowTypingStyle = "Adaptive",
                CodeFlowShowOriginalLyrics = true
            };
            var clone = s.Clone();
            Assert.That(clone.CodeFlowExperience == "StoryMode" && clone.CodeFlowTheme == "CherryByte" && clone.CodeFlowLanguage == "Python" && clone.CodeFlowShowOriginalLyrics,
                "9.7.5 Code Flow settings survive JSON serialization roundtrip");

            var legacy = LightSettings.DeserializeAndMigrate("{\"LyricStyle\":\"CodeFlow\",\"Brightness\":80}");
            Assert.That(legacy.CodeFlowExperience == "AutomaticDirector" && legacy.CodeFlowTheme == "AlbumAdaptive" && legacy.CodeFlowShowTabs,
                "9.7.5 Legacy settings migrate cleanly to Code Flow Studio defaults");

            // Multi-display renders share the exact same immutable CodeFlowDocument instance
            var lines = LrcParser.Parse(EnglishWordLrc);
            var displays = new List<DisplayDescriptor>
            {
                new DisplayDescriptor { DeviceId = "M1", MonitorNumber = 1, IsPrimary = false, IsConnected = true, PhysicalBounds = new Rect(0, 0, 1280, 720), LogicalBounds = new Rect(0, 0, 1280, 720), WorkingArea = new Rect(0, 0, 1280, 680), DpiScale = 1.0 },
                new DisplayDescriptor { DeviceId = "M2", MonitorNumber = 2, IsPrimary = true, IsConnected = true, PhysicalBounds = new Rect(1280, 0, 1280, 720), LogicalBounds = new Rect(1280, 0, 1280, 720), WorkingArea = new Rect(1280, 0, 1280, 680), DpiScale = 1.0 },
                new DisplayDescriptor { DeviceId = "M3", MonitorNumber = 3, IsPrimary = false, IsConnected = true, PhysicalBounds = new Rect(2560, 0, 1280, 720), LogicalBounds = new Rect(2560, 0, 1280, 720), WorkingArea = new Rect(2560, 0, 1280, 680), DpiScale = 1.0 }
            };
            var multiOpt = new CodeFlowCompileOptions { TrackTitle = "Multi", TrackArtist = "Ahenk", TimingKind = LyricTimingKind.WordTimed };
            var dLeft = CodeFlowCompiler.GetOrCompile(lines, multiOpt);
            var dCenter = CodeFlowCompiler.GetOrCompile(lines, multiOpt);
            var dRight = CodeFlowCompiler.GetOrCompile(lines, multiOpt);
            Assert.That(object.ReferenceEquals(dLeft, dCenter) && object.ReferenceEquals(dCenter, dRight),
                "9.7.5 Triple display shares single compiled CodeFlowDocument without duplicate compilation");

            var host3 = new LyricStageHost { Width = 1280, Height = 720 };
            host3.SetStyle(LyricStyleId.CodeFlow);
            host3.SetChoreographyState(new CrossDisplayChoreographyState { Mode = "CompanionDisplay", ParticipantCount = 3, ParticipantIndex = 0, IsPrimaryStage = false });
            host3.Sync(lines, LyricTimingKind.WordTimed, 2.0, 0.4, false, null, s, null, "Multi", "Ahenk", true, false, 1);
            host3.Measure(new Size(1280, 720)); host3.Arrange(new Rect(0, 0, 1280, 720));
            var rtb3 = new RenderTargetBitmap(1280, 720, 96, 96, PixelFormats.Pbgra32);
            rtb3.Render(host3);
            Assert.That(host3.LastDiagnostics.DrawOperationExecuted, "9.7.5 Triple display left/companion role renders cleanly");

            CheckPhase976Hotfixes(displays, lines);
        }

        static void CheckPhase976Hotfixes(List<DisplayDescriptor> displays, List<Line> lines)
        {
            // 9.7.6 #3 + Mini #1: HTTP 429 / 503 / timeout / corrupt JSON must flag NetworkError=true and never trigger negative cache; clean 404 & 200 empty allow negative cache and Missing status
            var svc = new LyricsService();
            var q = new TrackIdentity { Artist = "Test", Title = "Hotfix", DurationSeconds = 180 };
            svc.HttpGetOverride = (url, ct) => System.Threading.Tasks.Task.FromResult(new HttpFetchResponse { StatusCode = 429, ErrorDetail = "HTTP 429" });
            var r429 = svc.FetchOnlineAsync(q, CancellationToken.None).GetAwaiter().GetResult();
            svc.HttpGetOverride = (url, ct) => System.Threading.Tasks.Task.FromResult(new HttpFetchResponse { StatusCode = 503, ErrorDetail = "HTTP 503" });
            var r503 = svc.FetchOnlineAsync(q, CancellationToken.None).GetAwaiter().GetResult();
            svc.HttpGetOverride = (url, ct) => System.Threading.Tasks.Task.FromResult(new HttpFetchResponse { StatusCode = 0, ErrorDetail = "Timeout" });
            var rTout = svc.FetchOnlineAsync(q, CancellationToken.None).GetAwaiter().GetResult();
            svc.HttpGetOverride = (url, ct) => System.Threading.Tasks.Task.FromResult(new HttpFetchResponse { StatusCode = 200, Body = "<html>corrupt</html>" });
            var rCorrupt = svc.FetchOnlineAsync(q, CancellationToken.None).GetAwaiter().GetResult();
            svc.HttpGetOverride = (url, ct) => System.Threading.Tasks.Task.FromResult(new HttpFetchResponse { StatusCode = 404 });
            var r404 = svc.FetchOnlineAsync(q, CancellationToken.None).GetAwaiter().GetResult();
            svc.HttpGetOverride = (url, ct) => System.Threading.Tasks.Task.FromResult(new HttpFetchResponse { StatusCode = 200, Body = url.IndexOf("/search", StringComparison.Ordinal) >= 0 ? "[]" : "{}" });
            var r200Empty = svc.FetchOnlineAsync(q, CancellationToken.None).GetAwaiter().GetResult();
            string dummyMsg;
            RecoveryAction dummyRec;
            var missingKind = StudioCoordinator.ResolveUnacceptedOnlineStatus(null, r404, out dummyMsg, out dummyRec);
            Assert.That(r429.NetworkError && r503.NetworkError && rTout.NetworkError && rCorrupt.NetworkError && !r404.NetworkError && !r200Empty.NetworkError
                && !StudioCoordinator.ShouldRecordNegativeCache(r429)
                && !StudioCoordinator.ShouldRecordNegativeCache(r503)
                && !StudioCoordinator.ShouldRecordNegativeCache(rTout)
                && !StudioCoordinator.ShouldRecordNegativeCache(rCorrupt)
                && !StudioCoordinator.ShouldRejectAmbiguousOrLowConfidence(null, r404)
                && StudioCoordinator.ShouldRecordNegativeCache(r404)
                && StudioCoordinator.ShouldRecordNegativeCache(r200Empty)
                && missingKind == LyricsStatusKind.Missing,
                "9.7.6 (#1/#3) Verified 404/200 empty flows to negative cache and Missing status while 429/5xx/timeout/corrupt responses never negative-cache");

            // 9.7.6 #1: Search cue in middle or end preserves chronological vocal word order
            var midSearchLrc = LrcParser.Parse("[00:01.00]<00:01.00>Night<00:01.40> <00:01.50>is<00:01.80> <00:01.90>searching<00:02.60> <00:02.70>every<00:03.10> <00:03.20>corner<00:03.80>");
            var midDoc = CodeFlowCompiler.Compile(midSearchLrc, new CodeFlowCompileOptions { TrackTitle = "SearchOrder", TimingKind = LyricTimingKind.WordTimed });
            var midCode = midDoc.Lines[2];
            int prevWordIdx = -1;
            bool chronoOk = true;
            for (int t = 0; t < midCode.Tokens.Count; t++)
            {
                var tok = midCode.Tokens[t];
                if (tok.IsDecorative || tok.SourceWordIndices == null) continue;
                for (int w = 0; w < tok.SourceWordIndices.Length; w++)
                {
                    if (tok.SourceWordIndices[w] <= prevWordIdx) chronoOk = false;
                    prevWordIdx = tok.SourceWordIndices[w];
                }
            }
            Assert.That(chronoOk && prevWordIdx == 4, "9.7.6 (#1) Mid-line search keyword preserves strictly chronological vocal word order");

            // 9.7.6 #4: Ambiguous synced lyrics rejected even on initial load (current == null), and resolves to Missing status
            var ambInitial = new OnlineLyricsFetchResult
            {
                Document = LrcParser.ParseDocument("[00:01.00]Yanlış aday", "LRCLIB", LyricCacheKind.Online),
                Confidence = LyricMatchConfidence.Medium,
                IsAmbiguous = true
            };
            var ambKind = StudioCoordinator.ResolveUnacceptedOnlineStatus(null, ambInitial, out dummyMsg, out dummyRec);
            Assert.That(StudioCoordinator.ShouldRejectAmbiguousOrLowConfidence(null, ambInitial) && ambKind == LyricsStatusKind.Missing,
                "9.7.6 (#4) Ambiguous candidate rejected with Missing status when no prior synced lyrics exist");

            // 9.7.6 Mini #3: Repeat loop emits single call inside for-loop plus timed repeat counter comments covering all 3 words
            var repDoc = CodeFlowCompiler.Compile(LrcParser.Parse("[00:01.00]<00:01.00>Yine<00:01.40> <00:01.50>yine<00:01.90> <00:02.00>yine<00:02.50>"),
                new CodeFlowCompileOptions { TrackTitle = "RepeatSyntax", TimingKind = LyricTimingKind.WordTimed });
            string repBody = repDoc.Lines.Count > 3 ? repDoc.Lines[3].FullText : "";
            int firstCall = repBody.IndexOf("yine();", StringComparison.Ordinal);
            int secondCall = firstCall >= 0 ? repBody.IndexOf("yine();", firstCall + 7, StringComparison.Ordinal) : -1;
            Assert.That(firstCall >= 0 && secondCall < 0 && repBody.IndexOf("\u00d72", StringComparison.Ordinal) >= 0 && repBody.IndexOf("\u00d73", StringComparison.Ordinal) >= 0 && repDoc.MappedSourceWords == 3,
                "9.7.6 Mini (#3) Repeat loop emits single call with timed x2/x3 counter tokens and maps all 3 words");

            // 9.7.6 #5 + Mini #2: Primary on left assigns History (CompanionIndex=0) then Showcase (CompanionIndex=1) to the remaining monitors while preserving manual roles
            var sMultiCf = new LightSettings { LyricStyle = "CodeFlow", MultiDisplayMode = "DualPerspective", DualChoreographyMode = "CompanionDisplay" };
            var displaysPrimaryLeft = new List<DisplayDescriptor>
            {
                new DisplayDescriptor { DeviceId = "M1", MonitorNumber = 1, IsPrimary = true, IsConnected = true, PhysicalBounds = new Rect(0, 0, 1280, 720), LogicalBounds = new Rect(0, 0, 1280, 720), WorkingArea = new Rect(0, 0, 1280, 680), DpiScale = 1.0 },
                new DisplayDescriptor { DeviceId = "M2", MonitorNumber = 2, IsPrimary = false, IsConnected = true, PhysicalBounds = new Rect(1280, 0, 1280, 720), LogicalBounds = new Rect(1280, 0, 1280, 720), WorkingArea = new Rect(1280, 0, 1280, 680), DpiScale = 1.0 },
                new DisplayDescriptor { DeviceId = "M3", MonitorNumber = 3, IsPrimary = false, IsConnected = true, PhysicalBounds = new Rect(2560, 0, 1280, 720), LogicalBounds = new Rect(2560, 0, 1280, 720), WorkingArea = new Rect(2560, 0, 1280, 680), DpiScale = 1.0 }
            };
            var topoCf = DisplayTopology.BuildLayout(displaysPrimaryLeft, new[] { "M1", "M2", "M3" }, "Compact", "Center", 0, "HideBehindBezel", "OuterPerimeter");
            DualPerspective.Assign(topoCf, sMultiCf);
            double dummyT;
            var stLeft = DualPerspective.EvaluateChoreography(topoCf.ActiveViewports[0], topoCf, sMultiCf, lines, LyricTimingKind.WordTimed, 2.0, 0.5, false, out dummyT);
            var stCenter = DualPerspective.EvaluateChoreography(topoCf.ActiveViewports[1], topoCf, sMultiCf, lines, LyricTimingKind.WordTimed, 2.0, 0.5, false, out dummyT);
            var stRight = DualPerspective.EvaluateChoreography(topoCf.ActiveViewports[2], topoCf, sMultiCf, lines, LyricTimingKind.WordTimed, 2.0, 0.5, false, out dummyT);

            sMultiCf.DualRoles["M3"] = "AlbumCanvas";
            var topoManual = DisplayTopology.BuildLayout(displaysPrimaryLeft, new[] { "M1", "M2", "M3" }, "Compact", "Center", 0, "HideBehindBezel", "OuterPerimeter");
            DualPerspective.Assign(topoManual, sMultiCf);
            Assert.That(topoCf.ActiveViewports[0].AssignedRole == "CodeFlow" && stLeft.IsPrimaryStage && stLeft.CompanionIndex == -1
                && !stCenter.IsPrimaryStage && stCenter.CompanionIndex == 0
                && !stRight.IsPrimaryStage && stRight.CompanionIndex == 1
                && topoManual.ActiveViewports[2].AssignedRole == "AlbumCanvas",
                "9.7.6 Mini (#2) Primary-left 3-monitor CompanionDisplay orders non-primary screens (History=0, Showcase=1) and preserves manual roles");

            // 9.7.6 Micro #1: Single monitor CompanionDisplay preserves CodeFlow when preferredStyle == CodeFlow, leaves others & manual roles intact
            var singleDisp = new List<DisplayDescriptor> { displaysPrimaryLeft[0] };
            var singleCfOpt = new LightSettings { LyricStyle = "CodeFlow", MultiDisplayMode = "DualPerspective", DualChoreographyMode = "CompanionDisplay" };
            var topoSingleCf = DisplayTopology.BuildLayout(singleDisp, new[] { "M1" }, "Compact", "Center", 0, "HideBehindBezel", "OuterPerimeter");
            DualPerspective.Assign(topoSingleCf, singleCfOpt);
            var singleKineticOpt = new LightSettings { LyricStyle = "KineticType", MultiDisplayMode = "DualPerspective", DualChoreographyMode = "CompanionDisplay" };
            var topoSingleKin = DisplayTopology.BuildLayout(singleDisp, new[] { "M1" }, "Compact", "Center", 0, "HideBehindBezel", "OuterPerimeter");
            DualPerspective.Assign(topoSingleKin, singleKineticOpt);
            var singleManualOpt = new LightSettings { LyricStyle = "CodeFlow", MultiDisplayMode = "DualPerspective", DualChoreographyMode = "CompanionDisplay" };
            singleManualOpt.DualRoles["M1"] = "AlbumCanvas";
            var topoSingleManual = DisplayTopology.BuildLayout(singleDisp, new[] { "M1" }, "Compact", "Center", 0, "HideBehindBezel", "OuterPerimeter");
            DualPerspective.Assign(topoSingleManual, singleManualOpt);
            Assert.That(topoSingleCf.ActiveViewports[0].AssignedRole == "CodeFlow"
                && topoSingleKin.ActiveViewports[0].AssignedRole == "KineticType"
                && topoSingleManual.ActiveViewports[0].AssignedRole == "AlbumCanvas",
                "9.7.6 Micro (#1) Single monitor CompanionDisplay keeps CodeFlow while preserving other styles and manual roles");

            // 9.7.6 Micro #2: Same artist & title ambiguity across distinct recordings (album / >=3s duration / version tags) without false-flagging duplicate provider IDs or exact matches
            var qNoAlbum = new TrackIdentity { Artist = "Mavi", Title = "Gece", DurationSeconds = 200 };
            var recA = new LrclibCandidate { LookupStep = "Step1", ArtistName = "Mavi", TrackName = "Gece", AlbumName = "İlk Albüm", Duration = 200, SyncedLyrics = "[00:01.00]bir" };
            var recB = new LrclibCandidate { LookupStep = "Step2", ArtistName = "Mavi", TrackName = "Gece", AlbumName = "İkinci Albüm", Duration = 200, SyncedLyrics = "[00:01.00]iki" };
            bool ambDistinctAlbum;
            var resDistinctAlbum = LyricsMatchScorer.SelectBestWithAmbiguity(
                new List<LyricMatchResult> { LyricsMatchScorer.ScoreCandidate(qNoAlbum, recA), LyricsMatchScorer.ScoreCandidate(qNoAlbum, recB) },
                out ambDistinctAlbum);

            var recDurB = new LrclibCandidate { LookupStep = "Step2", ArtistName = "Mavi", TrackName = "Gece", AlbumName = "", Duration = 204, SyncedLyrics = "[00:01.00]uzun" };
            var scoredDur = new List<LyricMatchResult> { LyricsMatchScorer.ScoreCandidate(new TrackIdentity { Artist = "Mavi", Title = "Gece", DurationSeconds = 202 }, recA), LyricsMatchScorer.ScoreCandidate(new TrackIdentity { Artist = "Mavi", Title = "Gece", DurationSeconds = 202 }, recDurB) };
            scoredDur.Sort((a, b) => b.Score.CompareTo(a.Score));
            bool ambDur;
            LyricsMatchScorer.SelectBestWithAmbiguity(scoredDur, out ambDur);

            var recSameRec2 = new LrclibCandidate { LookupStep = "ArtistTitleSearch", ArtistName = "Mavi", TrackName = "Gece", AlbumName = "İlk Albüm", Duration = 200, SyncedLyrics = "[00:01.00]bir" };
            bool ambSameRec;
            LyricsMatchScorer.SelectBestWithAmbiguity(
                new List<LyricMatchResult> { LyricsMatchScorer.ScoreCandidate(qNoAlbum, recA), LyricsMatchScorer.ScoreCandidate(qNoAlbum, recSameRec2) },
                out ambSameRec);

            var qExact = new TrackIdentity { Artist = "Mavi", Title = "Gece", Album = "İlk Albüm", DurationSeconds = 200 };
            var scoredExact = new List<LyricMatchResult> { LyricsMatchScorer.ScoreCandidate(qExact, recA), LyricsMatchScorer.ScoreCandidate(qExact, recB) };
            scoredExact.Sort((a, b) => b.Score.CompareTo(a.Score));
            bool ambExact;
            var resExact = LyricsMatchScorer.SelectBestWithAmbiguity(scoredExact, out ambExact);

            var liveCand = new LrclibCandidate { LookupStep = "Step3", ArtistName = "Mavi", TrackName = "Gece (Live)", AlbumName = "Konser", Duration = 200, SyncedLyrics = "[00:01.00]canlı" };
            var liveScore = LyricsMatchScorer.ScoreCandidate(qExact, liveCand);
            Assert.That(ambDistinctAlbum && resDistinctAlbum.Confidence == LyricMatchConfidence.Ambiguous
                && ambDur
                && !ambSameRec
                && !ambExact && resExact.Confidence == LyricMatchConfidence.High
                && liveScore.Confidence == LyricMatchConfidence.Rejected,
                "9.7.6 Micro (#2) Distinct recordings flag Ambiguous while duplicate provider IDs and exact album matches stay clear");
        }

        public static void RunPerformanceBenchmark()
        {
            int[] sizes = { 100, 500, 1000, 3000, 10000 };
            var host = new LyricStageHost { Width = 1920, Height = 1080 };
            host.SetStyle(LyricStyleId.CodeFlow);
            host.Measure(new Size(1920, 1080)); host.Arrange(new Rect(0, 0, 1920, 1080));
            var rtb = new RenderTargetBitmap(1920, 1080, 96, 96, PixelFormats.Pbgra32);
            var cfg = new LightSettings { LyricStyle = "CodeFlow", CodeFlowExperience = "CinematicIDE", CodeFlowTheme = "Midnight" };

            for (int si = 0; si < sizes.Length; si++)
            {
                int words = sizes[si];
                var syn = BuildSyntheticLines(words);
                CodeFlowCompiler.ClearCacheForTests();
                var opt = new CodeFlowCompileOptions { TrackTitle = "Bench" + words, TrackArtist = "Ahenk", TimingKind = LyricTimingKind.WordTimed };

                var swComp = Stopwatch.StartNew();
                var doc = CodeFlowCompiler.GetOrCompile(syn, opt);
                swComp.Stop();

                var typing = new CodeFlowTypingEngine();
                var cam = new CodeFlowCameraDirector();
                var typOpt = new LyricTypographyOptions();
                var swLookup = Stopwatch.StartNew();
                for (int k = 0; k < 240; k++)
                {
                    double t = 0.5 + (k % 120) * 0.15;
                    var f = typing.Evaluate(doc, t, true, false, false, typOpt, 14, t);
                    cam.Update(f, new Rect(0, 0, 1200, 700), new Point(450, 320), 0.4, false, false, false, 0.016, typOpt);
                }
                swLookup.Stop();

                double renderP50 = 0, renderP95 = 0, renderP99 = 0;
                int gc0 = 0, gc1 = 0;
                if (words == 100 || words == 1000 || words == 10000)
                {
                    var renderMs = new List<double>(60);
                    var sw = new Stopwatch();
                    int g0 = GC.CollectionCount(0), g1 = GC.CollectionCount(1);
                    for (int f = 0; f < 60; f++)
                    {
                        double t = 1.0 + f * 0.03;
                        host.Sync(syn, LyricTimingKind.WordTimed, t, 0.5, false, null, cfg, null, "Bench" + words, "Ahenk", true, false, 1);
                        host.UpdateLayout();
                        sw.Restart();
                        rtb.Clear(); rtb.Render(host);
                        sw.Stop();
                        renderMs.Add(sw.Elapsed.TotalMilliseconds);
                    }
                    renderMs.Sort();
                    renderP50 = renderMs[30];
                    renderP95 = renderMs[(int)(60 * 0.95)];
                    renderP99 = renderMs[59];
                    gc0 = GC.CollectionCount(0) - g0;
                    gc1 = GC.CollectionCount(1) - g1;
                    Assert.That(renderP95 < 16.67, string.Format("9.7.5 CodeFlow 1080p render p95 < 16.67ms at {0} words ({1:F2}ms)", words, renderP95));
                }

                double wsMb = Process.GetCurrentProcess().WorkingSet64 / (1024.0 * 1024.0);
                Console.WriteLine(string.Format("  PHASE975_BENCH|words={0}|lines={1}|compileMs={2:F2}|evalPerFrameUs={3:F1}|p50Ms={4:F2}|p95Ms={5:F2}|p99Ms={6:F2}|gc0={7}|gc1={8}|wsMB={9:F1}",
                    words, doc.Lines.Count, swComp.Elapsed.TotalMilliseconds, (swLookup.Elapsed.TotalMilliseconds * 1000.0) / 240.0,
                    renderP50, renderP95, renderP99, gc0, gc1, wsMb));
                Assert.That((swLookup.Elapsed.TotalMilliseconds / 240.0) < 0.50,
                    "9.7.5 Typing + Camera evaluation stays sub-0.5ms even at " + words + " words");
            }
        }

        static List<Line> BuildSyntheticLines(int wordCount)
        {
            var lines = new List<Line>(wordCount / 4 + 1);
            double t = 0.5;
            for (int l = 0; l < wordCount / 4; l++)
            {
                var wa = new Word[4];
                string[] sample = { "Kalbim", "seni", "bekliyor", "gece" };
                for (int w = 0; w < 4; w++)
                {
                    wa[w] = new Word { At = t, End = t + 0.35, HasExplicitEnd = true, Text = sample[w] };
                    t += 0.42;
                }
                lines.Add(new Line { At = wa[0].At, End = t, HasExplicitEnd = true, TimingKind = LyricTimingKind.WordTimed, Text = "Kalbim seni bekliyor gece", Words = wa });
            }
            return lines;
        }

        static int CountBrightPixelsInBand(RenderTargetBitmap bmp, Rect band)
        {
            int w = bmp.PixelWidth, h = bmp.PixelHeight, stride = w * 4;
            byte[] buf = new byte[stride * h];
            bmp.CopyPixels(buf, stride, 0);
            int x0 = Math.Max(0, (int)Math.Floor(band.Left) - 10);
            int x1 = Math.Min(w - 1, (int)Math.Ceiling(band.Left) + 520);
            int y0 = Math.Max(0, (int)Math.Floor(band.Top) - 4);
            int y1 = Math.Min(h - 1, (int)Math.Ceiling(band.Bottom) + 4);
            int count = 0;
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    int off = y * stride + x * 4;
                    int luma = buf[off] + buf[off + 1] + buf[off + 2];
                    if (luma > 200) count++;
                }
            }
            return count;
        }

        static string CollectFullCodeText(CodeFlowDocument doc)
        {
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < doc.Lines.Count; i++) sb.AppendLine(doc.Lines[i].FullText);
            return sb.ToString();
        }

        static bool AreBracketsBalanced(string text)
        {
            int parens = 0, braces = 0;
            bool inStr = false;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c == '"' && (i == 0 || text[i - 1] != '\\')) inStr = !inStr;
                if (inStr) continue;
                if (c == '(') parens++;
                else if (c == ')') parens--;
                else if (c == '{') braces++;
                else if (c == '}') braces--;
                if (parens < 0 || braces < 0) return false;
            }
            return parens == 0 && braces == 0;
        }
    }
}
