using System;
using Ahenk.Services.Media;

namespace Ahenk.Tests
{
    internal static class PlaybackClockTests
    {
        public static void RunAll()
        {
            TestLongSimulations();
            TestPauseResumeAndSeek();
            TestTrackChangeRepeatAndStaleGeneration();
            TestDriftCorrectionAndOffsets();
            TestNegativeCorrection();
        }

        static void TestNegativeCorrection()
        {
            foreach (double speed in new[] { 0.5, 1.0, 2.0 })
            {
                double t = 0;
                var clock = new PlaybackClock(delegate { return t; });
                var utc = DateTime.UtcNow;
                clock.SyncExternal(1, 10, utc, utc, true, speed, 180);
                clock.SyncExternal(1, 9.6, utc, utc, true, speed, 180);
                double previous = clock.GetPosition(), worst = 0;
                for (int i = 1; i <= 600; i++)
                {
                    t = i / 60.0;
                    double current = clock.GetPosition();
                    worst = Math.Min(worst, current - previous);
                    previous = current;
                }
                Assert.Near(worst, 0, 1e-8, "Negative correction never rewinds at " + speed);
                Assert.Near(previous, 9.6 + t * speed, 0.002, "Correction converges at " + speed);
            }
        }

        static void TestLongSimulations()
        {
            int[] durationsMin = new[] { 10, 30, 60 };
            for (int d = 0; d < durationsMin.Length; d++)
            {
                double simTime = 0;
                var clock = new PlaybackClock(delegate { return simTime; });
                double totalSec = durationsMin[d] * 60.0;
                clock.ResetForTrack("long_" + durationsMin[d], totalSec, 1);

                var baseUtc = new DateTimeOffset(2026, 12, 12, 12, 0, 0, TimeSpan.Zero);
                clock.SyncExternal(1, 0, baseUtc, baseUtc, true, 1.0, totalSec);

                // Simulate irregular 700ms updates across full duration
                for (double t = 0.7; t < totalSec; t += 0.7)
                {
                    simTime = t;
                    clock.SyncExternal(1, t, baseUtc.AddSeconds(t), baseUtc.AddSeconds(t), true, 1.0, totalSec);
                }
                simTime = totalSec - 1.0;
                Assert.Near(clock.GetPosition(), totalSec - 1.0, 0.05, durationsMin[d] + " min playback simulation accurate");
            }
        }

        static void TestPauseResumeAndSeek()
        {
            double simTime = 10.0;
            var clock = new PlaybackClock(delegate { return simTime; });
            var baseUtc = new DateTimeOffset(2026, 12, 12, 12, 0, 0, TimeSpan.Zero);

            clock.ResetForTrack("track1", 200, 1);
            clock.SyncExternal(1, 15.0, baseUtc, baseUtc, true, 1.0, 200);
            simTime = 15.0; // +5s elapsed
            Assert.Near(clock.GetPosition(), 20.0, 0.01, "Playback advances monotonically with Stopwatch");

            clock.Pause();
            simTime = 30.0; // 15s passes while paused
            Assert.Near(clock.GetPosition(), 20.0, 0.01, "Position stays frozen while paused");

            clock.Resume();
            Assert.Near(clock.GetPosition(), 20.0, 0.01, "Resume starts cleanly without jump");
            simTime = 33.5;
            Assert.Near(clock.GetPosition(), 23.5, 0.01, "Resume advances smoothly");

            // Seek forward & backward
            clock.SyncExternal(1, 90.0, baseUtc, baseUtc, true, 1.0, 200);
            Assert.Near(clock.GetPosition(), 90.0, 0.01, "Seek forward snaps immediately");

            clock.SyncExternal(1, 12.0, baseUtc, baseUtc, true, 1.0, 200);
            Assert.Near(clock.GetPosition(), 12.0, 0.01, "Seek backward snaps immediately");
        }

        static void TestTrackChangeRepeatAndStaleGeneration()
        {
            double simTime = 0;
            var clock = new PlaybackClock(delegate { return simTime; });
            var baseUtc = new DateTimeOffset(2026, 12, 12, 12, 0, 0, TimeSpan.Zero);

            clock.ResetForTrack("A", 180, 1);
            clock.SyncExternal(1, 40.0, baseUtc, baseUtc, true, 1.0, 180);
            Assert.Near(clock.GetPosition(), 40.0, 0.01, "Track A active at 40s");

            // Switch to Track B (generation 2)
            clock.ResetForTrack("B", 220, 2);
            Assert.Near(clock.GetPosition(), 0.0, 0.001, "Track change resets position to 0");

            // Stale event from generation 1 must be rejected!
            bool accepted = clock.SyncExternal(1, 120.0, baseUtc, baseUtc, true, 1.0, 180);
            Assert.That(!accepted, "Stale session generation event rejected");
            Assert.Near(clock.GetPosition(), 0.0, 0.001, "Track B position unaffected by stale Track A event");

            // Repeat same track back to 0
            clock.SyncExternal(2, 50.0, baseUtc, baseUtc, true, 1.0, 220);
            clock.SyncExternal(2, 0.0, baseUtc, baseUtc, true, 1.0, 220);
            Assert.Near(clock.GetPosition(), 0.0, 0.001, "Song repeat resets cleanly to 0");
        }

        static void TestDriftCorrectionAndOffsets()
        {
            double simTime = 0;
            var clock = new PlaybackClock(delegate { return simTime; });
            var baseUtc = new DateTimeOffset(2026, 12, 12, 12, 0, 0, TimeSpan.Zero);

            clock.ResetForTrack("D", 200, 1);
            clock.SyncExternal(1, 10.0, baseUtc, baseUtc, true, 1.0, 200);

            // Inject 0.15s small drift (>35ms deadband, <=450ms seek threshold)
            clock.SyncExternal(1, 10.15, baseUtc, baseUtc, true, 1.0, 200);
            double immediate = clock.GetPosition();
            Assert.That(immediate < 10.05, "Small drift does not snap abruptly on the same frame");

            simTime = 1.5;
            Assert.Near(clock.GetPosition(), 11.65, 0.02, "Small drift converges smoothly over time");

            // Separate global (e.g., Bluetooth -180ms) and track-specific (+50ms) offsets
            double lyricTime = clock.GetLyricTime(-180, 50);
            Assert.Near(lyricTime, clock.GetPosition() - 0.13, 0.001, "Global and per-track offsets combine accurately");
        }
    }
}
