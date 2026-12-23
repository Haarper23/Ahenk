using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using Ahenk.App;
using Ahenk.Domain;
using Ahenk.Services.Lyrics;
using Ahenk.Services.Media;
using Ahenk.UI.LyricsEngine;
using Ahenk.UI.LyricsEngine.CodeFlow;
using Ahenk.UI.Windows;
using Line = Ahenk.Domain.Line;

namespace Ahenk.Tests
{
    internal static class Phase985Tests
    {
        public static void RunAll()
        {
            TestVersion985();
            TestSpotifyLengthResetAndDurationResolvedOnce();
            TestRealCompiledTimestampAndCommonTimelineWithNegativeControls();
            TestFullSongAndDriftLyricsDeduplication();
            TestSourceAwareTrackCalibrationPersistence();
            TestStageHostInPlaceRevisionInvalidation();
            TestOverlaySelfAvoidanceAndReducedMotionPreservation();
        }

        static void TestVersion985()
        {
            Assert.That(AppVersionInfo.Version == TestVersionExpectations.CurrentProductVersion, "P985.Version: AppVersionInfo is 10.1.0-preview.2");
        }

        static void TestSpotifyLengthResetAndDurationResolvedOnce()
        {
            var svc = new SpotifySessionService(Dispatcher.CurrentDispatcher);
            try
            {
                int resolvedCount = 0;
                double lastResolved = 0;
                svc.DurationResolved += len => { resolvedCount++; lastResolved = len; };

                // Track A: 300s playing
                var trackA = new SpotifySessionService.PlaybackClockSample
                {
                    HasTimeline = true, HasPlaybackInfo = true, IsPlaying = true,
                    PlaybackRate = 1.0, PositionSeconds = 45.0, EndTimeSeconds = 300.0,
                    LastUpdatedTime = DateTimeOffset.UtcNow
                };
                svc.ApplyClockSample(trackA, true, 0);
                Assert.Near(svc.Length, 300.0, 0.01, "P985.Spotify: Track A Length = 300s");

                // Switch to Track B with NULL timeline (paused or playing) -> Length MUST reset to 0 (never carry 300s!)
                var trackBNullTl = new SpotifySessionService.PlaybackClockSample
                {
                    HasTimeline = false, HasPlaybackInfo = true, IsPlaying = true, PlaybackRate = 1.0
                };
                svc.ApplyClockSample(trackBNullTl, true, 0);
                Assert.Near(svc.Length, 0.0, 0.01, "P985.Spotify: Track B with null timeline resets Length to 0 (no 300s leak)");

                // Also test both-null on newTrack -> Length MUST reset to 0
                svc.ApplyClockSample(trackA, true, 0);
                var bothNull = new SpotifySessionService.PlaybackClockSample { HasTimeline = false, HasPlaybackInfo = false };
                svc.ApplyClockSample(bothNull, true, 0);
                Assert.Near(svc.Length, 0.0, 0.01, "P985.Spotify: Track B with both null resets Length to 0");

                // Late timeline arrives for Track B (180s) -> DurationResolved(180) fires ONCE
                var trackBLateTl = new SpotifySessionService.PlaybackClockSample
                {
                    HasTimeline = true, HasPlaybackInfo = true, IsPlaying = true,
                    PlaybackRate = 1.0, PositionSeconds = 1.2, EndTimeSeconds = 180.0,
                    LastUpdatedTime = DateTimeOffset.UtcNow.AddSeconds(2)
                };
                svc.ApplyClockSample(trackBLateTl, false, 0);
                Assert.That(resolvedCount == 1 && Math.Abs(lastResolved - 180.0) < 0.01,
                    "P985.Spotify: Late 180s timeline fires DurationResolved(180) once");

                // Subsequent tick on same generation does NOT duplicate DurationResolved
                trackBLateTl.PositionSeconds = 2.4;
                trackBLateTl.LastUpdatedTime = DateTimeOffset.UtcNow.AddSeconds(3);
                svc.ApplyClockSample(trackBLateTl, false, 0);
                Assert.That(resolvedCount == 1, "P985.Spotify: DurationResolved does not refire on same generation");
            }
            finally { svc.Dispose(); }
        }

