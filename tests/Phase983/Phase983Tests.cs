using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using Ahenk.App;
using Ahenk.Domain;
using Ahenk.Services.Displays;
using Ahenk.Services.Lyrics;
using Ahenk.Services.Media;
using Ahenk.UI.LyricsEngine;
using Ahenk.UI.LyricsEngine.CodeFlow;
using Ahenk.UI.Theme;
using Ahenk.UI.Windows;
using Line = Ahenk.Domain.Line;

namespace Ahenk.Tests
{
    internal static class Phase983Tests
    {
        public static void RunAll()
        {
            TestVersion983();
            TestSpotifyCrashRegressionSuite();
            TestRealSourceWordTimingAnd300msNegativeControl();
            TestLyricsDeduplicationTimingSensitivityAndAmbiguousList();
            TestProductionO1CacheThroughRealRenderer();
            TestDualWheelHexBugfix();
            TestSceneDuplicateDeepCopy();
        }

        static void TestVersion983()
        {
            Assert.That(AppVersionInfo.Version == TestVersionExpectations.CurrentProductVersion, "P983.Version: AppVersionInfo is 10.1.0-preview.2");
        }

        static void TestSpotifyCrashRegressionSuite()
        {
            var svc = new SpotifySessionService(Dispatcher.CurrentDispatcher);
            try
            {
                // 1. Both null (exact real-world paused track switch crash condition!)
                var bothNull = new SpotifySessionService.PlaybackClockSample { HasTimeline = false, HasPlaybackInfo = false };
                bool r1 = svc.ApplyClockSample(bothNull, true, 0);
                Assert.That(!r1 && !svc.IsPlaying, "P983.Spotify: Both null timeline & playback does NOT throw NullReferenceException");

                // 2. Null timeline + valid playback (paused -> play)
                var nullTl = new SpotifySessionService.PlaybackClockSample { HasTimeline = false, HasPlaybackInfo = true, IsPlaying = true, PlaybackRate = 1.0 };
                bool r2 = svc.ApplyClockSample(nullTl, false, 0);
                Assert.That(r2 && svc.IsPlaying, "P983.Spotify: Null timeline + valid playback safely updates IsPlaying without crash");

                // 3. Valid timeline + null playback
                var nullPb = new SpotifySessionService.PlaybackClockSample
                {
                    HasTimeline = true, HasPlaybackInfo = false,
                    PositionSeconds = 12.5, EndTimeSeconds = 219.0, LastUpdatedTime = DateTimeOffset.UtcNow
                };
                bool r3 = svc.ApplyClockSample(nullPb, false, 0);
                Assert.That(r3 && svc.IsPlaying, "P983.Spotify: Valid timeline + null playback preserves previous IsPlaying without crash");

                // 4. Invalid playback speed (0, -1, NaN, Infinity, 99) and negative position/duration
                double[] badRates = new[] { 0.0, -1.0, double.NaN, double.PositiveInfinity, 99.0 };
                for (int i = 0; i < badRates.Length; i++)
                {
                    var bad = new SpotifySessionService.PlaybackClockSample
                    {
                        HasTimeline = true, HasPlaybackInfo = true, IsPlaying = true,
                        PlaybackRate = badRates[i], PositionSeconds = -5.0, EndTimeSeconds = -10.0,
                        LastUpdatedTime = DateTimeOffset.UtcNow.AddSeconds(i + 1)
                    };
                    svc.ApplyClockSample(bad, false, 0);
                }
                Assert.That(true, "P983.Spotify: Invalid speeds & negative position/duration handled safely");

                // 5. Stale generation rejected
                bool staleRes = svc.ApplyClockSample(nullTl, false, 999);
                Assert.That(!staleRes, "P983.Spotify: Stale sessionGeneration callback is rejected");

                // 6. 50 rapid track switches alternating null / valid / paused / playing
                for (int k = 0; k < 50; k++)
                {
                    var smp = new SpotifySessionService.PlaybackClockSample
                    {
                        HasTimeline = (k % 3) != 0,
                        HasPlaybackInfo = (k % 4) != 0,
                        IsPlaying = (k % 2) == 0,
                        PlaybackRate = 1.0,
                        PositionSeconds = (k % 5) * 2.0,
                        EndTimeSeconds = 200.0 + k,
                        LastUpdatedTime = DateTimeOffset.UtcNow.AddMilliseconds(k * 150)
                    };
                    svc.ApplyClockSample(smp, true, 0);
                }
                Assert.That(true, "P983.Spotify: 50 rapid track switches complete with 0 unhandled exceptions");

                // 7. Dispose guard
                svc.Dispose();
                bool afterDispose = svc.ApplyClockSample(nullTl, false, 0);
                Assert.That(!afterDispose, "P983.Spotify: Callback after Dispose safely ignored");
            }
            finally
            {
                svc.Dispose();
            }
        }

