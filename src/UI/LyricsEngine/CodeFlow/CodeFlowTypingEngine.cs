using System;
using System.Collections.Generic;
using System.Globalization;
using Ahenk.Domain;

namespace Ahenk.UI.LyricsEngine.CodeFlow
{
    internal sealed class CodeFlowLineVisualState
    {
        public CodeFlowLine Line { get; set; }
        public int VisibleCharCount { get; set; }
        public bool IsStarted { get; set; }
        public bool IsCompleted { get; set; }
        public bool IsActiveLine { get; set; }
        public bool IsFutureLine { get; set; }
        public string GhostSuffix { get; set; }
        public string AutoCloseSuffix { get; set; }
    }

    internal sealed class CodeFlowTypingFrame
    {
        public CodeFlowDocument Document { get; set; }
        public double MediaTime { get; set; }
        public int ActiveDocLineIndex { get; set; }
        public int ActiveSourceLineIndex { get; set; }
        public int ActiveSourceWordIndex { get; set; }
        public string ActiveWordText { get; set; }
        public int ActiveCharColumn { get; set; }
        public bool IsInstrumentalOrBeforeFirst { get; set; }
        public bool IsPausedIdle { get; set; }
        public bool HasNewCharacterFlash { get; set; }
        public double RecentCharFlashAlpha { get; set; }
        public int LastRevealedCharStart { get; set; }
        public int LastRevealedCharLength { get; set; }
        public int ActiveLoopIteration { get; set; }
        public int ActiveLoopTotal { get; set; }
        public double CursorBlinkAlpha { get; set; }
        public double LineRevealProgress { get; set; }
        public List<CodeFlowLineVisualState> VisibleLines { get; set; }

        public CodeFlowTypingFrame()
        {
            ActiveWordText = "";
            ActiveDocLineIndex = -1;
            ActiveSourceLineIndex = -1;
            ActiveSourceWordIndex = -1;
            LastRevealedCharStart = -1;
            LastRevealedCharLength = 0;
            RecentCharFlashAlpha = 0.0;
            ActiveLoopIteration = 0;
            ActiveLoopTotal = 0;
            CursorBlinkAlpha = 1.0;
            VisibleLines = new List<CodeFlowLineVisualState>();
        }
    }

    internal sealed class CodeFlowTypingEngine
    {
        const double FlashDecaySec = 0.110;

        string lastDocKey = "";
        int lastLineIdx = -1;
        int lastCharCount = -1;
        double flashExpiryTime = -1.0;

        public void Reset()
        {
            lastDocKey = "";
            lastLineIdx = -1;
            lastCharCount = -1;
            flashExpiryTime = -1.0;
        }

