using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Ahenk.Domain;
using Ahenk.Services.Audio;
using Ahenk.Services.Lyrics;
using Ahenk.UI.LyricsEngine;

namespace Ahenk.Tests
{
    // Captures authentic unmodified 0.9.7.6 production Code Flow renderer output
    // BEFORE Phase 9.7.7 source edits so 29_real_before_after uses the real previous renderer.
    internal static class Phase976BaselineCapture
    {
        public static readonly string BaselineLrc =
            "[00:00.60]<00:00.60>I<00:00.90> <00:01.00>remember<00:01.85> <00:01.95>you<00:02.60>\n" +
            "[00:02.85]<00:02.85>I<00:03.10> <00:03.20>wait<00:03.65> <00:03.75>for<00:04.00> <00:04.10>you<00:04.70>\n" +
            "[00:04.95]<00:04.95>Seni<00:05.45> <00:05.55>arıyorum<00:06.45>\n" +
            "[00:06.70]<00:06.70>Kalbim<00:07.15> <00:07.25>seni<00:07.65> <00:07.75>bekliyor<00:08.50>\n" +
            "[00:08.75]<00:08.75>Yine<00:09.10> <00:09.20>yine<00:09.55> <00:09.65>yine<00:10.10>";

        public static void Capture(string outDir)
        {
            Directory.CreateDirectory(outDir);
            string autoFramesDir = Path.Combine(outDir, "auto_frames");
            string cineFramesDir = Path.Combine(outDir, "cine_frames");
            Directory.CreateDirectory(autoFramesDir);
            Directory.CreateDirectory(cineFramesDir);

            var lines = LrcParser.Parse(BaselineLrc);
            var cover = MakeBaselineCover();

            CaptureSequence(
                outDir,
                autoFramesDir,
                "baseline976_auto",
                lines,
                cover,
                new LightSettings
                {
                    LyricStyle = "CodeFlow",
                    CodeFlowExperience = "AutomaticDirector",
                    CodeFlowTheme = "Midnight",
                    CodeFlowShowOriginalLyrics = true
                },
                0.8,
                8.0,
                30.0);

            CaptureSequence(
                outDir,
                cineFramesDir,
                "baseline976_cine",
                lines,
                cover,
                new LightSettings
                {
                    LyricStyle = "CodeFlow",
                    CodeFlowExperience = "CinematicIDE",
                    CodeFlowTheme = "Midnight",
                    CodeFlowShowOriginalLyrics = true
                },
                0.8,
                8.0,
                30.0);

            Console.WriteLine("BASELINE_976_CAPTURED|" + outDir);
        }

        static void CaptureSequence(
            string rootDir,
            string framesDir,
            string keyPrefix,
            List<Line> lines,
            ImageSource cover,
            LightSettings cfg,
            double startOffset,
            double durationSec,
            double fps)
        {
            const int w = 1920;
            const int h = 1080;
            const int hw = 960;
            const int hh = 1080;

            var host = new LyricStageHost { Width = w, Height = h, StageAtmosphere = true };
            host.SetStyle(LyricStyleId.CodeFlow);
            var rootGrid = new Grid { Width = w, Height = h, Background = Brushes.Black };
            rootGrid.Children.Add(host);
            rootGrid.Measure(new Size(w, h));
            rootGrid.Arrange(new Rect(0, 0, w, h));

            var rtbFull = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            var rtbHalf = new RenderTargetBitmap(hw, hh, 96, 96, PixelFormats.Pbgra32);
            var dv = new DrawingVisual();
            var brush = new VisualBrush(rootGrid)
            {
                Stretch = Stretch.UniformToFill,
                AlignmentX = AlignmentX.Center,
                AlignmentY = AlignmentY.Center
            };
            RenderOptions.SetBitmapScalingMode(dv, BitmapScalingMode.HighQuality);

            int totalFrames = (int)Math.Round(durationSec * fps);
            int fStart = (int)Math.Round(totalFrames * 0.12);
            int fMid = (int)Math.Round(totalFrames * 0.55);
            int fEnd = (int)Math.Round(totalFrames * 0.88);

            for (int f = 0; f < totalFrames; f++)
            {
                double t = startOffset + (f / fps);
                var af = MakeBaselineAudio(t);
                host.Sync(lines, LyricTimingKind.WordTimed, t, af.Energy, false, af, cfg, cover, "Midnight Echo", "Ahenk", true, false, 1);
                rootGrid.UpdateLayout();

                if (f == fStart || f == fMid || f == fEnd)
                {
                    rtbFull.Clear();
                    rtbFull.Render(rootGrid);
                    string tag = f == fStart ? "start" : (f == fMid ? "mid" : "end");
                    SavePng(rtbFull, Path.Combine(rootDir, keyPrefix + "_" + tag + ".png"));
                }

                // Store 960x1080 center-cropped/uniform-filled half-canvas frames for side-by-side 1920x1080 before/after video
                using (var dc = dv.RenderOpen())
                    dc.DrawRectangle(brush, null, new Rect(0, 0, hw, hh));
                rtbHalf.Clear();
                rtbHalf.Render(dv);
                SavePng(rtbHalf, Path.Combine(framesDir, string.Format("frame_{0:000}.png", f)));
            }

            Console.WriteLine(string.Format("  BASELINE_SEQ|{0}|frames={1}|res={2}x{3}", keyPrefix, totalFrames, w, h));
        }

        public static AudioFrame MakeBaselineAudio(double t)
        {
            double beat = Math.Max(0, Math.Sin(t * 6.4));
            return new AudioFrame
            {
                Energy = 0.42 + 0.35 * beat,
                Bass = 0.35 + 0.48 * beat,
                Mid = 0.40 + 0.25 * Math.Abs(Math.Cos(t * 3.1)),
                Treble = 0.30 + 0.20 * Math.Abs(Math.Sin(t * 4.7)),
                BeatStrength = beat > 0.72 ? 0.85 : 0.20,
                HasSpectrum = true
            };
        }

        public static ImageSource MakeBaselineCover()
        {
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                dc.DrawRectangle(new LinearGradientBrush(Color.FromRgb(18, 42, 76), Color.FromRgb(94, 232, 206), 45), null, new Rect(0, 0, 256, 256));
                dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(145, 255, 78, 128)), null, new Point(150, 110), 76, 76);
            }
            var rtb = new RenderTargetBitmap(256, 256, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv);
            rtb.Freeze();
            return rtb;
        }

        static void SavePng(BitmapSource bmp, string path)
        {
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(bmp));
            using (var fs = File.Create(path)) enc.Save(fs);
        }
    }
}
