using System;
using System.Collections.Generic;
using System.Globalization;
using Ahenk.Domain;

namespace Ahenk.UI.LyricsEngine.CodeFlow
{
    // Automatic Story Director 2.0 for Code Flow Studio.
    // Generates experience-aware, varied contextual IDE events (SearchPanel, Autocomplete,
    // InlineDiagnostic, FindAndReplace, MemoryInspector, TerminalOutput) from lyrics &
    // compiled code without requiring user-authored JSON files.
    internal static class CodeFlowStoryDirector
    {
        static readonly string[] SearchTerms = { "search", "searching", "find", "looking", "arıyorum", "aradım", "bulamadım", "nerede" };
        static readonly string[] MemoryTerms = { "remember", "remembers", "memory", "memories", "hatırlıyorum", "hatırla", "anı", "anılar", "unutamadım" };
        static readonly string[] BrokenTerms = { "broken", "lost", "error", "fade", "fading", "missing", "kırıldı", "kayboldum", "bitti", "yok" };
        static readonly string[] WaitTerms = { "wait", "waiting", "await", "bekle", "bekliyorum", "bekliyor" };

        static readonly Dictionary<string, string[]> PrefixCatalog = BuildPrefixCatalog();

        static Dictionary<string, string[]> BuildPrefixCatalog()
        {
            var d = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
            d["re"] = new[] { "replay()", "returnTo()", "resolve()", "recall()" };
            d["be"] = new[] { "bekleAsync()", "bellekAra()", "belirle()" };
            d["ar"] = new[] { "araAsync()", "aramayaDevam()", "arşivle()" };
            d["ha"] = new[] { "hatırlaAsync()", "hayalKur()", "hafızaAç()" };
            d["un"] = new[] { "unutmaAsync()", "unfold()", "unitSync()" };
            d["se"] = new[] { "search()", "selectCue()", "setMemory()" };
            d["lo"] = new[] { "locate()", "lockState()", "loopNext()" };
            d["wa"] = new[] { "waitCue()", "watchSignal()", "warmFade()" };
            d["fa"] = new[] { "fadeOut()", "fallBack()", "fastSeek()" };
            d["fi"] = new[] { "findAll()", "filterBy()", "finalize()" };
            d["br"] = new[] { "bridgeTo()", "breakLoop()", "brighten()" };
            d["ka"] = new[] { "kaydet()", "kalpAtışı()", "kapat()" };
            d["ge"] = new[] { "geceAç()", "geriDön()", "geçişYap()" };
            d["du"] = new[] { "duraklat()", "duyguAç()", "durumAl()" };
            d["sa"] = new[] { "sakla()", "sahneKur()", "satırSeç()" };
            d["ya"] = new[] { "yanıtla()", "yansıt()", "yazdır()" };
            d["si"] = new[] { "signal()", "silence()", "syncBar()" };
            d["st"] = new[] { "startCue()", "stateOf()", "stream()" };
            d["tr"] = new[] { "trace()", "trackPos()", "trigger()" };
            d["ch"] = new[] { "chorus()", "channel()", "checkCue()" };
            d["pl"] = new[] { "play()", "playback()", "placeCue()" };
            d["co"] = new[] { "connect()", "commit()", "continue()" };
            d["dr"] = new[] { "dream()", "drift()", "drawLine()" };
            d["li"] = new[] { "listen()", "linkCue()", "lineSync()" };
            d["mi"] = new[] { "mirror()", "missing()", "mixDown()" };
            d["mo"] = new[] { "moment()", "monitor()", "moveNext()" };
            d["ni"] = new[] { "night()", "nodeAt()", "nextBeat()" };
            d["sh"] = new[] { "shadow()", "shiftTo()", "showCue()" };
            d["ho"] = new[] { "hold()", "horizon()", "hookCue()" };
            d["ke"] = new[] { "keep()", "keyFrame()", "keySync()" };
            return d;
        }

