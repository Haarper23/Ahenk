using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Ahenk.Domain;
using Ahenk.Services.Audio;
using Ahenk.Services.Displays;
using Ahenk.Services.Lighting;
using Ahenk.UI.Controls;
using Ahenk.UI.LyricsEngine;
using Ahenk.UI.LyricsEngine.CodeFlow;
using Ahenk.UI.Theme;
using Ahenk.UI.Windows;
using Line = Ahenk.Domain.Line;

namespace Ahenk.Tests
{
    /// <summary>
    /// Phase 9.8.1 production UI & 30 FPS motion exporter with GIF duration read-back verification.
    /// </summary>
    internal static class Phase981VisualExporter
    {
        public static void ExportAll(string outRoot)
        {
            Directory.CreateDirectory(outRoot);
            Console.WriteLine("=== AHENK PHASE 9.8.1 VISUAL EXPORTER ===");
            Console.WriteLine("Output: " + outRoot);

            ExportStudioPages(outRoot);
            ExportQuickControlCompactAndExpanded(outRoot);
            ExportColorWheelAndGradientMotion(outRoot);
            ExportLightEffectSwitchMotion(outRoot);
            ExportCodeFlowTripleSync30Fps(outRoot);

            Console.WriteLine("Phase 9.8.1 visual export completed.");
        }

        static BitmapSource BuildSampleCoverArt()
        {
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                var bg = new LinearGradientBrush(Color.FromRgb(16, 30, 56), Color.FromRgb(138, 46, 98), 45);
                dc.DrawRectangle(bg, null, new Rect(0, 0, 320, 320));
                var sun = new RadialGradientBrush(Color.FromArgb(230, 255, 204, 138), Color.FromArgb(0, 255, 120, 90));
                dc.DrawEllipse(sun, null, new Point(160, 125), 96, 96);
                dc.DrawRectangle(new SolidColorBrush(Color.FromArgb(145, 9, 11, 20)), null, new Rect(0, 210, 320, 110));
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
            MultiDisplayCoordinator.AssignViewportRoles(topo, settings);
            var cover = BuildSampleCoverArt();

            var studio = new StudioWindow(settings)
            {
                ShowActivated = false,
                WindowStartupLocation = WindowStartupLocation.Manual,
                Left = -32000,
                Top = -32000,
                Width = 1440,
                Height = 900
            };
            studio.Show();
            studio.RefreshScenes(sceneStore.GetAll(), "theme-aurora");
            studio.RefreshDisplayTopology(topo, false, settings);
            settings.ReducedMotion = true;
            studio.SetCover(cover);
            settings.ReducedMotion = false;
            studio.SetSongText("Gece Yarısı Yankısı · AHENK Studio");
            studio.SetStatus("Kelime senkronlu");
            studio.SetPalette(Color.FromRgb(137, 232, 210), Color.FromRgb(148, 122, 255));

            CaptureStudio(studio, 0, 1280, 800, Path.Combine(outRoot, "01_now_playing", "now_playing_1280x800.png"));
            CaptureStudio(studio, 0, 1920, 1080, Path.Combine(outRoot, "01_now_playing", "now_playing_1920x1080.png"));
            CaptureStudio(studio, 1, 1440, 900, Path.Combine(outRoot, "05_light_studio", "light_studio_1440x900.png"));
            CaptureStudio(studio, 2, 1440, 900, Path.Combine(outRoot, "06_lyrics_gallery", "lyrics_studio_1440x900.png"));
            CaptureStudio(studio, 4, 1440, 900, Path.Combine(outRoot, "07_display_studio", "display_studio_1440x900.png"));
            CaptureStudio(studio, 3, 1440, 900, Path.Combine(outRoot, "08_themes", "themes_1440x900.png"));
            CaptureStudio(studio, 5, 1440, 900, Path.Combine(outRoot, "10_settings", "settings_1440x900.png"));
            CaptureStudio(studio, 0, 1024, 720, Path.Combine(outRoot, "13_responsive", "studio_1024x720.png"));

            // Navigation transition GIF (4s @ 30fps = 120 frames across pages 0 -> 1 -> 3 -> 4)
            var navFrames = new List<BitmapSource>();
            int[] pages = new[] { 0, 1, 3, 4 };
            studio.Width = 960;
            studio.Height = 600;
            for (int pi = 0; pi < pages.Length; pi++)
            {
                studio.SelectNavPageForVisualTest(pages[pi]);
                studio.UpdateLayout();
                DoEvents();
                var el = studio.Content as FrameworkElement;
                var bmp = new RenderTargetBitmap(960, 600, 96, 96, PixelFormats.Pbgra32);
                bmp.Render(el);
                bmp.Freeze();
                for (int k = 0; k < 30; k++) navFrames.Add(bmp);
            }
            WriteAndVerifyGif(Path.Combine(outRoot, "11_motion", "01_navigation_transition.gif"), navFrames, 30.0);

            studio.ForceClose();
        }

