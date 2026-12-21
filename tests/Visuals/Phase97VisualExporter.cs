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
using Ahenk.Services.Media;
using Ahenk.UI.Controls;
using Ahenk.UI.LyricsEngine;

namespace Ahenk.Tests
{
    internal static class Phase97VisualExporter
    {
        static readonly string WordTimedTurkishLrc =
            "[00:00.80]<00:00.80>Kıyıda<00:01.40> <00:01.60>ışıldayan<00:02.45> <00:02.60>sabah<00:03.30>\n" +
            "[00:03.65]<00:03.65>Şehir<00:04.20> <00:04.35>sessizliğe<00:05.35> <00:05.50>bürünürken<00:06.60>\n" +
            "[00:06.90]<00:06.90>Bir<00:07.02> <00:07.06>an<00:07.18> <00:07.22>hızla<00:07.55> <00:07.60>akıp<00:07.92> <00:07.96>gider<00:08.45>\n" +
            "[00:11.20]<00:11.20>Uzak<00:12.00> <00:12.20>yıldızların<00:13.80> <00:14.00>altında<00:15.20>\n" +
            "[00:15.60]<00:15.60>Kalbim<00:16.50> <00:16.70>şimdi<00:17.50> <00:17.70>birlikte<00:18.60> <00:18.80>parlar<00:19.80>";

        static readonly string LineTimedTurkishLrc =
            "[00:01.00]Kıyıda ışıldayan sabah\n" +
            "[00:04.00]Şehir sessizliğe bürünürken\n" +
            "[00:07.50]Ahenk birlikte parlar\n" +
            "[00:11.20]Uzak yıldızların altında\n" +
            "[00:15.60]Sonuna kadar yaşar bu gece";

        static readonly string SlowBalladLrc =
            "[00:01.00]<00:01.00>Sakin<00:03.20> <00:03.50>rüzgar<00:05.80> <00:06.10>eserken<00:08.60>\n" +
            "[00:09.20]<00:09.20>Zaman<00:11.40> <00:11.70>durur<00:14.20> <00:14.50>sessizce<00:17.40>";

        static readonly string FastRapLrc =
            "[00:00.80]<00:00.80>Bir<00:00.90> <00:00.94>an<00:01.04> <00:01.08>için<00:01.20> <00:01.24>her<00:01.34> <00:01.38>ses<00:01.48> <00:01.52>hızla<00:01.66> <00:01.70>akar<00:01.90>\n" +
            "[00:02.10]<00:02.10>Ritim<00:02.25> <00:02.29>durmaz<00:02.45> <00:02.49>kalp<00:02.62> <00:02.66>atar<00:02.82> <00:02.86>gece<00:03.05> <00:03.09>parlar<00:03.40>\n" +
            "[00:03.80]<00:03.80>Sözler<00:03.98> <00:04.02>art<00:04.14> <00:04.18>arda<00:04.34> <00:04.38>düşer<00:04.58> <00:04.62>sahne<00:04.88> <00:04.92>yanar<00:05.30>";

        static readonly string DialogueLrc =
            "[00:00.80]<00:00.80>Deniz:<00:01.10> <00:01.20>Bu<00:01.70> <00:01.85>gece<00:02.40> <00:02.50>hazır<00:03.20> <00:03.30>mıyız?<00:03.90>\n" +
            "[00:04.80]<00:04.80>Ege:<00:05.10> <00:05.20>Işıklar<00:06.00> <00:06.15>ritmi<00:06.90> <00:07.05>yakaladı<00:08.00>\n" +
            "[00:09.00]<00:09.00>Deniz:<00:09.30> <00:09.40>Şimdi<00:10.10> <00:10.25>birlikte<00:11.20> <00:11.35>söyle<00:12.40>\n" +
            "[00:13.00]<00:13.00>Ege:<00:13.30> <00:13.40>Sonuna<00:14.20> <00:14.35>kadar<00:15.20>";

        static readonly string IntroGapLrc =
            "[00:00.00]\n" +
            "[00:04.50]\n" +
            "[00:08.50]<00:08.50>Beklenen<00:09.40> <00:09.60>ilk<00:10.10> <00:10.30>söz<00:11.20> <00:11.40>doğar<00:12.80>\n" +
            "[00:13.20]<00:13.20>Işık<00:14.10> <00:14.30>sahneyi<00:15.40> <00:15.60>sarar<00:16.80>";

        static readonly string TrackBLrc =
            "[00:00.50]<00:00.50>Gece<00:01.30> <00:01.50>yankısı<00:02.50> <00:02.70>başladı<00:03.80>\n" +
            "[00:04.20]<00:04.20>Altın<00:05.00> <00:05.20>ışık<00:06.10> <00:06.30>ufukta<00:07.60>";

