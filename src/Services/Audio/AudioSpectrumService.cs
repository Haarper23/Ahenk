using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32;
using Ahenk.Domain;

namespace Ahenk.Services.Audio
{
    internal sealed class AudioSpectrumService : IDisposable
    {
        const int RingSize = 8192;

        sealed class ActivationCallback : IActivateAudioInterfaceCompletionHandler
        {
            readonly object gate = new object();
            bool completed;
            bool abandoned;
            public int ResultCode = unchecked((int)0x80004005);
            public object ActivatedObject;

            public int ActivateCompleted(IActivateAudioInterfaceAsyncOperation activateOperation)
            {
                object obj = null;
                int hr = unchecked((int)0x80004005);
                try
                {
                    if (activateOperation != null)
                        activateOperation.GetActivateResult(out hr, out obj);
                }
                catch (COMException ex)
                {
                    hr = ex.ErrorCode;
                    obj = null;
                }
                catch (Exception)
                {
                    obj = null;
                }

                bool releaseNow = false;
                lock (gate)
                {
                    if (abandoned)
                    {
                        releaseNow = true;
                    }
                    else
                    {
                        ResultCode = hr;
                        ActivatedObject = obj;
                        completed = true;
                        Monitor.PulseAll(gate);
                    }
                }

                if (releaseNow && obj != null && Marshal.IsComObject(obj))
                {
                    try { Marshal.ReleaseComObject(obj); }
                    catch (Exception) { }
                }
                return 0;
            }

            public bool Wait(int timeoutMs, CancellationToken ct)
            {
                var sw = Stopwatch.StartNew();
                CancellationTokenRegistration reg = default(CancellationTokenRegistration);
                try
                {
                    reg = ct.Register(delegate
                    {
                        lock (gate) { Monitor.PulseAll(gate); }
                    });
                }
                catch (ObjectDisposedException)
                {
                    return false;
                }

                try
                {
                    lock (gate)
                    {
                        while (!completed && !ct.IsCancellationRequested)
                        {
                            int remaining = timeoutMs - (int)sw.ElapsedMilliseconds;
                            if (remaining <= 0) return false;
                            Monitor.Wait(gate, remaining);
                        }
                        return completed && !ct.IsCancellationRequested;
                    }
                }
                finally
                {
                    reg.Dispose();
                }
            }

            public void Abandon()
            {
                object toRelease = null;
                lock (gate)
                {
                    abandoned = true;
                    if (completed && ActivatedObject != null)
                    {
                        toRelease = ActivatedObject;
                        ActivatedObject = null;
                    }
                    Monitor.PulseAll(gate);
                }
                if (toRelease != null && Marshal.IsComObject(toRelease))
                {
                    try { Marshal.ReleaseComObject(toRelease); }
                    catch (Exception) { }
                }
            }
        }

        sealed class DeviceNotificationClient : IMMNotificationClient
        {
            readonly AudioSpectrumService owner;
            public DeviceNotificationClient(AudioSpectrumService owner) { this.owner = owner; }

            public void OnDeviceStateChanged(string pwstrDeviceId, uint dwNewState)
            {
                if (!owner.disposed) owner.RequestDeviceReset();
            }
            public void OnDeviceAdded(string pwstrDeviceId) { }
            public void OnDeviceRemoved(string pwstrDeviceId)
            {
                if (!owner.disposed) owner.RequestDeviceReset();
            }
            public void OnDefaultDeviceChanged(int flow, int role, string pwstrDefaultDeviceId)
            {
                if (flow == 0 && !owner.disposed)
                {
                    if (!string.IsNullOrWhiteSpace(pwstrDefaultDeviceId))
                        System.Threading.Volatile.Write(ref owner.activeOutputDeviceId, pwstrDefaultDeviceId);
                    owner.RequestDeviceReset();
                }
            }
            public void OnPropertyValueChanged(string pwstrDeviceId, IntPtr key) { }
        }

        readonly AudioMeter sessionMeter = new AudioMeter();
        readonly BeatPulse fallbackPulse = new BeatPulse();
        readonly BeatTracker beatTracker = new BeatTracker();
        readonly FftProcessor fft = new FftProcessor(FftProcessor.DefaultFftSize);
        readonly Stopwatch serviceClock = Stopwatch.StartNew();
        readonly AudioFrameChannel frameChannel = new AudioFrameChannel();

        readonly object ringLock = new object();
        readonly float[] ring = new float[RingSize];
        readonly float[] fftWindowScratch = new float[FftProcessor.DefaultFftSize];
        readonly double[] rawBands = new double[16];
        readonly double[] prevBands = new double[16];
        readonly double[] smoothedBands = new double[16];

        int ringWrite;
        long totalSamplesWritten;
        volatile int sampleRate = 48000;
        volatile bool loopbackActive;
        volatile AudioSourceType requestedSourceType = AudioSourceType.Unavailable;
        volatile AudioSourceType activeCaptureKind = AudioSourceType.Unavailable;
        volatile AudioAnalysisState capturePhaseState = AudioAnalysisState.Unavailable;
        volatile bool disposed;
        int disposeFlag;

        volatile bool demandActive = true;
        volatile bool demandLocal;
        volatile int demandSensitivityMilli = 650;

        static readonly int CachedWindowsBuildNumber = ReadWindowsBuildNumber();

        volatile uint requestedProcessId;
        long requestedProcessStartTicks;
        volatile uint connectingProcessId;
        long connectingProcessStartTicks;
        volatile AudioSourceType connectingSourceType = AudioSourceType.Unavailable;
        volatile bool isConnectingProcessLoopback;
        volatile uint activeCaptureProcessId;
        long activeCaptureProcessStartTicks;

        volatile bool captureResetRequested;
        long captureGeneration = 1;
        long sourceGeneration = 1;
        long deviceGeneration = 1;
        string activeOutputDeviceId = "default";
        long sequenceCounter;
        long lastCaptureMs;

        uint lastFailedLoopbackPid;
        long lastFailedLoopbackStartTicks;
        long lastFailedLoopbackUntilMs;

        long lastAcceptedUiSeq;
        long lastAcceptedUiGen;

        double agcCeiling = 0.08;
        double bassAvg, prevBass, bassPulse, bassCooldown;
        double fluxAvg, fluxPulse, fluxCooldown;
        volatile bool resetPending;

