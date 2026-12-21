using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Ahenk.Domain;
using Ahenk.Services.Audio;
using Ahenk.Services.Displays;
using Ahenk.Services.Lighting;
using Ahenk.Services.Lyrics;
using Ahenk.UI.Controls;
using Ahenk.UI.LyricsEngine;

namespace Ahenk.Tests
{
    internal static class Phase96VisualExporter
    {
        static readonly string ShowcaseLrc =
            "[00:01.00]<00:01.00>Kıyıda<00:01.80> <00:02.00>ışıldayan<00:02.90> <00:03.10>sabah<00:03.80>\n" +
            "[00:04.20]<00:04.20>Şehir<00:04.90> <00:05.10>sessizliğe<00:06.10> <00:06.30>bürünürken<00:07.40>\n" +
            "[00:07.80]<00:07.80>Ahenk<00:08.60> <00:08.90>yıldızları<00:09.90> <00:10.10>bağlar<00:11.00>";

        public static void ExportAll(string outDir)
        {
            Directory.CreateDirectory(outDir);
            var lines = LrcParser.Parse(ShowcaseLrc);

            // 1. Messenger 2.0 Showcase PNG + GIF + Keyframes
            ExportMessengerShowcase(Path.Combine(outDir, "messenger_2_layouts.png"), lines);
            ExportStyleGifAndKeyframes("messenger_2.gif", outDir, LyricStyleId.Messenger, new LightSettings { MessengerLayout = "Dialogue", MessengerTypingAnticipation = true }, lines);

            // 2. Code Flow 2.0 Showcase PNG + GIF + Keyframes
            ExportSingleStylePng(Path.Combine(outDir, "code_flow_2.png"), LyricStyleId.CodeFlow, new LightSettings { CodeFlowStoryEnabled = true }, lines, 5.4);
            ExportStyleGifAndKeyframes("code_flow_2.gif", outDir, LyricStyleId.CodeFlow, new LightSettings { CodeFlowStoryEnabled = true }, lines);

            // 3. Kinetic Type 2.0 Showcase PNG + GIF + Keyframes
            ExportSingleStylePng(Path.Combine(outDir, "kinetic_type_2.png"), LyricStyleId.KineticType, new LightSettings { IntelligentDirectionEnabled = true }, lines, 5.4);
            ExportStyleGifAndKeyframes("kinetic_type_2.gif", outDir, LyricStyleId.KineticType, new LightSettings { IntelligentDirectionEnabled = true }, lines);

            // 4. Editorial 2.0 Showcase PNG + GIF + Keyframes
            ExportSingleStylePng(Path.Combine(outDir, "editorial_2.png"), LyricStyleId.Editorial, new LightSettings { ShowStageMetadata = true, IntelligentDirectionEnabled = true }, lines, 5.4);
            ExportStyleGifAndKeyframes("editorial_2.gif", outDir, LyricStyleId.Editorial, new LightSettings { ShowStageMetadata = true, IntelligentDirectionEnabled = true }, lines);

            // 5. Cross-Display Choreography 3-monitor heterogeneous strip
            ExportCrossDisplayPng(Path.Combine(outDir, "cross_display_choreography.png"), lines);

            // 6. Ambient 2.0 4 New Backdrops Grid
            ExportAmbient20GridPng(Path.Combine(outDir, "ambient_2_backdrops.png"));

            Console.WriteLine("EXPORT_P96_DONE: Visuals & 20fps GIFs written to " + outDir);
        }

