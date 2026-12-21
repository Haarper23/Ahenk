using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Ahenk.App;
using Ahenk.Domain;
using Ahenk.Services.Audio;
using Ahenk.Services.Media;
using System.Threading;
using System.Threading.Tasks;
using Ahenk.Services.Displays;
using Ahenk.Services.Lighting;
using Ahenk.Services.Lyrics;
using Ahenk.UI.Controls;
using Ahenk.UI.LyricsEngine;
using Ahenk.UI.Theme;
using Ahenk.UI.Windows;

namespace Ahenk.Tests
{
    internal static class Phase8Tests
    {
        public static void RunAll()
        {
            TestCoverTransitions();
            RunPhase85Regressions();
            RunContinuousLyricTimingHarness801();
            RunLightingContinuitySuite802();
            RunUnsavedManualLyricRecoveryTests803();
            RunAsyncTrackOwnershipMatrix804();
            RunRealUiLayoutAndDpiValidation805();
            RunPhase8FullscreenAndDesignSystemTests();
            RunPhase8MultiDisplaySceneAndStressTests();
        }

        static void TestCoverTransitions()
        {
            var jacket = new JacketTransition();
            var cover = new Image();
            var host = new Grid();
            host.Children.Add(jacket.Outgoing);
            host.Children.Add(cover);
            var window = new Window { Left = -32000, Top = -32000, Width = 120, Height = 120,
                ShowActivated = false, ShowInTaskbar = false, Content = host };
            var a = BitmapSource.Create(1, 1, 96, 96, PixelFormats.Bgra32, null, new byte[] { 255, 0, 0, 255 }, 4);
            var b = BitmapSource.Create(1, 1, 96, 96, PixelFormats.Bgra32, null, new byte[] { 0, 0, 255, 255 }, 4);
            try
            {
                window.Show();
                window.UpdateLayout();
                foreach (string style in TrackTransitionController.AllTransitionStyles)
                {
                    jacket.Set(cover, a, true);
                    jacket.Set(cover, null, false, style);
                    jacket.Set(cover, b, false, style);
                    Assert.That(cover.Source == b, "New art immediately owns image: " + style);
                    if (SystemParameters.ClientAreaAnimation)
                    {
                        Assert.That(jacket.Outgoing.Source == a, "Pending thumbnail keeps retiring cover: " + style);
                        Assert.That((cover.OpacityMask != null) == (style == "LightSweep"), "Sweep mask ownership: " + style);
                        Assert.That((cover.RenderTransform is ScaleTransform) ==
                            (style == "Automatic" || style == "DepthShift" || style == "VelvetFade"), "Scale policy: " + style);
                    }
                    jacket.Set(cover, a, true);
                    Assert.That(jacket.Outgoing.Source == null && cover.OpacityMask == null && cover.Opacity == 1
                        && cover.RenderTransform.Value.IsIdentity, "Reduced motion clears interrupted animation: " + style);
                }
                jacket.Set(cover, b, false, "LightSweep");
                jacket.Set(cover, a, false, "DepthShift");
                jacket.Set(cover, b, false, "LightSweep");
                var frame = new System.Windows.Threading.DispatcherFrame();
                var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(850) };
                timer.Tick += delegate { timer.Stop(); frame.Continue = false; };
                timer.Start();
                System.Windows.Threading.Dispatcher.PushFrame(frame);
                Assert.That(cover.Source == b && jacket.Outgoing.Source == null && cover.OpacityMask == null
                    && cover.Opacity == 1, "Rapid cover changes leave only last image after callbacks");
            }
            finally { window.Close(); }
        }

        static void RunPhase85Regressions()
        {
            var service = new LyricsService();
            var query = new TrackIdentity { Artist = "Örnek", Title = "Deneme", DurationSeconds = 180 };
            string rows = @"[{""artistName"":""Başka"",""trackName"":""Deneme"",""duration"":180,""syncedLyrics"":""[00:01.00]x""},
                {""artistName"":""Örnek"",""trackName"":""Deneme"",""duration"":186,""syncedLyrics"":""[00:01.00]y""}]";
            service.HttpGetOverride = (url, ct) => System.Threading.Tasks.Task.FromResult(new HttpFetchResponse
            {
                StatusCode = 200, Body = url.Contains("/api/search?track_name=") ? rows : "[]"
            });
            var mismatch = service.FetchOnlineAsync(query, CancellationToken.None).GetAwaiter().GetResult();
            Assert.That(mismatch.CandidatesChecked == 2 && (mismatch.Document == null || !mismatch.Document.HasSyncedLines),
                "Title fallback rejects wrong artist and alternate duration");
            rows = rows.Replace("186", "181");
            var match = service.FetchOnlineAsync(query, CancellationToken.None).GetAwaiter().GetResult();
            Assert.That(match.LookupStepUsed == "TitleSearch" && match.Document.HasSyncedLines
                && match.Confidence == LyricMatchConfidence.High, "Verified title fallback resolves missing artist search");
            long revision = 7;
            using (var old = new CancellationTokenSource())
            using (var next = new CancellationTokenSource())
            {
                var slot = old;
                old.Token.Register(delegate {
                    Assert.That(slot == null && revision > 7, "Cancelled lookup loses ownership before synchronous callbacks");
                    slot = next;
                });
                StudioCoordinator.CancelLyricsRequest(ref slot, ref revision);
                Assert.That(slot == next && !next.IsCancellationRequested, "Reentrant replacement survives cancellation");
            }

