using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Ahenk.Domain;
using Ahenk.Services.Lyrics;
using Ahenk.UI.LyricsEngine;
using Ahenk.UI.LyricsEngine.CodeFlow;
using Ahenk.UI.Theme;
using Ahenk.UI.Windows;
using Line = Ahenk.Domain.Line;

namespace Ahenk.Tests
{
    /// <summary>
    /// Phase 9.8.5 genuine common-timeline CSV & 30 FPS Code Flow / Lyrics Studio visual exporter.
    /// </summary>
    internal static class Phase985VisualExporter
    {
        public static void ExportAll(string outRoot)
        {
            Directory.CreateDirectory(outRoot);
            Console.WriteLine("=== AHENK PHASE 9.8.5 VISUAL & TIMING EXPORTER ===");

            ExportCommonTimelineCsv(outRoot);
            ExportCodeFlowMotionGifs(outRoot);
            ExportStickyLyricsStudioPng(outRoot);

            Console.WriteLine("Phase 9.8.5 visual & timing export completed.");
        }

        static void ExportCommonTimelineCsv(string outRoot)
        {
            string dir = Path.Combine(outRoot, "03_word_sync");
            Directory.CreateDirectory(dir);
            var csv = new StringBuilder();
            csv.AppendLine("fixture,timing_kind,source_line_index,source_word_index,source_start_ms,compiled_start_ms,main_first_visible_ms,companion_first_visible_ms,signed_error_ms,absolute_error_ms,visible_main,visible_companion,fps");

            var bmtl = new List<Line>
            {
                new Line
                {
                    At = 1.000, End = 2.600, HasExplicitEnd = true, TimingKind = LyricTimingKind.WordTimed,
                    Text = "Wake me up inside",
                    Words = new[]
                    {
                        new Word { At = 1.000, End = 1.350, HasExplicitEnd = true, Text = "Wake" },
                        new Word { At = 1.380, End = 1.680, HasExplicitEnd = true, Text = "me" },
                        new Word { At = 1.700, End = 2.000, HasExplicitEnd = true, Text = "up" },
                        new Word { At = 2.050, End = 2.600, HasExplicitEnd = true, Text = "inside" }
                    }
                },
                new Line
                {
                    At = 2.800, End = 4.200, HasExplicitEnd = true, TimingKind = LyricTimingKind.WordTimed,
                    Text = "Save me from the dark",
                    Words = new[]
                    {
                        new Word { At = 2.800, End = 3.100, HasExplicitEnd = true, Text = "Save" },
                        new Word { At = 3.120, End = 3.380, HasExplicitEnd = true, Text = "me" },
                        new Word { At = 3.400, End = 3.650, HasExplicitEnd = true, Text = "from" },
                        new Word { At = 3.680, End = 3.900, HasExplicitEnd = true, Text = "the" },
                        new Word { At = 3.920, End = 4.200, HasExplicitEnd = true, Text = "dark" }
                    }
                }
            };
            AppendCsv("BringMeToLife_WordTimed", bmtl, LyricTimingKind.WordTimed, 60, csv);
            AppendCsv("BringMeToLife_WordTimed", bmtl, LyricTimingKind.WordTimed, 120, csv);

            var hotRaw = new List<Line>
            {
                new Line { At = 0.50, End = 3.90, HasExplicitEnd = true, TimingKind = LyricTimingKind.LineTimed, Text = "You're hot then you're cold" },
                new Line { At = 4.00, End = 6.20, HasExplicitEnd = true, TimingKind = LyricTimingKind.LineTimed, Text = "You're yes then you're no" }
            };
            var hotEst = WordTimingEstimator.Estimate(hotRaw, 132.0, 0.85);
            AppendCsv("HotNCold_Estimated", hotEst, LyricTimingKind.EstimatedWord, 60, csv);

            var rapRaw = new List<Line>
            {
                new Line { At = 0.40, End = 2.20, HasExplicitEnd = true, TimingKind = LyricTimingKind.LineTimed, Text = "All eyez on me live the life of a boss" }
            };
            var rapEst = WordTimingEstimator.Estimate(rapRaw, 94.0, 0.85);
            AppendCsv("AllEyezOnMe_Estimated", rapEst, LyricTimingKind.EstimatedWord, 60, csv);

            string csvPath = Path.Combine(dir, "phase985_word_sync.csv");
            File.WriteAllText(csvPath, csv.ToString(), Encoding.UTF8);
            Console.WriteLine("  [CSV] " + csvPath);
        }

