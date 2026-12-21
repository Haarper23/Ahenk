using System;
using System.Collections.Generic;
using System.Globalization;
using Ahenk.Domain;

namespace Ahenk.UI.LyricsEngine.CodeFlow
{
    internal enum CodeFlowTokenType
    {
        Keyword,
        Identifier,
        Object,
        Method,
        Function,
        Parameter,
        Property,
        Operator,
        Number,
        String,
        Comment,
        Bracket,
        Punctuation,
        Whitespace,
        Indent,
        NewLine,
        GhostText,
        Cursor,
        Diagnostic,
        WidgetAnchor
    }

    internal enum CodeFlowCameraMode
    {
        Wide,
        Establishing,
        TypingFollow,
        WordFocus,
        LineTransition,
        PhraseFocus,
        ChorusImpact,
        WidgetFocus,
        InstrumentalDrift,
        StoryReveal,
        TrackExit
    }

    internal sealed class CodeFlowExperienceProfile
    {
        public string ExperienceName { get; set; }
        public double MinFontDip1080 { get; set; }
        public double MaxFontDip1080 { get; set; }
        public double NominalFontDip1080 { get; set; }
        public double HeroFontDip1080 { get; set; }
        public int TargetVisibleLines { get; set; }
        public int MaxHistoryLines { get; set; }
        public int FutureSlots { get; set; }
        public double EditorWidthFraction { get; set; }
        public bool FramelessStage { get; set; }
        public double ChromeOpacity { get; set; }
        public bool ShowTabs { get; set; }
        public bool ShowBreadcrumb { get; set; }
        public bool ShowLineNumbers { get; set; }
        public bool ShowIndentGuides { get; set; }
        public bool ShowStatusBar { get; set; }
        public double BaseZoomMin { get; set; }
        public double BaseZoomMax { get; set; }
        public double ChorusZoomMax { get; set; }
        public double HeroZoomMax { get; set; }
        public double CameraFollowStrength { get; set; }
        public double DepthFalloffStrength { get; set; }
        public double CursorGlowMultiplier { get; set; }
        public double StoryCooldownMultiplier { get; set; }
        public bool AllowFloatingPopups { get; set; }
        public bool FocusCameraOnWidgets { get; set; }
        public double ActiveLineOpticalY { get; set; }
        public bool AllowAlbumCard { get; set; }

        public CodeFlowExperienceProfile()
        {
            ExperienceName = "AutomaticDirector";
            MinFontDip1080 = 30.0;
            NominalFontDip1080 = 38.0;
            MaxFontDip1080 = 46.0;
            HeroFontDip1080 = 54.0;
            TargetVisibleLines = 8;
            MaxHistoryLines = 5;
            FutureSlots = 1;
            EditorWidthFraction = 0.90;
            FramelessStage = false;
            ChromeOpacity = 0.62;
            ShowTabs = true;
            ShowBreadcrumb = true;
            ShowLineNumbers = true;
            ShowIndentGuides = true;
            ShowStatusBar = false;
            BaseZoomMin = 1.08;
            BaseZoomMax = 1.18;
            ChorusZoomMax = 1.45;
            HeroZoomMax = 1.62;
            CameraFollowStrength = 0.78;
            DepthFalloffStrength = 0.72;
            CursorGlowMultiplier = 1.0;
            StoryCooldownMultiplier = 1.0;
            AllowFloatingPopups = true;
            FocusCameraOnWidgets = true;
            ActiveLineOpticalY = 0.48;
            AllowAlbumCard = true;
        }

