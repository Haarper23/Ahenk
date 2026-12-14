using System.Windows.Media;
using Ahenk.Domain;
using Ahenk.Services.Audio;

namespace Ahenk.Services.Lighting
{
    internal sealed class LightingBehaviorContext
    {
        public AudioFrame Audio;
        public LightSettings Settings;
        public readonly Color[] Palette = new Color[5];
        public readonly double[] PaletteWeights = new double[5];
        public int ColorCount = 3;
        public double ClockTime;
        public double MotionTime;
        public double DirectionalMotionTime;
        public double OrbitalMotionTime;
        public bool HasMotionTime;
        public double Dt;
        public double Phase;
        public double Bass;
        public double Mid;
        public double Treble;
        public double Energy;
        public double BassOnset;
        public double FluxOnset;
        public double BeatAccent;
        public double SpeedScale = 1.0;
        public double MotionScale = 1.0;
        public double WaveWidthScale = 1.0;
        public double GlowScale = 0.75;
        public double Softness = 0.65;
        public int FlowDir = 1;
        public bool ReducedMotion;

        // Precomputed gradient lookup table rebuilt once per frame in LightingEngine.Update (zero per-sample allocations).
        public bool GradientCustomStops;
        public int GradientCount = 3;
        public double GradientDirShift;
        public double GradientSmoothInvPower = 1.0 / 0.835;
        public double GradientAutoTotalWeight = 3.0;
        public readonly double[] GradientSortedPos = new double[5];
        public readonly Color[] GradientSortedColors = new Color[5];
        public readonly double[] GradientSortedWeights = new double[5];
        public readonly int[] GradientSortOrder = new int[5];
    }

    internal interface ILightingBehavior
    {
        string ModeName { get; }
        void Evaluate(
            LightingBehaviorContext ctx,
            out double targetLevel,
            out double targetGlow,
            out double phaseRate,
            SpatialLightProfile spatial);
    }
}