        public static void ExportAll(string outDir)
        {
            Directory.CreateDirectory(outDir);
            var wordLines = LrcParser.Parse(WordTimedTurkishLrc);
            var estLines = WordTimingEstimator.Estimate(LrcParser.Parse(LineTimedTurkishLrc), 118, 0.9);
            var slowLines = LrcParser.Parse(SlowBalladLrc);
            var rapLines = LrcParser.Parse(FastRapLrc);
            var dialLines = LrcParser.Parse(DialogueLrc);
            var introLines = LrcParser.Parse(IntroGapLrc);
            var linesB = LrcParser.Parse(TrackBLrc);

            var coverA = CreateAlbumCover(Color.FromRgb(22, 46, 88), Color.FromRgb(94, 232, 206), Color.FromRgb(148, 124, 255));
            var coverB = CreateAlbumCover(Color.FromRgb(68, 22, 44), Color.FromRgb(255, 168, 76), Color.FromRgb(236, 72, 153));

            var dualHoriz = MakeDisplays(new[] { 1920, 1920 }, new[] { 1080, 1080 }, 0);
            var tripleHoriz = MakeDisplays(new[] { 1920, 1920, 1920 }, new[] { 1080, 1080, 1080 }, 1);
            var mixedDpi = new List<DisplayDescriptor>
            {
                new DisplayDescriptor { DeviceId = "D1", FriendlyName = "Portrait 144Hz", MonitorNumber = 1, IsPrimary = false, IsConnected = true, PhysicalBounds = new Rect(0, 0, 1080, 1920), LogicalBounds = new Rect(0, 0, 864, 1536), WorkingArea = new Rect(0, 0, 864, 1496), DpiScale = 1.25, IsPortrait = true, RefreshRateHz = 144 },
                new DisplayDescriptor { DeviceId = "D2", FriendlyName = "Main QHD 180Hz", MonitorNumber = 2, IsPrimary = true, IsConnected = true, PhysicalBounds = new Rect(1080, 0, 2560, 1440), LogicalBounds = new Rect(1080, 0, 1706, 960), WorkingArea = new Rect(1080, 0, 1706, 920), DpiScale = 1.50, IsPortrait = false, RefreshRateHz = 180 },
                new DisplayDescriptor { DeviceId = "D3", FriendlyName = "Companion HD", MonitorNumber = 3, IsPrimary = false, IsConnected = true, PhysicalBounds = new Rect(3640, 0, 1366, 768), LogicalBounds = new Rect(3640, 0, 1366, 768), WorkingArea = new Rect(3640, 0, 1366, 728), DpiScale = 1.0, IsPortrait = false, RefreshRateHz = 60 }
            };

            ExportSingleStyle(outDir, "01_spotify_track_detection", LyricStyleId.AlbumCanvas, new LightSettings { Mode = "Aurora", Brightness = 92, GlowIntensity = 90 }, wordLines, LyricTimingKind.WordTimed, coverA, "Kıyıda", "Ahenk", false);
            ExportSingleStyle(outDir, "02_native_word_timing", LyricStyleId.KineticType, new LightSettings { Mode = "Silk Current", Brightness = 92, GlowIntensity = 90 }, wordLines, LyricTimingKind.WordTimed, coverA, "Kıyıda", "Ahenk (Native WordTimed)", false);
            ExportSingleStyle(outDir, "03_estimated_word_timing", LyricStyleId.KineticType, new LightSettings { Mode = "Breathe", ExperimentalWordEstimate = true, Brightness = 90, GlowIntensity = 86 }, estLines, LyricTimingKind.EstimatedWord, coverA, "Kıyıda", "Ahenk (EstimatedWord)", false);
            ExportSingleStyle(outDir, "04_constellation_pro_sync", LyricStyleId.Constellation, new LightSettings { Mode = "Aurora", Brightness = 92, GlowIntensity = 90 }, wordLines, LyricTimingKind.WordTimed, coverA, "Kıyıda", "Ahenk", false);
            ExportSingleStyle(outDir, "05_cinematic_karaoke", LyricStyleId.Cinematic, new LightSettings { Mode = "Pulse", Brightness = 92, GlowIntensity = 90 }, wordLines, LyricTimingKind.WordTimed, coverA, "Kıyıda", "Ahenk", false);
            ExportSingleStyle(outDir, "06_floating_words_sync", LyricStyleId.FloatingWords, new LightSettings { Mode = "Horizon", Brightness = 92, GlowIntensity = 88 }, wordLines, LyricTimingKind.WordTimed, coverA, "Kıyıda", "Ahenk", false);
            ExportSingleStyle(outDir, "07_code_flow_sync", LyricStyleId.CodeFlow, new LightSettings { CodeFlowStoryEnabled = true, Mode = "Aurora", Brightness = 92, GlowIntensity = 88 }, wordLines, LyricTimingKind.WordTimed, coverA, "Kıyıda", "Ahenk", false);
            ExportSingleStyle(outDir, "08_kinetic_type_sync", LyricStyleId.KineticType, new LightSettings { IntelligentDirectionEnabled = true, Mode = "Pulse", Brightness = 92, GlowIntensity = 90 }, wordLines, LyricTimingKind.WordTimed, coverA, "Kıyıda", "Ahenk", false);
            ExportSingleStyle(outDir, "09_editorial_sync", LyricStyleId.Editorial, new LightSettings { IntelligentDirectionEnabled = true, ShowStageMetadata = true, Mode = "Silk Current", Brightness = 90, GlowIntensity = 85 }, wordLines, LyricTimingKind.WordTimed, coverA, "Kıyıda", "Ahenk", false);
            ExportSingleStyle(outDir, "10_messenger_sync", LyricStyleId.Messenger, new LightSettings { MessengerLayout = "Auto", MessengerTypingAnticipation = true, Mode = "Breathe", Brightness = 90, GlowIntensity = 85 }, dialLines, LyricTimingKind.WordTimed, coverA, "Diyalog", "Deniz & Ege", false);

            var sWjDual = new LightSettings { MultiDisplayMode = "DualPerspective", DualChoreographyMode = "WordJourney", Brightness = 92, GlowIntensity = 90 };
            sWjDual.DualRoles["D1"] = "KineticType"; sWjDual.DualRoles["D2"] = "Constellation";
            ExportMultiDisplay(outDir, "11_word_journey_dual", dualHoriz, sWjDual, wordLines, LyricTimingKind.WordTimed, coverA, false);

            var sWjTriple = new LightSettings { MultiDisplayMode = "DualPerspective", DualChoreographyMode = "WordJourney", Brightness = 92, GlowIntensity = 90 };
            sWjTriple.DualRoles["D1"] = "KineticType"; sWjTriple.DualRoles["D2"] = "Relay"; sWjTriple.DualRoles["D3"] = "Constellation";
            ExportMultiDisplay(outDir, "12_word_journey_triple", tripleHoriz, sWjTriple, wordLines, LyricTimingKind.WordTimed, coverA, false);

            var sFt = new LightSettings { MultiDisplayMode = "DualPerspective", DualChoreographyMode = "FocusTransfer", Brightness = 92, GlowIntensity = 90 };
            sFt.DualRoles["D1"] = "Editorial"; sFt.DualRoles["D2"] = "KineticType"; sFt.DualRoles["D3"] = "Constellation";
            ExportMultiDisplay(outDir, "13_focus_transfer", tripleHoriz, sFt, wordLines, LyricTimingKind.WordTimed, coverA, false);

            ExportSingleStyle(outDir, "14_fast_rap", LyricStyleId.KineticType, new LightSettings { Mode = "Pulse", Brightness = 95, GlowIntensity = 92 }, rapLines, LyricTimingKind.WordTimed, coverA, "Hızlı Akış", "Ahenk", false);
            ExportSingleStyle(outDir, "15_slow_vocal", LyricStyleId.Editorial, new LightSettings { ShowStageMetadata = true, Mode = "Breathe", Brightness = 88, GlowIntensity = 82 }, slowLines, LyricTimingKind.WordTimed, coverA, "Sakin Rüzgar", "Ahenk", false);
            ExportSingleStyle(outDir, "16_long_instrumental_intro", LyricStyleId.Constellation, new LightSettings { Mode = "Aurora", Brightness = 90, GlowIntensity = 86 }, introLines, LyricTimingKind.WordTimed, coverA, "Uzun Giriş", "Ahenk", false);

            ExportPauseResumeOrSeek(outDir, "17_pause_resume", wordLines, coverA, false);
            ExportPauseResumeOrSeek(outDir, "18_forward_backward_seek", wordLines, coverA, true);

            ExportTrackSwitch(outDir, "19_rapid_track_switch", wordLines, linesB, coverA, coverB, false);
            ExportTrackSwitch(outDir, "20_album_palette_transition", wordLines, linesB, coverA, coverB, true);
            ExportSingleStyle(outDir, "21_missing_lyrics_fallback", LyricStyleId.AlbumCanvas, new LightSettings { Mode = "Aurora", Brightness = 90, GlowIntensity = 85 }, new List<Line>(), LyricTimingKind.None, coverB, "Enstrümantal Parça", "Söz Bulunamadı", false);

            ExportMultiDisplay(outDir, "22_mixed_dpi_display", mixedDpi, new LightSettings { MultiDisplayMode = "DualPerspective", DualChoreographyMode = "AdaptiveArrangement", Mode = "Aurora", Brightness = 92, GlowIntensity = 88 }, wordLines, LyricTimingKind.WordTimed, coverA, false);
            ExportOffsetCalibration(outDir, "23_manual_offset_calibration", wordLines, coverA);
            ExportSingleStyle(outDir, "24_reduced_motion", LyricStyleId.KineticType, new LightSettings { Mode = "Breathe", Brightness = 84, GlowIntensity = 70 }, wordLines, LyricTimingKind.WordTimed, coverA, "Kıyıda", "Azaltılmış Hareket", true);
            ExportRendererComparison(outDir, "25_renderer_comparison", wordLines, coverA);
            ExportMultiDisplay(outDir, "26_three_display_light_sync", tripleHoriz, new LightSettings { MultiDisplayMode = "DualPerspective", DualChoreographyMode = "WordJourney", Mode = "Aurora", SurroundLightPattern = "Continuous", Brightness = 96, GlowIntensity = 95 }, wordLines, LyricTimingKind.WordTimed, coverA, false);

            Console.WriteLine("EXPORT_P97_DONE|scenarios=26|outDir=" + outDir);
        }

