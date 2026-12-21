using System;
using Ahenk.Services.Audio;
using Ahenk.UI.LyricsEngine;

namespace Ahenk.Services.Lighting
{
    internal enum MusicVisualSection
    {
        Intro,
        Calm,
        Verse,
        BuildUp,
        HighEnergy,
        ChorusCandidate,
        Instrumental,
        Outro
    }

    internal sealed class MusicDirectionFrame
    {
        public MusicVisualSection Section { get; set; }
        public double IntensityMultiplier { get; set; }
        public double MotionScale { get; set; }
        public double SaturationBoost { get; set; }
        public double GlowBoost { get; set; }
        public double DensityFactor { get; set; }
        public double VocalActivity { get; set; }
        public double SectionConfidence { get; set; }
        public string LabelTr { get; set; }

        public MusicDirectionFrame()
        {
            Section = MusicVisualSection.Verse;
            IntensityMultiplier = 1.0;
            MotionScale = 1.0;
            SaturationBoost = 0.0;
            GlowBoost = 1.0;
            DensityFactor = 0.85;
            VocalActivity = 0.5;
            SectionConfidence = 0.5;
            LabelTr = "Kıta";
        }

        public static MusicDirectionFrame Neutral()
        {
            return new MusicDirectionFrame();
        }
    }

    // Intelligent Music Direction Layer (Phase 9.6.7):
    // Classifies estimated musical energy sections using verified AudioFrame features,
    // lyric density and instrumental breaks, stabilized with hysteresis and minimum hold cooldown.
    internal sealed class MusicDirectionEngine
    {
        const double MinHoldSeconds = 6.0;

        MusicVisualSection committedSection = MusicVisualSection.Verse;
        MusicVisualSection candidateSection = MusicVisualSection.Verse;
        double candidateSinceMediaTime = double.NegativeInfinity;
        double lastSwitchMediaTime = -10.0;
        double lastMediaTime = double.NaN;
        double smoothEnergy = 0.35;
        double smoothMotion = 1.0;
        double smoothGlow = 1.0;
        double smoothIntensity = 1.0;
        double smoothSat;
        double smoothDensity = 0.85;
        readonly MusicDirectionFrame reusable = new MusicDirectionFrame();

        public void Reset()
        {
            committedSection = MusicVisualSection.Verse;
            candidateSection = MusicVisualSection.Verse;
            candidateSinceMediaTime = double.NegativeInfinity;
            lastSwitchMediaTime = -10.0;
            lastMediaTime = double.NaN;
            smoothEnergy = 0.35;
            smoothMotion = 1.0;
            smoothGlow = 1.0;
            smoothIntensity = 1.0;
            smoothSat = 0.0;
            smoothDensity = 0.85;
        }

        public MusicDirectionFrame Evaluate(
            double mediaTime,
            double trackDuration,
            AudioFrame audio,
            LyricFrameContext lyricCtx,
            bool enabled,
            bool reducedMotion,
            bool resetOnSeek)
        {
            if (!enabled || reducedMotion)
            {
                reusable.Section = MusicVisualSection.Verse;
                reusable.IntensityMultiplier = 1.0;
                reusable.MotionScale = 1.0;
                reusable.SaturationBoost = 0.0;
                reusable.GlowBoost = 1.0;
                reusable.DensityFactor = 0.85;
                reusable.VocalActivity = 0.5;
                reusable.SectionConfidence = 1.0;
                reusable.LabelTr = enabled ? "Sakin Hareket" : "Manuel";
                return reusable;
            }

            if (resetOnSeek || double.IsNaN(lastMediaTime) || mediaTime < lastMediaTime - 1.5)
            {
                Reset();
            }
            lastMediaTime = mediaTime;

            double energy = audio != null ? Clamp01(audio.Energy) : smoothEnergy;
            double bass = audio != null ? Clamp01(audio.Bass) : energy * 0.6;
            double flux = audio != null ? Clamp01(audio.FluxOnset) : 0;
            double beat = audio != null ? Clamp01(audio.BeatStrength) : 0;
            double trend = audio != null ? Math.Max(-1.0, Math.Min(1.0, audio.EnergyTrend)) : 0;

            smoothEnergy += (energy - smoothEnergy) * 0.14;

            bool isInstrumental = lyricCtx != null && (lyricCtx.IsInstrumental || lyricCtx.PlaybackPhase == LyricPlaybackPhase.InstrumentalBreak);
            double gapSec = lyricCtx != null ? lyricCtx.TimeUntilNextLine : 0;
            double vocalDensity = lyricCtx != null && lyricCtx.ActiveLineIndex >= 0 ? 0.85 : (isInstrumental ? 0.08 : 0.35);

            MusicVisualSection rawCandidate = ClassifyCandidate(
                mediaTime,
                trackDuration,
                smoothEnergy,
                bass,
                flux,
                beat,
                trend,
                isInstrumental,
                gapSec,
                vocalDensity);

            if (rawCandidate != candidateSection)
            {
                candidateSection = rawCandidate;
                candidateSinceMediaTime = mediaTime;
            }

            bool urgentBoundary = rawCandidate == MusicVisualSection.Intro
                || rawCandidate == MusicVisualSection.Outro
                || rawCandidate == MusicVisualSection.Instrumental;
            double requiredConfirm = urgentBoundary ? 1.2 : 2.0;
            double cooldown = urgentBoundary ? 2.5 : MinHoldSeconds;

            if (candidateSection != committedSection
                && (mediaTime - candidateSinceMediaTime) >= requiredConfirm
                && (mediaTime - lastSwitchMediaTime) >= cooldown)
            {
                committedSection = candidateSection;
                lastSwitchMediaTime = mediaTime;
            }

            double tInt, tMot, tGlow, tSat, tDen;
            ResolveSectionParameters(committedSection, out tInt, out tMot, out tGlow, out tSat, out tDen);

            smoothIntensity += (tInt - smoothIntensity) * 0.12;
            smoothMotion += (tMot - smoothMotion) * 0.12;
            smoothGlow += (tGlow - smoothGlow) * 0.12;
            smoothSat += (tSat - smoothSat) * 0.12;
            smoothDensity += (tDen - smoothDensity) * 0.12;

            reusable.Section = committedSection;
            reusable.IntensityMultiplier = smoothIntensity;
            reusable.MotionScale = smoothMotion;
            reusable.GlowBoost = smoothGlow;
            reusable.SaturationBoost = smoothSat;
            reusable.DensityFactor = smoothDensity;
            reusable.VocalActivity = vocalDensity;
            reusable.SectionConfidence = Clamp01(0.55 + Math.Abs(smoothEnergy - 0.5) * 0.5);
            reusable.LabelTr = GetTurkishLabel(committedSection);
            return reusable;
        }

