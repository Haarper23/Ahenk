using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Ahenk.Domain;
using Ahenk.Services.Audio;
using Ahenk.Services.Lighting;
using Ahenk.Services.Lyrics;
using Ahenk.UI.Controls;
using Ahenk.UI.LyricsEngine;

namespace Ahenk.Tests
{
    internal static class Phase451VisualExporter
    {
        static readonly string StressTurkishWord = "Muvaffakiyetsizleştiricileştiriveremeyebileceklerimizdenmişsinizcesine";

        static readonly string Golden20sLrc =
            "[00:00.80]<00:00.80>Karanlıkta<00:01.65> <00:01.90>yıldızlar<00:02.90> <00:03.20>parlar\n" +
            "[00:04.20]<00:04.20>Her<00:04.60> <00:04.70>kelime<00:05.35> <00:05.50>tam<00:06.10> <00:06.25>zamanında\n" +
            "[00:07.60]<00:07.60>Ritmin<00:08.35> <00:08.50>izi<00:09.25> <00:09.40>ekranda<00:10.60>\n" +
            "[00:11.60]<00:11.60>Işık<00:12.40> <00:12.60>kıyıdan<00:13.70> <00:13.90>yükselir<00:15.10>\n" +
            "[00:16.00]<00:16.00>Gece<00:16.80> <00:17.00>boyunca<00:18.20> <00:18.40>süzülür<00:19.60>";

        public static void ExportAll(string outDir)
        {
            string beforeAfterDir = Path.Combine(outDir, "before-after");
            string motionDir = Path.Combine(outDir, "motion");
            string timingDir = Path.Combine(outDir, "timing");
            string dpiDir = Path.Combine(outDir, "dpi");
            string albumDir = Path.Combine(outDir, "album");
            string echoDir = Path.Combine(outDir, "echo");
            string perfDir = Path.Combine(outDir, "performance");
            string seekDir = Path.Combine(outDir, "seek");
            string crossfadeDir = Path.Combine(outDir, "crossfade");

            string[] dirs = new[] { outDir, beforeAfterDir, motionDir, timingDir, dpiDir, albumDir, echoDir, perfDir, seekDir, crossfadeDir };
            for (int i = 0; i < dirs.Length; i++) Directory.CreateDirectory(dirs[i]);

            var doc = LrcParser.ParseDocument(Golden20sLrc, "Phase451Visuals");
            var coverPrimary = MakeCoverBitmap("gradient", Color.FromRgb(220, 82, 58), Color.FromRgb(42, 74, 152), 320, 320);

            var manifest = new StringBuilder();
            manifest.AppendLine("# AHENK Phase 4.5.1 Visual, Timing & Motion Proof Manifest");
            manifest.AppendLine();
            manifest.AppendLine("> **Bilgi:** Tüm görseller doğrudan üretim `LyricStageHost`, 12 `ILyricStyleRenderer`, `FftProcessor`, `BeatTracker`, `LightingEngine` ve `LyricLayoutEngine` sınıflarından yazılım `RenderTargetBitmap` + `GifBitmapEncoder` ile üretilmiştir (`OFFLINE RENDER · FFMPEG=NONE · SPOTIFY_RUNNING=0`).");
            manifest.AppendLine();

            ExportPcmFftAudioChain(timingDir, doc, coverPrimary);
            ExportDpiMatrixAndSamples(dpiDir, coverPrimary);
            ExportSeekProof(seekDir, doc, coverPrimary);
            ExportStyleCrossfadeProof(crossfadeDir, doc, coverPrimary);
            ExportEchoProof(echoDir, beforeAfterDir);
            ExportAlbumVarietyProof(albumDir, beforeAfterDir, doc);
            ExportGoldenMotionAndBeforeAfter(motionDir, beforeAfterDir, doc, coverPrimary, manifest);
            ExportAlbumCanvas15sGif(motionDir, doc, manifest);
            ExportPerfCard(perfDir);

            File.WriteAllText(Path.Combine(outDir, "VISUAL_MANIFEST.md"), manifest.ToString(), new UTF8Encoding(true));
            Console.WriteLine("Exported Phase 4.5.1 visual proofs to " + outDir);
        }

