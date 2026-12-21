using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using Ahenk.Domain;

namespace Ahenk.UI.LyricsEngine.CodeFlow
{
    internal static class CodeFlowCompiler
    {
        struct DocCacheKey : IEquatable<DocCacheKey>
        {
            public IList<Line> LinesRef;
            public int LinesCount;
            public long LyricsRevision;
            public ulong ContentFingerprint;
            public LyricTimingKind TimingKind;
            public string TrackTitle;
            public string TrackArtist;
            public string CodeLanguage;
            public string Experience;
            public bool ChorusIntelligence;
            public bool StoryEnabled;
            public string StoryFrequency;
            public LyricStoryDocument CustomStoryRef;

            public bool Equals(DocCacheKey o)
            {
                return ReferenceEquals(LinesRef, o.LinesRef)
                    && ReferenceEquals(CustomStoryRef, o.CustomStoryRef)
                    && LinesCount == o.LinesCount
                    && LyricsRevision == o.LyricsRevision
                    && ContentFingerprint == o.ContentFingerprint
                    && TimingKind == o.TimingKind
                    && ChorusIntelligence == o.ChorusIntelligence
                    && StoryEnabled == o.StoryEnabled
                    && string.Equals(TrackTitle, o.TrackTitle, StringComparison.Ordinal)
                    && string.Equals(TrackArtist, o.TrackArtist, StringComparison.Ordinal)
                    && string.Equals(CodeLanguage, o.CodeLanguage, StringComparison.Ordinal)
                    && string.Equals(Experience, o.Experience, StringComparison.Ordinal)
                    && string.Equals(StoryFrequency, o.StoryFrequency, StringComparison.Ordinal);
            }

            public override bool Equals(object obj) { return obj is DocCacheKey && Equals((DocCacheKey)obj); }

            public override int GetHashCode()
            {
                unchecked
                {
                    int h = LinesRef != null ? LinesRef.GetHashCode() : 0;
                    h = (h * 397) ^ LinesCount;
                    h = (h * 397) ^ (int)(LyricsRevision ^ (LyricsRevision >> 32));
                    h = (h * 397) ^ (int)(ContentFingerprint ^ (ContentFingerprint >> 32));
                    h = (h * 397) ^ (int)TimingKind;
                    h = (h * 397) ^ (TrackTitle != null ? TrackTitle.GetHashCode() : 0);
                    h = (h * 397) ^ (TrackArtist != null ? TrackArtist.GetHashCode() : 0);
                    h = (h * 397) ^ (CodeLanguage != null ? CodeLanguage.GetHashCode() : 0);
                    h = (h * 397) ^ (Experience != null ? Experience.GetHashCode() : 0);
                    h = (h * 397) ^ (ChorusIntelligence ? 1 : 0);
                    h = (h * 397) ^ (StoryEnabled ? 1 : 0);
                    h = (h * 397) ^ (StoryFrequency != null ? StoryFrequency.GetHashCode() : 0);
                    return h;
                }
            }
        }

        static ulong ComputeLightweightContentFingerprint(IList<Line> lines)
        {
            if (lines == null) return 0UL;
            int count = lines.Count;
            ulong h = 14695981039346656037UL ^ (ulong)(uint)count;
            if (count == 0) return h;

            // Zero-allocation exact scan of every line and every timed word (catches all word index mutations & >512 line lists).
            for (int i = 0; i < count; i++)
                h = MixLineFingerprint(h, lines[i], i);
            return h;
        }

        static ulong MixLineFingerprint(ulong h, Line ln, int idx)
        {
            unchecked
            {
                h ^= (ulong)(uint)idx;
                h *= 1099511628211UL;
                if (ln == null) return h;
                string txt = ln.Text;
                h ^= (ulong)(uint)(txt != null ? txt.Length : 0);
                h *= 1099511628211UL;
                h ^= (ulong)(uint)(txt != null ? txt.GetHashCode() : 0);
                h *= 1099511628211UL;
                h ^= (ulong)BitConverter.DoubleToInt64Bits(ln.At);
                h *= 1099511628211UL;
                h ^= (ulong)BitConverter.DoubleToInt64Bits(ln.End);
                h *= 1099511628211UL;
                h ^= ln.IsSilenceMarker ? 1UL : 0UL;
                h ^= ln.HasWordTiming ? 2UL : 0UL;
                h ^= ((ulong)(uint)ln.TimingKind) << 2;
                h *= 1099511628211UL;
                var words = ln.Words;
                int wCount = words != null ? words.Length : 0;
                h ^= (ulong)(uint)wCount;
                h *= 1099511628211UL;
                for (int w = 0; w < wCount; w++)
                    h = MixWordFingerprint(h, words[w]);
                return h;
            }
        }