        public CodeFlowTypingFrame Evaluate(
            CodeFlowDocument doc,
            double mediaTime,
            bool isPlaying,
            bool isSeeking,
            bool reducedMotion,
            LyricTypographyOptions opt,
            int maxVisibleLines,
            double clockTimeSec)
        {
            var frame = new CodeFlowTypingFrame
            {
                Document = doc,
                MediaTime = mediaTime,
                IsPausedIdle = !isPlaying
            };

            if (doc == null || doc.Lines == null || doc.Lines.Count == 0)
                return frame;

            if (isSeeking || !string.Equals(lastDocKey, doc.DocumentKey, StringComparison.Ordinal))
            {
                lastDocKey = doc.DocumentKey ?? "";
                lastLineIdx = -1;
                lastCharCount = -1;
                flashExpiryTime = -1.0;
            }

            // Locate the first semantic vocal line and footer brace
            int firstSemantic = FindFirstSemanticIndex(doc.Lines);
            double firstVocalTime = firstSemantic >= 0 ? doc.Lines[firstSemantic].StartTime : 0.0;

            if (firstSemantic < 0 || mediaTime < firstVocalTime - 0.14)
            {
                frame.IsInstrumentalOrBeforeFirst = true;
                frame.ActiveDocLineIndex = Math.Min(doc.Lines.Count - 1, Math.Max(0, firstSemantic >= 0 ? firstSemantic - 1 : 1));
                int hdrCount = Math.Min(doc.Lines.Count, 2);
                for (int i = 0; i < hdrCount; i++)
                {
                    frame.VisibleLines.Add(new CodeFlowLineVisualState
                    {
                        Line = doc.Lines[i],
                        VisibleCharCount = doc.Lines[i].FullText.Length,
                        IsStarted = true,
                        IsCompleted = true,
                        IsActiveLine = i == frame.ActiveDocLineIndex,
                        GhostSuffix = "",
                        AutoCloseSuffix = ""
                    });
                }
                if (doc.Lines.Count > 2 && doc.Lines[doc.Lines.Count - 1].FullText == "}")
                {
                    frame.VisibleLines.Add(new CodeFlowLineVisualState
                    {
                        Line = doc.Lines[doc.Lines.Count - 1],
                        VisibleCharCount = 1,
                        IsStarted = true,
                        IsCompleted = true,
                        GhostSuffix = "",
                        AutoCloseSuffix = ""
                    });
                }
                frame.ActiveCharColumn = frame.VisibleLines.Count > 0 ? frame.VisibleLines[Math.Max(0, frame.ActiveDocLineIndex)].VisibleCharCount : 0;
                frame.CursorBlinkAlpha = ComputeBlinkAlpha(isPlaying, reducedMotion, opt, mediaTime, clockTimeSec);
                return frame;
            }

            // Binary search active line at mediaTime
            int activeIdx = FindActiveDocLineIndex(doc.Lines, mediaTime, firstSemantic);
            frame.ActiveDocLineIndex = activeIdx;
            var activeLine = doc.Lines[activeIdx];
            frame.ActiveSourceLineIndex = activeLine.SourceLineIndex;

            int activeWordIdx;
            string activeWordText;
            string ghost;
            string autoClose;
            int activeVisChars = ComputeLineVisibleChars(activeLine, mediaTime, opt, out activeWordIdx, out activeWordText, out ghost, out autoClose);
            frame.ActiveSourceWordIndex = activeWordIdx;
            frame.ActiveWordText = activeWordText ?? "";
            frame.ActiveCharColumn = activeVisChars;
            frame.LineRevealProgress = activeLine.FullText.Length > 0
                ? Math.Max(0.0, Math.Min(1.0, activeVisChars / (double)activeLine.FullText.Length))
                : 1.0;

            // Grapheme-safe last revealed character cluster span
            int lastGStart, lastGLen;
            ComputeLastRevealedGrapheme(activeLine, activeVisChars, out lastGStart, out lastGLen);
            frame.LastRevealedCharStart = lastGStart;
            frame.LastRevealedCharLength = lastGLen;

            // Active repeat loop iteration synced to repetition counter / word timestamps
            int loopIter, loopTotal;
            ComputeLoopProgress(activeLine, mediaTime, out loopIter, out loopTotal);
            frame.ActiveLoopIteration = loopIter;
            frame.ActiveLoopTotal = loopTotal;

            // Continuous 110ms decay flash reset on new grapheme (never accumulating)
            bool flashAllowed = !isSeeking && isPlaying && !reducedMotion && (opt == null || !opt.CodeFlowDisableFlashing);
            if (flashAllowed)
            {
                if (activeIdx == lastLineIdx && activeVisChars > lastCharCount)
                    flashExpiryTime = clockTimeSec + FlashDecaySec;
                else if (activeIdx != lastLineIdx && activeVisChars > 0)
                    flashExpiryTime = clockTimeSec + FlashDecaySec;

                double remaining = flashExpiryTime - clockTimeSec;
                if (remaining > 0.0)
                {
                    frame.RecentCharFlashAlpha = Math.Max(0.0, Math.Min(1.0, remaining / FlashDecaySec));
                    frame.HasNewCharacterFlash = true;
                }
                else
                {
                    frame.RecentCharFlashAlpha = 0.0;
                    frame.HasNewCharacterFlash = false;
                }
            }
            else
            {
                flashExpiryTime = -1.0;
                frame.RecentCharFlashAlpha = 0.0;
                frame.HasNewCharacterFlash = false;
            }

            lastLineIdx = activeIdx;
            lastCharCount = activeVisChars;
            frame.CursorBlinkAlpha = ComputeBlinkAlpha(isPlaying, reducedMotion, opt, mediaTime, clockTimeSec);

            // Viewport virtualization window centered below-middle around activeIdx so closing brace remains anchored cleanly
            int windowCount = Math.Max(4, Math.Min(26, maxVisibleLines));
            int beforeCount = Math.Max(2, (int)Math.Floor(windowCount * 0.68));
            int startIdx = Math.Max(0, activeIdx - beforeCount);
            int endIdx = Math.Min(doc.Lines.Count - 1, startIdx + windowCount - 1);
            if (endIdx - startIdx + 1 < windowCount && startIdx > 0)
                startIdx = Math.Max(0, endIdx - windowCount + 1);

            for (int i = startIdx; i <= endIdx; i++)
            {
                var ln = doc.Lines[i];
                bool isFooter = i == doc.Lines.Count - 1 && ln.IsDecorative && ln.FullText == "}";

                if (i < activeIdx)
                {
                    frame.VisibleLines.Add(new CodeFlowLineVisualState
                    {
                        Line = ln,
                        VisibleCharCount = ln.FullText.Length,
                        IsStarted = true,
                        IsCompleted = true,
                        IsActiveLine = false,
                        GhostSuffix = "",
                        AutoCloseSuffix = ""
                    });
                }
                else if (i == activeIdx)
                {
                    frame.VisibleLines.Add(new CodeFlowLineVisualState
                    {
                        Line = ln,
                        VisibleCharCount = activeVisChars,
                        IsStarted = activeVisChars > 0,
                        IsCompleted = activeVisChars >= ln.FullText.Length,
                        IsActiveLine = true,
                        GhostSuffix = ghost,
                        AutoCloseSuffix = autoClose
                    });
                }
                else if (isFooter)
                {
                    frame.VisibleLines.Add(new CodeFlowLineVisualState
                    {
                        Line = ln,
                        VisibleCharCount = ln.FullText.Length,
                        IsStarted = true,
                        IsCompleted = true,
                        IsActiveLine = false,
                        GhostSuffix = "",
                        AutoCloseSuffix = ""
                    });
                }
                else
                {
                    frame.VisibleLines.Add(new CodeFlowLineVisualState
                    {
                        Line = ln,
                        VisibleCharCount = 0,
                        IsStarted = false,
                        IsCompleted = false,
                        IsActiveLine = false,
                        IsFutureLine = true,
                        GhostSuffix = "",
                        AutoCloseSuffix = ""
                    });
                }
            }

            return frame;
        }

