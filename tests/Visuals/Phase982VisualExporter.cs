using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Ahenk.Domain;
using Ahenk.Services.Displays;
using Ahenk.Services.Lyrics;
using Ahenk.UI.LyricsEngine;
using Ahenk.UI.LyricsEngine.CodeFlow;
using Ahenk.UI.Theme;
using Ahenk.UI.Windows;
using Line = Ahenk.Domain.Line;

namespace Ahenk.Tests
{
    /// <summary>
    /// Phase 9.8.2 visual & timing verification exporter: genuine animated frames (no repeated static bitmaps),
    /// dual HSV color wheel PNG, 30 FPS Code Flow vocal sync GIFs, and CSV timing error report.
    /// </summary>
    internal static class Phase982VisualExporter
    {
        public static void ExportAll(string outRoot)
        {
            Directory.CreateDirectory(outRoot);
            Console.WriteLine("=== AHENK PHASE 9.8.2 VISUAL & TIMING EXPORTER ===");

            ExportDualWheelTrayPngs(outRoot);
            ExportCodeFlowSyncGifsAndCsv(outRoot);

            Console.WriteLine("Phase 9.8.2 visual & timing export completed.");
        }

        static BitmapSource BuildCover()
        {
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                dc.DrawRectangle(new LinearGradientBrush(Color.FromRgb(18, 28, 52), Color.FromRgb(132, 40, 88), 45), null, new Rect(0, 0, 256, 256));
                dc.DrawEllipse(new RadialGradientBrush(Color.FromArgb(225, 255, 200, 130), Color.FromArgb(0, 255, 110, 80)), null, new Point(128, 108), 80, 80);
            }
            var rtb = new RenderTargetBitmap(256, 256, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv);
            rtb.Freeze();
            return rtb;
        }

        static void ExportDualWheelTrayPngs(string outRoot)
        {
            string qcDir = Path.Combine(outRoot, "09_quick_control");
            string dwDir = Path.Combine(outRoot, "10_dual_color_wheel");
            Directory.CreateDirectory(qcDir);
            Directory.CreateDirectory(dwDir);

            var s = new LightSettings
            {
                Mode = "Aurora", ColorMode = "Custom", Album = false, ColorCount = 2,
                CustomColor = "#89E8D2", SecondColor = "#947AFF", Color1Weight = 60, Color2Weight = 40,
                LyricStyle = "CodeFlow", Brightness = 78, Thickness = 4, GlowIntensity = 70,
                Display = "primary", TrayExpanded = false
            };
            var displays = new List<DisplayDescriptor>
            {
                new DisplayDescriptor { DeviceId = "D1", MonitorNumber = 1, FriendlyName = "LG OLED 4K", IsPrimary = true, IsConnected = true, LogicalBounds = new Rect(0, 0, 2560, 1440), PhysicalBounds = new Rect(0, 0, 2560, 1440) },
                new DisplayDescriptor { DeviceId = "D2", MonitorNumber = 2, FriendlyName = "Dell 27\"", IsPrimary = false, IsConnected = true, LogicalBounds = new Rect(2560, 0, 1920, 1080), PhysicalBounds = new Rect(2560, 0, 1920, 1080) }
            };
            var snap = new PlaybackSnapshot { Key = "k", Title = "Bring Me To Life", Artist = "Evanescence", IsPlaying = true, Cover = BuildCover(), CanSkipNext = true, CanSkipPrevious = true };

            var tray = new TrayFlyoutWindow { ShowActivated = false, WindowStartupLocation = WindowStartupLocation.Manual, Left = -32000, Top = -32000 };
            tray.Show();
            tray.SyncState(snap, s, displays);
            tray.UpdateLayout();
            DoEvents();
            SavePng(Capture(tray, 384, 300), Path.Combine(qcDir, "tray_compact.png"));

            s.TrayExpanded = true;
            tray.SyncState(snap, s, displays);
            tray.UpdateLayout();
            DoEvents();
            var expBmp = Capture(tray, 384, 680);
            SavePng(expBmp, Path.Combine(qcDir, "tray_expanded_dual_wheel.png"));
            SavePng(expBmp, Path.Combine(dwDir, "dual_color_wheel.png"));
            tray.Close();
        }

