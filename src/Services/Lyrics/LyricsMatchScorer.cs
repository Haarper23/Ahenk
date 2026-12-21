using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Ahenk.Domain;

namespace Ahenk.Services.Lyrics
{
    internal sealed class LrclibCandidate
    {
        public string LookupStep;
        public string TrackName;
        public string ArtistName;
        public string AlbumName;
        public double Duration;
        public bool Instrumental;
        public string SyncedLyrics;
        public string PlainLyrics;

        public LrclibCandidate()
        {
            TrackName = "";
            ArtistName = "";
            AlbumName = "";
        }
    }

    internal sealed class LyricMatchResult
    {
        public double Score;
        public LyricMatchConfidence Confidence;
        public string Reason;
        public LrclibCandidate Candidate;

        public LyricMatchResult()
        {
            Reason = "";
        }
    }

    internal static class LyricsMatchScorer
    {
        static readonly CultureInfo TrCulture = CultureInfo.GetCultureInfo("tr-TR");

        static readonly Regex BracketNoise = new Regex(
            @"\s*[\(\[][^\)\]]*\b(remaster(?:ed)?|live|deluxe|edition|version|feat\.?|ft\.?|featuring|radio\s+edit|edit|mono|stereo|bonus|acoustic|explicit|clean|demo|mix|remix|extended|cover|sped\s+up|slowed|reverb|instrumental|original\s+motion\s+picture\s+soundtrack|soundtrack)\b[^\)\]]*[\)\]]",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        static readonly Regex DashNoise = new Regex(
            @"\s+[-–—]\s+.*\b(remaster(?:ed)?|live|deluxe|edition|version|radio\s+edit|edit|mono|stereo|acoustic|demo|mix|remix|extended|cover|sped\s+up|slowed|reverb|instrumental|soundtrack)\b.*$",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        static readonly Regex FeatNoise = new Regex(
            @"\s*[\(\[]?\b(feat\.?|ft\.?|featuring)\b[^\)\]]*[\)\]]?",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        static readonly Regex MultiSpace = new Regex(@"\s{2,}", RegexOptions.Compiled);
        static readonly Regex Punctuation = new Regex(@"[^\p{L}\p{N}\s\*]+", RegexOptions.Compiled);

        static readonly string[] StrictVersionTokens = new[]
        {
            "live", "acoustic", "remix", "instrumental", "karaoke", "extended", "cover", "sped up", "slowed", "reverb"
        };

        static readonly string[] SoftVersionTokens = new[]
        {
            "remastered", "remaster", "radio edit", "explicit", "clean"
        };

        public static string StripVersionNoise(string title)
        {
            if (string.IsNullOrWhiteSpace(title)) return "";
            string cleaned = BracketNoise.Replace(title, " ");
            cleaned = DashNoise.Replace(cleaned, " ");
            cleaned = FeatNoise.Replace(cleaned, " ");
            cleaned = MultiSpace.Replace(cleaned, " ").Trim();
            return string.IsNullOrEmpty(cleaned) ? title.Trim() : cleaned;
        }

        public static string NormalizeText(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return "";
            string norm = value.Normalize(NormalizationForm.FormC)
                .Replace('\u2018', '\'').Replace('\u2019', '\'')
                .Replace('\u201C', '"').Replace('\u201D', '"')
                .Replace('\u2013', '-').Replace('\u2014', '-');
            // Normalize stylized '$' inside words (e.g. A$AP -> ASAP, Ke$ha -> Kesha)
            norm = Regex.Replace(norm, @"(?<=\p{L})\$(?=\p{L})", "s");
            norm = norm.Replace("$", "s");
            // Use invariant lower for pure ASCII so 'I' -> 'i'; use Turkish lower when Turkish letters exist
            bool hasTr = ContainsTurkishLetters(norm);
            string lower = hasTr ? norm.Trim().ToLower(TrCulture) : norm.Trim().ToLowerInvariant();
            lower = Punctuation.Replace(lower, " ");
            lower = MultiSpace.Replace(lower, " ").Trim();
            return lower;
        }

        static bool ContainsTurkishLetters(string s)
        {
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c == '\u0130' || c == '\u0131' || c == '\u015E' || c == '\u015F'
                    || c == '\u011E' || c == '\u011F' || c == '\u00C7' || c == '\u00E7'
                    || c == '\u00D6' || c == '\u00F6' || c == '\u00DC' || c == '\u00FC')
                    return true;
            }
            return false;
        }

        public static string NormalizePrimaryArtist(string artist)
        {
            if (string.IsNullOrWhiteSpace(artist)) return "";
            string cleaned = FeatNoise.Replace(artist, " ");
            string[] parts = cleaned.Split(new[] { ',', '&', ';', '/' }, StringSplitOptions.RemoveEmptyEntries);
            string primary = parts.Length > 0 ? parts[0] : cleaned;
            return NormalizeText(primary);
        }

        public static List<string> ExtractNormalizedArtists(string artist)
        {
            var list = new List<string>();
            if (string.IsNullOrWhiteSpace(artist)) return list;
            string s = Regex.Replace(artist, @"\b(feat\.?|ft\.?|featuring|with|x)\b", ",", RegexOptions.IgnoreCase);
            string[] parts = s.Split(new[] { ',', '&', ';', '/' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < parts.Length; i++)
            {
                string n = NormalizeText(parts[i]);
                if (!string.IsNullOrEmpty(n) && !list.Contains(n))
                    list.Add(n);
            }
            return list;
        }

        public static double ArtistSetSimilarity(string artistA, string artistB)
        {
            var a = ExtractNormalizedArtists(artistA);
            var b = ExtractNormalizedArtists(artistB);
            if (a.Count == 0 || b.Count == 0) return 0.0;
            int matched = 0;
            for (int i = 0; i < a.Count; i++)
            {
                for (int j = 0; j < b.Count; j++)
                {
                    if (string.Equals(a[i], b[j], StringComparison.Ordinal)
                        || string.Equals(a[i].Replace(" ", ""), b[j].Replace(" ", ""), StringComparison.Ordinal)
                        || TokenSimilarity(a[i], b[j]) >= 0.85)
                    {
                        matched++;
                        break;
                    }
                }
            }
            int denom = Math.Max(1, Math.Min(a.Count, b.Count));
            double overlap = matched / (double)denom;
            double unionSim = (2.0 * matched) / (double)(a.Count + b.Count);
            return Math.Max(overlap * 0.92, unionSim);
        }

        public static HashSet<string> ExtractVersionTags(string title)
        {
            var tags = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (string.IsNullOrWhiteSpace(title)) return tags;
            string lower = title.ToLowerInvariant();

            for (int i = 0; i < StrictVersionTokens.Length; i++)
            {
                string tok = StrictVersionTokens[i];
                if (Regex.IsMatch(lower, @"\b" + Regex.Escape(tok) + @"\b"))
                    tags.Add(tok);
            }
            for (int i = 0; i < SoftVersionTokens.Length; i++)
            {
                string tok = SoftVersionTokens[i];
                if (Regex.IsMatch(lower, @"\b" + Regex.Escape(tok) + @"\b"))
                    tags.Add(tok == "remaster" ? "remastered" : tok);
            }
            return tags;
        }

        public static string FormatVersionTags(string title)
        {
            var tags = ExtractVersionTags(title);
            if (tags.Count == 0) return "";
            var list = new List<string>(tags);
            list.Sort(StringComparer.OrdinalIgnoreCase);
            return string.Join(",", list.ToArray());
        }

        public static LyricMatchResult ScoreCandidate(TrackIdentity query, LrclibCandidate candidate)
        {
            if (query == null || candidate == null)
                return new LyricMatchResult { Score = 0, Confidence = LyricMatchConfidence.Rejected, Reason = "Null input", Candidate = candidate };

            string qPrimaryArtist = NormalizePrimaryArtist(query.Artist);
            string cPrimaryArtist = NormalizePrimaryArtist(candidate.ArtistName);
            string qFullArtist = NormalizeText(query.Artist);
            string cFullArtist = NormalizeText(candidate.ArtistName);

            double artistSim = Math.Max(
                Math.Max(TokenSimilarity(qPrimaryArtist, cPrimaryArtist), TokenSimilarity(qFullArtist, cFullArtist)),
                ArtistSetSimilarity(query.Artist, candidate.ArtistName));

            if (artistSim < 0.45 && !ContainsWholeToken(cFullArtist, qPrimaryArtist) && !ContainsWholeToken(qFullArtist, cPrimaryArtist))
            {
                return new LyricMatchResult
                {
                    Score = 10,
                    Confidence = LyricMatchConfidence.Rejected,
                    Reason = "Artist mismatch",
                    Candidate = candidate
                };
            }

            string qTitleNorm = NormalizeText(StripVersionNoise(query.Title));
            string cTitleNorm = NormalizeText(StripVersionNoise(candidate.TrackName));
            double titleSim = TokenSimilarity(qTitleNorm, cTitleNorm);
            if (titleSim < 0.45)
            {
                return new LyricMatchResult
                {
                    Score = 15,
                    Confidence = LyricMatchConfidence.Rejected,
                    Reason = "Title mismatch",
                    Candidate = candidate
                };
            }

            // Strict version comparison (Live vs Studio, Remix vs Original, Slowed vs Original, Clean vs Explicit conflict)
            var qTags = ExtractVersionTags(query.Title);
            var cTags = ExtractVersionTags(candidate.TrackName);
            int strictMismatchCount = 0;
            for (int i = 0; i < StrictVersionTokens.Length; i++)
            {
                string tok = StrictVersionTokens[i];
                if (qTags.Contains(tok) != cTags.Contains(tok))
                    strictMismatchCount++;
            }
            bool cleanExplicitConflict = (qTags.Contains("clean") && cTags.Contains("explicit"))
                || (qTags.Contains("explicit") && cTags.Contains("clean"));
            if (strictMismatchCount > 0 || cleanExplicitConflict || (qTags.Contains("instrumental") && !candidate.Instrumental))
            {
                return new LyricMatchResult
                {
                    Score = 20,
                    Confidence = LyricMatchConfidence.Rejected,
                    Reason = "Version tag conflict",
                    Candidate = candidate
                };
            }

            double score = 0;
            score += artistSim * 30.0;
            score += titleSim * 35.0;

            bool unknownDuration = query.DurationSeconds <= 0 || candidate.Duration <= 0;
            if (unknownDuration)
            {
                // Never grant perfect duration score when duration is unknown.
                score += 4.0;
            }
            else
            {
                double delta = Math.Abs(query.DurationSeconds - candidate.Duration);
                if (delta <= 2.0) score += 25.0;
                else if (delta <= 5.0) score += 12.0;
                else if (delta <= 12.0)
                {
                    if (artistSim >= 0.85 && titleSim >= 0.85)
                        score += 2.0;
                    else
                        return new LyricMatchResult { Score = 30, Confidence = LyricMatchConfidence.Rejected, Reason = "Duration mismatch without strong metadata", Candidate = candidate };
                }
                else
                {
                    return new LyricMatchResult
                    {
                        Score = 25,
                        Confidence = LyricMatchConfidence.Rejected,
                        Reason = "Duration delta > 12s",
                        Candidate = candidate
                    };
                }
            }

            string qAlbum = NormalizeText(StripVersionNoise(query.Album));
            string cAlbum = NormalizeText(StripVersionNoise(candidate.AlbumName));
            if (qAlbum.Length > 0 && cAlbum.Length > 0)
            {
                double albumSim = TokenSimilarity(qAlbum, cAlbum);
                score += albumSim * 10.0;
            }

            if (!string.IsNullOrWhiteSpace(candidate.SyncedLyrics))
            {
                score += 8.0;
                if (candidate.SyncedLyrics.IndexOf('<') >= 0)
                {
                    var probeLines = LrcParser.Parse(candidate.SyncedLyrics);
                    for (int i = 0; i < probeLines.Count; i++)
                    {
                        if (probeLines[i] != null && probeLines[i].HasRealWordTiming)
                        {
                            score += 3.0;
                            break;
                        }
                    }
                }
            }

            LyricMatchConfidence conf;
            if (score >= 82.0 && !unknownDuration) conf = LyricMatchConfidence.High;
            else if (score >= 64.0) conf = LyricMatchConfidence.Medium;
            else if (score >= 45.0) conf = LyricMatchConfidence.Low;
            else conf = LyricMatchConfidence.Rejected;

            return new LyricMatchResult
            {
                Score = score,
                Confidence = conf,
                Reason = unknownDuration ? "Matched without duration verification" : "Matched",
                Candidate = candidate
            };
        }

        internal static List<LyricMatchResult> DeduplicateScoredCandidates(List<LyricMatchResult> sortedScored)
        {
            if (sortedScored == null || sortedScored.Count <= 1) return sortedScored;
            var merged = new List<LyricMatchResult>();
            for (int i = 0; i < sortedScored.Count; i++)
            {
                var cur = sortedScored[i];
                bool isDup = false;
                for (int j = 0; j < merged.Count; j++)
                {
                    if (AreDuplicateRecordings(merged[j].Candidate, cur.Candidate))
                    {
                        isDup = true;
                        break;
                    }
                }
                if (!isDup) merged.Add(cur);
            }
            return merged;
        }

        internal static bool AreDuplicateRecordings(LrclibCandidate a, LrclibCandidate b)
        {
            if (a == null || b == null) return false;
            if (a.Duration > 0 && b.Duration > 0 && Math.Abs(a.Duration - b.Duration) > 2.5)
                return false;

            var tagsA = ExtractVersionTags(a.TrackName);
            var tagsB = ExtractVersionTags(b.TrackName);
            for (int i = 0; i < StrictVersionTokens.Length; i++)
                if (tagsA.Contains(StrictVersionTokens[i]) != tagsB.Contains(StrictVersionTokens[i]))
                    return false;

            if (ArtistSetSimilarity(a.ArtistName, b.ArtistName) < 0.70)
                return false;

            double titleSim = TokenSimilarity(NormalizeText(StripVersionNoise(a.TrackName)), NormalizeText(StripVersionNoise(b.TrackName)));
            if (titleSim < 0.75) return false;

            // Compare actual lyrics content & timing equivalence (keep distinct performances separate!)
            bool aSynced = !string.IsNullOrWhiteSpace(a.SyncedLyrics);
            bool bSynced = !string.IsNullOrWhiteSpace(b.SyncedLyrics);
            if (aSynced && bSynced)
                return AreEquivalentSyncedLyrics(a.SyncedLyrics, b.SyncedLyrics);
            if (!aSynced && !bSynced && !string.IsNullOrWhiteSpace(a.PlainLyrics) && !string.IsNullOrWhiteSpace(b.PlainLyrics))
                return TokenSimilarity(NormalizeText(a.PlainLyrics), NormalizeText(b.PlainLyrics)) >= 0.88;
            return false;
        }

        internal static bool AreEquivalentSyncedLyrics(string lrcA, string lrcB)
        {
            var linesA = LrcParser.Parse(lrcA);
            var linesB = LrcParser.Parse(lrcB);
            if (linesA.Count == 0 || linesB.Count == 0) return false;

            int minC = Math.Min(linesA.Count, linesB.Count);
            int maxC = Math.Max(linesA.Count, linesB.Count);
            // Catch missing outro / extra intro differences
            if (minC < maxC * 0.85 || Math.Abs(linesA.Count - linesB.Count) > Math.Max(2, (int)(maxC * 0.12)))
                return false;

            // Build indices covering ALL lines for <= 60-line songs, or head + middle + tail (always including last 15 lines) for longer songs.
            var indices = new List<int>();
            if (minC <= 60)
            {
                for (int i = 0; i < minC; i++) indices.Add(i);
            }
            else
            {
                for (int i = 0; i < 16; i++) indices.Add(i);
                int midStart = 16, midEnd = minC - 15;
                int step = Math.Max(1, (midEnd - midStart) / 16);
                for (int i = midStart; i < midEnd; i += step) indices.Add(i);
                for (int i = minC - 15; i < minC; i++) indices.Add(i);
            }

            int textMatches = 0;
            double sumAbsDelta = 0.0;
            double sumSignedDelta = 0.0;
            double maxAbsDelta = 0.0;
            double headSignedSum = 0.0; int headCount = 0;
            double tailSignedSum = 0.0; int tailCount = 0;
            int qSize = Math.Max(1, indices.Count / 3);

            int wordCompared = 0;
            double wordAbsSum = 0.0;
            double wordMaxAbs = 0.0;
            int wordOrderMismatches = 0;
            int wordDurMismatches = 0;
            int wordTimedCountA = 0, wordTimedCountB = 0;

            for (int k = 0; k < indices.Count; k++)
            {
                int i = indices[k];
                var lnA = linesA[i];
                var lnB = linesB[i];
                string tA = NormalizeText(lnA.Text);
                string tB = NormalizeText(lnB.Text);
                if (TokenSimilarity(tA, tB) >= 0.78) textMatches++;

                double signed = lnA.At - lnB.At;
                double absD = Math.Abs(signed);
                sumSignedDelta += signed;
                sumAbsDelta += absD;
                if (absD > maxAbsDelta) maxAbsDelta = absD;
                if (k < qSize) { headSignedSum += signed; headCount++; }
                if (k >= indices.Count - qSize) { tailSignedSum += signed; tailCount++; }

                // Check finite line-end timing divergence if both specify ends
                if (lnA.HasExplicitEnd && lnB.HasExplicitEnd && !double.IsInfinity(lnA.End) && !double.IsInfinity(lnB.End))
                {
                    double endDelta = Math.Abs(lnA.End - lnB.End);
                    if (endDelta > 0.45) maxAbsDelta = Math.Max(maxAbsDelta, endDelta);
                }

                bool hasWordsA = lnA.HasRealWordTiming;
                bool hasWordsB = lnB.HasRealWordTiming;
                if (hasWordsA) wordTimedCountA++;
                if (hasWordsB) wordTimedCountB++;

                if (hasWordsA && hasWordsB)
                {
                    int wMin = Math.Min(lnA.Words.Length, lnB.Words.Length);
                    int wMax = Math.Max(lnA.Words.Length, lnB.Words.Length);
                    if (wMax > 0 && (double)wMin / wMax < 0.75)
                        wordOrderMismatches++;

                    for (int w = 0; w < wMin; w++)
                    {
                        var wa = lnA.Words[w];
                        var wb = lnB.Words[w];
                        if (wa == null || wb == null) continue;
                        if (TokenSimilarity(NormalizeText(wa.Text), NormalizeText(wb.Text)) < 0.70)
                            wordOrderMismatches++;
                        double wd = Math.Abs(wa.At - wb.At);
                        wordAbsSum += wd;
                        if (wd > wordMaxAbs) wordMaxAbs = wd;
                        wordCompared++;

                        if (wa.HasExplicitEnd && wb.HasExplicitEnd && !double.IsInfinity(wa.End) && !double.IsInfinity(wb.End))
                        {
                            double durA = wa.End - wa.At;
                            double durB = wb.End - wb.At;
                            if (Math.Abs(durA - durB) > 0.35)
                                wordDurMismatches++;
                        }
                    }
                }
            }

            int checkedCount = indices.Count;
            if (checkedCount == 0) return false;
            double avgAbs = sumAbsDelta / checkedCount;
            double avgSigned = Math.Abs(sumSignedDelta / checkedCount);
            double driftSpan = (headCount > 0 && tailCount > 0)
                ? Math.Abs((tailSignedSum / tailCount) - (headSignedSum / headCount))
                : 0.0;

            bool textEquivalent = (textMatches / (double)checkedCount) >= 0.78;
            if (!textEquivalent) return false;

            bool lineTimingEquivalent = avgAbs <= 0.25
                && avgSigned <= 0.22
                && maxAbsDelta <= 0.45
                && driftSpan <= 0.30;
            if (!lineTimingEquivalent) return false;

            // If both carry real word timestamps, verify word-level timing equivalence too!
            if (wordCompared > 0)
            {
                double wordAvgAbs = wordAbsSum / wordCompared;
                if (wordAvgAbs > 0.22 || wordMaxAbs > 0.40) return false;
                if (wordOrderMismatches > Math.Max(1, wordCompared / 8)) return false;
                if (wordDurMismatches > Math.Max(1, wordCompared / 6)) return false;
            }

            return true;
        }

        internal static LyricMatchResult SelectBestWithAmbiguity(List<LyricMatchResult> sortedScored, out bool isAmbiguous)
        {
            isAmbiguous = false;
            if (sortedScored == null || sortedScored.Count == 0) return null;
            var deduped = DeduplicateScoredCandidates(sortedScored);
            var best = deduped[0];
            if (deduped.Count >= 2)
            {
                var second = deduped[1];
                bool bestSynced = best.Candidate != null && !string.IsNullOrWhiteSpace(best.Candidate.SyncedLyrics);
                bool secondSynced = second.Candidate != null && !string.IsNullOrWhiteSpace(second.Candidate.SyncedLyrics);
                bool distinctRecording = AreDistinctRecordings(best.Candidate, second.Candidate);
                double scoreGap = Math.Abs(best.Score - second.Score);
                bool nearTie = best.Confidence < LyricMatchConfidence.High
                    ? scoreGap <= 2.5
                    : scoreGap <= 0.8;
                if (best.Confidence == second.Confidence
                    && bestSynced == secondSynced
                    && distinctRecording
                    && nearTie)
                {
                    isAmbiguous = true;
                    return new LyricMatchResult
                    {
                        Score = best.Score,
                        Confidence = LyricMatchConfidence.Ambiguous,
                        Reason = "Ambiguous match between genuinely distinct recordings",
                        Candidate = best.Candidate
                    };
                }
            }
            return best;
        }

        static bool AreDistinctRecordings(LrclibCandidate a, LrclibCandidate b)
        {
            if (a == null || b == null) return false;
            if (AreDuplicateRecordings(a, b)) return false;

            if (ArtistSetSimilarity(a.ArtistName, b.ArtistName) < 0.75
                || TokenSimilarity(NormalizeText(StripVersionNoise(a.TrackName)), NormalizeText(StripVersionNoise(b.TrackName))) < 0.80)
                return true;

            var tagsA = ExtractVersionTags((a.TrackName ?? "") + " " + (a.AlbumName ?? ""));
            var tagsB = ExtractVersionTags((b.TrackName ?? "") + " " + (b.AlbumName ?? ""));
            for (int i = 0; i < StrictVersionTokens.Length; i++)
                if (tagsA.Contains(StrictVersionTokens[i]) != tagsB.Contains(StrictVersionTokens[i]))
                    return true;

            if (a.Duration > 0 && b.Duration > 0 && Math.Abs(a.Duration - b.Duration) >= 3.0)
                return true;

            string albumA = NormalizeText(StripVersionNoise(a.AlbumName));
            string albumB = NormalizeText(StripVersionNoise(b.AlbumName));
            if (albumA.Length > 0 && albumB.Length > 0
                && !string.Equals(albumA, albumB, StringComparison.Ordinal)
                && TokenSimilarity(albumA, albumB) < 0.75)
                return true;

            return false;
        }

        static bool ContainsWholeToken(string haystack, string needle)
        {
            if (string.IsNullOrEmpty(haystack) || string.IsNullOrEmpty(needle)) return false;
            return (" " + haystack + " ").IndexOf(" " + needle + " ", StringComparison.Ordinal) >= 0;
        }

        static double TokenSimilarity(string a, string b)
        {
            if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b)) return 0;
            if (string.Equals(a, b, StringComparison.Ordinal)) return 1.0;

            string[] tokA = a.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            string[] tokB = b.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (tokA.Length == 0 || tokB.Length == 0) return 0;

            var usedB = new bool[tokB.Length];
            int matches = 0;
            for (int i = 0; i < tokA.Length; i++)
            {
                for (int j = 0; j < tokB.Length; j++)
                {
                    if (usedB[j]) continue;
                    if (TokensMatchWithCensorWildcard(tokA[i], tokB[j]))
                    {
                        usedB[j] = true;
                        matches++;
                        break;
                    }
                }
            }

            int union = tokA.Length + tokB.Length - matches;
            return union > 0 ? (double)matches / union : 0;
        }

        static bool TokensMatchWithCensorWildcard(string x, string y)
        {
            if (string.Equals(x, y, StringComparison.Ordinal)) return true;
            if (string.IsNullOrEmpty(x) || string.IsNullOrEmpty(y) || x.Length != y.Length) return false;
            bool hasWild = false;
            for (int i = 0; i < x.Length; i++)
            {
                if (x[i] == '*' || y[i] == '*') { hasWild = true; continue; }
                if (x[i] != y[i]) return false;
            }
            return hasWild;
        }
    }
}