        static List<DisplayDescriptor> MakeDisplays(int[] widths, int[] heights, int primaryIdx)
        {
            var list = new List<DisplayDescriptor>();
            double x = 0;
            for (int i = 0; i < widths.Length; i++)
            {
                list.Add(new DisplayDescriptor
                {
                    DeviceId = "D" + (i + 1), FriendlyName = "Monitor " + (i + 1), MonitorNumber = i + 1,
                    IsPrimary = i == primaryIdx, IsConnected = true,
                    PhysicalBounds = new Rect(x, 0, widths[i], heights[i]), LogicalBounds = new Rect(x, 0, widths[i], heights[i]),
                    WorkingArea = new Rect(x, 0, widths[i], heights[i] - 40), DpiScale = 1.0, IsPortrait = heights[i] > widths[i], RefreshRateHz = i == primaryIdx ? 144 : 60
                });
                x += widths[i];
            }
            return list;
        }

        static ImageSource CreateAlbumCover(Color bg, Color c1, Color c2)
        {
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                dc.DrawRectangle(new SolidColorBrush(bg), null, new Rect(0, 0, 256, 256));
                dc.DrawEllipse(new RadialGradientBrush(Color.FromArgb(220, c1.R, c1.G, c1.B), Color.FromArgb(0, c1.R, c1.G, c1.B)), null, new Point(92, 96), 110, 110);
                dc.DrawEllipse(new RadialGradientBrush(Color.FromArgb(200, c2.R, c2.G, c2.B), Color.FromArgb(0, c2.R, c2.G, c2.B)), null, new Point(176, 174), 100, 100);
                dc.DrawRoundedRectangle(null, new Pen(new SolidColorBrush(Color.FromArgb(90, 255, 255, 255)), 2), new Rect(18, 18, 220, 220), 20, 20);
            }
            var rtb = new RenderTargetBitmap(256, 256, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv); rtb.Freeze();
            return rtb;
        }