        static void CaptureStudio(StudioWindow studio, int pageIdx, int w, int h, string filePath)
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

        static void ExportQuickControlCompactAndExpanded(string outRoot)
        {
            string qcDir = Path.Combine(outRoot, "02_quick_control");
            string mpDir = Path.Combine(outRoot, "09_mini_player");
            Directory.CreateDirectory(qcDir);
            Directory.CreateDirectory(mpDir);

            var settings = new LightSettings
            {
                Mode = "Aurora",
                ColorMode = "Custom",
                Album = false,
                ColorCount = 2,
                CustomColor = "#89E8D2",
                SecondColor = "#947AFF",
                Color1Weight = 60,
                Color2Weight = 40,
                LyricStyle = "CodeFlow",
                Brightness = 76,
                Thickness = 4,
                GlowIntensity = 68,
                Display = "D2",
                SelectedDisplayIds = new List<string> { "D1", "D2" }
            };
            var displays = new List<DisplayDescriptor>
            {
                new DisplayDescriptor { DeviceId = "D1", MonitorNumber = 1, FriendlyName = "Ana Ekran", IsPrimary = true, IsConnected = true, LogicalBounds = new Rect(0, 0, 1920, 1080), PhysicalBounds = new Rect(0, 0, 1920, 1080) },
                new DisplayDescriptor { DeviceId = "D2", MonitorNumber = 2, FriendlyName = "LG OLED 4K", IsPrimary = false, IsConnected = true, LogicalBounds = new Rect(1920, 0, 2560, 1440), PhysicalBounds = new Rect(1920, 0, 2560, 1440) }
            };
            var snap = new PlaybackSnapshot
            {
                Key = "demo-981", Title = "Gece Yarısı Yankısı", Artist = "AHENK Studio",
                IsPlaying = true, Cover = BuildSampleCoverArt(), CanSkipNext = true, CanSkipPrevious = true
            };

            var tray = new TrayFlyoutWindow { ShowActivated = false, WindowStartupLocation = WindowStartupLocation.Manual, Left = -32000, Top = -32000 };
            tray.Show();

            // Compact PNG
            settings.TrayExpanded = false;
            tray.SyncState(snap, settings, displays);
            tray.UpdateLayout();
            DoEvents();
            var compactBmp = CaptureWindow(tray, 384, 300);
            SavePng(compactBmp, Path.Combine(qcDir, "quick_control_compact.png"));
            Console.WriteLine("  [PNG] " + Path.Combine(qcDir, "quick_control_compact.png"));

            // Expanded PNG (with Color Wheel + Gradient Strip)
            settings.TrayExpanded = true;
            tray.SyncState(snap, settings, displays);
            tray.UpdateLayout();
            DoEvents();
            var expandedBmp = CaptureWindow(tray, 384, 720);
            SavePng(expandedBmp, Path.Combine(qcDir, "quick_control_expanded.png"));
            Console.WriteLine("  [PNG] " + Path.Combine(qcDir, "quick_control_expanded.png"));

            // Open/Close + Compact->Expanded 4s @ 30fps GIF (120 frames)
            int gw = 420, gh = Math.Max(compactBmp.PixelHeight, expandedBmp.PixelHeight) + 24;
            var qcFrames = new List<BitmapSource>(120);
            for (int f = 0; f < 120; f++)
            {
                bool showExp = f >= 45 && f < 100;
                double alpha = f < 12 ? (f / 12.0) : (f >= 108 ? ((120 - f) / 12.0) : 1.0);
                var src = showExp ? expandedBmp : compactBmp;
                var dv = new DrawingVisual();
                using (var dc = dv.RenderOpen())
                {
                    dc.DrawRectangle(AhenkDesignSystem.FrozenBrush(AhenkTokens.BgBase), null, new Rect(0, 0, gw, gh));
                    dc.PushOpacity(Math.Max(0.0, Math.Min(1.0, alpha)));
                    dc.DrawImage(src, new Rect((gw - src.PixelWidth) * 0.5, 12, src.PixelWidth, src.PixelHeight));
                    dc.Pop();
                }
                var rtb = new RenderTargetBitmap(gw, gh, 96, 96, PixelFormats.Pbgra32);
                rtb.Render(dv);
                rtb.Freeze();
                qcFrames.Add(rtb);
            }
            WriteAndVerifyGif(Path.Combine(outRoot, "11_motion", "03_quick_control_open_close.gif"), qcFrames, 30.0);
            tray.Close();

            // Mini Player PNG
            var mini = new MiniPlayerWindow { ShowActivated = false, WindowStartupLocation = WindowStartupLocation.Manual, Left = -32000, Top = -32000 };
            mini.Show();
            mini.UpdateState(snap, settings, AhenkTokens.DefaultAccent);
            mini.UpdateLayout();
            DoEvents();
            var miniBmp = CaptureWindow(mini, 376, 166);
            SavePng(miniBmp, Path.Combine(mpDir, "mini_player_compact.png"));
            Console.WriteLine("  [PNG] " + Path.Combine(mpDir, "mini_player_compact.png"));
            mini.Close();
        }