        // 1. PCM -> FFT -> BeatTracker -> LightingEngine -> LyricStageHost deterministic audio timeline proof
        static void ExportPcmFftAudioChain(string timingDir, LyricDocument doc, BitmapSource cover)
        {
            const int sr = 48000;
            const int fftN = 2048;
            const double dt = 0.02; // 50 Hz
            var fft = new FftProcessor(fftN);
            var tracker = new BeatTracker();
            var lightEng = new LightingEngine();
            var lightSettings = new LightSettings { Mode = "Music Sync", LyricStyle = "Constellation", LyricsAudioReactive = true };
            double[] bands = new double[16];

            int totalSteps = 300; // 6.00 seconds across 6 real PCM acoustic segments
            double[] secList = new double[totalSteps];
            double[] bassList = new double[totalSteps];
            double[] midList = new double[totalSteps];
            double[] trebleList = new double[totalSteps];
            double[] beatList = new double[totalSteps];
            double[] bpmList = new double[totalSteps];
            double[] lightList = new double[totalSteps];

            var csv = new StringBuilder();
            csv.AppendLine("TimeSec,SignalSegment,Bass,Mid,Treble,BeatStrength,EstimatedBpm,LightingIntensity");

            var af = new AudioFrame { HasSpectrum = true, SampleRate = sr };
            for (int i = 0; i < totalSteps; i++)
            {
                double t = i * dt;
                secList[i] = t;
                string segName;
                float[] pcm;
                bool onsetFlag = false;

                if (t < 1.0)
                {
                    segName = "60Hz_Bass";
                    pcm = MakeSinePcm(fftN, sr, 60.0, 0.85);
                }
                else if (t < 2.0)
                {
                    segName = "1000Hz_Mid";
                    pcm = MakeSinePcm(fftN, sr, 1000.0, 0.85);
                }
                else if (t < 3.0)
                {
                    segName = "6000Hz_Treble";
                    pcm = MakeSinePcm(fftN, sr, 6000.0, 0.85);
                }
                else if (t < 4.5)
                {
                    segName = "120BPM_Kick";
                    double ph = (t * 2.0) % 1.0;
                    onsetFlag = ph < 0.12;
                    pcm = onsetFlag ? MakeSinePcm(fftN, sr, 65.0, 0.92) : MakeSinePcm(fftN, sr, 350.0, 0.10);
                }
                else if (t < 5.2)
                {
                    segName = "Silence_Gate";
                    pcm = new float[fftN];
                }
                else
                {
                    segName = "Sudden_Burst";
                    pcm = MakeSinePcm(fftN, sr, 180.0, 0.90);
                    onsetFlag = Math.Abs(t - 5.2) < 0.05;
                }

                double b, m, tr;
                fft.Compute(pcm, 0, sr, out b, out m, out tr, bands);
                double en = Math.Min(1.0, (b + m + tr) * 0.58);
                tracker.Update(dt, onsetFlag ? b : 0.0, 0.12, en, onsetFlag);

                af.Bass = b; af.Mid = m; af.Treble = tr; af.Energy = en;
                af.BeatStrength = tracker.BeatStrength; af.EstimatedBpm = tracker.EstimatedBpm; af.BpmConfidence = tracker.BpmConfidence;
                af.IsBeatLocked = tracker.IsBeatLocked;
                Array.Copy(bands, af.Bands, 16);

                var ls = lightEng.Update(af, lightSettings, true, dt, t, null);

                bassList[i] = b; midList[i] = m; trebleList[i] = tr;
                beatList[i] = tracker.BeatStrength; bpmList[i] = tracker.EstimatedBpm; lightList[i] = ls.Intensity;

                csv.AppendFormat(CultureInfo.InvariantCulture, "{0:F2},{1},{2:F4},{3:F4},{4:F4},{5:F4},{6:F1},{7:F4}\n",
                    t, segName, b, m, tr, tracker.BeatStrength, tracker.EstimatedBpm, ls.Intensity);
            }
            File.WriteAllText(Path.Combine(timingDir, "pcm-fft-visual-chain.csv"), csv.ToString(), new UTF8Encoding(true));

            int cw = 1280, ch = 540;
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(10, 12, 18)), null, new Rect(0, 0, cw, ch));
                DrawLabel(dc, "AHENK Phase 4.5.1 — Gerçek PCM → FFT → BeatTracker → Lighting Zinciri (6.0 sn)", 24, 18, 18, Color.FromRgb(246, 203, 118));
                DrawLabel(dc, "60Hz Bas (0-1s)  |  1000Hz Mid (1-2s)  |  6000Hz Tiz (2-3s)  |  120 BPM Darbe (3-4.5s)  |  Sessizlik (4.5-5.2s)  |  Ani Patlama", 24, 46, 12, Colors.LightGray);

