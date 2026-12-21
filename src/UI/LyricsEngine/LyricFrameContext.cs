using System;
using System.Collections.Generic;
using System.Windows.Media;
using Ahenk.Domain;
using Ahenk.Services.Audio;
using Ahenk.Services.Lighting;
using Ahenk.Services.Lyrics;

namespace Ahenk.UI.LyricsEngine
{
    internal struct LyricLightCue
    {
        public bool Active;
        public double AnchorPerimeterT;
        public double PulseStrength;
        public double BreathAmount;
        public Color AccentColor;
    }

    internal sealed class CrossDisplayChoreographyState
    {
        public string Mode { get; set; }
        public int DisplayIndex { get; set; }
        public int CompanionIndex { get; set; }
        public int TotalDisplays { get; set; }
        public int ParticipantIndex { get; set; }
        public int ParticipantCount { get; set; }
        public int ActiveOwnerParticipant { get; set; }
        public bool IsOwnerDisplay { get; set; }
        public string AssignedRole { get; set; }
        public bool IsPrimaryStage { get; set; }
        public bool IsPortrait { get; set; }
        public double FocusBalance { get; set; }
        public double FocusScale { get; set; }
        public double StageOpacity { get; set; }
        public double StageShiftX { get; set; }
        public int RelayLineOffset { get; set; }
        public int RelayWordOffset { get; set; }
        public double TransferProgress { get; set; }
        public string ActiveCueText { get; set; }
        public string SecondaryCueText { get; set; }
        public string CompanionDetail { get; set; }
        public bool IsEstimatedWordTiming { get; set; }

        public CrossDisplayChoreographyState()
        {
            Mode = "Relay";
            CompanionIndex = -1;
            ParticipantIndex = -1;
            ParticipantCount = 1;
            ActiveOwnerParticipant = 0;
            IsOwnerDisplay = true;
            AssignedRole = "Primary";
            IsPrimaryStage = true;
            FocusBalance = 1.0;
            FocusScale = 1.0;
            StageOpacity = 1.0;
            ActiveCueText = "";
            SecondaryCueText = "";
            CompanionDetail = "";
        }

        public int ComputeSignature()
        {
            unchecked
            {
                int h = Mode != null ? Mode.GetHashCode() : 0;
                h = (h * 397) ^ DisplayIndex;
                h = (h * 397) ^ CompanionIndex;
                h = (h * 397) ^ ParticipantIndex;
                h = (h * 397) ^ ParticipantCount;
                h = (h * 397) ^ ActiveOwnerParticipant;
                h = (h * 397) ^ (IsOwnerDisplay ? 1 : 0);
                h = (h * 397) ^ (int)Math.Round(FocusBalance * 200.0);
                h = (h * 397) ^ (int)Math.Round(FocusScale * 500.0);
                h = (h * 397) ^ (int)Math.Round(StageOpacity * 200.0);
                h = (h * 397) ^ (int)Math.Round(TransferProgress * 200.0);
                return h;
            }
        }
    }

    internal sealed class LyricTypographyOptions
    {
        public string FontFamily { get; set; }
        public string FontWeight { get; set; }
        public double BaseFontSize { get; set; }
        public double LineSpacing { get; set; }
        public double WordSpacing { get; set; }
        public double LetterSpacing { get; set; }
        public double ActiveWordScale { get; set; }
        public double SecondaryOpacity { get; set; }
        public bool UseAlbumColors { get; set; }
        public Color HighlightColor { get; set; }
        public Color SecondaryColor { get; set; }
        public string Alignment { get; set; }
        public double ShadowStrength { get; set; }
        public double GlowStrength { get; set; }
        public double BackgroundDimming { get; set; }
        public double MotionIntensity { get; set; }
        public double TransitionSoftness { get; set; }
        public double CameraMovement { get; set; }
        public string ConstellationTheme { get; set; }
        public string ConstellationDensity { get; set; }
        public bool ShowInstrumentalCountdown { get; set; }
        public string CinematicLayout { get; set; }
        public bool DialogueLightTheme { get; set; }
        public bool DialogueAlternatingSides { get; set; }
        public bool ShowPlate { get; set; }
        public bool AudioReactivity { get; set; }
        public double MotionSpeed { get; set; }
        public double DepthIntensity { get; set; }
        public double StarDensity { get; set; }
        public double StarBrightness { get; set; }
        public double ConnectionOpacity { get; set; }
        public double ConnectionThickness { get; set; }
        public double NodeGlow { get; set; }
        public bool CameraTracking { get; set; }
        public bool MinimalShowNextLine { get; set; }
        public bool ShowStageMetadata { get; set; }
        public bool MessengerTypingAnticipation { get; set; }
        public string MessengerLayout { get; set; }
        public bool CodeFlowStoryEnabled { get; set; }
        public string CodeFlowExperience { get; set; }
        public string CodeFlowLanguage { get; set; }
        public string CodeFlowTheme { get; set; }
        public string CodeFlowTypingStyle { get; set; }
        public string CodeFlowCursorStyle { get; set; }
        public string CodeFlowCursorTheme { get; set; }
        public double CodeFlowCursorSize { get; set; }
        public double CodeFlowCursorGlow { get; set; }
        public bool CodeFlowAutoCloseBrackets { get; set; }
        public bool CodeFlowGhostText { get; set; }
        public bool CodeFlowAutocomplete { get; set; }
        public double CodeFlowTypingIntensity { get; set; }
        public bool CodeFlowCameraEnabled { get; set; }
        public double CodeFlowCameraStrength { get; set; }
        public double CodeFlowZoomIntensity { get; set; }
        public bool CodeFlowHorizontalTracking { get; set; }
        public bool CodeFlowVerticalTracking { get; set; }
        public double CodeFlowFocusDepth { get; set; }
        public bool CodeFlowShowTabs { get; set; }
        public bool CodeFlowShowBreadcrumbs { get; set; }
        public bool CodeFlowShowLineNumbers { get; set; }
        public bool CodeFlowShowIndentGuides { get; set; }
        public bool CodeFlowShowAlbumCard { get; set; }
        public bool CodeFlowShowOriginalLyrics { get; set; }
        public double CodeFlowEditorWidthPercent { get; set; }
        public bool CodeFlowSearchOverlays { get; set; }
        public bool CodeFlowDiagnosticsWidgets { get; set; }
        public bool CodeFlowTerminalEvents { get; set; }
        public bool CodeFlowChorusIntelligence { get; set; }
        public string CodeFlowStoryFrequency { get; set; }
        public bool CodeFlowHighContrast { get; set; }
        public bool CodeFlowReducedGlow { get; set; }
        public bool CodeFlowDisableFlashing { get; set; }
        public string DualChoreographyMode { get; set; }
        public bool IntelligentDirectionEnabled { get; set; }

