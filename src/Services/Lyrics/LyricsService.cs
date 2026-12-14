using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using Ahenk.Domain;

namespace Ahenk.Services.Lyrics
{
    // LRCLIB provider implementation behind ILyricsProvider.
    // Implements a multi-step fallback chain:
    //   1. Exact /api/get (artist, title, album?, duration?)
    //   2. Normalized primary artist + normalized title /api/get (without album)
    //   3. /api/search by original artist + clean title
    //   4. /api/search by primary artist + clean title (multi-artist tracks)
    //   5. /api/search by free-text q={primaryArtist} {cleanTitle}
    //   6. Strict LyricsMatchScorer validation (never auto-accepts mismatched version/artist/duration)
    internal sealed class LyricsService : ILyricsProvider
    {
        public string Name { get { return "LRCLIB"; } }
        public bool SupportsWordTiming { get { return false; } }

        internal Func<string, CancellationToken, Task<HttpFetchResponse>> HttpGetOverride { get; set; }

        static readonly HttpClient Http = CreateHttpClient();

        static HttpClient CreateHttpClient()
        {
            try { ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12; }
            catch (Exception) { }
            var client = new HttpClient();
            client.Timeout = TimeSpan.FromSeconds(10);
            client.DefaultRequestHeaders.UserAgent.ParseAdd("Ahenk/0.5.0");
            return client;
        }

        public static string NormalizeTrackTitle(string title)
        {
            return LyricsMatchScorer.StripVersionNoise(title);
        }

        public Task<OnlineLyricsFetchResult> FetchAsync(TrackIdentity query, CancellationToken ct)
        {
            return FetchOnlineAsync(query, ct);
        }