        static void ComputeLastRevealedGrapheme(CodeFlowLine line, int visChars, out int start, out int length)
        {
            start = -1;
            length = 0;
            if (line == null || visChars <= 0 || string.IsNullOrEmpty(line.FullText))
                return;

            string text = line.FullText;
            int[] gStarts = line.GraphemeStarts;
            if (gStarts == null || gStarts.Length == 0)
            {
                gStarts = StringInfo.ParseCombiningCharacters(text);
                line.GraphemeStarts = gStarts;
            }
            if (gStarts.Length == 0) return;

            int firstNonSpace = 0;
            while (firstNonSpace < text.Length && text[firstNonSpace] == ' ')
                firstNonSpace++;
            if (visChars <= firstNonSpace)
                return;

            // Binary search largest grapheme start < visChars
            int lo = 0;
            int hi = gStarts.Length - 1;
            int best = 0;
            while (lo <= hi)
            {
                int mid = (lo + hi) >> 1;
                if (gStarts[mid] < visChars)
                {
                    best = mid;
                    lo = mid + 1;
                }
                else
                {
                    hi = mid - 1;
                }
            }

            int gStart = gStarts[best];
            if (gStart < firstNonSpace)
                return;

            int gEnd = (best + 1 < gStarts.Length) ? gStarts[best + 1] : text.Length;
            start = gStart;
            length = Math.Max(1, gEnd - gStart);
        }