        readonly bool workersStarted;
        int activeWorkerCount;
        int syncDisposedFlag;
        volatile bool endpointNotifierRegistered;
        readonly Thread captureThread;
        readonly Thread analysisThread;
        readonly CancellationTokenSource shutdownCts = new CancellationTokenSource();
        readonly ManualResetEventSlim wakeCaptureEvent = new ManualResetEventSlim(true);
        readonly ManualResetEventSlim wakeAnalysisEvent = new ManualResetEventSlim(true);
        readonly WaitHandle[] captureWaitHandles;
        readonly WaitHandle[] analysisWaitHandles;

        public bool HasActiveSpectrum { get { return loopbackActive; } }
        public AudioSourceType ActiveSourceType { get { return activeCaptureKind; } }
        public static bool SupportsProcessLoopback { get { return CachedWindowsBuildNumber >= 20348; } }
        internal static int CachedBuildNumber { get { return CachedWindowsBuildNumber; } }

        internal uint RequestedProcessId { get { return requestedProcessId; } }
        internal uint ConnectingProcessId { get { return connectingProcessId; } }
        internal bool IsConnectingProcessLoopback { get { return isConnectingProcessLoopback; } }
        internal uint ActiveCaptureProcessId { get { return activeCaptureProcessId; } }
        internal AudioSourceType RequestedSourceType { get { return requestedSourceType; } }
        internal long CaptureGeneration { get { return Interlocked.Read(ref captureGeneration); } }
        internal long SourceGeneration { get { return Interlocked.Read(ref sourceGeneration); } }
        internal long DeviceGeneration { get { return Interlocked.Read(ref deviceGeneration); } }
        internal string ActiveOutputDeviceId { get { return System.Threading.Volatile.Read(ref activeOutputDeviceId) ?? "default"; } }
        internal AudioAnalysisState CurrentAnalysisState { get { return capturePhaseState; } }
        internal int ActiveWorkerCount { get { return Interlocked.CompareExchange(ref activeWorkerCount, 0, 0); } }
        internal bool CaptureThreadAlive { get { return captureThread != null && captureThread.IsAlive; } }
        internal bool AnalysisThreadAlive { get { return analysisThread != null && analysisThread.IsAlive; } }
        internal bool SyncPrimitivesDisposed { get { return Interlocked.CompareExchange(ref syncDisposedFlag, 0, 0) != 0; } }
        internal bool EndpointNotifierRegistered { get { return endpointNotifierRegistered; } }

        public AudioSpectrumService()
            : this(true)
        {
        }

        internal AudioSpectrumService(bool startWorkers)
        {
            workersStarted = startWorkers;
            captureWaitHandles = new WaitHandle[] { shutdownCts.Token.WaitHandle, wakeCaptureEvent.WaitHandle };
            analysisWaitHandles = new WaitHandle[] { shutdownCts.Token.WaitHandle, wakeAnalysisEvent.WaitHandle };
            if (!startWorkers) return;

            activeWorkerCount = 2;

            captureThread = new Thread(CaptureLoop)
            {
                IsBackground = true,
                Name = "Ahenk.AudioCaptureWorker",
                Priority = ThreadPriority.BelowNormal
            };
            captureThread.SetApartmentState(ApartmentState.MTA);

            analysisThread = new Thread(AnalysisLoop)
            {
                IsBackground = true,
                Name = "Ahenk.AudioAnalysisWorker",
                Priority = ThreadPriority.BelowNormal
            };
            analysisThread.SetApartmentState(ApartmentState.MTA);

            captureThread.Start();
            analysisThread.Start();
        }

        public void SetCaptureDemand(bool needed, bool localSource, double sensitivity)
        {
            if (disposed) return;
            bool changedSource = demandLocal != localSource;
            demandLocal = localSource;
            demandSensitivityMilli = (int)Math.Round(Math.Max(0, Math.Min(1, sensitivity)) * 1000.0);

            if (needed != demandActive || changedSource)
            {
                demandActive = needed;
                if (changedSource)
                {
                    requestedProcessId = 0;
                    Interlocked.Exchange(ref requestedProcessStartTicks, 0);
                    lastFailedLoopbackUntilMs = 0;
                    TriggerCaptureReset(false);
                }
                try
                {
                    if (needed)
                    {
                        wakeAnalysisEvent.Set();
                        wakeCaptureEvent.Set();
                    }
                    else
                    {
                        wakeAnalysisEvent.Set();
                        wakeCaptureEvent.Set();
                    }
                }
                catch (ObjectDisposedException) { }
            }
        }

        public void Reset()
        {
            if (disposed) return;
            resetPending = true;
            Interlocked.Increment(ref sourceGeneration);
        }

        internal void RequestDeviceReset()
        {
            if (disposed) return;
            TriggerCaptureReset(true);
        }

        void TriggerCaptureReset(bool isDeviceChange)
        {
            if (isDeviceChange)
                Interlocked.Increment(ref deviceGeneration);

            Interlocked.Increment(ref captureGeneration);
            Interlocked.Increment(ref sourceGeneration);
            captureResetRequested = true;
            resetPending = true;
            capturePhaseState = AudioAnalysisState.Recovering;
            try
            {
                wakeCaptureEvent.Set();
                wakeAnalysisEvent.Set();
            }
            catch (ObjectDisposedException) { }
        }

        internal void RecordProcessLoopbackFailure(uint pid, long startTicks, long nowMs)
        {
            lastFailedLoopbackPid = pid;
            lastFailedLoopbackStartTicks = startTicks;
            lastFailedLoopbackUntilMs = nowMs + 8000;
        }

        internal bool IsProcessLoopbackInCooldown(uint pid, long startTicks, long nowMs)
        {
            return pid != 0
                && pid == lastFailedLoopbackPid
                && startTicks == lastFailedLoopbackStartTicks
                && nowMs < lastFailedLoopbackUntilMs;
        }