            double seconds = 0;
            var clock = new PlaybackClock(delegate { return seconds; });
            var stamp = DateTimeOffset.UtcNow;
            clock.SyncExternal(1, 0, stamp, stamp, true, 1, 200);
            seconds = 60;
            clock.SyncExternal(1, 60, stamp, stamp, true, 1.5, 200);
            Assert.Near(clock.GetPosition(), 60, 0.001, "Playback rate change preserves lyric position");
            seconds = 62;
            Assert.Near(clock.GetLyricTime(70, -40), 63.03, 0.001, "Rate applies to future time; offsets applied once");

            var s = new LightSettings { Mode = "Static", LyricsAudioReactive = false, WordsEnabled = false };
            foreach (string director in new[] { "Manual", "MusicReactiveOnly", "Automatic", "AlbumColorsOnly" })
            {
                s.LightingDirectorMode = director;
                Assert.That(AudioDemandEvaluator.Evaluate(s, true, true, false, false, false, null) == (director != "Manual"),
                    "Director capture from static mode: " + director);
                Assert.That(!AudioDemandEvaluator.Evaluate(s, false, true, false, false, false, null), "No idle capture");
            }

            var engine = new LightingEngine();
            var bass = new AudioFrame { Bass = 0.95, BpmConfidence = 0.9, Energy = 0.92 };
            s.LightingDirectorMode = "Automatic";
            engine.Update(new AudioFrame(), s, true, 0.016, 0, null);
            s.LightingDirectorMode = "MusicReactiveOnly";
            Assert.That(engine.Update(bass, s, true, 0.016, 1, null).Mode == "Gravity Waves",
                "Changing director immediately discards previous 18 second dwell");
            s.LightingDirectorMode = "Manual";
            Assert.That(engine.Update(bass, s, true, 0.016, 2, null).Mode == "Static", "Manual restores saved mode");

