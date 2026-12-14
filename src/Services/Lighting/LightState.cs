using System;
using System.Windows.Media;

namespace Ahenk.Services.Lighting
{
    internal sealed class LightState
    {
        public double Intensity;
        public double GlowFactor;
        public double Phase;
        public Color Primary;
        public Color Secondary;
        public Color Tertiary;
        public readonly Color[] ActivePalette = new Color[5];
        public int ActiveColorCount = 3;
        public double Bass;
        public double Mid;
        public double Treble;
        public double BeatPhase;
        public double BeatStrength;
        public bool IsBeatLocked;
        public double CornerRadius = 16;
        public double CoreIntensity = 1.0;
        public double InnerGlow = 1.0;
        public double OuterGlow = 1.0;
        public double Diffusion = 1.0;
        public double CoreWeight = 1.0;
        public double GlowIntensity = 0.75;
        public double Softness = 0.65;
        public double AmbientBleed = 0.22;
        public int QualityPoints = 32;
        public bool IsStaticSettled;
        public ulong RenderRevision;
        public double EdgeTopMask = 1.0;
        public double EdgeBottomMask = 1.0;
        public double EdgeLeftMask = 1.0;
        public double EdgeRightMask = 1.0;
        public string Mode;
        public readonly SpatialLightProfile Spatial = new SpatialLightProfile();

        public LightState()
        {
            Primary = Color.FromRgb(91, 228, 195);
            Secondary = Colors.MediumPurple;
            Tertiary = Color.FromRgb(138, 190, 245);
            ActivePalette[0] = Primary;
            ActivePalette[1] = Secondary;
            ActivePalette[2] = Tertiary;
            ActivePalette[3] = Color.FromRgb(255, 143, 177);
            ActivePalette[4] = Color.FromRgb(124, 199, 255);
            GlowFactor = 0.5;
            Mode = "Music Sync";
        }

        public void CopyFrom(LightState src)
        {
            if (src == null) return;
            Intensity = src.Intensity;
            GlowFactor = src.GlowFactor;
            Phase = src.Phase;
            Primary = src.Primary;
            Secondary = src.Secondary;
            Tertiary = src.Tertiary;
            Array.Copy(src.ActivePalette, ActivePalette, ActivePalette.Length);
            ActiveColorCount = src.ActiveColorCount;
            Bass = src.Bass;
            Mid = src.Mid;
            Treble = src.Treble;
            BeatPhase = src.BeatPhase;
            BeatStrength = src.BeatStrength;
            IsBeatLocked = src.IsBeatLocked;
            CornerRadius = src.CornerRadius;
            CoreIntensity = src.CoreIntensity;
            InnerGlow = src.InnerGlow;
            OuterGlow = src.OuterGlow;
            Diffusion = src.Diffusion;
            CoreWeight = src.CoreWeight;
            GlowIntensity = src.GlowIntensity;
            Softness = src.Softness;
            AmbientBleed = src.AmbientBleed;
            QualityPoints = src.QualityPoints;
            IsStaticSettled = src.IsStaticSettled;
            RenderRevision = src.RenderRevision;
            EdgeTopMask = src.EdgeTopMask;
            EdgeBottomMask = src.EdgeBottomMask;
            EdgeLeftMask = src.EdgeLeftMask;
            EdgeRightMask = src.EdgeRightMask;
            Mode = src.Mode;
            Spatial.CopyFrom(src.Spatial);
        }
    }
}
