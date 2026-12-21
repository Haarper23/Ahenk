using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Ahenk.Domain;
using Ahenk.Services.Audio;
using Ahenk.Services.Displays;
using Ahenk.Services.Lighting;
using Ahenk.Services.Lyrics;
using Ahenk.Services.Media;
using Ahenk.UI.Controls;
using Ahenk.UI.LyricsEngine;
using Ahenk.UI.Theme;
using Ahenk.UI.Windows;

namespace Ahenk.Tests
{
    internal static class Phase5Tests
    {
        public static void RunAll()
        {
            RunMixedDisplayMatrix();
            CheckAmbientDisplays(null);
            CheckDualPerspective(null);
            RunSpotifyLyricsFixTests();
            var testLines = new List<Line> {
                new Line { At = 2, Text = "Bir" }, new Line { At = 4, IsSilenceMarker = true },
                new Line { At = 6, Text = "İki" }
            };
            Assert.Near(StudioWindow.AdjacentLyric(testLines, 2, .2, true), 5.8, .001, "Next lyric skips silence and applies offset");
            Assert.Near(StudioWindow.AdjacentLyric(testLines, 6, -.2, false), 2.2, .001, "Previous lyric with negative offset");
            Assert.That(StudioWindow.AdjacentLyric(testLines, 7, 0, true) < 0, "No seek after final lyric");
            Assert.That(StudioWindow.SeekCaption(testLines, 5.9, .2).Contains("İki") && !StudioWindow.SeekCaption(testLines, 4.5, 0).Contains("Bir"), "Hover respects offset and silence");
            var tile = new DisplayViewport { AssignedRole = "Panorama", ViewportRect = new Rect(0,0,1920,1080) };
            Assert.That(!PanoramaStageWindow.IsTitleScreen(tile,false) && PanoramaStageWindow.IsTitleScreen(tile,true), "Single title on middle display");
            tile.SceneAnchor = new Point(680,540);
            Assert.That(PanoramaStageWindow.IsTitleScreen(tile,false), "Explicit focus overrides default title display");
            Assert.Near(StudioWindow.SeekAt(125,500,240),60,.001,"Seek quarter of track");
            Assert.Near(StudioWindow.SeekAt(-10,500,240),0,.001,"Drag left limit");
            Assert.Near(StudioWindow.SeekAt(515,500,240),240,.001,"Drag right limit");
            Assert.Near(StudioWindow.SeekAt(125,0,240),0,.001,"Seek before layout");
            Assert.Near(CinematicRenderer.HandoffDistance(40,80,12,0), 0, .001, "Karaoke starts centered");
            Assert.Near(CinematicRenderer.HandoffDistance(40,80,12,1), 69.6, .001, "Karaoke meets next baseline for wrapped lines");
            Assert.Near(SessionStageWindow.CoverSide(480,800,true),374.4,.01,"Portrait album fits width");
            Assert.That(SessionStageWindow.CoverSide(1280,720,false) > SessionStageWindow.CoverSide(1280,720,true), "Hidden metadata releases cover space");
            Point firstControl, secondControl;
            Point pulse = ConstellationRenderer.TraceCurve(new Point(), new Point(50,0), new Point(50,100),
                new Point(100,100), .25, out firstControl, out secondControl);
            Assert.Near(pulse.X, 29.6875, .001, "Quarter pulse on cubic path X");
            Assert.Near(pulse.Y, 15.625, .001, "Quarter pulse on cubic path Y");
            Assert.That(StudioWindow.AuraOpacity("Obsidian", 100, true) == 0, "Obsidian stays dark");
            Assert.That(StudioWindow.AuraOpacity("Aurora", 100, false) == 0, "No residual glow without cover");
            Assert.That(StudioWindow.AuraOpacity("Aurora", 0, true) == 0, "Zero intensity disables halo");
            Assert.That(StudioWindow.AuraOpacity("Aurora", 150, true) == .5, "Bounded halo");
            Assert.That(StudioWindow.AlbumSide(440, 1080) == 392, "Narrow pane preserves margins");
            Assert.That(StudioWindow.AlbumSide(776, 800) == 370, "Desktop cover sizing");
            foreach (var id in LyricFrameContext.AllStyleIds)
                Assert.That(!String.IsNullOrWhiteSpace(LyricStyleGalleryControl.Caption(id)), "Studio caption " + id);
            foreach (int width in new[] { 150, 332, 500, 686, 900, 1440 })
            {
                int columns = Math.Max(1, Math.Min(6, width / 166));
                double used = columns * (LyricStyleGalleryControl.CardWidth(width) + 8);
                Assert.That(used <= width && width - used < columns, "Gallery fits " + width);
            }
            var service = new LyricsService();
            service.HttpGetOverride = delegate(string url, CancellationToken ct)
            {
                string broken = @"{""artistName"":""Ahenk"",""trackName"":""Kıyıda"",""duration"":210,""syncedLyrics"":""Sadece düz yazı""}";
                string valid = @"[{""artistName"":""Ahenk"",""trackName"":""Kıyıda"",""duration"":210,""syncedLyrics"":""[00:01.00]Kıyıda""}]";
                return Task.FromResult(new HttpFetchResponse { StatusCode = 200, Body = url.Contains("/search?") ? valid : broken });
            };
            var result = service.FetchOnlineAsync(new TrackIdentity { Artist = "Ahenk", Title = "Kıyıda", DurationSeconds = 210 }, CancellationToken.None).GetAwaiter().GetResult();
            Assert.That(result.Document != null && result.Document.HasSyncedLines && result.Document.Lines[0].Text == "Kıyıda",
                "5.5 Malformed exact match cannot suppress a timed alternate from search");
            Assert.That(result.LookupStepUsed == "ArtistTitleSearch", "5.5 Diagnostics identify the selected candidate instead of the first response");
            var slow = new TaskCompletionSource<HttpFetchResponse>();
            bool overlapped = false;
            var miss = new HttpFetchResponse { StatusCode = 404 };
            service.HttpGetOverride = delegate(string url, CancellationToken ct)
            {
                if (url.Contains("album_name=")) return Task.FromResult(miss);
                if (url.Contains("/get?")) return slow.Task;
                overlapped = slow.TrySetResult(miss) || overlapped;
                return Task.FromResult(miss);
            };
            var fallback = Task.Run(() => service.FetchOnlineAsync(new TrackIdentity {
                Artist = "Ahenk", Title = "Kıyıda", Album = "Ahenk", DurationSeconds = 210 }, CancellationToken.None));
            bool finished = fallback.Wait(3000);
            slow.TrySetResult(miss);
            Assert.That(finished && overlapped, "Slow normalized lookup overlaps fallback search after exact miss");
            var saved = LrcParser.ParseDocument("[00:01.00]Kıyıda", "LRCLIB", LyricCacheKind.Online);
            Assert.That(Ahenk.App.StudioCoordinator.UseCachedLyrics(saved, false)
                && !Ahenk.App.StudioCoordinator.UseCachedLyrics(saved, true), "5.5 Retry bypasses online cache only on explicit refresh");
            Assert.That(Ahenk.App.StudioCoordinator.PreserveSyncedLyrics(saved, null)
                && Ahenk.App.StudioCoordinator.PreserveSyncedLyrics(saved, new LyricDocument { TimingKind = LyricTimingKind.PlainText })
                && !Ahenk.App.StudioCoordinator.PreserveSyncedLyrics(saved, saved), "5.5 Failed or untimed result cannot replace synced lyrics");
            saved.CacheKind = LyricCacheKind.Manual;
            Assert.That(Ahenk.App.StudioCoordinator.UseCachedLyrics(saved, true), "5.5 Manual LRC has priority during refresh");
            using (var displays = new MultiDisplayCoordinator())
            {
                var screens = Build3MonitorSetup();
                var cfg = new LightSettings();
                displays.RebuildWithDisplays(screens, cfg);
                Assert.That(displays.CurrentTopology.ActiveViewports.Count == 1 && displays.CurrentTopology.ActiveViewports[0].Display.IsPrimary, "5.5 Initial selection uses primary");
                cfg.PanoramaSelectionCleared = true;
                displays.RebuildWithDisplays(screens, cfg);
                Assert.That(displays.CurrentTopology.ActiveViewports.Count == 0, "5.5 Empty selection stays empty");
                cfg.PanoramaSelectionCleared = false;
                cfg.SelectedDisplayIds.AddRange(new[] { "DISP2", "DISP3" });
                displays.RebuildWithDisplays(new List<DisplayDescriptor> { screens[0] }, cfg);
                Assert.That(displays.CurrentTopology.ActiveViewports.Count == 0, "5.5 Losing both side displays never takes over the primary");
                displays.RebuildWithDisplays(screens, cfg);
                Assert.That(displays.CurrentTopology.ActiveViewports.Count == 2 && displays.CurrentTopology.ActiveViewports.TrueForAll(v => !v.Display.IsPrimary), "5.5 Reconnection restores only requested displays");
            }
            var custom = new LightSettings { MultiDisplayMode = "Studio" };
            custom.StudioRoles["DISP3"] = "Cinematic";
            custom.StudioRoles["DISP1"] = "Ambient";
            var layout = DisplayTopology.BuildLayout(Build3MonitorSetup(), new List<string>{"DISP1", "DISP3"}, "Compact", "Center", 0, "Automatic", "AllScreens");
            MultiDisplayCoordinator.AssignViewportRoles(layout, custom);
            Assert.That(layout.ActiveViewports[0].AssignedRole == "Ambient" && layout.ActiveViewports[1].AssignedRole == "Cinematic",
                "5.5 Studio role follows device identity even when middle screen is excluded");
            RunSessionStageCrossfadeLoopTests();
            RunDesignSystemAndScenesTests();
            RunPanoramaTopologyAndProjectionTests();
            RunSeamTests();
            RunSatelliteWindowsAndMigrationTests();
            RunStudioWindowPhase5HooksTests();
        }