        static AudioFrame MakeAudioFrame(double t)
        {
            double energy = 0.42 + 0.36 * (0.5 + 0.5 * Math.Sin(t * 2.1));
            double beat = Math.Pow(Math.Max(0, Math.Sin(t * Math.PI * 2.0)), 6);
            return new AudioFrame { Energy = Math.Min(1.0, energy), Bass = Math.Min(1.0, 0.38 + 0.52 * beat), Mid = Math.Min(1.0, 0.45 + 0.25 * Math.Sin(t * 1.4)), Treble = Math.Min(1.0, 0.30 + 0.32 * Math.Cos(t * 3.1)), BeatStrength = beat, HasSpectrum = true };
        }

        static void ExportSingleStyle(string rootOut, string name, LyricStyleId style, LightSettings s, List<Line> lines, LyricTimingKind kind, ImageSource cover, string title, string artist, bool reducedMotion)
        {
            const int w = 1280, h = 720, gw = 640, gh = 360;
            var root = new Grid { Width = w, Height = h, Background = new SolidColorBrush(Color.FromRgb(6, 8, 13)) };
            var host = new LyricStageHost { Width = w, Height = h, StageAtmosphere = true };
            host.SetStyle(style);
            var rim = new Rim { Width = w, Height = h }; rim.Shape(6, 36);
            var badge = new TextBlock { Text = name + " · " + style.ToString(), Margin = new Thickness(18, 14, 0, 0), Foreground = new SolidColorBrush(Color.FromArgb(180, 210, 232, 245)), FontSize = 13, FontWeight = FontWeights.SemiBold };
            root.Children.Add(host); root.Children.Add(rim); root.Children.Add(badge);

            var eng = new LightingEngine();
            ExportAnimation(Path.Combine(rootOut, name), root, w, h, gw, gh, delegate(int f, double t)
            {
                double songT = kind == LyricTimingKind.None ? t : (0.7 + t * (name == "14_fast_rap" ? 0.38 : 1.25));
                var af = MakeAudioFrame(songT);
                rim.ApplyState(eng.Update(af, s, true, 1.0 / 30.0, t, null));
                host.Sync(lines, kind, songT, af.Energy, reducedMotion, af, s, cover, title, artist, true, false, 1);
            });
        }