        internal struct WordTimingMeasurement
        {
            public int SourceLineIndex;
            public int SourceWordIndex;
            public double SourceStartMs;
            public double CompiledStartMs;
            public double MainFirstVisibleMs;
            public double CompanionFirstVisibleMs;
            public bool FoundInCompiled;
            public bool VisibleInMain;
            public bool VisibleInCompanion;
        }

        internal static List<WordTimingMeasurement> MeasureCommonTimeline(CodeFlowDocument doc, List<Line> sourceLines, int fps, LyricTypographyOptions typo)
        {
            var results = new List<WordTimingMeasurement>();
            var engine = new CodeFlowTypingEngine();
            double dt = 1.0 / Math.Max(1, fps);

            // First locate real compiled start and target char column for every source word
            var targets = new List<WordTimingMeasurement>();
            var targetLines = new List<CodeFlowLine>();
            var targetCols = new List<int>();
            double maxTime = 0.5;

            for (int li = 0; li < sourceLines.Count; li++)
            {
                var src = sourceLines[li];
                if (src.Words == null) continue;
                for (int w = 0; w < src.Words.Length; w++)
                {
                    double srcMs = src.Words[w].At * 1000.0;
                    if (src.Words[w].End > maxTime && !double.IsInfinity(src.Words[w].End)) maxTime = src.Words[w].End;
                    if (src.Words[w].At + 1.0 > maxTime) maxTime = src.Words[w].At + 1.0;

                    CodeFlowLine matchedLine = null;
                    int matchedCol = -1;
                    double compiledStartMs = double.NaN;

                    for (int dl = 0; dl < doc.Lines.Count && matchedLine == null; dl++)
                    {
                        var ln = doc.Lines[dl];
                        if (ln.IsDecorative || ln.SourceLineIndex != li) continue;
                        for (int ti = 0; ti < ln.Tokens.Count; ti++)
                        {
                            var tok = ln.Tokens[ti];
                            if (tok.IsDecorative) continue;
                            if (tok.WordSubSpans != null && tok.WordSubSpans.Count > 0)
                            {
                                for (int s = 0; s < tok.WordSubSpans.Count; s++)
                                {
                                    if (tok.WordSubSpans[s].OriginalWordIndex == w)
                                    {
                                        matchedLine = ln;
                                        matchedCol = tok.StartColInLine + tok.WordSubSpans[s].CharStartInToken + 1;
                                        compiledStartMs = tok.WordSubSpans[s].RevealStartTime * 1000.0;
                                        break;
                                    }
                                }
                            }
                            else if (tok.OriginalWordIndex == w)
                            {
                                matchedLine = ln;
                                matchedCol = tok.StartColInLine + 1;
                                compiledStartMs = tok.RevealStartTime * 1000.0;
                            }
                            if (matchedLine != null) break;
                        }
                    }

                    targets.Add(new WordTimingMeasurement
                    {
                        SourceLineIndex = li,
                        SourceWordIndex = w,
                        SourceStartMs = srcMs,
                        CompiledStartMs = compiledStartMs,
                        FoundInCompiled = matchedLine != null,
                        MainFirstVisibleMs = double.NaN,
                        CompanionFirstVisibleMs = double.NaN
                    });
                    targetLines.Add(matchedLine);
                    targetCols.Add(matchedCol);
                }
            }

            // Advance ONE shared monotonic frame timeline for all words simultaneously (both Main Evaluate & Companion paths)
            for (double t = 0.0; t <= maxTime + 0.5; t += dt)
            {
                var mainFrame = engine.Evaluate(doc, t, true, false, false, typo, 14, t);
                for (int i = 0; i < targets.Count; i++)
                {
                    var m = targets[i];
                    if (!m.FoundInCompiled) continue;
                    var ln = targetLines[i];
                    int col = targetCols[i];

                    if (!m.VisibleInMain)
                    {
                        for (int vl = 0; vl < mainFrame.VisibleLines.Count; vl++)
                        {
                            var st = mainFrame.VisibleLines[vl];
                            if (ReferenceEquals(st.Line, ln) && st.VisibleCharCount >= col)
                            {
                                m.VisibleInMain = true;
                                m.MainFirstVisibleMs = t * 1000.0;
                                break;
                            }
                        }
                    }
                    if (!m.VisibleInCompanion)
                    {
                        int compVis = CodeFlowTypingEngine.ComputeCompanionLineVisibleChars(ln, t, typo);
                        if (compVis >= col)
                        {
                            m.VisibleInCompanion = true;
                            m.CompanionFirstVisibleMs = t * 1000.0;
                        }
                    }
                    targets[i] = m;
                }
            }

            results.AddRange(targets);
            return results;
        }