        static ulong MixWordFingerprint(ulong h, Word w)
        {
            unchecked
            {
                if (w == null) return h;
                string wt = w.Text;
                h ^= (ulong)(uint)(wt != null ? wt.GetHashCode() : 0);
                h *= 1099511628211UL;
                h ^= (ulong)BitConverter.DoubleToInt64Bits(w.At);
                h *= 1099511628211UL;
                h ^= (ulong)BitConverter.DoubleToInt64Bits(w.End);
                h *= 1099511628211UL;
                h ^= w.IsEstimated ? 1UL : 0UL;
                h *= 1099511628211UL;
                return h;
            }
        }

        const int MaxCachedDocs = 16;
        static readonly object CacheLock = new object();
        static readonly Dictionary<DocCacheKey, LinkedListNode<KeyValuePair<DocCacheKey, CodeFlowDocument>>> CacheMap =
            new Dictionary<DocCacheKey, LinkedListNode<KeyValuePair<DocCacheKey, CodeFlowDocument>>>();
        static readonly LinkedList<KeyValuePair<DocCacheKey, CodeFlowDocument>> CacheLru =
            new LinkedList<KeyValuePair<DocCacheKey, CodeFlowDocument>>();

        static readonly ICodeFlowSemanticProvider DefaultProvider = new RuleBasedSemanticProvider();

        public static long TotalCompiles;
        public static long TotalCacheHits;
        public static long TotalFullFingerprintScans;

        public static void ResetStatsForTests()
        {
            TotalCompiles = 0;
            TotalCacheHits = 0;
            TotalFullFingerprintScans = 0;
        }

        public static void ClearCacheForTests()
        {
            lock (CacheLock)
            {
                CacheMap.Clear();
                CacheLru.Clear();
            }
            ResetStatsForTests();
        }

        public static CodeFlowDocument GetOrCompile(IList<Line> lines, CodeFlowCompileOptions options, ICodeFlowSemanticProvider providerOverride = null)
        {
            var opt = options ?? new CodeFlowCompileOptions();
            if (providerOverride == null)
            {
                // O(1) fast path when caller supplies a monotonic LyricsRevision > 0 (immutable lyrics document).
                // Falls back to exact zero-allocation content fingerprint when LyricsRevision == 0 (e.g. in-place list edits).
                ulong contentFp;
                if (opt.LyricsRevision > 0)
                {
                    contentFp = (ulong)opt.LyricsRevision;
                }
                else
                {
                    System.Threading.Interlocked.Increment(ref TotalFullFingerprintScans);
                    contentFp = ComputeLightweightContentFingerprint(lines);
                }
                var key = new DocCacheKey
                {
                    LinesRef = lines,
                    LinesCount = lines != null ? lines.Count : 0,
                    LyricsRevision = opt.LyricsRevision,
                    ContentFingerprint = contentFp,
                    TimingKind = opt.TimingKind,
                    TrackTitle = opt.TrackTitle ?? "",
                    TrackArtist = opt.TrackArtist ?? "",
                    CodeLanguage = opt.CodeLanguage ?? "Automatic",
                    Experience = opt.Experience ?? "AutomaticDirector",
                    ChorusIntelligence = opt.ChorusIntelligence,
                    StoryEnabled = opt.StoryEnabled,
                    StoryFrequency = opt.StoryFrequency ?? "Balanced",
                    CustomStoryRef = opt.CustomStory
                };
                lock (CacheLock)
                {
                    LinkedListNode<KeyValuePair<DocCacheKey, CodeFlowDocument>> hit;
                    if (CacheMap.TryGetValue(key, out hit))
                    {
                        CacheLru.Remove(hit);
                        CacheLru.AddFirst(hit);
                        System.Threading.Interlocked.Increment(ref TotalCacheHits);
                        return hit.Value.Value;
                    }
                }

                System.Threading.Interlocked.Increment(ref TotalCompiles);
                var compiled = Compile(lines, opt, DefaultProvider);
                lock (CacheLock)
                {
                    if (!CacheMap.ContainsKey(key))
                    {
                        var node = new LinkedListNode<KeyValuePair<DocCacheKey, CodeFlowDocument>>(
                            new KeyValuePair<DocCacheKey, CodeFlowDocument>(key, compiled));
                        CacheLru.AddFirst(node);
                        CacheMap[key] = node;
                        while (CacheLru.Count > MaxCachedDocs)
                        {
                            var tail = CacheLru.Last;
                            CacheLru.RemoveLast();
                            CacheMap.Remove(tail.Value.Key);
                        }
                    }
                }
                return compiled;
            }
            return Compile(lines, opt, providerOverride);
        }