        static void ExportMultiDisplay(string rootOut, string name, List<DisplayDescriptor> displays, LightSettings s, List<Line> lines, LyricTimingKind kind, ImageSource cover, bool reducedMotion)
        {
            const int w = 1280, h = 720, gw = 640, gh = 360;
            var ids = new List<string>();
            for (int i = 0; i < displays.Count; i++) ids.Add(displays[i].DeviceId);
            var topo = DisplayTopology.BuildLayout(displays, ids, "Compact", "Center", 0, "HideBehindBezel", "OuterPerimeter");
            DualPerspective.Assign(topo, s);

            var root = new Grid { Width = w, Height = h, Background = new SolidColorBrush(Color.FromRgb(4, 6, 10)) };
            var strip = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            root.Children.Add(strip);

            double totalW = 0;
            for (int i = 0; i < topo.ActiveViewports.Count; i++) totalW += topo.ActiveViewports[i].ViewportRect.Width;
            double scale = Math.Min(1160.0 / Math.Max(1.0, totalW), 540.0 / 1920.0);
            if (topo.ActiveViewports.Count == 2) scale = Math.Min(1180.0 / totalW, 560.0 / 1080.0);

            var hosts = new List<LyricStageHost>();
            var rims = new List<Rim>();
            var scaleTransforms = new List<ScaleTransform>();
            var shiftTransforms = new List<TranslateTransform>();

            for (int i = 0; i < topo.ActiveViewports.Count; i++)
            {
                var vp = topo.ActiveViewports[i];
                double vw = Math.Max(220, Math.Round(vp.ViewportRect.Width * scale));
                double vh = Math.Max(180, Math.Round(vp.ViewportRect.Height * scale));
                var frameBox = new Border { Width = vw, Height = vh, Margin = new Thickness(10, 0, 10, 0), CornerRadius = new CornerRadius(10), BorderBrush = new SolidColorBrush(Color.FromRgb(44, 54, 72)), BorderThickness = new Thickness(1.5), Background = new SolidColorBrush(Color.FromRgb(7, 9, 15)), ClipToBounds = true };
                var inner = new Grid { Width = vw, Height = vh };
                var sc = new ScaleTransform(1.0, 1.0); var tr = new TranslateTransform(0, 0);
                var tg = new TransformGroup(); tg.Children.Add(sc); tg.Children.Add(tr);
                var host = new LyricStageHost { Width = vw, Height = vh, StageAtmosphere = true, RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = tg };
                host.SetStyle(vp.AssignedRole == "AlbumCanvas" ? LyricStyleId.AlbumCanvas : vp.AssignedRole == "Editorial" ? LyricStyleId.Editorial : vp.AssignedRole == "Constellation" ? LyricStyleId.Constellation : LyricStyleId.KineticType);
                var rim = new Rim { Width = vw, Height = vh }; rim.Shape(5, 28);
                inner.Children.Add(host); inner.Children.Add(rim);
                inner.Children.Add(new TextBlock { Text = string.Format("M{0} · {1} · R={2}/{3}", vp.Display.MonitorNumber, vp.AssignedRole, vp.RelayIndex, vp.RelayCount), Margin = new Thickness(10, 8, 0, 0), Foreground = new SolidColorBrush(Color.FromArgb(190, 214, 236, 250)), FontSize = 11, FontWeight = FontWeights.SemiBold });
                frameBox.Child = inner; strip.Children.Add(frameBox);
                hosts.Add(host); rims.Add(rim); scaleTransforms.Add(sc); shiftTransforms.Add(tr);
            }
            root.Children.Add(new TextBlock { Text = name, Margin = new Thickness(20, 14, 0, 0), Foreground = new SolidColorBrush(Color.FromArgb(180, 170, 225, 238)), FontSize = 13, FontWeight = FontWeights.SemiBold });

            var eng = new LightingEngine();
            var panoBuffer = new LightState();
            ExportAnimation(Path.Combine(rootOut, name), root, w, h, gw, gh, delegate(int f, double t)
            {
                double songT = 0.8 + t * 1.25;
                var af = MakeAudioFrame(songT);
                var baseLight = eng.Update(af, s, true, 1.0 / 30.0, t, null);
                for (int i = 0; i < topo.ActiveViewports.Count; i++)
                {
                    var vp = topo.ActiveViewports[i];
                    rims[i].ApplyState(MultiDisplayCoordinator.ComputePanoramaLight(baseLight, vp.LightWorld, s.SurroundLightPattern ?? "Continuous", t + vp.AmbientPhaseOffset * 0.25, reducedMotion, panoBuffer));
                    double sampleT;
                    var choreo = DualPerspective.EvaluateChoreography(vp, topo, s, lines, kind, songT, af.Energy, reducedMotion, out sampleT);
                    hosts[i].SetChoreographyState(choreo);
                    scaleTransforms[i].ScaleX = choreo.FocusScale; scaleTransforms[i].ScaleY = choreo.FocusScale;
                    shiftTransforms[i].X = choreo.StageShiftX;
                    hosts[i].Opacity = Math.Max(0.0, Math.Min(1.0, choreo.StageOpacity));
                    hosts[i].Sync(lines, kind, sampleT, af.Energy, reducedMotion, af, s, cover, "Kıyıda", "Ahenk", true, false, 1);
                }
            });
        }