        public LyricTypographyOptions()
        {
            FontFamily = "Segoe UI";
            FontWeight = "SemiBold";
            BaseFontSize = 30.0;
            LineSpacing = 1.25;
            WordSpacing = 1.0;
            LetterSpacing = 0.0;
            ActiveWordScale = 1.12;
            SecondaryOpacity = 0.45;
            UseAlbumColors = true;
            HighlightColor = Color.FromRgb(244, 201, 122);
            SecondaryColor = Color.FromRgb(168, 163, 184);
            Alignment = "Center";
            ShadowStrength = 0.45;
            GlowStrength = 0.55;
            BackgroundDimming = 0.40;
            MotionIntensity = 1.0;
            TransitionSoftness = 0.65;
            CameraMovement = 0.75;
            ConstellationTheme = "AlbumConstellation";
            CinematicLayout = "Centered";
            DialogueLightTheme = false;
            DialogueAlternatingSides = true;
            ShowPlate = true;
            AudioReactivity = true;
            MotionSpeed = 1.0;
            DepthIntensity = 1.0;
            StarDensity = 1.0;
            StarBrightness = 1.0;
            ConnectionOpacity = 1.0;
            ConnectionThickness = 1.0;
            NodeGlow = 1.0;
            CameraTracking = true;
            MinimalShowNextLine = true;
            ShowStageMetadata = true;
            MessengerTypingAnticipation = true;
            MessengerLayout = "Auto";
            CodeFlowStoryEnabled = true;
            CodeFlowExperience = "AutomaticDirector";
            CodeFlowLanguage = "Automatic";
            CodeFlowTheme = "AlbumAdaptive";
            CodeFlowTypingStyle = "CharacterByCharacter";
            CodeFlowCursorStyle = "Block";
            CodeFlowCursorTheme = "RosePink";
            CodeFlowCursorSize = 1.0;
            CodeFlowCursorGlow = 0.75;
            CodeFlowAutoCloseBrackets = true;
            CodeFlowGhostText = true;
            CodeFlowAutocomplete = true;
            CodeFlowTypingIntensity = 0.80;
            CodeFlowCameraEnabled = true;
            CodeFlowCameraStrength = 0.70;
            CodeFlowZoomIntensity = 0.65;
            CodeFlowHorizontalTracking = true;
            CodeFlowVerticalTracking = true;
            CodeFlowFocusDepth = 0.65;
            CodeFlowShowTabs = true;
            CodeFlowShowBreadcrumbs = true;
            CodeFlowShowLineNumbers = true;
            CodeFlowShowIndentGuides = true;
            CodeFlowShowAlbumCard = true;
            CodeFlowShowOriginalLyrics = false;
            CodeFlowEditorWidthPercent = 0.76;
            CodeFlowSearchOverlays = true;
            CodeFlowDiagnosticsWidgets = true;
            CodeFlowTerminalEvents = true;
            CodeFlowChorusIntelligence = true;
            CodeFlowStoryFrequency = "Balanced";
            CodeFlowHighContrast = false;
            CodeFlowReducedGlow = false;
            CodeFlowDisableFlashing = false;
            DualChoreographyMode = "Relay";
            IntelligentDirectionEnabled = true;
        }