        static void TestRealCompiledTimestampAndCommonTimelineWithNegativeControls()
        {
            var lines = new List<Line>
            {
                new Line
                {
                    At = 1.000, End = 2.600, HasExplicitEnd = true, TimingKind = LyricTimingKind.WordTimed,
                    Text = "Wake me up inside",
                    Words = new[]
                    {
                        new Word { At = 1.000, End = 1.350, HasExplicitEnd = true, Text = "Wake" },
                        new Word { At = 1.380, End = 1.680, HasExplicitEnd = true, Text = "me" },
                        new Word { At = 1.700, End = 2.000, HasExplicitEnd = true, Text = "up" },
                        new Word { At = 2.050, End = 2.600, HasExplicitEnd = true, Text = "inside" }
                    }
                }
            };
            CodeFlowCompiler.ClearCacheForTests();
            var doc = CodeFlowCompiler.GetOrCompile(lines, new CodeFlowCompileOptions
            {
                TrackTitle = "Bring Me To Life", TrackArtist = "Evanescence",
                CodeLanguage = "TypeScript", Experience = "AutomaticDirector", TimingKind = LyricTimingKind.WordTimed
            });
            var typo = new LyricTypographyOptions { CodeFlowTypingStyle = "CharacterByCharacter" };

            int[] fpsList = new[] { 30, 60, 120, 144 };
            for (int f = 0; f < fpsList.Length; f++)
            {
                int fps = fpsList[f];
                double tolMs = (1000.0 / fps) + 2.0;
                var ms = MeasureCommonTimeline(doc, lines, fps, typo);
                Assert.That(ms.Count == 4, "P985.Sync: Measured all 4 words @" + fps + "fps");
                for (int i = 0; i < ms.Count; i++)
                {
                    var m = ms[i];
                    Assert.That(m.FoundInCompiled && m.VisibleInMain && m.VisibleInCompanion,
                        "P985.Sync: Word " + i + " visible on both Main and Companion @" + fps + "fps");
                    Assert.Near(m.CompiledStartMs, m.SourceStartMs, 1.0,
                        "P985.Sync: Real compiled_start_ms matches source_start_ms for word " + i);
                    double mainErr = m.MainFirstVisibleMs - m.SourceStartMs;
                    double compErr = m.CompanionFirstVisibleMs - m.SourceStartMs;
                    Assert.That(mainErr >= -0.5 && mainErr <= tolMs,
                        string.Format("P985.Sync@{0}fps: Main word {1} err={2:F1}ms within [0, {3:F1}ms]", fps, i, mainErr, tolMs));
                    Assert.Near(mainErr, compErr, 0.5,
                        "P985.Sync: Main & Companion logical visibility identical for word " + i);
                }
            }

            // NEGATIVE CONTROL 1 (+300ms delay on word 1)
            ShiftCompiledWord(doc, 0, 1, +0.300);
            var negLate = MeasureCommonTimeline(doc, lines, 60, typo);
            double lateErr = negLate[1].MainFirstVisibleMs - negLate[1].SourceStartMs;
            Assert.That(lateErr >= 285.0 && Math.Abs(negLate[1].CompiledStartMs - negLate[1].SourceStartMs) >= 295.0,
                string.Format("P985.NegControl.Late: +300ms delay caught (err={0:F1}ms)", lateErr));

            // NEGATIVE CONTROL 2 (-300ms early leak on fresh compiled doc, word 0)
            CodeFlowCompiler.ClearCacheForTests();
            var docEarly = CodeFlowCompiler.GetOrCompile(lines, new CodeFlowCompileOptions
            {
                TrackTitle = "Bring Me To Life", TrackArtist = "Evanescence",
                CodeLanguage = "TypeScript", Experience = "AutomaticDirector", TimingKind = LyricTimingKind.WordTimed
            });
            ShiftCompiledWord(docEarly, 0, 0, -0.300);
            var negEarly = MeasureCommonTimeline(docEarly, lines, 60, typo);
            double earlyErr = negEarly[0].MainFirstVisibleMs - negEarly[0].SourceStartMs;
            Assert.That(earlyErr <= -280.0,
                string.Format("P985.NegControl.Early: -300ms early leak caught (err={0:F1}ms)", earlyErr));
        }