        static void ComputeLoopProgress(CodeFlowLine line, double mediaTime, out int iteration, out int total)
        {
            iteration = 0;
            total = 0;
            if (line == null || line.RepeatCount <= 1)
                return;

            total = line.RepeatCount;
            iteration = 1;

            if (line.Tokens == null) return;

            if (string.Equals(line.SemanticKind, "AdverbialRepeat", StringComparison.Ordinal))
            {
                int seenWordTokens = 0;
                for (int i = 0; i < line.Tokens.Count; i++)
                {
                    var tok = line.Tokens[i];
                    if (tok.IsDecorative) continue;
                    if (tok.RevealStartTime <= mediaTime)
                    {
                        seenWordTokens++;
                        if (seenWordTokens >= 2)
                            iteration = Math.Min(total, 2);
                    }
                }
                return;
            }

            for (int i = 0; i < line.Tokens.Count; i++)
            {
                var tok = line.Tokens[i];
                if (tok.TokenType != CodeFlowTokenType.Comment || tok.RevealStartTime > mediaTime)
                    continue;
                string txt = tok.DisplayText ?? "";
                int mulIdx = txt.IndexOf('\u00d7');
                if (mulIdx >= 0 && mulIdx + 1 < txt.Length)
                {
                    int val = 0;
                    for (int c = mulIdx + 1; c < txt.Length && char.IsDigit(txt[c]); c++)
                        val = val * 10 + (txt[c] - '0');
                    if (val >= 1)
                        iteration = Math.Max(iteration, Math.Min(total, val));
                }
            }
        }

        static double ComputeBlinkAlpha(bool isPlaying, bool reducedMotion, LyricTypographyOptions opt, double mediaTime, double clockTimeSec)
        {
            if (reducedMotion || (opt != null && opt.CodeFlowDisableFlashing)) return 0.92;
            if (!isPlaying)
                return 0.35 + 0.60 * (0.5 + 0.5 * Math.Sin(clockTimeSec * 4.2));
            return 0.86 + 0.14 * Math.Abs(Math.Sin(mediaTime * 5.0));
        }

        static int FindFirstSemanticIndex(List<CodeFlowLine> lines)
        {
            for (int i = 0; i < lines.Count; i++)
            {
                if (!lines[i].IsDecorative) return i;
            }
            return -1;
        }

        static int FindActiveDocLineIndex(List<CodeFlowLine> lines, double mediaTime, int firstSemantic)
        {
            int lo = firstSemantic;
            int hi = Math.Max(firstSemantic, lines.Count - 1);
            if (hi > firstSemantic && lines[hi].IsDecorative && lines[hi].FullText == "}")
                hi--;

            int best = firstSemantic;
            while (lo <= hi)
            {
                int mid = (lo + hi) >> 1;
                double rStart = lines[mid].RevealStartTime;
                if (rStart <= mediaTime)
                {
                    best = mid;
                    lo = mid + 1;
                }
                else
                {
                    hi = mid - 1;
                }
            }
            return best;
        }

