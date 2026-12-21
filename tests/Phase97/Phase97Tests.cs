using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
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
using Ahenk.Services.Media;
using Ahenk.UI.Controls;
using Ahenk.UI.LyricsEngine;

namespace Ahenk.Tests
{
    internal static class Phase97Tests
    {
        static readonly string TurkishWordLrc =
            "[00:01.00]<00:01.00>Kıyıda<00:01.55> <00:01.70>ışıldayan<00:02.50> <00:02.65>sabah<00:03.30>\n" +
            "[00:04.00]<00:04.00>Hızlı<00:04.08> <00:04.10>rap<00:04.18> <00:04.20>kelimeleri<00:04.95>\n" +
            "[00:06.00]<00:06.00>Kalbim<00:06.90> <00:07.10>şimdi<00:07.80> <00:08.00>parlar<00:09.20>";

        public static void RunAll()
        {
            CheckPhase961Closures();
            CheckSessionAndIdentity();
            CheckClockPrecision();
            CheckLyricsMatchingAndRetry();
            CheckWordTimingTtmlAndEstimator();
            CheckRendererConsistencyAndKaraoke();
            CheckMultiDisplayAndCalibration();
            CheckTwoTierCache();
            CheckLightingResponsivenessAndDirectorReset();
            RunPerformanceBenchmark();
        }

