using System;
using System.Collections.Generic;
using Ahenk.Domain;

namespace Ahenk.Services.Lyrics
{
    // Linguistic & structural word-timing estimator for LineTimed lyrics when real Enhanced LRC
    // word timestamps are unavailable.
    // Guarantees:
    // 1. NEVER modifies lines that already carry real WordTimed timestamps.
    // 2. Strictly monotonic, inside line bounds, non-negative durations, deterministic.
    // 3. Marks every generated word with IsEstimated = true and Line.TimingKind = EstimatedWord.
    internal static class WordTimingEstimator
    {
        static readonly HashSet<string> ShortFunctionWords = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "ve", "de", "da", "ki", "bir", "bu", "şu", "o", "ne", "mı", "mi", "mu", "mü",
            "ile", "ya", "ama", "hem", "için", "gibi", "daha", "çok", "en",
            "the", "a", "an", "to", "of", "in", "on", "at", "by", "and", "or", "for",
            "it", "is", "be", "my", "me", "we", "he", "she", "you", "i", "so", "as"
        };

        public static List<Line> Estimate(List<Line> source, double estimatedBpm, double bpmConfidence)
        {
            var result = new List<Line>();
            if (source == null || source.Count == 0) return result;

            bool allowBeatHint = estimatedBpm >= 45 && estimatedBpm <= 210 && bpmConfidence >= 0.70;
            double beatPeriod = allowBeatHint ? (60.0 / estimatedBpm) : 0;

            for (int i = 0; i < source.Count; i++)
            {
                var line = source[i];
                if (line == null) continue;

                // Preserve genuine real word timings untouched.
                if (line.HasRealWordTiming || line.IsSilenceMarker || string.IsNullOrWhiteSpace(line.Text))
                {
                    result.Add(line);
                    continue;
                }

                string[] parts = line.Text.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length <= 1)
                {
                    if (parts.Length == 1)
                    {
                        double singleSpan = double.IsInfinity(line.End) ? 1.8 : Math.Min(3.2, Math.Max(0, line.End - line.At));
                        var singleWord = new Word
                        {
                            At = line.At,
                            End = line.At + singleSpan,
                            HasExplicitEnd = line.HasExplicitEnd,
                            IsEstimated = true,
                            Text = parts[0]
                        };
                        result.Add(new Line
                        {
                            At = line.At,
                            End = line.End,
                            HasExplicitEnd = line.HasExplicitEnd,
                            IsSilenceMarker = false,
                            TimingKind = LyricTimingKind.EstimatedWord,
                            Text = line.Text,
                            Words = new[] { singleWord }
                        });
                    }
                    else
                    {
                        result.Add(line);
                    }
                    continue;
                }

                double rawSpan = double.IsInfinity(line.End)
                    ? Math.Max(1.4, parts.Length * 0.44)
                    : Math.Max(0.18, line.End - line.At);

                // Factor neighboring line density: very short adjacent lines imply fast phrasing; spacious gaps allow linger.
                double nextGap = double.PositiveInfinity;
                if (i + 1 < source.Count && source[i + 1] != null)
                    nextGap = Math.Max(0.0, source[i + 1].At - line.At);

                double neighborNextLen = (i + 1 < source.Count && source[i + 1] != null && !string.IsNullOrWhiteSpace(source[i + 1].Text))
                    ? Math.Max(0.25, double.IsInfinity(source[i + 1].End) ? 2.5 : source[i + 1].End - source[i + 1].At)
                    : 3.0;

                // Cap vocal delivery span on spacious pop/rock gaps so short phrases don't stretch across instrumental breaks.
                // Dense rap lines (many words in short rawSpan) remain untouched because rawSpan <= maxReasonableVocalSpan.
                double maxReasonableVocalSpan = Math.Max(1.25, Math.Min(7.5, parts.Length * 0.46 + 0.55));
                double vocalSpan = Math.Min(rawSpan, maxReasonableVocalSpan);
                if (neighborNextLen < 1.3 && !double.IsInfinity(line.End))
                    vocalSpan = Math.Min(rawSpan, Math.Max(0.18, vocalSpan * 0.96));

                // Pre-calculate linguistic weights for each word
                var weights = new double[parts.Length];
                double totalWeight = 0;

                for (int k = 0; k < parts.Length; k++)
                {
                    string rawWord = parts[k];
                    string bare = StripPunct(rawWord);
                    double syllables = EstimateSyllables(bare);
                    int graphemeCount = new System.Globalization.StringInfo(bare).LengthInTextElements;
                    double sustainFactor = ComputeVowelSustainFactor(bare);
                    double lenWeight = (0.55 + syllables * 0.65 + Math.Sqrt(Math.Max(1, graphemeCount)) * 0.25) * sustainFactor;

                    if (ShortFunctionWords.Contains(bare))
                        lenWeight *= 0.72;

                    // Repeated words in chorus/chant maintain cohesive rhythmic cadence
                    if (k > 0 && string.Equals(bare, StripPunct(parts[k - 1]), StringComparison.OrdinalIgnoreCase))
                        lenWeight = lenWeight * 0.6 + weights[k - 1] * 0.4;

                    // Trailing punctuation adds brief breath pause after the word
                    double pauseBonus = 0;
                    char lastChar = rawWord[rawWord.Length - 1];
                    if (lastChar == ',' || lastChar == ';') pauseBonus = 0.28;
                    else if (lastChar == ':' || lastChar == '—' || lastChar == '-') pauseBonus = 0.36;
                    else if (lastChar == '.' || lastChar == '!' || lastChar == '?' || lastChar == '…') pauseBonus = 0.58;

                    // Elongate last word modestly when line span has comfortable room (singing phrase tail)
                    if (k == parts.Length - 1 && rawSpan > parts.Length * 0.42)
                        lenWeight *= 1.35;

                    double w = Math.Max(0.35, lenWeight + pauseBonus);
                    weights[k] = w;
                    totalWeight += w;
                }

                var words = new Word[parts.Length];
                double cursor = line.At;
                double lineHardLimit = double.IsInfinity(line.End) ? (line.At + vocalSpan) : Math.Max(line.At, line.End);

                for (int k = 0; k < parts.Length; k++)
                {
                    double share = (vocalSpan * weights[k]) / Math.Max(0.01, totalWeight);

                    // Subtle optional beat-grid nudge (strictly <= 12% so beat tracking never overrides vocal cadence)
                    if (allowBeatHint && k > 0 && beatPeriod > 0.25)
                    {
                        double rel = cursor - line.At;
                        double nearestGrid = Math.Round(rel / (beatPeriod * 0.5)) * (beatPeriod * 0.5);
                        double nudge = (line.At + nearestGrid) - cursor;
                        double maxNudge = Math.Min(0.06, share * 0.12);
                        if (Math.Abs(nudge) <= maxNudge)
                        {
                            double nudged = cursor + nudge;
                            if (nudged >= words[k - 1].At + 0.03 && nudged < lineHardLimit - 0.04)
                                cursor = nudged;
                        }
                    }

                    double wEnd = cursor + share;
                    if (wEnd > lineHardLimit) wEnd = lineHardLimit;
                    if (k == parts.Length - 1 && !double.IsInfinity(nextGap) && wEnd > line.At + nextGap)
                        wEnd = line.At + nextGap;
                    if (wEnd < cursor) wEnd = cursor;

                    // Keep adjacent word monotonic if beat nudge compressed prior word slightly
                    if (k > 0 && words[k - 1].End > cursor)
                        words[k - 1].End = cursor;

                    words[k] = new Word
                    {
                        At = cursor,
                        End = wEnd,
                        HasExplicitEnd = false,
                        IsEstimated = true,
                        Text = k < parts.Length - 1 ? parts[k] + " " : parts[k]
                    };

                    cursor = wEnd;
                }

                result.Add(new Line
                {
                    At = line.At,
                    End = line.End,
                    HasExplicitEnd = line.HasExplicitEnd,
                    IsSilenceMarker = false,
                    TimingKind = LyricTimingKind.EstimatedWord,
                    Text = line.Text,
                    Words = words
                });
            }