        // Separated state-machine logic so Spotify PID changes, PID reuse, and exit recovery are deterministically testable.
        internal bool EvaluateProcessTarget(bool localSource, uint resolvedPid, long resolvedStartTicks)
        {
            requestedSourceType = localSource
                ? AudioSourceType.LocalFft
                : (resolvedPid != 0 ? AudioSourceType.SpotifyFft : AudioSourceType.SystemFft);

            long prevReqTicks = Interlocked.Read(ref requestedProcessStartTicks);
            bool pidChanged = resolvedPid != requestedProcessId || resolvedStartTicks != prevReqTicks;

            if (pidChanged)
            {
                requestedProcessId = resolvedPid;
                Interlocked.Exchange(ref requestedProcessStartTicks, resolvedStartTicks);
                if (resolvedPid != lastFailedLoopbackPid || resolvedStartTicks != lastFailedLoopbackStartTicks)
                    lastFailedLoopbackUntilMs = 0;
            }

            AudioSourceType activeKind = activeCaptureKind;
            AudioSourceType targetProcKind = localSource ? AudioSourceType.LocalFft : AudioSourceType.SpotifyFft;
            bool activeProcessMode = activeKind == AudioSourceType.SpotifyFft || activeKind == AudioSourceType.LocalFft;
            long activeTicks = Interlocked.Read(ref activeCaptureProcessStartTicks);

            bool activeMismatch = activeProcessMode && (
                resolvedPid == 0
                || resolvedPid != activeCaptureProcessId
                || resolvedStartTicks != activeTicks
                || activeKind != targetProcKind);

            bool inFlight = isConnectingProcessLoopback;
            long inFlightTicks = Interlocked.Read(ref connectingProcessStartTicks);
            bool inFlightSameTarget = inFlight
                && resolvedPid != 0
                && connectingProcessId == resolvedPid
                && inFlightTicks == resolvedStartTicks
                && connectingSourceType == targetProcKind;
            bool inFlightMismatch = inFlight && !inFlightSameTarget;

            long nowMs = serviceClock.ElapsedMilliseconds;
            bool upgradeAvailable = SupportsProcessLoopback
                && resolvedPid != 0
                && !activeProcessMode
                && !inFlightSameTarget
                && !IsProcessLoopbackInCooldown(resolvedPid, resolvedStartTicks, nowMs);

            if (activeMismatch || inFlightMismatch || upgradeAvailable)
            {
                TriggerCaptureReset(false);
                return true;
            }

            return false;
        }

        internal void SetConnectingStateForTest(AudioSourceType kind, uint pid, long startTicks)
        {
            isConnectingProcessLoopback = kind == AudioSourceType.SpotifyFft || kind == AudioSourceType.LocalFft;
            connectingSourceType = kind;
            connectingProcessId = pid;
            Interlocked.Exchange(ref connectingProcessStartTicks, startTicks);
            if (isConnectingProcessLoopback)
                capturePhaseState = AudioAnalysisState.Connecting;
        }

        internal void SetActiveCaptureStateForTest(AudioSourceType kind, uint pid, long startTicks)
        {
            activeCaptureKind = kind;
            activeCaptureProcessId = pid;
            Interlocked.Exchange(ref activeCaptureProcessStartTicks, startTicks);
            loopbackActive = kind == AudioSourceType.SpotifyFft || kind == AudioSourceType.LocalFft || kind == AudioSourceType.SystemFft;
            capturePhaseState = kind == AudioSourceType.SpotifyFft
                ? AudioAnalysisState.SpotifyFft
                : (kind == AudioSourceType.LocalFft
                    ? AudioAnalysisState.LocalFft
                    : (kind == AudioSourceType.SystemFft ? AudioAnalysisState.SystemFft : AudioAnalysisState.Unavailable));
        }

        // Lock-free, bounded-retry seqlock UI read of the latest completed frame with stale & backward-sequence rejection.
        public void ReadLatestFrame(AudioFrame target)
        {
            if (target == null) return;
            long nowMs = serviceClock.ElapsedMilliseconds;
            long currentGen = Interlocked.Read(ref sourceGeneration);

            if (!demandActive || disposed)
            {
                target.ResetToSilent(0, currentGen, nowMs, AudioSourceType.Unavailable, AudioAnalysisState.Unavailable);
                return;
            }

            if (!frameChannel.TryRead(target, 6))
            {
                target.ResetToSilent(0, currentGen, nowMs, AudioSourceType.Unavailable, capturePhaseState);
                return;
            }

            if (target.SourceGeneration != currentGen || (nowMs - target.AnalysisTimestampMs) > 500)
            {
                target.ResetToSilent(target.SequenceNumber, currentGen, nowMs, AudioSourceType.Unavailable, capturePhaseState);
                return;
            }

            if (target.SourceGeneration == lastAcceptedUiGen && target.SequenceNumber < lastAcceptedUiSeq)
            {
                target.ResetToSilent(lastAcceptedUiSeq, currentGen, nowMs, AudioSourceType.Unavailable, capturePhaseState);
                return;
            }

            lastAcceptedUiGen = target.SourceGeneration;
            lastAcceptedUiSeq = target.SequenceNumber;
        }

        // Backward-compatible synchronous helper (returns a snapshot copy).
        public AudioFrame Sample(bool localSource, double dt, double sensitivity)
        {
            SetCaptureDemand(true, localSource, sensitivity);
            var copy = new AudioFrame();
            ReadLatestFrame(copy);
            return copy;
        }

        void ClearRingAndStats()
        {
            lock (ringLock)
            {
                Array.Clear(ring, 0, RingSize);
                ringWrite = 0;
                Interlocked.Exchange(ref totalSamplesWritten, 0);
            }
            agcCeiling = 0.08;
            bassAvg = prevBass = bassPulse = bassCooldown = 0;
            fluxAvg = fluxPulse = fluxCooldown = 0;
            Array.Clear(prevBands, 0, prevBands.Length);
            Array.Clear(smoothedBands, 0, smoothedBands.Length);
            fallbackPulse.Reset();
            beatTracker.Reset();
        }

        bool WaitInterruptible(ManualResetEventSlim wakeEvent, WaitHandle[] handles, int timeoutMs)
        {
            if (disposed || shutdownCts.IsCancellationRequested) return false;
            try
            {
                wakeEvent.Reset();
                if (timeoutMs <= 0) return !disposed;
                int signaled = WaitHandle.WaitAny(handles, timeoutMs);
                return signaled != 0 && !disposed;
            }
            catch (ObjectDisposedException)
            {
                return false;
            }
        }

