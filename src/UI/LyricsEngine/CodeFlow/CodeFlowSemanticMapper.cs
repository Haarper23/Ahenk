using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Ahenk.Domain;

namespace Ahenk.UI.LyricsEngine.CodeFlow
{
    internal sealed class RuleBasedSemanticProvider : ICodeFlowSemanticProvider
    {
        public string ProviderName { get { return "RuleBasedSemanticProvider"; } }
        public bool IsLocalModel { get { return false; } }

        static readonly HashSet<string> TurkishMarkers = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "ben", "sen", "biz", "siz", "onlar", "beni", "seni", "bize", "size", "bana", "sana",
            "bir", "ve", "ile", "ama", "fakat", "gibi", "kadar", "için", "değil", "yok", "var",
            "gece", "gün", "kalbim", "kalp", "yine", "şimdi", "burada", "nerede", "neden",
            "bekle", "bekliyorum", "arıyorum", "hatırlıyorum", "unutamadım", "uzaklaşıyorum",
            "kayboldum", "sokaklarda", "yavaş", "birlikte", "yalnız", "yalnızım", "hayal", "rüya",
            "mi", "mı", "mu", "mü", "misin", "mısın", "gel", "git", "kal", "dön", "sabah", "akşam",
            "eğer", "varsa", "olursa", "gelirsen"
        };