        // Phase 9.7.0 Sections 3.1 - 3.6
        static void CheckPhase961Closures()
        {
            // 3.1 Story Import Track Change Race Condition
            var tc = new TrackTransitionController();
            long gA = tc.BeginTrack("track-A");
            Assert.That(StudioCoordinator.CanCommitStoryImport("track-A", tc.CurrentGeneration, "track-A", gA),
                "9.7.0 Story import allowed when same track & generation active");

            long gB = tc.BeginTrack("track-B");
            Assert.That(!StudioCoordinator.CanCommitStoryImport("track-B", tc.CurrentGeneration, "track-A", gA),
                "9.7.0 Story import rejected after mid-dialog track switch A->B");

            long gA2 = tc.BeginTrack("track-A");
            Assert.That(gA2 != gA && !StudioCoordinator.CanCommitStoryImport("track-A", tc.CurrentGeneration, "track-A", gA),
                "9.7.0 Story import rejected on A->B->A return due to generation mismatch");

            tc.ResetToIdle();
            Assert.That(!StudioCoordinator.CanCommitStoryImport("", tc.CurrentGeneration, "track-A", gA),
                "9.7.0 Story import safely handles Spotify closed / empty track");

            // 3.2 Fast Vocal WordJourney Flicker Prevention (all 3 words within <0.14s turn window)
            var rapLines = LrcParser.Parse("[00:01.00]<00:01.00>Bir<00:01.04> <00:01.05>an<00:01.10> <00:01.11>hızla<00:01.18>");
            var d2 = new List<DisplayDescriptor>
            {
                MakeDisplay("D1", 1, true, 0, 0, 1280, 720),
                MakeDisplay("D2", 2, false, 1280, 0, 1280, 720)
            };
            var sWj = new LightSettings { MultiDisplayMode = "DualPerspective", DualChoreographyMode = "WordJourney" };
            sWj.DualRoles["D1"] = "Relay"; sWj.DualRoles["D2"] = "Relay";
            var topo = DisplayTopology.BuildLayout(d2, new[] { "D1", "D2" }, "Compact", "Center", 0, "HideBehindBezel", "OuterPerimeter");
            DualPerspective.Assign(topo, sWj);

            double dummyS;
            var op1 = DualPerspective.EvaluateChoreography(topo.ActiveViewports[0], topo, sWj, rapLines, LyricTimingKind.WordTimed, 1.06, 0.7, false, out dummyS);
            var op2 = DualPerspective.EvaluateChoreography(topo.ActiveViewports[0], topo, sWj, rapLines, LyricTimingKind.WordTimed, 1.13, 0.7, false, out dummyS);
            Assert.That(op1.IsOwnerDisplay && op2.IsOwnerDisplay && op2.StageOpacity >= op1.StageOpacity && op2.StageOpacity > 0.85,
                string.Format("9.7.0 Fast micro-words keep owner opacity smooth without re-dipping ({0:F2} -> {1:F2})", op1.StageOpacity, op2.StageOpacity));

            // 3.3 Word Cue Cache Hit & Reuse
            LyricCueBuilder.ClearTimelineCacheForTests();
            var tA = LyricCueBuilder.GetOrBuildTimeline(rapLines);
            var tB = LyricCueBuilder.GetOrBuildTimeline(rapLines);
            Assert.That(object.ReferenceEquals(tA, tB), "9.7.0 LyricCueBuilder reuses cached immutable timeline for unchanged track");

            // 3.4 FocusTransfer First Vocal Bug with silence intro
            var introLrc = LrcParser.Parse(
                "[00:00.00]\n" +
                "[00:05.00]\n" +
                "[00:30.00]İlk gerçek vokal\n" +
                "[00:33.50]İkinci gerçek vokal");
            var sFt = new LightSettings { MultiDisplayMode = "DualPerspective", DualChoreographyMode = "FocusTransfer" };
            sFt.DualRoles["D1"] = "Relay"; sFt.DualRoles["D2"] = "Relay";
            DualPerspective.Assign(topo, sFt);
            var ftIntro0 = DualPerspective.EvaluateChoreography(topo.ActiveViewports[0], topo, sFt, introLrc, LyricTimingKind.LineTimed, 30.2, 0.5, false, out dummyS);
            Assert.That(ftIntro0.IsOwnerDisplay && ftIntro0.ActiveOwnerParticipant == 0,
                "9.7.0 FocusTransfer opens first real vocal after 30s silence markers on participant 0");

            var instOnly = new List<Line> { new Line { At = 0, End = 60, IsSilenceMarker = true, Text = "" } };
            var ftInst = DualPerspective.EvaluateChoreography(topo.ActiveViewports[0], topo, sFt, instOnly, LyricTimingKind.LineTimed, 10.0, 0.4, false, out dummyS);
            Assert.That(ftInst.ActiveOwnerParticipant == 0 && ftInst.StageOpacity >= 0.99,
                "9.7.0 FocusTransfer handles all-instrumental safely");

            // 3.5 Story End Time Accuracy (>15s end preserved without clamping)
            string longCueJson = "{\"schemaVersion\":1,\"trackKey\":\"sp:long\",\"cues\":[{\"time\":2.0,\"end\":22.0,\"duration\":5.0,\"eventType\":\"Annotation\",\"title\":\"Uzun Nota\"}]}";
            LyricStoryDocument sDoc; string sErr;
            Assert.That(LyricStoryParser.TryParseJson(longCueJson, out sDoc, out sErr) && sDoc.Cues.Count == 1, "9.7.0 Long 20s explicit end accepted");
            Assert.That(Math.Abs(sDoc.Cues[0].Duration - 20.0) < 0.001 && LyricStoryRenderer.FindActiveCue(sDoc, 19.5) != null && LyricStoryRenderer.FindActiveCue(sDoc, 22.0) == null,
                "9.7.0 Explicit Story end=22 stays active at 19.5s and clears at 22.0s");
        }

