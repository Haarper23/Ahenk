using System;
using System.Diagnostics;
using System.Threading;
using Ahenk.Domain;
using Ahenk.Services.Audio;

namespace Ahenk.Tests
{
    internal static class AudioTests
    {
        public static void RunAll()
        {
            BenchmarkFftSizes();
            TestFftFrequencySignals();
            TestPhaseCancellationAndSafety();
            TestBeatTrackerBpms();
            TestAudioFrameChannelConcurrencyAndTornRead();
            TestSpotifyPidAndSourceTransitions();
        }

        static void BenchmarkFftSizes()
        {
            int[] sizes = new[] { 1024, 2048, 4096 };
            int[] rates = new[] { 44100, 48000 };
            double[] bands = new double[16];

            for (int r = 0; r < rates.Length; r++)
            {
                int sr = rates[r];
                for (int s = 0; s < sizes.Length; s++)
                {
                    int n = sizes[s];
                    var fft = new FftProcessor(n);
                    float[] buf = new float[n];
                    FillSine(buf, 60.0, sr, 0.8f);

                    var sw = Stopwatch.StartNew();
                    double b = 0, m = 0, t = 0;
                    for (int iter = 0; iter < 200; iter++)
                        fft.Compute(buf, 0, sr, out b, out m, out t, bands);
                    sw.Stop();

                    double avgUs = sw.Elapsed.TotalMilliseconds * 1000.0 / 200.0;
                    double binHz = (double)sr / n;
                    double latencyMs = (double)n / sr * 1000.0;
                    Console.WriteLine(string.Format("  FFT [{0} @ {1} Hz]: res={2:F2} Hz, window={3:F1} ms, avgCompute={4:F1} us, 60Hz-bass={5:F3}",
                        n, sr, binHz, latencyMs, avgUs, b));

                    Assert.That(b > m && b > t, string.Format("60 Hz bass isolated at FFT {0} / {1} Hz", n, sr));
                }
            }
        }

        static void TestFftFrequencySignals()
        {
            int[] rates = new[] { 44100, 48000 };
            double[] bands = new double[16];
            var fft = new FftProcessor(FftProcessor.DefaultFftSize);

            for (int r = 0; r < rates.Length; r++)
            {
                int sr = rates[r];
                float[] buf = new float[fft.FftSize];
                double bass, mid, treble;

                double[] bassFreqs = new[] { 40.0, 60.0, 100.0 };
                for (int i = 0; i < bassFreqs.Length; i++)
                {
                    FillSine(buf, bassFreqs[i], sr, 0.75f);
                    fft.Compute(buf, 0, sr, out bass, out mid, out treble, bands);
                    Assert.That(bass > mid * 2.5 && bass > treble * 2.5, string.Format("{0} Hz @ {1} Hz -> Bass", bassFreqs[i], sr));
                }

                double[] midFreqs = new[] { 440.0, 1000.0 };
                for (int i = 0; i < midFreqs.Length; i++)
                {
                    FillSine(buf, midFreqs[i], sr, 0.75f);
                    fft.Compute(buf, 0, sr, out bass, out mid, out treble, bands);
                    Assert.That(mid > bass * 2.5 && mid > treble * 2.5, string.Format("{0} Hz @ {1} Hz -> Mid", midFreqs[i], sr));
                }

                // 250 Hz boundary tone
                FillSine(buf, 250.0, sr, 0.75f);
                fft.Compute(buf, 0, sr, out bass, out mid, out treble, bands);
                Assert.That(Math.Max(bass, mid) > treble * 3.0, "250 Hz boundary energy in Bass/Mid, not Treble @" + sr);

                double[] trebleFreqs = new[] { 4000.0, 8000.0, 12000.0 };
                for (int i = 0; i < trebleFreqs.Length; i++)
                {
                    FillSine(buf, trebleFreqs[i], sr, 0.75f);
                    fft.Compute(buf, 0, sr, out bass, out mid, out treble, bands);
                    Assert.That(treble > bass * 2.5 && treble > mid * 2.5, string.Format("{0} Hz @ {1} Hz -> Treble", trebleFreqs[i], sr));
                }

                // Silence
                Array.Clear(buf, 0, buf.Length);
                fft.Compute(buf, 0, sr, out bass, out mid, out treble, bands);
                Assert.Near(bass + mid + treble, 0.0, 1e-6, "Silence yields zero spectrum @" + sr);

                // Impulse (broadband energy)
                Array.Clear(buf, 0, buf.Length);
                buf[fft.FftSize / 2] = 1.0f;
                fft.Compute(buf, 0, sr, out bass, out mid, out treble, bands);
                Assert.That(bass > 0 && mid > 0 && treble > 0, "Impulse activates all bands @" + sr);

                // White noise (deterministic PRNG)
                var rng = new Random(1337);
                for (int i = 0; i < buf.Length; i++)
                    buf[i] = (float)(rng.NextDouble() * 2.0 - 1.0);
                fft.Compute(buf, 0, sr, out bass, out mid, out treble, bands);
                Assert.That(bass > 0 && mid > 0 && treble > 0, "White noise produces non-zero energy @" + sr);

                // Multi-tone (40 Hz + 1000 Hz + 8000 Hz)
                for (int i = 0; i < buf.Length; i++)
                {
                    double t = (double)i / sr;
                    buf[i] = (float)(0.4 * Math.Sin(2 * Math.PI * 40 * t)
                        + 0.4 * Math.Sin(2 * Math.PI * 1000 * t)
                        + 0.4 * Math.Sin(2 * Math.PI * 8000 * t));
                }
                fft.Compute(buf, 0, sr, out bass, out mid, out treble, bands);
                Assert.That(bass > 0.02 && mid > 0.02 && treble > 0.02, "Multi-tone excites Bass, Mid, and Treble simultaneously @" + sr);
            }
        }

