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
    internal static class Phase961VisualExporter
    {
        static readonly string SongALrc =
            "[00:00.80]<00:00.80>Kıyıda<00:01.40> <00:01.60>ışıldayan<00:02.45> <00:02.60>sabah<00:03.30>\n" +
            "[00:03.65]<00:03.65>Şehir<00:04.20> <00:04.35>sessizliğe<00:05.35> <00:05.50>bürünürken<00:06.60>\n" +
            "[00:06.85]<00:06.85>Bir<00:07.02> <00:07.08>an<00:07.25> <00:07.30>hızla<00:07.65> <00:07.72>akıp<00:08.05> <00:08.10>gider<00:08.55>\n" +
            "[00:11.60]<00:11.60>Uzak<00:12.40> <00:12.60>yıldızların<00:14.40> <00:14.60>altında<00:15.60>\n" +
            "[00:16.00]<00:16.00>Ahenk<00:16.80> <00:17.00>birlikte<00:18.00> <00:18.20>parlar<00:19.40>";

        static readonly string MessengerDialogueLrc =
            "[00:00.80]<00:00.80>Deniz:<00:01.10> <00:01.20>Bu<00:01.60> <00:01.75>gece<00:02.25> <00:02.35>sahneye<00:03.10> <00:03.20>hazır<00:03.75> <00:03.85>mıyız?<00:04.30>\n" +
            "[00:05.20]<00:05.20>Ege:<00:05.50> <00:05.60>Işıklar<00:06.30> <00:06.45>ritmi<00:07.05> <00:07.20>yakaladı<00:08.10>\n" +
            "[00:09.10]<00:09.10>Deniz:<00:09.40> <00:09.50>Şimdi<00:10.20> <00:10.35>sözler<00:11.10> <00:11.25>akıyor<00:12.10>\n" +
            "[00:12.80]<00:12.80>Ege:<00:13.10> <00:13.20>Sonuna<00:14.00> <00:14.15>kadar<00:14.90>";

        static readonly string SongBLrc =
            "[00:00.50]<00:00.50>Gece<00:01.30> <00:01.50>yankısı<00:02.60> <00:02.80>başladı<00:03.90>\n" +
            "[00:04.30]<00:04.30>Altın<00:05.10> <00:05.30>ışık<00:06.10> <00:06.30>ufukta<00:07.40>";

        public static void ExportAll(string outDir)
        {
            Directory.CreateDirectory(outDir);
            var linesA = LrcParser.Parse(SongALrc);
            var linesDialogue = LrcParser.Parse(MessengerDialogueLrc);
            var linesB = LrcParser.Parse(SongBLrc);
            var coverA = CreateAlbumCover(Color.FromRgb(22, 46, 88), Color.FromRgb(94, 232, 206), Color.FromRgb(148, 124, 255), "KIYIDA");
            var coverB = CreateAlbumCover(Color.FromRgb(64, 22, 42), Color.FromRgb(255, 168, 76), Color.FromRgb(236, 72, 153), "GECE");
            var story = BuildCustomStory();

            ExportSingleStyle(outDir, "01_code_flow_story", LyricStyleId.CodeFlow,
                new LightSettings { CodeFlowStoryEnabled = true, CodeFlowStoryMode = "Custom", Mode = "Aurora", Brightness = 92, GlowIntensity = 88 },
                linesA, story, coverA, "Kıyıda", "Ahenk", false, false);

            ExportSingleStyle(outDir, "02_kinetic_type", LyricStyleId.KineticType,
                new LightSettings { IntelligentDirectionEnabled = true, Mode = "Pulse", Brightness = 92, GlowIntensity = 90 },
                linesA, null, coverA, "Kıyıda", "Ahenk", false, false);

            ExportSingleStyle(outDir, "03_editorial", LyricStyleId.Editorial,
                new LightSettings { IntelligentDirectionEnabled = true, ShowStageMetadata = true, Mode = "Breathe", Brightness = 90, GlowIntensity = 84 },
                linesA, null, coverA, "Kıyıda", "Ahenk", false, false);

            ExportSingleStyle(outDir, "04_messenger", LyricStyleId.Messenger,
                new LightSettings { MessengerLayout = "Auto", MessengerTypingAnticipation = true, Mode = "Horizon", Brightness = 90, GlowIntensity = 84 },
                linesDialogue, null, coverA, "Gece Diyaloğu", "Deniz & Ege", false, false);

            var dualHoriz = MakeDisplays(new[] { 1920, 1920 }, new[] { 1080, 1080 }, 0);
            var tripleHoriz = MakeDisplays(new[] { 1920, 1920, 1920 }, new[] { 1080, 1080, 1080 }, 1);
            var mixedRes = MakeDisplays(new[] { 1080, 2560, 1366 }, new[] { 1920, 1440, 768 }, 1);

            var sWjDual = new LightSettings { MultiDisplayMode = "DualPerspective", DualChoreographyMode = "WordJourney", Brightness = 92, GlowIntensity = 90 };
            sWjDual.DualRoles["D1"] = "KineticType";
            sWjDual.DualRoles["D2"] = "Constellation";
            ExportMultiDisplay(outDir, "05_word_journey_dual", dualHoriz, sWjDual, linesA, coverA, false);

            var sWjTriple = new LightSettings { MultiDisplayMode = "DualPerspective", DualChoreographyMode = "WordJourney", Brightness = 92, GlowIntensity = 90 };
            sWjTriple.DualRoles["D1"] = "KineticType";
            sWjTriple.DualRoles["D2"] = "Relay";
            sWjTriple.DualRoles["D3"] = "Constellation";
            ExportMultiDisplay(outDir, "06_word_journey_triple", tripleHoriz, sWjTriple, linesA, coverA, false);

            var sFtDual = new LightSettings { MultiDisplayMode = "DualPerspective", DualChoreographyMode = "FocusTransfer", Brightness = 92, GlowIntensity = 90 };
            sFtDual.DualRoles["D1"] = "Editorial";
            sFtDual.DualRoles["D2"] = "KineticType";
            ExportMultiDisplay(outDir, "07_focus_transfer_dual", dualHoriz, sFtDual, linesA, coverA, false);

            var sFtTriple = new LightSettings { MultiDisplayMode = "DualPerspective", DualChoreographyMode = "FocusTransfer", Brightness = 92, GlowIntensity = 90 };
            sFtTriple.DualRoles["D1"] = "Editorial";
            sFtTriple.DualRoles["D2"] = "KineticType";
            sFtTriple.DualRoles["D3"] = "Constellation";
            ExportMultiDisplay(outDir, "08_focus_transfer_triple", tripleHoriz, sFtTriple, linesA, coverA, false);

            var compSettings = new LightSettings { MultiDisplayMode = "DualPerspective", DualChoreographyMode = "CompanionDisplay", Brightness = 92, GlowIntensity = 90 };
            compSettings.DualRoles["D1"] = "AlbumCanvas";
            compSettings.DualRoles["D2"] = "Relay";
            compSettings.DualRoles["D3"] = "Ambient";
            ExportMultiDisplay(outDir, "09_companion_display", tripleHoriz, compSettings, linesA, coverA, false);

            ExportMultiDisplay(outDir, "10_adaptive_arrangement", tripleHoriz,
                new LightSettings { MultiDisplayMode = "DualPerspective", DualChoreographyMode = "AdaptiveArrangement", Brightness = 92, GlowIntensity = 90 },
                linesA, coverA, false);

            ExportAmbientScenario(outDir, "11_ambient_motion", coverA);

            ExportMultiDisplay(outDir, "12_light_continuity", tripleHoriz,
                new LightSettings { MultiDisplayMode = "DualPerspective", DualChoreographyMode = "WordJourney", Mode = "Aurora", SurroundLightPattern = "Continuous", Brightness = 96, GlowIntensity = 95 },
                linesA, coverA, false);

            ExportTrackTransition(outDir, "13_track_transition", linesA, linesB, coverA, coverB);

            ExportSingleStyle(outDir, "14_portrait_layout", LyricStyleId.Editorial,
                new LightSettings { IntelligentDirectionEnabled = true, ShowStageMetadata = true, Mode = "Silk Current", Brightness = 92, GlowIntensity = 88 },
                linesA, null, coverA, "Kıyıda", "Ahenk", false, true);

            ExportMultiDisplay(outDir, "15_mixed_resolution_layout", mixedRes,
                new LightSettings { MultiDisplayMode = "DualPerspective", DualChoreographyMode = "AdaptiveArrangement", Mode = "Aurora", Brightness = 92, GlowIntensity = 88 },
                linesA, coverA, false);

            ExportSingleStyle(outDir, "16_reduced_motion", LyricStyleId.KineticType,
                new LightSettings { IntelligentDirectionEnabled = true, Mode = "Breathe", Brightness = 85, GlowIntensity = 70 },
                linesA, null, coverA, "Kıyıda", "Ahenk", true, false);

            ExportSingleStyle(outDir, "17_single_display", LyricStyleId.Constellation,
                new LightSettings { Mode = "Silk Current", Brightness = 92, GlowIntensity = 90 },
                linesA, null, coverA, "Kıyıda", "Ahenk", false, false);

            ExportPauseSeekResume(outDir, "18_pause_seek_resume", linesA, coverA);

            Console.WriteLine("EXPORT_P961_DONE|scenarios=18|outDir=" + outDir);
        }

        static List<DisplayDescriptor> MakeDisplays(int[] widths, int[] heights, int primaryIdx)
        {
            var list = new List<DisplayDescriptor>();
            double x = 0;
            for (int i = 0; i < widths.Length; i++)
            {
                int w = widths[i], h = heights[i];
                list.Add(new DisplayDescriptor
                {
                    DeviceId = "D" + (i + 1),
                    FriendlyName = "Monitor " + (i + 1),
                    MonitorNumber = i + 1,
                    IsPrimary = i == primaryIdx,
                    IsConnected = true,
                    PhysicalBounds = new Rect(x, 0, w, h),
                    LogicalBounds = new Rect(x, 0, w, h),
                    WorkingArea = new Rect(x, 0, w, h - 40),
                    DpiScale = 1.0,
                    IsPortrait = h > w,
                    RefreshRateHz = i == primaryIdx ? 144 : 60
                });
                x += w;
            }
            return list;
        }

        static LyricStoryDocument BuildCustomStory()
        {
            string json =
                "{\n" +
                "  \"schemaVersion\": 1,\n" +
                "  \"trackKey\": \"kıyıda|ahenk\",\n" +
                "  \"cues\": [\n" +
                "    { \"time\": 0.8, \"end\": 3.4, \"tag\": \"VERSE_01\", \"note\": \"Sahne ışığı kıyıdan doğuyor\" },\n" +
                "    { \"time\": 3.6, \"end\": 6.7, \"tag\": \"VERSE_02\", \"note\": \"Şehir sessizliğe çekiliyor\" },\n" +
                "    { \"time\": 6.8, \"end\": 8.7, \"tag\": \"RAPID\", \"note\": \"Hızlı vokal akışı\" },\n" +
                "    { \"time\": 11.5, \"end\": 19.4, \"tag\": \"CHORUS\", \"note\": \"Uzun nota ve yükselme\" }\n" +
                "  ]\n" +
                "}";
            LyricStoryDocument doc;
            string err;
            LyricStoryParser.TryParseJson(json, out doc, out err);
            return doc;
        }

        static ImageSource CreateAlbumCover(Color bg, Color c1, Color c2, string label)
        {
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                dc.DrawRectangle(new SolidColorBrush(bg), null, new Rect(0, 0, 256, 256));
                var rad1 = new RadialGradientBrush(Color.FromArgb(220, c1.R, c1.G, c1.B), Color.FromArgb(0, c1.R, c1.G, c1.B));
                dc.DrawEllipse(rad1, null, new Point(92, 96), 110, 110);
                var rad2 = new RadialGradientBrush(Color.FromArgb(200, c2.R, c2.G, c2.B), Color.FromArgb(0, c2.R, c2.G, c2.B));
                dc.DrawEllipse(rad2, null, new Point(176, 174), 100, 100);
                dc.DrawRoundedRectangle(null, new Pen(new SolidColorBrush(Color.FromArgb(90, 255, 255, 255)), 2), new Rect(18, 18, 220, 220), 20, 20);
            }
            var rtb = new RenderTargetBitmap(256, 256, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv);
            rtb.Freeze();
            return rtb;
        }

        static AudioFrame MakeAudioFrame(double t)
        {
            double energy = 0.42 + 0.36 * (0.5 + 0.5 * Math.Sin(t * 2.1)) + (t > 11.5 ? 0.16 : 0.0);
            double beat = Math.Pow(Math.Max(0, Math.Sin(t * Math.PI * 2.0)), 6);
            return new AudioFrame
            {
                Energy = Math.Min(1.0, energy),
                Bass = Math.Min(1.0, 0.38 + 0.52 * beat),
                Mid = Math.Min(1.0, 0.45 + 0.28 * Math.Sin(t * 1.4 + 0.5)),
                Treble = Math.Min(1.0, 0.30 + 0.35 * Math.Cos(t * 3.1)),
                BeatStrength = beat,
                HasSpectrum = true
            };
        }

        static void ExportSingleStyle(string rootOut, string name, LyricStyleId style, LightSettings s, List<Line> lines,
            LyricStoryDocument story, ImageSource cover, string title, string artist, bool reducedMotion, bool portrait)
        {
            int w = portrait ? 720 : 1280;
            int h = portrait ? 1280 : 720;
            int gw = portrait ? 360 : 640;
            int gh = portrait ? 640 : 360;

            var root = new Grid { Width = w, Height = h, Background = new SolidColorBrush(Color.FromRgb(6, 8, 13)) };
            var host = new LyricStageHost { Width = w, Height = h, StageAtmosphere = true };
            host.SetStyle(style);
            host.SetCustomStory(story);
            var rim = new Rim { Width = w, Height = h };
            rim.Shape(6, 36);
            root.Children.Add(host);
            root.Children.Add(rim);
            var badge = new TextBlock
            {
                Text = name + " · " + style.ToString(),
                Margin = new Thickness(18, 14, 0, 0),
                Foreground = new SolidColorBrush(Color.FromArgb(170, 210, 232, 245)),
                FontSize = 13,
                FontWeight = FontWeights.SemiBold
            };
            root.Children.Add(badge);

            var eng = new LightingEngine();
            ExportAnimation(Path.Combine(rootOut, name), root, w, h, gw, gh, delegate(int frame, double t)
            {
                double songT = 0.8 + t * 1.22;
                var af = MakeAudioFrame(songT);
                var st = eng.Update(af, s, true, 1.0 / 30.0, t, null);
                rim.ApplyState(st);
                host.Sync(lines, LyricTimingKind.WordTimed, songT, af.Energy, reducedMotion, af, s, cover, title, artist, true, false, 1);
            });
        }

        static void ExportMultiDisplay(string rootOut, string name, List<DisplayDescriptor> displays, LightSettings s, List<Line> lines,
            ImageSource cover, bool reducedMotion)
        {
            const int w = 1280, h = 720, gw = 640, gh = 360;
            var ids = new List<string>();
            for (int i = 0; i < displays.Count; i++) ids.Add(displays[i].DeviceId);
            var topo = DisplayTopology.BuildLayout(displays, ids, "Compact", "Center", 0, "HideBehindBezel", "OuterPerimeter");
            DualPerspective.Assign(topo, s);

            var root = new Grid { Width = w, Height = h, Background = new SolidColorBrush(Color.FromRgb(4, 6, 10)) };
            var strip = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            root.Children.Add(strip);

            double totalW = 0;
            for (int i = 0; i < topo.ActiveViewports.Count; i++)
                totalW += topo.ActiveViewports[i].ViewportRect.Width;
            double scale = Math.Min(1160.0 / Math.Max(1.0, totalW), 560.0 / 1920.0);
            if (topo.ActiveViewports.Count == 2) scale = Math.Min(1180.0 / totalW, 560.0 / 1080.0);

            var hosts = new List<LyricStageHost>();
            var rims = new List<Rim>();
            var scaleTransforms = new List<ScaleTransform>();
            var shiftTransforms = new List<TranslateTransform>();
            var hostContainers = new List<Grid>();

            for (int i = 0; i < topo.ActiveViewports.Count; i++)
            {
                var vp = topo.ActiveViewports[i];
                double vw = Math.Max(220, Math.Round(vp.ViewportRect.Width * scale));
                double vh = Math.Max(180, Math.Round(vp.ViewportRect.Height * scale));
                var frameBox = new Border
                {
                    Width = vw,
                    Height = vh,
                    Margin = new Thickness(10, 0, 10, 0),
                    CornerRadius = new CornerRadius(10),
                    BorderBrush = new SolidColorBrush(Color.FromRgb(44, 54, 72)),
                    BorderThickness = new Thickness(1.5),
                    Background = new SolidColorBrush(Color.FromRgb(7, 9, 15)),
                    ClipToBounds = true
                };
                var inner = new Grid { Width = vw, Height = vh };
                var sc = new ScaleTransform(1.0, 1.0);
                var tr = new TranslateTransform(0, 0);
                var tg = new TransformGroup();
                tg.Children.Add(sc);
                tg.Children.Add(tr);

                var host = new LyricStageHost
                {
                    Width = vw,
                    Height = vh,
                    StageAtmosphere = true,
                    RenderTransformOrigin = new Point(0.5, 0.5),
                    RenderTransform = tg
                };
                host.SetStyle(ResolveDisplayStyle(vp.AssignedRole));
                var rim = new Rim { Width = vw, Height = vh };
                rim.Shape(5, 28);
                inner.Children.Add(host);
                inner.Children.Add(rim);
                inner.Children.Add(new TextBlock
                {
                    Text = string.Format("M{0} · {1} · R={2}/{3}", vp.Display.MonitorNumber, vp.AssignedRole, vp.RelayIndex, vp.RelayCount),
                    Margin = new Thickness(10, 8, 0, 0),
                    Foreground = new SolidColorBrush(Color.FromArgb(190, 214, 236, 250)),
                    FontSize = 11,
                    FontWeight = FontWeights.SemiBold
                });
                frameBox.Child = inner;
                strip.Children.Add(frameBox);

                hosts.Add(host);
                rims.Add(rim);
                scaleTransforms.Add(sc);
                shiftTransforms.Add(tr);
                hostContainers.Add(inner);
            }

            root.Children.Add(new TextBlock
            {
                Text = name + " · " + (s.DualChoreographyMode ?? "Auto"),
                Margin = new Thickness(20, 14, 0, 0),
                Foreground = new SolidColorBrush(Color.FromArgb(180, 170, 225, 238)),
                FontSize = 13,
                FontWeight = FontWeights.SemiBold
            });

            var eng = new LightingEngine();
            var panoBuffer = new LightState();
            ExportAnimation(Path.Combine(rootOut, name), root, w, h, gw, gh, delegate(int frame, double t)
            {
                double songT = 0.8 + t * 1.22;
                var af = MakeAudioFrame(songT);
                var baseLight = eng.Update(af, s, true, 1.0 / 30.0, t, null);
                for (int i = 0; i < topo.ActiveViewports.Count; i++)
                {
                    var vp = topo.ActiveViewports[i];
                    var monLight = MultiDisplayCoordinator.ComputePanoramaLight(baseLight, vp.LightWorld, s.SurroundLightPattern ?? "Continuous", t + vp.AmbientPhaseOffset * 0.25, reducedMotion, panoBuffer);
                    rims[i].ApplyState(monLight);

                    double sampleT;
                    var choreo = DualPerspective.EvaluateChoreography(vp, topo, s, lines, LyricTimingKind.WordTimed, songT, af.Energy, reducedMotion, out sampleT);
                    hosts[i].SetChoreographyState(choreo);
                    scaleTransforms[i].ScaleX = choreo.FocusScale;
                    scaleTransforms[i].ScaleY = choreo.FocusScale;
                    shiftTransforms[i].X = choreo.StageShiftX;
                    hosts[i].Opacity = Math.Max(0.0, Math.Min(1.0, choreo.StageOpacity));
                    hosts[i].Sync(lines, LyricTimingKind.WordTimed, sampleT, af.Energy, reducedMotion, af, s, cover, "Kıyıda", "Ahenk", true, false, 1);
                }
            });
        }

        static LyricStyleId ResolveDisplayStyle(string role)
        {
            if (string.Equals(role, "AlbumCanvas", StringComparison.OrdinalIgnoreCase)) return LyricStyleId.AlbumCanvas;
            if (string.Equals(role, "Relay", StringComparison.OrdinalIgnoreCase)) return LyricStyleId.KineticType;
            LyricStyleId parsed;
            if (Enum.TryParse<LyricStyleId>(role ?? "", true, out parsed)) return parsed;
            return LyricStyleId.Constellation;
        }

        static void ExportAmbientScenario(string rootOut, string name, ImageSource cover)
        {
            const int w = 1280, h = 720, gw = 640, gh = 360;
            var root = new Grid { Width = w, Height = h, Background = Brushes.Black };
            var scene = new AmbientScene { Width = w, Height = h };
            root.Children.Add(scene);
            root.Children.Add(new TextBlock
            {
                Text = "11_ambient_motion · DeepSpace",
                Margin = new Thickness(18, 14, 0, 0),
                Foreground = new SolidColorBrush(Color.FromArgb(180, 210, 232, 245)),
                FontSize = 13,
                FontWeight = FontWeights.SemiBold
            });

            var start = new DateTime(2026, 12, 17, 22, 0, 0);
            ExportAnimation(Path.Combine(rootOut, name), root, w, h, gw, gh, delegate(int frame, double t)
            {
                scene.Update(start.AddSeconds(t), cover, "Kıyıda", "Ahenk", Color.FromRgb(94, 232, 206), Color.FromRgb(148, 124, 255), true, false, true, 0.92, "DeepSpace");
            });
        }

        static void ExportTrackTransition(string rootOut, string name, List<Line> linesA, List<Line> linesB, ImageSource coverA, ImageSource coverB)
        {
            const int w = 1280, h = 720, gw = 640, gh = 360;
            var sA = new LightSettings
            {
                Mode = "Aurora",
                Album = false,
                ColorMode = "Custom",
                CustomColor = "#5EE8CE",
                SecondColor = "#947CFF",
                Brightness = 92,
                GlowIntensity = 90
            };
            var sB = new LightSettings
            {
                Mode = "Aurora",
                Album = false,
                ColorMode = "Custom",
                CustomColor = "#FFA84C",
                SecondColor = "#EC4899",
                Brightness = 94,
                GlowIntensity = 92
            };

            var root = new Grid { Width = w, Height = h, Background = new SolidColorBrush(Color.FromRgb(6, 8, 13)) };
            var host = new LyricStageHost { Width = w, Height = h, StageAtmosphere = true };
            host.SetStyle(LyricStyleId.Constellation);
            var rim = new Rim { Width = w, Height = h };
            rim.Shape(6, 36);
            var status = new TextBlock
            {
                Margin = new Thickness(18, 14, 0, 0),
                Foreground = new SolidColorBrush(Color.FromArgb(190, 220, 238, 250)),
                FontSize = 13,
                FontWeight = FontWeights.SemiBold
            };
            root.Children.Add(host);
            root.Children.Add(rim);
            root.Children.Add(status);

            var eng = new LightingEngine();
            ExportAnimation(Path.Combine(rootOut, name), root, w, h, gw, gh, delegate(int frame, double t)
            {
                bool isB = t >= 7.5;
                double songT = isB ? (t - 7.5) * 1.05 : 0.9 + t * 1.05;
                var activeLines = isB ? linesB : linesA;
                var activeCover = isB ? coverB : coverA;
                var activeSettings = isB ? sB : sA;
                var af = MakeAudioFrame(songT);
                var st = eng.Update(af, activeSettings, true, 1.0 / 30.0, t, null);
                rim.ApplyState(st);
                status.Text = isB ? "13_track_transition · Parça B: Gece Yankısı" : "13_track_transition · Parça A: Kıyıda";
                host.Sync(activeLines, LyricTimingKind.WordTimed, songT, af.Energy, false, af, activeSettings, activeCover, isB ? "Gece Yankısı" : "Kıyıda", isB ? "Derin" : "Ahenk", true, isB && Math.Abs(t - 7.5) < 0.05, isB ? 2 : 1);
            });
        }

        static void ExportPauseSeekResume(string rootOut, string name, List<Line> lines, ImageSource cover)
        {
            const int w = 1280, h = 720, gw = 640, gh = 360;
            var s = new LightSettings { Mode = "Silk Current", Brightness = 92, GlowIntensity = 88 };
            var root = new Grid { Width = w, Height = h, Background = new SolidColorBrush(Color.FromRgb(6, 8, 13)) };
            var host = new LyricStageHost { Width = w, Height = h, StageAtmosphere = true };
            host.SetStyle(LyricStyleId.KineticType);
            var rim = new Rim { Width = w, Height = h };
            rim.Shape(6, 36);
            var status = new TextBlock
            {
                Margin = new Thickness(18, 14, 0, 0),
                Foreground = new SolidColorBrush(Color.FromArgb(190, 220, 238, 250)),
                FontSize = 13,
                FontWeight = FontWeights.SemiBold
            };
            root.Children.Add(host);
            root.Children.Add(rim);
            root.Children.Add(status);

            var eng = new LightingEngine();
            ExportAnimation(Path.Combine(rootOut, name), root, w, h, gw, gh, delegate(int frame, double t)
            {
                bool paused = t >= 4.0 && t < 7.5;
                bool seekFrame = Math.Abs(t - 7.5) < 0.02;
                double songT;
                if (t < 4.0) songT = 1.0 + t * 1.1;
                else if (paused) songT = 5.4;
                else songT = 11.8 + (t - 7.5) * 1.02;

                var af = paused ? new AudioFrame { Energy = 0.08, Bass = 0.05, BeatStrength = 0 } : MakeAudioFrame(songT);
                var st = eng.Update(af, s, !paused, 1.0 / 30.0, t, null);
                rim.ApplyState(st);
                status.Text = paused ? "18_pause_seek_resume · PAUSED @ 5.40s" : (t >= 7.5 ? string.Format("18_pause_seek_resume · SEEKED -> {0:F2}s", songT) : string.Format("18_pause_seek_resume · PLAYING {0:F2}s", songT));
                host.Sync(lines, LyricTimingKind.WordTimed, songT, af.Energy, false, af, s, cover, "Kıyıda", "Ahenk", !paused, seekFrame, t >= 7.5 ? 2 : 1);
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
                    hiRes.Clear();
                    hiRes.Render(root);
                    string keyName = f == 0 ? "start.png" : (f == 180 ? "mid.png" : (f == 300 ? "transition.png" : "end.png"));
                    SavePng(hiRes, Path.Combine(dir, keyName));
                }

                // Render downsampled scene cleanly without reparenting root
                using (var dc = downDv.RenderOpen())
                    dc.DrawRectangle(rootBrush, null, new Rect(0, 0, gw, gh));
                gifRtb.Clear();
                gifRtb.Render(downDv);

                frames.Add(Quantize(gifRtb));
            }

            string gifPath = Path.Combine(dir, "preview.gif");
            GifAnimationWriter.WriteAnimatedGif(gifPath, frames, fps);

            int changing = 0;
            for (int i = 1; i < frames.Count; i++)
                if (HasDelta(frames[i - 1], frames[i])) changing++;

            frames.Clear();
            GC.Collect();
            GC.WaitForPendingFinalizers();

            Console.WriteLine(string.Format("  SCENE_P961|{0}|frames={1}|fps={2:F1}|changing={3}/{4}|gifBytes={5}",
                Path.GetFileName(dir), total, fps, changing, total - 1, new FileInfo(gifPath).Length));
        }

        static bool HasDelta(BitmapSource a, BitmapSource b)
        {
            int w = a.PixelWidth, h = a.PixelHeight;
            byte[] ba = new byte[w * h];
            byte[] bb = new byte[w * h];
            a.CopyPixels(ba, w, 0);
            b.CopyPixels(bb, w, 0);
            for (int i = 0; i < ba.Length; i++)
                if (ba[i] != bb[i]) return true;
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
            fc.BeginInit();
            fc.Source = snap;
            fc.DestinationFormat = PixelFormats.Indexed8;
            fc.DestinationPalette = BitmapPalettes.Halftone256;
            fc.EndInit();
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