        // Section 22 A & B: Session Selection & Track Identity / Rapid Switches
        static void CheckSessionAndIdentity()
        {
            var cands = new List<SessionCandidateInfo>
            {
                new SessionCandidateInfo { SourceAppId = "msedge.exe", IsPlaying = true, HasTitle = true },
                new SessionCandidateInfo { SourceAppId = "Spotify.exe", IsPlaying = false, HasTitle = true },
                new SessionCandidateInfo { SourceAppId = "SpotifyAB.SpotifyMusic_zpdnekdrzrea0!Spotify", IsPlaying = true, HasTitle = true }
            };
            int playingIdx = SpotifySessionService.SelectBestSessionIndex(cands, "", "Spotify.exe");
            Assert.That(playingIdx == 2, "9.7.1 Session selector prefers Playing Spotify over Paused Spotify and refuses Edge/YouTube");

            int prefIdx = SpotifySessionService.SelectBestSessionIndex(cands, "Spotify.exe", "");
            Assert.That(prefIdx == 1, "9.7.1 Session selector respects explicit user preferred Spotify session");

            var nonSpotify = new List<SessionCandidateInfo>
            {
                new SessionCandidateInfo { SourceAppId = "chrome.exe", IsPlaying = true, HasTitle = true }
            };
            Assert.That(SpotifySessionService.SelectBestSessionIndex(nonSpotify, "", "") == -1,
                "9.7.1 Session selector rejects non-Spotify browser media sessions");

            var tOrig = new TrackIdentity { Artist = "Tarkan", Title = "Kuzu Kuzu", DurationSeconds = 234 };
            var tLive = new TrackIdentity { Artist = "Tarkan", Title = "Kuzu Kuzu (Live)", VersionTag = "live", DurationSeconds = 234 };
            var tDiffArtist = new TrackIdentity { Artist = "Sezen Aksu", Title = "Kuzu Kuzu", DurationSeconds = 234 };
            Assert.That(tOrig.StableCacheKey() != tLive.StableCacheKey() && tOrig.StableCacheKey() != tDiffArtist.StableCacheKey(),
                "9.7.1 TrackIdentity prevents cache collision across versions and artists");

            var ctrl = new TrackTransitionController();
            long genA = ctrl.BeginTrack("A");
            long genB = ctrl.BeginTrack("B");
            long genC = ctrl.BeginTrack("C");
            Assert.That(!ctrl.TryCommitLyrics(genA, "A") && !ctrl.TryCommitCover(genB, "B") && ctrl.TryCommitLyrics(genC, "C") && ctrl.CurrentPhase == TransitionPhase.LyricsReady,
                "9.7.1 Rapid A->B->C isolates superseded generations cleanly");
        }

        // Section 22 C: Playback Clock Monotonicity, Stale Reject, Pause/Seek/Sleep
        static void CheckClockPrecision()
        {
            double mono = 10.0;
            var clock = new PlaybackClock(delegate { return mono; });
            var baseUtc = new DateTimeOffset(2026, 12, 17, 19, 0, 0, TimeSpan.Zero);
            clock.ResetForTrack("trk1", 210, 1);

            Assert.That(clock.SyncExternal(1, 25.0, baseUtc, baseUtc, true, 1.0, 210), "9.7.1 Initial sync accepted");
            mono = 12.0;
            // Out-of-order older SMTC observation rejected
            Assert.That(!clock.SyncExternal(1, 10.0, baseUtc.AddSeconds(-5), baseUtc.AddSeconds(2), true, 1.0, 210),
                "9.7.1 Out-of-order SMTC sample rejected without false seek");
            Assert.Near(clock.GetPosition(), 27.0, 0.01, "9.7.1 Clock unaffected by stale out-of-order sample");

            // Duplicate identical sample does not trigger discontinuity
            long discBefore = clock.DiscontinuityGeneration;
            clock.SyncExternal(1, 25.0, baseUtc, baseUtc.AddSeconds(2), true, 1.0, 210);
            Assert.That(clock.DiscontinuityGeneration == discBefore, "9.7.1 Duplicate SMTC sample triggers zero discontinuity");

            // 12ms jitter inside 20ms deadzone ignored
            clock.SyncExternal(1, 27.012, baseUtc.AddSeconds(2), baseUtc.AddSeconds(2), true, 1.0, 210);
            Assert.That(clock.LastEventKind == TimelineEventKind.Normal, "9.7.1 0-20ms SMTC jitter suppressed in deadzone");

            // Snap on pause & zero leap on resume
            clock.Pause();
            mono = 42.0; // 30s pause
            Assert.Near(clock.GetPosition(), 27.0, 0.01, "9.7.1 Clock frozen during 30s pause");
            clock.Resume();
            Assert.Near(clock.GetPosition(), 27.0, 0.01, "9.7.1 Resume starts smoothly without jump");

            var snap = clock.CreateSnapshot(42, -0.150);
            Assert.That(snap.FrameId == 42 && Math.Abs(snap.EffectiveLyricTime - (snap.Position - 0.150)) < 1e-6,
                "9.7.1 PlaybackSnapshot carries unified calibrated EffectiveLyricTime");
        }