        static void AppendCsv(string fixture, List<Line> lines, LyricTimingKind kind, int fps, StringBuilder csv)
        {
            CodeFlowCompiler.ClearCacheForTests();
            var doc = CodeFlowCompiler.GetOrCompile(lines, new CodeFlowCompileOptions
            {
                TrackTitle = fixture, TrackArtist = "AHENK", CodeLanguage = "TypeScript",
                Experience = "AutomaticDirector", TimingKind = kind, LyricsRevision = 1
            });
            var typo = new LyricTypographyOptions { CodeFlowTypingStyle = "CharacterByCharacter" };
            var rows = Phase985Tests.MeasureCommonTimeline(doc, lines, fps, typo);
            for (int i = 0; i < rows.Count; i++)
            {
                var r = rows[i];
                double signedErr = r.VisibleInMain ? (r.MainFirstVisibleMs - r.SourceStartMs) : 9999.0;
                csv.AppendLine(string.Format(CultureInfo.InvariantCulture,
                    "{0},{1},{2},{3},{4:F1},{5:F1},{6:F1},{7:F1},{8:F1},{9:F1},{10},{11},{12}",
                    fixture, kind, r.SourceLineIndex, r.SourceWordIndex, r.SourceStartMs,
                    r.FoundInCompiled ? r.CompiledStartMs : -1.0,
                    r.VisibleInMain ? r.MainFirstVisibleMs : -1.0,
                    r.VisibleInCompanion ? r.CompanionFirstVisibleMs : -1.0,
                    signedErr, Math.Abs(signedErr), r.VisibleInMain, r.VisibleInCompanion, fps));
            }
        }

        static void ExportCodeFlowMotionGifs(string outRoot)
        {
            var longLines = WordTimingEstimator.Estimate(new List<Line>
            {
                new Line { At = 0.3, End = 2.0, HasExplicitEnd = true, TimingKind = LyricTimingKind.LineTimed, Text = "Call my name and save me from the dark inside" },
                new Line { At = 2.1, End = 3.9, HasExplicitEnd = true, TimingKind = LyricTimingKind.LineTimed, Text = "Bid my blood to run before I come undone" }
            }, 95.0, 0.85);
            RenderCodeFlowGif(longLines, LyricTimingKind.EstimatedWord, "Bring Me To Life", "Evanescence", "CinematicIDE",
                Path.Combine(outRoot, "04_codeflow_camera", "codeflow_long_line_30fps.gif"), 4.0, 960, 540);

            var rapLines = WordTimingEstimator.Estimate(new List<Line>
            {
                new Line { At = 0.3, End = 1.9, HasExplicitEnd = true, TimingKind = LyricTimingKind.LineTimed, Text = "Fast cadence every syllable hitting right on time" },
                new Line { At = 2.0, End = 3.8, HasExplicitEnd = true, TimingKind = LyricTimingKind.LineTimed, Text = "No lag in the flow when the tempo climbs" }
            }, 128.0, 0.85);
            RenderCodeFlowGif(rapLines, LyricTimingKind.EstimatedWord, "ISIS", "Joyner Lucas feat. Logic", "AutomaticDirector",
                Path.Combine(outRoot, "05_codeflow_typing", "codeflow_fast_rap_30fps.gif"), 4.0, 960, 540);

            // Seek recovery GIF (plays 0..1.8s, seeks forward to 3.0s, seeks back to 0.6s)
            RenderSeekRecoveryGif(longLines, Path.Combine(outRoot, "05_codeflow_typing", "codeflow_seek_recovery_30fps.gif"));
        }