        public void CopyFrom(LightSettings s)
        {
            if (s == null) return;
            FontFamily = string.IsNullOrWhiteSpace(s.LyricFontFamily) ? "Segoe UI" : s.LyricFontFamily;
            FontWeight = LightSettings.NormalizeLyricFontWeight(s.LyricFontWeight);
            BaseFontSize = s.LyricSize;
            LineSpacing = s.LyricLineSpacing;
            WordSpacing = s.LyricWordSpacing;
            LetterSpacing = s.LyricLetterSpacing;
            ActiveWordScale = s.LyricActiveScale;
            SecondaryOpacity = s.LyricSecondaryOpacity;
            UseAlbumColors = s.LyricUseAlbumColors;
            Color cHi, cSec;
            HighlightColor = ColorScience.TryParseHex(s.LyricHighlightColor, out cHi) ? cHi : Color.FromRgb(244, 201, 122);
            SecondaryColor = ColorScience.TryParseHex(s.LyricSecondaryColor, out cSec) ? cSec : Color.FromRgb(168, 163, 184);
            Alignment = LightSettings.NormalizeLyricAlignment(s.LyricAlignment);
            ShadowStrength = s.LyricShadowStrength / 100.0;
            GlowStrength = s.LyricGlowStrength / 100.0;
            BackgroundDimming = s.LyricBackgroundDimming / 100.0;
            MotionIntensity = s.LyricsMotionIntensity / 100.0;
            TransitionSoftness = s.LyricTransitionSoftness / 100.0;
            CameraMovement = s.LyricCameraMovement / 100.0;
            ConstellationTheme = LightSettings.NormalizeConstellationTheme(s.ConstellationTheme);
            ConstellationDensity = LightSettings.NormalizeConstellationDensity(s.ConstellationDensity);
            ShowInstrumentalCountdown = s.ShowInstrumentalCountdown;
            CinematicLayout = LightSettings.NormalizeCinematicLayout(s.CinematicLayout);
            DialogueLightTheme = s.DialogueLightTheme;
            DialogueAlternatingSides = s.DialogueAlternatingSides;
            ShowPlate = s.DesktopLyricsShowPlate;
            AudioReactivity = s.LyricsAudioReactive;
            MotionSpeed = s.LyricMotionSpeed / 100.0;
            DepthIntensity = s.LyricDepthIntensity / 100.0;
            StarDensity = s.ConstellationStarDensity / 100.0;
            StarBrightness = s.ConstellationStarBrightness / 100.0;
            ConnectionOpacity = s.ConstellationConnectionOpacity / 100.0;
            ConnectionThickness = s.ConstellationConnectionThickness / 100.0;
            NodeGlow = s.ConstellationNodeGlow / 100.0;
            CameraTracking = s.ConstellationCameraTracking;
            MinimalShowNextLine = s.MinimalShowNextLine;
            ShowStageMetadata = s.ShowStageMetadata;
            MessengerTypingAnticipation = s.MessengerTypingAnticipation;
            MessengerLayout = LightSettings.NormalizeMessengerLayout(s.MessengerLayout);
            CodeFlowStoryEnabled = s.CodeFlowStoryEnabled;
            CodeFlowExperience = LightSettings.NormalizeCodeFlowExperience(s.CodeFlowExperience);
            CodeFlowLanguage = LightSettings.NormalizeCodeFlowLanguage(s.CodeFlowLanguage);
            CodeFlowTheme = LightSettings.NormalizeCodeFlowTheme(s.CodeFlowTheme);
            CodeFlowTypingStyle = LightSettings.NormalizeCodeFlowTypingStyle(s.CodeFlowTypingStyle);
            CodeFlowCursorStyle = LightSettings.NormalizeCodeFlowCursorStyle(s.CodeFlowCursorStyle);
            CodeFlowCursorTheme = LightSettings.NormalizeCodeFlowCursorTheme(s.CodeFlowCursorTheme);
            CodeFlowCursorSize = s.CodeFlowCursorSize;
            CodeFlowCursorGlow = s.CodeFlowCursorGlow / 100.0;
            CodeFlowAutoCloseBrackets = s.CodeFlowAutoCloseBrackets;
            CodeFlowGhostText = s.CodeFlowGhostText;
            CodeFlowAutocomplete = s.CodeFlowAutocomplete;
            CodeFlowTypingIntensity = s.CodeFlowTypingIntensity / 100.0;
            CodeFlowCameraEnabled = s.CodeFlowCameraEnabled;
            CodeFlowCameraStrength = s.CodeFlowCameraStrength / 100.0;
            CodeFlowZoomIntensity = s.CodeFlowZoomIntensity / 100.0;
            CodeFlowHorizontalTracking = s.CodeFlowHorizontalTracking;
            CodeFlowVerticalTracking = s.CodeFlowVerticalTracking;
            CodeFlowFocusDepth = s.CodeFlowFocusDepth / 100.0;
            CodeFlowShowTabs = s.CodeFlowShowTabs;
            CodeFlowShowBreadcrumbs = s.CodeFlowShowBreadcrumbs;
            CodeFlowShowLineNumbers = s.CodeFlowShowLineNumbers;
            CodeFlowShowIndentGuides = s.CodeFlowShowIndentGuides;
            CodeFlowShowAlbumCard = s.CodeFlowShowAlbumCard;
            CodeFlowShowOriginalLyrics = s.CodeFlowShowOriginalLyrics;
            CodeFlowEditorWidthPercent = s.CodeFlowEditorWidthPercent / 100.0;
            CodeFlowSearchOverlays = s.CodeFlowSearchOverlays;
            CodeFlowDiagnosticsWidgets = s.CodeFlowDiagnosticsWidgets;
            CodeFlowTerminalEvents = s.CodeFlowTerminalEvents;
            CodeFlowChorusIntelligence = s.CodeFlowChorusIntelligence;
            CodeFlowStoryFrequency = LightSettings.NormalizeCodeFlowStoryFrequency(s.CodeFlowStoryFrequency);
            CodeFlowHighContrast = s.CodeFlowHighContrast;
            CodeFlowReducedGlow = s.CodeFlowReducedGlow;
            CodeFlowDisableFlashing = s.CodeFlowDisableFlashing;
            DualChoreographyMode = LightSettings.NormalizeDualChoreographyMode(s.DualChoreographyMode);
            IntelligentDirectionEnabled = s.IntelligentDirectionEnabled;
        }
    }

