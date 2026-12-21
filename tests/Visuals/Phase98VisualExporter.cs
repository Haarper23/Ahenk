using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Ahenk.Domain;
using Ahenk.Services.Displays;
using Ahenk.Services.Lighting;
using Ahenk.UI.LyricsEngine;
using Ahenk.UI.LyricsEngine.CodeFlow;
using Ahenk.UI.Theme;
using Ahenk.UI.Windows;
using Line = Ahenk.Domain.Line;

namespace Ahenk.Tests
{
    /// <summary>
    /// Phase 9.8 production UI & Code Flow visual exporter (real WPF production controls, zero mockups).
    /// </summary>
    internal static class Phase98VisualExporter
    {
        public static void ExportAll(string outRoot)
        {
            Directory.CreateDirectory(outRoot);
            Console.WriteLine("=== AHENK PHASE 9.8 VISUAL EXPORTER ===");
            Console.WriteLine("Output: " + outRoot);

            ExportStudioPages(outRoot);
            ExportQuickControls(outRoot);
            ExportCodeFlowNoSpoilerProof(outRoot);

            Console.WriteLine("Phase 9.8 visual export completed.");
        }

        static BitmapSource BuildSampleCoverArt()
        {
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                var bg = new LinearGradientBrush(Color.FromRgb(18, 28, 52), Color.FromRgb(126, 42, 92), 45);
                dc.DrawRectangle(bg, null, new Rect(0, 0, 320, 320));
                var sun = new RadialGradientBrush(Color.FromArgb(220, 255, 198, 130), Color.FromArgb(0, 255, 120, 90));
                dc.DrawEllipse(sun, null, new Point(160, 125), 95, 95);
                dc.DrawRectangle(new SolidColorBrush(Color.FromArgb(140, 10, 12, 22)), null, new Rect(0, 210, 320, 110));
            }
            var rtb = new RenderTargetBitmap(320, 320, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv);
            rtb.Freeze();
            return rtb;
        }

        static void ExportStudioPages(string outRoot)
        {
            var settings = new LightSettings
            {
                Mode = "Aurora",
                LyricStyle = "CodeFlow",
                LightsEnabled = true,
                WordsEnabled = true,
                RightPanelOpen = true,
                Brightness = 82,
                Thickness = 4,
                GlowIntensity = 78
            };
            var sceneStore = new SceneStore();
            var displays = new List<DisplayDescriptor>
            {
                new DisplayDescriptor { DeviceId = "D1", MonitorNumber = 1, FriendlyName = "Dell 27\" 1080p", IsConnected = true, PhysicalBounds = new Rect(-1920, 0, 1920, 1080), LogicalBounds = new Rect(-1920, 0, 1920, 1080), WorkingArea = new Rect(-1920, 0, 1920, 1040), DpiScale = 1.0, IsPrimary = false },
                new DisplayDescriptor { DeviceId = "D2", MonitorNumber = 2, FriendlyName = "LG OLED 4K (Birincil)", IsConnected = true, PhysicalBounds = new Rect(0, 0, 3200, 1800), LogicalBounds = new Rect(0, 0, 2560, 1440), WorkingArea = new Rect(0, 0, 2560, 1400), DpiScale = 1.25, IsPrimary = true },
                new DisplayDescriptor { DeviceId = "D3", MonitorNumber = 3, FriendlyName = "Portrait Side", IsConnected = true, IsPortrait = true, PhysicalBounds = new Rect(3200, 0, 1080, 1920), LogicalBounds = new Rect(2560, 0, 1080, 1920), WorkingArea = new Rect(2560, 0, 1080, 1880), DpiScale = 1.0, IsPrimary = false }
            };
            var topo = DisplayTopology.BuildLayout(displays, new[] { "D1", "D2", "D3" }, "Compact", "Center", 0, "HideBehindBezel", "OuterPerimeter");
            var cover = BuildSampleCoverArt();

            var studio = new StudioWindow(settings);
            studio.ShowActivated = false;
            studio.WindowStartupLocation = WindowStartupLocation.Manual;
            studio.Left = -32000;
            studio.Top = -32000;
            studio.Width = 1440;
            studio.Height = 900;
            studio.Show();

            studio.RefreshScenes(sceneStore.GetAll(), "theme-aurora");
            studio.RefreshDisplayTopology(topo, false, settings);
            bool prevReduced = settings.ReducedMotion;
            settings.ReducedMotion = true;
            studio.SetCover(cover);
            settings.ReducedMotion = prevReduced;
            studio.SetSongText("Gece Yarısı Yankısı · AHENK Studio");
            studio.SetStatus("Kelime senkronlu · Phase 9.8");
            studio.SetPalette(Color.FromRgb(100, 230, 203), Color.FromRgb(255, 118, 168));

            CaptureStudioPage(studio, 0, 1280, 800, Path.Combine(outRoot, "01_now_playing", "now_playing_1280x800.png"));
            CaptureStudioPage(studio, 1, 1440, 900, Path.Combine(outRoot, "02_light_studio", "light_studio_1440x900.png"));
            CaptureStudioPage(studio, 2, 1440, 900, Path.Combine(outRoot, "03_lyrics_gallery", "lyrics_studio_1440x900.png"));
            CaptureStudioPage(studio, 4, 1440, 900, Path.Combine(outRoot, "04_display_studio", "display_studio_1440x900.png"));
            CaptureStudioPage(studio, 3, 1440, 900, Path.Combine(outRoot, "05_themes", "themes_1440x900.png"));
            CaptureStudioPage(studio, 5, 1440, 900, Path.Combine(outRoot, "07_settings", "settings_1440x900.png"));

            // Responsive checks
            CaptureStudioPage(studio, 0, 1024, 720, Path.Combine(outRoot, "10_responsive_layout", "studio_1024x720.png"));
            CaptureStudioPage(studio, 1, 1920, 1080, Path.Combine(outRoot, "10_responsive_layout", "studio_light_1920x1080.png"));

            studio.ForceClose();
        }

