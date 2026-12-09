using System;
using System.Collections.Generic;
using Photon.Pun;
using Photon.Realtime;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace DiepMultiplayer
{
    /// <summary>
    /// Orchestrates the 2-Player Split Screen Dancing Line mode:
    /// builds isolated parallel neon tracks, drives both split cameras, synchronizes Photon 2P inputs/poses,
    /// plays the selected copyrighted/non-copyrighted music track, and declares the match winner.
    /// </summary>
    [RequireComponent(typeof(PhotonView))]
    public class DancingLineModeController : MonoBehaviourPunCallbacks
    {
        public static DancingLineModeController Instance { get; private set; }

        [Header("Scene & UI References")]
        public GameObject dancingLineHudPanel;
        public TMP_Text songHeaderText;
        public TMP_Text countdownCenterText;
        public TMP_Text p1NameText;
        public TMP_Text p1StatusText;
        public Slider p1ProgressSlider;
        public TMP_Text p2NameText;
        public TMP_Text p2StatusText;
        public Slider p2ProgressSlider;
        public TMP_Text controlHintText;

        [Header("Optional Asset Overrides")]
        public Material skyboxMaterial;
        public GameObject explosionVfxPrefab;

        private static readonly Vector3 TrackOriginP1 = Vector3.zero;
        private static readonly Vector3 TrackOriginP2 = new Vector3(-8000f, 0f, 8000f);

        private DancingLineSongEntry activeSong;
        private DancingLineTrackData trackData;
        private DancingLineRunner runnerP1;
        private DancingLineRunner runnerP2;
        private DancingLineRunner localRunner;

        private Camera leftCam;
        private Camera rightCam;
        private CameraFollow disabledMainCamFollow;
        private AudioSource musicSource;
        private Transform worldRoot;

        public bool isSingleplayerMode { get; private set; } = false;
        public bool IsPaused => isPaused;
        public bool IsResumingCountdown => isResumingCountdown;

        private int localSlot = 0; // 0 = Left (Cyan P1), 1 = Right (Magenta P2)
        private string p1DisplayName = "Player 1";
        private string p2DisplayName = "Player 2";
        private GameObject splitDividerObj;
        private GameObject rightHudCardObj;

        private bool isInitialized = false;
        private bool countdownStarted = false;
        private bool matchRunning = false;
        private bool matchEnded = false;
        private bool isPaused = false;
        private bool isResumingCountdown = false;
        private bool localLeavingMatch = false;

        private int pauseOwnerActorNumber = -1;
        private string pauseOwnerName = "";
        private double resumeTargetNetTime = 0.0;
        private float offlineResumeCountdownTimer = 0f;
        private float pausedSongTime = 0f;
        private float pausedCountdownRemain = 0f;

        private double networkStartTime = 0.0;
        private float offlineCountdownTimer = 2.4f;
        private float currentSongTime = 0f;
        private float goBannerHideTimer = 0f;
        private float stateSyncAccumulator = 0f;

        private Material deckMaterial;
        private Material neonCyanMaterial;
        private Material neonMagentaMaterial;
        private Material diamondGoldMaterial;
        private Material finishGateMaterial;
        private Material obstacleWallMaterial;
        private Material bandBassMaterial;
        private Material bandMidMaterial;
        private Material bandHighMaterial;

        private Vector3 p1CamForward = new Vector3(0.42f, 0f, 0.91f);
        private Vector3 p2CamForward = new Vector3(0.42f, 0f, 0.91f);
        private readonly float[] spectrumBins = new float[64];
        private readonly List<RectTransform> freqEqBars = new List<RectTransform>();
        private TMP_Text p1EventText;
        private TMP_Text p2EventText;

        private void Awake()
        {
            if (Instance == null) Instance = this;
            else if (Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            PhotonView pv = GetComponent<PhotonView>();
            if (pv != null && pv.ViewID <= 0)
            {
                if (pv.sceneViewId <= 0) pv.sceneViewId = 2;
                pv.ViewID = pv.sceneViewId;
            }
        }

        private void OnDestroy()
        {
            Time.timeScale = 1f;
            if (leftCam != null)
            {
                leftCam.rect = new Rect(0f, 0f, 1f, 1f);
            }
            if (disabledMainCamFollow != null)
            {
                disabledMainCamFollow.enabled = true;
            }
            if (rightCam != null)
            {
                Destroy(rightCam.gameObject);
            }
            if (worldRoot != null)
            {
                Destroy(worldRoot.gameObject);
            }
            if (Instance == this)
            {
                Instance = null;
            }
        }

        /// <summary>
        /// Initializes Dancing Line track geometry, split screen cameras, audio playback, and HUD.
        /// Called by GameManager when active mode is GameModeType.DancingLine.
        /// </summary>
        public void BeginDancingLineMode(Material arenaSkybox, GameObject vfxFallback)
        {
            if (isInitialized) return;
            isInitialized = true;

            if (skyboxMaterial == null) skyboxMaterial = arenaSkybox;
            if (explosionVfxPrefab == null) explosionVfxPrefab = vfxFallback;
            if (explosionVfxPrefab == null)
            {
                explosionVfxPrefab = Resources.Load<GameObject>("TronExplosionVFX");
            }

            ResolveSceneHudIfNeeded();
            GamePauseUI.EnsureOnCanvas(dancingLineHudPanel != null && dancingLineHudPanel.transform.parent != null
                ? dancingLineHudPanel.transform.parent.gameObject
                : GameObject.Find("HUDCanvas"));
            HideStandardArenaObjects();

            activeSong = ResolveSelectedSong();
            if (activeSong != null && activeSong.useFrequencyAutoMap && activeSong.audioClip != null &&
                activeSong.audioClip.loadType == AudioClipLoadType.DecompressOnLoad &&
                (activeSong.turnDirections == null || activeSong.turnDirections.Count != activeSong.turnTimestamps.Count + 1))
            {
                DancingLineFrequencyAutoMapper.AnalyzeAudioClipIntoEntry(activeSong.audioClip, activeSong);
            }
            trackData = new DancingLineTrackData(activeSong, 2.85f);

            PrepareMaterials();
            SetupAudioSource();
            DeterminePlayerSlots();
            BuildBothTracksAndRunners();
            SetupSplitScreenCameras();
            UpdateSongHeaderAndNames();
            SetDancingHudVisible(true);

            // Kick off synchronized countdown
            if (PhotonNetwork.IsConnected && PhotonNetwork.InRoom)
            {
                if (PhotonNetwork.IsMasterClient)
                {
                    double startAt = PhotonNetwork.Time + 2.8;
                    string songId = activeSong != null ? activeSong.songId : "mr_brightside";
                    photonView.RPC(nameof(RPC_BeginDancingLineCountdown), RpcTarget.AllBuffered, songId, startAt);
                }
                else
                {
                    if (countdownCenterText != null)
                    {
                        countdownCenterText.gameObject.SetActive(true);
                        countdownCenterText.text = "MENUNGGU SINKRONISASI HOST...";
                    }
                }
            }
            else
            {
                countdownStarted = true;
                offlineCountdownTimer = 2.4f;
                if (countdownCenterText != null)
                {
                    countdownCenterText.gameObject.SetActive(true);
                }
            }
        }

        private void ResolveSceneHudIfNeeded()
        {
            if (dancingLineHudPanel == null)
            {
                dancingLineHudPanel = GameObject.Find("DancingLineHUDPanel");
            }
            if (dancingLineHudPanel != null)
            {
                if (songHeaderText == null) songHeaderText = FindChildText(dancingLineHudPanel.transform, "SongHeaderText");
                if (countdownCenterText == null) countdownCenterText = FindChildText(dancingLineHudPanel.transform, "CountdownCenterText");
                if (p1NameText == null) p1NameText = FindChildText(dancingLineHudPanel.transform, "P1NameText");
                if (p1StatusText == null) p1StatusText = FindChildText(dancingLineHudPanel.transform, "P1StatusText");
                if (p2NameText == null) p2NameText = FindChildText(dancingLineHudPanel.transform, "P2NameText");
                if (p2StatusText == null) p2StatusText = FindChildText(dancingLineHudPanel.transform, "P2StatusText");
                if (controlHintText == null) controlHintText = FindChildText(dancingLineHudPanel.transform, "ControlHintText");

                if (p1ProgressSlider == null)
                {
                    Transform s1 = dancingLineHudPanel.transform.Find("LeftHudCard/P1ProgressSlider");
                    if (s1 != null) p1ProgressSlider = s1.GetComponent<Slider>();
                }
                if (p2ProgressSlider == null)
                {
                    Transform s2 = dancingLineHudPanel.transform.Find("RightHudCard/P2ProgressSlider");
                    if (s2 != null) p2ProgressSlider = s2.GetComponent<Slider>();
                }

                Transform divTf = dancingLineHudPanel.transform.Find("SplitDivider");
                if (divTf != null) splitDividerObj = divTf.gameObject;

                Transform rightTf = dancingLineHudPanel.transform.Find("RightHudCard");
                if (rightTf != null) rightHudCardObj = rightTf.gameObject;

                Transform leftTf = dancingLineHudPanel.transform.Find("LeftHudCard");
                if (leftTf != null && p1EventText == null)
                {
                    p1EventText = EnsureEventPopupText(leftTf, "P1EventText", new Vector2(0f, -110f));
                }
                if (rightTf != null && p2EventText == null)
                {
                    p2EventText = EnsureEventPopupText(rightTf, "P2EventText", new Vector2(0f, -110f));
                }

                EnsureFrequencyEqualizerHud();
            }
        }

        private TMP_Text EnsureEventPopupText(Transform cardParent, string objName, Vector2 anchoredPos)
        {
            Transform existing = cardParent.Find(objName);
            if (existing != null && existing.TryGetComponent(out TMP_Text exTmp))
                return exTmp;

            GameObject obj = new GameObject(objName, typeof(RectTransform));
            obj.transform.SetParent(cardParent, false);
            RectTransform rt = obj.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = new Vector2(420f, 38f);
            TMP_Text txt = obj.AddComponent<TextMeshProUGUI>();
            txt.text = "";
            txt.fontSize = 21f;
            txt.fontStyle = FontStyles.Bold | FontStyles.Italic;
            txt.alignment = TextAlignmentOptions.Center;
            txt.raycastTarget = false;
            return txt;
        }

        private void EnsureFrequencyEqualizerHud()
        {
            freqEqBars.Clear();
            if (dancingLineHudPanel == null) return;

            Transform strip = dancingLineHudPanel.transform.Find("FreqEqualizerStrip");
            if (strip == null)
            {
                GameObject stripObj = new GameObject("FreqEqualizerStrip", typeof(RectTransform));
                stripObj.transform.SetParent(dancingLineHudPanel.transform, false);
                RectTransform srt = stripObj.GetComponent<RectTransform>();
                srt.anchorMin = new Vector2(0.5f, 1f);
                srt.anchorMax = new Vector2(0.5f, 1f);
                srt.pivot = new Vector2(0.5f, 1f);
                srt.anchoredPosition = new Vector2(0f, -72f);
                srt.sizeDelta = new Vector2(240f, 26f);
                strip = stripObj.transform;

                int barCount = 8;
                float barWidth = 18f;
                float spacing = 26f;
                float startX = -((barCount - 1) * spacing) * 0.5f;
                for (int i = 0; i < barCount; i++)
                {
                    GameObject b = new GameObject($"EqBar_{i}", typeof(RectTransform));
                    b.transform.SetParent(strip, false);
                    RectTransform brt = b.GetComponent<RectTransform>();
                    brt.anchorMin = new Vector2(0.5f, 1f);
                    brt.anchorMax = new Vector2(0.5f, 1f);
                    brt.pivot = new Vector2(0.5f, 1f);
                    brt.anchoredPosition = new Vector2(startX + i * spacing, 0f);
                    brt.sizeDelta = new Vector2(barWidth, 6f);
                    Image img = b.AddComponent<Image>();
                    img.color = i < 3
                        ? new Color(0f, 0.92f, 1f, 0.9f)
                        : (i < 6 ? new Color(0.78f, 0.35f, 1f, 0.9f) : new Color(1f, 0.84f, 0.25f, 0.9f));
                    img.raycastTarget = false;
                    freqEqBars.Add(brt);
                }
            }
            else
            {
                for (int i = 0; i < strip.childCount; i++)
                {
                    if (strip.GetChild(i) is RectTransform rt) freqEqBars.Add(rt);
                }
            }
        }

        private TMP_Text FindChildText(Transform root, string childName)
        {
            TMP_Text[] all = root.GetComponentsInChildren<TMP_Text>(true);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null && all[i].name == childName)
                    return all[i];
            }
            return null;
        }

        private void SetDancingHudVisible(bool visible)
        {
            if (dancingLineHudPanel != null)
            {
                dancingLineHudPanel.SetActive(visible);
            }
            if (visible)
            {
                if (splitDividerObj != null) splitDividerObj.SetActive(!isSingleplayerMode);
                if (rightHudCardObj != null) rightHudCardObj.SetActive(!isSingleplayerMode);
            }
        }

        private void HideStandardArenaObjects()
        {
            string[] namesToHide =
            {
                "ArenaFloor", "ArenaWalls", "ArenaSpawner",
                "PlayerHUDPanel", "BombTagHUDPanel", "LeaderboardPanel"
            };
            for (int i = 0; i < namesToHide.Length; i++)
            {
                GameObject obj = GameObject.Find(namesToHide[i]);
                if (obj != null) obj.SetActive(false);
            }
        }

        private DancingLineSongEntry ResolveSelectedSong()
        {
            string songId = PlayerPrefs.GetString(ManajerJaringan.PrefSongIdKey, "mr_brightside");
            if (PhotonNetwork.IsConnected && PhotonNetwork.InRoom &&
                PhotonNetwork.CurrentRoom != null &&
                PhotonNetwork.CurrentRoom.CustomProperties != null &&
                PhotonNetwork.CurrentRoom.CustomProperties.TryGetValue(ManajerJaringan.SongIdPropKey, out object sVal) &&
                sVal != null && !string.IsNullOrEmpty(sVal.ToString()))
            {
                songId = sVal.ToString();
            }

            DancingLineSongCatalog catalog = Resources.Load<DancingLineSongCatalog>("DancingLineCatalog");
            if (catalog != null)
            {
                DancingLineSongEntry found = catalog.FindById(songId);
                if (found != null) return found;
                if (catalog.songs.Count > 0 && catalog.songs[0] != null) return catalog.songs[0];
            }

            // Fallback emergency entry if asset catalog has not been generated yet
            return new DancingLineSongEntry
            {
                songId = "mr_brightside",
                title = "Mr. Brightside",
                artist = "The Killers",
                isCopyright = true,
                bpm = 148f,
                firstBeatOffset = 0.24f,
                trackDurationSeconds = 95f,
                moveSpeed = 14f,
                turnTimestamps = new List<float>
                {
                    1.89f, 3.51f, 5.14f, 6.76f, 8.38f, 10.00f, 11.62f, 13.24f,
                    14.86f, 16.49f, 18.11f, 19.73f, 21.35f, 22.97f, 24.59f, 26.22f
                }
            };
        }

        private void PrepareMaterials()
        {
            Shader litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

            Material floorRef = null;
            GameObject floorObj = GameObject.Find("ArenaFloor");
            if (floorObj != null && floorObj.TryGetComponent(out Renderer floorRend))
            {
                floorRef = floorRend.sharedMaterial;
            }

            deckMaterial = floorRef != null ? new Material(floorRef) : new Material(litShader);
            deckMaterial.color = new Color(0.06f, 0.08f, 0.14f, 1f);
            if (deckMaterial.HasProperty("_BaseColor"))
                deckMaterial.SetColor("_BaseColor", new Color(0.06f, 0.08f, 0.14f, 1f));
            if (deckMaterial.HasProperty("_Smoothness"))
                deckMaterial.SetFloat("_Smoothness", 0.65f);

            neonCyanMaterial = CreateEmissiveMaterial(litShader, new Color(0f, 0.9f, 1f), 2.2f);
            neonMagentaMaterial = CreateEmissiveMaterial(litShader, new Color(1f, 0.18f, 0.52f), 2.2f);
            diamondGoldMaterial = CreateEmissiveMaterial(litShader, new Color(1f, 0.84f, 0.15f), 2.5f);
            finishGateMaterial = CreateEmissiveMaterial(litShader, new Color(0.25f, 1f, 0.58f), 2.6f);
            obstacleWallMaterial = CreateEmissiveMaterial(litShader, new Color(1f, 0.2f, 0.22f), 2.4f);
            bandBassMaterial = CreateEmissiveMaterial(litShader, new Color(0f, 0.92f, 1f), 2.3f);
            bandMidMaterial = CreateEmissiveMaterial(litShader, new Color(0.78f, 0.3f, 1f), 2.3f);
            bandHighMaterial = CreateEmissiveMaterial(litShader, new Color(1f, 0.84f, 0.22f), 2.3f);
        }

        private Material CreateEmissiveMaterial(Shader shader, Color baseColor, float intensity)
        {
            Material mat = new Material(shader);
            mat.color = baseColor;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
            if (mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", baseColor * intensity);
            }
            return mat;
        }

        private void SetupAudioSource()
        {
            musicSource = gameObject.GetComponent<AudioSource>();
            if (musicSource == null) musicSource = gameObject.AddComponent<AudioSource>();
            musicSource.playOnAwake = false;
            musicSource.loop = false;
            musicSource.spatialBlend = 0f;
            if (activeSong != null && activeSong.audioClip != null)
            {
                musicSource.clip = activeSong.audioClip;
            }
            SyncMusicVolume();
        }

        private void SyncMusicVolume()
        {
            if (musicSource == null) return;
            if (SoundManager.Instance != null)
            {
                musicSource.mute = SoundManager.Instance.isMuted;
                musicSource.volume = Mathf.Clamp01(SoundManager.Instance.bgmVolume);
            }
            else
            {
                musicSource.volume = 0.7f;
            }
        }

        private void DeterminePlayerSlots()
        {
            bool onlineRoom = PhotonNetwork.IsConnected && PhotonNetwork.InRoom;
            if (onlineRoom && PhotonNetwork.PlayerList.Length >= 2)
            {
                isSingleplayerMode = false;
                Player[] sorted = (Player[])PhotonNetwork.PlayerList.Clone();
                Array.Sort(sorted, (a, b) => a.ActorNumber.CompareTo(b.ActorNumber));
                p1DisplayName = string.IsNullOrEmpty(sorted[0].NickName) ? "Player 1" : sorted[0].NickName;
                p2DisplayName = string.IsNullOrEmpty(sorted[1].NickName) ? "Player 2" : sorted[1].NickName;

                localSlot = (PhotonNetwork.LocalPlayer.ActorNumber == sorted[0].ActorNumber) ? 0 : 1;
                if (localSlot == 0) p1DisplayName += " (ANDA)";
                else p2DisplayName += " (ANDA)";
            }
            else if (onlineRoom && PhotonNetwork.PlayerList.Length == 1)
            {
                isSingleplayerMode = true;
                localSlot = 0;
                string nick = string.IsNullOrEmpty(PhotonNetwork.LocalPlayer.NickName) ? "Player 1" : PhotonNetwork.LocalPlayer.NickName;
                p1DisplayName = nick + " (SOLO)";
                p2DisplayName = "";
            }
            else
            {
                int prefCount = PlayerPrefs.GetInt(ManajerJaringan.PrefDancingLinePlayerCountKey, 1);
                isSingleplayerMode = (prefCount != 2);
                localSlot = 0;
                string localNick = !string.IsNullOrEmpty(PhotonNetwork.NickName)
                    ? PhotonNetwork.NickName
                    : "Player 1";
                p1DisplayName = localNick + (isSingleplayerMode ? " (SOLO)" : " (ANDA)");
                p2DisplayName = "Rival AI / P2 [▲]";
            }
        }

        private void BuildBothTracksAndRunners()
        {
            if (worldRoot != null) Destroy(worldRoot.gameObject);
            worldRoot = new GameObject("DancingLineWorldRoot").transform;

            bool online2P = PhotonNetwork.IsConnected && PhotonNetwork.InRoom && PhotonNetwork.PlayerList.Length >= 2;
            bool p1Local = !online2P || localSlot == 0;
            bool p2Local = online2P && localSlot == 1;
            bool p2Bot = !online2P && !isSingleplayerMode;

            List<GameObject> p1Diamonds = BuildSingleTrackGeometry(worldRoot, "Track_P1_Cyan", TrackOriginP1, neonCyanMaterial);

            GameObject p1Obj = new GameObject("DancingRunner_P1");
            p1Obj.transform.SetParent(worldRoot, false);
            runnerP1 = p1Obj.AddComponent<DancingLineRunner>();
            runnerP1.Initialize(
                0, TrackOriginP1, trackData,
                new Color(0f, 0.92f, 1f), neonCyanMaterial, explosionVfxPrefab,
                p1Local, false, CloneCarVisual("PlayerTank", new Color(0f, 0.9f, 1f)), p1Diamonds
            );

            if (!isSingleplayerMode)
            {
                List<GameObject> p2Diamonds = BuildSingleTrackGeometry(worldRoot, "Track_P2_Magenta", TrackOriginP2, neonMagentaMaterial);

                GameObject p2Obj = new GameObject("DancingRunner_P2");
                p2Obj.transform.SetParent(worldRoot, false);
                runnerP2 = p2Obj.AddComponent<DancingLineRunner>();
                runnerP2.Initialize(
                    1, TrackOriginP2, trackData,
                    new Color(1f, 0.2f, 0.55f), neonMagentaMaterial, explosionVfxPrefab,
                    p2Local, p2Bot, CloneCarVisual("BotTank", new Color(1f, 0.2f, 0.52f)), p2Diamonds
                );
            }
            else
            {
                runnerP2 = null;
            }

            localRunner = (!isSingleplayerMode && localSlot == 1 && online2P) ? runnerP2 : runnerP1;
        }

        private List<GameObject> BuildSingleTrackGeometry(Transform parent, string rootName, Vector3 origin, Material neonTrimMat)
        {
            GameObject root = new GameObject(rootName);
            root.transform.SetParent(parent, false);
            root.transform.position = origin;

            float width = trackData.halfWidth * 2f;
            float rimWidth = width + 0.65f;

            for (int i = 0; i < trackData.segments.Count; i++)
            {
                DancingLineTrackData.Segment seg = trackData.segments[i];
                Vector3 center = (seg.localStart + seg.localEnd) * 0.5f;
                float len = Vector3.Distance(seg.localStart, seg.localEnd);
                bool alongZ = (seg.dir == 0 || seg.dir == 2);

                // Main driveable platform (top flush at Y = 0)
                GameObject deck = CreateStaticBlock($"Deck_{i}", root.transform, deckMaterial);
                deck.transform.localPosition = new Vector3(center.x, -0.35f, center.z);
                deck.transform.localScale = alongZ
                    ? new Vector3(width, 0.7f, len + width)
                    : new Vector3(len + width, 0.7f, width);

                // Slightly wider emissive under-rim creates crisp seamless L-corner glowing borders
                GameObject rim = CreateStaticBlock($"Rim_{i}", root.transform, neonTrimMat);
                rim.transform.localPosition = new Vector3(center.x, -0.48f, center.z);
                rim.transform.localScale = alongZ
                    ? new Vector3(rimWidth, 0.56f, len + rimWidth)
                    : new Vector3(len + rimWidth, 0.56f, rimWidth);
            }

            // Frequency-Colored Corner Direction Indicators (Low = Cyan, Mid = Violet, High = Gold)
            // plus Snare accent strips & towering Drop Gate rings
            for (int i = 0; i < trackData.cornerMarkers.Count; i++)
            {
                DancingLineTrackData.CornerMarker marker = trackData.cornerMarkers[i];
                Material bandMat = marker.frequencyBand == 0 ? bandBassMaterial : (marker.frequencyBand == 2 ? bandHighMaterial : bandMidMaterial);
                Vector3 nextVec = DancingLineFrequencyAutoMapper.DirToVector(marker.nextDir);

                GameObject arrowPad = CreateStaticBlock($"FreqArrow_{i}", root.transform, bandMat);
                arrowPad.transform.localPosition = marker.localPos + nextVec * 1.15f;
                arrowPad.transform.localRotation = Quaternion.LookRotation(nextVec, Vector3.up);
                arrowPad.transform.localScale = new Vector3(0.95f, 0.08f, 2.2f);

                if (marker.beatTrigger == (int)DancingLineBeatTrigger.Snare)
                {
                    GameObject snareBar = CreateStaticBlock($"SnareAccent_{i}", root.transform, diamondGoldMaterial);
                    snareBar.transform.localPosition = marker.localPos + Vector3.up * 0.05f;
                    snareBar.transform.localRotation = Quaternion.LookRotation(nextVec, Vector3.up);
                    snareBar.transform.localScale = new Vector3(3.4f, 0.09f, 0.38f);
                }

                if (marker.sectionType == (int)DancingLineSectionType.Drop)
                {
                    Vector3 side = new Vector3(-nextVec.z, 0f, nextVec.x);
                    GameObject pL = CreateStaticBlock($"DropPillarL_{i}", root.transform, diamondGoldMaterial);
                    pL.transform.localPosition = marker.localPos - side * (width * 0.56f) + Vector3.up * 1.9f;
                    pL.transform.localScale = new Vector3(0.45f, 3.8f, 0.45f);

                    GameObject pR = CreateStaticBlock($"DropPillarR_{i}", root.transform, diamondGoldMaterial);
                    pR.transform.localPosition = marker.localPos + side * (width * 0.56f) + Vector3.up * 1.9f;
                    pR.transform.localScale = new Vector3(0.45f, 3.8f, 0.45f);
                }
            }

            // Outer Turn Bumper Walls ("Menabrak" hits deduct score instead of killing)
            for (int i = 0; i < trackData.cornerObstacles.Count; i++)
            {
                DancingLineTrackData.CornerObstacle obs = trackData.cornerObstacles[i];
                GameObject wall = CreateStaticBlock($"TurnBarrier_{i}", root.transform, obstacleWallMaterial);
                wall.transform.localPosition = obs.localCenter;
                wall.transform.localScale = obs.size;
            }

            // Corner Beat Diamonds
            List<GameObject> diamondObjs = new List<GameObject>();
            for (int i = 0; i < trackData.diamondLocalPositions.Count; i++)
            {
                GameObject d = GameObject.CreatePrimitive(PrimitiveType.Cube);
                d.name = $"BeatDiamond_{i}";
                d.transform.SetParent(root.transform, false);
                d.transform.localPosition = trackData.diamondLocalPositions[i];
                d.transform.localRotation = Quaternion.Euler(45f, 45f, 0f);
                d.transform.localScale = Vector3.one * 0.68f;
                Collider col = d.GetComponent<Collider>();
                if (col != null) Destroy(col);
                Renderer r = d.GetComponent<Renderer>();
                if (r != null && diamondGoldMaterial != null) r.sharedMaterial = diamondGoldMaterial;
                diamondObjs.Add(d);
            }

            // Finish Gate Arch at finishLocalPos
            DancingLineTrackData.Segment lastSeg = trackData.segments[trackData.segments.Count - 1];
            Vector3 finishLocal = trackData.finishLocalPos;
            bool finishAlongZ = (lastSeg.dir == 0 || lastSeg.dir == 2);
            Vector3 sideAxis = finishAlongZ ? Vector3.right : Vector3.forward;

            GameObject gateRoot = new GameObject("FinishGate");
            gateRoot.transform.SetParent(root.transform, false);
            gateRoot.transform.localPosition = finishLocal;

            GameObject leftPillar = CreateStaticBlock("LeftPillar", gateRoot.transform, finishGateMaterial);
            leftPillar.transform.localPosition = -sideAxis * (width * 0.52f) + Vector3.up * 2.4f;
            leftPillar.transform.localScale = new Vector3(0.55f, 4.8f, 0.55f);

            GameObject rightPillar = CreateStaticBlock("RightPillar", gateRoot.transform, finishGateMaterial);
            rightPillar.transform.localPosition = sideAxis * (width * 0.52f) + Vector3.up * 2.4f;
            rightPillar.transform.localScale = new Vector3(0.55f, 4.8f, 0.55f);

            GameObject crossBar = CreateStaticBlock("CrossBar", gateRoot.transform, finishGateMaterial);
            crossBar.transform.localPosition = Vector3.up * 4.8f;
            crossBar.transform.localScale = finishAlongZ
                ? new Vector3(width + 0.9f, 0.6f, 0.65f)
                : new Vector3(0.65f, 0.6f, width + 0.9f);

            return diamondObjs;
        }

        private GameObject CreateStaticBlock(string name, Transform parent, Material mat)
        {
            GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
            obj.name = name;
            obj.transform.SetParent(parent, false);
            Collider col = obj.GetComponent<Collider>();
            if (col != null) Destroy(col);
            Renderer rend = obj.GetComponent<Renderer>();
            if (rend != null && mat != null) rend.sharedMaterial = mat;
            return obj;
        }

        private GameObject CloneCarVisual(string prefabResourceName, Color fallbackColor)
        {
            GameObject tankPrefab = Resources.Load<GameObject>(prefabResourceName);
            Transform srcVisual = tankPrefab != null ? tankPrefab.transform.Find("TronCycleVisual") : null;

            if (srcVisual != null)
            {
                GameObject clone = Instantiate(srcVisual.gameObject);
                clone.name = "CarVisualClone";
                foreach (Collider c in clone.GetComponentsInChildren<Collider>(true)) Destroy(c);
                foreach (Rigidbody rb in clone.GetComponentsInChildren<Rigidbody>(true)) Destroy(rb);
                return clone;
            }

            // Sleek prism fallback if prefab not found
            GameObject fallback = GameObject.CreatePrimitive(PrimitiveType.Cube);
            fallback.name = "FallbackRunnerBody";
            Collider fc = fallback.GetComponent<Collider>();
            if (fc != null) Destroy(fc);
            fallback.transform.localScale = new Vector3(1.1f, 0.6f, 2.2f);
            Renderer r = fallback.GetComponent<Renderer>();
            if (r != null)
            {
                r.sharedMaterial = CreateEmissiveMaterial(
                    Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"),
                    fallbackColor, 1.5f);
            }
            return fallback;
        }

        private void SetupSplitScreenCameras()
        {
            leftCam = Camera.main;
            if (leftCam != null)
            {
                disabledMainCamFollow = leftCam.GetComponent<CameraFollow>();
                if (disabledMainCamFollow != null) disabledMainCamFollow.enabled = false;
                leftCam.rect = isSingleplayerMode
                    ? new Rect(0f, 0f, 1f, 1f)
                    : new Rect(0f, 0f, 0.498f, 1f);
                leftCam.fieldOfView = 56f;
                leftCam.farClipPlane = 420f;
                leftCam.clearFlags = skyboxMaterial != null ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
                leftCam.backgroundColor = new Color(0.01f, 0.02f, 0.05f);
            }

            if (!isSingleplayerMode)
            {
                GameObject rightCamObj = new GameObject("DancingLineCamera_P2");
                rightCam = rightCamObj.AddComponent<Camera>();
                rightCam.rect = new Rect(0.502f, 0f, 0.498f, 1f);
                rightCam.fieldOfView = 56f;
                rightCam.farClipPlane = 420f;
                rightCam.depth = leftCam != null ? leftCam.depth + 0.1f : 0f;
                rightCam.clearFlags = skyboxMaterial != null ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
                rightCam.backgroundColor = new Color(0.01f, 0.02f, 0.05f);

                if (skyboxMaterial != null)
                {
                    Skybox sb = rightCamObj.AddComponent<Skybox>();
                    sb.material = skyboxMaterial;
                }
            }
            else
            {
                rightCam = null;
            }

            SnapSplitCamerasImmediate();
        }

        private void SnapSplitCamerasImmediate()
        {
            p1CamForward = runnerP1 != null ? (runnerP1.GetTravelVector() + new Vector3(0.32f, 0f, 0.32f)).normalized : new Vector3(0.4f, 0f, 0.9f);
            p2CamForward = runnerP2 != null ? (runnerP2.GetTravelVector() + new Vector3(0.32f, 0f, 0.32f)).normalized : new Vector3(0.4f, 0f, 0.9f);

            if (leftCam != null && runnerP1 != null)
            {
                Vector3 p = runnerP1.transform.position;
                leftCam.transform.position = p - p1CamForward * 13.5f + Vector3.up * 16.0f;
                leftCam.transform.LookAt(p + p1CamForward * 4.5f);
            }
            if (rightCam != null && runnerP2 != null)
            {
                Vector3 p = runnerP2.transform.position;
                rightCam.transform.position = p - p2CamForward * 13.5f + Vector3.up * 16.0f;
                rightCam.transform.LookAt(p + p2CamForward * 4.5f);
            }
        }

        private void Update()
        {
            if (!isInitialized) return;

            SyncMusicVolume();

            if (!isSingleplayerMode && !matchEnded && !localLeavingMatch &&
                PhotonNetwork.IsConnected && PhotonNetwork.InRoom && PhotonNetwork.PlayerList.Length < 2)
            {
                HandleOpponentAbandonedMatch("Lawan");
                return;
            }

            if (isPaused)
            {
                UpdateSplitHud();
                return;
            }

            if (isResumingCountdown)
            {
                UpdateResumeCountdown();
                UpdateSplitHud();
                return;
            }

            if (countdownStarted && !matchRunning && !matchEnded)
            {
                UpdateCountdown();
            }

            if (matchRunning && !matchEnded)
            {
                HandleInputs();

                float dt = Time.deltaTime;
                currentSongTime = (musicSource != null && musicSource.clip != null && musicSource.isPlaying)
                    ? musicSource.time
                    : (currentSongTime + dt);

                if (goBannerHideTimer > 0f)
                {
                    goBannerHideTimer -= dt;
                    if (goBannerHideTimer <= 0f && countdownCenterText != null)
                    {
                        countdownCenterText.gameObject.SetActive(false);
                    }
                }

                UpdateLiveSpectrumFeedback(dt);

                bool p1Gem = false, p1Fin = false, p1HitWall = false;
                bool p2Gem = false, p2Fin = false, p2HitWall = false;
                bool p1Crash = runnerP1 != null && runnerP1.TickRunner(dt, currentSongTime, true, out p1Gem, out p1Fin, out p1HitWall);
                bool p2Crash = runnerP2 != null && runnerP2.TickRunner(dt, currentSongTime, true, out p2Gem, out p2Fin, out p2HitWall);

                HandleTickFeedback(runnerP1, p1Crash, p1HitWall, p1Gem);
                HandleTickFeedback(runnerP2, p2Crash, p2HitWall, p2Gem);

                if (!isSingleplayerMode && PhotonNetwork.IsConnected && PhotonNetwork.InRoom)
                {
                    stateSyncAccumulator += dt;
                    if (stateSyncAccumulator >= 0.08f && localRunner != null)
                    {
                        stateSyncAccumulator = 0f;
                        Vector3 pos = localRunner.transform.position;
                        photonView.RPC(
                            nameof(RPC_SyncRunnerState),
                            RpcTarget.Others,
                            localSlot,
                            localRunner.currentDir,
                            pos.x,
                            pos.z,
                            localRunner.score,
                            localRunner.combo,
                            localRunner.crashCount,
                            localRunner.diamondsCollected,
                            localRunner.isFinished,
                            localRunner.progress01
                        );
                    }
                }

                CheckMatchEndConditions(p1Fin, p2Fin);
            }

            UpdateSplitHud();
        }

        private void UpdateLiveSpectrumFeedback(float dt)
        {
            if (musicSource == null || !musicSource.isPlaying) return;

            musicSource.GetSpectrumData(spectrumBins, 0, FFTWindow.BlackmanHarris);

            float bassEnergy = (spectrumBins[0] + spectrumBins[1] + spectrumBins[2] + spectrumBins[3]) * 9.0f;
            float clampedBass = Mathf.Clamp01(bassEnergy);

            if (neonCyanMaterial != null && neonCyanMaterial.HasProperty("_EmissionColor"))
            {
                neonCyanMaterial.SetColor("_EmissionColor", new Color(0f, 0.9f, 1f) * (1.8f + clampedBass * 2.2f));
            }
            if (neonMagentaMaterial != null && neonMagentaMaterial.HasProperty("_EmissionColor"))
            {
                neonMagentaMaterial.SetColor("_EmissionColor", new Color(1f, 0.18f, 0.52f) * (1.8f + clampedBass * 2.2f));
            }

            for (int i = 0; i < freqEqBars.Count; i++)
            {
                RectTransform rt = freqEqBars[i];
                if (rt == null) continue;
                int binIdx = Mathf.Clamp(i * 3 + 1, 0, spectrumBins.Length - 1);
                float targetH = Mathf.Clamp(4f + spectrumBins[binIdx] * 180f, 4f, 26f);
                Vector2 sz = rt.sizeDelta;
                sz.y = Mathf.Lerp(sz.y, targetH, Mathf.Clamp01(dt * 18f));
                rt.sizeDelta = sz;
            }
        }

        private void LateUpdate()
        {
            if (!isInitialized) return;

            float dt = Time.deltaTime;
            UpdateSingleCameraFollow(leftCam, runnerP1, ref p1CamForward, dt);
            UpdateSingleCameraFollow(rightCam, runnerP2, ref p2CamForward, dt);
        }

        private void UpdateSingleCameraFollow(Camera cam, DancingLineRunner target, ref Vector3 camForward, float dt)
        {
            if (cam == null || target == null) return;

            Vector3 desiredHeading = (target.GetTravelVector() + new Vector3(0.28f, 0f, 0.28f)).normalized;
            camForward = Vector3.Slerp(camForward, desiredHeading, Mathf.Clamp01(dt * 2.15f)).normalized;

            Vector3 anchor = new Vector3(target.transform.position.x, 0.5f, target.transform.position.z);
            Vector3 desiredPos = anchor - camForward * 13.5f + Vector3.up * 16.0f;
            cam.transform.position = Vector3.Lerp(cam.transform.position, desiredPos, Mathf.Clamp01(dt * 10f));
            cam.transform.LookAt(anchor + camForward * 4.5f);
        }

        private void UpdateCountdown()
        {
            float remain;
            if (PhotonNetwork.IsConnected && PhotonNetwork.InRoom)
            {
                remain = (float)(networkStartTime - PhotonNetwork.Time);
            }
            else
            {
                offlineCountdownTimer -= Time.deltaTime;
                remain = offlineCountdownTimer;
            }

            if (remain > 0f)
            {
                if (countdownCenterText != null)
                {
                    int ceilSec = Mathf.Clamp(Mathf.CeilToInt(remain), 1, 5);
                    countdownCenterText.gameObject.SetActive(true);
                    countdownCenterText.text = $"SIAP... {ceilSec}";
                    countdownCenterText.color = new Color(0.36f, 0.94f, 1f);
                }
            }
            else
            {
                StartGameplayAndMusic();
            }
        }

        private void StartGameplayAndMusic()
        {
            matchRunning = true;
            currentSongTime = 0f;

            if (musicSource != null && musicSource.clip != null)
            {
                musicSource.time = 0f;
                musicSource.Play();
            }

            if (countdownCenterText != null)
            {
                countdownCenterText.gameObject.SetActive(true);
                countdownCenterText.text = "GO! IKUTI IRAMA!";
                countdownCenterText.color = new Color(0.45f, 1f, 0.55f);
                goBannerHideTimer = 1.1f;
            }
        }

        private void HandleInputs()
        {
            if (isPaused || isResumingCountdown || GamePauseUI.IsPauseMenuOpen)
            {
                return;
            }
            if (GameManager.Instance != null && GameManager.Instance.gameOverUI != null &&
                GameManager.Instance.gameOverUI.IsVisible)
            {
                return;
            }

#if ENABLE_INPUT_SYSTEM
            Keyboard kb = Keyboard.current;

            bool turnSmart = false;
            bool turnLeft = false;
            bool turnRight = false;
            Mouse mouse = Mouse.current;

            if (kb != null)
            {
                if (kb.spaceKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame)
                    turnSmart = true;
                else if (kb.aKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame)
                    turnLeft = true;
                else if (kb.dKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame)
                    turnRight = true;
            }

            if (mouse != null && mouse.leftButton.wasPressedThisFrame)
            {
                bool overUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
                if (!overUi)
                    turnSmart = true;
            }

            if ((turnSmart || turnLeft || turnRight) && localRunner != null && !localRunner.isRespawning && !localRunner.isFinished)
            {
                if (turnLeft) localRunner.TurnLeft90(currentSongTime);
                else if (turnRight) localRunner.TurnRight90(currentSongTime);
                else localRunner.TriggerSmartBeatTurn(currentSongTime);

                if (SoundManager.Instance != null) SoundManager.Instance.PlayButtonClick();

                if (!isSingleplayerMode && PhotonNetwork.IsConnected && PhotonNetwork.InRoom)
                {
                    Vector3 pos = localRunner.transform.position;
                    photonView.RPC(
                        nameof(RPC_SyncTurn),
                        RpcTarget.Others,
                        localSlot,
                        localRunner.currentDir,
                        pos.x,
                        pos.z
                    );
                }
            }

            // Offline local 2-player testing support on P2 right split screen via UpArrow/RightShift (smart) or J/L
            bool online2P = PhotonNetwork.IsConnected && PhotonNetwork.InRoom && PhotonNetwork.PlayerList.Length >= 2;
            if (!isSingleplayerMode && !online2P && kb != null && runnerP2 != null)
            {
                bool p2Smart = kb.upArrowKey.wasPressedThisFrame || kb.rightShiftKey.wasPressedThisFrame;
                bool p2Left = kb.jKey.wasPressedThisFrame;
                bool p2Right = kb.lKey.wasPressedThisFrame;
                if (p2Smart || p2Left || p2Right)
                {
                    if (runnerP2.isBotAI)
                    {
                        runnerP2.SwitchOfflineAIToManual();
                        p2DisplayName = "Player 2 (MANUAL)";
                        UpdateSongHeaderAndNames();
                    }
                    if (p2Left) runnerP2.TurnLeft90(currentSongTime);
                    else if (p2Right) runnerP2.TurnRight90(currentSongTime);
                    else runnerP2.TriggerSmartBeatTurn(currentSongTime);
                }
            }
#endif
        }

        private void HandleTickFeedback(DancingLineRunner runner, bool penalized, bool hitWall, bool diamondPicked)
        {
            if (runner == null) return;

            if (diamondPicked && SoundManager.Instance != null)
            {
                SoundManager.Instance.PlayPowerUp(PowerUpType.SpeedBoost, runner.transform.position, runner == localRunner);
            }

            if (penalized)
            {
                if (SoundManager.Instance != null)
                {
                    SoundManager.Instance.PlayExplosion(runner.transform.position);
                }

                if (!isSingleplayerMode && PhotonNetwork.IsConnected && PhotonNetwork.InRoom && runner == localRunner)
                {
                    photonView.RPC(nameof(RPC_NotifyPenalty), RpcTarget.Others, localSlot, runner.score, runner.crashCount, hitWall);
                }
            }
        }

        private void CheckMatchEndConditions(bool p1Fin, bool p2Fin)
        {
            if (matchEnded || runnerP1 == null) return;

            if (isSingleplayerMode)
            {
                if (runnerP1.isFinished || p1Fin || (activeSong != null && currentSongTime >= activeSong.trackDurationSeconds + 0.8f))
                {
                    string rank = runnerP1.score >= 5500 ? "S" : (runnerP1.score >= 3800 ? "A" : (runnerP1.score >= 2000 ? "B" : "C"));
                    string summary =
                        $"Skor Akhir: <b><color=#FFD700>{runnerP1.score:N0}</color></b> (Rank {rank})\n" +
                        $"Max Combo: x{runnerP1.maxCombo}  |  Gem: {runnerP1.diamondsCollected}  |  Menabrak/Jatuh: {runnerP1.crashCount}x";
                    ApplyDancingLineMatchResult(0, "Lagu selesai! Nilai berdasarkan irama, diamond & akurasi.", summary);
                }
                return;
            }

            if (runnerP2 == null) return;

            // Authoritative determination runs on Master Client online (or local offline)
            if (PhotonNetwork.IsConnected && PhotonNetwork.InRoom && !PhotonNetwork.IsMasterClient)
                return;

            bool bothFinished = (runnerP1.isFinished || p1Fin) && (runnerP2.isFinished || p2Fin);
            bool songEnded = activeSong != null && currentSongTime >= activeSong.trackDurationSeconds + 0.8f;

            if (bothFinished || songEnded)
            {
                int winnerSlot = ResolveScoreWinnerSlot(out string reason);
                string summary =
                    $"P1: <b>{runnerP1.score:N0}</b> pts ({Mathf.RoundToInt(runnerP1.progress01 * 100f)}%, Gem {runnerP1.diamondsCollected}, Crash {runnerP1.crashCount}x)\n" +
                    $"P2: <b>{runnerP2.score:N0}</b> pts ({Mathf.RoundToInt(runnerP2.progress01 * 100f)}%, Gem {runnerP2.diamondsCollected}, Crash {runnerP2.crashCount}x)";

                if (PhotonNetwork.IsConnected && PhotonNetwork.InRoom)
                {
                    photonView.RPC(nameof(RPC_EndDancingLineMatch), RpcTarget.All, winnerSlot, reason, summary);
                }
                else
                {
                    ApplyDancingLineMatchResult(winnerSlot, reason, summary);
                }
            }
        }

        private int ResolveScoreWinnerSlot(out string reason)
        {
            if (runnerP1.score != runnerP2.score)
            {
                reason = "Lagu selesai! Pemenang ditentukan oleh SKOR TERTINGGI.";
                return runnerP1.score > runnerP2.score ? 0 : 1;
            }
            if (runnerP1.crashCount != runnerP2.crashCount)
            {
                reason = "Skor seri! Penentu lebih sedikit menabrak/jatuh.";
                return runnerP1.crashCount < runnerP2.crashCount ? 0 : 1;
            }
            if (runnerP1.diamondsCollected != runnerP2.diamondsCollected)
            {
                reason = "Penentu Beat Diamond terbanyak!";
                return runnerP1.diamondsCollected > runnerP2.diamondsCollected ? 0 : 1;
            }
            reason = "Pertandingan Seri Sempurna!";
            return -1;
        }

        private void UpdateSongHeaderAndNames()
        {
            if (songHeaderText != null && activeSong != null)
            {
                string cBadge = activeSong.isCopyright
                    ? "<color=#FFAA44>[COPYRIGHT AUDIO]</color>"
                    : "<color=#55FF99>[NON-COPYRIGHT]</color>";
                songHeaderText.text = $"♪ {activeSong.title} — {activeSong.artist}  |  {cBadge}  |  {(int)activeSong.bpm} BPM";
            }

            if (p1NameText != null) p1NameText.text = p1DisplayName;
            if (p2NameText != null) p2NameText.text = p2DisplayName;

            if (controlHintText != null)
            {
                bool online2P = PhotonNetwork.IsConnected && PhotonNetwork.InRoom && PhotonNetwork.PlayerList.Length >= 2;
                if (isSingleplayerMode)
                {
                    controlHintText.text = "BELOK BEAT: [SPASI]/[W]/[KLIK]  |  MANUAL: [A/D]  |  Tabrak/Jatuh = -150 Skor (Tak Mati!)  |  [ESC] Pause";
                }
                else
                {
                    controlHintText.text = online2P
                        ? "BELOK BEAT: [SPASI]/[W]/[KLIK]  |  MANUAL: [A/D]  |  Tabrak/Jatuh = -150 Skor  |  [ESC] Pause"
                        : "P1: [SPASI]/[W]/[KLIK] atau [A/D]  |  P2 Test: [PANAH ATAS]/[J/L]  |  [ESC] Pause";
                }
            }
        }

        private void UpdateSplitHud()
        {
            UpdateSongHeaderLiveState();
            UpdateSingleRunnerHud(runnerP1, p1StatusText, p1ProgressSlider, p1EventText);
            UpdateSingleRunnerHud(runnerP2, p2StatusText, p2ProgressSlider, p2EventText);
        }

        private void UpdateSongHeaderLiveState()
        {
            if (songHeaderText == null || activeSong == null || trackData == null) return;

            trackData.EvaluateAtTime(currentSongTime, out _, out _, out int segIdx);
            string phaseTag = "INTRO";
            string trigTag = "KICK/LOW";
            if (segIdx >= 0 && segIdx < trackData.segments.Count)
            {
                DancingLineTrackData.Segment seg = trackData.segments[segIdx];
                switch ((DancingLineSectionType)seg.sectionType)
                {
                    case DancingLineSectionType.Drop: phaseTag = "<color=#FFD700>DROP!</color>"; break;
                    case DancingLineSectionType.Chorus: phaseTag = "<color=#FF55AA>CHORUS</color>"; break;
                    case DancingLineSectionType.Verse: phaseTag = "<color=#55E6FF>VERSE</color>"; break;
                    default: phaseTag = "<color=#94B0CC>INTRO</color>"; break;
                }

                string beatStr = seg.beatTrigger == (int)DancingLineBeatTrigger.HiHat
                    ? "HI-HAT"
                    : (seg.beatTrigger == (int)DancingLineBeatTrigger.Snare ? "SNARE" : "KICK");
                string freqStr = seg.frequencyBand == 2 ? "HIGH" : (seg.frequencyBand == 1 ? "MID" : "LOW");
                trigTag = $"{beatStr}•{freqStr}";
            }

            string cTag = activeSong.isCopyright ? "[©]" : "[Free]";
            songHeaderText.text = $"♪ {activeSong.title} {cTag}  |  {phaseTag} ({trigTag})  |  {(int)activeSong.bpm} BPM";
        }

        private void UpdateSingleRunnerHud(DancingLineRunner runner, TMP_Text statusTxt, Slider progSlider, TMP_Text eventTxt)
        {
            if (runner == null) return;

            int pct = Mathf.Clamp(Mathf.RoundToInt(runner.progress01 * 100f), 0, 100);
            if (progSlider != null)
            {
                progSlider.value = runner.progress01;
            }

            if (statusTxt != null)
            {
                string stateTag = runner.isFinished ? "<color=#55FF99>FINISH</color>" : $"{pct}%";
                string comboBadge = runner.combo > 1 ? $"<color=#FFD700>x{runner.combo}</color>" : "x1";
                statusTxt.text = $"SKOR: <color=#FFFFFF>{runner.score:N0}</color>  |  {comboBadge}  |  {stateTag}  |  ◆ {runner.diamondsCollected}";
            }

            if (eventTxt != null)
            {
                bool showPopup = runner.lastScoreEventTimer > 0f && !string.IsNullOrEmpty(runner.lastScoreEventText);
                eventTxt.gameObject.SetActive(showPopup);
                if (showPopup)
                {
                    eventTxt.text = runner.lastScoreEventText;
                    Color c = runner.lastScoreEventColor;
                    c.a = Mathf.Clamp01(runner.lastScoreEventTimer * 1.6f);
                    eventTxt.color = c;
                }
            }
        }

        public override void OnPlayerLeftRoom(Player otherPlayer)
        {
            if (!isInitialized || matchEnded || isSingleplayerMode || localLeavingMatch) return;

            string leaverName = (otherPlayer != null && !string.IsNullOrEmpty(otherPlayer.NickName))
                ? otherPlayer.NickName
                : "Lawan";
            HandleOpponentAbandonedMatch(leaverName);
        }

        /// <summary>
        /// Immediately restores time/UI state and awards automatic victory to the remaining player
        /// when the opponent disconnects or quits a Dancing Line multiplayer match.
        /// </summary>
        private void HandleOpponentAbandonedMatch(string leaverName)
        {
            if (matchEnded || isSingleplayerMode) return;

            isPaused = false;
            isResumingCountdown = false;
            pauseOwnerActorNumber = -1;
            pauseOwnerName = "";
            Time.timeScale = 1f;

            GamePauseUI.Instance?.HideAllModals();
            if (musicSource != null) musicSource.Stop();
            matchRunning = false;

            string p1Stats = runnerP1 != null ? $"{runnerP1.score:N0} pts ({Mathf.RoundToInt(runnerP1.progress01 * 100f)}%)" : "0 pts";
            string p2Stats = runnerP2 != null ? $"{runnerP2.score:N0} pts ({Mathf.RoundToInt(runnerP2.progress01 * 100f)}%)" : "0 pts";

            ApplyDancingLineMatchResult(
                localSlot,
                $"{leaverName} keluar dari pertandingan!",
                $"Lawan keluar — Anda otomatis memenangkan duel!\nP1: <b>{p1Stats}</b>  |  P2: <b>{p2Stats}</b>"
            );
        }

        // ==================== PAUSE & 3-2-1 RESUME ====================

        public void PrepareForLocalExit()
        {
            localLeavingMatch = true;
            isPaused = false;
            isResumingCountdown = false;
            Time.timeScale = 1f;
            if (musicSource != null) musicSource.Stop();
        }

        public void RequestTogglePauseFromUI()
        {
            if (!isInitialized || matchEnded || isResumingCountdown) return;

            if (isPaused)
            {
                RequestResumeFromUI();
                return;
            }

            if (isSingleplayerMode || !PhotonNetwork.IsConnected || !PhotonNetwork.InRoom)
            {
                string localNick = !string.IsNullOrEmpty(p1DisplayName) ? p1DisplayName : "Player 1";
                ApplyPauseState(0, localNick);
            }
            else
            {
                int myActor = PhotonNetwork.LocalPlayer.ActorNumber;
                string myNick = !string.IsNullOrEmpty(PhotonNetwork.LocalPlayer.NickName)
                    ? PhotonNetwork.LocalPlayer.NickName
                    : (localSlot == 0 ? "Player 1" : "Player 2");
                photonView.RPC(nameof(RPC_PauseDancingLine), RpcTarget.All, myActor, myNick);
            }
        }

        public void RequestResumeFromUI()
        {
            if (!isInitialized || matchEnded || !isPaused || isResumingCountdown) return;

            bool onlineRoom = !isSingleplayerMode && PhotonNetwork.IsConnected && PhotonNetwork.InRoom;
            if (onlineRoom && PhotonNetwork.LocalPlayer.ActorNumber != pauseOwnerActorNumber)
            {
                return;
            }

            if (isSingleplayerMode)
            {
                ApplyImmediateSingleplayerResume();
                return;
            }

            if (onlineRoom)
            {
                photonView.RPC(nameof(RPC_ResumeCountdownDancingLine), RpcTarget.All, PhotonNetwork.Time + 3.0);
            }
            else
            {
                BeginResumeCountdownState(0.0);
            }
        }

        [PunRPC]
        private void RPC_PauseDancingLine(int pauserActor, string pauserName)
        {
            ApplyPauseState(pauserActor, pauserName);
        }

        [PunRPC]
        private void RPC_ResumeCountdownDancingLine(double targetNetTime)
        {
            BeginResumeCountdownState(targetNetTime);
        }

        private void ApplyPauseState(int pauserActor, string pauserName)
        {
            if (!isInitialized || matchEnded || isPaused) return;

            if (matchRunning)
            {
                pausedSongTime = (musicSource != null && musicSource.clip != null && musicSource.isPlaying)
                    ? musicSource.time
                    : currentSongTime;
                currentSongTime = pausedSongTime;
            }
            else if (countdownStarted)
            {
                pausedCountdownRemain = (PhotonNetwork.IsConnected && PhotonNetwork.InRoom)
                    ? Mathf.Max(0.1f, (float)(networkStartTime - PhotonNetwork.Time))
                    : Mathf.Max(0.1f, offlineCountdownTimer);
            }

            isPaused = true;
            isResumingCountdown = false;
            pauseOwnerActorNumber = pauserActor;
            pauseOwnerName = string.IsNullOrEmpty(pauserName) ? "Pemain Lain" : pauserName;

            if (musicSource != null && musicSource.isPlaying)
            {
                musicSource.Pause();
            }
            Time.timeScale = 0f;

            if (countdownCenterText != null)
            {
                countdownCenterText.gameObject.SetActive(false);
            }

            GamePauseUI pauseUi = GamePauseUI.EnsureOnCanvas(dancingLineHudPanel != null && dancingLineHudPanel.transform.parent != null
                ? dancingLineHudPanel.transform.parent.gameObject
                : GameObject.Find("HUDCanvas"));

            if (pauseUi == null) return;

            if (isSingleplayerMode)
            {
                pauseUi.ShowPauseModal(
                    "PAUSE - DANCING LINE",
                    "Permainan dan musik dijeda sementara.",
                    canResume: true,
                    resumeLabel: "RESUME"
                );
            }
            else
            {
                bool onlineRoom = PhotonNetwork.IsConnected && PhotonNetwork.InRoom;
                bool canLocalResume = !onlineRoom || PhotonNetwork.LocalPlayer.ActorNumber == pauseOwnerActorNumber;
                if (canLocalResume)
                {
                    pauseUi.ShowPauseModal(
                        "PAUSE - DANCING LINE (2P)",
                        "Kedua pemain dijeda.\nTekan RESUME untuk hitung mundur 3-2-1 sebelum lanjut.",
                        canResume: true,
                        resumeLabel: "RESUME"
                    );
                }
                else
                {
                    pauseUi.ShowPauseModal(
                        "GAME DI-PAUSE",
                        $"{pauseOwnerName} menjeda permainan.\nMenunggu {pauseOwnerName} menekan Resume...",
                        canResume: false
                    );
                }
            }
        }

        private void ApplyImmediateSingleplayerResume()
        {
            isPaused = false;
            isResumingCountdown = false;
            pauseOwnerActorNumber = -1;
            pauseOwnerName = "";
            Time.timeScale = 1f;

            GamePauseUI.Instance?.HideAllModals();

            if (matchRunning)
            {
                currentSongTime = pausedSongTime;
                if (musicSource != null && musicSource.clip != null && currentSongTime < musicSource.clip.length)
                {
                    musicSource.time = currentSongTime;
                    musicSource.UnPause();
                    if (!musicSource.isPlaying) musicSource.Play();
                }
            }
            else if (countdownStarted)
            {
                offlineCountdownTimer = pausedCountdownRemain;
            }
        }

        private void BeginResumeCountdownState(double targetNetTime)
        {
            isPaused = false;
            isResumingCountdown = true;
            resumeTargetNetTime = targetNetTime;
            offlineResumeCountdownTimer = 3.0f;
            Time.timeScale = 0f;

            if (musicSource != null && musicSource.isPlaying)
            {
                musicSource.Pause();
            }

            GamePauseUI.Instance?.HideAllModals();
            UpdateResumeCountdown();
        }

        private void UpdateResumeCountdown()
        {
            float remain;
            if (PhotonNetwork.IsConnected && PhotonNetwork.InRoom)
            {
                remain = (float)(resumeTargetNetTime - PhotonNetwork.Time);
            }
            else
            {
                offlineResumeCountdownTimer -= Time.unscaledDeltaTime;
                remain = offlineResumeCountdownTimer;
            }

            if (remain > 0f)
            {
                if (countdownCenterText != null)
                {
                    int sec = Mathf.Clamp(Mathf.CeilToInt(remain), 1, 3);
                    countdownCenterText.gameObject.SetActive(true);
                    countdownCenterText.text = $"LANJUT DALAM\n{sec}";
                    countdownCenterText.color = sec == 1
                        ? new Color(0.45f, 1f, 0.55f)
                        : (sec == 2 ? new Color(1f, 0.85f, 0.2f) : new Color(0.36f, 0.96f, 1f));
                }
                return;
            }

            // Finish 3-2-1 resume countdown and resume simulation/music synchronously
            isResumingCountdown = false;
            pauseOwnerActorNumber = -1;
            pauseOwnerName = "";
            Time.timeScale = 1f;

            if (matchRunning)
            {
                currentSongTime = pausedSongTime;
                if (musicSource != null && musicSource.clip != null && currentSongTime < musicSource.clip.length)
                {
                    musicSource.time = currentSongTime;
                    musicSource.UnPause();
                    if (!musicSource.isPlaying) musicSource.Play();
                }

                if (countdownCenterText != null)
                {
                    countdownCenterText.gameObject.SetActive(true);
                    countdownCenterText.text = "GO!";
                    countdownCenterText.color = new Color(0.45f, 1f, 0.55f);
                    goBannerHideTimer = 0.7f;
                }
            }
            else
            {
                if (countdownStarted)
                {
                    if (PhotonNetwork.IsConnected && PhotonNetwork.InRoom)
                        networkStartTime = PhotonNetwork.Time + pausedCountdownRemain;
                    else
                        offlineCountdownTimer = pausedCountdownRemain;
                }
                if (countdownCenterText != null)
                {
                    countdownCenterText.gameObject.SetActive(false);
                }
            }
        }

        // ==================== PHOTON RPC SYNC ====================

        [PunRPC]
        private void RPC_BeginDancingLineCountdown(string songId, double startTime)
        {
            networkStartTime = startTime;
            countdownStarted = true;
        }

        [PunRPC]
        private void RPC_SyncTurn(int slot, int dir, float x, float z)
        {
            DancingLineRunner target = (slot == 0) ? runnerP1 : runnerP2;
            if (target == null || target == localRunner) return;

            target.ApplyRemoteTurn(dir, new Vector3(x, 0.55f, z));
        }

        [PunRPC]
        private void RPC_SyncRunnerState(
            int slot, int dir, float x, float z,
            int score, int combo, int crashCount, int diamonds, bool finished, float p01)
        {
            DancingLineRunner target = (slot == 0) ? runnerP1 : runnerP2;
            if (target == null || target == localRunner) return;

            target.ApplyRemoteState(dir, new Vector3(x, 0.55f, z), score, combo, crashCount, diamonds, finished, p01);
        }

        [PunRPC]
        private void RPC_NotifyPenalty(int slot, int newScore, int newCrashCount, bool hitWall)
        {
            DancingLineRunner target = (slot == 0) ? runnerP1 : runnerP2;
            if (target == null || target == localRunner) return;

            target.ApplyRemotePenalty(newScore, newCrashCount, hitWall);
            if (SoundManager.Instance != null)
            {
                SoundManager.Instance.PlayExplosion(target.transform.position);
            }
        }

        [PunRPC]
        private void RPC_EndDancingLineMatch(int winnerSlot, string reason, string summary)
        {
            ApplyDancingLineMatchResult(winnerSlot, reason, summary);
        }

        private void ApplyDancingLineMatchResult(int winnerSlot, string reason, string summary)
        {
            if (matchEnded) return;
            matchEnded = true;
            matchRunning = false;
            isPaused = false;
            isResumingCountdown = false;
            Time.timeScale = 1f;
            GamePauseUI.Instance?.HideAllModals();

            if (musicSource != null && musicSource.isPlaying)
            {
                musicSource.Stop();
            }

            if (countdownCenterText != null)
            {
                countdownCenterText.gameObject.SetActive(false);
            }

            bool localWon;
            string title;
            string details;

            if (isSingleplayerMode)
            {
                localWon = (winnerSlot == 0);
                title = localWon ? "LAGU SELESAI!" : "GAME OVER";
                details = $"{reason}\n\n{summary}";
            }
            else
            {
                localWon = (winnerSlot == localSlot) || (winnerSlot == -1);
                title = winnerSlot == -1
                    ? "SERI!"
                    : (localWon ? "KAMU MENANG!" : "KAMU KALAH");

                string winnerName = winnerSlot == 0 ? p1DisplayName : (winnerSlot == 1 ? p2DisplayName : "SERI");
                details = $"Pemenang: <b>{winnerName}</b>\n{reason}\n\n{summary}";
            }

            if (SoundManager.Instance != null)
            {
                SoundManager.Instance.PlayGameOver();
            }

            if (GameManager.Instance != null && GameManager.Instance.gameOverUI != null)
            {
                GameManager.Instance.gameOverUI.ShowDancingLineResult(title, details, localWon);
            }
        }
    }
}
