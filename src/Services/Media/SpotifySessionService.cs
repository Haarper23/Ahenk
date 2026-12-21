using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Windows.Media.Control;

namespace Ahenk.Services.Media
{
    internal enum SpotifySessionState
    {
        Disconnected,
        Discovering,
        Connected,
        Playing,
        Paused,
        Recovering
    }

    internal sealed class SessionCandidateInfo
    {
        public string SourceAppId { get; set; }
        public bool IsPlaying { get; set; }
        public bool HasTitle { get; set; }
        public bool IsLikelyNonMusic { get; set; }
    }

    internal sealed class SpotifySessionService : IDisposable
    {
        readonly Dispatcher dispatcher;
        readonly PlaybackClock clock = new PlaybackClock();
        GlobalSystemMediaTransportControlsSessionManager manager;
        GlobalSystemMediaTransportControlsSession session;
        GlobalSystemMediaTransportControlsSession watched;
        DateTimeOffset lastStamp;
        double lastSample = double.NaN;
        double lastDuration;
        bool waitingForTimeline;

        internal static bool IsPreviousTimeline(bool transition, DateTimeOffset stamp, double sample, double duration,
            DateTimeOffset priorStamp, double priorSample, double priorDuration)
        {
            return transition && !double.IsNaN(priorSample) && stamp == priorStamp &&
                sample == priorSample && duration == priorDuration;
        }
        long sessionGeneration;
        long durationResolvedGeneration = -1;
        bool busy;
        bool pollQueued;
        int missingPolls;
        string lastIdle;
        long coverGeneration = -1, loadingCover = -1;
        DateTime nextCoverAttempt;
        DateTime nextRecoveryPollUtc = DateTime.MinValue;
        int recoveryAttempts;
        bool commandPending;
        bool disposed;

        public string Key { get; private set; }
        public string Artist { get; private set; }
        public string Title { get; private set; }
        public string Album { get; private set; }
        public double Length { get; private set; }
        public bool IsPlaying { get; private set; }
        public bool HasSession { get { return session != null; } }
        public SpotifySessionState SessionState { get; private set; }
        public string ActiveSessionSourceId { get; private set; }
        public string PreferredSessionSourceId { get; set; }
        public string LastVerifiedSessionSourceId { get; private set; }
        public int SubscriptionCount { get; private set; }
        public bool CanToggle { get; private set; }
        public bool CanSeek { get; private set; }
        public bool CanSkipPrevious { get; private set; }
        public bool CanSkipNext { get; private set; }
        public long SessionGeneration { get { return sessionGeneration; } }
        public PlaybackClock Clock { get { return clock; } }
        public long DiscontinuityGeneration { get { return clock.DiscontinuityGeneration; } }