        internal static double MeasureFirstVisibleMsForSourceWord(CodeFlowDocument doc, int sourceLineIdx, int sourceWordIdx, double expectedStartSec, int fps, LyricTypographyOptions typo, out bool found)
        {
            found = false;
            CodeFlowLine targetLine = null;
            int targetCharCol = -1;

            for (int li = 0; li < doc.Lines.Count; li++)
            {
                var ln = doc.Lines[li];
                if (ln.IsDecorative || ln.SourceLineIndex != sourceLineIdx) continue;
                for (int ti = 0; ti < ln.Tokens.Count; ti++)
                {
                    var tok = ln.Tokens[ti];
                    if (tok.IsDecorative) continue;
                    if (tok.WordSubSpans != null && tok.WordSubSpans.Count > 0)
                    {
                        for (int s = 0; s < tok.WordSubSpans.Count; s++)
                        {
                            if (tok.WordSubSpans[s].OriginalWordIndex == sourceWordIdx)
                            {
                                targetLine = ln;
                                targetCharCol = tok.StartColInLine + tok.WordSubSpans[s].CharStartInToken + 1;
                                break;
                            }
                        }
                    }
                    else if (tok.OriginalWordIndex == sourceWordIdx)
                    {
                        targetLine = ln;
                        targetCharCol = tok.StartColInLine + 1;
                    }
                    if (targetLine != null) break;
                }
                if (targetLine != null) break;
            }

            if (targetLine == null || targetCharCol <= 0)
                return double.NaN; // MISSING source word!

            double dt = 1.0 / Math.Max(1, fps);
            double probeStart = Math.Max(0.0, expectedStartSec - 0.25);
            double probeEnd = expectedStartSec + 1.50;
            for (double t = probeStart; t <= probeEnd; t += dt)
            {
                int vis = CodeFlowTypingEngine.ComputeCompanionLineVisibleChars(targetLine, t, typo);
                if (vis >= targetCharCol)
                {
                    found = true;
                    return t * 1000.0;
                }
            }
            return double.NaN;
        }

        static void TestRealSourceWordTimingAnd300msNegativeControl()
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
            for (int fi = 0; fi < fpsList.Length; fi++)
            {
                int fps = fpsList[fi];
                double frameTolMs = (1000.0 / fps) + 2.0;
                int missing = 0;
                double maxAbsErr = 0.0;
                for (int w = 0; w < lines[0].Words.Length; w++)
                {
                    double expectedMs = lines[0].Words[w].At * 1000.0;
                    bool found;
                    double actualMs = MeasureFirstVisibleMsForSourceWord(doc, 0, w, lines[0].Words[w].At, fps, typo, out found);
                    if (!found) { missing++; continue; }
                    double err = actualMs - expectedMs;
                    Assert.That(err >= -0.5, string.Format("P983.Timing@{0}fps: Word {1} never reveals early (err={2:F1}ms)", fps, w, err));
                    if (Math.Abs(err) > maxAbsErr) maxAbsErr = Math.Abs(err);
                }
                Assert.That(missing == 0 && maxAbsErr <= frameTolMs,
                    string.Format("P983.Timing@{0}fps: All source words mapped & visible within 1 frame (missing={1}, maxAbsErr={2:F1}ms <= {3:F1}ms)", fps, missing, maxAbsErr, frameTolMs));
            }

