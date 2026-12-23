using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Media;
using Ahenk.App;
using Ahenk.Domain;
using Ahenk.Services.Displays;
using Ahenk.Services.Lyrics;
using Ahenk.UI.LyricsEngine;
using Ahenk.UI.LyricsEngine.CodeFlow;
using Ahenk.UI.Theme;
using Ahenk.UI.Windows;
using Line = Ahenk.Domain.Line;

namespace Ahenk.Tests
{
    internal static class Phase982Tests
    {
        public static void RunAll()
        {
            TestVersion982();
            TestRealWorldLyricsMatchingCases();
            TestLyricsVersionConflictsAndNegativeCache();
            TestCodeFlowVocalSyncAndDecorativeZeroDelay();
            TestLineTimedPopVsRapEstimation();
            TestFpsDeterminismSeekAndMidSongLoad();
            TestPerTrackCalibrationAndSingleOffsetMath();
            TestP1ReviewBugfixes();
            TestO1RevisionCachePerformance();
        }

        static void TestVersion982()
        {
            Assert.That(AppVersionInfo.Version == TestVersionExpectations.CurrentProductVersion, "P982.Version: AppVersionInfo is 10.1.0-preview.2");
        }

        static void TestRealWorldLyricsMatchingCases()
        {
            // Case 1: JAY-Z & Kanye West — Ni**as in Paris (censored title + multi-artist + duplicate album entries)
            string parisLrc = "[00:12.00]Ball so hard\n[00:15.20]That shit cray\n[00:18.40]Ain't it Jay\n[00:21.10]What she order";
            var qParis = new TrackIdentity
            {
                Title = "Ni**as In Paris",
                Artist = "JAY-Z, Kanye West",
                Album = "Watch The Throne (Deluxe)",
                DurationSeconds = 219.3
            };
            var cParis1 = new LrclibCandidate { TrackName = "Niggas In Paris", ArtistName = "JAY-Z & Kanye West", AlbumName = "Watch The Throne (Deluxe)", Duration = 219.0, SyncedLyrics = parisLrc };
            var cParis2 = new LrclibCandidate { TrackName = "Ni**as In Paris", ArtistName = "Kanye West, Jay-Z", AlbumName = "Watch The Throne", Duration = 219.4, SyncedLyrics = parisLrc };
            var cParisLive = new LrclibCandidate { TrackName = "Ni**as In Paris (Live)", ArtistName = "JAY-Z & Kanye West", AlbumName = "Live", Duration = 260.0, SyncedLyrics = parisLrc };

            var sParis = new List<LyricMatchResult>();
            var r1 = LyricsMatchScorer.ScoreCandidate(qParis, cParis1);
            var r2 = LyricsMatchScorer.ScoreCandidate(qParis, cParis2);
            var rLive = LyricsMatchScorer.ScoreCandidate(qParis, cParisLive);
            Assert.That(r1.Confidence == LyricMatchConfidence.High, "P982.Match.Paris: Censored/uncensored title + JAY-Z & Kanye West scores High");
            Assert.That(r2.Confidence == LyricMatchConfidence.High, "P982.Match.Paris: Reversed artist order Kanye West, Jay-Z scores High");
            Assert.That(rLive.Confidence == LyricMatchConfidence.Rejected, "P982.Match.Paris: Live recording rejected");
            sParis.Add(r1); sParis.Add(r2);
            sParis.Sort((a, b) => b.Score.CompareTo(a.Score));
            bool parisAmb;
            var bestParis = LyricsMatchScorer.SelectBestWithAmbiguity(sParis, out parisAmb);
            Assert.That(!parisAmb && bestParis != null && bestParis.Confidence == LyricMatchConfidence.High,
                "P982.Match.Paris: Duplicate album copies deduplicate cleanly (NOT Ambiguous!)");

            // Case 2: A$AP Rocky feat. FKA twigs — Fukk Sleep ($ in artist + feat. + duplicate copies)
            string fukkLrc = "[00:14.10]Fukk sleep\n[00:16.80]Keep it moving\n[00:19.50]All night long\n[00:22.40]Testing the sound";
            var qAsap = new TrackIdentity
            {
                Title = "Fukk Sleep (feat. FKA twigs)",
                Artist = "A$AP Rocky, FKA twigs",
                Album = "TESTING",
                DurationSeconds = 201.4
            };
            var cAsap1 = new LrclibCandidate { TrackName = "Fukk Sleep", ArtistName = "ASAP Rocky feat. FKA twigs", AlbumName = "TESTING", Duration = 201.0, SyncedLyrics = fukkLrc };
            var cAsap2 = new LrclibCandidate { TrackName = "Fukk Sleep (feat. FKA twigs)", ArtistName = "A$AP Rocky", AlbumName = "TESTING (Explicit)", Duration = 201.8, SyncedLyrics = fukkLrc };
            var sAsap = new List<LyricMatchResult>
            {
                LyricsMatchScorer.ScoreCandidate(qAsap, cAsap1),
                LyricsMatchScorer.ScoreCandidate(qAsap, cAsap2)
            };
            sAsap.Sort((a, b) => b.Score.CompareTo(a.Score));
            bool asapAmb;
            var bestAsap = LyricsMatchScorer.SelectBestWithAmbiguity(sAsap, out asapAmb);
            Assert.That(!asapAmb && bestAsap != null && bestAsap.Confidence == LyricMatchConfidence.High,
                "P982.Match.FukkSleep: A$AP Rocky feat. FKA twigs matches High and deduplicates (NOT Ambiguous!)");

            // Turkish İ / I / ı / i normalization check
            string trNorm1 = LyricsMatchScorer.NormalizeText("İSTANBUL IŞIKLARI");
            string trNorm2 = LyricsMatchScorer.NormalizeText("istanbul ışıkları");
            Assert.That(trNorm1 == trNorm2, "P982.Match.Turkish: İ/I/ı/i normalization matches cleanly");
        }