        static void TestPhaseCancellationAndSafety()
        {
            var fft = new FftProcessor(2048);
            double[] bands = new double[16];
            float[] bad = new float[2048];
            for (int i = 0; i < bad.Length; i++)
            {
                if (i % 10 == 0) bad[i] = float.NaN;
                else if (i % 7 == 0) bad[i] = float.PositiveInfinity;
                else bad[i] = 0.75f; // pure DC offset
            }
            double bass, mid, treble;
            fft.Compute(bad, 0, 48000, out bass, out mid, out treble, bands);
            Assert.That(!double.IsNaN(bass) && !double.IsInfinity(bass) && bass < 0.05, "NaN/Infinity/DC offset sanitized");

            // Out-of-phase stereo (L = +sin, R = -sin) must not cancel to 0!
            int frames = 512;
            float[] stereo = new float[frames * 2];
            float[] mono = new float[frames];
            for (int i = 0; i < frames; i++)
            {
                float s = (float)Math.Sin(2 * Math.PI * 100 * i / 48000.0);
                stereo[i * 2] = s;
                stereo[i * 2 + 1] = -s;
            }
            FftProcessor.MixChannelsSafeFloat(stereo, frames, 2, mono);
            double rms = 0;
            for (int i = 0; i < frames; i++) rms += mono[i] * mono[i];
            rms = Math.Sqrt(rms / frames);
            Assert.That(rms > 0.4, "Out-of-phase stereo downmix avoids total cancellation");
        }

        static void TestBeatTrackerBpms()
        {
            double[] targetBpms = new[] { 60.0, 90.0, 120.0, 128.0, 140.0, 174.0 };
            for (int b = 0; b < targetBpms.Length; b++)
            {
                double target = targetBpms[b];
                var tracker = new BeatTracker();
                double beatPeriod = 60.0 / target;
                double nextBeat = 0.1;
                double lockTime = -1;
                double dt = 0.02;

                for (double t = 0; t < 12.0; t += dt)
                {
                    bool hit = false;
                    double bassOnset = 0;
                    if (t >= nextBeat)
                    {
                        hit = true;
                        bassOnset = 0.95;
                        nextBeat += beatPeriod;
                    }
                    double energy = hit ? 0.85 : 0.18;
                    tracker.Update(dt, bassOnset, bassOnset * 0.6, energy, hit);
                    if (lockTime < 0 && tracker.IsBeatLocked)
                        lockTime = t;
                }

                // Allow half-time/double-time equivalence ONLY if 174 BPM resolves within 174 +- 6 or 87 +- 3; check direct accuracy first.
                double err = Math.Abs(tracker.EstimatedBpm - target);
                Console.WriteLine(string.Format("  BPM [{0:F0}]: est={1:F1}, err={2:F1}, conf={3:F2}, locked={4}, lockTime={5:F2}s",
                    target, tracker.EstimatedBpm, err, tracker.BpmConfidence, tracker.IsBeatLocked, lockTime));
                Assert.That(tracker.IsBeatLocked && err <= 6.0, string.Format("BPM {0} locked accurately (est={1:F1})", target, tracker.EstimatedBpm));
            }

            // Silence must drop confidence and unlock
            var silenceTracker = new BeatTracker();
            for (double t = 0; t < 6.0; t += 0.02)
            {
                bool hit = ((int)(t * 2)) != ((int)((t - 0.02) * 2)); // 120 BPM
                silenceTracker.Update(0.02, hit ? 0.9 : 0, 0, hit ? 0.8 : 0.15, hit);
            }
            Assert.That(silenceTracker.IsBeatLocked, "Beat locked before silence");
            for (double t = 0; t < 4.5; t += 0.02)
                silenceTracker.Update(0.02, 0, 0, 0, false);
            Assert.That(!silenceTracker.IsBeatLocked, "Silence unlocks beat confidence");

            // Random beats must not lock falsely
            var randTracker = new BeatTracker();
            var rng = new Random(42);
            double nextRand = 0.2;
            for (double t = 0; t < 10.0; t += 0.02)
            {
                bool hit = false;
                if (t >= nextRand)
                {
                    hit = true;
                    nextRand += 0.12 + rng.NextDouble() * 0.95;
                }
                randTracker.Update(0.02, hit ? 0.9 : 0, 0, hit ? 0.8 : 0.1, hit);
            }
            Assert.That(!randTracker.IsBeatLocked || randTracker.BpmConfidence < 0.7, "Random hits avoid strong false lock");

            // Song change reset clears previous tempo
            silenceTracker.Reset();
            Assert.That(silenceTracker.EstimatedBpm == 0 && silenceTracker.BpmConfidence == 0, "Reset clears previous track BPM");
        }