        static void ExportColorWheelAndGradientMotion(string outRoot)
        {
            string cwDir = Path.Combine(outRoot, "03_color_wheels");
            string grDir = Path.Combine(outRoot, "04_gradient_editor");
            Directory.CreateDirectory(cwDir);
            Directory.CreateDirectory(grDir);

            var wheel = new ColorWheelControl();
            var strip = new GradientStripEditor { Width = 320 };
            var settings = new LightSettings { ColorCount = 3, CustomColor = "#89E8D2", SecondColor = "#947AFF", Color3 = "#FF6B9D", ColorMode = "Custom" };
            var host = new System.Windows.Controls.Border
            {
                Width = 380, Height = 230, Padding = new Thickness(16),
                Background = AhenkDesignSystem.FrozenBrush(AhenkTokens.SurfacePrimary),
                CornerRadius = new CornerRadius(14)
            };
            var sp = new System.Windows.Controls.StackPanel();
            sp.Children.Add(strip);
            sp.Children.Add(wheel);
            host.Child = sp;

            var frames = new List<BitmapSource>(120);
            for (int f = 0; f < 120; f++)
            {
                double hue = (f * 3.0) % 360.0;
                Color c = ColorScience.HsvToRgb(hue, 0.72, 0.92);
                wheel.SetColor(c);
                settings.CustomColor = ColorScience.ToHex(c);
                strip.RefreshFromSettings(settings, null);
                host.Measure(new Size(380, 230));
                host.Arrange(new Rect(0, 0, 380, 230));
                host.UpdateLayout();
                var rtb = new RenderTargetBitmap(380, 230, 96, 96, PixelFormats.Pbgra32);
                rtb.Render(host);
                rtb.Freeze();
                if (f == 0) SavePng(rtb, Path.Combine(cwDir, "color_wheel_dual_custom.png"));
                if (f == 60) SavePng(rtb, Path.Combine(grDir, "gradient_multi_stop.png"));
                frames.Add(rtb);
            }
            WriteAndVerifyGif(Path.Combine(outRoot, "11_motion", "04_color_wheel_drag.gif"), frames, 30.0);
        }