        void AnalysisLoop()
        {
            var sw = Stopwatch.StartNew();
            try
            {
                while (!disposed)
                {
                    if (!demandActive)
                    {
                        PublishSilent(AudioSourceType.Unavailable, AudioAnalysisState.Unavailable);
                        WaitInterruptible(wakeAnalysisEvent, analysisWaitHandles, 200);
                        sw.Restart();
                        continue;
                    }

                    if (!WaitInterruptible(wakeAnalysisEvent, analysisWaitHandles, 20))
                        break;

                    try
                    {
                        RunAnalysisStep(sw);
                    }
                    catch (Exception)
                    {
                        PublishSilent(AudioSourceType.Unavailable, AudioAnalysisState.Unavailable);
                    }
                }
            }
            finally
            {
                try { sessionMeter.Dispose(); }
                catch (Exception) { }
                if (Interlocked.Decrement(ref activeWorkerCount) == 0 && disposed)
                    DisposeSyncPrimitivesOnce();
            }
        }

        void RunAnalysisStep(Stopwatch sw)
        {
            double dt = Math.Max(0.005, Math.Min(0.25, sw.Elapsed.TotalSeconds));
            sw.Restart();

            if (resetPending)
            {
                resetPending = false;
                ClearRingAndStats();
            }

            bool localSource = demandLocal;
            double sensitivity = demandSensitivityMilli / 1000.0;
            double sessionPeak = sessionMeter.ReadSource(localSource);

            uint matchedPid;
            long matchedTicks;
            if (localSource)
            {
                matchedPid = (uint)Process.GetCurrentProcess().Id;
                matchedTicks = AudioMeter.TryGetProcessStartTicks(matchedPid);
            }
            else if (sessionMeter.LastMatchedPid != 0)
            {
                matchedPid = sessionMeter.LastMatchedPid;
                matchedTicks = sessionMeter.LastMatchedProcessStartTicks;
            }
            else
            {
                matchedPid = FindSpotifyProcessId(out matchedTicks);
            }

            EvaluateProcessTarget(localSource, matchedPid, matchedTicks);

            long nowMs = serviceClock.ElapsedMilliseconds;
            long gen = Interlocked.Read(ref sourceGeneration);
            long capGen = Interlocked.Read(ref captureGeneration);
            long written = Interlocked.Read(ref totalSamplesWritten);
            bool hasReadySamples = loopbackActive && written >= fft.FftSize && (nowMs - lastCaptureMs) < 400;
            bool audible = sessionPeak > 0.0015 || activeCaptureKind == AudioSourceType.SpotifyFft || activeCaptureKind == AudioSourceType.LocalFft;

            int slotIdx;
            var outFrame = frameChannel.BeginWrite(out slotIdx);
            try
            {
                outFrame.SequenceNumber = Interlocked.Increment(ref sequenceCounter);
                outFrame.SourceGeneration = gen;
                outFrame.CaptureGeneration = capGen;
                outFrame.ActiveProcessId = activeCaptureProcessId;
                outFrame.AvailableRingSamples = (int)Math.Min(RingSize, written);
                outFrame.CaptureTimestampMs = lastCaptureMs;
                outFrame.AnalysisTimestampMs = nowMs;
                outFrame.SessionPeak = sessionPeak;
                outFrame.Peak = sessionPeak;

                if (captureResetRequested || capturePhaseState == AudioAnalysisState.Recovering)
                {
                    FillSilentFramePayload(outFrame, activeCaptureKind, AudioAnalysisState.Recovering, dt);
                }
                else if (hasReadySamples && audible)
                {
                    int sr = sampleRate;
                    lock (ringLock)
                    {
                        int start = (ringWrite - fft.FftSize + RingSize) % RingSize;
                        for (int i = 0; i < fft.FftSize; i++)
                            fftWindowScratch[i] = ring[(start + i) % RingSize];
                    }

                    double rawBass, rawMid, rawTreble;
                    fft.Compute(fftWindowScratch, 0, sr, out rawBass, out rawMid, out rawTreble, rawBands);

                    double rawEnergy = rawBass * 0.45 + rawMid * 0.35 + rawTreble * 0.20;
                    if (rawEnergy < 1e-5 && sessionPeak <= 0.0015)
                    {
                        FillSilentFramePayload(outFrame, activeCaptureKind, AudioAnalysisState.Silent, dt);
                    }
                    else
                    {
                        double peakAnchor = Math.Max(rawEnergy, Math.Max(rawBass, Math.Max(rawMid, rawTreble)));
                        if (peakAnchor > agcCeiling)
                            agcCeiling += (peakAnchor - agcCeiling) * (1.0 - Math.Exp(-dt / 0.14));
                        else
                            agcCeiling += (Math.Max(0.035, peakAnchor) - agcCeiling) * (1.0 - Math.Exp(-dt / 4.2));

                        double normFactor = 1.0 / Math.Max(0.035, agcCeiling);
                        double bass = Compress(rawBass * normFactor * 1.15);
                        double mid = Compress(rawMid * normFactor * 1.35);
                        double treble = Compress(rawTreble * normFactor * 1.65);

                        double positiveFlux = 0;
                        for (int i = 0; i < 16; i++)
                        {
                            double bandNorm = Compress(rawBands[i] * normFactor * 1.45);
                            double diff = bandNorm - prevBands[i];
                            if (diff > 0) positiveFlux += diff;
                            prevBands[i] = bandNorm;

                            double bTau = bandNorm > smoothedBands[i] ? 0.035 : 0.16;
                            smoothedBands[i] += (bandNorm - smoothedBands[i]) * (1.0 - Math.Exp(-dt / bTau));
                            outFrame.Bands[i] = Sanitize01(smoothedBands[i]);
                        }
                        positiveFlux /= 16.0;

                        bassCooldown -= dt;
                        bassPulse *= Math.Exp(-dt / 0.13);
                        bool onsetHit = false;
                        double bassThresh = (0.035 + bassAvg * 0.20) * (1.55 - sensitivity);
                        if (bassCooldown <= 0 && bass - prevBass > bassThresh && bass - bassAvg > bassThresh)
                        {
                            bassPulse = 1.0;
                            bassCooldown = 0.15;
                            onsetHit = true;
                        }
                        prevBass = bass;
                        bassAvg += (bass - bassAvg) * (1.0 - Math.Exp(-dt / 0.26));

                        fluxCooldown -= dt;
                        fluxPulse *= Math.Exp(-dt / 0.15);
                        double fluxThresh = (0.014 + fluxAvg * 0.35) * (1.55 - sensitivity);
                        if (fluxCooldown <= 0 && positiveFlux > fluxThresh)
                        {
                            fluxPulse = Math.Min(1.0, positiveFlux / Math.Max(0.02, fluxThresh * 2.1));
                            fluxCooldown = 0.14;
                            onsetHit = true;
                        }
                        fluxAvg += (positiveFlux - fluxAvg) * (1.0 - Math.Exp(-dt / 0.30));

                        double energy = Math.Min(1.0, bass * 0.44 + mid * 0.36 + treble * 0.20);
                        beatTracker.Update(dt, bassPulse, fluxPulse, energy, onsetHit);

                        outFrame.SampleRate = sr;
                        outFrame.HasSpectrum = true;
                        outFrame.SourceType = activeCaptureKind;
                        outFrame.AnalysisState = MapSourceToAnalysisState(activeCaptureKind);
                        outFrame.Bass = Sanitize01(bass);
                        outFrame.Mid = Sanitize01(mid);
                        outFrame.Treble = Sanitize01(treble);
                        outFrame.Energy = Sanitize01(energy);
                        outFrame.BassOnset = Sanitize01(bassPulse);
                        outFrame.FluxOnset = Sanitize01(fluxPulse);
                        outFrame.IsOnset = onsetHit;
                        outFrame.EstimatedBpm = beatTracker.EstimatedBpm;
                        outFrame.BpmConfidence = beatTracker.BpmConfidence;
                        outFrame.BeatPhase = beatTracker.BeatPhase;
                        outFrame.BeatStrength = beatTracker.BeatStrength;
                        outFrame.IsBeatLocked = beatTracker.IsBeatLocked;
                        outFrame.EnergyTrend = beatTracker.EnergyTrend;
                    }
                }
                else if (sessionPeak > 0.0015)
                {
                    double pulse = fallbackPulse.Update(sessionPeak, dt, sensitivity);
                    double sqrtPeak = Sanitize01(Math.Sqrt(sessionPeak));
                    beatTracker.Update(dt, pulse, pulse * 0.7, sqrtPeak, pulse > 0.8);

                    outFrame.SampleRate = 0;
                    outFrame.HasSpectrum = false;
                    outFrame.SourceType = AudioSourceType.SessionPeak;
                    outFrame.AnalysisState = AudioAnalysisState.SessionPeak;
                    outFrame.Bass = sqrtPeak;
                    outFrame.Mid = sqrtPeak * 0.85;
                    outFrame.Treble = sqrtPeak * 0.70;
                    outFrame.Energy = sqrtPeak;
                    outFrame.BassOnset = Sanitize01(pulse);
                    outFrame.FluxOnset = Sanitize01(pulse * 0.8);
                    outFrame.IsOnset = pulse > 0.8;
                    outFrame.EstimatedBpm = beatTracker.EstimatedBpm;
                    outFrame.BpmConfidence = beatTracker.BpmConfidence;
                    outFrame.BeatPhase = beatTracker.BeatPhase;
                    outFrame.BeatStrength = beatTracker.BeatStrength;
                    outFrame.IsBeatLocked = beatTracker.IsBeatLocked;
                    outFrame.EnergyTrend = beatTracker.EnergyTrend;
                    Array.Clear(outFrame.Bands, 0, outFrame.Bands.Length);
                }
                else
                {
                    AudioAnalysisState idleState = capturePhaseState == AudioAnalysisState.Connecting
                        ? AudioAnalysisState.Connecting
                        : (loopbackActive ? AudioAnalysisState.Silent : AudioAnalysisState.Unavailable);
                    FillSilentFramePayload(outFrame, loopbackActive ? activeCaptureKind : AudioSourceType.Unavailable, idleState, dt);
                }
            }
            finally
            {
                frameChannel.EndWrite(slotIdx);
            }
        }