        public static CodeFlowDocument Compile(IList<Line> lines, CodeFlowCompileOptions options, ICodeFlowSemanticProvider semanticProvider = null)
        {
            var opt = options ?? new CodeFlowCompileOptions();
            var provider = semanticProvider ?? DefaultProvider;
            int seed = ComputeDeterministicSeed(opt.TrackTitle, opt.TrackArtist, lines);
            bool python = string.Equals(opt.CodeLanguage, "Python", StringComparison.OrdinalIgnoreCase);

            string slug = BuildTrackSlug(opt.TrackTitle);
            string ext = python ? ".py" : (string.Equals(opt.CodeLanguage, "TypeScript", StringComparison.OrdinalIgnoreCase) || (!string.Equals(opt.CodeLanguage, "JavaScript", StringComparison.OrdinalIgnoreCase) && (seed & 1) == 0) ? ".flow.ts" : ".js");
            string codeLang = python ? "Python" : (ext == ".flow.ts" ? "TypeScript" : "JavaScript");
            string fileName = slug + ext;
            string artistLabel = string.IsNullOrWhiteSpace(opt.TrackArtist) ? "ahenk" : MakeSlug(opt.TrackArtist);
            string langTag = python ? "py" : (ext == ".flow.ts" ? "ts" : "js");
            string modeLabel = string.IsNullOrWhiteSpace(opt.Experience) ? "" : opt.Experience;
            string breadcrumb = string.IsNullOrEmpty(modeLabel)
                ? string.Format("music › {0} › {1} › play() · {2}", artistLabel, fileName, langTag)
                : string.Format("music › {0} › {1} › play() · {2} ({3})", artistLabel, fileName, codeLang, modeLabel);

            ulong contentFp = ComputeLightweightContentFingerprint(lines);
            var doc = new CodeFlowDocument
            {
                DocumentKey = string.Format("{0}|{1}|{2}|{3}|{4}|{5:X16}", opt.TrackTitle ?? "", opt.TrackArtist ?? "", codeLang, seed, lines != null ? lines.Count : 0, contentFp),
                FileName = fileName,
                CompanionTabName = "lyrics.flow",
                Breadcrumb = breadcrumb,
                CodeLanguage = codeLang,
                TimingKind = opt.TimingKind,
                Seed = seed
            };

            int lineNum = 1;
            int tokId = 1;

            string titleComment = string.IsNullOrWhiteSpace(opt.TrackTitle)
                ? "AHENK — Code Flow Studio"
                : (string.IsNullOrWhiteSpace(opt.TrackArtist) ? opt.TrackTitle : (opt.TrackArtist + " — " + opt.TrackTitle));
            doc.Lines.Add(MakeStaticHeaderLine(ref lineNum, ref tokId, 0, (python ? "# " : "// ") + titleComment, CodeFlowTokenType.Comment, 0.0));
            doc.Lines.Add(MakeStaticHeaderLine(ref lineNum, ref tokId, 0, python ? "async def play():" : "async function play() {", CodeFlowTokenType.Keyword, 0.0));

            var body = provider.CompileLines(lines, opt, seed, ref lineNum, ref tokId);
            doc.DetectedHumanLanguage = body.DetectedHumanLanguage;
            doc.IsRtlDetected = body.IsRtl;
            doc.MappedSourceWords = body.MappedWordCount;

            int totalWords = 0;
            if (lines != null)
            {
                for (int i = 0; i < lines.Count; i++)
                {
                    if (lines[i].IsSilenceMarker || string.IsNullOrWhiteSpace(lines[i].Text)) continue;
                    if (lines[i].HasWordTiming && lines[i].Words != null && lines[i].Words.Length > 0)
                    {
                        for (int w = 0; w < lines[i].Words.Length; w++)
                            if (!string.IsNullOrWhiteSpace(lines[i].Words[w].Text)) totalWords++;
                    }
                    else
                    {
                        totalWords += lines[i].Text.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries).Length;
                    }
                }
            }
            doc.TotalSourceWords = totalWords;

            for (int i = 0; i < body.Lines.Count; i++)
                doc.Lines.Add(body.Lines[i]);