        static void CaptureStudioPage(StudioWindow studio, int pageIdx, int w, int h, string filePath)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(filePath));
            studio.Width = w;
            studio.Height = h;
            studio.SelectNavPageForVisualTest(pageIdx);
            studio.UpdateLayout();
            DoEvents();
            var el = studio.Content as FrameworkElement;
            if (el == null) return;
            var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(el);
            SavePng(rtb, filePath);
            Console.WriteLine("  [PNG] " + filePath);
        }

        static void ExportQuickControls(string outRoot)
        {
            string dir = Path.Combine(outRoot, "06_quick_controls");
            Directory.CreateDirectory(dir);
            var settings = new LightSettings { Mode = "Aurora", LyricStyle = "CodeFlow", Brightness = 80, Thickness = 4, GlowIntensity = 75 };
            var snap = new PlaybackSnapshot
            {
                Key = "demo-98", Title = "Gece Yarısı Yankısı", Artist = "AHENK Studio",
                IsPlaying = true, Cover = BuildSampleCoverArt(), CanSkipNext = true, CanSkipPrevious = true
            };

            var tray = new TrayFlyoutWindow { ShowActivated = false, WindowStartupLocation = WindowStartupLocation.Manual, Left = -32000, Top = -32000 };
            tray.Show();
            tray.SyncState(snap, settings, new List<DisplayDescriptor> { new DisplayDescriptor { DeviceId = "D1", MonitorNumber = 1, IsPrimary = true } });
            tray.UpdateLayout();
            DoEvents();
            var trayEl = tray.Content as FrameworkElement;
            if (trayEl != null)
            {
                int tw = Math.Max(348, (int)Math.Ceiling(trayEl.ActualWidth));
                int th = Math.Max(340, (int)Math.Ceiling(trayEl.ActualHeight));
                var rtb = new RenderTargetBitmap(tw, th, 96, 96, PixelFormats.Pbgra32);
                rtb.Render(trayEl);
                SavePng(rtb, Path.Combine(dir, "tray_flyout.png"));
                Console.WriteLine("  [PNG] " + Path.Combine(dir, "tray_flyout.png"));
            }
            tray.Close();

            var mini = new MiniPlayerWindow { ShowActivated = false, WindowStartupLocation = WindowStartupLocation.Manual, Left = -32000, Top = -32000 };
            mini.Show();
            mini.UpdateState(snap, settings, AhenkTokens.DefaultAccent);
            mini.UpdateLayout();
            DoEvents();
            var miniEl = mini.Content as FrameworkElement;
            if (miniEl != null)
            {
                int mw = Math.Max(376, (int)Math.Ceiling(miniEl.ActualWidth));
                int mh = Math.Max(166, (int)Math.Ceiling(miniEl.ActualHeight));
                var rtb = new RenderTargetBitmap(mw, mh, 96, 96, PixelFormats.Pbgra32);
                rtb.Render(miniEl);
                SavePng(rtb, Path.Combine(dir, "mini_player.png"));
                Console.WriteLine("  [PNG] " + Path.Combine(dir, "mini_player.png"));
            }
            mini.Close();
        }

        static void ExportCodeFlowNoSpoilerProof(string outRoot)
        {
            string dir = Path.Combine(outRoot, "09_codeflow_fixes");
            Directory.CreateDirectory(dir);
            CodeFlowCompiler.ClearCacheForTests();
            var lines = new List<Line>
            {
                new Line
                {
                    At = 0.4, End = 1.8, HasExplicitEnd = true, TimingKind = LyricTimingKind.WordTimed,
                    Text = "Seni arıyorum",
                    Words = new[]
                    {
                        new Word { At = 0.4, End = 1.0, HasExplicitEnd = true, Text = "Seni" },
                        new Word { At = 1.05, End = 1.8, HasExplicitEnd = true, Text = "arıyorum" }
                    }
                },
                new Line
                {
                    At = 2.0, End = 4.2, HasExplicitEnd = true, TimingKind = LyricTimingKind.WordTimed,
                    Text = "Kalbim seni bekliyor",
                    Words = new[]
                    {
                        new Word { At = 2.0, End = 2.7, HasExplicitEnd = true, Text = "Kalbim" },
                        new Word { At = 2.8, End = 3.4, HasExplicitEnd = true, Text = "seni" },
                        new Word { At = 3.45, End = 4.2, HasExplicitEnd = true, Text = "bekliyor" }
                    }
                },
                new Line
                {
                    At = 4.4, End = 6.2, HasExplicitEnd = true, TimingKind = LyricTimingKind.WordTimed,
                    Text = "Gece yine yalnızım",
                    Words = new[]
                    {
                        new Word { At = 4.4, End = 4.9, HasExplicitEnd = true, Text = "Gece" },
                        new Word { At = 4.95, End = 5.4, HasExplicitEnd = true, Text = "yine" },
                        new Word { At = 5.45, End = 6.2, HasExplicitEnd = true, Text = "yalnızım" }
                    }
                }
            };

            var renderer = new CodeFlowEditorRenderer();
            var cover = BuildSampleCoverArt();
            int totalW = 1280, totalH = 420;
            int panelW = 420;
            var gifFrames = new List<BitmapSource>();
            int fps = 30;
            double dur = 5.0;
            int count = (int)(dur * fps);

            for (int f = 0; f < count; f++)
            {
                double t = 0.5 + (f / (double)fps);
                var dv = new DrawingVisual();
                using (var dc = dv.RenderOpen())
                {
                    dc.DrawRectangle(AhenkDesignSystem.FrozenBrush(AhenkTokens.BgBase), null, new Rect(0, 0, totalW, totalH));
                    RenderRolePanel(dc, renderer, lines, cover, t, false, 0, new Rect(4, 10, panelW, totalH - 20));
                    RenderRolePanel(dc, renderer, lines, cover, t, true, -1, new Rect(430, 10, panelW, totalH - 20));
                    RenderRolePanel(dc, renderer, lines, cover, t, false, 1, new Rect(856, 10, panelW, totalH - 20));
                }
                var rtb = new RenderTargetBitmap(totalW, totalH, 96, 96, PixelFormats.Pbgra32);
                rtb.Render(dv);
                rtb.Freeze();
                if (Math.Abs(t - 2.30) < 0.025)
                {
                    string png = Path.Combine(dir, "triple_no_spoiler_t230.png");
                    SavePng(rtb, png);
                    Console.WriteLine("  [PNG] " + png);
                }
                gifFrames.Add(rtb);
            }

            string gifPath = Path.Combine(dir, "triple_no_spoiler_30fps.gif");
            GifAnimationWriter.WriteAnimatedGif(gifPath, gifFrames, fps);
            Console.WriteLine("  [GIF 30FPS] " + gifPath);
        }

        static void RenderRolePanel(DrawingContext dc, CodeFlowEditorRenderer renderer, List<Line> lines, BitmapSource cover, double t, bool isPrimary, int companionIdx, Rect bounds)
        {
            dc.PushTransform(new TranslateTransform(bounds.Left, bounds.Top));
            dc.PushClip(new RectangleGeometry(new Rect(0, 0, bounds.Width, bounds.Height)));
            var ctx = new LyricFrameContext
            {
                Lines = lines,
                TimingKind = LyricTimingKind.WordTimed,
                TrackTitle = "Gece Yarısı",
                TrackArtist = "AHENK",
                CoverArt = cover,
                EffectiveLyricTime = t,
                IsPlaying = true,
                ActiveLineIndex = t < 2.0 ? 0 : (t < 4.4 ? 1 : 2),
                Choreography = new CrossDisplayChoreographyState
                {
                    Mode = "CompanionDisplay",
                    IsPrimaryStage = isPrimary,
                    TotalDisplays = 3,
                    DisplayIndex = isPrimary ? 1 : (companionIdx == 0 ? 0 : 2),
                    CompanionIndex = companionIdx
                },
                Typography = new LyricTypographyOptions { CodeFlowExperience = "AutomaticDirector", CodeFlowTypingStyle = "CharacterByCharacter" }
            };
            renderer.Render(dc, bounds.Width, bounds.Height, ctx, AhenkTokens.DefaultAccent, Colors.MediumPurple, Colors.HotPink);
            dc.Pop();
            dc.Pop();
        }

        static void SavePng(BitmapSource bmp, string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(bmp));
            using (var fs = File.Create(path)) enc.Save(fs);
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