        public static List<CodeFlowStoryEvent> BuildEvents(
            CodeFlowDocument doc,
            IList<Line> sourceLines,
            CodeFlowCompileOptions options)
        {
            var events = new List<CodeFlowStoryEvent>();
            if (doc == null || doc.Lines == null || doc.Lines.Count == 0 || options == null || !options.StoryEnabled)
                return events;

            CodeFlowExperienceProfile profile = CodeFlowExperienceProfile.Resolve(options.Experience);
            string exp = profile.ExperienceName ?? "AutomaticDirector";

            // MinimalCode & ClassicCodeFlow stay completely free of story popups.
            if (string.Equals(exp, "MinimalCode", StringComparison.OrdinalIgnoreCase)
                || string.Equals(exp, "ClassicCodeFlow", StringComparison.OrdinalIgnoreCase))
            {
                return events;
            }

            bool isCinematic = string.Equals(exp, "CinematicIDE", StringComparison.OrdinalIgnoreCase);
            bool isClassicIde = string.Equals(exp, "ClassicIDE", StringComparison.OrdinalIgnoreCase);
            bool isStoryMode = string.Equals(exp, "StoryMode", StringComparison.OrdinalIgnoreCase);

            double baseCooldown = options.StoryFrequency == "Low" ? 12.0 : (options.StoryFrequency == "High" ? 3.8 : 6.0);
            double cooldown = baseCooldown * Math.Max(0.45, profile.StoryCooldownMultiplier);
            double diagCooldown = (isCinematic ? 10.5 : (isStoryMode ? 3.6 : 4.5)) * (isCinematic ? Math.Max(1.0, profile.StoryCooldownMultiplier * 0.65) : 1.0);
            double minAnyGap = isStoryMode ? Math.Max(2.2, cooldown * 0.55) : (isCinematic ? 8.0 : 2.6);

            double lastPopupEnd = -100.0;
            double lastDiagEnd = -100.0;
            double lastAnyStart = -100.0;
            int lastEventLineIndex = -10;
            CodeFlowWidgetKind lastKind = CodeFlowWidgetKind.None;
            int eventId = 1;
            var usedKindsRecently = new Dictionary<CodeFlowWidgetKind, double>();

            string prevLyricText = null;

            for (int i = 0; i < doc.Lines.Count; i++)
            {
                var line = doc.Lines[i];
                if (line.IsDecorative && !line.IsChorusCall && !line.IsLoopHeader && !line.IsChorusHeader)
                    continue;

                string orig = (line.OriginalLyricText ?? "").Trim();
                double at = line.RevealStartTime;
                double end = Math.Max(at + 1.6, line.RevealEndTime);

                // Never attach widgets to every single consecutive line
                bool isAdjacentLine = (i == lastEventLineIndex + 1) && (at - lastAnyStart < minAnyGap);

                CodeFlowWidgetKind chosen = CodeFlowWidgetKind.None;
                string title = "";
                string query = "";
                string result = "";
                string[] suggestions = new string[0];
                string diagMsg = "";
                bool isWarn = false;
                double openDelay = 0.20;
                int matchCount = 1;
                string sourceLabel = "Current track";
                string statusLabel = "FOUND";
                string replaceFrom = "";
                string replaceTo = "";
                int anchorCol = 0;
                int selStart = 0;
                int selLen = 0;
                string matchedPrefix = "";

                if (isCinematic)
                {
                    // CinematicIDE: very rare non-intrusive InlineDiagnostic only (no floating popups).
                    if (!isAdjacentLine && !line.IsDecorative && HasWholeWord(orig, BrokenTerms) && at >= lastDiagEnd + diagCooldown)
                    {
                        chosen = CodeFlowWidgetKind.InlineDiagnostic;
                        BuildDiagnosticPayload(orig, line, out title, out diagMsg, out isWarn, out statusLabel, out selStart, out selLen);
                        openDelay = 0.16;
                    }
                }
                else if (isClassicIde)
                {
                    // ClassicIDE: clean IDE Autocomplete & InlineDiagnostic only.
                    if (!isAdjacentLine && !line.IsDecorative && HasWholeWord(orig, BrokenTerms) && at >= lastDiagEnd + diagCooldown)
                    {
                        chosen = CodeFlowWidgetKind.InlineDiagnostic;
                        BuildDiagnosticPayload(orig, line, out title, out diagMsg, out isWarn, out statusLabel, out selStart, out selLen);
                        openDelay = 0.14;
                    }
                    else if (!isAdjacentLine && !line.IsDecorative && at >= lastPopupEnd + cooldown && line.Tokens.Count >= 3)
                    {
                        if (CanOfferAutocomplete(line, out suggestions, out query, out matchedPrefix, out anchorCol))
                        {
                            chosen = CodeFlowWidgetKind.Autocomplete;
                            title = "IntelliSense";
                            statusLabel = "SUGGEST";
                            openDelay = 0.18;
                            selStart = anchorCol;
                            selLen = query.Length;
                        }
                    }
                }
                else
                {
                    // AutomaticDirector & StoryMode: full contextual widget suite.
                    if (!line.IsDecorative && HasWholeWord(orig, BrokenTerms) && at >= lastDiagEnd + diagCooldown && lastKind != CodeFlowWidgetKind.InlineDiagnostic)
                    {
                        chosen = CodeFlowWidgetKind.InlineDiagnostic;
                        BuildDiagnosticPayload(orig, line, out title, out diagMsg, out isWarn, out statusLabel, out selStart, out selLen);
                        openDelay = 0.14;
                    }
                    else if (at < lastPopupEnd + cooldown)
                    {
                        if (line.IsChorusHeader && lastKind != CodeFlowWidgetKind.TerminalOutput && !isAdjacentLine)
                        {
                            events.Add(new CodeFlowStoryEvent
                            {
                                EventId = eventId++,
                                Kind = CodeFlowWidgetKind.TerminalOutput,
                                StartTime = Math.Max(0, at - 0.1),
                                EndTime = at + 2.5,
                                TargetLineNumber = line.LineNumber,
                                SourceLineIndex = line.SourceLineIndex,
                                Title = "AHENK TERMINAL",
                                QueryText = "> running chorus()...",
                                ResultText = "status: synchronized",
                                StatusLabel = "SYNCED",
                                SourceLabel = "Runtime",
                                OpenDelaySec = 0.08
                            });
                            lastKind = CodeFlowWidgetKind.TerminalOutput;
                            lastAnyStart = Math.Max(0, at - 0.1);
                            lastEventLineIndex = i;
                        }
                    }
                    else if (!isAdjacentLine && HasWholeWord(orig, SearchTerms))
                    {
                        chosen = CodeFlowWidgetKind.SearchPanel;
                        title = "Search memories";
                        query = ExtractKeyTokenForQuery(line, orig, out selStart, out selLen);
                        matchCount = CountWordMatchesInDocument(doc, query);
                        result = matchCount == 1 ? "1 match found" : string.Format(CultureInfo.InvariantCulture, "{0} matches found", matchCount);
                        sourceLabel = "Current track";
                        statusLabel = "FOUND";
                        openDelay = 0.28;
                    }
                    else if (!isAdjacentLine && HasWholeWord(orig, MemoryTerms))
                    {
                        chosen = CodeFlowWidgetKind.MemoryInspector;
                        title = "Memory Inspector";
                        query = string.IsNullOrWhiteSpace(options.TrackTitle) ? "track" : options.TrackTitle;
                        sourceLabel = string.IsNullOrWhiteSpace(options.TrackArtist) ? "Current track" : options.TrackArtist;
                        result = "state: remembering";
                        statusLabel = "PINNED";
                        openDelay = 0.20;
                    }
                    else if (!isAdjacentLine && (line.IsLoopHeader || (prevLyricText != null && TryDiffOneWord(prevLyricText, orig, out replaceFrom, out replaceTo))))
                    {
                        chosen = CodeFlowWidgetKind.FindAndReplace;
                        if (!string.IsNullOrEmpty(replaceFrom) && !string.IsNullOrEmpty(replaceTo))
                        {
                            title = "Find & Replace";
                            query = replaceFrom;
                            result = replaceFrom + " -> " + replaceTo;
                            statusLabel = "REPLACED";
                            matchCount = 1;
                        }
                        else
                        {
                            title = "Repeat Loop";
                            query = ExtractKeyTokenForQuery(line, orig, out selStart, out selLen);
                            if (string.Equals(query, "cue", StringComparison.OrdinalIgnoreCase) && i + 1 < doc.Lines.Count)
                            {
                                int dummyS, dummyL;
                                string bodyQ = ExtractKeyTokenForQuery(doc.Lines[i + 1], doc.Lines[i + 1].OriginalLyricText, out dummyS, out dummyL);
                                if (!string.IsNullOrWhiteSpace(bodyQ) && !string.Equals(bodyQ, "cue", StringComparison.OrdinalIgnoreCase))
                                    query = bodyQ;
                            }
                            matchCount = Math.Max(1, line.RepeatCount);
                            result = line.RepeatCount > 1
                                ? string.Format(CultureInfo.InvariantCulture, "x{0} passes", line.RepeatCount)
                                : "iteration++";
                            statusLabel = "ACTIVE";
                        }
                        openDelay = 0.18;
                    }
                    else if (!isAdjacentLine && (HasWholeWord(orig, WaitTerms) || line.IsChorusCall))
                    {
                        chosen = CodeFlowWidgetKind.TerminalOutput;
                        title = "AHENK TERMINAL";
                        query = line.IsChorusCall ? "> chorus.replay()" : "> await vocal.cue()";
                        result = "active timeline synced";
                        sourceLabel = "Runtime";
                        statusLabel = "SYNCED";
                        openDelay = 0.10;
                    }
                    else if (!isAdjacentLine && !line.IsDecorative && line.Tokens.Count >= 3
                        && CanOfferAutocomplete(line, out suggestions, out query, out matchedPrefix, out anchorCol))
                    {
                        chosen = CodeFlowWidgetKind.Autocomplete;
                        title = "IntelliSense";
                        statusLabel = "SUGGEST";
                        openDelay = 0.18;
                        selStart = anchorCol;
                        selLen = query.Length;
                    }
                }

                if (!line.IsDecorative && !string.IsNullOrWhiteSpace(orig))
                    prevLyricText = orig;

                if (chosen == CodeFlowWidgetKind.None) continue;

                // Never emit two consecutive identical widget kinds
                if (chosen == lastKind) continue;

                // Prevent boring repetitive frequency for the same widget kind
                double prevSame;
                double repeatWindow = isStoryMode ? cooldown * 1.15 : cooldown * 1.55;
                if (usedKindsRecently.TryGetValue(chosen, out prevSame) && (at - prevSame) < repeatWindow)
                    continue;

                double dur = chosen == CodeFlowWidgetKind.InlineDiagnostic ? 2.6 : (chosen == CodeFlowWidgetKind.SearchPanel ? 3.4 : 3.2);
                double evtEnd = Math.Max(end + 0.4, at + dur);

                events.Add(new CodeFlowStoryEvent
                {
                    EventId = eventId++,
                    Kind = chosen,
                    StartTime = at,
                    EndTime = evtEnd,
                    TargetLineNumber = line.LineNumber,
                    SourceLineIndex = line.SourceLineIndex,
                    Title = title,
                    QueryText = query,
                    ResultText = result,
                    Suggestions = suggestions,
                    ReplaceFrom = replaceFrom,
                    ReplaceTo = replaceTo,
                    DiagnosticMessage = diagMsg,
                    IsWarning = isWarn,
                    OpenDelaySec = openDelay,
                    MatchCount = matchCount,
                    SourceLabel = sourceLabel,
                    StatusLabel = statusLabel,
                    AnchorColInLine = anchorCol,
                    SelectionStartCol = selStart,
                    SelectionLength = selLen,
                    MatchedPrefix = matchedPrefix
                });

                usedKindsRecently[chosen] = at;
                lastKind = chosen;
                lastAnyStart = at;
                lastEventLineIndex = i;
                if (chosen == CodeFlowWidgetKind.InlineDiagnostic) lastDiagEnd = evtEnd;
                else lastPopupEnd = evtEnd;
            }

            // Preserve custom LyricStoryDocument cues 100%
            if (options.CustomStory != null && options.CustomStory.Cues != null)
            {
                for (int c = 0; c < options.CustomStory.Cues.Count; c++)
                {
                    var cue = options.CustomStory.Cues[c];
                    double dur = cue.End.HasValue && cue.End.Value > cue.Time ? (cue.End.Value - cue.Time) : Math.Max(1.5, cue.Duration);
                    CodeFlowWidgetKind wk = CodeFlowWidgetKind.TerminalOutput;
                    if (cue.EventType == LyricStoryEventType.SearchCard) wk = CodeFlowWidgetKind.SearchPanel;
                    else if (cue.EventType == LyricStoryEventType.MemoryScan) wk = CodeFlowWidgetKind.MemoryInspector;
                    else if (cue.EventType == LyricStoryEventType.RepeatCounter) wk = CodeFlowWidgetKind.FindAndReplace;

                    events.Add(new CodeFlowStoryEvent
                    {
                        EventId = eventId++,
                        Kind = wk,
                        StartTime = cue.Time,
                        EndTime = cue.Time + dur,
                        TargetLineNumber = FindClosestLineNumber(doc, cue.Time),
                        Title = cue.Title ?? "Story",
                        QueryText = cue.Subtitle ?? "",
                        ResultText = cue.RepeatCount > 1 ? ("x" + cue.RepeatCount) : "custom cue",
                        MatchCount = cue.RepeatCount > 1 ? cue.RepeatCount : 1,
                        SourceLabel = "Story cue",
                        StatusLabel = "FOUND",
                        OpenDelaySec = 0.0
                    });
                }
            }

            events.Sort((a, b) => a.StartTime.CompareTo(b.StartTime));
            return events;
        }

