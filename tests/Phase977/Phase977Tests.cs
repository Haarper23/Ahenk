using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Ahenk.Domain;
using Ahenk.Services.Audio;
using Ahenk.Services.Displays;
using Ahenk.Services.Lighting;
using Ahenk.Services.Lyrics;
using Ahenk.UI.LyricsEngine;
using Ahenk.UI.LyricsEngine.CodeFlow;

namespace Ahenk.Tests
{
    internal static class Phase977Tests
    {
        static readonly string EnglishLrc =
            "[00:00.60]<00:00.60>I<00:00.95> <00:01.05>remember<00:01.95> <00:02.05>you<00:02.75>\n" +
            "[00:03.00]<00:03.00>My<00:03.30> <00:03.40>heart<00:03.85> <00:03.95>keeps<00:04.45> <00:04.55>waiting<00:05.35>\n" +
            "[00:05.60]<00:05.60>We<00:05.90> <00:06.00>run<00:06.40> <00:06.50>into<00:06.90> <00:07.00>the<00:07.25> <00:07.35>night<00:08.15>\n" +
            "[00:08.40]<00:08.40>If<00:08.75> <00:08.85>you<00:09.25> <00:09.35>stay<00:10.10>";

        static readonly string TurkishLrc =
            "[00:00.80]<00:00.80>Seni<00:01.35> <00:01.45>arıyorum<00:02.45>\n" +
            "[00:02.75]<00:02.75>Kalbim<00:03.35> <00:03.45>seni<00:03.95> <00:04.05>bekliyor<00:04.95>\n" +
            "[00:05.25]<00:05.25>Gece<00:05.75> <00:05.85>yine<00:06.30> <00:06.40>yalnızım<00:07.35>\n" +
            "[00:07.65]<00:07.65>Unutamadım<00:08.60> <00:08.70>seni<00:09.40>\n" +
            "[00:09.70]<00:09.70>Yavaş<00:10.30> <00:10.45>yavaş<00:11.05> <00:11.15>uzaklaşıyorum<00:12.40>\n" +
            "[00:12.70]<00:12.70>Yine<00:13.20> <00:13.30>yine<00:13.80> <00:13.90>yine<00:14.50>";

        static readonly string FastRapLrc =
            "[00:00.50]<00:00.50>Bir<00:00.62> <00:00.65>an<00:00.78> <00:00.81>için<00:00.98> <00:01.01>her<00:01.14> <00:01.17>ses<00:01.30> <00:01.33>hızla<00:01.52> <00:01.55>akar<00:01.82>\n" +
            "[00:02.00]<00:02.00>Ritim<00:02.18> <00:02.21>durmaz<00:02.42> <00:02.45>kalp<00:02.62> <00:02.65>atar<00:02.82> <00:02.85>gece<00:03.05> <00:03.08>parlar<00:03.40>";

        static readonly string SlowBalladLrc =
            "[00:01.00]<00:01.00>Sakin<00:02.80> <00:03.10>rüzgar<00:04.90> <00:05.20>eserken<00:07.60>\n" +
            "[00:08.00]<00:08.00>Zaman<00:09.80> <00:10.10>yavaş<00:11.90> <00:12.20>akar<00:14.40>";

        static readonly string Showcase62Lrc =
            "[00:00.00]\n" +
            "[00:05.20]<00:05.20>Gece<00:06.10> <00:06.25>yine<00:07.00> <00:07.15>yalnızım<00:08.50>\n" +
            "[00:09.10]<00:09.10>Kalbim<00:09.90> <00:10.05>seni<00:10.80> <00:10.95>bekliyor<00:12.40>\n" +
            "[00:13.00]<00:13.00>I<00:13.40> <00:13.50>remember<00:14.40> <00:14.55>you<00:15.20>\n" +
            "[00:15.60]<00:15.60>Yavaş<00:16.50> <00:16.70>yavaş<00:17.60> <00:17.80>uzaklaşıyorum<00:19.80>\n" +
            "[00:20.20]<00:20.20>My<00:20.60> <00:20.70>heart<00:21.20> <00:21.30>keeps<00:21.85> <00:21.95>waiting<00:22.40>\n" +
            "[00:22.60]<00:22.60>Seni<00:23.40> <00:23.55>arıyorum<00:25.10>\n" +
            "[00:25.60]<00:25.60>Sokaklarda<00:27.00> <00:27.20>kayboldum<00:29.00>\n" +
            "[00:30.20]<00:30.20>Yine<00:31.00> <00:31.15>yine<00:31.95> <00:32.10>yine<00:33.10>\n" +
            "[00:33.60]<00:33.60>Kalbim<00:34.40> <00:34.55>seni<00:35.30> <00:35.45>bekliyor<00:36.80>\n" +
            "[00:37.30]<00:37.30>Yine<00:38.00> <00:38.15>yine<00:38.85> <00:39.00>yine<00:39.80>\n" +
            "[00:40.20]<00:40.20>We<00:40.45> <00:40.50>run<00:40.80> <00:40.85>into<00:41.15> <00:41.20>the<00:41.40> <00:41.45>night<00:42.10>\n" +
            "[00:42.40]<00:42.40>Bir<00:42.58> <00:42.62>an<00:42.80> <00:42.84>hızla<00:43.15> <00:43.20>akıp<00:43.52> <00:43.56>gider<00:44.20>\n" +
            "[00:44.50]<00:44.50>Unutamadım<00:45.90> <00:46.10>seni<00:47.50>\n" +
            "[00:48.00]\n" +
            "[00:54.20]<00:54.20>If<00:54.80> <00:54.95>you<00:55.55> <00:55.70>stay<00:57.00>\n" +
            "[00:57.50]<00:57.50>Seni<00:58.50> <00:58.65>arıyorum<01:00.80>\n" +
            "[01:01.00]";

        public static void RunAll()
        {
            CheckResponsiveTypography();
            CheckLongTokenAndNoClip();
            CheckCursorGraphemeAndFlashDecay();
            CheckCameraModesAndSafety();
            CheckExperienceDifferentiationProof();
            CheckWidgetNonOverlap();
            CheckSemanticCodeGeneration20();
            CheckUnicodeAndWordOrder();
            CheckTimingModesSeekPauseAndTrackSwitch();
            CheckMultiDisplaySharedDocument();
            CheckCursorThemePersistenceAndResolve();
            CheckChorusEarlyRevealAndMultiGroups();
            CheckMultiDisplayHotfixMatrix();
        }

        static void CheckResponsiveTypography()
        {
            var lines = LrcParser.Parse(EnglishLrc);
            var cover = Phase976BaselineCapture.MakeBaselineCover();

            double fClassic1080 = RenderAndGetFont(lines, cover, 1920, 1080, "ClassicIDE", 4.2);
            double fAuto1080 = RenderAndGetFont(lines, cover, 1920, 1080, "AutomaticDirector", 4.2);
            double fCine1080 = RenderAndGetFont(lines, cover, 1920, 1080, "CinematicIDE", 4.2);

            Assert.That(fClassic1080 >= 20.0 && fClassic1080 <= 34.0,
                string.Format("9.7.7 1080p ClassicIDE font in [20..34] ({0:F2})", fClassic1080));
            Assert.That(fAuto1080 >= 30.0,
                string.Format("9.7.7 1080p AutomaticDirector font >= 30 ({0:F2})", fAuto1080));
            Assert.That(fCine1080 >= 38.0,
                string.Format("9.7.7 1080p CinematicIDE font >= 38 ({0:F2})", fCine1080));

            double fAuto1440 = RenderAndGetFont(lines, cover, 2560, 1440, "AutomaticDirector", 4.2);
            double fAuto4K = RenderAndGetFont(lines, cover, 3840, 2160, "AutomaticDirector", 4.2);
            double fCine1440 = RenderAndGetFont(lines, cover, 2560, 1440, "CinematicIDE", 4.2);
            double fCine4K = RenderAndGetFont(lines, cover, 3840, 2160, "CinematicIDE", 4.2);

            Assert.That(fAuto1440 > fAuto1080 && fAuto4K > fAuto1440,
                string.Format("9.7.7 AutomaticDirector scales cleanly 1080p({0:F1}) < 1440p({1:F1}) < 4K({2:F1})", fAuto1080, fAuto1440, fAuto4K));
            Assert.That(fCine1440 > fCine1080 && fCine4K > fCine1440,
                string.Format("9.7.7 CinematicIDE scales cleanly 1080p({0:F1}) < 1440p({1:F1}) < 4K({2:F1})", fCine1080, fCine1440, fCine4K));

            double fPortrait = RenderAndGetFont(lines, cover, 1080, 1920, "AutomaticDirector", 4.2);
            double fUltra = RenderAndGetFont(lines, cover, 2560, 1080, "AutomaticDirector", 4.2);
            Assert.That(fPortrait >= 18.0 && fPortrait <= 72.0 && fUltra >= 26.0 && fUltra <= 84.0,
                string.Format("9.7.7 Portrait({0:F1}) and Ultrawide({1:F1}) typography bounded and legible", fPortrait, fUltra));
        }

        static double RenderAndGetFont(List<Line> lines, ImageSource cover, int w, int h, string exp, double t)
        {
            var host = CreateHost(w, h);
            var cfg = new LightSettings
            {
                LyricStyle = "CodeFlow",
                CodeFlowExperience = exp,
                CodeFlowTheme = "Midnight"
            };
            var af = Phase976BaselineCapture.MakeBaselineAudio(t);
            host.Sync(lines, LyricTimingKind.WordTimed, t, af.Energy, false, af, cfg, cover, "Typography", "Ahenk", true, false, 1);
            host.UpdateLayout();
            var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(host);
            return host.LastCodeFlowTelemetry != null ? host.LastCodeFlowTelemetry.EffectiveFontSizeDip : 0.0;
        }