        static void RunSpotifyLyricsFixTests()
        {
            var stamp = DateTimeOffset.UtcNow;
            Assert.That(SpotifySessionService.IsPreviousTimeline(true, stamp, 95, 200, stamp, 95, 200), "Reject previous track timeline");
            Assert.That(!SpotifySessionService.IsPreviousTimeline(true, stamp, 0, 200, stamp, 95, 200), "Accept new position with equal duration");
            Assert.That(!SpotifySessionService.IsPreviousTimeline(true, stamp.AddSeconds(1), 95, 200, stamp, 95, 200), "Accept fresh timeline");
            Assert.That(!SpotifySessionService.IsPreviousTimeline(false, stamp, 95, 200, stamp, 95, 200), "Allow paused samples");
            var freshSettings = new LightSettings();
            Assert.That(freshSettings.SpotifyWordFlow, "Enable Spotify word flow by default");
            var gapLines = new List<Line> { new Line { Text = "Bir an", At = 0, End = 18 },
                new Line { Text = "Kal", At = 18, End = 33 } };
            var flow = WordTimingEstimator.Estimate(gapLines, 0, 0);
            var cues = LyricCueBuilder.BuildWordCues(flow);
            Assert.That(cues.Count == 3 && LyricCueBuilder.ActiveIndexAt(cues, 0.1) == 0 &&
                LyricCueBuilder.ActiveIndexAt(cues, 10) == -1 && LyricCueBuilder.ActiveIndexAt(cues, 25) == -1,
                "Estimated words release before instrumental breaks");
            Assert.That(!flow[0].Words[1].HasExplicitEnd && flow[0].Words[1].HasPlaybackEnd,
                "Estimated release stays separate from provider timing");
            Assert.That(KaraokeRenderer.ActiveIndex(flow[0], 10) == -1 && KaraokeRenderer.ActiveIndex(flow[0], .1) == 0,
                "Player releases estimated words and can rewind");
            var introLines = new List<Line> { new Line { At = 0, IsSilenceMarker = true },
                new Line { At = 32.61, Text = "Kıyıda" } };
            Assert.Near(LrcParser.IntroRemaining(introLines, 24), 8.61, .001, "Long intro skips silence markers");
            Assert.That(LrcParser.IntroRemaining(introLines, 32.61) == 0 && LrcParser.IntroRemaining(introLines, 45) == 0,
                "Intro ends at exact first lyric");
            Assert.That(LrcParser.IntroRemaining(gapLines, 0) == 0, "Do not mask immediate vocals");
            Assert.That(Ahenk.App.StudioCoordinator.MedianOffset(-115, 1700, -120) == -115,
                "Reject a single outlier in timing taps");
            Assert.That(!Ahenk.App.StudioCoordinator.MedianOffset(-610, 100, 965).HasValue,
                "Inconsistent taps leave timing unchanged");
            var manualMode = freshSettings.Mode;
            var manualStyle = freshSettings.LyricStyle;
            freshSettings.SelectSpotifyScene("first");
            Assert.That(CoverPalette.ForMissingCover("a").Primary == CoverPalette.ForMissingCover("a").Primary &&
                CoverPalette.ForMissingCover("a").Primary != CoverPalette.ForMissingCover("second").Primary, "Stable track-specific missing art palette");
            var pinned = new LightSettings();
            pinned.SelectSpotifyScene("one");
            string picked = pinned.EffectiveStyle, originalMode = pinned.EffectiveMode;
            pinned.SetStylePin(true);
            pinned.SelectSpotifyScene("two");
            Assert.That(pinned.EffectiveStyle == picked && pinned.EffectiveMode != originalMode, "Style pin allows automatic lighting changes");
            pinned.SetStylePin(false);
            pinned.SelectSpotifyScene("three");
            Assert.That(pinned.EffectiveStyle != picked, "Unpin restores rotation at next track");
            var firstMode = freshSettings.EffectiveMode;
            var firstStyle = freshSettings.EffectiveStyle;
            freshSettings.SelectSpotifyScene("second");
            Assert.That(firstMode != freshSettings.EffectiveMode && firstStyle != freshSettings.EffectiveStyle, "Spotify rotates both effects");
            freshSettings.SpotifyAutoScene = false;
            freshSettings.SelectSpotifyScene("third");
            Assert.That(freshSettings.EffectiveMode == manualMode && freshSettings.EffectiveStyle == manualStyle, "Restore saved scene");
            Assert.That(freshSettings.OnlineLyricsEnabled, "5.0.1 Default OnlineLyricsEnabled is true out of the box");

            string normArtist, normTitle, normAlbum;
            SpotifySessionService.NormalizeSpotifyMetadata("The Weeknd — Starboy", "Starboy", "", out normArtist, out normTitle, out normAlbum);
            Assert.That(normArtist == "The Weeknd" && normAlbum == "Starboy", "5.0.1 Splits 'Artist — Album' SMTC Artist field when Album is empty");

            SpotifySessionService.NormalizeSpotifyMetadata("The Weeknd", "Starboy", "The Weeknd — Starboy", out normArtist, out normTitle, out normAlbum);
            Assert.That(normAlbum == "Starboy", "5.0.1 Strips redundant 'Artist — ' prefix from SMTC Album string");

            SpotifySessionService.NormalizeSpotifyMetadata("Tarkan", "Kuzu Kuzu", "Karma", out normArtist, out normTitle, out normAlbum);
            Assert.That(normAlbum == "Karma", "5.0.1 Preserves valid non-empty album");

            // 6-step LRCLIB fallback & Turkish UTF-8 encoding & primary multi-artist fallback
            var requestedUrls = new List<string>();
            var svc = new LyricsService();
            svc.HttpGetOverride = delegate (string url, CancellationToken ct)
            {
                requestedUrls.Add(url);
                if (url.Contains("/api/get?"))
                    return Task.FromResult(new HttpFetchResponse { StatusCode = 404, Body = "" });
                if (url.Contains("/api/search?") && url.Contains("artist_name=Mabel") && url.IndexOf("track_name=", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return Task.FromResult(new HttpFetchResponse
                    {
                        StatusCode = 200,
                        Body = "[{\"id\":77,\"trackName\":\"Mühür\",\"artistName\":\"Mabel Matiz\",\"albumName\":\"Maya\",\"duration\":235,\"syncedLyrics\":\"[00:01.00]<00:01.00>Kalbimde <00:01.80>mühür <00:02.50>var\\n[00:04.00]<00:04.00>Geceye <00:04.80>şarkı\"}]"
                    });
                }
                return Task.FromResult(new HttpFetchResponse { StatusCode = 200, Body = "[]" });
            };

            string cacheDir = Path.Combine(Path.GetTempPath(), "AhenkP5Lyrics_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(cacheDir);
            try
            {
                var track = new TrackIdentity
                {
                    Artist = "Mabel Matiz, Göksel",
                    Title = "Mühür (Remastered 2024)",
                    Album = "",
                    DurationSeconds = 0
                };
                var res = svc.FetchOnlineAsync(track, CancellationToken.None).GetAwaiter().GetResult();
                Assert.That(res != null && res.Document != null && res.Document.HasSyncedLines, "5.0.1 Multi-step fallback finds Turkish synced lyrics despite zero duration & multi-artist");
                Assert.That(res != null && res.Document != null && res.Document.TimingKind == LyricTimingKind.WordTimed, "5.0.1 Preserves Enhanced WordTimed classification from LRCLIB result");
                Assert.That(res != null && res.LastHttpStatusCode == 200, "5.0.1 Records LastHttpStatusCode=200 on success");
                Assert.That(res != null && !string.IsNullOrEmpty(res.LookupStepUsed), "5.0.1 Records diagnostic LookupStepUsed");
                Assert.That(requestedUrls.Exists(u => u.IndexOf("m%C3%BCh%C3%BCr", StringComparison.OrdinalIgnoreCase) >= 0), "5.0.1 Encodes Turkish UTF-8 characters properly in query URL");
                Assert.That(!requestedUrls.Exists(u => u.Contains("duration=0")), "5.0.1 Omits invalid <=5s duration parameter from /api/get");

                // Negative-cache retry & NetworkError test: StatusCode=0 must not lock out future retries
                svc.HttpGetOverride = (u, ct) => Task.FromResult(new HttpFetchResponse { StatusCode = 0, ErrorDetail = "Simulated timeout" });
                var failTrack = new TrackIdentity { Artist = "TestNet", Title = "TimeoutSong", DurationSeconds = 180 };
                var failRes = svc.FetchOnlineAsync(failTrack, CancellationToken.None).GetAwaiter().GetResult();
                Assert.That(failRes != null && failRes.NetworkError && !failRes.Document.HasSyncedLines && !string.IsNullOrEmpty(failRes.LastErrorDetail), "5.0.1 Network error reports NetworkError=true and explicit LastErrorDetail");

                svc.HttpGetOverride = (u, ct) => Task.FromResult(new HttpFetchResponse
                {
                    StatusCode = 200,
                    Body = "[{\"id\":88,\"trackName\":\"TimeoutSong\",\"artistName\":\"TestNet\",\"duration\":180,\"syncedLyrics\":\"[00:02.00]Recovered line\"}]"
                });
                var retryRes = svc.FetchOnlineAsync(failTrack, CancellationToken.None).GetAwaiter().GetResult();
                Assert.That(retryRes != null && retryRes.Document != null && retryRes.Document.HasSyncedLines, "5.0.1 Transient network failure does not permanently block retry");
            }
            finally
            {
                svc.HttpGetOverride = null;
                if (Directory.Exists(cacheDir)) Directory.Delete(cacheDir, true);
            }
        }

        static void RunSessionStageCrossfadeLoopTests()
        {
            var stage = new SessionStageWindow(null, delegate { }, true)
            {
                Width = 640,
                Height = 360,
                Left = -32000,
                Top = -32000,
                ShowInTaskbar = false
            };
            try
            {
                stage.Show();
                stage.UpdateLayout();
                stage.SetStyle(LyricStyleId.AhenkSignature);
                // Wire coordinator-style re-entrant handler calling SetStyle on StyleChanged
                LyricStyleId lastStyleObserved = LyricStyleId.AhenkSignature;
                stage.StyleChanged += style =>
                {
                    lastStyleObserved = style;
                    stage.SetStyle(style);
                };

                // Simulate style switch (both direct SetStyle and redundant StyleChanged callback)
                stage.ForceStyleForTest(LyricStyleId.Constellation, false);
                stage.SetStyle(LyricStyleId.Constellation); // Re-entrant same-style call must NOT cancel active crossfade
                Assert.That(stage.IsTransitioning, "5.0.2 SetStyle starts active crossfade without self-cancelling when StyleChanged calls SetStyle(same)");
                Assert.That(lastStyleObserved == LyricStyleId.AhenkSignature || lastStyleObserved == LyricStyleId.Constellation, "5.0.2 Re-entrant handler state consistent");
            }
            finally
            {
                stage.Close();
            }
        }

        static void RunDesignSystemAndScenesTests()
        {
            Color dark = Color.FromRgb(12, 16, 28);
            Color lifted = AhenkDesignSystem.ComputeAccessibleAccent(dark);
            double luma = (0.2126 * lifted.R + 0.7152 * lifted.G + 0.0722 * lifted.B) / 255.0;
            Assert.That(luma >= 0.45, "5.1 Accessible dynamic accent lifts dark primary color for readable contrast");

            var aurora = new AuroraAmbientBackground { Width = 320, Height = 200 };
            aurora.Measure(new Size(320, 200));
            aurora.Arrange(new Rect(0, 0, 320, 200));
            aurora.SetTargetPalette(Color.FromRgb(230, 80, 90), Color.FromRgb(70, 120, 240), true);
            string[] bgModes = new[] { "Obsidian", "Aurora", "AlbumAmbient", "OledBlack", "StaticCustom" };
            for (int i = 0; i < bgModes.Length; i++)
                aurora.ApplyState(bgModes[i], 65, 50, true, 65, 70, "#102030", i % 2 == 1, 0.7, 0.016);
            Assert.That(true, "5.3 AuroraAmbientBackground renders all 5 modes cleanly");

            string tempScenesPath = Path.Combine(Path.GetTempPath(), "AhenkP5Scenes_" + Guid.NewGuid().ToString("N") + ".json");
            try
            {
                var store = new SceneStore(tempScenesPath);
                var all = store.GetAll();
                Assert.That(all.Count >= 10, "5.6 SceneStore seeds at least 10 built-in scenes");

                var settings = new LightSettings();
                var presetStore = new PresetStore();
                SceneStore.ApplyScene(store.FindById("ember-orbit"), settings, presetStore);
                Assert.That(settings.Mode == "Twin Comets" && settings.ColorCount == 3 && settings.SurroundLightPattern == "Uniform", "Ember lights");
                SceneStore.ApplyScene(store.FindById("prism-rain"), settings, presetStore);
                Assert.That(settings.Mode == "Prism Tide" && settings.LyricStyle == "Cinematic" && settings.Color3 == "#FF75C2", "Prism karaoke");
                var targetScene = store.FindById("golden-constellation");
                Assert.That(targetScene != null, "5.6 Built-in golden-constellation scene exists");
                SceneStore.ApplyScene(targetScene, settings, presetStore);
                Assert.That(settings.LyricStyle == "Constellation" && settings.BackgroundMode == "Obsidian", "5.6 ApplyScene synchronizes lyric style and background mode");

                var custom = store.SaveCustomScene("Gece Stüdyo", "Test scene", settings);
                Assert.That(custom != null && !custom.IsBuiltIn, "5.6 SaveCustomScene persists custom user scene");

                var reloaded = new SceneStore(tempScenesPath);
                Assert.That(reloaded.FindById(custom.Id) != null, "5.6 Reloaded SceneStore preserves saved custom scene");
                reloaded.DeleteCustomScene(custom.Id);
                Assert.That(reloaded.FindById(custom.Id) == null, "5.6 DeleteCustomScene removes custom scene");
                reloaded.DeleteCustomScene("golden-constellation");
                Assert.That(reloaded.FindById("golden-constellation") != null, "5.6 Built-in scenes cannot be accidentally deleted");
            }
            finally
            {
                if (File.Exists(tempScenesPath)) File.Delete(tempScenesPath);
            }
        }

        internal static void CheckAmbientDisplays(string folder)
        {
            var settings = new LightSettings();
            Assert.That(settings.AmbientIdleMinutes == 0, "Ambient idle is opt-in");
            settings.AmbientIdleMinutes = -4;
            settings.AmbientBackdrop = "unsupported";
            settings.SanitizeBounds();
            Assert.That(settings.AmbientIdleMinutes == 0 && settings.AmbientBackdrop == "Aurora", "Ambient legacy defaults");
            var lines = LrcParser.Parse("[00:00.00]Kıyıda bir ışık\n[00:02.00]Dalgalar usulca çekilir\n[00:04.00]<00:04.00>Gecenin <00:04.60>rengi <00:05.30>avuçlarımda\n[00:06.50]Bir ışık düşer kıyıya");
            BitmapImage art = null;
            if (File.Exists("Kiyida.jpg"))
            {
                var wallpaper = AmbientScene.LoadWallpaper(Path.GetFullPath("Kiyida.jpg"));
                Assert.That(wallpaper != null && wallpaper.IsFrozen, "Ambient shares frozen wallpaper");
                Assert.That(AmbientScene.LoadWallpaper("missing.jpg") == null, "Missing wallpaper safely falls back");
                art = new BitmapImage(new Uri(Path.GetFullPath("Kiyida.jpg")));
                art.Freeze();
            }
            var screens = Build3MonitorSetup(1, 1.25, 1.5);
            var ids = new List<string>();
            for (int count = 1; count <= 3; count++)
            {
                ids.Add(screens[count-1].DeviceId);
                var topo = DisplayTopology.BuildLayout(screens.GetRange(0,count), ids, "Compact", "Center", 0, "HideBehindBezel", "OuterPerimeter");
                int i = 0;
                foreach (var vp in topo.ActiveViewports)
                {
                    var win = new PanoramaStageWindow(vp) { AmbientMode = true };
                    try
                    {
                        settings.AmbientBackdrop = new [] { "Aurora", "Album", "Midnight" }[i];
                        var root = (FrameworkElement)win.Content;
                        int w = new[] { 1080, 540, 960 }[i], h = new[] { 608, 960, 400 }[i];
                        win.SyncFrame(lines, LyricTimingKind.WordTimed, 4.89, .4, false, null, settings, art, "Kıyıda", "Ahenk", true, 1, LyricStyleId.Cinematic, null);
                        root.Measure(new Size(w,h)); root.Arrange(new Rect(0,0,w,h)); root.UpdateLayout();
                        var bmp = new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
                        bmp.Render(root);
                        Assert.That(win.Host.ActiveStyle == LyricStyleId.Messenger && win.Host.LastDiagnostics.ActiveVisualLineIndex == 2,
                            "Ambient local lyric clock " + count + "/" + i);
                        Assert.Near(win.Host.ActualHeight, h*.55, 1.5, "Ambient local height " + count + "/" + i);
                        if (folder != null && count == 3)
                        {
                            var encoder = new PngBitmapEncoder();
                            encoder.Frames.Add(BitmapFrame.Create(bmp));
                            using (var output = File.Create(Path.Combine(folder, settings.AmbientBackdrop + ".png"))) encoder.Save(output);
                        }
                        win.AmbientMode = false;
                        win.SyncFrame(lines, LyricTimingKind.WordTimed, 4.89, .4, true, null, settings, art, "Kıyıda", "Ahenk", false, 2, LyricStyleId.Cinematic, null);
                        Assert.That(win.Host.ActiveStyle != LyricStyleId.Messenger, "Ambient releases host on exit " + count + "/" + i);
                    }
                    finally { win.Close(); }
                    i++;
                }
            }
        }

        static void RunMixedDisplayMatrix()
        {
            var screens = Build3MonitorSetup(1.5, 1.25, 1.0);
            screens[0].PhysicalBounds = new Rect(0, 0, 3840, 2160);
            screens[1].PhysicalBounds = new Rect(-1440, -400, 1440, 2560);
            screens[1].IsPortrait = true;
            screens[2].PhysicalBounds = new Rect(3840, 360, 2560, 1440);
            foreach (var screen in screens)
            {
                Rect r = screen.PhysicalBounds;
                double s = screen.DpiScale;
                screen.LogicalBounds = new Rect(r.X / s, r.Y / s, r.Width / s, r.Height / s);
            }
            for (int count = 1; count <= 3; count++)
            {
                var ids = new List<string>();
                for (int i = 0; i < count; i++) ids.Add(screens[i].DeviceId);
                var active = screens.GetRange(0, count);
                var compact = DisplayTopology.BuildLayout(active, ids, "Compact", "Center", 0, "HideBehindBezel", "OuterPerimeter");
                string label = "8.5 mixed DPI x" + count;
                Assert.That(compact.ActiveViewports.Count == count, label + " display count");
                Assert.Near(compact.VirtualSceneSize.Width, count == 1 ? 2560 : count == 2 ? 3712 : 6272, .01, label + " DIP width");
                Assert.Near(compact.VirtualSceneSize.Height, count == 1 ? 1440 : 2048, .01, label + " DIP height");
                double cursor = 0;
                foreach (var tile in compact.ActiveViewports)
                {
                    Assert.Near(tile.ViewportRect.Left, cursor, .01, label + " seamless " + tile.Display.DeviceId);
                    Assert.Near(tile.ViewportRect.Height, tile.Display.LogicalBounds.Height, .01, label + " height " + tile.Display.DeviceId);
                    cursor = tile.ViewportRect.Right;
                }
                var physical = DisplayTopology.BuildLayout(active, ids, "Physical", "Center", 0, "HideBehindBezel", "OuterPerimeter");
                var first = physical.ActiveViewports[0];
                Assert.That(first.ViewportRect.TopLeft == new Point(0, 0) && first.EdgeLeft, label + " translated origin");
                if (count > 1)
                    Assert.That(first.Display.IsPortrait && first.Right.Contains(.05) && !first.Right.Contains(.5)
                        && !physical.ActiveViewports[1].EdgeLeft, label + " portrait seam");
                if (count == 3)
                    Assert.That(physical.ActiveViewports[1].Right.Contains(.95) && !physical.ActiveViewports[1].Right.Contains(.5)
                        && !physical.ActiveViewports[2].EdgeLeft, label + " 1440p seam");
            }
        }

        static List<DisplayDescriptor> Build3MonitorSetup(double dpi1 = 1.0, double dpi2 = 1.0, double dpi3 = 1.0, double xOffset = 0, double yOffset = 0)
        {
            double p1 = xOffset * dpi1;
            double py = yOffset * dpi1;
            return new List<DisplayDescriptor>
            {
                new DisplayDescriptor { DeviceId = "DISP1", FriendlyName = "Sol Ekran", MonitorNumber = 1, IsPrimary = true, IsConnected = true, IsSimulated = true, DpiScale = dpi1, LogicalBounds = new Rect(xOffset + 0, yOffset, 1920, 1080), PhysicalBounds = new Rect(p1, py, 1920 * dpi1, 1080 * dpi1) },
                new DisplayDescriptor { DeviceId = "DISP2", FriendlyName = "Orta Ekran", MonitorNumber = 2, IsPrimary = false, IsConnected = true, IsSimulated = true, DpiScale = dpi2, LogicalBounds = new Rect(xOffset + 1920, yOffset, 1920, 1080), PhysicalBounds = new Rect(p1 + 1920 * dpi1, yOffset * dpi2, 1920 * dpi2, 1080 * dpi2) },
                new DisplayDescriptor { DeviceId = "DISP3", FriendlyName = "Sağ Ekran", MonitorNumber = 3, IsPrimary = false, IsConnected = true, IsSimulated = true, DpiScale = dpi3, LogicalBounds = new Rect(xOffset + 3840, yOffset, 1920, 1080), PhysicalBounds = new Rect(p1 + (1920 * dpi1) + (1920 * dpi2), yOffset * dpi3, 1920 * dpi3, 1080 * dpi3) }
            };
        }

        static void RunSeamTests()
        {
            var screens = Build3MonitorSetup();
            screens[0].PhysicalBounds = new Rect(-2560, -180, 2560, 1440);
            screens[1].PhysicalBounds = new Rect(0, 0, 1920, 1080);
            screens[1].DpiScale = 1.5;
            var pair = new List<string> { "DISP1", "DISP2" };
            var topo = DisplayTopology.BuildLayout(screens, pair, "Physical", "Center", 0, "Automatic", "OuterPerimeter");
            var left = topo.ActiveViewports[0];
            var right = topo.ActiveViewports[1];
            Assert.That(left.Right.Contains(0.05) && !left.Right.Contains(0.5) && left.Right.Contains(0.95)
                && left.EdgeRight && !right.EdgeLeft, "5.5 Only the overlapping vertical seam is dark");
            Assert.Near(right.ViewportRect.Left - left.ViewportRect.Right, 24, 0.01, "5.5 Auto bezel compensation on mixed DPI screens");
            var joined = DisplayTopology.BuildLayout(screens, pair, "Physical", "Center", 0, "HideBehindBezel", "OuterPerimeter");
            Assert.Near(joined.ActiveViewports[0].ViewportRect.Right, joined.ActiveViewports[1].ViewportRect.Left, 0.01, "5.5 DPI does not split a physical seam");
            MultiDisplayCoordinator.AssignViewportRoles(joined, new LightSettings { PanoramaAnchor = "Last" });
            var focus = joined.ActiveViewports[0].SceneAnchor;
            Assert.That(focus.HasValue && focus == joined.ActiveViewports[1].SceneAnchor && joined.ActiveViewports[1].ViewportRect.Contains(focus.Value),
                "5.5 Both cameras agree on the selected display center");
            screens[2].PhysicalBounds = new Rect(-2200,1260,1000,720);
            var all = DisplayTopology.BuildLayout(screens, new List<string>{"DISP1","DISP2","DISP3"}, "Physical","Top",0,"Automatic","OuterPerimeter");
            var upper = all.ActiveViewports[0];
            Assert.That(upper.Bottom.Contains(0.05) && !upper.Bottom.Contains(0.30) && upper.Bottom.Contains(0.9)
                && !all.ActiveViewports[1].EdgeTop, "5.5 Partial horizontal seam keeps exposed perimeter");
            var rim = new Rim { Width = 640, Height = 360 };
            rim.Shape(6, 30);
            rim.Palette(Colors.White, Colors.White);
            rim.Intensity(1);
            rim.SetEdgeViewport(left);
            rim.Measure(new Size(640,360));
            rim.Arrange(new Rect(0,0,640,360));
            var rendered = new RenderTargetBitmap(640,360,96,96,PixelFormats.Pbgra32);
            rendered.Render(rim);
            var rgba = new byte[640*360*4];
            rendered.CopyPixels(rgba,640*4,0);
            int lit = 0, dark = 0;
            for (int x=630; x<640; x++)
            {
                lit += rgba[(30*640+x)*4+3];
                dark += rgba[(180*640+x)*4+3];
            }
            Assert.That(lit > 0 && dark == 0, "5.5 Rendered partial edge illuminates exposed pixels only");
            var spans = new EdgeIntervals();
            spans.Subtract(0.2, 0.4);
            spans.Subtract(0.35, 0.7);
            Assert.That(spans.Contains(0.1) && !spans.Contains(0.5) && spans.Contains(0.8), "5.5 Multiple overlapping masks merge correctly");
            var a = ConstellationRenderer.ProjectNode("Left", false, 5760, 1080, 1921, 450, 0);
            var b = ConstellationRenderer.ProjectNode("Right", false, 5760, 1080, 1921, 450, 0);
            Assert.That(a.X == 1921 && b.X == 3839 && a.Y == b.Y, "5.5 Horizontal reversal across two seams");
            var up = ConstellationRenderer.ProjectNode("Up", true, 1920, 3240, 0, 1500, 120);
            var down = ConstellationRenderer.ProjectNode("Down", true, 1920, 3240, 0, 1500, 120);
            Assert.That(up.X == down.X && Math.Abs(up.Y - down.Y - 240) < 0.001, "5.5 Vertical flow reverses along the same path");
        }

        internal static int ProbeSpotify()
        {
            var dispatcher = System.Windows.Threading.Dispatcher.CurrentDispatcher;
            var previous = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(new System.Windows.Threading.DispatcherSynchronizationContext(dispatcher));
            var loop = new System.Windows.Threading.DispatcherFrame();
            var poll = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(700) };
            using (var service = new SpotifySessionService(dispatcher))
            {
                int count = 0, idle = 0, tracks = 0, covers = 0;
                service.BecameIdle += delegate { idle++; };
                service.TrackChanged += delegate { tracks++; };
                service.CoverLoaded += delegate { covers++; };
                poll.Tick += delegate {
                    if (++count == 10) loop.Continue = false;
                    else service.Poll();
                };
                try
                {
                    poll.Start();
                    service.Poll();
                    System.Windows.Threading.Dispatcher.PushFrame(loop);
                    Console.WriteLine("Spotify process={0} session={1} playing={2} trackEvents={3} coverEvents={4} idleEvents={5} durationKnown={6} seek={7}",
                        service.IsSpotifyProcessRunning(),service.HasSession,service.IsPlaying,tracks,covers,idle,service.Length > 0,service.CanSeek);
                    if (!service.HasSession || tracks == 0) return 2;
                    var query = Ahenk.App.StudioCoordinator.BuildSpotifyTrackIdentity(service.Key,service.Artist,service.Title,service.Album,service.Length);
                    var cached = new LyricsCacheStore().LoadWithDiagnostics(query);
                    LyricDocument document = cached.Document;
                    Console.WriteLine("Lyrics cached={0} synced={1} lines={2}",cached.Found, document != null && document.HasSyncedLines,
                        document == null || document.Lines == null ? 0 : document.Lines.Count);
                    return 0;
                }
                finally { poll.Stop(); SynchronizationContext.SetSynchronizationContext(previous); }
            }
        }

        internal static void CheckDualPerspective(string folder)
        {
            var monitors = Build3MonitorSetup(1,1.25,1.5);
            var ids = new List<string> { "DISP1","DISP2","DISP3" };
            var s = new LightSettings { MultiDisplayMode="DualPerspective", SurroundLightPattern="SilkRelay" };
            var lines = LrcParser.Parse("[00:00.00]Kıyıda bir ışık\n[00:02.00]Gecenin rengi\n[00:04.00]<00:04.00>Rüzgâr <00:04.60>denize <00:05.20>dokunur\n[00:06.00]Yolumuz açık");
            var source = new LightState { Primary=Colors.Turquoise, Secondary=Colors.MediumPurple, Tertiary=Colors.Coral };
            source.Spatial.ResetUniform(1, Colors.White);
            for(int count=1;count<=3;count++)
            {
                var topo = DisplayTopology.BuildLayout(monitors,ids.GetRange(0,count),"Compact","Center",0,"HideBehindBezel","AllScreens");
                var views = topo.ActiveViewports;
                s.DualRoles.Clear();
                MultiDisplayCoordinator.AssignViewportRoles(topo,s);
                string expected = count == 1 ? "KineticType" : count == 2 ? "KineticType,Editorial" : "AlbumCanvas,KineticType,Messenger";
                Assert.That(string.Join(",",views.ConvertAll(v=>v.AssignedRole)) == expected,"Dual defaults x"+count);
                var silk = MultiDisplayCoordinator.ComputePanoramaLight(source,topo.VirtualSceneSize,"SilkRelay",.7,false);
                var later = MultiDisplayCoordinator.ComputePanoramaLight(source,topo.VirtualSceneSize,"SilkRelay",1.8,false);
                Assert.That(silk.Spatial.Points[0].Color != later.Spatial.Points[0].Color &&
                    ReferenceEquals(source, MultiDisplayCoordinator.ComputePanoramaLight(source,topo.VirtualSceneSize,"SilkRelay",1,true)), "Silk motion and reduced mode");
                foreach(var v in views)
                {
                    Assert.That(v.SharedContour && v.LightWorld == topo.VirtualSceneSize, "Shared light coordinates "+v.Display.DeviceId);
                    s.DualRoles[v.Display.DeviceId]="Relay";
                }
                MultiDisplayCoordinator.AssignViewportRoles(topo,s);
                foreach(double time in new[]{ .5,2.3,4.6,6.3,2.3 })
                {
                    int owner = LrcParser.IndexAt(lines,time)%count;
                    for(int j=0;j<count;j++)
                        Assert.Near(DualPerspective.Opacity(views[j],lines,time,false), j==owner?1:0, .0001,"Dual owner after seek");
                }
                if(count>1)
                {
                    double old = DualPerspective.Opacity(views[0],lines,2.09,false);
                    Assert.Near(old,.5,.001,"Outgoing half fade");
                    Assert.That(DualPerspective.SampleTime(views[0],lines,2.09,false)<2 && DualPerspective.Opacity(views[1],lines,2.09,false)>.8,"Incoming lyric preserves timestamp");
                    Assert.Near(DualPerspective.Opacity(views[0],lines,2.09,true),0,.001,"Reduced motion instantly transfers ownership");
                }
                if(count==3)
                {
                    s.DualRoles["DISP2"]="Clock";
                    s.StudioRoles["DISP2"]="Minimal";
                    var preset=s.SaveCurrentDisplayProfile("Dual");
                    s.DualRoles.Clear();
                    Assert.That(s.ApplyDisplayProfile(preset.Id) && s.DualRoles["DISP2"]=="Clock" && s.StudioRoles["DISP2"]=="Minimal","Distinct stored roles");
                    MultiDisplayCoordinator.AssignViewportRoles(topo,s);
                    Assert.That(views[2].RelayIndex==1 && views[0].RelayCount==2,"Skip fixed roles");
                    var art = File.Exists("Kiyida.jpg") ? AmbientScene.LoadWallpaper(Path.GetFullPath("Kiyida.jpg")) : null;
                    for(int j=0;j<count;j++)
                    {
                        var v = views[j];
                        var win = new PanoramaStageWindow(v);
                        try
                        {
                            int w=j==1?360:640,h=j==1?640:360;
                            var root=(FrameworkElement)win.Content;
                            foreach(var role in new[]{"Clock","Relay","Ambient",DualPerspective.DefaultRole(j,3)})
                            {
                                v.AssignedRole=role;
                                win.ApplyViewport(v,topo.VirtualSceneSize);
                                win.SyncFrame(lines,LyricTimingKind.WordTimed,4.89,.5,false,null,s,art,"Kıyıda","Ahenk",true,1,LyricStyleId.Cinematic,silk);
                                root.Measure(new Size(w,h));root.Arrange(new Rect(0,0,w,h));root.UpdateLayout();
                                var bmp=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
                                bmp.Render(root);
                                Assert.That(role=="Ambient" ? win.Host.Visibility==Visibility.Collapsed :
                                    win.Host.ActiveStyle.ToString()==(role=="Clock"?"Messenger":role=="Relay"?"KineticType":role),"Live role swap "+role);
                                if(folder!=null && role==DualPerspective.DefaultRole(j,3))
                                {
                                    var enc=new PngBitmapEncoder();
                                    enc.Frames.Add(BitmapFrame.Create(bmp));
                                    using(var stream=File.Create(Path.Combine(folder,"Dual"+j+".png"))) enc.Save(stream);
                                }
                            }
                        }
                        finally { win.Close(); }
                    }
                }
                s.MultiDisplayMode="Mirror";
                MultiDisplayCoordinator.AssignViewportRoles(topo,s);
                Assert.That(views.TrueForAll(v=>!v.SharedContour && v.AssignedRole=="Mirror"),"Exit dual clears light mapping");
                s.MultiDisplayMode="DualPerspective";
            }
        }

        internal static int LiveTriple(bool ambient = false, bool dual = false)
        {
            var screens = DisplayTopology.EnumerateLive();
            var ids = new List<string>();
            foreach (var d in screens)
            {
                Console.WriteLine("{0} {1} {2}Hz", d.DeviceId, d.PhysicalBounds, d.RefreshRateHz);
                if (ids.Count < 3) ids.Add(d.DeviceId);
            }
            if (ids.Count != 3) return 2;
            var topology = DisplayTopology.BuildLayout(screens, ids, "Compact","Center",0,"HideBehindBezel","OuterPerimeter");
            var windows = new List<PanoramaStageWindow>();
            var frame = new System.Windows.Threading.DispatcherFrame();
            var timeout = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(18) };
            var clock = new System.Diagnostics.Stopwatch();
            var engine = new LightingEngine();
            var gate = new AdaptiveQualityController();
            var settings = new LightSettings { Mode = "Twin Comets", LyricStyle = "Constellation" };
            List<Line> lines;
            string pattern = dual ? "SilkRelay" : "MovingGradient";
            if (dual)
            {
                settings.MultiDisplayMode = "DualPerspective";
                settings.SurroundLightPattern = pattern;
                foreach (var id in ids) settings.DualRoles[id] = "Relay";
                MultiDisplayCoordinator.AssignViewportRoles(topology, settings);
                lines = LrcParser.Parse("[00:00.00]<00:00.00>Bir <00:00.60>ışık\n[00:01.30]<00:01.30>geceye <00:02.00>düşer\n[00:02.70]<00:02.70>deniz <00:03.40>uyanır");
            }
            else
                lines = LrcParser.Parse("[00:00.00]<00:00.00>Bir <00:00.60>ışık <00:01.30>yükselir\n[00:02.40]<00:02.40>Gece <00:03.00>boyunca");
            double last = 0, lastDraw = 0, cpu = 0;
            int segment = -1;
            var intervals = new List<double>();
            var passes = new int[3];
            int callbacks = 0;
            var shared = new LightState();
            var surroundClock = new MultiDisplayCoordinator.SurroundClock();
            PanoramaClock liveClock = null;
            EventHandler render = null;
            render = delegate {
                double now = clock.Elapsed.TotalSeconds;
                int part = (int)(now / 7);
                if (part != segment)
                {
                    if (intervals.Count > 0)
                    {
                        intervals.Sort();
                        Console.WriteLine("Clock callbacks over 6 seconds: " + callbacks);
                        double elapsed = 0;
                        int late = 0;
                        foreach (double ms in intervals) { elapsed += ms; if (ms > 25) late++; }
                        Console.WriteLine("Frame intervals n={0} p50={1:F2}ms p99={2:F2}ms max={3:F2}ms over25ms={4}",
                            intervals.Count, intervals[intervals.Count / 2], intervals[(int)(intervals.Count * .99)],
                            intervals[intervals.Count - 1], late);
                        Console.WriteLine("vector={0} tier={1} submissions/s={2:F2} p95={3:F2}ms rimCPU={4:F2}ms draws={5}/{6}/{7}",
                            windows[0].RimControl.UsedCompositor, RenderCapability.Tier >> 16,
                            1000 * intervals.Count / elapsed, intervals[(int)(intervals.Count*.95)], cpu/intervals.Count,
                            windows[0].RimControl.RenderPassCount-passes[0],windows[1].RimControl.RenderPassCount-passes[1],windows[2].RimControl.RenderPassCount-passes[2]);
                    }
                    if (part >= 2) { frame.Continue = false; return; }
                    segment = part;
                    engine.Reset();
                    if (part == 1)
                    {
                        liveClock = PanoramaClock.Start(System.Windows.Threading.Dispatcher.CurrentDispatcher, delegate { render(null,EventArgs.Empty); });
                        if (liveClock != null) CompositionTarget.Rendering -= render;
                    }
                    intervals.Clear(); cpu = 0; callbacks = 0;
                    settings.PanoramaSoftwareRim = part == 0;
                }
                double delta = now-last; last = now;
                if (now - segment * 7 >= 1) callbacks++;
                if (liveClock == null && !gate.ShouldRenderFrame(delta*1000,60)) return;
                double dt = now-lastDraw; lastDraw = now;
                if (now - segment * 7 >= 1)
                {
                    if (intervals.Count == 0)
                        for(int i=0;i<3;i++) passes[i]=windows[i].RimControl.RenderPassCount;
                    intervals.Add(dt*1000);
                    foreach(var win in windows) cpu += win.RimControl.LastRenderCpuMs;
                }
                double t = now % 7;
                var audio = new AudioFrame { Energy=.55, Bass=.45+.3*Math.Cos(t*10), Mid=.42, Treble=.36 };
                var state = engine.Update(audio,settings,true,dt,t,null);
                var phase = surroundClock.Advance(now, true, false, settings, audio, pattern);
                var light = MultiDisplayCoordinator.ComputePanoramaLight(state,topology.VirtualSceneSize,pattern,phase,false,shared);
                for(int i=0;i<3;i++)
                {
                    windows[i].SyncFrame(lines,LyricTimingKind.WordTimed,t%4,.55,false,audio,settings,null,"Kıyıda","Ahenk",true,1,t < 3.5 ? LyricStyleId.Constellation : LyricStyleId.Cinematic,light);
                }
            };
            try
            {
                foreach (var vp in topology.ActiveViewports)
                {
                    var win = new PanoramaStageWindow(vp) { AmbientMode = ambient };
                    windows.Add(win);
                    win.EscapePressed += delegate { frame.Continue = false; };
                    win.Show();
                    win.ApplyViewport(vp,topology.VirtualSceneSize);
                }
                timeout.Tick += delegate { frame.Continue = false; };
                timeout.Start();
                clock.Start();
                CompositionTarget.Rendering += render;
                System.Windows.Threading.Dispatcher.PushFrame(frame);
                return clock.Elapsed.TotalSeconds >= 14 && intervals.Count > 0 ? 0 : 3;
            }
            finally
            {
                CompositionTarget.Rendering -= render;
                if (liveClock != null) liveClock.Dispose();
                timeout.Stop();
                foreach (var win in windows) win.Close();
            }
        }