        static void ShiftCompiledWord(CodeFlowDocument doc, int srcLine, int srcWord, double deltaSec)
        {
            for (int li = 0; li < doc.Lines.Count; li++)
            {
                var ln = doc.Lines[li];
                if (ln.IsDecorative || ln.SourceLineIndex != srcLine) continue;
                for (int ti = 0; ti < ln.Tokens.Count; ti++)
                {
                    var tok = ln.Tokens[ti];
                    if (tok.WordSubSpans != null)
                    {
                        for (int s = 0; s < tok.WordSubSpans.Count; s++)
                            if (tok.WordSubSpans[s].OriginalWordIndex == srcWord)
                            {
                                tok.WordSubSpans[s].RevealStartTime = Math.Max(0, tok.WordSubSpans[s].RevealStartTime + deltaSec);
                                tok.WordSubSpans[s].RevealEndTime = Math.Max(tok.WordSubSpans[s].RevealStartTime + 0.05, tok.WordSubSpans[s].RevealEndTime + deltaSec);
                                if (tok.WordSubSpans[s].RevealStartTime < tok.RevealStartTime) tok.RevealStartTime = tok.WordSubSpans[s].RevealStartTime;
                                if (tok.RevealStartTime < ln.RevealStartTime) ln.RevealStartTime = tok.RevealStartTime;
                                if (tok.RevealStartTime < ln.StartTime) ln.StartTime = tok.RevealStartTime;
                                if (deltaSec < 0)
                                {
                                    for (int pt = 0; pt < ti; pt++)
                                        if (ln.Tokens[pt].IsDecorative && ln.Tokens[pt].RevealStartTime > tok.RevealStartTime)
                                            ln.Tokens[pt].RevealStartTime = tok.RevealStartTime;
                                }
                            }
                    }
                    else if (tok.OriginalWordIndex == srcWord)
                    {
                        tok.RevealStartTime = Math.Max(0, tok.RevealStartTime + deltaSec);
                        tok.RevealEndTime = Math.Max(tok.RevealStartTime + 0.05, tok.RevealEndTime + deltaSec);
                        if (tok.RevealStartTime < ln.RevealStartTime) ln.RevealStartTime = tok.RevealStartTime;
                        if (tok.RevealStartTime < ln.StartTime) ln.StartTime = tok.RevealStartTime;
                        if (deltaSec < 0)
                        {
                            for (int pt = 0; pt < ti; pt++)
                                if (ln.Tokens[pt].IsDecorative && ln.Tokens[pt].RevealStartTime > tok.RevealStartTime)
                                    ln.Tokens[pt].RevealStartTime = tok.RevealStartTime;
                        }
                    }
                }
            }
        }

        static void TestFullSongAndDriftLyricsDeduplication()
        {
            // 20-line song where lines 0..12 match exactly, but lines 14..19 drift by +1.0s (previously missed by 12-line cap!)
            var sbA = new System.Text.StringBuilder();
            var sbB = new System.Text.StringBuilder();
            for (int i = 0; i < 20; i++)
            {
                double tA = 10.0 + i * 3.0;
                double tB = i < 14 ? tA : (tA + 1.10);
                sbA.AppendFormat("[00:{0:00.00}]Lyric line number {1}\n", tA, i);
                sbB.AppendFormat("[00:{0:00.00}]Lyric line number {1}\n", tB, i);
            }
            var cA = new LrclibCandidate { TrackName = "Drift Song", ArtistName = "Artist", AlbumName = "Album", Duration = 180, SyncedLyrics = sbA.ToString() };
            var cB = new LrclibCandidate { TrackName = "Drift Song", ArtistName = "Artist", AlbumName = "Album", Duration = 180, SyncedLyrics = sbB.ToString() };
            Assert.That(!LyricsMatchScorer.AreDuplicateRecordings(cA, cB),
                "P985.Dedup: Tail drift after line 14 (on 20-line song) is caught and NOT falsely merged");
        }