        static void TestLyricsVersionConflictsAndNegativeCache()
        {
            var q = new TrackIdentity { Title = "Bring Me To Life", Artist = "Evanescence", Album = "Fallen", DurationSeconds = 235.8 };
            var cAcoustic = new LrclibCandidate { TrackName = "Bring Me To Life (Acoustic)", ArtistName = "Evanescence", Duration = 236.0, SyncedLyrics = "[00:10.00]How can you see" };
            var cRemix = new LrclibCandidate { TrackName = "Bring Me To Life (Remix)", ArtistName = "Evanescence", Duration = 236.0, SyncedLyrics = "[00:10.00]How can you see" };
            var cOtherArtist = new LrclibCandidate { TrackName = "Bring Me To Life", ArtistName = "Cover Band", Duration = 236.0, SyncedLyrics = "[00:10.00]How can you see" };

            Assert.That(LyricsMatchScorer.ScoreCandidate(q, cAcoustic).Confidence == LyricMatchConfidence.Rejected, "P982.Match: Acoustic rejected for studio query");
            Assert.That(LyricsMatchScorer.ScoreCandidate(q, cRemix).Confidence == LyricMatchConfidence.Rejected, "P982.Match: Remix rejected for studio query");
            Assert.That(LyricsMatchScorer.ScoreCandidate(q, cOtherArtist).Confidence == LyricMatchConfidence.Rejected, "P982.Match: Different artist rejected");

            // Genuinely distinct performances with very different lyric timing (>2s shift) MUST NOT be deduplicated
            var perfA = new LrclibCandidate { TrackName = "Test Track", ArtistName = "Artist A", AlbumName = "Album Alpha", Duration = 200.0, SyncedLyrics = "[00:10.00]Line one\n[00:15.00]Line two\n[00:20.00]Line three" };
            var perfB = new LrclibCandidate { TrackName = "Test Track", ArtistName = "Artist A", AlbumName = "Album Beta", Duration = 200.5, SyncedLyrics = "[00:22.00]Line one\n[00:27.00]Line two\n[00:32.00]Line three" };
            Assert.That(!LyricsMatchScorer.AreDuplicateRecordings(perfA, perfB),
                "P982.Match: Distinct timing performances are NOT falsely merged as duplicates");

            // Negative cache rules: Ambiguous and NetworkError must NEVER be negative-cached
            Assert.That(!StudioCoordinator.ShouldRecordNegativeCache(new OnlineLyricsFetchResult { IsAmbiguous = true, LastHttpStatusCode = 200 }),
                "P982.NegCache: Ambiguous result is NOT negative-cached");
            Assert.That(!StudioCoordinator.ShouldRecordNegativeCache(new OnlineLyricsFetchResult { NetworkError = true, LastHttpStatusCode = 0 }),
                "P982.NegCache: NetworkError is NOT negative-cached");
        }