        public static CodeFlowStoryEvent FindActiveEvent(CodeFlowDocument doc, double mediaTime, LyricTypographyOptions opt)
        {
            if (doc == null || doc.StoryEvents == null || doc.StoryEvents.Count == 0) return null;
            if (opt != null && !opt.CodeFlowStoryEnabled) return null;

            for (int i = doc.StoryEvents.Count - 1; i >= 0; i--)
            {
                var ev = doc.StoryEvents[i];
                if (mediaTime >= ev.StartTime && mediaTime <= ev.EndTime)
                {
                    if (opt != null)
                    {
                        if (ev.Kind == CodeFlowWidgetKind.SearchPanel && !opt.CodeFlowSearchOverlays) continue;
                        if (ev.Kind == CodeFlowWidgetKind.Autocomplete && !opt.CodeFlowAutocomplete) continue;
                        if (ev.Kind == CodeFlowWidgetKind.InlineDiagnostic && !opt.CodeFlowDiagnosticsWidgets) continue;
                        if (ev.Kind == CodeFlowWidgetKind.TerminalOutput && !opt.CodeFlowTerminalEvents) continue;
                    }
                    return ev;
                }
            }
            return null;
        }

        static void BuildDiagnosticPayload(
            string orig,
            CodeFlowLine line,
            out string title,
            out string diagMsg,
            out bool isWarn,
            out string statusLabel,
            out int selStart,
            out int selLen)
        {
            string lower = (orig ?? "").ToLowerInvariant();
            isWarn = false;
            selStart = 0;
            selLen = 0;

            if (lower.IndexOf("kayboldum", StringComparison.Ordinal) >= 0)
            {
                isWarn = true;
                title = "Signal Trace";
                diagMsg = "trace: lost in night coordinates";
                statusLabel = "DRIFTING";
            }
            else if (lower.IndexOf("lost", StringComparison.Ordinal) >= 0)
            {
                isWarn = true;
                title = "Signal Trace";
                diagMsg = "trace: lost in night coordinates";
                statusLabel = "DRIFTING";
            }
            else if (lower.IndexOf("fade", StringComparison.Ordinal) >= 0 || lower.IndexOf("fading", StringComparison.Ordinal) >= 0)
            {
                isWarn = true;
                title = "Signal Notice";
                diagMsg = "signal: connection fading...";
                statusLabel = "FADING";
            }
            else if (lower.IndexOf("broken", StringComparison.Ordinal) >= 0 || lower.IndexOf("kırıldı", StringComparison.Ordinal) >= 0)
            {
                isWarn = false;
                title = "Resonance Trace";
                diagMsg = "resonance: fragile state detected";
                statusLabel = "ECHOING";
            }
            else if (lower.IndexOf("error", StringComparison.Ordinal) >= 0)
            {
                isWarn = false;
                title = "Harmony Trace";
                diagMsg = "harmony: unresolved phrase";
                statusLabel = "UNRESOLVED";
            }
            else
            {
                isWarn = false;
                title = "Memory Trace";
                diagMsg = "reference: memory not found";
                statusLabel = "MISSING";
            }

            if (line != null && line.Tokens != null)
            {
                for (int i = 0; i < line.Tokens.Count; i++)
                {
                    var tok = line.Tokens[i];
                    if (tok.IsDecorative) continue;
                    string tokOrig = (tok.OriginalText ?? tok.DisplayText ?? "").ToLowerInvariant();
                    if (HasWholeWord(tokOrig, BrokenTerms))
                    {
                        selStart = tok.StartColInLine;
                        selLen = tok.DisplayText != null ? tok.DisplayText.Length : 0;
                        break;
                    }
                }
            }
        }