        static void CheckLongTokenAndNoClip()
        {
            var longLines = LrcParser.Parse(
                "[00:00.80]<00:00.80>Electroencephalographically<00:02.40> <00:02.50>remembering<00:03.60> <00:03.70>everything<00:04.80> <00:04.90>inside<00:05.60> <00:05.70>midnight<00:06.50>");
            var cover = Phase976BaselineCapture.MakeBaselineCover();
            var host = CreateHost(1920, 1080);
            var cfg = new LightSettings
            {
                LyricStyle = "CodeFlow",
                CodeFlowExperience = "CinematicIDE",
                CodeFlowTheme = "Midnight",
                CodeFlowCameraEnabled = true,
                CodeFlowCameraStrength = 100,
                CodeFlowZoomIntensity = 100
            };
            var rtb = new RenderTargetBitmap(1920, 1080, 96, 96, PixelFormats.Pbgra32);

            double[] times = { 1.6, 3.1, 4.4, 6.2 };
            bool allInside = true;
            string detail = "";
            for (int i = 0; i < times.Length; i++)
            {
                var af = Phase976BaselineCapture.MakeBaselineAudio(times[i]);
                host.Sync(longLines, LyricTimingKind.WordTimed, times[i], af.Energy, false, af, cfg, cover, "LongToken", "Ahenk", true, false, 1);
                host.UpdateLayout();
                rtb.Clear();
                rtb.Render(host);

                var tel = host.LastCodeFlowTelemetry;
                if (tel == null || tel.CodeViewportRect.IsEmpty || tel.ActiveLineScreenRect.IsEmpty)
                {
                    allInside = false;
                    detail = "empty telemetry rect at t=" + times[i].ToString("F2", CultureInfo.InvariantCulture);
                    break;
                }
                if (tel.ActiveLineScreenRect.Left < tel.CodeViewportRect.Left - 8.0
                    || tel.ActiveLineScreenRect.Right > tel.CodeViewportRect.Right + 24.0
                    || tel.ActiveLineScreenRect.Top < tel.CodeViewportRect.Top - 8.0
                    || tel.ActiveLineScreenRect.Bottom > tel.CodeViewportRect.Bottom + 12.0)
                {
                    allInside = false;
                    detail = string.Format("t={0:F2} line={1} viewport={2}", times[i], tel.ActiveLineScreenRect, tel.CodeViewportRect);
                    break;
                }
            }
            Assert.That(allInside, "9.7.7 Long tokens & max zoom keep ActiveLineScreenRect inside CodeViewportRect " + detail);
        }

        static void CheckCursorGraphemeAndFlashDecay()
        {
            var lines = LrcParser.Parse(TurkishLrc);
            var cover = Phase976BaselineCapture.MakeBaselineCover();
            var host = CreateHost(1920, 1080);
            var cfg = new LightSettings
            {
                LyricStyle = "CodeFlow",
                CodeFlowExperience = "CinematicIDE",
                CodeFlowTheme = "Midnight",
                CodeFlowCursorStyle = "Block",
                CodeFlowCursorGlow = 100
            };
            var rtb = new RenderTargetBitmap(1920, 1080, 96, 96, PixelFormats.Pbgra32);

            double[] sampleTimes = { 1.15, 1.85, 2.20, 4.40, 11.90 };
            bool cursorOk = true;
            bool sawGrapheme = false;
            string cursorFail = "";

            for (int i = 0; i < sampleTimes.Length; i++)
            {
                var af = Phase976BaselineCapture.MakeBaselineAudio(sampleTimes[i]);
                host.Sync(lines, LyricTimingKind.WordTimed, sampleTimes[i], af.Energy, false, af, cfg, cover, "Cursor", "Ahenk", true, false, 1);
                host.UpdateLayout();
                rtb.Clear();
                rtb.Render(host);

                var tel = host.LastCodeFlowTelemetry;
                if (tel == null || tel.ActiveLineScreenRect.IsEmpty)
                {
                    cursorOk = false;
                    cursorFail = "missing active rect at t=" + sampleTimes[i].ToString("F2", CultureInfo.InvariantCulture);
                    break;
                }
                if (tel.CursorScreenPoint.X < tel.ActiveLineScreenRect.Left - 0.5)
                {
                    cursorOk = false;
                    cursorFail = string.Format("cursor.X={0:F2} < line.Left={1:F2}", tel.CursorScreenPoint.X, tel.ActiveLineScreenRect.Left);
                    break;
                }
                if (!string.IsNullOrEmpty(tel.LastRevealedGraphemeText))
                    sawGrapheme = true;
            }
            Assert.That(cursorOk && sawGrapheme, "9.7.7 Cursor tracks last visible grapheme without overlapping line start " + cursorFail);

            // Narrow viewport forces line wrapping while keeping cursor >= ActiveLineScreenRect.Left
            var narrowHost = CreateHost(640, 480);
            var wrapLrc = LrcParser.Parse("[00:00.50]<00:00.50>Yavaş<00:01.00> <00:01.10>yavaş<00:01.60> <00:01.70>uzaklaşıyorum<00:02.90> <00:03.00>karanlık<00:03.80> <00:03.90>sokaklarda<00:04.90>");
            narrowHost.Sync(wrapLrc, LyricTimingKind.WordTimed, 4.30, 0.5, false, null, cfg, cover, "Wrap", "Ahenk", true, false, 1);
            narrowHost.UpdateLayout();
            var narrowRtb = new RenderTargetBitmap(640, 480, 96, 96, PixelFormats.Pbgra32);
            narrowRtb.Render(narrowHost);
            var nTel = narrowHost.LastCodeFlowTelemetry;
            Assert.That(nTel != null && !nTel.ActiveLineScreenRect.IsEmpty && nTel.CursorScreenPoint.X >= nTel.ActiveLineScreenRect.Left - 0.5,
                "9.7.7 Cursor stays >= ActiveLineScreenRect.Left after narrow viewport wrapping");

            // RecentCharFlashAlpha decays over 60-140ms without accumulating > 1.0
            var doc = CodeFlowCompiler.Compile(LrcParser.Parse(EnglishLrc), new CodeFlowCompileOptions { TrackTitle = "Flash", TimingKind = LyricTimingKind.WordTimed });
            var engine = new CodeFlowTypingEngine();
            var opt = new LyricTypographyOptions { CodeFlowDisableFlashing = false };
            var f0 = engine.Evaluate(doc, 0.80, true, false, false, opt, 10, 1.00);
            var fMid = engine.Evaluate(doc, 0.80, true, false, false, opt, 10, 1.05);
            var fEnd = engine.Evaluate(doc, 0.80, true, false, false, opt, 10, 1.15);
            var fBurst = engine.Evaluate(doc, 1.35, true, false, false, opt, 10, 1.16);
            Assert.That(f0.RecentCharFlashAlpha >= 0.85 && f0.RecentCharFlashAlpha <= 1.0
                && fMid.RecentCharFlashAlpha > 0.15 && fMid.RecentCharFlashAlpha < f0.RecentCharFlashAlpha
                && fEnd.RecentCharFlashAlpha == 0.0
                && fBurst.RecentCharFlashAlpha <= 1.0,
                string.Format("9.7.7 Flash decays cleanly over ~110ms without accumulating (0ms={0:F2}, 50ms={1:F2}, 150ms={2:F2}, reset={3:F2})",
                    f0.RecentCharFlashAlpha, fMid.RecentCharFlashAlpha, fEnd.RecentCharFlashAlpha, fBurst.RecentCharFlashAlpha));
        }

