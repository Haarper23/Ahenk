using System;

namespace Ahenk.Services.Audio
{
    internal sealed class FftProcessor
    {
        public const int DefaultFftSize = 2048;

        public readonly int FftSize;
        readonly int halfSize;
        readonly double[] window;
        readonly int[] bitRev;
        readonly double[] cosTable;
        readonly double[] sinTable;
        readonly double[] real;
        readonly double[] imag;
        readonly double[] magnitudes;

        public FftProcessor()
            : this(DefaultFftSize)
        {
        }

        public FftProcessor(int fftSize)
        {
            if (fftSize != 1024 && fftSize != 2048 && fftSize != 4096)
                throw new ArgumentOutOfRangeException("fftSize", "Supported FFT sizes: 1024, 2048, 4096.");

            FftSize = fftSize;
            halfSize = fftSize / 2;
            window = new double[fftSize];
            bitRev = new int[fftSize];
            cosTable = new double[halfSize];
            sinTable = new double[halfSize];
            real = new double[fftSize];
            imag = new double[fftSize];
            magnitudes = new double[halfSize];

            int bits = (int)Math.Round(Math.Log(fftSize, 2));
            for (int i = 0; i < fftSize; i++)
            {
                window[i] = 0.5 * (1.0 - Math.Cos(2.0 * Math.PI * i / (fftSize - 1)));
                int rev = 0;
                int x = i;
                for (int b = 0; b < bits; b++)
                {
                    rev = (rev << 1) | (x & 1);
                    x >>= 1;
                }
                bitRev[i] = rev;
            }

            for (int i = 0; i < halfSize; i++)
            {
                double angle = -2.0 * Math.PI * i / fftSize;
                cosTable[i] = Math.Cos(angle);
                sinTable[i] = Math.Sin(angle);
            }
        }

        public void Compute(float[] monoSamples, int offset, int sampleRate, out double bass, out double mid, out double treble, double[] bands16)
        {
            if (monoSamples == null || monoSamples.Length == 0)
            {
                bass = mid = treble = 0;
                if (bands16 != null) Array.Clear(bands16, 0, bands16.Length);
                return;
            }

            int len = monoSamples.Length;
            // Remove DC offset before windowing so low-frequency bins are not polluted.
            double mean = 0;
            for (int i = 0; i < FftSize; i++)
            {
                int src = (offset + i) % len;
                if (src < 0) src += len;
                float s = monoSamples[src];
                if (!float.IsNaN(s) && !float.IsInfinity(s))
                    mean += s;
            }
            mean /= FftSize;

            for (int i = 0; i < FftSize; i++)
            {
                int src = (offset + i) % len;
                if (src < 0) src += len;
                float s = monoSamples[src];
                double clean = (float.IsNaN(s) || float.IsInfinity(s)) ? 0.0 : (s - mean);
                int dst = bitRev[i];
                // Hann coherent gain compensation factor (2.0).
                real[dst] = clean * window[i] * 2.0;
                imag[dst] = 0.0;
            }

            for (int size = 2; size <= FftSize; size <<= 1)
            {
                int half = size >> 1;
                int step = FftSize / size;
                for (int i = 0; i < FftSize; i += size)
                {
                    int tableIdx = 0;
                    for (int j = 0; j < half; j++)
                    {
                        double cos = cosTable[tableIdx];
                        double sin = sinTable[tableIdx];
                        int k = i + j;
                        int m = k + half;
                        double tRe = real[m] * cos - imag[m] * sin;
                        double tIm = real[m] * sin + imag[m] * cos;
                        real[m] = real[k] - tRe;
                        imag[m] = imag[k] - tIm;
                        real[k] += tRe;
                        imag[k] += tIm;
                        tableIdx += step;
                    }
                }
            }

            double invNorm = 2.0 / FftSize;
            for (int i = 0; i < halfSize; i++)
            {
                double mag = Math.Sqrt(real[i] * real[i] + imag[i] * imag[i]) * invNorm;
                magnitudes[i] = double.IsNaN(mag) || double.IsInfinity(mag) ? 0.0 : mag;
            }

            double sr = sampleRate >= 8000 ? sampleRate : 48000.0;
            double binHz = sr / FftSize;
            double nyquist = sr * 0.5;

            bass = BandRms(20.0, Math.Min(250.0, nyquist), binHz);
            mid = BandRms(250.0, Math.Min(2500.0, nyquist), binHz);
            treble = BandRms(2500.0, Math.Min(12000.0, nyquist), binHz);

            if (bands16 != null && bands16.Length >= 16)
            {
                double minLog = Math.Log(40.0);
                double maxLog = Math.Log(Math.Min(12000.0, nyquist * 0.95));
                for (int b = 0; b < 16; b++)
                {
                    double f0 = Math.Exp(minLog + (maxLog - minLog) * b / 16.0);
                    double f1 = Math.Exp(minLog + (maxLog - minLog) * (b + 1) / 16.0);
                    bands16[b] = BandRms(f0, f1, binHz);
                }
            }
        }

        // Phase-safe multi-channel to mono downmix: prevents out-of-phase L/R cancellation.
        public static void MixChannelsSafeFloat(float[] interleaved, int frames, int channels, float[] dest)
        {
            if (channels <= 1)
            {
                for (int i = 0; i < frames; i++)
                {
                    float s = interleaved[i];
                    dest[i] = (float.IsNaN(s) || float.IsInfinity(s)) ? 0f : s;
                }
                return;
            }

            if (channels == 2)
            {
                for (int i = 0; i < frames; i++)
                {
                    float l = interleaved[i * 2];
                    float r = interleaved[i * 2 + 1];
                    if (float.IsNaN(l) || float.IsInfinity(l)) l = 0f;
                    if (float.IsNaN(r) || float.IsInfinity(r)) r = 0f;
                    float avg = (l + r) * 0.5f;
                    // If opposite polarity cancels energy, preserve dominant envelope with sign of L.
                    if (l * r < 0f && Math.Abs(avg) < (Math.Abs(l) + Math.Abs(r)) * 0.25f)
                    {
                        float rms = (float)Math.Sqrt((l * l + r * r) * 0.5f);
                        dest[i] = l >= 0f ? rms : -rms;
                    }
                    else
                    {
                        dest[i] = avg;
                    }
                }
                return;
            }

            for (int i = 0; i < frames; i++)
            {
                float sum = 0f;
                int baseIdx = i * channels;
                for (int c = 0; c < channels; c++)
                {
                    float s = interleaved[baseIdx + c];
                    if (!float.IsNaN(s) && !float.IsInfinity(s)) sum += s;
                }
                dest[i] = sum / channels;
            }
        }

        double BandRms(double lowHz, double highHz, double binHz)
        {
            if (highHz <= lowHz) return 0.0;
            int startBin = Math.Max(1, (int)Math.Floor(lowHz / binHz));
            int endBin = Math.Min(halfSize - 1, (int)Math.Ceiling(highHz / binHz));
            if (endBin < startBin) endBin = startBin;

            double sumSq = 0.0;
            int count = 0;
            for (int i = startBin; i <= endBin; i++)
            {
                double v = magnitudes[i];
                sumSq += v * v;
                count++;
            }
            return count > 0 ? Math.Sqrt(sumSq / count) : 0.0;
        }
    }
}
