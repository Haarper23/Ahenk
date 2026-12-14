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
            @"\s*[\(\[][^\)\]]*\b(remaster(?:ed)?|live|deluxe|edition|version|feat\.?|ft\.?|radio\s+edit|edit|mono|stereo|bonus|acoustic|explicit|clean|demo|mix|remix|extended|cover|sped\s+up|slowed|reverb|instrumental)\b[^\)\]]*[\)\]]",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        static readonly Regex DashNoise = new Regex(
            @"\s+-\s+.*\b(remaster(?:ed)?|live|deluxe|edition|version|radio\s+edit|edit|mono|stereo|acoustic|demo|mix|remix|extended|cover|sped\s+up|slowed|reverb|instrumental)\b.*$",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        static readonly Regex FeatNoise = new Regex(
            @"\s*[\(\[]?\b(feat\.?|ft\.?|featuring)\b[^\)\]]*[\)\]]?",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        static readonly Regex MultiSpace = new Regex(@"\s{2,}", RegexOptions.Compiled);
        static readonly Regex Punctuation = new Regex(@"[^\p{L}\p{N}\s]+", RegexOptions.Compiled);

        static readonly string[] StrictVersionTokens = new[]
        {
            "live", "acoustic", "remix", "instrumental", "extended", "cover", "sped up", "slowed", "reverb"
        };

        static readonly string[] SoftVersionTokens = new[]
        {
            "remastered", "remaster", "radio edit"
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
            string lower = value.Trim().ToLower(TrCulture);
            lower = Punctuation.Replace(lower, " ");
            lower = MultiSpace.Replace(lower, " ").Trim();
            return lower;
        }

        public static string NormalizePrimaryArtist(string artist)
        {
            if (string.IsNullOrWhiteSpace(artist)) return "";
            string[] parts = artist.Split(new[] { ',', '&', ';', '/' }, StringSplitOptions.RemoveEmptyEntries);
            string primary = parts.Length > 0 ? parts[0] : artist;
            primary = FeatNoise.Replace(primary, " ");
            return NormalizeText(primary);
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
                TokenSimilarity(qPrimaryArtist, cPrimaryArtist),
                TokenSimilarity(qFullArtist, cFullArtist));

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

            // Strict version comparison (Live vs Studio, Remix vs Original, Slowed vs Original, etc.)
            var qTags = ExtractVersionTags(query.Title);
            var cTags = ExtractVersionTags(candidate.TrackName);
            int strictMismatchCount = 0;
            for (int i = 0; i < StrictVersionTokens.Length; i++)
            {
                string tok = StrictVersionTokens[i];
                if (qTags.Contains(tok) != cTags.Contains(tok))
                    strictMismatchCount++;
            }
            if (strictMismatchCount > 0)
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
                score += 8.0;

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

            var setB = new HashSet<string>(tokB, StringComparer.Ordinal);
            int matches = 0;
            for (int i = 0; i < tokA.Length; i++)
            {
                if (setB.Contains(tokA[i])) matches++;
            }

            int union = tokA.Length + tokB.Length - matches;
            return union > 0 ? (double)matches / union : 0;
        }
    }
}