        // Section 22 D: Turkish Normalization, Ambiguity, Retry & Cancellation
        static void CheckLyricsMatchingAndRetry()
        {
            Assert.That(LyricsMatchScorer.NormalizeText("İSTANBUL (feat. Tarkan) — Şarkı") == "istanbul feat tarkan şarkı",
                "9.7.1 Normalization preserves Turkish characters İ/Ş");

            var q = new TrackIdentity { Artist = "Grup A", Title = "Gece", DurationSeconds = 180 };
            var candA = new LrclibCandidate { ArtistName = "Grup A", TrackName = "Gece", Duration = 180, SyncedLyrics = "[00:01.00]A" };
            var candB = new LrclibCandidate { ArtistName = "Grup A Remixers", TrackName = "Gece", Duration = 180, SyncedLyrics = "[00:01.00]B" };
            bool amb;
            var tied = new List<LyricMatchResult>
            {
                new LyricMatchResult { Score = 78.00, Confidence = LyricMatchConfidence.Medium, Candidate = candA },
                new LyricMatchResult { Score = 77.99, Confidence = LyricMatchConfidence.Medium, Candidate = candB }
            };
            var sel = LyricsMatchScorer.SelectBestWithAmbiguity(tied, out amb);
            Assert.That(amb && sel.Confidence == LyricMatchConfidence.Ambiguous, "9.7.1 Near-tied medium candidates flagged as Ambiguous");

            // Async 429 retry backoff succeeds deterministically with mock provider
            int calls = 0;
            var svc = new LyricsService();
            svc.HttpGetOverride = delegate(string url, CancellationToken ct)
            {
                calls++;
                if (calls == 1) return Task.FromResult(new HttpFetchResponse { StatusCode = 429, ErrorDetail = "Rate limit" });
                string okJson = "{\"trackName\":\"Kıyıda\",\"artistName\":\"Ahenk\",\"albumName\":\"\",\"duration\":180,\"instrumental\":false,\"syncedLyrics\":\"[00:01.00]Kıyıda\"}";
                return Task.FromResult(new HttpFetchResponse { StatusCode = 200, Body = url.Contains("/api/get") ? okJson : "[" + okJson + "]" });
            };
            var task = svc.FetchOnlineAsync(new TrackIdentity { Artist = "Ahenk", Title = "Kıyıda", DurationSeconds = 180 }, CancellationToken.None);
            task.Wait(5000);
            Assert.That(task.IsCompleted && calls >= 2 && task.Result.Document != null && task.Result.Document.HasSyncedLines,
                "9.7.1 LyricsService recovers from transient HTTP 429 via bounded retry");
        }

