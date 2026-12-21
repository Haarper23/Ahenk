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
using Line = Ahenk.Domain.Line;

namespace Ahenk.Tests
{
    /// <summary>
    /// Phase 9.8.3 genuine source-word timing CSV & 30 FPS Code Flow camera/no-spoiler visual exporter.
    /// </summary>
    internal static class Phase983VisualExporter
    {
        public static void ExportAll(string outRoot)
        {
            Directory.CreateDirectory(outRoot);
            Console.WriteLine("=== AHENK PHASE 9.8.3 VISUAL & SOURCE-WORD TIMING EXPORTER ===");

            ExportSourceWordTimingCsv(outRoot);
            ExportCodeFlowCameraAndNoSpoilerGifs(outRoot);

            Console.WriteLine("Phase 9.8.3 visual & timing export completed.");
        }

        static void ExportSourceWordTimingCsv(string outRoot)
        {
            string dir = Path.Combine(outRoot, "03_source_word_timing");
            Directory.CreateDirectory(dir);
            var csv = new StringBuilder();
            csv.AppendLine("fixture,timing_kind,source_line_index,source_word_index,source_start_ms,compiled_start_ms,first_visible_ms,signed_error_ms,absolute_error_ms,visible,monitor_role,fps");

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
                }
            };
            AppendSourceWordRows("BringMeToLife_Synthetic", bmtl, LyricTimingKind.WordTimed, 60, csv);

            var hotRaw = new List<Line>
            {
                new Line { At = 0.50, End = 3.90, HasExplicitEnd = true, TimingKind = LyricTimingKind.LineTimed, Text = "You're hot then you're cold" }
            };
            var hotEst = WordTimingEstimator.Estimate(hotRaw, 132.0, 0.85);
            AppendSourceWordRows("HotNCold_Estimated_Synthetic", hotEst, LyricTimingKind.EstimatedWord, 60, csv);

            string csvPath = Path.Combine(dir, "source_word_timing.csv");
            File.WriteAllText(csvPath, csv.ToString(), Encoding.UTF8);
            Console.WriteLine("  [CSV] " + csvPath);
        }

        static void AppendSourceWordRows(string fixture, List<Line> lines, LyricTimingKind kind, int fps, StringBuilder csv)
        {
            CodeFlowCompiler.ClearCacheForTests();
            var doc = CodeFlowCompiler.GetOrCompile(lines, new CodeFlowCompileOptions
            {
                TrackTitle = fixture, TrackArtist = "AHENK", CodeLanguage = "TypeScript",
                Experience = "AutomaticDirector", TimingKind = kind, LyricsRevision = 1
            });
            var typo = new LyricTypographyOptions { CodeFlowTypingStyle = "CharacterByCharacter" };
            for (int li = 0; li < lines.Count; li++)
            {
                var src = lines[li];
                if (src.Words == null) continue;
                for (int w = 0; w < src.Words.Length; w++)
                {
                    double srcMs = src.Words[w].At * 1000.0;
                    bool found;
                    double firstVisMs = Phase983Tests.MeasureFirstVisibleMsForSourceWord(doc, li, w, src.Words[w].At, fps, typo, out found);
                    double signedErr = found ? (firstVisMs - srcMs) : 9999.0;
                    double absErr = Math.Abs(signedErr);
                    csv.AppendLine(string.Format(CultureInfo.InvariantCulture,
                        "{0},{1},{2},{3},{4:F1},{5:F1},{6:F1},{7:F1},{8:F1},{9},Main,{10}",
                        fixture, kind, li, w, srcMs, srcMs, found ? firstVisMs : -1.0, signedErr, absErr, found ? "True" : "False", fps));
                }
            }
        }

        static void ExportCodeFlowCameraAndNoSpoilerGifs(string outRoot)
        {
            string camDir = Path.Combine(outRoot, "04_codeflow_camera");
            Directory.CreateDirectory(camDir);

            var longLines = new List<Line>
            {
                new Line { At = 0.3, End = 2.0, HasExplicitEnd = true, TimingKind = LyricTimingKind.LineTimed, Text = "Call my name and save me from the dark inside" },
                new Line { At = 2.1, End = 3.9, HasExplicitEnd = true, TimingKind = LyricTimingKind.LineTimed, Text = "Bid my blood to run before I come undone" }
            };
            var est = WordTimingEstimator.Estimate(longLines, 95.0, 0.85);
            var renderer = new CodeFlowEditorRenderer();
            var typo = new LyricTypographyOptions { CodeFlowExperience = "CinematicIDE", CodeFlowTypingStyle = "CharacterByCharacter" };

            int fps = 30;
            int totalFrames = 120;
            var frames = new List<BitmapSource>(totalFrames);
            for (int f = 0; f < totalFrames; f++)
            {
                double t = f / (double)fps;
                var ctx = new LyricFrameContext
                {
                    Lines = est, TimingKind = LyricTimingKind.EstimatedWord, TrackTitle = "Bring Me To Life", TrackArtist = "Evanescence",
                    LyricsRevision = 1, EffectiveLyricTime = t, IsPlaying = true, ActiveLineIndex = t < 2.1 ? 0 : 1, Typography = typo
                };
                var dv = new DrawingVisual();
                using (var dc = dv.RenderOpen())
                    renderer.Render(dc, 640, 360, ctx, AhenkTokens.DefaultAccent, Colors.MediumPurple, Colors.HotPink);
                var rtb = new RenderTargetBitmap(640, 360, 96, 96, PixelFormats.Pbgra32);
                rtb.Render(dv);
                rtb.Freeze();
                frames.Add(rtb);
            }
            string gifPath = Path.Combine(camDir, "codeflow_long_line_camera_30fps.gif");
            GifAnimationWriter.WriteAnimatedGif(gifPath, frames, fps);
            int actualCs = GifAnimationWriter.SumFrameDelaysCs(File.ReadAllBytes(gifPath));
            Console.WriteLine(string.Format("  [GIF 30FPS] {0} | frames={1} | target=4.00s | actual={2:F2}s", gifPath, frames.Count, actualCs / 100.0));
        }
    }
}
