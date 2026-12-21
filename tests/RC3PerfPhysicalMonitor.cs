#if RC3PERF
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using Ahenk.Domain;
using Ahenk.Services.Audio;
using Ahenk.Services.Displays;
using Ahenk.Services.Lighting;

namespace Ahenk.Tests.RC3Perf
{
    internal static class PhysicalMonitorBenchmark
    {
        const double WarmupSeconds = 3.0;
        const double SampleSeconds = 12.0;
        static readonly string OutputDir = AppDomain.CurrentDomain.BaseDirectory;

        sealed class ScenarioResult
        {
            public string Name;
            public List<DisplayDescriptor> Displays;
            public int SampleFrames;
            public double SampleSeconds;
            public double MeanFps;
            public double P50IntervalMs;
            public double P95IntervalMs;
            public double P99IntervalMs;
            public double P05EffectiveFps;
            public double MeanSyncMs;
            public double P95SyncMs;
            public int OverBudgetFrames;
            public int BudgetHz;
            public List<double> Intervals = new List<double>();
            public List<double> SyncTimes = new List<double>();
        }

        [STAThread]
        static int Main(string[] args)
        {
            try
            {
                var live = DisplayTopology.EnumerateLive();
                if (args.Length == 0 || string.Equals(args[0], "--plan", StringComparison.OrdinalIgnoreCase))
                {
                    PrintPlan(live);
                    return 0;
                }
                if (!string.Equals(args[0], "--run", StringComparison.OrdinalIgnoreCase))
                {
                    Console.Error.WriteLine("Usage: RC3PerfPhysicalMonitor.exe --plan | --run");
                    return 2;
                }
                if (live.Count < 1)
                {
                    Console.Error.WriteLine("No live Windows display was enumerated.");
                    return 3;
                }

                Directory.CreateDirectory(OutputDir);
                var primary = live.FirstOrDefault(d => d.IsPrimary) ?? live[0];
                var second = live.Where(d => !string.Equals(d.DeviceId, primary.DeviceId, StringComparison.OrdinalIgnoreCase))
                    .OrderBy(d => Distance(primary.PhysicalBounds, d.PhysicalBounds)).FirstOrDefault();
                if (second == null)
                {
                    Console.Error.WriteLine("Only one live display is available; a dual physical-monitor run cannot be performed.");
                    return 4;
                }

                var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                ScenarioResult single = null;
                ScenarioResult dual = null;
                app.Startup += delegate
                {
                    RunScenario(app, "single-primary", new[] { primary }, result =>
                    {
                        single = result;
                        var gap = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(700) };
                        gap.Tick += delegate
                        {
                            gap.Stop();
                            RunScenario(app, "dual-primary-plus-nearest", new[] { primary, second }, result2 =>
                            {
                                dual = result2;
                                WriteReport(single, dual, live);
                                app.Shutdown();
                            });
                        };
                        gap.Start();
                    });
                };
                app.Run();
                return single != null && dual != null ? 0 : 5;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("RC3 physical-monitor benchmark failed: " + ex);
                return 1;
            }
        }

        static void PrintPlan(IList<DisplayDescriptor> live)
        {
            Console.WriteLine("RC3 physical-monitor benchmark plan; no windows shown.");
            Console.WriteLine("Warmup: {0:F0} s; sample: {1:F0} s per scenario; production windows will be fullscreen.", WarmupSeconds, SampleSeconds);
            for (int i = 0; i < live.Count; i++)
            {
                var d = live[i];
                Console.WriteLine("Display {0}: {1}; primary={2}; {3}x{4} at ({5},{6}); DPI={7:P0}; refresh={8} Hz; device={9}",
                    d.MonitorNumber, d.FriendlyName, d.IsPrimary, d.PhysicalBounds.Width, d.PhysicalBounds.Height,
                    d.PhysicalBounds.X, d.PhysicalBounds.Y, d.DpiScale, d.RefreshRateHz, d.DeviceId);
            }
            var primary = live.FirstOrDefault(d => d.IsPrimary) ?? live.FirstOrDefault();
            if (primary == null) return;
            var second = live.Where(d => !string.Equals(d.DeviceId, primary.DeviceId, StringComparison.OrdinalIgnoreCase))
                .OrderBy(d => Distance(primary.PhysicalBounds, d.PhysicalBounds)).FirstOrDefault();
            Console.WriteLine("Scenario 1: primary only ({0}).", primary.FriendlyName);
            Console.WriteLine(second == null
                ? "Scenario 2: unavailable (fewer than two live displays)."
                : "Scenario 2: primary + nearest other display ({0}, {1}).", second == null ? "" : second.FriendlyName,
                    second == null ? "" : second.DeviceId);
        }