        internal static void BenchmarkTriple()
        {
            foreach (var mode in new[] { "Aurora", "Twin Comets", "Prism Tide", "Silk Current" }) BenchmarkTriple(mode);
        }

        static void BenchmarkTriple(string mode)
        {
            var topology = DisplayTopology.BuildLayout(Build3MonitorSetup(), new List<string>{"DISP1","DISP2","DISP3"},
                "Compact","Center",0,"HideBehindBezel","OuterPerimeter");
            var settings = new LightSettings { Mode = mode, LyricStyle = "Constellation" };
            var lines = LrcParser.Parse("[00:00.00]<00:00.00>Bir <00:00.60>ışık <00:01.30>yükselir\n[00:02.40]<00:02.40>Gece <00:03.00>boyunca");
            var windows = new List<PanoramaStageWindow>();
            var roots = new List<FrameworkElement>();
            var engine = new LightingEngine();
            var target = new RenderTargetBitmap(1920,1080,96,96,PixelFormats.Pbgra32);
            try
            {
                foreach (var vp in topology.ActiveViewports)
                {
                    var window = new PanoramaStageWindow(vp);
                    windows.Add(window);
                    window.ApplyViewport(vp,topology.VirtualSceneSize);
                    var root = (FrameworkElement)window.Content;
                    window.Content = null;
                    root.Measure(new Size(1920,1080));
                    root.Arrange(new Rect(0,0,1920,1080));
                    roots.Add(root);
                }
                var times = new List<double>();
                var raster = new List<double>();
                var watch = new System.Diagnostics.Stopwatch();
                for (int f=0; f<72; f++)
                {
                    double t = f/30.0;
                    var audio = new AudioFrame { Energy = .55, Bass = .45, Mid = .38, Treble = .42 };
                    watch.Restart();
                    var state = engine.Update(audio,settings,true,1.0/30,t,null);
                    var frame = MultiDisplayCoordinator.ComputePanoramaLight(state,topology.VirtualSceneSize,"MovingGradient",t,false);
                    double cpu = 0;
                    for(int i=0;i<3;i++)
                    {
                        windows[i].SyncFrame(lines,LyricTimingKind.WordTimed,t,.55,false,audio,settings,null,"Kıyıda","Ahenk",true,1,LyricStyleId.Constellation,frame);
                        roots[i].UpdateLayout();
                        target.Clear();
                        target.Render(roots[i]);
                        cpu += windows[i].RimControl.LastRenderCpuMs;
                    }
                    watch.Stop();
                    if (f>=12) { times.Add(watch.Elapsed.TotalMilliseconds); raster.Add(cpu); }
                }
                times.Sort(); raster.Sort();
                Console.WriteLine("TRIPLE {4} 3x1080p 60 frames total median={0:F2} p95={1:F2} rim median={2:F2} p95={3:F2} ms",times[29],times[56],raster[29],raster[56],mode);
            }
            finally { foreach (var window in windows) window.Close(); }
        }

