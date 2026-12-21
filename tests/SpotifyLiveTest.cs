using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;
using Ahenk.App;
using Ahenk.Domain;
using Ahenk.Services.Media;
using Windows.Media.Control;

namespace Ahenk.Tests
{
    // Explicit opt-in only. Do not print track metadata or lyric text.
    internal static class SpotifyLiveTest
    {
        static T Read<T>(object source, string field)
        {
            return (T)source.GetType().GetField(field, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(source);
        }

        public static int Run(bool currentOnly)
        {
            var loop = new DispatcherFrame();
            var dispatcher = Dispatcher.CurrentDispatcher;
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(dispatcher));
            int result = 2;
            dispatcher.BeginInvoke(new Action(async delegate {
                try { using (var app = new StudioCoordinator()) result = await Measure(app, currentOnly); }
                catch (Exception e) { Console.WriteLine("Live error: " + e.GetType().Name + " " + e.TargetSite.Name); }
                finally { loop.Continue = false; }
            }));
            Dispatcher.PushFrame(loop);
            return result;
        }

        static async Task<int> Measure(StudioCoordinator app, bool currentOnly)
        {
            if (!app.MainWindow.OnlineChecked) { Console.WriteLine("Online disabled"); return 2; }
            var service = Read<SpotifySessionService>(app, "spotify");
            var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(700) };
            timer.Tick += delegate { service.Poll(); };
            var clock = Stopwatch.StartNew();
            long detected = -1;
            int events = 0;
            service.TrackChanged += delegate { detected = clock.ElapsedMilliseconds; events++; };
            bool restorePaused = false;
            int synced = 0;
            try
            {
                timer.Start();
                service.Poll();
                for (int i = 0; i < 60 && events == 0; i++) await Task.Delay(100);
                if (events == 0) { Console.WriteLine("No session"); return 2; }
                restorePaused = !service.IsPlaying;
                if (restorePaused && !currentOnly) await service.SendPlaybackAsync("play");
                for (int i = 0; i < 40 && !service.IsPlaying; i++) await Task.Delay(100);
                if (!service.IsPlaying) { Console.WriteLine("Playback unavailable"); return 2; }
                for (int n = 0; n < (currentOnly ? 1 : 3); n++)
                {
                    long command = clock.ElapsedMilliseconds;
                    if (n > 0)
                    {
                        int old = events;
                        await service.SendPlaybackAsync("next");
                        for (int i = 0; i < 60 && events == old; i++) await Task.Delay(100);
                        if (events == old) { Console.WriteLine("No transition"); return 2; }
                    }
                    int generation = events;
                    long ready = -1;
                    var errors = new List<double>();
                    var indices = new HashSet<int>();
                    var words = new HashSet<Word>();
                    for (int i = 0; i < (currentOnly ? 900 : 220) && generation == events; i++)
                    {
                        var lines = Read<List<Line>>(app, "activeRenderLines");
                        if (lines.Count > 0 && ready < 0) ready = clock.ElapsedMilliseconds - detected;
                        var session = Read<GlobalSystemMediaTransportControlsSession>(service, "session");
                        if (session == null) break;
                        var tl = session.GetTimelineProperties();
                        double age = (DateTimeOffset.UtcNow - tl.LastUpdatedTime).TotalSeconds;
                        double pos = service.CurrentPosition();
                        if (service.IsPlaying && age >= 0 && age < 120 && i > 3 && service.Length > 0)
                            errors.Add(Math.Abs(pos - tl.Position.TotalSeconds - age * session.GetPlaybackInfo().PlaybackRate.GetValueOrDefault(1)) * 1000);
                        double lyricTime = pos + (Read<LightSettings>(app,"lighting").GlobalLyricOffsetMs + Read<int>(app,"trackOffsetMs")) / 1000.0;
                        int index = lines.FindLastIndex(l => l.At <= lyricTime);
                        if (index >= 0 && !lines[index].IsSilenceMarker)
                        {
                            indices.Add(index);
                            int active = Ahenk.UI.Controls.KaraokeRenderer.ActiveIndex(lines[index], lyricTime);
                            if (active >= 0) words.Add(lines[index].Words[active]);
                        }
                        if (ready >= 0 && i >= 90 && indices.Count >= 2) break;
                        await Task.Delay(100);
                    }
                    errors.Sort();
                    var doc = Read<LyricDocument>(app, "currentLyrics");
                    var first = doc.Lines.Find(l => !l.IsSilenceMarker && !string.IsNullOrWhiteSpace(l.Text));
                    Console.WriteLine("First lyric at {0:F2}s; candidates={1}; step={2}", first == null ? -1 : first.At,
                        Read<int>(app, "lastCandidatesChecked"), Read<string>(app, "lastLookupStep"));
                    Console.WriteLine("Track {0} events={1} detectMs={2} readyMs={3} type={4} confidence={5} cache={6} http={7} samples={8} p95Ms={9:F0} activeLines={10} duration={11:F0} pos={12:F1}",
                        n+1, events, n == 0 ? 0 : detected-command, ready, doc.TimingKind,
                        Read<bool>(app,"lastCacheHit") && doc.MatchConfidence == LyricMatchConfidence.Rejected
                            ? "UnknownCached" : doc.MatchConfidence.ToString(),
                        Read<bool>(app,"lastCacheHit"), Read<int>(app,"lastHttpStatusCode"), errors.Count,
                        errors.Count == 0 ? -1 : errors[(errors.Count-1)*95/100], indices.Count, service.Length, service.CurrentPosition());
                    Console.WriteLine("Render timing={0} sampledWords={1}", Read<LyricTimingKind>(app,"activeTimingKind"), words.Count);
                    if (events != generation) return 2;
                    if (doc.HasSyncedLines) synced++;
                }
                return synced == (currentOnly ? 1 : 3) ? 0 : 1;
            }
            finally
            {
                timer.Stop();
                if (!currentOnly && restorePaused && service.IsPlaying)
                {
                    var frame = new DispatcherFrame();
                    var pause = service.SendPlaybackAsync("pause");
                    pause.GetAwaiter().OnCompleted(delegate { frame.Continue = false; });
                    Dispatcher.PushFrame(frame);
                }
            }
        }
    }
}
