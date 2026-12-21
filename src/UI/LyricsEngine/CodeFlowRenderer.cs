using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using Ahenk.Domain;
using Ahenk.Services.Lyrics;
using Ahenk.UI.LyricsEngine.CodeFlow;

namespace Ahenk.UI.LyricsEngine
{
    // Code Flow Studio 3.0 (Phase 9.7.5):
    // Delegates the full IDE rendering pipeline to CodeFlowEditorRenderer while keeping
    // the classic 3-line fallback available when CodeFlowExperience == "ClassicCodeFlow".
    internal sealed class CodeFlowRenderer : ILyricStyleRenderer
    {
        public LyricStyleId StyleId { get { return LyricStyleId.CodeFlow; } }
        public string DisplayName { get { return "Code Flow Studio"; } }

        readonly CodeFlowEditorRenderer studioRenderer = new CodeFlowEditorRenderer();

        Color primary = Color.FromRgb(94, 234, 212);
        Color secondary = Color.FromRgb(148, 163, 184);
        Color accent = Colors.White;
        List<Line> cachedLines;
        LyricStoryDocument customStoryDoc;
        CodeFlowFrameTelemetry fallbackTelemetry;

        public CodeFlowFrameTelemetry LastTelemetry
        {
            get { return fallbackTelemetry ?? studioRenderer.LastFrameTelemetry; }
        }

        public LyricStoryDocument CustomStoryDocument
        {
            get { return customStoryDoc; }
            set
            {
                customStoryDoc = value;
                studioRenderer.CustomStory = value;
            }
        }

        public void SetLyrics(List<Line> lines, LyricTimingKind kind)
        {
            cachedLines = lines;
            studioRenderer.Invalidate();
        }

        public void SetPalette(Color p, Color s, Color a)
        {
            primary = p;
            secondary = s;
            accent = a;
        }

        public void InvalidateLayout()
        {
            studioRenderer.Invalidate();
        }

        public void Render(DrawingContext dc, double width, double height, LyricFrameContext ctx)
        {
            if (width < 8 || height < 8) return;
            var typo = ctx.Typography ?? new LyricTypographyOptions();

            if (typo.CodeFlowExperience == "ClassicCodeFlow")
            {
                RenderClassicFallback(dc, width, height, ctx);
                return;
            }

            fallbackTelemetry = null;
            if ((ctx.Lines == null || ctx.Lines.Count == 0) && cachedLines != null && cachedLines.Count > 0)
                ctx.Lines = cachedLines;

            studioRenderer.CustomStory = CustomStoryDocument;
            studioRenderer.Render(dc, width, height, ctx, primary, secondary, accent);
        }

        void RenderClassicFallback(DrawingContext dc, double width, double height, LyricFrameContext ctx)
        {
            var safe = LyricLayoutEngine.ComputeSafeArea(width, height, ctx.IsDesktopOverlay);
            var typo = ctx.Typography ?? new LyricTypographyOptions();
            var monoFace = LyricTypographyEngine.GetTypeface(new LyricTypographyOptions { FontFamily = "Consolas", FontWeight = typo.FontWeight });
            double dpi = ctx.PixelsPerDip > 0 ? ctx.PixelsPerDip : 1.0;

            Color cHi, cSec, ink;
            LyricCueBuilder.ResolveColors(ctx, out cHi, out cSec, out ink);

            var lines = (ctx.Lines != null && ctx.Lines.Count > 0) ? ctx.Lines : cachedLines;
            if (lines == null || lines.Count == 0 || ctx.PlaybackPhase == LyricPlaybackPhase.Completed) return;

            int activeLine = ctx.ActiveLineIndex;
            double time = ctx.EffectiveLyricTime;
            if (activeLine < 0)
            {
                int raw = LrcParser.IndexAt(lines, time);
                if (raw >= 0) activeLine = raw;
                else if (lines.Count > 0 && (lines[0].At - time) <= 1.2) activeLine = 0;
                else return;
            }

            double baseSize = LyricTypographyEngine.ComputeResponsiveBaseSize(width, height, typo, 0.82);
            double minRead = Math.Max(11.5, Math.Min(baseSize * 0.46, safe.Bounds.Height * 0.055));
            double colW = Math.Min(safe.MaxContentWidth, safe.Bounds.Width * 0.90);
            double gutterW = 42.0;
            double codeLeft = safe.Bounds.Left + (safe.Bounds.Width - colW) * 0.5 + gutterW;
            double codeW = Math.Max(120.0, colW - gutterW);
            double centerY = safe.Bounds.Top + safe.Bounds.Height * 0.50;

            var line = lines[activeLine];
            string activeText = (line.Text ?? "").Trim();
            if (string.IsNullOrEmpty(activeText)) return;

            var actBlk = LyricLayoutEngine.MeasureAndFitBlock(activeText, monoFace, baseSize, minRead,
                LyricTypographyEngine.GetFrozenBrush(ink, 0.95), codeW, safe.Bounds.Height * 0.40, TextAlignment.Left, dpi, safe, true);
            Point actOrigin = LyricLayoutEngine.ClampOriginInsideSafeArea(new Point(codeLeft, centerY - actBlk.MeasuredHeight * 0.5), actBlk.Formatted, TextAlignment.Left, safe);
            var actRect = new Rect(actOrigin.X, actOrigin.Y, actBlk.MeasuredWidth, actBlk.MeasuredHeight);
            dc.DrawText(actBlk.Formatted, actOrigin);

            LyricLayoutEngine.RecordBlock(ctx, activeText, actBlk.Formatted, actRect, actBlk.FontSize, minRead, 1.0, 100, true, false, safe);
            fallbackTelemetry = new CodeFlowFrameTelemetry
            {
                ActiveExperience = "ClassicCodeFlow",
                EffectiveFontSizeDip = actBlk.FontSize,
                CameraMode = CodeFlowCameraMode.Wide,
                CameraZoom = 1.0,
                CameraOffsetX = 0,
                CameraOffsetY = 0,
                VisibleLineCount = 1,
                CodeViewportRect = safe.Bounds,
                ActiveLineScreenRect = actRect,
                CursorScreenPoint = new Point(actRect.Right, actRect.Top),
                ActiveWidgetKind = CodeFlowWidgetKind.None,
                ActiveWidgetScreenRect = Rect.Empty,
                AlbumCardScreenRect = Rect.Empty
            };
            ctx.Diagnostics.HasVisualActiveHighlight = true;
            ctx.Diagnostics.DrawOperationExecuted = true;
            ctx.Diagnostics.ActiveVisualLineIndex = activeLine;
            ctx.Diagnostics.RenderedBounds = actRect;
        }
    }
}