        static void ExportLightEffectSwitchMotion(string outRoot)
        {
            var eng = new LightingEngine();
            eng.SetTargetPalette(Color.FromRgb(137, 232, 210), Color.FromRgb(148, 122, 255), true);
            var rim = new Rim { Width = 640, Height = 360 };
            rim.Shape(5, 70);
            var settings = new LightSettings { LightsEnabled = true, Brightness = 90, Thickness = 5, GlowIntensity = 85 };
            string[] modes = new[] { "Aurora", "Music Sync", "Silk Current", "Prism Tide" };
            var frames = new List<BitmapSource>(120);

            for (int f = 0; f < 120; f++)
            {
                settings.Mode = modes[(f / 30) % modes.Length];
                double t = f / 30.0;
                var audio = new AudioFrame { Energy = 0.65 + 0.25 * Math.Sin(t * 5.0), Bass = 0.55 + 0.35 * Math.Cos(t * 7.0), Mid = 0.5, Treble = 0.45 };
                rim.ApplyState(eng.Update(audio, settings, true, 1.0 / 30.0, t, null));
                rim.Measure(new Size(640, 360));
                rim.Arrange(new Rect(0, 0, 640, 360));
                var dv = new DrawingVisual();
                using (var dc = dv.RenderOpen())
                {
                    dc.DrawRectangle(AhenkDesignSystem.FrozenBrush(AhenkTokens.BgObsidian), null, new Rect(0, 0, 640, 360));
                }
                var rtb = new RenderTargetBitmap(640, 360, 96, 96, PixelFormats.Pbgra32);
                rtb.Render(dv);
                rtb.Render(rim);
                rtb.Freeze();
                frames.Add(rtb);
            }
            WriteAndVerifyGif(Path.Combine(outRoot, "11_motion", "06_light_effect_switch.gif"), frames, 30.0);
        }