            return result;
        }

        static double ComputeVowelSustainFactor(string word)
        {
            if (string.IsNullOrEmpty(word) || word.Length < 3) return 1.0;
            int maxRun = 1, run = 1;
            char prev = char.ToLowerInvariant(word[0]);
            for (int i = 1; i < word.Length; i++)
            {
                char c = char.ToLowerInvariant(word[i]);
                if (IsVowelChar(c) && c == prev)
                {
                    run++;
                    if (run > maxRun) maxRun = run;
                }
                else
                {
                    run = 1;
                    prev = c;
                }
            }
            return maxRun >= 3 ? Math.Min(1.75, 1.0 + (maxRun - 2) * 0.18) : 1.0;
        }

        static double EstimateSyllables(string word)
        {
            if (string.IsNullOrEmpty(word)) return 1.0;

            int trVowels = 0;
            int latinClusters = 0;
            bool inVowelCluster = false;
            bool hasTurkishSpecific = false;

            for (int i = 0; i < word.Length; i++)
            {
                char c = word[i];
                if (c == 'ı' || c == 'İ' || c == 'ö' || c == 'Ö' || c == 'ü' || c == 'Ü'
                    || c == 'ş' || c == 'Ş' || c == 'ğ' || c == 'Ğ' || c == 'ç' || c == 'Ç')
                    hasTurkishSpecific = true;

                bool isVowel = IsVowelChar(c);
                if (isVowel)
                {
                    trVowels++;
                    if (!inVowelCluster)
                    {
                        latinClusters++;
                        inVowelCluster = true;
                    }
                }
                else
                {
                    inVowelCluster = false;
                }
            }

            // In Turkish almost every vowel represents its own syllable; in English vowel digraphs form one cluster.
            if (hasTurkishSpecific || trVowels <= 2)
                return Math.Max(1.0, trVowels);

            return Math.Max(1.0, latinClusters * 0.75 + trVowels * 0.25);
        }

        static bool IsVowelChar(char c)
        {
            switch (c)
            {
                case 'a': case 'e': case 'ı': case 'i': case 'o': case 'ö': case 'u': case 'ü':
                case 'A': case 'E': case 'I': case 'İ': case 'O': case 'Ö': case 'U': case 'Ü':
                case 'y': case 'Y':
                    return true;
                default:
                    return false;
            }
        }

        static string StripPunct(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "";
            int start = 0;
            int end = raw.Length - 1;
            while (start <= end && !char.IsLetterOrDigit(raw[start])) start++;
            while (end >= start && !char.IsLetterOrDigit(raw[end])) end--;
            if (start > end) return raw;
            return raw.Substring(start, end - start + 1);
        }
    }
}