        public static CodeFlowExperienceProfile Resolve(string experience)
        {
            if (string.Equals(experience, "CinematicIDE", StringComparison.OrdinalIgnoreCase))
            {
                return new CodeFlowExperienceProfile
                {
                    ExperienceName = "CinematicIDE",
                    MinFontDip1080 = 38.0,
                    NominalFontDip1080 = 48.0,
                    MaxFontDip1080 = 60.0,
                    HeroFontDip1080 = 70.0,
                    TargetVisibleLines = 5,
                    MaxHistoryLines = 3,
                    FutureSlots = 0,
                    EditorWidthFraction = 0.96,
                    FramelessStage = true,
                    ChromeOpacity = 0.44,
                    ShowTabs = true,
                    ShowBreadcrumb = false,
                    ShowLineNumbers = true,
                    ShowIndentGuides = false,
                    ShowStatusBar = false,
                    BaseZoomMin = 1.22,
                    BaseZoomMax = 1.36,
                    ChorusZoomMax = 1.56,
                    HeroZoomMax = 1.70,
                    CameraFollowStrength = 1.00,
                    DepthFalloffStrength = 0.95,
                    CursorGlowMultiplier = 1.28,
                    StoryCooldownMultiplier = 2.2,
                    AllowFloatingPopups = false,
                    FocusCameraOnWidgets = false,
                    ActiveLineOpticalY = 0.47,
                    AllowAlbumCard = true
                };
            }
            if (string.Equals(experience, "StoryMode", StringComparison.OrdinalIgnoreCase))
            {
                return new CodeFlowExperienceProfile
                {
                    ExperienceName = "StoryMode",
                    MinFontDip1080 = 28.0,
                    NominalFontDip1080 = 34.0,
                    MaxFontDip1080 = 42.0,
                    HeroFontDip1080 = 46.0,
                    TargetVisibleLines = 7,
                    MaxHistoryLines = 4,
                    FutureSlots = 0,
                    EditorWidthFraction = 0.90,
                    FramelessStage = false,
                    ChromeOpacity = 0.88,
                    ShowTabs = true,
                    ShowBreadcrumb = true,
                    ShowLineNumbers = true,
                    ShowIndentGuides = true,
                    ShowStatusBar = true,
                    BaseZoomMin = 1.06,
                    BaseZoomMax = 1.15,
                    ChorusZoomMax = 1.28,
                    HeroZoomMax = 1.34,
                    CameraFollowStrength = 0.68,
                    DepthFalloffStrength = 0.62,
                    CursorGlowMultiplier = 0.96,
                    StoryCooldownMultiplier = 0.68,
                    AllowFloatingPopups = true,
                    FocusCameraOnWidgets = true,
                    ActiveLineOpticalY = 0.36,
                    AllowAlbumCard = true
                };
            }
            if (string.Equals(experience, "ClassicIDE", StringComparison.OrdinalIgnoreCase))
            {
                return new CodeFlowExperienceProfile
                {
                    ExperienceName = "ClassicIDE",
                    MinFontDip1080 = 22.0,
                    NominalFontDip1080 = 26.0,
                    MaxFontDip1080 = 32.0,
                    HeroFontDip1080 = 32.0,
                    TargetVisibleLines = 15,
                    MaxHistoryLines = 11,
                    FutureSlots = 1,
                    EditorWidthFraction = 0.88,
                    FramelessStage = false,
                    ChromeOpacity = 1.0,
                    ShowTabs = true,
                    ShowBreadcrumb = true,
                    ShowLineNumbers = true,
                    ShowIndentGuides = true,
                    ShowStatusBar = true,
                    BaseZoomMin = 1.00,
                    BaseZoomMax = 1.00,
                    ChorusZoomMax = 1.02,
                    HeroZoomMax = 1.02,
                    CameraFollowStrength = 0.0,
                    DepthFalloffStrength = 0.25,
                    CursorGlowMultiplier = 0.65,
                    StoryCooldownMultiplier = 1.4,
                    AllowFloatingPopups = true,
                    FocusCameraOnWidgets = false,
                    ActiveLineOpticalY = 0.56,
                    AllowAlbumCard = true
                };
            }
            if (string.Equals(experience, "MinimalCode", StringComparison.OrdinalIgnoreCase))
            {
                return new CodeFlowExperienceProfile
                {
                    ExperienceName = "MinimalCode",
                    MinFontDip1080 = 34.0,
                    NominalFontDip1080 = 40.0,
                    MaxFontDip1080 = 48.0,
                    HeroFontDip1080 = 54.0,
                    TargetVisibleLines = 6,
                    MaxHistoryLines = 4,
                    FutureSlots = 0,
                    EditorWidthFraction = 0.92,
                    FramelessStage = true,
                    ChromeOpacity = 0.0,
                    ShowTabs = false,
                    ShowBreadcrumb = false,
                    ShowLineNumbers = false,
                    ShowIndentGuides = false,
                    ShowStatusBar = false,
                    BaseZoomMin = 1.00,
                    BaseZoomMax = 1.00,
                    ChorusZoomMax = 1.00,
                    HeroZoomMax = 1.00,
                    CameraFollowStrength = 0.0,
                    DepthFalloffStrength = 0.55,
                    CursorGlowMultiplier = 0.45,
                    StoryCooldownMultiplier = 999.0,
                    AllowFloatingPopups = false,
                    FocusCameraOnWidgets = false,
                    ActiveLineOpticalY = 0.50,
                    AllowAlbumCard = false
                };
            }
            if (string.Equals(experience, "ClassicCodeFlow", StringComparison.OrdinalIgnoreCase))
            {
                return new CodeFlowExperienceProfile
                {
                    ExperienceName = "ClassicCodeFlow",
                    MinFontDip1080 = 24.0,
                    NominalFontDip1080 = 32.0,
                    MaxFontDip1080 = 44.0,
                    HeroFontDip1080 = 44.0,
                    TargetVisibleLines = 3,
                    MaxHistoryLines = 1,
                    FutureSlots = 0,
                    EditorWidthFraction = 0.90,
                    FramelessStage = true,
                    ChromeOpacity = 0.0,
                    ShowTabs = false,
                    ShowBreadcrumb = false,
                    ShowLineNumbers = false,
                    ShowIndentGuides = false,
                    ShowStatusBar = false,
                    BaseZoomMin = 1.00,
                    BaseZoomMax = 1.00,
                    ChorusZoomMax = 1.00,
                    HeroZoomMax = 1.00,
                    CameraFollowStrength = 0.0,
                    DepthFalloffStrength = 0.40,
                    CursorGlowMultiplier = 0.35,
                    StoryCooldownMultiplier = 999.0,
                    AllowFloatingPopups = false,
                    FocusCameraOnWidgets = false,
                    ActiveLineOpticalY = 0.50,
                    AllowAlbumCard = false
                };
            }
            return new CodeFlowExperienceProfile();
        }
    }