        static MusicVisualSection ClassifyCandidate(
            double mediaTime,
            double trackDuration,
            double energy,
            double bass,
            double flux,
            double beat,
            double trend,
            bool isInstrumental,
            double gapSec,
            double vocalDensity)
        {
            if (trackDuration > 25.0 && (trackDuration - mediaTime) <= 14.0 && energy < 0.52)
                return MusicVisualSection.Outro;
            if (mediaTime >= 0 && mediaTime < 8.0 && energy < 0.48 && vocalDensity < 0.5)
                return MusicVisualSection.Intro;
            if (isInstrumental || (gapSec > 5.5 && vocalDensity < 0.25))
                return MusicVisualSection.Instrumental;
            if (energy >= 0.72 && (bass >= 0.62 || beat >= 0.60) && vocalDensity >= 0.5)
                return MusicVisualSection.ChorusCandidate;
            if (energy >= 0.68 || (bass >= 0.68 && beat >= 0.65))
                return MusicVisualSection.HighEnergy;
            if (trend > 0.22 || flux > 0.48)
                return MusicVisualSection.BuildUp;
            if (energy < 0.30 && bass < 0.32)
                return MusicVisualSection.Calm;
            return MusicVisualSection.Verse;
        }

        static void ResolveSectionParameters(
            MusicVisualSection section,
            out double intensity,
            out double motion,
            out double glow,
            out double sat,
            out double density)
        {
            switch (section)
            {
                case MusicVisualSection.Intro:
                    intensity = 0.84; motion = 0.84; glow = 0.90; sat = -0.04; density = 0.65;
                    break;
                case MusicVisualSection.Calm:
                    intensity = 0.80; motion = 0.82; glow = 0.86; sat = -0.05; density = 0.60;
                    break;
                case MusicVisualSection.BuildUp:
                    intensity = 1.12; motion = 1.14; glow = 1.14; sat = 0.06; density = 0.90;
                    break;
                case MusicVisualSection.ChorusCandidate:
                    intensity = 1.24; motion = 1.18; glow = 1.25; sat = 0.12; density = 1.00;
                    break;
                case MusicVisualSection.HighEnergy:
                    intensity = 1.20; motion = 1.16; glow = 1.20; sat = 0.10; density = 0.98;
                    break;
                case MusicVisualSection.Instrumental:
                    intensity = 1.06; motion = 1.08; glow = 1.16; sat = 0.05; density = 0.72;
                    break;
                case MusicVisualSection.Outro:
                    intensity = 0.78; motion = 0.80; glow = 0.84; sat = -0.06; density = 0.55;
                    break;
                default:
                    intensity = 1.00; motion = 1.00; glow = 1.00; sat = 0.00; density = 0.85;
                    break;
            }
        }

        public static string GetTurkishLabel(MusicVisualSection section)
        {
            switch (section)
            {
                case MusicVisualSection.Intro: return "Giriş";
                case MusicVisualSection.Calm: return "Sakin";
                case MusicVisualSection.BuildUp: return "Yükseliş";
                case MusicVisualSection.HighEnergy: return "Yüksek Enerji";
                case MusicVisualSection.ChorusCandidate: return "Nakarat";
                case MusicVisualSection.Instrumental: return "Enstrümantal";
                case MusicVisualSection.Outro: return "Kapanış";
                default: return "Kıta";
            }
        }

        static double Clamp01(double v)
        {
            return v <= 0 ? 0 : (v >= 1 ? 1 : v);
        }
    }
}