        static void ExportCodeFlowTripleSync30Fps(string outRoot)
        {
            string dir = Path.Combine(outRoot, "12_codeflow_regression");
            Directory.CreateDirectory(dir);
            CodeFlowCompiler.ClearCacheForTests();
            var lines = new List<Line>
            {
                new Line { At = 0.4, End = 1.8, HasExplicitEnd = true, TimingKind = LyricTimingKind.WordTimed, Text = "Seni arıyorum",
                    Words = new[] { new Word { At = 0.4, End = 1.0, HasExplicitEnd = true, Text = "Seni" }, new Word { At = 1.05, End = 1.8, HasExplicitEnd = true, Text = "arıyorum" } } },
                new Line { At = 2.0, End = 4.2, HasExplicitEnd = true, TimingKind = LyricTimingKind.WordTimed, Text = "Kalbim seni bekliyor",
                    Words = new[] { new Word { At = 2.0, End = 2.7, HasExplicitEnd = true, Text = "Kalbim" }, new Word { At = 2.8, End = 3.4, HasExplicitEnd = true, Text = "seni" }, new Word { At = 3.45, End = 4.2, HasExplicitEnd = true, Text = "bekliyor" } } },
                new Line { At = 4.4, End = 6.2, HasExplicitEnd = true, TimingKind = LyricTimingKind.WordTimed, Text = "Gece yine yalnızım",
                    Words = new[] { new Word { At = 4.4, End = 4.9, HasExplicitEnd = true, Text = "Gece" }, new Word { At = 4.95, End = 5.4, HasExplicitEnd = true, Text = "yine" }, new Word { At = 5.45, End = 6.2, HasExplicitEnd = true, Text = "yalnızım" } } }
            };
            var renderer = new CodeFlowEditorRenderer();
            var cover = BuildSampleCoverArt();
            int totalW = 1280, totalH = 420, panelW = 420;
            var gifFrames = new List<BitmapSource>(150);
            for (int f = 0; f < 150; f++)
            {
                double t = 0.5 + f / 30.0;
                var dv = new DrawingVisual();
                using (var dc = dv.RenderOpen())
                {
                    dc.DrawRectangle(AhenkDesignSystem.FrozenBrush(AhenkTokens.BgBase), null, new Rect(0, 0, totalW, totalH));
                    RenderRole(dc, renderer, lines, cover, t, false, 0, new Rect(4, 10, panelW, totalH - 20));
                    RenderRole(dc, renderer, lines, cover, t, true, -1, new Rect(430, 10, panelW, totalH - 20));
                    RenderRole(dc, renderer, lines, cover, t, false, 1, new Rect(856, 10, panelW, totalH - 20));
                }
                var rtb = new RenderTargetBitmap(totalW, totalH, 96, 96, PixelFormats.Pbgra32);
                rtb.Render(dv);
                rtb.Freeze();
                gifFrames.Add(rtb);
            }
            WriteAndVerifyGif(Path.Combine(dir, "11_codeflow_triple_sync.gif"), gifFrames, 30.0);
        }

        static void RenderRole(DrawingContext dc, CodeFlowEditorRenderer renderer, List<Line> lines, BitmapSource cover, double t, bool isPrimary, int compIdx, Rect bounds)
        {
            dc.PushTransform(new TranslateTransform(bounds.Left, bounds.Top));
            dc.PushClip(new RectangleGeometry(new Rect(0, 0, bounds.Width, bounds.Height)));
            var ctx = new LyricFrameContext
            {
                Lines = lines, TimingKind = LyricTimingKind.WordTimed, TrackTitle = "Gece Yarısı", TrackArtist = "AHENK",
                CoverArt = cover, EffectiveLyricTime = t, IsPlaying = true, ActiveLineIndex = t < 2.0 ? 0 : (t < 4.4 ? 1 : 2),
                Choreography = new CrossDisplayChoreographyState { Mode = "CompanionDisplay", IsPrimaryStage = isPrimary, TotalDisplays = 3, DisplayIndex = isPrimary ? 1 : (compIdx == 0 ? 0 : 2), CompanionIndex = compIdx },
                Typography = new LyricTypographyOptions { CodeFlowExperience = "AutomaticDirector", CodeFlowTypingStyle = "CharacterByCharacter" }
            };
            renderer.Render(dc, bounds.Width, bounds.Height, ctx, AhenkTokens.DefaultAccent, Colors.MediumPurple, Colors.HotPink);
            dc.Pop();
            dc.Pop();
        }

        static BitmapSource CaptureWindow(Window win, int minW, int minH)
        {
            var el = win.Content as FrameworkElement;
            int w = Math.Max(minW, (int)Math.Ceiling(el.ActualWidth));
            int h = Math.Max(minH, (int)Math.Ceiling(el.ActualHeight));
            var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(el);
            rtb.Freeze();
            return rtb;
        }

        static void WriteAndVerifyGif(string path, List<BitmapSource> frames, double fps)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            GifAnimationWriter.WriteAnimatedGif(path, frames, fps);
            int totalCs = GifAnimationWriter.SumFrameDelaysCs(File.ReadAllBytes(path));
            double expectedSec = frames.Count / fps;
            Console.WriteLine(string.Format("  [GIF 30FPS] {0} | frames={1} | target={2:F2}s | actual={3:F2}s", path, frames.Count, expectedSec, totalCs / 100.0));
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