        static double Distance(Rect a, Rect b)
        {
            double dx = Math.Max(0, Math.Max(a.Left - b.Right, b.Left - a.Right));
            double dy = Math.Max(0, Math.Max(a.Top - b.Bottom, b.Top - a.Bottom));
            return dx * dx + dy * dy;
        }

        static void RunScenario(Application app, string name, IList<DisplayDescriptor> displays, Action<ScenarioResult> completed)
        {
            var settings = new LightSettings
            {
                MultiDisplayMode = "Panorama",
                PanoramaLayoutMode = "Compact",
                PanoramaFocusMode = "LyricsOnly",
                PanoramaBezelMode = "Automatic",
                SurroundLightPattern = "MovingGradient",
                ReducedMotion = false,
                QualityTier = "Balanced",
                FpsLimit = 60,
                ShowStageMetadata = true
            };
            settings.SelectedDisplayIds = displays.Select(d => d.DeviceId).ToList();

            var coordinator = new MultiDisplayCoordinator();
            coordinator.Start(settings);
            var topology = coordinator.CurrentTopology;
            if (topology == null || topology.ActiveViewports.Count != displays.Count)
            {
                coordinator.Dispose();
                throw new InvalidOperationException(name + " did not open the requested number of live viewports.");
            }

            var lines = BuildSyntheticLines();
            var audio = new AudioFrame();
            var baseLight = new LightState { Intensity = 0.78, GlowFactor = 0.58, IsStaticSettled = false };
            var elapsed = Stopwatch.StartNew();
            var scenario = new ScenarioResult
            {
                Name = name,
                Displays = displays.ToList(),
                BudgetHz = Math.Max(1, displays[0].RefreshRateHz)
            };
            long lastTick = 0;
            bool collecting = false;
            double collectStart = 0;
            EventHandler rendering = null;
            rendering = delegate(object sender, EventArgs eventArgs)
            {
                long now = Stopwatch.GetTimestamp();
                double seconds = (double)now / Stopwatch.Frequency;
                double sinceStart = elapsed.Elapsed.TotalSeconds;
                if (sinceStart >= WarmupSeconds && !collecting)
                {
                    collecting = true;
                    collectStart = seconds;
                    lastTick = 0;
                    scenario.Intervals.Clear();
                    scenario.SyncTimes.Clear();
                }

                if (collecting && lastTick != 0)
                {
                    double intervalMs = (now - lastTick) * 1000.0 / Stopwatch.Frequency;
                    scenario.Intervals.Add(intervalMs);
                    if (intervalMs > 1000.0 / scenario.BudgetHz * 1.5) scenario.OverBudgetFrames++;
                }
                lastTick = now;

                double mediaTime = sinceStart % 12.0;
                FillSyntheticAudio(audio, mediaTime, now);
                baseLight.Phase = mediaTime * 0.18;
                baseLight.RenderRevision++;
                var syncStart = Stopwatch.GetTimestamp();
                coordinator.SyncAll(lines, LyricTimingKind.WordTimed, mediaTime, audio.Energy, false, audio,
                    settings, null, "RC3 synthetic panorama benchmark", "Synthetic timing and spectrum",
                    true, 0, LyricStyleId.Constellation, baseLight, mediaTime);
                double syncMs = (Stopwatch.GetTimestamp() - syncStart) * 1000.0 / Stopwatch.Frequency;
                if (collecting) scenario.SyncTimes.Add(syncMs);

                if (collecting && seconds - collectStart >= SampleSeconds)
                {
                    scenario.SampleSeconds = seconds - collectStart;
                    scenario.SampleFrames = scenario.Intervals.Count;
                    scenario.MeanFps = scenario.SampleSeconds > 0 ? scenario.SampleFrames / scenario.SampleSeconds : 0;
                    scenario.P50IntervalMs = Percentile(scenario.Intervals, 0.50);
                    scenario.P95IntervalMs = Percentile(scenario.Intervals, 0.95);
                    scenario.P99IntervalMs = Percentile(scenario.Intervals, 0.99);
                    scenario.P05EffectiveFps = scenario.P95IntervalMs > 0 ? 1000.0 / scenario.P95IntervalMs : 0;
                    scenario.MeanSyncMs = Mean(scenario.SyncTimes);
                    scenario.P95SyncMs = Percentile(scenario.SyncTimes, 0.95);
                    CompositionTarget.Rendering -= rendering;
                    coordinator.Dispose();
                    Console.WriteLine("{0}: {1:F2} mean callback FPS, p95 interval {2:F2} ms ({3:F2} lower-tail effective FPS), {4} samples.",
                        scenario.Name, scenario.MeanFps, scenario.P95IntervalMs, scenario.P05EffectiveFps, scenario.SampleFrames);
                    completed(scenario);
                }
            };
            CompositionTarget.Rendering += rendering;
            Console.WriteLine("Started {0}: {1} live stage window(s); fullscreen sample begins after {2:F0} s warmup.",
                name, displays.Count, WarmupSeconds);
        }