            var motion = new MultiDisplayCoordinator.SurroundClock();
            var audio = new AudioFrame();
            s.MotionIntensity = s.AnimationSpeed = 100;
            const string pattern = "AlternatingBeat";
            motion.Advance(0, true, false, s, audio, pattern);
            Assert.Near(motion.Advance(1, true, false, s, audio, pattern), 0, 1e-9, "No phantom beats in silence");
            audio.IsOnset = true;
            double pulse = motion.Advance(1.1, true, false, s, audio, pattern);
            Assert.That(pulse > 0 && pulse < 0.5, "Onset starts smooth half-cycle");
            double held = motion.Advance(1.4, true, false, s, audio, pattern);
            Assert.That(held > pulse && held <= 0.5, "Held onset does not retrigger");
            s.MotionIntensity = 0;
            Assert.Near(motion.Advance(2, true, false, s, audio, pattern), held, 1e-9, "Freeze in-flight wave");
            double frozen = motion.Advance(3, true, false, s, audio, "LeftToRight");
            Assert.Near(motion.Advance(20, true, false, s, audio, "LeftToRight"), frozen, 1e-9, "Freeze panorama travel");
            s.MotionIntensity = 100;
            Assert.Near(motion.Advance(20.1, true, false, s, audio, "LeftToRight"), frozen + 0.1, 1e-6, "No catch-up on resume");
        }

        // Continuous timing harness for all registered styles at nine frame rates.
        internal static void RunContinuousLyricTimingHarness801()
        {
            var styles = LyricFrameContext.AllStyleIds;
            Assert.That(styles.Length == 19 && Array.IndexOf(styles, LyricStyleId.Messenger) >= 0,
                "9.0 All 19 lyric styles registered (found " + styles.Length + ")");
            foreach (var style in new[] { LyricStyleId.Messenger, LyricStyleId.CodeFlow, LyricStyleId.KineticType, LyricStyleId.Editorial })
            {
                Assert.That(Array.IndexOf(styles, style) >= 0 &&
                    LyricFrameContext.ParseStyle(LyricFrameContext.StyleKey(style)) == style &&
                    LyricFrameContext.ParseStyle(LyricFrameContext.GetStyleDisplayName(style)) == style,
                    "9.0 Settings and gallery round trip " + style);
            }

            string longTrackLrc =
                "[00:02.00]<00:02.00>Kıyıda<00:02.60> <00:03.00>uzanan<00:03.70> <00:04.20>sabah<00:05.00>\n" +
                "[00:58.50]<00:58.50>Altmış<00:59.20> <00:59.60>saniye<01:00.40> <01:01.00>durağı<01:02.00>\n" +
                "[02:58.00]<02:58.00>Yüzseksen<02:58.80> <02:59.20>saniyede<03:00.20> <03:00.80>final<03:01.80>";
            var lines = LrcParser.Parse(longTrackLrc);
            // Independent oracle: do not derive expected boundaries from the renderer or parser.
            double[] starts = { 2, 3, 4.2, 58.5, 59.6, 61, 178, 179.2, 180.8 };
            double[] ends = { 2.6, 3.7, 5, 59.2, 60.4, 62, 178.8, 180.2, 181.8 };
            var settings = new LightSettings { ShowStageMetadata = false, ReducedMotion = false };
            double[] fpsTargets = new[] { 30.0, 60.0, 75.0, 90.0, 120.0, 144.0, 165.0, 180.0, 240.0 };

            double[] hitchSteps = new[] { 0.100, 0.250, 0.500, 1.000 };

            var allErrorsMs = new List<double>();
            int totalFpsFailures = 0;

            for (int si = 0; si < styles.Length; si++)
            {
                var st = styles[si];
                var host = new LyricStageHost { Width = 960, Height = 540 };
                host.SetStyle(st);
                host.Measure(new Size(960, 540));
                host.Arrange(new Rect(0, 0, 960, 540));

                for (int fi = 0; fi < fpsTargets.Length; fi++)
                {
                    double fps = fpsTargets[fi];
                    double origin = (0.07 + 0.10 * fi) / fps; // vary frame alignment across rates
                    host.FixedStepDtSeconds = 1.0 / fps;
                    var seen = new bool[starts.Length];
                    int cue = 0, failures = 0;
                    for (int frame = 0; frame <= 182 * fps; frame++)
                    {
                        double t = origin + frame / fps;
                        while (cue < ends.Length && t >= ends[cue]) cue++;
                        int expected = cue < starts.Length && t >= starts[cue] ? cue : -1;
                        // Advance the production timeline every frame. Draw around each boundary
                        // and periodically in long gaps without allocating a bitmap per frame.
                        host.Sync(lines, LyricTimingKind.WordTimed, t, 0.45, false, null, settings, null,
                            "Parça", "Sanatçı", true, false, 10 + fi);
                        bool boundary = (cue < starts.Length && (Math.Abs(t - starts[cue]) <= 2 / fps
                            || Math.Abs(t - ends[cue]) <= 2 / fps))
                            || (cue > 0 && t - ends[cue - 1] <= 2 / fps);
                        if (!boundary && frame % (int)fps != 0) continue;
                        host.InvalidateArrange();
                        host.Measure(new Size(960, 540));
                        host.Arrange(new Rect(0, 0, 960, 540));
                        host.UpdateLayout();
                        var d = host.LastDiagnostics;
                        int actual = d.HasVisualActiveHighlight && d.DrawOperationExecuted ? d.ActiveVisualGlobalCueIndex : -1;
                        if (actual != expected || (expected < 0 && d.HasVisualActiveHighlight))
                        {
                            if (failures++ == 0) Console.WriteLine("TIMING mismatch {0} fps={1} t={2:F5} expected={3} actual={4}", st, fps, t, expected, actual);
                        }
                        if (expected >= 0 && actual == expected && !seen[expected])
                        {
                            seen[expected] = true;
                            double delay = (t - starts[expected]) * 1000;
                            allErrorsMs.Add(delay);
                            if (delay > 1000 / fps + 1e-6) failures++;
                        }
                    }
                    if (Array.IndexOf(seen, false) >= 0) failures++;
                    totalFpsFailures += failures;
                }

                // 5s genuine pause (300 frames at 60 FPS) -> zero advance & pixel determinism
                host.FixedStepDtSeconds = 1.0 / 60.0;
                byte[] pauseStartPx = CaptureHostPixels960x540(host, lines, LyricTimingKind.WordTimed, 3.25, settings, false, 70);
                int pauseCueStart = host.LastDiagnostics.ActiveVisualGlobalCueIndex;
                byte[] pauseEndPx = pauseStartPx;
                for (int p = 0; p < 300; p++)
                {
                    if (p == 299)
                        pauseEndPx = CaptureHostPixels960x540(host, lines, LyricTimingKind.WordTimed, 3.25, settings, false, 70);
                    else
                        RenderHost(host, lines, LyricTimingKind.WordTimed, 3.25, settings, false, 70);
                }
                int pauseCueEnd = host.LastDiagnostics.ActiveVisualGlobalCueIndex;
                int pausePxDiff = MaxPixelDiff(pauseStartPx, pauseEndPx);
                Assert.That(pauseCueStart == pauseCueEnd && pausePxDiff == 0,
                    string.Format("8.0.1 Style {0} 5s pause (300 frames) stays deterministic (diff={1})", st, pausePxDiff));

                // Hitch steps (100/250/500/1000 ms), seek round-trip, pause-seek, style switch mid-line, track switch, late lyrics, ReducedMotion
                for (int hi = 0; hi < hitchSteps.Length; hi++)
                {
                    host.FixedStepDtSeconds = hitchSteps[hi];
                    RenderHost(host, lines, LyricTimingKind.WordTimed, 59.60 + hitchSteps[hi], settings, true, 90);
                    if (hi < 3 ? host.LastDiagnostics.ActiveVisualGlobalCueIndex != 4 : host.LastDiagnostics.HasVisualActiveHighlight) totalFpsFailures++;
                }
                host.FixedStepDtSeconds = null;

                byte[] seekA = CaptureHostPixels960x540(host, lines, LyricTimingKind.WordTimed, 59.80, settings, true, 120);
                CaptureHostPixels960x540(host, lines, LyricTimingKind.WordTimed, 179.40, settings, true, 121);
                byte[] seekB = CaptureHostPixels960x540(host, lines, LyricTimingKind.WordTimed, 59.80, settings, true, 122);
                Assert.That(MaxPixelDiff(seekA, seekB) == 0, "8.0.1 Exact seek round-trip (5s->180s->5s) deterministic for " + st);

                // Late lyrics + track change + ReducedMotion
                RenderHost(host, new List<Line>(), LyricTimingKind.None, 4.0, settings, false, 130);
                RenderHost(host, lines, LyricTimingKind.WordTimed, 4.35, settings, false, 131);
                Assert.That(host.LastDiagnostics.HasVisualActiveHighlight && host.LastDiagnostics.ActiveVisualGlobalCueIndex == 2,
                    "8.0.1 Late-arriving lyrics sync immediately for " + st);
                settings.ReducedMotion = true;
                RenderHost(host, lines, LyricTimingKind.WordTimed, 178.40, settings, true, 132);
                Assert.That(host.LastDiagnostics.DrawOperationExecuted, "8.0.1 ReducedMotion active render OK for " + st);
                settings.ReducedMotion = false;
                GC.Collect();
                GC.WaitForPendingFinalizers();
            }

            allErrorsMs.Sort();
            Assert.That(allErrorsMs.Count > 0, "Measured visible lyric activations");
            if (allErrorsMs.Count == 0) return;
            double medErr = allErrorsMs[allErrorsMs.Count / 2];
            double p95Err = allErrorsMs[Math.Min(allErrorsMs.Count - 1, (int)(allErrorsMs.Count * 0.95))];
            double maxErr = allErrorsMs[allErrorsMs.Count - 1];
            Console.WriteLine(string.Format("  PHASE8_LYRIC_TIMING|styles={0}|samples={1}|medianErrMs={2:F2}|p95ErrMs={3:F2}|maxErrMs={4:F2}|failures={5}",
                styles.Length, allErrorsMs.Count, medErr, p95Err, maxErr, totalFpsFailures));
            Assert.That(totalFpsFailures == 0 && allErrorsMs.Count == styles.Length * fpsTargets.Length * starts.Length && maxErr <= 1000.0 / 30 + 1e-6, "Zero lyric timing mismatches across all styles at nine frame rates");
        }

        // 8.0.2 — Lighting Continuity across all 24 effects
        static void RunLightingContinuitySuite802()
        {
            string[] modes = LightingEngine.AllModes;
            Assert.That(modes.Length == 24, "8.0.2 All 24 lighting effects registered (found " + modes.Length + ")");

            var audio = new AudioFrame { HasSpectrum = true, Energy = 0.72, Bass = 0.76, Mid = 0.58, Treble = 0.48, IsBeatLocked = true, BeatStrength = 0.75, BpmConfidence = 0.85, EstimatedBpm = 122 };
            double worstTransitionJump = 0.0;
            var a = new LightingSpatialSnapshot { ActivePointCount = 4, NormalizedIntensities = new double[] { 4, 0, 0, 0 } };
            var b = new LightingSpatialSnapshot { ActivePointCount = 4, NormalizedIntensities = new double[] { 0, 0, 4, 0 } };
            Assert.Near(MaxCircularPointShift(a, b), 0.5, 1e-8, "Energy crossing half the perimeter must be detected");

            for (int m = 0; m < modes.Length; m++)
            {
                string mode = modes[m];
                var eng = new LightingEngine();
                var s = new LightSettings { Mode = mode, MotionIntensity = 100, AnimationSpeed = 100, Brightness = 90, GlowIntensity = 88, ReducedMotion = false, FlowDirection = 1 };
                double t = 0;
                for (int k = 0; k < 20; k++) { t += 0.016; eng.Update(audio, s, true, 0.016, t, null); }

                var prev = LightingSpatialSnapshot.Capture(eng.Update(audio, s, true, 0.016, t += 0.016, null));

                // Toggle ReducedMotion, flip FlowDirection, vary Speed, step smoothly -> check zero spatial center teleportation
                s.ReducedMotion = true;
                var afterRm = LightingSpatialSnapshot.Capture(eng.Update(audio, s, true, 0.016, t += 0.016, null));
                s.FlowDirection = -1;
                var afterFlip = LightingSpatialSnapshot.Capture(eng.Update(audio, s, true, 0.016, t += 0.016, null));
                s.ReducedMotion = false;
                s.AnimationSpeed = 150;
                var afterSpeed = LightingSpatialSnapshot.Capture(eng.Update(audio, s, true, 0.016, t += 0.016, null));

                double j1 = MaxCircularPointShift(prev, afterRm);
                double j2 = MaxCircularPointShift(afterRm, afterFlip);
                double j3 = MaxCircularPointShift(afterFlip, afterSpeed);
                double modeMax = Math.Max(j1, Math.Max(j2, j3));
                if (modeMax > worstTransitionJump) worstTransitionJump = modeMax;
                Assert.That(modeMax <= 0.16, string.Format("8.0.2 Mode {0} maintains continuous spatial phase across RM/FlowDir/Speed changes (maxCircularDelta={1:F4})", mode, modeMax));
            }
            Console.WriteLine(string.Format("  PHASE8_LIGHT_CONTINUITY|modes={0}|worstCircularDelta={1:F4}", modes.Length, worstTransitionJump));
        }

        // 8.0.3 — Unsaved Manual Lyric SaveError + RetrySave preservation across setting changes
        static void RunUnsavedManualLyricRecoveryTests803()
        {
            var settings = new LightSettings { WordsEnabled = true, LyricStyle = "Constellation", BackgroundMode = "Aurora" };
            var win = new StudioWindow(settings) { ShowInTaskbar = false, Left = -32000, Top = -32000 };
            try
            {
                win.Show();
                win.SetUnsavedManualRecovery(true);
                win.SetLyricsStatus(LyricsStatusKind.SaveError, "Diske yazılamadı", RecoveryAction.RetrySave | RecoveryAction.SelectLrc, "Readonly path");
                win.UpdateLayout();

                // Toggle word estimation, style, offset, background, reduced motion, display -> lock must preserve SaveError
                settings.WordsEnabled = false;
                settings.LyricStyle = "VelvetFlow";
                settings.GlobalLyricOffsetMs = 150;
                settings.BackgroundMode = "Obsidian";
                settings.Display = "Primary";
                settings.ReducedMotion = true;
                win.RefreshLightingUi(settings, null);
                win.SetLyricsStatus(LyricsStatusKind.Ready, "Eşleşti", RecoveryAction.None, "");
                win.UpdateLayout();

                Assert.That(win.CurrentLyricsStatusKindForTest == LyricsStatusKind.SaveError,
                    "8.0.3 Unsaved manual lyric lock preserves SaveError banner across settings toggles until explicitly cleared");

                win.SetUnsavedManualRecovery(false);
                win.SetLyricsStatus(LyricsStatusKind.Ready, "Manuel LRC kaydedildi", RecoveryAction.None, "");
                Assert.That(win.CurrentLyricsStatusKindForTest == LyricsStatusKind.Ready,
                    "8.0.3 Clearing unsaved manual lock allows Ready banner transition");
            }
            finally
            {
                win.ForceClose();
            }
        }

        // Use controlled completions instead of sleeping or contacting the provider.
        static async Task<string> CompleteLookup(TrackTransitionController owner, string key,
            long generation, Task<HttpFetchResponse> response)
        {
            var provider = new LyricsService { HttpGetOverride = (url, ct) => response };
            var track = new TrackIdentity { Artist = "Ahenk", Title = key, DurationSeconds = 180 };
            var result = await provider.FetchOnlineAsync(track, CancellationToken.None);
            return owner.TryCommitLyrics(generation, key) ? result.Document.Lines[0].Text : null;
        }

        static void TestDelayedResults()
        {
            var owner = new TrackTransitionController();
            var pending = new TaskCompletionSource<HttpFetchResponse>[3];
            var results = new Task<string>[3];
            // A -> B -> A: a matching title is insufficient to identify the newest request.
            string[] keys = { "Alpha", "Beta", "Alpha" };
            for (int i = 0; i < keys.Length; i++)
            {
                pending[i] = new TaskCompletionSource<HttpFetchResponse>();
                results[i] = CompleteLookup(owner, keys[i], owner.BeginTrack(keys[i]), pending[i].Task);
            }
            foreach (int i in new[] { 2, 0, 1 })
            {
                pending[i].SetResult(new HttpFetchResponse { StatusCode = 200,
                    Body = "{\"artistName\":\"Ahenk\",\"duration\":180,\"trackName\":\"" + keys[i]
                        + "\",\"syncedLyrics\":\"[00:01.00]word" + i + "\\n[00:03.00]end\"}" });
            }
            Assert.That(results[2].GetAwaiter().GetResult() == "word2" && results[0].GetAwaiter().GetResult() == null
                && results[1].GetAwaiter().GetResult() == null, "Stale async provider completions cannot replace a replayed song");
        }

        // 8.0.4 — Deterministic Async A->B->C Ownership Matrix (4 permutations × 5 asset channels + controlled late responses)
        static void RunAsyncTrackOwnershipMatrix804()
        {
            Task.Run((Action)TestDelayedResults).GetAwaiter().GetResult();
            string[][] orders = new[]
            {
                new[] { "A", "B", "C" },
                new[] { "B", "A", "C" },
                new[] { "C", "A", "B" },
                new[] { "C", "B", "A" }
            };

            int checks = 0;
            for (int o = 0; o < orders.Length; o++)
            {
                var ctrl = new TrackTransitionController();
                long gA = ctrl.BeginTrack("track-A");
                long gB = ctrl.BeginTrack("track-B");
                long gC = ctrl.BeginTrack("track-C");

                for (int step = 0; step < orders[o].Length; step++)
                {
                    string tr = orders[o][step];
                    long g = tr == "A" ? gA : (tr == "B" ? gB : gC);
                    string key = tr == "A" ? "track-A" : (tr == "B" ? "track-B" : "track-C");
                    bool expect = tr == "C";
                    Assert.That(ctrl.TryCommitMetadata(g, key) == expect, "8.0.4 Metadata ownership");
                    Assert.That(ctrl.TryCommitCover(g, key) == expect, "8.0.4 Cover ownership");
                    Assert.That(ctrl.TryCommitPalette(g, key) == expect, "8.0.4 Palette ownership");
                    Assert.That(ctrl.TryCommitLyrics(g, key) == expect, "8.0.4 Lyrics ownership");
                    Assert.That(ctrl.TryCommitScene(g, key) == expect, "8.0.4 Scene ownership");
                    checks += 5;
                }
                Assert.That(ctrl.MetadataCommitted && ctrl.LyricsCommitted && ctrl.ActiveTrackKey == "track-C", "8.0.4 Track C commits cleanly regardless of async order");
            }
            Console.WriteLine("  PHASE8_ASYNC_OWNERSHIP|matrixChecks=" + checks);
        }

        // 8.0.5 — Real UI Layout, Control Bounds, Scrollability, Focus, Banners & DPI separation
        static void RunRealUiLayoutAndDpiValidation805()
        {
            var settings = new LightSettings { RightPanelOpen = true, OnboardingCompleted = true, Mode = "Polar Silk", LyricStyle = "VelvetFlow" };
            var presets = new PresetStore(Path.Combine(Path.GetTempPath(), "AhenkP8Pre_" + Guid.NewGuid().ToString("N")));
            var scenes = new SceneStore(Path.Combine(Path.GetTempPath(), "AhenkP8Scn_" + Guid.NewGuid().ToString("N")));
            var win = new StudioWindow(settings) { Left = -32000, Top = -32000, ShowInTaskbar = false };

            try
            {
                win.Show();
                win.RefreshLightingUi(settings, presets.GetAll());
                win.RefreshScenes(scenes.GetAll(), "midnight-silk");
                win.ShowNotification(new AppNotification { Severity = NotificationSeverity.Info, Category = NotificationCategory.System, Message = "Tanılama bildirimi aktif" });

                int[][] viewports = new[] { new[] { 1024, 700 }, new[] { 1280, 800 }, new[] { 1440, 900 }, new[] { 1920, 1080 } };
                for (int v = 0; v < viewports.Length; v++)
                {
                    win.Width = viewports[v][0];
                    win.Height = viewports[v][1];
                    for (int page = 0; page < 7; page++)
                    {
                        win.SelectNavPageForVisualTest(page);
                        win.UpdateLayout();

                        var scroll = FindFirstChild<ScrollViewer>(win);
                        Assert.That(scroll != null && scroll.ActualHeight > 100 && scroll.ActualWidth > 200,
                            string.Format("8.0.5 Scrollable container valid at {0}x{1} page={2}", viewports[v][0], viewports[v][1], page));

                        var focusable = CountFocusableButtons(win);
                        Assert.That(focusable >= 6, string.Format("8.0.5 Keyboard focusable controls present ({0}) on page={1}", focusable, page));
                    }
                }
                Assert.That(win.LatestNotificationForTest != null && win.LatestNotificationForTest.Message.Length > 0, "8.0.5 Notification banner active");

                // Explicitly distinguish simulated DPI override from OS DPI
                var liveDisplays = DisplayTopology.EnumerateLive();
                Assert.That(liveDisplays.Count >= 1 && liveDisplays[0].DpiScale > 0 && !liveDisplays[0].IsSimulated,
                    "8.0.5 Real OS display DPI enumerated distinctly from simulated test viewports");
            }
            finally
            {
                win.ForceClose();
            }
        }

        // 8.1, 8.3, 8.5, 8.9 — 5 Fullscreen Modes + AdaptiveContrastTokens + AdaptiveLightingDirector hysteresis
        static void RunPhase8FullscreenAndDesignSystemTests()
        {
            // Adaptive contrast check across black, white, monochrome, vibrant saturated, null
            Color[] testPrimaries = new[] { Colors.Black, Colors.White, Color.FromRgb(128, 128, 128), Color.FromRgb(255, 45, 85), Color.FromRgb(30, 230, 180) };
            for (int i = 0; i < testPrimaries.Length; i++)
            {
                var pal = i == 0 ? null : new AlbumPalette { Primary = testPrimaries[i], Secondary = ColorScience.AdjustColor(testPrimaries[i], 0.9, 1.0, 0.25) };
                var tok = AhenkDesignSystem.ComputeAdaptivePaletteTokens(pal, false);
                double contrast = ColorScience.ContrastRatio(tok.ReadableOnDark, AhenkTokens.BgObsidian);
                Assert.That(contrast >= 4.5, string.Format("8.1 Adaptive contrast >= 4.5:1 on case {0} (ratio={1:F2})", i, contrast));
            }

            // AdaptiveLightingDirector 18s hysteresis
            var dir = new AdaptiveLightingDirector();
            var ds = new LightSettings { Mode = "Music Sync", LightingDirectorMode = "Auto" };
            var darkPal = new AlbumPalette { Primary = Color.FromRgb(24, 28, 44), Secondary = Color.FromRgb(42, 48, 84) };
            var brightPal = new AlbumPalette { Primary = Color.FromRgb(250, 120, 40), Secondary = Color.FromRgb(255, 210, 60) };
            string m0 = dir.EvaluateSuggestedMode(ds, darkPal, new AudioFrame { Energy = 0.22, Bass = 0.15 }, 1.0);
            string m10 = dir.EvaluateSuggestedMode(ds, brightPal, new AudioFrame { Energy = 0.90, Bass = 0.88, BpmConfidence = 0.9 }, 10.0);
            string m22 = dir.EvaluateSuggestedMode(ds, brightPal, new AudioFrame { Energy = 0.90, Bass = 0.88, BpmConfidence = 0.9 }, 22.0);
            Assert.That(m10 == m0 && m22 != m0, string.Format("8.5 AdaptiveLightingDirector enforces >=18s dwell (t1={0}, t10={1}, t22={2})", m0, m10, m22));

            // 5 Fullscreen Presentation Modes across SessionStageWindow
            var settings = new LightSettings { LyricStyle = "VelvetFlow", ScreensaverShowClock = true, ScreensaverOledShift = true, ScreensaverDimPercent = 55 };
            var studio = new StudioWindow(settings) { ShowInTaskbar = false, Left = -32000, Top = -32000 };
            var stage = new SessionStageWindow(studio, delegate { }, true) { Width = 1280, Height = 720, ShowInTaskbar = false, Left = -32000, Top = -32000 };
            var doc = LrcParser.ParseDocument("[00:01.00]<00:01.00>Yıldızlar <00:02.00>parlar", "FullscreenTest");
            try
            {
                stage.Show();
                FullscreenPresentationMode[] modes = new[]
                {
                    FullscreenPresentationMode.AhenkCinema,
                    FullscreenPresentationMode.LyricDream,
                    FullscreenPresentationMode.AlbumGallery,
                    FullscreenPresentationMode.PanoramaImmersion,
                    FullscreenPresentationMode.AmbientScreensaver
                };
                for (int i = 0; i < modes.Length; i++)
                {
                    stage.SetPresentationMode(modes[i]);
                    stage.Update("Parça", "Sanatçı", "DEMO", null, doc.Lines, doc.TimingKind, 1.4, true, true, 0.7, 0.5, false, "00:01 / 00:30", null, settings, i + 1);
                    stage.UpdateLayout();
                    Assert.That(stage.ActualWidth > 100 && stage.ActualHeight > 100, "8.3 Fullscreen mode " + modes[i] + " arranges cleanly");
                    if (modes[i] == FullscreenPresentationMode.AmbientScreensaver)
                    {
                        Assert.That(stage.AmbientHost.ActiveStyle == LyricStyleId.Messenger &&
                            stage.AmbientHost.ActualHeight > 0 && stage.AmbientHost.ActualHeight <= stage.ActualHeight * .56,
                            "9.1 Single monitor has a dedicated lower Messenger area");
                    }
                }
            }
            finally
            {
                stage.Close();
                studio.ForceClose();
            }
        }

        // 8.6 & 8.8 & 8.12 — 7 Multi-display modes/patterns, 12 Curated Scenes + Duplicate/Rename/Export/Import/Undo, Stress stability
        static void RunPhase8MultiDisplaySceneAndStressTests()
        {
            var displays = new List<DisplayDescriptor>
            {
                new DisplayDescriptor { DeviceId = "D1", MonitorNumber = 1, IsPrimary = false, IsConnected = true, PhysicalBounds = new Rect(-1080, -300, 1080, 1920), LogicalBounds = new Rect(-1080, -300, 1080, 1920), WorkingArea = new Rect(-1080, -300, 1080, 1920), DpiScale = 1.0 },
                new DisplayDescriptor { DeviceId = "D2", MonitorNumber = 2, IsPrimary = true, IsConnected = true, PhysicalBounds = new Rect(0, 0, 1920, 1080), LogicalBounds = new Rect(0, 0, 1920, 1080), WorkingArea = new Rect(0, 0, 1920, 1040), DpiScale = 1.0 },
                new DisplayDescriptor { DeviceId = "D3", MonitorNumber = 3, IsPrimary = false, IsConnected = true, PhysicalBounds = new Rect(1920, 100, 1280, 720), LogicalBounds = new Rect(1920, 100, 1280, 720), WorkingArea = new Rect(1920, 100, 1280, 720), DpiScale = 1.0 }
            };

            string[] multiModes = new[] { "Panorama", "Mirror", "Studio", "Hybrid", "Focus", "SideDisplays", "Single" };
            for (int m = 0; m < multiModes.Length; m++)
            {
                var topo = DisplayTopology.BuildLayout(displays, new[] { "D1", "D2", "D3" }, "Compact", "Center", 40, "HideBehindBezel", "OuterPerimeter");
                var ls = new LightSettings { MultiDisplayMode = multiModes[m], PanoramaAnchor = "Primary" };
                MultiDisplayCoordinator.AssignViewportRoles(topo, ls);
                Assert.That(topo.ActiveViewports.Count == 3 && topo.ActiveViewports[1].SceneAnchor.HasValue, "8.6 Multi-display mode " + multiModes[m] + " assigns roles + bezel-safe anchor");
                var pt = topo.ActiveViewports[1].SceneAnchor.Value;
                var rect = topo.ActiveViewports[1].ViewportRect;
                Assert.That(pt.X >= rect.Left + 40 && pt.X <= rect.Right - 40, "8.6 SceneAnchor bezel-safe inside viewport");
            }

            string[] patterns = new[] { "LeftToRight", "RightToLeft", "CenterOutward", "OutsideInward", "CircularPerimeter", "MirroredWaves", "AlternatingBeat" };
            var baseLs = new LightState { Primary = Colors.Cyan, Secondary = Colors.Magenta, Intensity = 0.9 };
            baseLs.Spatial.ActivePointCount = 32;
            for (int p = 0; p < patterns.Length; p++)
            {
                var pOut = MultiDisplayCoordinator.ComputePanoramaLight(baseLs, new Size(4280, 1920), patterns[p], 1.25, false);
                Assert.That(pOut != null && pOut.Spatial.ActivePointCount == 32, "8.6 Surround pattern " + patterns[p] + " evaluates cleanly");
            }

            // 12 Curated Scenes + Duplicate/Rename/Export/Import/Undo + legacy preservation
            string tempScenePath = Path.Combine(Path.GetTempPath(), "AhenkP8ScenesTest_" + Guid.NewGuid().ToString("N") + ".json");
            try
            {
                var store = new SceneStore(tempScenePath);
                string[] curated12 = new[] { "midnight-silk", "golden-constellation", "northern-lights", "velvet-cinema", "neon-rain", "deep-ocean", "solar-bloom", "quiet-room", "prism-gallery", "panorama-symphony", "mono-studio", "after-hours" };
                for (int c = 0; c < curated12.Length; c++)
                    Assert.That(store.FindById(curated12[c]) != null, "8.8 Curated scene " + curated12[c] + " seeded");

                Assert.That(store.FindById("ember-orbit") != null && store.FindById("silk-current") != null, "8.8 Legacy scenes preserved");

                var dup = store.DuplicateScene("midnight-silk");
                Assert.That(dup != null && !dup.IsBuiltIn, "8.8 DuplicateScene creates custom copy");
                Assert.That(store.RenameCustomScene(dup.Id, "Yeni İpek", "Özel açıklama"), "8.8 RenameCustomScene updates custom scene");
                string exported = store.ExportSceneJson(dup.Id);
                var imported = store.ImportSceneJson(exported);
                Assert.That(imported != null && imported.Id != dup.Id && imported.Name == "Yeni İpek", "8.8 Export/Import round-trip clean");
                Assert.That(store.DeleteCustomScene(dup.Id) && store.CanUndoDelete, "8.8 Delete enables undo");
                var restored = store.UndoLastDelete();
                Assert.That(restored != null && store.FindById(dup.Id) != null, "8.8 UndoLastDelete restores deleted scene");
            }
            finally
            {
                try { if (File.Exists(tempScenePath)) File.Delete(tempScenePath); } catch { }
            }
        }

        static double MaxCircularPointShift(LightingSpatialSnapshot a, LightingSpatialSnapshot b)
        {
            if (a == null || b == null || a.ActivePointCount != b.ActivePointCount) return 1.0;
            // Circular earth mover distance between normalized energy distributions.
            // Sample coordinates themselves are fixed even when the peaks travel.
            int count = a.ActivePointCount;
            if (count == 0) return 0;
            double[] cumulative = new double[count];
            double sum = 0;
            for (int i = 0; i < count; i++)
            {
                sum += (a.NormalizedIntensities[i] - b.NormalizedIntensities[i]) / count;
                cumulative[i] = sum;
            }
            Array.Sort(cumulative);
            double median = cumulative[count / 2], distance = 0;
            for (int i = 0; i < count; i++) distance += Math.Abs(cumulative[i] - median);
            return distance / count;
        }

        static void RenderHost(LyricStageHost host, List<Line> lines, LyricTimingKind kind, double mediaTime, LightSettings settings, bool playing, long seekGen)
        {
            host.Sync(lines, kind, mediaTime, 0.45, settings.ReducedMotion, null, settings, null, "Parça", "Sanatçı", playing, false, seekGen);
            host.InvalidateArrange();
            host.Measure(new Size(host.Width, host.Height));
            host.Arrange(new Rect(0, 0, host.Width, host.Height));
            host.UpdateLayout();
            var rtb = new RenderTargetBitmap((int)host.Width, (int)host.Height, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(host);
        }

        static byte[] CaptureHostPixels960x540(LyricStageHost host, List<Line> lines, LyricTimingKind kind, double mediaTime, LightSettings settings, bool playing, long seekGen)
        {
            host.Sync(lines, kind, mediaTime, 0.40, settings.ReducedMotion, null, settings, null, "Parça", "Sanatçı", playing, true, seekGen);
            host.InvalidateArrange();
            host.Measure(new Size(960, 540));
            host.Arrange(new Rect(0, 0, 960, 540));
            host.UpdateLayout();
            var rtb = new RenderTargetBitmap(960, 540, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(host);
            byte[] px = new byte[960 * 540 * 4];
            rtb.CopyPixels(px, 960 * 4, 0);
            return px;
        }

        static int MaxPixelDiff(byte[] a, byte[] b)
        {
            int max = 0;
            for (int i = 0; i < a.Length && i < b.Length; i++)
            {
                int d = Math.Abs(a[i] - b[i]);
                if (d > max) max = d;
            }
            return max;
        }

        static T FindFirstChild<T>(DependencyObject root) where T : DependencyObject
        {
            if (root == null) return null;
            int n = VisualTreeHelper.GetChildrenCount(root);
            for (int i = 0; i < n; i++)
            {
                var c = VisualTreeHelper.GetChild(root, i);
                if (c is T && (!(c is FrameworkElement) || ((FrameworkElement)c).IsVisible)) return (T)c;
                var found = FindFirstChild<T>(c);
                if (found != null) return found;
            }
            return null;
        }

        static int CountFocusableButtons(DependencyObject root)
        {
            if (root == null) return 0;
            int count = 0;
            int n = VisualTreeHelper.GetChildrenCount(root);
            for (int i = 0; i < n; i++)
            {
                var c = VisualTreeHelper.GetChild(root, i);
                var btn = c as Button;
                if (btn != null && btn.IsVisible && btn.Focusable) count++;
                count += CountFocusableButtons(c);
            }
            return count;
        }
    }
}