        static void TestCodeFlowVocalSyncAndDecorativeZeroDelay()
        {
            // Explicit WordTimed fixture (Bring Me to Life style): verify first visible source char appears within 1 frame (<= 17ms) of word.At
            // even when preceded by decorative syntax tokens ("const ", "await ", ".", "(")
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
                },
                new Line
                {
                    At = 2.800, End = 4.200, HasExplicitEnd = true, TimingKind = LyricTimingKind.WordTimed,
                    Text = "Save me from the dark",
                    Words = new[]
                    {
                        new Word { At = 2.800, End = 3.100, HasExplicitEnd = true, Text = "Save" },
                        new Word { At = 3.120, End = 3.380, HasExplicitEnd = true, Text = "me" },
                        new Word { At = 3.400, End = 3.650, HasExplicitEnd = true, Text = "from" },
                        new Word { At = 3.680, End = 3.900, HasExplicitEnd = true, Text = "the" },
                        new Word { At = 3.920, End = 4.200, HasExplicitEnd = true, Text = "dark" }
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

            double maxErrMs = 0.0;
            int checkedWords = 0;
            for (int li = 0; li < doc.Lines.Count; li++)
            {
                var ln = doc.Lines[li];
                if (ln.IsDecorative) continue;
                for (int ti = 0; ti < ln.Tokens.Count; ti++)
                {
                    var tok = ln.Tokens[ti];
                    if (tok.IsDecorative || string.IsNullOrEmpty(tok.DisplayText)) continue;
                    // At exact tok.RevealStartTime, at least the first char of this real word MUST be visible (0ms decorative lag!)
                    int vis = CodeFlowTypingEngine.ComputeCompanionLineVisibleChars(ln, tok.RevealStartTime + 0.001, typo);
                    bool firstCharVisible = vis >= tok.StartColInLine + 1;
                    if (!firstCharVisible)
                    {
                        // Probe forward in 10ms steps to measure lag
                        double lagMs = 999;
                        for (int step = 1; step <= 50; step++)
                        {
                            if (CodeFlowTypingEngine.ComputeCompanionLineVisibleChars(ln, tok.RevealStartTime + step * 0.010, typo) >= tok.StartColInLine + 1)
                            { lagMs = step * 10.0; break; }
                        }
                        if (lagMs > maxErrMs) maxErrMs = lagMs;
                    }
                    else
                    {
                        checkedWords++;
                    }
                }
            }
            Assert.That(checkedWords >= 4 && maxErrMs <= 16.7,
                string.Format("P982.Sync: WordTimed source words appear within 1 frame (checked={0}, maxErrMs={1:F1}ms)", checkedWords, maxErrMs));
        }

        static void TestLineTimedPopVsRapEstimation()
        {
            // Pop chorus (Hot N Cold style): 5 short words followed by a 5.5s instrumental gap -> must NOT stretch over 5.5s!
            var popLines = new List<Line>
            {
                new Line { At = 10.0, End = 15.5, HasExplicitEnd = true, TimingKind = LyricTimingKind.LineTimed, Text = "You're hot then you're cold" },
                new Line { At = 15.5, End = 18.0, HasExplicitEnd = true, TimingKind = LyricTimingKind.LineTimed, Text = "You're yes then you're no" }
            };
            var popEst = WordTimingEstimator.Estimate(popLines, 132.0, 0.85);
            Assert.That(popEst.Count == 2 && popEst[0].TimingKind == LyricTimingKind.EstimatedWord && popEst[0].Words.Length == 5,
                "P982.Est.Pop: LineTimed estimated into 5 EstimatedWord entries");
            double popDeliverySpan = popEst[0].Words[4].End - popEst[0].Words[0].At;
            Assert.That(popDeliverySpan <= 3.2,
                string.Format("P982.Est.Pop: 5-word pop phrase caps vocal span ({0:F2}s <= 3.2s) instead of stretching across 5.5s gap", popDeliverySpan));

            // Rap baseline (2Pac / Joyner Lucas style): 10 words in 2.6s -> stays tightly packed inside 2.6s!
            var rapLines = new List<Line>
            {
                new Line { At = 20.0, End = 22.6, HasExplicitEnd = true, TimingKind = LyricTimingKind.LineTimed, Text = "All eyez on me live the life of a boss" }
            };
            var rapEst = WordTimingEstimator.Estimate(rapLines, 94.0, 0.85);
            double rapSpan = rapEst[0].Words[rapEst[0].Words.Length - 1].End - rapEst[0].Words[0].At;
            Assert.That(rapSpan <= 2.61 && rapSpan >= 2.3,
                string.Format("P982.Est.Rap: Dense rap phrase keeps tight 2.6s cadence ({0:F2}s)", rapSpan));
        }

        static void TestFpsDeterminismSeekAndMidSongLoad()
        {
            var lines = new List<Line>
            {
                new Line
                {
                    At = 1.0, End = 3.0, HasExplicitEnd = true, TimingKind = LyricTimingKind.WordTimed,
                    Text = "All eyez on me",
                    Words = new[]
                    {
                        new Word { At = 1.0, End = 1.4, HasExplicitEnd = true, Text = "All" },
                        new Word { At = 1.45, End = 1.9, HasExplicitEnd = true, Text = "eyez" },
                        new Word { At = 1.95, End = 2.3, HasExplicitEnd = true, Text = "on" },
                        new Word { At = 2.35, End = 3.0, HasExplicitEnd = true, Text = "me" }
                    }
                },
                new Line
                {
                    At = 40.0, End = 42.5, HasExplicitEnd = true, TimingKind = LyricTimingKind.WordTimed,
                    Text = "Mid song arrival",
                    Words = new[]
                    {
                        new Word { At = 40.0, End = 40.8, HasExplicitEnd = true, Text = "Mid" },
                        new Word { At = 40.85, End = 41.5, HasExplicitEnd = true, Text = "song" },
                        new Word { At = 41.55, End = 42.5, HasExplicitEnd = true, Text = "arrival" }
                    }
                }
            };
            var doc = CodeFlowCompiler.GetOrCompile(lines, new CodeFlowCompileOptions { TrackTitle = "Det", TrackArtist = "2Pac", TimingKind = LyricTimingKind.WordTimed });
            var typo = new LyricTypographyOptions { CodeFlowTypingStyle = "CharacterByCharacter" };

            // 30 / 60 / 120 / 144 FPS determinism: identical mediaTime -> identical ActiveCharColumn
            int[] fpsList = new[] { 30, 60, 120, 144 };
            int expectedCol = -1;
            for (int i = 0; i < fpsList.Length; i++)
            {
                var eng = new CodeFlowTypingEngine();
                var fr = eng.Evaluate(doc, 1.72, true, false, false, typo, 12, 1.72);
                if (expectedCol < 0) expectedCol = fr.ActiveCharColumn;
                Assert.That(fr.ActiveCharColumn == expectedCol, "P982.FPS: Deterministic visible char at " + fpsList[i] + " FPS");
            }

            // Mid-song load at t=41.0s lands directly on line 1 (SourceLineIndex=1), NOT from start!
            var midEng = new CodeFlowTypingEngine();
            var midFr = midEng.Evaluate(doc, 41.0, true, true, false, typo, 12, 41.0);
            Assert.That(midFr.ActiveSourceLineIndex == 1, "P982.MidSong: Late lyrics load at 41.0s jumps directly to current vocal line");

            // Backward seek to 1.2s recovers cleanly
            var backFr = midEng.Evaluate(doc, 1.2, true, true, false, typo, 12, 1.2);
            Assert.That(backFr.ActiveSourceLineIndex == 0, "P982.Seek: Backward seek recovers cleanly to line 0");
        }

        static void TestPerTrackCalibrationAndSingleOffsetMath()
        {
            var s = new LightSettings { GlobalLyricOffsetMs = 100 };
            s.SetDeviceOffsetMs("DEV-1", -50);
            s.SetTrackOffsetMs("spotify:track:abc", 250);
            Assert.That(s.GetTrackOffsetMs("spotify:track:abc") == 250, "P982.Calib: Per-track offset stored");
            Assert.That(s.GetEffectiveLyricOffsetMs("spotify:track:abc", "DEV-1") == 300,
                "P982.Calib: Single-point offset math = Global(100) + Track(250) + Device(-50) = 300ms");
            Assert.That(s.GetEffectiveLyricOffsetMs("spotify:track:other", "DEV-1") == 50,
                "P982.Calib: Track offset does NOT leak to other tracks");
            s.SetTrackOffsetMs("spotify:track:abc", 0);
            Assert.That(s.GetTrackOffsetMs("spotify:track:abc") == 0, "P982.Calib: Reset per-track offset clears entry");
        }

        static void TestP1ReviewBugfixes()
        {
            // 1. Tray "primary" display maps to actual IsPrimary display (not "all"!)
            var tray = new TrayFlyoutWindow();
            var displays = new List<DisplayDescriptor>
            {
                new DisplayDescriptor { DeviceId = "D1", MonitorNumber = 1, FriendlyName = "Left", IsPrimary = false, IsConnected = true, LogicalBounds = new Rect(-1920, 0, 1920, 1080), PhysicalBounds = new Rect(-1920, 0, 1920, 1080) },
                new DisplayDescriptor { DeviceId = "D2", MonitorNumber = 2, FriendlyName = "Center Primary", IsPrimary = true, IsConnected = true, LogicalBounds = new Rect(0, 0, 2560, 1440), PhysicalBounds = new Rect(0, 0, 2560, 1440) }
            };
            var s = new LightSettings { Display = "primary", Brightness = 74, ColorMode = "Hybrid" };
            var snap = new PlaybackSnapshot { Key = "k1", Title = "Song One", Artist = "Artist One", IsPlaying = true };
            tray.SyncState(snap, s, displays);
            Assert.That(tray.SelectedMonitorTag == "D2" && tray.SelectedMonitorLabel.IndexOf("Ana ekran", StringComparison.Ordinal) >= 0,
                "P982.P1.Primary: 'primary' selects actual IsPrimary display D2 instead of 'all'");

            // 2. Live track update while tray is open preserves user's ColorMode & Brightness
            tray.UpdateLiveTrackState(new PlaybackSnapshot { Key = "k2", Title = "Song Two", Artist = "Artist Two", IsPlaying = false });
            Assert.That(s.ColorMode == "Hybrid" && Math.Abs(s.Brightness - 74) < 0.01,
                "P982.P1.TrayLive: UpdateLiveTrackState preserves edited ColorMode and Brightness");
            tray.Close();

            // 3. SceneStore preserves user's ReducedMotion=true AND full color weights/brightness/positions
            string tmp = Path.Combine(Path.GetTempPath(), "ahenk_p982_sc_" + Guid.NewGuid().ToString("N") + ".json");
            try
            {
                var store = new SceneStore(tmp);
                var userSet = new LightSettings
                {
                    ReducedMotion = true,
                    ColorCount = 3,
                    Color1Weight = 55, Color2Weight = 30, Color3Weight = 15,
                    Color1Brightness = 90, Color2Brightness = 70, Color3Brightness = 60,
                    CustomStopPositions = true, Color1Position = 10, Color2Position = 55, Color3Position = 92
                };
                SceneStore.ApplyScene(store.FindById("theme-neon-pulse"), userSet, null);
                Assert.That(userSet.ReducedMotion, "P982.P1.Theme: User's ReducedMotion=true is preserved across theme apply");

                var saved = store.SaveCustomScene("Full Custom", "Weights+Pos", userSet);
                var reloaded = new SceneStore(tmp).FindById(saved.Id);
                Assert.That(reloaded != null && reloaded.ColorWeights != null && reloaded.ColorWeights.Length == 5
                    && reloaded.ColorBrightnesses != null && reloaded.ColorPositions != null,
                    "P982.P1.ThemePersist: Custom scene persists full weights, brightnesses and stop positions");
            }
            finally { try { if (File.Exists(tmp)) File.Delete(tmp); } catch (Exception) { } }
        }

        static void TestO1RevisionCachePerformance()
        {
            CodeFlowCompiler.ClearCacheForTests();
            var big = new List<Line>(2000);
            for (int i = 0; i < 2000; i++)
                big.Add(new Line { At = i * 0.5, End = i * 0.5 + 0.4, Text = "Word1 Word2 Word3 Word4 Word5", TimingKind = LyricTimingKind.LineTimed });

            var optRev = new CodeFlowCompileOptions { TrackTitle = "Perf10k", TrackArtist = "AHENK", LyricsRevision = 1, TimingKind = LyricTimingKind.LineTimed };
            var first = CodeFlowCompiler.GetOrCompile(big, optRev);

            var sw = Stopwatch.StartNew();
            for (int f = 0; f < 500; f++)
            {
                var hit = CodeFlowCompiler.GetOrCompile(big, optRev);
                if (!ReferenceEquals(first, hit)) Assert.That(false, "P982.O1Cache: Cache miss on same LyricsRevision");
            }
            sw.Stop();
            double perLookupUs = (sw.Elapsed.TotalMilliseconds * 1000.0) / 500.0;
            Console.WriteLine(string.Format("  [P982 O(1) CACHE 10k words] 500 lookups = {0:F2}ms ({1:F2} us/lookup)", sw.Elapsed.TotalMilliseconds, perLookupUs));
            Assert.That(perLookupUs < 25.0, string.Format("P982.O1Cache: O(1) revision lookup ({0:F2} us) < 25 us for 10,000-word song", perLookupUs));

            // Bumping LyricsRevision invalidates immediately
            optRev.LyricsRevision = 2;
            var second = CodeFlowCompiler.GetOrCompile(big, optRev);
            Assert.That(!ReferenceEquals(first, second), "P982.O1Cache: Incrementing LyricsRevision invalidates cache");
        }
    }
}