        // Pure fetch + scoring only. Never writes to disk so caller can validate track generation & manual priority.
        public async Task<OnlineLyricsFetchResult> FetchOnlineAsync(TrackIdentity query, CancellationToken ct)
        {
            var empty = new OnlineLyricsFetchResult { ProviderName = Name };
            if (query == null || string.IsNullOrWhiteSpace(query.Artist) || string.IsNullOrWhiteSpace(query.Title))
            {
                empty.LastErrorDetail = "Sanatçı veya parça adı eksik.";
                return empty;
            }

            var candidates = new List<LrclibCandidate>();
            var seenKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var errors = new List<string>();
            int lastHttp = 0;
            bool anyNetworkFailure = false;
            bool anyHttpResponse = false;

            string primaryArtistRaw = ExtractPrimaryArtistRaw(query.Artist);
            string cleanTitle = LyricsMatchScorer.StripVersionNoise(query.Title);
            bool hasDuration = query.DurationSeconds > 5.0;
            string durParam = hasDuration
                ? "&duration=" + Math.Round(query.DurationSeconds).ToString(CultureInfo.InvariantCulture)
                : "";

            // Step 1: Exact /api/get
            string getUrl = "https://lrclib.net/api/get?artist_name=" + Uri.EscapeDataString(query.Artist)
                + "&track_name=" + Uri.EscapeDataString(query.Title)
                + (string.IsNullOrWhiteSpace(query.Album) ? "" : "&album_name=" + Uri.EscapeDataString(query.Album))
                + durParam;
            var r1 = await TryFetchStepAsync("Step1:/api/get", getUrl, ct);
            TrackStepOutcome(r1, errors, ref lastHttp, ref anyNetworkFailure, ref anyHttpResponse);
            int added1 = CollectCandidates(r1.Body, false, seenKeys, candidates, "ExactGet");
            string stepUsed = added1 > 0 ? "ExactGet" : "";

            using (var pending = CancellationTokenSource.CreateLinkedTokenSource(ct))
            {
                Task<HttpFetchResponse> search = null;
                string searchUrl = "https://lrclib.net/api/search?artist_name=" + Uri.EscapeDataString(query.Artist)
                    + "&track_name=" + Uri.EscapeDataString(cleanTitle);
                // Step 2: Normalized primary artist + clean title /api/get without album noise
                if (!HasGoodAcceptedCandidate(query, candidates)
                    && (!string.Equals(primaryArtistRaw, query.Artist.Trim(), StringComparison.OrdinalIgnoreCase)
                        || !string.Equals(cleanTitle, query.Title.Trim(), StringComparison.OrdinalIgnoreCase)
                        || !string.IsNullOrWhiteSpace(query.Album)))
                {
                    string normUrl = "https://lrclib.net/api/get?artist_name=" + Uri.EscapeDataString(primaryArtistRaw)
                        + "&track_name=" + Uri.EscapeDataString(cleanTitle)
                        + durParam;
                    var normalized = TryFetchStepAsync("Step2:/api/get(norm)", normUrl, ct);
                    // Overlap only slow fallbacks. Keep the more specific lookup first in scoring.
                    if (!normalized.IsCompleted && await Task.WhenAny(normalized, Task.Delay(180, ct)) != normalized)
                    {
                        ct.ThrowIfCancellationRequested();
                        search = TryFetchStepAsync("Step3:/api/search", searchUrl, pending.Token);
                    }
                    var r2 = await normalized;
                    TrackStepOutcome(r2, errors, ref lastHttp, ref anyNetworkFailure, ref anyHttpResponse);
                    int added2 = CollectCandidates(r2.Body, false, seenKeys, candidates, "NormalizedGet");
                    if (added2 > 0 && string.IsNullOrEmpty(stepUsed)) stepUsed = "NormalizedGet";
                }

                // Step 3: /api/search by full artist + clean title
                if (!HasGoodAcceptedCandidate(query, candidates))
                {
                    var r3 = await (search ?? TryFetchStepAsync("Step3:/api/search", searchUrl, ct));
                    TrackStepOutcome(r3, errors, ref lastHttp, ref anyNetworkFailure, ref anyHttpResponse);
                    int added3 = CollectCandidates(r3.Body, true, seenKeys, candidates, "ArtistTitleSearch");
                    if (added3 > 0 && string.IsNullOrEmpty(stepUsed)) stepUsed = "ArtistTitleSearch";
                }

                else if (search != null)
                {
                    pending.Cancel();
                    try { await search; }
                    catch (OperationCanceledException) { ct.ThrowIfCancellationRequested(); }
                }
            }

            // Step 4: /api/search by primary artist (for multi-artist Spotify strings like "The Weeknd, Daft Punk")
            if (!HasGoodAcceptedCandidate(query, candidates)
                && !string.Equals(primaryArtistRaw, query.Artist.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                string searchPrimUrl = "https://lrclib.net/api/search?artist_name=" + Uri.EscapeDataString(primaryArtistRaw)
                    + "&track_name=" + Uri.EscapeDataString(cleanTitle);
                var r4 = await TryFetchStepAsync("Step4:/api/search(primary)", searchPrimUrl, ct);
                TrackStepOutcome(r4, errors, ref lastHttp, ref anyNetworkFailure, ref anyHttpResponse);
                int added4 = CollectCandidates(r4.Body, true, seenKeys, candidates, "PrimaryArtistSearch");
                if (added4 > 0 && string.IsNullOrEmpty(stepUsed)) stepUsed = "PrimaryArtistSearch";
            }

            // Step 5: Free-text q= query fallback when strict field matching returns no usable candidate
            if (!HasGoodAcceptedCandidate(query, candidates))
            {
                string qUrl = "https://lrclib.net/api/search?q=" + Uri.EscapeDataString((primaryArtistRaw + " " + cleanTitle).Trim());
                var r5 = await TryFetchStepAsync("Step5:/api/search(q)", qUrl, ct);
                TrackStepOutcome(r5, errors, ref lastHttp, ref anyNetworkFailure, ref anyHttpResponse);
                int added5 = CollectCandidates(r5.Body, true, seenKeys, candidates, "QueryFallbackSearch");
                if (added5 > 0 && string.IsNullOrEmpty(stepUsed)) stepUsed = "QueryFallbackSearch";
            }

            empty.LastHttpStatusCode = lastHttp;
            empty.LookupStepUsed = stepUsed;
            empty.CandidatesChecked = candidates.Count;
            empty.NetworkError = anyNetworkFailure && !anyHttpResponse;

            if (candidates.Count == 0)
            {
                empty.LastErrorDetail = errors.Count > 0
                    ? string.Join(" | ", errors.ToArray())
                    : (empty.NetworkError ? "İnternet bağlantısı veya TLS hatası." : "LRCLIB eşleşme döndürmedi (404/boş).");
                return empty;
            }

            // Step 6: Strict scorer selection
            var scored = new List<LyricMatchResult>();
            for (int i = 0; i < candidates.Count; i++)
            {
                var res = LyricsMatchScorer.ScoreCandidate(query, candidates[i]);
                if (res.Confidence != LyricMatchConfidence.Rejected)
                    scored.Add(res);
            }

            if (scored.Count == 0)
            {
                empty.LastErrorDetail = candidates.Count + " aday incelendi ancak tümü sürüm/süre/sanatçı doğrulamasında elendi.";
                return empty;
            }

            scored.Sort((a, b) =>
            {
                // Within the same confidence band prefer playable lyrics over plain text.
                int confidence = b.Confidence.CompareTo(a.Confidence);
                if (confidence != 0) return confidence;
                int timed = string.IsNullOrWhiteSpace(a.Candidate.SyncedLyrics).CompareTo(string.IsNullOrWhiteSpace(b.Candidate.SyncedLyrics));
                return timed != 0 ? timed : b.Score.CompareTo(a.Score);
            });
            var best = scored[0];
            var doc = BuildDocumentFromCandidate(best.Candidate, best.Confidence);
            doc.ProviderName = Name;

            var result = new OnlineLyricsFetchResult
            {
                Document = doc,
                RawSyncedContent = best.Candidate.SyncedLyrics ?? "",
                Confidence = best.Confidence,
                ProviderName = Name,
                LastHttpStatusCode = lastHttp,
                LookupStepUsed = best.Candidate.LookupStep,
                NetworkError = false,
                CandidatesChecked = candidates.Count,
                LastErrorDetail = errors.Count > 0 ? string.Join(" | ", errors.ToArray()) : ""
            };

            for (int i = 1; i < scored.Count && i < 6; i++)
                result.Alternatives.Add(scored[i]);

            return result;
        }

        static bool HasGoodAcceptedCandidate(TrackIdentity query, List<LrclibCandidate> candidates)
        {
            for (int i = 0; i < candidates.Count; i++)
            {
                var c = candidates[i];
                if (c == null || c.Instrumental || string.IsNullOrWhiteSpace(c.SyncedLyrics)) continue;
                var sc = LyricsMatchScorer.ScoreCandidate(query, c);
                if (sc.Confidence >= LyricMatchConfidence.High)
                    return true;
            }
            return false;
        }

        static string ExtractPrimaryArtistRaw(string artist)
        {
            if (string.IsNullOrWhiteSpace(artist)) return "";
            string[] parts = artist.Split(new[] { ',', '&', ';', '/' }, StringSplitOptions.RemoveEmptyEntries);
            string first = parts.Length > 0 ? parts[0].Trim() : artist.Trim();
            int featIdx = first.IndexOf(" feat", StringComparison.OrdinalIgnoreCase);
            if (featIdx > 1) first = first.Substring(0, featIdx).Trim();
            int ftIdx = first.IndexOf(" ft.", StringComparison.OrdinalIgnoreCase);
            if (ftIdx > 1) first = first.Substring(0, ftIdx).Trim();
            return first.Length > 0 ? first : artist.Trim();
        }

        static void TrackStepOutcome(HttpFetchResponse res, List<string> errors, ref int lastHttp, ref bool anyNetFail, ref bool anyHttpResp)
        {
            if (res == null) return;
            if (res.StatusCode > 0)
            {
                lastHttp = res.StatusCode;
                anyHttpResp = true;
            }
            if (!string.IsNullOrEmpty(res.ErrorDetail))
            {
                errors.Add(res.ErrorDetail);
                if (res.StatusCode == 0)
                    anyNetFail = true;
            }
        }

        static int CollectCandidates(string body, bool isArray, HashSet<string> seenKeys, List<LrclibCandidate> candidates, string lookupStep)
        {
            if (string.IsNullOrWhiteSpace(body)) return 0;
            int added = 0;
            try
            {
                var serializer = new JavaScriptSerializer();
                if (!isArray)
                {
                    var dict = serializer.DeserializeObject(body) as Dictionary<string, object>;
                    if (dict != null)
                    {
                        var c = ParseCandidate(dict); c.LookupStep = lookupStep;
                        if (AddUniqueCandidate(c, seenKeys, candidates)) added++;
                    }
                }
                else
                {
                    var items = serializer.DeserializeObject(body) as object[];
                    if (items != null)
                    {
                        for (int i = 0; i < items.Length; i++)
                        {
                            var dict = items[i] as Dictionary<string, object>;
                            if (dict != null)
                            {
                                var c = ParseCandidate(dict); c.LookupStep = lookupStep;
                                if (AddUniqueCandidate(c, seenKeys, candidates)) added++;
                            }
                        }
                    }
                }
            }
            catch (Exception)
            {
            }
            return added;
        }

        static bool AddUniqueCandidate(LrclibCandidate c, HashSet<string> seenKeys, List<LrclibCandidate> candidates)
        {
            if (c == null || string.IsNullOrWhiteSpace(c.TrackName)) return false;
            // A nonempty field is not evidence that the provider returned usable timestamps.
            if (!string.IsNullOrWhiteSpace(c.SyncedLyrics) && !LrcParser.ParseDocument(c.SyncedLyrics, "LRCLIB").HasSyncedLines)
            {
                if (string.IsNullOrWhiteSpace(c.PlainLyrics)) c.PlainLyrics = c.SyncedLyrics;
                c.SyncedLyrics = null;
            }
            if (!c.Instrumental && string.IsNullOrWhiteSpace(c.SyncedLyrics) && string.IsNullOrWhiteSpace(c.PlainLyrics)) return false;
            string key = (c.ArtistName ?? "") + "|" + c.TrackName + "|" + c.AlbumName + "|" + Math.Round(c.Duration)
                + "|" + (c.Instrumental ? "I" : !string.IsNullOrWhiteSpace(c.SyncedLyrics) ? "S" : "P");
            if (!seenKeys.Add(key)) return false;
            candidates.Add(c);
            return true;
        }

        public static LyricDocument BuildDocumentFromCandidate(LrclibCandidate candidate, LyricMatchConfidence confidence)
        {
            if (candidate.Instrumental)
            {
                return new LyricDocument
                {
                    TimingKind = LyricTimingKind.Instrumental,
                    MatchConfidence = confidence,
                    SourceLabel = "LRCLIB · Enstrümantal"
                };
            }

            if (!string.IsNullOrWhiteSpace(candidate.SyncedLyrics))
            {
                var doc = LrcParser.ParseDocument(candidate.SyncedLyrics, "LRCLIB", LyricCacheKind.Online);
                doc.MatchConfidence = confidence;
                return doc;
            }

            if (!string.IsNullOrWhiteSpace(candidate.PlainLyrics))
            {
                return new LyricDocument
                {
                    TimingKind = LyricTimingKind.PlainText,
                    PlainText = candidate.PlainLyrics.Trim(),
                    MatchConfidence = confidence,
                    SourceLabel = "LRCLIB · Zaman damgasız"
                };
            }

            return new LyricDocument();
        }

        async Task<HttpFetchResponse> TryFetchStepAsync(string stepTag, string url, CancellationToken ct)
        {
            if (HttpGetOverride != null)
                return await HttpGetOverride(url, ct);

            try
            {
                using (var response = await Http.GetAsync(url, ct))
                {
                    int code = (int)response.StatusCode;
                    if (response.StatusCode == HttpStatusCode.NotFound)
                        return new HttpFetchResponse { StatusCode = code, Body = null };
                    if (!response.IsSuccessStatusCode)
                        return new HttpFetchResponse { StatusCode = code, ErrorDetail = stepTag + ": HTTP " + code };
                    string body = await response.Content.ReadAsStringAsync();
                    return new HttpFetchResponse { StatusCode = code, Body = body };
                }
            }
            catch (OperationCanceledException)
            {
                if (ct.IsCancellationRequested) throw;
                return new HttpFetchResponse { StatusCode = 0, ErrorDetail = stepTag + ": Zaman aşımı" };
            }
            catch (HttpRequestException ex)
            {
                return new HttpFetchResponse { StatusCode = 0, ErrorDetail = stepTag + ": " + ex.Message };
            }
        }

        static LrclibCandidate ParseCandidate(Dictionary<string, object> dict)
        {
            return new LrclibCandidate
            {
                TrackName = ReadString(dict, "trackName") ?? ReadString(dict, "name") ?? "",
                ArtistName = ReadString(dict, "artistName") ?? "",
                AlbumName = ReadString(dict, "albumName") ?? "",
                Duration = ReadDouble(dict, "duration"),
                Instrumental = ReadBool(dict, "instrumental"),
                SyncedLyrics = ReadString(dict, "syncedLyrics"),
                PlainLyrics = ReadString(dict, "plainLyrics")
            };
        }

        static string ReadString(Dictionary<string, object> dict, string key)
        {
            object value;
            return dict.TryGetValue(key, out value) ? value as string : null;
        }

        static bool ReadBool(Dictionary<string, object> dict, string key)
        {
            object value;
            if (!dict.TryGetValue(key, out value) || value == null) return false;
            if (value is bool) return (bool)value;
            return false;
        }

        static double ReadDouble(Dictionary<string, object> dict, string key)
        {
            object value;
            if (!dict.TryGetValue(key, out value) || value == null) return 0;
            if (value is int) return (int)value;
            if (value is long) return (long)value;
            if (value is double) return (double)value;
            if (value is decimal) return (double)(decimal)value;
            return 0;
        }
    }
}