        static void ExportPauseResumeOrSeek(string rootOut, string name, List<Line> lines, ImageSource cover, bool doSeek)
        {
            const int w = 1280, h = 720, gw = 640, gh = 360;
            var s = new LightSettings { Mode = "Silk Current", Brightness = 92, GlowIntensity = 88 };
            var root = new Grid { Width = w, Height = h, Background = new SolidColorBrush(Color.FromRgb(6, 8, 13)) };
            var host = new LyricStageHost { Width = w, Height = h, StageAtmosphere = true }; host.SetStyle(LyricStyleId.KineticType);
            var rim = new Rim { Width = w, Height = h }; rim.Shape(6, 36);
            var badge = new TextBlock { Margin = new Thickness(18, 14, 0, 0), Foreground = new SolidColorBrush(Color.FromArgb(190, 220, 238, 250)), FontSize = 13, FontWeight = FontWeights.SemiBold };
            root.Children.Add(host); root.Children.Add(rim); root.Children.Add(badge);

            double mono = 0;
            var clock = new PlaybackClock(delegate { return mono; });
            clock.ResetForTrack("k", 180, 1);
            var utc = new DateTimeOffset(2026, 12, 17, 20, 0, 0, TimeSpan.Zero);
            clock.SyncExternal(1, 1.0, utc, utc, true, 1.0, 180);
            var eng = new LightingEngine();
            bool didFwd = false, didBack = false, pausedNow = false;

            ExportAnimation(Path.Combine(rootOut, name), root, w, h, gw, gh, delegate(int f, double t)
            {
                mono = t;
                if (!doSeek)
                {
                    if (t >= 4.0 && !pausedNow && t < 8.0) { clock.Pause(); pausedNow = true; }
                    else if (t >= 8.0 && pausedNow) { clock.Resume(); pausedNow = false; }
                }
                else
                {
                    if (t >= 5.0 && !didFwd) { clock.SeekTo(16.0); didFwd = true; }
                    else if (t >= 10.0 && !didBack) { clock.SeekTo(3.8); didBack = true; }
                }
                var snap = clock.CreateSnapshot(f, 0);
                var af = snap.IsPlaying ? MakeAudioFrame(snap.Position) : new AudioFrame { Energy = 0.05, Bass = 0.03 };
                rim.ApplyState(eng.Update(af, s, snap.IsPlaying, 1.0 / 30.0, t, null));
                badge.Text = string.Format("{0} · pos={1:F2}s · playing={2} · discGen={3}", name, snap.Position, snap.IsPlaying, snap.SeekGeneration);
                host.Sync(lines, LyricTimingKind.WordTimed, snap.EffectiveLyricTime, af.Energy, false, af, s, cover, "Kıyıda", "Ahenk", snap.IsPlaying, false, snap.SeekGeneration);
            });
        }

