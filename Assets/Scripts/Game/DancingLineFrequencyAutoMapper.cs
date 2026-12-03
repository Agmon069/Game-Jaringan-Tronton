using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace DiepMultiplayer
{
    /// <summary>
    /// Full A/B/C/D Music Auto-Mapper for Dancing Line:
    /// A. Beat Detection (Kick / Snare / Hi-Hat onsets)
    /// B. BPM Detection (Tempo -> moveSpeed and turn spacing)
    /// C. Energy Detection (Intro / Verse / Chorus / Drop intensity sections)
    /// D. Frequency Analysis (Low / Mid / High spectral variations)
    /// Generates non-zigzag 4-way non-overlapping tracks across the entire song duration.
    /// </summary>
    public static class DancingLineFrequencyAutoMapper
    {
        public struct AutoMapResult
        {
            public float estimatedBpm;
            public float firstBeatOffset;
            public float trackDuration;
            public float recommendedMoveSpeed;
            public List<float> turnTimestamps;
            public List<int> segmentDirections; // count = turnTimestamps.Count + 1 (0:+Z, 1:+X, 2:-Z, 3:-X)
            public List<int> turnFrequencyBands; // 0:Low/Bass, 1:Mid/Vocal, 2:High/HiHat
            public List<int> turnBeatTriggers;   // 0:Kick, 1:Snare, 2:HiHat
            public List<int> turnSections;       // 0:Intro, 1:Verse, 2:Chorus, 3:Drop
            public List<float> beatEnergies;
        }

        private struct TrackRect
        {
            public float minX, maxX, minZ, maxZ;
        }

        private const int FftSize = 1024;
        private const int HopSize = 512;

        /// <summary>
        /// Analyzes a WAV file directly from disk across its full length (when maxPlayDuration <= 0).
        /// </summary>
        public static bool AnalyzeWavIntoEntry(string wavPath, DancingLineSongEntry entry, float maxPlayDuration = 0f)
        {
            if (entry == null || string.IsNullOrEmpty(wavPath) || !File.Exists(wavPath))
                return false;

            float readLimit = maxPlayDuration > 0f ? maxPlayDuration + 4f : 600f;
            if (!ReadWavMonoSamples(wavPath, readLimit, out float[] monoSamples, out int sampleRate, out float totalFileDuration))
                return false;

            float targetDur = maxPlayDuration > 0f
                ? Mathf.Clamp(totalFileDuration - 1.5f, 20f, maxPlayDuration)
                : Mathf.Max(20f, totalFileDuration - 1.5f);

            AutoMapResult result = BuildAutoMapFromMonoPcm(monoSamples, sampleRate, targetDur);

            entry.bpm = result.estimatedBpm;
            entry.firstBeatOffset = result.firstBeatOffset;
            entry.trackDurationSeconds = result.trackDuration;
            entry.moveSpeed = result.recommendedMoveSpeed;
            entry.useFrequencyAutoMap = true;
            entry.turnTimestamps = result.turnTimestamps;
            entry.turnDirections = result.segmentDirections;
            entry.turnFrequencyBands = result.turnFrequencyBands;
            entry.turnBeatTriggers = result.turnBeatTriggers;
            entry.turnSections = result.turnSections;
            entry.beatEnergies = result.beatEnergies;
            return true;
        }

        /// <summary>
        /// Runtime auto-mapper fallback for decompressed AudioClips across full clip duration.
        /// </summary>
        public static bool AnalyzeAudioClipIntoEntry(AudioClip clip, DancingLineSongEntry entry, float maxPlayDuration = 0f)
        {
            if (clip == null || entry == null || clip.loadType != AudioClipLoadType.DecompressOnLoad)
                return false;

            int sampleRate = clip.frequency;
            int channels = Mathf.Max(1, clip.channels);
            float analyzeSec = maxPlayDuration > 0f ? Mathf.Min(clip.length, maxPlayDuration + 2f) : clip.length;
            int frameCount = Mathf.Min(clip.samples, Mathf.CeilToInt(analyzeSec * sampleRate));
            if (frameCount < FftSize * 2) return false;

            float[] interleaved = new float[frameCount * channels];
            if (!clip.GetData(interleaved, 0))
                return false;

            float[] mono = new float[frameCount];
            for (int i = 0; i < frameCount; i++)
            {
                float sum = 0f;
                int baseIdx = i * channels;
                for (int c = 0; c < channels; c++) sum += interleaved[baseIdx + c];
                mono[i] = sum / channels;
            }

            float targetDur = maxPlayDuration > 0f
                ? Mathf.Clamp(clip.length - 1.5f, 20f, maxPlayDuration)
                : Mathf.Max(20f, clip.length - 1.5f);

            AutoMapResult result = BuildAutoMapFromMonoPcm(mono, sampleRate, targetDur);

            entry.bpm = result.estimatedBpm;
            entry.firstBeatOffset = result.firstBeatOffset;
            entry.trackDurationSeconds = result.trackDuration;
            entry.moveSpeed = result.recommendedMoveSpeed;
            entry.useFrequencyAutoMap = true;
            entry.turnTimestamps = result.turnTimestamps;
            entry.turnDirections = result.segmentDirections;
            entry.turnFrequencyBands = result.turnFrequencyBands;
            entry.turnBeatTriggers = result.turnBeatTriggers;
            entry.turnSections = result.turnSections;
            entry.beatEnergies = result.beatEnergies;
            return true;
        }

        /// <summary>
        /// Ensures an entry always has valid 4-directional non-zigzag metadata matching turnTimestamps.
        /// </summary>
        public static void EnsureNonZigZagDirections(DancingLineSongEntry entry)
        {
            if (entry == null) return;
            if (entry.turnTimestamps == null) entry.turnTimestamps = new List<float>();

            int requiredSegments = entry.turnTimestamps.Count + 1;
            bool alreadyValid = entry.turnDirections != null && entry.turnDirections.Count == requiredSegments && !IsPurelyAlternatingTwoDirs(entry.turnDirections);
            if (alreadyValid) return;

            float speed = entry.moveSpeed > 2f ? entry.moveSpeed : 14f;
            float duration = entry.trackDurationSeconds > 10f ? entry.trackDurationSeconds : 95f;

            int n = entry.turnTimestamps.Count;
            List<int> bands = new List<int>(n);
            List<int> triggers = new List<int>(n);
            List<int> sections = new List<int>(n);
            List<float> energies = new List<float>(n);
            for (int i = 0; i < n; i++)
            {
                float progress = entry.turnTimestamps[i] / Mathf.Max(1f, duration);
                int sec = progress < 0.15f ? 0 : (progress > 0.45f && progress < 0.85f ? 2 : 1);
                bands.Add(i % 3);
                triggers.Add(i % 3);
                sections.Add(sec);
                energies.Add(0.55f);
            }

            SolveFullSong4WayPath(
                entry.turnTimestamps, bands, triggers, sections, energies, speed, duration,
                out List<float> fTurns, out List<int> fDirs, out List<int> fBands,
                out List<int> fTrigs, out List<int> fSecs, out List<float> fEners
            );

            entry.turnTimestamps = fTurns;
            entry.turnDirections = fDirs;
            entry.turnFrequencyBands = fBands;
            entry.turnBeatTriggers = fTrigs;
            entry.turnSections = fSecs;
            entry.beatEnergies = fEners;
        }

        private static bool IsPurelyAlternatingTwoDirs(List<int> dirs)
        {
            if (dirs == null || dirs.Count < 4) return false;
            for (int i = 0; i < dirs.Count; i++)
            {
                if (dirs[i] != (i % 2)) return false;
            }
            return true;
        }

        /// <summary>
        /// Runs full A (Beat), B (BPM), C (Energy), D (Frequency) analysis across all mono PCM samples.
        /// </summary>
        public static AutoMapResult BuildAutoMapFromMonoPcm(float[] mono, int sampleRate, float trackDuration)
        {
            int frameCount = Mathf.Max(0, (mono.Length - FftSize) / HopSize);
            float hopSeconds = (float)HopSize / Mathf.Max(8000, sampleRate);
            float binHz = (float)sampleRate / FftSize;

            // Band bin boundaries
            int kickStart = Mathf.Max(1, Mathf.FloorToInt(25f / binHz));
            int kickEnd = Mathf.Max(kickStart + 1, Mathf.FloorToInt(150f / binHz));
            int lowEnd = Mathf.Max(kickEnd + 1, Mathf.FloorToInt(250f / binHz));
            int snareEnd = Mathf.Max(lowEnd + 1, Mathf.FloorToInt(1400f / binHz));
            int midEnd = Mathf.Max(snareEnd + 1, Mathf.FloorToInt(2000f / binHz));
            int snapStart = Mathf.Max(midEnd + 1, Mathf.FloorToInt(2200f / binHz));
            int snapEnd = Mathf.Max(snapStart + 1, Mathf.FloorToInt(4500f / binHz));
            int highEnd = Mathf.Min(FftSize / 2 - 1, Mathf.FloorToInt(10000f / binHz));

            float[] lowEnergy = new float[frameCount];
            float[] midEnergy = new float[frameCount];
            float[] highEnergy = new float[frameCount];

            float[] kickFlux = new float[frameCount];
            float[] snareFlux = new float[frameCount];
            float[] hihatFlux = new float[frameCount];
            float[] totalFlux = new float[frameCount];
            float[] frameRms = new float[frameCount];

            float[] real = new float[FftSize];
            float[] imag = new float[FftSize];
            float[] hann = new float[FftSize];
            for (int i = 0; i < FftSize; i++)
            {
                hann[i] = 0.5f * (1f - Mathf.Cos(2f * Mathf.PI * i / (FftSize - 1)));
            }

            float prevKick = 0f, prevSnare = 0f, prevHihat = 0f;
            float maxTotalFlux = 0.0001f;

            for (int f = 0; f < frameCount; f++)
            {
                int offset = f * HopSize;
                double sqSum = 0.0;
                for (int i = 0; i < FftSize; i++)
                {
                    float s = mono[offset + i];
                    sqSum += s * s;
                    real[i] = s * hann[i];
                    imag[i] = 0f;
                }
                frameRms[f] = Mathf.Sqrt((float)(sqSum / FftSize));

                RunRadix2Fft(real, imag);

                float kickBand = 0f, lowBand = 0f, snareBand = 0f, midBand = 0f, snapBand = 0f, hihatBand = 0f;
                for (int k = kickStart; k <= highEnd; k++)
                {
                    float mag = Mathf.Sqrt(real[k] * real[k] + imag[k] * imag[k]) / FftSize;
                    if (k <= kickEnd) { kickBand += mag; lowBand += mag; }
                    else if (k <= lowEnd) { lowBand += mag; }
                    else if (k <= snareEnd) { snareBand += mag; midBand += mag; }
                    else if (k <= midEnd) { midBand += mag; }
                    else if (k <= snapEnd) { snapBand += mag; hihatBand += mag; }
                    else { hihatBand += mag; }
                }

                lowEnergy[f] = Mathf.Log(1f + lowBand * 20f);
                midEnergy[f] = Mathf.Log(1f + midBand * 24f);
                highEnergy[f] = Mathf.Log(1f + hihatBand * 30f);

                float kLog = Mathf.Log(1f + kickBand * 22f);
                float sLog = Mathf.Log(1f + (snareBand * 0.7f + snapBand * 0.6f) * 24f);
                float hLog = Mathf.Log(1f + hihatBand * 34f);

                float kf = Mathf.Max(0f, kLog - prevKick);
                float sf = Mathf.Max(0f, sLog - prevSnare);
                float hf = Mathf.Max(0f, hLog - prevHihat);

                prevKick = kLog;
                prevSnare = sLog;
                prevHihat = hLog;

                kickFlux[f] = kf;
                snareFlux[f] = sf;
                hihatFlux[f] = hf;
                totalFlux[f] = kf * 1.35f + sf * 1.15f + hf * 0.85f;
                if (totalFlux[f] > maxTotalFlux) maxTotalFlux = totalFlux[f];
            }

            // === B. BPM DETECTION (60..190 BPM) ===
            float bestBpm = 120f;
            float bestCorr = -1f;
            int minFrame = Mathf.Min(frameCount - 1, Mathf.RoundToInt(2.0f / hopSeconds));
            int corrEndFrame = Mathf.Min(frameCount, Mathf.RoundToInt(Mathf.Min(trackDuration, 120f) / hopSeconds));

            for (float bpm = 60f; bpm <= 190f; bpm += 0.5f)
            {
                float periodSec = 60f / bpm;
                int lag1 = Mathf.RoundToInt(periodSec / hopSeconds);
                int lag2 = Mathf.RoundToInt(periodSec * 2f / hopSeconds);
                int lag4 = Mathf.RoundToInt(periodSec * 4f / hopSeconds);
                if (lag4 + minFrame >= corrEndFrame) continue;

                float score = 0f;
                for (int f = minFrame; f < corrEndFrame - lag4; f += 2)
                {
                    score += totalFlux[f] * (totalFlux[f + lag1] * 1.25f + totalFlux[f + lag2] + totalFlux[f + lag4] * 0.7f);
                }
                if (score > bestCorr)
                {
                    bestCorr = score;
                    bestBpm = bpm;
                }
            }

            // If low fundamental beat matched ~60-89 BPM, check whether double-time (e.g. 174 DnB) matches strongly
            float doubleBpm = bestBpm * 2f;
            if (bestBpm < 90f && doubleBpm <= 190f)
            {
                float pDbl = 60f / doubleBpm;
                int l1 = Mathf.RoundToInt(pDbl / hopSeconds);
                int l2 = Mathf.RoundToInt(pDbl * 2f / hopSeconds);
                float dblScore = 0f;
                for (int f = minFrame; f < corrEndFrame - l2; f += 2)
                {
                    dblScore += totalFlux[f] * (totalFlux[f + l1] * 1.15f + totalFlux[f + l2]);
                }
                if (dblScore >= bestCorr * 0.72f)
                {
                    bestBpm = doubleBpm;
                }
            }

            // Speed scaled cleanly from BPM (slow ~60 BPM -> ~11.2 u/s, ~120 -> ~14.9, ~180 -> ~18.7)
            float recommendedMoveSpeed = Mathf.Clamp(7.5f + bestBpm * 0.062f, 10.5f, 20.5f);

            // Step on musical beat grid (half-step subgrid enabled for dense hi-hat Chorus moments)
            float gridBpm = bestBpm >= 150f ? bestBpm * 0.5f : bestBpm;
            float beatDur = 60f / Mathf.Max(60f, gridBpm);

            float bestPhase = 0f;
            float bestPhaseScore = -1f;
            for (float ph = 0f; ph < beatDur; ph += 0.02f)
            {
                float pScore = 0f;
                for (float t = ph + 1.5f; t < Mathf.Min(trackDuration - 2f, 120f); t += beatDur)
                {
                    int idx = Mathf.Clamp(Mathf.RoundToInt(t / hopSeconds), 1, frameCount - 2);
                    pScore += totalFlux[idx] + 0.5f * (totalFlux[idx - 1] + totalFlux[idx + 1]);
                }
                if (pScore > bestPhaseScore)
                {
                    bestPhaseScore = pScore;
                    bestPhase = ph;
                }
            }

            // === C. ENERGY DETECTION (Intro / Verse / Chorus / Drop across full song) ===
            float[] smoothEnergy = new float[frameCount];
            int energyHalfWin = Mathf.RoundToInt(0.6f / hopSeconds);
            ComputeRollingNormalizedEnergy(frameRms, smoothEnergy, energyHalfWin);

            // Baseline spectral/percussion averages across the whole track
            float sumLow = 0.001f, sumMid = 0.001f, sumHigh = 0.001f;
            float sumK = 0.001f, sumS = 0.001f, sumH = 0.001f;
            for (int f = 0; f < frameCount; f++)
            {
                sumLow += lowEnergy[f];
                sumMid += midEnergy[f];
                sumHigh += highEnergy[f];
                sumK += kickFlux[f];
                sumS += snareFlux[f];
                sumH += hihatFlux[f];
            }

            // === A + B + C + D COMBINED BEAT & TURN PICKER ACROSS FULL SONG ===
            List<float> rawTurns = new List<float>();
            List<int> rawBands = new List<int>();
            List<int> rawTriggers = new List<int>();
            List<int> rawSections = new List<int>();
            List<float> rawEnergies = new List<float>();

            float scanStep = Mathf.Max(0.28f, beatDur * 0.5f); // check every 1/2 beat so hi-hat bursts fit tightly
            float tCursor = bestPhase + beatDur * 2f;
            while (tCursor < 1.5f) tCursor += beatDur;

            float lastTurn = 0f;
            float lastDropTime = -20f;
            int localMeanWin = Mathf.RoundToInt(0.75f / hopSeconds);
            int lookBackEnergyFrames = Mathf.RoundToInt(2.2f / hopSeconds);

            for (float t = tCursor; t < trackDuration - 1.8f; t += scanStep)
            {
                int center = Mathf.Clamp(Mathf.RoundToInt(t / hopSeconds), 0, frameCount - 1);

                // Measure current local energy and energy jump for Section / Drop detection
                float curEnergy = smoothEnergy[center];
                int prevEnergyIdx = Mathf.Max(0, center - lookBackEnergyFrames);
                float energyJump = curEnergy - smoothEnergy[prevEnergyIdx];

                int section;
                if (energyJump >= 0.20f && curEnergy >= 0.62f && (t - lastDropTime >= 8.0f))
                {
                    section = (int)DancingLineSectionType.Drop;
                }
                else if (curEnergy >= 0.64f)
                {
                    section = (int)DancingLineSectionType.Chorus;
                }
                else if (curEnergy >= 0.24f)
                {
                    section = (int)DancingLineSectionType.Verse;
                }
                else
                {
                    section = (int)DancingLineSectionType.Intro;
                }

                int startN = Mathf.Max(0, center - localMeanWin);
                int endN = Mathf.Min(frameCount - 1, center + localMeanWin);
                float localMeanFlux = 0f;
                for (int n = startN; n <= endN; n++) localMeanFlux += totalFlux[n];
                localMeanFlux /= Mathf.Max(1, endN - startN + 1);

                float peakFlux = 0f, pKick = 0f, pSnare = 0f, pHihat = 0f;
                float pLow = 0f, pMid = 0f, pHigh = 0f;
                for (int k = Mathf.Max(0, center - 2); k <= Mathf.Min(frameCount - 1, center + 2); k++)
                {
                    if (totalFlux[k] > peakFlux) peakFlux = totalFlux[k];
                    pKick += kickFlux[k];
                    pSnare += snareFlux[k];
                    pHihat += hihatFlux[k];
                    pLow += lowEnergy[k];
                    pMid += midEnergy[k];
                    pHigh += highEnergy[k];
                }

                // Determine beat percussion type (Kick vs Snare vs Hi-Hat)
                float rk = pKick / sumK;
                float rs = pSnare / sumS;
                float rh = pHihat / sumH;
                int trigger = (rh > rk * 1.15f && rh > rs * 1.15f)
                    ? (int)DancingLineBeatTrigger.HiHat
                    : (rs > rk * 1.05f ? (int)DancingLineBeatTrigger.Snare : (int)DancingLineBeatTrigger.Kick);

                // Dominant Frequency Band D (Low / Mid / High relative surge)
                float rl = pLow / sumLow;
                float rm = pMid / sumMid;
                float rhBand = pHigh / sumHigh;
                int domBand = (rl >= rm && rl >= rhBand) ? 0 : (rhBand >= rm ? 2 : 1);

                // Spacing rules combining B (BPM), C (Energy section), and A (Hi-Hat density):
                float elapsed = t - lastTurn;
                float minGap;
                float maxGap;
                if (section == (int)DancingLineSectionType.Drop || section == (int)DancingLineSectionType.Chorus)
                {
                    minGap = (trigger == (int)DancingLineBeatTrigger.HiHat)
                        ? Mathf.Max(0.56f, beatDur * 0.95f)
                        : Mathf.Max(0.70f, beatDur * 1.35f);
                    maxGap = Mathf.Max(1.9f, beatDur * 3.5f);
                }
                else if (section == (int)DancingLineSectionType.Verse)
                {
                    minGap = (trigger == (int)DancingLineBeatTrigger.HiHat)
                        ? Mathf.Max(0.78f, beatDur * 1.45f)
                        : Mathf.Max(0.95f, beatDur * 1.9f);
                    maxGap = Mathf.Max(2.5f, beatDur * 4.5f);
                }
                else // Intro / Quiet
                {
                    minGap = Mathf.Max(1.45f, beatDur * 2.8f);
                    maxGap = Mathf.Max(3.2f, beatDur * 6.0f);
                }

                bool strongBeat = peakFlux > Mathf.Max(localMeanFlux * 1.35f, maxTotalFlux * 0.12f) && elapsed >= minGap;
                bool dropTrigger = section == (int)DancingLineSectionType.Drop && elapsed >= 0.60f;
                bool keepFlowTurn = elapsed >= maxGap;

                if (strongBeat || dropTrigger || keepFlowTurn)
                {
                    if (section == (int)DancingLineSectionType.Drop)
                        lastDropTime = t;

                    rawTurns.Add(Mathf.Round(t * 1000f) / 1000f);
                    rawBands.Add(domBand);
                    rawTriggers.Add(trigger);
                    rawSections.Add(section);
                    rawEnergies.Add(Mathf.Clamp01(Mathf.Max(curEnergy, peakFlux / (maxTotalFlux * 0.65f))));
                    lastTurn = t;
                }
            }

            SolveFullSong4WayPath(
                rawTurns, rawBands, rawTriggers, rawSections, rawEnergies,
                recommendedMoveSpeed, trackDuration,
                out List<float> finalTurns, out List<int> segDirs, out List<int> finalBands,
                out List<int> finalTriggers, out List<int> finalSections, out List<float> finalEnergies
            );

            return new AutoMapResult
            {
                estimatedBpm = bestBpm,
                firstBeatOffset = bestPhase,
                trackDuration = trackDuration,
                recommendedMoveSpeed = recommendedMoveSpeed,
                turnTimestamps = finalTurns,
                segmentDirections = segDirs,
                turnFrequencyBands = finalBands,
                turnBeatTriggers = finalTriggers,
                turnSections = finalSections,
                beatEnergies = finalEnergies
            };
        }

        private static void ComputeRollingNormalizedEnergy(float[] rms, float[] outNorm, int halfWin)
        {
            int n = rms.Length;
            if (n == 0) return;

            float[] prefix = new float[n + 1];
            for (int i = 0; i < n; i++) prefix[i + 1] = prefix[i] + rms[i];

            float[] smoothed = new float[n];
            for (int i = 0; i < n; i++)
            {
                int a = Mathf.Max(0, i - halfWin);
                int b = Mathf.Min(n - 1, i + halfWin);
                smoothed[i] = (prefix[b + 1] - prefix[a]) / Mathf.Max(1, b - a + 1);
            }

            float[] sorted = (float[])smoothed.Clone();
            Array.Sort(sorted);
            // Use p12..p92 dynamic percentiles so even loudly mastered rock songs preserve Intro / Verse / Chorus contrast
            float pLow = sorted[Mathf.Clamp((int)(n * 0.12f), 0, n - 1)];
            float pHigh = sorted[Mathf.Clamp((int)(n * 0.92f), 0, n - 1)];
            float span = Mathf.Max(0.0001f, pHigh - pLow);

            for (int i = 0; i < n; i++)
            {
                outNorm[i] = Mathf.Clamp01((smoothed[i] - pLow) / span);
            }
        }

        /// <summary>
        /// Open-frontier 4-way path solver driven by Beat (Kick/Snare/HiHat), Energy (Intro/Verse/Chorus/Drop),
        /// and Frequency (Low/Mid/High). Never loops endlessly or stalls early: turns cleanly through full song end.
        /// </summary>
        private static void SolveFullSong4WayPath(
            List<float> candidateTurns,
            List<int> candidateBands,
            List<int> candidateTriggers,
            List<int> candidateSections,
            List<float> candidateEnergies,
            float moveSpeed,
            float duration,
            out List<float> acceptedTurns,
            out List<int> segmentDirs,
            out List<int> acceptedBands,
            out List<int> acceptedTriggers,
            out List<int> acceptedSections,
            out List<float> acceptedEnergies)
        {
            acceptedTurns = new List<float>();
            acceptedBands = new List<int>();
            acceptedTriggers = new List<int>();
            acceptedSections = new List<int>();
            acceptedEnergies = new List<float>();
            segmentDirs = new List<int>();

            List<TrackRect> placedRects = new List<TrackRect>();
            float halfW = 2.85f;
            float safeMargin = 2.4f;

            int currentDir = 0; // Start moving +Z (North)
            Vector3 activeSegStart = Vector3.zero;
            float prevSegStartTime = 0f;
            int lastDeltaSign = 1; // +1 Right, -1 Left
            int consecutiveSameSide = 0;
            int backwardRunCount = 0;
            int count = candidateTurns != null ? candidateTurns.Count : 0;

            segmentDirs.Add(currentDir);

            Vector3 frontierPivot = Vector3.zero;
            List<int> stepTriedFlipCount = new List<int>();

            int i = 0;
            int maxIterations = Mathf.Max(200, count * 6);
            int iter = 0;

            while (i < count && iter++ < maxIterations)
            {
                float t = candidateTurns[i];
                if (t - prevSegStartTime < 0.52f || duration - t < 1.6f)
                {
                    i++;
                    continue;
                }

                float segLen = (t - prevSegStartTime) * moveSpeed;
                Vector3 dirVec = DirToVector(currentDir);
                Vector3 testCorner = activeSegStart + dirVec * segLen;

                // Ensure the incoming straight leg stays clear; if not, unwind 1..3 steps and flip outward
                if (!IsStraightLegClear(activeSegStart, testCorner, currentDir, placedRects, halfW))
                {
                    if (!UnwindAndFlip(acceptedTurns, segmentDirs, acceptedBands, acceptedTriggers, acceptedSections, acceptedEnergies,
                        placedRects, stepTriedFlipCount, halfW, ref currentDir, ref activeSegStart, ref prevSegStartTime))
                    {
                        break;
                    }
                    // Step index back to retry candidate turns from unwound time
                    i = FindNextCandidateIndexAfter(candidateTurns, prevSegStartTime);
                    continue;
                }

                int band = (candidateBands != null && i < candidateBands.Count) ? candidateBands[i] : 1;
                int trig = (candidateTriggers != null && i < candidateTriggers.Count) ? candidateTriggers[i] : 0;
                int sec = (candidateSections != null && i < candidateSections.Count) ? candidateSections[i] : 1;
                float energy = (candidateEnergies != null && i < candidateEnergies.Count) ? candidateEnergies[i] : 0.6f;

                int preferredDelta;
                if (sec == (int)DancingLineSectionType.Drop)
                {
                    preferredDelta = (consecutiveSameSide == 0 || lastDeltaSign != 1) ? 1 : -1;
                }
                else if (trig == (int)DancingLineBeatTrigger.Snare || sec == (int)DancingLineSectionType.Verse)
                {
                    preferredDelta = -lastDeltaSign;
                }
                else if (band == 0 || trig == (int)DancingLineBeatTrigger.Kick)
                {
                    preferredDelta = (consecutiveSameSide >= 2 && lastDeltaSign == 1) ? -1 : 1;
                }
                else if (band == 2 || trig == (int)DancingLineBeatTrigger.HiHat)
                {
                    preferredDelta = (consecutiveSameSide >= 2 && lastDeltaSign == -1) ? 1 : -1;
                }
                else
                {
                    preferredDelta = -lastDeltaSign;
                }

                int dirA = (currentDir + (preferredDelta == 1 ? 1 : 3)) % 4;
                int dirB = (currentDir + (preferredDelta == 1 ? 3 : 1)) % 4;

                // Prevent drifting deeper into interior pockets: allow S/W (-Z/-X) when ahead of frontier
                // or for 1-leg accents, otherwise prioritize NE open frontier directions (+Z / +X).
                bool isDirABack = (dirA == 2 || dirA == 3);
                float neLead = (testCorner.x + testCorner.z) - (frontierPivot.x + frontierPivot.z);
                if (isDirABack && (backwardRunCount >= 1 || neLead < -15f))
                {
                    int tmpDir = dirA; dirA = dirB; dirB = tmpDir;
                    preferredDelta = -preferredDelta;
                }

                float nextTurnTime = (i + 1 < count) ? candidateTurns[i + 1] : duration;
                float exactNextLen = (nextTurnTime - t) * moveSpeed;
                bool isLastCandidate = (i == count - 1) || (duration - nextTurnTime < 1.8f);
                float checkLen = isLastCandidate
                    ? Mathf.Max(exactNextLen + halfW, (duration - t) * moveSpeed + halfW)
                    : Mathf.Max(exactNextLen + halfW, 24f);

                bool okA = IsSegmentClear(testCorner, dirA, checkLen, placedRects, halfW, safeMargin)
                        && (isLastCandidate || HasOpenEscape(testCorner, dirA, exactNextLen, placedRects, halfW, safeMargin));
                bool okB = IsSegmentClear(testCorner, dirB, checkLen, placedRects, halfW, safeMargin)
                        && (isLastCandidate || HasOpenEscape(testCorner, dirB, exactNextLen, placedRects, halfW, safeMargin));

                int chosenDir;
                int chosenDelta;
                if (okA)
                {
                    chosenDir = dirA;
                    chosenDelta = preferredDelta;
                }
                else if (okB)
                {
                    chosenDir = dirB;
                    chosenDelta = -preferredDelta;
                }
                else
                {
                    // Neither 90-degree turn is clean right here -> check if continuing straight is open
                    float lookFurther = (nextTurnTime - prevSegStartTime) * moveSpeed;
                    Vector3 farEnd = activeSegStart + dirVec * lookFurther;
                    if (IsStraightLegClear(activeSegStart, farEnd, currentDir, placedRects, halfW))
                    {
                        i++;
                        continue;
                    }

                    // Otherwise unwind 1 step and flip alternate turn so we keep advancing cleanly to song end!
                    if (!UnwindAndFlip(acceptedTurns, segmentDirs, acceptedBands, acceptedTriggers, acceptedSections, acceptedEnergies,
                        placedRects, stepTriedFlipCount, halfW, ref currentDir, ref activeSegStart, ref prevSegStartTime))
                    {
                        break;
                    }
                    i = FindNextCandidateIndexAfter(candidateTurns, prevSegStartTime);
                    continue;
                }

                placedRects.Add(MakeRect(activeSegStart, testCorner, halfW));
                if (testCorner.x + testCorner.z > frontierPivot.x + frontierPivot.z)
                {
                    frontierPivot = testCorner;
                }

                activeSegStart = testCorner;
                prevSegStartTime = t;

                consecutiveSameSide = (chosenDelta == lastDeltaSign) ? (consecutiveSameSide + 1) : 1;
                lastDeltaSign = chosenDelta;
                currentDir = chosenDir;
                backwardRunCount = (currentDir == 2 || currentDir == 3) ? (backwardRunCount + 1) : 0;

                acceptedTurns.Add(t);
                acceptedBands.Add(band);
                acceptedTriggers.Add(trig);
                acceptedSections.Add(sec);
                acceptedEnergies.Add(energy);
                segmentDirs.Add(currentDir);
                stepTriedFlipCount.Add(0);
                i++;
            }

            // Guarantee the final tail segment reaching song end never intersects any prior segment
            while (acceptedTurns.Count > 0)
            {
                float tailLen = (duration - prevSegStartTime) * moveSpeed;
                Vector3 tailEnd = activeSegStart + DirToVector(currentDir) * tailLen;
                if (IsStraightLegClear(activeSegStart, tailEnd, currentDir, placedRects, halfW))
                    break;

                int lastIdx = segmentDirs.Count - 1;
                int prevDir = segmentDirs[lastIdx - 1];
                int oppDir = (currentDir == (prevDir + 1) % 4) ? ((prevDir + 3) % 4) : ((prevDir + 1) % 4);
                Vector3 oppTailEnd = activeSegStart + DirToVector(oppDir) * tailLen;
                if (IsStraightLegClear(activeSegStart, oppTailEnd, oppDir, placedRects, halfW))
                {
                    currentDir = oppDir;
                    segmentDirs[lastIdx] = oppDir;
                    break;
                }

                PopLastCommittedTurn(acceptedTurns, segmentDirs, acceptedBands, acceptedTriggers, acceptedSections, acceptedEnergies,
                    placedRects, stepTriedFlipCount, halfW, ref currentDir, ref activeSegStart, ref prevSegStartTime);
            }
        }

        private static int FindNextCandidateIndexAfter(List<float> turns, float time)
        {
            for (int idx = 0; idx < turns.Count; idx++)
            {
                if (turns[idx] > time + 0.01f) return idx;
            }
            return turns.Count;
        }

        private static bool UnwindAndFlip(
            List<float> turns, List<int> segDirs, List<int> bands, List<int> trigs, List<int> secs, List<float> eners,
            List<TrackRect> placedRects, List<int> flipCounts, float halfW,
            ref int currentDir, ref Vector3 activeSegStart, ref float prevSegStartTime)
        {
            // Backtrack up to 6 recent turns until we find one we haven't flipped yet that leads outward
            int maxPop = 6;
            while (turns.Count > 1 && maxPop-- > 0)
            {
                int top = flipCounts.Count - 1;
                if (flipCounts[top] == 0)
                {
                    // Try flipping the direction of the most recent turn to open (+Z / +X) or alternate 90 deg
                    int prevDir = segDirs[segDirs.Count - 2];
                    int altDir = (currentDir == (prevDir + 1) % 4) ? ((prevDir + 3) % 4) : ((prevDir + 1) % 4);
                    if (IsSegmentClear(activeSegStart, altDir, 28f, placedRects, halfW, 2.0f))
                    {
                        flipCounts[top] = 1;
                        currentDir = altDir;
                        segDirs[segDirs.Count - 1] = altDir;
                        return true;
                    }
                }

                PopLastCommittedTurn(turns, segDirs, bands, trigs, secs, eners, placedRects, flipCounts, halfW,
                    ref currentDir, ref activeSegStart, ref prevSegStartTime);
            }
            return false;
        }

        private static void PopLastCommittedTurn(
            List<float> turns, List<int> segDirs, List<int> bands, List<int> trigs, List<int> secs, List<float> eners,
            List<TrackRect> placedRects, List<int> flipCounts, float halfW,
            ref int currentDir, ref Vector3 activeSegStart, ref float prevSegStartTime)
        {
            int popIdx = turns.Count - 1;
            turns.RemoveAt(popIdx);
            bands.RemoveAt(popIdx);
            trigs.RemoveAt(popIdx);
            secs.RemoveAt(popIdx);
            eners.RemoveAt(popIdx);
            segDirs.RemoveAt(segDirs.Count - 1);
            if (flipCounts.Count > 0) flipCounts.RemoveAt(flipCounts.Count - 1);

            TrackRect lastPlaced = placedRects[placedRects.Count - 1];
            placedRects.RemoveAt(placedRects.Count - 1);
            currentDir = segDirs[segDirs.Count - 1];
            prevSegStartTime = turns.Count > 0 ? turns[turns.Count - 1] : 0f;

            if (currentDir == 0) activeSegStart = new Vector3((lastPlaced.minX + lastPlaced.maxX) * 0.5f, 0f, lastPlaced.minZ + halfW);
            else if (currentDir == 2) activeSegStart = new Vector3((lastPlaced.minX + lastPlaced.maxX) * 0.5f, 0f, lastPlaced.maxZ - halfW);
            else if (currentDir == 1) activeSegStart = new Vector3(lastPlaced.minX + halfW, 0f, (lastPlaced.minZ + lastPlaced.maxZ) * 0.5f);
            else activeSegStart = new Vector3(lastPlaced.maxX - halfW, 0f, (lastPlaced.minZ + lastPlaced.maxZ) * 0.5f);
        }

        private static bool HasOpenEscape(Vector3 corner, int dir, float legLen, List<TrackRect> existing, float halfW, float clearance)
        {
            Vector3 nextCorner = corner + DirToVector(dir) * legLen;
            int nextRight = (dir + 1) % 4;
            int nextLeft = (dir + 3) % 4;
            return IsSegmentClear(nextCorner, nextRight, 22f, existing, halfW, clearance) ||
                   IsSegmentClear(nextCorner, nextLeft, 22f, existing, halfW, clearance);
        }

        private static bool IsStraightLegClear(Vector3 start, Vector3 end, int dir, List<TrackRect> existing, float halfW)
        {
            if (existing.Count <= 1) return true;
            Vector3 vec = DirToVector(dir);
            Vector3 safeStart = start + vec * (halfW * 2.04f);
            TrackRect test = MakeRect(safeStart, end, halfW);

            for (int i = 0; i < existing.Count - 1; i++)
            {
                TrackRect r = existing[i];
                if (test.maxX > r.minX && test.minX < r.maxX &&
                    test.maxZ > r.minZ && test.minZ < r.maxZ)
                {
                    return false;
                }
            }
            return true;
        }

        private static bool IsSegmentClear(Vector3 start, int dir, float len, List<TrackRect> existing, float halfW, float clearance)
        {
            Vector3 vec = DirToVector(dir);
            Vector3 safeStart = start + vec * (halfW * 2.04f);
            Vector3 end = start + vec * Mathf.Max(halfW * 3.0f, len);
            TrackRect test = MakeRect(safeStart, end, halfW);

            for (int i = 0; i < existing.Count; i++)
            {
                float c = (i == existing.Count - 1) ? 0.5f : clearance;
                TrackRect r = existing[i];
                if (test.maxX + c >= r.minX && test.minX - c <= r.maxX &&
                    test.maxZ + c >= r.minZ && test.minZ - c <= r.maxZ)
                {
                    return false;
                }
            }
            return true;
        }

        private static TrackRect MakeRect(Vector3 a, Vector3 b, float halfW)
        {
            return new TrackRect
            {
                minX = Mathf.Min(a.x, b.x) - halfW,
                maxX = Mathf.Max(a.x, b.x) + halfW,
                minZ = Mathf.Min(a.z, b.z) - halfW,
                maxZ = Mathf.Max(a.z, b.z) + halfW
            };
        }

        public static Vector3 DirToVector(int dir)
        {
            switch (((dir % 4) + 4) % 4)
            {
                case 0: return Vector3.forward; // +Z
                case 1: return Vector3.right;   // +X
                case 2: return Vector3.back;    // -Z
                default: return Vector3.left;   // -X
            }
        }

        /// <summary>
        /// In-place Cooley-Tukey iterative Radix-2 FFT.
        /// </summary>
        private static void RunRadix2Fft(float[] real, float[] imag)
        {
            int n = real.Length;
            int j = 0;
            for (int i = 0; i < n; i++)
            {
                if (i < j)
                {
                    float tr = real[i]; real[i] = real[j]; real[j] = tr;
                    float ti = imag[i]; imag[i] = imag[j]; imag[j] = ti;
                }
                int m = n >> 1;
                while (m >= 1 && j >= m)
                {
                    j -= m;
                    m >>= 1;
                }
                j += m;
            }

            for (int size = 2; size <= n; size <<= 1)
            {
                int half = size >> 1;
                float angleStep = -2f * Mathf.PI / size;
                float wMulR = Mathf.Cos(angleStep);
                float wMulI = Mathf.Sin(angleStep);

                for (int start = 0; start < n; start += size)
                {
                    float wr = 1f;
                    float wi = 0f;
                    for (int k = 0; k < half; k++)
                    {
                        int even = start + k;
                        int odd = even + half;
                        float or = wr * real[odd] - wi * imag[odd];
                        float oi = wr * imag[odd] + wi * real[odd];

                        real[odd] = real[even] - or;
                        imag[odd] = imag[even] - oi;
                        real[even] += or;
                        imag[even] += oi;

                        float nextWr = wr * wMulR - wi * wMulI;
                        wi = wr * wMulI + wi * wMulR;
                        wr = nextWr;
                    }
                }
            }
        }

        private static bool ReadWavMonoSamples(string path, float maxSeconds, out float[] mono, out int sampleRate, out float totalFileSeconds)
        {
            mono = null;
            sampleRate = 44100;
            totalFileSeconds = 0f;

            using (FileStream fs = File.OpenRead(path))
            using (BinaryReader br = new BinaryReader(fs))
            {
                if (fs.Length < 44) return false;
                Encoding.ASCII.GetString(br.ReadBytes(4)); // RIFF
                br.ReadInt32();
                Encoding.ASCII.GetString(br.ReadBytes(4)); // WAVE

                int channels = 2;
                int bitsPerSample = 16;
                long dataOffset = 0;
                long dataSize = 0;

                while (fs.Position < fs.Length - 8)
                {
                    string id = Encoding.ASCII.GetString(br.ReadBytes(4));
                    int size = br.ReadInt32();
                    if (id == "fmt ")
                    {
                        br.ReadInt16();
                        channels = br.ReadInt16();
                        sampleRate = br.ReadInt32();
                        br.ReadInt32();
                        br.ReadInt16();
                        bitsPerSample = br.ReadInt16();
                        if (size > 16) fs.Seek(size - 16, SeekOrigin.Current);
                    }
                    else if (id == "data")
                    {
                        dataOffset = fs.Position;
                        dataSize = size;
                        break;
                    }
                    else
                    {
                        fs.Seek(size, SeekOrigin.Current);
                    }
                }

                if (dataSize <= 0 || channels <= 0 || bitsPerSample <= 0) return false;
                int bytesPerFrame = channels * (bitsPerSample / 8);
                long totalFrames = dataSize / bytesPerFrame;
                totalFileSeconds = (float)totalFrames / Mathf.Max(8000, sampleRate);

                int maxFramesToRead = (int)Math.Min(totalFrames, (long)(maxSeconds * sampleRate));
                mono = new float[maxFramesToRead];

                fs.Seek(dataOffset, SeekOrigin.Begin);
                byte[] buffer = new byte[65536];
                int framesDone = 0;
                int bufChunkFrames = Mathf.Max(1, buffer.Length / bytesPerFrame);

                while (framesDone < maxFramesToRead)
                {
                    int want = Math.Min(bufChunkFrames, maxFramesToRead - framesDone);
                    int bytesRead = fs.Read(buffer, 0, want * bytesPerFrame);
                    int gotFrames = bytesRead / bytesPerFrame;
                    if (gotFrames <= 0) break;

                    for (int i = 0; i < gotFrames; i++)
                    {
                        float sum = 0f;
                        int baseByte = i * bytesPerFrame;
                        for (int c = 0; c < channels; c++)
                        {
                            int idx = baseByte + c * (bitsPerSample / 8);
                            if (bitsPerSample == 16)
                                sum += BitConverter.ToInt16(buffer, idx) / 32768f;
                            else if (bitsPerSample == 24)
                            {
                                int v = buffer[idx] | (buffer[idx + 1] << 8) | ((sbyte)buffer[idx + 2] << 16);
                                sum += v / 8388608f;
                            }
                            else if (bitsPerSample == 32)
                                sum += BitConverter.ToSingle(buffer, idx);
                        }
                        mono[framesDone + i] = sum / channels;
                    }
                    framesDone += gotFrames;
                }

                if (framesDone < mono.Length)
                    Array.Resize(ref mono, framesDone);

                return mono.Length > FftSize * 2;
            }
        }
    }
}
