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
        bool busy;
        bool pollQueued;
        int missingPolls;
        string lastIdle;
        long coverGeneration = -1, loadingCover = -1;
        DateTime nextCoverAttempt;
        bool commandPending;
        bool disposed;

        public string Key { get; private set; }
        public string Artist { get; private set; }
        public string Title { get; private set; }
        public string Album { get; private set; }
        public double Length { get; private set; }
        public bool IsPlaying { get; private set; }
        public bool HasSession { get { return session != null; } }
        public bool CanToggle { get; private set; }
        public bool CanSeek { get; private set; }
        public bool CanSkipPrevious { get; private set; }
        public bool CanSkipNext { get; private set; }
        public long SessionGeneration { get { return sessionGeneration; } }
        public PlaybackClock Clock { get { return clock; } }
        public long DiscontinuityGeneration { get { return clock.DiscontinuityGeneration; } }

        public event Action ClockUpdated;
        public event Action<string> StatusChanged;
        public event Action<string, string, string, double> TrackChanged;
        public event Action<double> DurationResolved;
        public event Action<BitmapImage> CoverLoaded;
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
            CanToggle = CanSeek = CanSkipPrevious = CanSkipNext = false;
            Length = 0;
            Key = Artist = Title = Album = "";
            IsPlaying = false;
            clock.ResetForTrack("", 0, sessionGeneration);
        }

        public async void Poll()
        {
            if (disposed) return;
            if (busy) { pollQueued = true; return; }
            busy = true;
            long requested = sessionGeneration;
            try
            {
                if (manager == null)
                    manager = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
                if (disposed || requested != sessionGeneration) return;

                session = manager.GetSessions()
                    .Where(s => s.SourceAppUserModelId.IndexOf("spotify", StringComparison.OrdinalIgnoreCase) >= 0)
                    .OrderByDescending(s => s.GetPlaybackInfo().PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing)
                    .FirstOrDefault();

                if (session == null)
                {
                    if (Key.Length > 0 && ++missingPolls < 2) return;
                    if (Key.Length > 0 || watched != null)
                        Reset();
                    NotifyIdle("Spotify masaüstünden bir şarkı başlat.");
                    return;
                }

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
                missingPolls = 0;
                lastIdle = null;
                var trackHandler = TrackChanged;
                if (isNewTrack && trackHandler != null) trackHandler(Artist, Title, Album, Length);

                if (media.Thumbnail != null && coverGeneration != activeGen && loadingCover != activeGen &&
                    DateTime.UtcNow >= nextCoverAttempt)
                    LoadCover(media.Thumbnail, activeGen);
            }
            catch (Exception)
            {
                if (disposed || requested != sessionGeneration) return;
                if (Key.Length > 0 && ++missingPolls < 3) return;
                if (Key.Length > 0 || watched != null) Reset();
                manager = null;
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

        async void LoadCover(Windows.Storage.Streams.IRandomAccessStreamReference thumbnail, long activeGen)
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
                        if (coverHandler != null) coverHandler(bmp);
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
            }
            watched = next;
            lastSample = double.NaN;
            if (watched != null)
            {
                watched.TimelinePropertiesChanged += TimelineChanged;
                watched.PlaybackInfoChanged += PlaybackChanged;
                watched.MediaPropertiesChanged += MetadataChanged;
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

        void ScheduleClock(GlobalSystemMediaTransportControlsSession s, long capturedGen)
        {
            if (dispatcher.HasShutdownStarted) return;
            dispatcher.BeginInvoke(new Action(delegate
            {
                if (!disposed && s == watched && capturedGen == sessionGeneration)
                {
                    try
                    {
                        ReadClock(s.GetTimelineProperties(), s.GetPlaybackInfo(), false, capturedGen);
                        var handler = ClockUpdated;
                        if (handler != null) handler();
                    }
                    catch (COMException) { }
                }
            }));
        }

        void ReadClock(GlobalSystemMediaTransportControlsSessionTimelineProperties tl,
            GlobalSystemMediaTransportControlsSessionPlaybackInfo info, bool newTrack, long generation)
        {
            bool running = info.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            double speed = info.PlaybackRate.GetValueOrDefault(1);
            double sample = tl.Position.TotalSeconds;
            double endLen = tl.EndTime.TotalSeconds;

            // SMTC can publish the new title before replacing the previous timeline.
            bool stale = IsPreviousTimeline(newTrack || waitingForTimeline, tl.LastUpdatedTime,
                sample, endLen, lastStamp, lastSample, lastDuration);
            if (newTrack) clock.ResetForTrack(Key, stale ? 0 : endLen, generation);
            if (stale)
            {
                endLen = 0;
                if (newTrack || running != IsPlaying)
                {
                    var now = DateTimeOffset.UtcNow;
                    clock.SyncExternal(generation, newTrack ? 0 : clock.GetPosition(), now, now, running, speed, 0);
                }
            }

            double previousLength = Length;
            if (!stale && (waitingForTimeline || newTrack || sample != lastSample || tl.LastUpdatedTime != lastStamp || running != IsPlaying || endLen != Length))
            {
                clock.SyncExternal(generation, sample, tl.LastUpdatedTime, DateTimeOffset.UtcNow, running, speed, endLen);
                lastStamp = tl.LastUpdatedTime;
                lastSample = sample;
                lastDuration = endLen;
            }
            waitingForTimeline = stale;

            IsPlaying = running;
            Length = endLen;

            var caps = info.Controls;
            CanSeek = caps.IsPlaybackPositionEnabled;
            CanToggle = running ? caps.IsPauseEnabled : caps.IsPlayEnabled;
            CanSkipPrevious = caps.IsPreviousEnabled;
            CanSkipNext = caps.IsNextEnabled;
            if (!newTrack && previousLength <= 1 && Length > 5 && DurationResolved != null)
                DurationResolved(Length);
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