    internal sealed class RenderedLyricDiagnostics
    {
        public LyricStyleId StyleId { get; set; }
        public bool HasVisualActiveHighlight { get; set; }
        public bool DrawOperationExecuted { get; set; }
        public int ActiveVisualWordIndex { get; set; }
        public int ActiveVisualWordInLineIndex { get; set; }
        public int ActiveVisualGlobalCueIndex { get; set; }
        public int ActiveVisualLineIndex { get; set; }
        public string ActiveVisualWordText { get; set; }
        public int HighlightedGlyphStart { get; set; }
        public int HighlightedGlyphLength { get; set; }
        public int SemanticWordIndex { get; set; }
        public int VisualFocusIndex { get; set; }
        public double CueStartTime { get; set; }
        public double CueEndTime { get; set; }
        public double HighlightProgress { get; set; }
        public double ActiveVisualScale { get; set; }
        public double ActiveVisualOpacity { get; set; }
        public Color ActiveVisualColor { get; set; }
        public System.Windows.Rect RenderedBounds { get; set; }
        public double ReleaseProgress { get; set; }

        public RenderedLyricDiagnostics()
        {
            Reset(LyricStyleId.AhenkSignature);
        }

        public void Reset(LyricStyleId styleId)
        {
            StyleId = styleId;
            HasVisualActiveHighlight = false;
            DrawOperationExecuted = false;
            ActiveVisualWordIndex = -1;
            ActiveVisualWordInLineIndex = -1;
            ActiveVisualGlobalCueIndex = -1;
            ActiveVisualLineIndex = -1;
            ActiveVisualWordText = "";
            HighlightedGlyphStart = -1;
            HighlightedGlyphLength = 0;
            SemanticWordIndex = -1;
            VisualFocusIndex = -1;
            CueStartTime = 0;
            CueEndTime = 0;
            HighlightProgress = 0;
            ActiveVisualScale = 1.0;
            ActiveVisualOpacity = 0;
            ActiveVisualColor = Colors.Transparent;
            RenderedBounds = System.Windows.Rect.Empty;
            ReleaseProgress = 0;
        }
    }

    internal sealed class LyricFrameContext
    {
        public List<Line> Lines { get; set; }
        public LyricTimingKind TimingKind { get; set; }
        public System.Windows.Point? SceneAnchor { get; set; }
        public bool IsPanorama { get; set; }
        public string PanoramaDirection { get; set; }
        public double MediaTime { get; set; }
        public double EffectiveLyricTime { get; set; }
        public int ActiveLineIndex { get; set; }
        internal bool HasStageAtmosphere { get; set; }
        public int ActiveWordIndex { get; set; }
        public string PreviousWord { get; set; }
        public string CurrentWord { get; set; }
        public string NextWord { get; set; }
        public double WordStart { get; set; }
        public double WordEnd { get; set; }
        public double WordProgress { get; set; }
        public double LineProgress { get; set; }
        public double TimeUntilNextWord { get; set; }
        public double TimeUntilNextLine { get; set; }
        public bool IsInstrumental { get; set; }
        public bool IsInVocalGap { get; set; }
        public string TimingSourceLabel { get; set; }
        public long FrameId { get; set; }
        public LyricMatchConfidence TimingConfidence { get; set; }
        public bool IsPlaying { get; set; }
        public bool IsSeeking { get; set; }
        public long SeekGeneration { get; set; }

        public double AudioLevel { get; set; }
        public double Bass { get; set; }
        public double Mid { get; set; }
        public double Treble { get; set; }
        public double Energy { get; set; }
        public double BeatPhase { get; set; }
        public double BeatStrength { get; set; }
        public double BpmConfidence { get; set; }
        public double EnergyTrend { get; set; }

        public Color PrimaryColor { get; set; }
        public Color SecondaryColor { get; set; }
        public Color AccentColor { get; set; }
        public bool ReducedMotion { get; set; }
        public double PixelsPerDip { get; set; }
        public bool IsDesktopOverlay { get; set; }
        public string TrackTransitionStyle { get; set; }
        public ImageSource CoverArt { get; set; }
        public string TrackTitle { get; set; }
        public string TrackArtist { get; set; }
        public long LyricsRevision { get; set; }
        public LyricTypographyOptions Typography { get; set; }
        public MusicDirectionFrame Direction { get; set; }
        public CrossDisplayChoreographyState Choreography { get; set; }
        public LyricLightCue OutLightCue;

        // Phase 4.5 Word Timing State & Dynamic Layout Verification Telemetry
        public LyricPlaybackPhase PlaybackPhase { get; set; }
        public int LastVisibleLineIndex { get; set; }
        public int LastVisibleWordIndex { get; set; }
        public double ReleaseProgress { get; set; }
        public bool CaptureLayoutDiagnostics { get; set; }
        public List<MeasuredLyricBlock> CapturedLayoutBlocks { get; private set; }
        public RenderedLyricDiagnostics Diagnostics { get; private set; }