        /// <summary>
        /// Single source of truth for visible character count of a line at effectiveTime across Main, History, and Showcase displays.
        /// Never reveals unsung future characters before their timed onset.
        /// </summary>
        public static int ComputeCompanionLineVisibleChars(CodeFlowLine line, double effectiveTime, LyricTypographyOptions opt)
        {
            if (line == null || string.IsNullOrEmpty(line.FullText)) return 0;
            if (effectiveTime < line.RevealStartTime) return 0;
            if (line.RevealEndTime <= effectiveTime && line.RevealEndTime >= line.RevealStartTime)
                return line.FullText.Length;

            int unusedIdx;
            string unusedWord;
            string unusedGhost;
            string unusedAutoClose;
            int vis = ComputeLineVisibleChars(line, effectiveTime, opt, out unusedIdx, out unusedWord, out unusedGhost, out unusedAutoClose);
            if (vis < 0) vis = 0;
            if (vis > line.FullText.Length) vis = line.FullText.Length;
            return vis;
        }

        public static int ComputeLineVisibleChars(
            CodeFlowLine line,
            double mediaTime,
            LyricTypographyOptions opt,
            out int activeWordIdx,
            out string activeWordText,
            out string ghostSuffix,
            out string autoCloseSuffix)
        {
            activeWordIdx = -1;
            activeWordText = "";
            ghostSuffix = "";
            autoCloseSuffix = "";

            if (line == null || line.Tokens.Count == 0) return 0;

            string style = opt != null ? opt.CodeFlowTypingStyle : "CharacterByCharacter";
            bool wantGhost = opt == null || opt.CodeFlowGhostText;
            bool wantAutoClose = opt == null || opt.CodeFlowAutoCloseBrackets;

            int visCols = 0;
            bool openParenSeen = false;
            bool closeParenVisible = false;
            bool fastVocalLine = IsFastVocalBurstLine(line);

            for (int i = 0; i < line.Tokens.Count; i++)
            {
                var tok = line.Tokens[i];
                string txt = tok.DisplayText ?? "";
                if (txt.Length == 0) continue;

                // Preserve indentation immediately once line starts revealing
                if (tok.TokenType == CodeFlowTokenType.Indent || tok.TokenType == CodeFlowTokenType.Whitespace)
                {
                    if (mediaTime >= line.RevealStartTime)
                    {
                        visCols = tok.StartColInLine + txt.Length;
                        continue;
                    }
                    break;
                }

                if (mediaTime < tok.RevealStartTime)
                    break;

                if (!tok.IsDecorative)
                {
                    activeWordIdx = tok.OriginalWordIndex;
                    activeWordText = tok.OriginalText;
                }

                double phase = CadencePhase(line.LineNumber, tok.TokenId);

                // Decorative tokens (const, await, ., (, etc.) MUST NEVER delay a following real sung word.
                if (tok.IsDecorative)
                {
                    double nextRealStart = double.PositiveInfinity;
                    for (int nr = i + 1; nr < line.Tokens.Count; nr++)
                    {
                        if (!line.Tokens[nr].IsDecorative)
                        {
                            nextRealStart = line.Tokens[nr].RevealStartTime;
                            break;
                        }
                    }
                    if (mediaTime >= nextRealStart)
                    {
                        visCols = tok.StartColInLine + txt.Length;
                        if (txt.IndexOf('(') >= 0) openParenSeen = true;
                        if (txt.IndexOf(')') >= 0) closeParenVisible = true;
                        continue;
                    }
                }

                // Compound identifier with multiple timed source words (e.g. "seniBekliyor" or "myHeart")
                if (tok.WordSubSpans != null && tok.WordSubSpans.Count > 1)
                {
                    int tokVis = 0;
                    for (int s = 0; s < tok.WordSubSpans.Count; s++)
                    {
                        var sub = tok.WordSubSpans[s];
                        if (mediaTime < sub.RevealStartTime)
                            break;
                        activeWordIdx = sub.OriginalWordIndex;
                        double spanDur = Math.Max(0.04, sub.RevealEndTime - sub.RevealStartTime);
                        double subPhase = CadencePhase(line.LineNumber, tok.TokenId * 17 + s);
                        int subVisible = ComputeSpanCharCount(
                            txt.Substring(sub.CharStartInToken, sub.CharLengthInToken),
                            mediaTime,
                            sub.RevealStartTime,
                            spanDur,
                            style,
                            subPhase,
                            false);
                        tokVis = sub.CharStartInToken + subVisible;
                        if (subVisible < sub.CharLengthInToken)
                        {
                            // Keep ghost preview strictly inside the currently sung word span after >=1 visible char.
                            if (wantGhost && subVisible >= 1)
                            {
                                int subEnd = Math.Min(tok.DisplayText.Length, sub.CharStartInToken + sub.CharLengthInToken);
                                if (subEnd > tokVis)
                                    ghostSuffix = BuildSafeGhost(tok.DisplayText.Substring(tokVis, subEnd - tokVis), 4);
                            }
                            visCols = tok.StartColInLine + tokVis;
                            goto DoneTokens;
                        }
                    }
                    visCols = tok.StartColInLine + tokVis;
                    if (tokVis < txt.Length) goto DoneTokens;
                }
                else
                {
                    double tokDur = Math.Max(0.035, tok.RevealEndTime - tok.RevealStartTime);
                    int subVis;

                    // Smart punctuation handling: '.' and '(' pop crisply near boundary; closing ');' settles right before vocal end
                    if (tok.IsDecorative && (tok.TokenType == CodeFlowTokenType.Punctuation || tok.TokenType == CodeFlowTokenType.Bracket))
                    {
                        if (IsOpeningOrMemberPunct(txt))
                        {
                            double popDur = Math.Max(0.025, Math.Min(0.065, tokDur * 0.35));
                            double p = Math.Max(0.0, Math.Min(1.0, (mediaTime - tok.RevealStartTime) / popDur));
                            subVis = p >= 1.0 ? txt.Length : ComputeSpanCharCount(txt, mediaTime, tok.RevealStartTime, popDur, style, phase, true);
                        }
                        else if (IsClosingPunct(txt))
                        {
                            double settleDur = Math.Max(0.030, tokDur * 0.85);
                            double p = Math.Max(0.0, Math.Min(1.0, (mediaTime - tok.RevealStartTime) / settleDur));
                            subVis = p >= 1.0 ? txt.Length : ComputeSpanCharCount(txt, mediaTime, tok.RevealStartTime, settleDur, style, phase, true);
                        }
                        else
                        {
                            subVis = ComputeSpanCharCount(txt, mediaTime, tok.RevealStartTime, tokDur, style, phase, fastVocalLine);
                        }
                    }
                    else
                    {
                        // Compress decorative lead-in ("const ", "await ") on fast vocal bursts so real sung words never lag
                        bool compressLead = tok.IsDecorative && fastVocalLine;
                        subVis = ComputeSpanCharCount(txt, mediaTime, tok.RevealStartTime, tokDur, style, phase, compressLead);
                    }

                    visCols = tok.StartColInLine + subVis;

                    string partial = subVis >= txt.Length ? txt : txt.Substring(0, subVis);
                    if (partial.IndexOf('(') >= 0) openParenSeen = true;
                    if (partial.IndexOf(')') >= 0) closeParenVisible = true;

                    if (subVis < txt.Length)
                    {
                        if (wantGhost && !tok.IsDecorative && subVis >= 1 && txt.Length - subVis >= 2)
                            ghostSuffix = BuildSafeGhost(txt.Substring(subVis), 4);
                        break;
                    }
                }
            }

        DoneTokens:
            if (wantAutoClose && openParenSeen && !closeParenVisible && visCols < line.FullText.Length)
                autoCloseSuffix = line.FullText.EndsWith(";") ? ");" : ")";

            return Math.Max(0, Math.Min(line.FullText.Length, visCols));
        }

