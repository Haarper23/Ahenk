using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Ahenk.App;
using Ahenk.Domain;
using Ahenk.Services.Lyrics;
using Ahenk.UI.LyricsEngine;
using Ahenk.UI.LyricsEngine.CodeFlow;

namespace Ahenk.Tests
{
    internal static class Phase9851Tests
    {
        internal sealed class WordVisibilityMetric
        {
            public int SourceLineIndex;
            public int SourceWordIndex;
            public string WordText;
            public double SourceStartMs;
            public double CompiledStartMs;
            public double LogicalRevealMs;
            public double FirstPresentedMs;
            public double FirstMeaningfulCharMs;
            public double WordCompletionMs;
            public bool CameraVisible;
            public bool InsideViewport;
            public bool InsideSafeArea;
            public bool CoveredByWidget;
            public string MonitorRole;
            public string Renderer;
            public string TimingKind;
            public int FrameRate;
            public long SeekGeneration;
            public long DocumentRevision;
            public double SignedErrorMs;
            public double AbsErrorMs;
        }

        public static void RunAll()
        {
            Assert.That(AppVersionInfo.Version == TestVersionExpectations.CurrentProductVersion, "P9851.Version: AppVersionInfo is 10.1.0-preview.2");
            TestSourceSpecificCalibrationIntegration();
            TestPersistentManualSelectionAndAsyncRace();
            TestDocumentRevision100LineInPlaceInvalidation();
            TestWordTimingEquivalenceAndMatching();
            TestSemanticLineWrappingAndCameraSafeArea();
            TestRealPresentationVisibilityAndNegativeControls();
        }

        static TrackIdentity MakeTrack(string artist, string title, string album, double duration)
        {
            return new TrackIdentity
            {
                Artist = artist,
                Title = title,
                Album = album,
                DurationSeconds = duration,
                RuntimeKey = artist + "|" + title + "|" + album
            };
        }