        public LyricFrameContext()
        {
            Lines = new List<Line>();
            TimingKind = LyricTimingKind.None;
            ActiveLineIndex = -1;
            ActiveWordIndex = -1;
            LastVisibleLineIndex = -1;
            LastVisibleWordIndex = -1;
            PlaybackPhase = LyricPlaybackPhase.BeforeFirstCue;
            PreviousWord = "";
            CurrentWord = "";
            NextWord = "";
            IsInVocalGap = true;
            TimingSourceLabel = "None";
            TimeUntilNextWord = double.PositiveInfinity;
            TimeUntilNextLine = double.PositiveInfinity;
            TimingConfidence = LyricMatchConfidence.High;
            IsPlaying = true;
            PixelsPerDip = 1.0;
            Typography = new LyricTypographyOptions();
            Direction = MusicDirectionFrame.Neutral();
            Choreography = new CrossDisplayChoreographyState();
            Diagnostics = new RenderedLyricDiagnostics();
        }

        public void BeginFrameLayoutDiagnostics()
        {
            if (!CaptureLayoutDiagnostics) return;
            if (CapturedLayoutBlocks == null) CapturedLayoutBlocks = new List<MeasuredLyricBlock>(16);
            else CapturedLayoutBlocks.Clear();
        }

        public void RecordMeasuredBlock(MeasuredLyricBlock block)
        {
            if (!CaptureLayoutDiagnostics || block == null) return;
            if (CapturedLayoutBlocks == null) CapturedLayoutBlocks = new List<MeasuredLyricBlock>(16);
            CapturedLayoutBlocks.Add(block);
        }