            double lastTime = doc.Lines.Count > 0 ? doc.Lines[doc.Lines.Count - 1].EndTime : 0.0;
            doc.DurationHint = lastTime;
            if (!python)
                doc.Lines.Add(MakeStaticHeaderLine(ref lineNum, ref tokId, 0, "}", CodeFlowTokenType.Bracket, Math.Max(0, lastTime + 0.05)));

            NormalizeMonotonicTimings(doc.Lines);

            string syntaxIssue;
            if (!ValidateDocumentSyntax(doc, out syntaxIssue))
                Debug.WriteLine("[CodeFlowCompiler] Syntax validation warning: " + syntaxIssue);

            doc.StoryEvents = CodeFlowStoryDirector.BuildEvents(doc, lines, opt);
            return doc;
        }

        public static bool ValidateDocumentSyntax(CodeFlowDocument doc)
        {
            string unused;
            return ValidateDocumentSyntax(doc, out unused);
        }

        static void NormalizeMonotonicTimings(List<CodeFlowLine> lines)
        {
            if (lines == null || lines.Count == 0) return;

            // Pass 1: Guarantee RevealStartTime <= RevealEndTime and StartTime <= EndTime on every line and token.
            for (int i = 0; i < lines.Count; i++)
            {
                var ln = lines[i];
                if (ln.StartTime < 0.0) ln.StartTime = 0.0;
                if (ln.RevealStartTime < 0.0) ln.RevealStartTime = 0.0;
                if (ln.EndTime < ln.StartTime) ln.EndTime = ln.StartTime;
                if (ln.RevealEndTime < ln.RevealStartTime) ln.RevealEndTime = ln.RevealStartTime;
                if (ln.Tokens != null)
                {
                    for (int t = 0; t < ln.Tokens.Count; t++)
                    {
                        var tok = ln.Tokens[t];
                        if (tok.StartTime < 0.0) tok.StartTime = 0.0;
                        if (tok.RevealStartTime < 0.0) tok.RevealStartTime = 0.0;
                        if (tok.EndTime < tok.StartTime) tok.EndTime = tok.StartTime;
                        if (tok.RevealEndTime < tok.RevealStartTime) tok.RevealEndTime = tok.RevealStartTime;
                    }
                }
            }

            // Pass 2 (backward): Clamp decorative lines so they never start after the following line (preserving real vocal onset).
            for (int i = lines.Count - 2; i >= 0; i--)
            {
                var cur = lines[i];
                var next = lines[i + 1];
                if (cur.IsDecorative && cur.RevealStartTime > next.RevealStartTime)
                {
                    double clamped = Math.Max(0.0, next.RevealStartTime);
                    cur.StartTime = clamped;
                    cur.EndTime = clamped;
                    cur.RevealStartTime = clamped;
                    cur.RevealEndTime = clamped;
                    if (cur.Tokens != null)
                    {
                        for (int t = 0; t < cur.Tokens.Count; t++)
                        {
                            cur.Tokens[t].StartTime = clamped;
                            cur.Tokens[t].EndTime = clamped;
                            cur.Tokens[t].RevealStartTime = clamped;
                            cur.Tokens[t].RevealEndTime = clamped;
                        }
                    }
                }
            }

            // Pass 3 (forward): Guarantee monotonic non-decreasing RevealStartTime across entire document for binary search.
            double maxSeen = lines[0].RevealStartTime;
            for (int i = 1; i < lines.Count; i++)
            {
                var cur = lines[i];
                if (cur.RevealStartTime < maxSeen)
                {
                    cur.RevealStartTime = maxSeen;
                    if (cur.RevealEndTime < cur.RevealStartTime) cur.RevealEndTime = cur.RevealStartTime;
                    if (cur.StartTime < maxSeen) cur.StartTime = maxSeen;
                    if (cur.EndTime < cur.StartTime) cur.EndTime = cur.StartTime;
                    if (cur.Tokens != null)
                    {
                        for (int t = 0; t < cur.Tokens.Count; t++)
                        {
                            if (cur.Tokens[t].RevealStartTime < maxSeen) cur.Tokens[t].RevealStartTime = maxSeen;
                            if (cur.Tokens[t].RevealEndTime < cur.Tokens[t].RevealStartTime) cur.Tokens[t].RevealEndTime = cur.Tokens[t].RevealStartTime;
                        }
                    }
                }
                else
                {
                    maxSeen = cur.RevealStartTime;
                }
            }
        }