        void FillSilentFramePayload(AudioFrame outFrame, AudioSourceType sourceType, AudioAnalysisState state, double dt)
        {
            bassPulse *= Math.Exp(-dt / 0.13);
            fluxPulse *= Math.Exp(-dt / 0.15);
            if (bassPulse < 0.001) bassPulse = 0;
            if (fluxPulse < 0.001) fluxPulse = 0;
            fallbackPulse.Reset();
            beatTracker.Update(dt, 0, 0, 0, false);

            for (int i = 0; i < 16; i++)
            {
                smoothedBands[i] *= Math.Exp(-dt / 0.14);
                outFrame.Bands[i] = Sanitize01(smoothedBands[i]);
            }

            outFrame.SampleRate = sampleRate;
            outFrame.HasSpectrum = loopbackActive && state != AudioAnalysisState.Recovering && state != AudioAnalysisState.Unavailable;
            outFrame.SourceType = sourceType;
            outFrame.AnalysisState = state;
            outFrame.Bass = outFrame.Mid = outFrame.Treble = outFrame.Energy = 0;
            outFrame.BassOnset = Sanitize01(bassPulse);
            outFrame.FluxOnset = Sanitize01(fluxPulse);
            outFrame.IsOnset = false;
            outFrame.EstimatedBpm = beatTracker.EstimatedBpm;
            outFrame.BpmConfidence = beatTracker.BpmConfidence;
            outFrame.BeatPhase = beatTracker.BeatPhase;
            outFrame.BeatStrength = 0;
            outFrame.IsBeatLocked = false;
            outFrame.EnergyTrend = beatTracker.EnergyTrend;
        }

        static AudioAnalysisState MapSourceToAnalysisState(AudioSourceType kind)
        {
            if (kind == AudioSourceType.SpotifyFft) return AudioAnalysisState.SpotifyFft;
            if (kind == AudioSourceType.LocalFft) return AudioAnalysisState.LocalFft;
            if (kind == AudioSourceType.SystemFft) return AudioAnalysisState.SystemFft;
            if (kind == AudioSourceType.SessionPeak) return AudioAnalysisState.SessionPeak;
            return AudioAnalysisState.Unavailable;
        }

        void PublishSilent(AudioSourceType type, AudioAnalysisState state)
        {
            int slotIdx;
            var outFrame = frameChannel.BeginWrite(out slotIdx);
            try
            {
                outFrame.ResetToSilent(
                    Interlocked.Increment(ref sequenceCounter),
                    Interlocked.Read(ref sourceGeneration),
                    serviceClock.ElapsedMilliseconds,
                    type,
                    state);
            }
            finally
            {
                frameChannel.EndWrite(slotIdx);
            }
        }