        public void PopulateTimelineState(List<Line> lines, LyricTimingKind kind, double time)
        {
            Lines = lines ?? new List<Line>();
            TimingKind = kind;
            MediaTime = time;
            EffectiveLyricTime = time;
            IsInstrumental = kind == LyricTimingKind.Instrumental;
            IsInVocalGap = true;
            TimingSourceLabel = kind == LyricTimingKind.WordTimed ? "NativeWord" : (kind == LyricTimingKind.EstimatedWord ? "EstimatedWord" : kind.ToString());
            ActiveLineIndex = -1;
            ActiveWordIndex = -1;
            LastVisibleLineIndex = -1;
            LastVisibleWordIndex = -1;
            ReleaseProgress = 0;
            PlaybackPhase = IsInstrumental ? LyricPlaybackPhase.InstrumentalBreak : LyricPlaybackPhase.BeforeFirstCue;
            PreviousWord = "";
            CurrentWord = "";
            NextWord = "";
            WordStart = 0;
            WordEnd = 0;
            WordProgress = 0;
            LineProgress = 0;
            TimeUntilNextWord = double.PositiveInfinity;
            TimeUntilNextLine = double.PositiveInfinity;

            if (Lines.Count == 0) return;

            int lineIdx = LrcParser.IndexAt(Lines, time);
            if (lineIdx < 0)
            {
                double untilFirst = Lines[0].At - time;
                TimeUntilNextLine = Math.Max(0, untilFirst);
                PlaybackPhase = untilFirst <= 1.2 ? LyricPlaybackPhase.Entering : LyricPlaybackPhase.BeforeFirstCue;
                if (Lines[0].HasWordTiming && Lines[0].Words.Length > 0)
                {
                    NextWord = (Lines[0].Words[0].Text ?? "").Trim();
                    TimeUntilNextWord = Math.Max(0, Lines[0].Words[0].At - time);
                }
                else
                {
                    NextWord = (Lines[0].Text ?? "").Trim();
                    TimeUntilNextWord = TimeUntilNextLine;
                }
                return;
            }

            var line = Lines[lineIdx];
            if (lineIdx + 1 < Lines.Count)
                TimeUntilNextLine = Math.Max(0, Lines[lineIdx + 1].At - time);

            // Explicit silence marker line
            if (line.IsSilenceMarker || string.IsNullOrWhiteSpace(line.Text))
            {
                LastVisibleLineIndex = lineIdx - 1;
                double gap = double.IsPositiveInfinity(TimeUntilNextLine) ? 8.0 : TimeUntilNextLine + (time - line.At);
                PlaybackPhase = gap >= 6.0 ? LyricPlaybackPhase.InstrumentalBreak : LyricPlaybackPhase.InterLineSilence;
                if (PlaybackPhase == LyricPlaybackPhase.InstrumentalBreak) IsInstrumental = true;
                ReleaseProgress = LyricTimingPolicy.EvaluateReleaseProgress(time, line.At, 0.90);
                PopulateNextFromLine(lineIdx + 1, time);
                return;
            }

            // Line whose explicit end already elapsed [At, End) -> no longer semantically active
            if (line.HasExplicitEnd && !double.IsInfinity(line.End) && line.End > line.At && time >= line.End)
            {
                LastVisibleLineIndex = lineIdx;
                if (line.HasWordTiming && line.Words.Length > 0)
                {
                    LastVisibleWordIndex = line.Words.Length - 1;
                    PreviousWord = (line.Words[line.Words.Length - 1].Text ?? "").Trim();
                }
                else if (lineIdx > 0)
                {
                    PreviousWord = (line.Text ?? "").Trim();
                }
                ReleaseProgress = LyricTimingPolicy.EvaluateReleaseProgress(time, line.End, 0.90);
                if (lineIdx + 1 < Lines.Count)
                {
                    PopulateNextFromLine(lineIdx + 1, time);
                    PlaybackPhase = ReleaseProgress < 1.0
                        ? LyricPlaybackPhase.Releasing
                        : (TimeUntilNextLine >= 6.0 ? LyricPlaybackPhase.InstrumentalBreak : LyricPlaybackPhase.InterLineSilence);
                }
                else
                {
                    PlaybackPhase = ReleaseProgress < 1.0 ? LyricPlaybackPhase.Releasing : LyricPlaybackPhase.Completed;
                }
                return;
            }

            // Line is currently in [At, End) or normal holding window
            ActiveLineIndex = lineIdx;
            LastVisibleLineIndex = lineIdx;
            IsInVocalGap = false;
            double lineEnd = double.IsInfinity(line.End) ? (line.At + 4.5) : Math.Max(line.At + 0.05, line.End);
            LineProgress = Clamp((time - line.At) / Math.Max(0.05, lineEnd - line.At), 0, 1);

            if (line.HasWordTiming && line.Words.Length > 0)
            {
                int wIdx = -1;
                for (int w = line.Words.Length - 1; w >= 0; w--)
                {
                    if (line.Words[w].At <= time)
                    {
                        wIdx = w;
                        break;
                    }
                }

                if (wIdx >= 0)
                {
                    var cur = line.Words[wIdx];
                    bool wordExplicitEnd = cur.HasPlaybackEnd;
                    bool semActive = LyricTimingPolicy.IsCueSemanticallyActive(time, cur.At, cur.End, wordExplicitEnd);

                    LastVisibleWordIndex = wIdx;
                    if (semActive)
                    {
                        ActiveWordIndex = wIdx;
                        CurrentWord = (cur.Text ?? "").Trim();
                        WordStart = cur.At;
                        WordEnd = double.IsInfinity(cur.End) ? cur.At + 0.6 : cur.End;
                        WordProgress = Clamp((time - WordStart) / Math.Max(0.04, WordEnd - WordStart), 0, 1);
                        PlaybackPhase = (!wordExplicitEnd && (time - cur.At) > 2.0)
                            ? LyricPlaybackPhase.Holding
                            : LyricPlaybackPhase.Active;
                        if (wIdx > 0) PreviousWord = (line.Words[wIdx - 1].Text ?? "").Trim();
                    }
                    else
                    {
                        // Explicit end reached -> inter-word or trailing release/silence; strictly NOT active!
                        ActiveWordIndex = -1;
                        IsInVocalGap = true;
                        CurrentWord = "";
                        WordStart = 0;
                        WordEnd = 0;
                        WordProgress = 0;
                        PreviousWord = (cur.Text ?? "").Trim();
                        ReleaseProgress = LyricTimingPolicy.EvaluateReleaseProgress(time, cur.End, 0.55);
                        if (wIdx + 1 < line.Words.Length)
                            PlaybackPhase = ReleaseProgress < 1.0 ? LyricPlaybackPhase.Releasing : LyricPlaybackPhase.InterWordSilence;
                        else if (lineIdx + 1 < Lines.Count)
                            PlaybackPhase = ReleaseProgress < 1.0 ? LyricPlaybackPhase.Releasing : LyricPlaybackPhase.InterLineSilence;
                        else
                            PlaybackPhase = ReleaseProgress < 1.0 ? LyricPlaybackPhase.Releasing : LyricPlaybackPhase.Completed;
                    }

                    if (wIdx + 1 < line.Words.Length)
                    {
                        NextWord = (line.Words[wIdx + 1].Text ?? "").Trim();
                        TimeUntilNextWord = Math.Max(0, line.Words[wIdx + 1].At - time);
                    }
                    else
                    {
                        PopulateNextFromLine(lineIdx + 1, time);
                    }
                }
                else
                {
                    ActiveWordIndex = -1;
                    IsInVocalGap = true;
                    PlaybackPhase = LyricPlaybackPhase.Entering;
                    NextWord = (line.Words[0].Text ?? "").Trim();
                    TimeUntilNextWord = Math.Max(0, line.Words[0].At - time);
                }
            }
            else
            {
                CurrentWord = (line.Text ?? "").Trim();
                WordStart = line.At;
                WordEnd = lineEnd;
                WordProgress = LineProgress;
                PlaybackPhase = (!line.HasExplicitEnd && (time - line.At) > 2.5)
                    ? LyricPlaybackPhase.Holding
                    : LyricPlaybackPhase.Active;
                if (lineIdx > 0) PreviousWord = (Lines[lineIdx - 1].Text ?? "").Trim();
                if (lineIdx + 1 < Lines.Count)
                {
                    NextWord = (Lines[lineIdx + 1].Text ?? "").Trim();
                    TimeUntilNextWord = Math.Max(0, Lines[lineIdx + 1].At - time);
                }
            }
        }

