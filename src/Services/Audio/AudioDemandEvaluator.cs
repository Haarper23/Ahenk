using System;
using System.Collections.Generic;
using Ahenk.Domain;

namespace Ahenk.Services.Audio
{
    internal static class AudioDemandEvaluator
    {
        public static bool ModeRequiresAudio(string mode, bool ambientAudioReactive)
        {
            string norm = LightSettings.NormalizeMode(mode);
            if (string.Equals(norm, "Static", StringComparison.Ordinal))
                return false;
            if (string.Equals(norm, "Ambient", StringComparison.Ordinal))
                return ambientAudioReactive;
            return true;
        }

        static bool NeedsGlobalAudio(LightSettings settings)
        {
            // The director needs a live frame before it can choose a reactive effect.
            return LightSettings.NormalizeDirectorMode(settings.LightingDirectorMode) != "Manual"
                || ModeRequiresAudio(settings.ResolveEffectiveLightingMode(), settings.AmbientAudioReactive);
        }

        public static bool ResolveEffectiveAudioDemand(
            LightSettings settings,
            bool playbackActive,
            bool lightsEnabled,
            bool theaterOpen,
            bool lyricsPreviewVisible,
            bool lightingPreviewVisible,
            IList<string> activeMonitorKeys)
        {
            return Evaluate(settings, playbackActive, lightsEnabled, theaterOpen, lyricsPreviewVisible, lightingPreviewVisible, activeMonitorKeys);
        }

        public static bool Evaluate(
            LightSettings settings,
            bool playbackActive,
            bool lightsEnabled,
            bool theaterOpen,
            bool lyricsPreviewVisible,
            bool lightingPreviewVisible,
            IList<string> activeMonitorKeys)
        {
            if (!playbackActive || settings == null)
                return false;

            if (settings.LyricsAudioReactive && (theaterOpen || lyricsPreviewVisible || settings.WordsEnabled))
                return true;

            if (!lightsEnabled)
                return false;

            bool globalVisibleConsumer = !settings.PerMonitorProfilesEnabled
                || lightingPreviewVisible
                || theaterOpen;

            if (globalVisibleConsumer && NeedsGlobalAudio(settings))
                return true;

            if (settings.PerMonitorProfilesEnabled)
            {
                if (activeMonitorKeys != null && activeMonitorKeys.Count > 0)
                {
                    for (int i = 0; i < activeMonitorKeys.Count; i++)
                    {
                        var prof = FindProfile(settings.MonitorProfiles, activeMonitorKeys[i]);
                        if (ProfileRequiresAudio(prof, settings))
                            return true;
                    }
                }
                else if (settings.MonitorProfiles != null)
                {
                    for (int i = 0; i < settings.MonitorProfiles.Count; i++)
                    {
                        if (ProfileRequiresAudio(settings.MonitorProfiles[i], settings))
                            return true;
                    }
                }
            }

            return false;
        }

        static bool ProfileRequiresAudio(MonitorLightProfile prof, LightSettings global)
        {
            if (prof == null)
                return NeedsGlobalAudio(global);

            if (!prof.Enabled)
                return false;

            if (prof.UseGlobalSettings) return NeedsGlobalAudio(global);
            string effectiveMode = global.ResolveEffectiveLightingMode(prof);
            return ModeRequiresAudio(effectiveMode, global.AmbientAudioReactive);
        }

        static MonitorLightProfile FindProfile(List<MonitorLightProfile> profiles, string deviceKey)
        {
            if (profiles == null || string.IsNullOrEmpty(deviceKey))
                return null;
            for (int i = 0; i < profiles.Count; i++)
            {
                if (profiles[i] != null && string.Equals(profiles[i].DeviceKey, deviceKey, StringComparison.OrdinalIgnoreCase))
                    return profiles[i];
            }
            return null;
        }
    }
}