        static void ExportMessengerShowcase(string path, List<Line> lines)
        {
            var grid = new System.Windows.Controls.Primitives.UniformGrid { Columns = 2, Rows = 2, Width = 1280, Height = 720, Background = new SolidColorBrush(Color.FromRgb(6, 8, 13)) };
            string[] modes = new[] { "Left", "Dialogue", "Centered", "Auto" };
            for (int i = 0; i < modes.Length; i++)
            {
                var cell = new Grid { Margin = new Thickness(6), Background = new SolidColorBrush(Color.FromRgb(9, 12, 19)) };
                var host = new LyricStageHost { Width = 628, Height = 348, StageAtmosphere = true };
                host.SetStyle(LyricStyleId.Messenger);
                var s = new LightSettings { MessengerLayout = modes[i], MessengerTypingAnticipation = true, ShowStageMetadata = false };
                host.Sync(lines, LyricTimingKind.WordTimed, 5.4, 0.55, false, null, s, null, "Kıyıda", "Ahenk", true, false, 1);
                cell.Children.Add(host);
                cell.Children.Add(new TextBlock { Text = "Messenger 2.0 · " + modes[i], Margin = new Thickness(12, 8, 0, 0), Foreground = Brushes.LightCyan, FontSize = 12, FontWeight = FontWeights.SemiBold });
                grid.Children.Add(cell);
            }
            grid.Measure(new Size(1280, 720)); grid.Arrange(new Rect(0, 0, 1280, 720)); grid.UpdateLayout();
            var rtb = new RenderTargetBitmap(1280, 720, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(grid);
            SavePng(rtb, path);
        }

        static void ExportSingleStylePng(string path, LyricStyleId style, LightSettings s, List<Line> lines, double time)
        {
            const int w = 960, h = 540;
            var root = new Grid { Width = w, Height = h, Background = new SolidColorBrush(Color.FromRgb(6, 8, 13)) };
            var host = new LyricStageHost { Width = w, Height = h, StageAtmosphere = true };
            host.SetStyle(style);
            host.Sync(lines, LyricTimingKind.WordTimed, time, 0.65, false, new AudioFrame { Energy = 0.78, Bass = 0.72, BeatStrength = 0.75 }, s, null, "Kıyıda", "Ahenk", true, false, 1);
            root.Children.Add(host);
            root.Measure(new Size(w, h)); root.Arrange(new Rect(0, 0, w, h)); root.UpdateLayout();
            var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(root);
            SavePng(rtb, path);
        }

        static void ExportCrossDisplayPng(string path, List<Line> lines)
        {
            var root = new StackPanel { Orientation = Orientation.Horizontal, Width = 1440, Height = 460, Background = new SolidColorBrush(Color.FromRgb(5, 7, 11)) };
            string[] roles = new[] { "Editorial", "KineticType", "Constellation" };
            string[] titles = new[] { "1 · Portrait (Dikey Editoryal)", "2 · Main 144Hz (Word Journey)", "3 · Companion (Bağlantılı)" };
            int[] ws = new[] { 320, 720, 360 };
            int[] hs = new[] { 430, 410, 240 };
            var s = new LightSettings { MultiDisplayMode = "DualPerspective", DualChoreographyMode = "AdaptiveArrangement", Brightness = 92, GlowIntensity = 90 };
            var eng = new LightingEngine();
            var st = eng.Update(new AudioFrame { Energy = 0.75, Bass = 0.70, HasSpectrum = true }, s, true, 0.04, 1.5, null);
            for (int i = 0; i < 3; i++)
            {
                var g = new Grid { Width = ws[i], Height = hs[i], Margin = new Thickness(6), VerticalAlignment = VerticalAlignment.Center, Background = new SolidColorBrush(Color.FromRgb(10, 12, 19)) };
                var h = new LyricStageHost { Width = ws[i], Height = hs[i], StageAtmosphere = true };
                h.SetStyle((LyricStyleId)Enum.Parse(typeof(LyricStyleId), roles[i]));
                h.Sync(lines, LyricTimingKind.WordTimed, 5.4, 0.65, false, null, s, null, "Kıyıda", "Ahenk", true, false, 1);
                var rim = new Rim { Width = ws[i], Height = hs[i] }; rim.Shape(5, 40); rim.ApplyState(st);
                g.Children.Add(h); g.Children.Add(rim);
                g.Children.Add(new TextBlock { Text = titles[i], Margin = new Thickness(12, 10, 0, 0), Foreground = Brushes.LightCyan, FontSize = 11.5, FontWeight = FontWeights.SemiBold });
                root.Children.Add(g);
            }
            root.Measure(new Size(1440, 460)); root.Arrange(new Rect(0, 0, 1440, 460)); root.UpdateLayout();
            var rtb = new RenderTargetBitmap(1440, 460, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(root);
            SavePng(rtb, path);
        }

        static void ExportAmbient20GridPng(string path)
        {
            var grid = new System.Windows.Controls.Primitives.UniformGrid { Columns = 2, Rows = 2, Width = 1280, Height = 720, Background = Brushes.Black };
            string[] themes = new[] { "DeepSpace", "MidnightOcean", "MountainDusk", "PureBlackOled" };
            var now = new DateTime(2026, 12, 17, 21, 45, 0);
            for (int i = 0; i < themes.Length; i++)
            {
                var cell = new Grid { Margin = new Thickness(4) };
                var scene = new AmbientScene { Width = 632, Height = 352 };
                scene.Update(now, null, "Kıyıda", "Ahenk", Color.FromRgb(94, 232, 206), Color.FromRgb(150, 126, 255), true, false, true, 0.90, themes[i]);
                cell.Children.Add(scene);
                cell.Children.Add(new TextBlock { Text = "Ambient 2.0 · " + themes[i], Margin = new Thickness(12, 8, 0, 0), Foreground = Brushes.White, FontSize = 12, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Right });
                grid.Children.Add(cell);
            }
            grid.Measure(new Size(1280, 720)); grid.Arrange(new Rect(0, 0, 1280, 720)); grid.UpdateLayout();
            var rtb = new RenderTargetBitmap(1280, 720, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(grid);
            SavePng(rtb, path);
        }

        static void ExportStyleGifAndKeyframes(string gifName, string outDir, LyricStyleId style, LightSettings s, List<Line> lines)
        {
            const int w = 520, h = 290; const double fps = 20.0; const int total = 40;
            var root = new Grid { Width = w, Height = h, Background = new SolidColorBrush(Color.FromRgb(6, 8, 13)) };
            var host = new LyricStageHost { Width = w, Height = h, StageAtmosphere = true };
            host.SetStyle(style);
            root.Children.Add(host);
            root.Measure(new Size(w, h)); root.Arrange(new Rect(0, 0, w, h));

            var frames = new List<BitmapSource>(total);
            var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            string baseName = Path.GetFileNameWithoutExtension(gifName);

            for (int f = 0; f < total; f++)
            {
                double t = 4.25 + f / fps;
                var af = new AudioFrame { Energy = 0.60 + 0.25 * Math.Sin(t * 2.5), Bass = 0.65, BeatStrength = 0.72 };
                host.Sync(lines, LyricTimingKind.WordTimed, t, 0.60, false, af, s, null, "Kıyıda", "Ahenk", true, false, 1);
                host.InvalidateArrange(); root.UpdateLayout();
                rtb.Clear(); rtb.Render(root);

                if (f == 0) SavePng(rtb, Path.Combine(outDir, baseName + "_start.png"));
                else if (f == total / 2) SavePng(rtb, Path.Combine(outDir, baseName + "_mid.png"));
                else if (f == total - 1) SavePng(rtb, Path.Combine(outDir, baseName + "_end.png"));

                frames.Add(Quantize(rtb));
            }

            string gifPath = Path.Combine(outDir, gifName);
            GifAnimationWriter.WriteAnimatedGif(gifPath, frames, fps);
            int changing = 0;
            for (int i = 1; i < frames.Count; i++)
                if (HasDelta(frames[i - 1], frames[i])) changing++;
            Console.WriteLine(string.Format("  GIF_P96|{0}|frames={1}|fps={2:F1}|changing={3}/{4}|bytes={5}",
                gifName, frames.Count, fps, changing, total - 1, new FileInfo(gifPath).Length));
        }

        static bool HasDelta(BitmapSource a, BitmapSource b)
        {
            int w = a.PixelWidth, h = a.PixelHeight;
            byte[] ba = new byte[w * h]; byte[] bb = new byte[w * h];
            a.CopyPixels(ba, w, 0); b.CopyPixels(bb, w, 0);
            for (int i = 0; i < ba.Length; i++) if (ba[i] != bb[i]) return true;
            return false;
        }

        static BitmapSource Quantize(RenderTargetBitmap rtb)
        {
            int w = rtb.PixelWidth, h = rtb.PixelHeight, stride = w * 4;
            byte[] px = new byte[stride * h];
            rtb.CopyPixels(px, stride, 0);
            var snap = BitmapSource.Create(w, h, 96, 96, PixelFormats.Pbgra32, null, px, stride);
            snap.Freeze();
            var fc = new FormatConvertedBitmap();
            fc.BeginInit(); fc.Source = snap; fc.DestinationFormat = PixelFormats.Indexed8; fc.DestinationPalette = BitmapPalettes.Halftone256; fc.EndInit();
            return fc;
        }

        static void SavePng(BitmapSource bmp, string path)
        {
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(bmp));
            using (var fs = File.Create(path)) enc.Save(fs);
        }
    }
}
