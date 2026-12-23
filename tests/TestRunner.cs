using System;
using System.Collections.Generic;

namespace Ahenk.Tests
{
    internal static class Assert
    {
        public static int Passed;
        public static int Failed;
        public static readonly List<string> Failures = new List<string>();

        public static void That(bool condition, string name)
        {
            if (condition)
            {
                Passed++;
            }
            else
            {
                Failed++;
                Failures.Add(name);
                Console.WriteLine("  [FAIL] " + name);
            }
        }

        public static void Near(double actual, double expected, double tolerance, string name)
        {
            bool ok = !double.IsNaN(actual) && !double.IsInfinity(actual) && Math.Abs(actual - expected) <= tolerance;
            if (!ok)
                Console.WriteLine(string.Format("  [DETAIL] {0}: expected={1:F4} +- {2:F4}, actual={3:F4}", name, expected, tolerance, actual));
            That(ok, name);
        }
    }

    internal static class TestRunner
    {
        [STAThread]
        public static int Main(string[] args)
        {
            if (args != null && args.Length == 2 && args[0] == "--album-cinema")
                return AlbumCinemaTests.Run(args[1]);
            if (args != null && args.Length == 2 && args[0] == "--phase9")
            {
                Phase4Tests.ExportPhase9(args[1]);
                Phase5Tests.CheckAmbientDisplays(args[1]);
                Phase5Tests.CheckDualPerspective(args[1]);
                return 0;
            }
            if (args != null && args.Length == 1 && args[0] == "--timing-only")
            {
                Phase8Tests.RunContinuousLyricTimingHarness801();
                return Assert.Failed == 0 ? 0 : 1;
            }
            if (args != null && args.Length == 2 && args[0] == "--export-player")
            {
                Phase5VisualExporter.ExportPlayer(args[1]);
                return 0;
            }
            if (args != null && args.Length == 1 && args[0] == "--probe-spotify")
                return Phase5Tests.ProbeSpotify();
            if (args != null && args.Length == 1 && args[0] == "--profile-album")
            {
                Phase451Tests.ProfileAlbum();
                return Assert.Failed == 0 ? 0 : 1;
            }
            if (args != null && args.Length == 1 && args[0] == "--live-spotify-lyrics")
                return SpotifyLiveTest.Run(false);
            if (args != null && args.Length == 1 && args[0] == "--live-current")
                return SpotifyLiveTest.Run(true);
            if (args != null && args.Length == 1 && args[0] == "--live-dual")
                return Phase5Tests.LiveTriple(false, true);
            if (args != null && args.Length == 1 && args[0] == "--live-ambient")
                return Phase5Tests.LiveTriple(true);
            if (args != null && args.Length == 1 && args[0] == "--live-triple")
                return Phase5Tests.LiveTriple();
            if (args != null && args.Length == 1 && args[0] == "--benchmark-triple")
            {
                Phase5Tests.BenchmarkTriple();
                return 0;
            }
            if (args != null && args.Length >= 2 && args[0] == "--export-visuals")
            {
                Phase3VisualExporter.ExportAll(args[1]);
                return 0;
            }
            if (args != null && args.Length >= 3 && args[0] == "--export-phase35-visuals")
            {
                Phase35VisualExporter.ExportAll(args[1], args[2]);
                return 0;
            }
            if (args != null && args.Length >= 2 && args[0] == "--export-phase4-visuals")
            {
                Phase4VisualExporter.ExportAll(args[1]);
                return 0;
            }
            if (args != null && args.Length >= 2 && args[0] == "--export-phase451-visuals")
            {
                Phase451VisualExporter.ExportAll(args[1]);
                return 0;
            }
            if (args != null && args.Length >= 2 && args[0] == "--export-phase45-visuals")
            {
                Phase45VisualExporter.ExportAll(args[1]);
                return 0;
            }
            if (args != null && args.Length >= 2 && args[0] == "--export-phase5-visuals")
            {
                Phase5VisualExporter.ExportAll(args[1]);
                return 0;
            }
            if (args != null && args.Length >= 2 && args[0] == "--export-phase7-visuals")
            {
                Phase7VisualExporter.ExportAll(args[1]);
                return 0;
            }
            if (args != null && args.Length >= 2 && args[0] == "--export-phase75-visuals")
            {
                Phase75VisualExporter.ExportAll(args[1]);
                return 0;
            }
            if (args != null && args.Length >= 2 && args[0] == "--export-phase751-visuals")
            {
                Phase751VisualExporter.ExportAll(args[1]);
                return 0;
            }
            if (args != null && args.Length >= 2 && args[0] == "--export-phase8-visuals")
            {
                Phase8VisualExporter.ExportAll(args[1]);
                return 0;
            }
            if (args != null && args.Length >= 2 && args[0] == "--export-phase96-visuals")
            {
                Phase96VisualExporter.ExportAll(args[1]);
                return 0;
            }
            if (args != null && args.Length >= 2 && args[0] == "--export-phase961-visuals")
            {
                Phase961VisualExporter.ExportAll(args[1]);
                return 0;
            }
            if (args != null && args.Length == 1 && args[0] == "--phase961-benchmark")
            {
                Phase961Tests.RunPerformanceBenchmark();
                return Assert.Failed == 0 ? 0 : 1;
            }
            if (args != null && args.Length == 1 && args[0] == "--phase961-only")
            {
                Console.WriteLine("\n[R] Phase 9.6.1 Hardening, Real Cross-Display Choreography & Story Engine");
                Phase961Tests.RunAll();
                Console.WriteLine("\n=== SUMMARY ===");
                Console.WriteLine(string.Format("PASSED={0} FAILED={1}", Assert.Passed, Assert.Failed));
                return Assert.Failed == 0 ? 0 : 1;
            }
            if (args != null && args.Length >= 2 && args[0] == "--export-phase97-visuals")
            {
                Phase97VisualExporter.ExportAll(args[1]);
                return 0;
            }
            if (args != null && args.Length == 1 && args[0] == "--phase97-benchmark")
            {
                Phase97Tests.RunPerformanceBenchmark();
                return Assert.Failed == 0 ? 0 : 1;
            }
            if (args != null && args.Length == 1 && args[0] == "--phase97-only")
            {
                Console.WriteLine("\n[S] Phase 9.7 Spotify Intelligence, Vocal Synchronization & Real-Time Lyrics Engine");
                Phase97Tests.RunAll();
                Console.WriteLine("\n=== SUMMARY ===");
                Console.WriteLine(string.Format("PASSED={0} FAILED={1}", Assert.Passed, Assert.Failed));
                return Assert.Failed == 0 ? 0 : 1;
            }
            if (args != null && args.Length >= 2 && args[0] == "--capture-phase976-baseline")
            {
                Phase976BaselineCapture.Capture(args[1]);
                return 0;
            }
            if (args != null && args.Length >= 2 && args[0] == "--export-phase975-visuals")
            {
                Phase975VisualExporter.ExportAll(args[1]);
                return 0;
            }
            if (args != null && args.Length == 1 && args[0] == "--phase975-benchmark")
            {
                Phase975Tests.RunPerformanceBenchmark();
                return Assert.Failed == 0 ? 0 : 1;
            }
            if (args != null && args.Length == 1 && args[0] == "--phase975-only")
            {
                Console.WriteLine("\n[T] Phase 9.7.5 Code Flow Studio & Closure Suite");
                Phase975Tests.RunAll();
                Console.WriteLine("\n=== SUMMARY ===");
                Console.WriteLine(string.Format("PASSED={0} FAILED={1}", Assert.Passed, Assert.Failed));
                return Assert.Failed == 0 ? 0 : 1;
            }
            if (args != null && args.Length >= 2 && args[0] == "--export-phase977-hotfix")
            {
                Phase977VisualExporter.ExportHotfixPreviews(args[1]);
                return 0;
            }
            if (args != null && args.Length >= 2 && args[0] == "--export-phase977-visuals")
            {
                Phase977VisualExporter.ExportAll(args[1]);
                return 0;
            }
            if (args != null && args.Length == 1 && args[0] == "--phase977-benchmark")
            {
                Phase977Tests.RunPerformanceBenchmark();
                return Assert.Failed == 0 ? 0 : 1;
            }
            if (args != null && args.Length == 1 && args[0] == "--phase977-only")
            {
                Console.WriteLine("\n[U] Phase 9.7.7 Code Flow Cinematic Experience Suite");
                Phase977Tests.RunAll();
                Console.WriteLine("\n=== SUMMARY ===");
                Console.WriteLine(string.Format("PASSED={0} FAILED={1}", Assert.Passed, Assert.Failed));
                return Assert.Failed == 0 ? 0 : 1;
            }
            if (args != null && args.Length >= 2 && args[0] == "--export-phase98-visuals")
            {
                Phase98VisualExporter.ExportAll(args[1]);
                return 0;
            }
            if (args != null && args.Length == 1 && args[0] == "--phase98-only")
            {
                Console.WriteLine("\n[V] Phase 9.8 Premium Product Experience & Code Flow Fixes Suite");
                Phase98Tests.RunAll();
                Console.WriteLine("\n=== SUMMARY ===");
                Console.WriteLine(string.Format("PASSED={0} FAILED={1}", Assert.Passed, Assert.Failed));
                return Assert.Failed == 0 ? 0 : 1;
            }
            if (args != null && args.Length >= 2 && args[0] == "--export-phase981-visuals")
            {
                Phase981VisualExporter.ExportAll(args[1]);
                return 0;
            }
            if (args != null && args.Length == 1 && args[0] == "--phase981-only")
            {
                Console.WriteLine("\n[W] Phase 9.8.1 UI Refinement, Quick Control 2.0 & Reliability Suite");
                Phase981Tests.RunAll();
                Console.WriteLine("\n=== SUMMARY ===");
                Console.WriteLine(string.Format("PASSED={0} FAILED={1}", Assert.Passed, Assert.Failed));
                return Assert.Failed == 0 ? 0 : 1;
            }
            if (args != null && args.Length >= 2 && args[0] == "--export-phase982-visuals")
            {
                Phase982VisualExporter.ExportAll(args[1]);
                return 0;
            }
            if (args != null && args.Length == 1 && args[0] == "--phase982-only")
            {
                Console.WriteLine("\n[X] Phase 9.8.2 Lyrics Intelligence, Vocal Synchronization & Reliability Suite");
                Phase982Tests.RunAll();
                Console.WriteLine("\n=== SUMMARY ===");
                Console.WriteLine(string.Format("PASSED={0} FAILED={1}", Assert.Passed, Assert.Failed));
                return Assert.Failed == 0 ? 0 : 1;
            }
            if (args != null && args.Length >= 2 && args[0] == "--export-phase983-visuals")
            {
                Phase983VisualExporter.ExportAll(args[1]);
                return 0;
            }
            if (args != null && args.Length == 1 && args[0] == "--phase983-only")
            {
                Console.WriteLine("\n[Y] Phase 9.8.3 Spotify Stability, Source-Word Timing & Reliability Suite");
                Phase983Tests.RunAll();
                Console.WriteLine("\n=== SUMMARY ===");
                Console.WriteLine(string.Format("PASSED={0} FAILED={1}", Assert.Passed, Assert.Failed));
                return Assert.Failed == 0 ? 0 : 1;
            }
            if (args != null && args.Length >= 2 && args[0] == "--export-phase985-visuals")
            {
                Phase985VisualExporter.ExportAll(args[1]);
                return 0;
            }
            if (args != null && args.Length == 1 && args[0] == "--phase985-only")
            {
                Console.WriteLine("\n[Z] Phase 9.8.5 Precision Sync, Cinematic Code Flow & Premium UI Suite");
                Phase985Tests.RunAll();
                Console.WriteLine("\n=== SUMMARY ===");
                Console.WriteLine(string.Format("PASSED={0} FAILED={1}", Assert.Passed, Assert.Failed));
                return Assert.Failed == 0 ? 0 : 1;
            }
            if (args != null && args.Length >= 2 && args[0] == "--export-phase9851-visuals")
            {
                Phase9851VisualExporter.ExportAll(args[1]);
                return 0;
            }
            if (args != null && args.Length == 1 && args[0] == "--phase9851-only")
            {
                Console.WriteLine("\n[AA] Phase 9.8.5.1 Runtime Integration, Sync Accuracy & Visibility Suite");
                Phase9851Tests.RunAll();
                Console.WriteLine("\n=== SUMMARY ===");
                Console.WriteLine(string.Format("PASSED={0} FAILED={1}", Assert.Passed, Assert.Failed));
                return Assert.Failed == 0 ? 0 : 1;
            }
            if (args != null && args.Length >= 2 && args[0] == "--export-phase99-visuals")
            {
                Phase99VisualExporter.ExportAll(args[1]);
                return 0;
            }
            if (args != null && args.Length == 1 && args[0] == "--phase99-only")
            {
                Console.WriteLine("\n[AB] Phase 9.9 Premium Experience, Responsive Layout & P0 Fixes Suite");
                Phase99Tests.RunAll();
                Console.WriteLine("\n=== SUMMARY ===");
                Console.WriteLine(string.Format("PASSED={0} FAILED={1}", Assert.Passed, Assert.Failed));
                return Assert.Failed == 0 ? 0 : 1;
            }
            if (args != null && args.Length >= 2 && args[0] == "--export-phase995-visuals")
            {
                Phase995VisualExporter.ExportAll(args[1]);
                return 0;
            }
            if (args != null && args.Length == 1 && args[0] == "--phase995-only")
            {
                Console.WriteLine("\n[AC] Phase 9.9.5 Quick Controls Drawer, Reliability & Visual Excellence Suite");
                Phase995Tests.RunAll();
                Console.WriteLine("\n=== SUMMARY ===");
                Console.WriteLine(string.Format("PASSED={0} FAILED={1}", Assert.Passed, Assert.Failed));
                return Assert.Failed == 0 ? 0 : 1;
            }
            if (args != null && args.Length >= 2 && args[0] == "--export-phase996-visuals")
            {
                Phase996VisualExporter.ExportAll(args[1]);
                return 0;
            }
            if (args != null && args.Length == 1 && args[0] == "--phase996-only")
            {
                Console.WriteLine("\n[AD] Phase 9.9.6 Release Candidate Stabilization, 3-Tab Quick Controls & Multi-Role Suite");
                Phase996Tests.RunAll();
                Console.WriteLine("\n=== SUMMARY ===");
                Console.WriteLine(string.Format("PASSED={0} FAILED={1}", Assert.Passed, Assert.Failed));
                return Assert.Failed == 0 ? 0 : 1;
            }
            if (args != null && args.Length >= 2 && args[0] == "--export-phase997-visuals")
            {
                Phase997VisualExporter.ExportAll(args[1]);
                return 0;
            }
            if (args != null && args.Length == 1 && args[0] == "--phase997-only")
            {
                Console.WriteLine("\n[AE] Phase 9.9.7 Final Release Blockers, 4-Tab Tray, Live Effects & O(1) Revision Suite");
                Phase997Tests.RunAll();
                Console.WriteLine("\n=== SUMMARY ===");
                Console.WriteLine(string.Format("PASSED={0} FAILED={1}", Assert.Passed, Assert.Failed));
                return Assert.Failed == 0 ? 0 : 1;
            }
            if (args != null && args.Length >= 2 && args[0] == "--export-phase100beta-visuals")
            {
                Phase100BetaVisualExporter.ExportAll(args[1]);
                return 0;
            }
            if (args != null && args.Length == 1 && args[0] == "--phase100beta-only")
            {
                Console.WriteLine("\n[AF] Phase 10.0 Beta Performance, Calibration, Revision, Tray, Quick Controls & Rollback Suite");
                Phase100BetaTests.RunAll();
                Console.WriteLine("\n=== SUMMARY ===");
                Console.WriteLine(string.Format("PASSED={0} FAILED={1}", Assert.Passed, Assert.Failed));
                return Assert.Failed == 0 ? 0 : 1;
            }
            if (args != null && args.Length >= 2 && args[0] == "--export-phase100beta2-visuals")
            {
                Phase100Beta2VisualExporter.ExportAll(args[1]);
                return 0;
            }
            if (args != null && args.Length == 1 && args[0] == "--phase100beta2-only")
            {
                Console.WriteLine("\n[AG] Phase 10.0 Beta 2 P0 Fixes: Per-Track Tray Offset, 16-64 Font, Canonical Monitor Roles & Zero-Temp Legacy Isolation");
                Phase100Beta2Tests.RunAll();
                Console.WriteLine("\n=== SUMMARY ===");
                Console.WriteLine(string.Format("PASSED={0} FAILED={1}", Assert.Passed, Assert.Failed));
                return Assert.Failed == 0 ? 0 : 1;
            }
            if (args != null && args.Length >= 2 && args[0] == "--export-phase100beta2hotfix-visuals")
            {
                Phase100Beta2HotfixVisualExporter.ExportAll(args[1]);
                return 0;
            }
            if (args != null && args.Length == 1 && args[0] == "--phase100beta2hotfix-only")
            {
                Console.WriteLine("\n[AH] Phase 10.0 Beta 2 Final Hotfix: Fingerprint Guard, Panorama Roles, Disk Failure Warning & Data-Driven Reports");
                Phase100Beta2HotfixTests.RunAll();
                Console.WriteLine("\n=== SUMMARY ===");
                Console.WriteLine(string.Format("PASSED={0} FAILED={1}", Assert.Passed, Assert.Failed));
                return Assert.Failed == 0 ? 0 : 1;
            }
            if (args != null && args.Length >= 2 && args[0] == "--export-phase100rc1-visuals")
            {
                Phase100RC1VisualExporter.ExportAll(args[1]);
                return 0;
            }
            if (args != null && args.Length == 1 && args[0] == "--phase100rc1-only")
            {
                Console.WriteLine("\n[AI] Phase 10.0 RC1: Unified Calibration Guard, Role Mode Isolation, Shared Timeline & Long-Run Stability");
                Phase100RC1Tests.RunAll();
                Console.WriteLine("\n=== SUMMARY ===");
                Console.WriteLine(string.Format("PASSED={0} FAILED={1}", Assert.Passed, Assert.Failed));
                return Assert.Failed == 0 ? 0 : 1;
            }
            if (args != null && args.Length >= 2 && args[0] == "--export-phase100rc2-visuals")
            {
                Phase100RC2VisualExporter.ExportAll(args[1]);
                return 0;
            }
            if (args != null && args.Length == 1 && args[0] == "--phase100rc2-only")
            {
                Console.WriteLine("\n[AJ] Phase 10.0 RC2: All 19 Styles Timing, CodeFlow Char Sync, Auto Role UI, Ambient/Rim Opt & 100-Artwork Stress");
                Phase100RC2Tests.RunAll();
                Console.WriteLine("\n=== SUMMARY ===");
                Console.WriteLine(string.Format("PASSED={0} FAILED={1}", Assert.Passed, Assert.Failed));
                return Assert.Failed == 0 ? 0 : 1;
            }
            if (args != null && args.Length == 1 && args[0] == "--phase96-benchmark")
            {
                Phase96Tests.RunPerformanceBenchmark();
                return Assert.Failed == 0 ? 0 : 1;
            }
            if (args != null && args.Length == 1 && args[0] == "--phase96-motion")
            {
                Phase96Tests.RunMotionTests();
                return Assert.Failed == 0 ? 0 : 1;
            }

            Console.WriteLine("=== AHENK PHASE 3 TEST SUITE ===");

            Console.WriteLine("\n[A] Lyrics Tests");
            LyricsTests.RunAll();

            Console.WriteLine("\n[B] PlaybackClock Tests");
            PlaybackClockTests.RunAll();

            Console.WriteLine("\n[C] Audio FFT, BPM & Loopback Tests");
            AudioTests.RunAll();

            Console.WriteLine("\n[D] Lighting, Spatial & Beat Choreography Tests");
            LightingTests.RunAll();

            Console.WriteLine("\n[E] CoverPalette, ColorScience & Presets Tests");
            PaletteAndPresetTests.RunAll();

            Console.WriteLine("\n[F] Rendering, DPI, Aspect Ratio & Determinism Tests");
            RenderingTests.RunAll();

            Console.WriteLine("\n[G] Lifecycle & Multi-Monitor Integration Tests");
            LifecycleTests.RunAll();

            Console.WriteLine("\n[H] Phase 3.5 Premium Lighting, UI, Audio Demand & Quality Tests");
            Phase35Tests.RunAll();

            Console.WriteLine("\n[I] Phase 4 Premium Lyrics Engine, Timing, Typography, 12 Styles & Performance Tests");
            Phase4Tests.RunAll();

            Console.WriteLine("\n[J] Phase 4.5 Precision Timing, Dynamic Layout, Collision Matrix & Realistic Scenarios");
            Phase45Tests.RunAll();

            Console.WriteLine("\n[K] Phase 4.5.1 Seek Propagation, Cover Lifecycle, Real DPI, Crossfade, Echo & PCM->FFT Regression");
            Phase451Tests.RunAll();

            Console.WriteLine("\n[L] Phase 5 Spotify Lyrics, Crossfade Loop, Design System, Scenes & AHENK Panorama");
            Phase5Tests.RunAll();

            Console.WriteLine("\n[M] Phase 7 UI Declutter, 7 Cinematic Effects, 12-Renderer Parity & Display Profiles");
            Phase7Tests.RunAll();

            Console.WriteLine("\n[N] Phase 7.5 Audio Lifecycle, Real Lyrics Diagnostics, 19-Mode Controls, Status & Contrast");
            Phase75Tests.RunAll();

            Console.WriteLine("\n[O] Phase 7.5.1 Engineering Stabilization, Real-Time Validation & Production Quality");
            Phase751Tests.RunAll();

            Console.WriteLine("\n[P] Phase 8 Premium Experience, Cinematic Motion & Panoramic Intelligence");
            Phase8Tests.RunAll();
            Light95Tests.RunAll();

            Console.WriteLine("\n[Q] Phase 9.6 Cinematic Lyrics, Story Engine, Choreography, Direction & Ambient 2.0");
            Phase96Tests.RunAll();

            Console.WriteLine("\n[R] Phase 9.6.1 Hardening, Real Cross-Display Choreography & Story Engine");
            Phase961Tests.RunAll();

            Console.WriteLine("\n[S] Phase 9.7 Spotify Intelligence, Vocal Synchronization & Real-Time Lyrics Engine");
            Phase97Tests.RunAll();

            Console.WriteLine("\n[T] Phase 9.7.5 Code Flow Studio & Closure Suite");
            Phase975Tests.RunAll();

            Console.WriteLine("\n[U] Phase 9.7.7 Code Flow Cinematic Experience Suite");
            Phase977Tests.RunAll();

            Console.WriteLine("\n[V] Phase 9.8 Premium Product Experience & Code Flow Fixes Suite");
            Phase98Tests.RunAll();

            Console.WriteLine("\n[W] Phase 9.8.1 UI Refinement, Quick Control 2.0 & Reliability Suite");
            Phase981Tests.RunAll();

            Console.WriteLine("\n[X] Phase 9.8.2 Lyrics Intelligence, Vocal Synchronization & Reliability Suite");
            Phase982Tests.RunAll();

            Console.WriteLine("\n[Y] Phase 9.8.3 Spotify Stability, Source-Word Timing & Reliability Suite");
            Phase983Tests.RunAll();

            Console.WriteLine("\n[Z] Phase 9.8.5 Precision Sync, Cinematic Code Flow & Premium UI Suite");
            Phase985Tests.RunAll();

            Console.WriteLine("\n[AA] Phase 9.8.5.1 Runtime Integration, Sync Accuracy & Visibility Suite");
            Phase9851Tests.RunAll();

            Console.WriteLine("\n[AB] Phase 9.9 Premium Experience, Responsive Layout & P0 Fixes Suite");
            Phase99Tests.RunAll();

            Console.WriteLine("\n[AC] Phase 9.9.5 Quick Controls Drawer, Reliability & Visual Excellence Suite");
            Phase995Tests.RunAll();

            Console.WriteLine("\n[AD] Phase 9.9.6 Release Candidate Stabilization, 3-Tab Quick Controls & Multi-Role Suite");
            Phase996Tests.RunAll();

            Console.WriteLine("\n[AE] Phase 9.9.7 Final Release Blockers, 4-Tab Tray, Live Effects & O(1) Revision Suite");
            Phase997Tests.RunAll();

            Console.WriteLine("\n[AF] Phase 10.0 Beta Performance, Calibration, Revision, Tray, Quick Controls & Rollback Suite");
            Phase100BetaTests.RunAll();

            Console.WriteLine("\n[AG] Phase 10.0 Beta 2 P0 Fixes: Per-Track Tray Offset, 16-64 Font, Canonical Monitor Roles & Zero-Temp Legacy Isolation");
            Phase100Beta2Tests.RunAll();

            Console.WriteLine("\n[AH] Phase 10.0 Beta 2 Final Hotfix: Fingerprint Guard, Panorama Roles, Disk Failure Warning & Data-Driven Reports");
            Phase100Beta2HotfixTests.RunAll();

            Console.WriteLine("\n[AI] Phase 10.0 RC1: Unified Calibration Guard, Role Mode Isolation, Shared Timeline & Long-Run Stability");
            Phase100RC1Tests.RunAll();

            Console.WriteLine("\n[AJ] Phase 10.0 RC2: All 19 Styles Timing, CodeFlow Char Sync, Auto Role UI, Ambient/Rim Opt & 100-Artwork Stress");
            Phase100RC2Tests.RunAll();

            Console.WriteLine("\n=== SUMMARY ===");
            Console.WriteLine(string.Format("PASSED={0} FAILED={1}", Assert.Passed, Assert.Failed));
            return Assert.Failed == 0 ? 0 : 1;
        }
    }
}