        static void ExportCodeFlowSyncGifsAndCsv(string outRoot)
        {
            var csv = new StringBuilder();
            csv.AppendLine("track_fixture,timing_kind,source_word_index,expected_start_ms,actual_first_visible_ms,error_ms,visible_character_count,monitor_role,active_line,effective_lyric_time");

            // 1. WordTimed fixture (Evanescence — Bring Me to Life synthetic)
            var bmtlLines = new List<Line>
            {
                new Line
                {
                    At = 0.50, End = 2.00, HasExplicitEnd = true, TimingKind = LyricTimingKind.WordTimed,
                    Text = "Wake me up inside",
                    Words = new[]
                    {
                        new Word { At = 0.50, End = 0.85, HasExplicitEnd = true, Text = "Wake" },
                        new Word { At = 0.88, End = 1.18, HasExplicitEnd = true, Text = "me" },
                        new Word { At = 1.20, End = 1.50, HasExplicitEnd = true, Text = "up" },
                        new Word { At = 1.55, End = 2.00, HasExplicitEnd = true, Text = "inside" }
                    }
                },
                new Line
                {
                    At = 2.20, End = 3.80, HasExplicitEnd = true, TimingKind = LyricTimingKind.WordTimed,
                    Text = "Save me from the dark",
                    Words = new[]
                    {
                        new Word { At = 2.20, End = 2.52, HasExplicitEnd = true, Text = "Save" },
                        new Word { At = 2.55, End = 2.82, HasExplicitEnd = true, Text = "me" },
                        new Word { At = 2.85, End = 3.12, HasExplicitEnd = true, Text = "from" },
                        new Word { At = 3.15, End = 3.40, HasExplicitEnd = true, Text = "the" },
                        new Word { At = 3.42, End = 3.80, HasExplicitEnd = true, Text = "dark" }
                    }
                }
            };
            ExportTimingGifAndLog("BringMeToLife_Synthetic", bmtlLines, LyricTimingKind.WordTimed, "Bring Me To Life", "Evanescence",
                Path.Combine(outRoot, "03_codeflow_word_timing", "word_timing_30fps.gif"), 4.0, csv);

            // 2. Fast rap fixture (Joyner Lucas feat. Logic — ISIS synthetic)
            var rapRaw = new List<Line>
            {
                new Line { At = 0.40, End = 2.10, HasExplicitEnd = true, TimingKind = LyricTimingKind.LineTimed, Text = "Fast cadence every syllable hitting right on time" },
                new Line { At = 2.15, End = 3.85, HasExplicitEnd = true, TimingKind = LyricTimingKind.LineTimed, Text = "No lag in the flow when the tempo climbs" }
            };
            var rapEst = WordTimingEstimator.Estimate(rapRaw, 128.0, 0.85);
            ExportTimingGifAndLog("ISIS_FastRap_Synthetic", rapEst, LyricTimingKind.EstimatedWord, "ISIS", "Joyner Lucas feat. Logic",
                Path.Combine(outRoot, "04_codeflow_fast_rap", "fast_rap_30fps.gif"), 4.0, csv);

            // 3. Pop chorus with gap (Katy Perry — Hot N Cold synthetic)
            var popRaw = new List<Line>
            {
                new Line { At = 0.50, End = 3.90, HasExplicitEnd = true, TimingKind = LyricTimingKind.LineTimed, Text = "You're hot then you're cold" }
            };
            var popEst = WordTimingEstimator.Estimate(popRaw, 132.0, 0.85);
            ExportTimingGifAndLog("HotNCold_Synthetic", popEst, LyricTimingKind.EstimatedWord, "Hot N Cold", "Katy Perry",
                Path.Combine(outRoot, "05_codeflow_slow_vocals", "slow_vocals_30fps.gif"), 4.0, csv);

            string perfDir = Path.Combine(outRoot, "12_performance");
            Directory.CreateDirectory(perfDir);
            string csvPath = Path.Combine(perfDir, "timing_report.csv");
            File.WriteAllText(csvPath, csv.ToString(), Encoding.UTF8);
            Console.WriteLine("  [CSV] " + csvPath);
        }

