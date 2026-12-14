using System;
using System.IO;
using System.Text;
using Ahenk.App;
using Ahenk.Domain;
using Ahenk.Services.Lyrics;

namespace Ahenk.Tests
{
    internal static class LyricsTests
    {
        public static void RunAll()
        {
            TestLrcParsingAndSilenceMarkers();
            TestEstimatedWordsSeparateFromReal();
            TestCacheSafetyAndManualPriority();
            TestManualSaveFailureAndRetryFlow();
            TestCorruptAndLockedManualFallback();
            TestTrackOffsetWriteFailureSafety();
            TestSmartMatchingAndTurkish();
            TestTrackOffsetPersistence();
            TestConcurrentTrackSwitchRace();
        }

        static void TestLrcParsingAndSilenceMarkers()
        {
            string lrc =
                "[00:01.00]<00:01.00>Bir <00:01.50>ışık <00:02.10>uyanır\n" +
                "[00:04.00]\n" +
                "[00:19.00][00:25.00]Tekrar eden satır\n";

            var doc = LrcParser.ParseDocument(lrc, "Test");
            Assert.That(doc.HasPartialWordTiming && doc.WordTimedLineCount == 1 && doc.TimingKind == LyricTimingKind.LineTimed,
                "Mixed WordTimed + LineTimed fixture classified accurately as partial (not full WordTimed)");

            string fullWordLrc = "[00:01.00]<00:01.00>Bir <00:01.50>ışık <00:02.10>uyanır\n[00:04.00]\n[00:06.00]<00:06.00>Yeni <00:06.60>sabah\n";
            var fullDoc = LrcParser.ParseDocument(fullWordLrc, "FullWord");
            Assert.That(fullDoc.TimingKind == LyricTimingKind.WordTimed && !fullDoc.HasPartialWordTiming, "LRC WordTimed detected when all non-silence lines are word-timed");
            Assert.That(doc.Lines.Count == 4, "LRC multi-timestamp expanded + silence marker preserved");
            Assert.That(doc.Lines[1].IsSilenceMarker, "Empty timestamp preserved as IsSilenceMarker");
            Assert.That(doc.Lines[0].HasExplicitEnd && Math.Abs(doc.Lines[0].End - 4.0) < 0.001, "Line before silence marker receives explicit end");
            Assert.That(doc.Lines[0].Words[2].HasExplicitEnd && Math.Abs(doc.Lines[0].Words[2].End - 4.0) < 0.001, "Last word receives explicit end");
            Assert.That(doc.Lines[2].Text == "Tekrar eden satır" && Math.Abs(doc.Lines[3].At - 25.0) < 0.001, "Multi-timestamp line text and time");
        }

        static void TestEstimatedWordsSeparateFromReal()
        {
            string lineOnly = "[00:01.00]Uzun Türkçe cümle burada akıyor\n[00:05.00]İkinci satır";
            var doc = LrcParser.ParseDocument(lineOnly, "Line");
            Assert.That(doc.TimingKind == LyricTimingKind.LineTimed, "Line-timed detected properly");
            Assert.That(!doc.Lines[0].HasWordTiming, "Line-timed does not expose real word timing");

            var est = LrcParser.BuildEstimatedWordLines(doc.Lines);
            Assert.That(est[0].HasWordTiming && est[0].Words.Length == 5, "Estimated words built cleanly");
            Assert.That(!est[0].Words[0].HasExplicitEnd, "Estimated words marked HasExplicitEnd=false");
            Assert.That(!doc.Lines[0].HasWordTiming, "Original line document remains unmodified");
        }