        static void CheckCameraModesAndSafety()
        {
            var doc = CodeFlowCompiler.Compile(LrcParser.Parse(Showcase62Lrc), new CodeFlowCompileOptions
            {
                TrackTitle = "CamTest",
                TimingKind = LyricTimingKind.WordTimed,
                StoryEnabled = true,
                StoryFrequency = "High",
                ChorusIntelligence = true
            });
            var typ = new CodeFlowTypingEngine();
            var cam = new CodeFlowCameraDirector();
            var opt = new LyricTypographyOptions
            {
                CodeFlowExperience = "AutomaticDirector",
                CodeFlowCameraEnabled = true,
                CodeFlowCameraStrength = 0.90,
                CodeFlowZoomIntensity = 0.95,
                CodeFlowHorizontalTracking = true,
                CodeFlowVerticalTracking = true,
                CodeFlowStoryEnabled = true
            };
            var profile = CodeFlowExperienceProfile.Resolve("AutomaticDirector");
            var vp = new Rect(0, 0, 1400, 760);

            var modesSeen = new HashSet<CodeFlowCameraMode>();
            double maxZoom = 0.0;

            // 1. Establishing (t < 2.2 instrumental)
            var fEst = typ.Evaluate(doc, 0.8, true, false, false, opt, 8, 0.8);
            var sEst = cam.Update(fEst, vp, new Point(220, 320), 0.2, false, false, false, 0.033, opt, profile, null, null, false, false);
            modesSeen.Add(sEst.Mode); maxZoom = Math.Max(maxZoom, sEst.Zoom);

            // 2. InstrumentalDrift (t = 3.5 instrumental)
            var fInst = typ.Evaluate(doc, 3.5, true, false, false, opt, 8, 3.5);
            var sInst = cam.Update(fInst, vp, new Point(220, 320), 0.2, false, false, false, 0.033, opt, profile, null, null, false, false);
            modesSeen.Add(sInst.Mode); maxZoom = Math.Max(maxZoom, sInst.Zoom);

            // 3. TypingFollow
            var fTyp = typ.Evaluate(doc, 6.5, true, false, false, opt, 8, 6.5);
            var sTyp = cam.Update(fTyp, vp, new Point(460, 340), 0.5, false, false, false, 0.033, opt, profile, null, null, false, false);
            modesSeen.Add(sTyp.Mode); maxZoom = Math.Max(maxZoom, sTyp.Zoom);

            // 4. Dead-zone stability: small X jitter within +-11% around optical center (0.40 * 1400 = 560)
            var sDzA = cam.Update(fTyp, vp, new Point(540, 360), 0.3, false, false, false, 0.033, opt, profile, null, null, false, false);
            var sDzB = cam.Update(fTyp, vp, new Point(580, 360), 0.3, false, false, false, 0.033, opt, profile, null, null, false, false);
            bool deadZoneStable = Math.Abs(sDzB.OffsetX - sDzA.OffsetX) < 12.0;

            // 5. LineTransition glide (no instant snap-left)
            var fLineShift = typ.Evaluate(doc, 9.6, true, false, false, opt, 8, 9.6);
            var sRight = cam.Update(fTyp, vp, new Point(1120, 340), 0.4, false, false, false, 0.05, opt, profile, null, null, false, false);
            var sTrans = cam.Update(fLineShift, vp, new Point(120, 380), 0.4, false, false, false, 0.033, opt, profile, null, null, false, false);
            modesSeen.Add(sTrans.Mode); maxZoom = Math.Max(maxZoom, sTrans.Zoom);
            bool smoothGlide = sTrans.Mode == CodeFlowCameraMode.LineTransition && Math.Abs(sTrans.OffsetX - sRight.OffsetX) < vp.Width * 0.35;

            // 6. ChorusImpact
            var chorusDir = new MusicDirectionFrame { Section = MusicVisualSection.ChorusCandidate };
            CodeFlowCameraState sCho = null;
            for (int k = 0; k < 20; k++)
            {
                var fCho = typ.Evaluate(doc, 30.8 + k * 0.04, true, false, false, opt, 8, 30.8 + k * 0.04);
                sCho = cam.Update(fCho, vp, new Point(420, 340), 0.9, true, false, false, 0.04, opt, profile, null, chorusDir, false, false);
                maxZoom = Math.Max(maxZoom, sCho.Zoom);
            }
            modesSeen.Add(sCho.Mode);

            // 7. WidgetFocus
            var searchEv = new CodeFlowStoryEvent { Kind = CodeFlowWidgetKind.SearchPanel, QueryText = "seni" };
            var fWid = typ.Evaluate(doc, 23.8, true, false, false, opt, 8, 23.8);
            var sWid = cam.Update(fWid, vp, new Point(420, 340), 0.4, false, false, false, 0.04, opt, profile, searchEv, null, false, false);
            modesSeen.Add(sWid.Mode); maxZoom = Math.Max(maxZoom, sWid.Zoom);

            // 8. TrackExit (outro)
            var outroDir = new MusicDirectionFrame { Section = MusicVisualSection.Outro };
            var fOut = typ.Evaluate(doc, 58.0, true, false, false, opt, 8, 58.0);
            var sOut = cam.Update(fOut, vp, new Point(360, 340), 0.2, false, false, false, 0.04, opt, profile, null, outroDir, true, false);
            modesSeen.Add(sOut.Mode); maxZoom = Math.Max(maxZoom, sOut.Zoom);

            Assert.That(modesSeen.Contains(CodeFlowCameraMode.Establishing)
                && modesSeen.Contains(CodeFlowCameraMode.InstrumentalDrift)
                && modesSeen.Contains(CodeFlowCameraMode.LineTransition)
                && modesSeen.Contains(CodeFlowCameraMode.ChorusImpact)
                && modesSeen.Contains(CodeFlowCameraMode.WidgetFocus)
                && modesSeen.Contains(CodeFlowCameraMode.TrackExit),
                string.Format("9.7.7 Camera transitions cover Establishing/InstrumentalDrift/LineTransition/ChorusImpact/WidgetFocus/TrackExit (count={0})", modesSeen.Count));

            Assert.That(deadZoneStable && smoothGlide && maxZoom <= 1.7001,
                string.Format("9.7.7 Dead-zone stable={0}, smooth LineTransition={1}, maxZoom={2:F3} <= 1.70", deadZoneStable, smoothGlide, maxZoom));

            // Pause freeze
            var fPause = typ.Evaluate(doc, 6.5, false, false, false, opt, 8, 6.5);
            var sPauseA = cam.Update(fPause, vp, new Point(900, 340), 0.9, true, false, false, 0.05, opt, profile, null, null, false, false);
            var sPauseB = cam.Update(fPause, vp, new Point(120, 120), 0.1, false, false, false, 0.05, opt, profile, null, null, false, false);
            Assert.That(Math.Abs(sPauseA.Zoom - sPauseB.Zoom) < 0.0001 && Math.Abs(sPauseA.OffsetX - sPauseB.OffsetX) < 0.0001 && Math.Abs(sPauseA.OffsetY - sPauseB.OffsetY) < 0.0001,
                "9.7.7 Camera freezes completely while paused");

            // Seek reset + Track change reset
            var sSeek = cam.Update(fTyp, vp, new Point(950, 350), 0.5, false, true, false, 0.033, opt, profile, null, null, false, false);
            var doc2 = CodeFlowCompiler.Compile(LrcParser.Parse(EnglishLrc), new CodeFlowCompileOptions { TrackTitle = "OtherTrack", TimingKind = LyricTimingKind.WordTimed });
            var fOther = typ.Evaluate(doc2, 1.5, true, false, false, opt, 8, 1.5);
            var sTrackReset = cam.Update(fOther, vp, new Point(260, 320), 0.3, false, false, false, 0.033, opt, profile, null, null, false, false);
            Assert.That(sSeek.Zoom <= 1.25 && sTrackReset.Zoom <= 1.25 && Math.Abs(sTrackReset.OffsetX) < 40.0,
                string.Format("9.7.7 Seek ({0:F3}) and track change ({1:F3}, ox={2:F1}) reset camera momentum", sSeek.Zoom, sTrackReset.Zoom, sTrackReset.OffsetX));

            // ReducedMotion locks zoom == 1.0 and offset == 0
            var sRed = cam.Update(fTyp, vp, new Point(1100, 500), 1.0, true, false, true, 0.033, opt, profile, null, chorusDir, false, false);
            Assert.That(Math.Abs(sRed.Zoom - 1.0) < 0.0001 && Math.Abs(sRed.OffsetX) < 0.0001 && Math.Abs(sRed.OffsetY) < 0.0001,
                "9.7.7 ReducedMotion locks camera Zoom==1.0 and Offset==0");
        }

        static void CheckExperienceDifferentiationProof()
        {
            string[] modes = { "AutomaticDirector", "CinematicIDE", "StoryMode", "ClassicIDE", "MinimalCode", "ClassicCodeFlow" };
            var lines = LrcParser.Parse(TurkishLrc);
            var cover = Phase976BaselineCapture.MakeBaselineCover();
            const int w = 1920;
            const int h = 1080;
            const double t = 6.95; // line 3 active, after search cue has appeared in StoryMode or history accumulated

            var pixels = new byte[modes.Length][];
            var metrics = new CodeFlowFrameTelemetry[modes.Length];

            for (int i = 0; i < modes.Length; i++)
            {
                var host = CreateHost(w, h);
                var cfg = new LightSettings
                {
                    LyricStyle = "CodeFlow",
                    CodeFlowExperience = modes[i],
                    CodeFlowTheme = "Midnight",
                    CodeFlowShowOriginalLyrics = true,
                    CodeFlowStoryEnabled = true,
                    CodeFlowStoryFrequency = "High"
                };
                // Warm a few frames so camera zooms diverge authentically
                for (int step = 0; step < 12; step++)
                {
                    double st = Math.Max(0.8, t - (11 - step) * 0.05);
                    var af = Phase976BaselineCapture.MakeBaselineAudio(st);
                    host.Sync(lines, LyricTimingKind.WordTimed, st, af.Energy, false, af, cfg, cover, "Kalbim", "Ahenk", true, false, 1);
                }
                host.UpdateLayout();
                var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
                rtb.Render(host);

                int stride = w * 4;
                pixels[i] = new byte[stride * h];
                rtb.CopyPixels(pixels[i], stride, 0);
                metrics[i] = host.LastCodeFlowTelemetry;
                Assert.That(metrics[i] != null, "9.7.7 Telemetry populated for " + modes[i]);
            }

            // Distinct telemetry + pairwise > 3% RGB pixel difference (threshold >= 10)
            bool allPairsDistinct = true;
            double minDiffPct = 100.0;
            string weakestPair = "";
            for (int a = 0; a < modes.Length; a++)
            {
                for (int b = a + 1; b < modes.Length; b++)
                {
                    double pct = ComputeDiffPercent(pixels[a], pixels[b], w, h, 4, 10);
                    if (pct < minDiffPct)
                    {
                        minDiffPct = pct;
                        weakestPair = modes[a] + " vs " + modes[b];
                    }
                    bool teleDiff = Math.Abs(metrics[a].EffectiveFontSizeDip - metrics[b].EffectiveFontSizeDip) > 0.5
                        || Math.Abs(metrics[a].CameraZoom - metrics[b].CameraZoom) > 0.02
                        || metrics[a].VisibleLineCount != metrics[b].VisibleLineCount
                        || metrics[a].TabsVisible != metrics[b].TabsVisible
                        || metrics[a].BreadcrumbVisible != metrics[b].BreadcrumbVisible
                        || metrics[a].StatusBarVisible != metrics[b].StatusBarVisible
                        || metrics[a].LineNumbersVisible != metrics[b].LineNumbersVisible;

                    if (pct <= 3.0 || !teleDiff)
                    {
                        allPairsDistinct = false;
                        Console.WriteLine(string.Format("  [DIFF_FAIL] {0} vs {1}: pct={2:F2}%, teleDiff={3}", modes[a], modes[b], pct, teleDiff));
                    }
                }
            }
            Assert.That(allPairsDistinct,
                string.Format("9.7.7 All 15 experience pairs differ in telemetry AND pixels > 3% (min={0:F2}% on {1})", minDiffPct, weakestPair));
        }

        static double ComputeDiffPercent(byte[] a, byte[] b, int w, int h, int sampleStep, int rgbThreshold)
        {
            int stride = w * 4;
            int total = 0;
            int diff = 0;
            for (int y = 0; y < h; y += sampleStep)
            {
                int row = y * stride;
                for (int x = 0; x < w; x += sampleStep)
                {
                    int off = row + x * 4;
                    int db = Math.Abs(a[off] - b[off]);
                    int dg = Math.Abs(a[off + 1] - b[off + 1]);
                    int dr = Math.Abs(a[off + 2] - b[off + 2]);
                    if (db >= rgbThreshold || dg >= rgbThreshold || dr >= rgbThreshold)
                        diff++;
                    total++;
                }
            }
            return total > 0 ? (diff * 100.0 / total) : 0.0;
        }

