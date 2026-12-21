using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Ahenk.Domain;

namespace Ahenk.Services.Lyrics
{
    internal static class LrcParser
    {
        const string Stamp = @"(\d+):([0-5]\d)(?:[.:](\d{1,3}))?";
        static readonly Regex Times = new Regex(@"\[" + Stamp + @"\]");
        static readonly Regex Words = new Regex("<" + Stamp + @">([^<]*)");

        static double Seconds(Match m)
        {
            return double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) * 60
                + int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture)
                + int.Parse(m.Groups[3].Value.PadRight(3, '0'), CultureInfo.InvariantCulture) / 1000.0;
        }

        public static List<Line> Parse(string input)
        {
            var lines = new List<Line>();
            if (string.IsNullOrEmpty(input))
                return lines;

            // Handle UTF-8 BOM and mixed CRLF/LF/CR line endings cleanly.
            string normalized = input.TrimStart('\uFEFF').Replace("\r\n", "\n").Replace('\r', '\n');

            var offset = Regex.Match(normalized, @"(?im)^\s*\[offset:([+-]?\d+)\]");
            double shift = 0;
            if (offset.Success)
            {
                int rawShiftMs;
                if (int.TryParse(offset.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out rawShiftMs))
                    shift = Math.Max(-30000, Math.Min(30000, rawShiftMs)) / 1000.0;
            }

            foreach (var raw in normalized.Split('\n'))
            {
                var times = Times.Matches(raw);
                if (times.Count == 0) continue;

                string value = Times.Replace(raw, "").Trim();
                double baseLineStart = Seconds(times[0]) - shift;

                // Parse Enhanced LRC <mm:ss.xx> spans while handling trailing explicit end tags (<mm:ss.yy> with empty text).
                var wordMatches = Words.Matches(value);
                var parsedWords = new List<Word>(wordMatches.Count);

                var first = Words.Match(value);
                if (first.Success && first.Index > 0)
                {
                    string prefix = value.Substring(0, first.Index);
                    if (!string.IsNullOrWhiteSpace(prefix))
                    {
                        parsedWords.Add(new Word
                        {
                            At = baseLineStart,
                            Text = prefix,
                            IsEstimated = false
                        });
                    }
                }

                for (int mi = 0; mi < wordMatches.Count; mi++)
                {
                    Match m = wordMatches[mi];
                    double tagTime = Seconds(m) - shift;
                    string segText = m.Groups[4].Value;

                    if (string.IsNullOrWhiteSpace(segText))
                    {
                        // Trailing or consecutive tag with no non-space text serves as explicit end timestamp for previous word.
                        if (parsedWords.Count > 0)
                        {
                            var prev = parsedWords[parsedWords.Count - 1];
                            if (tagTime >= prev.At)
                            {
                                prev.End = tagTime;
                                prev.HasExplicitEnd = true;
                            }
                        }
                        continue;
                    }

                    // Ensure non-decreasing start time within line
                    double wordAt = tagTime;
                    if (parsedWords.Count > 0 && wordAt < parsedWords[parsedWords.Count - 1].At)
                        wordAt = parsedWords[parsedWords.Count - 1].At;

                    parsedWords.Add(new Word
                    {
                        At = wordAt,
                        Text = segText,
                        IsEstimated = false
                    });
                }

                string cleanText = Regex.Replace(value, "<" + Stamp + ">", "").Trim();
                bool isSilence = cleanText.Length == 0;

                foreach (Match time in times)
                {
                    double lineAt = Seconds(time) - shift;
                    double delta = Seconds(time) - Seconds(times[0]);
                    var clonedWords = isSilence || parsedWords.Count == 0
                        ? new Word[0]
                        : parsedWords.Select(w => new Word
                        {
                            At = w.At + delta,
                            End = double.IsInfinity(w.End) ? double.PositiveInfinity : w.End + delta,
                            HasExplicitEnd = w.HasExplicitEnd,
                            IsEstimated = false,
                            Text = w.Text
                        }).ToArray();

                    lines.Add(new Line
                    {
                        At = lineAt,
                        Text = cleanText,
                        IsSilenceMarker = isSilence,
                        TimingKind = (!isSilence && clonedWords.Length > 0) ? LyricTimingKind.WordTimed : LyricTimingKind.LineTimed,
                        Words = clonedWords
                    });
                }
            }

            var ordered = lines.OrderBy(l => l.At).ToList();
            for (int i = 0; i + 1 < ordered.Count; i++)
            {
                ordered[i].End = Math.Max(ordered[i].At, ordered[i + 1].At);
                if (ordered[i + 1].IsSilenceMarker)
                    ordered[i].HasExplicitEnd = true;
            }

            for (int i = 0; i < ordered.Count; i++)
            {
                var line = ordered[i];
                if (!line.HasWordTiming) continue;
                for (int w = 0; w < line.Words.Length; w++)
                {
                    var cur = line.Words[w];
                    if (w + 1 < line.Words.Length)
                    {
                        double nextAt = line.Words[w + 1].At;
                        if (!cur.HasExplicitEnd || double.IsInfinity(cur.End) || cur.End > nextAt)
                        {
                            cur.End = Math.Max(cur.At, nextAt);
                            cur.HasExplicitEnd = true;
                        }
                    }
                    else
                    {
                        if (!cur.HasExplicitEnd || double.IsInfinity(cur.End))
                        {
                            cur.End = double.IsInfinity(line.End) ? double.PositiveInfinity : Math.Max(cur.At, line.End);
                            cur.HasExplicitEnd = line.HasExplicitEnd;
                        }
                        else if (!double.IsInfinity(line.End) && cur.End > line.End)
                        {
                            cur.End = Math.Max(cur.At, line.End);
                        }
                    }
                }
            }

            return ordered;
        }

        public static LyricDocument ParseDocument(string input, string sourceLabel)
        {
            return ParseDocument(input, sourceLabel, LyricCacheKind.None);
        }

        public static LyricDocument ParseDocument(string input, string sourceLabel, LyricCacheKind cacheKind)
        {
            var doc = new LyricDocument();
            doc.SourceLabel = sourceLabel ?? "";
            doc.CacheKind = cacheKind;

            var lines = TtmlParser.LooksLikeTtml(input) ? TtmlParser.Parse(input) : Parse(input);
            if (lines.Count > 0 && TtmlParser.LooksLikeTtml(input) && string.IsNullOrWhiteSpace(doc.SourceLabel))
                doc.SourceLabel = "TTML";
            if (lines.Count > 0)
            {
                int wordTimedLines = 0;
                int nonSilenceLines = 0;
                for (int i = 0; i < lines.Count; i++)
                {
                    if (lines[i].IsSilenceMarker) continue;
                    nonSilenceLines++;
                    if (lines[i].HasRealWordTiming)
                        wordTimedLines++;
                }

                if (nonSilenceLines > 0)
                {
                    doc.Lines = lines;
                    doc.WordTimedLineCount = wordTimedLines;
                    doc.SyncedLineCount = nonSilenceLines;
                    // Strict rule: partial word timing never falsely marks the whole song as full WordTimed.
                    if (wordTimedLines == nonSilenceLines)
                    {
                        doc.TimingKind = LyricTimingKind.WordTimed;
                        doc.HasPartialWordTiming = false;
                    }
                    else
                    {
                        doc.TimingKind = LyricTimingKind.LineTimed;
                        doc.HasPartialWordTiming = wordTimedLines > 0;
                    }
                    return doc;
                }
            }

            if (!string.IsNullOrWhiteSpace(input))
            {
                string clean = input.TrimStart('\uFEFF');
                string stripped = Regex.Replace(clean, @"\[\s*[a-zA-Z0-9_:+\-\.]+\s*\]", "").Trim();
                if (stripped.Length > 0)
                {
                    doc.TimingKind = LyricTimingKind.PlainText;
                    doc.PlainText = stripped;
                }
            }

            return doc;
        }

        public static List<Line> BuildEstimatedWordLines(List<Line> source)
        {
            return WordTimingEstimator.Estimate(source, 0, 0);
        }

        internal static double IntroRemaining(List<Line> lines, double time)
        {
            if (lines == null) return 0;
            foreach (var line in lines)
            {
                if (line.IsSilenceMarker || string.IsNullOrWhiteSpace(line.Text)) continue;
                return line.At >= 3 ? Math.Max(0, line.At - time) : 0;
            }
            return 0;
        }

        public static int IndexAt(List<Line> lines, double position)
        {
            if (lines == null || lines.Count == 0) return -1;
            int lo = 0, hi = lines.Count;
            while (lo < hi)
            {
                int mid = lo + (hi - lo) / 2;
                if (lines[mid].At <= position) lo = mid + 1;
                else hi = mid;
            }
            return lo - 1;
        }

        public static string SafeFileName(string artist, string track)
        {
            string name = artist + " - " + track;
            foreach (char c in Path.GetInvalidFileNameChars())
                name = name.Replace(c, '_');
            return name + ".lrc";
        }
    }
}
