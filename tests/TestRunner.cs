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

            Console.WriteLine("\n=== SUMMARY ===");
            Console.WriteLine(string.Format("PASSED={0} FAILED={1}", Assert.Passed, Assert.Failed));
            return Assert.Failed == 0 ? 0 : 1;
        }
    }
}