        void CaptureLoop()
        {
            IDevices enumerator = null;
            DeviceNotificationClient notifier = null;
            try
            {
                enumerator = (IDevices)new Enumerator();
                notifier = new DeviceNotificationClient(this);
                enumerator.RegisterEndpointNotificationCallback(notifier);
                endpointNotifierRegistered = true;
            }
            catch (COMException) { }
            catch (Exception) { }

            int retryBackoffMs = 400;

            try
            {
                while (!disposed)
                {
                    if (!demandActive)
                    {
                        loopbackActive = false;
                        activeCaptureProcessId = 0;
                        Interlocked.Exchange(ref activeCaptureProcessStartTicks, 0);
                        activeCaptureKind = AudioSourceType.Unavailable;
                        capturePhaseState = AudioAnalysisState.Unavailable;
                        WaitInterruptible(wakeCaptureEvent, captureWaitHandles, 250);
                        continue;
                    }

                    captureResetRequested = false;
                    capturePhaseState = AudioAnalysisState.Connecting;
                    bool ranCleanly = false;
                    long sessionCaptureGen = Interlocked.Read(ref captureGeneration);

                    try
                    {
                        bool isLocal = demandLocal;
                        uint pid = isLocal ? (uint)Process.GetCurrentProcess().Id : requestedProcessId;
                        long pidStartTicks = isLocal ? AudioMeter.TryGetProcessStartTicks(pid) : Interlocked.Read(ref requestedProcessStartTicks);

                        if (SupportsProcessLoopback && pid != 0 && !IsProcessLoopbackInCooldown(pid, pidStartTicks, serviceClock.ElapsedMilliseconds))
                        {
                            AudioSourceType procKind = isLocal ? AudioSourceType.LocalFft : AudioSourceType.SpotifyFft;
                            connectingProcessId = pid;
                            Interlocked.Exchange(ref connectingProcessStartTicks, pidStartTicks);
                            connectingSourceType = procKind;
                            isConnectingProcessLoopback = true;
                            try
                            {
                                ranCleanly = RunProcessLoopbackSession(pid, pidStartTicks, procKind, sessionCaptureGen);
                            }
                            finally
                            {
                                isConnectingProcessLoopback = false;
                                connectingProcessId = 0;
                                Interlocked.Exchange(ref connectingProcessStartTicks, 0);
                                connectingSourceType = AudioSourceType.Unavailable;
                            }
                            if (!ranCleanly && !disposed && !captureResetRequested)
                                RecordProcessLoopbackFailure(pid, pidStartTicks, serviceClock.ElapsedMilliseconds);
                        }

                        if (!ranCleanly && !disposed && demandActive && !captureResetRequested)
                            ranCleanly = RunSystemLoopbackSession(enumerator, sessionCaptureGen);
                    }
                    catch (COMException) { }
                    catch (Exception) { }

                    loopbackActive = false;
                    activeCaptureProcessId = 0;
                    Interlocked.Exchange(ref activeCaptureProcessStartTicks, 0);
                    activeCaptureKind = AudioSourceType.SessionPeak;
                    if (!disposed)
                        capturePhaseState = AudioAnalysisState.Recovering;
                    resetPending = true;
                    Interlocked.Increment(ref sourceGeneration);

                    if (disposed) break;

                    if (ranCleanly || captureResetRequested)
                        retryBackoffMs = 400;
                    else
                        retryBackoffMs = Math.Min(2500, retryBackoffMs * 2);

                    WaitInterruptible(wakeCaptureEvent, captureWaitHandles, retryBackoffMs);
                }
            }
            finally
            {
                if (enumerator != null)
                {
                    if (notifier != null)
                    {
                        try { enumerator.UnregisterEndpointNotificationCallback(notifier); }
                        catch (COMException) { }
                        catch (Exception) { }
                        endpointNotifierRegistered = false;
                    }
                    try { Marshal.ReleaseComObject(enumerator); }
                    catch (Exception) { }
                }
                if (Interlocked.Decrement(ref activeWorkerCount) == 0 && disposed)
                    DisposeSyncPrimitivesOnce();
            }
        }

