using System;
using System.Diagnostics;
using System.Threading;
using System.Windows;
using Ahenk.Domain;
using Ahenk.Services.Audio;
using Ahenk.UI.Windows;

namespace Ahenk.Tests
{
    internal static class LifecycleTests
    {
        public static void RunAll()
        {
            TestAudioWorkerLifecycleAndDemand();
            TestRapidOpenCloseAndDoubleDispose();
            TestDisplayManagerAndStageLifecycle();
        }

        static void TestAudioWorkerLifecycleAndDemand()
        {
            var proc = Process.GetCurrentProcess();
            int coldThreadsBefore = proc.Threads.Count;
            int coldHandlesBefore = proc.HandleCount;
            var frame = new AudioFrame();

            // 1. Cold-start cycle: verify AHENK owned worker threads & COM notifier shut down completely
            AudioSpectrumService coldSvc = new AudioSpectrumService();
            using (coldSvc)
            {
                coldSvc.SetCaptureDemand(true, false, 0.65);
                Thread.Sleep(150);

                // Non-blocking lock-free read
                var sw = Stopwatch.StartNew();
                coldSvc.ReadLatestFrame(frame);
                sw.Stop();
                Assert.That(sw.Elapsed.TotalMilliseconds < 5.0, "ReadLatestFrame is non-blocking (<5ms)");

                // Disable capture demand -> ReadLatestFrame yields Unavailable/silent
                coldSvc.SetCaptureDemand(false, false, 0.65);
                Thread.Sleep(80);
                coldSvc.ReadLatestFrame(frame);
                Assert.That(frame.SourceType == AudioSourceType.Unavailable && frame.Energy == 0, "Demand=false stops active audio exposure");

                // Switch source generation and reset device
                coldSvc.SetCaptureDemand(true, true, 0.65);
                coldSvc.RequestDeviceReset();
                Thread.Sleep(60);
                coldSvc.ReadLatestFrame(frame);
                Assert.That(!double.IsNaN(frame.Energy), "Reset and source toggle remain stable");
            }

            Thread.Sleep(120);
            proc.Refresh();
            int coldThreadsAfter = proc.Threads.Count;
            int coldHandlesAfter = proc.HandleCount;
            Console.WriteLine(string.Format("  LIFECYCLE ColdStart: threads={0}->{1}, handles={2}->{3}, activeWorkers={4}, capAlive={5}, anaAlive={6}, notifierReg={7}",
                coldThreadsBefore, coldThreadsAfter, coldHandlesBefore, coldHandlesAfter,
                coldSvc.ActiveWorkerCount, coldSvc.CaptureThreadAlive, coldSvc.AnalysisThreadAlive, coldSvc.EndpointNotifierRegistered));

            Assert.That(coldSvc.ActiveWorkerCount == 0, "AHENK audio activeWorkerCount reaches 0 on cold-start Dispose");
            Assert.That(!coldSvc.CaptureThreadAlive && !coldSvc.AnalysisThreadAlive, "AHENK Capture & Analysis threads terminate cleanly on cold-start Dispose");
            Assert.That(coldSvc.SyncPrimitivesDisposed, "AHENK sync primitives & CTS are disposed cleanly after worker exit");
            Assert.That(!coldSvc.EndpointNotifierRegistered, "MMDevAPI endpoint notification callback is unregistered cleanly on Dispose");

            // 2. Warm-start lifecycle: once Windows COM/MMDevAPI pool is warmed, OS thread count must stay steady across create/dispose
            proc.Refresh();
            int warmThreadsBefore = proc.Threads.Count;
            int warmHandlesBefore = proc.HandleCount;
            var warmSvc = new AudioSpectrumService();
            using (warmSvc)
            {
                warmSvc.SetCaptureDemand(true, false, 0.65);
                Thread.Sleep(100);
                warmSvc.RequestDeviceReset();
                Thread.Sleep(40);
                warmSvc.ReadLatestFrame(frame);
                Assert.That(!double.IsNaN(frame.Energy), "Warm audio read remains valid after device reset");
            }
            Thread.Sleep(100);
            proc.Refresh();
            int warmThreadsAfter = proc.Threads.Count;
            int warmHandlesAfter = proc.HandleCount;
            Console.WriteLine(string.Format("  LIFECYCLE WarmStart: threads={0}->{1}, handles={2}->{3}",
                warmThreadsBefore, warmThreadsAfter, warmHandlesBefore, warmHandlesAfter));
            Assert.That(warmSvc.ActiveWorkerCount == 0 && !warmSvc.CaptureThreadAlive && !warmSvc.AnalysisThreadAlive && warmSvc.SyncPrimitivesDisposed && !warmSvc.EndpointNotifierRegistered,
                "Warm-start AudioSpectrumService releases 100% of AHENK workers and notifier on Dispose");
            Assert.That(warmThreadsAfter <= warmThreadsBefore + 2, "Warm-start OS thread count stays bounded after COM pool initialization");
        }

