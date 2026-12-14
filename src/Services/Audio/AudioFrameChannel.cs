using System;
using System.Threading;

namespace Ahenk.Services.Audio
{
    // Wait-free bounded-retry 3-slot seqlock channel so readers never observe torn/mixed AudioFrame fields or Bands[].
    internal sealed class AudioFrameChannel
    {
        readonly AudioFrame[] slots = new[] { new AudioFrame(), new AudioFrame(), new AudioFrame() };
        readonly long[] slotVersions = new long[3];
        int publishedIndex;
        int nextWriteIndex = 1;

        // Deterministic test hook executed between CopyFrom and post-read version check.
        internal Action TestBeforeReadCheckHook { get; set; }

        public AudioFrame BeginWrite(out int slotIdx)
        {
            slotIdx = nextWriteIndex;
            nextWriteIndex = (nextWriteIndex + 1) % 3;
            Interlocked.Increment(ref slotVersions[slotIdx]); // odd = write in progress
            Thread.MemoryBarrier();
            return slots[slotIdx];
        }

        public void EndWrite(int slotIdx)
        {
            Thread.MemoryBarrier();
            Interlocked.Increment(ref slotVersions[slotIdx]); // even = committed stable frame
            Thread.VolatileWrite(ref publishedIndex, slotIdx);
        }

        public bool TryRead(AudioFrame target)
        {
            return TryRead(target, 6);
        }

        public bool TryRead(AudioFrame target, int maxRetries)
        {
            if (target == null) return false;
            if (maxRetries < 1) maxRetries = 1;

            for (int attempt = 0; attempt < maxRetries; attempt++)
            {
                int idx = Thread.VolatileRead(ref publishedIndex);
                long v1 = Interlocked.Read(ref slotVersions[idx]);
                if ((v1 & 1L) != 0)
                {
                    Thread.SpinWait(8);
                    continue;
                }

                Thread.MemoryBarrier();
                target.CopyFrom(slots[idx]);

                var hook = TestBeforeReadCheckHook;
                if (hook != null) hook();

                Thread.MemoryBarrier();
                long v2 = Interlocked.Read(ref slotVersions[idx]);
                if (v1 == v2 && (v2 & 1L) == 0)
                    return true;

                Thread.SpinWait(8);
            }

            return false;
        }
    }
}