        static bool IsFastVocalBurstLine(CodeFlowLine line)
        {
            if (line == null || line.Tokens == null) return false;
            for (int i = 0; i < line.Tokens.Count; i++)
            {
                var t = line.Tokens[i];
                if (t.IsDecorative) continue;
                return (t.RevealEndTime - t.RevealStartTime) < 0.22;
            }
            return false;
        }

        static bool IsOpeningOrMemberPunct(string txt)
        {
            return txt == "." || txt == "(" || txt == " (" || txt == "().";
        }

        static bool IsClosingPunct(string txt)
        {
            return txt == ")" || txt == ");" || txt == "()" || txt == "();" || txt == ";" || txt == "));";
        }

        static double CadencePhase(int lineNumber, int tokenId)
        {
            unchecked
            {
                uint h = (uint)(lineNumber * 73856093 ^ tokenId * 19349663);
                h ^= h >> 13;
                h *= 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFF) / 65535.0;
            }
        }

        static int ComputeSpanCharCount(string text, double mediaTime, double start, double dur, string typingStyle, double cadencePhase, bool compressedBurst)
        {
            if (string.IsNullOrEmpty(text)) return 0;
            int[] graphemes = StringInfo.ParseCombiningCharacters(text);
            int gCount = graphemes.Length;
            if (gCount == 0) return 0;

            if (typingStyle == "WordBurst")
            {
                double burstP = (mediaTime - start) / Math.Max(0.035, Math.Min(0.14, dur * 0.45));
                return burstP >= 1.0 ? text.Length : SnapGraphemeEnd(text, graphemes, Math.Max(1, (int)Math.Ceiling(gCount * Math.Max(0.1, burstP))));
            }

            double effectiveDur;
            if (compressedBurst || dur < 0.25)
            {
                // Fast vocal burst / compressed lead-in: crisp reveal finishing well before next word
                effectiveDur = Math.Max(0.025, Math.Min(dur * 0.58, 0.13));
            }
            else if (dur > 0.75)
            {
                // Slow ballad: complete spelling within first ~68% so word is readable while sustained
                effectiveDur = typingStyle == "Adaptive"
                    ? Math.Max(0.06, Math.Min(dur * 0.68, 0.62))
                    : Math.Max(0.06, Math.Min(dur * 0.72, 0.70));
            }
            else
            {
                // Normal vocal cadence: finish spelling within first ~65% so typing never trails the singer
                effectiveDur = typingStyle == "Adaptive"
                    ? Math.Max(0.04, Math.Min(dur * 0.65, 0.44))
                    : Math.Max(0.04, Math.Min(dur * 0.68, 0.48));
            }

            double p = Math.Max(0.0, Math.Min(1.0, (mediaTime - start) / effectiveDur));
            if (p >= 1.0) return text.Length;

            // Gentle ease-out: slightly smoother tail deceleration on slow ballad words
            double eased;
            if (dur > 0.75)
                eased = 1.0 - Math.Pow(1.0 - p, 1.42);
            else
                eased = p * (1.12 - 0.12 * p);

            // Deterministic subtle intra-word cadence curve (strictly monotonic; amp <= 0.040)
            double phaseRad = cadencePhase * Math.PI * 2.0;
            double wobble = 0.035 * Math.Sin(p * Math.PI * 2.0 + phaseRad) * Math.Sin(p * Math.PI);
            double shaped = Math.Max(0.0, Math.Min(1.0, eased + wobble));

            int targetG = Math.Max(1, Math.Min(gCount, (int)Math.Ceiling(shaped * gCount)));
            return SnapGraphemeEnd(text, graphemes, targetG);
        }

        static int SnapGraphemeEnd(string text, int[] graphemes, int targetGraphemes)
        {
            if (targetGraphemes <= 0) return 0;
            if (targetGraphemes >= graphemes.Length) return text.Length;
            return graphemes[targetGraphemes];
        }

        static string BuildSafeGhost(string rem, int maxLen)
        {
            if (string.IsNullOrEmpty(rem)) return "";
            return rem.Length <= maxLen ? rem : rem.Substring(0, maxLen);
        }
    }
}