        bool RunProcessLoopbackSession(uint pid, long startTicks, AudioSourceType kind, long expectedCaptureGen)
        {
            IAudioClient client = null;
            IntPtr paramsPtr = IntPtr.Zero;
            IntPtr propPtr = IntPtr.Zero;
            IntPtr formatPtr = IntPtr.Zero;
            ActivationCallback callback = null;
            IActivateAudioInterfaceAsyncOperation asyncOp = null;

            try
            {
                var actParams = new AUDIOCLIENT_ACTIVATION_PARAMS
                {
                    ActivationType = AudioConstants.AUDIOCLIENT_ACTIVATION_TYPE_PROCESS_LOOPBACK,
                    ProcessLoopbackParams = new AUDIOCLIENT_PROCESS_LOOPBACK_PARAMS
                    {
                        TargetProcessId = pid,
                        ProcessLoopbackMode = AudioConstants.PROCESS_LOOPBACK_MODE_INCLUDE_TARGET_PROCESS_TREE
                    }
                };

                int paramsSize = Marshal.SizeOf(typeof(AUDIOCLIENT_ACTIVATION_PARAMS));
                paramsPtr = Marshal.AllocCoTaskMem(paramsSize);
                Marshal.StructureToPtr(actParams, paramsPtr, false);

                var prop = new PropVariantBlob
                {
                    vt = AudioConstants.VT_BLOB,
                    cbSize = (uint)paramsSize,
                    pBlobData = paramsPtr
                };
                propPtr = Marshal.AllocCoTaskMem(Marshal.SizeOf(typeof(PropVariantBlob)));
                Marshal.StructureToPtr(prop, propPtr, false);

                callback = new ActivationCallback();
                Guid iidClient = typeof(IAudioClient).GUID;
                int hr = NativeAudioActivation.ActivateAudioInterfaceAsync(
                    AudioConstants.VIRTUAL_AUDIO_DEVICE_PROCESS_LOOPBACK,
                    ref iidClient,
                    propPtr,
                    callback,
                    out asyncOp);

                if (hr < 0 || !callback.Wait(1500, shutdownCts.Token) || callback.ResultCode < 0)
                {
                    callback.Abandon();
                    return false;
                }

                if (disposed || captureResetRequested || Interlocked.Read(ref captureGeneration) != expectedCaptureGen)
                {
                    callback.Abandon();
                    return false;
                }

                client = callback.ActivatedObject as IAudioClient;
                callback.ActivatedObject = null;
                if (client == null) return false;

                var fmt = new WaveFormatEx
                {
                    wFormatTag = AudioConstants.WAVE_FORMAT_IEEE_FLOAT,
                    nChannels = 2,
                    nSamplesPerSec = 48000,
                    wBitsPerSample = 32,
                    nBlockAlign = 8,
                    nAvgBytesPerSec = 48000 * 8,
                    cbSize = 0
                };
                formatPtr = Marshal.AllocCoTaskMem(Marshal.SizeOf(typeof(WaveFormatEx)));
                Marshal.StructureToPtr(fmt, formatPtr, false);

                int initHr = client.Initialize(
                    AudioConstants.AUDCLNT_SHAREMODE_SHARED,
                    AudioConstants.AUDCLNT_STREAMFLAGS_LOOPBACK,
                    1000000,
                    0,
                    formatPtr,
                    IntPtr.Zero);
                if (initHr < 0) return false;

                sampleRate = (int)fmt.nSamplesPerSec;
                return PumpCaptureClient(client, fmt, true, kind, pid, startTicks, expectedCaptureGen);
            }
            catch (DllNotFoundException) { return false; }
            catch (EntryPointNotFoundException) { return false; }
            catch (COMException) { return false; }
            finally
            {
                if (callback != null && client == null)
                    callback.Abandon();
                if (formatPtr != IntPtr.Zero) Marshal.FreeCoTaskMem(formatPtr);
                if (propPtr != IntPtr.Zero) Marshal.FreeCoTaskMem(propPtr);
                if (paramsPtr != IntPtr.Zero) Marshal.FreeCoTaskMem(paramsPtr);
                if (asyncOp != null)
                {
                    try { Marshal.ReleaseComObject(asyncOp); }
                    catch (Exception) { }
                }
                if (client != null) Marshal.ReleaseComObject(client);
            }
        }

        bool RunSystemLoopbackSession(IDevices devices, long expectedCaptureGen)
        {
            if (devices == null) return false;
            IDevice device = null;
            IAudioClient client = null;
            IntPtr formatPtr = IntPtr.Zero;

            try
            {
                devices.GetDefaultAudioEndpoint(0, 1, out device);
                if (device == null) return false;

                Guid clientId = typeof(IAudioClient).GUID;
                object clientObj;
                device.Activate(ref clientId, 23, IntPtr.Zero, out clientObj);
                client = clientObj as IAudioClient;
                if (client == null) return false;

                if (client.GetMixFormat(out formatPtr) != 0 || formatPtr == IntPtr.Zero) return false;
                var fmt = (WaveFormatEx)Marshal.PtrToStructure(formatPtr, typeof(WaveFormatEx));
                bool isFloat = IsFloatFormat(formatPtr, fmt);
                int bits = fmt.wBitsPerSample;
                if ((!isFloat && bits != 16) || (isFloat && bits != 32))
                    return false;

                int hr = client.Initialize(
                    AudioConstants.AUDCLNT_SHAREMODE_SHARED,
                    AudioConstants.AUDCLNT_STREAMFLAGS_LOOPBACK,
                    1000000,
                    0,
                    formatPtr,
                    IntPtr.Zero);
                if (hr < 0) return false;

                sampleRate = (int)fmt.nSamplesPerSec;
                return PumpCaptureClient(client, fmt, isFloat, AudioSourceType.SystemFft, 0, 0, expectedCaptureGen);
            }
            finally
            {
                if (formatPtr != IntPtr.Zero) Marshal.FreeCoTaskMem(formatPtr);
                if (client != null) Marshal.ReleaseComObject(client);
                if (device != null) Marshal.ReleaseComObject(device);
            }
        }

        bool PumpCaptureClient(IAudioClient client, WaveFormatEx fmt, bool isFloat, AudioSourceType kind, uint pid, long startTicks, long expectedCaptureGen)
        {
            IAudioCaptureClient capture = null;
            try
            {
                Guid captureId = typeof(IAudioCaptureClient).GUID;
                object captureObj;
                if (client.GetService(ref captureId, out captureObj) < 0) return false;
                capture = captureObj as IAudioCaptureClient;
                if (capture == null) return false;

                if (client.Start() < 0) return false;

                activeCaptureProcessId = pid;
                Interlocked.Exchange(ref activeCaptureProcessStartTicks, startTicks);
                activeCaptureKind = kind;
                capturePhaseState = MapSourceToAnalysisState(kind);
                loopbackActive = true;
                isConnectingProcessLoopback = false;
                int channels = Math.Max(1, (int)fmt.nChannels);

                var tempMono = new float[2048];
                var rawFloat = new float[4096];
                var rawShort = new short[4096];

                while (!disposed && demandActive && !captureResetRequested && Interlocked.Read(ref captureGeneration) == expectedCaptureGen)
                {
                    if (!WaitInterruptible(wakeCaptureEvent, captureWaitHandles, 12)) break;
                    if (captureResetRequested || Interlocked.Read(ref captureGeneration) != expectedCaptureGen) break;

                    uint packetSize;
                    int pHr = capture.GetNextPacketSize(out packetSize);
                    if (pHr < 0) return false;

                    while (packetSize > 0 && !disposed && demandActive && !captureResetRequested && Interlocked.Read(ref captureGeneration) == expectedCaptureGen)
                    {
                        IntPtr dataPtr;
                        uint framesToRead;
                        uint flags;
                        ulong devPos, qpcPos;
                        int gHr = capture.GetBuffer(out dataPtr, out framesToRead, out flags, out devPos, out qpcPos);
                        if (gHr == AudioConstants.AUDCLNT_S_BUFFER_EMPTY) break;
                        if (gHr < 0) return false;

                        try
                        {
                            if (Interlocked.Read(ref captureGeneration) != expectedCaptureGen)
                                break;

                            int count = (int)framesToRead;
                            if (count > 0)
                            {
                                if (tempMono.Length < count) tempMono = new float[count];
                                bool silent = (flags & AudioConstants.AUDCLNT_BUFFERFLAGS_SILENT) != 0 || dataPtr == IntPtr.Zero;
                                if (silent)
                                {
                                    Array.Clear(tempMono, 0, count);
                                }
                                else
                                {
                                    int needed = count * channels;
                                    if (isFloat)
                                    {
                                        if (rawFloat.Length < needed) rawFloat = new float[needed];
                                        Marshal.Copy(dataPtr, rawFloat, 0, needed);
                                        FftProcessor.MixChannelsSafeFloat(rawFloat, count, channels, tempMono);
                                    }
                                    else
                                    {
                                        if (rawShort.Length < needed) rawShort = new short[needed];
                                        Marshal.Copy(dataPtr, rawShort, 0, needed);
                                        float inv = 1.0f / 32768.0f;
                                        if (rawFloat.Length < needed) rawFloat = new float[needed];
                                        for (int i = 0; i < needed; i++) rawFloat[i] = rawShort[i] * inv;
                                        FftProcessor.MixChannelsSafeFloat(rawFloat, count, channels, tempMono);
                                    }
                                }
                                PushSamples(tempMono, count);
                                lastCaptureMs = serviceClock.ElapsedMilliseconds;
                            }
                        }
                        finally
                        {
                            capture.ReleaseBuffer(framesToRead);
                        }

                        if (capture.GetNextPacketSize(out packetSize) < 0) return false;
                    }
                }
                return true;
            }
            finally
            {
                loopbackActive = false;
                activeCaptureProcessId = 0;
                Interlocked.Exchange(ref activeCaptureProcessStartTicks, 0);
                try { client.Stop(); } catch (Exception) { }
                if (capture != null) Marshal.ReleaseComObject(capture);
            }
        }