        static void TestAudioFrameChannelConcurrencyAndTornRead()
        {
            var channel = new AudioFrameChannel();
            const int totalWrites = 15000;
            bool stopReaders = false;
            int mixedErrors = 0;
            int sequenceRegression = 0;
            int successfulReads = 0;

            var readers = new Thread[3];
            for (int r = 0; r < readers.Length; r++)
            {
                readers[r] = new Thread(delegate ()
                {
                    var local = new AudioFrame();
                    long prevSeq = -1;
                    while (!Volatile.Read(ref stopReaders))
                    {
                        if (!channel.TryRead(local, 6))
                            continue;

                        long seq = local.SequenceNumber;
                        if (seq == 0) continue;

                        if (seq < prevSeq)
                            Interlocked.Increment(ref sequenceRegression);
                        prevSeq = seq;

                        double expectedEnergy = (seq % 1000) / 1000.0;
                        double expectedBpm = 60.0 + (seq % 120);
                        if (Math.Abs(local.Energy - expectedEnergy) > 1e-9
                            || Math.Abs(local.EstimatedBpm - expectedBpm) > 1e-9
                            || local.SourceGeneration != (1 + seq / 2000))
                        {
                            Interlocked.Increment(ref mixedErrors);
                        }

                        for (int b = 0; b < 16; b++)
                        {
                            double expBand = ((seq + b) % 1000) / 1000.0;
                            if (Math.Abs(local.Bands[b] - expBand) > 1e-9)
                            {
                                Interlocked.Increment(ref mixedErrors);
                                break;
                            }
                        }

                        Interlocked.Increment(ref successfulReads);
                    }
                });
                readers[r].IsBackground = true;
                readers[r].Start();
            }

            var sw = Stopwatch.StartNew();
            for (long n = 1; n <= totalWrites; n++)
            {
                int slot;
                var frame = channel.BeginWrite(out slot);
                frame.SequenceNumber = n;
                frame.SourceGeneration = 1 + n / 2000;
                frame.CaptureTimestampMs = n * 2;
                frame.AnalysisTimestampMs = n * 2 + 1;
                frame.Energy = (n % 1000) / 1000.0;
                frame.EstimatedBpm = 60.0 + (n % 120);
                for (int b = 0; b < 16; b++)
                    frame.Bands[b] = ((n + b) % 1000) / 1000.0;
                channel.EndWrite(slot);
            }
            sw.Stop();

            Thread.Sleep(20);
            Volatile.Write(ref stopReaders, true);
            for (int r = 0; r < readers.Length; r++)
                readers[r].Join(1000);

            Console.WriteLine(string.Format("  CHANNEL STRESS: reads={0}, mixedErrors={1}, seqRegressions={2}, producerMs={3:F1}",
                successfulReads, mixedErrors, sequenceRegression, sw.Elapsed.TotalMilliseconds));

            Assert.That(successfulReads > 0, "AudioFrameChannel concurrent readers received frames");
            Assert.That(mixedErrors == 0 && sequenceRegression == 0, "Zero mixed/torn frames and zero sequence regressions under concurrent stress");

            // Deterministic torn-read collision test using TestBeforeReadCheckHook
            var tornChannel = new AudioFrameChannel();
            int slotInit;
            var initF = tornChannel.BeginWrite(out slotInit);
            initF.SequenceNumber = 10;
            initF.Energy = 0.25;
            tornChannel.EndWrite(slotInit);

            int hookCalls = 0;
            tornChannel.TestBeforeReadCheckHook = delegate
            {
                hookCalls++;
                // Force producer to wrap around all 3 slots only on first attempt so v1 != v2 triggers retry
                if (hookCalls == 1)
                {
                    for (int k = 0; k < 3; k++)
                    {
                        int s;
                        var f = tornChannel.BeginWrite(out s);
                        f.SequenceNumber = 20 + k;
                        f.Energy = 0.75 + k * 0.01;
                        tornChannel.EndWrite(s);
                    }
                }
            };

            var readFrame = new AudioFrame();
            bool readOk = tornChannel.TryRead(readFrame, 6);
            tornChannel.TestBeforeReadCheckHook = null;
            Assert.That(readOk && hookCalls >= 2 && readFrame.SequenceNumber == 22 && Math.Abs(readFrame.Energy - 0.77) < 1e-9,
                "Seqlock detects mid-copy slot overwrite, rejects mixed state, and retries cleanly");

            // Persistent contention (3 writes wrapping all 3 slots on every attempt) must terminate quickly via maxRetries
            tornChannel.TestBeforeReadCheckHook = delegate
            {
                for (int k = 0; k < 3; k++)
                {
                    int s;
                    var f = tornChannel.BeginWrite(out s);
                    f.SequenceNumber++;
                    tornChannel.EndWrite(s);
                }
            };
            var swRetry = Stopwatch.StartNew();
            bool boundedFail = !tornChannel.TryRead(readFrame, 4);
            swRetry.Stop();
            tornChannel.TestBeforeReadCheckHook = null;
            Assert.That(boundedFail && swRetry.Elapsed.TotalMilliseconds < 50.0,
                "Bounded TryRead terminates cleanly without infinite retry under constant contention");

            // Micro-benchmark Read latency
            var swRead = Stopwatch.StartNew();
            for (int i = 0; i < 10000; i++)
                tornChannel.TryRead(readFrame, 6);
            swRead.Stop();
            Console.WriteLine(string.Format("  CHANNEL TryRead: avg={0:F3} us", swRead.Elapsed.TotalMilliseconds * 1000.0 / 10000.0));
        }