        static void ExportTrackSwitch(string rootOut, string name, List<Line> linesA, List<Line> linesB, ImageSource coverA, ImageSource coverB, bool focusPalette)
        {
            const int w = 1280, h = 720, gw = 640, gh = 360;
            var sA = new LightSettings { Mode = "Aurora", Album = false, ColorMode = "Custom", CustomColor = "#5EE8CE", SecondColor = "#947CFF", Brightness = 92, GlowIntensity = 90 };
            var sB = new LightSettings { Mode = "Aurora", Album = false, ColorMode = "Custom", CustomColor = "#FFA84C", SecondColor = "#EC4899", Brightness = 95, GlowIntensity = 92 };
            var root = new Grid { Width = w, Height = h, Background = new SolidColorBrush(Color.FromRgb(6, 8, 13)) };
            var host = new LyricStageHost { Width = w, Height = h, StageAtmosphere = true };
            host.SetStyle(focusPalette ? LyricStyleId.AlbumCanvas : LyricStyleId.Constellation);
            var rim = new Rim { Width = w, Height = h }; rim.Shape(7, 42);
            var badge = new TextBlock { Margin = new Thickness(18, 14, 0, 0), Foreground = new SolidColorBrush(Color.FromArgb(195, 230, 240, 250)), FontSize = 13, FontWeight = FontWeights.SemiBold };
            root.Children.Add(host); root.Children.Add(rim); root.Children.Add(badge);
            var eng = new LightingEngine();

            ExportAnimation(Path.Combine(rootOut, name), root, w, h, gw, gh, delegate(int f, double t)
            {
                bool isB = t >= 7.5;
                double songT = isB ? (t - 7.5) * 1.05 : 0.8 + t * 1.0;
                var af = MakeAudioFrame(songT);
                rim.ApplyState(eng.Update(af, isB ? sB : sA, true, 1.0 / 30.0, t, null));
                badge.Text = name + (isB ? " · Gen#2: Gece Yankısı" : " · Gen#1: Kıyıda");
                host.Sync(isB ? linesB : linesA, LyricTimingKind.WordTimed, songT, af.Energy, false, af, isB ? sB : sA, isB ? coverB : coverA, isB ? "Gece Yankısı" : "Kıyıda", isB ? "Derin" : "Ahenk", true, isB && f == 225, isB ? 2 : 1);
            });
        }

        static void ExportOffsetCalibration(string rootOut, string name, List<Line> lines, ImageSource cover)
        {
            const int w = 1280, h = 720, gw = 640, gh = 360;
            var s = new LightSettings { Mode = "Breathe", Brightness = 90, GlowIntensity = 86 };
            var root = new Grid { Width = w, Height = h, Background = new SolidColorBrush(Color.FromRgb(6, 8, 13)) };
            var grid = new System.Windows.Controls.Primitives.UniformGrid { Columns = 2, Rows = 1, Width = w, Height = h };
            var hRaw = new LyricStageHost { Width = 630, Height = 700, StageAtmosphere = true }; hRaw.SetStyle(LyricStyleId.KineticType);
            var hCal = new LyricStageHost { Width = 630, Height = 700, StageAtmosphere = true }; hCal.SetStyle(LyricStyleId.KineticType);
            var g1 = new Grid(); g1.Children.Add(hRaw); g1.Children.Add(new TextBlock { Text = "Ham Saat (0 ms)", Margin = new Thickness(16, 14, 0, 0), Foreground = Brushes.LightGray, FontSize = 13 });
            var g2 = new Grid(); g2.Children.Add(hCal); g2.Children.Add(new TextBlock { Text = "Cihaz + Şarkı Kalibrasyonu (+280 ms)", Margin = new Thickness(16, 14, 0, 0), Foreground = Brushes.PaleTurquoise, FontSize = 13 });
            grid.Children.Add(g1); grid.Children.Add(g2);
            root.Children.Add(grid);

            ExportAnimation(Path.Combine(rootOut, name), root, w, h, gw, gh, delegate(int f, double t)
            {
                double songT = 0.8 + t * 1.2;
                var af = MakeAudioFrame(songT);
                hRaw.Sync(lines, LyricTimingKind.WordTimed, songT, af.Energy, false, af, s, cover, "Kıyıda", "Ahenk", true, false, 1);
                hCal.Sync(lines, LyricTimingKind.WordTimed, songT + 0.28, af.Energy, false, af, s, cover, "Kıyıda", "Ahenk", true, false, 1);
            });
        }