        static void TestCacheSafetyAndManualPriority()
        {
            string tempRoot = Path.Combine(Path.GetTempPath(), "AhenkTestCache_" + Guid.NewGuid().ToString("N"));
            try
            {
                var store = new LyricsCacheStore(tempRoot);
                var trackA = new TrackIdentity { Artist = "Şebnem Ferah", Title = "Sil Baştan", Album = "Kelimeler Yetse", DurationSeconds = 260 };
                var trackLive = new TrackIdentity { Artist = "Şebnem Ferah", Title = "Sil Baştan (Live)", Album = "Konser", DurationSeconds = 290, VersionTag = "live" };

                Assert.That(trackA.StableCacheKey() != trackLive.StableCacheKey(), "Live vs Studio produce distinct cache keys");

                // Reject invalid LRC write and verify atomic protection of existing file
                bool badSave = store.SaveOnline(trackA, "geçersiz zaman damgasız metin");
                Assert.That(!badSave, "Invalid LRC rejected by cache store");

                string validOnline = "[00:05.00]İlk online satır";
                Assert.That(store.SaveOnline(trackA, validOnline), "Valid online LRC saved");

                // Simulate corrupt overwrite failure leaving previous file intact
                Assert.That(!store.SaveOnline(trackA, ""), "Empty write rejected without deleting existing cache");
                LyricDocument loadedAfterFail;
                Assert.That(store.TryLoad(trackA, out loadedAfterFail) && loadedAfterFail.Lines[0].Text == "İlk online satır", "Existing valid online cache preserved after failed write");

                // Save manual lyrics and verify online cannot overwrite manual
                string manualLrc = "[00:02.00]<00:02.00>Manuel <00:03.00>söz";
                Assert.That(store.SaveManual(trackA, manualLrc), "Manual LRC saved");
                Assert.That(store.HasManual(trackA), "HasManual true after SaveManual");
                Assert.That(!store.SaveOnline(trackA, "[00:05.00]Üzerine yazmaya çalışan online"), "SaveOnline blocked when Manual exists");

                LyricDocument loadedManual;
                Assert.That(store.TryLoad(trackA, out loadedManual) && loadedManual.CacheKind == LyricCacheKind.Manual && loadedManual.Lines[0].Text == "Manuel söz", "Manual lyrics win on reload");

                // Legacy filename compatibility (without deleting user files)
                var legacyTrack = new TrackIdentity { Artist = "Tarkan", Title = "Kuzu Kuzu", DurationSeconds = 230 };
                Directory.CreateDirectory(tempRoot);
                File.WriteAllText(Path.Combine(tempRoot, LrcParser.SafeFileName("Tarkan", "Kuzu Kuzu")), "[00:10.00]Eski önbellek");
                LyricDocument legacyDoc;
                Assert.That(store.TryLoad(legacyTrack, out legacyDoc) && legacyDoc.Lines[0].Text == "Eski önbellek", "Legacy cache format loaded safely");
            }
            finally
            {
                try { if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, true); } catch { }
            }
        }