        // Section 22 E: TTML Safe Parser & WordTimingEstimator 2.0
        static void CheckWordTimingTtmlAndEstimator()
        {
            string ttml =
                "<?xml version=\"1.0\" encoding=\"utf-8\"?>" +
                "<tt xmlns=\"http://www.w3.org/ns/ttml\"><body><div>" +
                "<p begin=\"00:01.000\" end=\"00:03.200\"><span begin=\"00:01.000\" end=\"00:01.800\">Kıyıda</span> <span begin=\"00:02.000\" end=\"00:03.100\">parlar</span></p>" +
                "</div></body></tt>";
            var ttmlDoc = LrcParser.ParseDocument(ttml, "TTML Test");
            Assert.That(ttmlDoc.TimingKind == LyricTimingKind.WordTimed && ttmlDoc.Lines.Count == 1 && ttmlDoc.Lines[0].Words.Length == 2 && !ttmlDoc.Lines[0].Words[0].IsEstimated,
                "9.7.2 TtmlParser parses span word timings natively without estimation");

            string xxeTtml = "<!DOCTYPE tt [<!ENTITY xxe SYSTEM \"file:///c:/windows/win.ini\">]><tt><body><div><p begin=\"1s\">&xxe;</p></div></body></tt>";
            Assert.That(TtmlParser.Parse(xxeTtml).Count == 0, "9.7.2 TtmlParser strictly rejects DTD / XXE XML");

            var estSrc = LrcParser.Parse("[00:01.00]Ben seviyorum Aaaaaah\n[00:08.50]Sonraki satır");
            var est = WordTimingEstimator.Estimate(estSrc, 120, 0.9);
            Assert.That(est.Count == 2 && est[0].TimingKind == LyricTimingKind.EstimatedWord && est[0].Words.Length == 3,
                "9.7.2 WordTimingEstimator 2.0 produces EstimatedWord tokens");
            double dBen = est[0].Words[0].End - est[0].Words[0].At;
            double dSustain = est[0].Words[2].End - est[0].Words[2].At;
            Assert.That(dSustain > dBen && est[0].Words[2].End <= est[1].At,
                string.Format("9.7.2 Estimator gives longer span to sustained word ({0:F2}s > {1:F2}s) and never bleeds into next line", dSustain, dBen));
        }

        // Section 22 F: All Renderers Share Unified Boundary Timing & Karaoke Progressive Sweep
        static void CheckRendererConsistencyAndKaraoke()
        {
            var lines = LrcParser.Parse(TurkishWordLrc);
            LyricStyleId[] stylesToCheck = new[]
            {
                LyricStyleId.Constellation, LyricStyleId.Cinematic, LyricStyleId.FloatingWords,
                LyricStyleId.CodeFlow, LyricStyleId.KineticType, LyricStyleId.Editorial, LyricStyleId.Messenger
            };
            double[] sampleTimes = { 0.95, 1.00, 1.25, 1.56, 2.10, 6.45, 7.40 };
            var settings = new LightSettings { MessengerLayout = "Auto", CodeFlowStoryEnabled = true };

            for (int si = 0; si < sampleTimes.Length; si++)
            {
                double t = sampleTimes[si];
                int expectedWordIdx = -99;
                int expectedLineIdx = -99;
                for (int r = 0; r < stylesToCheck.Length; r++)
                {
                    var host = new LyricStageHost { Width = 640, Height = 360 };
                    host.SetStyle(stylesToCheck[r]);
                    host.Sync(lines, LyricTimingKind.WordTimed, t, 0.5, false, null, settings, null, "Test", "Ahenk", true, false, 1);
                    if (r == 0)
                    {
                        expectedWordIdx = host.CurrentContext.ActiveWordIndex;
                        expectedLineIdx = host.CurrentContext.ActiveLineIndex;
                    }
                    else
                    {
                        Assert.That(host.CurrentContext.ActiveWordIndex == expectedWordIdx && host.CurrentContext.ActiveLineIndex == expectedLineIdx,
                            string.Format("9.7.2 All renderers share identical word index {0} and line index {1} at t={2:F2}", expectedWordIdx, expectedLineIdx, t));
                    }
                }
            }

            // KaraokeRenderer safe boundary sweep including Turkish Unicode & end boundary
            var tb = new TextBlock();
            var kr = new KaraokeRenderer(tb);
            kr.Draw(lines[0], 1.25);
            Assert.That(KaraokeRenderer.ActiveIndex(lines[0], 1.55) == -1 && KaraokeRenderer.ActiveIndex(lines[0], 1.75) == 1,
                "9.7.2 KaraokeRenderer distinguishes exact explicit end silence from active word");
        }

