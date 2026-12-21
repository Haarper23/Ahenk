using System;
using System.Collections.Generic;
using System.IO;
using System.Windows.Media.Imaging;

namespace Ahenk.Tests
{
    // Writes animated GIFs using WPF's built-in GifBitmapEncoder + GIF89a NETSCAPE2.0 infinite loop
    // with cumulative centisecond error diffusion so total animation duration matches exact target FPS
    // (fixing Phase 3.5's constant integer rounding drift: e.g. 4.00s @ 12 FPS -> 400 cs instead of 384 cs).
    internal static class GifAnimationWriter
    {
        public static ushort[] ComputePerFrameDelaysCs(int frameCount, double fps)
        {
            if (frameCount <= 0) return new ushort[0];
            double safeFps = Math.Max(1.0, fps);
            var delays = new ushort[frameCount];
            int accumCs = 0;
            for (int i = 0; i < frameCount; i++)
            {
                int targetCs = (int)Math.Round((i + 1) * 100.0 / safeFps);
                int delta = Math.Max(2, targetCs - accumCs);
                delays[i] = (ushort)delta;
                accumCs += delta;
            }
            return delays;
        }

        public static int SumFrameDelaysCs(byte[] gif)
        {
            if (gif == null || gif.Length < 14) return 0;
            int pos = 13;
            byte lsdPacked = gif[10];
            if ((lsdPacked & 0x80) != 0)
            {
                int gctEntries = 1 << ((lsdPacked & 0x07) + 1);
                pos += gctEntries * 3;
            }
            int totalCs = 0;
            while (pos < gif.Length)
            {
                byte intro = gif[pos];
                if (intro == 0x3B) break;
                if (intro == 0x21)
                {
                    if (pos + 2 >= gif.Length) break;
                    byte label = gif[pos + 1];
                    if (label == 0xF9 && pos + 8 <= gif.Length)
                    {
                        int d = gif[pos + 4] | (gif[pos + 5] << 8);
                        totalCs += d;
                        pos += 8;
                    }
                    else
                    {
                        pos += 2;
                        pos = SkipSubBlocks(gif, pos);
                    }
                }
                else if (intro == 0x2C)
                {
                    if (pos + 10 >= gif.Length) break;
                    byte imgPacked = gif[pos + 9];
                    pos += 10;
                    if ((imgPacked & 0x80) != 0)
                    {
                        int lctEntries = 1 << ((imgPacked & 0x07) + 1);
                        pos += lctEntries * 3;
                    }
                    if (pos < gif.Length)
                    {
                        pos++;
                        pos = SkipSubBlocks(gif, pos);
                    }
                }
                else break;
            }
            return totalCs;
        }

        public static void WriteAnimatedGif(string path, IList<BitmapSource> frames, double fps)
        {
            if (frames == null || frames.Count == 0) return;
            var enc = new GifBitmapEncoder();
            for (int i = 0; i < frames.Count; i++)
                enc.Frames.Add(BitmapFrame.Create(frames[i]));

            byte[] raw;
            using (var ms = new MemoryStream())
            {
                enc.Save(ms);
                raw = ms.ToArray();
            }

            ushort[] perFrameCs = ComputePerFrameDelaysCs(frames.Count, fps);
            byte[] patched = PatchGifAnimationAndLoop(raw, perFrameCs);
            File.WriteAllBytes(path, patched);
        }

        internal static byte[] PatchGifAnimationAndLoop(byte[] gif, ushort[] perFrameCs)
        {
            if (gif == null || gif.Length < 14 || perFrameCs == null || perFrameCs.Length == 0) return gif;

            int pos = 13;
            byte lsdPacked = gif[10];
            if ((lsdPacked & 0x80) != 0)
            {
                int gctEntries = 1 << ((lsdPacked & 0x07) + 1);
                pos += gctEntries * 3;
            }
            if (pos >= gif.Length) return gif;

            var outMs = new MemoryStream(gif.Length + 128);
            outMs.Write(gif, 0, pos);

            // Inject NETSCAPE2.0 application extension for infinite looping
            byte[] netscape = new byte[]
            {
                0x21, 0xFF, 0x0B,
                (byte)'N', (byte)'E', (byte)'T', (byte)'S', (byte)'C', (byte)'A', (byte)'P', (byte)'E', (byte)'2', (byte)'.', (byte)'0',
                0x03, 0x01, 0x00, 0x00, 0x00
            };
            outMs.Write(netscape, 0, netscape.Length);

            bool lastWasGce = false;
            int frameIdx = 0;

            while (pos < gif.Length)
            {
                byte intro = gif[pos];
                if (intro == 0x3B)
                {
                    outMs.WriteByte(0x3B);
                    break;
                }
                else if (intro == 0x21)
                {
                    if (pos + 2 >= gif.Length) break;
                    byte label = gif[pos + 1];
                    if (label == 0xF9 && pos + 8 <= gif.Length)
                    {
                        ushort delay = perFrameCs[Math.Min(frameIdx, perFrameCs.Length - 1)];
                        byte[] gce = new byte[8];
                        Array.Copy(gif, pos, gce, 0, 8);
                        // Force GIF89a Disposal Method 2 (Restore to Background) so frames never accumulate/ghost
                        gce[3] = (byte)((gce[3] & ~0x1C) | 0x08);
                        gce[4] = (byte)(delay & 0xFF);
                        gce[5] = (byte)((delay >> 8) & 0xFF);
                        outMs.Write(gce, 0, 8);
                        pos += 8;
                        lastWasGce = true;
                    }
                    else
                    {
                        int start = pos;
                        pos += 2;
                        pos = SkipSubBlocks(gif, pos);
                        outMs.Write(gif, start, pos - start);
                        lastWasGce = false;
                    }
                }
                else if (intro == 0x2C)
                {
                    if (!lastWasGce)
                    {
                        ushort delay = perFrameCs[Math.Min(frameIdx, perFrameCs.Length - 1)];
                        byte[] gce = new byte[] { 0x21, 0xF9, 0x04, 0x08, (byte)(delay & 0xFF), (byte)((delay >> 8) & 0xFF), 0x00, 0x00 };
                        outMs.Write(gce, 0, 8);
                    }
                    lastWasGce = false;
                    frameIdx++;

                    int start = pos;
                    if (pos + 10 >= gif.Length) break;
                    byte imgPacked = gif[pos + 9];
                    pos += 10;
                    if ((imgPacked & 0x80) != 0)
                    {
                        int lctEntries = 1 << ((imgPacked & 0x07) + 1);
                        pos += lctEntries * 3;
                    }
                    if (pos < gif.Length)
                    {
                        pos++;
                        pos = SkipSubBlocks(gif, pos);
                    }
                    outMs.Write(gif, start, pos - start);
                }
                else
                {
                    outMs.Write(gif, pos, gif.Length - pos);
                    break;
                }
            }

            return outMs.ToArray();
        }

        static int SkipSubBlocks(byte[] data, int pos)
        {
            while (pos < data.Length)
            {
                int sz = data[pos++];
                if (sz == 0) break;
                pos += sz;
                if (pos > data.Length) { pos = data.Length; break; }
            }
            return pos;
        }
    }
}
