using System.Collections.Generic;
using UnityEngine;

namespace DiepMultiplayer
{
    /// <summary>
    /// Immutable description of a non-zigzag 4-directional Dancing Line rhythm track built via frequency analysis.
    /// Supports N (+Z), E (+X), S (-Z), and W (-X) turns plus outer turn bumper obstacles.
    /// </summary>
    public class DancingLineTrackData
    {
        public struct Segment
        {
            public int index;
            public int dir; // 0 = +Z, 1 = +X, 2 = -Z, 3 = -X
            public int frequencyBand; // 0 = Low, 1 = Mid, 2 = High
            public int beatTrigger;   // 0 = Kick, 1 = Snare, 2 = HiHat
            public int sectionType;   // 0 = Intro, 1 = Verse, 2 = Chorus, 3 = Drop
            public float beatEnergy;
            public float startTime;
            public float endTime;
            public float length;
            public float cumulativeLengthStart;
            public Vector3 localStart;
            public Vector3 localEnd;
            public float minX;
            public float maxX;
            public float minZ;
            public float maxZ;
        }

        public struct CornerObstacle
        {
            public Vector3 localCenter;
            public Vector3 size;
            public float minX, maxX, minZ, maxZ;
        }

        public struct CornerMarker
        {
            public Vector3 localPos;
            public int nextDir;
            public int frequencyBand;
            public int beatTrigger;
            public int sectionType;
            public float energy;
        }

        public readonly List<Segment> segments = new List<Segment>();
        public readonly List<Vector3> diamondLocalPositions = new List<Vector3>();
        public readonly List<CornerObstacle> cornerObstacles = new List<CornerObstacle>();
        public readonly List<CornerMarker> cornerMarkers = new List<CornerMarker>();
        public readonly float moveSpeed;
        public readonly float halfWidth;
        public readonly float totalDuration;
        public readonly float totalPathLength;
        public readonly Vector3 finishLocalPos;

        public DancingLineTrackData(DancingLineSongEntry song, float trackHalfWidth = 2.85f)
        {
            halfWidth = trackHalfWidth;
            moveSpeed = song != null && song.moveSpeed > 2f ? song.moveSpeed : 14f;
            totalDuration = song != null && song.trackDurationSeconds > 10f ? song.trackDurationSeconds : 95f;

            if (song != null)
            {
                DancingLineFrequencyAutoMapper.EnsureNonZigZagDirections(song);
            }

            List<float> turns = song != null && song.turnTimestamps != null ? song.turnTimestamps : new List<float>();
            List<int> dirs = song != null && song.turnDirections != null ? song.turnDirections : new List<int>();
            List<int> bands = song != null && song.turnFrequencyBands != null ? song.turnFrequencyBands : new List<int>();
            List<int> trigs = song != null && song.turnBeatTriggers != null ? song.turnBeatTriggers : new List<int>();
            List<int> secs = song != null && song.turnSections != null ? song.turnSections : new List<int>();
            List<float> energies = song != null && song.beatEnergies != null ? song.beatEnergies : new List<float>();

            Vector3 cursor = Vector3.zero;
            float prevTime = 0f;
            float accumLen = 0f;

            for (int i = 0; i <= turns.Count; i++)
            {
                int segDir = (i < dirs.Count) ? (((dirs[i] % 4) + 4) % 4) : (i % 4);
                float nextTime = (i < turns.Count) ? turns[i] : totalDuration;
                float dt = Mathf.Max(0.25f, nextTime - prevTime);
                float len = dt * moveSpeed;

                Vector3 dirVec = DancingLineFrequencyAutoMapper.DirToVector(segDir);
                Vector3 segEnd = cursor + dirVec * len;
                int band = (i < bands.Count) ? bands[i] : 1;
                int trig = (i < trigs.Count) ? trigs[i] : 0;
                int sec = (i < secs.Count) ? secs[i] : 1;
                float energy = (i < energies.Count) ? energies[i] : 0.6f;

                Segment seg = new Segment
                {
                    index = i,
                    dir = segDir,
                    frequencyBand = band,
                    beatTrigger = trig,
                    sectionType = sec,
                    beatEnergy = energy,
                    startTime = prevTime,
                    endTime = nextTime,
                    length = len,
                    cumulativeLengthStart = accumLen,
                    localStart = cursor,
                    localEnd = segEnd,
                    minX = Mathf.Min(cursor.x, segEnd.x) - halfWidth,
                    maxX = Mathf.Max(cursor.x, segEnd.x) + halfWidth,
                    minZ = Mathf.Min(cursor.z, segEnd.z) - halfWidth,
                    maxZ = Mathf.Max(cursor.z, segEnd.z) + halfWidth
                };
                segments.Add(seg);

                if (i > 0)
                {
                    diamondLocalPositions.Add(cursor + Vector3.up * 0.68f);
                }

                // Place visible frequency corner guide & crimson outer turn barrier if turning at segEnd
                if (i < turns.Count)
                {
                    int nextDir = (i + 1 < dirs.Count) ? (((dirs[i + 1] % 4) + 4) % 4) : ((segDir + 1) % 4);
                    cornerMarkers.Add(new CornerMarker
                    {
                        localPos = segEnd + Vector3.up * 0.06f,
                        nextDir = nextDir,
                        frequencyBand = band,
                        beatTrigger = trig,
                        sectionType = sec,
                        energy = energy
                    });

                    // Outer wall barrier just past the turn corner so turning late triggers a physical wall crash
                    Vector3 perp = new Vector3(-dirVec.z, 0f, dirVec.x);
                    Vector3 wallCenter = segEnd + dirVec * (halfWidth + 0.55f) + Vector3.up * 0.8f;
                    float depth = 0.72f;
                    float wallSpan = halfWidth * 1.92f;
                    Vector3 wallSize = new Vector3(
                        Mathf.Abs(dirVec.x) * depth + Mathf.Abs(perp.x) * wallSpan,
                        1.6f,
                        Mathf.Abs(dirVec.z) * depth + Mathf.Abs(perp.z) * wallSpan
                    );

                    cornerObstacles.Add(new CornerObstacle
                    {
                        localCenter = wallCenter,
                        size = wallSize,
                        minX = wallCenter.x - wallSize.x * 0.48f,
                        maxX = wallCenter.x + wallSize.x * 0.48f,
                        minZ = wallCenter.z - wallSize.z * 0.48f,
                        maxZ = wallCenter.z + wallSize.z * 0.48f
                    });
                }

                cursor = segEnd;
                prevTime = nextTime;
                accumLen += len;
            }

            totalPathLength = Mathf.Max(1f, accumLen);
            finishLocalPos = cursor;
        }