            // NEGATIVE CONTROL: Deliberately delay word #1 token by +300ms -> test MUST detect the ~300ms regression!
            for (int li = 0; li < doc.Lines.Count; li++)
            {
                var ln = doc.Lines[li];
                if (ln.IsDecorative) continue;
                for (int ti = 0; ti < ln.Tokens.Count; ti++)
                {
                    var tok = ln.Tokens[ti];
                    if (tok.WordSubSpans != null)
                    {
                        for (int s = 0; s < tok.WordSubSpans.Count; s++)
                            if (tok.WordSubSpans[s].OriginalWordIndex == 1)
                                tok.WordSubSpans[s].RevealStartTime += 0.300;
                    }
                    else if (tok.OriginalWordIndex == 1)
                    {
                        tok.RevealStartTime += 0.300;
                    }
                }
            }
            bool negFound;
            double delayedMs = MeasureFirstVisibleMsForSourceWord(doc, 0, 1, lines[0].Words[1].At, 60, typo, out negFound);
            double detectedLag = delayedMs - (lines[0].Words[1].At * 1000.0);
            Assert.That(negFound && detectedLag >= 285.0,
                string.Format("P983.Timing.NegControl: Deliberate +300ms token delay is caught accurately (detected={0:F1}ms)", detectedLag));
        }

        static void TestLyricsDeduplicationTimingSensitivityAndAmbiguousList()
        {
            string baseLrc = "[00:10.00]First lyric line\n[00:14.00]Second lyric line\n[00:18.00]Third lyric line\n[00:22.00]Fourth lyric line";
            string roundLrc = "[00:10.10]First lyric line\n[00:14.08]Second lyric line\n[00:18.12]Third lyric line\n[00:22.05]Fourth lyric line";
            string shift500Lrc = "[00:10.50]First lyric line\n[00:14.50]Second lyric line\n[00:18.50]Third lyric line\n[00:22.50]Fourth lyric line";
            string shift1250Lrc = "[00:11.25]First lyric line\n[00:15.25]Second lyric line\n[00:19.25]Third lyric line\n[00:23.25]Fourth lyric line";

            var cBase = new LrclibCandidate { TrackName = "Song X", ArtistName = "Artist A", AlbumName = "Album 1", Duration = 200.0, SyncedLyrics = baseLrc };
            var cRound = new LrclibCandidate { TrackName = "Song X", ArtistName = "Artist A", AlbumName = "Album 1", Duration = 200.0, SyncedLyrics = roundLrc };
            var cShift500 = new LrclibCandidate { TrackName = "Song X", ArtistName = "Artist A", AlbumName = "Album 2", Duration = 200.0, SyncedLyrics = shift500Lrc };
            var cShift1250 = new LrclibCandidate { TrackName = "Song X", ArtistName = "Artist A", AlbumName = "Album 2", Duration = 200.0, SyncedLyrics = shift1250Lrc };

            Assert.That(LyricsMatchScorer.AreDuplicateRecordings(cBase, cRound), "P983.Dedup: Small rounding diff (~100ms) merges as duplicate");
            Assert.That(!LyricsMatchScorer.AreDuplicateRecordings(cBase, cShift500), "P983.Dedup: 500ms systematic offset is NOT merged as duplicate");
            Assert.That(!LyricsMatchScorer.AreDuplicateRecordings(cBase, cShift1250), "P983.Dedup: 1250ms systematic offset is NOT merged as duplicate");
        }

        static void TestProductionO1CacheThroughRealRenderer()
        {
            CodeFlowCompiler.ClearCacheForTests();
            var bigLines = new List<Line>(200);
            for (int i = 0; i < 200; i++)
                bigLines.Add(new Line { At = i * 0.5, End = i * 0.5 + 0.4, Text = "One Two Three Four Five", TimingKind = LyricTimingKind.LineTimed });

            var renderer = new CodeFlowEditorRenderer();
            var typo = new LyricTypographyOptions { CodeFlowExperience = "AutomaticDirector" };
            var dv = new DrawingVisual();

            // Simulate production LyricStageHost supplying monotonic LyricsRevision = 1 across 3 displays x 20 frames
            for (int f = 0; f < 20; f++)
            {
                double t = 0.5 + f * 0.1;
                for (int d = 0; d < 3; d++)
                {
                    var ctx = new LyricFrameContext
                    {
                        Lines = bigLines, TimingKind = LyricTimingKind.LineTimed, TrackTitle = "ProdCache", TrackArtist = "AHENK",
                        LyricsRevision = 1, EffectiveLyricTime = t, IsPlaying = true, ActiveLineIndex = 1,
                        Choreography = new CrossDisplayChoreographyState { Mode = "CompanionDisplay", IsPrimaryStage = d == 1, TotalDisplays = 3, DisplayIndex = d, CompanionIndex = d == 1 ? -1 : (d == 0 ? 0 : 1) },
                        Typography = typo
                    };
                    using (var dc = dv.RenderOpen())
                        renderer.Render(dc, 960, 540, ctx, AhenkTokens.DefaultAccent, Colors.MediumPurple, Colors.HotPink);
                }
            }

            Console.WriteLine(string.Format("  [P983 PROD CACHE 3-DISPLAY] Compiles={0} CacheHits={1} FullFingerprintScans={2}",
                CodeFlowCompiler.TotalCompiles, CodeFlowCompiler.TotalCacheHits, CodeFlowCompiler.TotalFullFingerprintScans));
            Assert.That(CodeFlowCompiler.TotalCompiles == 1, "P983.ProdCache: 3 displays x 20 frames compile document exactly ONCE");
            Assert.That(CodeFlowCompiler.TotalCacheHits >= 59, "P983.ProdCache: Subsequent 59 renders hit O(1) cache");
            Assert.That(CodeFlowCompiler.TotalFullFingerprintScans == 0, "P983.ProdCache: Zero full-lyrics fingerprint scans when LyricsRevision > 0");
        }