        void PopulateNextFromLine(int nextLineIdx, double time)
        {
            while (nextLineIdx < Lines.Count && (Lines[nextLineIdx].IsSilenceMarker || string.IsNullOrWhiteSpace(Lines[nextLineIdx].Text)))
                nextLineIdx++;
            if (nextLineIdx >= Lines.Count) return;

            var nl = Lines[nextLineIdx];
            if (nl.HasWordTiming && nl.Words.Length > 0)
            {
                NextWord = (nl.Words[0].Text ?? "").Trim();
                TimeUntilNextWord = Math.Max(0, nl.Words[0].At - time);
            }
            else
            {
                NextWord = (nl.Text ?? "").Trim();
                TimeUntilNextWord = Math.Max(0, nl.At - time);
            }
        }

        public void PopulateAudioFeatures(AudioFrame frame, double scalarAudioLevel)
        {
            AudioLevel = scalarAudioLevel;
            if (frame == null)
            {
                Bass = Mid = Treble = scalarAudioLevel * 0.7;
                Energy = scalarAudioLevel;
                BeatPhase = 0;
                BeatStrength = scalarAudioLevel * 0.5;
                BpmConfidence = 0;
                EnergyTrend = 0;
                return;
            }
            Bass = frame.Bass;
            Mid = frame.Mid;
            Treble = frame.Treble;
            Energy = frame.Energy > 0 ? frame.Energy : scalarAudioLevel;
            BeatPhase = frame.BeatPhase;
            BeatStrength = frame.BeatStrength;
            BpmConfidence = frame.BpmConfidence;
            EnergyTrend = frame.EnergyTrend;
        }

        public static double SmoothStep(double x)
        {
            return LyricMotionMath.SmoothStep(x);
        }

        public static double Clamp(double value, double min, double max)
        {
            return LyricMotionMath.Clamp(value, min, max);
        }

        public static readonly LyricStyleId[] AllStyleIds = new[]
        {
            LyricStyleId.AhenkSignature,
            LyricStyleId.Constellation,
            LyricStyleId.Cinematic,
            LyricStyleId.FloatingWords,
            LyricStyleId.FocusLens,
            LyricStyleId.KineticTypography,
            LyricStyleId.LiquidLyrics,
            LyricStyleId.Orbit,
            LyricStyleId.Dialogue,
            LyricStyleId.Echo,
            LyricStyleId.AlbumCanvas,
            LyricStyleId.Minimal,
            LyricStyleId.VelvetFlow,
            LyricStyleId.PrismFocus,
            LyricStyleId.HorizonStories,
            LyricStyleId.Messenger,
            LyricStyleId.CodeFlow,
            LyricStyleId.KineticType,
            LyricStyleId.Editorial
        };

        public static LyricStyleId ParseStyle(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return LyricStyleId.AhenkSignature;
            if (string.Equals(name, "AhenkSignature", StringComparison.OrdinalIgnoreCase) || string.Equals(name, "AHENK Signature", StringComparison.OrdinalIgnoreCase))
                return LyricStyleId.AhenkSignature;
            if (string.Equals(name, "Constellation", StringComparison.OrdinalIgnoreCase) || string.Equals(name, "Constellation Pro", StringComparison.OrdinalIgnoreCase))
                return LyricStyleId.Constellation;
            if (string.Equals(name, "Cinematic", StringComparison.OrdinalIgnoreCase) || string.Equals(name, "Cinematic Karaoke", StringComparison.OrdinalIgnoreCase))
                return LyricStyleId.Cinematic;
            if (string.Equals(name, "FloatingWords", StringComparison.OrdinalIgnoreCase) || string.Equals(name, "Floating Words", StringComparison.OrdinalIgnoreCase))
                return LyricStyleId.FloatingWords;
            if (string.Equals(name, "FocusLens", StringComparison.OrdinalIgnoreCase) || string.Equals(name, "Focus Lens", StringComparison.OrdinalIgnoreCase))
                return LyricStyleId.FocusLens;
            if (string.Equals(name, "KineticTypography", StringComparison.OrdinalIgnoreCase) || string.Equals(name, "Kinetic Typography", StringComparison.OrdinalIgnoreCase))
                return LyricStyleId.KineticTypography;
            if (string.Equals(name, "LiquidLyrics", StringComparison.OrdinalIgnoreCase) || string.Equals(name, "Liquid Lyrics", StringComparison.OrdinalIgnoreCase))
                return LyricStyleId.LiquidLyrics;
            if (string.Equals(name, "Orbit", StringComparison.OrdinalIgnoreCase))
                return LyricStyleId.Orbit;
            if (string.Equals(name, "Dialogue", StringComparison.OrdinalIgnoreCase))
                return LyricStyleId.Dialogue;
            if (string.Equals(name, "Echo", StringComparison.OrdinalIgnoreCase))
                return LyricStyleId.Echo;
            if (string.Equals(name, "AlbumCanvas", StringComparison.OrdinalIgnoreCase) || string.Equals(name, "Album Canvas", StringComparison.OrdinalIgnoreCase))
                return LyricStyleId.AlbumCanvas;
            if (string.Equals(name, "Minimal", StringComparison.OrdinalIgnoreCase))
                return LyricStyleId.Minimal;
            if (string.Equals(name, "VelvetFlow", StringComparison.OrdinalIgnoreCase) || string.Equals(name, "Velvet Flow", StringComparison.OrdinalIgnoreCase))
                return LyricStyleId.VelvetFlow;
            if (string.Equals(name, "PrismFocus", StringComparison.OrdinalIgnoreCase) || string.Equals(name, "Prism Focus", StringComparison.OrdinalIgnoreCase))
                return LyricStyleId.PrismFocus;
            if (string.Equals(name, "HorizonStories", StringComparison.OrdinalIgnoreCase) || string.Equals(name, "Horizon Stories", StringComparison.OrdinalIgnoreCase))
                return LyricStyleId.HorizonStories;
            if (string.Equals(name, "Messenger", StringComparison.OrdinalIgnoreCase)) return LyricStyleId.Messenger;
            if (string.Equals(name, "CodeFlow", StringComparison.OrdinalIgnoreCase) || string.Equals(name, "Code Flow", StringComparison.OrdinalIgnoreCase)) return LyricStyleId.CodeFlow;
            if (string.Equals(name, "KineticType", StringComparison.OrdinalIgnoreCase) || string.Equals(name, "Kinetic Type", StringComparison.OrdinalIgnoreCase)) return LyricStyleId.KineticType;
            if (string.Equals(name, "Editorial", StringComparison.OrdinalIgnoreCase)) return LyricStyleId.Editorial;
            return LyricStyleId.AhenkSignature;
        }