        // Section 22 G: Multi-Display & Per-Device Offset Clamping
        static void CheckMultiDisplayAndCalibration()
        {
            var s = new LightSettings();
            s.SetDeviceOffsetMs("dev_bt_headset", 240);
            Assert.That(s.GetDeviceOffsetMs("dev_bt_headset") == 240, "9.7.2 Per-audio-device offset stored cleanly");
            s.SetDeviceOffsetMs("dev_bt_headset", 2500);
            Assert.That(s.GetDeviceOffsetMs("dev_bt_headset") == 1000, "9.7.2 Per-audio-device offset clamped safely to +/-1000ms");
        }

        // Section 22 H: Two-Tier L1/L2 Cache, Negative Cache, Corrupt Isolation & Eviction
        static void CheckTwoTierCache()
        {
            string tmpDir = Path.Combine(Path.GetTempPath(), "AhenkCacheTest_" + Guid.NewGuid().ToString("N"));
            try
            {
                var store = new LyricsCacheStore(tmpDir);
                var trk = new TrackIdentity { Artist = "Ahenk", Title = "Kıyıda", DurationSeconds = 180 };
                Assert.That(store.SaveOnline(trk, TurkishWordLrc), "9.7.2 L2 atomic cache write succeeds");

                var res1 = store.LoadWithDiagnostics(trk);
                Assert.That(res1.Found && res1.Document.HasSyncedLines, "9.7.2 Cache load succeeds from L1/L2");

                store.RecordVerifiedNoMatch(new TrackIdentity { Artist = "Yok", Title = "Parça", DurationSeconds = 90 });
                Assert.That(store.IsNegativeCached(new TrackIdentity { Artist = "Yok", Title = "Parça", DurationSeconds = 90 }),
                    "9.7.2 Verified no-match cached within bounded TTL");

                // Corrupt disk file never crashes load
                Directory.CreateDirectory(Path.Combine(tmpDir, "Online"));
                var corruptTrk = new TrackIdentity { Artist = "Bozuk", Title = "Dosya", DurationSeconds = 120 };
                File.WriteAllText(store.GetOnlinePath(corruptTrk), "NOT_A_VALID_LRC");
                var resBad = store.LoadWithDiagnostics(corruptTrk);
                Assert.That(!resBad.Found, "9.7.2 Corrupt L2 cache file fails safely without crashing");

                store.ClearAllCache();
                Assert.That(!store.LoadWithDiagnostics(trk).Found, "9.7.2 ClearAllCache removes both L1 and L2 entries");
            }
            finally
            {
                try { if (Directory.Exists(tmpDir)) Directory.Delete(tmpDir, true); }
                catch (Exception) { }
            }
        }

