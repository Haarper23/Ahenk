using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using Ahenk.Domain;
using Ahenk.Services.Audio;

namespace Ahenk.UI.LyricsEngine
{
    internal sealed class LyricStageHost : FrameworkElement
    {
        readonly ILyricStyleRenderer[] renderers;
        readonly LyricFrameContext context = new LyricFrameContext();
        ILyricStyleRenderer activeRenderer;
        List<Line> lastLines;
        int lastCount = -1;
        LyricTimingKind lastKind = LyricTimingKind.None;
        double lastTime = double.NaN;
        double lastAudio = -1;
        bool lastReduced;
        int renderSignature;
        long lastSeenSeekGeneration = -1;
        readonly Stopwatch renderStopwatch = new Stopwatch();
        readonly Stopwatch motionStopwatch = Stopwatch.StartNew();
        double lastMotionTickSec;

        // Smoothed music-aware visual envelope (4.5.7): never alters LRC timestamps, decays cleanly on silence/pause.
        double smoothBass, smoothMid, smoothTreble, smoothBeat, smoothEnergy;

        public LyricStyleId ActiveStyle { get { return activeRenderer.StyleId; } }
        public double LastRenderCpuMs { get; private set; }
        public LyricLightCue LastLightCue { get { return context.OutLightCue; } }
        public bool IsCoverTransitioning
        {
            get
            {
                var ac = activeRenderer as AlbumCanvasRenderer;
                return ac != null && ac.IsTransitioning;
            }
        }
        internal double? PixelsPerDipOverride { get; set; }
        internal Func<double> ClockSecondsProvider { get; set; }
        internal double? FixedStepDtSeconds { get; set; }
        internal Point? SceneAnchor { get { return context.SceneAnchor; } set { context.SceneAnchor = value; } }
        internal Rect? PanoramaViewport { get; set; }
        internal bool StageAtmosphere { get; set; }
        double atmosphereLevel;
        bool atmosphereReactive;
        internal Size? PanoramaVirtualSize { get; set; }
        internal int DebugJacketBuilds { get { return ((AlbumCanvasRenderer)activeRenderer).JacketBuilds; } }
        internal LyricFrameContext DebugContext { get { return context; } }
        internal RenderedLyricDiagnostics LastDiagnostics { get { return context.Diagnostics; } }
        public event Action<double> RenderCpuMeasured;

        public LyricStageHost()
        {
            IsHitTestVisible = false;
            ClipToBounds = true;
            RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality);

            renderers = new ILyricStyleRenderer[]
            {
                new AhenkSignatureRenderer(),
                new ConstellationRenderer(),
                new CinematicRenderer(),
                new FloatingWordsRenderer(),
                new FocusLensRenderer(),
                new KineticTypographyRenderer(),
                new LiquidLyricsRenderer(),
                new OrbitRenderer(),
                new DialogueRenderer(),
                new EchoRenderer(),
                new AlbumCanvasRenderer(),
                new MinimalRenderer(),
                new VelvetFlowRenderer(),
                new PrismFocusRenderer(),
                new HorizonStoriesRenderer()
            };
            activeRenderer = renderers[0];
            SetPalette(Color.FromRgb(91, 228, 195), Colors.MediumPurple);
            lastMotionTickSec = motionStopwatch.Elapsed.TotalSeconds;
        }

