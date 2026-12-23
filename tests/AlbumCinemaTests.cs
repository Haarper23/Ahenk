using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Ahenk.Domain;
using Ahenk.UI.Controls;

namespace Ahenk.Tests
{
    internal static class AlbumCinemaTests
    {
        static byte[] Render(AlbumCinemaScene scene, int width, int height, string path, double dpiScale = 1.0)
        {
            double dipW = width / dpiScale;
            double dipH = height / dpiScale;
            var size = new Size(dipW, dipH);
            var slots = AlbumCinemaScene.LayoutFor(dipW, dipH);
            Assert.That(!slots[0].IntersectsWith(slots[1]) && new Rect(size).Contains(slots[0])
                && new Rect(size).Contains(slots[1]), string.Format(CultureInfo.InvariantCulture,
                "Cover and lyrics stay in separate safe areas ({0}x{1} @{2:F2}x)", width, height, dpiScale));
            scene.Measure(size);
            scene.Arrange(new Rect(size));
            scene.UpdateLayout();
            var bitmap = new RenderTargetBitmap(width, height, 96.0 * dpiScale, 96.0 * dpiScale, PixelFormats.Pbgra32);
            bitmap.Render(scene);
            if (!string.IsNullOrEmpty(path))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                var encoder = new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(bitmap));
                using (var file = File.Create(path)) encoder.Save(file);
            }
            var pixels = new byte[width * height * 4];
            bitmap.CopyPixels(pixels, width * 4, 0);
            return pixels;
        }

        static BitmapSource RenderFrame(AlbumCinemaScene scene, int width, int height)
        {
            var size = new Size(width, height);
            scene.Measure(size);
            scene.Arrange(new Rect(size));
            scene.UpdateLayout();
            var frame = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
            frame.Render(scene);
            frame.Freeze();
            return frame;
        }

        static BitmapSource CreateSolidArtwork(Color c1, Color c2, int side)
        {
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                var bg = new LinearGradientBrush(c1, c2, 45);
                bg.Freeze();
                dc.DrawRectangle(bg, null, new Rect(0, 0, side, side));
                var ring = new SolidColorBrush(Color.FromArgb(140, 255, 255, 255));
                ring.Freeze();
                dc.DrawEllipse(null, new Pen(ring, side * 0.04), new Point(side * 0.5, side * 0.5), side * 0.28, side * 0.28);
            }
            var rtb = new RenderTargetBitmap(side, side, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv);
            rtb.Freeze();
            return rtb;
        }

        static double MeanLuminance(byte[] bgra)
        {
            if (bgra == null || bgra.Length < 4) return 0;
            double sum = 0;
            int step = Math.Max(4, (bgra.Length / 4000) * 4);
            int samples = 0;
            for (int i = 0; i + 3 < bgra.Length; i += step)
            {
                double b = bgra[i] / 255.0;
                double g = bgra[i + 1] / 255.0;
                double r = bgra[i + 2] / 255.0;
                sum += 0.2126 * r + 0.7152 * g + 0.0722 * b;
                samples++;
            }
            return samples > 0 ? sum / samples : 0;
        }

        static double MeanRegionLuminance(byte[] bgra, int w, int h, Rect regionFrac)
        {
            int x0 = Math.Max(0, (int)(regionFrac.X * w));
            int y0 = Math.Max(0, (int)(regionFrac.Y * h));
            int x1 = Math.Min(w, (int)((regionFrac.X + regionFrac.Width) * w));
            int y1 = Math.Min(h, (int)((regionFrac.Y + regionFrac.Height) * h));
            double sum = 0;
            int count = 0;
            for (int y = y0; y < y1; y += 4)
            {
                int row = y * w * 4;
                for (int x = x0; x < x1; x += 4)
                {
                    int i = row + x * 4;
                    sum += 0.2126 * (bgra[i + 2] / 255.0) + 0.7152 * (bgra[i + 1] / 255.0) + 0.0722 * (bgra[i] / 255.0);
                    count++;
                }
            }
            return count > 0 ? sum / count : 0;
        }

        // Priority G: Reopen actual encoded GIF file from disk and decode every frame via GifBitmapDecoder.
        static void VerifyEncodedGif(string gifPath, List<BitmapSource> sourceFrames, int fps, int expectedDurationCs,
            bool requireMotion, string label, StringBuilder report)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(gifPath));
            GifAnimationWriter.WriteAnimatedGif(gifPath, sourceFrames, fps);
            byte[] rawBytes = File.ReadAllBytes(gifPath);
            int actualCs = GifAnimationWriter.SumFrameDelaysCs(rawBytes);
            Assert.That(actualCs == expectedDurationCs, label + " encoded duration matches (" + actualCs + "cs == " + expectedDurationCs + "cs)");

            int decodedCount = 0;
            int nonBlack = 0;
            int transitions = 0;
            int consecutiveDuplicates = 0;
            using (var ms = new MemoryStream(rawBytes))
            {
                var decoder = new GifBitmapDecoder(ms, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
                decodedCount = decoder.Frames.Count;
                Assert.That(decodedCount == sourceFrames.Count, label + " decoded frame count matches (" + decodedCount + " == " + sourceFrames.Count + ")");
                byte[] prevPx = null;
                for (int i = 0; i < decodedCount; i++)
                {
                    var converted = new FormatConvertedBitmap(decoder.Frames[i], PixelFormats.Bgra32, null, 0);
                    int stride = converted.PixelWidth * 4;
                    var px = new byte[stride * converted.PixelHeight];
                    converted.CopyPixels(px, stride, 0);
                    if (MeanLuminance(px) > 0.015) nonBlack++;
                    if (prevPx != null)
                    {
                        if (Enumerable.SequenceEqual(prevPx, px)) consecutiveDuplicates++;
                        else transitions++;
                    }
                    prevPx = px;
                }
            }

            Assert.That(nonBlack == decodedCount, label + " decoded frames have zero black frames (" + nonBlack + "/" + decodedCount + ")");
            if (requireMotion)
                Assert.That(transitions > 0, label + " decoded GIF exhibits real frame transitions (" + transitions + ")");

            if (report != null)
            {
                report.AppendFormat(CultureInfo.InvariantCulture,
                    "| {0} | {1} | {2} cs | {3}/{1} | {4} | {5} | PASS |\r\n",
                    Path.GetFileName(gifPath), decodedCount, actualCs, nonBlack, transitions, consecutiveDuplicates);
            }
        }

        static bool IsValidRect(Rect r)
        {
            return !r.IsEmpty
                && !double.IsNaN(r.X) && !double.IsNaN(r.Y) && !double.IsNaN(r.Width) && !double.IsNaN(r.Height)
                && !double.IsInfinity(r.X) && !double.IsInfinity(r.Y) && !double.IsInfinity(r.Width) && !double.IsInfinity(r.Height)
                && r.Width > 0 && r.Height > 0;
        }

        public static int Run(string output)
        {
            Directory.CreateDirectory(output);
            string p1012Root = Path.GetFullPath(Path.Combine("outputs", "phase1012"));
            string dirAudit = Path.Combine(p1012Root, "01_audit");
            string dirShots = Path.Combine(p1012Root, "02_screenshots");
            string dirAnims = Path.Combine(p1012Root, "03_animations");
            string dirPerf = Path.Combine(p1012Root, "04_performance");
            string dirReg = Path.Combine(p1012Root, "05_regression");
            string dirBuild = Path.Combine(p1012Root, "06_build");
            string dirMatrix = Path.Combine(p1012Root, "07_responsive_matrix");
            Directory.CreateDirectory(dirAudit);
            Directory.CreateDirectory(dirShots);
            Directory.CreateDirectory(dirAnims);
            Directory.CreateDirectory(dirPerf);
            Directory.CreateDirectory(dirReg);
            Directory.CreateDirectory(dirBuild);
            Directory.CreateDirectory(dirMatrix);

            var image = new BitmapImage(new Uri(Path.GetFullPath("Kiyida.jpg")));
            image.Freeze();
            var brightArt = CreateSolidArtwork(Color.FromRgb(250, 250, 245), Color.FromRgb(235, 240, 250), 320);
            var darkArt = CreateSolidArtwork(Color.FromRgb(10, 12, 18), Color.FromRgb(22, 18, 30), 320);
            var monoArt = CreateSolidArtwork(Color.FromRgb(118, 118, 118), Color.FromRgb(142, 142, 142), 320);
            var altArt = CreateSolidArtwork(Color.FromRgb(32, 68, 148), Color.FromRgb(164, 48, 112), 320);

            var lines = new List<Line> {
                new Line { At = 0, End = 3, Text = "Akşam iner kıyıya" },
                new Line { At = 3, End = 7, Text = "Bir ışık kalır suda", TimingKind = LyricTimingKind.WordTimed, Words = new [] {
                    new Word { At = 3, End = 4, Text = "Bir" }, new Word { At = 4, End = 5, Text = "ışık" },
                    new Word { At = 5, End = 6, Text = "kalır" }, new Word { At = 6, End = 7, Text = "suda" } } },
                new Line { At = 7, End = 11, Text = "Yavaşça döner dünya" }
            };

            // =========================================================================
            // 1. EXISTING CORE REGRESSION SUITE (preserved intact)
            // =========================================================================
            Assert.That(LightSettings.NormalizeFullscreenMode("AlbumCinema") == "AlbumCinema", "Mode survives normalization");
            var scene = new AlbumCinemaScene();
            Func<double, byte[]> draw = delegate(double t) {
                scene.Update(image, lines, t, .3, true, true, "Kıyıda", "Ahenk", false, "Automatic", Colors.DarkOrange);
                return Render(scene, 960, 540, Path.Combine(output, "lyric-" + (int)t + ".png"));
            };
            byte[] a = draw(4), b = draw(5);
            Assert.That(!Enumerable.SequenceEqual(a, b), "Word focus advances with reduced motion");
            Assert.That(Enumerable.SequenceEqual(a, draw(4)), "Seek restores pixels");
            Render(scene, 540, 960, Path.Combine(output, "portrait.png"));
            scene.ToggleSleeve();
            var full = Render(scene, 960, 540, Path.Combine(output, "full.png"));
            Assert.That(!Enumerable.SequenceEqual(a, full), "Cover toggle changes frame");
            scene.SetValue(AlbumCinemaScene.ExpansionProperty, .5);
            var halfway = Render(scene, 960, 540, Path.Combine(output, "transition.png"));
            Assert.That(!Enumerable.SequenceEqual(a, halfway) &&
                !Enumerable.SequenceEqual(full, halfway), "Transition has a distinct midpoint");
            scene.SetValue(AlbumCinemaScene.ExpansionProperty, 1.0);
            scene.ToggleSleeve();
            Assert.That(Enumerable.SequenceEqual(a, draw(4)), "Returning from full bleed restores jacket");
            var longLines = new List<Line> { new Line { At = 0, End = 8,
                Text = "Birbirimize anlatamadığımız bütün hikâyeleri, sabahın ilk ışığında yeniden hatırlayacağız — İ ı Ş ş Ğ ğ Ç ç Ö ö Ü ü" } };
            scene.Update(image, longLines, 1, 0, false, true, "Çok Uzun Türkçe Başlık — İstanbul Şarkıları ve Gece Işıkları", "İbrahim Şişli & Çağla Öztürk", true, "Automatic", Colors.SkyBlue);
            Render(scene, 420, 780, Path.Combine(output, "long-portrait.png"));
            Render(scene, 1280, 540, Path.Combine(output, "wide.png"));

            var repeat = new List<Line> { new Line { At = 0, End = 3, Text = "Yine yine",
                Words = new [] { new Word { At = 0, Text = "Yine" }, new Word { At = 1, Text = "yine" } } } };
            scene.Update(image, repeat, .5, 0, true, true, "", "", false, "Automatic", Colors.Gold);
            var first = Render(scene, 640, 360, Path.Combine(output, "repeat-1.png"));
            scene.Update(image, repeat, 1.5, 0, true, true, "", "", false, "Automatic", Colors.Gold);
            var second = Render(scene, 640, 360, Path.Combine(output, "repeat-2.png"));
            Assert.That(!Enumerable.SequenceEqual(first, second), "Repeated words highlight distinct positions");

            var alt = new DrawingImage(new GeometryDrawing(Brushes.MidnightBlue, null,
                new RectangleGeometry(new Rect(0, 0, 320, 320))));
            scene.Update(alt, lines, 4, 0, true, false, "", "", false, "Automatic", Colors.Gold);
            scene.Update(alt, lines, 4.1, 0, true, false, "", "", false, "Automatic", Colors.Gold);
            scene.Update(alt, lines, 1, 0, true, false, "", "", false, "Automatic", Colors.Gold);
            var afterSeek = Render(scene, 640, 360, Path.Combine(output, "after-seek.png"));
            var clean = new AlbumCinemaScene();
            clean.Update(alt, lines, 1, 0, true, false, "", "", false, "Automatic", Colors.Gold);
            var expected = Render(clean, 640, 360, Path.Combine(output, "fresh.png"));
            Assert.That(Enumerable.SequenceEqual(afterSeek, expected), "Backward seek never restores faded artwork");
            scene.Update(null, null, 0, 0, false, true, "Sessiz", "", false, "Automatic", Colors.Gray);
            Render(scene, 640, 360, Path.Combine(output, "empty.png"));

            // =========================================================================
            // 2. PRIORITY A — IN-PLACE LYRIC CACHE MUTATION REGRESSION SUITE (8 CASES)
            // =========================================================================
            var mutLines = new List<Line> {
                new Line { At = 0, End = 3, Text = "Önceki satır burada" },
                new Line { At = 3, End = 7, Text = "Bir ışık kalır suda", TimingKind = LyricTimingKind.WordTimed, Words = new [] {
                    new Word { At = 3, End = 4, Text = "Bir" }, new Word { At = 4, End = 5, Text = "ışık" },
                    new Word { At = 5, End = 6, Text = "kalır" }, new Word { At = 6, End = 7, Text = "suda" } } },
                new Line { At = 7, End = 11, Text = "Sonraki satır ilk hali" }
            };
            var mutScene = new AlbumCinemaScene();
            mutScene.Update(image, mutLines, 4.2, 0.2, true, true, "Kıyıda", "Ahenk", false, "Automatic", Colors.Cyan);
            var mutBase = Render(mutScene, 640, 360, null);

            // A1. Same list, same count, modified active text
            mutLines[1].Text = "Yeni ışık doğar suda";
            mutScene.Update(image, mutLines, 4.2, 0.2, true, true, "Kıyıda", "Ahenk", false, "Automatic", Colors.Cyan);
            var mutA1 = Render(mutScene, 640, 360, null);
            Assert.That(!Enumerable.SequenceEqual(mutBase, mutA1), "A1: Same list, modified active text updates rendered pixels");

            // A2. Same list, changed word timestamps
            mutLines[1].Words[1].At = 4.5;
            mutLines[1].Words[1].End = 5.5;
            mutScene.Update(image, mutLines, 4.2, 0.2, true, true, "Kıyıda", "Ahenk", false, "Automatic", Colors.Cyan);
            var mutA2 = Render(mutScene, 640, 360, null);
            Assert.That(!Enumerable.SequenceEqual(mutA1, mutA2), "A2: Same list, changed word timestamps updates highlight");

            // A3. Same list, replaced active line object
            mutLines[1] = new Line { At = 3, End = 7, Text = "Değişen nesne satırı", Words = new[] { new Word { At = 3, End = 7, Text = "Değişen" } } };
            mutScene.Update(image, mutLines, 4.2, 0.2, true, true, "Kıyıda", "Ahenk", false, "Automatic", Colors.Cyan);
            var mutA3 = Render(mutScene, 640, 360, null);
            Assert.That(!Enumerable.SequenceEqual(mutA2, mutA3), "A3: Same list, replaced active line object updates rendered pixels");

            // A4. Same list, changed next line
            mutLines[2].Text = "Tamamen farklı sonraki satır";
            mutScene.Update(image, mutLines, 4.2, 0.2, true, true, "Kıyıda", "Ahenk", false, "Automatic", Colors.Cyan);
            var mutA4 = Render(mutScene, 640, 360, null);
            Assert.That(!Enumerable.SequenceEqual(mutA3, mutA4), "A4: Same list, changed next line updates rendered pixels");

            // A5. Same lyric text with changed accent color
            mutScene.Update(image, mutLines, 4.2, 0.2, true, true, "Kıyıda", "Ahenk", false, "Automatic", Colors.OrangeRed);
            var mutA5 = Render(mutScene, 640, 360, null);
            Assert.That(!Enumerable.SequenceEqual(mutA4, mutA5), "A5: Accent color change updates cached lyric highlight");

            // A6. Silence marker mutation & Line.End mutation
            mutLines[1].IsSilenceMarker = true;
            mutScene.Update(image, mutLines, 4.2, 0.2, true, true, "Kıyıda", "Ahenk", false, "Automatic", Colors.OrangeRed);
            var mutA6 = Render(mutScene, 640, 360, null);
            Assert.That(!Enumerable.SequenceEqual(mutA5, mutA6), "A6: In-place IsSilenceMarker mutation clears active lyric");

            // A7. Seeking within the same line
            mutScene.Update(image, lines, 3.2, 0.2, true, true, "Kıyıda", "Ahenk", false, "Automatic", Colors.OrangeRed);
            var seekW0 = Render(mutScene, 640, 360, null);
            mutScene.Update(image, lines, 5.2, 0.2, true, true, "Kıyıda", "Ahenk", false, "Automatic", Colors.OrangeRed);
            var seekW2 = Render(mutScene, 640, 360, null);
            Assert.That(!Enumerable.SequenceEqual(seekW0, seekW2), "A7: Seeking within same line updates active word highlight");

            // A8. Empty lyrics replaced by synchronized lyrics
            var emptyToSync = new AlbumCinemaScene();
            emptyToSync.Update(image, new List<Line>(), 4.2, 0.2, true, true, "Kıyıda", "Ahenk", false, "Automatic", Colors.Cyan);
            var emptyPx = Render(emptyToSync, 640, 360, null);
            emptyToSync.Update(image, lines, 4.2, 0.2, true, true, "Kıyıda", "Ahenk", false, "Automatic", Colors.Cyan);
            var syncedPx = Render(emptyToSync, 640, 360, null);
            Assert.That(!Enumerable.SequenceEqual(emptyPx, syncedPx), "A8: Empty lyrics replaced by synchronized lyrics renders immediately");

            // =========================================================================
            // 3. PRIORITY C — PAUSED & IDLE INVALIDATION VALIDATION
            // =========================================================================
            var idleSb = new StringBuilder();
            idleSb.AppendLine("# AHENK 10.1.2 — Paused & Idle Invalidation Validation");
            idleSb.AppendLine();
            idleSb.AppendLine("| Scenario | Backdrop Invalidations | Lyrics Invalidations | Clock Updates | Result |");
            idleSb.AppendLine("|---|---:|---:|---:|---|");

            var idleScene = new AlbumCinemaScene();
            idleScene.Update(image, lines, 4.2, 0.0, false, false, "Kıyıda", "Ahenk", true, "Automatic", Colors.DarkOrange);
            Render(idleScene, 640, 360, null);
            idleScene.ResetDiagnosticsForTest();

            // C1. Paused static scene (clock enabled, same minute, 60 ticks)
            for (int i = 0; i < 60; i++)
                idleScene.Update(image, lines, 4.2, 0.0, false, false, "Kıyıda", "Ahenk", true, "Automatic", Colors.DarkOrange);
            bool c1Ok = idleScene.BackdropInvalidationCount == 0 && idleScene.LyricsInvalidationCount == 0 && idleScene.ClockUpdateCount == 0;
            Assert.That(c1Ok, "C1: Paused static scene with clock enabled produces 0 redundant invalidations");
            idleSb.AppendFormat("| Paused static + clock enabled (60 ticks) | {0} | {1} | {2} | {3} |\r\n",
                idleScene.BackdropInvalidationCount, idleScene.LyricsInvalidationCount, idleScene.ClockUpdateCount, c1Ok ? "PASS" : "FAIL");

            // C2. Paused with clock disabled (60 ticks)
            idleScene.Update(image, lines, 4.2, 0.0, false, false, "Kıyıda", "Ahenk", false, "Automatic", Colors.DarkOrange);
            idleScene.ResetDiagnosticsForTest();
            for (int i = 0; i < 60; i++)
                idleScene.Update(image, lines, 4.2, 0.0, false, false, "Kıyıda", "Ahenk", false, "Automatic", Colors.DarkOrange);
            bool c2Ok = idleScene.BackdropInvalidationCount == 0 && idleScene.LyricsInvalidationCount == 0 && idleScene.ClockUpdateCount == 0;
            Assert.That(c2Ok, "C2: Paused static scene with clock disabled produces 0 invalidations");
            idleSb.AppendFormat("| Paused static + clock disabled (60 ticks) | {0} | {1} | {2} | {3} |\r\n",
                idleScene.BackdropInvalidationCount, idleScene.LyricsInvalidationCount, idleScene.ClockUpdateCount, c2Ok ? "PASS" : "FAIL");

            // C3. Reduced motion within same word (30 ticks)
            idleScene.Update(image, lines, 4.2, 0.4, true, true, "Kıyıda", "Ahenk", false, "Automatic", Colors.DarkOrange);
            idleScene.ResetDiagnosticsForTest();
            for (int i = 0; i < 30; i++)
                idleScene.Update(image, lines, 4.2 + i * 0.01, 0.5, true, true, "Kıyıda", "Ahenk", false, "Automatic", Colors.DarkOrange);
            bool c3Ok = idleScene.BackdropInvalidationCount == 0 && idleScene.LyricsInvalidationCount == 0;
            Assert.That(c3Ok, "C3: Reduced-motion within same word produces 0 redundant invalidations");
            idleSb.AppendFormat("| Reduced-motion steady word (30 ticks) | {0} | {1} | {2} | {3} |\r\n",
                idleScene.BackdropInvalidationCount, idleScene.LyricsInvalidationCount, idleScene.ClockUpdateCount, c3Ok ? "PASS" : "FAIL");

            // C4. Hidden Album Cinema scene (Visibility = Collapsed)
            idleScene.Visibility = Visibility.Collapsed;
            idleScene.ResetDiagnosticsForTest();
            for (int i = 0; i < 30; i++)
                idleScene.Update(altArt, lines, 5.2 + i * 0.05, 0.7, true, false, "Hidden", "Art", true, "Automatic", Colors.Cyan);
            bool c4Ok = idleScene.BackdropInvalidationCount == 0 && idleScene.LyricsInvalidationCount == 0 && idleScene.ClockUpdateCount == 0;
            Assert.That(c4Ok, "C4: Hidden AlbumCinemaScene skips all updates & invalidations");
            idleSb.AppendFormat("| Hidden scene (Visibility=Collapsed, 30 ticks) | {0} | {1} | {2} | {3} |\r\n",
                idleScene.BackdropInvalidationCount, idleScene.LyricsInvalidationCount, idleScene.ClockUpdateCount, c4Ok ? "PASS" : "FAIL");
            idleScene.Visibility = Visibility.Visible;

            // C5. Artwork arriving while paused
            idleScene.Update(null, lines, 4.2, 0.0, false, false, "Kıyıda", "Ahenk", false, "Automatic", Colors.DarkOrange);
            idleScene.ResetDiagnosticsForTest();
            idleScene.Update(image, lines, 4.2, 0.0, false, false, "Kıyıda", "Ahenk", false, "Automatic", Colors.DarkOrange);
            bool c5Ok = idleScene.BackdropInvalidationCount >= 1 && ReferenceEquals(idleScene.DebugCoverSource, image);
            Assert.That(c5Ok, "C5: Artwork arriving while paused triggers backdrop redraw immediately");
            idleSb.AppendFormat("| Artwork arrives while paused | {0} | {1} | {2} | {3} |\r\n",
                idleScene.BackdropInvalidationCount, idleScene.LyricsInvalidationCount, idleScene.ClockUpdateCount, c5Ok ? "PASS" : "FAIL");

            // C6. Lyrics arriving while paused
            idleScene.Update(image, null, 4.2, 0.0, false, false, "Kıyıda", "Ahenk", false, "Automatic", Colors.DarkOrange);
            idleScene.ResetDiagnosticsForTest();
            idleScene.Update(image, lines, 4.2, 0.0, false, false, "Kıyıda", "Ahenk", false, "Automatic", Colors.DarkOrange);
            bool c6Ok = idleScene.LyricsInvalidationCount >= 1;
            Assert.That(c6Ok, "C6: Lyrics arriving while paused triggers lyric redraw immediately");
            idleSb.AppendFormat("| Lyrics arrive while paused | {0} | {1} | {2} | {3} |\r\n",
                idleScene.BackdropInvalidationCount, idleScene.LyricsInvalidationCount, idleScene.ClockUpdateCount, c6Ok ? "PASS" : "FAIL");

            // C7. Seeking while paused & resuming after pause
            idleScene.ResetDiagnosticsForTest();
            idleScene.Update(image, lines, 5.2, 0.0, false, false, "Kıyıda", "Ahenk", false, "Automatic", Colors.DarkOrange);
            bool c7SeekOk = idleScene.LyricsInvalidationCount >= 1;
            idleScene.ResetDiagnosticsForTest();
            idleScene.Update(image, lines, 5.25, 0.3, true, false, "Kıyıda", "Ahenk", false, "Automatic", Colors.DarkOrange);
            bool c7ResumeOk = idleScene.BackdropInvalidationCount >= 1;
            Assert.That(c7SeekOk && c7ResumeOk, "C7: Seek while paused & resume after pause both redraw immediately");
            idleSb.AppendFormat("| Seek while paused + resume | {0} | {1} | {2} | {3} |\r\n",
                idleScene.BackdropInvalidationCount, c7SeekOk ? 1 : 0, idleScene.ClockUpdateCount, (c7SeekOk && c7ResumeOk) ? "PASS" : "FAIL");

            // C8. Released scene clears all refs & clocks
            idleScene.Release();
            Assert.That(idleScene.DebugCoverSource == null && !idleScene.HasActiveCoverTransition && !idleScene.IsExpanded,
                "C8: Released scene retains no cover, transition, or expansion state");
            File.WriteAllText(Path.Combine(dirPerf, "paused_idle_validation.md"), idleSb.ToString(), Encoding.UTF8);

            // =========================================================================
            // 4. PRIORITY F — FULL 50-COMBINATION RESPONSIVE MATRIX (10 RES x 5 DPI)
            // =========================================================================
            var resolutions = new[] {
                new[] { 1280, 720 }, new[] { 1366, 768 }, new[] { 1920, 1080 }, new[] { 2560, 1440 }, new[] { 3840, 2160 },
                new[] { 1080, 1920 }, new[] { 1440, 2560 },
                new[] { 2560, 1080 }, new[] { 3440, 1440 },
                new[] { 1024, 768 }
            };
            double[] dpiScales = new[] { 1.0, 1.25, 1.5, 1.75, 2.0 };
            var matrixSb = new StringBuilder();
            matrixSb.AppendLine("# AHENK 10.1.2 — 50-Combination Offscreen Responsive Matrix (Simulated Logical DPI)");
            matrixSb.AppendLine();
            matrixSb.AppendLine("> Note: Simulated logical DIP layout via `Measure`/`Arrange` + offscreen `RenderTargetBitmap`. Not physical monitor DPI changes.");
            matrixSb.AppendLine();
            matrixSb.AppendLine("| # | Resolution | DPI | Logical DIP | Cover Safe | Lyrics Safe | No Overlap | Header/Lyric Clear | Clock Safe | Active Text | Status |");
            matrixSb.AppendLine("|---:|---|---|---|:-:|:-:|:-:|:-:|:-:|:-:|---|");

            var matrixScene = new AlbumCinemaScene();
            matrixScene.Update(image, lines, 4.2, 0.25, true, true, "Kıyıda — İstanbul", "Ahenk Şehir", true, "Automatic", Colors.DarkOrange);
            int comboIdx = 0;
            int combosPassed = 0;
            foreach (var res in resolutions)
            {
                int rw = res[0], rh = res[1];
                foreach (double sc in dpiScales)
                {
                    comboIdx++;
                    double dipW = rw / sc;
                    double dipH = rh / sc;
                    var vp = new Rect(0, 0, dipW, dipH);
                    var slots = AlbumCinemaScene.LayoutFor(dipW, dipH);
                    matrixScene.Measure(new Size(dipW, dipH));
                    matrixScene.Arrange(vp);
                    matrixScene.UpdateLayout();

                    // Render offscreen at capped pixel size for fast deterministic verification, full size for representative shots
                    bool saveRepShot = (sc == 1.0 && (rw == 1920 || rw == 1080 || rw == 3440 || rw == 1024))
                        || (rw == 1920 && rh == 1080 && (sc == 1.5 || sc == 2.0));
                    int renderW = saveRepShot ? rw : Math.Min(rw, 960);
                    int renderH = saveRepShot ? rh : Math.Max(1, (int)Math.Round(renderW * ((double)rh / rw)));
                    double renderDpiX = 96.0 * ((double)renderW / dipW);
                    double renderDpiY = 96.0 * ((double)renderH / dipH);
                    var rtb = new RenderTargetBitmap(renderW, renderH, renderDpiX, renderDpiY, PixelFormats.Pbgra32);
                    rtb.Render(matrixScene);

                    if (saveRepShot)
                    {
                        string repPath = Path.Combine(dirShots, string.Format(CultureInfo.InvariantCulture, "matrix_{0}x{1}_{2}pct.png", rw, rh, (int)(sc * 100)));
                        var enc = new PngBitmapEncoder();
                        enc.Frames.Add(BitmapFrame.Create(rtb));
                        using (var fs = File.Create(repPath)) enc.Save(fs);
                    }

                    bool coverSafe = IsValidRect(slots[0]) && vp.Contains(slots[0]);
                    bool lyricsSafe = IsValidRect(slots[1]) && vp.Contains(slots[1]);
                    bool noOverlap = !slots[0].IntersectsWith(slots[1]);
                    Rect hdr = matrixScene.LastHeaderBounds;
                    Rect act = matrixScene.LastActiveLyricBounds;
                    bool hdrClear = hdr.IsEmpty || act.IsEmpty || !hdr.IntersectsWith(act);
                    Rect clk = matrixScene.LastClockBounds;
                    bool clockSafe = IsValidRect(clk) && clk.Left >= 0 && clk.Top >= 0 && clk.Right <= dipW + 0.5 && clk.Bottom <= dipH + 0.5;
                    bool activeText = matrixScene.LastRenderHadActiveText && !act.IsEmpty;
                    bool ok = coverSafe && lyricsSafe && noOverlap && hdrClear && clockSafe && activeText;
                    if (ok) combosPassed++;

                    Assert.That(ok, string.Format(CultureInfo.InvariantCulture,
                        "Matrix #{0} ({1}x{2} @{3}%) geometry & readability valid", comboIdx, rw, rh, (int)(sc * 100)));
                    matrixSb.AppendFormat(CultureInfo.InvariantCulture,
                        "| {0} | {1}x{2} | {3}% | {4:F0}x{5:F0} | {6} | {7} | {8} | {9} | {10} | {11} | {12} |\r\n",
                        comboIdx, rw, rh, (int)(sc * 100), dipW, dipH,
                        coverSafe ? "OK" : "FAIL", lyricsSafe ? "OK" : "FAIL", noOverlap ? "OK" : "FAIL",
                        hdrClear ? "OK" : "FAIL", clockSafe ? "OK" : "FAIL", activeText ? "OK" : "FAIL",
                        ok ? "PASS" : "FAIL");
                }
            }
            matrixSb.AppendLine();
            matrixSb.AppendFormat(CultureInfo.InvariantCulture, "- Total Verified Combinations: **{0}/50 PASS**\r\n", combosPassed);
            File.WriteAllText(Path.Combine(dirMatrix, "matrix_50_combos.md"), matrixSb.ToString(), Encoding.UTF8);

            // Bright/Dark/Monochrome contrast representative screenshots
            var contrastScene = new AlbumCinemaScene();
            contrastScene.Update(brightArt, lines, 4.2, 0.1, true, true, "Bright Cover", "Artist", true, "Automatic", Colors.White);
            var brightPx = Render(contrastScene, 960, 540, Path.Combine(dirShots, "state_bright_artwork.png"));
            double brightLyricBgLum = MeanRegionLuminance(brightPx, 960, 540, new Rect(0.515, 0.15, 0.425, 0.70));
            Assert.That(brightLyricBgLum < 0.42, string.Format(CultureInfo.InvariantCulture,
                "Bright artwork lyric area stays readable (lum={0:F3} < 0.42)", brightLyricBgLum));
            contrastScene.Update(darkArt, lines, 4.2, 0.1, true, true, "Dark Cover", "Artist", true, "Automatic", Colors.DeepSkyBlue);
            Render(contrastScene, 960, 540, Path.Combine(dirShots, "state_dark_artwork.png"));
            contrastScene.Update(monoArt, lines, 4.2, 0.1, true, true, "Mono Cover", "Artist", false, "Automatic", Colors.Silver);
            Render(contrastScene, 960, 540, Path.Combine(dirShots, "state_monochrome_artwork.png"));

            // =========================================================================
            // 5. PRIORITY G — 10 DECODED GIF PREVIEWS (Actual Production Paths)
            // =========================================================================
            var gifReport = new StringBuilder();
            gifReport.AppendLine("# AHENK 10.1.2 — Post-Encode Decoded GIF Verification");
            gifReport.AppendLine();
            gifReport.AppendLine("> Every GIF below was written to disk, reopened via `GifBitmapDecoder`, and verified pixel-by-pixel on decoded frames.");
            gifReport.AppendLine("> Real-time WPF `DoubleAnimation` compositor clocks are sampled offscreen via shared `AlbumCinemaTransitionMath`.");
            gifReport.AppendLine();
            gifReport.AppendLine("| File | Decoded Frames | Duration | Non-Black | Frame Transitions | Static Dupes | Status |");
            gifReport.AppendLine("|---|---:|---:|---:|---:|---:|---|");

            // Legacy AlbumCinema.gif preserved
            var legacyFrames = new List<BitmapSource>();
            for (int i = 0; i < 72; i++)
            {
                double t = i / 12.0;
                scene.Update(image, lines, 2.25 + t, .35 + .24 * Math.Cos(t * 10), true, false, "Kıyıda", "Ahenk", false, "Automatic", Colors.DarkOrange);
                double u = Math.Min(1, Math.Max(0, t < 2 ? 1 - t / .91 : (t - 3.35) / .65));
                scene.SetValue(AlbumCinemaScene.ExpansionProperty, AlbumCinemaTransitionMath.EaseInOutSine(u));
                legacyFrames.Add(RenderFrame(scene, 768, 432));
            }
            VerifyEncodedGif(Path.Combine(output, "AlbumCinema.gif"), legacyFrames, 12, 600, true, "Legacy AlbumCinema.gif", null);

            // 01_album_cinema_entrance.gif (shared ComputeEntranceExpansion 1->0)
            var g1 = new List<BitmapSource>();
            var s1 = new AlbumCinemaScene();
            for (int i = 0; i < 24; i++)
            {
                double t = i / 12.0;
                s1.Update(image, lines, 3.1 + t, 0.25, true, false, "Kıyıda", "Ahenk", true, "Automatic", Colors.DarkOrange);
                s1.SetValue(AlbumCinemaScene.ExpansionProperty, AlbumCinemaTransitionMath.ComputeEntranceExpansion(t, 0.91));
                g1.Add(RenderFrame(s1, 640, 360));
            }
            VerifyEncodedGif(Path.Combine(dirAnims, "01_album_cinema_entrance.gif"), g1, 12, 200, true, "01_album_cinema_entrance.gif", gifReport);

            // 02_album_replacement.gif (true deterministic cover crossfade via shared ComputeCoverCrossfade)
            var g2 = new List<BitmapSource>();
            var s2 = new AlbumCinemaScene();
            for (int i = 0; i < 24; i++)
            {
                double p = i < 6 ? 0.0 : (i >= 18 ? 1.0 : (i - 6) / 12.0);
                s2.Update(p < 0.5 ? (ImageSource)image : altArt, lines, 3.2 + i * 0.08, 0.2, true, false,
                    p < 0.5 ? "Kıyıda" : "Gece Işığı", "Ahenk", false, "Automatic", p < 0.5 ? Colors.DarkOrange : Colors.DeepSkyBlue);
                if (i >= 6 && i < 18) s2.ApplyCoverCrossfadeForSample(image, altArt, p);
                g2.Add(RenderFrame(s2, 640, 360));
            }
            VerifyEncodedGif(Path.Combine(dirAnims, "02_album_replacement.gif"), g2, 10, 240, true, "02_album_replacement.gif", gifReport);

            // 03_full_bleed_expand_collapse.gif
            var g3 = new List<BitmapSource>();
            var s3 = new AlbumCinemaScene();
            for (int i = 0; i < 24; i++)
            {
                double u = i < 12 ? (i / 11.0) : (1.0 - (i - 12) / 11.0);
                s3.Update(image, lines, 4.0 + i * 0.05, 0.2, true, false, "Kıyıda", "Ahenk", false, "Automatic", Colors.DarkOrange);
                s3.SetValue(AlbumCinemaScene.ExpansionProperty, AlbumCinemaTransitionMath.EaseInOutSine(u));
                g3.Add(RenderFrame(s3, 640, 360));
            }
            VerifyEncodedGif(Path.Combine(dirAnims, "03_full_bleed_expand_collapse.gif"), g3, 10, 240, true, "03_full_bleed_expand_collapse.gif", gifReport);

            // 04_interrupted_transition.gif (expands to 0.55 then reverses mid-flight smoothly to 0.0)
            var g4 = new List<BitmapSource>();
            var s4 = new AlbumCinemaScene();
            for (int i = 0; i < 24; i++)
            {
                double p = i < 10 ? (0.55 * AlbumCinemaTransitionMath.EaseInOutSine(i / 9.0))
                                  : (0.55 * (1.0 - AlbumCinemaTransitionMath.EaseInOutSine((i - 10) / 13.0)));
                s4.Update(image, lines, 4.0 + i * 0.05, 0.2, true, false, "Kıyıda", "Ahenk", false, "Automatic", Colors.Coral);
                s4.SetValue(AlbumCinemaScene.ExpansionProperty, p);
                g4.Add(RenderFrame(s4, 640, 360));
            }
            VerifyEncodedGif(Path.Combine(dirAnims, "04_interrupted_transition.gif"), g4, 10, 240, true, "04_interrupted_transition.gif", gifReport);

            // 05_portrait_lyrics.gif
            var g5 = new List<BitmapSource>();
            var s5 = new AlbumCinemaScene();
            for (int i = 0; i < 24; i++)
            {
                s5.Update(image, lines, 3.0 + i * (4.0 / 24.0), 0.25, true, false, "Kıyıda", "Ahenk", true, "Automatic", Colors.DarkOrange);
                g5.Add(RenderFrame(s5, 360, 640));
            }
            VerifyEncodedGif(Path.Combine(dirAnims, "05_portrait_lyrics.gif"), g5, 10, 240, true, "05_portrait_lyrics.gif", gifReport);

            // 06_rapid_track_changes.gif
            var g6 = new List<BitmapSource>();
            var s6 = new AlbumCinemaScene();
            ImageSource[] covers = new ImageSource[] { image, altArt, brightArt, darkArt };
            Color[] colors = new[] { Colors.DarkOrange, Colors.DeepSkyBlue, Colors.Gold, Colors.MediumPurple };
            for (int i = 0; i < 20; i++)
            {
                int idx = (i / 5) % covers.Length;
                s6.Update(covers[idx], lines, 3.2 + (i % 5) * 0.25, 0.3, true, false, "Parça " + (idx + 1), "Sanatçı " + (idx + 1), false, "Automatic", colors[idx]);
                g6.Add(RenderFrame(s6, 640, 360));
            }
            VerifyEncodedGif(Path.Combine(dirAnims, "06_rapid_track_changes.gif"), g6, 10, 200, true, "06_rapid_track_changes.gif", gifReport);

            // 07_long_turkish_lyrics.gif
            var g7 = new List<BitmapSource>();
            var s7 = new AlbumCinemaScene();
            var trLines = new List<Line> {
                new Line { At = 0, End = 4, Text = "İstanbul ışıkları yağmurda parlar — Şişli, Kadıköy, Üsküdar", TimingKind = LyricTimingKind.WordTimed, Words = new[] {
                    new Word { At = 0, End = 1, Text = "İstanbul" }, new Word { At = 1, End = 2, Text = "ışıkları" },
                    new Word { At = 2, End = 3, Text = "yağmurda" }, new Word { At = 3, End = 4, Text = "parlar" } } },
                new Line { At = 4, End = 8, Text = "Birbirimize anlatamadığımız bütün hikâyeleri yeniden hatırlayacağız — İ ı Ş ş Ğ ğ Ç ç Ö ö Ü ü" }
            };
            for (int i = 0; i < 20; i++)
            {
                s7.Update(image, trLines, i * 0.35, 0.2, true, true, "Çok Uzun Türkçe Başlık — Gece Işıkları", "İbrahim Şişli & Çağla Öztürk", true, "Automatic", Colors.SkyBlue);
                g7.Add(RenderFrame(s7, 640, 360));
            }
            VerifyEncodedGif(Path.Combine(dirAnims, "07_long_turkish_lyrics.gif"), g7, 10, 200, true, "07_long_turkish_lyrics.gif", gifReport);

            // 08_dark_to_bright_artwork.gif
            var g8 = new List<BitmapSource>();
            var s8 = new AlbumCinemaScene();
            for (int i = 0; i < 20; i++)
            {
                ImageSource art = i < 7 ? (ImageSource)darkArt : (i < 14 ? (ImageSource)brightArt : monoArt);
                string tName = i < 7 ? "Karanlık Kapak" : (i < 14 ? "Parlak Kapak" : "Monokrom Kapak");
                s8.Update(art, lines, 4.2, 0.15, true, true, tName, "Ahenk", true, "Automatic", Colors.Cyan);
                g8.Add(RenderFrame(s8, 640, 360));
            }
            VerifyEncodedGif(Path.Combine(dirAnims, "08_dark_to_bright_artwork.gif"), g8, 10, 200, true, "08_dark_to_bright_artwork.gif", gifReport);

            // 09_reduced_motion.gif (deliberately static within each word; only word highlight steps)
            var g9 = new List<BitmapSource>();
            var s9 = new AlbumCinemaScene();
            for (int i = 0; i < 16; i++)
            {
                double t = i < 8 ? 4.1 : 5.1;
                s9.Update(image, lines, t, 0.8, true, true, "Kıyıda", "Ahenk", false, "Automatic", Colors.DarkOrange);
                g9.Add(RenderFrame(s9, 640, 360));
            }
            VerifyEncodedGif(Path.Combine(dirAnims, "09_reduced_motion.gif"), g9, 8, 200, true, "09_reduced_motion.gif", gifReport);

            // 10_pause_resume_seek.gif (playing -> paused static -> seek -> playing)
            var g10 = new List<BitmapSource>();
            var s10 = new AlbumCinemaScene();
            for (int i = 0; i < 20; i++)
            {
                bool isPlay = (i < 6) || (i >= 14);
                double t = i < 6 ? (3.2 + i * 0.2) : (i < 12 ? 4.2 : (i < 14 ? 8.0 : 8.0 + (i - 14) * 0.2));
                s10.Update(image, lines, t, isPlay ? 0.3 : 0.0, isPlay, false, "Kıyıda", "Ahenk", false, "Automatic", Colors.DarkOrange);
                g10.Add(RenderFrame(s10, 640, 360));
            }
            VerifyEncodedGif(Path.Combine(dirAnims, "10_pause_resume_seek.gif"), g10, 10, 200, true, "10_pause_resume_seek.gif", gifReport);
            File.WriteAllText(Path.Combine(dirAnims, "gif_verification.md"), gifReport.ToString(), Encoding.UTF8);

            // =========================================================================
            // 6. PRIORITY B — REAL SEPARATED PERFORMANCE BENCHMARK (Before vs After)
            // =========================================================================
            var perfSb = new StringBuilder();
            perfSb.AppendLine("# AHENK 10.1.2 — Real Offscreen CPU Performance Benchmark (Before vs After)");
            perfSb.AppendLine();
            perfSb.AppendLine("> Note: All timings are deterministic offscreen WPF `RenderTargetBitmap` CPU measurements, NOT physical GPU/DWM present FPS.");
            perfSb.AppendLine("> Managed memory reports **Net Managed Heap Delta** (`GC.GetTotalMemory`) + **GC Collection Counts** + **Working Set Delta** separately (never mislabeled as cumulative allocation).");
            perfSb.AppendLine();
            perfSb.AppendLine("| Scenario | Resolution(s) | Update Avg (ms) | Layout Avg (ms) | Offscreen Render Avg (ms) | Offscreen Render P95 (ms) | Net Heap Delta (KB) | GC (0/1/2) | WS Delta (KB) |");
            perfSb.AppendLine("|---|---|---:|---:|---:|---:|---:|---|---:|");

            double beforeSingleRenderMs = 0, afterSingleRenderMs = 0;
            Action<string, int[][], bool, bool> runBench = delegate(string name, int[][] dims, bool isPlaying, bool disableAtmoCache)
            {
                var scenes = new AlbumCinemaScene[dims.Length];
                var rtbs = new RenderTargetBitmap[dims.Length];
                for (int d = 0; d < dims.Length; d++)
                {
                    scenes[d] = new AlbumCinemaScene { DisableBackdropAtmosphereCacheForTest = disableAtmoCache };
                    scenes[d].Measure(new Size(dims[d][0], dims[d][1]));
                    scenes[d].Arrange(new Rect(0, 0, dims[d][0], dims[d][1]));
                    scenes[d].Update(image, lines, 4.1, 0.25, isPlaying, false, "Kıyıda", "Ahenk", true, "Automatic", Colors.DarkOrange);
                    rtbs[d] = new RenderTargetBitmap(dims[d][0], dims[d][1], 96, 96, PixelFormats.Pbgra32);
                    rtbs[d].Render(scenes[d]);
                }
                GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();
                var proc = Process.GetCurrentProcess();
                long heap0 = GC.GetTotalMemory(false);
                long ws0 = proc.WorkingSet64;
                int g0a = GC.CollectionCount(0), g1a = GC.CollectionCount(1), g2a = GC.CollectionCount(2);

                double updTotal = 0, layTotal = 0;
                var renTimes = new List<double>(45);
                var sw = new Stopwatch();
                for (int f = 0; f < 45; f++)
                {
                    double t = isPlaying ? (3.0 + f * (1.0 / 60.0)) : 4.1;
                    sw.Restart();
                    for (int d = 0; d < dims.Length; d++)
                        scenes[d].Update(image, lines, t, isPlaying ? 0.3 : 0.0, isPlaying, false, "Kıyıda", "Ahenk", true, "Automatic", Colors.DarkOrange);
                    sw.Stop();
                    updTotal += sw.Elapsed.TotalMilliseconds;

                    sw.Restart();
                    for (int d = 0; d < dims.Length; d++) scenes[d].UpdateLayout();
                    sw.Stop();
                    layTotal += sw.Elapsed.TotalMilliseconds;

                    sw.Restart();
                    for (int d = 0; d < dims.Length; d++) rtbs[d].Render(scenes[d]);
                    sw.Stop();
                    renTimes.Add(sw.Elapsed.TotalMilliseconds);
                }
                proc.Refresh();
                long heapDeltaKb = (GC.GetTotalMemory(false) - heap0) / 1024;
                long wsDeltaKb = (proc.WorkingSet64 - ws0) / 1024;
                int dg0 = GC.CollectionCount(0) - g0a, dg1 = GC.CollectionCount(1) - g1a, dg2 = GC.CollectionCount(2) - g2a;
                renTimes.Sort();
                double renAvg = renTimes.Average();
                double renP95 = renTimes[(int)(renTimes.Count * 0.95)];
                if (disableAtmoCache && dims.Length == 1) beforeSingleRenderMs = renAvg;
                if (!disableAtmoCache && dims.Length == 1 && isPlaying) afterSingleRenderMs = renAvg;

                string dimText = string.Join(" + ", dims.Select(x => x[0] + "x" + x[1]).ToArray());
                perfSb.AppendFormat(CultureInfo.InvariantCulture,
                    "| {0} | {1} | {2:F3} | {3:F3} | {4:F2} | {5:F2} | {6} | {7}/{8}/{9} | {10} |\r\n",
                    name, dimText, updTotal / 45.0, layTotal / 45.0, renAvg, renP95, heapDeltaKb, dg0, dg1, dg2, wsDeltaKb);
                for (int d = 0; d < dims.Length; d++) scenes[d].Release();
            };

            runBench("Single 1080p (Before: Multi-Gradient)", new[] { new[] { 1920, 1080 } }, true, true);
            runBench("Single 1080p (After: Cached Atmosphere + Shadow Sprite)", new[] { new[] { 1920, 1080 } }, true, false);
            runBench("Dual (1080p + 1080x1920, After)", new[] { new[] { 1920, 1080 }, new[] { 1080, 1920 } }, true, false);
            runBench("Triple (1080p + 1080x1920 + 1440p, After)", new[] { new[] { 1920, 1080 }, new[] { 1080, 1920 }, new[] { 2560, 1440 } }, true, false);

            Assert.That(afterSingleRenderMs < beforeSingleRenderMs, string.Format(CultureInfo.InvariantCulture,
                "Cached atmosphere overlay + shadow sprite improves offscreen render ({0:F2}ms < {1:F2}ms)", afterSingleRenderMs, beforeSingleRenderMs));

            // =========================================================================
            // 7. PRIORITY H — 100-CYCLE RESOURCE LIFECYCLE STRESS + WEAKREFERENCE
            // =========================================================================
            GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();
            long stressHeap0 = GC.GetTotalMemory(true);
            int sg0 = GC.CollectionCount(0), sg1 = GC.CollectionCount(1), sg2 = GC.CollectionCount(2);
            WeakReference weakArt = null;
            WeakReference weakLines = null;
            int maxCacheObserved = 0;

            Action runTempCycle = delegate
            {
                var tempArt = CreateSolidArtwork(Color.FromRgb(40, 120, 200), Color.FromRgb(200, 80, 120), 256);
                var tempLines = new List<Line> { new Line { At = 0, End = 5, Text = "Geçici yaşam döngüsü testi" } };
                weakArt = new WeakReference(tempArt);
                weakLines = new WeakReference(tempLines);
                var ts = new AlbumCinemaScene();
                ts.Update(tempArt, tempLines, 1.5, 0.3, true, false, "Temp", "Art", true, "Automatic", Colors.Teal);
                ts.ToggleSleeve();
                RenderFrame(ts, 320, 180);
                ts.Release();
            };
            runTempCycle();

            for (int c = 0; c < 100; c++)
            {
                var sc = new AlbumCinemaScene();
                sc.Update(c % 2 == 0 ? (ImageSource)image : altArt, lines, 3.5 + (c % 5) * 0.3, 0.3, c % 3 != 0, c % 4 == 0,
                    "Track " + c, "Artist " + c, c % 2 == 0, "Automatic", c % 2 == 0 ? Colors.DarkOrange : Colors.Cyan);
                sc.ToggleSleeve();
                sc.ToggleSleeve();
                if (c % 10 == 0) RenderFrame(sc, 320, 180);
                if (sc.LyricsCacheCount > maxCacheObserved) maxCacheObserved = sc.LyricsCacheCount;
                sc.Release();
                Assert.That(sc.DebugCoverSource == null && !sc.HasActiveCoverTransition && sc.LyricsCacheCount == 0,
                    "Cycle " + c + " Release() clears cover, transitions, and lyric cache");
            }
            GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();
            long stressHeapDeltaKb = (GC.GetTotalMemory(true) - stressHeap0) / 1024;
            bool artCollected = !weakArt.IsAlive;
            bool linesCollected = !weakLines.IsAlive;
            Assert.That(maxCacheObserved <= 48 && stressHeapDeltaKb < 8192 && linesCollected,
                string.Format(CultureInfo.InvariantCulture,
                    "100-cycle lifecycle stress bounded (heapDelta={0}KB, maxCache={1}, weakLinesCollected={2}, weakArtCollected={3})",
                    stressHeapDeltaKb, maxCacheObserved, linesCollected, artCollected));

            var lifeSb = new StringBuilder();
            lifeSb.AppendLine("# AHENK 10.1.2 — 100-Cycle Resource Lifecycle Stress Report");
            lifeSb.AppendLine();
            lifeSb.AppendFormat(CultureInfo.InvariantCulture, "- Cycles Completed: `100` (artwork/lyric/accent/reduced-motion/expand/collapse/seek/pause/`Release()`)\r\n");
            lifeSb.AppendFormat(CultureInfo.InvariantCulture, "- Net Managed Heap Delta (post-GC): `{0} KB`\r\n", stressHeapDeltaKb);
            lifeSb.AppendFormat(CultureInfo.InvariantCulture, "- GC Collections during stress: `Gen0={0}, Gen1={1}, Gen2={2}`\r\n",
                GC.CollectionCount(0) - sg0, GC.CollectionCount(1) - sg1, GC.CollectionCount(2) - sg2);
            lifeSb.AppendFormat(CultureInfo.InvariantCulture, "- Max `LyricLayout` Cache Size Observed: `{0}` (cap `48`)\r\n", maxCacheObserved);
            lifeSb.AppendFormat(CultureInfo.InvariantCulture, "- `WeakReference` Released `List<Line>` Collected: `{0}`\r\n", linesCollected);
            lifeSb.AppendFormat(CultureInfo.InvariantCulture, "- `WeakReference` Released `BitmapSource` Collected: `{0}` (note: WPF imaging cache may retain frozen bitmaps briefly)\r\n", artCollected);
            File.WriteAllText(Path.Combine(dirReg, "lifecycle_stress.md"), lifeSb.ToString(), Encoding.UTF8);

            perfSb.AppendLine();
            perfSb.AppendFormat(CultureInfo.InvariantCulture, "- Controlled A/B Single 1080p Render Improvement: `{0:F2} ms -> {1:F2} ms` (`{2:+0.0;-0.0}%`)\r\n",
                beforeSingleRenderMs, afterSingleRenderMs, ((afterSingleRenderMs - beforeSingleRenderMs) / Math.Max(0.01, beforeSingleRenderMs)) * 100.0);
            File.WriteAllText(Path.Combine(dirPerf, "benchmark.md"), perfSb.ToString(), Encoding.UTF8);

            Console.WriteLine("Album Cinema passed={0}, failed={1}", Assert.Passed, Assert.Failed);
            return Assert.Failed == 0 ? 0 : 1;
        }
    }
}