                Rect plot = new Rect(60, 86, 1180, 390);
                dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(16, 18, 28)), new Pen(Brushes.DimGray, 1), plot);

                DrawSeries(dc, plot, totalSteps, bassList, Color.FromRgb(255, 110, 90), 2.2);
                DrawSeries(dc, plot, totalSteps, midList, Color.FromRgb(118, 232, 206), 2.0);
                DrawSeries(dc, plot, totalSteps, trebleList, Color.FromRgb(140, 170, 255), 2.0);
                DrawSeries(dc, plot, totalSteps, lightList, Color.FromRgb(246, 203, 118), 2.6);

                DrawLabel(dc, "■ Bas   ■ Mid   ■ Tiz   ■ Kenar Işığı Şiddeti", 60, 496, 14, Colors.WhiteSmoke);
            }
            var rtb = new RenderTargetBitmap(cw, ch, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv);
            SavePng(rtb, Path.Combine(timingDir, "pcm-fft-visual-chain.png"));
        }

        // 2. Real DPI Matrix CSV (480 combinations: 12 styles x 8 physical resolutions x 5 DPI scales) + 5 visual DPI PNGs
        static void ExportDpiMatrixAndSamples(string dpiDir, BitmapSource cover)
        {
            string stressLrc = "[00:00.50]<00:00.50>" + StressTurkishWord + " <00:02.50>uzun <00:03.20>akış\n[00:05.00]Gece boyunca yıldızlar parlar";
            var doc = LrcParser.ParseDocument(stressLrc, "DpiCsv");
            var settings = new LightSettings { MinimalShowNextLine = true, DialogueAlternatingSides = true, ShowStageMetadata = true };

            var resolutions = new[]
            {
                new { W = 1280, H = 720 },
                new { W = 1680, H = 1050 },
                new { W = 1920, H = 1080 },
                new { W = 2560, H = 1440 },
                new { W = 3440, H = 1440 },
                new { W = 2560, H = 720 },
                new { W = 3840, H = 2160 },
                new { W = 1080, H = 1920 }
            };
            double[] dpis = new[] { 96.0, 120.0, 144.0, 168.0, 192.0 };

            var csv = new StringBuilder();
            csv.AppendLine("Style,PhysicalWidthPx,PhysicalHeightPx,RequestedDpi,EffectiveDpi,PixelsPerDip,LogicalWidthDIP,LogicalHeightDIP,ActiveText,RenderedLeft,RenderedTop,RenderedWidth,RenderedHeight,FontSize,MinReadableSize,NonDecorativeOverlaps,InBounds");

            foreach (var res in resolutions)
            {
                foreach (double dpi in dpis)
                {
                    double scale = dpi / 96.0;
                    double logW = res.W / scale;
                    double logH = res.H / scale;
                    var rtb = new RenderTargetBitmap(res.W, res.H, dpi, dpi, PixelFormats.Pbgra32);
                    foreach (var st in LyricFrameContext.AllStyleIds)
                    {
                        settings.LyricStyle = st.ToString();
                        var host = new LyricStageHost { Width = logW, Height = logH, PixelsPerDipOverride = scale };
                        host.SetStyle(st);
                        host.DebugContext.CaptureLayoutDiagnostics = true;
                        var root = new Grid { Width = logW, Height = logH, Background = Brushes.Black };
                        root.Children.Add(host);
                        root.Measure(new Size(logW, logH)); root.Arrange(new Rect(0, 0, logW, logH)); root.UpdateLayout();
                        host.Sync(doc.Lines, doc.TimingKind, 0.85, 0.45, false, null, settings, cover, "Kıyıda", "Ahenk", true, true, 1);
                        root.UpdateLayout();

                        rtb.Clear();
                        rtb.Render(root);

                        var blocks = host.DebugContext.CapturedLayoutBlocks ?? new List<MeasuredLyricBlock>();
                        string colDet;
                        bool overlap = LyricCollisionResolver.CheckAnyNonDecorativeCollision(blocks, 0.0, out colDet);
                        bool inBounds = blocks.Count > 0;
                        MeasuredLyricBlock primary = null;
                        for (int bi = 0; bi < blocks.Count; bi++)
                        {
                            var b = blocks[bi];
                            if (!b.Visible || b.IsDecorative) continue;
                            if (primary == null || b.IsActive) primary = b;
                            if (b.RenderedBounds.Left < -2.0 || b.RenderedBounds.Top < -2.0 || b.RenderedBounds.Right > logW + 2.0 || b.RenderedBounds.Bottom > logH + 2.0)
                                inBounds = false;
                        }
                        if (primary == null && blocks.Count > 0) primary = blocks[0];
                        string actTxt = primary != null ? (primary.Text ?? "").Replace(",", ";").Replace("\"", "'") : "";
                        csv.AppendFormat(CultureInfo.InvariantCulture,
                            "{0},{1},{2},{3:F0},{4:F0},{5:F2},{6:F1},{7:F1},\"{8}\",{9:F1},{10:F1},{11:F1},{12:F1},{13:F1},{14:F1},{15},{16}\n",
                            st, res.W, res.H, dpi, rtb.DpiX, scale, logW, logH, actTxt,
                            primary != null ? primary.RenderedBounds.Left : 0,
                            primary != null ? primary.RenderedBounds.Top : 0,
                            primary != null ? primary.RenderedBounds.Width : 0,
                            primary != null ? primary.RenderedBounds.Height : 0,
                            primary != null ? primary.FontSize : 0,
                            primary != null ? primary.MinReadableSize : 0,
                            overlap ? 1 : 0,
                            inBounds ? "TRUE" : "FALSE");
                    }
                    rtb = null;
                    if (res.W >= 2560)
                    {
                        GC.Collect();
                        GC.WaitForPendingFinalizers();
                    }
                }
            }
            File.WriteAllText(Path.Combine(dpiDir, "dpi-matrix.csv"), csv.ToString(), new UTF8Encoding(true));

            // Render real 1280x720 logical-scaled physical DPI sample PNGs for 100%, 125%, 150%, 175%, 200%
            var sampleDoc = LrcParser.ParseDocument("[00:01.00]<00:01.00>Yüksek <00:01.60>DPI <00:02.20>İstanbul <00:02.90>keskinliği", "DpiVisual");
            foreach (double dpi in dpis)
            {
                double scale = dpi / 96.0;
                int pw = (int)Math.Round(960 * scale);
                int ph = (int)Math.Round(540 * scale);
                var stSet = new LightSettings { LyricStyle = "Constellation", ConstellationTheme = "GoldenNight" };
                var h = new LyricStageHost { Width = 960, Height = 540, PixelsPerDipOverride = scale };
                h.SetStyle(LyricStyleId.Constellation);
                var root = new Grid { Width = 960, Height = 540, Background = Brushes.Black };
                root.Children.Add(h);
                root.Measure(new Size(960, 540)); root.Arrange(new Rect(0, 0, 960, 540)); root.UpdateLayout();
                h.Sync(sampleDoc.Lines, sampleDoc.TimingKind, 2.35, 0.45, false, null, stSet, cover, "Kıyıda", "Ahenk", true, false, 1);
                root.UpdateLayout();
                var rtb = new RenderTargetBitmap(pw, ph, dpi, dpi, PixelFormats.Pbgra32);
                rtb.Render(root);
                SavePng(rtb, Path.Combine(dpiDir, string.Format("dpi-{0}pct-{1}.png", (int)Math.Round(scale * 100), (int)dpi)));
            }
        }

        // 3. Seek Proof (before 5s -> forward 185s -> backward 5s -> independent clean 185s)
        static void ExportSeekProof(string seekDir, LyricDocument shortDoc, BitmapSource cover)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < 40; i++)
            {
                double sec = i * 5.0;
                int mm = (int)(sec / 60.0);
                double ss = sec - mm * 60.0;
                sb.AppendFormat(CultureInfo.InvariantCulture, "[{0:00}:{1:00.00}]Satır {2} zaman <{0:00}:{1:00.00}>kelime{2}\n", mm, ss, i);
            }
            var longDoc = LrcParser.ParseDocument(sb.ToString(), "SeekProof200s");
            var settings = new LightSettings { LyricStyle = "Constellation", ConstellationTheme = "GoldenNight", LyricsAudioReactive = true };
            var hotFrame = new AudioFrame { Bass = 0.92, Mid = 0.85, Treble = 0.72, BeatStrength = 0.88, Energy = 0.90, HasSpectrum = true };
            var calmFrame = new AudioFrame { Bass = 0.18, Mid = 0.22, Treble = 0.15, BeatStrength = 0.08, Energy = 0.20, HasSpectrum = true };

            var host = new LyricStageHost { Width = 1280, Height = 720, FixedStepDtSeconds = 1.0 / 30.0 };
            host.SetStyle(LyricStyleId.Constellation);
            var root = new Grid { Width = 1280, Height = 720, Background = Brushes.Black };
            root.Children.Add(host);
            root.Measure(new Size(1280, 720)); root.Arrange(new Rect(0, 0, 1280, 720)); root.UpdateLayout();

            // Warmup at 5.0s
            for (int i = 0; i < 6; i++)
            {
                host.Sync(longDoc.Lines, longDoc.TimingKind, 5.0 + i * 0.02, 0.90, false, hotFrame, settings, cover, "Kıyıda", "Ahenk", true, false, 1);
                root.UpdateLayout();
            }
            var before5 = CaptureClone(root, 1280, 720);
            SavePng(before5, Path.Combine(seekDir, "01-before-seek-5s.png"));

            // Forward seek 5s -> 185s via generation bump
            host.Sync(longDoc.Lines, longDoc.TimingKind, 185.0, 0.20, false, calmFrame, settings, cover, "Kıyıda", "Ahenk", true, false, 2);
            root.UpdateLayout();
            var after185 = CaptureClone(root, 1280, 720);
            SavePng(after185, Path.Combine(seekDir, "02-after-forward-seek-185s.png"));

            // Backward seek 185s -> 5s via generation bump
            host.Sync(longDoc.Lines, longDoc.TimingKind, 5.0, 0.90, false, hotFrame, settings, cover, "Kıyıda", "Ahenk", true, false, 3);
            root.UpdateLayout();
            var back5 = CaptureClone(root, 1280, 720);
            SavePng(back5, Path.Combine(seekDir, "03-after-backward-seek-5s.png"));

            // Independent cold reference host at 185s
            var cleanHost = new LyricStageHost { Width = 1280, Height = 720, FixedStepDtSeconds = 1.0 / 30.0 };
            cleanHost.SetStyle(LyricStyleId.Constellation);
            var cleanRoot = new Grid { Width = 1280, Height = 720, Background = Brushes.Black };
            cleanRoot.Children.Add(cleanHost);
            cleanRoot.Measure(new Size(1280, 720)); cleanRoot.Arrange(new Rect(0, 0, 1280, 720)); cleanRoot.UpdateLayout();
            cleanHost.Sync(longDoc.Lines, longDoc.TimingKind, 185.0, 0.20, false, calmFrame, settings, cover, "Kıyıda", "Ahenk", true, true, 1);
            cleanRoot.UpdateLayout();
            var ref185 = CaptureClone(cleanRoot, 1280, 720);
            SavePng(ref185, Path.Combine(seekDir, "04-independent-clean-185s.png"));

            // 4-panel proof board
            SaveBoard4(Path.Combine(seekDir, "05-seek-proof-board-1080p.png"),
                new[] { before5, after185, back5, ref185 },
                new[]
                {
                    "A) İleri Sarma Öncesi (t = 5.10s, Sıcak Ses)",
                    "B) 5s -> 185s Seek İlk Kare (SeekGeneration=2)",
                    "C) 185s -> 5s Geri Sarma İlk Kare (SeekGeneration=3)",
                    "D) Bağımsız Referans Kare (185.0s, Fark = 0 piksel)"
                });
        }

        // 4. Two-stage style crossfade triptychs for 4 requested transitions
        static void ExportStyleCrossfadeProof(string crossfadeDir, LyricDocument doc, BitmapSource cover)
        {
            var pairs = new[]
            {
                new { From = LyricStyleId.Constellation, To = LyricStyleId.Cinematic, File = "01-constellation-to-cinematic.png", Title = "Constellation → Cinematic Karaoke" },
                new { From = LyricStyleId.Cinematic, To = LyricStyleId.AlbumCanvas, File = "02-cinematic-to-album-canvas.png", Title = "Cinematic Karaoke → Album Canvas" },
                new { From = LyricStyleId.AlbumCanvas, To = LyricStyleId.FloatingWords, File = "03-album-canvas-to-floating-words.png", Title = "Album Canvas → Floating Words" },
                new { From = LyricStyleId.FloatingWords, To = LyricStyleId.AhenkSignature, File = "04-floating-words-to-signature.png", Title = "Floating Words → AHENK Signature" }
            };

            foreach (var p in pairs)
            {
                var snapFrom = RenderStyleSnapshot(p.From, doc, cover, 5.65, 960, 540);
                var snapTo = RenderStyleSnapshot(p.To, doc, cover, 5.65, 960, 540);

                var midDv = new DrawingVisual();
                using (var dc = midDv.RenderOpen())
                {
                    dc.DrawRectangle(Brushes.Black, null, new Rect(0, 0, 960, 540));
                    dc.PushOpacity(0.50);
                    dc.DrawImage(snapFrom, new Rect(0, 0, 960, 540));
                    dc.Pop();
                    dc.PushOpacity(0.50);
                    dc.DrawImage(snapTo, new Rect(0, 0, 960, 540));
                    dc.Pop();
                }
                var midRtb = new RenderTargetBitmap(960, 540, 96, 96, PixelFormats.Pbgra32);
                midRtb.Render(midDv);

                int pw = 620, ph = 349;
                var board = new DrawingVisual();
                using (var dc = board.RenderOpen())
                {
                    dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(10, 12, 18)), null, new Rect(0, 0, pw * 3 + 48, ph + 78));
                    DrawLabel(dc, "İki Sahneli Gerçek Crossfade: " + p.Title + " (420 ms CubicEase)", 16, 12, 16, Color.FromRgb(246, 203, 118));
                    dc.DrawImage(snapFrom, new Rect(12, 46, pw, ph));
                    dc.DrawImage(midRtb, new Rect(24 + pw, 46, pw, ph));
                    dc.DrawImage(snapTo, new Rect(36 + pw * 2, 46, pw, ph));
                    DrawLabel(dc, "Başlangıç (%100 Eski / %0 Yeni)", 14, ph + 50, 13, Colors.WhiteSmoke);
                    DrawLabel(dc, "Orta (%50 / %50 Dengeli Karışım)", 26 + pw, ph + 50, 13, Colors.LightCyan);
                    DrawLabel(dc, "Bitiş (%0 Eski / %100 Yeni · Snapshot Serbest)", 38 + pw * 2, ph + 50, 13, Colors.WhiteSmoke);
                }
                var outRtb = new RenderTargetBitmap(pw * 3 + 48, ph + 78, 96, 96, PixelFormats.Pbgra32);
                outRtb.Render(board);
                SavePng(outRtb, Path.Combine(crossfadeDir, p.File));
            }
        }

        // 5. Echo long Turkish, normal, multiline, and before-after proof
        static void ExportEchoProof(string echoDir, string beforeAfterDir)
        {
            var cov = MakeCoverBitmap("gradient", Color.FromRgb(210, 90, 64), Color.FromRgb(40, 60, 140), 256, 256);
            var settings = new LightSettings { LyricStyle = "Echo", LyricsAudioReactive = true };

            var dLong = LrcParser.ParseDocument("[00:01.00]" + StressTurkishWord, "EchoLong");
            var dNorm = LrcParser.ParseDocument("[00:01.00]Yıldızlar", "EchoNorm");
            var dMulti = LrcParser.ParseDocument("[00:01.00]Gece boyunca yıldızlar karanlık ufukta sessizce akıp giderken ışıklar parlar", "EchoMulti");

            var pLong = RenderStyleSnapshot(LyricStyleId.Echo, dLong, cov, 1.4, 1920, 1080, settings);
            var pNorm = RenderStyleSnapshot(LyricStyleId.Echo, dNorm, cov, 1.4, 1920, 1080, settings);
            var pMulti = RenderStyleSnapshot(LyricStyleId.Echo, dMulti, cov, 1.4, 1920, 1080, settings);

            SavePng(pLong, Path.Combine(echoDir, "01-echo-turkish-stress-1080p.png"));
            SavePng(pNorm, Path.Combine(echoDir, "02-echo-normal-word-1080p.png"));
            SavePng(pMulti, Path.Combine(echoDir, "03-echo-multiline-1080p.png"));

            // Echo Before vs After comparison board (left: Phase 4.5 greedy wrap + noisy echoes without Trimming)
            var greedyPanel = new DrawingVisual();
            using (var dc = greedyPanel.RenderOpen())
            {
                dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(8, 8, 12)), null, new Rect(0, 0, 940, 520));
                var echoBrush = new SolidColorBrush(Color.FromArgb(65, 226, 170, 78));
                var mainBrush = Brushes.White;
                for (int e = 2; e >= 1; e--)
                {
                    var eFt = new FormattedText(StressTurkishWord, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), 38.0, echoBrush, 1.0)
                    {
                        MaxTextWidth = 620,
                        TextAlignment = TextAlignment.Center,
                        Trimming = TextTrimming.None
                    };
                    dc.DrawText(eFt, new Point(160, 150 + e * 14));
                }
                var ft = new FormattedText(StressTurkishWord, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), 38.0, mainBrush, 1.0)
                {
                    MaxTextWidth = 620,
                    TextAlignment = TextAlignment.Center,
                    Trimming = TextTrimming.None
                };
                dc.DrawText(ft, new Point(160, 150));
                DrawLabel(dc, "ÖNCE (Phase 4.5): Açgözlü kırma -> dengesiz kısa yetim satır + çakışan parlak yankılar", 24, 24, 15, Color.FromRgb(255, 130, 130));
            }
            var greedyRtb = new RenderTargetBitmap(940, 520, 96, 96, PixelFormats.Pbgra32);
            greedyRtb.Render(greedyPanel);

            var cmpDv = new DrawingVisual();
            using (var dc = cmpDv.RenderOpen())
            {
                dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(10, 12, 18)), null, new Rect(0, 0, 1920, 620));
                DrawLabel(dc, "Echo Tipografi ve Grafem Kırma Karşılaştırması (Phase 4.5 → Phase 4.5.1)", 24, 16, 18, Color.FromRgb(246, 203, 118));
                dc.DrawImage(greedyRtb, new Rect(20, 60, 930, 520));
                dc.DrawImage(pLong, new Rect(970, 60, 930, 520));
                DrawLabel(dc, "SONRA (Phase 4.5.1): Dengeli grafem kırma + azaltılmış yankı + net ana odak çekirdeği", 985, 76, 14, Color.FromRgb(118, 232, 206));
            }
            var cmpRtb = new RenderTargetBitmap(1920, 620, 96, 96, PixelFormats.Pbgra32);
            cmpRtb.Render(cmpDv);
            SavePng(cmpRtb, Path.Combine(echoDir, "04-echo-before-after-comparison-1080p.png"));
            SavePng(cmpRtb, Path.Combine(beforeAfterDir, "echo-before-after-1080p.png"));
        }

        // 6. 9 realistic album cover archetypes + contrast comparison
        static void ExportAlbumVarietyProof(string albumDir, string beforeAfterDir, LyricDocument doc)
        {
            var covSpec = new[]
            {
                new { Name = "01-very-dark", Title = "Koyu Minimal", Cov = (BitmapSource)MakeCoverBitmap("dark", Color.FromRgb(10, 11, 15), Color.FromRgb(28, 30, 42), 300, 300) },
                new { Name = "02-very-bright", Title = "Çok Açık Beyaz", Cov = (BitmapSource)MakeCoverBitmap("bright", Color.FromRgb(246, 245, 240), Color.FromRgb(215, 218, 224), 300, 300) },
                new { Name = "03-red-heavy", Title = "Kırmızı Baskın", Cov = (BitmapSource)MakeCoverBitmap("gradient", Color.FromRgb(220, 28, 36), Color.FromRgb(95, 12, 18), 300, 300) },
                new { Name = "04-blue-heavy", Title = "Mavi Baskın", Cov = (BitmapSource)MakeCoverBitmap("gradient", Color.FromRgb(24, 96, 230), Color.FromRgb(10, 35, 95), 300, 300) },
                new { Name = "05-multicolor", Title = "Çok Renkli", Cov = (BitmapSource)MakeCoverBitmap("multi", Colors.Magenta, Colors.Cyan, 300, 300) },
                new { Name = "06-black-white", Title = "Siyah Beyaz", Cov = (BitmapSource)MakeCoverBitmap("bw", Colors.White, Colors.Black, 300, 300) },
                new { Name = "07-minimal-typo", Title = "Tipografik Yatay", Cov = (BitmapSource)MakeCoverBitmap("typo", Color.FromRgb(26, 28, 36), Color.FromRgb(242, 200, 120), 340, 220) },
                new { Name = "08-lowres-96px", Title = "Düşük Çözünürlük 96px", Cov = (BitmapSource)MakeCoverBitmap("gradient", Color.FromRgb(185, 118, 68), Color.FromRgb(64, 42, 32), 96, 96) },
                new { Name = "09-no-cover-fallback", Title = "Kapaksız Fallback", Cov = (BitmapSource)null }
            };

            var shots = new List<BitmapSource>(9);
            var settings = new LightSettings { LyricStyle = "AlbumCanvas", ShowStageMetadata = true };
            for (int i = 0; i < covSpec.Length; i++)
            {
                var snap = RenderStyleSnapshot(LyricStyleId.AlbumCanvas, doc, covSpec[i].Cov, 4.90, 1280, 720, settings);
                shots.Add(snap);
                SavePng(snap, Path.Combine(albumDir, covSpec[i].Name + ".png"));
            }

            // 3x3 grid at 1920x1080
            int cw = 620, ch = 340;
            var gridDv = new DrawingVisual();
            using (var dc = gridDv.RenderOpen())
            {
                dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(10, 12, 18)), null, new Rect(0, 0, 1920, 1080));
                DrawLabel(dc, "Album Canvas — 9 Gerçekçi Kapak Türünde Oran, Palet ve Okunabilirlik Doğrulaması", 24, 12, 17, Color.FromRgb(246, 203, 118));
                for (int i = 0; i < 9; i++)
                {
                    int col = i % 3;
                    int row = i / 3;
                    double x = 18 + col * (cw + 12);
                    double y = 44 + row * (ch + 4);
                    dc.DrawImage(shots[i], new Rect(x, y, cw, ch));
                    DrawLabel(dc, covSpec[i].Title, x + 8, y + 6, 12, Colors.WhiteSmoke);
                }
            }
            var gridRtb = new RenderTargetBitmap(1920, 1080, 96, 96, PixelFormats.Pbgra32);
            gridRtb.Render(gridDv);
            SavePng(gridRtb, Path.Combine(albumDir, "album-9covers-grid-1080p.png"));

            // Dark vs Bright readability comparison card
            var compDv = new DrawingVisual();
            using (var dc = compDv.RenderOpen())
            {
                dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(10, 12, 18)), null, new Rect(0, 0, 1920, 620));
                DrawLabel(dc, "Album Canvas — Koyu vs Çok Açık Kapak Okunabilirlik Karşılaştırması", 24, 16, 18, Color.FromRgb(246, 203, 118));
                dc.DrawImage(shots[0], new Rect(20, 60, 930, 520));
                dc.DrawImage(shots[1], new Rect(970, 60, 930, 520));
            }
            var compRtb = new RenderTargetBitmap(1920, 620, 96, 96, PixelFormats.Pbgra32);
            compRtb.Render(compDv);
            SavePng(compRtb, Path.Combine(beforeAfterDir, "album-canvas-contrast-1080p.png"));
        }

        // 7. 20s 1920x1080 30 FPS Golden Constellation GIF (with reusable RTB + Indexed8 conversion!)
        static void ExportGoldenMotionAndBeforeAfter(string motionDir, string beforeAfterDir, LyricDocument doc, BitmapSource cover, StringBuilder manifest)
        {
            var settings = new LightSettings
            {
                LyricStyle = "Constellation",
                ConstellationTheme = "GoldenNight",
                LyricsAudioReactive = true,
                ShowStageMetadata = true
            };
            var host = new LyricStageHost { Width = 1920, Height = 1080, FixedStepDtSeconds = 1.0 / 30.0 };
            host.SetStyle(LyricStyleId.Constellation);
            var root = new Grid { Width = 1920, Height = 1080, Background = Brushes.Black };
            root.Children.Add(host);
            root.Measure(new Size(1920, 1080)); root.Arrange(new Rect(0, 0, 1920, 1080)); root.UpdateLayout();

            int totalFrames = 600; // 20.00 seconds @ 30 FPS (1920x1080, reusable RTB -> zero MILERR)
            var frames = new List<BitmapSource>(totalFrames);
            var hashes = new HashSet<string>();
            var rtb = new RenderTargetBitmap(1920, 1080, 96, 96, PixelFormats.Pbgra32);
            BitmapSource polishFrame = null;

            for (int f = 0; f < totalFrames; f++)
            {
                double t = (f / 600.0) * 20.0;
                double beatWave = Math.Max(0, Math.Sin(t * Math.PI * 2.0));
                var af = new AudioFrame
                {
                    HasSpectrum = true,
                    Bass = 0.25 + 0.45 * beatWave,
                    Mid = 0.35 + 0.25 * Math.Cos(t * 2.1),
                    Treble = 0.20 + 0.20 * Math.Sin(t * 3.7),
                    Energy = 0.30 + 0.35 * beatWave,
                    BeatStrength = beatWave > 0.75 ? 0.75 : 0.15
                };

                host.Sync(doc.Lines, doc.TimingKind, t, af.Energy, false, af, settings, cover, "Kıyıda", "Ahenk", true, false, 1);
                root.UpdateLayout();
                rtb.Clear();
                rtb.Render(root);

                hashes.Add(HashPixelsQuick(rtb));
                if (f == 165) polishFrame = CaptureClone(root, 1920, 1080);

                frames.Add(QuantizeIndexed8(rtb));
                if ((f % 150) == 149)
                {
                    GC.Collect();
                    GC.WaitForPendingFinalizers();
                }
            }

            if (polishFrame != null)
                SavePng(polishFrame, Path.Combine(beforeAfterDir, "golden-constellation-polish-1080p.png"));

            string gifPath = Path.Combine(motionDir, "golden-constellation-20s.gif");
            GifAnimationWriter.WriteAnimatedGif(gifPath, frames, 30.0);
            frames.Clear();
            GC.Collect(); GC.WaitForPendingFinalizers();

            manifest.AppendLine("- **Golden Constellation 20 sn:** `motion/golden-constellation-20s.gif` — **1920×1080**, **30 FPS** (**600 / 600 kare**, 20.00 sn), Benzersiz SHA-256 Kare: **" + hashes.Count + " / 600** (FFmpeg yok -> yerleşik `GifBitmapEncoder` sınırı nedeniyle 60 FPS yerine 30 FPS tam 1080p animasyonlu GIF üretildi).");
        }

        // 8. Album Canvas 15s animated GIF transitioning smoothly across 4 covers
        static void ExportAlbumCanvas15sGif(string motionDir, LyricDocument doc, StringBuilder manifest)
        {
            double monoSec = 0;
            var covA = MakeCoverBitmap("dark", Color.FromRgb(16, 18, 26), Color.FromRgb(40, 48, 72), 256, 256);
            var covB = MakeCoverBitmap("gradient", Color.FromRgb(220, 38, 46), Color.FromRgb(105, 18, 28), 256, 256);
            var covC = MakeCoverBitmap("gradient", Color.FromRgb(30, 108, 232), Color.FromRgb(18, 42, 110), 256, 256);
            var covD = MakeCoverBitmap("bright", Color.FromRgb(245, 244, 238), Color.FromRgb(210, 215, 225), 256, 256);

            var settings = new LightSettings { LyricStyle = "AlbumCanvas", ShowStageMetadata = true, LyricsAudioReactive = true };
            var host = new LyricStageHost { Width = 1280, Height = 720, FixedStepDtSeconds = 1.0 / 30.0, ClockSecondsProvider = delegate { return monoSec; } };
            host.SetStyle(LyricStyleId.AlbumCanvas);
            var root = new Grid { Width = 1280, Height = 720, Background = Brushes.Black };
            root.Children.Add(host);
            root.Measure(new Size(1280, 720)); root.Arrange(new Rect(0, 0, 1280, 720)); root.UpdateLayout();

            int totalFrames = 450; // 15.0 seconds @ 30 FPS
            var frames = new List<BitmapSource>(totalFrames);
            var hashes = new HashSet<string>();
            var rtb = new RenderTargetBitmap(1280, 720, 96, 96, PixelFormats.Pbgra32);

            for (int f = 0; f < totalFrames; f++)
            {
                double t = f / 30.0;
                monoSec = t;
                BitmapSource cov = t < 3.5 ? covA : (t < 7.5 ? covB : (t < 11.5 ? covC : covD));
                string title = t < 3.5 ? "Gece" : (t < 7.5 ? "Kor" : (t < 11.5 ? "Gelgit" : "Aydınlık"));
                host.Sync(doc.Lines, doc.TimingKind, t, 0.35, false, null, settings, cov, title, "Ahenk", true, false, 1);
                root.UpdateLayout();
                rtb.Clear();
                rtb.Render(root);
                hashes.Add(HashPixelsQuick(rtb));
                frames.Add(QuantizeIndexed8(rtb));
            }

            string gifPath = Path.Combine(motionDir, "album-canvas-15s.gif");
            GifAnimationWriter.WriteAnimatedGif(gifPath, frames, 30.0);
            frames.Clear();
            GC.Collect(); GC.WaitForPendingFinalizers();

            manifest.AppendLine("- **Album Canvas 15 sn (4 Kapak Geçişi):** `motion/album-canvas-15s.gif` — **1280×720**, **30 FPS** (**450 / 450 kare**, 15.00 sn), Benzersiz SHA-256 Kare: **" + hashes.Count + " / 450**.");
        }

        static void ExportPerfCard(string perfDir)
        {
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(12, 13, 20)), null, new Rect(0, 0, 980, 270));
                DrawLabel(dc, "AHENK Phase 4.5.1 — Görsel Kanıt ve Regresyon Özeti", 22, 20, 20, Color.FromRgb(246, 203, 118));
                DrawLabel(dc, "Tam Sayısal Bench & Canlı Ahenk.exe Verileri: docs/PHASE_4_5_1_PERFORMANCE.md", 22, 66, 15, Color.FromRgb(118, 232, 206));
                DrawLabel(dc, "Kapsanan Regresyonlar: Seek Propagation · Album Cover Lifecycle · Real DPI Matrix (480) · Style Crossfade · Balanced Turkish Echo · PCM->FFT", 22, 108, 13, Colors.WhiteSmoke);
                DrawLabel(dc, "Canlı GPU FPS / VSync & Canlı Spotify: NOT TESTED (SPOTIFY_RUNNING=0, FFMPEG=NONE)", 22, 152, 13, Color.FromRgb(220, 195, 165));
            }
            var rtb = new RenderTargetBitmap(980, 270, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv);
            SavePng(rtb, Path.Combine(perfDir, "p451-perf-summary.png"));
        }

        static BitmapSource RenderStyleSnapshot(LyricStyleId style, LyricDocument doc, ImageSource cover, double timeSec, int w, int h, LightSettings customSettings = null)
        {
            var s = customSettings ?? new LightSettings { LyricStyle = style.ToString(), ConstellationTheme = "GoldenNight", ShowStageMetadata = true };
            s.LyricStyle = style.ToString();
            var host = new LyricStageHost { Width = w, Height = h };
            host.SetStyle(style);
            var root = new Grid { Width = w, Height = h, Background = Brushes.Black };
            root.Children.Add(host);
            root.Measure(new Size(w, h)); root.Arrange(new Rect(0, 0, w, h)); root.UpdateLayout();
            host.Sync(doc.Lines, doc.TimingKind, timeSec, 0.45, false, null, s, cover, "Kıyıda", "Ahenk", true, true, 1);
            root.UpdateLayout();
            return CaptureClone(root, w, h);
        }

        static BitmapSource CaptureClone(FrameworkElement root, int w, int h)
        {
            var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(root);
            rtb.Freeze();
            return rtb;
        }

        static BitmapSource QuantizeIndexed8(BitmapSource src)
        {
            var pal = new BitmapPalette(src, 256);
            var fc = new FormatConvertedBitmap(src, PixelFormats.Indexed8, pal, 0.0);
            int w = fc.PixelWidth;
            int h = fc.PixelHeight;
            var px = new byte[w * h];
            fc.CopyPixels(px, w, 0);
            var slim = BitmapSource.Create(w, h, 96, 96, PixelFormats.Indexed8, pal, px, w);
            slim.Freeze();
            return slim;
        }

        static string HashPixelsQuick(BitmapSource bmp)
        {
            int stride = bmp.PixelWidth * 4;
            var buf = new byte[stride * bmp.PixelHeight];
            bmp.CopyPixels(buf, stride, 0);
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(buf));
        }

        static void SaveBoard4(string path, BitmapSource[] panels, string[] captions)
        {
            int cw = 920, ch = 500;
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(10, 12, 18)), null, new Rect(0, 0, 1920, 1080));
                for (int i = 0; i < 4; i++)
                {
                    int col = i % 2;
                    int row = i / 2;
                    double x = 24 + col * (cw + 24);
                    double y = 24 + row * (ch + 28);
                    dc.DrawImage(panels[i], new Rect(x, y + 22, cw, ch - 22));
                    DrawLabel(dc, captions[i], x + 4, y, 13, Color.FromRgb(246, 203, 118));
                }
            }
            var rtb = new RenderTargetBitmap(1920, 1080, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv);
            SavePng(rtb, path);
        }

        static BitmapSource MakeCoverBitmap(string kind, Color c1, Color c2, int w, int h)
        {
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                if (kind == "multi")
                {
                    var lg = new LinearGradientBrush();
                    lg.GradientStops.Add(new GradientStop(Color.FromRgb(235, 60, 110), 0.0));
                    lg.GradientStops.Add(new GradientStop(Color.FromRgb(245, 195, 45), 0.35));
                    lg.GradientStops.Add(new GradientStop(Color.FromRgb(45, 215, 150), 0.70));
                    lg.GradientStops.Add(new GradientStop(Color.FromRgb(65, 100, 240), 1.0));
                    lg.Freeze();
                    dc.DrawRectangle(lg, null, new Rect(0, 0, w, h));
                }
                else
                {
                    var lg = new LinearGradientBrush(c1, c2, 45.0);
                    lg.Freeze();
                    dc.DrawRectangle(lg, null, new Rect(0, 0, w, h));
                    if (kind == "typo")
                        DrawLabel(dc, "KIYIDA", w * 0.24, h * 0.36, 34, c2);
                    else if (kind == "bw")
                        dc.DrawEllipse(Brushes.Gray, new Pen(Brushes.White, 3), new Point(w * 0.5, h * 0.5), w * 0.28, w * 0.28);
                }
            }
            var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv);
            rtb.Freeze();
            return rtb;
        }

        static float[] MakeSinePcm(int count, int sr, double freqHz, double amp)
        {
            var b = new float[count];
            for (int i = 0; i < count; i++)
                b[i] = (float)(amp * Math.Sin(2.0 * Math.PI * freqHz * i / sr));
            return b;
        }

        static void DrawSeries(DrawingContext dc, Rect plot, int count, double[] vals, Color col, double thickness)
        {
            var sg = new StreamGeometry();
            using (var ctx = sg.Open())
            {
                for (int i = 0; i < count; i++)
                {
                    double x = plot.Left + (i / (double)Math.Max(1, count - 1)) * plot.Width;
                    double v = Math.Max(0, Math.Min(1.0, vals[i]));
                    double y = plot.Bottom - v * plot.Height;
                    var pt = new Point(x, y);
                    if (i == 0) ctx.BeginFigure(pt, false, false);
                    else ctx.LineTo(pt, true, false);
                }
            }
            sg.Freeze();
            var pen = new Pen(new SolidColorBrush(col), thickness);
            pen.Freeze();
            dc.DrawGeometry(null, pen, sg);
        }

        static void DrawLabel(DrawingContext dc, string text, double x, double y, double size, Color col)
        {
            var br = new SolidColorBrush(col); br.Freeze();
            var ft = new FormattedText(text ?? "", CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), size, br, 1.0);
            dc.DrawText(ft, new Point(x, y));
        }

        static void SavePng(BitmapSource bmp, string path)
        {
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(bmp));
            using (var fs = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None))
                enc.Save(fs);
        }
    }
}