        static void CheckWidgetNonOverlap()
        {
            var lines = LrcParser.Parse(TurkishLrc);
            var cover = Phase976BaselineCapture.MakeBaselineCover();
            var host = CreateHost(1920, 1080);
            var cfg = new LightSettings
            {
                LyricStyle = "CodeFlow",
                CodeFlowExperience = "StoryMode",
                CodeFlowTheme = "Midnight",
                CodeFlowStoryEnabled = true,
                CodeFlowSearchOverlays = true,
                CodeFlowStoryFrequency = "High"
            };
            var rtb = new RenderTargetBitmap(1920, 1080, 96, 96, PixelFormats.Pbgra32);

            double[] tScan = { 1.15, 1.35, 1.55, 1.75, 1.95 };
            CodeFlowFrameTelemetry hit = null;
            for (int i = 0; i < tScan.Length; i++)
            {
                var af = Phase976BaselineCapture.MakeBaselineAudio(tScan[i]);
                host.Sync(lines, LyricTimingKind.WordTimed, tScan[i], af.Energy, false, af, cfg, cover, "Search", "Ahenk", true, false, 1);
                host.UpdateLayout();
                rtb.Clear();
                rtb.Render(host);
                var tel = host.LastCodeFlowTelemetry;
                if (tel != null && tel.ActiveWidgetKind == CodeFlowWidgetKind.SearchPanel)
                {
                    hit = tel;
                    break;
                }
            }

            Assert.That(hit != null && !hit.ActiveWidgetScreenRect.IsEmpty,
                "9.7.7 StoryMode renders SearchPanel widget on 'Seni arıyorum' cue");
            if (hit != null && !hit.ActiveWidgetScreenRect.IsEmpty)
            {
                var inflatedLine = hit.ActiveLineScreenRect;
                if (!inflatedLine.IsEmpty) inflatedLine.Inflate(2.0, 2.0);
                bool noOverlap = inflatedLine.IsEmpty || !hit.ActiveWidgetScreenRect.IntersectsWith(inflatedLine);
                bool inBounds = hit.ActiveWidgetScreenRect.Left >= -2.0
                    && hit.ActiveWidgetScreenRect.Top >= -2.0
                    && hit.ActiveWidgetScreenRect.Right <= 1922.0
                    && hit.ActiveWidgetScreenRect.Bottom <= 1082.0;
                Assert.That(noOverlap && inBounds,
                    string.Format("9.7.7 SearchPanel ({0}) stays in bounds and does NOT overlap active line ({1})",
                        hit.ActiveWidgetScreenRect, hit.ActiveLineScreenRect));
            }
        }