        static List<Line> BuildSyntheticLines()
        {
            string[] phrases =
            {
                "A light moves across the water", "The quiet becomes a signal", "Every window catches the color",
                "We follow the line through the night", "The rhythm turns and opens space", "A second screen joins the scene",
                "One shared stage carries the motion", "The words return to the beginning"
            };
            var lines = new List<Line>();
            for (int i = 0; i < phrases.Length; i++)
            {
                var line = new Line { At = 0.4 + i * 1.35, End = 1.65 + i * 1.35, HasExplicitEnd = true,
                    Text = phrases[i], TimingKind = LyricTimingKind.WordTimed };
                var words = phrases[i].Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                var timed = new Word[words.Length];
                for (int j = 0; j < words.Length; j++)
                    timed[j] = new Word { At = line.At + j * 0.16, End = line.At + j * 0.16 + 0.34,
                        HasExplicitEnd = true, IsEstimated = true, Text = words[j] };
                line.Words = timed;
                lines.Add(line);
            }
            return lines;
        }

        static void FillSyntheticAudio(AudioFrame audio, double time, long timestamp)
        {
            audio.SequenceNumber++;
            audio.CaptureTimestampMs = (long)(timestamp * 1000.0 / Stopwatch.Frequency);
            audio.AnalysisTimestampMs = audio.CaptureTimestampMs;
            audio.HasSpectrum = true;
            audio.Energy = 0.48 + 0.18 * Math.Sin(time * 1.7);
            audio.Bass = 0.45 + 0.24 * Math.Sin(time * 2.2);
            audio.Mid = 0.42 + 0.20 * Math.Sin(time * 1.3 + 0.8);
            audio.Treble = 0.38 + 0.17 * Math.Sin(time * 3.1 + 1.4);
            audio.BassOnset = Math.Max(0, Math.Sin(time * 4.2));
            audio.BeatPhase = (time * 1.95) % 1.0;
            audio.BpmConfidence = 0.82;
            audio.BeatStrength = 0.72;
            audio.IsBeatLocked = true;
            audio.IsOnset = audio.BeatPhase < 0.045;
            for (int i = 0; i < audio.Bands.Length; i++)
                audio.Bands[i] = 0.24 + 0.17 * (0.5 + 0.5 * Math.Sin(time * (0.65 + i * 0.055) + i * 0.71));
        }

        static double Mean(IList<double> values)
        {
            if (values == null || values.Count == 0) return 0;
            double sum = 0;
            for (int i = 0; i < values.Count; i++) sum += values[i];
            return sum / values.Count;
        }

        static double Percentile(IList<double> values, double percentile)
        {
            if (values == null || values.Count == 0) return 0;
            var sorted = values.OrderBy(v => v).ToArray();
            int index = Math.Max(0, Math.Min(sorted.Length - 1, (int)Math.Ceiling(percentile * sorted.Length) - 1));
            return sorted[index];
        }