        static void TestDualWheelHexBugfix()
        {
            var tray = new TrayFlyoutWindow();
            var s = new LightSettings { ColorMode = "Custom", Album = false, ColorCount = 2, CustomColor = "#FF0000", SecondColor = "#0000FF", TrayExpanded = true };
            var snap = new PlaybackSnapshot { Key = "k", Title = "DualWheel", Artist = "AHENK", IsPlaying = true };
            tray.SyncState(snap, s, new List<DisplayDescriptor>());

            // Select secondary wheel (index 1) and enter green HEX -> Primary MUST remain #FF0000, Secondary MUST become #00FF00!
            tray.SelectColorStopForTest(1);
            tray.ApplyHexForTest("#00FF00");
            Assert.That(string.Equals(s.CustomColor, "#FF0000", StringComparison.OrdinalIgnoreCase),
                "P983.DualWheel: Editing Secondary HEX does NOT corrupt Primary (#FF0000 preserved)");
            Assert.That(string.Equals(s.SecondColor, "#00FF00", StringComparison.OrdinalIgnoreCase),
                "P983.DualWheel: Editing Secondary HEX updates Secondary to #00FF00");

            // Close & reopen simulation (SyncState preserves values)
            tray.SyncState(snap, s, new List<DisplayDescriptor>());
            Assert.That(string.Equals(s.CustomColor, "#FF0000", StringComparison.OrdinalIgnoreCase)
                && string.Equals(s.SecondColor, "#00FF00", StringComparison.OrdinalIgnoreCase),
                "P983.DualWheel: Re-sync preserves both colors accurately");
            tray.Close();
        }

        static void TestSceneDuplicateDeepCopy()
        {
            string tmp = Path.Combine(Path.GetTempPath(), "ahenk_p983_dup_" + Guid.NewGuid().ToString("N") + ".json");
            try
            {
                var store = new SceneStore(tmp);
                var s = new LightSettings
                {
                    ColorCount = 5, CustomColor = "#111111", SecondColor = "#222222", Color3 = "#333333", Color4 = "#444444", Color5 = "#555555",
                    Color1Weight = 40, Color2Weight = 25, Color3Weight = 15, Color4Weight = 10, Color5Weight = 10,
                    CustomStopPositions = true, Color1Position = 5, Color5Position = 95
                };
                var orig = store.SaveCustomScene("Orig 5C", "Desc", s);
                var dup = store.DuplicateScene(orig.Id);
                Assert.That(dup != null && dup.ColorCount == 5 && dup.FourthHex == "#444444" && dup.FifthHex == "#555555" && dup.CustomStopPositions,
                    "P983.SceneDup: DuplicateScene copies ColorCount, Color4, Color5 and CustomStopPositions");
                dup.ColorWeights[0] = 99;
                dup.FourthHex = "#AAAAAA";
                Assert.That(Math.Abs(orig.ColorWeights[0] - 40) < 0.01 && orig.FourthHex == "#444444",
                    "P983.SceneDup: Mutating duplicated scene arrays/fields does NOT affect original scene");
            }
            finally { try { if (File.Exists(tmp)) File.Delete(tmp); } catch (Exception) { } }
        }
    }
}
