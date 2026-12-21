using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Ahenk.Domain;

namespace Ahenk.Services.Lyrics
{
    internal sealed class HttpFetchResponse
    {
        public int StatusCode;
        public string Body;
        public string ErrorDetail;
    }

    internal sealed class OnlineLyricsFetchResult
    {
        public LyricDocument Document;
        public string RawSyncedContent;
        public LyricMatchConfidence Confidence;
        public string ProviderName;
        public string LastErrorDetail;
        public int LastHttpStatusCode;
        public string LookupStepUsed;
        public bool NetworkError;
        public bool IsAmbiguous;
        public int CandidatesChecked;
        public List<LyricMatchResult> Alternatives;

        public OnlineLyricsFetchResult()
        {
            Document = new LyricDocument();
            RawSyncedContent = "";
            Confidence = LyricMatchConfidence.Rejected;
            ProviderName = "LRCLIB";
            LastErrorDetail = "";
            LookupStepUsed = "";
            Alternatives = new List<LyricMatchResult>();
        }
    }

    internal interface ILyricsProvider
    {
        string Name { get; }
        bool SupportsWordTiming { get; }
        Task<OnlineLyricsFetchResult> FetchAsync(TrackIdentity query, CancellationToken ct);
    }
}