    internal sealed class CodeFlowFrameTelemetry
    {
        public string ActiveExperience { get; set; }
        public double EffectiveFontSizeDip { get; set; }
        public CodeFlowCameraMode CameraMode { get; set; }
        public double CameraZoom { get; set; }
        public double CameraOffsetX { get; set; }
        public double CameraOffsetY { get; set; }
        public int VisibleLineCount { get; set; }
        public System.Windows.Rect CodeViewportRect { get; set; }
        public System.Windows.Rect ActiveLineScreenRect { get; set; }
        public System.Windows.Point CursorScreenPoint { get; set; }
        public CodeFlowWidgetKind ActiveWidgetKind { get; set; }
        public System.Windows.Rect ActiveWidgetScreenRect { get; set; }
        public System.Windows.Rect AlbumCardScreenRect { get; set; }
        public int ActiveLoopIteration { get; set; }
        public int ActiveLoopTotal { get; set; }
        public bool TabsVisible { get; set; }
        public bool BreadcrumbVisible { get; set; }
        public bool StatusBarVisible { get; set; }
        public bool LineNumbersVisible { get; set; }
        public bool FramingWasClamped { get; set; }
        public double CursorFlashAlpha { get; set; }
        public string LastRevealedGraphemeText { get; set; }

        public CodeFlowFrameTelemetry()
        {
            ActiveExperience = "AutomaticDirector";
            CameraMode = CodeFlowCameraMode.Wide;
            CameraZoom = 1.0;
            CodeViewportRect = System.Windows.Rect.Empty;
            ActiveLineScreenRect = System.Windows.Rect.Empty;
            ActiveWidgetScreenRect = System.Windows.Rect.Empty;
            AlbumCardScreenRect = System.Windows.Rect.Empty;
            LastRevealedGraphemeText = "";
        }
    }

    internal enum CodeFlowWidgetKind
    {
        None,
        SearchPanel,
        Autocomplete,
        InlineDiagnostic,
        FindAndReplace,
        MemoryInspector,
        TerminalOutput,
        BreakpointPulse
    }

    internal sealed class CodeFlowWordSubSpan
    {
        public int OriginalWordIndex { get; set; }
        public int CharStartInToken { get; set; }
        public int CharLengthInToken { get; set; }
        public double RevealStartTime { get; set; }
        public double RevealEndTime { get; set; }
    }