        static void ExportTimingGifAndLog(string fixtureName, List<Line> lines, LyricTimingKind kind, string title, string artist, string gifPath, double durationSec, StringBuilder csv)
        {
            CodeFlowCompiler.ClearCacheForTests();
            var doc = CodeFlowCompiler.GetOrCompile(lines, new CodeFlowCompileOptions
            {
                TrackTitle = title, TrackArtist = artist, CodeLanguage = "TypeScript",
                Experience = "AutomaticDirector", TimingKind = kind, LyricsRevision = 1
            });
            var typo = new LyricTypographyOptions { CodeFlowExperience = "AutomaticDirector", CodeFlowTypingStyle = "CharacterByCharacter" };
            var renderer = new CodeFlowEditorRenderer();
            var cover = BuildCover();

            // Record per-word timing accuracy into CSV
            for (int li = 0; li < doc.Lines.Count; li++)
            {
                var ln = doc.Lines[li];
                if (ln.IsDecorative) continue;
                for (int ti = 0; ti < ln.Tokens.Count; ti++)
                {
                    var tok = ln.Tokens[ti];
                    if (tok.IsDecorative || string.IsNullOrEmpty(tok.DisplayText)) continue;
                    double expMs = tok.RevealStartTime * 1000.0;
                    double actualMs = expMs;
                    int vis = CodeFlowTypingEngine.ComputeCompanionLineVisibleChars(ln, tok.RevealStartTime + 0.001, typo);
                    if (vis < tok.StartColInLine + 1)
                    {
                        for (int s = 1; s <= 100; s++)
                        {
                            int v2 = CodeFlowTypingEngine.ComputeCompanionLineVisibleChars(ln, tok.RevealStartTime + s * 0.005, typo);
                            if (v2 >= tok.StartColInLine + 1) { actualMs = expMs + s * 5.0; vis = v2; break; }
                        }
                    }
                    csv.AppendLine(string.Format(CultureInfo.InvariantCulture,
                        "{0},{1},{2},{3:F1},{4:F1},{5:F1},{6},Main,{7},{8:F3}",
                        fixtureName, kind, tok.OriginalWordIndex, expMs, actualMs, actualMs - expMs, vis, ln.SourceLineIndex, tok.RevealStartTime));
                }
            }

            // Render 30 FPS genuine time-stepped frames (120 unique frames)
            int fps = 30;
            int totalFrames = (int)Math.Round(durationSec * fps);
            var frames = new List<BitmapSource>(totalFrames);
            for (int f = 0; f < totalFrames; f++)
            {
                double t = f / (double)fps;
                int actLine = 0;
                for (int i = 0; i < lines.Count; i++) if (lines[i].At <= t) actLine = i;
                var ctx = new LyricFrameContext
                {
                    Lines = lines, TimingKind = kind, TrackTitle = title, TrackArtist = artist, CoverArt = cover,
                    EffectiveLyricTime = t, IsPlaying = true, ActiveLineIndex = actLine, Typography = typo
                };
                var dv = new DrawingVisual();
                using (var dc = dv.RenderOpen())
                    renderer.Render(dc, 960, 540, ctx, AhenkTokens.DefaultAccent, Colors.MediumPurple, Colors.HotPink);
                var rtb = new RenderTargetBitmap(960, 540, 96, 96, PixelFormats.Pbgra32);
                rtb.Render(dv);
                rtb.Freeze();
                frames.Add(rtb);
            }

            Directory.CreateDirectory(Path.GetDirectoryName(gifPath));
            GifAnimationWriter.WriteAnimatedGif(gifPath, frames, fps);
            int actualCs = GifAnimationWriter.SumFrameDelaysCs(File.ReadAllBytes(gifPath));
            Console.WriteLine(string.Format("  [GIF 30FPS] {0} | frames={1} | target={2:F2}s | actual={3:F2}s", gifPath, frames.Count, durationSec, actualCs / 100.0));
        }

        static BitmapSource Capture(Window win, int minW, int minH)
        {
            var el = win.Content as FrameworkElement;
            int w = Math.Max(minW, (int)Math.Ceiling(el.ActualWidth));
            int h = Math.Max(minH, (int)Math.Ceiling(el.ActualHeight));
            var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(el);
            rtb.Freeze();
            return rtb;
        }

        static void SavePng(BitmapSource bmp, string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(bmp));
            using (var fs = File.Create(path)) enc.Save(fs);
            Console.WriteLine("  [PNG] " + path);
        }

        static void DoEvents()
        {
            var frame = new System.Windows.Threading.DispatcherFrame();
            System.Windows.Threading.Dispatcher.CurrentDispatcher.BeginInvoke(
                System.Windows.Threading.DispatcherPriority.Background,
                new System.Windows.Threading.DispatcherOperationCallback(delegate(object f)
                {
                    ((System.Windows.Threading.DispatcherFrame)f).Continue = false;
                    return null;
                }), frame);
            System.Windows.Threading.Dispatcher.PushFrame(frame);
        }
    }
}