        static void ExportRendererComparison(string rootOut, string name, List<Line> lines, ImageSource cover)
        {
            const int w = 1280, h = 720, gw = 640, gh = 360;
            var root = new Grid { Width = w, Height = h, Background = new SolidColorBrush(Color.FromRgb(4, 6, 10)) };
            var grid = new System.Windows.Controls.Primitives.UniformGrid { Columns = 3, Rows = 2, Width = w, Height = h - 34, Margin = new Thickness(0, 34, 0, 0) };
            LyricStyleId[] styles = { LyricStyleId.Constellation, LyricStyleId.Cinematic, LyricStyleId.KineticType, LyricStyleId.CodeFlow, LyricStyleId.Messenger, LyricStyleId.Editorial };
            var hosts = new LyricStageHost[6];
            var s = new LightSettings { MessengerLayout = "Auto", CodeFlowStoryEnabled = true, ShowStageMetadata = false };

            for (int i = 0; i < 6; i++)
            {
                var cell = new Border { Margin = new Thickness(4), CornerRadius = new CornerRadius(8), BorderBrush = new SolidColorBrush(Color.FromRgb(38, 46, 62)), BorderThickness = new Thickness(1), ClipToBounds = true, Background = new SolidColorBrush(Color.FromRgb(8, 10, 16)) };
                var cg = new Grid();
                hosts[i] = new LyricStageHost { Width = 416, Height = 330, StageAtmosphere = true };
                hosts[i].SetStyle(styles[i]);
                cg.Children.Add(hosts[i]);
                cg.Children.Add(new TextBlock { Text = styles[i].ToString(), Margin = new Thickness(10, 8, 0, 0), Foreground = Brushes.PaleTurquoise, FontSize = 11.5, FontWeight = FontWeights.SemiBold });
                cell.Child = cg;
                grid.Children.Add(cell);
            }
            var hdr = new TextBlock { Margin = new Thickness(16, 8, 0, 0), Foreground = Brushes.LightCyan, FontSize = 13, FontWeight = FontWeights.SemiBold };
            root.Children.Add(hdr); root.Children.Add(grid);

            ExportAnimation(Path.Combine(rootOut, name), root, w, h, gw, gh, delegate(int f, double t)
            {
                double songT = 0.8 + t * 1.2;
                var af = MakeAudioFrame(songT);
                for (int i = 0; i < 6; i++)
                    hosts[i].Sync(lines, LyricTimingKind.WordTimed, songT, af.Energy, false, af, s, cover, "Kıyıda", "Ahenk", true, false, 1);
                hdr.Text = string.Format("25_renderer_comparison · Paylaşılan Saat={0:F2}s · Aktif Kelime='{1}'", songT, hosts[0].CurrentContext.CurrentWord);
            });
        }

        static void ExportAnimation(string dir, Grid root, int w, int h, int gw, int gh, Action<int, double> step)
        {
            Directory.CreateDirectory(dir);
            const double fps = 30.0;
            const int total = 450; // 15.0 seconds @ 30 FPS

            var hiRes = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            var gifRtb = new RenderTargetBitmap(gw, gh, 96, 96, PixelFormats.Pbgra32);
            var downDv = new DrawingVisual();
            var rootBrush = new VisualBrush(root) { Stretch = Stretch.Fill };
            RenderOptions.SetBitmapScalingMode(downDv, BitmapScalingMode.HighQuality);
            var frames = new List<BitmapSource>(total);

            root.Measure(new Size(w, h));
            root.Arrange(new Rect(0, 0, w, h));

            for (int f = 0; f < total; f++)
            {
                double t = f / fps;
                step(f, t);
                root.UpdateLayout();

                if (f == 0 || f == 180 || f == 300 || f == total - 1)
                {
                    hiRes.Clear(); hiRes.Render(root);
                    SavePng(hiRes, Path.Combine(dir, f == 0 ? "start.png" : (f == 180 ? "mid.png" : (f == 300 ? "transition.png" : "end.png"))));
                }

                using (var dc = downDv.RenderOpen())
                    dc.DrawRectangle(rootBrush, null, new Rect(0, 0, gw, gh));
                gifRtb.Clear(); gifRtb.Render(downDv);
                frames.Add(Quantize(gifRtb));
            }

            string gifPath = Path.Combine(dir, "preview.gif");
            GifAnimationWriter.WriteAnimatedGif(gifPath, frames, fps);

            int changing = 0;
            for (int i = 1; i < frames.Count; i++)
                if (HasDelta(frames[i - 1], frames[i])) changing++;

            frames.Clear();
            GC.Collect(); GC.WaitForPendingFinalizers();

            Console.WriteLine(string.Format("  SCENE_P97|{0}|frames={1}|fps={2:F1}|changing={3}/{4}|gifBytes={5}",
                Path.GetFileName(dir), total, fps, changing, total - 1, new FileInfo(gifPath).Length));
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
            var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(bmp));
            using (var fs = File.Create(path)) enc.Save(fs);
        }
    }
}