        public void SetStyle(LyricStyleId style)
        {
            if (activeRenderer != null && activeRenderer.StyleId == style) return;

            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i].StyleId == style)
                {
                    activeRenderer = renderers[i];
                    activeRenderer.InvalidateLayout();
                    InvalidateVisual();
                    return;
                }
            }
        }

        public void SetDesktopOverlayMode(bool isOverlay)
        {
            if (context.IsDesktopOverlay == isOverlay) return;
            context.IsDesktopOverlay = isOverlay;
            InvalidateVisual();
        }

        public void SetPalette(Color primary, Color secondary)
        {
            if (context.PrimaryColor == primary && context.SecondaryColor == secondary && context.AccentColor.A != 0) return;
            Color accent = Color.FromRgb(
                (byte)(130 + primary.R * 0.48),
                (byte)(130 + primary.G * 0.48),
                (byte)(130 + primary.B * 0.48));

            context.PrimaryColor = primary;
            context.SecondaryColor = secondary;
            context.AccentColor = accent;

            for (int i = 0; i < renderers.Length; i++)
                renderers[i].SetPalette(primary, secondary, accent);

            InvalidateVisual();
        }

        public void ApplySettings(LightSettings settings)
        {
            if (settings == null) return;
            context.Typography.CopyFrom(settings);
        }

        public void ResetAudioEnvelope()
        {
            smoothBass = smoothMid = smoothTreble = smoothBeat = smoothEnergy = 0;
            lastSeenSeekGeneration = -1;
        }

        public void Sync(List<Line> lines, LyricTimingKind kind, double mediaTime, double audioLevel, bool reducedMotion)
        {
            Sync(lines, kind, mediaTime, audioLevel, reducedMotion, null, null, null, null, null, true, false, 0);
        }

        public void Sync(
            List<Line> lines,
            LyricTimingKind kind,
            double mediaTime,
            double audioLevel,
            bool reducedMotion,
            AudioFrame audioFrame,
            LightSettings settings,
            ImageSource coverArt,
            string trackTitle,
            string trackArtist,
            bool isPlaying,
            bool isSeeking)
        {
            Sync(lines, kind, mediaTime, audioLevel, reducedMotion, audioFrame, settings, coverArt, trackTitle, trackArtist, isPlaying, isSeeking, 0);
        }

        public void Sync(
            List<Line> lines,
            LyricTimingKind kind,
            double mediaTime,
            double audioLevel,
            bool reducedMotion,
            AudioFrame audioFrame,
            LightSettings settings,
            ImageSource coverArt,
            string trackTitle,
            string trackArtist,
            bool isPlaying,
            bool isSeeking,
            long seekGeneration)
        {
            var safeLines = lines ?? new List<Line>();
            bool lyricsChanged = lastLines != safeLines || lastCount != safeLines.Count || lastKind != kind;
            if (lyricsChanged)
            {
                lastLines = safeLines;
                lastCount = safeLines.Count;
                lastKind = kind;
                for (int i = 0; i < renderers.Length; i++)
                    renderers[i].SetLyrics(safeLines, kind);
            }

            if (ClockSecondsProvider != null && activeRenderer is AlbumCanvasRenderer)
                ((AlbumCanvasRenderer)activeRenderer).ClockSecondsProvider = ClockSecondsProvider;

            if (settings != null)
                context.Typography.CopyFrom(settings);

            atmosphereLevel = StageAtmosphere && settings != null && settings.BackgroundMode == "Aurora"
                ? Math.Max(0, Math.Min(1, settings.BackgroundIntensity / 100)) : 0;
            context.HasStageAtmosphere = atmosphereLevel > 0;
            atmosphereReactive = settings != null && settings.BackgroundAudioReactive;
            bool effectiveSeek = isSeeking || (seekGeneration > 0 && lastSeenSeekGeneration >= 0 && seekGeneration != lastSeenSeekGeneration);
            if (seekGeneration > 0)
                lastSeenSeekGeneration = seekGeneration;

            if (effectiveSeek)
            {
                smoothBass = smoothMid = smoothTreble = smoothBeat = smoothEnergy = 0;
                for (int i = 0; i < renderers.Length; i++)
                    renderers[i].InvalidateLayout();
            }

            context.ReducedMotion = reducedMotion;
            context.CoverArt = coverArt;
            context.TrackTitle = trackTitle ?? "";
            context.TrackArtist = trackArtist ?? "";
            context.IsPlaying = isPlaying;
            context.IsSeeking = effectiveSeek;
            context.SeekGeneration = seekGeneration;

            double nowSec = ClockSecondsProvider != null ? ClockSecondsProvider() : motionStopwatch.Elapsed.TotalSeconds;
            double rawDt = FixedStepDtSeconds.HasValue ? FixedStepDtSeconds.Value : (nowSec - lastMotionTickSec);
            double dt = Math.Max(0.004, Math.Min(0.10, rawDt));
            lastMotionTickSec = nowSec;

            UpdateSmoothedAudio(audioFrame, audioLevel, isPlaying, reducedMotion, dt, effectiveSeek, FixedStepDtSeconds.HasValue);

            int sig = ComputeOptionsSignature(context.Typography, coverArt, trackTitle, trackArtist, isPlaying);

            string direction = settings != null && PanoramaViewport.HasValue ? settings.PanoramaFlowDirection : "Auto";
            bool directionChanged = context.PanoramaDirection != direction;
            context.PanoramaDirection = direction;
            context.IsPanorama = PanoramaViewport.HasValue;
            bool frameChanged = lyricsChanged || directionChanged
                || sig != renderSignature
                || double.IsNaN(lastTime)
                || Math.Abs(lastTime - mediaTime) > 1e-6
                || Math.Abs(lastAudio - smoothEnergy) > 0.004
                || lastReduced != reducedMotion
                || effectiveSeek
                || IsCoverTransitioning;

            if (frameChanged)
            {
                renderSignature = sig;
                lastTime = mediaTime;
                lastAudio = smoothEnergy;
                lastReduced = reducedMotion;

                context.PopulateTimelineState(safeLines, kind, mediaTime);
                ApplySmoothedAudioToContext(audioFrame, isPlaying, reducedMotion);
                InvalidateVisual();
            }
        }

        void UpdateSmoothedAudio(AudioFrame frame, double scalarAudioLevel, bool isPlaying, bool reducedMotion, double dt, bool effectiveSeek, bool useFixedStepSmoothing)
        {
            bool allowAudio = isPlaying && context.Typography.AudioReactivity && !reducedMotion;
            double targetBass = 0, targetMid = 0, targetTreble = 0, targetBeat = 0, targetEnergy = 0;

            if (allowAudio)
            {
                if (frame != null)
                {
                    targetBass = LyricMotionMath.Clamp01(frame.Bass);
                    targetMid = LyricMotionMath.Clamp01(frame.Mid);
                    targetTreble = LyricMotionMath.Clamp01(frame.Treble);
                    targetBeat = LyricMotionMath.Clamp01(frame.BeatStrength);
                    targetEnergy = LyricMotionMath.Clamp01(frame.Energy > 0 ? frame.Energy : scalarAudioLevel);
                }
                else if (scalarAudioLevel > 0.008)
                {
                    double clamped = LyricMotionMath.Clamp01(scalarAudioLevel);
                    targetBass = clamped * 0.72;
                    targetMid = clamped * 0.68;
                    targetTreble = clamped * 0.55;
                    targetBeat = clamped * 0.45;
                    targetEnergy = clamped;
                }
            }

            // Noise gate prevents tiny system pings/floor noise from jiggling typography in quiet scenes
            if (targetEnergy < 0.015) targetEnergy = 0;
            if (targetBass < 0.015) targetBass = 0;
            if (targetMid < 0.015) targetMid = 0;
            if (targetTreble < 0.015) targetTreble = 0;

            // Snap cleanly when paused, seeking, or using static scalar snapshots (frame == null && !FixedStepDtSeconds).
            // When FixedStepDtSeconds is set for deterministic PCM->FFT exports, use fixed-dt attack/release math.
            if (!isPlaying || effectiveSeek || reducedMotion || !context.Typography.AudioReactivity || (frame == null && !useFixedStepSmoothing))
            {
                smoothBass = targetBass;
                smoothMid = targetMid;
                smoothTreble = targetTreble;
                smoothBeat = targetBeat;
                smoothEnergy = targetEnergy;
                return;
            }

            smoothBass = SmoothMetric(smoothBass, targetBass, 0.055, 0.24, dt);
            smoothMid = SmoothMetric(smoothMid, targetMid, 0.065, 0.24, dt);
            smoothTreble = SmoothMetric(smoothTreble, targetTreble, 0.05, 0.20, dt);
            smoothBeat = SmoothMetric(smoothBeat, targetBeat, 0.04, 0.22, dt);
            smoothEnergy = SmoothMetric(smoothEnergy, targetEnergy, 0.06, 0.26, dt);
        }

        static double SmoothMetric(double cur, double target, double attackTau, double releaseTau, double dt)
        {
            double tau = target > cur ? attackTau : releaseTau;
            double k = 1.0 - Math.Exp(-dt / Math.Max(0.01, tau));
            return LyricMotionMath.Clamp01(cur + (target - cur) * k);
        }

        void ApplySmoothedAudioToContext(AudioFrame frame, bool isPlaying, bool reducedMotion)
        {
            bool allowExtra = frame != null && isPlaying && !reducedMotion && context.Typography.AudioReactivity;
            context.AudioLevel = smoothEnergy;
            context.Bass = smoothBass;
            context.Mid = smoothMid;
            context.Treble = smoothTreble;
            context.Energy = smoothEnergy;
            context.BeatStrength = smoothBeat;
            context.BeatPhase = allowExtra ? frame.BeatPhase : 0;
            context.BpmConfidence = allowExtra ? frame.BpmConfidence : 0;
            context.EnergyTrend = allowExtra ? frame.EnergyTrend : 0;
        }

        static int ComputeOptionsSignature(LyricTypographyOptions o, ImageSource cover, string title, string artist, bool playing)
        {
            unchecked
            {
                int h = playing ? 1 : 0;
                h = (h * 397) ^ (cover != null ? cover.GetHashCode() : 0);
                h = (h * 397) ^ (title != null ? title.GetHashCode() : 0);
                h = (h * 397) ^ (artist != null ? artist.GetHashCode() : 0);
                h = (h * 397) ^ (o.FontFamily != null ? o.FontFamily.GetHashCode() : 0);
                h = (h * 397) ^ (o.FontWeight != null ? o.FontWeight.GetHashCode() : 0);
                h = (h * 397) ^ o.BaseFontSize.GetHashCode();
                h = (h * 397) ^ o.LineSpacing.GetHashCode();
                h = (h * 397) ^ o.WordSpacing.GetHashCode();
                h = (h * 397) ^ o.LetterSpacing.GetHashCode();
                h = (h * 397) ^ o.ActiveWordScale.GetHashCode();
                h = (h * 397) ^ o.SecondaryOpacity.GetHashCode();
                h = (h * 397) ^ o.UseAlbumColors.GetHashCode();
                h = (h * 397) ^ o.HighlightColor.GetHashCode();
                h = (h * 397) ^ o.SecondaryColor.GetHashCode();
                h = (h * 397) ^ (o.Alignment != null ? o.Alignment.GetHashCode() : 0);
                h = (h * 397) ^ o.ShadowStrength.GetHashCode();
                h = (h * 397) ^ o.GlowStrength.GetHashCode();
                h = (h * 397) ^ o.BackgroundDimming.GetHashCode();
                h = (h * 397) ^ o.MotionIntensity.GetHashCode();
                h = (h * 397) ^ o.TransitionSoftness.GetHashCode();
                h = (h * 397) ^ o.CameraMovement.GetHashCode();
                h = (h * 397) ^ (o.ConstellationTheme != null ? o.ConstellationTheme.GetHashCode() : 0);
                h = (h * 397) ^ (o.CinematicLayout != null ? o.CinematicLayout.GetHashCode() : 0);
                h = (h * 397) ^ o.DialogueLightTheme.GetHashCode();
                h = (h * 397) ^ o.DialogueAlternatingSides.GetHashCode();
                h = (h * 397) ^ o.ShowPlate.GetHashCode();
                h = (h * 397) ^ o.AudioReactivity.GetHashCode();
                h = (h * 397) ^ o.MotionSpeed.GetHashCode();
                h = (h * 397) ^ o.DepthIntensity.GetHashCode();
                h = (h * 397) ^ o.StarDensity.GetHashCode();
                h = (h * 397) ^ o.StarBrightness.GetHashCode();
                h = (h * 397) ^ o.ConnectionOpacity.GetHashCode();
                h = (h * 397) ^ o.ConnectionThickness.GetHashCode();
                h = (h * 397) ^ o.NodeGlow.GetHashCode();
                h = (h * 397) ^ o.CameraTracking.GetHashCode();
                h = (h * 397) ^ o.MinimalShowNextLine.GetHashCode();
                h = (h * 397) ^ o.ShowStageMetadata.GetHashCode();
                return h;
            }
        }

        internal static Point MapWorldToViewportPoint(Point worldPoint, Rect viewport, double localWidth, double localHeight)
        {
            double sx = localWidth / Math.Max(1.0, viewport.Width);
            double sy = localHeight / Math.Max(1.0, viewport.Height);
            return new Point((worldPoint.X - viewport.X) * sx, (worldPoint.Y - viewport.Y) * sy);
        }

        readonly LinearGradientBrush panoramaSky = new LinearGradientBrush();
        static Color SkyTint(Color c, double strength)
        {
            return Color.FromArgb((byte)(c.A * strength), c.R, c.G, c.B);
        }

        // Render in scene coordinates so all monitors see the same light field at a seek.
        void DrawAtmosphere(DrawingContext dc, double width, double height)
        {
            if (!(atmosphereLevel > 0)) return;
            double t = context.ReducedMotion ? 0 : context.MediaTime;
            double lift = atmosphereReactive && !context.ReducedMotion ? Math.Min(1, Math.Max(0, context.AudioLevel)) : 0;
            double level = atmosphereLevel * (.20 + .07 * lift);
            double wave = Math.Sin(t * .29);
            double drift = Math.Sin(t * .19 + 1.2);
            if (PanoramaViewport.HasValue && PanoramaVirtualSize.HasValue)
            {
                var stops = panoramaSky.GradientStops;
                if (stops.Count == 0)
                    for (int i = 0; i < 5; i++) stops.Add(new GradientStop());
                // One world-space gradient, clipped to the actual tile before rasterization.
                panoramaSky.MappingMode = BrushMappingMode.Absolute;
                panoramaSky.StartPoint = new Point(0, height * (.14 + .12 * wave));
                panoramaSky.EndPoint = new Point(width, height * (.84 + .09 * drift));
                stops[0].Color = SkyTint(context.SecondaryColor, level * .18);
                stops[1].Color = SkyTint(context.PrimaryColor, level * .78);
                stops[1].Offset = .24 + .12 * wave;
                stops[2].Color = SkyTint(context.PrimaryColor, level * .09);
                stops[2].Offset = .5 + .07 * drift;
                stops[3].Color = SkyTint(context.SecondaryColor, level * .84);
                stops[3].Offset = .78 + .11 * drift;
                stops[4].Color = SkyTint(context.PrimaryColor, level * .14);
                stops[4].Offset = 1;
                dc.DrawRectangle(panoramaSky, null, PanoramaViewport.Value);
                return;
            }
            // The album jacket already lights the left side. Let aurora travel along
            // the opposite edges instead of shading the entire viewport twice.
            if (activeRenderer is AlbumCanvasRenderer)
            {
                dc.DrawEllipse(LyricTypographyEngine.GetRadialGlowBrush(context.PrimaryColor, level), null,
                    new Point(width * (.62 + .19 * wave), 0), width * .34, height * .24);
                dc.DrawEllipse(LyricTypographyEngine.GetRadialGlowBrush(context.SecondaryColor, level * 1.25), null,
                    new Point(width, height * (.67 + .19 * drift)), width * .22, height * .4);
                return;
            }
            dc.DrawEllipse(LyricTypographyEngine.GetRadialGlowBrush(context.PrimaryColor, level), null,
                new Point(width * (.28 + .18 * wave), height * (.12 + .09 * drift)), width * .48, height * .68);
            dc.DrawEllipse(LyricTypographyEngine.GetRadialGlowBrush(context.SecondaryColor, level), null,
                new Point(width * (.72 + .17 * drift), height * (.89 - .08 * wave)), width * .53, height * .67);
        }

        protected override void OnRender(DrawingContext dc)
        {
            base.OnRender(dc);
            double w = ActualWidth, h = ActualHeight;
            if (w < 1 || h < 1 || activeRenderer == null) { LastRenderCpuMs = 0; return; }

            renderStopwatch.Restart();
            context.PixelsPerDip = PixelsPerDipOverride.HasValue ? PixelsPerDipOverride.Value : VisualTreeHelper.GetDpi(this).PixelsPerDip;
            context.OutLightCue = new LyricLightCue();
            context.Diagnostics.Reset(activeRenderer.StyleId);
            context.BeginFrameLayoutDiagnostics();

            if (PanoramaViewport.HasValue && PanoramaVirtualSize.HasValue
                && PanoramaViewport.Value.Width > 1 && PanoramaViewport.Value.Height > 1
                && PanoramaVirtualSize.Value.Width > 1 && PanoramaVirtualSize.Value.Height > 1)
            {
                Rect vp = PanoramaViewport.Value;
                Size vs = PanoramaVirtualSize.Value;
                double sx = w / vp.Width;
                double sy = h / vp.Height;
                var xf = new MatrixTransform(new Matrix(sx, 0, 0, sy, -vp.X * sx, -vp.Y * sy));
                xf.Freeze();
                dc.PushTransform(xf);
                DrawAtmosphere(dc, vs.Width, vs.Height);
                activeRenderer.Render(dc, vs.Width, vs.Height, context);
                dc.Pop();
            }
            else
            {
                DrawAtmosphere(dc, w, h);
                activeRenderer.Render(dc, w, h, context);
            }

            renderStopwatch.Stop();
            double cpuMs = renderStopwatch.Elapsed.TotalMilliseconds;
            LastRenderCpuMs = cpuMs;
            if (RenderCpuMeasured != null)
                RenderCpuMeasured(cpuMs);
        }
    }
}