        /// <summary>
        /// Evaluates ideal centerline position, heading direction, and segment index at a given song time.
        /// </summary>
        public void EvaluateAtTime(float time, out Vector3 localPos, out int dir, out int segmentIndex)
        {
            if (segments.Count == 0)
            {
                localPos = Vector3.zero;
                dir = 0;
                segmentIndex = 0;
                return;
            }

            float clamped = Mathf.Clamp(time, 0f, totalDuration);
            for (int i = 0; i < segments.Count; i++)
            {
                Segment s = segments[i];
                if (clamped <= s.endTime || i == segments.Count - 1)
                {
                    float span = Mathf.Max(0.0001f, s.endTime - s.startTime);
                    float u = Mathf.Clamp01((clamped - s.startTime) / span);
                    localPos = Vector3.Lerp(s.localStart, s.localEnd, u);
                    dir = s.dir;
                    segmentIndex = i;
                    return;
                }
            }

            Segment last = segments[segments.Count - 1];
            localPos = last.localEnd;
            dir = last.dir;
            segmentIndex = segments.Count - 1;
        }

        /// <summary>
        /// Checks whether local XZ coordinates remain inside any track corridor rectangle.
        /// </summary>
        public bool IsOnTrack(Vector3 localPos, out int bestSegmentIndex)
        {
            bestSegmentIndex = 0;
            for (int i = 0; i < segments.Count; i++)
            {
                Segment s = segments[i];
                if (localPos.x >= s.minX && localPos.x <= s.maxX &&
                    localPos.z >= s.minZ && localPos.z <= s.maxZ)
                {
                    bestSegmentIndex = i;
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Checks whether local XZ coordinates collide with any corner outer bumper obstacle.
        /// </summary>
        public bool HitsObstacle(Vector3 localPos)
        {
            const float carHalfRadius = 0.55f;
            for (int i = 0; i < cornerObstacles.Count; i++)
            {
                CornerObstacle obs = cornerObstacles[i];
                if (localPos.x + carHalfRadius >= obs.minX && localPos.x - carHalfRadius <= obs.maxX &&
                    localPos.z + carHalfRadius >= obs.minZ && localPos.z - carHalfRadius <= obs.maxZ)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Computes normalized progress [0..1] along the full 4-directional path length.
        /// </summary>
        public float ComputePathProgress01(Vector3 localPos, float songTime)
        {
            if (segments.Count == 0) return 0f;

            if (IsOnTrack(localPos, out int segIdx))
            {
                Segment s = segments[segIdx];
                Vector3 dirVec = DancingLineFrequencyAutoMapper.DirToVector(s.dir);
                float along = Mathf.Clamp(Vector3.Dot(localPos - s.localStart, dirVec), 0f, s.length);
                return Mathf.Clamp01((s.cumulativeLengthStart + along) / totalPathLength);
            }

            return Mathf.Clamp01(songTime / totalDuration);
        }
    }

    /// <summary>
    /// Controls one vehicle in Dancing Line mode.
    /// Crashing into walls or falling off edges NEVER kills the player; instead it deducts score,
    /// resets the streak combo, and respawns cleanly on track in sync with the music beat.
    /// </summary>
    public class DancingLineRunner : MonoBehaviour
    {
        public const int TurnPerfectPoints = 100;
        public const int TurnGoodPoints = 60;
        public const int DiamondPoints = 150;
        public const int CrashPenaltyPoints = 150;

        public int slotIndex { get; private set; }
        public Color accentColor { get; private set; }
        public Vector3 trackOrigin { get; private set; }
        public int score { get; private set; } = 0;
        public int combo { get; private set; } = 1;
        public int maxCombo { get; private set; } = 1;
        public int crashCount { get; private set; } = 0;
        public int diamondsCollected { get; private set; } = 0;
        public bool isFinished { get; private set; } = false;
        public bool isRespawning { get; private set; } = false;
        public bool isLocalControlled { get; private set; } = false;
        public bool isBotAI { get; private set; } = false;
        public int currentDir { get; private set; } = 0; // 0:+Z, 1:+X, 2:-Z, 3:-X
        public float progress01 { get; private set; } = 0f;

        public string lastScoreEventText { get; private set; } = "";
        public Color lastScoreEventColor { get; private set; } = Color.white;
        public float lastScoreEventTimer { get; private set; } = 0f;

        private DancingLineTrackData trackData;
        private Material ribbonMaterial;
        private GameObject explosionPrefab;
        private Transform visualRoot;
        private Transform trailRoot;

        private Vector3 currentLegStartWorld;
        private Transform activeTrailBar;
        private readonly List<GameObject> spawnedTrailBars = new List<GameObject>();
        private readonly List<GameObject> diamondVisuals = new List<GameObject>();
        private readonly List<bool> diamondTaken = new List<bool>();
        private readonly HashSet<int> scoredCorners = new HashSet<int>();

        private int awardedPercentMarks = 0;
        private float respawnTimer = 0f;
        private float fallVelocityY = 0f;
        private bool isFalling = false;
        private int lastBotTurnSegment = -1;
        private float botNextTurnOffset = 0f;

        // Remote interpolation state for 2P multiplayer
        private Vector3 remoteTargetPos;
        private bool hasRemotePose = false;

        /// <summary>
        /// Initializes runner state, visual car mesh, and empty neon ribbon trail container.
        /// </summary>
        public void Initialize(
            int slot,
            Vector3 origin,
            DancingLineTrackData track,
            Color color,
            Material trailMat,
            GameObject vfxPrefab,
            bool localControl,
            bool useBotAI,
            GameObject carVisualInstance,
            List<GameObject> trackDiamondObjects)
        {
            slotIndex = slot;
            trackOrigin = origin;
            trackData = track;
            accentColor = color;
            ribbonMaterial = trailMat;
            explosionPrefab = vfxPrefab;
            isLocalControlled = localControl;
            isBotAI = useBotAI;

            score = 0;
            combo = 1;
            maxCombo = 1;
            crashCount = 0;
            diamondsCollected = 0;
            awardedPercentMarks = 0;
            scoredCorners.Clear();
            isFinished = false;
            isRespawning = false;
            isFalling = false;
            currentDir = track != null && track.segments.Count > 0 ? track.segments[0].dir : 0;
            progress01 = 0f;
            lastBotTurnSegment = -1;
            botNextTurnOffset = Random.Range(-0.045f, 0.045f);
            lastScoreEventText = "";
            lastScoreEventTimer = 0f;

            diamondVisuals.Clear();
            diamondTaken.Clear();
            if (trackDiamondObjects != null)
            {
                for (int i = 0; i < trackDiamondObjects.Count; i++)
                {
                    diamondVisuals.Add(trackDiamondObjects[i]);
                    diamondTaken.Add(false);
                }
            }

            if (visualRoot != null) Destroy(visualRoot.gameObject);
            visualRoot = new GameObject("RunnerVisual").transform;
            visualRoot.SetParent(transform, false);

            if (carVisualInstance != null)
            {
                carVisualInstance.transform.SetParent(visualRoot, false);
                carVisualInstance.transform.localPosition = Vector3.zero;
                carVisualInstance.transform.localRotation = Quaternion.identity;
                carVisualInstance.transform.localScale = Vector3.one * 0.95f;
            }

            if (trailRoot != null) Destroy(trailRoot.gameObject);
            trailRoot = new GameObject($"RunnerTrail_P{slot + 1}").transform;
            spawnedTrailBars.Clear();

            ResetToTrackPosition(origin, currentDir);
        }

        private void OnDestroy()
        {
            if (trailRoot != null) Destroy(trailRoot.gameObject);
        }

        public Vector3 GetTravelVector()
        {
            return DancingLineFrequencyAutoMapper.DirToVector(currentDir);
        }

        /// <summary>
        /// Advances vehicle movement, checks obstacle/cliff non-lethal score penalties, and awards progress/diamond points.
        /// </summary>
        public bool TickRunner(
            float dt,
            float songTime,
            bool matchActive,
            out bool diamondPickedThisFrame,
            out bool reachedFinishThisFrame,
            out bool hitWallThisFrame)
        {
            diamondPickedThisFrame = false;
            reachedFinishThisFrame = false;
            hitWallThisFrame = false;

            if (lastScoreEventTimer > 0f)
            {
                lastScoreEventTimer = Mathf.Max(0f, lastScoreEventTimer - dt);
            }

            if (!matchActive || trackData == null)
                return false;

            for (int i = 0; i < diamondVisuals.Count; i++)
            {
                if (diamondVisuals[i] != null && diamondVisuals[i].activeSelf)
                {
                    diamondVisuals[i].transform.Rotate(Vector3.up, 110f * dt, Space.World);
                }
            }

            if (isFinished)
                return false;

            if (isFalling)
            {
                fallVelocityY -= 38f * dt;
                transform.position += Vector3.up * (fallVelocityY * dt);
                transform.Rotate(Vector3.right, 160f * dt, Space.Self);
            }

            if (isRespawning)
            {
                respawnTimer -= dt;
                bool visibleBlink = Mathf.Repeat(respawnTimer * 14f, 1f) > 0.35f;
                if (visualRoot != null) visualRoot.gameObject.SetActive(visibleBlink);

                if (respawnTimer <= 0f)
                {
                    isRespawning = false;
                    isFalling = false;
                    if (visualRoot != null) visualRoot.gameObject.SetActive(true);
                    trackData.EvaluateAtTime(songTime, out Vector3 idealLocal, out int idealDir, out _);
                    ResetToTrackPosition(trackOrigin + idealLocal, idealDir);
                }
                return false;
            }

            if (isBotAI && !isLocalControlled)
            {
                CheckBotBeatTurn(songTime);
            }

            if (isLocalControlled || isBotAI)
            {
                Vector3 moveDir = GetTravelVector();
                transform.position += moveDir * (trackData.moveSpeed * dt);
                UpdateCarHeadingVisual(dt);
                UpdateActiveTrailBar();

                Vector3 localPos = transform.position - trackOrigin;
                progress01 = trackData.ComputePathProgress01(localPos, songTime);

                // Award clean driving distance score (10 pts per 1% forward progress)
                int pctNow = Mathf.FloorToInt(progress01 * 100f);
                if (pctNow > awardedPercentMarks)
                {
                    int deltaPct = pctNow - awardedPercentMarks;
                    awardedPercentMarks = pctNow;
                    score += deltaPct * 10;
                }

                // Diamond pickup check
                for (int i = 0; i < diamondVisuals.Count; i++)
                {
                    if (diamondTaken[i] || diamondVisuals[i] == null) continue;
                    Vector3 dPos = diamondVisuals[i].transform.position;
                    float sqrDist = (transform.position.x - dPos.x) * (transform.position.x - dPos.x) +
                                    (transform.position.z - dPos.z) * (transform.position.z - dPos.z);
                    if (sqrDist <= 4.3f)
                    {
                        diamondTaken[i] = true;
                        diamondVisuals[i].SetActive(false);
                        diamondsCollected++;
                        combo = Mathf.Min(4, combo + 1);
                        maxCombo = Mathf.Max(maxCombo, combo);
                        int gain = DiamondPoints;
                        score += gain;
                        SetScorePopup($"+{gain} GEM!", new Color(1f, 0.88f, 0.25f));
                        diamondPickedThisFrame = true;
                    }
                }

                // Finish line check
                float finishSqr = (localPos - trackData.finishLocalPos).sqrMagnitude;
                if (songTime >= trackData.totalDuration || finishSqr <= 16f || progress01 >= 0.994f)
                {
                    progress01 = 1f;
                    isFinished = true;
                    reachedFinishThisFrame = true;
                    return false;
                }

                // Check outer obstacle wall collision ("Menabrak") OR falling off platform ("Jatuh")
                if (trackData.HitsObstacle(localPos))
                {
                    hitWallThisFrame = true;
                    TriggerNonLethalPenalty(true);
                    return true;
                }

                if (!trackData.IsOnTrack(localPos, out _))
                {
                    hitWallThisFrame = false;
                    TriggerNonLethalPenalty(false);
                    return true;
                }
            }
            else
            {
                Vector3 moveDir = GetTravelVector();
                transform.position += moveDir * (trackData.moveSpeed * dt);
                if (hasRemotePose)
                {
                    remoteTargetPos += moveDir * (trackData.moveSpeed * dt);
                    transform.position = Vector3.Lerp(transform.position, remoteTargetPos, Mathf.Clamp01(dt * 12f));
                }
                UpdateCarHeadingVisual(dt);
                UpdateActiveTrailBar();

                Vector3 localPos = transform.position - trackOrigin;
                progress01 = Mathf.Max(progress01, trackData.ComputePathProgress01(localPos, songTime));
            }

            return false;
        }

        private void CheckBotBeatTurn(float songTime)
        {
            if (trackData == null || trackData.segments.Count == 0) return;

            for (int i = 0; i < trackData.segments.Count - 1; i++)
            {
                DancingLineTrackData.Segment s = trackData.segments[i];
                if (lastBotTurnSegment < i && songTime >= s.endTime + botNextTurnOffset)
                {
                    lastBotTurnSegment = i;
                    botNextTurnOffset = Random.Range(-0.06f, 0.06f);
                    int nextDir = trackData.segments[i + 1].dir;
                    if (currentDir != nextDir)
                    {
                        ExecuteTurn(nextDir);
                        EvaluateTurnBeatScore(songTime, nextDir);
                    }
                    break;
                }
            }
        }

        /// <summary>
        /// One-tap beat turn: follows the track corner's 90-degree left/right direction at the exact instant pressed.
        /// </summary>
        public void TriggerSmartBeatTurn(float songTime)
        {
            if (isFinished || isRespawning || isFalling)
                return;

            int nextDir = ResolveExpectedNextDir(songTime);
            ExecuteTurn(nextDir);
            EvaluateTurnBeatScore(songTime, nextDir);
        }

        /// <summary>
        /// Explicit 90-degree Left turn (-90 deg) for players steering manually with A / LeftArrow.
        /// </summary>
        public void TurnLeft90(float songTime)
        {
            if (isFinished || isRespawning || isFalling)
                return;

            int nextDir = (currentDir + 3) % 4;
            ExecuteTurn(nextDir);
            EvaluateTurnBeatScore(songTime, nextDir);
        }

        /// <summary>
        /// Explicit 90-degree Right turn (+90 deg) for players steering manually with D / RightArrow.
        /// </summary>
        public void TurnRight90(float songTime)
        {
            if (isFinished || isRespawning || isFalling)
                return;

            int nextDir = (currentDir + 1) % 4;
            ExecuteTurn(nextDir);
            EvaluateTurnBeatScore(songTime, nextDir);
        }

        private int ResolveExpectedNextDir(float songTime)
        {
            if (trackData == null || trackData.segments.Count < 2)
                return (currentDir + 1) % 4;

            // Find closest corner to current car position first, falling back to songTime segment
            Vector3 localPos = transform.position - trackOrigin;
            int bestCornerIdx = -1;
            float bestDist = float.MaxValue;

            for (int i = 0; i < trackData.segments.Count - 1; i++)
            {
                DancingLineTrackData.Segment s = trackData.segments[i];
                if (scoredCorners.Contains(i)) continue;

                float dSq = (localPos - s.localEnd).sqrMagnitude;
                if (dSq < bestDist && dSq <= 196f) // within 14 units of corner
                {
                    bestDist = dSq;
                    bestCornerIdx = i;
                }
            }

            if (bestCornerIdx >= 0 && bestCornerIdx + 1 < trackData.segments.Count)
            {
                int cornerTargetDir = trackData.segments[bestCornerIdx + 1].dir;
                if (cornerTargetDir != currentDir) return cornerTargetDir;
            }

            trackData.EvaluateAtTime(songTime, out _, out _, out int segIdx);
            if (segIdx + 1 < trackData.segments.Count)
            {
                int nextSegDir = trackData.segments[segIdx + 1].dir;
                if (nextSegDir != currentDir) return nextSegDir;
            }

            return (currentDir + 1) % 4;
        }

        private void EvaluateTurnBeatScore(float songTime, int chosenDir)
        {
            if (trackData == null || trackData.segments.Count < 2) return;

            for (int i = 0; i < trackData.segments.Count - 1; i++)
            {
                if (scoredCorners.Contains(i)) continue;
                DancingLineTrackData.Segment s = trackData.segments[i];
                DancingLineTrackData.Segment next = trackData.segments[i + 1];
                if (next.dir != chosenDir) continue;

                float err = Mathf.Abs(songTime - s.endTime);
                if (err <= 0.36f)
                {
                    scoredCorners.Add(i);
                    bool perfect = err <= 0.16f;
                    if (perfect)
                    {
                        combo = Mathf.Min(4, combo + 1);
                        maxCombo = Mathf.Max(maxCombo, combo);
                        int gain = TurnPerfectPoints * combo;
                        score += gain;
                        SetScorePopup($"PERFECT x{combo}! +{gain}", new Color(0.25f, 1f, 0.65f));
                    }
                    else
                    {
                        int gain = TurnGoodPoints * combo;
                        score += gain;
                        SetScorePopup($"GOOD +{gain}", new Color(0.36f, 0.9f, 1f));
                    }
                    return;
                }
            }
        }

        public void ExecuteTurn(int newDir)
        {
            currentDir = ((newDir % 4) + 4) % 4;
            StartNewTrailBar(transform.position);
        }

        /// <summary>
        /// Allows a second local keyboard player to override offline AI control manually.
        /// </summary>
        public void SwitchOfflineAIToManual()
        {
            isBotAI = false;
            isLocalControlled = true;
        }

        /// <summary>
        /// Deducts score instead of killing the player when hitting a wall or falling off track.
        /// </summary>
        public void TriggerNonLethalPenalty(bool hitWall)
        {
            crashCount++;
            combo = 1;
            score = Mathf.Max(0, score - CrashPenaltyPoints);
            SetScorePopup(
                hitWall ? $"MENABRAK! -{CrashPenaltyPoints} SKOR" : $"JATUH! -{CrashPenaltyPoints} SKOR",
                new Color(1f, 0.34f, 0.28f)
            );

            SpawnExplosionVfx();
            isFalling = !hitWall;
            fallVelocityY = hitWall ? 0f : 3.5f;
            isRespawning = true;
            respawnTimer = 0.85f;
        }

        private void SetScorePopup(string text, Color color)
        {
            lastScoreEventText = text;
            lastScoreEventColor = color;
            lastScoreEventTimer = 1.15f;
        }

        /// <summary>
        /// Applies an authoritative remote turn event from Photon RPC.
        /// </summary>
        public void ApplyRemoteTurn(int dir, Vector3 worldPos)
        {
            currentDir = ((dir % 4) + 4) % 4;
            transform.position = worldPos;
            remoteTargetPos = worldPos;
            hasRemotePose = true;
            StartNewTrailBar(worldPos);
        }

        /// <summary>
        /// Applies periodic network pose and score updates from the opponent.
        /// </summary>
        public void ApplyRemoteState(
            int dir, Vector3 worldPos, int newScore, int newCombo, int newCrashes,
            int newDiamonds, bool finished, float p01)
        {
            int cleanDir = ((dir % 4) + 4) % 4;
            if (cleanDir != currentDir && !isRespawning && !isFalling)
            {
                ExecuteTurn(cleanDir);
            }
            remoteTargetPos = worldPos;
            hasRemotePose = true;
            score = newScore;
            combo = newCombo;
            crashCount = newCrashes;
            diamondsCollected = newDiamonds;
            isFinished = finished;
            progress01 = Mathf.Max(progress01, p01);
        }

        /// <summary>
        /// Mirrors an opponent's non-lethal crash/fall score penalty cleanly on screen.
        /// </summary>
        public void ApplyRemotePenalty(int newScore, int newCrashCount, bool hitWall)
        {
            score = newScore;
            crashCount = newCrashCount;
            combo = 1;
            SetScorePopup(
                hitWall ? $"MENABRAK! -{CrashPenaltyPoints} SKOR" : $"JATUH! -{CrashPenaltyPoints} SKOR",
                new Color(1f, 0.34f, 0.28f)
            );
            SpawnExplosionVfx();
            isFalling = !hitWall;
            fallVelocityY = hitWall ? 0f : 3.5f;
            isRespawning = true;
            respawnTimer = 0.85f;
        }

        private void ResetToTrackPosition(Vector3 worldPos, int dir)
        {
            currentDir = ((dir % 4) + 4) % 4;
            Vector3 vec = GetTravelVector();
            transform.position = worldPos + Vector3.up * 0.55f;
            transform.rotation = Quaternion.LookRotation(vec, Vector3.up);
            remoteTargetPos = transform.position;
            fallVelocityY = 0f;
            isFalling = false;
            StartNewTrailBar(transform.position);
        }

        private void UpdateCarHeadingVisual(float dt)
        {
            Quaternion targetRot = Quaternion.LookRotation(GetTravelVector(), Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, Mathf.Clamp01(dt * 18f));
        }

        private void StartNewTrailBar(Vector3 cornerWorldPos)
        {
            currentLegStartWorld = new Vector3(cornerWorldPos.x, 0.22f, cornerWorldPos.z);

            GameObject bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bar.name = $"TrailBar_{spawnedTrailBars.Count}";
            if (trailRoot != null) bar.transform.SetParent(trailRoot, true);

            Collider col = bar.GetComponent<Collider>();
            if (col != null) Destroy(col);

            Renderer rend = bar.GetComponent<Renderer>();
            if (rend != null && ribbonMaterial != null)
            {
                rend.sharedMaterial = ribbonMaterial;
            }

            bar.transform.position = currentLegStartWorld;
            bar.transform.localScale = new Vector3(0.55f, 0.36f, 0.55f);
            activeTrailBar = bar.transform;
            spawnedTrailBars.Add(bar);

            if (spawnedTrailBars.Count > 140 && spawnedTrailBars[0] != null)
            {
                Destroy(spawnedTrailBars[0]);
                spawnedTrailBars.RemoveAt(0);
            }
        }

        private void UpdateActiveTrailBar()
        {
            if (activeTrailBar == null) return;

            Vector3 endWorld = new Vector3(transform.position.x, 0.22f, transform.position.z);
            Vector3 diff = endWorld - currentLegStartWorld;
            float dist = diff.magnitude;
            if (dist < 0.05f) return;

            activeTrailBar.position = (currentLegStartWorld + endWorld) * 0.5f;
            if (Mathf.Abs(diff.z) >= Mathf.Abs(diff.x))
            {
                activeTrailBar.localScale = new Vector3(0.58f, 0.36f, dist + 0.52f);
            }
            else
            {
                activeTrailBar.localScale = new Vector3(dist + 0.52f, 0.36f, 0.58f);
            }
        }

        private void SpawnExplosionVfx()
        {
            if (explosionPrefab != null)
            {
                GameObject vfx = Instantiate(explosionPrefab, transform.position + Vector3.up * 0.4f, Quaternion.identity);
                Destroy(vfx, 2.5f);
            }
        }
    }
}