        static bool HasWholeWord(string text, string[] words)
        {
            if (string.IsNullOrWhiteSpace(text)) return false;
            string lower = text.ToLowerInvariant();
            for (int i = 0; i < words.Length; i++)
            {
                string w = words[i];
                int idx = lower.IndexOf(w, StringComparison.Ordinal);
                while (idx >= 0)
                {
                    bool leftOk = idx == 0 || !char.IsLetterOrDigit(lower[idx - 1]);
                    int after = idx + w.Length;
                    bool rightOk = after >= lower.Length || !char.IsLetterOrDigit(lower[after]);
                    if (leftOk && rightOk) return true;
                    idx = lower.IndexOf(w, idx + 1, StringComparison.Ordinal);
                }
            }
            return false;
        }

        static bool TryDiffOneWord(string prevText, string curText, out string fromWord, out string toWord)
        {
            fromWord = "";
            toWord = "";
            if (string.IsNullOrWhiteSpace(prevText) || string.IsNullOrWhiteSpace(curText)) return false;
            var a = prevText.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            var b = curText.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (a.Length < 3 || a.Length != b.Length) return false;

            int diff = 0;
            int diffIdx = -1;
            for (int i = 0; i < a.Length; i++)
            {
                if (!string.Equals(a[i], b[i], StringComparison.OrdinalIgnoreCase))
                {
                    diff++;
                    diffIdx = i;
                }
            }
            if (diff == 1 && diffIdx >= 0)
            {
                char[] trimChars = { ',', '.', '!', '?', '"', '\'', ';', ':', '(', ')' };
                fromWord = a[diffIdx].Trim(trimChars);
                toWord = b[diffIdx].Trim(trimChars);
                return !string.IsNullOrEmpty(fromWord) && !string.IsNullOrEmpty(toWord)
                    && !string.Equals(fromWord, toWord, StringComparison.OrdinalIgnoreCase);
            }
            return false;
        }