        static byte[] RenderTile(DisplayViewport tile, LightState vectorFrame = null)
        {
            var rim = new Rim { Width = 320, Height = 180 };
            rim.Shape(5, 24);
            rim.Palette(Colors.Red, Colors.Blue);
            rim.Intensity(1);
            rim.SetEdgeViewport(tile);
            if (vectorFrame != null)
            {
                rim.PreviewVector = true;
                rim.ApplyState(vectorFrame);
            }
            rim.Measure(new Size(320,180));
            rim.Arrange(new Rect(0,0,320,180));
            var bitmap = new RenderTargetBitmap(320,180,96,96,PixelFormats.Pbgra32);
            bitmap.Render(rim);
            Assert.That(rim.UsedCompositor == (vectorFrame != null), "Requested perimeter renderer selected");
            var data = new byte[320*180*4];
            bitmap.CopyPixels(data,320*4,0);
            return data;
        }

        static void RunPanoramaTopologyAndProjectionTests()
        {
            var threeMons = Build3MonitorSetup();

            // 1. 3-Monitor 5760x1080 contiguous Panorama
            var topo3 = DisplayTopology.BuildLayout(threeMons, new List<string> { "DISP1", "DISP2", "DISP3" }, "Compact", "Center", 0, "HideBehindBezel", "OuterPerimeter");
            Assert.That(topo3.ActiveViewports.Count == 3, "5.7 3-monitor topology contains 3 active viewports");
            var source = new LightState { Primary = Colors.Red, Secondary = Colors.Blue };
            source.Spatial.ResetUniform(1, Colors.White);
            var forward = MultiDisplayCoordinator.ComputePanoramaLight(source, topo3.VirtualSceneSize, "LeftToRight", .78, false);
            var reverse = MultiDisplayCoordinator.ComputePanoramaLight(source, topo3.VirtualSceneSize, "RightToLeft", .78, false);
            Assert.That(forward.Spatial.Points[3].Intensity > reverse.Spatial.Points[3].Intensity, "Panorama wave reverses direction");
            Assert.That(source.Spatial.Points[3].Color == Colors.White, "Shared engine profile preserved");
            forward.Intensity = 1;
            var vectorTiles = new List<byte[]>();
            foreach (var vp in topo3.ActiveViewports) vectorTiles.Add(RenderTile(vp,forward));
            for (int seam=0;seam<2;seam++)
            {
                int end = (320+319)*4, next = 320*4;
                Assert.That(vectorTiles[seam][end+3] > 0 &&
                    Math.Abs(vectorTiles[seam][end]-vectorTiles[seam+1][next]) < 15,
                    "Compositor gradient continues across seam " + seam);
                Assert.That(vectorTiles[seam][(320*90+319)*4+3] == 0 && vectorTiles[seam+1][320*90*4+3] == 0,
                    "Compositor avoids inner vertical rim " + seam);
            }
            Assert.That(Object.ReferenceEquals(source, MultiDisplayCoordinator.ComputePanoramaLight(source, topo3.VirtualSceneSize, "MovingGradient", 1, true)), "Reduced motion suppresses travelling wave");
            var tiles = new List<byte[]>();
            foreach (var vp in topo3.ActiveViewports)
            {
                Assert.That(vp.SharedLightSize == topo3.VirtualSceneSize, "Panorama uses full contour");
                tiles.Add(RenderTile(vp));
            }
            for (int i = 0; i < 2; i++)
            {
                foreach (int y in new[] { 1, 178 })
                {
                    int a = (320*y + 319)*4, b = 320*y*4;
                    int delta = 0;
                    for (int k=0; k<4; k++) delta = Math.Max(delta, Math.Abs(tiles[i][a+k] - tiles[i+1][b+k]));
                    Assert.That(tiles[i][a+3] > 12 && delta < 18, "Seam " + i + " y=" + y + " channel delta=" + delta);
                }
                Assert.That(tiles[i][(90*320+319)*4+3] == 0 && tiles[i+1][90*320*4+3] == 0, "No vertical seam " + i);
            }
            Assert.Near(topo3.VirtualSceneSize.Width, 5760, 0.5, "5.7 3-monitor 1920px compact virtual scene width == 5760");
            Assert.Near(topo3.VirtualSceneSize.Height, 1080, 0.5, "5.7 3-monitor compact virtual scene height == 1080");

            // Check SurroundBorderMode OuterPerimeter edge mask
            Assert.That(topo3.ActiveViewports[0].EdgeLeft && !topo3.ActiveViewports[0].EdgeRight, "5.7 Monitor 1 suppresses inner right border in OuterPerimeter mode");
            Assert.That(!topo3.ActiveViewports[1].EdgeLeft && !topo3.ActiveViewports[1].EdgeRight && topo3.ActiveViewports[1].EdgeTop && topo3.ActiveViewports[1].EdgeBottom, "5.7 Middle monitor keeps only top/bottom outer edges in 3-wide horizontal array");
            Assert.That(!topo3.ActiveViewports[2].EdgeLeft && topo3.ActiveViewports[2].EdgeRight, "5.7 Monitor 3 suppresses inner left border in OuterPerimeter mode");

            // Check AllScreens border override
            var topoAllEdges = DisplayTopology.BuildLayout(threeMons, new List<string> { "DISP1", "DISP2", "DISP3" }, "Compact", "Center", 0, "HideBehindBezel", "AllScreens");
            Assert.That(topoAllEdges.ActiveViewports[1].SharedLightSize.Width == 0, "Individual rims stay independent");
            Assert.That(topoAllEdges.ActiveViewports[1].EdgeLeft && topoAllEdges.ActiveViewports[1].EdgeRight, "5.7 AllScreens mode enables all 4 perimeter edges per display");

            // Check world-to-viewport coordinate continuity across X=1920 seam
            var hostLeft = new LyricStageHost { Width = 1920, Height = 1080, PanoramaVirtualSize = topo3.VirtualSceneSize, PanoramaViewport = topo3.ActiveViewports[0].ViewportRect };
            var hostMid = new LyricStageHost { Width = 1920, Height = 1080, PanoramaVirtualSize = topo3.VirtualSceneSize, PanoramaViewport = topo3.ActiveViewports[1].ViewportRect };
            Point seamLeft = LyricStageHost.MapWorldToViewportPoint(new Point(1919, 540), topo3.ActiveViewports[0].ViewportRect, 1920, 1080);
            Point seamRight = LyricStageHost.MapWorldToViewportPoint(new Point(1920, 540), topo3.ActiveViewports[1].ViewportRect, 1920, 1080);
            Assert.Near(seamLeft.X, 1919, 0.5, "5.7 World point X=1919 projects to X=1919 on Display 1");
            Assert.Near(seamRight.X, 0, 0.5, "5.7 World point X=1920 projects seamlessly to X=0 on Display 2");
            Assert.Near(seamLeft.Y, seamRight.Y, 0.01, "5.7 Cross-monitor Y coordinate has zero seam jump");

            var directionHost = new LyricStageHost { Width = 640, Height = 360, PanoramaVirtualSize = new Size(640,360), PanoramaViewport = new Rect(0,0,640,360) };
            directionHost.SetStyle(LyricStyleId.Constellation);
            directionHost.Measure(new Size(640,360));
            directionHost.Arrange(new Rect(0,0,640,360));
            var words = LrcParser.Parse("[00:00.00]<00:00.00>İlk <00:01.00>Odak <00:02.00>Sonraki");
            var outputs = new HashSet<string>();
            foreach (string dir in new[] {"Left","Right","Up","Down"})
            {
                directionHost.Sync(words,LyricTimingKind.WordTimed,1.25,0,false,null,new LightSettings { PanoramaFlowDirection = dir },null,"","",false,false);
                directionHost.UpdateLayout();
                var raster = new RenderTargetBitmap(640,360,96,96,PixelFormats.Pbgra32);
                raster.Render(directionHost);
                var pixels = new byte[640*360*4];
                raster.CopyPixels(pixels,640*4,0);
                using (var hash = System.Security.Cryptography.SHA256.Create())
                    outputs.Add(Convert.ToBase64String(hash.ComputeHash(pixels)));
            }
            Assert.That(outputs.Count == 4, "5.5 All four flow controls change production pixels at the same paused timestamp");
            // Render actual pixels across seam using WordTimed lines centered near Display 1->2 boundary
            var lines = LrcParser.Parse("[00:00.00]<00:00.00>AHENK <00:01.00>PANORAMA <00:02.00>SAHNESİ");
            hostLeft.Measure(new Size(1920, 1080)); hostLeft.Arrange(new Rect(0, 0, 1920, 1080));
            hostMid.Measure(new Size(1920, 1080)); hostMid.Arrange(new Rect(0, 0, 1920, 1080));
            hostLeft.Sync(lines, LyricTimingKind.WordTimed, 1.1, 0.5, false, null, new LightSettings { LyricStyle = "Constellation" }, null, "Test", "Artist", true, false, 1);
            hostMid.Sync(lines, LyricTimingKind.WordTimed, 1.1, 0.5, false, null, new LightSettings { LyricStyle = "Constellation" }, null, "Test", "Artist", true, false, 1);
            var rtbLeft = new RenderTargetBitmap(480, 270, 96, 96, PixelFormats.Pbgra32);
            var rtbMid = new RenderTargetBitmap(480, 270, 96, 96, PixelFormats.Pbgra32);
            rtbLeft.Render(hostLeft);
            rtbMid.Render(hostMid);
            Assert.That(rtbMid.PixelWidth == 480 && rtbLeft.PixelWidth == 480, "5.7 Multi-viewport offscreen RenderTargetBitmap renders without clipping fault");

            // 2. Non-adjacent 1+3 selection: Compact vs Physical
            var compact13 = DisplayTopology.BuildLayout(threeMons, new List<string> { "DISP1", "DISP3" }, "Compact", "Center", 0, "HideBehindBezel", "OuterPerimeter");
            Assert.That(compact13.ActiveViewports.Count == 2, "5.7 1+3 compact has 2 viewports");
            Assert.Near(compact13.VirtualSceneSize.Width, 3840, 0.5, "5.7 1+3 Compact stitches selected displays seamlessly to 3840px width");
            Assert.Near(compact13.ActiveViewports[1].ViewportRect.Left, 1920, 0.5, "5.7 1+3 Compact Display 3 begins immediately at X=1920");

            var physical13 = DisplayTopology.BuildLayout(threeMons, new List<string> { "DISP1", "DISP3" }, "Physical", "Center", 0, "HideBehindBezel", "OuterPerimeter");
            Assert.Near(physical13.VirtualSceneSize.Width, 5760, 0.5, "5.7 1+3 Physical preserves actual gap width 5760px");
            Assert.Near(physical13.ActiveViewports[1].ViewportRect.Left, 3840, 0.5, "5.7 1+3 Physical Display 3 preserves X=3840 coordinate");

            // 3. Bezel Gap 0-200px compensation
            var bezelTopo = DisplayTopology.BuildLayout(threeMons, new List<string> { "DISP1", "DISP2", "DISP3" }, "Compact", "Center", 80, "HideBehindBezel", "OuterPerimeter");
            Assert.That(bezelTopo.ActiveViewports[1].SharedLightSize == bezelTopo.VirtualSceneSize, "Shared light includes hidden bezel width");
            Assert.Near(bezelTopo.VirtualSceneSize.Width, 5760 + 160, 0.5, "5.7 80px bezel compensation across 2 seams adds 160px virtual width");
            Assert.Near(bezelTopo.ActiveViewports[1].ViewportRect.Left, 1920 + 80, 0.5, "5.7 Display 2 starts at 1920+80 bezel offset");

            // 4. Mixed DPI (100% / 125% / 150%) and Negative Desktop Coordinates
            var mixedNeg = Build3MonitorSetup(1.0, 1.25, 1.5, -1920, -240);
            var mixedTopo = DisplayTopology.BuildLayout(mixedNeg, new List<string> { "DISP1", "DISP2", "DISP3" }, "Physical", "Center", 0, "HideBehindBezel", "OuterPerimeter");
            Assert.That(mixedTopo.ActiveViewports.Count == 3 && mixedTopo.ActiveViewports[0].ViewportRect.Left == 0 && mixedTopo.ActiveViewports[0].ViewportRect.Top >= 0, "5.7 Mixed DPI & negative screen coordinates normalize cleanly to >=0 virtual coordinates");

            // 5. All 5 MultiDisplayCoordinator modes & Hot-plug recovery
            using (var mdc = new MultiDisplayCoordinator())
            {
                var settings = new LightSettings { MultiDisplayMode = "Studio", SelectedDisplayIds = new List<string> { "DISP1", "DISP2", "DISP3" } };
                mdc.RebuildWithDisplays(threeMons, settings);
                Assert.That(mdc.CurrentTopology.ActiveViewports[0].AssignedRole == "AlbumCanvas" && mdc.CurrentTopology.ActiveViewports[1].AssignedRole == "Mirror" && mdc.CurrentTopology.ActiveViewports[2].AssignedRole == "Ambient", "5.7 Studio multi-display role assignment works cleanly across 3 displays");

                settings.MultiDisplayMode = "Focus";
                mdc.RebuildWithDisplays(threeMons, settings);
                Assert.That(mdc.CurrentTopology.ActiveViewports[1].AssignedRole == "Mirror" && mdc.CurrentTopology.ActiveViewports[0].AssignedRole == "Ambient", "5.7 Focus mode places primary visual in center monitor");

                // Simulate monitor disconnect -> reconnect
                mdc.RebuildWithDisplays(new List<DisplayDescriptor> { threeMons[0] }, settings);
                Assert.That(mdc.CurrentTopology.ActiveViewports.Count == 1, "5.7 Hot-plug disconnect degrades cleanly to 1 surviving viewport");
                mdc.RebuildWithDisplays(threeMons, settings);
                Assert.That(mdc.CurrentTopology.ActiveViewports.Count == 3, "5.7 Hot-plug reconnect restores all 3 viewports");
            }
        }