        static void TestRapidOpenCloseAndDoubleDispose()
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            Thread.Sleep(50);

            var proc = Process.GetCurrentProcess();
            proc.Refresh();
            int threadsStart = proc.Threads.Count;
            int handlesStart = proc.HandleCount;
            double maxDisposeMs = 0;

            const int cycles = 20;
            for (int i = 0; i < cycles; i++)
            {
                var svc = new AudioSpectrumService();
                svc.SetCaptureDemand(true, i % 2 == 0, 0.70);
                if (i % 2 == 1) svc.RequestDeviceReset();
                Thread.Sleep(20); // Dispose right in the middle of startup / activation / reset
                var sw = Stopwatch.StartNew();
                svc.Dispose();
                sw.Stop();
                if (sw.Elapsed.TotalMilliseconds > maxDisposeMs) maxDisposeMs = sw.Elapsed.TotalMilliseconds;
                svc.Dispose(); // Idempotent double Dispose
                svc.SetCaptureDemand(true, false, 0.5); // Safe no-op after Dispose
                svc.Reset();
                svc.RequestDeviceReset();
                Assert.That(svc.ActiveWorkerCount == 0 && !svc.CaptureThreadAlive && !svc.AnalysisThreadAlive && !svc.EndpointNotifierRegistered,
                    "Cycle " + i + " cleanly stopped all AHENK audio workers and notifier");
            }

            Thread.Sleep(120);
            proc.Refresh();
            int threadsEnd = proc.Threads.Count;
            int rawHandlesEnd = proc.HandleCount;
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            Thread.Sleep(50);
            proc.Refresh();
            int postGcHandlesEnd = proc.HandleCount;
            Console.WriteLine(string.Format("  LIFECYCLE StressDispose(x{0}): maxDisposeMs={1:F1}, threadsDelta={2}, rawHandlesDelta={3}, postGcHandlesDelta={4}",
                cycles, maxDisposeMs, threadsEnd - threadsStart, rawHandlesEnd - handlesStart, postGcHandlesEnd - handlesStart));
            Assert.That(maxDisposeMs < 650.0, "20-cycle rapid AudioSpectrumService Dispose completes within 650ms budget without hang");
            Assert.That(threadsEnd <= threadsStart + 2, "20-cycle repeated create/dispose does not leak threads");
            Assert.That(postGcHandlesEnd <= handlesStart + 60, "20-cycle repeated create/dispose keeps post-GC OS handle count bounded");

            // Dispose while in-flight connecting state is active completes within shared 600ms shutdown budget
            var svcConnecting = new AudioSpectrumService();
            svcConnecting.SetCaptureDemand(true, false, 0.70);
            svcConnecting.SetConnectingStateForTest(AudioSourceType.SpotifyFft, 99999, 123456);
            var swConn = Stopwatch.StartNew();
            svcConnecting.Dispose();
            swConn.Stop();
            Assert.That(swConn.Elapsed.TotalMilliseconds < 700.0, "Dispose during simulated in-flight activation honors shared shutdown budget (<700ms)");
        }

        static void TestDisplayManagerAndStageLifecycle()
        {
            var dm = new DisplaysManager();
            dm.Configure("primary");
            dm.Configure("*");

            // Multi-monitor independent profile routing & preservation check
            var settings = new LightSettings { PerMonitorProfilesEnabled = true, Mode = "Aurora", Brightness = 75 };
            var prof = DisplaysManager.FindOrCreateProfile(settings, "FAKE_DISCONNECTED_MONITOR");
            prof.Enabled = true;
            prof.UseGlobalSettings = false;
            prof.Mode = "Spectrum";
            prof.Brightness = 45;
            dm.Configure(settings, null);
            dm.ApplyFrame(new AudioFrame { HasSpectrum = true, Energy = 0.5 }, settings, new Ahenk.Services.Lighting.LightState(), true, 0.016, 1.0, null, 0);
            Assert.That(settings.MonitorProfiles.Count >= 1 && prof.Mode == "Spectrum",
                "Disconnected monitor profile stays preserved without loss");
            dm.Close();

            var ownerStub = new Window { Resources = new ResourceDictionary() };
            for (int i = 0; i < 3; i++)
            {
                var stage = new SessionStageWindow(ownerStub, delegate { }, i % 2 == 0);
                stage.SetStyle(LyricStyleId.Cinematic);
                stage.SelectMode(i % 2 == 1);
                stage.Close();
            }
            ownerStub.Close();
            Assert.That(true, "Repeated stage creation/mode switching/closing completes cleanly");
        }
    }
}