        static bool CanOfferAutocomplete(
            CodeFlowLine line,
            out string[] suggestions,
            out string tokenName,
            out string matchedPrefix,
            out int anchorCol)
        {
            suggestions = new string[0];
            tokenName = "";
            matchedPrefix = "";
            anchorCol = 0;

            for (int i = 0; i < line.Tokens.Count; i++)
            {
                var tok = line.Tokens[i];
                if (!tok.IsDecorative && (tok.TokenType == CodeFlowTokenType.Method || tok.TokenType == CodeFlowTokenType.Function)
                    && tok.DisplayText != null && tok.DisplayText.Length >= 5)
                {
                    tokenName = tok.DisplayText;
                    anchorCol = tok.StartColInLine;
                    suggestions = BuildPrefixCompletions(tokenName, out matchedPrefix);
                    return true;
                }
            }
            return false;
        }

        static string[] BuildPrefixCompletions(string tokenName, out string matchedPrefix)
        {
            string primary = tokenName + "()";
            string p2 = tokenName.Length >= 2 ? tokenName.Substring(0, 2) : tokenName;
            string p3 = tokenName.Length >= 3 ? tokenName.Substring(0, 3) : tokenName;

            string[] catalog;
            if (PrefixCatalog.TryGetValue(p2, out catalog) && catalog != null && catalog.Length >= 2)
            {
                matchedPrefix = p2;
                var list = new List<string>();
                list.Add(primary);
                for (int i = 0; i < catalog.Length && list.Count < 4; i++)
                {
                    string cand = catalog[i];
                    // Enforce exact matching 2-char prefix (case-insensitive)
                    if (cand.Length >= p2.Length
                        && string.Equals(cand.Substring(0, p2.Length), p2, StringComparison.OrdinalIgnoreCase)
                        && !string.Equals(cand, primary, StringComparison.OrdinalIgnoreCase))
                    {
                        list.Add(cand);
                    }
                }
                if (list.Count >= 3)
                    return list.ToArray();
            }

            matchedPrefix = p3;
            return new[]
            {
                primary,
                p3 + "Async()",
                p3 + "State()",
                p3 + "Trace()"
            };
        }