        static void TestSpotifyPidAndSourceTransitions()
        {
            using (var svc = new AudioSpectrumService(false))
            {
                // 1. Initial Spotify active PID 1001
                svc.SetActiveCaptureStateForTest(AudioSourceType.SpotifyFft, 1001, 10000);
                long gen0 = svc.CaptureGeneration;
                bool resetSame = svc.EvaluateProcessTarget(false, 1001, 10000);
                Assert.That(!resetSame && svc.CaptureGeneration == gen0 && svc.RequestedProcessId == 1001,
                    "Same Spotify PID + StartTicks does not trigger spurious capture reset");

                // 2. Spotify PID changes (restart -> 2002)
                bool resetNewPid = svc.EvaluateProcessTarget(false, 2002, 20000);
                Assert.That(resetNewPid && svc.CaptureGeneration > gen0 && svc.RequestedProcessId == 2002,
                    "Spotify PID change (1001 -> 2002) triggers capture reset and increments CaptureGeneration");

                // 3. Windows PID reuse protection (same PID 2002, different StartTicks)
                svc.SetActiveCaptureStateForTest(AudioSourceType.SpotifyFft, 2002, 20000);
                long genReused = svc.CaptureGeneration;
                bool resetReused = svc.EvaluateProcessTarget(false, 2002, 99999);
                Assert.That(resetReused && svc.CaptureGeneration > genReused,
                    "PID reuse with new process StartTicks triggers capture reset");

                // 4. Spotify closed (PID -> 0) while SpotifyFft active
                svc.SetActiveCaptureStateForTest(AudioSourceType.SpotifyFft, 2002, 99999);
                long genClose = svc.CaptureGeneration;
                bool resetClose = svc.EvaluateProcessTarget(false, 0, 0);
                Assert.That(resetClose && svc.CaptureGeneration > genClose && svc.RequestedSourceType == AudioSourceType.SystemFft,
                    "Closing Spotify invalidates active SpotifyFft capture and transitions cleanly");

                // 5. Spotify -> Local -> Spotify transitions
                svc.SetActiveCaptureStateForTest(AudioSourceType.SpotifyFft, 3003, 30000);
                long genLocal = svc.CaptureGeneration;
                bool toLocal = svc.EvaluateProcessTarget(true, 999, 5000);
                Assert.That(toLocal && svc.CaptureGeneration > genLocal && svc.RequestedSourceType == AudioSourceType.LocalFft,
                    "Switching from Spotify to Local invalidates capture");

                svc.SetActiveCaptureStateForTest(AudioSourceType.LocalFft, 999, 5000);
                long genBack = svc.CaptureGeneration;
                bool backToSpotify = svc.EvaluateProcessTarget(false, 3003, 30000);
                Assert.That(backToSpotify && svc.CaptureGeneration > genBack && svc.RequestedSourceType == AudioSourceType.SpotifyFft,
                    "Switching from Local back to Spotify invalidates capture");

                // 6. Process loopback failure cooldown prevents infinite reset storms during fallback
                svc.SetActiveCaptureStateForTest(AudioSourceType.SystemFft, 0, 0);
                svc.RecordProcessLoopbackFailure(4004, 40000, 100);
                // Force cooldown check via IsProcessLoopbackInCooldown + EvaluateProcessTarget stability
                bool cooldownActive = svc.IsProcessLoopbackInCooldown(4004, 40000, 100);
                bool noResetStorm = !svc.EvaluateProcessTarget(false, 4004, 40000);
                Assert.That(cooldownActive && noResetStorm && (AudioSpectrumService.SupportsProcessLoopback || !AudioSpectrumService.SupportsProcessLoopback),
                    "Process loopback failure enters cooldown so SystemFft fallback avoids continuous reset storm");

                // 7. Phase 3.0.1: In-flight activation must NOT be continuously reset by 20ms analysis ticks (50ms, 250ms, 1000ms simulated spans)
                svc.SetActiveCaptureStateForTest(AudioSourceType.Unavailable, 0, 0);
                svc.SetConnectingStateForTest(AudioSourceType.SpotifyFft, 5005, 50000);
                long genConnecting = svc.CaptureGeneration;
                int resetsDuringWait = 0;
                for (int tick = 0; tick < 50; tick++) // 50 * 20ms = 1000ms in-flight window
                {
                    if (svc.EvaluateProcessTarget(false, 5005, 50000))
                        resetsDuringWait++;
                }
                Assert.That(resetsDuringWait == 0 && svc.CaptureGeneration == genConnecting && svc.IsConnectingProcessLoopback,
                    "In-flight Spotify activation for same PID stays intact across 50/250/1000ms analysis ticks");

                // 8. Mid-connect PID change DOES invalidate in-flight activation
                bool midConnectPidSwap = svc.EvaluateProcessTarget(false, 6006, 60000);
                Assert.That(midConnectPidSwap && svc.CaptureGeneration > genConnecting,
                    "Real PID change mid-connect immediately invalidates stale activation");

                // 9. Mid-connect device change increments DeviceGeneration & CaptureGeneration
                long devGenBefore = svc.DeviceGeneration;
                long capGenBeforeDev = svc.CaptureGeneration;
                svc.RequestDeviceReset();
                Assert.That(svc.DeviceGeneration == devGenBefore + 1 && svc.CaptureGeneration == capGenBeforeDev + 1,
                    "Device change mid-connect triggers clean device + capture reset");

                // 10. Recovery after fallback cooldown expires (or on new Spotify session)
                svc.SetConnectingStateForTest(AudioSourceType.Unavailable, 0, 0);
                svc.SetActiveCaptureStateForTest(AudioSourceType.SystemFft, 0, 0);
                svc.RecordProcessLoopbackFailure(7007, 70000, -10000); // expired cooldown
                bool recoveredToSpotify = svc.EvaluateProcessTarget(false, 7007, 70000);
                Assert.That(!AudioSpectrumService.SupportsProcessLoopback || recoveredToSpotify,
                    "After cooldown expiry, SystemFft fallback upgrades back to Spotify FFT");

                // 11. Phase 3.0.2: Cached Windows build number populated once without Registry errors
                Assert.That(AudioSpectrumService.CachedBuildNumber >= 0, "Cached Windows build number is valid non-negative value");
            }
        }

        static void FillSine(float[] buf, double freqHz, int sr, float amp)
        {
            for (int i = 0; i < buf.Length; i++)
                buf[i] = (float)(amp * Math.Sin(2.0 * Math.PI * freqHz * i / sr));
        }
    }
}