        // Regression for Music Sync, Bass Pulse, Photon, Spectrum & Director Manual Reset
        static void CheckLightingResponsivenessAndDirectorReset()
        {
            var eng = new LightingEngine();
            var moderateAudio = new AudioFrame
            {
                Energy = 0.28,
                Bass = 0.26,
                Mid = 0.24,
                Treble = 0.22,
                BassOnset = 0.28,
                FluxOnset = 0.28,
                BeatStrength = 0.30,
                HasSpectrum = false
            };

            string[] reactiveModes = { "Music Sync", "Bass Pulse", "Photon", "Spectrum" };
            for (int m = 0; m < reactiveModes.Length; m++)
            {
                eng.Reset();
                var s = new LightSettings { Mode = reactiveModes[m], Brightness = 85, GlowIntensity = 80, MotionIntensity = 100 };
                LightState st = null;
                for (int f = 0; f < 12; f++)
                    st = eng.Update(moderateAudio, s, true, 0.016, f * 0.016, null);

                double peakE = 0;
                if (st != null && st.Spatial != null)
                {
                    for (int pi = 0; pi < st.Spatial.ActivePointCount; pi++)
                        peakE = Math.Max(peakE, st.Spatial.Points[pi].Energy);
                }

                Assert.That(st != null && st.Intensity >= 0.22 && peakE >= 0.20,
                    string.Format("9.7.3 {0} stays visibly reactive under moderate/SessionPeak music (Int={1:F2}, Peak={2:F2})",
                        reactiveModes[m], st != null ? st.Intensity : 0, peakE));
            }

            // Selecting Music Sync or Bass Pulse must work directly when LightingDirectorMode is Manual
            eng.Reset();
            var sAutoDir = new LightSettings { Mode = "Bass Pulse", LightingDirectorMode = "Automatic", Brightness = 85 };
            var stAuto = eng.Update(moderateAudio, sAutoDir, true, 0.016, 0.5, null);
            string autoMode = stAuto != null ? stAuto.Mode : "";
            sAutoDir.LightingDirectorMode = "Manual";
            var stManual = eng.Update(moderateAudio, sAutoDir, true, 0.016, 0.52, null);
            Assert.That(stManual != null && stManual.Mode == "Bass Pulse" && autoMode != "Bass Pulse",
                string.Format("9.7.3 Resetting LightingDirectorMode to Manual honors selected Bass Pulse mode cleanly (auto={0}, manual={1})",
                    autoMode, stManual != null ? stManual.Mode : ""));

            // Silence decay verification: reactive modes must settle calmly in 0.0 silence after playback
            var silenceAudio = new AudioFrame { HasSpectrum = true };
            for (int m = 0; m < 2; m++)
            {
                string mode = reactiveModes[m]; // Music Sync, Bass Pulse
                eng.Reset();
                var sm = new LightSettings { Mode = mode, Brightness = 85, GlowIntensity = 80, MotionIntensity = 100 };
                for (int f = 0; f < 10; f++) eng.Update(moderateAudio, sm, true, 0.05, f * 0.05, null);
                LightState stSil = null;
                for (int f = 0; f < 30; f++) stSil = eng.Update(silenceAudio, sm, true, 0.05, 0.5 + f * 0.05, null);
                Assert.That(stSil != null && stSil.Intensity < 0.25,
                    string.Format("9.7.3 {0} decays cleanly in silence ({1:F2})", mode, stSil != null ? stSil.Intensity : 0));
            }
        }

        static DisplayDescriptor MakeDisplay(string id, int num, bool primary, double x, double y, double w, double h)
        {
            return new DisplayDescriptor
            {
                DeviceId = id, FriendlyName = id, MonitorNumber = num, IsPrimary = primary, IsConnected = true,
                PhysicalBounds = new Rect(x, y, w, h), LogicalBounds = new Rect(x, y, w, h), WorkingArea = new Rect(x, y, w, h - 40),
                DpiScale = 1.0, IsPortrait = h > w, RefreshRateHz = 60
            };
        }

