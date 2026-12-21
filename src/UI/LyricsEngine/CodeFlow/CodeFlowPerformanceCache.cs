using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace Ahenk.UI.LyricsEngine.CodeFlow
{
    internal sealed class CodeFlowFormattedEntry
    {
        public FormattedText Formatted { get; set; }
        public double MeasuredWidth { get; set; }
        public double MeasuredHeight { get; set; }
    }

    // Bounded LRU cache for syntax-colored FormattedText lines & glyph prefix widths.
    // Eliminates per-frame FormattedText rebuilds for untouched lines across 60+ FPS rendering.
    internal sealed class CodeFlowPerformanceCache
    {
        struct LineKey : IEquatable<LineKey>
        {
            public string DocumentKey;
            public int LineNumber;
            public int VisibleChars;
            public int ThemeSig;
            public int FontSizeQ;
            public int DimmedQ;
            public int MaxWidthQ;
            public int DpiQ;

            public bool Equals(LineKey o)
            {
                return LineNumber == o.LineNumber
                    && VisibleChars == o.VisibleChars
                    && ThemeSig == o.ThemeSig
                    && FontSizeQ == o.FontSizeQ
                    && DimmedQ == o.DimmedQ
                    && MaxWidthQ == o.MaxWidthQ
                    && DpiQ == o.DpiQ
                    && string.Equals(DocumentKey, o.DocumentKey, StringComparison.Ordinal);
            }

            public override bool Equals(object obj)
            {
                return obj is LineKey && Equals((LineKey)obj);
            }

            public override int GetHashCode()
            {
                unchecked
                {
                    int h = DocumentKey != null ? DocumentKey.GetHashCode() : 0;
                    h = (h * 397) ^ LineNumber;
                    h = (h * 397) ^ VisibleChars;
                    h = (h * 397) ^ ThemeSig;
                    h = (h * 397) ^ FontSizeQ;
                    h = (h * 397) ^ DimmedQ;
                    h = (h * 397) ^ MaxWidthQ;
                    h = (h * 397) ^ DpiQ;
                    return h;
                }
            }
        }

        readonly int capacity;
        readonly Dictionary<LineKey, LinkedListNode<KeyValuePair<LineKey, CodeFlowFormattedEntry>>> lineMap;
        readonly LinkedList<KeyValuePair<LineKey, CodeFlowFormattedEntry>> lruList;
        readonly Dictionary<string, Typeface> monoTypefaces = new Dictionary<string, Typeface>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<ulong, FormattedText> smallTextCache = new Dictionary<ulong, FormattedText>();

        public long CacheHits { get; private set; }
        public long CacheMisses { get; private set; }

        public CodeFlowPerformanceCache(int maxEntries = 256)
        {
            capacity = Math.Max(32, maxEntries);
            lineMap = new Dictionary<LineKey, LinkedListNode<KeyValuePair<LineKey, CodeFlowFormattedEntry>>>();
            lruList = new LinkedList<KeyValuePair<LineKey, CodeFlowFormattedEntry>>();
        }

        public void Clear()
        {
            lineMap.Clear();
            lruList.Clear();
            smallTextCache.Clear();
        }

        public FormattedText GetCachedLabel(string text, double size, Typeface tf, Color col, double alpha, double maxW, double dpi)
        {
            if (string.IsNullOrEmpty(text)) return null;
            byte a = (byte)Math.Max(0, Math.Min(255, (int)Math.Round(col.A * Math.Max(0.0, Math.Min(1.0, alpha)))));
            uint cKey = ((uint)a << 24) | ((uint)col.R << 16) | ((uint)col.G << 8) | col.B;
            uint dpiQ = (uint)Math.Max(50, Math.Round(dpi * 100.0));
            ulong key = ((ulong)cKey << 32) ^ (uint)text.GetHashCode() ^ ((uint)Math.Round(size * 4.0) << 16) ^ ((uint)Math.Round(maxW) << 4) ^ (dpiQ * 2654435761u);
            FormattedText ft;
            if (smallTextCache.TryGetValue(key, out ft)) return ft;
            if (smallTextCache.Count > 384) smallTextCache.Clear();
            ft = new FormattedText(
                text,
                CultureInfo.CurrentUICulture,
                FlowDirection.LeftToRight,
                tf,
                size,
                CodeFlowThemes.GetBrush(col, alpha),
                null,
                TextFormattingMode.Display,
                dpi);
            ft.MaxTextWidth = Math.Max(20, maxW);
            ft.Trimming = TextTrimming.CharacterEllipsis;
            ft.MaxLineCount = 1;
            smallTextCache[key] = ft;
            return ft;
        }

        public Typeface GetMonospaceTypeface(string weightName)
        {
            string wKey = string.IsNullOrEmpty(weightName) ? "Medium" : weightName;
            Typeface tf;
            if (monoTypefaces.TryGetValue(wKey, out tf)) return tf;

            FontWeight fw = FontWeights.Medium;
            if (string.Equals(wKey, "Normal", StringComparison.OrdinalIgnoreCase)) fw = FontWeights.Normal;
            else if (string.Equals(wKey, "SemiBold", StringComparison.OrdinalIgnoreCase)) fw = FontWeights.SemiBold;
            else if (string.Equals(wKey, "Bold", StringComparison.OrdinalIgnoreCase)) fw = FontWeights.Bold;

            tf = new Typeface(
                new FontFamily("Cascadia Code, Cascadia Mono, Consolas, Courier New"),
                FontStyles.Normal,
                fw,
                FontStretches.Normal);
            monoTypefaces[wKey] = tf;
            return tf;
        }

        public CodeFlowFormattedEntry GetOrBuildLine(
            string documentKey,
            CodeFlowLine line,
            int visibleChars,
            double fontSize,
            double maxWidth,
            double lineHeight,
            double opacityScale,
            CodeFlowThemePalette theme,
            Typeface typeface,
            double pixelsPerDip)
        {
            int clampedChars = Math.Max(0, Math.Min(line.FullText.Length, visibleChars));
            var key = new LineKey
            {
                DocumentKey = documentKey ?? "",
                LineNumber = line.LineNumber,
                VisibleChars = clampedChars,
                ThemeSig = theme.Signature,
                FontSizeQ = (int)Math.Round(fontSize * 4.0),
                DimmedQ = (int)Math.Round(opacityScale * 25.0),
                MaxWidthQ = (int)Math.Round(Math.Max(0, maxWidth) * 0.5),
                DpiQ = (int)Math.Round(pixelsPerDip * 100.0)
            };

            LinkedListNode<KeyValuePair<LineKey, CodeFlowFormattedEntry>> node;
            if (lineMap.TryGetValue(key, out node))
            {
                CacheHits++;
                lruList.Remove(node);
                lruList.AddFirst(node);
                return node.Value.Value;
            }

            CacheMisses++;
            string visibleText = clampedChars >= line.FullText.Length
                ? line.FullText
                : line.FullText.Substring(0, clampedChars);

            var ft = new FormattedText(
                visibleText,
                CultureInfo.CurrentUICulture,
                FlowDirection.LeftToRight,
                typeface,
                fontSize,
                CodeFlowThemes.GetBrush(theme.PrimaryText, opacityScale),
                null,
                TextFormattingMode.Display,
                pixelsPerDip);
            if (maxWidth > 20)
            {
                ft.MaxTextWidth = maxWidth;
                ft.Trimming = TextTrimming.None;
            }
            ft.LineHeight = lineHeight;

            if (clampedChars > 0)
            {
                for (int i = 0; i < line.Tokens.Count; i++)
                {
                    var tok = line.Tokens[i];
                    if (tok.StartColInLine >= clampedChars) break;
                    int tokLen = tok.DisplayText != null ? tok.DisplayText.Length : 0;
                    if (tokLen <= 0) continue;
                    int avail = Math.Min(tokLen, clampedChars - tok.StartColInLine);
                    if (avail <= 0) continue;
                    Color tokCol = theme.ColorForToken(tok.TokenType);
                    double tokAlpha = tok.TokenType == CodeFlowTokenType.Comment ? Math.Min(1.0, opacityScale * 0.92) : opacityScale;
                    ft.SetForegroundBrush(CodeFlowThemes.GetBrush(tokCol, tokAlpha), tok.StartColInLine, avail);
                }
            }

            var entry = new CodeFlowFormattedEntry
            {
                Formatted = ft,
                MeasuredWidth = ft.WidthIncludingTrailingWhitespace,
                MeasuredHeight = Math.Max(lineHeight, ft.Height)
            };

            var newNode = new LinkedListNode<KeyValuePair<LineKey, CodeFlowFormattedEntry>>(
                new KeyValuePair<LineKey, CodeFlowFormattedEntry>(key, entry));
            lruList.AddFirst(newNode);
            lineMap[key] = newNode;

            while (lruList.Count > capacity)
            {
                var tail = lruList.Last;
                lruList.RemoveLast();
                lineMap.Remove(tail.Value.Key);
            }
            return entry;
        }

        public static Point MeasureCursorPosition(CodeFlowFormattedEntry entry, CodeFlowLine line, int charColumn, double fontSize)
        {
            if (entry == null || entry.Formatted == null || string.IsNullOrEmpty(line.FullText) || charColumn <= 0)
                return new Point(0, 0);

            int textLen = entry.Formatted.Text != null ? entry.Formatted.Text.Length : 0;
            if (textLen <= 0) return new Point(0, 0);

            int clamped = Math.Max(0, Math.Min(textLen, charColumn));
            if (clamped == textLen)
                return MeasureGraphemeEnd(entry, line, clamped, fontSize);

            Geometry geom = entry.Formatted.BuildHighlightGeometry(new Point(0, 0), clamped, 1);
            if (geom != null && !geom.Bounds.IsEmpty)
                return new Point(geom.Bounds.Left, geom.Bounds.Top);
            return MeasureGraphemeEnd(entry, line, clamped, fontSize);
        }

        public static Point MeasureGraphemeEnd(CodeFlowFormattedEntry entry, CodeFlowLine line, int charColumn, double fontSize)
        {
            if (entry == null || entry.Formatted == null || charColumn <= 0)
                return new Point(0, 0);

            string txt = entry.Formatted.Text ?? "";
            int textLen = txt.Length;
            if (textLen <= 0) return new Point(0, 0);

            int clamped = Math.Max(1, Math.Min(textLen, charColumn));
            int lastIdx = clamped - 1;
            Geometry geomLast = entry.Formatted.BuildHighlightGeometry(new Point(0, 0), lastIdx, 1);
            if (geomLast != null && !geomLast.Bounds.IsEmpty)
                return new Point(geomLast.Bounds.Right, geomLast.Bounds.Top);

            // Fallback when the final character is whitespace whose highlight geometry collapsed.
            int probe = lastIdx - 1;
            int trailingSpaces = 1;
            while (probe >= 0)
            {
                Geometry g = entry.Formatted.BuildHighlightGeometry(new Point(0, 0), probe, 1);
                if (g != null && !g.Bounds.IsEmpty)
                {
                    double spaceW = Math.Max(4.0, fontSize * 0.58);
                    return new Point(g.Bounds.Right + trailingSpaces * spaceW, g.Bounds.Top);
                }
                probe--;
                trailingSpaces++;
            }

            return new Point(entry.MeasuredWidth, 0);
        }

        public static Rect MeasureSpanBounds(CodeFlowFormattedEntry entry, int startChar, int length)
        {
            if (entry == null || entry.Formatted == null || length <= 0) return Rect.Empty;
            int textLen = entry.Formatted.Text != null ? entry.Formatted.Text.Length : 0;
            if (startChar < 0 || startChar >= textLen) return Rect.Empty;
            int len = Math.Min(length, textLen - startChar);
            if (len <= 0) return Rect.Empty;
            Geometry g = entry.Formatted.BuildHighlightGeometry(new Point(0, 0), startChar, len);
            return g != null ? g.Bounds : Rect.Empty;
        }
    }
}
