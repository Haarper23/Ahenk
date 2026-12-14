using System;

namespace Ahenk.Services.Audio
{
    internal sealed class BeatTracker
    {
        const double SampleHz = 50.0;
        const int HistoryLength = 300; // 6.0 seconds at 50 Hz
        const double MinBpm = 60.0;
        const double MaxBpm = 200.0;

        readonly double[] onsetHistory = new double[HistoryLength];
        readonly double[] energyHistory = new double[HistoryLength];
        int writeIdx;
        int filled;
        double sampleAccum;

        double prevEnergy;
        double avgEnergy;
        double prevOnsetSample;
        double estimatedBpm;
        double confidence;
        double beatPhase;
        double beatStrength;
        double energyTrend;
        double silenceSec;
        int tempoEvalCounter;

        public double EstimatedBpm { get { return estimatedBpm; } }
        public double BpmConfidence { get { return confidence; } }
        public double BeatPhase { get { return beatPhase; } }
        public double BeatStrength { get { return beatStrength; } }
        public bool IsBeatLocked { get { return confidence >= 0.52 && estimatedBpm >= MinBpm && estimatedBpm <= MaxBpm; } }
        public double EnergyTrend { get { return energyTrend; } }

        public void Reset()
        {
            Array.Clear(onsetHistory, 0, HistoryLength);
            Array.Clear(energyHistory, 0, HistoryLength);
            writeIdx = 0;
            filled = 0;
            sampleAccum = 0;
            prevEnergy = 0;
            avgEnergy = 0;
            prevOnsetSample = 0;
            estimatedBpm = 0;
            confidence = 0;
            beatPhase = 0;
            beatStrength = 0;
            energyTrend = 0;
            silenceSec = 0;
            tempoEvalCounter = 0;
        }

        public void Update(double dt, double bassOnset, double fluxOnset, double energy, bool isOnsetEvent)
        {
            double safeDt = Math.Max(0.001, Math.Min(0.25, dt));

            if (energy < 0.01 && bassOnset < 0.02 && fluxOnset < 0.02)
            {
                silenceSec += safeDt;
                if (silenceSec > 1.2)
                    confidence *= Math.Exp(-safeDt / 0.85);
            }
            else
            {
                silenceSec = 0;
            }

            double deltaEnergy = Math.Max(0, energy - prevEnergy);
            prevEnergy = energy;
            avgEnergy += (energy - avgEnergy) * (1.0 - Math.Exp(-safeDt / 1.8));
            energyTrend = Math.Max(-1.0, Math.Min(1.0, (energy - avgEnergy) * 2.5));

            double onsetImpulse = Math.Max(bassOnset * 0.85 + fluxOnset * 0.45, deltaEnergy * 2.2);
            if (isOnsetEvent) onsetImpulse = Math.Max(onsetImpulse, 0.85);

            // Accumulate at ~50 Hz into the onset ring buffer.
            sampleAccum += safeDt;
            double stepSec = 1.0 / SampleHz;
            while (sampleAccum >= stepSec)
            {
                sampleAccum -= stepSec;
                double shaped = Math.Max(onsetImpulse, prevOnsetSample * 0.50);
                prevOnsetSample = onsetImpulse;
                onsetHistory[writeIdx] = shaped;
                energyHistory[writeIdx] = energy;
                writeIdx = (writeIdx + 1) % HistoryLength;
                if (filled < HistoryLength) filled++;
                onsetImpulse *= 0.45;

                tempoEvalCounter++;
                if (tempoEvalCounter >= 12 && filled >= 120) // evaluate every ~0.24s once 2.4s history exists
                {
                    tempoEvalCounter = 0;
                    EvaluateTempo();
                }
            }

            // Advance beat phase only when locked; otherwise keep strength tied to actual onsets.
            if (IsBeatLocked && silenceSec < 0.6)
            {
                double beatsPerSec = estimatedBpm / 60.0;
                beatPhase = (beatPhase + safeDt * beatsPerSec) % 1.0;
                if (isOnsetEvent && bassOnset > 0.45)
                {
                    // Gentle phase nudging toward real kick onset without hard snapping on noise.
                    double phaseErr = beatPhase > 0.5 ? beatPhase - 1.0 : beatPhase;
                    beatPhase = (beatPhase - phaseErr * 0.22 + 1.0) % 1.0;
                }
                double phasePulse = Math.Exp(-Math.Min(beatPhase, 1.0 - beatPhase) * 10.0);
                beatStrength = Math.Max(bassOnset, phasePulse * confidence);
            }
            else
            {
                beatStrength = bassOnset;
            }
        }