    internal sealed class CodeFlowToken
    {
        public int TokenId { get; set; }
        public CodeFlowTokenType TokenType { get; set; }
        public string DisplayText { get; set; }
        public string OriginalText { get; set; }
        public int OriginalWordIndex { get; set; }
        public int SourceLineIndex { get; set; }
        public int[] SourceWordIndices { get; set; }
        public List<CodeFlowWordSubSpan> WordSubSpans { get; set; }
        public double StartTime { get; set; }
        public double EndTime { get; set; }
        public double RevealStartTime { get; set; }
        public double RevealEndTime { get; set; }
        public string SyntaxRole { get; set; }
        public int IndentLevel { get; set; }
        public bool IsStructural { get; set; }
        public bool IsDecorative { get; set; }
        public bool IsEstimated { get; set; }
        public bool IsVisible { get; set; }
        public bool IsCompleted { get; set; }
        public double AccentIntensity { get; set; }
        public int StartColInLine { get; set; }
        public int[] GraphemeStarts { get; set; }
        public int GraphemeCount { get { return GraphemeStarts != null ? GraphemeStarts.Length : 0; } }

        public CodeFlowToken()
        {
            DisplayText = "";
            OriginalText = "";
            OriginalWordIndex = -1;
            SourceLineIndex = -1;
            SourceWordIndices = new int[0];
            WordSubSpans = new List<CodeFlowWordSubSpan>();
            SyntaxRole = "";
            AccentIntensity = 1.0;
        }

        public void BuildGraphemes()
        {
            if (string.IsNullOrEmpty(DisplayText))
            {
                GraphemeStarts = new int[0];
                return;
            }
            GraphemeStarts = StringInfo.ParseCombiningCharacters(DisplayText);
        }

        public int VisibleCharLengthForGraphemes(int count)
        {
            if (count <= 0 || string.IsNullOrEmpty(DisplayText)) return 0;
            if (GraphemeStarts == null) BuildGraphemes();
            if (count >= GraphemeStarts.Length) return DisplayText.Length;
            return GraphemeStarts[count];
        }
    }

    internal sealed class CodeFlowLine
    {
        public int LineNumber { get; set; }
        public int SourceLineIndex { get; set; }
        public int IndentLevel { get; set; }
        public List<CodeFlowToken> Tokens { get; set; }
        public string FullText { get; set; }
        public string OriginalLyricText { get; set; }
        public double StartTime { get; set; }
        public double EndTime { get; set; }
        public double RevealStartTime { get; set; }
        public double RevealEndTime { get; set; }
        public bool IsChorusHeader { get; set; }
        public bool IsChorusCall { get; set; }
        public bool IsLoopHeader { get; set; }
        public bool IsDecorative { get; set; }
        public bool HasBreakpoint { get; set; }
        public int BlockDepth { get; set; }
        public string SemanticKind { get; set; }
        public int RepeatCount { get; set; }
        public int[] GraphemeStarts { get; set; }
        public int GraphemeCount { get { return GraphemeStarts != null ? GraphemeStarts.Length : 0; } }

        public CodeFlowLine()
        {
            Tokens = new List<CodeFlowToken>();
            FullText = "";
            OriginalLyricText = "";
            SourceLineIndex = -1;
            SemanticKind = "MethodCall";
        }