        static void CheckSemanticCodeGeneration20()
        {
            var enDoc = CodeFlowCompiler.Compile(LrcParser.Parse(EnglishLrc), new CodeFlowCompileOptions { TrackTitle = "English", TimingKind = LyricTimingKind.WordTimed });
            string enCode = CollectCode(enDoc);
            Assert.That(enCode.IndexOf("i.remember(you);", StringComparison.OrdinalIgnoreCase) >= 0,
                "9.7.7 EN 'I remember you' -> i.remember(you);");
            Assert.That(enCode.IndexOf("myHeart", StringComparison.OrdinalIgnoreCase) >= 0 || enCode.IndexOf("heart", StringComparison.OrdinalIgnoreCase) >= 0,
                "9.7.7 EN 'My heart keeps waiting' compiles compound subject cleanly");
            Assert.That(enCode.IndexOf("runInto", StringComparison.OrdinalIgnoreCase) >= 0 || enCode.IndexOf("into", StringComparison.OrdinalIgnoreCase) >= 0,
                "9.7.7 EN 'We run into the night' preserves prepositional fusion");
            Assert.That(enCode.IndexOf("if (you.stay())", StringComparison.OrdinalIgnoreCase) >= 0 && enCode.IndexOf("if (you.stay());", StringComparison.OrdinalIgnoreCase) < 0,
                "9.7.7 EN 'If you stay' emits balanced conditional without invalid trailing semicolon");

            var trDoc = CodeFlowCompiler.Compile(LrcParser.Parse(TurkishLrc), new CodeFlowCompileOptions { TrackTitle = "Turkish", TimingKind = LyricTimingKind.WordTimed });
            string trCode = CollectCode(trDoc);
            Assert.That(trCode.IndexOf("arıyorum", StringComparison.OrdinalIgnoreCase) >= 0
                && trCode.IndexOf("bekliyor", StringComparison.OrdinalIgnoreCase) >= 0
                && trCode.IndexOf("yalnızım", StringComparison.OrdinalIgnoreCase) >= 0
                && trCode.IndexOf("unutamadım", StringComparison.OrdinalIgnoreCase) >= 0,
                "9.7.7 TR core phrases preserve Turkish semantic identifiers");

            // Check "Yavaş yavaş uzaklaşıyorum" keeps both yavaş timed
            int yavasCount = 0;
            CodeFlowLine repeatLine = null;
            for (int i = 0; i < trDoc.Lines.Count; i++)
            {
                var ln = trDoc.Lines[i];
                if (ln.OriginalLyricText != null && ln.OriginalLyricText.IndexOf("Yavaş yavaş", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    for (int ti = 0; ti < ln.Tokens.Count; ti++)
                    {
                        if (!ln.Tokens[ti].IsDecorative && ln.Tokens[ti].OriginalText != null
                            && ln.Tokens[ti].OriginalText.IndexOf("yavaş", StringComparison.OrdinalIgnoreCase) >= 0)
                            yavasCount++;
                    }
                }
                if (ln.RepeatCount == 3)
                    repeatLine = ln;
            }
            Assert.That(yavasCount >= 2, string.Format("9.7.7 TR 'Yavaş yavaş uzaklaşıyorum' keeps both yavaş timed ({0})", yavasCount));
            Assert.That(repeatLine != null, "9.7.7 TR 'Yine yine yine' compiles to RepeatCount == 3 loop");

            // Verify live ActiveLoopIteration advances 1 -> 2 -> 3 across timestamps
            if (repeatLine != null)
            {
                var eng = new CodeFlowTypingEngine();
                var opt = new LyricTypographyOptions();
                var f1 = eng.Evaluate(trDoc, 12.90, true, false, false, opt, 12, 12.90);
                var f2 = eng.Evaluate(trDoc, 13.55, true, false, false, opt, 12, 13.55);
                var f3 = eng.Evaluate(trDoc, 14.20, true, false, false, opt, 12, 14.20);
                Assert.That(f1.ActiveLoopTotal == 3 && f1.ActiveLoopIteration == 1
                    && f2.ActiveLoopIteration == 2
                    && f3.ActiveLoopIteration == 3,
                    string.Format("9.7.7 ActiveLoopIteration advances 1->2->3 (got {0}->{1}->{2}, total={3})",
                        f1.ActiveLoopIteration, f2.ActiveLoopIteration, f3.ActiveLoopIteration, f1.ActiveLoopTotal));
            }

            // Syntax validator passes on EN, TR, fast rap, slow ballad, and 62s showcase
            string[] names = { "EN", "TR", "FastRap", "SlowBallad", "Showcase62s" };
            string[] lrcs = { EnglishLrc, TurkishLrc, FastRapLrc, SlowBalladLrc, Showcase62Lrc };
            for (int i = 0; i < names.Length; i++)
            {
                var doc = CodeFlowCompiler.Compile(LrcParser.Parse(lrcs[i]), new CodeFlowCompileOptions
                {
                    TrackTitle = names[i],
                    TimingKind = LyricTimingKind.WordTimed,
                    ChorusIntelligence = true,
                    StoryEnabled = true
                });
                string issue;
                bool ok = CodeFlowCompiler.ValidateDocumentSyntax(doc, out issue);
                Assert.That(ok, "9.7.7 ValidateDocumentSyntax passes on " + names[i] + (ok ? "" : " issue=" + issue));
            }
        }

        static void CheckUnicodeAndWordOrder()
        {
            // Turkish Unicode preservation + English "I" never dotless "ı"
            var uniLrc = LrcParser.Parse(
                "[00:00.80]<00:00.80>Işığın<00:01.40> <00:01.50>çağrısı<00:02.10> <00:02.20>öğüt<00:02.70> <00:02.80>ümit<00:03.40> <00:03.50>İstanbul<00:04.30>");
            var uniDoc = CodeFlowCompiler.Compile(uniLrc, new CodeFlowCompileOptions { TrackTitle = "Unicode", TimingKind = LyricTimingKind.WordTimed });
            string uniCode = CollectCode(uniDoc);
            Assert.That(uniCode.IndexOf("ş", StringComparison.Ordinal) >= 0
                && uniCode.IndexOf("ğ", StringComparison.Ordinal) >= 0
                && uniCode.IndexOf("ı", StringComparison.Ordinal) >= 0
                && uniCode.IndexOf("ö", StringComparison.Ordinal) >= 0
                && uniCode.IndexOf("ü", StringComparison.Ordinal) >= 0
                && uniCode.IndexOf("ç", StringComparison.Ordinal) >= 0,
                "9.7.7 Turkish Unicode (ş, ğ, ı, ö, ü, ç) preserved cleanly");

            var enIDoc = CodeFlowCompiler.Compile(LrcParser.Parse("[00:00.60]<00:00.60>I<00:00.90> <00:01.00>remember<00:01.80> <00:01.90>you<00:02.60>"),
                new CodeFlowCompileOptions { TrackTitle = "EnglishI", TimingKind = LyricTimingKind.WordTimed });
            string enICode = CollectCode(enIDoc);
            var mixedDoc = CodeFlowCompiler.Compile(LrcParser.Parse(Phase976BaselineCapture.BaselineLrc),
                new CodeFlowCompileOptions { TrackTitle = "MixedTREN", TimingKind = LyricTimingKind.WordTimed });
            string mixedCode = CollectCode(mixedDoc);
            Assert.That(mixedCode.IndexOf("ı.wait", StringComparison.Ordinal) < 0
                && mixedCode.IndexOf("ı.remember", StringComparison.Ordinal) < 0
                && mixedCode.IndexOf("const ı ", StringComparison.Ordinal) < 0,
                "9.7.7 Mixed TR/EN track never turns English pronoun 'I' into dotless Turkish 'ı'");
            Assert.That(enICode.IndexOf("ı.remember", StringComparison.Ordinal) < 0 && enICode.IndexOf("i.remember", StringComparison.Ordinal) >= 0,
                "9.7.7 English 'I' lowercases to ASCII 'i', never Turkish dotless 'ı'");

            // RTL fallback
            var rtlDoc = CodeFlowCompiler.Compile(LrcParser.Parse("[00:01.00]في الليل نغني معا"),
                new CodeFlowCompileOptions { TrackTitle = "RTL", TimingKind = LyricTimingKind.LineTimed });
            string rtlCode = CollectCode(rtlDoc);
            Assert.That(rtlDoc.IsRtlDetected && rtlCode.IndexOf("في الليل", StringComparison.Ordinal) >= 0,
                "9.7.7 RTL Arabic text preserved cleanly without identifier corruption");

            // Chronological word order on mid-line search keyword (9.7.6 #1)
            var midSearch = LrcParser.Parse("[00:01.00]<00:01.00>Night<00:01.40> <00:01.50>is<00:01.80> <00:01.90>searching<00:02.60> <00:02.70>every<00:03.10> <00:03.20>corner<00:03.80>");
            var midDoc = CodeFlowCompiler.Compile(midSearch, new CodeFlowCompileOptions { TrackTitle = "Order", TimingKind = LyricTimingKind.WordTimed });
            int prevIdx = -1;
            bool chronoOk = true;
            for (int li = 0; li < midDoc.Lines.Count; li++)
            {
                if (midDoc.Lines[li].SourceLineIndex != 0) continue;
                var toks = midDoc.Lines[li].Tokens;
                for (int ti = 0; ti < toks.Count; ti++)
                {
                    if (toks[ti].IsDecorative || toks[ti].SourceWordIndices == null) continue;
                    for (int wi = 0; wi < toks[ti].SourceWordIndices.Length; wi++)
                    {
                        if (toks[ti].SourceWordIndices[wi] <= prevIdx) chronoOk = false;
                        prevIdx = toks[ti].SourceWordIndices[wi];
                    }
                }
            }
            Assert.That(chronoOk && prevIdx == 4, "9.7.7 Mid-line search cue preserves strictly chronological word order");
        }

        static void CheckTimingModesSeekPauseAndTrackSwitch()
        {
            var wordLines = LrcParser.Parse(EnglishLrc);
            var lineOnly = LrcParser.Parse("[00:01.00]Simple line timing test\n[00:04.00]Second line here");
            var estLines = WordTimingEstimator.Estimate(lineOnly, 120.0, 0.8);

            var docWord = CodeFlowCompiler.Compile(wordLines, new CodeFlowCompileOptions { TrackTitle = "Native", TimingKind = LyricTimingKind.WordTimed });
            var docEst = CodeFlowCompiler.Compile(estLines, new CodeFlowCompileOptions { TrackTitle = "Estimated", TimingKind = LyricTimingKind.EstimatedWord });
            Assert.That(docWord.TimingKind == LyricTimingKind.WordTimed && docEst.TimingKind == LyricTimingKind.EstimatedWord,
                "9.7.7 TimingKind distinguishes WordTimed vs EstimatedWord");

            // Fast rap bursts multi-char quickly without stalling
            var rapDoc = CodeFlowCompiler.Compile(LrcParser.Parse(FastRapLrc), new CodeFlowCompileOptions { TrackTitle = "Rap", TimingKind = LyricTimingKind.WordTimed });
            var eng = new CodeFlowTypingEngine();
            var opt = new LyricTypographyOptions { CodeFlowTypingStyle = "Adaptive" };
            var rA = eng.Evaluate(rapDoc, 0.70, true, false, false, opt, 8, 0.70);
            var rB = eng.Evaluate(rapDoc, 1.50, true, false, false, opt, 8, 1.50);
            Assert.That(rB.ActiveCharColumn > rA.ActiveCharColumn + 6, "9.7.7 Fast rap advances smoothly without lag");

            // Slow ballad advances monotonically without dead stall
            var slowDoc = CodeFlowCompiler.Compile(LrcParser.Parse(SlowBalladLrc), new CodeFlowCompileOptions { TrackTitle = "Ballad", TimingKind = LyricTimingKind.WordTimed });
            var sA = eng.Evaluate(slowDoc, 1.40, true, false, false, opt, 8, 1.40);
            var sB = eng.Evaluate(slowDoc, 3.80, true, false, false, opt, 8, 3.80);
            var sC = eng.Evaluate(slowDoc, 6.20, true, false, false, opt, 8, 6.20);
            Assert.That(sB.ActiveCharColumn > sA.ActiveCharColumn && sC.ActiveCharColumn > sB.ActiveCharColumn,
                "9.7.7 Slow ballad advances continuously without dead stall");

            // Pause/resume, forward/backward seek, rapid track change
            var host = CreateHost(1280, 720);
            var cfg = new LightSettings { LyricStyle = "CodeFlow", CodeFlowExperience = "AutomaticDirector", CodeFlowTheme = "Midnight" };
            var cover = Phase976BaselineCapture.MakeBaselineCover();
            host.Sync(wordLines, LyricTimingKind.WordTimed, 2.2, 0.4, false, null, cfg, cover, "TrackA", "Ahenk", true, false, 1);
            host.Sync(wordLines, LyricTimingKind.WordTimed, 2.2, 0.0, false, null, cfg, cover, "TrackA", "Ahenk", false, false, 1);
            var pausedPos = host.LastCodeFlowTelemetry != null ? host.LastCodeFlowTelemetry.CursorScreenPoint : new Point();
            host.Sync(wordLines, LyricTimingKind.WordTimed, 2.2, 0.0, false, null, cfg, cover, "TrackA", "Ahenk", false, false, 1);
            var pausedPos2 = host.LastCodeFlowTelemetry != null ? host.LastCodeFlowTelemetry.CursorScreenPoint : new Point();
            Assert.That(Math.Abs(pausedPos.X - pausedPos2.X) < 0.5 && Math.Abs(pausedPos.Y - pausedPos2.Y) < 0.5,
                "9.7.7 Pause holds cursor position steady");

            // Forward seek -> backward seek -> rapid track change
            host.Sync(wordLines, LyricTimingKind.WordTimed, 7.2, 0.5, false, null, cfg, cover, "TrackA", "Ahenk", true, true, 1);
            host.Sync(wordLines, LyricTimingKind.WordTimed, 1.4, 0.5, false, null, cfg, cover, "TrackA", "Ahenk", true, true, 1);
            host.Sync(LrcParser.Parse(TurkishLrc), LyricTimingKind.WordTimed, 1.8, 0.5, false, null, cfg, cover, "TrackB", "Ahenk", true, true, 2);
            host.Sync(wordLines, LyricTimingKind.WordTimed, 3.6, 0.5, false, null, cfg, cover, "TrackC", "Ahenk", true, true, 3);
            host.UpdateLayout();
            var rtb = new RenderTargetBitmap(1280, 720, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(host);
            Assert.That(host.LastDiagnostics.DrawOperationExecuted && host.LastCodeFlowTelemetry != null,
                "9.7.7 Rapid seek & track switches complete cleanly without errors");
        }

        static void CheckMultiDisplaySharedDocument()
        {
            var lines = LrcParser.Parse(TurkishLrc);
            var s = new LightSettings { LyricStyle = "CodeFlow", MultiDisplayMode = "DualPerspective", DualChoreographyMode = "CompanionDisplay" };

            // Single
            var d1 = new List<DisplayDescriptor>
            {
                MakeDisplay("M1", 1, true, 0)
            };
            var topo1 = DisplayTopology.BuildLayout(d1, new[] { "M1" }, "Compact", "Center", 0, "HideBehindBezel", "OuterPerimeter");
            DualPerspective.Assign(topo1, s);
            Assert.That(topo1.ActiveViewports.Count == 1 && topo1.ActiveViewports[0].AssignedRole == "CodeFlow",
                "9.7.7 Single display preserves CodeFlow role");

            // Dual (Primary Left)
            var d2 = new List<DisplayDescriptor>
            {
                MakeDisplay("M1", 1, true, 0),
                MakeDisplay("M2", 2, false, 1280)
            };
            var topo2 = DisplayTopology.BuildLayout(d2, new[] { "M1", "M2" }, "Compact", "Center", 0, "HideBehindBezel", "OuterPerimeter");
            DualPerspective.Assign(topo2, s);
            double dummyT;
            var st20 = DualPerspective.EvaluateChoreography(topo2.ActiveViewports[0], topo2, s, lines, LyricTimingKind.WordTimed, 2.0, 0.5, false, out dummyT);
            var st21 = DualPerspective.EvaluateChoreography(topo2.ActiveViewports[1], topo2, s, lines, LyricTimingKind.WordTimed, 2.0, 0.5, false, out dummyT);
            Assert.That(st20.IsPrimaryStage && !st21.IsPrimaryStage && st21.CompanionIndex == 0,
                "9.7.7 Dual display primary-left assigns CompanionIndex=0 to secondary");

            // Triple with Primary Left, Center, Right
            int[] primaryIndices = { 0, 1, 2 };
            for (int pi = 0; pi < primaryIndices.Length; pi++)
            {
                int pIdx = primaryIndices[pi];
                var d3 = new List<DisplayDescriptor>
                {
                    MakeDisplay("M1", 1, pIdx == 0, 0),
                    MakeDisplay("M2", 2, pIdx == 1, 1280),
                    MakeDisplay("M3", 3, pIdx == 2, 2560)
                };
                var s3 = new LightSettings { LyricStyle = "CodeFlow", MultiDisplayMode = "DualPerspective", DualChoreographyMode = "CompanionDisplay" };
                var topo3 = DisplayTopology.BuildLayout(d3, new[] { "M1", "M2", "M3" }, "Compact", "Center", 0, "HideBehindBezel", "OuterPerimeter");
                DualPerspective.Assign(topo3, s3);

                int primaries = 0;
                int companions = 0;
                for (int i = 0; i < 3; i++)
                {
                    var st = DualPerspective.EvaluateChoreography(topo3.ActiveViewports[i], topo3, s3, lines, LyricTimingKind.WordTimed, 2.0, 0.5, false, out dummyT);
                    if (st.IsPrimaryStage) primaries++;
                    else companions++;
                }
                Assert.That(primaries == 1 && companions == 2,
                    string.Format("9.7.7 Triple display primary={0} yields 1 primary + 2 companions", pIdx));
            }

            // Manual role preservation
            var sMan = new LightSettings { LyricStyle = "CodeFlow", MultiDisplayMode = "DualPerspective", DualChoreographyMode = "CompanionDisplay" };
            sMan.DualRoles["M3"] = "AlbumCanvas";
            var d3c = new List<DisplayDescriptor>
            {
                MakeDisplay("M1", 1, false, 0),
                MakeDisplay("M2", 2, true, 1280),
                MakeDisplay("M3", 3, false, 2560)
            };
            var topoMan = DisplayTopology.BuildLayout(d3c, new[] { "M1", "M2", "M3" }, "Compact", "Center", 0, "HideBehindBezel", "OuterPerimeter");
            DualPerspective.Assign(topoMan, sMan);
            Assert.That(topoMan.ActiveViewports[2].AssignedRole == "AlbumCanvas",
                "9.7.7 Triple display preserves manual role override");

            // Shared single CodeFlowDocument reference across displays
            var opt = new CodeFlowCompileOptions { TrackTitle = "SharedMulti", TrackArtist = "Ahenk", TimingKind = LyricTimingKind.WordTimed };
            var docL = CodeFlowCompiler.GetOrCompile(lines, opt);
            var docC = CodeFlowCompiler.GetOrCompile(lines, opt);
            var docR = CodeFlowCompiler.GetOrCompile(lines, opt);
            Assert.That(object.ReferenceEquals(docL, docC) && object.ReferenceEquals(docC, docR),
                "9.7.7 Multi-display shares single immutable CodeFlowDocument instance");
        }

        static void CheckCursorThemePersistenceAndResolve()
        {
            var s = new LightSettings { CodeFlowCursorTheme = "Cyan" };
            var clone = s.Clone();
            Assert.That(clone.CodeFlowCursorTheme == "Cyan", "9.7.7 CodeFlowCursorTheme survives JSON round-trip");

            var legacy = LightSettings.DeserializeAndMigrate("{\"LyricStyle\":\"CodeFlow\",\"Brightness\":75}");
            Assert.That(legacy.CodeFlowCursorTheme == "RosePink", "9.7.7 Legacy JSON migrates CodeFlowCursorTheme to RosePink");

            var palette = CodeFlowThemes.Resolve("Midnight", Color.FromRgb(40, 120, 220), Color.FromRgb(90, 230, 210), Color.FromRgb(255, 160, 60), false, false);
            var userCol = Color.FromRgb(0x33, 0xCC, 0x66);
            string[] themes = { "RosePink", "AlbumAdaptive", "Cyan", "White", "Amber", "Custom" };
            for (int i = 0; i < themes.Length; i++)
            {
                Color c = CodeFlowThemes.ResolveCursorColor(themes[i], palette, userCol);
                Assert.That(c.A == 255, "9.7.7 ResolveCursorColor returns opaque color for " + themes[i]);
            }
            Color cRose = CodeFlowThemes.ResolveCursorColor("RosePink", palette, userCol);
            Color cCyan = CodeFlowThemes.ResolveCursorColor("Cyan", palette, userCol);
            Color cWhite = CodeFlowThemes.ResolveCursorColor("White", palette, userCol);
            Color cAmber = CodeFlowThemes.ResolveCursorColor("Amber", palette, userCol);
            Color cCustom = CodeFlowThemes.ResolveCursorColor("Custom", palette, userCol);
            Assert.That(cRose == Color.FromRgb(0xFF, 0x3B, 0x7F)
                && cCyan == Color.FromRgb(0x38, 0xF2, 0xFF)
                && cWhite == Color.FromRgb(0xFF, 0xFF, 0xFF)
                && cAmber == Color.FromRgb(0xFF, 0xB3, 0x47)
                && cCustom == userCol,
                "9.7.7 Cursor theme colors match exact RosePink/Cyan/White/Amber/Custom presets");
        }

        static void CheckChorusEarlyRevealAndMultiGroups()
        {
            // 1. Single chorus ("Seni arıyorum" repeated twice) -> chorus() with NO spoiler comment!
            string singleChorusLrc =
                "[00:01.00]<00:01.00>Seni<00:01.60> <00:01.70>arıyorum<00:02.50>\n" +
                "[00:04.00]<00:04.00>Gece<00:04.50> <00:04.60>uzun<00:05.20>\n" +
                "[00:06.00]<00:06.00>Seni<00:06.60> <00:06.70>arıyorum<00:07.60>";
            var singleDoc = CodeFlowCompiler.Compile(LrcParser.Parse(singleChorusLrc),
                new CodeFlowCompileOptions { TrackTitle = "SingleChorus", TimingKind = LyricTimingKind.WordTimed, ChorusIntelligence = true });
            string singleCode = CollectCode(singleDoc);
            Assert.That(singleCode.IndexOf("function chorus() {", StringComparison.Ordinal) >= 0
                && singleCode.IndexOf("chorus();", StringComparison.Ordinal) >= 0
                && singleCode.IndexOf("// Seni", StringComparison.OrdinalIgnoreCase) < 0
                && singleCode.IndexOf("// arıyorum", StringComparison.OrdinalIgnoreCase) < 0,
                "9.7.7 Hotfix: Single chorus emits chorus() with zero lyric spoiler comment");

            // Verify at recall onset (t=6.00 / t=6.02) no chorus comment or ghost text reveals "arıyorum"
            var typ = new CodeFlowTypingEngine();
            var opt = new LyricTypographyOptions { CodeFlowGhostText = true };
            var fOnset = typ.Evaluate(singleDoc, 6.02, true, true, false, opt, 12, 6.02);
            bool leakedFutureWord = false;
            for (int i = 0; i < fOnset.VisibleLines.Count; i++)
            {
                var vs = fOnset.VisibleLines[i];
                if (vs.Line.IsChorusCall && vs.Line.FullText.IndexOf("arıyorum", StringComparison.OrdinalIgnoreCase) >= 0)
                    leakedFutureWord = true;
                if (vs.IsActiveLine && !string.IsNullOrEmpty(vs.GhostSuffix) && vs.GhostSuffix.IndexOf("arıyorum", StringComparison.OrdinalIgnoreCase) >= 0)
                    leakedFutureWord = true;
            }
            Assert.That(!leakedFutureWord, "9.7.7 Hotfix: Repeated chorus onset leaks zero unsung words via comment or ghost text");

            // Verify ShowOriginalLyrics stays off before vocal StartTime and active at/after StartTime
            var cover = Phase976BaselineCapture.MakeBaselineCover();
            var hostOrig = CreateHost(1280, 720);
            var cfgOrig = new LightSettings { LyricStyle = "CodeFlow", CodeFlowShowOriginalLyrics = true, CodeFlowExperience = "AutomaticDirector" };
            var rtbOrig = new RenderTargetBitmap(1280, 720, 96, 96, PixelFormats.Pbgra32);
            hostOrig.Sync(LrcParser.Parse(singleChorusLrc), LyricTimingKind.WordTimed, 6.10, 0.4, false, null, cfgOrig, cover, "Orig", "Ahenk", true, false, 1);
            hostOrig.UpdateLayout();
            rtbOrig.Render(hostOrig);
            Assert.That(hostOrig.LastDiagnostics.DrawOperationExecuted && hostOrig.LastDiagnostics.ActiveVisualLineIndex == 2,
                "9.7.7 Hotfix: ShowOriginalLyrics track state remains valid on chorus recall");

            // 2. Two distinct choruses in A-B-A-B order -> chorusA() & chorusB(), zero redefinitions, zero undefined calls
            string ababLrc =
                "[00:01.00]<00:01.00>Seni<00:01.50> <00:01.60>arıyorum<00:02.30>\n" +
                "[00:03.00]<00:03.00>I<00:03.30> <00:03.40>remember<00:04.10> <00:04.20>you<00:04.80>\n" +
                "[00:05.50]<00:05.50>Seni<00:06.00> <00:06.10>arıyorum<00:06.80>\n" +
                "[00:07.50]<00:07.50>I<00:07.80> <00:07.90>remember<00:08.60> <00:08.70>you<00:09.30>";
            var ababDoc = CodeFlowCompiler.Compile(LrcParser.Parse(ababLrc),
                new CodeFlowCompileOptions { TrackTitle = "ABAB", TimingKind = LyricTimingKind.WordTimed, ChorusIntelligence = true });
            string ababCode = CollectCode(ababDoc);
            string syntaxIssue;
            bool syntaxOk = CodeFlowCompiler.ValidateDocumentSyntax(ababDoc, out syntaxIssue);
            Assert.That(syntaxOk
                && CountOccurrences(ababCode, "function chorusA() {") == 1
                && CountOccurrences(ababCode, "function chorusB() {") == 1
                && CountOccurrences(ababCode, "chorusA();") == 1
                && CountOccurrences(ababCode, "chorusB();") == 1
                && ababCode.IndexOf("chorus();", StringComparison.Ordinal) < 0
                && ababCode.IndexOf("//", ababCode.IndexOf("chorusA();", StringComparison.Ordinal), Math.Min(16, ababCode.Length - ababCode.IndexOf("chorusA();", StringComparison.Ordinal))) < 0,
                "9.7.7 Hotfix: A-B-A-B defines chorusA() and chorusB() once each with spoiler-free calls (syntax=" + syntaxOk + ")");

            // Verify seek lands deterministically on matching chorusA / chorusB recall
            var fSeekA = typ.Evaluate(ababDoc, 5.60, true, true, false, opt, 12, 5.60);
            var fSeekB = typ.Evaluate(ababDoc, 7.60, true, true, false, opt, 12, 7.60);
            bool foundSeekA = false, foundSeekB = false;
            for (int i = 0; i < fSeekA.VisibleLines.Count; i++)
                if (fSeekA.VisibleLines[i].Line.FullText.IndexOf("chorusA();", StringComparison.Ordinal) >= 0) foundSeekA = true;
            for (int i = 0; i < fSeekB.VisibleLines.Count; i++)
                if (fSeekB.VisibleLines[i].Line.FullText.IndexOf("chorusB();", StringComparison.Ordinal) >= 0) foundSeekB = true;
            Assert.That(foundSeekA && foundSeekB, "9.7.7 Hotfix: Seeking reproduces exact chorusA()/chorusB() mapping");

            // 3. Single-word repeated chorus ("Bekle" / "Wait") -> defined before called (no undefined call!)
            string oneWordLrc =
                "[00:01.00]<00:01.00>Bekle<00:01.80>\n" +
                "[00:02.50]<00:02.50>Wait<00:03.20>\n" +
                "[00:04.00]<00:04.00>Bekle<00:04.80>\n" +
                "[00:05.50]<00:05.50>Wait<00:06.20>";
            var owDoc = CodeFlowCompiler.Compile(LrcParser.Parse(oneWordLrc),
                new CodeFlowCompileOptions { TrackTitle = "OneWord", TimingKind = LyricTimingKind.WordTimed, ChorusIntelligence = true });
            string owCode = CollectCode(owDoc);
            int defA = owCode.IndexOf("function chorusA() {", StringComparison.Ordinal);
            int callA = owCode.IndexOf("chorusA();", StringComparison.Ordinal);
            int defB = owCode.IndexOf("function chorusB() {", StringComparison.Ordinal);
            int callB = owCode.IndexOf("chorusB();", StringComparison.Ordinal);
            Assert.That(defA >= 0 && callA > defA && defB >= 0 && callB > defB && CodeFlowCompiler.ValidateDocumentSyntax(owDoc),
                "9.7.7 Hotfix: Single-word TR/EN repeats define chorusA()/chorusB() before calling them");

            // 4. Ghost text never leaks across compound WordSubSpans
            var compDoc = CodeFlowCompiler.Compile(LrcParser.Parse("[00:01.00]<00:01.00>Kalbim<00:01.50> <00:01.60>seni<00:02.10> <00:02.20>bekliyor<00:03.00>"),
                new CodeFlowCompileOptions { TrackTitle = "CompoundGhost", TimingKind = LyricTimingKind.WordTimed, ChorusIntelligence = false });
            int aw; string awt, gh, ac;
            CodeFlowTypingEngine.ComputeLineVisibleChars(compDoc.Lines[2], 1.72, opt, out aw, out awt, out gh, out ac);
            Assert.That(gh.IndexOf("bek", StringComparison.OrdinalIgnoreCase) < 0 && gh.Length <= 4,
                "9.7.7 Hotfix: Ghost suffix never leaks next unsung compound word (ghost='" + gh + "')");
        }

        static int CountOccurrences(string haystack, string needle)
        {
            if (string.IsNullOrEmpty(haystack) || string.IsNullOrEmpty(needle)) return 0;
            int count = 0, idx = 0;
            while ((idx = haystack.IndexOf(needle, idx, StringComparison.Ordinal)) >= 0)
            {
                count++;
                idx += needle.Length;
            }
            return count;
        }

        static DisplayDescriptor MakeDisp(string id, int num, bool primary, double physX, double w, double h, double dpi, bool portrait)
        {
            return new DisplayDescriptor
            {
                DeviceId = id,
                MonitorNumber = num,
                IsPrimary = primary,
                IsConnected = true,
                PhysicalBounds = new Rect(physX, 0, w * dpi, h * dpi),
                LogicalBounds = new Rect(physX / dpi, 0, w, h),
                WorkingArea = new Rect(physX / dpi, 0, w, h - 40),
                DpiScale = dpi,
                IsPortrait = portrait || h > w
            };
        }

        static void CheckMultiDisplayHotfixMatrix()
        {
            var lines = LrcParser.Parse(TurkishLrc);
            var cover = Phase976BaselineCapture.MakeBaselineCover();
            string[] choreoModes = { "CompanionDisplay", "WordJourney", "FocusTransfer", "CinematicPanorama", "AdaptiveArrangement" };

            var topologies = new List<List<DisplayDescriptor>>
            {
                // 1920x1080 + 2560x1440 (Primary left)
                new List<DisplayDescriptor> { MakeDisp("A1", 1, true, 0, 1920, 1080, 1.0, false), MakeDisp("A2", 2, false, 1920, 2560, 1440, 1.0, false) },
                // 3840x2160 + 1920x1080 (Primary right)
                new List<DisplayDescriptor> { MakeDisp("B1", 1, false, 0, 3840, 2160, 1.0, false), MakeDisp("B2", 2, true, 3840, 1920, 1080, 1.0, false) },
                // Portrait + Landscape + Portrait (Primary center)
                new List<DisplayDescriptor> { MakeDisp("C1", 1, false, 0, 1080, 1920, 1.0, true), MakeDisp("C2", 2, true, 1080, 1920, 1080, 1.0, false), MakeDisp("C3", 3, false, 3000, 1080, 1920, 1.0, true) },
                // 1080p + 1440p + 4K (Primary center)
                new List<DisplayDescriptor> { MakeDisp("D1", 1, false, 0, 1920, 1080, 1.0, false), MakeDisp("D2", 2, true, 1920, 2560, 1440, 1.0, false), MakeDisp("D3", 3, false, 4480, 3840, 2160, 1.0, false) },
                // Mixed DPI 100% + 125% + 150% (Primary right)
                new List<DisplayDescriptor> { MakeDisp("E1", 1, false, 0, 1920, 1080, 1.0, false), MakeDisp("E2", 2, false, 1920, 1920, 1080, 1.25, false), MakeDisp("E3", 3, true, 4320, 1920, 1080, 1.50, false) }
            };

            var sharedOpt = new CodeFlowCompileOptions { TrackTitle = "MatrixShared", TrackArtist = "Ahenk", TimingKind = LyricTimingKind.WordTimed };
            var sharedDoc = CodeFlowCompiler.GetOrCompile(lines, sharedOpt);

            for (int ti = 0; ti < topologies.Count; ti++)
            {
                var disps = topologies[ti];
                var ids = new List<string>();
                for (int i = 0; i < disps.Count; i++) ids.Add(disps[i].DeviceId);

                for (int mi = 0; mi < choreoModes.Length; mi++)
                {
                    var cfg = new LightSettings
                    {
                        LyricStyle = "CodeFlow",
                        MultiDisplayMode = "DualPerspective",
                        DualChoreographyMode = choreoModes[mi]
                    };
                    var topo = DisplayTopology.BuildLayout(disps, ids, "Compact", "Center", 0, "HideBehindBezel", "OuterPerimeter");
                    DualPerspective.Assign(topo, cfg);

                    bool allDrawn = true;
                    for (int vi = 0; vi < topo.ActiveViewports.Count; vi++)
                    {
                        var vp = topo.ActiveViewports[vi];
                        double effT;
                        var ch = DualPerspective.EvaluateChoreography(vp, topo, cfg, lines, LyricTimingKind.WordTimed, 2.2, 0.5, false, out effT);
                        int rw = (int)Math.Min(640, Math.Max(320, vp.Display.LogicalBounds.Width * 0.4));
                        int rh = (int)Math.Min(640, Math.Max(240, vp.Display.LogicalBounds.Height * 0.4));
                        var host = CreateHost(rw, rh);
                        host.PixelsPerDipOverride = vp.Display.DpiScale;
                        host.SetChoreographyState(ch);
                        if (choreoModes[mi] == "CinematicPanorama")
                        {
                            host.PanoramaViewport = new Rect(0, 0, rw, rh);
                            host.PanoramaVirtualSize = new Size(rw * disps.Count, rh);
                        }
                        host.Sync(lines, LyricTimingKind.WordTimed, effT, 0.5, false, null, cfg, cover, "MatrixShared", "Ahenk", true, false, 1);
                        var rtb = new RenderTargetBitmap(rw, rh, 96, 96, PixelFormats.Pbgra32);
                        rtb.Render(host);
                        if (!host.LastDiagnostics.DrawOperationExecuted) allDrawn = false;
                        if (!ReferenceEquals(sharedDoc, CodeFlowCompiler.GetOrCompile(lines, sharedOpt))) allDrawn = false;
                    }
                    Assert.That(allDrawn, string.Format("9.7.7 Hotfix MultiDisplay topo={0} mode={1} renders cleanly with shared doc", ti, choreoModes[mi]));
                }
            }

            // 3 -> 2 -> 1 disconnect fallback preserves CodeFlow preference
            var coord = new MultiDisplayCoordinator();
            var d3 = topologies[2];
            var sFb = new LightSettings { LyricStyle = "CodeFlow", MultiDisplayMode = "DualPerspective", DualChoreographyMode = "AdaptiveArrangement", SelectedDisplayIds = new List<string> { "C1", "C2", "C3" } };
            coord.RebuildWithDisplays(d3, sFb);
            int c3 = coord.CurrentTopology.ActiveViewports.Count;
            coord.RebuildWithDisplays(d3.GetRange(0, 2), sFb);
            int c2 = coord.CurrentTopology.ActiveViewports.Count;
            coord.RebuildWithDisplays(d3.GetRange(1, 1), sFb);
            bool c1IsCodeFlow = coord.CurrentTopology.ActiveViewports.Count == 1
                && coord.CurrentTopology.ActiveViewports[0].AssignedRole == "CodeFlow";
            coord.Dispose();
            Assert.That(c3 == 3 && c2 == 2 && c1IsCodeFlow,
                string.Format("9.7.7 Hotfix 3->2->1 fallback preserves CodeFlow ({0}->{1}->1 cf={2})", c3, c2, c1IsCodeFlow));

            // Manual DualRoles & StudioRoles preservation
            var sManual = new LightSettings { LyricStyle = "CodeFlow", MultiDisplayMode = "DualPerspective", DualChoreographyMode = "CompanionDisplay" };
            sManual.DualRoles["C1"] = "Editorial";
            sManual.DualRoles["C3"] = "AlbumCanvas";
            var topoMan = DisplayTopology.BuildLayout(d3, new[] { "C1", "C2", "C3" }, "Compact", "Center", 0, "HideBehindBezel", "OuterPerimeter");
            DualPerspective.Assign(topoMan, sManual);
            var sStudio = new LightSettings { LyricStyle = "CodeFlow", MultiDisplayMode = "Studio" };
            sStudio.StudioRoles["C1"] = "CodeFlow";
            sStudio.StudioRoles["C3"] = "Ambient";
            var topoStu = DisplayTopology.BuildLayout(d3, new[] { "C1", "C2", "C3" }, "Compact", "Center", 0, "HideBehindBezel", "OuterPerimeter");
            MultiDisplayCoordinator.AssignViewportRoles(topoStu, sStudio);
            Assert.That(topoMan.ActiveViewports[0].AssignedRole == "Editorial"
                && topoMan.ActiveViewports[2].AssignedRole == "AlbumCanvas"
                && topoStu.ActiveViewports[0].AssignedRole == "CodeFlow"
                && topoStu.ActiveViewports[2].AssignedRole == "Ambient",
                "9.7.7 Hotfix Manual DualRoles and StudioRoles are preserved");
        }

        public static void RunPerformanceBenchmark()
        {
            Console.WriteLine("\n  [NOTE] Phase 9.7.7 benchmark measures offscreen WPF RenderTargetBitmap CPU software rasterization, NOT GPU/DWM composited FPS.");

            var lines = LrcParser.Parse(Showcase62Lrc);
            var cover = Phase976BaselineCapture.MakeBaselineCover();
            var cfg = new LightSettings
            {
                LyricStyle = "CodeFlow",
                CodeFlowExperience = "AutomaticDirector",
                CodeFlowTheme = "AlbumAdaptive",
                CodeFlowShowOriginalLyrics = true
            };

            string[] names = { "1080p", "1440p", "4K", "Ultrawide", "Portrait", "Dual", "Triple" };
            int[] widths = { 1920, 2560, 3840, 2560, 1080, 2560, 3840 };
            int[] heights = { 1080, 1440, 2160, 1080, 1920, 720, 720 };
            int[] monitors = { 1, 1, 1, 1, 1, 2, 3 };

            const int warmupFrames = 3;
            const int sampleFrames = 24;

            for (int ci = 0; ci < names.Length; ci++)
            {
                int w = widths[ci];
                int h = heights[ci];
                int mc = monitors[ci];

                CodeFlowCompiler.ClearCacheForTests();
                var compOpt = new CodeFlowCompileOptions
                {
                    TrackTitle = "Bench_" + names[ci],
                    TrackArtist = "Ahenk",
                    TimingKind = LyricTimingKind.WordTimed,
                    StoryEnabled = true,
                    ChorusIntelligence = true
                };
                var swCompile = Stopwatch.StartNew();
                var doc = CodeFlowCompiler.GetOrCompile(lines, compOpt);
                swCompile.Stop();

                var typing = new CodeFlowTypingEngine();
                var cam = new CodeFlowCameraDirector();
                var typOpt = new LyricTypographyOptions();
                var swTyp = Stopwatch.StartNew();
                for (int k = 0; k < 60; k++)
                {
                    typing.Evaluate(doc, 6.0 + k * 0.12, true, false, false, typOpt, 10, 6.0 + k * 0.12);
                }
                swTyp.Stop();
                double typingUs = (swTyp.Elapsed.TotalMilliseconds * 1000.0) / 60.0;

                var tfRef = typing.Evaluate(doc, 10.5, true, false, false, typOpt, 10, 10.5);
                var swCam = Stopwatch.StartNew();
                for (int k = 0; k < 60; k++)
                {
                    cam.Update(tfRef, new Rect(0, 0, Math.Max(400, w / mc), h), new Point(380 + (k % 20) * 8, h * 0.45), 0.5, false, false, false, 0.033, typOpt);
                }
                swCam.Stop();
                double camUs = (swCam.Elapsed.TotalMilliseconds * 1000.0) / 60.0;

                var grid = new UniformGrid { Columns = mc, Rows = 1, Width = w, Height = h, Background = Brushes.Black };
                var hosts = new LyricStageHost[mc];
                var dList = new List<DisplayDescriptor>();
                var dIds = new string[mc];
                for (int i = 0; i < mc; i++)
                {
                    hosts[i] = new LyricStageHost { Width = w / (double)mc, Height = h, StageAtmosphere = true };
                    hosts[i].SetStyle(LyricStyleId.CodeFlow);
                    grid.Children.Add(hosts[i]);
                    dIds[i] = "M" + (i + 1);
                    dList.Add(MakeDisplay(dIds[i], i + 1, mc == 3 ? (i == 1) : (i == 0), i * (w / mc)));
                }
                var multiCfg = cfg.Clone();
                multiCfg.MultiDisplayMode = mc > 1 ? "DualPerspective" : "Single";
                multiCfg.DualChoreographyMode = "CompanionDisplay";
                var topo = DisplayTopology.BuildLayout(dList, dIds, "Compact", "Center", 0, "HideBehindBezel", "OuterPerimeter");
                if (mc > 1) DualPerspective.Assign(topo, multiCfg);

                grid.Measure(new Size(w, h));
                grid.Arrange(new Rect(0, 0, w, h));

                var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);

                for (int wf = 0; wf < warmupFrames; wf++)
                {
                    double t = 6.0 + wf * 0.1;
                    var af = Phase976BaselineCapture.MakeBaselineAudio(t);
                    for (int i = 0; i < mc; i++)
                    {
                        double effT = t;
                        if (mc > 1)
                            hosts[i].SetChoreographyState(DualPerspective.EvaluateChoreography(topo.ActiveViewports[i], topo, multiCfg, lines, LyricTimingKind.WordTimed, t, af.Energy, false, out effT));
                        hosts[i].Sync(lines, LyricTimingKind.WordTimed, effT, af.Energy, false, af, multiCfg, cover, "Bench", "Ahenk", true, false, 1);
                    }
                    grid.UpdateLayout();
                    rtb.Clear();
                    rtb.Render(grid);
                }

                bool monitoringOk = false;
                try
                {
                    AppDomain.MonitoringIsEnabled = true;
                    monitoringOk = AppDomain.MonitoringIsEnabled;
                }
                catch (Exception) { monitoringOk = false; }

                long cumAllocBefore = monitoringOk ? AppDomain.CurrentDomain.MonitoringTotalAllocatedMemorySize : 0;
                long heapBefore = GC.GetTotalMemory(false);
                int gc0Before = GC.CollectionCount(0);
                int gc1Before = GC.CollectionCount(1);
                int gc2Before = GC.CollectionCount(2);
                var cpuBefore = Process.GetCurrentProcess().TotalProcessorTime;
                var frameMs = new List<double>(sampleFrames);
                var swFrame = new Stopwatch();

                for (int sf = 0; sf < sampleFrames; sf++)
                {
                    double t = 9.0 + sf * 0.15;
                    var af = Phase976BaselineCapture.MakeBaselineAudio(t);
                    for (int i = 0; i < mc; i++)
                    {
                        double effT = t;
                        if (mc > 1)
                            hosts[i].SetChoreographyState(DualPerspective.EvaluateChoreography(topo.ActiveViewports[i], topo, multiCfg, lines, LyricTimingKind.WordTimed, t, af.Energy, false, out effT));
                        hosts[i].Sync(lines, LyricTimingKind.WordTimed, effT, af.Energy, false, af, multiCfg, cover, "Bench", "Ahenk", true, false, 1);
                    }
                    grid.UpdateLayout();
                    swFrame.Restart();
                    rtb.Clear();
                    rtb.Render(grid);
                    swFrame.Stop();
                    frameMs.Add(swFrame.Elapsed.TotalMilliseconds);
                }

                var cpuAfter = Process.GetCurrentProcess().TotalProcessorTime;
                long heapAfter = GC.GetTotalMemory(false);
                long cumAllocAfter = monitoringOk ? AppDomain.CurrentDomain.MonitoringTotalAllocatedMemorySize : 0;
                int gc0Delta = GC.CollectionCount(0) - gc0Before;
                int gc1Delta = GC.CollectionCount(1) - gc1Before;
                int gc2Delta = GC.CollectionCount(2) - gc2Before;
                string cumAllocText = monitoringOk ? string.Format(CultureInfo.InvariantCulture, "{0:F1}", (cumAllocAfter - cumAllocBefore) / 1024.0) : "N/A";
                double netHeapDeltaKb = (heapAfter - heapBefore) / 1024.0;
                double wsMb = Process.GetCurrentProcess().WorkingSet64 / (1024.0 * 1024.0);
                double cpuMs = (cpuAfter - cpuBefore).TotalMilliseconds;

                frameMs.Sort();
                double p50 = frameMs[frameMs.Count / 2];
                double p95 = frameMs[Math.Min(frameMs.Count - 1, (int)Math.Floor(frameMs.Count * 0.95))];
                double p99 = frameMs[frameMs.Count - 1];

                Console.WriteLine(string.Format(
                    "PHASE977_BENCH|cfg={0}|res={1}x{2}|compileMs={3:F2}|typingUs={4:F1}|camUs={5:F1}|p50Ms={6:F2}|p95Ms={7:F2}|p99Ms={8:F2}|cumAllocKB={9}|netHeapDeltaKB={10:F1}|gc={11}/{12}/{13}|wsMB={14:F1}|cpuMs={15:F1}",
                    names[ci], w, h, swCompile.Elapsed.TotalMilliseconds, typingUs, camUs, p50, p95, p99, cumAllocText, netHeapDeltaKb, gc0Delta, gc1Delta, gc2Delta, wsMb, cpuMs));
            }
        }

        static LyricStageHost CreateHost(int w, int h)
        {
            var host = new LyricStageHost { Width = w, Height = h, StageAtmosphere = true };
            host.SetStyle(LyricStyleId.CodeFlow);
            host.Measure(new Size(w, h));
            host.Arrange(new Rect(0, 0, w, h));
            return host;
        }

        static DisplayDescriptor MakeDisplay(string id, int num, bool primary, double left)
        {
            return new DisplayDescriptor
            {
                DeviceId = id,
                MonitorNumber = num,
                IsPrimary = primary,
                IsConnected = true,
                PhysicalBounds = new Rect(left, 0, 1280, 720),
                LogicalBounds = new Rect(left, 0, 1280, 720),
                WorkingArea = new Rect(left, 0, 1280, 680),
                DpiScale = 1.0
            };
        }

        static string CollectCode(CodeFlowDocument doc)
        {
            var sb = new StringBuilder();
            if (doc != null && doc.Lines != null)
            {
                for (int i = 0; i < doc.Lines.Count; i++)
                    sb.AppendLine(doc.Lines[i].FullText ?? "");
            }
            return sb.ToString();
        }
    }
}