        static bool IsFloatFormat(IntPtr formatPtr, WaveFormatEx fmt)
        {
            if (fmt.wFormatTag == AudioConstants.WAVE_FORMAT_IEEE_FLOAT) return true;
            if (fmt.wFormatTag == AudioConstants.WAVE_FORMAT_PCM) return false;
            if (fmt.wFormatTag == AudioConstants.WAVE_FORMAT_EXTENSIBLE && fmt.cbSize >= 22)
            {
                byte[] guidBytes = new byte[16];
                Marshal.Copy(new IntPtr(formatPtr.ToInt64() + 24), guidBytes, 0, 16);
                var sub = new Guid(guidBytes);
                return sub == AudioConstants.SubTypeIeeeFloat;
            }
            return false;
        }

        static uint FindSpotifyProcessId(out long startTicks)
        {
            startTicks = 0;
            try
            {
                var procs = Process.GetProcessesByName("Spotify");
                try
                {
                    if (procs.Length == 0) return 0;
                    for (int i = 0; i < procs.Length; i++)
                    {
                        if (!procs[i].HasExited && procs[i].MainWindowHandle != IntPtr.Zero)
                        {
                            uint id = (uint)procs[i].Id;
                            try { startTicks = procs[i].StartTime.ToFileTimeUtc(); } catch { startTicks = 0; }
                            return id;
                        }
                    }
                    for (int i = 0; i < procs.Length; i++)
                    {
                        if (!procs[i].HasExited)
                        {
                            uint id = (uint)procs[i].Id;
                            try { startTicks = procs[i].StartTime.ToFileTimeUtc(); } catch { startTicks = 0; }
                            return id;
                        }
                    }
                    return 0;
                }
                finally
                {
                    for (int i = 0; i < procs.Length; i++) procs[i].Dispose();
                }
            }
            catch (Exception) { return 0; }
        }

        static int ReadWindowsBuildNumber()
        {
            try
            {
                using (var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion"))
                {
                    if (key == null) return 0;
                    object val = key.GetValue("CurrentBuildNumber");
                    int build;
                    if (val != null && int.TryParse(val.ToString(), out build))
                        return build;
                }
            }
            catch (Exception) { }
            return 0;
        }

        void PushSamples(float[] samples, int count)
        {
            lock (ringLock)
            {
                for (int i = 0; i < count; i++)
                {
                    ring[ringWrite] = samples[i];
                    ringWrite = (ringWrite + 1) % RingSize;
                }
                Interlocked.Add(ref totalSamplesWritten, count);
            }
        }

        static double Compress(double x)
        {
            if (x <= 0 || double.IsNaN(x) || double.IsInfinity(x)) return 0;
            double v = Math.Log(1.0 + 4.5 * x) / Math.Log(5.5);
            return v > 1.0 ? 1.0 : v;
        }

        static double Sanitize01(double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value) || value <= 0) return 0;
            return value >= 1.0 ? 1.0 : value;
        }

        void DisposeSyncPrimitivesOnce()
        {
            if (Interlocked.Exchange(ref syncDisposedFlag, 1) != 0)
                return;

            try { wakeCaptureEvent.Dispose(); } catch (ObjectDisposedException) { }
            try { wakeAnalysisEvent.Dispose(); } catch (ObjectDisposedException) { }
            try { shutdownCts.Dispose(); } catch (ObjectDisposedException) { }
        }

        public void Dispose()
        {
            if (Interlocked.Exchange(ref disposeFlag, 1) != 0)
                return;

            disposed = true;
            demandActive = false;
            try { shutdownCts.Cancel(); } catch (ObjectDisposedException) { }
            try { wakeCaptureEvent.Set(); } catch (ObjectDisposedException) { }
            try { wakeAnalysisEvent.Set(); } catch (ObjectDisposedException) { }

            if (workersStarted)
            {
                const int maxShutdownBudgetMs = 600;
                var budget = Stopwatch.StartNew();

                int rem = maxShutdownBudgetMs - (int)budget.ElapsedMilliseconds;
                if (analysisThread != null && analysisThread.IsAlive && rem > 0)
                    analysisThread.Join(rem);

                rem = maxShutdownBudgetMs - (int)budget.ElapsedMilliseconds;
                if (captureThread != null && captureThread.IsAlive && rem > 0)
                    captureThread.Join(rem);
            }

            // Dispose synchronization primitives only after all workers have exited; otherwise the last exiting worker cleans them up.
            if (Interlocked.CompareExchange(ref activeWorkerCount, 0, 0) == 0)
                DisposeSyncPrimitivesOnce();
        }
    }
}
