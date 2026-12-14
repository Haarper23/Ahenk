using System;
using Ahenk.UI.Motion;

namespace Ahenk.App
{
    // Phase 8.7 — Coordinates track transitions so metadata, cover art, palette, lyrics, and scenes
    // never suffer stale async overwrites or block immediate lyric arrival during rapid skips.
    internal sealed class TrackTransitionController
    {
        public static readonly string[] AllTransitionStyles = new[]
        {
            "Automatic", "SoftDissolve", "VelvetFade", "LightSweep", "DepthShift", "Minimal"
        };

        long generation;
        string activeTrackKey = "";
        bool metadataCommitted;
        bool coverCommitted;
        bool paletteCommitted;
        bool lyricsCommitted;
        bool sceneCommitted;

        public long CurrentGeneration { get { return generation; } }
        public string ActiveTrackKey { get { return activeTrackKey; } }
        public bool MetadataCommitted { get { return metadataCommitted; } }
        public bool CoverCommitted { get { return coverCommitted; } }
        public bool PaletteCommitted { get { return paletteCommitted; } }
        public bool LyricsCommitted { get { return lyricsCommitted; } }
        public bool SceneCommitted { get { return sceneCommitted; } }

        public long BeginTrack(string trackKey)
        {
            generation++;
            activeTrackKey = trackKey ?? "";
            metadataCommitted = false;
            coverCommitted = false;
            paletteCommitted = false;
            lyricsCommitted = false;
            sceneCommitted = false;
            return generation;
        }

        public void ResetToIdle()
        {
            BeginTrack("");
        }

        public bool IsCurrent(long tokenGen, string trackKey)
        {
            return tokenGen == generation && string.Equals(activeTrackKey, trackKey ?? "", StringComparison.Ordinal);
        }

        public bool TryCommitMetadata(long tokenGen, string trackKey)
        {
            if (!IsCurrent(tokenGen, trackKey)) return false;
            metadataCommitted = true;
            return true;
        }

        public bool TryCommitCover(long tokenGen, string trackKey)
        {
            if (!IsCurrent(tokenGen, trackKey)) return false;
            coverCommitted = true;
            return true;
        }

        public bool TryCommitPalette(long tokenGen, string trackKey)
        {
            if (!IsCurrent(tokenGen, trackKey)) return false;
            paletteCommitted = true;
            return true;
        }

        public bool TryCommitLyrics(long tokenGen, string trackKey)
        {
            if (!IsCurrent(tokenGen, trackKey)) return false;
            lyricsCommitted = true;
            return true;
        }

        public bool TryCommitScene(long tokenGen, string trackKey)
        {
            if (!IsCurrent(tokenGen, trackKey)) return false;
            sceneCommitted = true;
            return true;
        }

        public static string NormalizeTransitionStyle(string style)
        {
            if (string.IsNullOrWhiteSpace(style)) return "Automatic";
            for (int i = 0; i < AllTransitionStyles.Length; i++)
                if (string.Equals(AllTransitionStyles[i], style.Trim(), StringComparison.OrdinalIgnoreCase))
                    return AllTransitionStyles[i];
            return "Automatic";
        }

        public static string ResolveEffectiveStyle(string configured, bool reducedMotion)
        {
            if (reducedMotion) return "Minimal";
            string norm = NormalizeTransitionStyle(configured);
            return norm == "Automatic" ? "VelvetFade" : norm;
        }

        public static int ResolveDurationMs(string configured, bool reducedMotion)
        {
            if (reducedMotion) return AhenkMotion.EffectiveDurationMs(480, true);
            string eff = ResolveEffectiveStyle(configured, false);
            if (eff == "Minimal") return 140;
            if (eff == "LightSweep") return 420;
            if (eff == "DepthShift") return 540;
            if (eff == "SoftDissolve") return 480;
            return 520; // VelvetFade
        }
    }
}