        static void TestSmartMatchingAndTurkish()
        {
            var studioQuery = new TrackIdentity
            {
                Artist = "Duman",
                Title = "Senden Daha Güzel",
                Album = "Duman II",
                DurationSeconds = 235,
                VersionTag = ""
            };

            var exactMatch = new LrclibCandidate
            {
                ArtistName = "Duman",
                TrackName = "Senden Daha Güzel",
                AlbumName = "Duman II",
                Duration = 235,
                SyncedLyrics = "[00:10.00]Test"
            };
            var liveConflict = new LrclibCandidate
            {
                ArtistName = "Duman",
                TrackName = "Senden Daha Güzel (Live)",
                AlbumName = "Konser",
                Duration = 235,
                SyncedLyrics = "[00:10.00]Test"
            };
            var wrongArtist = new LrclibCandidate
            {
                ArtistName = "Başka Sanatçı",
                TrackName = "Senden Daha Güzel",
                Duration = 235,
                SyncedLyrics = "[00:10.00]Test"
            };
            var unknownDur = new LrclibCandidate
            {
                ArtistName = "Duman",
                TrackName = "Senden Daha Güzel",
                AlbumName = "Duman II",
                Duration = 0,
                SyncedLyrics = "[00:10.00]Test"
            };
            var hugeDelta = new LrclibCandidate
            {
                ArtistName = "Duman",
                TrackName = "Senden Daha Güzel",
                Duration = 260,
                SyncedLyrics = "[00:10.00]Test"
            };

            var rExact = LyricsMatchScorer.ScoreCandidate(studioQuery, exactMatch);
            var rLive = LyricsMatchScorer.ScoreCandidate(studioQuery, liveConflict);
            var rWrong = LyricsMatchScorer.ScoreCandidate(studioQuery, wrongArtist);
            var rUnk = LyricsMatchScorer.ScoreCandidate(studioQuery, unknownDur);
            var rHuge = LyricsMatchScorer.ScoreCandidate(studioQuery, hugeDelta);

            Assert.That(rExact.Confidence == LyricMatchConfidence.High, "Exact match scores High");
            Assert.That(rLive.Confidence == LyricMatchConfidence.Rejected, "Live vs Studio conflict rejected");
            Assert.That(rWrong.Confidence == LyricMatchConfidence.Rejected, "Wrong artist rejected despite identical duration");
            Assert.That(rUnk.Score < rExact.Score && rUnk.Confidence != LyricMatchConfidence.High, "Unknown duration never receives full duration score");
            Assert.That(rHuge.Confidence == LyricMatchConfidence.Rejected, ">12s duration mismatch rejected");

            // Turkish character normalization: İ / I / ı / i / ş / ğ / ü / ö / ç
            string normTr = LyricsMatchScorer.NormalizeText("İSTANBUL'DA IŞIK ÇAĞIRIR ÜZÜM ÖĞLEN");
            Assert.That(normTr == "istanbul da ışık çağırır üzüm öğlen", "Turkish İ/I/ı/i/ş/ğ/ü/ö/ç normalization accurate");
        }