        static void WriteReport(ScenarioResult single, ScenarioResult dual, IList<DisplayDescriptor> allDisplays)
        {
            var text = new StringBuilder();
            text.AppendLine("# RC3 physical monitor benchmark");
            text.AppendLine();
            text.AppendLine("- Timestamp: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss zzz"));
            text.AppendLine("- Logical processors: " + Environment.ProcessorCount);
            text.AppendLine("- Production path: `MultiDisplayCoordinator.Start` / `SyncAll`, live `PanoramaStageWindow` windows and their production `LyricStageHost` + `Rim` controls");
            text.AppendLine("- Input: generated lyric word timings and synthetic `AudioFrame` spectrum/beat values; no system audio capture or settings persistence");
            text.AppendLine("- Foreground/background condition: Discord remained active; no audio was captured");
            text.AppendLine("- Timing: 3 s warmup + 12 s measured per mode. FPS is the rate of WPF `CompositionTarget.Rendering` callbacks during the sample. P95 interval is the 95th percentile callback-to-callback interval; lower-tail effective FPS is `1000 / p95 interval`.");
            text.AppendLine("- Displays enumerated: " + allDisplays.Count);
            text.AppendLine();
            AppendScenario(text, single);
            AppendScenario(text, dual);
            text.AppendLine("## Limits");
            text.AppendLine();
            text.AppendLine("The stage windows and production WPF rendering paths ran on the selected physical Windows displays. The harness called `SyncAll` once per `CompositionTarget.Rendering` callback. It did not count per-window `OnRender` events or query DWM/panel scanout, so callback FPS is a scheduling/render-loop proxy. This short run does not establish sustained thermal performance, mixed-refresh synchronization, HDR/color behavior, motion quality, or behavior with real audio and lyrics. The synthetic spectrum and words were kept in memory only.");
            File.WriteAllText(Path.Combine(OutputDir, "rc3perf-report.md"), text.ToString(), new UTF8Encoding(false));

            foreach (var item in new[] { single, dual })
            {
                var csv = new StringBuilder();
                csv.AppendLine("sample_index,callback_interval_ms,syncall_cpu_ms");
                int count = Math.Max(item.Intervals.Count, item.SyncTimes.Count);
                for (int i = 0; i < count; i++)
                {
                    string interval = i < item.Intervals.Count ? item.Intervals[i].ToString("F4", System.Globalization.CultureInfo.InvariantCulture) : "";
                    string sync = i < item.SyncTimes.Count ? item.SyncTimes[i].ToString("F4", System.Globalization.CultureInfo.InvariantCulture) : "";
                    csv.Append(i).Append(',').Append(interval).Append(',').AppendLine(sync);
                }
                File.WriteAllText(Path.Combine(OutputDir, "rc3perf-" + item.Name + ".csv"), csv.ToString(), new UTF8Encoding(false));
            }
            Console.WriteLine("Report written to " + Path.Combine(OutputDir, "rc3perf-report.md"));
        }

        static void AppendScenario(StringBuilder text, ScenarioResult result)
        {
            text.AppendLine("## " + result.Name);
            text.AppendLine();
            text.AppendLine("- Displays:");
            foreach (var d in result.Displays)
                text.AppendLine(string.Format("  - {0} (`{1}`): {2}x{3} at ({4},{5}), DPI {6:P0}, reported {7} Hz{8}",
                    d.FriendlyName, d.DeviceId, d.PhysicalBounds.Width, d.PhysicalBounds.Height,
                    d.PhysicalBounds.X, d.PhysicalBounds.Y, d.DpiScale, d.RefreshRateHz,
                    d.IsPrimary ? "; primary" : ""));
            text.AppendLine(string.Format("- Measured duration: {0:F2} s; callback interval samples: {1}; `SyncAll` calls: {2}; mean callback FPS: {3:F2}",
                result.SampleSeconds, result.Intervals.Count, result.SyncTimes.Count, result.MeanFps));
            text.AppendLine(string.Format("- Callback interval: p50 {0:F2} ms, p95 {1:F2} ms, p99 {2:F2} ms; p05 effective FPS from p95 interval {3:F2}",
                result.P50IntervalMs, result.P95IntervalMs, result.P99IntervalMs, result.P05EffectiveFps));
            text.AppendLine(string.Format("- `SyncAll` CPU time: mean {0:F2} ms, p95 {1:F2} ms; intervals > 1.5x nominal {2} Hz budget: {3}",
                result.MeanSyncMs, result.P95SyncMs, result.BudgetHz, result.OverBudgetFrames));
            text.AppendLine();
        }
    }
}
#endif
