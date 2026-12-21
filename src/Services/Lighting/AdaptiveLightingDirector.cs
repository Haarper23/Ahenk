using System;
using Ahenk.Domain;
using Ahenk.Services.Audio;
using Ahenk.UI.Controls;

namespace Ahenk.Services.Lighting
{
    // Phase 8.5 — Optional adaptive lighting director with 18s minimum dwell hysteresis
    // so tracks never flicker or oscillate modes nervously mid-phrase.
    internal sealed class AdaptiveLightingDirector
    {
        public const double MinimumDwellSeconds = 18.0;
        double lastSwitchTimeSec = -999.0;
        string lastSuggestedMode;
        string lastDirectorMode;

        public void Reset()
        {
            lastSwitchTimeSec = -999.0;
            lastSuggestedMode = null;
        }

        public string EvaluateSuggestedMode(LightSettings settings, AlbumPalette palette, AudioFrame audio, double clockSeconds)
        {
            if (settings == null) return "Music Sync";
            string dirMode = LightSettings.NormalizeDirectorMode(settings.LightingDirectorMode);
            if (lastDirectorMode != dirMode)
            {
                Reset();
                lastDirectorMode = dirMode;
            }
            if (dirMode == "Manual") return settings.EffectiveMode;

            double energy = audio != null ? audio.Energy : 0.35;
            double bass = audio != null ? audio.Bass : 0.30;
            double bpmConf = audio != null ? audio.BpmConfidence : 0.0;
            Oklab pLab = palette != null ? ColorScience.ToOklab(palette.Primary) : ColorScience.ToOklab(CoverPalette.BuildFallbackPalette().Primary);
            bool darkCalm = pLab.L < 0.40 && energy < 0.38;

            string candidate;
            if (dirMode == "AlbumColorsOnly")
                candidate = pLab.L < 0.36 ? "Velvet Night" : (ColorScience.Chroma(pLab) > 0.12 ? "Prism Tide" : "Silk Current");
            else if (dirMode == "MusicReactiveOnly")
                candidate = (bass > 0.65 && bpmConf >= 0.70) ? "Gravity Waves" : (energy > 0.68 ? "Photon" : "Music Sync");
            else
            {
                if (darkCalm) candidate = "Velvet Night";
                else if (bass > 0.68 && bpmConf >= 0.70) candidate = "Gravity Waves";
                else if (energy > 0.74) candidate = "Supernova";
                else if (ColorScience.Chroma(pLab) > 0.11) candidate = "Polar Silk";
                else candidate = "Silk Current";
            }

            if (string.IsNullOrEmpty(lastSuggestedMode) || (clockSeconds - lastSwitchTimeSec) >= MinimumDwellSeconds)
            {
                if (!string.Equals(lastSuggestedMode, candidate, StringComparison.Ordinal))
                {
                    lastSuggestedMode = candidate;
                    lastSwitchTimeSec = clockSeconds;
                }
            }
            return lastSuggestedMode;
        }
    }
}
