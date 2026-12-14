using System;
using Ahenk.Domain;

namespace Ahenk.Services.Audio
{
    internal sealed class AudioFrame
    {
        public long SequenceNumber;
        public long CaptureTimestampMs;
        public long AnalysisTimestampMs;
        public long SourceGeneration;
        public long CaptureGeneration;
        public uint ActiveProcessId;
        public int AvailableRingSamples;
        public int SampleRate;
        public bool HasSpectrum;
        public AudioSourceType SourceType;
        public AudioAnalysisState AnalysisState;

        public double Peak;
        public double SessionPeak;
        public double Bass;
        public double Mid;
        public double Treble;
        public double Energy;
        public double BassOnset;
        public double FluxOnset;
        public readonly double[] Bands = new double[16];

        public double EstimatedBpm;
        public double BpmConfidence;
        public double BeatPhase;
        public double BeatStrength;
        public bool IsOnset;
        public bool IsBeatLocked;
        public double EnergyTrend;

        public void ResetToSilent(long sequence, long generation, long nowMs, AudioSourceType sourceType)
        {
            ResetToSilent(
                sequence,
                generation,
                nowMs,
                sourceType,
                sourceType == AudioSourceType.Unavailable ? AudioAnalysisState.Unavailable : AudioAnalysisState.Silent);
        }

        public void ResetToSilent(long sequence, long generation, long nowMs, AudioSourceType sourceType, AudioAnalysisState analysisState)
        {
            SequenceNumber = sequence;
            CaptureTimestampMs = nowMs;
            AnalysisTimestampMs = nowMs;
            SourceGeneration = generation;
            CaptureGeneration = 0;
            ActiveProcessId = 0;
            AvailableRingSamples = 0;
            SampleRate = 0;
            HasSpectrum = false;
            SourceType = sourceType;
            AnalysisState = analysisState;
            Peak = SessionPeak = Bass = Mid = Treble = Energy = BassOnset = FluxOnset = 0;
            EstimatedBpm = BpmConfidence = BeatPhase = BeatStrength = EnergyTrend = 0;
            IsOnset = IsBeatLocked = false;
            Array.Clear(Bands, 0, Bands.Length);
        }

        public void CopyFrom(AudioFrame other)
        {
            if (other == null) return;
            SequenceNumber = other.SequenceNumber;
            CaptureTimestampMs = other.CaptureTimestampMs;
            AnalysisTimestampMs = other.AnalysisTimestampMs;
            SourceGeneration = other.SourceGeneration;
            CaptureGeneration = other.CaptureGeneration;
            ActiveProcessId = other.ActiveProcessId;
            AvailableRingSamples = other.AvailableRingSamples;
            SampleRate = other.SampleRate;
            HasSpectrum = other.HasSpectrum;
            SourceType = other.SourceType;
            AnalysisState = other.AnalysisState;
            Peak = other.Peak;
            SessionPeak = other.SessionPeak;
            Bass = other.Bass;
            Mid = other.Mid;
            Treble = other.Treble;
            Energy = other.Energy;
            BassOnset = other.BassOnset;
            FluxOnset = other.FluxOnset;
            EstimatedBpm = other.EstimatedBpm;
            BpmConfidence = other.BpmConfidence;
            BeatPhase = other.BeatPhase;
            BeatStrength = other.BeatStrength;
            IsOnset = other.IsOnset;
            IsBeatLocked = other.IsBeatLocked;
            EnergyTrend = other.EnergyTrend;
            Array.Copy(other.Bands, Bands, 16);
        }
    }
}