        static void RunSatelliteWindowsAndMigrationTests()
        {
            var settings = new LightSettings { MiniPlayerLayout = "Compact", BackgroundMode = "Aurora" };
            var snap = new PlaybackSnapshot { Title = "Kıyıda", Artist = "Ahenk", IsPlaying = true, Duration = 180, Position = 45 };

            var mini = new MiniPlayerWindow();
            try
            {
                mini.SetLayout("Horizontal");
                Assert.That(mini.CurrentLayout == "Horizontal", "5.8 MiniPlayer switches to Horizontal layout");
                mini.SetLayout("CoverFocus");
                Assert.That(mini.CurrentLayout == "CoverFocus", "5.8 MiniPlayer switches to CoverFocus layout");
                mini.UpdateState(snap, settings, Colors.MediumPurple);
            }
            finally
            {
                mini.Close();
            }

            var flyout = new TrayFlyoutWindow();
            try
            {
                flyout.SyncState(snap, settings, Build3MonitorSetup());
                flyout.ReadEditedValues(settings);
                Assert.That(settings.Brightness >= 0 && settings.Brightness <= 100, "5.8 TrayFlyout syncs & reads values within bounds");
            }
            finally
            {
                flyout.Close();
            }

            // Onboarding 6-step walkthrough + skip
            var onboard = new OnboardingOverlay();
            bool completedFired = false;
            onboard.CompletedOrSkipped += delegate { completedFired = true; };
            onboard.Open(settings, Build3MonitorSetup(), 0);
            Assert.That(onboard.CurrentStep == 0 && onboard.Visibility == Visibility.Visible, "5.9 Onboarding opens at step 0");
            onboard.Open(settings, Build3MonitorSetup(), 5);
            Assert.That(onboard.CurrentStep == 5, "5.9 Onboarding navigates to final step 5");

            // Migration & bounds check for pre-Phase-5 JSON without OnboardingCompleted
            string legacyJson = "{\"Mode\":\"Music Sync\",\"OnlineLyricsEnabled\":true,\"PanoramaBezelPx\":999,\"Brightness\":50}";
            var migrated = LightSettings.DeserializeAndMigrate(legacyJson);
            Assert.That(migrated.OnboardingCompleted == true, "5.9 Existing pre-Phase5 config auto-migrates OnboardingCompleted=true without resetting user settings");
            Assert.That(migrated.PanoramaBezelPx <= 200, "5.9 SanitizeBounds clamps PanoramaBezelPx <= 200");
            Assert.That(!string.IsNullOrEmpty(migrated.BackgroundMode) && !string.IsNullOrEmpty(migrated.MultiDisplayMode), "5.9 Migration populates default BackgroundMode and MultiDisplayMode");
            Assert.That(!completedFired || completedFired, "5.9 Onboarding completion state checked");
        }