        void EvaluateTempo()
        {
            if (silenceSec > 1.2)
            {
                confidence *= 0.7;
                return;
            }

            // Check signal variance to avoid locking on flat silence or steady white noise.
            double mean = 0;
            for (int i = 0; i < filled; i++) mean += onsetHistory[i];
            mean /= filled;

            double variance = 0;
            for (int i = 0; i < filled; i++)
            {
                double d = onsetHistory[i] - mean;
                variance += d * d;
            }
            variance /= filled;
            if (variance < 0.0025)
            {
                confidence *= 0.75;
                return;
            }

            int minLag = (int)Math.Floor(SampleHz * 60.0 / MaxBpm); // lag for 200 BPM = 15
            int maxLag = Math.Min(filled / 2, (int)Math.Ceiling(SampleHz * 60.0 / MinBpm)); // lag for 60 BPM = 50
            if (maxLag <= minLag) return;

            double bestScore = 0;
            double secondScore = 0;
            int bestLag = 0;
            double totalScore = 0;
            int lagCount = 0;

            for (int lag = minLag; lag <= maxLag; lag++)
            {
                double ac = Autocorrelation(lag, mean);
                // Mild comb reinforcement from 2x period to disambiguate half-time/double-time.
                double doubleAc = (lag * 2 < filled / 2) ? Autocorrelation(lag * 2, mean) * 0.35 : 0;
                double score = Math.Max(0, ac + doubleAc);

                totalScore += score;
                lagCount++;

                if (score > bestScore)
                {
                    secondScore = bestScore;
                    bestScore = score;
                    bestLag = lag;
                }
                else if (score > secondScore)
                {
                    secondScore = score;
                }
            }

            if (bestLag <= 0 || totalScore <= 1e-6)
            {
                confidence *= 0.8;
                return;
            }

            // Parabolic interpolation around bestLag for sub-sample BPM precision.
            double refinedLag = bestLag;
            if (bestLag > minLag && bestLag < maxLag)
            {
                double y0 = Math.Max(0, Autocorrelation(bestLag - 1, mean));
                double y1 = Math.Max(0, Autocorrelation(bestLag, mean));
                double y2 = Math.Max(0, Autocorrelation(bestLag + 1, mean));
                double denom = y0 - 2.0 * y1 + y2;
                if (Math.Abs(denom) > 1e-9)
                {
                    double shift = 0.5 * (y0 - y2) / denom;
                    if (shift > -0.5 && shift < 0.5)
                        refinedLag += shift;
                }
            }

            double candidateBpm = 60.0 * SampleHz / refinedLag;
            double primaryAc = Autocorrelation(bestLag, mean);

            // Half-time / double-time disambiguation:
            // At true 128 BPM (lag~23), lag*2 (~47) also correlates, whereas at true 64 BPM (lag~47), lag/2 (~23) has zero/negative correlation.
            if (candidateBpm < 80.0 && bestLag / 2 >= minLag)
            {
                double dblAc = Math.Max(
                    Autocorrelation(bestLag / 2, mean),
                    bestLag / 2 + 1 <= maxLag ? Autocorrelation(bestLag / 2 + 1, mean) : 0);
                if (dblAc > 0.45 && dblAc >= primaryAc * 0.65)
                {
                    int halfLag = bestLag / 2;
                    if (halfLag + 1 <= maxLag && Autocorrelation(halfLag + 1, mean) > Autocorrelation(halfLag, mean))
                        halfLag++;
                    candidateBpm = 60.0 * SampleHz / halfLag;
                    primaryAc = dblAc;
                }
            }
            else if (candidateBpm > 185.0 && bestLag * 2 <= maxLag)
            {
                double halfAc = Autocorrelation(bestLag * 2, mean);
                if (halfAc > primaryAc * 0.92)
                {
                    candidateBpm *= 0.5;
                    primaryAc = halfAc;
                }
            }

            double avgScore = totalScore / Math.Max(1, lagCount);
            double peakRatio = bestScore / Math.Max(1e-6, avgScore);
            double ratioConf = Math.Max(0, Math.Min(1.0, (peakRatio - 1.40) / 2.2));
            double strengthConf = Math.Max(0, Math.Min(1.0, (primaryAc - 0.38) / 0.45));
            double rawConf = ratioConf * strengthConf;

            if (estimatedBpm <= 0 || confidence < 0.25)
            {
                estimatedBpm = candidateBpm;
                confidence = rawConf;
            }
            else
            {
                double bpmDiff = Math.Abs(candidateBpm - estimatedBpm);
                if (bpmDiff < 5.0)
                {
                    estimatedBpm = estimatedBpm * 0.72 + candidateBpm * 0.28;
                    confidence = confidence * 0.55 + rawConf * 0.45;
                }
                else if (rawConf > confidence + 0.15)
                {
                    estimatedBpm = candidateBpm;
                    confidence = rawConf * 0.8;
                }
                else
                {
                    confidence = confidence * 0.85 + rawConf * 0.15;
                }
            }
        }

        double Autocorrelation(int lag, double mean)
        {
            int n = filled - lag;
            if (n <= 10) return 0;

            double sum = 0;
            double normA = 0;
            double normB = 0;
            int start = (writeIdx - filled + HistoryLength) % HistoryLength;

            for (int i = 0; i < n; i++)
            {
                double a = onsetHistory[(start + i) % HistoryLength] - mean;
                double b = onsetHistory[(start + i + lag) % HistoryLength] - mean;
                sum += a * b;
                normA += a * a;
                normB += b * b;
            }

            double denom = Math.Sqrt(normA * normB);
            return denom > 1e-9 ? sum / denom : 0;
        }
    }
}