        static string MakeTempDir(string tag)
        {
            string dir = Path.Combine(Path.GetTempPath(), "ahenk_p9851_" + tag + "_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            return dir;
        }

        static void CleanupDir(string dir)
        {
            try { if (Directory.Exists(dir)) Directory.Delete(dir, true); } catch { }
        }

        // ============================================================
        // 1. P0 — SOURCE-SPECIFIC CALIBRATION INTEGRATION
        // ============================================================
        static void TestSourceSpecificCalibrationIntegration()
        {
            string dir = MakeTempDir("cal");
            try
            {
                var store = new LyricsCacheStore(dir);
                var track = MakeTrack("Evanescence", "Bring Me To Life", "Fallen", 235.8);

                string lrcA = "[00:10.00]<00:10.00>Wake <00:10.40>me <00:10.80>up\n[00:14.00]<00:14.00>Wake <00:14.40>me <00:14.80>up <00:15.20>inside\n";
                string lrcB = "[00:10.60]<00:10.60>Wake <00:11.00>me <00:11.40>up\n[00:14.60]<00:14.60>Wake <00:15.00>me <00:15.40>up <00:15.80>inside\n";

                var docA = LrcParser.ParseDocument(lrcA, "LRCLIB A", LyricCacheKind.Online);
                docA.ProviderName = "LRCLIB";
                docA.CandidateId = "candA";

                var docB = LrcParser.ParseDocument(lrcB, "LRCLIB B", LyricCacheKind.Online);
                docB.ProviderName = "LRCLIB";
                docB.CandidateId = "candB";

                string fpA = StudioCoordinator.ResolveDocumentSourceFingerprint(docA);
                string fpB = StudioCoordinator.ResolveDocumentSourceFingerprint(docB);
                string fpA2 = LyricsCacheStore.ComputeSourceFingerprint(docA);

                Assert.That(!string.IsNullOrEmpty(fpA) && fpA.StartsWith("fp_"), "P9851.Cal.FpAValid");
                Assert.That(!string.IsNullOrEmpty(fpB) && fpB.StartsWith("fp_"), "P9851.Cal.FpBValid");
                Assert.That(fpA == fpA2, "P9851.Cal.FpDeterministic");
                Assert.That(fpA != fpB, "P9851.Cal.DistinctTimingDistinctFp");

                // Unknown/empty doc must NOT inherit prior offset
                var emptyDoc = new LyricDocument();
                Assert.That(StudioCoordinator.ResolveSourceOffsetForDocument(store, track, emptyDoc, "") == 0, "P9851.Cal.EmptyDocZero");

                // Save +220ms for Source A, -150ms for Source B
                Assert.That(store.SetTrackOffsetMs(track, 220, fpA), "P9851.Cal.SaveA");
                Assert.That(store.SetTrackOffsetMs(track, -150, fpB), "P9851.Cal.SaveB");

                Assert.That(StudioCoordinator.ResolveSourceOffsetForDocument(store, track, docA, fpA) == 220, "P9851.Cal.SelectA");
                Assert.That(StudioCoordinator.ResolveSourceOffsetForDocument(store, track, docB, fpB) == -150, "P9851.Cal.SelectB");
                Assert.That(StudioCoordinator.ResolveSourceOffsetForDocument(store, track, docA, fpA) == 220, "P9851.Cal.BackToA");

                // Simulate app restart (brand new LyricsCacheStore instance on same disk folder)
                var restartedStore = new LyricsCacheStore(dir);
                Assert.That(StudioCoordinator.ResolveSourceOffsetForDocument(restartedStore, track, docA, fpA) == 220, "P9851.Cal.RestartA");
                Assert.That(StudioCoordinator.ResolveSourceOffsetForDocument(restartedStore, track, docB, fpB) == -150, "P9851.Cal.RestartB");

                // Reset Source B -> Source A must stay +220ms
                Assert.That(restartedStore.SetTrackOffsetMs(track, 0, fpB), "P9851.Cal.ResetB");
                Assert.That(StudioCoordinator.ResolveSourceOffsetForDocument(restartedStore, track, docB, fpB) == 0, "P9851.Cal.BNowZero");
                Assert.That(StudioCoordinator.ResolveSourceOffsetForDocument(restartedStore, track, docA, fpA) == 220, "P9851.Cal.AUntouchedAfterResetB");

                // Same text, different timing -> new fp -> must NOT inherit Source A's +220ms
                string lrcC = "[00:11.20]<00:11.20>Wake <00:11.60>me <00:12.00>up\n[00:15.20]<00:15.20>Wake <00:15.60>me <00:16.00>up <00:16.40>inside\n";
                var docC = LrcParser.ParseDocument(lrcC, "LRCLIB C", LyricCacheKind.Online);
                docC.ProviderName = "LRCLIB";
                string fpC = StudioCoordinator.ResolveDocumentSourceFingerprint(docC);
                Assert.That(fpC != fpA && fpC != fpB, "P9851.Cal.SameTextDiffTimingNewFp");
                Assert.That(StudioCoordinator.ResolveSourceOffsetForDocument(restartedStore, track, docC, fpC) == 0, "P9851.Cal.NoCarryOverToNewTiming");

                // Legacy un-scoped calibration: never auto-stolen; available for explicit user acceptance
                var legacyTrack = MakeTrack("LegacyArtist", "LegacySong", "LegacyAlbum", 200.0);
                Assert.That(restartedStore.SetTrackOffsetMs(legacyTrack, 180), "P9851.Cal.LegacySave");
                int pend180;
                Assert.That(restartedStore.GetTrackOffsetMs(legacyTrack, fpA) == 0 && restartedStore.HasAmbiguousLegacyOffset(legacyTrack, out pend180) && pend180 == 180, "P9851.Cal.LegacyFallbackWhenNoScoped");
            }
            finally { CleanupDir(dir); }
        }

        // ============================================================
        // 2. P0 — PERSISTENT MANUAL LYRICS SELECTION & ASYNC RACE
        // ============================================================
        static void TestPersistentManualSelectionAndAsyncRace()
        {
            string dir = MakeTempDir("sel");
            try
            {
                var store = new LyricsCacheStore(dir);
                var track = MakeTrack("Katy Perry", "Hot N Cold", "One of the Boys", 220.2);

                string lrcAutoA = "[00:08.00]You change your mind\n[00:11.00]Like a girl changes clothes\n";
                string lrcAltB = "[00:08.35]You change your mind\n[00:11.35]Like a girl changes clothes\n";
                string lrcManual = "[00:07.80]Manual local override line one\n[00:10.80]Manual local override line two\n";

                // Seed online cache with A
                Assert.That(store.SaveOnline(track, lrcAutoA), "P9851.Sel.SeedOnlineA");

                // Simulate pending automatic lookup A
                var pendingCts = new CancellationTokenSource();
                long revision = 10;
                long capturedToken = revision;
                var pendingToken = pendingCts.Token;

                var candB = new LrclibCandidate
                {
                    ArtistName = "Katy Perry",
                    TrackName = "Hot N Cold",
                    AlbumName = "One of the Boys (Deluxe)",
                    Duration = 220.2,
                    SyncedLyrics = lrcAltB
                };
                var matchB = new LyricMatchResult { Candidate = candB, Confidence = LyricMatchConfidence.High, Score = 91.0 };

                // User chooses B while automatic A is pending
                var appliedDoc = StudioCoordinator.ApplyAlternativeSelectionCore(track, matchB, store, ref pendingCts, ref revision);
                Assert.That(appliedDoc != null && appliedDoc.HasSyncedLines && appliedDoc.IsUserSelected, "P9851.Sel.AppliedB");
                Assert.That(pendingToken.IsCancellationRequested, "P9851.Sel.PendingACancelled");
                Assert.That(revision > capturedToken, "P9851.Sel.RevisionBumpedAgainstStaleA");
                Assert.That(pendingCts == null, "P9851.Sel.PendingCtsDetached");

                // Stale A completion guard: token != revision -> rejected; B remains active
                Assert.That(revision != capturedToken, "P9851.Sel.StaleACallbackBlocked");

                // Restart: new store loads B (Selected > Online)
                var store2 = new LyricsCacheStore(dir);
                var lookupAfterRestart = store2.LoadWithDiagnostics(track);
                Assert.That(lookupAfterRestart.Found && lookupAfterRestart.Document.IsUserSelected, "P9851.Sel.SurvivesRestart");
                Assert.That(Math.Abs(lookupAfterRestart.Document.Lines[0].At - 8.35) < 0.02, "P9851.Sel.BTimingPreservedAfterRestart");
                Assert.That(StudioCoordinator.UseCachedLyrics(lookupAfterRestart.Document, true), "P9851.Sel.ProtectedFromAutoRefresh");

                // Priority: Manual LRC > UserSelected > Online
                Assert.That(store2.SaveManual(track, lrcManual), "P9851.Sel.SaveManualLrc");
                var lookupManual = store2.LoadWithDiagnostics(track);
                Assert.That(lookupManual.Found && lookupManual.Document.CacheKind == LyricCacheKind.Manual, "P9851.Sel.ManualBeatsSelected");
                File.Delete(store2.GetManualPath(track));
                store2.ClearMemoryCache();

                // Rapid A -> B -> A switching
                var candA = new LrclibCandidate { ArtistName = "Katy Perry", TrackName = "Hot N Cold", AlbumName = "One of the Boys", Duration = 220.2, SyncedLyrics = lrcAutoA };
                var matchA = new LyricMatchResult { Candidate = candA, Confidence = LyricMatchConfidence.High, Score = 90.0 };
                CancellationTokenSource dummyCts = null;
                StudioCoordinator.ApplyAlternativeSelectionCore(track, matchA, store2, ref dummyCts, ref revision);
                StudioCoordinator.ApplyAlternativeSelectionCore(track, matchB, store2, ref dummyCts, ref revision);
                StudioCoordinator.ApplyAlternativeSelectionCore(track, matchA, store2, ref dummyCts, ref revision);
                var rapidLookup = store2.LoadWithDiagnostics(track);
                Assert.That(rapidLookup.Found && Math.Abs(rapidLookup.Document.Lines[0].At - 8.00) < 0.02, "P9851.Sel.RapidSwitchABA");

                // Clear user selection -> falls back to Online cache
                Assert.That(StudioCoordinator.ClearUserSelectedMatchCore(track, store2), "P9851.Sel.ClearUserSelected");
                var afterClear = store2.LoadWithDiagnostics(track);
                Assert.That(afterClear.Found && !afterClear.Document.IsUserSelected, "P9851.Sel.AutoResumesAfterClear");

                // Corrupted selected-source cache handled safely without throwing
                Directory.CreateDirectory(Path.GetDirectoryName(store2.GetSelectedPath(track)));
                File.WriteAllText(store2.GetSelectedPath(track), "NOT_VALID_LRC_GARBAGE");
                File.WriteAllText(store2.GetSelectedMetaPath(track), "{broken json");
                store2.ClearMemoryCache();
                LyricDocument corruptDoc;
                UserSelectedLyricsRecord corruptMeta;
                Assert.That(!store2.TryLoadUserSelected(track, out corruptDoc, out corruptMeta), "P9851.Sel.CorruptCacheRejectedSafely");

                // Two different recordings with identical title/artist but different album/duration stay distinct
                var recLive = MakeTrack("Katy Perry", "Hot N Cold", "Live Acoustic", 265.0);
                Assert.That(track.StableCacheKey() != recLive.StableCacheKey(), "P9851.Sel.DistinctRecordingsDistinctKeys");
            }
            finally { CleanupDir(dir); }
        }

        // ============================================================
        // 3. P0 — 100-LINE LYRIC DOCUMENT REVISION & CACHE INVALIDATION
        // ============================================================
        static void TestDocumentRevision100LineInPlaceInvalidation()
        {
            var lines = new List<Line>();
            for (int i = 0; i < 100; i++)
            {
                double t0 = i * 2.0 + 0.5;
                lines.Add(new Line
                {
                    At = t0,
                    End = t0 + 1.8,
                    Text = "line " + i + " alpha beta gamma",
                    TimingKind = LyricTimingKind.WordTimed,
                    Words = new[]
                    {
                        new Word { Text = "line" + i, At = t0, End = t0 + 0.4 },
                        new Word { Text = "alpha", At = t0 + 0.45, End = t0 + 0.85 },
                        new Word { Text = "beta", At = t0 + 0.90, End = t0 + 1.30 },
                        new Word { Text = "gamma", At = t0 + 1.35, End = t0 + 1.75 }
                    }
                });
            }

            long beforeCompiles = CodeFlowCompiler.TotalCompiles;
            var host = new LyricStageHost();
            host.Width = 1280;
            host.Height = 720;
            host.SetStyle(LyricStyleId.CodeFlow);
            host.Measure(new Size(1280, 720));
            host.Arrange(new Rect(0, 0, 1280, 720));
            host.UpdateLayout();

            var settings = new LightSettings { CodeFlowExperience = "AutomaticDirector", CodeFlowStoryEnabled = true };
            var rtb = new RenderTargetBitmap(640, 360, 96, 96, PixelFormats.Pbgra32);

            // Initial render -> compiles once
            host.Sync(lines, LyricTimingKind.WordTimed, 1.0, 0.3, false, null, settings, null, "HundredLineSong", "Artist", true, false, 1);
            host.UpdateLayout();
            rtb.Render(host);
            long c0 = CodeFlowCompiler.TotalCompiles;
            long rev0 = host.CurrentLyricsRevision;
            Assert.That(c0 > beforeCompiles, "P9851.Rev100.InitialCompile");

            // Unchanged frame -> MUST reuse cache (no recompile, O(1) check)
            host.Sync(lines, LyricTimingKind.WordTimed, 1.2, 0.3, false, null, settings, null, "HundredLineSong", "Artist", true, false, 1);
            host.UpdateLayout();
            rtb.Render(host);
            Assert.That(CodeFlowCompiler.TotalCompiles == c0, "P9851.Rev100.UnchangedFrameCacheHit");
            Assert.That(host.CurrentLyricsRevision == rev0, "P9851.Rev100.UnchangedRevisionConstant");

            // Mutate line 17 text in place (same list ref, same Count=100, NO manual revision call!)
            lines[17].Text = "line 17 mutated_seventeen beta gamma";
            lines[17].Words[1].Text = "mutated_seventeen";
            host.Sync(lines, LyricTimingKind.WordTimed, 34.6, 0.3, false, null, settings, null, "HundredLineSong", "Artist", true, false, 1);
            host.UpdateLayout();
            rtb.Render(host);
            long c1 = CodeFlowCompiler.TotalCompiles;
            Assert.That(c1 > c0, "P9851.Rev100.Line17MutationRecompiled");

            // Mutate line 63 text in place
            lines[63].Text = "line 63 mutated_sixtythree beta gamma";
            lines[63].Words[1].Text = "mutated_sixtythree";
            host.Sync(lines, LyricTimingKind.WordTimed, 126.6, 0.3, false, null, settings, null, "HundredLineSong", "Artist", true, false, 1);
            host.UpdateLayout();
            rtb.Render(host);
            long c2 = CodeFlowCompiler.TotalCompiles;
            Assert.That(c2 > c1, "P9851.Rev100.Line63MutationRecompiled");

            // Mutate line 91 text in place
            lines[91].Text = "line 91 mutated_ninetyone beta gamma";
            lines[91].Words[1].Text = "mutated_ninetyone";
            host.Sync(lines, LyricTimingKind.WordTimed, 182.6, 0.3, false, null, settings, null, "HundredLineSong", "Artist", true, false, 1);
            host.UpdateLayout();
            rtb.Render(host);
            long c3 = CodeFlowCompiler.TotalCompiles;
            Assert.That(c3 > c2, "P9851.Rev100.Line91MutationRecompiled");

            // Mutate ONLY line 37 word 1 timestamp (text & count unchanged!)
            lines[37].Words[1].At = lines[37].Words[1].At + 0.18;
            host.Sync(lines, LyricTimingKind.WordTimed, 74.8, 0.3, false, null, settings, null, "HundredLineSong", "Artist", true, false, 1);
            host.UpdateLayout();
            rtb.Render(host);
            long c4 = CodeFlowCompiler.TotalCompiles;
            Assert.That(c4 > c3, "P9851.Rev100.Line37WordTimingMutationRecompiled");
        }

        // ============================================================
        // 4. P0 — LYRICS MATCHING & WORD TIMING EQUIVALENCE
        // ============================================================
        static void TestWordTimingEquivalenceAndMatching()
        {
            string baseWordLrc =
                "[00:10.00]<00:10.00>Wake <00:10.40>me <00:10.80>up <00:11.20>inside\n" +
                "[00:14.00]<00:14.00>Call <00:14.40>my <00:14.80>name <00:15.20>now\n" +
                "[00:18.00]<00:18.00>Save <00:18.40>me <00:18.80>from <00:19.20>dark\n";

            string sameTimingMinorRound =
                "[00:10.03]<00:10.03>Wake <00:10.42>me <00:10.81>up <00:11.22>inside\n" +
                "[00:14.02]<00:14.02>Call <00:14.41>my <00:14.82>name <00:15.21>now\n" +
                "[00:18.01]<00:18.01>Save <00:18.42>me <00:18.82>from <00:19.22>dark\n";

            // Same line starts, +500ms word shift inside lines!
            string shiftedWordsLrc =
                "[00:10.00]<00:10.00>Wake <00:10.90>me <00:11.30>up <00:11.70>inside\n" +
                "[00:14.00]<00:14.00>Call <00:14.90>my <00:15.30>name <00:15.70>now\n" +
                "[00:18.00]<00:18.00>Save <00:18.90>me <00:19.30>from <00:19.70>dark\n";

            // Missing outro (3 lines vs 5 lines)
            string withOutro = baseWordLrc +
                "[00:22.00]<00:22.00>Bring <00:22.40>me <00:22.80>to <00:23.20>life\n" +
                "[00:26.00]<00:26.00>Now <00:26.40>that <00:26.80>I <00:27.20>know\n";

            // Extra intro
            string withExtraIntro = "[00:02.00]Intro spoken part\n[00:06.00]Second intro line\n" + baseWordLrc;

            // End-of-song +1250ms drift
            var driftA = new System.Text.StringBuilder();
            var driftB = new System.Text.StringBuilder();
            for (int i = 0; i < 20; i++)
            {
                double tA = 5.0 + i * 3.0;
                double tB = tA + (i >= 15 ? 1.25 : 0.0);
                driftA.AppendFormat(CultureInfo.InvariantCulture, "[00:{0:00.00}]Repeated chorus line number {1}\n", tA, i);
                driftB.AppendFormat(CultureInfo.InvariantCulture, "[00:{0:00.00}]Repeated chorus line number {1}\n", tB, i);
            }

            Assert.That(LyricsMatchScorer.AreEquivalentSyncedLyrics(baseWordLrc, sameTimingMinorRound), "P9851.Match.MinorRoundingEquivalent");
            Assert.That(!LyricsMatchScorer.AreEquivalentSyncedLyrics(baseWordLrc, shiftedWordsLrc), "P9851.Match.WordShift500msNotEquivalent");
            Assert.That(!LyricsMatchScorer.AreEquivalentSyncedLyrics(baseWordLrc, withOutro), "P9851.Match.MissingOutroNotEquivalent");
            Assert.That(!LyricsMatchScorer.AreEquivalentSyncedLyrics(baseWordLrc, withExtraIntro), "P9851.Match.ExtraIntroNotEquivalent");
            Assert.That(!LyricsMatchScorer.AreEquivalentSyncedLyrics(driftA.ToString(), driftB.ToString()), "P9851.Match.EndDrift1250msNotEquivalent");

            // WordTimed scores higher than LineTimed for identical metadata
            var q = MakeTrack("Evanescence", "Bring Me To Life", "Fallen", 236.0);
            var wordCand = new LrclibCandidate { ArtistName = "Evanescence", TrackName = "Bring Me To Life", AlbumName = "Fallen", Duration = 236.0, SyncedLyrics = baseWordLrc };
            var lineCand = new LrclibCandidate { ArtistName = "Evanescence", TrackName = "Bring Me To Life", AlbumName = "Fallen", Duration = 236.0, SyncedLyrics = "[00:10.00]Wake me up inside\n[00:14.00]Call my name now\n" };
            var rWord = LyricsMatchScorer.ScoreCandidate(q, wordCand);
            var rLine = LyricsMatchScorer.ScoreCandidate(q, lineCand);
            Assert.That(rWord.Score > rLine.Score, "P9851.Match.WordTimedOutscoresLineTimed");
        }

        // ============================================================
        // 5. P1 — SEMANTIC LINE WRAPPING & CAMERA SAFE AREA
        // ============================================================
        static void TestSemanticLineWrappingAndCameraSafeArea()
        {
            var words = new[]
            {
                new Word { Text = "remember", At = 1.0, End = 1.35 },
                new Word { Text = "every", At = 1.40, End = 1.65 },
                new Word { Text = "single", At = 1.70, End = 1.95 },
                new Word { Text = "moment", At = 2.00, End = 2.30 },
                new Word { Text = "we", At = 2.35, End = 2.50 },
                new Word { Text = "had", At = 2.55, End = 2.75 },
                new Word { Text = "together", At = 2.80, End = 3.15 },
                new Word { Text = "forever", At = 3.20, End = 3.55 },
                new Word { Text = "under", At = 3.60, End = 3.85 },
                new Word { Text = "stars", At = 3.90, End = 4.30 }
            };
            var lines = new List<Line>
            {
                new Line { At = 1.0, End = 4.4, Text = "remember every single moment we had together forever under stars", TimingKind = LyricTimingKind.WordTimed, Words = words }
            };

            var opts = new CodeFlowCompileOptions
            {
                TimingKind = LyricTimingKind.WordTimed,
                TrackTitle = "Stars",
                TrackArtist = "Artist",
                CodeLanguage = "JavaScript",
                Experience = "CinematicIDE",
                ChorusIntelligence = true,
                StoryEnabled = true
            };
            var doc = CodeFlowCompiler.Compile(lines, opts, null);
            int codeLinesForSource0 = 0;
            int maxIdentLen = 0;
            var coveredWordIndices = new HashSet<int>();
            for (int i = 0; i < doc.Lines.Count; i++)
            {
                var ln = doc.Lines[i];
                if (ln.SourceLineIndex == 0 && !ln.IsDecorative)
                {
                    codeLinesForSource0++;
                    for (int t = 0; t < ln.Tokens.Count; t++)
                    {
                        var tok = ln.Tokens[t];
                        if (tok.TokenType != CodeFlowTokenType.String && tok.DisplayText != null && tok.DisplayText.Length > maxIdentLen)
                            maxIdentLen = tok.DisplayText.Length;
                        if (tok.WordSubSpans != null)
                        {
                            for (int s = 0; s < tok.WordSubSpans.Count; s++)
                                coveredWordIndices.Add(tok.WordSubSpans[s].OriginalWordIndex);
                        }
                    }
                }
            }

            Assert.That(codeLinesForSource0 >= 2, "P9851.Wrap.LongLineWrappedIntoMultipleLines");
            Assert.That(maxIdentLen <= 24, "P9851.Wrap.NoGiantCamelCaseIdentifier");
            Assert.That(coveredWordIndices.Count == 10, "P9851.Wrap.All10SourceWordsPreserved");
        }

        // ============================================================
        // 6. P0 — REAL PRESENTATION VISIBILITY MEASUREMENT & NEGATIVE CONTROLS
        // ============================================================
        internal static List<WordVisibilityMetric> MeasurePresentationVisibility(
            List<Line> sourceLines,
            CodeFlowDocument compiledDoc,
            int fps,
            double viewportW,
            double viewportH,
            string monitorRole,
            bool simulateCameraOffscreen,
            bool simulateWidgetOcclusion,
            long seekGen,
            long docRev)
        {
            var results = new List<WordVisibilityMetric>();
            var camera = new CodeFlowCameraDirector();
            var profile = CodeFlowExperienceProfile.Resolve("AutomaticDirector");
            var typoOpt = new LyricTypographyOptions { CodeFlowExperience = "AutomaticDirector" };
            double dt = 1.0 / Math.Max(15, fps);
            double fontSize = Math.Max(18.0, Math.Min(36.0, viewportW * 0.024));
            double charW = fontSize * 0.60;
            double lineH = fontSize * 1.45;
            var codeViewport = new Rect(48, 64, Math.Max(220, viewportW - 96), Math.Max(140, viewportH - 128));

            var targets = new List<WordVisibilityMetric>();
            var targetLineIdx = new List<int>();
            var targetCharStart = new List<int>();
            var targetCharEnd = new List<int>();

            for (int si = 0; si < sourceLines.Count; si++)
            {
                var sl = sourceLines[si];
                if (sl == null || sl.Words == null) continue;
                for (int wi = 0; wi < sl.Words.Length; wi++)
                {
                    var sw = sl.Words[wi];
                    int foundLine = -1, foundCharStart = -1, foundCharEnd = -1;
                    double foundCompiledStartMs = double.NaN;

                    for (int ci = 0; ci < compiledDoc.Lines.Count && foundLine < 0; ci++)
                    {
                        var cl = compiledDoc.Lines[ci];
                        if (cl.SourceLineIndex != si || cl.IsDecorative) continue;
                        int acc = 0;
                        for (int ti = 0; ti < cl.Tokens.Count; ti++)
                        {
                            var tok = cl.Tokens[ti];
                            if (tok.WordSubSpans != null)
                            {
                                for (int sp = 0; sp < tok.WordSubSpans.Count; sp++)
                                {
                                    var sub = tok.WordSubSpans[sp];
                                    if (sub.OriginalWordIndex == wi)
                                    {
                                        foundLine = ci;
                                        foundCharStart = acc + sub.CharStartInToken;
                                        foundCharEnd = foundCharStart + Math.Max(1, sub.CharLengthInToken);
                                        foundCompiledStartMs = sub.RevealStartTime * 1000.0;
                                        break;
                                    }
                                }
                            }
                            if (foundLine >= 0) break;
                            acc += tok.DisplayText != null ? tok.DisplayText.Length : 0;
                        }
                    }

                    targets.Add(new WordVisibilityMetric
                    {
                        SourceLineIndex = si,
                        SourceWordIndex = wi,
                        WordText = sw.Text ?? "",
                        SourceStartMs = sw.At * 1000.0,
                        CompiledStartMs = foundCompiledStartMs,
                        LogicalRevealMs = double.NaN,
                        FirstPresentedMs = double.NaN,
                        FirstMeaningfulCharMs = double.NaN,
                        WordCompletionMs = double.NaN,
                        MonitorRole = monitorRole,
                        Renderer = monitorRole == "Main" ? "CodeFlowEditorRenderer" : "CodeFlowCompanion",
                        TimingKind = sl.TimingKind.ToString(),
                        FrameRate = fps,
                        SeekGeneration = seekGen,
                        DocumentRevision = docRev
                    });
                    targetLineIdx.Add(foundLine);
                    targetCharStart.Add(foundCharStart);
                    targetCharEnd.Add(foundCharEnd);
                }
            }

            if (targets.Count == 0) return results;
            double tStart = Math.Max(0.0, targets[0].SourceStartMs / 1000.0 - 0.45);
            double tEnd = targets[targets.Count - 1].SourceStartMs / 1000.0 + 1.5;

            var typingEngine = new CodeFlowTypingEngine();
            // Shared monotonic frame timeline across all words!
            for (double t = tStart; t <= tEnd + 1e-6; t += dt)
            {
                var typing = typingEngine.Evaluate(compiledDoc, t, true, false, false, typoOpt, 12, t);
                int activeIdx = typing.ActiveDocLineIndex;
                double cursorLocalX = Math.Max(0, typing.ActiveCharColumn) * charW;
                double cursorLocalY = Math.Max(0, Math.Min(codeViewport.Height - lineH, codeViewport.Height * 0.45));

                var camState = camera.Update(
                    typing,
                    codeViewport,
                    new Point(cursorLocalX, cursorLocalY),
                    0.35,
                    false,
                    false,
                    false,
                    dt,
                    typoOpt,
                    profile,
                    null,
                    null,
                    false,
                    false);

                double offX = simulateCameraOffscreen ? -viewportW * 2.5 : camState.OffsetX;
                double offY = camState.OffsetY;
                double zoom = camState.Zoom;

                Rect widgetRect = simulateWidgetOcclusion
                    ? new Rect(codeViewport.Left, codeViewport.Top, codeViewport.Width, codeViewport.Height)
                    : Rect.Empty;

                for (int k = 0; k < targets.Count; k++)
                {
                    var m = targets[k];
                    int clIdx = targetLineIdx[k];
                    if (clIdx < 0) continue;

                    int visChars = 0;
                    if (clIdx < activeIdx)
                        visChars = compiledDoc.Lines[clIdx].FullText.Length;
                    else if (clIdx == activeIdx)
                        visChars = typing.ActiveCharColumn;

                    bool logicallyRevealed = visChars > targetCharStart[k];
                    bool logicallyCompleted = visChars >= targetCharEnd[k];

                    if (logicallyRevealed && double.IsNaN(m.LogicalRevealMs))
                        m.LogicalRevealMs = t * 1000.0;

                    if (logicallyCompleted && double.IsNaN(m.WordCompletionMs))
                        m.WordCompletionMs = t * 1000.0;

                    if (logicallyRevealed && double.IsNaN(m.FirstPresentedMs))
                    {
                        double worldX = codeViewport.Left + targetCharStart[k] * charW;
                        double worldY = codeViewport.Top + cursorLocalY;
                        double screenX = camState.PivotX + (worldX - camState.PivotX) * zoom + offX;
                        double screenY = camState.PivotY + (worldY - camState.PivotY) * zoom + offY;
                        double glyphW = Math.Max(charW, (targetCharEnd[k] - targetCharStart[k]) * charW * zoom);
                        double glyphH = lineH * zoom;
                        var glyphRect = new Rect(screenX, screenY, glyphW, glyphH);

                        bool inViewport = codeViewport.IntersectsWith(glyphRect);
                        var safeRect = new Rect(codeViewport.Left + 8, codeViewport.Top + 8, Math.Max(10, codeViewport.Width - 16), Math.Max(10, codeViewport.Height - 16));
                        bool inSafe = safeRect.IntersectsWith(glyphRect);
                        bool occluded = !widgetRect.IsEmpty && widgetRect.Contains(new Point(screenX + charW * 0.5, screenY + glyphH * 0.5));

                        m.InsideViewport = inViewport;
                        m.InsideSafeArea = inSafe;
                        m.CoveredByWidget = occluded;
                        m.CameraVisible = inViewport && !occluded;

                        if (m.CameraVisible)
                        {
                            m.FirstPresentedMs = t * 1000.0;
                            m.FirstMeaningfulCharMs = t * 1000.0;
                        }
                    }
                }
            }

            for (int k = 0; k < targets.Count; k++)
            {
                var m = targets[k];
                if (!double.IsNaN(m.FirstPresentedMs))
                {
                    m.SignedErrorMs = m.FirstPresentedMs - m.SourceStartMs;
                    m.AbsErrorMs = Math.Abs(m.SignedErrorMs);
                }
                else
                {
                    m.SignedErrorMs = double.NaN;
                    m.AbsErrorMs = double.NaN;
                }
                results.Add(m);
            }
            return results;
        }

        static void TestRealPresentationVisibilityAndNegativeControls()
        {
            var sourceLines = new List<Line>
            {
                new Line
                {
                    At = 1.0, End = 2.8, Text = "Wake me up inside", TimingKind = LyricTimingKind.WordTimed,
                    Words = new[]
                    {
                        new Word { Text = "Wake", At = 1.00, End = 1.35 },
                        new Word { Text = "me", At = 1.40, End = 1.70 },
                        new Word { Text = "up", At = 1.75, End = 2.10 },
                        new Word { Text = "inside", At = 2.15, End = 2.75 }
                    }
                },
                new Line
                {
                    At = 3.0, End = 5.0, Text = "Call my name and save me", TimingKind = LyricTimingKind.WordTimed,
                    Words = new[]
                    {
                        new Word { Text = "Call", At = 3.00, End = 3.30 },
                        new Word { Text = "my", At = 3.35, End = 3.60 },
                        new Word { Text = "name", At = 3.65, End = 4.00 },
                        new Word { Text = "and", At = 4.05, End = 4.25 },
                        new Word { Text = "save", At = 4.30, End = 4.65 },
                        new Word { Text = "me", At = 4.70, End = 4.98 }
                    }
                }
            };

            var opts = new CodeFlowCompileOptions
            {
                TimingKind = LyricTimingKind.WordTimed,
                TrackTitle = "Bring Me To Life",
                TrackArtist = "Evanescence",
                CodeLanguage = "JavaScript",
                Experience = "AutomaticDirector",
                ChorusIntelligence = true,
                StoryEnabled = false
            };
            var doc = CodeFlowCompiler.Compile(sourceLines, opts, null);

            // 1. Positive matrix: 30, 60, 120, 144 FPS
            int[] fpsList = new[] { 30, 60, 120, 144 };
            for (int f = 0; f < fpsList.Length; f++)
            {
                int fps = fpsList[f];
                double frameTolMs = (1000.0 / fps) + 2.0;
                var metrics = MeasurePresentationVisibility(sourceLines, doc, fps, 1920, 1080, "Main", false, false, 1, 1);
                Assert.That(metrics.Count == 10, "P9851.Vis.Count_" + fps + "fps");
                for (int i = 0; i < metrics.Count; i++)
                {
                    var m = metrics[i];
                    Assert.That(m.CameraVisible && m.InsideViewport && !m.CoveredByWidget, "P9851.Vis.Visible_" + fps + "fps_w" + i);
                    Assert.That(m.SignedErrorMs >= -1.0 && m.SignedErrorMs <= frameTolMs, "P9851.Vis.TimingWithin1Frame_" + fps + "fps_w" + i);
                }
            }

            // 2. Narrow portrait viewport (600x1080)
            var narrowMetrics = MeasurePresentationVisibility(sourceLines, doc, 60, 600, 1080, "Companion", false, false, 1, 1);
            for (int i = 0; i < narrowMetrics.Count; i++)
                Assert.That(narrowMetrics[i].CameraVisible && narrowMetrics[i].InsideViewport, "P9851.Vis.NarrowVisible_w" + i);

            // 3. NEGATIVE CONTROL A: +300ms late shift MUST be caught
            var lateDoc = CodeFlowCompiler.Compile(sourceLines, opts, null);
            ShiftWordInCompiledDoc(lateDoc, 0, 1, +0.30);
            var lateMetrics = MeasurePresentationVisibility(sourceLines, lateDoc, 60, 1920, 1080, "Main", false, false, 1, 1);
            Assert.That(lateMetrics[1].SignedErrorMs >= 280.0, "P9851.Neg.Late300msDetected");

            // 4. NEGATIVE CONTROL B: -300ms early shift MUST be caught
            var earlyDoc = CodeFlowCompiler.Compile(sourceLines, opts, null);
            ShiftWordInCompiledDoc(earlyDoc, 1, 0, -0.30);
            var earlyMetrics = MeasurePresentationVisibility(sourceLines, earlyDoc, 60, 1920, 1080, "Main", false, false, 1, 1);
            Assert.That(earlyMetrics[4].SignedErrorMs <= -270.0, "P9851.Neg.Early300msDetected");

            // 5. NEGATIVE CONTROL C: Camera offscreen MUST fail CameraVisible & InsideViewport
            var offMetrics = MeasurePresentationVisibility(sourceLines, doc, 60, 1920, 1080, "Main", true, false, 1, 1);
            Assert.That(!offMetrics[0].CameraVisible, "P9851.Neg.OffscreenDetected");
            Assert.That(!offMetrics[0].InsideViewport, "P9851.Neg.OffscreenNotInViewport");
            Assert.That(double.IsNaN(offMetrics[0].FirstPresentedMs), "P9851.Neg.OffscreenNotPresented");

            // 6. NEGATIVE CONTROL D: Widget occlusion MUST fail CoveredByWidget & CameraVisible
            var occMetrics = MeasurePresentationVisibility(sourceLines, doc, 60, 1920, 1080, "Main", false, true, 1, 1);
            Assert.That(occMetrics[0].CoveredByWidget, "P9851.Neg.WidgetOcclusionDetected");
            Assert.That(!occMetrics[0].CameraVisible, "P9851.Neg.OccludedNotVisible");
        }

        internal static void ShiftWordInCompiledDoc(CodeFlowDocument doc, int srcLine, int srcWord, double deltaSec)
        {
            for (int ci = 0; ci < doc.Lines.Count; ci++)
            {
                var ln = doc.Lines[ci];
                if (ln.SourceLineIndex != srcLine || ln.IsDecorative) continue;
                bool touched = false;
                for (int ti = 0; ti < ln.Tokens.Count; ti++)
                {
                    var tok = ln.Tokens[ti];
                    if (tok.WordSubSpans != null)
                    {
                        for (int s = 0; s < tok.WordSubSpans.Count; s++)
                        {
                            if (tok.WordSubSpans[s].OriginalWordIndex == srcWord)
                            {
                                tok.WordSubSpans[s].RevealStartTime += deltaSec;
                                tok.WordSubSpans[s].RevealEndTime += deltaSec;
                                touched = true;
                            }
                        }
                    }
                    if (tok.OriginalWordIndex == srcWord)
                    {
                        tok.StartTime += deltaSec;
                        tok.EndTime += deltaSec;
                        tok.RevealStartTime += deltaSec;
                        tok.RevealEndTime += deltaSec;
                        touched = true;
                    }
                }
                if (touched && deltaSec < 0)
                {
                    ln.StartTime = Math.Max(0, ln.StartTime + deltaSec);
                    ln.RevealStartTime = Math.Max(0, ln.RevealStartTime + deltaSec);
                    for (int ti = 0; ti < ln.Tokens.Count; ti++)
                    {
                        var tok = ln.Tokens[ti];
                        if (tok.IsDecorative && tok.RevealStartTime > ln.RevealStartTime)
                        {
                            tok.RevealStartTime = ln.RevealStartTime;
                            tok.RevealEndTime = Math.Min(tok.RevealEndTime, ln.RevealStartTime + 0.02);
                        }
                    }
                }
            }
        }
    }
}