        static readonly HashSet<string> EnglishPronouns = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "i", "you", "we", "they", "he", "she", "it", "me", "us", "them"
        };

        static readonly HashSet<string> TurkishPronouns = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "ben", "sen", "biz", "siz", "o", "onlar", "beni", "seni", "bizi", "kalbim", "ruhum", "gözlerin"
        };

        static readonly HashSet<string> PossessivePrefixes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "my", "your", "our", "their", "his", "her", "its"
        };

        static readonly HashSet<string> Prepositions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "into", "to", "for", "with", "from", "over", "under", "through", "by", "on", "at", "in",
            "near", "toward", "towards", "around", "about", "off", "out", "up", "down", "away", "back"
        };

        static readonly HashSet<string> ReservedKeywords = new HashSet<string>(StringComparer.Ordinal)
        {
            "in", "for", "if", "else", "return", "class", "new", "this", "var", "let", "const",
            "function", "def", "from", "import", "lambda", "async", "await", "true", "false",
            "null", "try", "catch", "while", "switch", "case", "break", "continue", "default",
            "typeof", "void", "delete", "with", "yield", "super", "extends", "export"
        };

        static readonly HashSet<string> EnglishVerbs = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "remember", "remembers", "wait", "waiting", "call", "calling", "keeps", "fall", "falls",
            "run", "runs", "stay", "stays", "stop", "stops", "hear", "hears", "feel", "feels",
            "search", "searching", "find", "looking", "love", "loves", "miss", "misses",
            "burn", "glow", "shine", "break", "fade", "fades", "return", "dream", "hold", "holds",
            "leave", "forget", "keep", "know", "see", "need", "want", "believe", "breathe",
            "sing", "dance", "drift", "chase", "fly", "hide", "walk", "turn", "lose", "lost", "save"
        };

        static readonly HashSet<string> TurkishVerbSuffixes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "yorum", "yorsun", "yor", "yoruz", "dum", "dım", "düm", "dim", "tum", "tım",
            "madım", "medim", "bilirim", "ebilirim", "acağım", "eceğim", "sin", "sın", "sun", "sün",
            "sen", "san"
        };

        static readonly HashSet<string> WaitWords = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "wait", "waiting", "bekle", "bekliyorum", "beklerken", "await"
        };

        static readonly HashSet<string> NegationWords = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "never", "not", "no", "don't", "dont", "can't", "cant", "won't", "wont", "nothing",
            "değil", "yok", "hiç", "asla", "unutamadım", "bulamadım", "bilmiyorum", "istemiyorum"
        };

        static readonly HashSet<string> ConditionalWords = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "if", "eğer", "varsa", "olursa"
        };

        static readonly HashSet<string> EventTriggerWords = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "when", "on"
        };

        static readonly HashSet<string> QuestionWords = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "can", "do", "did", "will", "would", "why", "where", "who", "what", "how",
            "mi", "mı", "mu", "mü", "misin", "mısın", "nerede", "neden", "kim", "nasıl"
        };

        static readonly HashSet<string> SearchWords = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "search", "searching", "find", "looking", "seek", "arıyorum", "aradım", "bulamadım", "nerede"
        };

        static readonly HashSet<string> MemoryWords = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "remember", "remembers", "memory", "memories", "forget", "hatırlıyorum", "hatırla", "anı", "anılar", "unutamadım"
        };

        static readonly HashSet<string> ReturnWords = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "return", "replay", "dön", "tekrar"
        };

        struct TimedWord
        {
            public int Index;
            public string RawText;
            public string CleanIdentifier;
            public double Start;
            public double End;
            public bool IsEstimated;
        }

        public static string DetectHumanLanguage(IList<Line> lines, out bool isRtl)
        {
            isRtl = false;
            if (lines == null || lines.Count == 0) return "en";

            int trScore = 0, enScore = 0, rtlChars = 0, latinChars = 0;
            int lim = Math.Min(lines.Count, 24);
            for (int i = 0; i < lim; i++)
            {
                string t = lines[i].Text ?? "";
                for (int c = 0; c < t.Length; c++)
                {
                    char ch = t[c];
                    if (ch == 'ç' || ch == 'Ç' || ch == 'ğ' || ch == 'Ğ' || ch == 'ı' || ch == 'İ'
                        || ch == 'ö' || ch == 'Ö' || ch == 'ş' || ch == 'Ş' || ch == 'ü' || ch == 'Ü')
                        trScore += 3;
                    if ((ch >= '\u0590' && ch <= '\u08FF') || (ch >= '\uFB50' && ch <= '\uFEFC'))
                        rtlChars++;
                    else if (char.IsLetter(ch))
                        latinChars++;
                }

                string[] parts = t.Split(new[] { ' ', '\t', ',', '.', '!', '?', ':', ';', '"' }, StringSplitOptions.RemoveEmptyEntries);
                for (int p = 0; p < parts.Length; p++)
                {
                    if (TurkishMarkers.Contains(parts[p])) trScore += 2;
                    if (EnglishPronouns.Contains(parts[p]) || EnglishVerbs.Contains(parts[p])) enScore += 2;
                }
            }

            if (rtlChars > Math.Max(4, latinChars / 3))
            {
                isRtl = true;
                return "unicode";
            }
            if (trScore >= 3 && trScore >= enScore) return "tr";
            if (enScore >= 2 || latinChars >= 6) return "en";
            return "unicode";
        }

        public CodeFlowLineCompilationResult CompileLines(
            IList<Line> sourceLines,
            CodeFlowCompileOptions options,
            int seed,
            ref int nextLineNumber,
            ref int nextTokenId)
        {
            var result = new CodeFlowLineCompilationResult();
            if (sourceLines == null || sourceLines.Count == 0)
                return result;

            bool isRtl;
            string humanLang = DetectHumanLanguage(sourceLines, out isRtl);
            result.DetectedHumanLanguage = humanLang;
            result.IsRtl = isRtl;

            bool pythonMode = string.Equals(options.CodeLanguage, "Python", StringComparison.OrdinalIgnoreCase);
            bool tsMode = string.Equals(options.CodeLanguage, "TypeScript", StringComparison.OrdinalIgnoreCase)
                || (string.Equals(options.CodeLanguage, "Automatic", StringComparison.OrdinalIgnoreCase) && ((seed & 1) == 0));

            // Identify recurring normalized lines for chorus intelligence
            var lineFreq = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var normalizedTexts = new string[sourceLines.Count];
            for (int i = 0; i < sourceLines.Count; i++)
            {
                string norm = NormalizeLineForMatch(sourceLines[i].Text);
                normalizedTexts[i] = norm;
                if (!string.IsNullOrEmpty(norm))
                {
                    int cur;
                    lineFreq[norm] = (lineFreq.TryGetValue(norm, out cur) ? cur : 0) + 1;
                }
            }

            var chorusGroupOrder = new List<string>();
            var chorusGroupNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (options.ChorusIntelligence)
            {
                for (int i = 0; i < sourceLines.Count; i++)
                {
                    if (sourceLines[i].IsSilenceMarker || string.IsNullOrWhiteSpace(sourceLines[i].Text)) continue;
                    string norm = normalizedTexts[i];
                    if (string.IsNullOrEmpty(norm) || lineFreq[norm] < 2) continue;
                    if (!chorusGroupNames.ContainsKey(norm))
                    {
                        chorusGroupNames[norm] = "";
                        chorusGroupOrder.Add(norm);
                    }
                }
                for (int g = 0; g < chorusGroupOrder.Count; g++)
                {
                    string fnName;
                    if (chorusGroupOrder.Count == 1)
                        fnName = "chorus";
                    else if (g < 26)
                        fnName = "chorus" + (char)('A' + g);
                    else
                        fnName = "chorus" + (g + 1).ToString(CultureInfo.InvariantCulture);
                    chorusGroupNames[chorusGroupOrder[g]] = fnName;
                }
            }

            var definedChorusGroups = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            bool insideChorusDef = false;
            double prevRevealEnd = 0.0;
            string prevSemanticKind = "";

            for (int sIdx = 0; sIdx < sourceLines.Count; sIdx++)
            {
                var src = sourceLines[sIdx];
                if (src.IsSilenceMarker || string.IsNullOrWhiteSpace(src.Text))
                {
                    if (insideChorusDef)
                    {
                        EmitStructuralLine(result.Lines, sIdx, 1, pythonMode ? "# end chorus" : "}", CodeFlowTokenType.Bracket, src.At, prevRevealEnd, "ChorusEnd", ref nextLineNumber, ref nextTokenId);
                        insideChorusDef = false;
                    }
                    continue;
                }

                var words = ExtractTimedWords(src, sourceLines, sIdx, options.TimingKind);
                if (words.Count == 0) continue;

                double lineStart = words[0].Start;
                double lineEnd = words[words.Count - 1].End;
                string lineNorm = normalizedTexts[sIdx];
                string chorusFnName = null;
                bool repeatedLine = options.ChorusIntelligence && !string.IsNullOrEmpty(lineNorm) && chorusGroupNames.TryGetValue(lineNorm, out chorusFnName);
                bool firstChorusDef = repeatedLine && !definedChorusGroups.Contains(lineNorm);
                bool secondChorusCall = repeatedLine && definedChorusGroups.Contains(lineNorm);

                int baseIndent = 1;
                if (insideChorusDef)
                {
                    EmitStructuralLine(result.Lines, sIdx, baseIndent, pythonMode ? "# end chorus" : "}", CodeFlowTokenType.Bracket, lineStart, prevRevealEnd, "ChorusEnd", ref nextLineNumber, ref nextTokenId);
                    insideChorusDef = false;
                }

                if (firstChorusDef)
                {
                    definedChorusGroups.Add(lineNorm);
                    string headerTxt = pythonMode ? ("def " + chorusFnName + "():") : ("function " + chorusFnName + "() {");
                    var hdr = BuildHeaderCommentOrDef(sIdx, baseIndent, headerTxt, lineStart, prevRevealEnd, "ChorusHeader", ref nextLineNumber, ref nextTokenId, true, false);
                    hdr.IsChorusHeader = true;
                    result.Lines.Add(hdr);
                    insideChorusDef = true;
                }

                int indentLevel = insideChorusDef ? 2 : 1;

                if (secondChorusCall)
                {
                    // Never leak upcoming chorus lyric words inside the chorus call comment before vocal onset.
                    var callLine = BuildHeaderCommentOrDef(
                        sIdx,
                        indentLevel,
                        pythonMode ? (chorusFnName + "()") : (chorusFnName + "();"),
                        lineStart,
                        prevRevealEnd,
                        "ChorusCall",
                        ref nextLineNumber,
                        ref nextTokenId,
                        false,
                        true);
                    callLine.IsChorusCall = true;
                    if (callLine.Tokens.Count > 1 && callLine.Tokens[1].RevealEndTime > lineStart)
                        callLine.Tokens[1].RevealEndTime = lineStart;
                    result.Lines.Add(callLine);
                }

                // Special rule: consecutive identical word repetitions ("Yine yine yine") -> single-call loop + timed counter tokens
                if (IsConsecutiveRepeat(words))
                {
                    int compiled = EmitRepeatLoopLines(result.Lines, sIdx, src.Text, words, indentLevel, pythonMode, humanLang == "tr", prevRevealEnd, ref nextLineNumber, ref nextTokenId);
                    result.MappedWordCount += compiled;
                    prevRevealEnd = Math.Max(prevRevealEnd, lineEnd);
                    prevSemanticKind = "RepeatLoop";
                    if (insideChorusDef)
                    {
                        EmitStructuralLine(result.Lines, sIdx, baseIndent, pythonMode ? "# end chorus" : "}", CodeFlowTokenType.Bracket, lineEnd + 0.01, prevRevealEnd, "ChorusEnd", ref nextLineNumber, ref nextTokenId);
                        insideChorusDef = false;
                    }
                    continue;
                }

                // 2-word leading adverbial repeat ("Yavaş yavaş uzaklaşıyorum") -> fluent chain keeping both words timed
                if (IsLeadingAdverbialRepeat(words))
                {
                    bool tr = humanLang == "tr" || ContainsTurkishChars(src.Text);
                    int compiled = EmitAdverbialRepeatLine(result.Lines, sIdx, src.Text, words, indentLevel, pythonMode, tr, ref nextLineNumber, ref nextTokenId);
                    result.MappedWordCount += compiled;
                    prevRevealEnd = Math.Max(prevRevealEnd, lineEnd);
                    prevSemanticKind = "AdverbialRepeat";
                    if (insideChorusDef)
                    {
                        EmitStructuralLine(result.Lines, sIdx, baseIndent, pythonMode ? "# end chorus" : "}", CodeFlowTokenType.Bracket, lineEnd + 0.01, prevRevealEnd, "ChorusEnd", ref nextLineNumber, ref nextTokenId);
                        insideChorusDef = false;
                    }
                    continue;
                }

                string emittedKind;
                int mappedWords = CompileSemanticStatement(
                    result.Lines,
                    sIdx,
                    src.Text,
                    words,
                    indentLevel,
                    humanLang,
                    isRtl,
                    pythonMode,
                    tsMode,
                    seed + sIdx * 31,
                    prevRevealEnd,
                    prevSemanticKind,
                    out emittedKind,
                    ref nextLineNumber,
                    ref nextTokenId);

                result.MappedWordCount += mappedWords;
                prevRevealEnd = Math.Max(prevRevealEnd, lineEnd);
                prevSemanticKind = emittedKind;
                if (insideChorusDef)
                {
                    EmitStructuralLine(result.Lines, sIdx, baseIndent, pythonMode ? "# end chorus" : "}", CodeFlowTokenType.Bracket, lineEnd + 0.01, prevRevealEnd, "ChorusEnd", ref nextLineNumber, ref nextTokenId);
                    insideChorusDef = false;
                }
            }

            return result;
        }

        static List<TimedWord> ExtractTimedWords(Line line, IList<Line> allLines, int lineIdx, LyricTimingKind timingKind)
        {
            var list = new List<TimedWord>();
            double lineStart = Math.Max(0, line.At);
            double lineEnd = line.End;
            if (double.IsInfinity(lineEnd) || lineEnd <= lineStart)
            {
                double nextAt = (lineIdx + 1 < allLines.Count) ? allLines[lineIdx + 1].At : (lineStart + 3.2);
                lineEnd = Math.Min(lineStart + 3.8, Math.Max(lineStart + 0.9, nextAt - 0.12));
            }

            if (line.HasWordTiming && line.Words != null && line.Words.Length > 0)
            {
                for (int w = 0; w < line.Words.Length; w++)
                {
                    var wd = line.Words[w];
                    string raw = (wd.Text ?? "").Trim();
                    if (string.IsNullOrEmpty(raw)) continue;
                    double ws = Math.Max(lineStart, wd.At);
                    double we = wd.HasPlaybackEnd && !double.IsInfinity(wd.End)
                        ? Math.Max(ws + 0.05, wd.End)
                        : ((w + 1 < line.Words.Length) ? Math.Max(ws + 0.05, line.Words[w + 1].At - 0.02) : Math.Max(ws + 0.18, lineEnd));
                    list.Add(new TimedWord
                    {
                        Index = w,
                        RawText = raw,
                        CleanIdentifier = SanitizeIdentifier(raw),
                        Start = ws,
                        End = we,
                        IsEstimated = timingKind == LyricTimingKind.EstimatedWord
                    });
                }
                return list;
            }

            string[] tokens = (line.Text ?? "").Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            if (tokens.Length == 0) return list;
            int totalChars = 0;
            for (int i = 0; i < tokens.Length; i++) totalChars += Math.Max(1, tokens[i].Length);
            double availSpan = Math.Max(0.06, lineEnd - lineStart);
            double span = Math.Min(availSpan, Math.Max(0.25, tokens.Length * 0.46 + 0.35));
            double minWordDur = Math.Min(0.08, span / Math.Max(1, tokens.Length * 1.5));
            double cursor = lineStart;
            for (int i = 0; i < tokens.Length; i++)
            {
                double frac = Math.Max(1, tokens[i].Length) / (double)Math.Max(1, totalChars);
                double rem = Math.Max(0.01, (lineStart + span) - cursor);
                double dur = (i == tokens.Length - 1) ? rem : Math.Min(rem, Math.Max(minWordDur, span * frac));
                list.Add(new TimedWord
                {
                    Index = i,
                    RawText = tokens[i],
                    CleanIdentifier = SanitizeIdentifier(tokens[i]),
                    Start = cursor,
                    End = Math.Min(lineEnd, cursor + dur),
                    IsEstimated = true
                });
                cursor = Math.Min(lineEnd, cursor + dur);
            }
            return list;
        }

        static bool IsConsecutiveRepeat(List<TimedWord> words)
        {
            if (words.Count < 2 || words.Count > 5) return false;
            string first = StripPunctuation(words[0].RawText);
            if (string.IsNullOrEmpty(first)) return false;
            int matches = 0;
            for (int i = 0; i < words.Count; i++)
            {
                if (string.Equals(StripPunctuation(words[i].RawText), first, StringComparison.OrdinalIgnoreCase))
                    matches++;
            }
            return matches == words.Count;
        }

        static bool IsLeadingAdverbialRepeat(List<TimedWord> words)
        {
            if (words.Count < 3) return false;
            string w0 = StripPunctuation(words[0].RawText);
            string w1 = StripPunctuation(words[1].RawText);
            return !string.IsNullOrEmpty(w0)
                && string.Equals(w0, w1, StringComparison.OrdinalIgnoreCase);
        }

        static int EmitRepeatLoopLines(
            List<CodeFlowLine> outLines,
            int sourceLineIdx,
            string originalText,
            List<TimedWord> words,
            int indentLevel,
            bool pythonMode,
            bool useTurkishCulture,
            double prevRevealEnd,
            ref int nextLineNumber,
            ref int nextTokenId)
        {
            double firstStart = words[0].Start;
            string fnName = MakeSafeIdentifier(words[0].CleanIdentifier, true, useTurkishCulture);
            if (string.IsNullOrEmpty(fnName)) fnName = "echo";

            string headerCode = pythonMode
                ? string.Format("for i in range({0}):", words.Count)
                : string.Format("for (let i = 0; i < {0}; i++) {{", words.Count);
            var hdrLine = BuildHeaderCommentOrDef(sourceLineIdx, indentLevel, headerCode, firstStart, prevRevealEnd, "RepeatLoopHeader", ref nextLineNumber, ref nextTokenId, false, false);
            hdrLine.IsLoopHeader = true;
            hdrLine.RepeatCount = words.Count;
            outLines.Add(hdrLine);

            var body = new CodeFlowLine
            {
                LineNumber = nextLineNumber++,
                SourceLineIndex = sourceLineIdx,
                IndentLevel = indentLevel + 1,
                OriginalLyricText = originalText,
                StartTime = words[0].Start,
                EndTime = words[words.Count - 1].End,
                RevealStartTime = words[0].Start,
                RevealEndTime = words[words.Count - 1].End,
                BlockDepth = indentLevel + 1,
                SemanticKind = "RepeatLoopBody",
                RepeatCount = words.Count
            };
            AddIndentToken(body, indentLevel + 1, firstStart, ref nextTokenId);

            var firstWord = words[0];
            AddWordToken(body, fnName, CodeFlowTokenType.Method, firstWord, sourceLineIdx, ref nextTokenId, true);
            AddPunctuationToken(body, "()", CodeFlowTokenType.Bracket, firstWord.End - 0.03, firstWord.End, sourceLineIdx, false, ref nextTokenId);
            if (!pythonMode)
                AddPunctuationToken(body, ";", CodeFlowTokenType.Punctuation, firstWord.End - 0.01, firstWord.End, sourceLineIdx, false, ref nextTokenId);

            // Track each vocal repetition on the loop counter comment so every sung word retains exact timing
            for (int w = 1; w < words.Count; w++)
            {
                var wd = words[w];
                string counterLabel = (w == 1 ? (pythonMode ? " # \u00d7" : " // \u00d7") : " \u00b7 \u00d7") + (w + 1).ToString(CultureInfo.InvariantCulture);
                AddWordToken(body, counterLabel, CodeFlowTokenType.Comment, wd, sourceLineIdx, ref nextTokenId, false);
            }
            body.FinalizeLine();
            outLines.Add(body);

            if (!pythonMode)
                EmitStructuralLine(outLines, sourceLineIdx, indentLevel, "}", CodeFlowTokenType.Bracket, words[words.Count - 1].End + 0.01, words[words.Count - 1].End, "RepeatLoopEnd", ref nextLineNumber, ref nextTokenId);

            return words.Count;
        }

        static int EmitAdverbialRepeatLine(
            List<CodeFlowLine> outLines,
            int sourceLineIdx,
            string originalText,
            List<TimedWord> words,
            int indentLevel,
            bool pythonMode,
            bool useTurkishCulture,
            ref int nextLineNumber,
            ref int nextTokenId)
        {
            // e.g. "Yavaş yavaş uzaklaşıyorum" -> yavaş.yavaş().uzaklaşıyorum();
            double lastEnd = words[words.Count - 1].End;
            var line = CreateLine(sourceLineIdx, originalText, indentLevel, words, "AdverbialRepeat", ref nextLineNumber);
            line.RepeatCount = 2;
            AddIndentToken(line, indentLevel, words[0].Start, ref nextTokenId);

            AddWordToken(line, MakeSafeIdentifier(words[0].CleanIdentifier, true, useTurkishCulture), CodeFlowTokenType.Object, words[0], sourceLineIdx, ref nextTokenId, true);
            AddPunctuationToken(line, ".", CodeFlowTokenType.Punctuation, words[0].End, words[1].Start, sourceLineIdx, false, ref nextTokenId);
            AddWordToken(line, MakeSafeIdentifier(words[1].CleanIdentifier, true, useTurkishCulture), CodeFlowTokenType.Method, words[1], sourceLineIdx, ref nextTokenId, true);
            AddPunctuationToken(line, "().", CodeFlowTokenType.Bracket, words[1].End, words[2].Start, sourceLineIdx, false, ref nextTokenId);
            if (words.Count == 3)
            {
                AddWordToken(line, MakeSafeIdentifier(words[2].CleanIdentifier, true, useTurkishCulture), CodeFlowTokenType.Method, words[2], sourceLineIdx, ref nextTokenId, true);
                AddPunctuationToken(line, pythonMode ? "()" : "();", CodeFlowTokenType.Bracket, lastEnd - 0.02, lastEnd, sourceLineIdx, false, ref nextTokenId);
            }
            else
            {
                AddWordToken(line, MakeSafeIdentifier(words[2].CleanIdentifier, true, useTurkishCulture), CodeFlowTokenType.Method, words[2], sourceLineIdx, ref nextTokenId, true);
                AddPunctuationToken(line, "(", CodeFlowTokenType.Bracket, words[2].End, words[3].Start, sourceLineIdx, false, ref nextTokenId);
                AddCompoundWordsToken(line, words, 3, words.Count - 1, CodeFlowTokenType.Parameter, sourceLineIdx, useTurkishCulture, ref nextTokenId);
                AddPunctuationToken(line, pythonMode ? ")" : ");", CodeFlowTokenType.Bracket, lastEnd - 0.02, lastEnd, sourceLineIdx, false, ref nextTokenId);
            }
            line.FinalizeLine();
            outLines.Add(line);
            return words.Count;
        }

        static int CompileSemanticStatement(
            List<CodeFlowLine> outLines,
            int sourceLineIdx,
            string originalText,
            List<TimedWord> words,
            int indentLevel,
            string humanLang,
            bool isRtl,
            bool pythonMode,
            bool tsMode,
            int seed,
            double prevRevealEnd,
            string prevSemanticKind,
            out string emittedKind,
            ref int nextLineNumber,
            ref int nextTokenId)
        {
            bool useTurkishCulture = ContainsTurkishChars(originalText ?? "")
                || TurkishPronouns.Contains(words[0].CleanIdentifier)
                || TurkishMarkers.Contains(words[0].CleanIdentifier)
                || (words.Count >= 2 && (TurkishMarkers.Contains(words[1].CleanIdentifier) || TurkishPronouns.Contains(words[1].CleanIdentifier)));

            // RTL or non-Latin Unicode lyrics: clean string literal inside lyrics.write("...")
            if (isRtl || humanLang == "unicode")
            {
                emittedKind = "StringLiteral";
                return EmitQuotedExpressionLine(outLines, sourceLineIdx, originalText, words, indentLevel, "lyrics", "write", pythonMode, prevRevealEnd, ref nextLineNumber, ref nextTokenId);
            }

            // Long lyric lines (>= 8 words): semantic multi-line wrapping avoids giant unbreakable camelCase identifiers
            // and keeps active words inside the camera safe area while preserving exact per-word timing.
            if (words.Count >= 8)
            {
                emittedKind = "WrappedCall";
                return EmitWrappedCallLines(outLines, sourceLineIdx, originalText, words, indentLevel, pythonMode, useTurkishCulture, ref nextLineNumber, ref nextTokenId);
            }

            bool hasWait = ContainsAnyWord(words, WaitWords);
            bool hasSearch = ContainsAnyWord(words, SearchWords);
            bool hasMemory = ContainsAnyWord(words, MemoryWords);
            bool hasNegation = ContainsAnyWord(words, NegationWords);
            bool hasCond = words.Count >= 2 && ConditionalWords.Contains(StripPunctuation(words[0].RawText));
            bool hasEvent = words.Count >= 3 && EventTriggerWords.Contains(StripPunctuation(words[0].RawText));
            bool hasPossessive = words.Count >= 3 && PossessivePrefixes.Contains(StripPunctuation(words[0].RawText));
            bool hasPreposition = FindPrepositionAfterVerb(words) >= 0;
            bool hasQuestion = (originalText ?? "").IndexOf('?') >= 0 || ContainsAnyWord(words, QuestionWords);
            bool hasReturn = words.Count <= 3 && ReturnWords.Contains(StripPunctuation(words[0].RawText));

            int variant = Math.Abs(seed) % 10;

            // 1. Search cue (preserves strictly chronological vocal word order!)
            if (hasSearch && words.Count >= 2)
            {
                emittedKind = "SearchCall";
                return EmitSearchOrCallLine(outLines, sourceLineIdx, originalText, words, indentLevel, pythonMode, useTurkishCulture, ref nextLineNumber, ref nextTokenId);
            }

            // 2. Conditional ("If you stay" / "Eğer gelirsen") -> valid JS/TS guard/block
            if (hasCond && words.Count >= 2 && !pythonMode)
            {
                emittedKind = "Conditional";
                return EmitConditionalLine(outLines, sourceLineIdx, originalText, words, indentLevel, useTurkishCulture, ref nextLineNumber, ref nextTokenId);
            }

            // 3. Event handler ("When night falls" / "On the edge")
            if (hasEvent && words.Count >= 3 && !pythonMode && prevSemanticKind != "EventHandler")
            {
                emittedKind = "EventHandler";
                return EmitEventHandlerLine(outLines, sourceLineIdx, originalText, words, indentLevel, useTurkishCulture, ref nextLineNumber, ref nextTokenId);
            }

            // 4. Await expression ("I wait for you" / "Kalbim seni bekliyor")
            if (hasWait && !pythonMode)
            {
                emittedKind = "AwaitCall";
                return EmitObjectMethodArgsLine(outLines, sourceLineIdx, originalText, words, indentLevel, true, false, pythonMode, useTurkishCulture, prevRevealEnd, "AwaitCall", ref nextLineNumber, ref nextTokenId);
            }

            // 5. Possessive compound subject ("My heart keeps calling" / "My heart keeps waiting")
            if (hasPossessive && words.Count >= 3)
            {
                if (words.Count >= 4 && !pythonMode && prevSemanticKind != "FluentChain" && (variant == 1 || variant == 5 || variant == 8))
                {
                    emittedKind = "FluentChain";
                    return EmitPossessiveFluentLine(outLines, sourceLineIdx, originalText, words, indentLevel, useTurkishCulture, (variant == 8), ref nextLineNumber, ref nextTokenId);
                }
                emittedKind = "PossessiveMethod";
                return EmitPossessiveMethodLine(outLines, sourceLineIdx, originalText, words, indentLevel, pythonMode, useTurkishCulture, ref nextLineNumber, ref nextTokenId);
            }

            // 6. Prepositional verb fusion ("We run into the night" -> we.runInto(theNight);)
            if (hasPreposition && words.Count >= 3 && prevSemanticKind != "PrepositionalCall")
            {
                emittedKind = "PrepositionalCall";
                return EmitPrepositionalVerbLine(outLines, sourceLineIdx, originalText, words, indentLevel, pythonMode, useTurkishCulture, ref nextLineNumber, ref nextTokenId);
            }

            // 7. Negation expression ("Unutamadım seni" / "I never stop")
            if (hasNegation)
            {
                emittedKind = "NegationCall";
                return EmitNegationOrStateLine(outLines, sourceLineIdx, originalText, words, indentLevel, pythonMode, useTurkishCulture, ref nextLineNumber, ref nextTokenId);
            }

            // 8. Long phrase (>= 4 words) -> Nested call or Fluent multi-line chain (anti-monotony)
            if (words.Count >= 4 && !pythonMode)
            {
                if (prevSemanticKind != "FluentChain" && (variant == 1 || variant == 4 || variant == 7))
                {
                    emittedKind = "FluentChain";
                    return EmitChainedMultiLine(outLines, sourceLineIdx, originalText, words, indentLevel, useTurkishCulture, ref nextLineNumber, ref nextTokenId);
                }
                if (prevSemanticKind != "NestedCall" && (variant == 3 || variant == 9))
                {
                    emittedKind = "NestedCall";
                    return EmitNestedCallLine(outLines, sourceLineIdx, originalText, words, indentLevel, useTurkishCulture, ref nextLineNumber, ref nextTokenId);
                }
            }

            // 9. Return statement when word[0] starts with return/replay/dön/tekrar
            if (hasReturn && prevSemanticKind != "ReturnStatement")
            {
                emittedKind = "ReturnStatement";
                return EmitReturnLine(outLines, sourceLineIdx, originalText, words, indentLevel, pythonMode, useTurkishCulture, prevRevealEnd, ref nextLineNumber, ref nextTokenId);
            }

            // 10. Restrained declaration / typed binding variety (never hijack short memory/method lines like "I remember you")
            if (words.Count >= 3 && !hasQuestion && !hasMemory && prevSemanticKind != "Declaration" && prevSemanticKind != "TypedDeclaration" && (variant == 2 || variant == 6))
            {
                emittedKind = (!pythonMode && tsMode && words.Count >= 4) ? "TypedDeclaration" : "Declaration";
                return EmitDeclarationOrPropertyLine(outLines, sourceLineIdx, originalText, words, indentLevel, pythonMode, tsMode, useTurkishCulture, prevRevealEnd, emittedKind, ref nextLineNumber, ref nextTokenId);
            }

            // 11. Memory call (non-pronoun memory phrasing) vs standard SVO/SOV method call
            bool wrapAsMemory = hasMemory && words.Count >= 2 && !PronounStart(words[0].RawText);
            if (wrapAsMemory)
            {
                emittedKind = "MemoryCall";
                return EmitObjectMethodArgsLine(outLines, sourceLineIdx, originalText, words, indentLevel, false, true, pythonMode, useTurkishCulture, prevRevealEnd, "MemoryCall", ref nextLineNumber, ref nextTokenId);
            }

            // 12. Anti-monotony fallback between MethodCall and FluentChain/Declaration
            if (prevSemanticKind == "MethodCall" && words.Count >= 3 && !hasQuestion)
            {
                if (!pythonMode && words.Count >= 4)
                {
                    emittedKind = "NestedCall";
                    return EmitNestedCallLine(outLines, sourceLineIdx, originalText, words, indentLevel, useTurkishCulture, ref nextLineNumber, ref nextTokenId);
                }
                emittedKind = "Declaration";
                return EmitDeclarationOrPropertyLine(outLines, sourceLineIdx, originalText, words, indentLevel, pythonMode, tsMode, useTurkishCulture, prevRevealEnd, "Declaration", ref nextLineNumber, ref nextTokenId);
            }

            emittedKind = "MethodCall";
            return EmitObjectMethodArgsLine(outLines, sourceLineIdx, originalText, words, indentLevel, false, false, pythonMode, useTurkishCulture, prevRevealEnd, "MethodCall", ref nextLineNumber, ref nextTokenId);
        }

        static int EmitQuotedExpressionLine(
            List<CodeFlowLine> outLines, int sourceLineIdx, string originalText, List<TimedWord> words,
            int indentLevel, string objName, string methodName, bool pythonMode, double prevRevealEnd,
            ref int nextLineNumber, ref int nextTokenId)
        {
            double firstStart = words[0].Start;
            double lastEnd = words[words.Count - 1].End;
            var line = CreateLine(sourceLineIdx, originalText, indentLevel, words, "StringLiteral", ref nextLineNumber);
            AddIndentToken(line, indentLevel, firstStart, ref nextTokenId);
            AddDecorativePreToken(line, objName, CodeFlowTokenType.Object, prevRevealEnd, firstStart, sourceLineIdx, ref nextTokenId);
            AddDecorativePreToken(line, ".", CodeFlowTokenType.Punctuation, prevRevealEnd, firstStart, sourceLineIdx, ref nextTokenId);
            AddDecorativePreToken(line, methodName, CodeFlowTokenType.Method, prevRevealEnd, firstStart, sourceLineIdx, ref nextTokenId);
            AddDecorativePreToken(line, "(\"", CodeFlowTokenType.Bracket, prevRevealEnd, firstStart, sourceLineIdx, ref nextTokenId);

            for (int i = 0; i < words.Count; i++)
            {
                if (i > 0)
                    AddPunctuationToken(line, " ", CodeFlowTokenType.String, words[i].Start, words[i].Start, sourceLineIdx, true, ref nextTokenId);
                AddWordToken(line, words[i].RawText.Replace("\"", "'"), CodeFlowTokenType.String, words[i], sourceLineIdx, ref nextTokenId, false);
            }

            AddPunctuationToken(line, pythonMode ? "\")" : "\");", CodeFlowTokenType.Bracket, lastEnd - 0.02, lastEnd, sourceLineIdx, false, ref nextTokenId);
            line.FinalizeLine();
            outLines.Add(line);
            return words.Count;
        }

        static int EmitSearchOrCallLine(
            List<CodeFlowLine> outLines, int sourceLineIdx, string originalText, List<TimedWord> words,
            int indentLevel, bool pythonMode, bool useTurkishCulture, ref int nextLineNumber, ref int nextTokenId)
        {
            double firstStart = words[0].Start;
            double lastEnd = words[words.Count - 1].End;
            var line = CreateLine(sourceLineIdx, originalText, indentLevel, words, "SearchCall", ref nextLineNumber);
            AddIndentToken(line, indentLevel, firstStart, ref nextTokenId);

            if (PronounStart(words[0].RawText) && words.Count >= 2)
            {
                AddWordToken(line, MakeSafeIdentifier(words[0].CleanIdentifier, true, useTurkishCulture), CodeFlowTokenType.Object, words[0], sourceLineIdx, ref nextTokenId, true);
                AddPunctuationToken(line, ".", CodeFlowTokenType.Punctuation, words[0].End, words[1].Start, sourceLineIdx, false, ref nextTokenId);
                AddCompoundWordsToken(line, words, 1, words.Count - 1, CodeFlowTokenType.Method, sourceLineIdx, useTurkishCulture, ref nextTokenId);
                AddPunctuationToken(line, pythonMode ? "()" : "();", CodeFlowTokenType.Bracket, lastEnd - 0.02, lastEnd, sourceLineIdx, false, ref nextTokenId);
            }
            else
            {
                int searchIdx = FindFirstMatchingWordIndex(words, SearchWords);
                if (searchIdx < 0) searchIdx = 0;

                if (searchIdx == 0)
                {
                    AddWordToken(line, MakeSafeIdentifier(words[0].CleanIdentifier, true, useTurkishCulture), CodeFlowTokenType.Method, words[0], sourceLineIdx, ref nextTokenId, true);
                    AddPunctuationToken(line, "(", CodeFlowTokenType.Bracket, words[0].Start, words[0].End, sourceLineIdx, false, ref nextTokenId);
                    for (int i = 1; i < words.Count; i++)
                    {
                        if (i > 1)
                            AddPunctuationToken(line, ", ", CodeFlowTokenType.Punctuation, words[i].Start, words[i].Start, sourceLineIdx, true, ref nextTokenId);
                        AddWordToken(line, MakeSafeIdentifier(words[i].CleanIdentifier, true, useTurkishCulture), CodeFlowTokenType.Parameter, words[i], sourceLineIdx, ref nextTokenId, true);
                    }
                    AddPunctuationToken(line, pythonMode ? ")" : ");", CodeFlowTokenType.Bracket, lastEnd - 0.02, lastEnd, sourceLineIdx, false, ref nextTokenId);
                }
                else
                {
                    if (searchIdx == 1)
                        AddWordToken(line, MakeSafeIdentifier(words[0].CleanIdentifier, true, useTurkishCulture), CodeFlowTokenType.Object, words[0], sourceLineIdx, ref nextTokenId, true);
                    else
                        AddCompoundWordsToken(line, words, 0, searchIdx - 1, CodeFlowTokenType.Object, sourceLineIdx, useTurkishCulture, ref nextTokenId);

                    AddPunctuationToken(line, ".", CodeFlowTokenType.Punctuation, words[searchIdx - 1].End, words[searchIdx].Start, sourceLineIdx, false, ref nextTokenId);
                    AddWordToken(line, MakeSafeIdentifier(words[searchIdx].CleanIdentifier, true, useTurkishCulture), CodeFlowTokenType.Method, words[searchIdx], sourceLineIdx, ref nextTokenId, true);

                    if (searchIdx == words.Count - 1)
                    {
                        AddPunctuationToken(line, pythonMode ? "()" : "();", CodeFlowTokenType.Bracket, lastEnd - 0.02, lastEnd, sourceLineIdx, false, ref nextTokenId);
                    }
                    else
                    {
                        AddPunctuationToken(line, "(", CodeFlowTokenType.Bracket, words[searchIdx].End, words[searchIdx + 1].Start, sourceLineIdx, false, ref nextTokenId);
                        for (int i = searchIdx + 1; i < words.Count; i++)
                        {
                            if (i > searchIdx + 1)
                                AddPunctuationToken(line, ", ", CodeFlowTokenType.Punctuation, words[i].Start, words[i].Start, sourceLineIdx, true, ref nextTokenId);
                            AddWordToken(line, MakeSafeIdentifier(words[i].CleanIdentifier, true, useTurkishCulture), CodeFlowTokenType.Parameter, words[i], sourceLineIdx, ref nextTokenId, true);
                        }
                        AddPunctuationToken(line, pythonMode ? ")" : ");", CodeFlowTokenType.Bracket, lastEnd - 0.02, lastEnd, sourceLineIdx, false, ref nextTokenId);
                    }
                }
            }

            line.FinalizeLine();
            outLines.Add(line);
            return words.Count;
        }

        static int EmitConditionalLine(
            List<CodeFlowLine> outLines, int sourceLineIdx, string originalText, List<TimedWord> words,
            int indentLevel, bool useTurkishCulture, ref int nextLineNumber, ref int nextTokenId)
        {
            double firstStart = words[0].Start;
            double lastEnd = words[words.Count - 1].End;
            var line = CreateLine(sourceLineIdx, originalText, indentLevel, words, "Conditional", ref nextLineNumber);
            AddIndentToken(line, indentLevel, firstStart, ref nextTokenId);

            bool isEnglishIf = StripPunctuation(words[0].RawText).Equals("if", StringComparison.OrdinalIgnoreCase);
            if (!isEnglishIf)
            {
                // Non-English conditional (e.g. "Eğer gelirsen") -> valid JS/TS call preserving every word
                AddWordToken(line, MakeSafeIdentifier(words[0].CleanIdentifier, true, useTurkishCulture), CodeFlowTokenType.Function, words[0], sourceLineIdx, ref nextTokenId, true);
                AddPunctuationToken(line, "(", CodeFlowTokenType.Bracket, words[0].End, words[1].Start, sourceLineIdx, false, ref nextTokenId);
                AddCompoundWordsToken(line, words, 1, words.Count - 1, CodeFlowTokenType.Parameter, sourceLineIdx, useTurkishCulture, ref nextTokenId);
                AddPunctuationToken(line, ");", CodeFlowTokenType.Bracket, lastEnd - 0.02, lastEnd, sourceLineIdx, false, ref nextTokenId);
                line.FinalizeLine();
                outLines.Add(line);
                return words.Count;
            }

            AddWordToken(line, "if", CodeFlowTokenType.Keyword, words[0], sourceLineIdx, ref nextTokenId, false);
            AddPunctuationToken(line, " (", CodeFlowTokenType.Bracket, words[0].End, words[1].Start, sourceLineIdx, false, ref nextTokenId);

            if (words.Count == 2)
            {
                AddWordToken(line, MakeSafeIdentifier(words[1].CleanIdentifier, true, useTurkishCulture), CodeFlowTokenType.Function, words[1], sourceLineIdx, ref nextTokenId, true);
                AddPunctuationToken(line, "()) {}", CodeFlowTokenType.Bracket, lastEnd - 0.02, lastEnd, sourceLineIdx, false, ref nextTokenId);
            }
            else if (words.Count == 3)
            {
                AddWordToken(line, MakeSafeIdentifier(words[1].CleanIdentifier, true, useTurkishCulture), CodeFlowTokenType.Object, words[1], sourceLineIdx, ref nextTokenId, true);
                AddPunctuationToken(line, ".", CodeFlowTokenType.Punctuation, words[1].End, words[2].Start, sourceLineIdx, false, ref nextTokenId);
                AddWordToken(line, MakeSafeIdentifier(words[2].CleanIdentifier, true, useTurkishCulture), CodeFlowTokenType.Method, words[2], sourceLineIdx, ref nextTokenId, true);
                AddPunctuationToken(line, "()) {}", CodeFlowTokenType.Bracket, lastEnd - 0.02, lastEnd, sourceLineIdx, false, ref nextTokenId);
            }
            else
            {
                // Valid JS/TS block: if (you.stay()) { keepMe(); }
                AddWordToken(line, MakeSafeIdentifier(words[1].CleanIdentifier, true, useTurkishCulture), CodeFlowTokenType.Object, words[1], sourceLineIdx, ref nextTokenId, true);
                AddPunctuationToken(line, ".", CodeFlowTokenType.Punctuation, words[1].End, words[2].Start, sourceLineIdx, false, ref nextTokenId);
                AddWordToken(line, MakeSafeIdentifier(words[2].CleanIdentifier, true, useTurkishCulture), CodeFlowTokenType.Method, words[2], sourceLineIdx, ref nextTokenId, true);
                AddPunctuationToken(line, "()) { ", CodeFlowTokenType.Bracket, words[2].End, words[3].Start, sourceLineIdx, false, ref nextTokenId);
                AddCompoundWordsToken(line, words, 3, words.Count - 1, CodeFlowTokenType.Method, sourceLineIdx, useTurkishCulture, ref nextTokenId);
                AddPunctuationToken(line, "(); }", CodeFlowTokenType.Bracket, lastEnd - 0.02, lastEnd, sourceLineIdx, false, ref nextTokenId);
            }

            line.FinalizeLine();
            outLines.Add(line);
            return words.Count;
        }

        static int EmitEventHandlerLine(
            List<CodeFlowLine> outLines, int sourceLineIdx, string originalText, List<TimedWord> words,
            int indentLevel, bool useTurkishCulture, ref int nextLineNumber, ref int nextTokenId)
        {
            // "When night falls" -> when(night, () => { falls(); });
            double firstStart = words[0].Start;
            double lastEnd = words[words.Count - 1].End;
            var line = CreateLine(sourceLineIdx, originalText, indentLevel, words, "EventHandler", ref nextLineNumber);
            AddIndentToken(line, indentLevel, firstStart, ref nextTokenId);

            AddWordToken(line, MakeSafeIdentifier(words[0].CleanIdentifier, true, useTurkishCulture), CodeFlowTokenType.Function, words[0], sourceLineIdx, ref nextTokenId, true);
            AddPunctuationToken(line, "(", CodeFlowTokenType.Bracket, words[0].End, words[1].Start, sourceLineIdx, false, ref nextTokenId);
            AddWordToken(line, MakeSafeIdentifier(words[1].CleanIdentifier, true, useTurkishCulture), CodeFlowTokenType.Parameter, words[1], sourceLineIdx, ref nextTokenId, true);
            AddPunctuationToken(line, ", () => { ", CodeFlowTokenType.Bracket, words[1].End, words[2].Start, sourceLineIdx, false, ref nextTokenId);
            if (words.Count == 3)
            {
                AddWordToken(line, MakeSafeIdentifier(words[2].CleanIdentifier, true, useTurkishCulture), CodeFlowTokenType.Method, words[2], sourceLineIdx, ref nextTokenId, true);
                AddPunctuationToken(line, "(); });", CodeFlowTokenType.Bracket, lastEnd - 0.02, lastEnd, sourceLineIdx, false, ref nextTokenId);
            }
            else
            {
                AddWordToken(line, MakeSafeIdentifier(words[2].CleanIdentifier, true, useTurkishCulture), CodeFlowTokenType.Method, words[2], sourceLineIdx, ref nextTokenId, true);
                AddPunctuationToken(line, "(", CodeFlowTokenType.Bracket, words[2].End, words[3].Start, sourceLineIdx, false, ref nextTokenId);
                AddCompoundWordsToken(line, words, 3, words.Count - 1, CodeFlowTokenType.Parameter, sourceLineIdx, useTurkishCulture, ref nextTokenId);
                AddPunctuationToken(line, "); });", CodeFlowTokenType.Bracket, lastEnd - 0.02, lastEnd, sourceLineIdx, false, ref nextTokenId);
            }
            line.FinalizeLine();
            outLines.Add(line);
            return words.Count;
        }

        static int EmitPossessiveMethodLine(
            List<CodeFlowLine> outLines, int sourceLineIdx, string originalText, List<TimedWord> words,
            int indentLevel, bool pythonMode, bool useTurkishCulture, ref int nextLineNumber, ref int nextTokenId)
        {
            // "My heart keeps waiting" -> myHeart.keepsWaiting();
            double lastEnd = words[words.Count - 1].End;
            var line = CreateLine(sourceLineIdx, originalText, indentLevel, words, "PossessiveMethod", ref nextLineNumber);
            AddIndentToken(line, indentLevel, words[0].Start, ref nextTokenId);

            AddCompoundWordsToken(line, words, 0, 1, CodeFlowTokenType.Object, sourceLineIdx, useTurkishCulture, ref nextTokenId);
            AddPunctuationToken(line, ".", CodeFlowTokenType.Punctuation, words[1].End, words[2].Start, sourceLineIdx, false, ref nextTokenId);
            AddCompoundWordsToken(line, words, 2, words.Count - 1, CodeFlowTokenType.Method, sourceLineIdx, useTurkishCulture, ref nextTokenId);
            AddPunctuationToken(line, pythonMode ? "()" : "();", CodeFlowTokenType.Bracket, lastEnd - 0.02, lastEnd, sourceLineIdx, false, ref nextTokenId);
            line.FinalizeLine();
            outLines.Add(line);
            return words.Count;
        }

        static int EmitPossessiveFluentLine(
            List<CodeFlowLine> outLines, int sourceLineIdx, string originalText, List<TimedWord> words,
            int indentLevel, bool useTurkishCulture, bool multiLine, ref int nextLineNumber, ref int nextTokenId)
        {
            // Single-line: myHeart.keeps().calling(you);
            // Multi-line:  myHeart.keeps()\n    .calling(you);
            if (!multiLine)
            {
                double lastEnd = words[words.Count - 1].End;
                var line = CreateLine(sourceLineIdx, originalText, indentLevel, words, "FluentChain", ref nextLineNumber);
                AddIndentToken(line, indentLevel, words[0].Start, ref nextTokenId);
                AddCompoundWordsToken(line, words, 0, 1, CodeFlowTokenType.Object, sourceLineIdx, useTurkishCulture, ref nextTokenId);
                AddPunctuationToken(line, ".", CodeFlowTokenType.Punctuation, words[1].End, words[2].Start, sourceLineIdx, false, ref nextTokenId);
                AddWordToken(line, MakeSafeIdentifier(words[2].CleanIdentifier, true, useTurkishCulture), CodeFlowTokenType.Method, words[2], sourceLineIdx, ref nextTokenId, true);
                AddPunctuationToken(line, "().", CodeFlowTokenType.Bracket, words[2].End, words[3].Start, sourceLineIdx, false, ref nextTokenId);
                AddWordToken(line, MakeSafeIdentifier(words[3].CleanIdentifier, true, useTurkishCulture), CodeFlowTokenType.Method, words[3], sourceLineIdx, ref nextTokenId, true);
                if (words.Count == 4)
                {
                    AddPunctuationToken(line, "();", CodeFlowTokenType.Bracket, lastEnd - 0.02, lastEnd, sourceLineIdx, false, ref nextTokenId);
                }
                else
                {
                    AddPunctuationToken(line, "(", CodeFlowTokenType.Bracket, words[3].End, words[4].Start, sourceLineIdx, false, ref nextTokenId);
                    AddCompoundWordsToken(line, words, 4, words.Count - 1, CodeFlowTokenType.Parameter, sourceLineIdx, useTurkishCulture, ref nextTokenId);
                    AddPunctuationToken(line, ");", CodeFlowTokenType.Bracket, lastEnd - 0.02, lastEnd, sourceLineIdx, false, ref nextTokenId);
                }
                line.FinalizeLine();
                outLines.Add(line);
                return words.Count;
            }

            var line1 = new CodeFlowLine
            {
                LineNumber = nextLineNumber++,
                SourceLineIndex = sourceLineIdx,
                IndentLevel = indentLevel,
                OriginalLyricText = originalText,
                StartTime = words[0].Start,
                EndTime = words[2].End,
                RevealStartTime = words[0].Start,
                RevealEndTime = words[2].End,
                BlockDepth = indentLevel,
                SemanticKind = "FluentChain"
            };
            AddIndentToken(line1, indentLevel, words[0].Start, ref nextTokenId);
            AddCompoundWordsToken(line1, words, 0, 1, CodeFlowTokenType.Object, sourceLineIdx, useTurkishCulture, ref nextTokenId);
            AddPunctuationToken(line1, ".", CodeFlowTokenType.Punctuation, words[1].End, words[2].Start, sourceLineIdx, false, ref nextTokenId);
            AddWordToken(line1, MakeSafeIdentifier(words[2].CleanIdentifier, true, useTurkishCulture), CodeFlowTokenType.Method, words[2], sourceLineIdx, ref nextTokenId, true);
            AddPunctuationToken(line1, "()", CodeFlowTokenType.Bracket, words[2].End - 0.02, words[2].End, sourceLineIdx, false, ref nextTokenId);
            line1.FinalizeLine();
            outLines.Add(line1);

            var line2 = new CodeFlowLine
            {
                LineNumber = nextLineNumber++,
                SourceLineIndex = sourceLineIdx,
                IndentLevel = indentLevel + 1,
                OriginalLyricText = originalText,
                StartTime = words[3].Start,
                EndTime = words[words.Count - 1].End,
                RevealStartTime = words[3].Start,
                RevealEndTime = words[words.Count - 1].End,
                BlockDepth = indentLevel + 1,
                SemanticKind = "FluentChain"
            };
            AddIndentToken(line2, indentLevel + 1, words[3].Start, ref nextTokenId);
            AddPunctuationToken(line2, ".", CodeFlowTokenType.Punctuation, words[2].End, words[3].Start, sourceLineIdx, false, ref nextTokenId);
            AddWordToken(line2, MakeSafeIdentifier(words[3].CleanIdentifier, true, useTurkishCulture), CodeFlowTokenType.Method, words[3], sourceLineIdx, ref nextTokenId, true);
            if (words.Count == 4)
            {
                AddPunctuationToken(line2, "();", CodeFlowTokenType.Bracket, words[3].End - 0.02, words[3].End, sourceLineIdx, false, ref nextTokenId);
            }
            else
            {
                AddPunctuationToken(line2, "(", CodeFlowTokenType.Bracket, words[3].End, words[4].Start, sourceLineIdx, false, ref nextTokenId);
                AddCompoundWordsToken(line2, words, 4, words.Count - 1, CodeFlowTokenType.Parameter, sourceLineIdx, useTurkishCulture, ref nextTokenId);
                AddPunctuationToken(line2, ");", CodeFlowTokenType.Bracket, words[words.Count - 1].End - 0.02, words[words.Count - 1].End, sourceLineIdx, false, ref nextTokenId);
            }
            line2.FinalizeLine();
            outLines.Add(line2);
            return words.Count;
        }

        static int EmitPrepositionalVerbLine(
            List<CodeFlowLine> outLines, int sourceLineIdx, string originalText, List<TimedWord> words,
            int indentLevel, bool pythonMode, bool useTurkishCulture, ref int nextLineNumber, ref int nextTokenId)
        {
            // "We run into the night" -> we.runInto(theNight);
            int prepIdx = FindPrepositionAfterVerb(words);
            double lastEnd = words[words.Count - 1].End;
            var line = CreateLine(sourceLineIdx, originalText, indentLevel, words, "PrepositionalCall", ref nextLineNumber);
            AddIndentToken(line, indentLevel, words[0].Start, ref nextTokenId);

            int verbStart = Math.Max(1, prepIdx - 1);
            if (verbStart == 1)
                AddWordToken(line, MakeSafeIdentifier(words[0].CleanIdentifier, true, useTurkishCulture), CodeFlowTokenType.Object, words[0], sourceLineIdx, ref nextTokenId, true);
            else
                AddCompoundWordsToken(line, words, 0, verbStart - 1, CodeFlowTokenType.Object, sourceLineIdx, useTurkishCulture, ref nextTokenId);

            AddPunctuationToken(line, ".", CodeFlowTokenType.Punctuation, words[verbStart - 1].End, words[verbStart].Start, sourceLineIdx, false, ref nextTokenId);
            AddCompoundWordsToken(line, words, verbStart, prepIdx, CodeFlowTokenType.Method, sourceLineIdx, useTurkishCulture, ref nextTokenId);

            if (prepIdx + 1 < words.Count)
            {
                AddPunctuationToken(line, "(", CodeFlowTokenType.Bracket, words[prepIdx].End, words[prepIdx + 1].Start, sourceLineIdx, false, ref nextTokenId);
                AddCompoundWordsToken(line, words, prepIdx + 1, words.Count - 1, CodeFlowTokenType.Parameter, sourceLineIdx, useTurkishCulture, ref nextTokenId);
                AddPunctuationToken(line, pythonMode ? ")" : ");", CodeFlowTokenType.Bracket, lastEnd - 0.02, lastEnd, sourceLineIdx, false, ref nextTokenId);
            }
            else
            {
                AddPunctuationToken(line, pythonMode ? "()" : "();", CodeFlowTokenType.Bracket, lastEnd - 0.02, lastEnd, sourceLineIdx, false, ref nextTokenId);
            }
            line.FinalizeLine();
            outLines.Add(line);
            return words.Count;
        }

        static int EmitNestedCallLine(
            List<CodeFlowLine> outLines, int sourceLineIdx, string originalText, List<TimedWord> words,
            int indentLevel, bool useTurkishCulture, ref int nextLineNumber, ref int nextTokenId)
        {
            // e.g. "Hold close to you" -> hold(closeTo(you));
            //      "We hold close to you" -> we.hold(closeTo(you));
            double lastEnd = words[words.Count - 1].End;
            var line = CreateLine(sourceLineIdx, originalText, indentLevel, words, "NestedCall", ref nextLineNumber);
            AddIndentToken(line, indentLevel, words[0].Start, ref nextTokenId);

            if (words.Count == 4)
            {
                AddWordToken(line, MakeSafeIdentifier(words[0].CleanIdentifier, true, useTurkishCulture), CodeFlowTokenType.Function, words[0], sourceLineIdx, ref nextTokenId, true);
                AddPunctuationToken(line, "(", CodeFlowTokenType.Bracket, words[0].End, words[1].Start, sourceLineIdx, false, ref nextTokenId);
                AddCompoundWordsToken(line, words, 1, 2, CodeFlowTokenType.Method, sourceLineIdx, useTurkishCulture, ref nextTokenId);
                AddPunctuationToken(line, "(", CodeFlowTokenType.Bracket, words[2].End, words[3].Start, sourceLineIdx, false, ref nextTokenId);
                AddWordToken(line, MakeSafeIdentifier(words[3].CleanIdentifier, true, useTurkishCulture), CodeFlowTokenType.Parameter, words[3], sourceLineIdx, ref nextTokenId, true);
                AddPunctuationToken(line, "));", CodeFlowTokenType.Bracket, lastEnd - 0.02, lastEnd, sourceLineIdx, false, ref nextTokenId);
            }
            else
            {
                AddWordToken(line, MakeSafeIdentifier(words[0].CleanIdentifier, true, useTurkishCulture), CodeFlowTokenType.Object, words[0], sourceLineIdx, ref nextTokenId, true);
                AddPunctuationToken(line, ".", CodeFlowTokenType.Punctuation, words[0].End, words[1].Start, sourceLineIdx, false, ref nextTokenId);
                AddWordToken(line, MakeSafeIdentifier(words[1].CleanIdentifier, true, useTurkishCulture), CodeFlowTokenType.Method, words[1], sourceLineIdx, ref nextTokenId, true);
                AddPunctuationToken(line, "(", CodeFlowTokenType.Bracket, words[1].End, words[2].Start, sourceLineIdx, false, ref nextTokenId);
                AddCompoundWordsToken(line, words, 2, Math.Min(3, words.Count - 2), CodeFlowTokenType.Function, sourceLineIdx, useTurkishCulture, ref nextTokenId);
                int argStart = Math.Min(4, words.Count - 1);
                AddPunctuationToken(line, "(", CodeFlowTokenType.Bracket, words[argStart - 1].End, words[argStart].Start, sourceLineIdx, false, ref nextTokenId);
                AddCompoundWordsToken(line, words, argStart, words.Count - 1, CodeFlowTokenType.Parameter, sourceLineIdx, useTurkishCulture, ref nextTokenId);
                AddPunctuationToken(line, "));", CodeFlowTokenType.Bracket, lastEnd - 0.02, lastEnd, sourceLineIdx, false, ref nextTokenId);
            }
            line.FinalizeLine();
            outLines.Add(line);
            return words.Count;
        }

        static int EmitChainedMultiLine(
            List<CodeFlowLine> outLines, int sourceLineIdx, string originalText, List<TimedWord> words,
            int indentLevel, bool useTurkishCulture, ref int nextLineNumber, ref int nextTokenId)
        {
            // E.g. words[0].words[1]()\n    .words[2](words[3..]);
            var line1 = new CodeFlowLine
            {
                LineNumber = nextLineNumber++,
                SourceLineIndex = sourceLineIdx,
                IndentLevel = indentLevel,
                OriginalLyricText = originalText,
                StartTime = words[0].Start,
                EndTime = words[1].End,
                RevealStartTime = words[0].Start,
                RevealEndTime = words[1].End,
                BlockDepth = indentLevel,
                SemanticKind = "FluentChain"
            };
            AddIndentToken(line1, indentLevel, words[0].Start, ref nextTokenId);
            AddWordToken(line1, MakeSafeIdentifier(words[0].CleanIdentifier, true, useTurkishCulture), CodeFlowTokenType.Object, words[0], sourceLineIdx, ref nextTokenId, true);
            AddPunctuationToken(line1, ".", CodeFlowTokenType.Punctuation, words[0].End, words[1].Start, sourceLineIdx, false, ref nextTokenId);
            AddWordToken(line1, MakeSafeIdentifier(words[1].CleanIdentifier, true, useTurkishCulture), CodeFlowTokenType.Method, words[1], sourceLineIdx, ref nextTokenId, true);
            AddPunctuationToken(line1, "()", CodeFlowTokenType.Bracket, words[1].End - 0.02, words[1].End, sourceLineIdx, false, ref nextTokenId);
            line1.FinalizeLine();
            outLines.Add(line1);

            var line2 = new CodeFlowLine
            {
                LineNumber = nextLineNumber++,
                SourceLineIndex = sourceLineIdx,
                IndentLevel = indentLevel + 1,
                OriginalLyricText = originalText,
                StartTime = words[2].Start,
                EndTime = words[words.Count - 1].End,
                RevealStartTime = words[2].Start,
                RevealEndTime = words[words.Count - 1].End,
                BlockDepth = indentLevel + 1,
                SemanticKind = "FluentChain"
            };
            AddIndentToken(line2, indentLevel + 1, words[2].Start, ref nextTokenId);
            AddPunctuationToken(line2, ".", CodeFlowTokenType.Punctuation, words[1].End, words[2].Start, sourceLineIdx, false, ref nextTokenId);
            AddWordToken(line2, MakeSafeIdentifier(words[2].CleanIdentifier, true, useTurkishCulture), CodeFlowTokenType.Method, words[2], sourceLineIdx, ref nextTokenId, true);
            AddPunctuationToken(line2, "(", CodeFlowTokenType.Bracket, words[2].End - 0.01, words[2].End, sourceLineIdx, false, ref nextTokenId);
            if (words.Count > 3)
                AddCompoundWordsToken(line2, words, 3, words.Count - 1, CodeFlowTokenType.Parameter, sourceLineIdx, useTurkishCulture, ref nextTokenId);
            AddPunctuationToken(line2, ");", CodeFlowTokenType.Bracket, words[words.Count - 1].End - 0.02, words[words.Count - 1].End, sourceLineIdx, false, ref nextTokenId);
            line2.FinalizeLine();
            outLines.Add(line2);
            return words.Count;
        }

        static int EmitNegationOrStateLine(
            List<CodeFlowLine> outLines, int sourceLineIdx, string originalText, List<TimedWord> words,
            int indentLevel, bool pythonMode, bool useTurkishCulture, ref int nextLineNumber, ref int nextTokenId)
        {
            double firstStart = words[0].Start;
            double lastEnd = words[words.Count - 1].End;
            var line = CreateLine(sourceLineIdx, originalText, indentLevel, words, "NegationCall", ref nextLineNumber);
            AddIndentToken(line, indentLevel, firstStart, ref nextTokenId);

            if (words.Count == 1)
            {
                AddWordToken(line, MakeSafeIdentifier(words[0].CleanIdentifier, true, useTurkishCulture), CodeFlowTokenType.Function, words[0], sourceLineIdx, ref nextTokenId, true);
                AddPunctuationToken(line, pythonMode ? "()" : "();", CodeFlowTokenType.Bracket, lastEnd - 0.02, lastEnd, sourceLineIdx, false, ref nextTokenId);
            }
            else if (words.Count == 2)
            {
                // e.g. "Unutamadım seni" -> unutamadım(seni);
                AddWordToken(line, MakeSafeIdentifier(words[0].CleanIdentifier, true, useTurkishCulture), CodeFlowTokenType.Function, words[0], sourceLineIdx, ref nextTokenId, true);
                AddPunctuationToken(line, "(", CodeFlowTokenType.Bracket, words[0].End, words[1].Start, sourceLineIdx, false, ref nextTokenId);
                AddWordToken(line, MakeSafeIdentifier(words[1].CleanIdentifier, true, useTurkishCulture), CodeFlowTokenType.Parameter, words[1], sourceLineIdx, ref nextTokenId, true);
                AddPunctuationToken(line, pythonMode ? ")" : ");", CodeFlowTokenType.Bracket, lastEnd - 0.02, lastEnd, sourceLineIdx, false, ref nextTokenId);
            }
            else
            {
                AddWordToken(line, MakeSafeIdentifier(words[0].CleanIdentifier, true, useTurkishCulture), CodeFlowTokenType.Object, words[0], sourceLineIdx, ref nextTokenId, true);
                AddPunctuationToken(line, ".", CodeFlowTokenType.Punctuation, words[0].End, words[1].Start, sourceLineIdx, false, ref nextTokenId);
                AddCompoundWordsToken(line, words, 1, words.Count - 1, CodeFlowTokenType.Method, sourceLineIdx, useTurkishCulture, ref nextTokenId);
                AddPunctuationToken(line, pythonMode ? "()" : "();", CodeFlowTokenType.Bracket, lastEnd - 0.02, lastEnd, sourceLineIdx, false, ref nextTokenId);
            }

            line.FinalizeLine();
            outLines.Add(line);
            return words.Count;
        }

        static int EmitDeclarationOrPropertyLine(
            List<CodeFlowLine> outLines, int sourceLineIdx, string originalText, List<TimedWord> words,
            int indentLevel, bool pythonMode, bool tsMode, bool useTurkishCulture, double prevRevealEnd,
            string semanticKind, ref int nextLineNumber, ref int nextTokenId)
        {
            double firstStart = words[0].Start;
            double lastEnd = words[words.Count - 1].End;
            var line = CreateLine(sourceLineIdx, originalText, indentLevel, words, semanticKind, ref nextLineNumber);
            AddIndentToken(line, indentLevel, firstStart, ref nextTokenId);

            if (!pythonMode)
                AddDecorativePreToken(line, "const ", CodeFlowTokenType.Keyword, prevRevealEnd, firstStart, sourceLineIdx, ref nextTokenId);

            AddWordToken(line, MakeSafeIdentifier(words[0].CleanIdentifier, true, useTurkishCulture), CodeFlowTokenType.Identifier, words[0], sourceLineIdx, ref nextTokenId, true);
            if (!pythonMode && tsMode && words.Count >= 4)
            {
                AddPunctuationToken(line, ": ", CodeFlowTokenType.Punctuation, words[0].End, words[1].Start, sourceLineIdx, false, ref nextTokenId);
                AddWordToken(line, MakeSafeIdentifier(words[1].CleanIdentifier, false, useTurkishCulture), CodeFlowTokenType.Property, words[1], sourceLineIdx, ref nextTokenId, true);
                AddPunctuationToken(line, " = \"", CodeFlowTokenType.Operator, words[1].End, words[2].Start, sourceLineIdx, false, ref nextTokenId);
                for (int i = 2; i < words.Count; i++)
                {
                    if (i > 2) AddPunctuationToken(line, " ", CodeFlowTokenType.String, words[i].Start, words[i].Start, sourceLineIdx, true, ref nextTokenId);
                    AddWordToken(line, words[i].RawText.Replace("\"", "'"), CodeFlowTokenType.String, words[i], sourceLineIdx, ref nextTokenId, false);
                }
            }
            else
            {
                AddPunctuationToken(line, " = \"", CodeFlowTokenType.Operator, words[0].End, words[1].Start, sourceLineIdx, false, ref nextTokenId);
                for (int i = 1; i < words.Count; i++)
                {
                    if (i > 1) AddPunctuationToken(line, " ", CodeFlowTokenType.String, words[i].Start, words[i].Start, sourceLineIdx, true, ref nextTokenId);
                    AddWordToken(line, words[i].RawText.Replace("\"", "'"), CodeFlowTokenType.String, words[i], sourceLineIdx, ref nextTokenId, false);
                }
            }
            AddPunctuationToken(line, pythonMode ? "\"" : "\";", CodeFlowTokenType.String, lastEnd - 0.02, lastEnd, sourceLineIdx, false, ref nextTokenId);
            line.FinalizeLine();
            outLines.Add(line);
            return words.Count;
        }

        static int EmitReturnLine(
            List<CodeFlowLine> outLines, int sourceLineIdx, string originalText, List<TimedWord> words,
            int indentLevel, bool pythonMode, bool useTurkishCulture, double prevRevealEnd, ref int nextLineNumber, ref int nextTokenId)
        {
            double firstStart = words[0].Start;
            double lastEnd = words[words.Count - 1].End;
            var line = CreateLine(sourceLineIdx, originalText, indentLevel, words, "ReturnStatement", ref nextLineNumber);
            AddIndentToken(line, indentLevel, firstStart, ref nextTokenId);
            AddDecorativePreToken(line, "return ", CodeFlowTokenType.Keyword, prevRevealEnd, firstStart, sourceLineIdx, ref nextTokenId);
            AddCompoundWordsToken(line, words, 0, words.Count - 1, CodeFlowTokenType.Identifier, sourceLineIdx, useTurkishCulture, ref nextTokenId);
            if (!pythonMode)
                AddPunctuationToken(line, ";", CodeFlowTokenType.Punctuation, lastEnd - 0.01, lastEnd, sourceLineIdx, false, ref nextTokenId);
            line.FinalizeLine();
            outLines.Add(line);
            return words.Count;
        }

        static int EmitObjectMethodArgsLine(
            List<CodeFlowLine> outLines, int sourceLineIdx, string originalText, List<TimedWord> words,
            int indentLevel, bool withAwait, bool prefixMemory, bool pythonMode, bool useTurkishCulture,
            double prevRevealEnd, string semanticKind, ref int nextLineNumber, ref int nextTokenId)
        {
            double firstStart = words[0].Start;
            double lastEnd = words[words.Count - 1].End;
            var line = CreateLine(sourceLineIdx, originalText, indentLevel, words, semanticKind, ref nextLineNumber);
            AddIndentToken(line, indentLevel, firstStart, ref nextTokenId);

            if (withAwait)
                AddDecorativePreToken(line, "await ", CodeFlowTokenType.Keyword, prevRevealEnd, firstStart, sourceLineIdx, ref nextTokenId);

            if (prefixMemory && words.Count >= 2 && !PronounStart(words[0].RawText))
            {
                AddDecorativePreToken(line, "memory.", CodeFlowTokenType.Object, prevRevealEnd, firstStart, sourceLineIdx, ref nextTokenId);
                AddWordToken(line, MakeSafeIdentifier(words[0].CleanIdentifier, true, useTurkishCulture), CodeFlowTokenType.Method, words[0], sourceLineIdx, ref nextTokenId, true);
                AddPunctuationToken(line, "(", CodeFlowTokenType.Bracket, words[0].End, words[1].Start, sourceLineIdx, false, ref nextTokenId);
                AddCompoundWordsToken(line, words, 1, words.Count - 1, CodeFlowTokenType.Parameter, sourceLineIdx, useTurkishCulture, ref nextTokenId);
                AddPunctuationToken(line, pythonMode ? ")" : ");", CodeFlowTokenType.Bracket, lastEnd - 0.02, lastEnd, sourceLineIdx, false, ref nextTokenId);
                line.FinalizeLine();
                outLines.Add(line);
                return words.Count;
            }

            if (words.Count == 1)
            {
                AddWordToken(line, MakeSafeIdentifier(words[0].CleanIdentifier, true, useTurkishCulture), CodeFlowTokenType.Function, words[0], sourceLineIdx, ref nextTokenId, true);
                AddPunctuationToken(line, pythonMode ? "()" : "();", CodeFlowTokenType.Bracket, lastEnd - 0.02, lastEnd, sourceLineIdx, false, ref nextTokenId);
            }
            else if (words.Count == 2)
            {
                string o1 = MakeSafeIdentifier(words[0].CleanIdentifier, true, useTurkishCulture);
                string o2 = MakeSafeIdentifier(words[1].CleanIdentifier, true, useTurkishCulture);
                bool objFirst = PronounStart(words[0].RawText) || !LooksLikeVerb(words[0].RawText);
                if (objFirst)
                {
                    AddWordToken(line, o1, CodeFlowTokenType.Object, words[0], sourceLineIdx, ref nextTokenId, true);
                    AddPunctuationToken(line, ".", CodeFlowTokenType.Punctuation, words[0].End, words[1].Start, sourceLineIdx, false, ref nextTokenId);
                    AddWordToken(line, o2, CodeFlowTokenType.Method, words[1], sourceLineIdx, ref nextTokenId, true);
                    AddPunctuationToken(line, pythonMode ? "()" : "();", CodeFlowTokenType.Bracket, lastEnd - 0.02, lastEnd, sourceLineIdx, false, ref nextTokenId);
                }
                else
                {
                    AddWordToken(line, o1, CodeFlowTokenType.Function, words[0], sourceLineIdx, ref nextTokenId, true);
                    AddPunctuationToken(line, "(", CodeFlowTokenType.Bracket, words[0].End, words[1].Start, sourceLineIdx, false, ref nextTokenId);
                    AddWordToken(line, o2, CodeFlowTokenType.Parameter, words[1], sourceLineIdx, ref nextTokenId, true);
                    AddPunctuationToken(line, pythonMode ? ")" : ");", CodeFlowTokenType.Bracket, lastEnd - 0.02, lastEnd, sourceLineIdx, false, ref nextTokenId);
                }
            }
            else if (words.Count == 3)
            {
                // English SVO: "I remember you" -> i.remember(you);
                // Turkish SOV: "Kalbim seni bekliyor" -> kalbim.seniBekliyor();
                if (LooksLikeVerb(words[1].RawText))
                {
                    AddWordToken(line, MakeSafeIdentifier(words[0].CleanIdentifier, true, useTurkishCulture), CodeFlowTokenType.Object, words[0], sourceLineIdx, ref nextTokenId, true);
                    AddPunctuationToken(line, ".", CodeFlowTokenType.Punctuation, words[0].End, words[1].Start, sourceLineIdx, false, ref nextTokenId);
                    AddWordToken(line, MakeSafeIdentifier(words[1].CleanIdentifier, true, useTurkishCulture), CodeFlowTokenType.Method, words[1], sourceLineIdx, ref nextTokenId, true);
                    AddPunctuationToken(line, "(", CodeFlowTokenType.Bracket, words[1].End, words[2].Start, sourceLineIdx, false, ref nextTokenId);
                    AddWordToken(line, MakeSafeIdentifier(words[2].CleanIdentifier, true, useTurkishCulture), CodeFlowTokenType.Parameter, words[2], sourceLineIdx, ref nextTokenId, true);
                    AddPunctuationToken(line, pythonMode ? ")" : ");", CodeFlowTokenType.Bracket, lastEnd - 0.02, lastEnd, sourceLineIdx, false, ref nextTokenId);
                }
                else if (LooksLikeVerb(words[2].RawText) || words[0].CleanIdentifier.Length <= 7)
                {
                    AddWordToken(line, MakeSafeIdentifier(words[0].CleanIdentifier, true, useTurkishCulture), CodeFlowTokenType.Object, words[0], sourceLineIdx, ref nextTokenId, true);
                    AddPunctuationToken(line, ".", CodeFlowTokenType.Punctuation, words[0].End, words[1].Start, sourceLineIdx, false, ref nextTokenId);
                    AddCompoundWordsToken(line, words, 1, 2, CodeFlowTokenType.Method, sourceLineIdx, useTurkishCulture, ref nextTokenId);
                    AddPunctuationToken(line, pythonMode ? "()" : "();", CodeFlowTokenType.Bracket, lastEnd - 0.02, lastEnd, sourceLineIdx, false, ref nextTokenId);
                }
                else
                {
                    AddCompoundWordsToken(line, words, 0, 1, CodeFlowTokenType.Object, sourceLineIdx, useTurkishCulture, ref nextTokenId);
                    AddPunctuationToken(line, ".", CodeFlowTokenType.Punctuation, words[1].End, words[2].Start, sourceLineIdx, false, ref nextTokenId);
                    AddWordToken(line, MakeSafeIdentifier(words[2].CleanIdentifier, true, useTurkishCulture), CodeFlowTokenType.Method, words[2], sourceLineIdx, ref nextTokenId, true);
                    AddPunctuationToken(line, pythonMode ? "()" : "();", CodeFlowTokenType.Bracket, lastEnd - 0.02, lastEnd, sourceLineIdx, false, ref nextTokenId);
                }
            }
            else
            {
                int verbIdx = FindVerbIndex(words);
                if (verbIdx == 0)
                {
                    AddWordToken(line, MakeSafeIdentifier(words[0].CleanIdentifier, true, useTurkishCulture), CodeFlowTokenType.Function, words[0], sourceLineIdx, ref nextTokenId, true);
                    AddPunctuationToken(line, "(", CodeFlowTokenType.Bracket, words[0].End, words[1].Start, sourceLineIdx, false, ref nextTokenId);
                    AddCompoundWordsToken(line, words, 1, words.Count - 1, CodeFlowTokenType.Parameter, sourceLineIdx, useTurkishCulture, ref nextTokenId);
                    AddPunctuationToken(line, pythonMode ? ")" : ");", CodeFlowTokenType.Bracket, lastEnd - 0.02, lastEnd, sourceLineIdx, false, ref nextTokenId);
                }
                else
                {
                    int objEnd = Math.Max(0, Math.Min(verbIdx - 1, 1));
                    AddCompoundWordsToken(line, words, 0, objEnd, CodeFlowTokenType.Object, sourceLineIdx, useTurkishCulture, ref nextTokenId);
                    AddPunctuationToken(line, ".", CodeFlowTokenType.Punctuation, words[objEnd].End, words[objEnd + 1].Start, sourceLineIdx, false, ref nextTokenId);
                    int methEnd = Math.Min(words.Count - 1, objEnd + 1);
                    if (methEnd + 2 < words.Count && Prepositions.Contains(StripPunctuation(words[methEnd + 1].RawText)))
                        methEnd++;
                    AddCompoundWordsToken(line, words, objEnd + 1, methEnd, CodeFlowTokenType.Method, sourceLineIdx, useTurkishCulture, ref nextTokenId);
                    AddPunctuationToken(line, "(", CodeFlowTokenType.Bracket, words[methEnd].End, words[Math.Min(words.Count - 1, methEnd + 1)].Start, sourceLineIdx, false, ref nextTokenId);
                    if (methEnd + 1 < words.Count)
                        AddCompoundWordsToken(line, words, methEnd + 1, words.Count - 1, CodeFlowTokenType.Parameter, sourceLineIdx, useTurkishCulture, ref nextTokenId);
                    AddPunctuationToken(line, pythonMode ? ")" : ");", CodeFlowTokenType.Bracket, lastEnd - 0.02, lastEnd, sourceLineIdx, false, ref nextTokenId);
                }
            }

            line.FinalizeLine();
            outLines.Add(line);
            return words.Count;
        }

        static CodeFlowLine CreateLine(int sourceLineIdx, string originalText, int indentLevel, List<TimedWord> words, string semanticKind, ref int nextLineNumber)
        {
            return new CodeFlowLine
            {
                LineNumber = nextLineNumber++,
                SourceLineIndex = sourceLineIdx,
                IndentLevel = indentLevel,
                OriginalLyricText = originalText ?? "",
                StartTime = words[0].Start,
                EndTime = words[words.Count - 1].End,
                RevealStartTime = words[0].Start,
                RevealEndTime = words[words.Count - 1].End,
                BlockDepth = indentLevel,
                SemanticKind = semanticKind ?? "MethodCall"
            };
        }

        static CodeFlowLine BuildHeaderCommentOrDef(
            int sourceLineIdx, int indentLevel, string text, double startTime, double prevEnd,
            string semanticKind, ref int nextLineNumber, ref int nextTokenId, bool isKeywordDef, bool hasBreakpoint)
        {
            double clampedEnd = Math.Max(0.0, startTime);
            // Never allow preStart > clampedEnd when previous vocal End overlaps next chorus onset.
            double preStart = prevEnd >= clampedEnd
                ? clampedEnd
                : Math.Max(prevEnd, Math.Max(0.0, clampedEnd - 0.14));
            var line = new CodeFlowLine
            {
                LineNumber = nextLineNumber++,
                SourceLineIndex = sourceLineIdx,
                IndentLevel = indentLevel,
                OriginalLyricText = "",
                StartTime = preStart,
                EndTime = clampedEnd,
                RevealStartTime = preStart,
                RevealEndTime = clampedEnd,
                IsDecorative = true,
                HasBreakpoint = hasBreakpoint,
                BlockDepth = indentLevel,
                SemanticKind = semanticKind ?? "Structural"
            };
            AddIndentToken(line, indentLevel, preStart, ref nextTokenId);
            line.Tokens.Add(new CodeFlowToken
            {
                TokenId = nextTokenId++,
                TokenType = isKeywordDef ? CodeFlowTokenType.Function : CodeFlowTokenType.Keyword,
                DisplayText = text,
                SourceLineIndex = sourceLineIdx,
                StartTime = preStart,
                EndTime = clampedEnd,
                RevealStartTime = preStart,
                RevealEndTime = clampedEnd,
                IndentLevel = indentLevel,
                IsStructural = true,
                IsDecorative = true
            });
            line.FinalizeLine();
            return line;
        }

        static void EmitStructuralLine(
            List<CodeFlowLine> outLines, int sourceLineIdx, int indentLevel, string text, CodeFlowTokenType type,
            double atTime, double prevEnd, string semanticKind, ref int nextLineNumber, ref int nextTokenId)
        {
            double reveal = Math.Max(prevEnd, atTime);
            var line = new CodeFlowLine
            {
                LineNumber = nextLineNumber++,
                SourceLineIndex = sourceLineIdx,
                IndentLevel = indentLevel,
                StartTime = reveal,
                EndTime = reveal + 0.05,
                RevealStartTime = reveal,
                RevealEndTime = reveal + 0.05,
                IsDecorative = true,
                BlockDepth = indentLevel,
                SemanticKind = semanticKind ?? "Structural"
            };
            AddIndentToken(line, indentLevel, reveal, ref nextTokenId);
            line.Tokens.Add(new CodeFlowToken
            {
                TokenId = nextTokenId++,
                TokenType = type,
                DisplayText = text,
                SourceLineIndex = sourceLineIdx,
                StartTime = reveal,
                EndTime = reveal + 0.05,
                RevealStartTime = reveal,
                RevealEndTime = reveal + 0.05,
                IndentLevel = indentLevel,
                IsStructural = true,
                IsDecorative = true
            });
            line.FinalizeLine();
            outLines.Add(line);
        }

        static void AddIndentToken(CodeFlowLine line, int indentLevel, double atTime, ref int nextTokenId)
        {
            if (indentLevel <= 0) return;
            line.Tokens.Add(new CodeFlowToken
            {
                TokenId = nextTokenId++,
                TokenType = CodeFlowTokenType.Indent,
                DisplayText = new string(' ', indentLevel * 4),
                SourceLineIndex = line.SourceLineIndex,
                StartTime = atTime,
                EndTime = atTime,
                RevealStartTime = atTime,
                RevealEndTime = atTime,
                IndentLevel = indentLevel,
                IsStructural = true,
                IsDecorative = true
            });
        }

        static void AddDecorativePreToken(
            CodeFlowLine line, string text, CodeFlowTokenType type, double prevRevealEnd, double vocalStart,
            int sourceLineIdx, ref int nextTokenId)
        {
            double leadStart = Math.Max(prevRevealEnd, Math.Max(0, vocalStart - 0.12));
            line.Tokens.Add(new CodeFlowToken
            {
                TokenId = nextTokenId++,
                TokenType = type,
                DisplayText = text,
                SourceLineIndex = sourceLineIdx,
                StartTime = leadStart,
                EndTime = vocalStart,
                RevealStartTime = leadStart,
                RevealEndTime = vocalStart,
                IndentLevel = line.IndentLevel,
                IsStructural = true,
                IsDecorative = true
            });
            if (leadStart < line.RevealStartTime) line.RevealStartTime = leadStart;
        }

        static void AddPunctuationToken(
            CodeFlowLine line, string text, CodeFlowTokenType type, double start, double end,
            int sourceLineIdx, bool whitespace, ref int nextTokenId)
        {
            double s = Math.Max(0, start);
            double e = Math.Max(s, end);
            line.Tokens.Add(new CodeFlowToken
            {
                TokenId = nextTokenId++,
                TokenType = whitespace ? CodeFlowTokenType.Whitespace : type,
                DisplayText = text,
                SourceLineIndex = sourceLineIdx,
                StartTime = s,
                EndTime = e,
                RevealStartTime = s,
                RevealEndTime = e,
                IndentLevel = line.IndentLevel,
                IsStructural = true,
                IsDecorative = true
            });
        }

        static void AddWordToken(
            CodeFlowLine line, string displayText, CodeFlowTokenType type, TimedWord wd, int sourceLineIdx, ref int nextTokenId, bool guardReserved)
        {
            string finalDisplay = string.IsNullOrEmpty(displayText) ? MakeSafeFallbackName(wd.RawText, wd.Index) : displayText;
            if (guardReserved) finalDisplay = GuardReservedIdentifier(finalDisplay);
            var tok = new CodeFlowToken
            {
                TokenId = nextTokenId++,
                TokenType = type,
                DisplayText = finalDisplay,
                OriginalText = wd.RawText,
                OriginalWordIndex = wd.Index,
                SourceLineIndex = sourceLineIdx,
                SourceWordIndices = new[] { wd.Index },
                StartTime = wd.Start,
                EndTime = wd.End,
                RevealStartTime = wd.Start,
                RevealEndTime = wd.End,
                IndentLevel = line.IndentLevel,
                IsStructural = false,
                IsDecorative = false,
                IsEstimated = wd.IsEstimated
            };
            tok.WordSubSpans.Add(new CodeFlowWordSubSpan
            {
                OriginalWordIndex = wd.Index,
                CharStartInToken = 0,
                CharLengthInToken = finalDisplay.Length,
                RevealStartTime = wd.Start,
                RevealEndTime = wd.End
            });
            line.Tokens.Add(tok);
        }

        static int EmitWrappedCallLines(
            List<CodeFlowLine> outLines,
            int sourceLineIdx,
            string originalText,
            List<TimedWord> words,
            int indentLevel,
            bool pythonMode,
            bool useTurkishCulture,
            ref int nextLineNumber,
            ref int nextTokenId)
        {
            // Line 1: <word0>.<word1>("<word2..mid>",
            // Line 2:     "<mid+1..end>");
            int splitIdx = Math.Max(3, Math.Min(words.Count - 2, (words.Count + 2) / 2));
            var firstWords = new List<TimedWord>();
            for (int i = 0; i <= splitIdx; i++) firstWords.Add(words[i]);
            var secondWords = new List<TimedWord>();
            for (int i = splitIdx + 1; i < words.Count; i++) secondWords.Add(words[i]);

            var line1 = CreateLine(sourceLineIdx, originalText, indentLevel, firstWords, "WrappedCall", ref nextLineNumber);
            AddIndentToken(line1, indentLevel, words[0].Start, ref nextTokenId);
            AddWordToken(line1, MakeSafeIdentifier(words[0].CleanIdentifier, true, useTurkishCulture), CodeFlowTokenType.Object, words[0], sourceLineIdx, ref nextTokenId, true);
            AddPunctuationToken(line1, ".", CodeFlowTokenType.Punctuation, words[0].End, words[1].Start, sourceLineIdx, false, ref nextTokenId);
            AddWordToken(line1, MakeSafeIdentifier(words[1].CleanIdentifier, true, useTurkishCulture), CodeFlowTokenType.Method, words[1], sourceLineIdx, ref nextTokenId, true);
            AddPunctuationToken(line1, "(", CodeFlowTokenType.Bracket, words[1].End, words[2].Start, sourceLineIdx, false, ref nextTokenId);
            AddQuotedWordsToken(line1, words, 2, splitIdx, sourceLineIdx, ref nextTokenId);
            AddPunctuationToken(line1, ",", CodeFlowTokenType.Punctuation, words[splitIdx].End, secondWords[0].Start, sourceLineIdx, false, ref nextTokenId);
            line1.FinalizeLine();
            outLines.Add(line1);

            var line2 = CreateLine(sourceLineIdx, originalText, indentLevel + 1, secondWords, "WrappedCallCont", ref nextLineNumber);
            AddIndentToken(line2, indentLevel + 1, secondWords[0].Start, ref nextTokenId);
            AddQuotedWordsToken(line2, words, splitIdx + 1, words.Count - 1, sourceLineIdx, ref nextTokenId);
            double lastEnd = words[words.Count - 1].End;
            AddPunctuationToken(line2, pythonMode ? ")" : ");", CodeFlowTokenType.Bracket, Math.Max(secondWords[0].Start, lastEnd - 0.02), lastEnd, sourceLineIdx, false, ref nextTokenId);
            line2.FinalizeLine();
            outLines.Add(line2);
            return words.Count;
        }

        static void AddQuotedWordsToken(
            CodeFlowLine line, List<TimedWord> words, int startIdx, int endIdx,
            int sourceLineIdx, ref int nextTokenId)
        {
            var sb = new StringBuilder();
            var origSb = new StringBuilder();
            var wordIndices = new List<int>();
            var subSpans = new List<CodeFlowWordSubSpan>();

            sb.Append('"');
            for (int i = startIdx; i <= endIdx; i++)
            {
                var wd = words[i];
                if (i > startIdx) sb.Append(' ');
                string piece = (wd.RawText ?? "").Replace("\"", "'");
                if (string.IsNullOrEmpty(piece)) piece = MakeSafeFallbackName(wd.RawText, wd.Index);
                int cStart = sb.Length;
                sb.Append(piece);
                if (origSb.Length > 0) origSb.Append(' ');
                origSb.Append(wd.RawText);
                wordIndices.Add(wd.Index);
                subSpans.Add(new CodeFlowWordSubSpan
                {
                    OriginalWordIndex = wd.Index,
                    CharStartInToken = cStart,
                    CharLengthInToken = piece.Length,
                    RevealStartTime = wd.Start,
                    RevealEndTime = wd.End
                });
            }
            sb.Append('"');

            var tok = new CodeFlowToken
            {
                TokenId = nextTokenId++,
                TokenType = CodeFlowTokenType.String,
                DisplayText = sb.ToString(),
                OriginalText = origSb.ToString(),
                OriginalWordIndex = words[startIdx].Index,
                SourceLineIndex = sourceLineIdx,
                SourceWordIndices = wordIndices.ToArray(),
                WordSubSpans = subSpans,
                StartTime = words[startIdx].Start,
                EndTime = words[endIdx].End,
                RevealStartTime = words[startIdx].Start,
                RevealEndTime = words[endIdx].End,
                IndentLevel = line.IndentLevel,
                IsStructural = false,
                IsDecorative = false,
                IsEstimated = words[startIdx].IsEstimated
            };
            line.Tokens.Add(tok);
        }

        static void AddCompoundWordsToken(
            CodeFlowLine line, List<TimedWord> words, int startIdx, int endIdx, CodeFlowTokenType type,
            int sourceLineIdx, bool useTurkishCulture, ref int nextTokenId)
        {
            // Avoid unreadable giant camelCase parameter identifiers (e.g. > 22 chars across 3+ words); use readable string literal instead.
            if (type == CodeFlowTokenType.Parameter && endIdx - startIdx >= 2)
            {
                int estLen = 0;
                for (int i = startIdx; i <= endIdx; i++)
                    estLen += (words[i].CleanIdentifier != null ? words[i].CleanIdentifier.Length : 4);
                if (estLen > 22)
                {
                    AddQuotedWordsToken(line, words, startIdx, endIdx, sourceLineIdx, ref nextTokenId);
                    return;
                }
            }

            var sb = new StringBuilder();
            var origSb = new StringBuilder();
            var wordIndices = new List<int>();
            var subSpans = new List<CodeFlowWordSubSpan>();

            for (int i = startIdx; i <= endIdx; i++)
            {
                var wd = words[i];
                string piece = MakeCamelCase(wd.CleanIdentifier, i == startIdx, useTurkishCulture);
                if (string.IsNullOrEmpty(piece)) piece = MakeSafeFallbackName(wd.RawText, wd.Index);
                int cStart = sb.Length;
                sb.Append(piece);
                if (origSb.Length > 0) origSb.Append(' ');
                origSb.Append(wd.RawText);
                wordIndices.Add(wd.Index);
                subSpans.Add(new CodeFlowWordSubSpan
                {
                    OriginalWordIndex = wd.Index,
                    CharStartInToken = cStart,
                    CharLengthInToken = piece.Length,
                    RevealStartTime = wd.Start,
                    RevealEndTime = wd.End
                });
            }

            string combined = GuardReservedIdentifier(sb.ToString());
            var tok = new CodeFlowToken
            {
                TokenId = nextTokenId++,
                TokenType = type,
                DisplayText = combined,
                OriginalText = origSb.ToString(),
                OriginalWordIndex = words[startIdx].Index,
                SourceLineIndex = sourceLineIdx,
                SourceWordIndices = wordIndices.ToArray(),
                WordSubSpans = subSpans,
                StartTime = words[startIdx].Start,
                EndTime = words[endIdx].End,
                RevealStartTime = words[startIdx].Start,
                RevealEndTime = words[endIdx].End,
                IndentLevel = line.IndentLevel,
                IsStructural = false,
                IsDecorative = false,
                IsEstimated = words[startIdx].IsEstimated
            };
            line.Tokens.Add(tok);
        }

        public static string SanitizeIdentifier(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return "";
            var sb = new StringBuilder(raw.Length);
            for (int i = 0; i < raw.Length; i++)
            {
                char ch = raw[i];
                if (char.IsLetterOrDigit(ch) || ch == '_')
                    sb.Append(ch);
            }
            string s = sb.ToString();
            if (s.Length > 0 && char.IsDigit(s[0]))
                s = "_" + s;
            return s;
        }

        public static string GuardReservedIdentifier(string identifier)
        {
            if (string.IsNullOrEmpty(identifier)) return "";
            return ReservedKeywords.Contains(identifier) ? (identifier + "_") : identifier;
        }

        static string MakeSafeIdentifier(string cleanWord, bool firstLower, bool turkishCulture)
        {
            return GuardReservedIdentifier(MakeCamelCase(cleanWord, firstLower, turkishCulture));
        }

        public static string MakeCamelCase(string cleanWord, bool firstLower, bool turkishCulture = false)
        {
            if (string.IsNullOrEmpty(cleanWord)) return "";
            // Never let tr-TR OS locale turn English 'I' into dotless Turkish 'ı' unless text is Turkish
            bool trWord = turkishCulture || ContainsTurkishChars(cleanWord);
            var culture = trWord ? CultureInfo.GetCultureInfo("tr-TR") : CultureInfo.InvariantCulture;
            if (firstLower)
            {
                char first = char.ToLower(cleanWord[0], culture);
                return cleanWord.Length == 1 ? first.ToString() : first + cleanWord.Substring(1);
            }
            char upper = char.ToUpper(cleanWord[0], culture);
            return cleanWord.Length == 1 ? upper.ToString() : upper + cleanWord.Substring(1);
        }

        static bool ContainsTurkishChars(string s)
        {
            for (int i = 0; i < s.Length; i++)
            {
                char ch = s[i];
                if (ch == 'ç' || ch == 'Ç' || ch == 'ğ' || ch == 'Ğ' || ch == 'ı' || ch == 'İ'
                    || ch == 'ö' || ch == 'Ö' || ch == 'ş' || ch == 'Ş' || ch == 'ü' || ch == 'Ü')
                    return true;
            }
            return false;
        }

        static string MakeSafeFallbackName(string raw, int index)
        {
            string s = SanitizeIdentifier(raw);
            return string.IsNullOrEmpty(s) ? ("w" + index) : s;
        }

        static string StripPunctuation(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "";
            var sb = new StringBuilder(raw.Length);
            for (int i = 0; i < raw.Length; i++)
            {
                char c = raw[i];
                if (char.IsLetterOrDigit(c) || c == '\'') sb.Append(c);
            }
            return sb.ToString();
        }

        static bool PronounStart(string raw)
        {
            string clean = StripPunctuation(raw);
            return EnglishPronouns.Contains(clean) || TurkishPronouns.Contains(clean);
        }

        static bool LooksLikeVerb(string raw)
        {
            string clean = StripPunctuation(raw).ToLowerInvariant();
            if (string.IsNullOrEmpty(clean)) return false;
            if (EnglishVerbs.Contains(clean)) return true;
            foreach (var suf in TurkishVerbSuffixes)
            {
                if (clean.Length > suf.Length + 1 && clean.EndsWith(suf, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        static int FindVerbIndex(List<TimedWord> words)
        {
            for (int i = 0; i < words.Count; i++)
                if (LooksLikeVerb(words[i].RawText)) return i;
            return Math.Min(1, Math.Max(0, words.Count - 1));
        }

        static int FindPrepositionAfterVerb(List<TimedWord> words)
        {
            if (words.Count < 3) return -1;
            for (int i = 2; i < words.Count; i++)
            {
                if (Prepositions.Contains(StripPunctuation(words[i].RawText)) && LooksLikeVerb(words[i - 1].RawText))
                    return i;
            }
            return -1;
        }

        static bool ContainsAnyWord(List<TimedWord> words, HashSet<string> set)
        {
            for (int i = 0; i < words.Count; i++)
            {
                if (set.Contains(StripPunctuation(words[i].RawText))) return true;
            }
            return false;
        }

        static int FindFirstMatchingWordIndex(List<TimedWord> words, HashSet<string> set)
        {
            for (int i = 0; i < words.Count; i++)
                if (set.Contains(StripPunctuation(words[i].RawText))) return i;
            return -1;
        }

        static string NormalizeLineForMatch(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return "";
            var sb = new StringBuilder();
            bool prevSpace = false;
            string trim = text.Trim().ToLowerInvariant();
            for (int i = 0; i < trim.Length; i++)
            {
                char c = trim[i];
                if (char.IsLetterOrDigit(c))
                {
                    sb.Append(c);
                    prevSpace = false;
                }
                else if (!prevSpace)
                {
                    sb.Append(' ');
                    prevSpace = true;
                }
            }
            return sb.ToString().Trim();
        }

        static string TruncateForComment(string text, int maxLen)
        {
            string s = (text ?? "").Trim();
            if (s.Length <= maxLen) return s;
            return s.Substring(0, Math.Max(4, maxLen - 1)) + "…";
        }
    }
}
