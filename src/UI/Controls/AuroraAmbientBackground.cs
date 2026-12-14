using System;
using System.Windows;
using System.Windows.Media;
using Ahenk.Services.Lighting;
using Ahenk.UI.Theme;

namespace Ahenk.UI.Controls
{
    // Phase 5.3 — Aurora Ambient Background
    // Low-overhead layered drawing renderer (cached frozen brushes, zero full-screen BlurEffect)
    // supporting Obsidian, Aurora, AlbumAmbient, OledBlack, and StaticCustom background modes.
    internal sealed class AuroraAmbientBackground : FrameworkElement
    {
        Color curPrimary = Color.FromRgb(231, 184, 115);
        Color curSecondary = Color.FromRgb(82, 128, 210);
        Color targetPrimary = Color.FromRgb(231, 184, 115);
        Color targetSecondary = Color.FromRgb(82, 128, 210);

        string mode = "Aurora";
        double intensity = 0.70;
        double motionSpeed = 0.60;
        double darkness = 0.72;
        double saturation = 0.90;
        bool audioReactive = true;
        bool reducedMotion;
        Color customColor = Color.FromRgb(9, 11, 16);

        double phase;
        double energySmoothed;
        bool needsVisualRedraw = true;

        public AuroraAmbientBackground()
        {
            IsHitTestVisible = false;
            ClipToBounds = true;
        }

        public void ResetForTrack()
        {
            energySmoothed = 0;
            curPrimary = AhenkTokens.DefaultAccent;
            curSecondary = Color.FromRgb(64, 96, 160);
            targetPrimary = curPrimary;
            targetSecondary = curSecondary;
            needsVisualRedraw = true;
            InvalidateVisual();
        }

        public void SetTargetPalette(Color primary, Color secondary, bool immediate)
        {
            targetPrimary = primary;
            targetSecondary = secondary;
            if (immediate)
            {
                curPrimary = primary;
                curSecondary = secondary;
            }
            needsVisualRedraw = true;
        }

        public void ApplyState(
            string bgMode,
            double bgIntensity,
            double bgSpeed,
            bool bgAudioReactive,
            double bgDarkness,
            double bgSaturation,
            string bgCustomHex,
            bool isReducedMotion,
            double audioEnergy,
            double dt)
        {
            string normMode = string.IsNullOrWhiteSpace(bgMode) ? "Aurora" : bgMode;
            bool modeChanged = !string.Equals(mode, normMode, StringComparison.OrdinalIgnoreCase);
            mode = normMode;
            intensity = Math.Max(0, Math.Min(1.0, bgIntensity / 100.0));
            motionSpeed = Math.Max(0, Math.Min(1.5, bgSpeed / 100.0));
            audioReactive = bgAudioReactive;
            darkness = Math.Max(0.1, Math.Min(1.0, bgDarkness / 100.0));
            saturation = Math.Max(0, Math.Min(1.5, bgSaturation / 100.0));
            reducedMotion = isReducedMotion;
            Color parsedCustom;
            if (ColorScience.TryParseHex(bgCustomHex, out parsedCustom))
                customColor = parsedCustom;

            double safeDt = Math.Max(0.004, Math.Min(0.10, dt));
            double targetEnergy = (audioReactive && !reducedMotion) ? Math.Max(0, Math.Min(1.0, audioEnergy)) : 0;
            energySmoothed += (targetEnergy - energySmoothed) * Math.Min(1.0, safeDt * 6.0);

            bool paletteSettled = ColorDiff(curPrimary, targetPrimary) <= 2 && ColorDiff(curSecondary, targetSecondary) <= 2;
            if (!paletteSettled)
            {
                double t = reducedMotion ? 1.0 : Math.Min(1.0, safeDt * 3.5);
                curPrimary = ColorScience.LerpOklab(curPrimary, targetPrimary, t);
                curSecondary = ColorScience.LerpOklab(curSecondary, targetSecondary, t);
            }

            bool animatedMode = string.Equals(mode, "Aurora", StringComparison.OrdinalIgnoreCase)
                || string.Equals(mode, "AlbumAmbient", StringComparison.OrdinalIgnoreCase);

            if (animatedMode && !reducedMotion)
            {
                phase += safeDt * (0.28 + 0.45 * motionSpeed + 0.35 * energySmoothed);
                needsVisualRedraw = true;
            }
            else if (modeChanged || !paletteSettled || Math.Abs(energySmoothed - targetEnergy) > 0.01)
            {
                needsVisualRedraw = true;
            }

            if (needsVisualRedraw)
            {
                needsVisualRedraw = false;
                InvalidateVisual();
            }
        }