        public void FinalizeLine()
        {
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < Tokens.Count; i++)
            {
                var t = Tokens[i];
                t.StartColInLine = sb.Length;
                if (t.GraphemeStarts == null) t.BuildGraphemes();
                sb.Append(t.DisplayText ?? "");
            }
            FullText = sb.ToString();
            GraphemeStarts = string.IsNullOrEmpty(FullText) ? new int[0] : StringInfo.ParseCombiningCharacters(FullText);
        }
    }

    internal sealed class CodeFlowStoryEvent
    {
        public int EventId { get; set; }
        public CodeFlowWidgetKind Kind { get; set; }
        public double StartTime { get; set; }
        public double EndTime { get; set; }
        public int TargetLineNumber { get; set; }
        public int SourceLineIndex { get; set; }
        public string Title { get; set; }
        public string QueryText { get; set; }
        public string ResultText { get; set; }
        public string[] Suggestions { get; set; }
        public string ReplaceFrom { get; set; }
        public string ReplaceTo { get; set; }
        public string DiagnosticMessage { get; set; }
        public bool IsWarning { get; set; }
        public double OpenDelaySec { get; set; }
        public int MatchCount { get; set; }
        public string SourceLabel { get; set; }
        public string StatusLabel { get; set; }
        public int AnchorColInLine { get; set; }
        public int SelectionStartCol { get; set; }
        public int SelectionLength { get; set; }
        public string MatchedPrefix { get; set; }

        public CodeFlowStoryEvent()
        {
            Title = "";
            QueryText = "";
            ResultText = "";
            Suggestions = new string[0];
            ReplaceFrom = "";
            ReplaceTo = "";
            DiagnosticMessage = "";
            MatchCount = 1;
            SourceLabel = "Current track";
            StatusLabel = "FOUND";
            MatchedPrefix = "";
        }
    }

    internal sealed class CodeFlowChorusRange
    {
        public int FirstSourceLine { get; set; }
        public int LastSourceLine { get; set; }
        public bool IsDefinition { get; set; }
        public int ChorusIndex { get; set; }
    }

    internal sealed class CodeFlowDocument
    {
        public string DocumentKey { get; set; }
        public string FileName { get; set; }
        public string CompanionTabName { get; set; }
        public string Breadcrumb { get; set; }
        public string CodeLanguage { get; set; }
        public string DetectedHumanLanguage { get; set; }
        public bool IsRtlDetected { get; set; }
        public LyricTimingKind TimingKind { get; set; }
        public List<CodeFlowLine> Lines { get; set; }
        public List<CodeFlowStoryEvent> StoryEvents { get; set; }
        public List<CodeFlowChorusRange> ChorusRanges { get; set; }
        public int TotalSourceWords { get; set; }
        public int MappedSourceWords { get; set; }
        public int Seed { get; set; }
        public double DurationHint { get; set; }

        public CodeFlowDocument()
        {
            DocumentKey = "";
            FileName = "track.flow.ts";
            CompanionTabName = "lyrics.flow";
            Breadcrumb = "music › ahenk › play()";
            CodeLanguage = "TypeScript";
            DetectedHumanLanguage = "Auto";
            Lines = new List<CodeFlowLine>();
            StoryEvents = new List<CodeFlowStoryEvent>();
            ChorusRanges = new List<CodeFlowChorusRange>();
        }
    }

    internal sealed class CodeFlowCompileOptions
    {
        public string TrackTitle { get; set; }
        public string TrackArtist { get; set; }
        public LyricTimingKind TimingKind { get; set; }
        public string CodeLanguage { get; set; }
        public string Experience { get; set; }
        public bool ChorusIntelligence { get; set; }
        public bool StoryEnabled { get; set; }
        public string StoryFrequency { get; set; }
        public LyricStoryDocument CustomStory { get; set; }
        public long LyricsRevision { get; set; }

        public CodeFlowCompileOptions()
        {
            TrackTitle = "";
            TrackArtist = "";
            CodeLanguage = "Automatic";
            Experience = "AutomaticDirector";
            ChorusIntelligence = true;
            StoryEnabled = true;
            StoryFrequency = "Balanced";
        }
    }

    internal sealed class CodeFlowLineCompilationResult
    {
        public List<CodeFlowLine> Lines { get; set; }
        public int MappedWordCount { get; set; }
        public string DetectedHumanLanguage { get; set; }
        public bool IsRtl { get; set; }

        public CodeFlowLineCompilationResult()
        {
            Lines = new List<CodeFlowLine>();
            DetectedHumanLanguage = "en";
        }
    }

    // Future-ready abstraction allowing optional local semantic models while keeping
    // the deterministic offline rule-based compiler as the zero-dependency default.
    internal interface ICodeFlowSemanticProvider
    {
        string ProviderName { get; }
        bool IsLocalModel { get; }
        CodeFlowLineCompilationResult CompileLines(
            IList<Line> sourceLines,
            CodeFlowCompileOptions options,
            int seed,
            ref int nextLineNumber,
            ref int nextTokenId);
    }
}
