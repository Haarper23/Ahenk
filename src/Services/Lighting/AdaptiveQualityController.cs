using System;
using Ahenk.Domain;

namespace Ahenk.Services.Lighting
{
    internal sealed class AdaptiveQualityController
    {
        const int WindowSize = 60;
        const int DowngradeConsecutiveThreshold = 45;
        const int UpgradeConsecutiveThreshold = 120;
        const int TierSwitchCooldownFrames = 90;

        readonly double[] renderMsRing = new double[WindowSize];
        readonly double[] intervalMsRing = new double[WindowSize];
        readonly double[] scratchSort = new double[WindowSize];
        readonly bool[] missedRing = new bool[WindowSize];

        int sampleIndex;
        int sampleCount;
        double accumMs;

        string currentAutoTier = "Balanced";
        int overloadFrames;
        int headroomFrames;
        int cooldownFrames;

        public string CurrentAutoTier { get { return currentAutoTier; } }
        public double LastAvgRenderMs { get; private set; }
        public double LastP95RenderMs { get; private set; }
        public double LastP99RenderMs { get; private set; }
        public double LastMaxRenderMs { get; private set; }
        public double LastAvgFrameIntervalMs { get; private set; }
        public double LastP95FrameIntervalMs { get; private set; }
        public long TotalRenderedFrames { get; private set; }
        public double LastMissedRate { get; private set; }
        public double LastUiUpdateMs { get; private set; }
        public double LastCpuRasterMs { get; private set; }
        // WPF does not expose per-frame hardware GPU present duration without ETW/DX hooks.
        public double LastGpuPresentMs { get { return double.NaN; } }

        public void RecordStageBreakdown(double uiUpdateMs, double cpuRasterMs)
        {
            LastUiUpdateMs = double.IsNaN(uiUpdateMs) || uiUpdateMs < 0 ? 0 : uiUpdateMs;
            LastCpuRasterMs = double.IsNaN(cpuRasterMs) || cpuRasterMs < 0 ? 0 : cpuRasterMs;
        }

        public AdaptiveQualityController()
        {
            Reset("Balanced");
        }

        public static int NormalizeFps(int fpsLimit)
        {
            if (fpsLimit == 30 || fpsLimit == 60 || fpsLimit == 90 || fpsLimit == 120 || fpsLimit == 144)
                return fpsLimit;
            return 60;
        }

        public static double TargetBudgetMs(int fpsLimit)
        {
            return 1000.0 / NormalizeFps(fpsLimit);
        }

        public void Reset(string initialTier)
        {
            string norm = LightSettings.NormalizeQualityTier(initialTier);
            currentAutoTier = norm == "Auto" ? "Balanced" : norm;
            sampleIndex = 0;
            sampleCount = 0;
            accumMs = 0;
            overloadFrames = 0;
            headroomFrames = 0;
            cooldownFrames = 0;
            LastAvgRenderMs = 0;
            LastP95RenderMs = 0;
            LastP99RenderMs = 0;
            LastMaxRenderMs = 0;
            LastAvgFrameIntervalMs = 0;
            LastP95FrameIntervalMs = 0;
            TotalRenderedFrames = 0;
            LastMissedRate = 0;
            LastUiUpdateMs = 0;
            LastCpuRasterMs = 0;
            Array.Clear(renderMsRing, 0, WindowSize);
            Array.Clear(intervalMsRing, 0, WindowSize);
            Array.Clear(missedRing, 0, WindowSize);
        }

        public void ResetPacing()
        {
            accumMs = 0;
        }

        // Accumulated frame pacing prevents high refresh monitors (e.g. 144 Hz = 6.94 ms)
        // from aliasing a 60 FPS target down to ~48 FPS due to simple elapsed thresholds.
        public bool ShouldRenderFrame(double deltaMs, int targetFps)
        {
            if (double.IsNaN(deltaMs) || double.IsInfinity(deltaMs) || deltaMs < 0)
                deltaMs = 0;

            double step = TargetBudgetMs(targetFps);
            // Keep fractional timing debt on both sides of the target. A late
            // compositor tick must not permanently shift the next deadline.
            accumMs += Math.Min(deltaMs, step * 2);
            if (accumMs < step * .75)
                return false;

            accumMs -= step;
            if (accumMs > step) accumMs = step;
            return true;
        }