        static void TestSourceAwareTrackCalibrationPersistence()
        {
            string tmpDir = Path.Combine(Path.GetTempPath(), "ahenk_p985_cache_" + Guid.NewGuid().ToString("N"));
            try
            {
                var store = new LyricsCacheStore(tmpDir);
                var track = new TrackIdentity { Artist = "Evanescence", Title = "Bring Me To Life", DurationSeconds = 235 };
                Assert.That(store.SetTrackOffsetMs(track, 220, "lrclib-rec-101"), "P985.Calib: Source-scoped offset saved");
                Assert.That(store.GetTrackOffsetMs(track, "lrclib-rec-101") == 220, "P985.Calib: Same source retrieves +220ms");
                Assert.That(store.GetTrackOffsetMs(track, "lrclib-rec-202") == 0, "P985.Calib: Different source does NOT inherit old +220ms offset");
            }
            finally { try { if (Directory.Exists(tmpDir)) Directory.Delete(tmpDir, true); } catch (Exception) { } }
        }

        static void TestStageHostInPlaceRevisionInvalidation()
        {
            var host = new LyricStageHost { Width = 640, Height = 360 };
            host.SetStyle(LyricStyleId.CodeFlow);
            var lines = new List<Line>
            {
                new Line { At = 1.0, End = 3.0, Text = "Original lyric text", TimingKind = LyricTimingKind.LineTimed }
            };
            var settings = new LightSettings { LyricStyle = "CodeFlow" };
            CodeFlowCompiler.ClearCacheForTests();

            host.Sync(lines, LyricTimingKind.LineTimed, 1.5, 0.4, false, null, settings, null, "RevTest", "AHENK", true, false);
            host.Measure(new Size(640, 360));
            host.Arrange(new Rect(0, 0, 640, 360));
            host.UpdateLayout();
            var rtb1 = new System.Windows.Media.Imaging.RenderTargetBitmap(640, 360, 96, 96, PixelFormats.Pbgra32);
            rtb1.Render(host);
            long compiles1 = CodeFlowCompiler.TotalCompiles;

            // In-place mutation on SAME List<Line> reference and SAME Count -> LyricStageHost MUST bump revision!
            lines[0].Text = "Mutated lyric text";
            lines[0].At = 1.25;
            host.Sync(lines, LyricTimingKind.LineTimed, 1.5, 0.4, false, null, settings, null, "RevTest", "AHENK", true, false);
            host.UpdateLayout();
            var rtb2 = new System.Windows.Media.Imaging.RenderTargetBitmap(640, 360, 96, 96, PixelFormats.Pbgra32);
            rtb2.Render(host);
            Assert.That(compiles1 >= 1 && CodeFlowCompiler.TotalCompiles >= compiles1 + 1,
                string.Format("P985.StageRev: In-place mutation on same List<Line> reference triggers recompile (c1={0}, c2={1})", compiles1, CodeFlowCompiler.TotalCompiles));
        }

        static void TestOverlaySelfAvoidanceAndReducedMotionPreservation()
        {
            var ov = new OverlayWindow();
            ov.SetStudioSelfAvoidance(true);
            Assert.That(ov.IsStudioSelfAvoidanceActive, "P985.Overlay: Studio self-avoidance suppresses desktop lyrics");
            ov.SetStudioSelfAvoidance(false);
            Assert.That(!ov.IsStudioSelfAvoidanceActive, "P985.Overlay: Studio self-avoidance restores desktop lyrics on focus loss");
            ov.Close();

            // SceneStore must preserve BOTH ReducedMotion=false AND ReducedMotion=true across Pure/Neon switches!
            string tmp = Path.Combine(Path.GetTempPath(), "ahenk_p985_rm_" + Guid.NewGuid().ToString("N") + ".json");
            try
            {
                var store = new SceneStore(tmp);
                var sFalse = new LightSettings { ReducedMotion = false };
                SceneStore.ApplyScene(store.FindById("theme-pure"), sFalse, null); // theme-pure has ReducedMotion=true
                Assert.That(!sFalse.ReducedMotion, "P985.ThemeRM: Applying theme-pure does NOT overwrite user's ReducedMotion=false");

                var sTrue = new LightSettings { ReducedMotion = true };
                SceneStore.ApplyScene(store.FindById("theme-neon-pulse"), sTrue, null); // theme-neon-pulse has ReducedMotion=false
                Assert.That(sTrue.ReducedMotion, "P985.ThemeRM: Applying theme-neon-pulse does NOT overwrite user's ReducedMotion=true");
            }
            finally { try { if (File.Exists(tmp)) File.Delete(tmp); } catch (Exception) { } }
        }
    }
}