        public static void RunPerformanceBenchmark()
        {
            // Benchmark cue cache lookup at 100 / 500 / 1000 / 3000 / 10000 words
            int[] sizes = { 100, 500, 1000, 3000, 10000 };
            for (int si = 0; si < sizes.Length; si++)
            {
                int words = sizes[si];
                var synthetic = new List<Line>(words / 5 + 1);
                double tCur = 0.5;
                for (int l = 0; l < words / 5; l++)
                {
                    var wa = new Word[5];
                    for (int w = 0; w < 5; w++)
                    {
                        wa[w] = new Word { At = tCur, End = tCur + 0.35, HasExplicitEnd = true, Text = "kelime" + w };
                        tCur += 0.40;
                    }
                    synthetic.Add(new Line { At = wa[0].At, End = tCur, HasExplicitEnd = true, TimingKind = LyricTimingKind.WordTimed, Text = "kelime0 kelime1 kelime2 kelime3 kelime4", Words = wa });
                }

                LyricCueBuilder.ClearTimelineCacheForTests();
                var swBuild = Stopwatch.StartNew();
                var tl = LyricCueBuilder.GetOrBuildTimeline(synthetic);
                swBuild.Stop();

                var d3 = new List<DisplayDescriptor> { MakeDisplay("B1", 1, true, 0, 0, 1280, 720), MakeDisplay("B2", 2, false, 1280, 0, 1280, 720), MakeDisplay("B3", 3, false, 2560, 0, 1280, 720) };
                var topo3 = DisplayTopology.BuildLayout(d3, new[] { "B1", "B2", "B3" }, "Compact", "Center", 0, "HideBehindBezel", "OuterPerimeter");
                var sWj = new LightSettings { MultiDisplayMode = "DualPerspective", DualChoreographyMode = "WordJourney" };
                sWj.DualRoles["B1"] = "Relay"; sWj.DualRoles["B2"] = "Relay"; sWj.DualRoles["B3"] = "Relay";
                DualPerspective.Assign(topo3, sWj);

                var swEval = Stopwatch.StartNew();
                double outS;
                for (int k = 0; k < 300; k++)
                {
                    double sample = 1.0 + (k % 100) * 0.25;
                    for (int v = 0; v < 3; v++)
                        DualPerspective.EvaluateChoreography(topo3.ActiveViewports[v], topo3, sWj, synthetic, LyricTimingKind.WordTimed, sample, 0.5, false, out outS);
                }
                swEval.Stop();
                Console.WriteLine(string.Format("  PHASE97_CUES_BENCH|words={0}|cues={1}|coldBuildMs={2:F2}|triple900EvalsMs={3:F2}|perEvalUs={4:F1}",
                    words, tl.Cues.Count, swBuild.Elapsed.TotalMilliseconds, swEval.Elapsed.TotalMilliseconds, (swEval.Elapsed.TotalMilliseconds * 1000.0) / 900.0));
                Assert.That((swEval.Elapsed.TotalMilliseconds / 900.0) < 0.25, "9.7 Cached cue lookup stays sub-0.25ms even at " + words + " words");
            }

            // Clock + Stage Sync + RTB Render + L1 Cache lookup benchmark
            var host = new LyricStageHost { Width = 1280, Height = 720 };
            host.SetStyle(LyricStyleId.KineticType);
            host.Measure(new Size(1280, 720)); host.Arrange(new Rect(0, 0, 1280, 720));
            var rtb = new RenderTargetBitmap(1280, 720, 96, 96, PixelFormats.Pbgra32);
            var lines = LrcParser.Parse(TurkishWordLrc);
            var cfg = new LightSettings { IntelligentDirectionEnabled = true };

            const int N = 120;
            var renderMs = new List<double>(N);
            var syncMs = new List<double>(N);
            var sw = new Stopwatch();
            int gc0Before = GC.CollectionCount(0), gc1Before = GC.CollectionCount(1);
            for (int i = 0; i < N; i++)
            {
                double t = 1.0 + i * 0.04;
                sw.Restart();
                host.Sync(lines, LyricTimingKind.WordTimed, t, 0.6, false, null, cfg, null, "Kıyıda", "Ahenk", true, false, 1);
                host.UpdateLayout();
                sw.Stop();
                syncMs.Add(sw.Elapsed.TotalMilliseconds);

                sw.Restart();
                rtb.Clear(); rtb.Render(host);
                sw.Stop();
                renderMs.Add(sw.Elapsed.TotalMilliseconds);
            }
            syncMs.Sort(); renderMs.Sort();
            double wsMb = Process.GetCurrentProcess().WorkingSet64 / (1024.0 * 1024.0);
            Console.WriteLine(string.Format("  PHASE97_BENCH|sync_p50={0:F3}ms|sync_p95={1:F3}ms|rtbRender_p50={2:F2}ms|rtbRender_p95={3:F2}ms|rtbRender_p99={4:F2}ms|gc0={5}|gc1={6}|wsMB={7:F1}",
                syncMs[N / 2], syncMs[(int)(N * 0.95)], renderMs[N / 2], renderMs[(int)(N * 0.95)], renderMs[N - 1],
                GC.CollectionCount(0) - gc0Before, GC.CollectionCount(1) - gc1Before, wsMb));
            Assert.That(syncMs[(int)(N * 0.95)] < 4.0 && renderMs[(int)(N * 0.95)] < 10.0, "9.7 Sync & Render stay within real-time frame budget");
        }
    }
}