        static string ExtractKeyTokenForQuery(CodeFlowLine line, string fallback, out int selStart, out int selLen)
        {
            char[] trimChars = { ',', '.', '!', '?', '"', '\'', ';', ':', '(', ')' };
            selStart = 0;
            selLen = 0;
            if (line != null && line.Tokens != null)
            {
                for (int i = line.Tokens.Count - 1; i >= 0; i--)
                {
                    var tok = line.Tokens[i];
                    if (!tok.IsDecorative && !string.IsNullOrWhiteSpace(tok.OriginalText))
                    {
                        string clean = tok.OriginalText.Trim(trimChars);
                        if (!string.IsNullOrEmpty(clean))
                        {
                            selStart = tok.StartColInLine;
                            selLen = tok.DisplayText != null ? tok.DisplayText.Length : clean.Length;
                            return clean;
                        }
                    }
                }
            }
            return string.IsNullOrWhiteSpace(fallback) ? "cue" : fallback.Trim(trimChars);
        }

        static int CountWordMatchesInDocument(CodeFlowDocument doc, string query)
        {
            if (doc == null || doc.Lines == null || string.IsNullOrWhiteSpace(query)) return 1;
            string needle = query.Trim().ToLowerInvariant();
            if (needle.Length < 2) return 1;

            int count = 0;
            for (int i = 0; i < doc.Lines.Count; i++)
            {
                var l = doc.Lines[i];
                if (l.IsDecorative) continue;
                string hay = (l.OriginalLyricText ?? "").ToLowerInvariant();
                if (string.IsNullOrEmpty(hay)) continue;
                int idx = hay.IndexOf(needle, StringComparison.Ordinal);
                while (idx >= 0)
                {
                    bool leftOk = idx == 0 || !char.IsLetterOrDigit(hay[idx - 1]);
                    int after = idx + needle.Length;
                    bool rightOk = after >= hay.Length || !char.IsLetterOrDigit(hay[after]);
                    if (leftOk && rightOk) count++;
                    idx = hay.IndexOf(needle, idx + 1, StringComparison.Ordinal);
                }
            }
            return Math.Max(1, count);
        }

        static int FindClosestLineNumber(CodeFlowDocument doc, double t)
        {
            int best = 1;
            double bestDist = double.MaxValue;
            for (int i = 0; i < doc.Lines.Count; i++)
            {
                double d = Math.Abs(doc.Lines[i].StartTime - t);
                if (d < bestDist)
                {
                    bestDist = d;
                    best = doc.Lines[i].LineNumber;
                }
            }
            return best;
        }
    }
}