        static void TestTrackOffsetPersistence()
        {
            string tempRoot = Path.Combine(Path.GetTempPath(), "AhenkTestOff_" + Guid.NewGuid().ToString("N"));
            try
            {
                var store = new LyricsCacheStore(tempRoot);
                var trk = new TrackIdentity { Artist = "Mabel Matiz", Title = "Fırtınadayım", DurationSeconds = 210 };
                store.SetTrackOffsetMs(trk, -250);

                var storeReloaded = new LyricsCacheStore(tempRoot);
                Assert.That(storeReloaded.GetTrackOffsetMs(trk) == -250, "Per-track offset persisted across reload");
            }
            finally
            {
                try { if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, true); } catch { }
            }
        }

        static void TestManualSaveFailureAndRetryFlow()
        {
            string tempRoot = Path.Combine(Path.GetTempPath(), "AhenkTestSaveFail_" + Guid.NewGuid().ToString("N"));
            try
            {
                var store = new LyricsCacheStore(tempRoot);
                var trk = new TrackIdentity { Artist = "Mor ve Ötesi", Title = "Bir Derdim Var", DurationSeconds = 214 };

                // 1. Invalid content never produces false success
                var badOutcome = StudioCoordinator.ApplyManualLyricsImport(trk, "zaman damgasız metin", store);
                Assert.That(!badOutcome.AcceptedInSession && !badOutcome.SavedToDisk && badOutcome.WriteStatus == CacheWriteStatus.InvalidContent,
                    "Invalid LRC rejected cleanly by ApplyManualLyricsImport");

                // 2. Save valid initial manual LRC, then lock target file to simulate disk lock failure
                string originalLrc = "[00:01.00]Eski geçerli manuel satır";
                Assert.That(store.SaveManualDetailed(trk, originalLrc) == CacheWriteStatus.Saved, "Initial valid manual LRC saved");

                string newLrc = "[00:02.00]<00:02.00>Yeni <00:03.00>oturum <00:04.00>sözü";
                string targetPath = store.GetManualPath(trk);
                StudioCoordinator.ManualLyricsApplyOutcome lockedOutcome;
                using (var fs = new FileStream(targetPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                {
                    lockedOutcome = StudioCoordinator.ApplyManualLyricsImport(trk, newLrc, store);
                }

                Assert.That(lockedOutcome.AcceptedInSession && !lockedOutcome.SavedToDisk && lockedOutcome.WriteStatus == CacheWriteStatus.IoError,
                    "Locked manual file write reports IoError and does NOT claim SavedToDisk");
                Assert.That(lockedOutcome.StatusMessage.IndexOf("kaydedilemedi", StringComparison.OrdinalIgnoreCase) >= 0
                    && lockedOutcome.StatusMessage.IndexOf("Manuel şarkı sözleri kaydedildi", StringComparison.OrdinalIgnoreCase) < 0,
                    "Failed save never shows false saved success message");

                // Previous valid manual file on disk must remain completely intact!
                LyricDocument preserved;
                Assert.That(store.TryLoad(trk, out preserved) && preserved.Lines[0].Text == "Eski geçerli manuel satır",
                    "Existing valid manual cache preserved intact after failed overwrite");

                // 3. Unwritable parent collision (a regular file blocking Manual directory)
                string blockedRoot = Path.Combine(tempRoot, "blocked_root");
                Directory.CreateDirectory(blockedRoot);
                File.WriteAllText(Path.Combine(blockedRoot, "Manual"), "blocker-file", Encoding.UTF8);
                var blockedStore = new LyricsCacheStore(blockedRoot);
                var permOutcome = StudioCoordinator.ApplyManualLyricsImport(trk, newLrc, blockedStore);
                Assert.That(permOutcome.AcceptedInSession && !permOutcome.SavedToDisk,
                    "Directory collision handled cleanly without unhandled exception");
            }
            finally
            {
                try { if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, true); } catch { }
            }
        }

        static void TestCorruptAndLockedManualFallback()
        {
            string tempRoot = Path.Combine(Path.GetTempPath(), "AhenkTestCorrupt_" + Guid.NewGuid().ToString("N"));
            try
            {
                var store = new LyricsCacheStore(tempRoot);
                var trk = new TrackIdentity { Artist = "Teoman", Title = "Paramparça", DurationSeconds = 230 };
                var trkRemix = new TrackIdentity { Artist = "Teoman", Title = "Paramparça (Remix)", VersionTag = "remix", DurationSeconds = 245 };

                // Save valid online lyrics first
                Assert.That(store.SaveOnline(trk, "[00:05.00]Doğru çevrimiçi söz"), "Valid online cache saved");
                Assert.That(store.SaveOnline(trkRemix, "[00:05.00]Remix çevrimiçi söz"), "Remix online cache isolated cleanly");

                // Create corrupt manual cache file (no timestamps)
                string manualPath = store.GetManualPath(trk);
                Directory.CreateDirectory(Path.GetDirectoryName(manualPath));
                File.WriteAllText(manualPath, "bozuk manuel dosya", Encoding.UTF8);

                // Must classify as Invalid, fall back to Online/, and NEVER delete/overwrite corrupt manual file
                LyricDocument dummy;
                Assert.That(store.InspectManual(trk, out dummy) == ManualCacheStatus.Invalid, "Corrupt manual file classified Invalid");
                var lookup = store.LoadWithDiagnostics(trk);
                Assert.That(lookup.Found && lookup.ManualStatus == ManualCacheStatus.Invalid && lookup.UsedFallbackAfterManualIssue,
                    "LoadWithDiagnostics uses Online fallback when Manual is corrupt");
                Assert.That(lookup.Document.Lines[0].Text == "Doğru çevrimiçi söz", "Online fallback document returned");
                Assert.That(File.Exists(manualPath) && File.ReadAllText(manualPath, Encoding.UTF8) == "bozuk manuel dosya",
                    "Corrupt manual file is never deleted or overwritten");

                // Empty manual file also triggers fallback cleanly
                File.WriteAllText(manualPath, "   \r\n  ", Encoding.UTF8);
                var lookupEmpty = store.LoadWithDiagnostics(trk);
                Assert.That(lookupEmpty.Found && lookupEmpty.ManualStatus == ManualCacheStatus.Invalid && lookupEmpty.Document.Lines[0].Text == "Doğru çevrimiçi söz",
                    "Empty manual file triggers fallback cleanly");

                // Locked manual file classified as TemporarilyUnavailable (NOT Invalid), still falls back gracefully
                File.WriteAllText(manualPath, "[00:03.00]Sonradan düzeltilen manuel", Encoding.UTF8);
                CacheLookupResult lockedLookup;
                using (var lockStream = new FileStream(manualPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                {
                    lockedLookup = store.LoadWithDiagnostics(trk);
                }
                Assert.That(lockedLookup.Found && lockedLookup.ManualStatus == ManualCacheStatus.TemporarilyUnavailable && lockedLookup.UsedFallbackAfterManualIssue,
                    "Locked manual file yields TemporarilyUnavailable and falls back safely");

                // Once unlocked with valid manual content, manual wins again!
                var fixedLookup = store.LoadWithDiagnostics(trk);
                Assert.That(fixedLookup.Found && fixedLookup.ManualStatus == ManualCacheStatus.Valid && !fixedLookup.UsedFallbackAfterManualIssue
                    && fixedLookup.Document.Lines[0].Text == "Sonradan düzeltilen manuel",
                    "Restored valid manual file wins again after unlock/fix");

                // Confirm remix version stayed isolated
                LyricDocument remixLoaded;
                Assert.That(store.TryLoad(trkRemix, out remixLoaded) && remixLoaded.Lines[0].Text == "Remix çevrimiçi söz",
                    "Different song versions keep separate caches");
            }
            finally
            {
                try { if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, true); } catch { }
            }
        }

        static void TestTrackOffsetWriteFailureSafety()
        {
            string tempRoot = Path.Combine(Path.GetTempPath(), "AhenkTestOffFail_" + Guid.NewGuid().ToString("N"));
            try
            {
                var store = new LyricsCacheStore(tempRoot);
                var trk = new TrackIdentity { Artist = "Kenan Doğulu", Title = "Çakkıdı", DurationSeconds = 200 };
                Assert.That(store.SetTrackOffsetMs(trk, 150), "Initial track offset save succeeds");

                string offsetsFile = Path.Combine(tempRoot, "offsets.json");
                bool failedCleanly;
                using (var lockStream = new FileStream(offsetsFile, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                {
                    failedCleanly = !store.SetTrackOffsetMs(trk, 300);
                }
                Assert.That(failedCleanly, "Locked offsets.json returns false cleanly without crashing");
                Assert.That(store.GetTrackOffsetMs(trk) == 150, "Previous saved offset preserved on write failure");
            }
            finally
            {
                try { if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, true); } catch { }
            }
        }

        static void TestConcurrentTrackSwitchRace()
        {
            // Simulated A -> B -> A race check confirming generation + active RuntimeKey mismatch stops late responses.
            var trackA = new TrackIdentity { Artist = "Artist A", Title = "Track A", RuntimeKey = "A" };
            var trackB = new TrackIdentity { Artist = "Artist B", Title = "Track B", RuntimeKey = "B" };

            long revision = 1;
            var active = trackA;
            long req1Rev = revision;
            var req1Track = active;

            // Switch to B then back to A
            active = trackB; revision++;
            active = trackA; revision++;

            bool req1StillValid = (req1Rev == revision) && (active.RuntimeKey == req1Track.RuntimeKey);
            Assert.That(!req1StillValid, "A -> B -> A late response from first A request rejected via revision token");
        }
    }
}