        public string RecordFrame(double renderCpuMs, double frameIntervalMs, int targetFps, string configuredTier)
        {
            if (double.IsNaN(renderCpuMs) || double.IsInfinity(renderCpuMs) || renderCpuMs < 0)
                renderCpuMs = 0;
            if (double.IsNaN(frameIntervalMs) || double.IsInfinity(frameIntervalMs) || frameIntervalMs < 0)
                frameIntervalMs = 0;

            TotalRenderedFrames++;
            double budget = TargetBudgetMs(targetFps);
            bool missed = renderCpuMs > budget * 0.92
                || (frameIntervalMs > budget * 1.45 && renderCpuMs > budget * 0.65);

            renderMsRing[sampleIndex] = Math.Min(250.0, renderCpuMs);
            intervalMsRing[sampleIndex] = Math.Min(500.0, frameIntervalMs);
            missedRing[sampleIndex] = missed;
            sampleIndex = (sampleIndex + 1) % WindowSize;
            if (sampleCount < WindowSize) sampleCount++;

            if (sampleCount > 0)
            {
                double sum = 0, intervalSum = 0, maxVal = 0;
                int missCount = 0;
                for (int i = 0; i < sampleCount; i++)
                {
                    double val = renderMsRing[i];
                    sum += val;
                    if (val > maxVal) maxVal = val;
                    intervalSum += intervalMsRing[i];
                    scratchSort[i] = val;
                    if (missedRing[i]) missCount++;
                }
                Array.Sort(scratchSort, 0, sampleCount);
                int p95Idx = Math.Min(sampleCount - 1, Math.Max(0, (int)Math.Ceiling(sampleCount * 0.95) - 1));
                int p99Idx = Math.Min(sampleCount - 1, Math.Max(0, (int)Math.Ceiling(sampleCount * 0.99) - 1));
                LastAvgRenderMs = sum / sampleCount;
                LastP95RenderMs = scratchSort[p95Idx];
                LastP99RenderMs = scratchSort[p99Idx];
                LastMaxRenderMs = maxVal;
                LastMissedRate = missCount / (double)sampleCount;

                for (int i = 0; i < sampleCount; i++) scratchSort[i] = intervalMsRing[i];
                Array.Sort(scratchSort, 0, sampleCount);
                LastAvgFrameIntervalMs = intervalSum / sampleCount;
                LastP95FrameIntervalMs = scratchSort[p95Idx];
            }

            string normConfigured = LightSettings.NormalizeQualityTier(configuredTier);
            if (!string.Equals(normConfigured, "Auto", StringComparison.Ordinal))
            {
                currentAutoTier = normConfigured;
                return normConfigured;
            }

            if (sampleCount == 0)
                return currentAutoTier;

            double avg = LastAvgRenderMs;
            double p95 = LastP95RenderMs;
            double missRate = LastMissedRate;

            if (cooldownFrames > 0)
            {
                cooldownFrames--;
                overloadFrames = 0;
                headroomFrames = 0;
                return currentAutoTier;
            }

            bool overloaded = sampleCount >= 15 && (avg > budget * 0.85 || p95 > budget * 0.95 || missRate > 0.25);
            bool ampleHeadroom = sampleCount >= WindowSize && avg < budget * 0.50 && p95 < budget * 0.60 && missRate < 0.03;

            if (overloaded)
            {
                overloadFrames++;
                headroomFrames = Math.Max(0, headroomFrames - 2);
                if (overloadFrames >= DowngradeConsecutiveThreshold)
                {
                    overloadFrames = 0;
                    headroomFrames = 0;
                    if (currentAutoTier == "High") { currentAutoTier = "Balanced"; cooldownFrames = TierSwitchCooldownFrames; }
                    else if (currentAutoTier == "Balanced") { currentAutoTier = "Eco"; cooldownFrames = TierSwitchCooldownFrames; }
                }
            }
            else if (ampleHeadroom)
            {
                headroomFrames++;
                overloadFrames = Math.Max(0, overloadFrames - 2);
                if (headroomFrames >= UpgradeConsecutiveThreshold)
                {
                    headroomFrames = 0;
                    overloadFrames = 0;
                    if (currentAutoTier == "Eco") { currentAutoTier = "Balanced"; cooldownFrames = TierSwitchCooldownFrames; }
                    else if (currentAutoTier == "Balanced") { currentAutoTier = "High"; cooldownFrames = TierSwitchCooldownFrames; }
                }
            }
            else
            {
                overloadFrames = Math.Max(0, overloadFrames - 1);
                headroomFrames = Math.Max(0, headroomFrames - 1);
            }

            return currentAutoTier;
        }
    }
}