        static void RenderCodeFlowGif(List<Line> lines, LyricTimingKind kind, string title, string artist, string exp, string path, double durSec, int w, int h)
        {
            var renderer = new CodeFlowEditorRenderer();
            var typo = new LyricTypographyOptions { CodeFlowExperience = exp, CodeFlowTypingStyle = "CharacterByCharacter" };
            int fps = 30;
            int count = (int)Math.Round(durSec * fps);
            var frames = new List<BitmapSource>(count);
            for (int f = 0; f < count; f++)
            {
                double t = f / (double)fps;
                int act = 0;
                for (int i = 0; i < lines.Count; i++) if (lines[i].At <= t) act = i;
                var ctx = new LyricFrameContext
                {
                    Lines = lines, TimingKind = kind, TrackTitle = title, TrackArtist = artist, LyricsRevision = 1,
                    EffectiveLyricTime = t, IsPlaying = true, ActiveLineIndex = act, Typography = typo
                };
                var dv = new DrawingVisual();
                using (var dc = dv.RenderOpen())
                    renderer.Render(dc, w, h, ctx, AhenkTokens.DefaultAccent, Colors.MediumPurple, Colors.HotPink);
                var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
                rtb.Render(dv);
                rtb.Freeze();
                frames.Add(rtb);
            }
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            GifAnimationWriter.WriteAnimatedGif(path, frames, fps);
            int actualCs = GifAnimationWriter.SumFrameDelaysCs(File.ReadAllBytes(path));
            Console.WriteLine(string.Format("  [GIF 30FPS] {0} | frames={1} | target={2:F2}s | actual={3:F2}s", path, frames.Count, durSec, actualCs / 100.0));
        }

        static void RenderSeekRecoveryGif(List<Line> lines, string path)
        {
            var renderer = new CodeFlowEditorRenderer();
            var typo = new LyricTypographyOptions { CodeFlowExperience = "AutomaticDirector", CodeFlowTypingStyle = "CharacterByCharacter" };
            int fps = 30;
            var frames = new List<BitmapSource>(120);
            for (int f = 0; f < 120; f++)
            {
                bool seeking = (f == 45 || f == 85);
                double t = f < 45 ? (0.3 + f / 30.0) : (f < 85 ? (2.3 + (f - 45) / 30.0) : (0.6 + (f - 85) / 30.0));
                int act = t < 2.1 ? 0 : 1;
                var ctx = new LyricFrameContext
                {
                    Lines = lines, TimingKind = LyricTimingKind.EstimatedWord, TrackTitle = "Seek Recovery", TrackArtist = "AHENK",
                    LyricsRevision = 1, EffectiveLyricTime = t, IsPlaying = true, IsSeeking = seeking, ActiveLineIndex = act, Typography = typo
                };
                var dv = new DrawingVisual();
                using (var dc = dv.RenderOpen())
                    renderer.Render(dc, 960, 540, ctx, AhenkTokens.DefaultAccent, Colors.MediumPurple, Colors.HotPink);
                var rtb = new RenderTargetBitmap(960, 540, 96, 96, PixelFormats.Pbgra32);
                rtb.Render(dv);
                rtb.Freeze();
                frames.Add(rtb);
            }
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            GifAnimationWriter.WriteAnimatedGif(path, frames, fps);
            int actualCs = GifAnimationWriter.SumFrameDelaysCs(File.ReadAllBytes(path));
            Console.WriteLine(string.Format("  [GIF 30FPS] {0} | frames={1} | target=4.00s | actual={2:F2}s", path, frames.Count, actualCs / 100.0));
        }

        static void ExportStickyLyricsStudioPng(string outRoot)
        {
            string dir = Path.Combine(outRoot, "08_lyrics_studio");
            Directory.CreateDirectory(dir);
            var settings = new LightSettings { LyricStyle = "CodeFlow", Mode = "Aurora" };
            var studio = new StudioWindow(settings) { ShowActivated = false, WindowStartupLocation = WindowStartupLocation.Manual, Left = -32000, Top = -32000, Width = 1440, Height = 900 };
            studio.Show();
            studio.SelectNavPageForVisualTest(2);
            studio.UpdateLayout();
            var frame = new System.Windows.Threading.DispatcherFrame();
            System.Windows.Threading.Dispatcher.CurrentDispatcher.BeginInvoke(
                System.Windows.Threading.DispatcherPriority.Background,
                new System.Windows.Threading.DispatcherOperationCallback(delegate(object f) { ((System.Windows.Threading.DispatcherFrame)f).Continue = false; return null; }), frame);
            System.Windows.Threading.Dispatcher.PushFrame(frame);

            var el = studio.Content as FrameworkElement;
            if (el != null)
            {
                var rtb = new RenderTargetBitmap(1440, 900, 96, 96, PixelFormats.Pbgra32);
                rtb.Render(el);
                string png = Path.Combine(dir, "lyrics_studio_sticky_preview.png");
                var enc = new PngBitmapEncoder();
                enc.Frames.Add(BitmapFrame.Create(rtb));
                using (var fs = File.Create(png)) enc.Save(fs);
                Console.WriteLine("  [PNG] " + png);
            }
            studio.ForceClose();
        }
    }
}