        internal static bool IsSpotifySourceAppId(string aumid)
        {
            return !string.IsNullOrWhiteSpace(aumid) && aumid.IndexOf("spotify", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        // Priority: 1. user preferred Spotify session, 2. active Playing Spotify session,
        // 3. previously verified Paused Spotify session, 4. any Spotify session with title / fallback.
        // Never silently chooses non-Spotify browser/YouTube sessions.
        internal static int SelectBestSessionIndex(
            System.Collections.Generic.IList<SessionCandidateInfo> candidates,
            string preferredSourceId,
            string lastVerifiedSourceId)
        {
            if (candidates == null || candidates.Count == 0) return -1;
            int bestIdx = -1;
            int bestRank = -1;
            for (int i = 0; i < candidates.Count; i++)
            {
                var c = candidates[i];
                if (c == null || !IsSpotifySourceAppId(c.SourceAppId) || c.IsLikelyNonMusic) continue;

                int rank = 10;
                if (!string.IsNullOrEmpty(preferredSourceId) && string.Equals(c.SourceAppId, preferredSourceId, StringComparison.OrdinalIgnoreCase))
                    rank += 1000;
                if (c.IsPlaying)
                    rank += 200;
                if (!string.IsNullOrEmpty(lastVerifiedSourceId) && string.Equals(c.SourceAppId, lastVerifiedSourceId, StringComparison.OrdinalIgnoreCase))
                    rank += 80;
                if (c.HasTitle)
                    rank += 20;

                if (rank > bestRank)
                {
                    bestRank = rank;
                    bestIdx = i;
                }
            }
            return bestIdx;
        }

        public event Action ClockUpdated;
        public event Action<string> StatusChanged;
        public event Action<string, string, string, double> TrackChanged;
        public event Action<double> DurationResolved;
        public event Action<BitmapImage, long, string> CoverLoaded;
        public event Action<string> BecameIdle;

        long lastProcCheckTick;
        bool lastProcRunning;

        public bool IsSpotifyProcessRunning()
        {
            long now = Environment.TickCount;
            if (lastProcCheckTick != 0 && unchecked((uint)(now - lastProcCheckTick)) < 2000)
                return lastProcRunning;

            lastProcCheckTick = now;
            try
            {
                var procs = Process.GetProcessesByName("Spotify");
                lastProcRunning = procs != null && procs.Length > 0;
                if (procs != null)
                {
                    for (int i = 0; i < procs.Length; i++) procs[i].Dispose();
                }
            }
            catch (Exception) { lastProcRunning = session != null; }
            return lastProcRunning;
        }

        internal static void NormalizeSpotifyMetadata(string rawArtist, string rawTitle, string rawAlbum, out string artist, out string title, out string album)
        {
            artist = (rawArtist ?? "").Trim();
            title = (rawTitle ?? "").Trim();
            album = (rawAlbum ?? "").Trim();

            // Some Windows SMTC Spotify sessions pack "Artist — Album" inside Artist when AlbumTitle is empty
            if (string.IsNullOrEmpty(album) && !string.IsNullOrEmpty(artist))
            {
                int sepIdx = artist.IndexOf(" — ", StringComparison.Ordinal);
                int sepLen = 3;
                if (sepIdx < 0)
                {
                    sepIdx = artist.IndexOf(" - ", StringComparison.Ordinal);
                    sepLen = 3;
                }
                if (sepIdx > 0 && sepIdx + sepLen < artist.Length)
                {
                    string possibleArtist = artist.Substring(0, sepIdx).Trim();
                    string possibleAlbum = artist.Substring(sepIdx + sepLen).Trim();
                    if (!string.IsNullOrEmpty(possibleArtist) && !string.IsNullOrEmpty(possibleAlbum))
                    {
                        artist = possibleArtist;
                        album = possibleAlbum;
                    }
                }
            }
            else if (!string.IsNullOrEmpty(album) && !string.IsNullOrEmpty(artist))
            {
                string prefixEm = artist + " — ";
                string prefixHy = artist + " - ";
                if (album.StartsWith(prefixEm, StringComparison.OrdinalIgnoreCase))
                    album = album.Substring(prefixEm.Length).Trim();
                else if (album.StartsWith(prefixHy, StringComparison.OrdinalIgnoreCase))
                    album = album.Substring(prefixHy.Length).Trim();
            }
        }
        public SpotifySessionService(Dispatcher uiDispatcher)
        {
            dispatcher = uiDispatcher;
            Key = Artist = Title = Album = "";
        }

        public double CurrentPosition()
        {
            return clock.GetPosition();
        }

        public void Reset()
        {
            sessionGeneration++;
            pollQueued = false;
            missingPolls = 0;
            lastIdle = null;
            nextCoverAttempt = DateTime.MinValue;
            Watch(null);
            session = null;
            ActiveSessionSourceId = "";
            SessionState = SpotifySessionState.Disconnected;
            CanToggle = CanSeek = CanSkipPrevious = CanSkipNext = false;
            Length = 0;
            Key = Artist = Title = Album = "";
            IsPlaying = false;
            clock.ResetForTrack("", 0, sessionGeneration);
        }

        public async void Poll()
        {
            if (disposed) return;
            if (DateTime.UtcNow < nextRecoveryPollUtc) return;
            if (busy) { pollQueued = true; return; }
            busy = true;
            long requested = sessionGeneration;
            try
            {
                if (SessionState == SpotifySessionState.Disconnected)
                    SessionState = SpotifySessionState.Discovering;

                if (manager == null)
                    manager = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
                if (disposed || requested != sessionGeneration) return;

                var rawSessions = manager.GetSessions();
                var candidateInfos = new System.Collections.Generic.List<SessionCandidateInfo>();
                var candidateSessions = new System.Collections.Generic.List<GlobalSystemMediaTransportControlsSession>();
                if (rawSessions != null)
                {
                    foreach (var s in rawSessions)
                    {
                        if (s == null) continue;
                        var info = new SessionCandidateInfo
                        {
                            SourceAppId = s.SourceAppUserModelId ?? "",
                            IsPlaying = false,
                            HasTitle = false
                        };
                        try
                        {
                            var pb = s.GetPlaybackInfo();
                            info.IsPlaying = pb != null && pb.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
                        }
                        catch (Exception) { }
                        candidateInfos.Add(info);
                        candidateSessions.Add(s);
                    }
                }

                int chosenIdx = SelectBestSessionIndex(candidateInfos, PreferredSessionSourceId, LastVerifiedSessionSourceId);
                session = chosenIdx >= 0 ? candidateSessions[chosenIdx] : null;

                if (session == null)
                {
                    if (Key.Length > 0 && ++missingPolls < 2)
                    {
                        SessionState = SpotifySessionState.Recovering;
                        return;
                    }
                    if (Key.Length > 0 || watched != null)
                        Reset();
                    SessionState = SpotifySessionState.Disconnected;
                    recoveryAttempts = Math.Min(6, recoveryAttempts + 1);
                    if (recoveryAttempts > 2)
                        nextRecoveryPollUtc = DateTime.UtcNow.AddMilliseconds(Math.Min(4000, 350 * recoveryAttempts));
                    NotifyIdle("Spotify masaüstünden bir şarkı başlat.");
                    return;
                }

                recoveryAttempts = 0;
                nextRecoveryPollUtc = DateTime.MinValue;
                ActiveSessionSourceId = session.SourceAppUserModelId ?? "";
                LastVerifiedSessionSourceId = ActiveSessionSourceId;
                SessionState = SpotifySessionState.Connected;

                var media = await session.TryGetMediaPropertiesAsync();
                if (disposed || requested != sessionGeneration) return;

                string normArtist, normTitle, normAlbum;
                NormalizeSpotifyMetadata(media.Artist, media.Title, media.AlbumTitle, out normArtist, out normTitle, out normAlbum);

                string next = normArtist + "\n" + normTitle + "\n" + normAlbum;
                if (string.IsNullOrWhiteSpace(normTitle))
                {
                    if (Key.Length > 0 && ++missingPolls < 2) return;
                    if (Key.Length > 0 || watched != null) Reset();
                    else session = null;
                    NotifyIdle("Spotify parça bilgisini bekliyor.");
                    return;
                }

                bool isNewTrack = next != Key;
                Watch(session);
                // Read the two volatile WinRT properties before publishing a new key.
                // A disappearing session must not leave a key with no TrackChanged event.
                var timeline = session.GetTimelineProperties();
                var playback = session.GetPlaybackInfo();
                if (isNewTrack)
                    sessionGeneration++;

                long activeGen = sessionGeneration;
                if (isNewTrack)
                {
                    nextCoverAttempt = DateTime.MinValue;
                    Key = next;
                    Artist = normArtist;
                    Title = normTitle;
                    Album = normAlbum;
                }
                ReadClock(timeline, playback, isNewTrack, activeGen);
                SessionState = IsPlaying ? SpotifySessionState.Playing : SpotifySessionState.Paused;
                missingPolls = 0;
                lastIdle = null;
                var trackHandler = TrackChanged;
                if (isNewTrack && trackHandler != null) trackHandler(Artist, Title, Album, Length);

                if (media.Thumbnail != null && coverGeneration != activeGen && loadingCover != activeGen &&
                    DateTime.UtcNow >= nextCoverAttempt)
                    LoadCover(media.Thumbnail, activeGen, next);
            }
            catch (Exception)
            {
                if (disposed || requested != sessionGeneration) return;
                SessionState = SpotifySessionState.Recovering;
                if (Key.Length > 0 && ++missingPolls < 3) return;
                if (Key.Length > 0 || watched != null) Reset();
                manager = null;
                recoveryAttempts = Math.Min(6, recoveryAttempts + 1);
                nextRecoveryPollUtc = DateTime.UtcNow.AddMilliseconds(Math.Min(4000, 400 * recoveryAttempts));
                NotifyIdle("Spotify medya bilgisi alınamadı. Yeniden bağlanılıyor…");
            }
            finally
            {
                busy = false;
                if (pollQueued && !disposed && !dispatcher.HasShutdownStarted)
                {
                    pollQueued = false;
                    Poll();
                }
            }
        }

        async void LoadCover(Windows.Storage.Streams.IRandomAccessStreamReference thumbnail, long activeGen, string trackKey)
        {
            loadingCover = activeGen;
            try
            {
                    using (var stream = await thumbnail.OpenReadAsync())
                    using (var data = stream.AsStreamForRead())
                    {
                        if (disposed || activeGen != sessionGeneration) return;
                        var bmp = await Task.Run(delegate {
                            var image = new BitmapImage();
                            image.BeginInit();
                            image.StreamSource = data;
                            image.DecodePixelWidth = 1080;
                            image.CacheOption = BitmapCacheOption.OnLoad;
                            image.EndInit();
                            image.Freeze();
                            return image;
                        });
                        if (disposed || activeGen != sessionGeneration) return;
                        coverGeneration = activeGen;
                        var coverHandler = CoverLoaded;
                        if (coverHandler != null) coverHandler(bmp, activeGen, trackKey);
                    }
            }
            catch (Exception)
            {
                if (activeGen == sessionGeneration) nextCoverAttempt = DateTime.UtcNow.AddSeconds(4);
            }
            finally
            {
                if (loadingCover == activeGen) loadingCover = -1;
            }
        }

        public async Task SendPlaybackAsync(string action)
        {
            var target = session;
            if (commandPending || target == null) return;
            long generation = sessionGeneration;
            commandPending = true;
            try
            {
                bool ok;
                if (action == "previous") ok = await target.TrySkipPreviousAsync();
                else if (action == "next") ok = await target.TrySkipNextAsync();
                else if (action == "pause") ok = await target.TryPauseAsync();
                else ok = await target.TryPlayAsync();

                if (ok && (action == "next" || action == "previous"))
                    CheckForSkippedTrack(generation);
                if (!ok && target == session)
                    NotifyStatus("Spotify bu komutu kabul etmedi.");
            }
            catch (Exception)
            {
                if (target == session)
                    NotifyStatus("Spotify bağlantısı kesildi.");
            }
            finally
            {
                commandPending = false;
                if (!disposed && generation == sessionGeneration) Poll();
            }
        }

        // Spotify can acknowledge Skip before SMTC publishes the new title.
        async void CheckForSkippedTrack(long generation)
        {
            foreach (int delay in new[] { 75, 125, 200 })
            {
                await Task.Delay(delay);
                if (disposed || generation != sessionGeneration) return;
                Poll();
            }
        }

        public Task SeekByAsync(double seconds)
        {
            return SeekToAsync(clock.GetPosition() + seconds);
        }

        public async Task SeekToAsync(double seconds)
        {
            var target = session;
            if (target == null || !CanSeek || commandPending || Length <= 0 || disposed ||
                double.IsNaN(seconds) || double.IsInfinity(seconds)) return;

            double at = Math.Max(0, Math.Min(Length, seconds));
            long generation = sessionGeneration;
            commandPending = true;
            try
            {
                bool accepted = await target.TryChangePlaybackPositionAsync(TimeSpan.FromSeconds(at).Ticks);
                if (disposed || target != session || generation != sessionGeneration) return;
                if (!accepted)
                    NotifyStatus("Spotify konumu değiştiremedi.");
                else
                {
                    clock.SeekTo(at);
                    var cu = ClockUpdated;
                    if (cu != null) cu();
                }
            }
            catch (Exception)
            {
                if (session == target)
                    NotifyStatus("Spotify bağlantısı kesildi.");
            }
            finally
            {
                commandPending = false;
                if (!disposed && generation == sessionGeneration) Poll();
            }
        }

        void Watch(GlobalSystemMediaTransportControlsSession next)
        {
            if (watched == next) return;
            if (watched != null)
            {
                watched.TimelinePropertiesChanged -= TimelineChanged;
                watched.PlaybackInfoChanged -= PlaybackChanged;
                watched.MediaPropertiesChanged -= MetadataChanged;
                SubscriptionCount = Math.Max(0, SubscriptionCount - 1);
            }
            watched = next;
            lastSample = double.NaN;
            if (watched != null)
            {
                watched.TimelinePropertiesChanged += TimelineChanged;
                watched.PlaybackInfoChanged += PlaybackChanged;
                watched.MediaPropertiesChanged += MetadataChanged;
                SubscriptionCount++;
            }
        }

        void MetadataChanged(GlobalSystemMediaTransportControlsSession s, MediaPropertiesChangedEventArgs e)
        {
            if (!dispatcher.HasShutdownStarted)
                dispatcher.BeginInvoke(new Action(delegate { if (!disposed && watched == s) Poll(); }));
        }

        void TimelineChanged(GlobalSystemMediaTransportControlsSession s, TimelinePropertiesChangedEventArgs e)
        {
            ScheduleClock(s, sessionGeneration);
        }

        void PlaybackChanged(GlobalSystemMediaTransportControlsSession s, PlaybackInfoChangedEventArgs e)
        {
            ScheduleClock(s, sessionGeneration);
        }

        internal struct PlaybackClockSample
        {
            public bool HasTimeline;
            public bool HasPlaybackInfo;
            public bool HasControls;
            public bool IsPlaying;
            public double PlaybackRate;
            public double PositionSeconds;
            public double EndTimeSeconds;
            public DateTimeOffset LastUpdatedTime;
            public bool CanSeek;
            public bool CanPlay;
            public bool CanPause;
            public bool CanSkipPrevious;
            public bool CanSkipNext;
        }

        internal static PlaybackClockSample CaptureSampleSafe(
            GlobalSystemMediaTransportControlsSessionTimelineProperties tl,
            GlobalSystemMediaTransportControlsSessionPlaybackInfo info)
        {
            var s = new PlaybackClockSample();
            if (info != null)
            {
                s.HasPlaybackInfo = true;
                s.IsPlaying = info.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
                double rate = info.PlaybackRate.GetValueOrDefault(1.0);
                s.PlaybackRate = (double.IsNaN(rate) || double.IsInfinity(rate) || rate <= 0.05 || rate > 4.0) ? 1.0 : rate;
                var caps = info.Controls;
                if (caps != null)
                {
                    s.HasControls = true;
                    s.CanSeek = caps.IsPlaybackPositionEnabled;
                    s.CanPlay = caps.IsPlayEnabled;
                    s.CanPause = caps.IsPauseEnabled;
                    s.CanSkipPrevious = caps.IsPreviousEnabled;
                    s.CanSkipNext = caps.IsNextEnabled;
                }
            }
            else
            {
                s.PlaybackRate = 1.0;
            }
            if (tl != null)
            {
                s.HasTimeline = true;
                double pos = tl.Position.TotalSeconds;
                double end = tl.EndTime.TotalSeconds;
                s.PositionSeconds = (double.IsNaN(pos) || double.IsInfinity(pos) || pos < 0) ? 0.0 : pos;
                s.EndTimeSeconds = (double.IsNaN(end) || double.IsInfinity(end) || end < 0) ? 0.0 : end;
                s.LastUpdatedTime = tl.LastUpdatedTime;
            }
            return s;
        }

        void ScheduleClock(GlobalSystemMediaTransportControlsSession s, long capturedGen)
        {
            if (disposed || s == null || dispatcher.HasShutdownStarted) return;
            dispatcher.BeginInvoke(new Action(delegate
            {
                if (disposed || s != watched || capturedGen != sessionGeneration) return;
                try
                {
                    GlobalSystemMediaTransportControlsSessionTimelineProperties tl = null;
                    GlobalSystemMediaTransportControlsSessionPlaybackInfo info = null;
                    try { tl = s.GetTimelineProperties(); }
                    catch (COMException) { }
                    catch (ObjectDisposedException) { return; }
                    catch (InvalidOperationException) { return; }

                    try { info = s.GetPlaybackInfo(); }
                    catch (COMException) { }
                    catch (ObjectDisposedException) { return; }
                    catch (InvalidOperationException) { return; }

                    if (ApplyClockSample(CaptureSampleSafe(tl, info), false, capturedGen))
                    {
                        var handler = ClockUpdated;
                        if (handler != null) handler();
                    }
                }
                catch (COMException) { }
                catch (ObjectDisposedException) { }
                catch (InvalidOperationException) { }
            }));
        }

        void ReadClock(GlobalSystemMediaTransportControlsSessionTimelineProperties tl,
            GlobalSystemMediaTransportControlsSessionPlaybackInfo info, bool newTrack, long generation)
        {
            ApplyClockSample(CaptureSampleSafe(tl, info), newTrack, generation);
        }

        internal bool ApplyClockSample(PlaybackClockSample sample, bool newTrack, long generation)
        {
            if (disposed || generation != sessionGeneration) return false;

            // Both WinRT properties transiently null during paused track switch: never crash, never leak old track time or Length.
            if (!sample.HasTimeline && !sample.HasPlaybackInfo)
            {
                if (newTrack)
                {
                    Length = 0;
                    durationResolvedGeneration = -1;
                    clock.ResetForTrack(Key, 0, generation);
                    clock.InitializeSynthetic(generation, 0, false, 1.0, 0);
                    waitingForTimeline = true;
                    IsPlaying = false;
                }
                return false;
            }

            bool running = sample.HasPlaybackInfo ? sample.IsPlaying : (newTrack ? false : IsPlaying);
            double speed = sample.HasPlaybackInfo
                ? ((double.IsNaN(sample.PlaybackRate) || double.IsInfinity(sample.PlaybackRate) || sample.PlaybackRate <= 0.05 || sample.PlaybackRate > 4.0) ? 1.0 : sample.PlaybackRate)
                : (clock.Rate > 0.05 && clock.Rate <= 4.0 ? clock.Rate : 1.0);

            if (!sample.HasTimeline)
            {
                if (newTrack)
                {
                    Length = 0;
                    durationResolvedGeneration = -1;
                    clock.ResetForTrack(Key, 0, generation);
                    clock.InitializeSynthetic(generation, 0, running, speed, 0);
                }
                else if (running != IsPlaying || Math.Abs(clock.Rate - speed) > 1e-9)
                {
                    clock.InitializeSynthetic(generation, clock.GetPosition(), running, speed, Length);
                }
                waitingForTimeline = true;
                IsPlaying = running;
                return true;
            }

            double samplePos = (double.IsNaN(sample.PositionSeconds) || double.IsInfinity(sample.PositionSeconds) || sample.PositionSeconds < 0) ? 0.0 : sample.PositionSeconds;
            double endLen = (double.IsNaN(sample.EndTimeSeconds) || double.IsInfinity(sample.EndTimeSeconds) || sample.EndTimeSeconds < 0) ? 0.0 : sample.EndTimeSeconds;

            // SMTC can publish the new title before replacing the previous timeline.
            bool stale = IsPreviousTimeline(newTrack || waitingForTimeline, sample.LastUpdatedTime,
                samplePos, endLen, lastStamp, lastSample, lastDuration);
            if (newTrack) clock.ResetForTrack(Key, stale ? 0 : endLen, generation);
            if (stale)
            {
                endLen = 0;
                if (newTrack || running != IsPlaying)
                {
                    clock.InitializeSynthetic(generation, newTrack ? 0 : clock.GetPosition(), running, speed, 0);
                }
            }

            double previousLength = Length;
            if (!stale && (waitingForTimeline || newTrack || samplePos != lastSample || sample.LastUpdatedTime != lastStamp || running != IsPlaying || endLen != Length || Math.Abs(clock.Rate - speed) > 1e-9))
            {
                if (clock.SyncExternal(generation, samplePos, sample.LastUpdatedTime, DateTimeOffset.UtcNow, running, speed, endLen))
                {
                    lastStamp = sample.LastUpdatedTime;
                    lastSample = samplePos;
                    lastDuration = endLen;
                }
            }
            waitingForTimeline = stale;

            IsPlaying = running;
            Length = endLen;

            if (sample.HasControls)
            {
                CanSeek = sample.CanSeek;
                CanToggle = running ? sample.CanPause : sample.CanPlay;
                CanSkipPrevious = sample.CanSkipPrevious;
                CanSkipNext = sample.CanSkipNext;
            }
            if (!newTrack && previousLength <= 1 && Length > 5 && durationResolvedGeneration != generation && DurationResolved != null)
            {
                durationResolvedGeneration = generation;
                DurationResolved(Length);
            }
            return true;
        }

        void NotifyStatus(string message)
        {
            var handler = StatusChanged;
            if (handler != null) handler(message);
        }

        void NotifyIdle(string message)
        {
            if (lastIdle == message) return;
            lastIdle = message;
            var handler = BecameIdle;
            if (handler != null) handler(message);
        }

        public void Dispose()
        {
            disposed = true;
            Watch(null);
        }
    }
}
