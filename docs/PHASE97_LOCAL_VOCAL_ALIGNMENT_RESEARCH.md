# AHENK — Phase 9.7 Local Vocal Alignment Feasibility Research

## 1. Fundamental Signal Limit of Zero-Dependency WASAPI Loopback
AHENK captures mixed stereo output (process loopback or default endpoint loopback) via `AudioSpectrumService` + `FftProcessor` + `BeatTracker`.
- Drums (kick/snare), piano attacks, and guitars produce broad spectral flux across `300 Hz–3.4 kHz` vocal bands.
- **Conclusion:** Raw stereo energy or mid-band FFT alone **cannot** reliably identify phoneme or word boundaries. Forcing word onset alignment directly onto beat impulses or mid-band transients degrades vocal accuracy; AHENK strictly limits optional beat-grid influence in `WordTimingEstimator` to `<= 12%` only when `bpmConfidence >= 0.70`, and disables audio refinement during Spotify Connect remote playback or unavailable signals.

## 2. AI Forced Alignment & Source Separation Alternatives (Reference Feasibility)
*Note: AHENK `0.9.7` keeps **zero external production dependencies** and downloads **no** runtime AI models. Figures below are engineering order-of-magnitude reference estimates (NOT hardware-benchmarked in this session).*

| Stack Alternative | Function | Typical Model Footprint | CPU vs GPU (Windows x64) | AMD RX 9070 XT Compatibility | Latency / Real-Time Fit | License & Risk Notes |
|---|---|---|---|---|---|---|
| **whisper.cpp (`ggml` + Vulkan / DirectML)** | Local ASR / word timestamps | ~75 MB (`tiny`) – ~1.5 GB (`medium`) quantized | Moderate CPU; GPU strongly preferred | Vulkan / DirectML supported on RDNA4 (needs driver verification) | Sliding window (`1–4s` chunk lag); offline prefetch works better for local files than live streaming | MIT; streaming Spotify captures miss future lookahead & face polyphonic music bleed |
| **ONNX Runtime + DirectML + Demucs (HTDemucs) + CTC/Wav2Vec2 Forced Aligner** | Vocal isolation + exact LRC text forced alignment | ~160–400 MB combined (`fp16` ONNX) | Requires ~1.5–3 GB VRAM for smooth background separation | DirectML executes on AMD RX 9070 XT without CUDA | Real-time separation adds buffering latency; best suited as an asynchronous background worker for local audio files | Demucs (MIT), Wav2Vec2 models vary (check per-checkpoint Apache-2.0/CC-BY licenses) |
| **Vosk / Sherpa-ONNX (Zipformer/CTC)** | Lightweight streaming CPU ASR | ~40–120 MB per language (`tr` + `en` separate) | Runs on multi-core CPU (`~1–2 GB RAM`) | N/A (CPU / DirectML optional) | Low streaming latency (~150–400 ms), weak accuracy inside loud music without vocal isolation | Apache-2.0; requires separate Turkish (`tr`) + English (`en`) models or bilingual Whisper |

## 3. Turkish & English Considerations
- Agglutinative Turkish morphology produces long words where phonetic CTC forced alignment (`text known` + `vocal track isolated`) outperforms open-vocabulary ASR (`Whisper`) on spelling and timing stability.
- English tracks benefit similarly from known-lyric CTC forced alignment once vocals are separated cleanly.

## 4. Privacy, Commercial & Integration Recommendation for Phase 9.8+
- **Privacy:** Local inference avoids sending user audio to external servers (zero cloud transcription fees and zero audio exfiltration). However, Windows loopback of third-party apps must remain strictly ephemeral in RAM (no disk recording).
- **Recommended Path:** Keep `0.9.7` zero-dependency core for instant startup (~288 MB WS) and distribute any future local ONNX/DirectML forced aligner only as an **opt-in downloadable add-on** targeting local files first, gated behind explicit user opt-in and AMD DirectML testing.
- **Current Claim Status:** AI-based local vocal alignment is **NOT IMPLEMENTED** and **NOT VERIFIED** on hardware; `WordTimingEstimator 2.0` (`EstimatedWord`) continues to be labeled distinctly from native word timing (`WordTimed`).