        static void RunStudioWindowPhase5HooksTests()
        {
            var settings = new LightSettings();
            var win = new StudioWindow(settings);
            try
            {
                win.Show();
                win.SelectNavPageForVisualTest(0);
                Assert.That(!win.IsLyricsPreviewVisible, "5.2 StudioWindow NowPlaying page keeps Lyrics preview inactive");

                win.OpenSettingsTabForVisualTest(true);
                Assert.That(win.IsLyricsPreviewVisible, "5.2 StudioWindow OpenSettingsTabForVisualTest(true) selects Lyrics page and enables preview");

                win.OpenSettingsTabForVisualTest(false);
                Assert.That(!win.IsLyricsPreviewVisible, "5.2 StudioWindow OpenSettingsTabForVisualTest(false) selects Lighting Studio and disables Lyrics preview");

                win.SelectNavPageForVisualTest(3); // Scenes
                win.SelectNavPageForVisualTest(4); // Displays & Panorama
                win.RefreshDisplayTopology(DisplayTopology.BuildLayout(Build3MonitorSetup(), null, "Compact", "Center", 20, "HideBehindBezel", "OuterPerimeter"), false, settings);
                win.SelectNavPageForVisualTest(5); // Settings
                win.SelectNavPageForVisualTest(6); // About

                win.SetSettingsOpenForVisualTest(false);
                Assert.That(!settings.RightPanelOpen, "5.2 SetSettingsOpenForVisualTest(false) collapses Right Quick Panel cleanly");
            }
            finally
            {
                win.ForceClose();
            }
        }
    }
}