        public static string StyleKey(LyricStyleId id)
        {
            return id.ToString();
        }

        public static string GetStyleDisplayName(LyricStyleId id)
        {
            switch (id)
            {
                case LyricStyleId.AhenkSignature: return "AHENK Signature";
                case LyricStyleId.Constellation: return "Constellation Pro";
                case LyricStyleId.Cinematic: return "Cinematic Karaoke";
                case LyricStyleId.FloatingWords: return "Floating Words";
                case LyricStyleId.FocusLens: return "Focus Lens";
                case LyricStyleId.KineticTypography: return "Kinetic Typography";
                case LyricStyleId.LiquidLyrics: return "Liquid Lyrics";
                case LyricStyleId.Orbit: return "Orbit";
                case LyricStyleId.Dialogue: return "Dialogue";
                case LyricStyleId.Echo: return "Echo";
                case LyricStyleId.AlbumCanvas: return "Album Canvas";
                case LyricStyleId.Minimal: return "Minimal";
                case LyricStyleId.VelvetFlow: return "Velvet Flow";
                case LyricStyleId.PrismFocus: return "Prism Focus";
                case LyricStyleId.HorizonStories: return "Horizon Stories";
                case LyricStyleId.Messenger: return "Messenger";
                case LyricStyleId.CodeFlow: return "Code Flow";
                case LyricStyleId.KineticType: return "Kinetic Type";
                case LyricStyleId.Editorial: return "Editorial";
                default: return "AHENK Signature";
            }
        }

        public static string GetStyleDescription(LyricStyleId id)
        {
            switch (id)
            {
                case LyricStyleId.AhenkSignature: return "Okunaklı merkez kelime odağı, zarif albüm vurgusu ve sade kamera akışı";
                case LyricStyleId.Constellation: return "Karanlıkta parlayan yıldız düğümleri, altın veya albüm renginde ince bağlantılar";
                case LyricStyleId.Cinematic: return "Satır içi akıcı karaoke dolgu, derinlikli komşu satırlar ve dengeli tipografi";
                case LyricStyleId.FloatingWords: return "Derinlik katmanlarından merkeze süzülen perspektifli kelimeler";
                case LyricStyleId.FocusLens: return "Merkezde büyüyen optik odak ve kademeli küçülen komşu kelimeler";
                case LyricStyleId.KineticTypography: return "Kelime gruplarını ritme göre hizalayan poster tipografisi";
                case LyricStyleId.LiquidLyrics: return "Çok duraklı akışkan renk dalgası ve hafif ışık izi";
                case LyricStyleId.Orbit: return "Sabit merkez kelime çevresinde eliptik yörüngede süzülen bağlam";
                case LyricStyleId.Dialogue: return "Yumuşak mesaj kartları içinde yükselen satırlar ve kelime vurgusu";
                case LyricStyleId.Echo: return "Aktif kelimenin arkasında ritimle sönümlenen derinlikli yankı katmanları";
                case LyricStyleId.AlbumCanvas: return "Kırpılmamış albüm kapağı ve uyumlu atmosfer eşliğinde dengeli söz akışı";
                case LyricStyleId.Minimal: return "Masaüstü ve uzun çalışma için sade, düşük maliyetli ve net sunum";
                case LyricStyleId.VelvetFlow: return "Yumuşak ipek şeridi üzerinde merkeze süzülen akışkan kelime sahnesi";
                case LyricStyleId.PrismFocus: return "Keskin tipografi arkasında kontrollü spektral prizma ışık ayrımı";
                case LyricStyleId.HorizonStories: return "Çoklu monitör ve ultra geniş ekranlarda çerçeve korumalı yatay hikâye zaman çizelgesi";
                case LyricStyleId.Messenger: return "Sözler mesaj balonlarıyla yukarı akar";
                case LyricStyleId.CodeFlow: return "Renkli kod satırları ve hareketli imleç";
                case LyricStyleId.KineticType: return "Vurguyla büyüyen kelimeler";
                case LyricStyleId.Editorial: return "Dergi sayfasında akan sözler";
                default: return "";
            }
        }
    }
}