        protected override void OnRender(DrawingContext dc)
        {
            double w = ActualWidth, h = ActualHeight;
            if (w < 4 || h < 4) return;

            if (string.Equals(mode, "OledBlack", StringComparison.OrdinalIgnoreCase))
            {
                dc.DrawRectangle(Brushes.Black, null, new Rect(0, 0, w, h));
                return;
            }

            Color baseCol = string.Equals(mode, "StaticCustom", StringComparison.OrdinalIgnoreCase)
                ? customColor
                : AhenkTokens.BgDeep;
            dc.DrawRectangle(AhenkDesignSystem.FrozenBrush(baseCol), null, new Rect(0, 0, w, h));

            if (string.Equals(mode, "StaticCustom", StringComparison.OrdinalIgnoreCase))
                return;

            double satScale = saturation;
            Color c1 = ScaleSaturation(curPrimary, satScale);
            Color c2 = ScaleSaturation(curSecondary, satScale);

            bool isObsidian = string.Equals(mode, "Obsidian", StringComparison.OrdinalIgnoreCase);
            double modeScale = isObsidian ? 0.12 : (string.Equals(mode, "AlbumAmbient", StringComparison.OrdinalIgnoreCase) ? 0.85 : 2.6);
            double drift1 = reducedMotion ? 0 : Math.Sin(phase * 0.72) * w * 0.07;
            double drift2 = reducedMotion ? 0 : Math.Cos(phase * 0.54) * h * 0.06;
            double pulse = (audioReactive && !reducedMotion) ? energySmoothed * 0.14 : 0;

            double op1 = Math.Max(0.02, Math.Min(0.68, (0.24 + pulse) * intensity * modeScale * (1.25 - 0.55 * darkness)));
            double op2 = Math.Max(0.02, Math.Min(0.60, (0.20 + pulse * 0.7) * intensity * modeScale * (1.25 - 0.55 * darkness)));

            // Aurora Layers 2 & 3 — primary & secondary album radial atmospheres
            var g1 = BuildRadial(c1, op1);
            dc.DrawEllipse(g1, null, new Point(w * 0.28 + drift1, h * 0.34 - drift2), w * 0.58, h * 0.64);

            var g2 = BuildRadial(c2, op2);
            dc.DrawEllipse(g2, null, new Point(w * 0.74 - drift1 * 0.8, h * 0.68 + drift2), w * 0.56, h * 0.60);

            if (!isObsidian && intensity > 0.25)
            {
                Color cAccent = ColorScience.LerpOklab(c1, Colors.White, 0.18);
                var g3 = BuildRadial(cAccent, op1 * 0.38);
                dc.DrawEllipse(g3, null, new Point(w * 0.50 + drift2 * 0.4, h * 0.22 + drift1 * 0.3), w * 0.44, h * 0.34);
            }

            // Vignette & dark readability scrim
            byte scrimA = (byte)Math.Max(20, Math.Min(215, Math.Round(40 + darkness * 120)));
            var vignette = new RadialGradientBrush
            {
                Center = new Point(0.5, 0.46),
                GradientOrigin = new Point(0.5, 0.46),
                RadiusX = 0.72,
                RadiusY = 0.76
            };
            vignette.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(scrimA / 3), 6, 7, 9), 0.0));
            vignette.GradientStops.Add(new GradientStop(Color.FromArgb(scrimA, 6, 7, 9), 1.0));
            vignette.Freeze();
            dc.DrawRectangle(vignette, null, new Rect(0, 0, w, h));
        }

        static RadialGradientBrush BuildRadial(Color col, double centerOpacity)
        {
            byte a0 = (byte)Math.Max(0, Math.Min(255, Math.Round(centerOpacity * 255)));
            byte a1 = (byte)(a0 / 2);
            var b = new RadialGradientBrush();
            b.GradientStops.Add(new GradientStop(Color.FromArgb(a0, col.R, col.G, col.B), 0.0));
            b.GradientStops.Add(new GradientStop(Color.FromArgb(a1, col.R, col.G, col.B), 0.48));
            b.GradientStops.Add(new GradientStop(Color.FromArgb(0, col.R, col.G, col.B), 1.0));
            b.Freeze();
            return b;
        }

        static Color ScaleSaturation(Color c, double sat)
        {
            if (Math.Abs(sat - 1.0) < 0.02) return c;
            double luma = 0.2126 * c.R + 0.7152 * c.G + 0.0722 * c.B;
            return Color.FromRgb(
                ClampByte(luma + (c.R - luma) * sat),
                ClampByte(luma + (c.G - luma) * sat),
                ClampByte(luma + (c.B - luma) * sat));
        }

        static byte ClampByte(double v)
        {
            if (v < 0) return 0;
            if (v > 255) return 255;
            return (byte)Math.Round(v);
        }

        static int ColorDiff(Color a, Color b)
        {
            return Math.Abs(a.R - b.R) + Math.Abs(a.G - b.G) + Math.Abs(a.B - b.B);
        }
    }
}