        public static bool ValidateDocumentSyntax(CodeFlowDocument doc, out string issue)
        {
            issue = null;
            if (doc == null || doc.Lines == null)
            {
                issue = "Document is null.";
                return false;
            }

            bool python = string.Equals(doc.CodeLanguage, "Python", StringComparison.OrdinalIgnoreCase);
            int parens = 0;
            int braces = 0;

            for (int li = 0; li < doc.Lines.Count; li++)
            {
                var ln = doc.Lines[li];
                string text = ln != null ? (ln.FullText ?? "") : "";
                if (string.IsNullOrEmpty(text)) continue;

                // Validate clean 4-space indentation on every non-empty line
                int leadingSpaces = 0;
                while (leadingSpaces < text.Length && text[leadingSpaces] == ' ')
                    leadingSpaces++;

                if (leadingSpaces < text.Length)
                {
                    if ((leadingSpaces % 4) != 0)
                    {
                        issue = string.Format("Line {0}: indentation ({1}) is not a multiple of 4 spaces.", ln.LineNumber, leadingSpaces);
                        return false;
                    }
                }

                // Scan outside string literals and comments
                bool inStr = false;
                for (int i = 0; i < text.Length; i++)
                {
                    char c = text[i];
                    if (!inStr)
                    {
                        if (!python && c == '/' && i + 1 < text.Length && text[i + 1] == '/')
                            break;
                        if (python && c == '#')
                            break;
                    }
                    if (c == '"' && (i == 0 || text[i - 1] != '\\'))
                    {
                        inStr = !inStr;
                        continue;
                    }
                    if (inStr) continue;

                    if (c == '(') parens++;
                    else if (c == ')') parens--;
                    else if (!python && c == '{') braces++;
                    else if (!python && c == '}') braces--;

                    if (parens < 0)
                    {
                        issue = string.Format("Line {0}: unmatched closing ')'.", ln.LineNumber);
                        return false;
                    }
                    if (braces < 0)
                    {
                        issue = string.Format("Line {0}: unmatched closing '}}'.", ln.LineNumber);
                        return false;
                    }
                }
                if (inStr)
                {
                    issue = string.Format("Line {0}: unterminated string literal.", ln.LineNumber);
                    return false;
                }
            }

            if (parens != 0)
            {
                issue = string.Format("Unbalanced parentheses (net {0}).", parens);
                return false;
            }
            if (!python && braces != 0)
            {
                issue = string.Format("Unbalanced braces (net {0}).", braces);
                return false;
            }

            return true;
        }

        static CodeFlowLine MakeStaticHeaderLine(ref int lineNum, ref int tokId, int indent, string text, CodeFlowTokenType type, double atTime)
        {
            var line = new CodeFlowLine
            {
                LineNumber = lineNum++,
                SourceLineIndex = -1,
                IndentLevel = indent,
                StartTime = atTime,
                EndTime = atTime,
                RevealStartTime = atTime,
                RevealEndTime = atTime,
                IsDecorative = true,
                SemanticKind = "Structural"
            };
            line.Tokens.Add(new CodeFlowToken
            {
                TokenId = tokId++,
                TokenType = type,
                DisplayText = text,
                StartTime = atTime,
                EndTime = atTime,
                RevealStartTime = atTime,
                RevealEndTime = atTime,
                IsStructural = true,
                IsDecorative = true
            });
            line.FinalizeLine();
            return line;
        }

        static int ComputeDeterministicSeed(string title, string artist, IList<Line> lines)
        {
            unchecked
            {
                int h = 17;
                h = h * 31 + (title != null ? title.GetHashCode() : 0);
                h = h * 31 + (artist != null ? artist.GetHashCode() : 0);
                if (lines != null)
                {
                    int lim = Math.Min(8, lines.Count);
                    for (int i = 0; i < lim; i++)
                        h = h * 31 + (lines[i].Text != null ? lines[i].Text.GetHashCode() : 0);
                }
                return h;
            }
        }

        static string BuildTrackSlug(string title)
        {
            string s = MakeSlug(title);
            return string.IsNullOrEmpty(s) ? "session" : s;
        }

        static string MakeSlug(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return "";
            var sb = new StringBuilder();
            bool prevUnderscore = false;
            var culture = ContainsTurkishChars(text) ? CultureInfo.GetCultureInfo("tr-TR") : CultureInfo.InvariantCulture;
            string low = text.Trim().ToLower(culture);
            for (int i = 0; i < low.Length && sb.Length < 22; i++)
            {
                char ch = low[i];
                if (char.IsLetterOrDigit(ch))
                {
                    sb.Append(ch);
                    prevUnderscore = false;
                }
                else if (!prevUnderscore && sb.Length > 0)
                {
                    sb.Append('_');
                    prevUnderscore = true;
                }
            }
            return sb.ToString().Trim('_');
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
    }
}
